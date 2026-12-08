using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

/// <summary>Popup pemberitahuan update: catatan rilis, unduh langsung, pasang otomatis.</summary>
public partial class UpdateWindow : Window
{
    private readonly UpdateInfo _info;
    private CancellationTokenSource? _cts;
    private bool _busy;

    public UpdateWindow(UpdateInfo info)
    {
        InitializeComponent();
        _info = info;

        VersionText.Text = "Versi " + AppInfo.VersionText + "  →  " + info.Version.ToString(3) +
                           (info.Size > 0 ? "   ·   " + (info.Size / 1048576.0).ToString("0.0") + " MB" : "");
        NotesText.Text = string.IsNullOrWhiteSpace(info.Notes) ? "Perbaikan dan peningkatan." : info.Notes;

        if (!CanInstall)
        {
            DownloadButton.Content = "Buka Halaman Unduhan";
            StatusText.Text = AppPaths.IsPortable
                ? "Mode portable: unduh BELLin-Portable.zip dari halaman rilis, lalu timpa folder aplikasi."
                : "File installer tidak ditemukan pada rilis ini. Buka halaman unduhan.";
        }
        else
        {
            StatusText.Text = "Aplikasi akan ditutup sebentar untuk memasang update. Jadwal dan pengaturan Anda tetap aman.";
        }
    }

    private bool CanInstall => !AppPaths.IsPortable && !string.IsNullOrEmpty(_info.DownloadUrl);

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;

        if (!CanInstall)
        {
            AppInfo.OpenUrl(_info.PageUrl);
            Close();
            return;
        }

        _busy = true;
        SetButtons(false);
        Progress.Value = 0;
        Progress.Visibility = Visibility.Visible;
        StatusText.Text = "Mengunduh…";
        _cts = new CancellationTokenSource();

        try
        {
            var progress = new Progress<double>(p =>
            {
                Progress.Value = p * 100;
                StatusText.Text = "Mengunduh… " + (int)(p * 100) + "%";
            });
            var file = await UpdateService.DownloadAsync(_info, progress, _cts.Token);

            StatusText.Text = "Selesai. Menjalankan installer…";
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            AppServices.Engine.NotifySystemEvent("Memasang update ke versi " + _info.Version.ToString(3) + ".");
            ((App)Application.Current).ExitForUpdate();
        }
        catch (OperationCanceledException)
        {
            // jendela ditutup saat mengunduh
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("Update download: " + ex);
            if (IsVisible)
            {
                MessageBox.Show(this, "Gagal mengunduh atau menjalankan update:\n" + ex.Message +
                                "\n\nAnda bisa mengunduhnya manual dari halaman rilis.", "BELLin",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                Progress.Visibility = Visibility.Collapsed;
                StatusText.Text = "Gagal. Coba lagi, atau unduh manual dari halaman rilis.";
                DownloadButton.Content = "Coba Lagi";
            }
        }
        finally
        {
            _busy = false;
            if (IsVisible) SetButtons(true);
        }
    }

    private void SetButtons(bool enabled)
    {
        DownloadButton.IsEnabled = enabled;
        LaterButton.IsEnabled = enabled;
        SkipButton.IsEnabled = enabled;
    }

    private void Later_Click(object sender, RoutedEventArgs e) => Close();

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        try { AppServices.Db.SetSetting("SkippedVersion", _info.Version.ToString(3)); } catch { }
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        try { _cts?.Cancel(); } catch { }
        base.OnClosed(e);
    }
}
