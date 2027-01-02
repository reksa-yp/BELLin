using System;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace OfficeBellSystem.Services;

/// <summary>
/// Rating untuk situs ASKER. Diajak 3 hari setelah BELLin pertama dibuka, lalu tiap 3 hari sampai PC ini menilai.
/// Perangkat dikenali dari kode yang sama dengan kode donasi, jadi satu PC hanya menilai satu kali.
/// </summary>
public static class RatingService
{
    internal static string Server = "https://pinapdf-donasi.reksayp.workers.dev";
    private const string RatedKey = "Rated", NextKey = "RateNext";
    private static readonly TimeSpan Every = TimeSpan.FromDays(3);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static bool IsRated => AppServices.RealDb.GetSettingBool(RatedKey, false);

    /// <summary>Menunda ajakan berikutnya 3 hari dari sekarang.</summary>
    public static void Later() => SetNext(DateTime.UtcNow + Every);

    internal static void SetNext(DateTime utc) => AppServices.RealDb.SetSetting(NextKey, utc.ToString("o", CultureInfo.InvariantCulture));

    /// <summary>Sudah waktunya mengajak? Tanpa internet jawabannya tidak, dan dicoba lagi lain kali.</summary>
    public static async Task<bool> IsDueAsync()
    {
        if (IsRated) return false;
        if (!DateTime.TryParse(AppServices.RealDb.GetSetting(NextKey, ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var next)) { Later(); return false; }
        if (DateTime.UtcNow < next) return false;
        try
        {
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(Server + "/sudah?kode=" + DonationService.Code));
            if (!doc.RootElement.GetProperty("ok").GetBoolean()) return true;
            AppServices.RealDb.SetSettingBool(RatedKey, true); // pernah menilai sebelum pasang ulang
        }
        catch { }
        return false;
    }

    /// <summary>Hasil: ok, sudah, nama, link, terlalu sering, atau error.</summary>
    public static async Task<string> SendAsync(int stars, string name, bool anonymous, string review)
    {
        try
        {
            var body = JsonSerializer.Serialize(new { perangkat = DonationService.Code, bintang = stars, nama = anonymous ? "" : name, anonim = anonymous, ulasan = review });
            using var res = await Http.PostAsync(Server + "/nilai", new StringContent(body, Encoding.UTF8, "text/plain"));
            string why = "ok";
            if (!res.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                why = doc.RootElement.GetProperty("error").GetString() ?? "error";
            }
            if (why is "ok" or "sudah") AppServices.RealDb.SetSettingBool(RatedKey, true);
            return why;
        }
        catch { return "error"; }
    }
}
