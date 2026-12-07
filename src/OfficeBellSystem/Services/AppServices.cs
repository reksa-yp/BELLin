using System;
using OfficeBellSystem.Data;

namespace OfficeBellSystem.Services;

/// <summary>Titik akses sederhana ke layanan inti aplikasi (database, pemutar audio, scheduling engine).</summary>
public static class AppServices
{
    public static Database Db { get; set; } = null!;
    public static BellPlayer Player { get; set; } = null!;
    public static SchedulerEngine Engine { get; set; } = null!;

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
