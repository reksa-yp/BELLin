using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using OfficeBellSystem.Services;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using Path = System.Windows.Shapes.Path;

namespace OfficeBellSystem.Views;

/// <summary>Popup rating. Tampil tiap 3 hari sampai PC ini menilai, atau kapan saja dari Pengaturan, Tentang.</summary>
public partial class RatingWindow : Window
{
    private static readonly Geometry Star = Geometry.Parse("M12,1.8 L15.1,8.4 22.2,9.3 17,14.3 18.3,21.5 12,18 5.7,21.5 7,14.3 1.8,9.3 8.9,8.4 Z");
    private int _stars;

    public RatingWindow()
    {
        InitializeComponent();
        for (int n = 1; n <= 5; n++)
        {
            int value = n;
            var b = new Button
            {
                Width = 48, Height = 48, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand,
                Content = new Path { Data = Star, Width = 34, Height = 34, Stretch = Stretch.Uniform }
            };
            AutomationProperties.SetName(b, string.Format(Loc.T("{0} dari 5 bintang"), n));
            b.Click += (_, _) => { _stars = value; Paint(); };
            Stars.Children.Add(b);
        }
        Paint();
        Loc.Apply(this);
        if (RatingService.IsRated) ShowRated("PC ini sudah memberi rating. Terima kasih!");
        else RatingService.Later();
    }

    private void Paint()
    {
        for (int i = 0; i < Stars.Children.Count; i++)
        {
            var p = (Path)((Button)Stars.Children[i]).Content;
            if (i < _stars) { p.Fill = new SolidColorBrush(Color.FromRgb(0xF2, 0xA9, 0x1B)); p.Opacity = 1; }
            else { p.SetResourceReference(Shape.FillProperty, "SubtleTextBrush"); p.Opacity = 0.35; }
        }
    }

    private void Say(string text) => StatusText.Text = Loc.T(text);

    private void ShowRated(string text)
    {
        FormPanel.Visibility = IntroText.Visibility = SendButton.Visibility = Visibility.Collapsed;
        LaterButton.Content = Loc.T("Tutup");
        Say(text);
    }

    private void Anon_Click(object sender, RoutedEventArgs e) => NameBox.IsEnabled = AnonBox.IsChecked != true;

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        bool anon = AnonBox.IsChecked == true;
        if (_stars == 0) { Say("Pilih jumlah bintang dulu."); return; }
        if (!anon && NameBox.Text.Trim().Length == 0) { Say("Isi nama, atau pilih kirim sebagai anonim."); NameBox.Focus(); return; }
        SendButton.IsEnabled = false;
        Say("Mengirim…");
        var why = await RatingService.SendAsync(_stars, NameBox.Text, anon, ReviewBox.Text);
        SendButton.IsEnabled = true;
        switch (why)
        {
            case "ok": ShowRated("Terima kasih! Rating Anda sudah tampil di situs ASKER."); break;
            case "sudah": ShowRated("PC ini sudah memberi rating. Terima kasih!"); break;
            case "link": Say("Ulasan tidak boleh memuat link."); break;
            case "nama": Say("Nama ini tidak bisa dipakai. Ganti nama, atau pilih anonim."); break;
            case "terlalu sering": Say("Terlalu banyak rating dari jaringan ini. Coba lagi satu jam lagi."); break;
            default: Say("Belum terkirim. Cek koneksi internet, lalu coba lagi."); break;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
