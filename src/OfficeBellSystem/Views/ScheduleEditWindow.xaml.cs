using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class ScheduleEditWindow : Window
{
    private sealed class GroupChoice
    {
        public int? Id { get; init; }
        public string Name { get; init; } = "";
    }

    private readonly Schedule _s;
    private readonly bool _isNew;
    private readonly List<SoundItem> _lib;
    private readonly ObservableCollection<SoundItem> _chosen = new();
    private readonly List<ToggleButton> _dayButtons = new();
    private bool _loaded;

    public ScheduleEditWindow(Schedule? existing)
    {
        InitializeComponent();
        Loc.Apply(this);
        _isNew = existing == null;
        _s = existing ?? new Schedule { Type = ScheduleType.Weekly, DaysMask = 62 };
        HeaderText.Text = Loc.T(_isNew ? "Jadwal Baru" : "Ubah Jadwal");
        Title = Loc.T(_isNew ? "Jadwal Baru" : "Ubah Jadwal");

        foreach (var d in Schedule.DayOrderMonFirst)
        {
            var b = new ToggleButton
            {
                Content = Schedule.DayName(d),
                Tag = d,
                Style = (Style)FindResource("ChipToggle")
            };
            _dayButtons.Add(b);
            DaysPanel.Children.Add(b);
        }

        var groups = new List<GroupChoice> { new() { Id = null, Name = Loc.T("(Tanpa grup)") } };
        groups.AddRange(AppServices.Db.GetGroups().Select(g => new GroupChoice { Id = g.Id, Name = g.Name }));
        GroupBox.ItemsSource = groups;

        _lib = AppServices.Db.GetSounds();
        LibBox.ItemsSource = _lib;
        if (_lib.Count > 0) LibBox.SelectedIndex = 0;
        ChosenList.ItemsSource = _chosen;

        // Isi form
        NameBox.Text = _s.Name;
        TimeBox.Text = _s.TimeText;
        EnabledBox.IsChecked = _s.Enabled;
        GroupBox.SelectedItem = groups.FirstOrDefault(g => g.Id == _s.GroupId) ?? groups[0];
        TypeBox.SelectedIndex = (int)_s.Type;
        foreach (var b in _dayButtons) b.IsChecked = ((_s.DaysMask >> (int)b.Tag) & 1) == 1;
        DateFromBox.Text = _s.DateFrom.HasValue ? DateInput.FormatDate(_s.DateFrom.Value) : "";
        DateToBox.Text = _s.DateTo.HasValue && _s.DateTo != _s.DateFrom ? DateInput.FormatDate(_s.DateTo.Value) : "";
        SpecialBox.IsChecked = _s.IsSpecial;
        ReplaceBox.IsChecked = _s.ReplaceRegular;
        ReplaceBox.IsEnabled = _s.IsSpecial;
        VolSlider.Value = _s.Volume;
        VolText.Text = _s.Volume + "%";
        DurationBox.Text = _s.DurationSeconds.ToString();
        RepeatBox.Text = Math.Max(1, _s.RepeatCount).ToString();
        GapBox.Text = _s.GapSeconds.ToString();
        foreach (var id in _s.SoundIds)
        {
            var snd = _lib.FirstOrDefault(x => x.Id == id);
            if (snd != null) _chosen.Add(snd);
        }

        if (_isNew && _chosen.Count == 0)
        {
            var def = _lib.FirstOrDefault(x => x.FilePath.EndsWith(OfficeBellSystem.Data.Database.DefaultSoundFile, StringComparison.OrdinalIgnoreCase));
            if (def != null) { _chosen.Add(def); LibBox.SelectedItem = def; }
        }

        // Layar kecil: jendela tidak boleh lebih tinggi dari area kerja, supaya tombol Simpan selalu terlihat.
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height - 16));
        AppServices.Player.PreviewStep += OnPreviewStep;
        AppServices.Player.PlaybackChanged += OnPlaybackChanged;

        _loaded = true;
        Type_Changed(null!, null!);
        if (_isNew) NameBox.Focus();
    }

    private void Type_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loaded) return;
        int t = TypeBox.SelectedIndex;
        DaysPanel.Visibility = t == (int)ScheduleType.Weekly ? Visibility.Visible : Visibility.Collapsed;
        DatesPanel.Visibility = t == (int)ScheduleType.Date ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Special_Click(object sender, RoutedEventArgs e)
    {
        bool on = SpecialBox.IsChecked == true;
        ReplaceBox.IsEnabled = on;
        if (!on) ReplaceBox.IsChecked = false;
    }

    private void Vol_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (VolText != null) VolText.Text = (int)Math.Round(VolSlider.Value) + "%";
    }

    // ------------------------------------------------------------------ daftar suara
    private void AddSound_Click(object sender, RoutedEventArgs e)
    {
        if (LibBox.SelectedItem is SoundItem s) _chosen.Add(s);
    }

    private void RemoveSound_Click(object sender, RoutedEventArgs e)
    {
        if (ChosenList.SelectedIndex >= 0) _chosen.RemoveAt(ChosenList.SelectedIndex);
    }

    private void Up_Click(object sender, RoutedEventArgs e) => Move(-1);
    private void Down_Click(object sender, RoutedEventArgs e) => Move(1);

    private void Move(int delta)
    {
        int i = ChosenList.SelectedIndex, j = i + delta;
        if (i < 0 || j < 0 || j >= _chosen.Count) return;
        _chosen.Move(i, j);
        ChosenList.SelectedIndex = j;
    }

    private void Test_Click(object sender, RoutedEventArgs e)
    {
        if (_chosen.Count == 0) { Warn("Tambahkan minimal satu suara terlebih dulu."); return; }
        AppServices.Player.PreviewFailed -= OnPreviewFailed;
        AppServices.Player.PreviewFailed += OnPreviewFailed;
        // Semua suara di daftar diputar berurutan, sama seperti saat bel berbunyi.
        int.TryParse(DurationBox.Text, out var dur);
        int.TryParse(GapBox.Text, out var gap);
        AppServices.Player.PreviewSequence(_chosen.Select(x => new BellSound(x.Name, x.DisplayPath)).ToList(),
            (int)Math.Round(VolSlider.Value), Math.Clamp(dur, 0, 3600), Math.Clamp(gap, 0, 600));
    }

    internal int ChosenCount => _chosen.Count;

    private void OnPreviewStep(int no, int total, string name) => Dispatcher.BeginInvoke(new Action(() =>
        TestStatus.Text = "♪ " + (total > 1 ? no + "/" + total + "  " : "") + name));

    private void OnPlaybackChanged() => Dispatcher.BeginInvoke(new Action(() =>
    {
        if (!AppServices.Player.IsPreviewing) TestStatus.Text = "";
    }));

    private void StopTest_Click(object sender, RoutedEventArgs e) => AppServices.Player.StopPreview();

    private void OnPreviewFailed(string msg) =>
        Dispatcher.BeginInvoke(new Action(() => Warn("Gagal memutar audio:\n" + msg)));

    protected override void OnClosed(EventArgs e)
    {
        AppServices.Player.PreviewFailed -= OnPreviewFailed;
        AppServices.Player.PreviewStep -= OnPreviewStep;
        AppServices.Player.PlaybackChanged -= OnPlaybackChanged;
        AppServices.Player.StopPreview();
        base.OnClosed(e);
    }

    // ------------------------------------------------------------------ simpan
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0) { Warn("Keterangan jadwal wajib diisi."); NameBox.Focus(); return; }
        if (!DateInput.TryParseTime(TimeBox.Text, out var time)) { Warn("Jam tidak valid. Gunakan format HH:mm, contoh 08:00."); TimeBox.Focus(); return; }

        var type = (ScheduleType)Math.Max(0, TypeBox.SelectedIndex);
        int mask = 0;
        DateTime? from = null, to = null;
        if (type == ScheduleType.Weekly)
        {
            foreach (var b in _dayButtons.Where(b => b.IsChecked == true)) mask |= 1 << (int)b.Tag;
            if (mask == 0) { Warn("Pilih minimal satu hari."); return; }
        }
        else if (type == ScheduleType.Daily)
        {
            mask = 127;
        }
        else
        {
            if (!DateInput.TryParseDate(DateFromBox.Text, out var f)) { Warn("Tanggal mulai tidak valid. Gunakan dd/MM/yyyy."); DateFromBox.Focus(); return; }
            from = f;
            if (DateToBox.Text.Trim().Length > 0)
            {
                if (!DateInput.TryParseDate(DateToBox.Text, out var t)) { Warn("Tanggal akhir tidak valid. Gunakan dd/MM/yyyy."); DateToBox.Focus(); return; }
                if (t < f) { Warn("Tanggal akhir tidak boleh sebelum tanggal mulai."); return; }
                to = t;
            }
            else to = f;
            mask = _s.DaysMask;
        }

        if (_chosen.Count == 0) { Warn("Tambahkan minimal satu suara bel."); return; }
        if (!int.TryParse(DurationBox.Text, out var dur) || dur < 0 || dur > 3600) { Warn("Durasi harus 0–3600 detik."); DurationBox.Focus(); return; }
        if (!int.TryParse(RepeatBox.Text, out var rep) || rep < 1 || rep > 50) { Warn("Pengulangan harus 1–50 kali."); RepeatBox.Focus(); return; }
        if (!int.TryParse(GapBox.Text, out var gap) || gap < 0 || gap > 600) { Warn("Jeda harus 0–600 detik."); GapBox.Focus(); return; }

        _s.Name = name;
        _s.TimeOfDay = time;
        _s.Enabled = EnabledBox.IsChecked == true;
        _s.GroupId = (GroupBox.SelectedItem as GroupChoice)?.Id;
        _s.Type = type;
        _s.DaysMask = mask;
        _s.DateFrom = from;
        _s.DateTo = to;
        _s.IsSpecial = SpecialBox.IsChecked == true;
        _s.ReplaceRegular = _s.IsSpecial && ReplaceBox.IsChecked == true;
        _s.Volume = (int)Math.Round(VolSlider.Value);
        _s.DurationSeconds = dur;
        _s.RepeatCount = rep;
        _s.GapSeconds = gap;
        _s.SoundIds = _chosen.Select(x => x.Id).ToList();

        AppServices.Db.SaveSchedule(_s);
        DialogResult = true;
    }

    private void Warn(string text) =>
        Loc.Msg(this, text, "BELLin", MessageBoxButton.OK, MessageBoxImage.Warning);
}
