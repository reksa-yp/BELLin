using System;
using System.Windows;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

/// <summary>Popup "Aplikasi ini gratis". Tampil saat BELLin dibuka manual sampai donasi dengan kode PC ini terkonfirmasi.</summary>
public partial class SupportWindow : Window
{
    public SupportWindow()
    {
        InitializeComponent();
        CodeText.Text = DonationService.Code;
        Loc.Apply(this);
        if (DonationService.IsDonated)
        {
            StepsPanel.Visibility = DoneButton.Visibility = DonateButton.Visibility = Visibility.Collapsed;
            ThanksText.Visibility = Visibility.Visible;
            LaterButton.Content = Loc.T("Tutup");
        }
        else if (DonationService.IsWaiting) Say("Menunggu donasi Anda…");
        DonationService.Confirmed += OnConfirmed;
        Closed += (_, _) => DonationService.Confirmed -= OnConfirmed;
    }

    private void Say(string text) => StatusText.Text = Loc.T(text);

    private void OnConfirmed() => Close();

    private static bool CopyCode()
    {
        try { Clipboard.SetDataObject(DonationService.Code, true); return true; }
        catch { return false; } // clipboard sedang dipakai aplikasi lain
    }

    private void Copy_Click(object sender, RoutedEventArgs e) =>
        Say(CopyCode() ? "Kode disalin. Tempel di kolom pesan Saweria." : "Kode belum bisa disalin. Ketik kodenya di kolom pesan Saweria.");

    private void Saweria_Click(object sender, RoutedEventArgs e)
    {
        if (!DonationService.IsDonated)
        {
            Say(CopyCode() ? "Kode sudah disalin. Menunggu donasi Anda…" : "Ketik kode di atas di kolom pesan Saweria. Menunggu donasi Anda…");
            DonationService.WaitForDonation();
        }
        AppInfo.OpenUrl(AppInfo.SaweriaUrl);
    }

    private async void Done_Click(object sender, RoutedEventArgs e)
    {
        DoneButton.IsEnabled = false;
        Say("Memeriksa donasi…");
        var ok = await DonationService.CheckAsync();
        DoneButton.IsEnabled = true;
        if (ok == null) Say("Tidak bisa memeriksa donasi. Cek koneksi internet.");
        else if (ok == false) Say("Donasi dengan kode ini belum masuk. Coba lagi sebentar lagi.");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
