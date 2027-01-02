using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace OfficeBellSystem.Services;

/// <summary>
/// Bahasa tampilan aplikasi: Indonesia (bawaan, teks asli di kode) atau English.
/// Teks Indonesia adalah kuncinya; untuk English dicari padanannya di kamus.
/// Data pengguna (nama jadwal, grup, suara) tidak pernah diterjemahkan.
/// </summary>
public static class Loc
{
    public const string Indonesian = "id";
    public const string English = "en";

    public static string Language { get; private set; } = Indonesian;
    public static bool IsEnglish => Language == English;
    public static event Action? Changed;

    public static CultureInfo Culture { get; private set; } = CreateCulture(Indonesian);

    private static CultureInfo CreateCulture(string lang)
    {
        try { return new CultureInfo(lang == English ? "en-US" : "id-ID"); }
        catch { return CultureInfo.CurrentCulture; }
    }

    public static void SetLanguage(string lang, bool raise = true)
    {
        lang = lang == English ? English : Indonesian;
        if (lang == Language) return;
        Language = lang;
        Culture = CreateCulture(lang);
        if (raise) Changed?.Invoke();
    }

    // ------------------------------------------------------------------ terjemahan teks

    private static readonly Dictionary<string, string> Map = BuildMap();
    // Kunci frasa panjang yang boleh dicocokkan sebagai potongan teks (urut dari yang terpanjang).
    private static readonly (string Id, string En)[] Phrases = Map
        .Where(kv => IsPhrase(kv.Key))
        .OrderByDescending(kv => kv.Key.Length)
        .Select(kv => (kv.Key, kv.Value))
        .ToArray();

    // Potongan teks yang boleh dicocokkan di tengah kalimat: kalimat panjang, atau fragmen yang diawali/diakhiri spasi atau tanda kutip.
    private static bool IsPhrase(string k)
    {
        if (k.Length >= 11 && k.Any(char.IsWhiteSpace)) return true;
        if (k.Length < 6) return false;
        char a = k[0], z = k[^1];
        return char.IsWhiteSpace(a) || char.IsWhiteSpace(z) || a == '"' || z == '"';
    }

    /// <summary>Menerjemahkan teks tetap (atau teks bercampur nama) ke bahasa aktif.</summary>
    public static string T(string? text)
    {
        if (string.IsNullOrEmpty(text) || !IsEnglish) return text ?? "";
        if (Map.TryGetValue(text, out var exact)) return exact;

        var trimmed = text.Trim();
        if (trimmed.Length != text.Length && Map.TryGetValue(trimmed, out var t2))
        {
            int lead = text.Length - text.TrimStart().Length;
            int trail = text.Length - text.TrimEnd().Length;
            return text.Substring(0, lead) + t2 + text.Substring(text.Length - trail);
        }

        var result = text;
        result = DurHour.Replace(result, "$1 h");
        result = DurMin.Replace(result, "$1 min");
        result = DurSec.Replace(result, "$1 sec");
        foreach (var (id, en) in Phrases)
            if (result.Contains(id, StringComparison.Ordinal))
                result = result.Replace(id, en, StringComparison.Ordinal);
        return result;
    }

    private static readonly System.Text.RegularExpressions.Regex DurHour = new(@"(\d+) jam\b", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex DurMin = new(@"(\d+) menit\b", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex DurSec = new(@"(\d+) detik\b", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static Dictionary<string, string> BuildMap()
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        void A(string id, string en) => d[id] = en;

        // ---- Tombol dan label umum
        A("Audio / Suara", "Audio / Sounds");
        A("Backup Konfigurasi…", "Back Up Settings…");
        A("Batal Ubah", "Cancel Edit");
        A("Batal", "Cancel");
        A("Buka Folder Data", "Open Data Folder");
        A("Buka Saweria", "Open Saweria");
        A("Bunyikan jika keterlambatan tidak melebihi toleransi", "Ring if the delay is within the tolerance");
        A("Duplikat", "Duplicate");
        A("Ekspor CSV…", "Export CSV…");
        A("Ganti Nama", "Rename");
        A("Ganti Nama Grup", "Rename Group");
        A("Gantikan jadwal reguler pada hari/tanggal ini", "Replace regular schedules on this day/date");
        A("Grup / Shift", "Groups / Shifts");
        A("Hapus Semua Log", "Delete All Logs");
        A("Hapus Terpilih", "Delete Selected");
        A("Hari Khusus", "Special Day");
        A("Hari Libur", "Holidays");
        A("Hari ini", "Today");
        A("Jadwal Bel", "Bell Schedule");
        A("Jadwal aktif", "Active schedules");
        A("Jadwal khusus", "Special schedules");
        A("Jalankan BELLin otomatis setelah login Windows", "Run BELLin automatically after Windows login");
        A("Lewati semua bel yang terlewat", "Skip all missed bells");
        A("Lewati versi ini", "Skip this version");
        A("Libur Nasional", "National Holiday");
        A("Libur Perusahaan", "Company Holiday");
        A("Mingguan (pilih hari)", "Weekly (choose days)");
        A("Mode Gelap", "Dark Mode");
        A("Mode Terang", "Light Mode");
        A("Mode: Gelap / Terang", "Mode: Dark / Light");
        A("Mulai tersembunyi di System Tray saat dijalankan otomatis", "Start hidden in the System Tray when launched automatically");
        A("Nanti", "Later");
        A("Pengaturan", "Settings");
        A("Periksa Update", "Check for Updates");
        A("Periksa update otomatis", "Check for updates automatically");
        A("Pilih Semua", "Select All");
        A("Restore dari Backup…", "Restore from Backup…");
        A("Semua", "All");
        A("Semua grup", "All groups");
        A("Tanpa grup", "No group");
        A("(Tanpa grup)", "(No group)");
        A("Setiap hari", "Every day");
        A("Simpan", "Save");
        A("Simpan Perubahan", "Save Changes");
        A("💾 Simpan Perubahan", "💾 Save Changes");
        A("Tanggal tertentu", "Specific date");
        A("Terapkan", "Apply");
        A("Tutup", "Close");
        A("Ubah", "Edit");
        A("Unduh & Pasang", "Download & Install");
        A("▶ Coba Suara", "▶ Test Sound");
        A("▶ Putar", "▶ Play");
        A("＋ Tambah File Audio…", "＋ Add Audio File…");
        A("＋ Tambah Grup", "＋ Add Group");
        A("＋ Tambah Jadwal", "＋ Add Schedule");
        A("＋ Tambah", "＋ Add");
        A("Coba Lagi", "Try Again");
        A("Buka Halaman Unduhan", "Open Download Page");

        // ---- Header tabel
        A("AKTIF", "ACTIVE");
        A("DURASI", "DURATION");
        A("GRUP", "GROUP");
        A("HARI / TANGGAL", "DAY / DATE");
        A("JADWAL", "SCHEDULE");
        A("JENIS", "TYPE");
        A("JUMLAH JADWAL", "SCHEDULES");
        A("KETERANGAN", "NOTES");
        A("LOKASI", "LOCATION");
        A("NAMA GRUP", "GROUP NAME");
        A("NAMA", "NAME");
        A("STATUS FILE", "FILE STATUS");
        A("SUARA", "SOUND");
        A("TANGGAL", "DATE");
        A("WAKTU", "TIME");

        // ---- Teks halaman
        A("Atur jam, hari, suara, dan perilaku setiap bel. Klik dua kali pada baris untuk mengubah. Tahan Ctrl atau Shift untuk memilih beberapa jadwal, atau klik Pilih Semua, lalu Hapus Terpilih.",
          "Set the time, days, sounds, and behavior of each bell. Double-click a row to edit. Hold Ctrl or Shift to select several schedules, or click Select All, then Delete Selected.");
        A("Audio: siap", "Audio: ready");
        A("BEL BERIKUTNYA", "NEXT BELL");
        A("Backup & Restore", "Backup & Restore");
        A("Backup berisi seluruh jadwal, pengaturan, grup, hari libur, dan audio kustom dalam satu file ZIP.",
          "A backup contains all schedules, settings, groups, holidays, and custom audio in a single ZIP file.");
        A("Bel tidak berbunyi pada tanggal libur nasional, libur perusahaan, atau hari khusus.",
          "Bells do not ring on national holidays, company holidays, or special days.");
        A("Bel yang terlewat", "Missed bells");
        A("Cari", "Search");
        A("Dari (dd/MM/yyyy)", "From (dd/MM/yyyy)");
        A("Dari tanggal (dd/MM/yyyy)", "From date (dd/MM/yyyy)");
        A("Durasi 0 = putar sampai selesai. Jika durasi lebih panjang dari file, suara diulang terus sampai durasi tercapai (cocok untuk sirine).",
          "Duration 0 = play to the end. If the duration is longer than the file, the sound loops until the duration is reached (good for sirens).");
        A("Durasi maks (detik)", "Max duration (seconds)");
        A("Filter grup:", "Group filter:");
        A("Jadwal Baru", "New Schedule");
        A("Ubah Jadwal", "Edit Schedule");
        A("Jadwal Bel Hari Ini", "Today's Bell Schedule");
        A("Jam (HH:mm)", "Time (HH:mm)");
        A("Jeda antar putar (detik)", "Gap between plays (seconds)");
        A("Jenis", "Type");
        A("Jika grup dipilih, hanya jadwal reguler pada grup yang sama yang digantikan. Tanpa grup, semua jadwal reguler digantikan.",
          "If a group is chosen, only regular schedules in the same group are replaced. Without a group, all regular schedules are replaced.");
        A("Jika komputer mati atau aplikasi tertutup saat jadwal tiba, setelah aplikasi aktif kembali:",
          "If the computer is off or the app is closed when a schedule is due, once the app is running again:");
        A("Kapan berbunyi", "When it rings");
        A("Kelompokkan jadwal per shift. Menonaktifkan grup menghentikan semua bel di dalamnya.",
          "Organize schedules by shift. Disabling a group stops all bells inside it.");
        A("Keterangan", "Notes");
        A("Kontak: ", "Contact: ");
        A("Log", "Log");
        A("Memakai Registry Run milik pengguna (HKCU). Tidak memakai Windows Task Scheduler dan tidak butuh hak Administrator.",
          "Uses the current user's Registry Run key (HKCU). Does not use Windows Task Scheduler and needs no Administrator rights.");
        A("Nama / keterangan", "Name / notes");
        A("Nama:", "Name:");
        A("Perangkat audio", "Audio device");
        A("Perubahan tersimpan otomatis.", "Changes are saved automatically.");
        A("Pilih speaker yang dipakai untuk bel. Jika perangkat tidak ditemukan, BELLin memakai perangkat default Windows.",
          "Choose the speaker used for bells. If the device is not found, BELLin uses the Windows default device.");
        A("Riwayat bel yang berbunyi, dilewati, atau gagal, lengkap dengan alasannya.",
          "History of bells that rang, were skipped, or failed, with the reasons.");
        A("STATUS BEL", "BELL STATUS");
        A("Sampai (opsional)", "Until (optional)");
        A("Sampai tanggal (kosong = 1 hari)", "Until date (empty = 1 day)");
        A("Sampai", "Until");
        A("Simpan riwayat selama (hari):", "Keep history for (days):");
        A("Suara bel (urutan pemutaran)", "Bell sounds (playback order)");
        A("Tambahkan file MP3, WAV, atau format audio umum lain dari komputer Anda. File disalin ke folder data BELLin.",
          "Add MP3, WAV, or other common audio files from your computer. Files are copied into the BELLin data folder.");
        A("Tampilan", "Appearance");
        A("Bahasa / Language", "Language / Bahasa");
        A("Tentang", "About");
        A("Toleransi (menit):", "Tolerance (minutes):");
        A("Ulangi (kali)", "Repeat (times)");
        A("Volume bel ini", "This bell's volume");
        A("Hentikan pratinjau", "Stop preview");
        A("Yang baru", "What's new");
        A("Perbaikan dan peningkatan.", "Fixes and improvements.");

        // ---- Popup dukungan, tentang, update
        A("Aplikasi ini gratis", "This app is free");
        A("BELLin bisa dipakai tanpa biaya. Kalau membantu kantor atau pabrik Anda, dukung pengembangannya lewat Saweria. Nominalnya bebas dan tidak ada fitur yang dikunci.", "BELLin costs nothing to use. If it helps your office or factory, support its development through Saweria. Give any amount; no features are locked.");
        A("Beri rating BELLin", "Rate BELLin");
        A("Beri rating", "Rate BELLin");
        A("Bagaimana BELLin menurut Anda? Rating dan ulasan langsung tampil di situs ASKER.", "How do you like BELLin? Ratings and reviews appear on the ASKER website right away.");
        A("Nama", "Name");
        A("Kirim sebagai anonim", "Post anonymously");
        A("Ulasan (boleh kosong)", "Review (optional)");
        A("Kirim", "Send");
        A("{0} dari 5 bintang", "{0} out of 5 stars");
        A("PC ini sudah memberi rating. Terima kasih!", "This PC has already rated BELLin. Thank you!");
        A("Pilih jumlah bintang dulu.", "Choose the number of stars first.");
        A("Isi nama, atau pilih kirim sebagai anonim.", "Enter a name, or choose to post anonymously.");
        A("Mengirim…", "Sending…");
        A("Terima kasih! Rating Anda sudah tampil di situs ASKER.", "Thank you! Your rating is now on the ASKER website.");
        A("Ulasan tidak boleh memuat link.", "Reviews cannot contain links.");
        A("Nama ini tidak bisa dipakai. Ganti nama, atau pilih anonim.", "This name cannot be used. Change it, or post anonymously.");
        A("Terlalu banyak rating dari jaringan ini. Coba lagi satu jam lagi.", "Too many ratings from this network. Try again in an hour.");
        A("Belum terkirim. Cek koneksi internet, lalu coba lagi.", "Not sent. Check your internet connection and try again.");
        A("Support developer lewat Saweria. Buka tautan ini untuk melihat kode dan caranya.", "Support the developer via Saweria. Open this link to see your code and the steps.");
        A("1. Salin kode ini (wajib)", "1. Copy this code (required)");
        A("2. Buka Saweria, isi nominalnya", "2. Open Saweria and enter an amount");
        A("3. Masukkan kode ke kolom pesan", "3. Paste the code into the message box");
        A("4. Selesaikan pembayaran", "4. Complete the payment");
        A("Popup ini hilang sendiri setelah donasi masuk.", "This popup goes away once your donation arrives.");
        A("Salin kode", "Copy code");
        A("Nanti saja", "Not now");
        A("Saya sudah donasi", "I have donated");
        A("Salin kode dan buka Saweria", "Copy code and open Saweria");
        A("Dukungan Anda sudah terkonfirmasi di PC ini. Terima kasih!", "Your support is confirmed on this PC. Thank you!");
        A("Menunggu donasi Anda…", "Waiting for your donation…");
        A("Kode disalin. Tempel di kolom pesan Saweria.", "Code copied. Paste it into the Saweria message box.");
        A("Kode belum bisa disalin. Ketik kodenya di kolom pesan Saweria.", "The code could not be copied. Type it into the Saweria message box.");
        A("Kode sudah disalin. Menunggu donasi Anda…", "Code copied. Waiting for your donation…");
        A("Ketik kode di atas di kolom pesan Saweria. Menunggu donasi Anda…", "Type the code above into the Saweria message box. Waiting for your donation…");
        A("Memeriksa donasi…", "Checking your donation…");
        A("Tidak bisa memeriksa donasi. Cek koneksi internet.", "Could not check your donation. Check your internet connection.");
        A("Donasi dengan kode ini belum masuk. Coba lagi sebentar lagi.", "No donation with this code yet. Try again shortly.");
        A("Terima kasih atas dukungannya! Pesan ini tidak akan muncul lagi.", "Thank you for your support! This message will not appear again.");
        A("Copyright © ASKER. Semua hak dilindungi.", "Copyright © ASKER. All rights reserved.");
        A("Update BELLin tersedia", "BELLin update available");
        A("Update Tersedia", "Update Available");
        A("Memeriksa…", "Checking…");
        A("Mengunduh…", "Downloading…");
        A("Mengunduh… ", "Downloading… ");
        A("Selesai. Menjalankan installer…", "Done. Starting the installer…");
        A("BELLin ditutup sebentar, lalu terbuka lagi sendiri. Jadwal dan pengaturan Anda tetap aman.",
            "BELLin closes briefly and reopens by itself. Your schedules and settings stay safe.");
        A("Mode portable: unduh BELLin-Portable.zip dari halaman rilis, lalu timpa folder aplikasi.",
          "Portable mode: download BELLin-Portable.zip from the release page, then overwrite the app folder.");
        A("File installer tidak ditemukan pada rilis ini. Buka halaman unduhan.", "No installer file was found in this release. Open the download page.");
        A("Gagal. Coba lagi, atau unduh manual dari halaman rilis.", "Failed. Try again, or download manually from the release page.");
        A("Versi ", "Version ");
        A("Sudah versi terbaru (", "You are up to date (");
        A(" tersedia.", " is available.");
        A("Tidak dapat memeriksa update (", "Could not check for updates (");
        A("Gagal mengunduh atau menjalankan update:", "Failed to download or run the update:");
        A("Anda bisa mengunduhnya manual dari halaman rilis.", "You can download it manually from the release page.");
        A("Memasang update ke versi ", "Installing update to version ");
        A("File installer tidak ditemukan pada rilis ini.", "No installer file was found in this release.");
        A("File unduhan rusak (checksum tidak cocok). Coba unduh lagi.", "The downloaded file is corrupt (checksum mismatch). Try downloading again.");
        A("GitHub membalas status ", "GitHub replied with status ");
        A("BELLin · Bel otomatis untuk kantor dan pabrik", "BELLin · Automatic bell for offices and factories");
        A(" · Bel otomatis untuk kantor dan pabrik", " · Automatic bell for offices and factories");
        A("Mode: ", "Mode: ");
        A("Terpasang", "Installed");
        A("Folder data: ", "Data folder: ");

        // ---- Sidebar, dashboard
        A("Tidak ada jadwal berikutnya", "No upcoming schedule");
        A("Berikutnya ", "Next ");
        A(" bel · ", " bells · ");
        A(" sudah berbunyi", " already rang");
        A("Sedang membunyikan: ", "Now ringing: ");
        A("Memutar pratinjau audio", "Playing audio preview");

        // ---- Daftar jadwal / grup / suara / libur / log
        A(" jadwal · ", " schedules · ");
        A(" aktif (semua grup)", " active (all groups)");
        A(" dipilih", " selected");
        A(" suara · ", " sounds · ");
        A(" file hilang", " missing files");
        A(" entri", " entries");
        A(" (dibatasi ", " (limited to the latest ");
        A(" terbaru; persempit filter untuk melihat lainnya)", "; narrow the filter to see more)");
        A("Pilih satu jadwal saja untuk diubah.", "Select only one schedule to edit.");
        A("Pilih jadwal yang ingin diubah.", "Select the schedule you want to edit.");
        A("Pilih jadwal yang ingin diduplikat.", "Select the schedule you want to duplicate.");
        A("Pilih jadwal yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua.",
          "Select the schedule you want to delete. Hold Ctrl or Shift to select several, or click Select All.");
        A("Pilih jadwal yang ingin dicoba suaranya.", "Select the schedule whose sound you want to test.");
        A("Jadwal ini belum memiliki suara.", "This schedule has no sound yet.");
        A("Hapus jadwal \"", "Delete schedule \"");
        A("Hapus Jadwal", "Delete Schedule");
        A(" jadwal terpilih?", " selected schedules?");
        A(" jadwal dihapus oleh pengguna.", " schedules deleted by the user.");
        A("Hapus grup \"", "Delete group \"");
        A("Hapus Grup", "Delete Group");
        A(" grup terpilih?", " selected groups?");
        A("Grup Baru", "New Group");
        A("Nama grup, contoh: Shift 2", "Group name, e.g. Shift 2");
        A("Nama grup:", "Group name:");
        A("Pilih satu grup saja untuk diganti namanya.", "Select only one group to rename.");
        A("Pilih grup yang ingin diganti namanya.", "Select the group you want to rename.");
        A("Pilih grup yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua.",
          "Select the group you want to delete. Hold Ctrl or Shift to select several, or click Select All.");
        A("Hapus Libur", "Delete Holiday");
        A("Hapus \"", "Delete \"");
        A(" hari libur terpilih?", " selected holidays?");
        A("Pilih baris libur yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua.",
          "Select the holiday rows you want to delete. Hold Ctrl or Shift to select several, or click Select All.");
        A("Tanggal mulai tidak valid. Gunakan format dd/MM/yyyy, contoh 17/08/2026.", "Invalid start date. Use the format dd/MM/yyyy, e.g. 17/08/2026.");
        A("Tanggal mulai tidak valid. Gunakan dd/MM/yyyy.", "Invalid start date. Use dd/MM/yyyy.");
        A("Tanggal akhir tidak valid. Gunakan dd/MM/yyyy.", "Invalid end date. Use dd/MM/yyyy.");
        A("Tanggal akhir tidak boleh sebelum tanggal mulai.", "The end date cannot be before the start date.");
        A("Nama libur wajib diisi.", "The holiday name is required.");
        A("Pilih entri log yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua.",
          "Select the log entries you want to delete. Hold Ctrl or Shift to select several, or click Select All.");
        A(" entri log terpilih? Tindakan ini tidak dapat dibatalkan.", " selected log entries? This cannot be undone.");
        A("Hapus Log", "Delete Log");
        A("Hapus SEMUA riwayat log? Tindakan ini tidak dapat dibatalkan.", "Delete ALL log history? This cannot be undone.");
        A("Tidak ada data log pada filter ini.", "There is no log data for this filter.");
        A("Ekspor log", "Export log");
        A("Waktu,Jadwal,Audio,Status,Keterangan", "Time,Schedule,Audio,Status,Notes");
        A("Gagal menyimpan file:", "Failed to save the file:");
        A("Pilih file audio bel", "Choose bell audio files");
        A("Format audio tidak dapat dibaca.", "The audio format cannot be read.");
        A("Sebagian file gagal ditambahkan:", "Some files could not be added:");
        A("Pilih satu suara saja untuk diganti namanya.", "Select only one sound to rename.");
        A("Pilih suara yang ingin diganti namanya.", "Select the sound you want to rename.");
        A("Nama suara:", "Sound name:");
        A("Pilih suara yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua.",
          "Select the sound you want to delete. Hold Ctrl or Shift to select several, or click Select All.");
        A("Suara bawaan tidak dapat dihapus.", "Built-in sounds cannot be deleted.");
        A("Hapus suara \"", "Delete sound \"");
        A("Hapus Suara", "Delete Sound");
        A(" suara terpilih?", " selected sounds?");
        A("Pilih suara yang ingin diputar.", "Select the sound you want to play.");
        A("Gagal memutar audio:", "Failed to play audio:");
        A("Bawaan", "Built-in");
        A("Kustom", "Custom");
        A("Tersedia", "Available");
        A("File hilang", "File missing");
        A("Khusus (ganti reguler)", "Special (replaces regular)");
        A("Khusus", "Special");
        A("Reguler", "Regular");
        A("(tidak ada hari)", "(no days)");
        A("(tanggal belum diisi)", "(date not set)");
        A("(dihapus)", "(deleted)");

        // ---- Jendela ubah jadwal
        A("Tambahkan minimal satu suara terlebih dulu.", "Add at least one sound first.");
        A("Keterangan jadwal wajib diisi.", "The schedule notes are required.");
        A("Jam tidak valid. Gunakan format HH:mm, contoh 08:00.", "Invalid time. Use the format HH:mm, e.g. 08:00.");
        A("Pilih minimal satu hari.", "Select at least one day.");
        A("Tambahkan minimal satu suara bel.", "Add at least one bell sound.");
        A("Durasi harus 0–3600 detik.", "Duration must be 0–3600 seconds.");
        A("Pengulangan harus 1–50 kali.", "Repeat must be 1–50 times.");
        A("Jeda harus 0–600 detik.", "Gap must be 0–600 seconds.");

        // ---- Pengaturan, backup
        A("Gagal mengubah pengaturan startup:", "Failed to change the startup setting:");
        A("Simpan backup BELLin", "Save BELLin backup");
        A("Backup berhasil disimpan:", "Backup saved successfully:");
        A("Backup gagal:", "Backup failed:");
        A("Semua jadwal dan pengaturan saat ini akan diganti dengan isi backup.", "All current schedules and settings will be replaced with the backup contents.");
        A("Backup otomatis kondisi saat ini disimpan di folder Backups.", "An automatic backup of the current state is saved in the Backups folder.");
        A("Lanjutkan restore?", "Continue with the restore?");
        A("Restore berhasil.", "Restore succeeded.");
        A("Restore gagal:", "Restore failed:");
        A("Berkas backup tidak valid: bell.db tidak ditemukan.", "Invalid backup file: bell.db not found.");
        A("Berkas backup tidak valid: struktur database tidak dikenali.", "Invalid backup file: database structure not recognized.");
        A("Path aplikasi tidak diketahui.", "The application path is unknown.");

        // ---- Aplikasi, tray
        A("Aplikasi tetap berjalan di System Tray. Bel otomatis tetap aktif.", "The app keeps running in the System Tray. Automatic bells stay active.");
        A("BELLin gagal dimulai:", "BELLin failed to start:");
        A("Detail tersimpan di: ", "Details saved in: ");
        A("Jika aplikasi ditutup, bel otomatis TIDAK akan berbunyi sampai aplikasi dijalankan kembali.", "If the app is closed, automatic bells will NOT ring until the app is run again.");
        A("Keluar dari BELLin?", "Exit BELLin?");
        A("Komputer bangun dari sleep/hibernate; scheduler memeriksa jadwal yang terlewat.", "The computer woke from sleep/hibernate; the scheduler is checking for missed bells.");
        A("Komputer masuk sleep/hibernate.", "The computer entered sleep/hibernate.");
        A("Waktu sistem Windows diubah.", "The Windows system time was changed.");

        // ---- Log dari scheduler dan pemutar (disimpan dalam bahasa Indonesia, ditampilkan sesuai bahasa)
        A("Aplikasi aktif kembali setelah tidak berjalan selama ", "The app is active again after not running for ");
        A(". Jadwal yang terlewat diproses sesuai kebijakan.", ". Missed schedules are handled according to the policy.");
        A("Aplikasi dimulai. Status sistem: ", "Application started. System status: ");
        A("Scheduling engine dimulai ulang oleh watchdog.", "The scheduling engine was restarted by the watchdog.");
        A("Kesalahan pada scheduler: ", "Scheduler error: ");
        A("Aplikasi ditutup.", "Application closed.");
        A("Status sistem diubah menjadi ", "System status changed to ");
        A("Perubahan jam sistem (mundur ", "System clock change (back by ");
        A(") terdeteksi.", ") detected.");
        A("Lompatan waktu ", "Time jump of ");
        A(" terdeteksi (sleep/ubah jam/aplikasi tertahan). Memeriksa jadwal yang terlewat.", " detected (sleep/clock change/app stalled). Checking for missed schedules.");
        A("Sistem dalam status ", "System was in status ");
        A(" saat jadwal tiba", " when the schedule was due");
        A("Terlewat ", "Missed by ");
        A(" (melebihi toleransi ", " (exceeds the tolerance of ");
        A("Jadwal tidak memiliki file suara yang valid", "The schedule has no valid sound file");
        A("Hari libur: ", "Holiday: ");
        A("Digantikan jadwal khusus", "Replaced by a special schedule");
        A("Dibatalkan sebelum diputar", "Cancelled before playing");
        A("File audio tidak ditemukan: ", "Audio file not found: ");
        A("File audio tidak ditemukan.", "Audio file not found.");
        A("Pemutaran dihentikan oleh pengguna/sistem", "Playback was stopped by the user/system");
        A("Tidak ada audio yang berhasil diputar", "No audio could be played");
        A("Dibunyikan", "Rang");
        A("Gagal: ", "Failed: ");
        A("Dihentikan", "Stopped");
        A("Sedang diputar", "Playing");
        A("Dilewati: ", "Skipped: ");
        A("Tidak berbunyi: ", "Not ringing: ");
        A("Berikutnya", "Next");
        A("Menunggu", "Waiting");
        A("Tidak tercatat", "Not recorded");

        // ---- Potongan pesan konfirmasi
        A("Hapus ", "Delete ");
        A("Grup \"", "Group \"");
        A("Suara \"", "Sound \"");
        A("\" berisi ", "\" contains ");
        A(" jadwal. Jadwal tidak dihapus, hanya dilepas dari grup.", " schedules. The schedules are not deleted, only removed from the group.");
        A("Hapus grup?", "Delete the group?");
        A("\n… dan ", "\n… and ");
        A(" lainnya", " more");
        A("\n\nTotal ", "\n\nIn total, ");
        A(" jadwal di grup ini tidak dihapus, hanya dilepas dari grup.", " schedules in this group are not deleted, only removed from the group.");
        A("\n\nTindakan ini tidak dapat dibatalkan.", "\n\nThis cannot be undone.");
        A("\" dipakai oleh ", "\" is used by ");
        A(" jadwal. Jika dihapus, suara ini dilepas dari jadwal tersebut.", " schedules. If deleted, this sound is removed from those schedules.");
        A("\n\nLanjutkan?", "\n\nContinue?");
        A("\n\nSuara ini dipakai di ", "\n\nThis sound is used in ");
        A(" pemakaian pada jadwal, dan akan dilepas dari jadwal tersebut.", " uses in schedules, and will be removed from those schedules.");
        A(" suara bawaan yang ikut terpilih tidak akan dihapus.", " built-in sounds that were also selected will not be deleted.");
        A("Pilih file backup BELLin", "Choose BELLin backup file");
        A("File audio", "Audio files");
        A("Semua file", "All files");
        A("Bel Sekolah (Default)", "School Bell (Default)");

        // ---- Panduan interaktif
        A("Panduan", "Guide");
        A("Panduan BELLin", "BELLin Guide");
        A("Pelajari BELLin sambil langsung mencobanya.", "Learn BELLin by trying it out.");
        A("Mulai Tur", "Start Tour");
        A("Tur aplikasi", "App tour");
        A("Mengenal semua menu, kira-kira satu menit.", "See every menu in about a minute.");
        A("Langkah memulai", "Getting started");
        A("Latihan langsung", "Hands-on practice");
        A("Dipandu langkah demi langkah di halaman aslinya. Latihan memakai data contoh, dan bel asli tetap berbunyi sesuai jadwal.", "Guided step by step on the real pages. Practice uses sample data, and your real bells keep ringing on schedule.");
        A("Kerjakan", "Do it");
        A("Lewati", "Skip");
        A("Coba", "Try");
        A("Ulangi", "Repeat");
        A("Selesai", "Finish");
        A("Lanjut", "Next");
        A("Kembali", "Back");
        A("Isikan contoh", "Fill in example");
        A("Lewati langkah ini", "Skip this step");
        A("Keluar dari panduan", "Leave the guide");
        A("Klik bagian yang menyala.", "Click the highlighted part.");
        A("data contoh", "sample data");
        A("Kenalan dulu dengan BELLin", "Get to know BELLin");
        A("Tur singkat ini menunjukkan semua menu dalam kira-kira satu menit. Setelah itu Anda bisa berlatih dengan data contoh.", "This short tour shows every menu in about a minute. After that you can practice with sample data.");
        A("Buka Panduan", "Open Guide");
        A("Memutar semua suara jadwal ini secara berurutan", "Plays all sounds of this schedule in order");
        A("Memutar semua suara di daftar secara berurutan", "Plays all sounds on the list in order");

        // Hari (singkat) dan format
        A("Min", "Sun"); A("Sen", "Mon"); A("Sel", "Tue"); A("Rab", "Wed"); A("Kam", "Thu"); A("Jum", "Fri"); A("Sab", "Sat");
        return d;
    }

    // ------------------------------------------------------------------ penerjemah pohon UI

    private sealed class Slot { public string Original = ""; public string LastSet = ""; }
    private static readonly ConditionalWeakTable<object, Dictionary<string, Slot>> Slots = new();

    /// <summary>Menerjemahkan semua teks tetap (Text, Content, Header, ToolTip, Title) di bawah elemen ini; aman dipanggil berulang.</summary>
    public static void Apply(DependencyObject? root)
    {
        if (root == null) return;
        try { Walk(root); } catch { /* terjemahan tidak boleh merusak tampilan */ }
    }

    private static void Walk(DependencyObject o)
    {
        switch (o)
        {
            case Window w:
                Set(w, "Title", w.Title, v => w.Title = v);
                break;
            case TextBlock tb:
                if (tb.Inlines.Count <= 1 && (tb.Inlines.FirstInline is Run || tb.Inlines.FirstInline == null))
                {
                    Set(tb, "Text", tb.Text, v => tb.Text = v);
                    return; // jangan masuk ke Run bawaannya
                }
                break;
            case Run r:
                Set(r, "Text", r.Text, v => r.Text = v);
                break;
            case ContentControl cc when cc.Content is string s:
                Set(cc, "Content", s, v => cc.Content = v);
                break;
        }

        if (o is FrameworkElement fe && fe.ToolTip is string tip)
            Set(fe, "ToolTip", tip, v => fe.ToolTip = v);

        if (o is DataGrid grid)
            foreach (var col in grid.Columns)
                if (col.Header is string h)
                    Set(col, "Header", h, v => col.Header = v);

        if (o is DataGrid) return;
        foreach (var child in LogicalTreeHelper.GetChildren(o))
            if (child is DependencyObject d) Walk(d);
    }

    private static void Set(object owner, string prop, string current, Action<string> setter)
    {
        if (string.IsNullOrEmpty(current)) return;
        var slots = Slots.GetOrCreateValue(owner);
        if (!slots.TryGetValue(prop, out var slot))
        {
            slot = new Slot { Original = current, LastSet = current };
            slots[prop] = slot;
        }
        else if (current != slot.LastSet && current != slot.Original)
        {
            // Teks diubah oleh kode (dinamis); biarkan, halaman akan mengisinya lagi sendiri.
            return;
        }

        var target = IsEnglish ? T(slot.Original) : slot.Original;
        if (target != current) setter(target);
        slot.LastSet = target;
    }

    // ------------------------------------------------------------------ MessageBox yang ikut bahasa

    public static MessageBoxResult Msg(string text) =>
        MessageBox.Show(T(text), "BELLin");

    public static MessageBoxResult Msg(string text, string caption) =>
        MessageBox.Show(T(text), T(caption));

    public static MessageBoxResult Msg(string text, string caption, MessageBoxButton b, MessageBoxImage i) =>
        MessageBox.Show(T(text), T(caption), b, i);

    public static MessageBoxResult Msg(string text, string caption, MessageBoxButton b, MessageBoxImage i, MessageBoxResult def) =>
        MessageBox.Show(T(text), T(caption), b, i, def);

    public static MessageBoxResult Msg(Window owner, string text, string caption, MessageBoxButton b, MessageBoxImage i) =>
        MessageBox.Show(owner, T(text), T(caption), b, i);
}
