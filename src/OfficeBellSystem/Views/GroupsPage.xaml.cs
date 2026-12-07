using System.Windows;
using System.Windows.Controls;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class GroupsPage : UserControl, IPage
{
    public GroupsPage()
    {
        InitializeComponent();
    }

    public void OnShown() => Reload();

    private BellGroup? Selected => Grid.SelectedItem as BellGroup;

    private void Reload() => Grid.ItemsSource = AppServices.Db.GetGroups();

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var name = InputDialog.Ask(Window.GetWindow(this), "Grup Baru", "Nama grup, contoh: Shift 2");
        if (name == null) return;
        AppServices.Db.AddGroup(name);
        Reload();
        AppServices.Engine.Reload();
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        var g = Selected;
        if (g == null) { Info("Pilih grup yang ingin diganti namanya."); return; }
        var name = InputDialog.Ask(Window.GetWindow(this), "Ganti Nama Grup", "Nama grup:", g.Name);
        if (name == null) return;
        AppServices.Db.RenameGroup(g.Id, name);
        Reload();
        AppServices.Engine.Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var g = Selected;
        if (g == null) { Info("Pilih grup yang ingin dihapus."); return; }
        var msg = g.ScheduleCount > 0
            ? "Grup \"" + g.Name + "\" berisi " + g.ScheduleCount + " jadwal. Jadwal tidak dihapus, hanya dilepas dari grup.\n\nHapus grup?"
            : "Hapus grup \"" + g.Name + "\"?";
        if (MessageBox.Show(msg, "Hapus Grup", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        AppServices.Db.DeleteGroup(g.Id);
        Reload();
        AppServices.Engine.Reload();
    }

    private void Enabled_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.DataContext is BellGroup g)
        {
            g.Enabled = cb.IsChecked == true;
            AppServices.Db.SetGroupEnabled(g.Id, g.Enabled);
            AppServices.Engine.Reload();
            AppServices.Engine.NotifySystemEvent("Grup '" + g.Name + "' " + (g.Enabled ? "diaktifkan" : "dinonaktifkan"));
        }
    }

    private static void Info(string text) =>
        MessageBox.Show(text, "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
}
