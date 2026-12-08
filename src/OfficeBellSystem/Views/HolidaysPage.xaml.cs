using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class HolidaysPage : UserControl, IPage
{
    private Holiday? _editing;
    private bool _suppress;

    public HolidaysPage()
    {
        InitializeComponent();
    }

    public void OnShown()
    {
        ResetForm();
        Reload();
    }

    private void Reload()
    {
        _suppress = true;
        Grid.ItemsSource = AppServices.Db.GetHolidays();
        _suppress = false;
    }

    private void ResetForm()
    {
        _editing = null;
        FromBox.Text = "";
        ToBox.Text = "";
        NameBox.Text = "";
        KindBox.SelectedIndex = 0;
        SaveButton.Content = "＋ Tambah";
        CancelButton.Visibility = Visibility.Collapsed;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress) return;
        int n = Grid.SelectedItems.Count;
        DeleteButton.Content = n > 1 ? "Hapus Terpilih (" + n + ")" : "Hapus Terpilih";
        if (n != 1)
        {
            // Beberapa baris terpilih: formulir ubah dikosongkan agar tidak salah menyimpan ke satu baris.
            if (n > 1) ResetForm();
            return;
        }
        if (Grid.SelectedItem is not Holiday h) return;
        _editing = h;
        FromBox.Text = DateInput.FormatDate(h.DateFrom);
        ToBox.Text = h.DateTo.Date == h.DateFrom.Date ? "" : DateInput.FormatDate(h.DateTo);
        NameBox.Text = h.Name;
        KindBox.SelectedIndex = h.Kind == "Libur Perusahaan" ? 1 : h.Kind == "Hari Khusus" ? 2 : 0;
        SaveButton.Content = "💾 Simpan Perubahan";
        CancelButton.Visibility = Visibility.Visible;
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        Grid.Focus();
        Grid.SelectAll();
    }

    private void Grid_KeyDown(object sender, KeyEventArgs e)
    {
        // Jangan mencuri tombol Delete saat mengetik di kolom isian.
        if (e.Key == Key.Delete && Grid.SelectedItems.Count > 0 && e.OriginalSource is not TextBox)
        {
            Delete_Click(sender, e);
            e.Handled = true;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!DateInput.TryParseDate(FromBox.Text, out var from))
        {
            Warn("Tanggal mulai tidak valid. Gunakan format dd/MM/yyyy, contoh 17/08/2026.");
            return;
        }
        var to = from;
        if (ToBox.Text.Trim().Length > 0)
        {
            if (!DateInput.TryParseDate(ToBox.Text, out to)) { Warn("Tanggal akhir tidak valid. Gunakan dd/MM/yyyy."); return; }
            if (to < from) { Warn("Tanggal akhir tidak boleh sebelum tanggal mulai."); return; }
        }
        var name = NameBox.Text.Trim();
        if (name.Length == 0) { Warn("Nama libur wajib diisi."); return; }

        var h = _editing ?? new Holiday();
        h.DateFrom = from;
        h.DateTo = to;
        h.Name = name;
        h.Kind = ((ComboBoxItem)KindBox.SelectedItem).Content?.ToString() ?? "Libur Nasional";
        AppServices.Db.SaveHoliday(h);
        AppServices.Engine.Reload();
        ResetForm();
        Reload();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        ResetForm();
        Grid.SelectedItem = null;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var picked = Grid.SelectedItems.Cast<Holiday>().ToList();
        if (picked.Count == 0)
        {
            MessageBox.Show("Pilih baris libur yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua.",
                "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        string msg;
        if (picked.Count == 1)
            msg = "Hapus \"" + picked[0].Name + "\" (" + picked[0].RangeText + ")?";
        else
        {
            msg = "Hapus " + picked.Count + " hari libur terpilih?\n\n" + string.Join("\n", picked.Take(8).Select(x => "• " + x.RangeText + "  " + x.Name));
            if (picked.Count > 8) msg += "\n… dan " + (picked.Count - 8) + " lainnya";
        }
        if (MessageBox.Show(msg, "Hapus Libur", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        AppServices.Db.DeleteHolidays(picked.Select(x => x.Id));
        AppServices.Engine.Reload();
        ResetForm();
        Reload();
    }

    private void Enabled_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.DataContext is Holiday h)
        {
            h.Enabled = cb.IsChecked == true;
            AppServices.Db.SetHolidayEnabled(h.Id, h.Enabled);
            AppServices.Engine.Reload();
        }
    }

    private static void Warn(string text) =>
        MessageBox.Show(text, "BELLin", MessageBoxButton.OK, MessageBoxImage.Warning);
}
