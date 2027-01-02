using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class SettingsPage : UserControl, IPage
{
    private const string DefaultDevice = "(Default Windows)";
    private bool _loading = true;

    public SettingsPage()
    {
        InitializeComponent();
        ThemeService.Changed += UpdateLogo;
        UpdateLogo();
    }

    private void UpdateLogo()
    {
        try { AboutLogo.Source = new BitmapImage(ThemeService.WordmarkUri); } catch { }
    }

    public void OnShown()
    {
        _loading = true;
        var db = AppServices.Db;

        ThemeBox.SelectedIndex = db.GetSetting("Theme", "Dark") == "Light" ? 1 : 0;
        AutoStartBox.IsChecked = StartupService.IsEnabled();
        MinimizedBox.IsChecked = db.GetSettingBool("StartMinimized", true);
        PolicyBox.SelectedIndex = db.GetSetting("MissedPolicy", "Grace") == "Skip" ? 1 : 0;
        GraceBox.Text = db.GetSettingInt("MissedGraceMinutes", 2).ToString();
        RetentionBox.Text = db.GetSettingInt("LogRetentionDays", 90).ToString();

        var devices = new List<string> { DefaultDevice };
        devices.AddRange(BellPlayer.GetDevices());
        DeviceBox.ItemsSource = devices;
        var saved = db.GetSetting("AudioDevice", "");
        DeviceBox.SelectedItem = devices.FirstOrDefault(d => d == saved) ?? DefaultDevice;

        AutoUpdateBox.IsChecked = db.GetSettingBool("AutoCheckUpdate", true);
        LanguageBox.SelectedIndex = Loc.IsEnglish ? 1 : 0;
        AboutText.Text = "BELLin " + AppInfo.VersionText + Loc.T(" · Bel otomatis untuk kantor dan pabrik") + "\n" +
                         Loc.T("Mode: ") + (AppPaths.IsPortable ? "Portable" : Loc.T("Terpasang")) + "\n" +
                         Loc.T("Folder data: ") + AppPaths.DataDir;
        _loading = false;
    }

    private void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var lang = (LanguageBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? Loc.Indonesian;
        AppServices.Db.SetSetting("Language", lang);
        Loc.SetLanguage(lang);   // MainWindow menerjemahkan ulang semua halaman
    }

    private void Email_Click(object sender, RoutedEventArgs e) => AppInfo.OpenUrl("mailto:" + AppInfo.Email);

    private void Rate_Click(object sender, RoutedEventArgs e) =>
        new RatingWindow { Owner = Window.GetWindow(this) }.ShowDialog();

    private void Saweria_Click(object sender, RoutedEventArgs e) =>
        new SupportWindow { Owner = Window.GetWindow(this) }.ShowDialog();

    private void AutoUpdate_Click(object sender, RoutedEventArgs e) =>
        AppServices.Db.SetSettingBool("AutoCheckUpdate", AutoUpdateBox.IsChecked == true);

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        CheckUpdateButton.IsEnabled = false;
        UpdateStatus.Text = Loc.T("Memeriksa…");
        try
        {
            var info = await UpdateService.CheckAsync();
            if (info == null)
            {
                UpdateStatus.Text = Loc.T("Sudah versi terbaru (") + AppInfo.VersionText + ").";
            }
            else
            {
                UpdateStatus.Text = Loc.T("Versi ") + info.Version.ToString(3) + Loc.T(" tersedia.");
                ((App)Application.Current).ShowUpdateDialog(info);
            }
        }
        catch (Exception ex)
        {
            UpdateStatus.Text = Loc.T("Tidak dapat memeriksa update (") + ex.Message + ")";
        }
        finally
        {
            CheckUpdateButton.IsEnabled = true;
        }
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var theme = (ThemeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Dark";
        ThemeService.Apply(theme);
        AppServices.Db.SetSetting("Theme", theme);
    }

    private void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (AutoStartBox.IsChecked == true) StartupService.Enable();
            else StartupService.Disable();
            AppServices.Db.SetSettingBool("AutoStart", AutoStartBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            AutoStartBox.IsChecked = StartupService.IsEnabled();
            Loc.Msg("Gagal mengubah pengaturan startup:\n" + ex.Message, "BELLin", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Minimized_Click(object sender, RoutedEventArgs e) =>
        AppServices.Db.SetSettingBool("StartMinimized", MinimizedBox.IsChecked == true);

    private void Policy_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        AppServices.Db.SetSetting("MissedPolicy", (PolicyBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Grace");
        AppServices.Engine.Reload();
    }

    private void Grace_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(GraceBox.Text, out var n) || n < 0 || n > 720) n = 2;
        GraceBox.Text = n.ToString();
        AppServices.Db.SetSetting("MissedGraceMinutes", n.ToString());
        AppServices.Engine.Reload();
    }

    private void Retention_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(RetentionBox.Text, out var n) || n < 1 || n > 3650) n = 90;
        RetentionBox.Text = n.ToString();
        AppServices.Db.SetSetting("LogRetentionDays", n.ToString());
    }

    private void Device_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || DeviceBox.SelectedItem is not string name) return;
        var value = name == DefaultDevice ? "" : name;
        AppServices.Db.SetSetting("AudioDevice", value);
        AppServices.Player.AudioDevice = value;
    }

    // ------------------------------------------------------------------ backup / restore
    private void Backup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = Loc.T("Simpan backup BELLin"),
            Filter = "BELLin backup|*.zip",
            FileName = "BELLin-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            BackupService.CreateBackup(AppServices.Db, dlg.FileName);
            Loc.Msg("Backup berhasil disimpan:\n" + dlg.FileName, "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Loc.Msg("Backup gagal:\n" + ex.Message, "BELLin", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = Loc.T("Pilih file backup BELLin"), Filter = "BELLin backup|*.zip" };
        if (dlg.ShowDialog() != true) return;

        if (Loc.Msg("Semua jadwal dan pengaturan saat ini akan diganti dengan isi backup.\n" +
                            "Backup otomatis kondisi saat ini disimpan di folder Backups.\n\nLanjutkan restore?",
                "Restore", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            AppServices.Player.StopAll("restore");
            BackupService.Restore(AppServices.Db, dlg.FileName);
            AppServices.Engine.AfterRestore();
            AppServices.ApplySettings();
            AppServices.RaiseDataRestored();
            OnShown();
            Loc.Msg("Restore berhasil.", "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Loc.Msg("Restore gagal:\n" + ex.Message, "BELLin", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + AppPaths.DataDir + "\"") { UseShellExecute = true }); }
        catch (Exception ex) { Loc.Msg(ex.Message, "BELLin"); }
    }
}
