using System;
using OfficeBellSystem.Services;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OfficeBellSystem.Models;

public enum EngineState { Stopped = 0, Running = 1, Paused = 2 }

public enum ScheduleType { Daily = 0, Weekly = 1, Date = 2 }

public sealed class SoundItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Path tersimpan: "app:Sounds/x.wav" (bawaan), "data:Sounds/x.mp3" (kustom, di folder data), atau path absolut.</summary>
    public string FilePath { get; set; } = "";
    public bool IsBuiltIn { get; set; }
    public double DurationSec { get; set; }

    public string Kind => Loc.T(IsBuiltIn ? "Bawaan" : "Kustom");
    public string DurationText => DurationSec <= 0
        ? "-"
        : TimeSpan.FromSeconds(DurationSec).ToString(DurationSec >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
    public string DisplayPath => OfficeBellSystem.Services.AppPaths.ResolveSoundPath(FilePath);
    public bool FileExists => System.IO.File.Exists(DisplayPath);
    public string FileStatus => Loc.T(FileExists ? "Tersedia" : "File hilang");

    public override string ToString() => Name;
}

public sealed class BellGroup
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int ScheduleCount { get; set; }
}

public sealed class Holiday
{
    public int Id { get; set; }
    public DateTime DateFrom { get; set; } = DateTime.Today;
    public DateTime DateTo { get; set; } = DateTime.Today;
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Libur Nasional";
    public string KindText => Loc.T(Kind);
    public bool Enabled { get; set; } = true;

    public string RangeText => DateFrom.Date == DateTo.Date
        ? DateFrom.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
        : DateFrom.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " – " + DateTo.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}

public sealed class Schedule
{
    public static readonly string[] DayShort = { "Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab" }; // indeks = (int)DayOfWeek
    public static string DayName(int d) => Loc.T(DayShort[d]);
    public static readonly int[] DayOrderMonFirst = { 1, 2, 3, 4, 5, 6, 0 };

    public int Id { get; set; }
    public string Name { get; set; } = "";
    public TimeSpan TimeOfDay { get; set; } = new TimeSpan(8, 0, 0);
    public bool Enabled { get; set; } = true;
    public int? GroupId { get; set; }
    public ScheduleType Type { get; set; } = ScheduleType.Weekly;
    /// <summary>Bit ke-n aktif jika hari (DayOfWeek)n termasuk. Sen–Jum = 62, semua hari = 127.</summary>
    public int DaysMask { get; set; } = 62;
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public bool IsSpecial { get; set; }
    public bool ReplaceRegular { get; set; }
    public int Volume { get; set; } = 100;
    public int DurationSeconds { get; set; }
    public int RepeatCount { get; set; } = 1;
    public int GapSeconds { get; set; } = 2;
    public List<int> SoundIds { get; set; } = new();

    // Hanya untuk tampilan
    public string GroupName { get; set; } = "";
    public string SoundSummary { get; set; } = "";

    public string TimeText => TimeOfDay.Hours.ToString("00") + ":" + TimeOfDay.Minutes.ToString("00");
    public string KindText => Loc.T(IsSpecial ? (ReplaceRegular ? "Khusus (ganti reguler)" : "Khusus") : "Reguler");

    public string WhenText
    {
        get
        {
            switch (Type)
            {
                case ScheduleType.Daily:
                    return Loc.T("Setiap hari");
                case ScheduleType.Weekly:
                    if ((DaysMask & 127) == 127) return Loc.T("Setiap hari");
                    var names = DayOrderMonFirst.Where(d => ((DaysMask >> d) & 1) == 1).Select(d => DayName(d));
                    var joined = string.Join(", ", names);
                    return joined.Length == 0 ? Loc.T("(tidak ada hari)") : joined;
                default:
                    if (!DateFrom.HasValue) return Loc.T("(tanggal belum diisi)");
                    var from = DateFrom.Value;
                    var to = DateTo ?? from;
                    return from.Date == to.Date
                        ? from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                        : from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " – " + to.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }
        }
    }

    public bool AppliesOn(DateTime date)
    {
        var d = date.Date;
        switch (Type)
        {
            case ScheduleType.Daily:
                return true;
            case ScheduleType.Weekly:
                return ((DaysMask >> (int)d.DayOfWeek) & 1) == 1;
            default:
                if (!DateFrom.HasValue) return false;
                var from = DateFrom.Value.Date;
                var to = (DateTo ?? DateFrom).Value.Date;
                return d >= from && d <= to;
        }
    }

    public Schedule Clone()
    {
        var c = (Schedule)MemberwiseClone();
        c.SoundIds = new List<int>(SoundIds);
        return c;
    }
}

public sealed class LogEntry
{
    public long Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string ScheduleName { get; set; } = "";
    public string AudioName { get; set; } = "";
    public string Status { get; set; } = "";
    public string Message { get; set; } = "";
    public string MessageText => Loc.T(Message);
    public string TimestampText => Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

/// <summary>Baris pada tabel "Jadwal Hari Ini" di dashboard.</summary>
public sealed class PlanItem
{
    public DateTime Time { get; set; }
    public string TimeText => Time.ToString("HH:mm", CultureInfo.InvariantCulture);
    public string Name { get; set; } = "";
    public string Sounds { get; set; } = "";
    public string StatusText { get; set; } = "";
    /// <summary>ok | fail | skip | wait | next</summary>
    public string State { get; set; } = "wait";
}
