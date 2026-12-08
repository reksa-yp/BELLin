using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

    private void Reload()
    {
        Grid.ItemsSource = AppServices.Db.GetGroups();
        UpdateButton();
    }

    private void UpdateButton()
    {
        int n = Grid.SelectedItems.Count;
        DeleteButton.Content = n > 1 ? "Hapus Terpilih (" + n + ")" : "Hapus Terpilih";
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButton();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        Grid.Focus();
        Grid.SelectAll();
    }

    private void Grid_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && Grid.SelectedItems.Count > 0) { Delete_Click(sender, e); e.Handled = true; }
    }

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
        if (Grid.SelectedItems.Count > 1) { Info("Pilih satu grup saja untuk diganti namanya."); return; }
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
        var picked = Grid.SelectedItems.Cast<BellGroup>().ToList();
        if (picked.Count == 0) { Info("Pilih grup yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua."); return; }

        int schedules = picked.Sum(x => x.ScheduleCount);
        string msg;
        if (picked.Count == 1)
            msg = schedules > 0
                ? "Grup \"" + picked[0].Name + "\" berisi " + schedules + " jadwal. Jadwal tidak dihapus, hanya dilepas dari grup.\n\nHapus grup?"
                : "Hapus grup \"" + picked[0].Name + "\"?";
        else
        {
            msg = "Hapus " + picked.Count + " grup terpilih?\n\n" + string.Join("\n", picked.Take(8).Select(x => "• " + x.Name));
            if (picked.Count > 8) msg += "\n… dan " + (picked.Count - 8) + " lainnya";
            if (schedules > 0) msg += "\n\nTotal " + schedules + " jadwal di grup ini tidak dihapus, hanya dilepas dari grup.";
        }
        if (MessageBox.Show(msg, "Hapus Grup", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        AppServices.Db.DeleteGroups(picked.Select(x => x.Id));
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
