using System;
using Microsoft.Win32;

namespace OfficeBellSystem.Services;

/// <summary>
/// Auto-start saat login Windows memakai Registry Run milik pengguna (HKCU).
/// Tidak memakai Windows Task Scheduler dan tidak membutuhkan hak Administrator.
/// </summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "BELLin";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return key?.GetValue(ValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch { return false; }
    }

    public static void Enable()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Path aplikasi tidak diketahui.");
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        key.SetValue(ValueName, "\"" + exe + "\" --minimized", RegistryValueKind.String);
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        key?.DeleteValue(ValueName, false);
    }

    /// <summary>Jika sudah aktif, perbarui path (mis. aplikasi dipindah/di-update) agar tetap valid.</summary>
    public static void RefreshIfEnabled()
    {
        try
        {
            if (IsEnabled()) Enable();
        }
        catch { }
    }
}
