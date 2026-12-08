using System;
using System.Diagnostics;
using System.Reflection;

namespace OfficeBellSystem.Services;

/// <summary>Informasi tetap aplikasi: nama, pemilik, kontak, tautan dukungan, dan versi berjalan.</summary>
public static class AppInfo
{
    public const string Name = "BELLin";
    public const string Owner = "ASKER";
    public const string Email = "admin@hdt-bersama.web.id";
    public const string SaweriaUrl = "https://saweria.co/reksayp";
    public const string SaweriaText = "saweria.co/reksayp";

    /// <summary>Rilis terbaru di GitHub (repo publik, tanpa token).</summary>
    public const string LatestReleaseApi = "https://api.github.com/repos/reksa-yp/BELLin/releases/latest";
    public const string ReleasesPage = "https://github.com/reksa-yp/BELLin/releases";

    public static Version Current { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version);

    /// <summary>Contoh: 1.0.12</summary>
    public static string VersionText => Current.ToString(3);

    /// <summary>Menyamakan versi ke tiga komponen (mayor.minor.build) agar perbandingan tidak terkecoh revisi.</summary>
    public static Version Normalize(Version? v) =>
        new Version(v?.Major ?? 1, Math.Max(0, v?.Minor ?? 0), Math.Max(0, v?.Build ?? 0));

    public static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("OpenUrl " + url + ": " + ex.Message);
        }
    }
}
