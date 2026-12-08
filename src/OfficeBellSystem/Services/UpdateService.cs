using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OfficeBellSystem.Services;

public sealed class UpdateInfo
{
    public Version Version { get; init; } = new(1, 0, 0);
    public string Tag { get; init; } = "";
    public string Notes { get; init; } = "";
    public string PageUrl { get; init; } = AppInfo.ReleasesPage;
    public string? DownloadUrl { get; init; }
    public string? FileName { get; init; }
    public long Size { get; init; }
    /// <summary>SHA-256 (hex) dari GitHub bila tersedia; dipakai untuk memastikan file tidak rusak.</summary>
    public string? Sha256 { get; init; }
}

/// <summary>Memeriksa rilis terbaru di GitHub dan mengunduh installer-nya.</summary>
public static class UpdateService
{
    private static readonly HttpClient Http = CreateClient(TimeSpan.FromSeconds(20));

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var c = new HttpClient { Timeout = timeout };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BELLin-Updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Mengembalikan info update jika ada versi lebih baru, atau null jika sudah terbaru. Melempar exception jika gagal terhubung.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync(AppInfo.LatestReleaseApi, ct).ConfigureAwait(true);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException("GitHub membalas status " + (int)resp.StatusCode + ".");

        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(true);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        if (!TryParseTag(tag, out var version)) return null;
        if (version <= AppInfo.Current) return null;

        string? url = null, file = null, sha = null;
        long size = 0;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in assets.EnumerateArray())
            {
                var name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (!name.StartsWith("BELLin-Setup", StringComparison.OrdinalIgnoreCase) ||
                    !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;

                file = name;
                url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var sz) ? sz : 0;
                if (a.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String)
                {
                    var digest = d.GetString() ?? "";
                    if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) sha = digest.Substring(7);
                }
                break;
            }
        }

        return new UpdateInfo
        {
            Version = version,
            Tag = tag,
            Notes = (root.TryGetProperty("body", out var b) ? b.GetString() : null)?.Trim() ?? "",
            PageUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? AppInfo.ReleasesPage : AppInfo.ReleasesPage,
            DownloadUrl = url,
            FileName = file,
            Size = size,
            Sha256 = sha
        };
    }

    public static bool TryParseTag(string tag, out Version version)
    {
        version = new Version(0, 0, 0);
        var text = (tag ?? "").Trim().TrimStart('v', 'V');
        if (!Version.TryParse(text, out var v)) return false;
        version = AppInfo.Normalize(v);
        return true;
    }

    /// <summary>Mengunduh installer ke folder temp dan mengembalikan path-nya. progress bernilai 0..1.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double> progress, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(info.DownloadUrl))
            throw new InvalidOperationException("File installer tidak ditemukan pada rilis ini.");

        var dir = Path.Combine(Path.GetTempPath(), "BELLin-update");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, string.IsNullOrEmpty(info.FileName) ? "BELLin-Setup.exe" : info.FileName);

        using var client = CreateClient(Timeout.InfiniteTimeSpan);
        using var resp = await client.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(true);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? info.Size;

        await using (var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(true))
        await using (var dst = File.Create(path))
        {
            var buffer = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(true)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(true);
                done += n;
                if (total > 0) progress.Report(Math.Min(1.0, (double)done / total));
            }
        }

        if (!string.IsNullOrEmpty(info.Sha256))
        {
            string hash;
            await using (var fs = File.OpenRead(path))
                hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(true));
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(path); } catch { }
                throw new InvalidDataException("File unduhan rusak (checksum tidak cocok). Coba unduh lagi.");
            }
        }
        return path;
    }
}
