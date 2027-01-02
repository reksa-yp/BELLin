using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace OfficeBellSystem.Services;

/// <summary>
/// Konfirmasi donasi Saweria. Kode PC ditulis donatur di kolom pesan, lalu BELLin bertanya ke server ASKER
/// apakah kode itu sudah berdonasi. Yang dikirim hanya kodenya. Tidak ada fitur yang dikunci.
/// </summary>
public static class DonationService
{
    private const string Server = "https://pinapdf-donasi.reksayp.workers.dev";
    private const string Abc = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string DonatedKey = "DonatedCode";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static DispatcherTimer? _timer;
    private static DateTime _until;
    private static bool _busy;
    private static string? _code;

    /// <summary>Dipanggil di thread UI saat donasi PC ini pertama kali terkonfirmasi.</summary>
    public static event Action? Confirmed;

    /// <summary>Contoh: BELL-7KQ4-M2XP. Dibuat dari ID Windows yang di-hash, jadi tetap sama setelah pasang ulang.</summary>
    public static string Code => _code ??= MakeCode();

    public static bool IsDonated => AppServices.RealDb.GetSetting(DonatedKey, "") == Code;

    public static bool IsWaiting => _timer != null;

    private static string MakeCode()
    {
        string seed = "";
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            seed = key?.GetValue("MachineGuid") as string ?? "";
        }
        catch { }
        if (seed.Length == 0)
        {
            seed = AppServices.RealDb.GetSetting("DonationSeed", "");
            if (seed.Length == 0) AppServices.RealDb.SetSetting("DonationSeed", seed = Guid.NewGuid().ToString());
        }
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("BELLin donasi " + seed));
        var sb = new StringBuilder("BELL");
        for (int i = 0; i < 8; i++)
        {
            if (i % 4 == 0) sb.Append('-');
            sb.Append(Abc[hash[i] & 31]);
        }
        return sb.ToString();
    }

    /// <summary>true = sudah donasi, false = belum, null = server tidak bisa dihubungi.</summary>
    public static async Task<bool?> CheckAsync()
    {
        if (IsDonated) return true;
        try
        {
            var json = await Http.GetStringAsync(Server + "/cek?kode=" + Code).ConfigureAwait(true);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.GetProperty("ok").GetBoolean()) return false;
        }
        catch { return null; }
        MarkDonated();
        return true;
    }

    /// <summary>Setelah Saweria dibuka: cek tiap 6 detik selama 30 menit, walau popup sudah ditutup.</summary>
    public static void WaitForDonation()
    {
        _until = DateTime.Now.AddMinutes(30);
        if (_timer != null || IsDonated) return;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _timer.Tick += async (_, _) =>
        {
            if (DateTime.Now > _until) { StopWaiting(); return; }
            if (_busy) return;
            _busy = true;
            try { await CheckAsync(); } finally { _busy = false; }
        };
        _timer.Start();
    }

    private static void StopWaiting()
    {
        _timer?.Stop();
        _timer = null;
    }

    internal static void MarkDonated()
    {
        StopWaiting();
        if (IsDonated) return;
        AppServices.RealDb.SetSetting(DonatedKey, Code);
        Confirmed?.Invoke();
    }
}
