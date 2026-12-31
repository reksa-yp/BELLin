using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class SchedulesPage : UserControl, IPage
{
    private sealed class FilterItem
    {
        public string Label { get; init; } = "";
        public int? GroupId { get; init; }
        public bool NoGroup { get; init; }
        public bool All { get; init; }
        public override string ToString() => Label;
    }

    private List<Schedule> _all = new();
    private bool _loading;

    public SchedulesPage()
    {
        InitializeComponent();
        AppServices.Player.PreviewStep += (no, total, name) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_testing) TestStatus.Text = "♪ " + (total > 1 ? no + "/" + total + "  " : "") + name;
        }));
        AppServices.Player.PlaybackChanged += () => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (AppServices.Player.IsPreviewing) return;
            _testing = false;
            TestStatus.Text = "";
        }));
    }

    private bool _testing;

    public void OnShown() => Reload();

    private Schedule? Selected => Grid.SelectedItem as Schedule;

    private void Reload()
    {
        _loading = true;
        try
        {
            var prev = GroupFilter.SelectedItem as FilterItem;
            var items = new List<FilterItem> { new() { Label = Loc.T("Semua grup"), All = true } };
            items.AddRange(AppServices.Db.GetGroups().Select(g => new FilterItem { Label = g.Name, GroupId = g.Id }));
            items.Add(new FilterItem { Label = Loc.T("Tanpa grup"), NoGroup = true });
            GroupFilter.ItemsSource = items;
            GroupFilter.SelectedItem = items.FirstOrDefault(i =>
                prev != null && i.All == prev.All && i.NoGroup == prev.NoGroup && i.GroupId == prev.GroupId) ?? items[0];

            _all = AppServices.Db.GetSchedules();
        }
        finally { _loading = false; }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var f = GroupFilter.SelectedItem as FilterItem;
        IEnumerable<Schedule> q = _all;
        if (f != null && !f.All)
            q = f.NoGroup ? q.Where(s => !s.GroupId.HasValue) : q.Where(s => s.GroupId == f.GroupId);
        var list = q.ToList();
        Grid.ItemsSource = list;
        UpdateCount();
    }

    private void UpdateCount()
    {
        var shown = Grid.Items.Count;
        var picked = Grid.SelectedItems.Count;
        CountText.Text = shown + Loc.T(" jadwal · ") + _all.Count(x => x.Enabled) + Loc.T(" aktif (semua grup)") + (picked > 0 ? " · " + picked + Loc.T(" dipilih") : "");
        DeleteButton.Content = Loc.T(picked > 1 ? "Hapus Terpilih (" + picked + ")" : "Hapus Terpilih");
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateCount();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        Grid.Focus();
        Grid.SelectAll();
    }

    private void Grid_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && Grid.SelectedItems.Count > 0) { Delete_Click(sender, e); e.Handled = true; }
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) ApplyFilter();
    }

    private void AfterChange()
    {
        AppServices.Engine.Reload();
        Reload();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ScheduleEditWindow(null) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) AfterChange();
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => EditSelected();

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindAncestor<CheckBox>(d) != null) return;
        if (FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject) != null) EditSelected();
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t) return t;
            d = System.Windows.Media.VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    private void EditSelected()
    {
        if (Grid.SelectedItems.Count > 1) { Info("Pilih satu jadwal saja untuk diubah."); return; }
        var s = Selected;
        if (s == null) { Info("Pilih jadwal yang ingin diubah."); return; }
        var dlg = new ScheduleEditWindow(s.Clone()) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true) AfterChange();
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        var picked = Grid.SelectedItems.Cast<Schedule>().ToList();
        if (picked.Count == 0) { Info("Pilih jadwal yang ingin diduplikat."); return; }
        foreach (var s in picked)
        {
            var copy = s.Clone();
            copy.Id = 0;
            copy.Name = s.Name + " (salinan)";
            AppServices.Db.SaveSchedule(copy);
        }
        AfterChange();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var picked = Grid.SelectedItems.Cast<Schedule>().ToList();
        if (picked.Count == 0) { Info("Pilih jadwal yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua."); return; }

        string msg;
        if (picked.Count == 1)
            msg = "Hapus jadwal \"" + picked[0].Name + "\" (" + picked[0].TimeText + ")?";
        else
        {
            var preview = string.Join("\n", picked.Take(8).Select(x => "• " + x.TimeText + "  " + x.Name));
            if (picked.Count > 8) preview += "\n… dan " + (picked.Count - 8) + " lainnya";
            msg = "Hapus " + picked.Count + " jadwal terpilih?\n\n" + preview + "\n\nTindakan ini tidak dapat dibatalkan.";
        }
        var r = Loc.Msg(msg, "Hapus Jadwal", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;

        AppServices.Db.DeleteSchedules(picked.Select(x => x.Id));
        AppServices.LogUserAction(picked.Count + " jadwal dihapus oleh pengguna.");
        AfterChange();
    }

    private void Enabled_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.DataContext is Schedule s)
        {
            s.Enabled = cb.IsChecked == true;
            AppServices.Db.SetScheduleEnabled(s.Id, s.Enabled);
            AppServices.Engine.Reload();
            UpdateCount();
        }
    }

    private void Test_Click(object sender, RoutedEventArgs e)
    {
        var s = Selected;
        if (s == null) { Info("Pilih jadwal yang ingin dicoba suaranya."); return; }
        var sounds = AppServices.Db.GetSounds().ToDictionary(x => x.Id);
        // Semua suara jadwal diputar berurutan, sama seperti saat bel berbunyi.
        var list = s.SoundIds.Where(sounds.ContainsKey).Select(id => new BellSound(sounds[id].Name, sounds[id].DisplayPath)).ToList();
        if (list.Count == 0) { Info("Jadwal ini belum memiliki suara."); return; }

        AppServices.Player.PreviewFailed -= OnPreviewFailed;
        AppServices.Player.PreviewFailed += OnPreviewFailed;
        _testing = true;
        AppServices.Player.PreviewSequence(list, s.Volume, s.DurationSeconds, s.GapSeconds);
    }

    private void StopTest_Click(object sender, RoutedEventArgs e) => AppServices.Player.StopPreview();

    private void OnPreviewFailed(string message)
    {
        Dispatcher.BeginInvoke(new Action(() =>
            Loc.Msg("Gagal memutar audio:\n" + message, "BELLin", MessageBoxButton.OK, MessageBoxImage.Warning)));
    }

    private static void Info(string text) =>
        Loc.Msg(text, "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
}
