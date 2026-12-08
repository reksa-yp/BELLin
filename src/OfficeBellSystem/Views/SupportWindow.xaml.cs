using System.Windows;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

/// <summary>Popup "Aplikasi ini gratis" dengan QR Saweria, tampil saat BELLin dibuka manual.</summary>
public partial class SupportWindow : Window
{
    public SupportWindow()
    {
        InitializeComponent();
        Loc.Apply(this);
    }

    private void Saweria_Click(object sender, RoutedEventArgs e) => AppInfo.OpenUrl(AppInfo.SaweriaUrl);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
