using System.Windows;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public enum WelcomeChoice { Skip, Tour, Guide }

/// <summary>Tawaran tur, tampil sekali saat BELLin pertama dibuka (atau pertama kali setelah update yang membawa panduan).</summary>
public partial class WelcomeWindow : Window
{
    public WelcomeChoice Choice { get; private set; } = WelcomeChoice.Skip;

    public WelcomeWindow()
    {
        InitializeComponent();
        Loc.Apply(this);
    }

    private void Tour_Click(object sender, RoutedEventArgs e) { Choice = WelcomeChoice.Tour; Close(); }
    private void Guide_Click(object sender, RoutedEventArgs e) { Choice = WelcomeChoice.Guide; Close(); }
}
