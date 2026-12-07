using System;
using System.Globalization;

namespace OfficeBellSystem.Services;

/// <summary>Parsing input tanggal dan jam yang diketik pengguna.</summary>
public static class DateInput
{
    private static readonly string[] DateFormats = { "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "yyyy-MM-dd" };
    private static readonly string[] TimeFormats = { "H\\:mm", "HH\\:mm", "H\\.mm", "HH\\.mm" };

    public static bool TryParseDate(string? text, out DateTime date) =>
        DateTime.TryParseExact((text ?? "").Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static bool TryParseTime(string? text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        var t = (text ?? "").Trim().Replace('.', ':');
        if (!DateTime.TryParseExact(t, new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return false;
        time = dt.TimeOfDay;
        return true;
    }

    public static string FormatDate(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
