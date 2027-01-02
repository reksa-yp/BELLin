using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using OfficeBellSystem.Data;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;
using OfficeBellSystem.Views;

namespace OfficeBellSystem;

public partial class App : Application
{
    private const string MutexName = "OfficeBellSystem_SingleInstance_Mutex_v1";
    private const string ShowEventName = "OfficeBellSystem_ShowWindow_Event_v1";

    private static Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _showWait;
    private TrayService? _tray;
    private bool _cleanedUp;

    /// <summary>True hanya jika pengguna memilih "Exit Application" atau Windows shutdown/logoff.</summary>
    public static bool IsExiting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // ---- Perlindungan stabilitas: aplikasi tidak boleh mati karena exception tak tertangani ----
        DispatcherUnhandledException += (_, args) =>
        {
            AppPaths.WriteCrashLog("UI: " + args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppPaths.WriteCrashLog("Domain: " + args.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppPaths.WriteCrashLog("Task: " + args.Exception);
            args.SetObserved();
        };

        // ---- Satu instance saja ----
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ShowEventName);
                existing.Set(); // minta instance pertama menampilkan dashboard
            }
            catch { }
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent,
            (_, _) => Dispatcher.BeginInvoke(new Action(ShowMainWindow)), null, Timeout.Infinite, false);

        try
        {
            InitializeServices();
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("Startup: " + ex);
            Loc.Msg("BELLin gagal dimulai:\n\n" + ex.Message +
                            "\n\nDetail tersimpan di: " + AppPaths.LogDir,
                "BELLin", MessageBoxButton.OK, MessageBoxImage.Error);
            IsExiting = true;
            Shutdown();
            return;
        }

        SessionEnding += (_, _) => IsExiting = true;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;

        DonationService.Confirmed += () => Dispatcher.BeginInvoke(new Action(() => // setelah popup dukungan tertutup
            Loc.Msg("Terima kasih atas dukungannya! Pesan ini tidak akan muncul lagi.", "BELLin", MessageBoxButton.OK, MessageBoxImage.Information)));

        _tray = new TrayService(ShowMainWindow, ExitApplication);
        AppServices.Engine.StateChanged += _ => UpdateTrayTooltip();
        AppServices.Engine.PlanChanged += UpdateTrayTooltip;
        UpdateTrayTooltip();

        var main = new MainWindow();
        MainWindow = main;
        bool startHidden = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase))
                           && AppServices.Db.GetSettingBool("StartMinimized", true);
        if (startHidden)
            _tray.ShowRunningBalloon();
        else
        {
            main.Show();
            // Popup "Aplikasi ini gratis" hanya saat dibuka manual, bukan saat autostart ke tray, dan tidak lagi setelah donasi terkonfirmasi.
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                try
                {
                    // Rating dan donasi tidak pernah muncul bersamaan: kalau sudah waktunya rating, donasi menunggu dibuka berikutnya.
                    if (!e.Args.Contains("--setelah-update") && await OfferRatingAsync()) { }
                    else if (!e.Args.Contains("--setelah-update") && await DonationService.CheckAsync() != true && main.IsVisible && !IsExiting)
                    {
                        // Pengguna mungkin sudah membuka dialog lain selama pengecekan.
                        while (System.Windows.Interop.ComponentDispatcher.IsThreadModal) await Task.Delay(700);
                        if (main.IsVisible && !IsExiting) new SupportWindow { Owner = main }.ShowDialog();
                    }
                    OfferGuide();
                }
                catch (Exception ex) { AppPaths.WriteCrashLog("Support: " + ex); }
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        _tray.BalloonClicked += OnTrayBalloonClicked;
        StartUpdateChecks();
#if UJI
        SelfTest.Run(this);
#endif
    }

    private bool _offeringRating;

    /// <summary>Mengajak memberi rating bila sudah waktunya. Hasil true berarti popup sempat tampil.</summary>
    internal async Task<bool> OfferRatingAsync()
    {
        if (_offeringRating || !AppServices.RealDb.GetSettingBool("GuideOffered", false)) return false;
        _offeringRating = true;
        try
        {
            if (!await RatingService.IsDueAsync()) return false;
            while (System.Windows.Interop.ComponentDispatcher.IsThreadModal || Tour.Active) await Task.Delay(700);
            if (MainWindow == null || !MainWindow.IsVisible || IsExiting || RatingService.IsRated) return false;
            new RatingWindow { Owner = MainWindow }.ShowDialog();
            return true;
        }
        finally { _offeringRating = false; }
    }

    /// <summary>Sekali saja: menawarkan tur aplikasi saat jendela utama terlihat.</summary>
    private void OfferGuide()
    {
        if (MainWindow == null || !MainWindow.IsVisible || Tour.Active || AppServices.RealDb.GetSettingBool("GuideOffered", false)) return;
        AppServices.RealDb.SetSettingBool("GuideOffered", true);
        var w = new WelcomeWindow { Owner = MainWindow };
        w.ShowDialog();
        if (w.Choice == WelcomeChoice.Tour) Guides.StartTour();
        else if (w.Choice == WelcomeChoice.Guide) ((MainWindow)MainWindow).GoTo("NavGuide");
    }

    // ---------------- Update otomatis ----------------
    private System.Windows.Threading.DispatcherTimer? _updateTimer;
    private UpdateInfo? _pendingUpdate;
    private bool _updateDialogOpen;
    private DateTime _updateSnoozeUntil = DateTime.MinValue;
    private System.Windows.Threading.DispatcherTimer? _retryTimer, _showTimer;

    private void StartUpdateChecks()
    {
        var first = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        first.Tick += async (_, _) =>
        {
            first.Stop();
            await AutoCheckUpdateAsync();
        };
        first.Start();

        _updateTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        _updateTimer.Tick += async (_, _) => await AutoCheckUpdateAsync();
        _updateTimer.Start();
    }

    private async Task AutoCheckUpdateAsync()
    {
        try
        {
            if (!AppServices.RealDb.GetSettingBool("AutoCheckUpdate", true)) return;
            if (_pendingUpdate != null || _updateDialogOpen || DateTime.Now < _updateSnoozeUntil) return;
            var info = await UpdateService.CheckAsync();
            if (info == null) return;
            if (AppServices.RealDb.GetSetting("SkippedVersion", "") == info.Version.ToString(3)) return;

            _pendingUpdate = info;
            ShowUpdateWhenFree();
        }
        catch (Exception ex)
        {
            // Internet sering belum tersambung saat PC baru menyala: coba lagi 10 menit kemudian.
            AppPaths.WriteCrashLog("UpdateCheck: " + ex.Message);
            _retryTimer?.Stop();
            _retryTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
            _retryTimer.Tick += async (s, _) =>
            {
                ((System.Windows.Threading.DispatcherTimer)s!).Stop();
                await AutoCheckUpdateAsync();
            };
            _retryTimer.Start();
        }
    }

    /// <summary>Popup menunggu sampai dialog lain (dukungan, ubah jadwal, panduan) selesai supaya tidak memotong pekerjaan pengguna.</summary>
    private void ShowUpdateWhenFree()
    {
        if (!Tour.Active && !System.Windows.Interop.ComponentDispatcher.IsThreadModal) { ShowPendingUpdate(); return; }
        if (_showTimer != null) return;
        _showTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _showTimer.Tick += (_, _) =>
        {
            if (Tour.Active || System.Windows.Interop.ComponentDispatcher.IsThreadModal) return;
            _showTimer?.Stop();
            _showTimer = null;
            ShowPendingUpdate();
        };
        _showTimer.Start();
    }

    private void OnTrayBalloonClicked()
    {
        if (_pendingUpdate == null) return;
        ShowMainWindow();
    }

    /// <summary>Menampilkan popup update yang tertunda (bila ada).</summary>
    public void ShowPendingUpdate()
    {
        if (_pendingUpdate == null || _updateDialogOpen) return;
        var info = _pendingUpdate;
        _updateDialogOpen = true;
        try
        {
            var w = new UpdateWindow(info);
            w.Closed += (_, _) =>
            {
                _updateDialogOpen = false;
                _pendingUpdate = null;
                _updateSnoozeUntil = DateTime.Now.AddHours(24); // "Nanti": diingatkan lagi besok atau saat aplikasi dibuka ulang
            };
            if (MainWindow != null && MainWindow.IsVisible)
            {
                w.Owner = MainWindow;
                w.ShowDialog();
            }
            else
            {
                // Jendela utama tersembunyi di System Tray: popup tetap tampil di layar, tanpa merebut ketikan pengguna.
                w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                w.Topmost = true;
                w.ShowActivated = false;
                w.Show();
            }
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("UpdateWindow: " + ex);
            _updateDialogOpen = false;
            _pendingUpdate = null;
        }
    }

    /// <summary>Dipakai tombol "Periksa Update" di Pengaturan.</summary>
    public void ShowUpdateDialog(UpdateInfo info)
    {
        _pendingUpdate = info;
        ShowPendingUpdate();
    }

    /// <summary>Installer menolak berjalan selama mutex ini ada, jadi dilepas sebelum installer dijalankan.</summary>
    public void ReleaseInstanceLock()
    {
        try { _mutex?.ReleaseMutex(); } catch { }
        try { _mutex?.Dispose(); } catch { }
        _mutex = null;
    }

    /// <summary>Installer gagal dijalankan: kunci satu-instance dipasang lagi.</summary>
    public void RestoreInstanceLock() => _mutex ??= new Mutex(true, MutexName);

    public void ExitForUpdate()
    {
        IsExiting = true;
        Shutdown();
    }

    private static void InitializeServices()
    {
        var db = new Database(AppPaths.DbFile);
        db.Initialize();
        db.SeedIfFirstRun();
        AppServices.Db = db;
        Loc.SetLanguage(db.GetSetting("Language", Loc.Indonesian), raise: false);

        var player = new BellPlayer();
        AppServices.Player = player;
        AppServices.ApplySettings();

        var engine = new SchedulerEngine(db, player);
        AppServices.Engine = engine;

        StartupService.RefreshIfEnabled();
        engine.Start();
    }

    private void UpdateTrayTooltip()
    {
        try
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_tray == null) return;
                var engine = AppServices.Engine;
                var text = "BELLin — " + engine.State;
                if (engine.State == EngineState.Running)
                {
                    var next = engine.GetNext(DateTime.Now);
                    if (next != null) text += " • berikut " + next.Time.ToString("HH:mm");
                }
                _tray.SetTooltip(text);
            }));
        }
        catch { }
    }

    public void ShowMainWindow()
    {
        if (MainWindow == null) return;
        if (!MainWindow.IsVisible) MainWindow.Show();
        if (MainWindow.WindowState == WindowState.Minimized) MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
        MainWindow.Topmost = true;   // paksa ke depan, lalu lepas
        MainWindow.Topmost = false;
        MainWindow.Focus();
        if (_pendingUpdate != null && !_updateDialogOpen)
            Dispatcher.BeginInvoke(new Action(ShowPendingUpdate));
        else if (!_updateDialogOpen && !Tour.Active && !System.Windows.Interop.ComponentDispatcher.IsThreadModal)
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                OfferGuide();
                try { await OfferRatingAsync(); } catch (Exception ex) { AppPaths.WriteCrashLog("Rating: " + ex); }
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    public void HideMainWindowToTray()
    {
        MainWindow?.Hide();
        _tray?.ShowRunningBalloon();
    }

    public void ExitApplication()
    {
        var result = Loc.Msg(
            "Jika aplikasi ditutup, bel otomatis TIDAK akan berbunyi sampai aplikasi dijalankan kembali.\n\nKeluar dari BELLin?",
            "Exit Application", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (result != MessageBoxResult.Yes) return;

        IsExiting = true;
        Shutdown();
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        try
        {
            if (e.Mode == PowerModes.Resume)
                AppServices.Engine.NotifySystemEvent("Komputer bangun dari sleep/hibernate; scheduler memeriksa jadwal yang terlewat.");
            else if (e.Mode == PowerModes.Suspend)
                AppServices.Engine.NotifySystemEvent("Komputer masuk sleep/hibernate.");
        }
        catch { }
    }

    private void OnTimeChanged(object? sender, EventArgs e)
    {
        try { AppServices.Engine.NotifySystemEvent("Waktu sistem Windows diubah."); } catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }

    private void Cleanup()
    {
        if (_cleanedUp) return;
        _cleanedUp = true;
        try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
        try { SystemEvents.TimeChanged -= OnTimeChanged; } catch { }
        try { _showWait?.Unregister(null); } catch { }
        try { _showEvent?.Dispose(); } catch { }
        try { _updateTimer?.Stop(); } catch { }
        try { _tray?.Dispose(); } catch { }
        try { AppServices.Player?.Dispose(); } catch { }
        try { AppServices.Engine?.Dispose(); } catch { }
        try { _mutex?.ReleaseMutex(); _mutex?.Dispose(); } catch { }
    }
}
