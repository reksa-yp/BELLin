using System;
using OfficeBellSystem.Data;

namespace OfficeBellSystem.Services;

/// <summary>Titik akses sederhana ke layanan inti aplikasi (database, pemutar audio, scheduling engine).</summary>
public static class AppServices
{
    public static Database Db { get; set; } = null!;
    public static BellPlayer Player { get; set; } = null!;
    public static SchedulerEngine Engine { get; set; } = null!;

    // ---------------- Latihan panduan: halaman memakai database contoh; bel asli (SchedulerEngine) tetap memakai database asli ----------------
    private static Database? _realDb;
    /// <summary>Database asli pengguna, juga saat latihan sedang berjalan.</summary>
    public static Database RealDb => _realDb ?? Db;
    public static bool IsPractice => _realDb != null;

    public static void BeginPractice()
    {
        if (_realDb != null) return;
        var dir = System.IO.Path.GetTempPath();
        try { foreach (var f in System.IO.Directory.GetFiles(dir, "BELLin-latihan-*")) System.IO.File.Delete(f); } catch { }
        var db = new Database(System.IO.Path.Combine(dir, "BELLin-latihan-" + Guid.NewGuid().ToString("N") + ".db"));
        db.Initialize();
        db.SeedIfFirstRun();
        _realDb = Db;
        Db = db;
    }

    public static void EndPractice()
    {
        if (_realDb == null) return;
        var file = Db.DbPath;
        Db = _realDb;
        _realDb = null;
        Player.StopPreview();
        try { System.IO.File.Delete(file); } catch { }
    }

    /// <summary>Mencatat tindakan pengguna ke Activity Log, kecuali saat latihan.</summary>
    public static void LogUserAction(string message)
    {
        if (!IsPractice) Engine.NotifySystemEvent(message);
    }

    /// <summary>Dipicu setelah data diganti (restore) agar semua halaman memuat ulang datanya.</summary>
    public static event Action? DataRestored;

    public static int MasterVolume => Player.MasterVolume;

    public static void SetMasterVolume(int percent, bool persist)
    {
        Player.SetMasterVolume(percent);
        if (persist)
        {
            try { Db.SetSetting("MasterVolume", Player.MasterVolume.ToString()); } catch { }
        }
    }

    /// <summary>Menerapkan pengaturan tersimpan (tema, volume, perangkat audio) ke aplikasi yang sedang berjalan.</summary>
    public static void ApplySettings()
    {
        ThemeService.Apply(Db.GetSetting("Theme", "Dark"));
        Player.SetMasterVolume(Db.GetSettingInt("MasterVolume", 80));
        Player.AudioDevice = Db.GetSetting("AudioDevice", "");
    }

    public static void RaiseDataRestored() => DataRestored?.Invoke();
}
