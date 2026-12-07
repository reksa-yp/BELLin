using System;
using System.Windows;
using System.Windows.Controls;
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
        if (_suppress || Grid.SelectedItem is not Holiday h) return;
        _editing = h;
        FromBox.Text = DateInput.FormatDate(h.DateFrom);
        ToBox.Text = h.DateTo.Date == h.DateFrom.Date ? "" : DateInput.FormatDate(h.DateTo);
        NameBox.Text = h.Name;
        KindBox.SelectedIndex = h.Kind == "Libur Perusahaan" ? 1 : h.Kind == "Hari Khusus" ? 2 : 0;
        SaveButton.Content = "💾 Simpan Perubahan";
        CancelButton.Visibility = Visibility.Visible;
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
        if (Grid.SelectedItem is not Holiday h)
        {
            MessageBox.Show("Pilih baris libur yang ingin dihapus.", "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show("Hapus \"" + h.Name + "\" (" + h.RangeText + ")?", "Hapus Libur",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        AppServices.Db.DeleteHoliday(h.Id);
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
