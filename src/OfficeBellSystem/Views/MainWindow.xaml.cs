using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public interface IPage
{
    /// <summary>Dipanggil setiap kali halaman ditampilkan: muat ulang data.</summary>
    void OnShown();
}

public partial class MainWindow : Window
{
    private readonly Dictionary<string, UserControl> _pages = new();
    private readonly DispatcherTimer _sideTimer;

    public MainWindow()
    {
        InitializeComponent();
        Loc.Apply(this);
        // Layar kecil: ukuran awal tidak melebihi area kerja supaya menu di kiri tidak terpotong.
        Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width));
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height));

        _pages["NavDashboard"] = new DashboardPage();
        _pages["NavSchedules"] = new SchedulesPage();
        _pages["NavSounds"] = new SoundsPage();
        _pages["NavGroups"] = new GroupsPage();
        _pages["NavHolidays"] = new HolidaysPage();
        _pages["NavLog"] = new LogPage();
        _pages["NavSettings"] = new SettingsPage();
        _pages["NavGuide"] = new GuidePage();

        Navigate("NavDashboard");

        Loc.Changed += () => Dispatcher.BeginInvoke(new Action(OnLanguageChanged));
        ThemeService.Changed += UpdateBrand;
        UpdateBrand();

        AppServices.Engine.StateChanged += _ => Dispatcher.BeginInvoke(new Action(UpdateSidebarStatus));
        AppServices.Engine.PlanChanged += () => Dispatcher.BeginInvoke(new Action(UpdateSidebarStatus));
        AppServices.DataRestored += () => Dispatcher.BeginInvoke(new Action(RefreshCurrentPage));

        // Pembaruan ringan status samping hanya saat jendela terlihat.
        _sideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _sideTimer.Tick += (_, _) => UpdateSidebarStatus();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { UpdateSidebarStatus(); _sideTimer.Start(); }
            else _sideTimer.Stop();
        };
        UpdateSidebarStatus();
    }

    private void UpdateBrand()
    {
        try { BrandWordmark.Source = new BitmapImage(ThemeService.WordmarkUri); } catch { }
    }

    private string _currentKey = "NavDashboard";

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded && PageHost == null) return;
        if (sender is RadioButton rb && rb.Name != null) Navigate(rb.Name);
    }

    private void Navigate(string key)
    {
        if (PageHost == null || !_pages.TryGetValue(key, out var page)) return;
        _currentKey = key;
        PageHost.Content = page;
        Loc.Apply(page);
        if (page is IPage p) p.OnShown();
    }

    /// <summary>Berpindah halaman dari kode (panduan interaktif). Halaman yang sama dimuat ulang.</summary>
    internal void GoTo(string key)
    {
        if (_currentKey == key) { RefreshCurrentPage(); return; }
        if (FindName(key) is RadioButton rb) rb.IsChecked = true;
    }

    internal T Page<T>() where T : UserControl => (T)System.Linq.Enumerable.First(_pages.Values, p => p is T);

    private void OnLanguageChanged()
    {
        Loc.Apply(this);
        foreach (var page in _pages.Values) Loc.Apply(page);
        RefreshCurrentPage();
        UpdateSidebarStatus();
    }

    private void RefreshCurrentPage()
    {
        if (_pages.TryGetValue(_currentKey, out var page) && page is IPage p) p.OnShown();
    }

    public void UpdateSidebarStatus()
    {
        try
        {
            var engine = AppServices.Engine;
            switch (engine.State)
            {
                case EngineState.Running:
                    SideStatus.Text = "● RUNNING";
                    SideStatus.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
                    break;
                case EngineState.Paused:
                    SideStatus.Text = "● PAUSED";
                    SideStatus.SetResourceReference(TextBlock.ForegroundProperty, "WarnBrush");
                    break;
                default:
                    SideStatus.Text = "● STOPPED";
                    SideStatus.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
                    break;
            }

            var next = engine.GetNext(DateTime.Now);
            SideNext.Text = next == null
                ? Loc.T("Tidak ada jadwal berikutnya")
                : Loc.T("Berikutnya ") + next.Time.ToString("HH:mm") + " · " + next.Schedule.Name;
        }
        catch { /* tampilan saja, abaikan */ }
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        var next = ThemeService.Current == "Dark" ? "Light" : "Dark";
        ThemeService.Apply(next);
        try { AppServices.Db.SetSetting("Theme", next); } catch { }
        RefreshCurrentPage();
    }

    /// <summary>Tombol X hanya menyembunyikan jendela ke System Tray; scheduling engine tetap berjalan.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.IsExiting)
        {
            e.Cancel = true;
            ((App)Application.Current).HideMainWindowToTray();
            return;
        }
        base.OnClosing(e);
    }
}
