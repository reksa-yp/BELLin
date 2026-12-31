using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using OfficeBellSystem.Data;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public sealed record Lesson(string Id, string Group, string Title, string Note, Func<List<TourStep>> Steps);
public sealed record SetupItem(string Id, string Title, string Note, Func<bool> Detected, Func<List<TourStep>> Steps, bool DoneWhenFinished);

/// <summary>Isi panduan interaktif: tur singkat, langkah memulai, dan latihan dengan data contoh.</summary>
public static class Guides
{
    private static string L(string id, string en) => Loc.IsEnglish ? en : id;
    private static MainWindow Main => (MainWindow)Application.Current.MainWindow;
    private static SchedulesPage Sch => Main.Page<SchedulesPage>();
    private static SoundsPage Snd => Main.Page<SoundsPage>();
    private static GroupsPage Grp => Main.Page<GroupsPage>();
    private static HolidaysPage Hol => Main.Page<HolidaysPage>();
    private static DashboardPage Dash => Main.Page<DashboardPage>();
    private static SettingsPage Set => Main.Page<SettingsPage>();
    private static ScheduleEditWindow? Edit => Application.Current.Windows.OfType<ScheduleEditWindow>().LastOrDefault(w => w.IsVisible);
    private static InputDialog? Input => Application.Current.Windows.OfType<InputDialog>().LastOrDefault(w => w.IsVisible);

    // ------------------------------------------------------------------ status tersimpan
    private static HashSet<string> Read(string key) =>
        new(AppServices.RealDb.GetSetting(key, "").Split(',', StringSplitOptions.RemoveEmptyEntries));

    private static void Mark(string key, string id)
    {
        var s = Read(key);
        if (s.Add(id)) AppServices.RealDb.SetSetting(key, string.Join(",", s));
    }

    public static bool IsLessonDone(string id) => Read("GuideLessons").Contains(id);
    public static bool IsSetupDone(SetupItem i) => Read("GuideSetup").Contains(i.Id) || i.Detected();
    public static void SkipSetup(SetupItem i) => Mark("GuideSetup", i.Id);

    public static void StartTour() => Tour.Start(L("Tur BELLin", "BELLin tour"), TourSteps(), false);
    public static void StartLesson(Lesson l) =>
        Tour.Start(l.Title, l.Steps(), true, ok => { if (ok) Mark("GuideLessons", l.Id); });
    public static void StartSetup(SetupItem i) =>
        Tour.Start(i.Title, i.Steps(), false, ok => { if (ok && i.DoneWhenFinished) Mark("GuideSetup", i.Id); });

    // ------------------------------------------------------------------ pembantu
    private static TourStep Look(Func<FrameworkElement?>? target, string text, string? page = null, Type? window = null) =>
        new() { Text = text, Target = target, Page = page, Window = window ?? typeof(MainWindow) };

    private static TourStep Click(Func<FrameworkElement?> target, string text, Func<bool> done, string? page = null, Type? window = null, Action? enter = null) =>
        new() { Mode = StepMode.Click, Text = text, Target = target, Done = done, Page = page, Window = window ?? typeof(MainWindow), Enter = enter };

    private static TourStep Fill(Func<FrameworkElement?> target, string text, Action example, Func<bool>? done = null, string? page = null, Type? window = null) =>
        new() { Mode = StepMode.Fill, Text = text, Target = target, Example = example, Done = done, Page = page, Window = window ?? typeof(MainWindow) };

    private static T? Child<T>(DependencyObject? o) where T : DependencyObject
    {
        if (o == null) return null;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var c = VisualTreeHelper.GetChild(o, i);
            if (c is T t) return t;
            if (Child<T>(c) is { } deep) return deep;
        }
        return null;
    }

    private static DataGridRow? Row<T>(DataGrid grid, Func<T, bool> match) where T : class
    {
        var item = grid.Items.OfType<T>().FirstOrDefault(match);
        if (item == null) return null;
        if (grid.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row) return row;
        grid.ScrollIntoView(item);
        return grid.ItemContainerGenerator.ContainerFromItem(item) as DataGridRow;
    }

    private static readonly Type EditW = typeof(ScheduleEditWindow), InputW = typeof(InputDialog);
    private static string Closing => L("Selesai. Tadi hanya data contoh, jadwal asli Anda tidak berubah.",
                                       "Done. That was sample data only; your real schedules are unchanged.");

    private static void PickSound(string file)
    {
        if (Edit is { } w) w.LibBox.SelectedItem = w.LibBox.Items.OfType<SoundItem>().FirstOrDefault(x => x.FilePath.EndsWith(file));
    }

    // ------------------------------------------------------------------ tur
    private static List<TourStep> TourSteps() => new()
    {
        Look(() => Main.StatusCard, L("Lihat ini dulu setiap kali membuka BELLin. **RUNNING** berarti bel otomatis aktif. Kalau PAUSED atau STOPPED, bel tidak berbunyi.",
            "Check this first whenever you open BELLin. **RUNNING** means automatic bells are active. PAUSED or STOPPED means no bell will ring."), "NavDashboard"),
        Look(() => Dash.NextCard, L("Bel berikutnya dan hitung mundurnya.", "The next bell and its countdown.")),
        Look(() => Dash.ControlButtons, L("**Pause** menghentikan bel sementara, lalu **Resume** melanjutkannya. **Stop** mematikan bel sampai Anda menekan Play.",
            "**Pause** silences the bells for a while and **Resume** continues. **Stop** turns them off until you press Play.")),
        Look(() => Dash.VolumeSlider, L("Volume utama untuk semua bel.", "Main volume for every bell.")),
        Look(() => Dash.PlanCard, L("Semua bel hari ini, lengkap dengan statusnya: sudah berbunyi, menunggu, atau dilewati beserta alasannya.",
            "Every bell for today with its status: rung, waiting, or skipped and why.")),
        Look(() => Sch.AddButton, L("Di **Jadwal Bel** Anda menambah jadwal. Untuk mengubah, klik dua kali pada barisnya.",
            "Add schedules under **Bell Schedule**. To change one, double-click its row."), "NavSchedules"),
        Look(() => Snd.AddButton, L("Punya rekaman atau lagu sendiri? Tambahkan di **Audio / Suara**, lalu pilih di jadwal.",
            "Have your own recording or song? Add it under **Audio / Sounds**, then pick it in a schedule."), "NavSounds"),
        Look(() => Grp.AddButton, L("**Grup / Shift** mengelompokkan jadwal. Satu grup bisa dimatikan sekaligus.",
            "**Groups / Shifts** organize schedules. A whole group can be turned off at once."), "NavGroups"),
        Look(() => Hol.FormCard, L("Daftarkan tanggal libur di sini supaya bel tidak berbunyi pada hari itu.",
            "Register holidays here so the bells stay silent on those days."), "NavHolidays"),
        Look(() => Set.AutoStartBox, L("Biarkan ini tercentang supaya BELLin langsung berjalan setiap kali PC dinyalakan.",
            "Keep this checked so BELLin starts whenever the PC is turned on."), "NavSettings"),
        Look(null, L("Tombol **X** tidak mematikan BELLin. Aplikasi pindah ke ikon kecil di dekat jam Windows dan bel tetap berbunyi.",
            "The **X** button does not quit BELLin. It moves to a small icon near the Windows clock and the bells keep ringing.")),
        Look(() => Main.NavGuide, L("Tur ini dan latihannya selalu bisa dibuka lagi dari menu **Panduan**.",
            "You can reopen this tour and the exercises any time from the **Guide** menu."), "NavGuide"),
    };

    // ------------------------------------------------------------------ langkah memulai (memakai data asli)
    public static List<SetupItem> Setup() => new()
    {
        new("speaker", L("Pastikan speaker berbunyi", "Make sure the speaker works"), L("Putar satu suara dan dengarkan di lokasi speaker", "Play one sound and listen where the speaker is"),
            () => false, SpeakerSteps, true),
        new("jadwal", L("Sesuaikan jadwal dengan jam kerja Anda", "Match the schedule to your working hours"), L("Jadwal bawaan hanya contoh, Senin sampai Jumat", "The built-in schedule is only a Monday to Friday sample"),
            ScheduleChanged, () => new()
            {
                Look(() => Sch.Grid, L("Ini jadwal yang sedang dipakai. Klik dua kali pada baris yang jamnya perlu diubah.",
                    "This is the schedule in use. Double-click any row whose time needs changing."), "NavSchedules"),
                Look(() => Sch.DeleteButton, L("Jadwal yang tidak diperlukan bisa dipilih lalu dihapus. Tahan **Ctrl** untuk memilih beberapa.",
                    "Select schedules you don't need and delete them. Hold **Ctrl** to select several.")),
                Look(() => Sch.AddButton, L("Jam yang belum ada ditambahkan di sini. Tekan Selesai, lalu buka **Jadwal Bel** untuk mengerjakannya.",
                    "Add missing times here. Press Finish, then open **Bell Schedule** to do it.")),
            }, false),
        new("libur", L("Daftarkan hari libur", "Register holidays"), L("Supaya bel tidak berbunyi saat kantor kosong", "So the bells stay silent when the office is empty"),
            () => AppServices.RealDb.GetHolidays().Count > 0, () => new()
            {
                Look(() => Hol.FormCard, L("Isi tanggal dan nama liburnya, lalu tekan **Tambah**. Libur beberapa hari cukup diisi sekali dengan kolom Sampai.",
                    "Enter the date and name, then press **Add**. For several days in a row, fill in the To field once."), "NavHolidays"),
            }, false),
        new("autostart", L("Nyalakan otomatis bersama Windows", "Start automatically with Windows"), L("Bel tetap berjalan setelah PC dimatikan dan dinyalakan lagi", "Bells keep working after the PC is restarted"),
            StartupService.IsEnabled, () => new()
            {
                Click(() => Set.AutoStartBox, L("Centang pilihan ini.", "Check this option."), StartupService.IsEnabled, "NavSettings"),
                Look(() => Set.AutoStartBox, L("Beres. BELLin akan berjalan sendiri setelah Anda login ke Windows.", "Done. BELLin will start by itself after you sign in to Windows.")),
            }, true),
    };

    private static bool ScheduleChanged()
    {
        var s = AppServices.RealDb.GetSchedules();
        return s.Count != Database.SampleSchedules.Length || s.Any(x => !Database.SampleSchedules.Contains((x.TimeText, x.Name)));
    }

    private static List<TourStep> SpeakerSteps()
    {
        int n = 0;
        return new()
        {
            Click(() => Row<SoundItem>(Snd.Grid, x => x.IsBuiltIn), L("Klik satu suara.", "Click a sound."), () => Snd.Grid.SelectedItems.Count == 1, "NavSounds"),
            Click(() => Snd.PlayButton, L("Tekan **Putar**.", "Press **Play**."), () => AppServices.Player.PreviewCount > n, enter: () => n = AppServices.Player.PreviewCount),
            Look(() => Snd.StopButton, L("Terdengar jelas di area kerja? Kalau pelan, naikkan volume di Dashboard. Kalau tidak ada suara sama sekali, pilih speakernya di **Pengaturan**, bagian Perangkat audio.",
                "Can you hear it clearly in the work area? If it's quiet, raise the volume on the Dashboard. If there's no sound at all, choose the speaker under **Settings**, Audio device.")),
        };
    }

    // ------------------------------------------------------------------ latihan (memakai data contoh)
    public static List<Lesson> Lessons()
    {
        string g1 = L("Jadwal", "Schedules"), g2 = L("Suara, shift, dan libur", "Sounds, shifts, and holidays");
        return new()
        {
            new("buat", g1, L("Membuat jadwal bel", "Create a bell schedule"), L("Jam, hari, dan dua suara yang diputar berurutan", "Time, days, and two sounds played in order"), CreateSteps),
            new("ubah", g1, L("Mengubah jam bel", "Change a bell time"), L("Jam istirahat bergeser? Ubah di sini", "Break time moved? Change it here"), ChangeSteps),
            new("matikan", g1, L("Mematikan satu bel", "Turn off one bell"), L("Tanpa menghapus jadwalnya", "Without deleting the schedule"), ToggleSteps),
            new("khusus", g1, L("Jadwal khusus satu hari", "Special schedule for one day"), L("Misalnya pulang cepat, menggantikan jadwal biasa", "For example an early finish that replaces the regular schedule"), SpecialSteps),
            new("suara", g2, L("Memutar dan mengganti nama suara", "Play and rename a sound"), L("Termasuk cara memakai file audio sendiri", "Including how to use your own audio file"), SoundSteps),
            new("shift", g2, L("Membuat shift", "Create a shift"), L("Lalu mematikan semua belnya sekaligus", "Then turn off all its bells at once"), GroupSteps),
            new("libur", g2, L("Menambah hari libur", "Add a holiday"), L("Bel diam pada tanggal itu", "The bells stay silent on that date"), HolidaySteps),
        };
    }

    private static List<TourStep> CreateSteps()
    {
        int rows = 0, sounds = 0, plays = 0;
        return new()
        {
            Click(() => Sch.AddButton, L("Tekan **Tambah Jadwal**.", "Press **Add Schedule**."), () => Edit != null, "NavSchedules", enter: () => rows = Sch.Grid.Items.Count),
            Fill(() => Edit?.NameBox, L("Ketik keterangannya, misalnya Senam pagi.", "Type a description, for example Morning exercise."), () => Edit!.NameBox.Text = L("Senam pagi", "Morning exercise"), window: EditW),
            Fill(() => Edit?.TimeBox, L("Isi jamnya dengan format 24 jam, misalnya 07:30.", "Enter the time in 24-hour format, for example 07:30."), () => Edit!.TimeBox.Text = "07:30",
                () => Edit != null && DateInput.TryParseTime(Edit.TimeBox.Text, out _), window: EditW),
            Look(() => Edit?.DaysPanel, L("Hari yang berwarna berarti belnya berbunyi pada hari itu. Klik harinya untuk menyalakan atau mematikan.",
                "Highlighted days are the days the bell rings. Click a day to turn it on or off."), window: EditW),
            Fill(() => Edit?.LibBox, L("Bel Sekolah sudah terpasang. Sekarang pilih suara kedua, misalnya **Ding Dong**.", "School Bell is already set. Now choose a second sound, for example **Ding Dong**."),
                () => PickSound("ding_dong.wav"), () => Edit?.LibBox.SelectedItem is SoundItem s && !s.FilePath.EndsWith(Database.DefaultSoundFile), window: EditW),
            Click(() => Edit?.AddSoundButton, L("Tekan **Tambah** untuk memasukkannya ke daftar.", "Press **Add** to put it on the list."), () => Edit != null && Edit.ChosenCount > sounds, window: EditW,
                enter: () => sounds = Edit?.ChosenCount ?? 0),
            Look(() => Edit?.ChosenList, L("Suara diputar dari atas ke bawah. Urutannya bisa diubah dengan tombol panah di sebelahnya.",
                "Sounds play from top to bottom. Use the arrow buttons beside the list to change the order."), window: EditW),
            Click(() => Edit?.TestButton, L("Tekan **Coba Suara**. Keduanya diputar bergantian.", "Press **Test Sound**. Both sounds play one after the other."), () => AppServices.Player.PreviewCount > plays, window: EditW,
                enter: () => plays = AppServices.Player.PreviewCount),
            Click(() => Edit?.SaveButton, L("Sudah pas? Tekan **Simpan**.", "Happy with it? Press **Save**."), () => Edit == null && Sch.Grid.Items.Count > rows, window: EditW),
            Look(() => Row<Schedule>(Sch.Grid, x => x.TimeText == "07:30") ?? (FrameworkElement)Sch.Grid, L("Jadwal baru masuk ke daftar. ", "The new schedule is on the list. ") + Closing),
        };
    }

    private static List<TourStep> ChangeSteps()
    {
        Schedule? picked = null;
        bool Changed() => Edit == null && picked != null && Sch.Grid.Items.OfType<Schedule>().Any(x => x.Id == picked.Id && x.TimeText != picked.TimeText);
        return new()
        {
            Click(() => Row<Schedule>(Sch.Grid, x => x.TimeText == "12:00"), L("Klik baris Istirahat siang.", "Click the 12:00 lunch break row."),
                () => (picked = Sch.Grid.SelectedItems.Count == 1 ? Sch.Grid.SelectedItem as Schedule : null) != null, "NavSchedules"),
            Click(() => Sch.EditButton, L("Tekan **Ubah**. Klik dua kali pada baris juga bisa.", "Press **Edit**. Double-clicking the row works too."), () => Edit != null),
            Fill(() => Edit?.TimeBox, L("Ganti jamnya, misalnya 11:45.", "Change the time, for example to 11:45."), () => Edit!.TimeBox.Text = "11:45",
                () => Edit != null && DateInput.TryParseTime(Edit.TimeBox.Text, out var t) && t != picked?.TimeOfDay, window: EditW),
            Click(() => Edit?.SaveButton, L("Tekan **Simpan**.", "Press **Save**."), Changed, window: EditW),
            Look(() => Row<Schedule>(Sch.Grid, x => x.Id == picked?.Id), L("Jam baru langsung berlaku. ", "The new time applies right away. ") + Closing),
        };
    }

    private static List<TourStep> ToggleSteps()
    {
        CheckBox? Box() => Child<CheckBox>(Row<Schedule>(Sch.Grid, x => x.TimeText == "15:00"));
        bool Off() => Sch.Grid.Items.OfType<Schedule>().Any(x => x.TimeText == "15:00" && !x.Enabled);
        return new()
        {
            Click(Box, L("Hilangkan centang **Aktif** pada Istirahat sore.", "Clear the **Active** check on the 15:00 afternoon break."), Off, "NavSchedules"),
            Look(() => Row<Schedule>(Sch.Grid, x => x.TimeText == "15:00"), L("Bel ini tidak berbunyi lagi, tetapi jadwalnya masih tersimpan. Centang lagi kapan saja untuk mengaktifkannya.",
                "This bell no longer rings, but its schedule is kept. Check it again any time to turn it back on.")),
            Look(null, Closing),
        };
    }

    private static List<TourStep> SpecialSteps()
    {
        int rows = 0;
        return new()
        {
            Click(() => Sch.AddButton, L("Contohnya besok pulang jam 14.00. Tekan **Tambah Jadwal**.", "Say everyone leaves at 14:00 tomorrow. Press **Add Schedule**."), () => Edit != null, "NavSchedules", enter: () => rows = Sch.Grid.Items.Count),
            Fill(() => Edit?.NameBox, L("Ketik keterangannya.", "Type a description."), () => Edit!.NameBox.Text = L("Pulang cepat", "Early finish"), window: EditW),
            Fill(() => Edit?.TimeBox, L("Isi jam pulangnya.", "Enter the finishing time."), () => Edit!.TimeBox.Text = "14:00",
                () => Edit != null && DateInput.TryParseTime(Edit.TimeBox.Text, out _), window: EditW),
            Fill(() => Edit?.TypeBox, L("Pilih **Tanggal tertentu**.", "Choose **Specific date**."), () => Edit!.TypeBox.SelectedIndex = (int)ScheduleType.Date,
                () => Edit?.TypeBox.SelectedIndex == (int)ScheduleType.Date, window: EditW),
            Fill(() => Edit?.DateFromBox, L("Isi tanggalnya: hari/bulan/tahun.", "Enter the date: day/month/year."), () => Edit!.DateFromBox.Text = DateInput.FormatDate(DateTime.Today.AddDays(1)),
                () => Edit != null && DateInput.TryParseDate(Edit.DateFromBox.Text, out _), window: EditW),
            Click(() => Edit?.SpecialBox, L("Centang **Jadwal khusus**.", "Check **Special schedules**."), () => Edit?.SpecialBox.IsChecked == true, window: EditW),
            Click(() => Edit?.ReplaceBox, L("Centang ini supaya bel yang biasa tidak ikut berbunyi pada tanggal itu.", "Check this so the usual bells don't ring on that date."), () => Edit?.ReplaceBox.IsChecked == true, window: EditW),
            Click(() => Edit?.SaveButton, L("Tekan **Simpan**.", "Press **Save**."), () => Edit == null && Sch.Grid.Items.Count > rows, window: EditW),
            Look(() => Row<Schedule>(Sch.Grid, x => x.IsSpecial), L("Karena menggantikan semua jadwal biasa, tambahkan juga bel lain yang tetap diperlukan hari itu sebagai jadwal khusus. ",
                "Because it replaces every regular bell, also add any other bells you still need that day as special schedules. ") + Closing),
        };
    }

    private static List<TourStep> SoundSteps()
    {
        int plays = 0;
        SoundItem? picked = null;
        return new()
        {
            Click(() => Row<SoundItem>(Snd.Grid, x => x.FilePath.EndsWith("ding_dong.wav")), L("Klik **Ding Dong**.", "Click **Ding Dong**."),
                () => (picked = Snd.Grid.SelectedItems.Count == 1 ? Snd.Grid.SelectedItem as SoundItem : null) != null, "NavSounds"),
            Click(() => Snd.PlayButton, L("Tekan **Putar** untuk mendengarnya.", "Press **Play** to hear it."), () => AppServices.Player.PreviewCount > plays, enter: () => plays = AppServices.Player.PreviewCount),
            Click(() => Snd.RenameButton, L("Tekan **Ganti Nama**.", "Press **Rename**."), () => Input != null),
            Fill(() => Input?.InputBox, L("Ketik nama yang mudah dikenali.", "Type a name that is easy to recognize."), () => Input!.InputBox.Text = L("Bel Tamu", "Doorbell"), window: InputW),
            Click(() => Input?.OkButton, L("Tekan **OK**.", "Press **OK**."), () => Input == null && Snd.Grid.Items.OfType<SoundItem>().Any(x => x.Id == picked?.Id && x.Name != picked?.Name), window: InputW),
            Look(() => Snd.AddButton, L("File MP3 atau WAV milik Anda ditambahkan dari tombol ini. Setelah itu, suaranya bisa dipilih di jadwal.",
                "Add your own MP3 or WAV files with this button. After that you can choose them in a schedule.")),
            Look(null, Closing),
        };
    }

    private static List<TourStep> GroupSteps()
    {
        int rows = 0;
        CheckBox? Box() => Child<CheckBox>(Row<BellGroup>(Grp.Grid, x => x.ScheduleCount > 0));
        return new()
        {
            Click(() => Grp.AddButton, L("Tekan **Tambah Grup**.", "Press **Add Group**."), () => Input != null, "NavGroups", enter: () => rows = Grp.Grid.Items.Count),
            Fill(() => Input?.InputBox, L("Ketik nama shiftnya.", "Type the shift name."), () => Input!.InputBox.Text = "Shift 2", window: InputW),
            Click(() => Input?.OkButton, L("Tekan **OK**.", "Press **OK**."), () => Input == null && Grp.Grid.Items.Count > rows, window: InputW),
            Look(() => Grp.Grid, L("Shift baru sudah ada. Pilih grup ini saat membuat atau mengubah jadwal.", "The new shift is ready. Choose this group when you create or edit a schedule.")),
            Click(Box, L("Shift 1 sedang libur? Hilangkan centangnya.", "Is Shift 1 off? Clear its check."), () => Grp.Grid.Items.OfType<BellGroup>().Any(x => x.ScheduleCount > 0 && !x.Enabled)),
            Look(() => Grp.Grid, L("Semua bel di Shift 1 sekarang diam sampai dicentang lagi. ", "All Shift 1 bells are now silent until you check it again. ") + Closing),
        };
    }

    private static List<TourStep> HolidaySteps()
    {
        int rows = 0;
        return new()
        {
            Fill(() => Hol.FromBox, L("Isi tanggal liburnya: hari/bulan/tahun.", "Enter the holiday date: day/month/year."), () => Hol.FromBox.Text = "17/08/" + (DateTime.Today.Month > 8 ? DateTime.Today.Year + 1 : DateTime.Today.Year),
                () => DateInput.TryParseDate(Hol.FromBox.Text, out _), "NavHolidays"),
            Look(() => Hol.ToBox, L("Libur lebih dari satu hari? Isi tanggal terakhirnya di sini. Kalau cuma sehari, kosongkan.", "More than one day off? Enter the last date here. Leave it empty for a single day.")),
            Fill(() => Hol.NameBox, L("Ketik nama liburnya.", "Type the holiday name."), () => Hol.NameBox.Text = L("Hari Kemerdekaan", "Independence Day")),
            Click(() => Hol.SaveButton, L("Tekan **Tambah**.", "Press **Add**."), () => Hol.Grid.Items.Count > rows, enter: () => rows = Hol.Grid.Items.Count),
            Look(() => Hol.Grid, L("Bel otomatis diam pada tanggal itu. ", "The bells stay silent on that date. ") + Closing),
        };
    }
}
