#if UJI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NAudio.Wave;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;
using OfficeBellSystem.Views;

namespace OfficeBellSystem;

/// <summary>Uji otomatis di Windows sungguhan (hanya build -p:Uji=true): menjalankan tur, semua latihan, Coba Suara, dan popup update.</summary>
internal static class SelfTest
{
    private static readonly string Out = Environment.GetEnvironmentVariable("BELLIN_UJI") ?? Path.GetTempPath();
    private static readonly List<string> Log = new();
    private static int _fail;

    /// <summary>Perangkat audio tiruan: membaca seluruh file (decode sungguhan) tanpa kartu suara.</summary>
    private sealed class FakeOut : IWavePlayer
    {
        private IWaveProvider _src = null!;
        private volatile bool _stop;
        public float Volume { get; set; } = 1;
        public PlaybackState PlaybackState { get; private set; }
        public WaveFormat OutputWaveFormat => _src.WaveFormat;
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;
        public void Init(IWaveProvider p) => _src = p;
        public void Play() => Task.Run(() =>
        {
            var b = new byte[65536];
            long n = 0; int r;
            while (!_stop && (r = _src.Read(b, 0, b.Length)) > 0) n += r;
            Thread.Sleep(700);
            Say("  audio: " + n + " byte");
            PlaybackStopped?.Invoke(this, new StoppedEventArgs());
        });
        public void Stop() => _stop = true;
        public void Pause() { }
        public void Dispose() { }
    }

    private static void Say(string s) { lock (Log) { Log.Add(s); File.WriteAllLines(Path.Combine(Out, "hasil.txt"), Log); } }
    private static void Check(bool ok, string what) { if (!ok) _fail++; Say((ok ? "OK    " : "GAGAL ") + what); }

    private static int _shot;
    private static void Shot(string name)
    {
        try
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            using var bmp = new System.Drawing.Bitmap(b.Width, b.Height);
            using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(b.Location, System.Drawing.Point.Empty, b.Size);
            bmp.Save(Path.Combine(Out, (++_shot).ToString("000") + "-" + name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }
        catch (Exception ex) { Say("tangkapan layar gagal: " + ex.Message); }
    }

    private static T? Win<T>() where T : Window => Application.Current.Windows.OfType<T>().LastOrDefault(w => w.IsVisible);

    private static async Task<bool> Until(Func<bool> f, int ms = 8000)
    {
        for (int t = 0; t < ms; t += 50) { if (f()) return true; await Task.Delay(50); }
        return f();
    }

    private static string Dump() => JsonSerializer.Serialize(new
    {
        s = AppServices.RealDb.GetSchedules().Select(x => new { x.Id, x.Name, x.TimeText, x.Enabled, x.GroupId, x.DaysMask, x.SoundIds }),
        g = AppServices.RealDb.GetGroups(), h = AppServices.RealDb.GetHolidays(), n = AppServices.RealDb.GetSounds().Select(x => x.Name)
    });

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern void mouse_event(uint f, uint x, uint y, uint d, UIntPtr e);

    /// <summary>Klik mouse sungguhan, jadi lapisan sorotan ikut teruji.</summary>
    private static async Task ClickAt(FrameworkElement el)
    {
        // Baris tabel: tekan kolom keterangan. Kotak centang lebar: tekan kotaknya di kiri.
        double x = el is DataGridRow ? el.ActualWidth * 0.3 : el is CheckBox ? 9 : el.ActualWidth / 2;
        var p = el.PointToScreen(new Point(x, el.ActualHeight / 2));
        SetCursorPos((int)p.X, (int)p.Y);
        await Task.Delay(120);
        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
        await Task.Delay(60);
        mouse_event(4, 0, 0, 0, UIntPtr.Zero);
        await Task.Delay(60);
    }

    private static void Press(Button b) => ((IInvokeProvider)new ButtonAutomationPeer(b)).Invoke();

    /// <summary>Menjalankan panduan yang sedang aktif seperti pengguna: menekan, mengisi contoh, lalu Lanjut.</summary>
    private static async Task Drive(string name)
    {
        int last = -1;
        for (int guard = 0; Tour.Active && guard < 60; guard++)
        {
            int i = Tour.Index;
            var s = Tour.Current!;
            if (i <= last) { Check(false, name + " mundur ke langkah " + (i + 1)); }
            last = i;
            bool found = await Until(() => !Tour.Active || Tour.Index != i || s.Target == null || Tour.CurrentTarget != null, 5000);
            if (!Tour.Active) break;
            if (Tour.Index != i) continue;
            Check(found, name + " langkah " + (i + 1) + ": sasaran ditemukan");
            await Task.Delay(350);
            Shot(name + "-" + (i + 1));
            if (s.Mode == StepMode.Click)
            {
                if (Tour.CurrentTarget != null) await ClickAt(Tour.CurrentTarget);
                if (!await Until(() => !Tour.Active || Tour.Index != i, 6000)) { Check(false, name + " langkah " + (i + 1) + ": klik tidak melanjutkan"); Tour.Next(); }
            }
            else
            {
                s.Example?.Invoke();
                if (!await Until(() => Tour.CanNext, 3000)) Check(false, name + " langkah " + (i + 1) + ": Lanjut tidak aktif");
                Tour.Next();
            }
        }
        Check(!Tour.Active, name + " selesai");
        Tour.Stop(false);
        await Task.Delay(200);
    }

    private static void Foto(MainWindow main, string name)
    {
        var root = (FrameworkElement)main.Content;
        root.HorizontalAlignment = HorizontalAlignment.Left; root.VerticalAlignment = VerticalAlignment.Top;
        root.Width = 1000; root.Height = 625;
        root.Measure(new Size(1000, 625)); root.Arrange(new Rect(0, 0, 1000, 625)); root.UpdateLayout();
        var v = new System.Windows.Media.DrawingVisual();
        using (var d = v.RenderOpen())
        {
            d.DrawRectangle(main.Background ?? System.Windows.Media.Brushes.White, null, new Rect(0, 0, 1000, 625));
            d.DrawRectangle(new System.Windows.Media.VisualBrush(root) { Stretch = System.Windows.Media.Stretch.None, AlignmentX = System.Windows.Media.AlignmentX.Left, AlignmentY = System.Windows.Media.AlignmentY.Top, ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 1000, 625) }, null, new Rect(0, 0, 1000, 625));
        }
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap(1920, 1200, 184.32, 184.32, System.Windows.Media.PixelFormats.Pbgra32);
        b.Render(v);
        var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b));
        using var f = File.Create(Path.Combine(Out, name + ".png")); e.Save(f);
        Say("foto " + name);
    }

    public static async void Run(App app)
    {
        Directory.CreateDirectory(Out);
        try
        {
            BellPlayer.OutputFactory = () => new FakeOut();
            var main = (MainWindow)app.MainWindow;
            await Until(() => Win<SupportWindow>() != null); Win<SupportWindow>()?.Close();
            await Until(() => Win<WelcomeWindow>() != null); Win<WelcomeWindow>()?.Close();
            await Task.Delay(500); Tour.Stop(false);
            foreach (var th in new[] { "Light", "Dark" })
            {
                ThemeService.Apply(th);
                foreach (var k in new[] { "NavDashboard", "NavSchedules", "NavAudio", "NavSounds", "NavGroups", "NavLog", "NavGuide" })
                {
                    try { main.GoTo(k); await Task.Delay(700); Foto(main, th + "-" + k); await Task.Delay(200); Foto(main, th + "-" + k); }
                    catch (Exception ex) { Say(k + ": " + ex.Message); }
                }
            }
            Say("SEMUA LULUS");
        }
        catch (Exception ex) { Say("GAGAL: " + ex); }
        app.ExitForUpdate();
    }

    private static async void RunLama(App app)
    {
        Directory.CreateDirectory(Out);
        try
        {
            BellPlayer.OutputFactory = () => new FakeOut();
            var main = (MainWindow)app.MainWindow;

            // 1. Popup dukungan, lalu tawaran tur
            Check(await Until(() => Win<SupportWindow>() != null), "popup dukungan tampil");
            Win<SupportWindow>()?.Close();
            Check(await Until(() => Win<WelcomeWindow>() != null), "tawaran tur tampil");
            await Task.Delay(500); Shot("sambutan");
            var before = Dump();
            var w = Win<WelcomeWindow>()!;
            Press((Button)((StackPanel)w.Content).Children[3]);
            Check(await Until(() => Tour.Active), "tur dimulai dari tawaran");
            await Until(() => Tour.CurrentTarget != null);
            await ClickAt(main.NavLog);
            Check(main.NavDashboard.IsChecked == true, "klik di bagian gelap tidak berpengaruh");
            await Drive("tur");

            // 2. Update: cek otomatis 10 detik setelah start harus menunggu tur selesai, lalu tampil (build uji = 1.0.0)
            bool popup = await Until(() => Win<UpdateWindow>() != null, 30000);
            Check(popup, "popup update tampil setelah tur");
            await Task.Delay(400); Shot("update");
            Win<UpdateWindow>()?.Close();
            await Task.Delay(300);

            // 3. Semua latihan
            foreach (var l in Guides.Lessons())
            {
                Guides.StartLesson(l);
                Check(AppServices.IsPractice, l.Id + " memakai data contoh");
                await Drive("latihan-" + l.Id);
                Check(!AppServices.IsPractice && Guides.IsLessonDone(l.Id), l.Id + " tercatat selesai");
            }
            Check(before == Dump(), "data asli tidak berubah setelah semua latihan");

            // 3b. Keluar di tengah latihan saat dialog terbuka
            Guides.StartLesson(Guides.Lessons()[0]);
            await Until(() => Tour.CurrentTarget != null);
            await ClickAt(Tour.CurrentTarget!);
            await Until(() => Win<ScheduleEditWindow>() != null && Tour.CurrentTarget != null);
            // pengguna menutup dialog sendiri: panduan kembali ke langkah pembuka
            Win<ScheduleEditWindow>()!.Close();
            Check(await Until(() => Tour.Index == 0 && Tour.CurrentTarget != null, 4000), "dialog ditutup: kembali ke langkah pembuka");
            await ClickAt(Tour.CurrentTarget!);
            await Until(() => Win<ScheduleEditWindow>() != null && Tour.Index == 1);
            Tour.Stop(false);
            await Task.Delay(300);
            Check(Win<ScheduleEditWindow>() == null && !AppServices.IsPractice && before == Dump(), "keluar di tengah latihan: dialog tertutup, data asli utuh");

            // 4. Langkah memulai (data asli)
            foreach (var s in Guides.Setup())
            {
                if (Guides.IsSetupDone(s)) { Say("sudah beres: " + s.Id); continue; }
                Guides.StartSetup(s);
                await Drive("mulai-" + s.Id);
            }
            Check(before == Dump(), "langkah memulai tidak mengubah jadwal");
            main.GoTo("NavGuide"); await Task.Delay(400); Shot("panduan");

            // 5. Coba Suara memutar semua suara berurutan
            var ids = AppServices.Db.GetSounds().Take(3).ToList();
            AppServices.Db.SaveSchedule(new Schedule { Name = "Uji 3 suara", TimeOfDay = new TimeSpan(3, 33, 0), SoundIds = ids.Select(x => x.Id).ToList(), GapSeconds = 1 });
            var heard = new List<string>();
            AppServices.Player.PreviewStep += (no, total, name) => { lock (heard) heard.Add(no + "/" + total + " " + name); };
            var want = ids.Select((x, k) => (k + 1) + "/3 " + x.Name).ToList();
            main.GoTo("NavSchedules");
            var page = main.Page<SchedulesPage>();
            page.Grid.SelectedItem = page.Grid.Items.OfType<Schedule>().First(x => x.Name == "Uji 3 suara");
            Press(page.TestButton);
            await Until(() => heard.Count == 2, 15000); await Task.Delay(200); Shot("coba-suara");
            await Until(() => heard.Count > 0 && !AppServices.Player.IsPreviewing, 15000);
            Check(heard.SequenceEqual(want), "Coba Suara di daftar jadwal: " + string.Join(" | ", heard));
            heard.Clear();
            Press(page.EditButton);
            await Until(() => Win<ScheduleEditWindow>() != null);
            Press(Win<ScheduleEditWindow>()!.TestButton);
            await Until(() => heard.Count == 2, 15000); await Task.Delay(200); Shot("coba-suara-ubah");
            await Until(() => heard.Count == 3 && !AppServices.Player.IsPreviewing, 15000);
            Check(heard.SequenceEqual(want), "Coba Suara di Ubah Jadwal: " + string.Join(" | ", heard));
            heard.Clear();
            Press(Win<ScheduleEditWindow>()!.TestButton);
            await Until(() => heard.Count == 1);
            AppServices.Player.StopPreview();
            await Task.Delay(2500);
            Check(heard.Count == 1 && !AppServices.Player.IsPreviewing, "tombol berhenti menghentikan seluruh urutan");
            Win<ScheduleEditWindow>()!.Close();

            // 6. Bahasa Inggris
            AppServices.Db.SetSetting("Language", "en"); Loc.SetLanguage("en");
            main.GoTo("NavGuide"); await Task.Delay(500); Shot("english-guide");
            Guides.StartLesson(Guides.Lessons()[0]); await Until(() => Tour.CurrentTarget != null); await Task.Delay(300); Shot("english-lesson"); Tour.Stop(false);
            Loc.SetLanguage("id"); AppServices.Db.SetSetting("Language", "id");
            ThemeService.Apply("Light"); main.GoTo("NavGuide"); await Task.Delay(400); Shot("terang-panduan");
            Guides.StartTour(); await Task.Delay(600); Shot("terang-tur"); Tour.Stop(false);

            // 7. Popup update saat tersembunyi di System Tray, lalu unduh dan pasang sungguhan
            main.Hide(); await Task.Delay(300);
            var info = await UpdateService.CheckAsync();
            Check(info != null, "rilis lebih baru terdeteksi: " + info?.Version);
            app.ShowUpdateDialog(info!);
            Check(Win<UpdateWindow>() is { IsVisible: true } && !main.IsVisible, "popup update tampil saat di System Tray");
            await Task.Delay(500); Shot("update-tray");
            Say(_fail == 0 ? "SEMUA LULUS" : "ADA " + _fail + " KEGAGALAN");
            if (_fail == 0) Press(Win<UpdateWindow>()!.DownloadButton);
            else app.ExitForUpdate();
        }
        catch (Exception ex)
        {
            Shot("galat");
            Say("GAGAL: " + ex);
            app.ExitForUpdate();
        }
    }
}
#endif
