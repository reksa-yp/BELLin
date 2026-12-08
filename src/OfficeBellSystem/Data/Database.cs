using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Data;

/// <summary>
/// Akses SQLite. Setiap operasi membuka koneksi singkat (Pooling=False) sehingga berkas database
/// bisa diganti dengan aman saat Restore dan tidak ada koneksi yang menggantung berhari-hari.
/// </summary>
public sealed class Database
{
    private readonly string _cs;
    private readonly object _gate = new();
    public string DbPath { get; }

    /// <summary>Nada bel bawaan utama: dipakai jadwal contoh dan jadwal baru.</summary>
    public const string DefaultSoundFile = "school_bell.mp3";

    public static readonly (string Name, string File)[] BuiltInSounds =
    {
        ("Bel Sekolah (Default)", DefaultSoundFile),
        ("Bel Sekolah Klasik", "bell_classic.wav"),
        ("Chime Lembut", "chime_soft.wav"),
        ("Ding Dong", "ding_dong.wav"),
        ("Sirine Pabrik", "factory_siren.wav"),
        ("Klakson Shift", "shift_horn.wav"),
        ("Pengingat Singkat", "short_reminder.wav"),
    };

    public Database(string dbPath)
    {
        DbPath = dbPath;
        _cs = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
            DefaultTimeout = 30
        }.ToString();
    }

    // ------------------------------------------------------------------ helpers
    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_cs);
        c.Open();
        return c;
    }

    private static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? tx, string sql, (string, object?)[] p)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        if (tx != null) cmd.Transaction = tx;
        foreach (var (name, value) in p)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    private int Exec(string sql, params (string, object?)[] p)
    {
        lock (_gate)
        {
            using var c = Open();
            using var cmd = Cmd(c, null, sql, p);
            return cmd.ExecuteNonQuery();
        }
    }

    private long Insert(string sql, params (string, object?)[] p)
    {
        lock (_gate)
        {
            using var c = Open();
            using var cmd = Cmd(c, null, sql, p);
            cmd.ExecuteNonQuery();
            using var idCmd = c.CreateCommand();
            idCmd.CommandText = "SELECT last_insert_rowid()";
            return Convert.ToInt64(idCmd.ExecuteScalar());
        }
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string, object?)[] p)
    {
        var list = new List<T>();
        lock (_gate)
        {
            using var c = Open();
            using var cmd = Cmd(c, null, sql, p);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(map(r));
        }
        return list;
    }

    private static string D(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTime PD(string s) => DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string TS(DateTime d) => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static TimeSpan ParseTime(string s)
    {
        return TimeSpan.TryParseExact(s, @"hh\:mm", CultureInfo.InvariantCulture, out var t) ? t : TimeSpan.Zero;
    }

    // ------------------------------------------------------------------ schema
    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        const string schema = @"
CREATE TABLE IF NOT EXISTS Settings (Key TEXT PRIMARY KEY, Value TEXT);
CREATE TABLE IF NOT EXISTS Groups (
    Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Enabled INTEGER NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS Sounds (
    Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, FilePath TEXT NOT NULL,
    IsBuiltIn INTEGER NOT NULL DEFAULT 0, DurationSec REAL NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS Schedules (
    Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, TimeOfDay TEXT NOT NULL,
    Enabled INTEGER NOT NULL DEFAULT 1, GroupId INTEGER NULL, Type INTEGER NOT NULL DEFAULT 1,
    DaysMask INTEGER NOT NULL DEFAULT 62, DateFrom TEXT NULL, DateTo TEXT NULL,
    IsSpecial INTEGER NOT NULL DEFAULT 0, ReplaceRegular INTEGER NOT NULL DEFAULT 0,
    Volume INTEGER NOT NULL DEFAULT 100, DurationSeconds INTEGER NOT NULL DEFAULT 0,
    RepeatCount INTEGER NOT NULL DEFAULT 1, GapSeconds INTEGER NOT NULL DEFAULT 2);
CREATE TABLE IF NOT EXISTS ScheduleSounds (
    ScheduleId INTEGER NOT NULL, Position INTEGER NOT NULL, SoundId INTEGER NOT NULL,
    PRIMARY KEY (ScheduleId, Position));
CREATE TABLE IF NOT EXISTS Holidays (
    Id INTEGER PRIMARY KEY AUTOINCREMENT, DateFrom TEXT NOT NULL, DateTo TEXT NOT NULL,
    Name TEXT NOT NULL, Kind TEXT NOT NULL DEFAULT 'Libur Nasional', Enabled INTEGER NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS Logs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT, Timestamp TEXT NOT NULL, OccurrenceKey TEXT NULL,
    ScheduleId INTEGER NULL, ScheduleName TEXT NULL, AudioName TEXT NULL,
    Status TEXT NOT NULL, Message TEXT NULL);
CREATE INDEX IF NOT EXISTS IX_Logs_Timestamp ON Logs(Timestamp);
CREATE INDEX IF NOT EXISTS IX_Logs_Key ON Logs(OccurrenceKey);";
        Exec(schema);
        EnsureBuiltInSounds();
    }

    /// <summary>Mendaftarkan audio bawaan (idempotent, aman dipanggil setiap start).</summary>
    private void EnsureBuiltInSounds()
    {
        foreach (var (name, file) in BuiltInSounds)
        {
            var stored = "app:Sounds/" + file;
            var exists = Query("SELECT COUNT(*) FROM Sounds WHERE FilePath=@p", r => r.GetInt32(0), ("@p", stored)).First() > 0;
            if (!exists)
                Insert("INSERT INTO Sounds(Name,FilePath,IsBuiltIn,DurationSec) VALUES(@n,@p,1,0)", ("@n", name), ("@p", stored));
        }
        MigrateDefaultBell();
    }

    /// <summary>Sekali saja: jadwal yang masih memakai bel klasik lama dialihkan ke nada default baru.</summary>
    private void MigrateDefaultBell()
    {
        if (GetSetting("DefaultBellMigrated", "0") == "1") return;
        var oldId = Query("SELECT Id FROM Sounds WHERE FilePath=@p", r => r.GetInt32(0), ("@p", "app:Sounds/bell_classic.wav"));
        var newId = Query("SELECT Id FROM Sounds WHERE FilePath=@p", r => r.GetInt32(0), ("@p", "app:Sounds/" + DefaultSoundFile));
        if (oldId.Count > 0 && newId.Count > 0)
            Exec("UPDATE ScheduleSounds SET SoundId=@n WHERE SoundId=@o", ("@n", newId[0]), ("@o", oldId[0]));
        SetSetting("DefaultBellMigrated", "1");
    }

    /// <summary>Mengisi data contoh pada pemakaian pertama (jadwal kerja Senin–Jumat + 1 grup).</summary>
    public void SeedIfFirstRun()
    {
        if (GetSetting("Seeded", "0") == "1") return;

        var groupId = (int)Insert("INSERT INTO Groups(Name,Enabled) VALUES('Shift 1',1)");
        var sounds = GetSounds();
        int Sid(string file) => sounds.First(s => s.FilePath.EndsWith(file, StringComparison.OrdinalIgnoreCase)).Id;

        var samples = new (string Time, string Name, string File)[]
        {
            ("07:55", "Persiapan kerja", DefaultSoundFile),
            ("08:00", "Mulai kerja", DefaultSoundFile),
            ("10:00", "Istirahat pagi", DefaultSoundFile),
            ("10:15", "Masuk kerja kembali", DefaultSoundFile),
            ("12:00", "Istirahat siang", DefaultSoundFile),
            ("13:00", "Mulai kerja kembali", DefaultSoundFile),
            ("15:00", "Istirahat sore", DefaultSoundFile),
            ("15:15", "Masuk kerja kembali", DefaultSoundFile),
            ("17:00", "Selesai kerja", DefaultSoundFile),
        };
        foreach (var s in samples)
        {
            SaveSchedule(new Schedule
            {
                Name = s.Name,
                TimeOfDay = ParseTime(s.Time),
                GroupId = groupId,
                Type = ScheduleType.Weekly,
                DaysMask = 62,
                Volume = 100,
                RepeatCount = 1,
                GapSeconds = 2,
                SoundIds = new List<int> { Sid(s.File) }
            });
        }

        SetSetting("State", ((int)EngineState.Running).ToString());
        SetSetting("MasterVolume", "80");
        SetSetting("Theme", "Dark");
        SetSetting("MissedPolicy", "Grace");
        SetSetting("MissedGraceMinutes", "2");
        SetSetting("LogRetentionDays", "90");
        SetSetting("Seeded", "1");
    }

    // ------------------------------------------------------------------ settings
    public string GetSetting(string key, string def = "")
    {
        var v = Query("SELECT Value FROM Settings WHERE Key=@k", r => r.IsDBNull(0) ? "" : r.GetString(0), ("@k", key));
        return v.Count == 0 ? def : v[0];
    }

    public int GetSettingInt(string key, int def)
    {
        return int.TryParse(GetSetting(key, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : def;
    }

    public bool GetSettingBool(string key, bool def)
    {
        var v = GetSetting(key, "");
        if (v == "") return def;
        return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    public void SetSetting(string key, string value)
    {
        Exec("INSERT INTO Settings(Key,Value) VALUES(@k,@v) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value",
            ("@k", key), ("@v", value));
    }

    public void SetSettingBool(string key, bool value) => SetSetting(key, value ? "1" : "0");

    // ------------------------------------------------------------------ groups
    public List<BellGroup> GetGroups()
    {
        return Query(
            @"SELECT g.Id, g.Name, g.Enabled, (SELECT COUNT(*) FROM Schedules s WHERE s.GroupId=g.Id)
              FROM Groups g ORDER BY g.Name",
            r => new BellGroup { Id = r.GetInt32(0), Name = r.GetString(1), Enabled = r.GetInt32(2) == 1, ScheduleCount = r.GetInt32(3) });
    }

    public int AddGroup(string name) => (int)Insert("INSERT INTO Groups(Name,Enabled) VALUES(@n,1)", ("@n", name));
    public void RenameGroup(int id, string name) => Exec("UPDATE Groups SET Name=@n WHERE Id=@id", ("@n", name), ("@id", id));
    public void SetGroupEnabled(int id, bool enabled) => Exec("UPDATE Groups SET Enabled=@e WHERE Id=@id", ("@e", enabled ? 1 : 0), ("@id", id));

    public void DeleteGroup(int id)
    {
        Exec("UPDATE Schedules SET GroupId=NULL WHERE GroupId=@id", ("@id", id));
        Exec("DELETE FROM Groups WHERE Id=@id", ("@id", id));
    }

    // ------------------------------------------------------------------ sounds
    public List<SoundItem> GetSounds()
    {
        return Query("SELECT Id,Name,FilePath,IsBuiltIn,DurationSec FROM Sounds ORDER BY IsBuiltIn DESC, Name",
            r => new SoundItem
            {
                Id = r.GetInt32(0),
                Name = r.GetString(1),
                FilePath = r.GetString(2),
                IsBuiltIn = r.GetInt32(3) == 1,
                DurationSec = r.GetDouble(4)
            });
    }

    public int AddSound(string name, string storedPath, double durationSec)
    {
        return (int)Insert("INSERT INTO Sounds(Name,FilePath,IsBuiltIn,DurationSec) VALUES(@n,@p,0,@d)",
            ("@n", name), ("@p", storedPath), ("@d", durationSec));
    }

    public void RenameSound(int id, string name) => Exec("UPDATE Sounds SET Name=@n WHERE Id=@id", ("@n", name), ("@id", id));
    public void SetSoundDuration(int id, double sec) => Exec("UPDATE Sounds SET DurationSec=@d WHERE Id=@id", ("@d", sec), ("@id", id));

    public int CountSoundUsage(int soundId)
    {
        return Query("SELECT COUNT(DISTINCT ScheduleId) FROM ScheduleSounds WHERE SoundId=@id", r => r.GetInt32(0), ("@id", soundId)).First();
    }

    public void DeleteSound(int id)
    {
        Exec("DELETE FROM ScheduleSounds WHERE SoundId=@id", ("@id", id));
        Exec("DELETE FROM Sounds WHERE Id=@id", ("@id", id));
    }

    // ------------------------------------------------------------------ schedules
    public List<Schedule> GetSchedules()
    {
        var groups = GetGroups().ToDictionary(g => g.Id, g => g.Name);
        var sounds = GetSounds().ToDictionary(s => s.Id, s => s.Name);

        var list = Query(
            @"SELECT Id,Name,TimeOfDay,Enabled,GroupId,Type,DaysMask,DateFrom,DateTo,IsSpecial,ReplaceRegular,
                     Volume,DurationSeconds,RepeatCount,GapSeconds
              FROM Schedules ORDER BY TimeOfDay, Name",
            r => new Schedule
            {
                Id = r.GetInt32(0),
                Name = r.GetString(1),
                TimeOfDay = ParseTime(r.GetString(2)),
                Enabled = r.GetInt32(3) == 1,
                GroupId = r.IsDBNull(4) ? null : r.GetInt32(4),
                Type = (ScheduleType)r.GetInt32(5),
                DaysMask = r.GetInt32(6),
                DateFrom = r.IsDBNull(7) ? null : PD(r.GetString(7)),
                DateTo = r.IsDBNull(8) ? null : PD(r.GetString(8)),
                IsSpecial = r.GetInt32(9) == 1,
                ReplaceRegular = r.GetInt32(10) == 1,
                Volume = r.GetInt32(11),
                DurationSeconds = r.GetInt32(12),
                RepeatCount = Math.Max(1, r.GetInt32(13)),
                GapSeconds = r.GetInt32(14)
            });

        var links = Query("SELECT ScheduleId, SoundId FROM ScheduleSounds ORDER BY ScheduleId, Position",
            r => (ScheduleId: r.GetInt32(0), SoundId: r.GetInt32(1)));
        var byId = list.ToDictionary(s => s.Id);
        foreach (var (scheduleId, soundId) in links)
            if (byId.TryGetValue(scheduleId, out var s)) s.SoundIds.Add(soundId);

        foreach (var s in list)
        {
            s.GroupName = s.GroupId.HasValue && groups.TryGetValue(s.GroupId.Value, out var gn) ? gn : "—";
            s.SoundSummary = string.Join(" + ", s.SoundIds.Select(id => sounds.TryGetValue(id, out var n) ? n : "(dihapus)"));
        }
        return list;
    }

    public int SaveSchedule(Schedule s)
    {
        lock (_gate)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();

            var ps = new (string, object?)[]
            {
                ("@name", s.Name), ("@time", s.TimeText), ("@en", s.Enabled ? 1 : 0),
                ("@grp", s.GroupId), ("@type", (int)s.Type), ("@mask", s.DaysMask),
                ("@df", s.DateFrom.HasValue ? D(s.DateFrom.Value) : null),
                ("@dt", s.DateTo.HasValue ? D(s.DateTo.Value) : null),
                ("@sp", s.IsSpecial ? 1 : 0), ("@rr", s.ReplaceRegular ? 1 : 0),
                ("@vol", s.Volume), ("@dur", s.DurationSeconds), ("@rep", s.RepeatCount), ("@gap", s.GapSeconds)
            };

            if (s.Id == 0)
            {
                using (var cmd = Cmd(c, tx,
                    @"INSERT INTO Schedules(Name,TimeOfDay,Enabled,GroupId,Type,DaysMask,DateFrom,DateTo,IsSpecial,ReplaceRegular,Volume,DurationSeconds,RepeatCount,GapSeconds)
                      VALUES(@name,@time,@en,@grp,@type,@mask,@df,@dt,@sp,@rr,@vol,@dur,@rep,@gap)", ps))
                    cmd.ExecuteNonQuery();
                using var idCmd = Cmd(c, tx, "SELECT last_insert_rowid()", Array.Empty<(string, object?)>());
                s.Id = Convert.ToInt32(idCmd.ExecuteScalar());
            }
            else
            {
                var up = ps.Concat(new (string, object?)[] { ("@id", s.Id) }).ToArray();
                using var cmd = Cmd(c, tx,
                    @"UPDATE Schedules SET Name=@name,TimeOfDay=@time,Enabled=@en,GroupId=@grp,Type=@type,DaysMask=@mask,
                        DateFrom=@df,DateTo=@dt,IsSpecial=@sp,ReplaceRegular=@rr,Volume=@vol,DurationSeconds=@dur,
                        RepeatCount=@rep,GapSeconds=@gap WHERE Id=@id", up);
                cmd.ExecuteNonQuery();
            }

            using (var del = Cmd(c, tx, "DELETE FROM ScheduleSounds WHERE ScheduleId=@id", new (string, object?)[] { ("@id", s.Id) }))
                del.ExecuteNonQuery();
            for (int i = 0; i < s.SoundIds.Count; i++)
            {
                using var ins = Cmd(c, tx, "INSERT INTO ScheduleSounds(ScheduleId,Position,SoundId) VALUES(@s,@p,@snd)",
                    new (string, object?)[] { ("@s", s.Id), ("@p", i), ("@snd", s.SoundIds[i]) });
                ins.ExecuteNonQuery();
            }
            tx.Commit();
            return s.Id;
        }
    }

    public void SetScheduleEnabled(int id, bool enabled) => Exec("UPDATE Schedules SET Enabled=@e WHERE Id=@id", ("@e", enabled ? 1 : 0), ("@id", id));

    public void DeleteSchedule(int id)
    {
        Exec("DELETE FROM ScheduleSounds WHERE ScheduleId=@id", ("@id", id));
        Exec("DELETE FROM Schedules WHERE Id=@id", ("@id", id));
    }

    /// <summary>Menghapus banyak jadwal sekaligus dalam satu transaksi (semua berhasil atau tidak sama sekali).</summary>
    public void DeleteSchedules(IEnumerable<int> ids)
    {
        lock (_gate)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();
            foreach (var id in ids)
            {
                using (var a = Cmd(c, tx, "DELETE FROM ScheduleSounds WHERE ScheduleId=@id", new (string, object?)[] { ("@id", id) }))
                    a.ExecuteNonQuery();
                using var b = Cmd(c, tx, "DELETE FROM Schedules WHERE Id=@id", new (string, object?)[] { ("@id", id) });
                b.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    /// <summary>Menjalankan beberapa perintah SQL untuk setiap id dalam satu transaksi (semua berhasil atau tidak sama sekali).</summary>
    private void ExecMany<T>(IEnumerable<T> ids, params string[] sqls)
    {
        lock (_gate)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();
            foreach (var id in ids)
                foreach (var sql in sqls)
                {
                    using var cmd = Cmd(c, tx, sql, new (string, object?)[] { ("@id", id) });
                    cmd.ExecuteNonQuery();
                }
            tx.Commit();
        }
    }

    public void DeleteSounds(IEnumerable<int> ids) =>
        ExecMany(ids, "DELETE FROM ScheduleSounds WHERE SoundId=@id", "DELETE FROM Sounds WHERE Id=@id");

    public void DeleteGroups(IEnumerable<int> ids) =>
        ExecMany(ids, "UPDATE Schedules SET GroupId=NULL WHERE GroupId=@id", "DELETE FROM Groups WHERE Id=@id");

    public void DeleteHolidays(IEnumerable<int> ids) =>
        ExecMany(ids, "DELETE FROM Holidays WHERE Id=@id");

    public void DeleteLogs(IEnumerable<long> ids) =>
        ExecMany(ids, "DELETE FROM Logs WHERE Id=@id");

    // ------------------------------------------------------------------ holidays
    public List<Holiday> GetHolidays()
    {
        return Query("SELECT Id,DateFrom,DateTo,Name,Kind,Enabled FROM Holidays ORDER BY DateFrom",
            r => new Holiday
            {
                Id = r.GetInt32(0),
                DateFrom = PD(r.GetString(1)),
                DateTo = PD(r.GetString(2)),
                Name = r.GetString(3),
                Kind = r.GetString(4),
                Enabled = r.GetInt32(5) == 1
            });
    }

    public void SaveHoliday(Holiday h)
    {
        if (h.Id == 0)
            h.Id = (int)Insert("INSERT INTO Holidays(DateFrom,DateTo,Name,Kind,Enabled) VALUES(@f,@t,@n,@k,@e)",
                ("@f", D(h.DateFrom)), ("@t", D(h.DateTo)), ("@n", h.Name), ("@k", h.Kind), ("@e", h.Enabled ? 1 : 0));
        else
            Exec("UPDATE Holidays SET DateFrom=@f,DateTo=@t,Name=@n,Kind=@k,Enabled=@e WHERE Id=@id",
                ("@f", D(h.DateFrom)), ("@t", D(h.DateTo)), ("@n", h.Name), ("@k", h.Kind), ("@e", h.Enabled ? 1 : 0), ("@id", h.Id));
    }

    public void SetHolidayEnabled(int id, bool enabled) => Exec("UPDATE Holidays SET Enabled=@e WHERE Id=@id", ("@e", enabled ? 1 : 0), ("@id", id));
    public void DeleteHoliday(int id) => Exec("DELETE FROM Holidays WHERE Id=@id", ("@id", id));

    // ------------------------------------------------------------------ logs
    public void AddLog(string status, string message, string? scheduleName = null, string? audioName = null,
                       string? occurrenceKey = null, int? scheduleId = null, DateTime? when = null)
    {
        Exec("INSERT INTO Logs(Timestamp,OccurrenceKey,ScheduleId,ScheduleName,AudioName,Status,Message) VALUES(@ts,@k,@sid,@sn,@an,@st,@m)",
            ("@ts", TS(when ?? DateTime.Now)), ("@k", occurrenceKey), ("@sid", scheduleId), ("@sn", scheduleName),
            ("@an", audioName), ("@st", status), ("@m", message));
    }

    public List<LogEntry> GetLogs(DateTime from, DateTime to, string? status, string? search, int limit)
    {
        var sb = new StringBuilder("SELECT Id,Timestamp,ScheduleName,AudioName,Status,Message FROM Logs WHERE Timestamp>=@f AND Timestamp<@t");
        var ps = new List<(string, object?)> { ("@f", D(from) + " 00:00:00"), ("@t", D(to.Date.AddDays(1)) + " 00:00:00") };
        if (!string.IsNullOrWhiteSpace(status))
        {
            sb.Append(" AND Status=@st");
            ps.Add(("@st", status));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            sb.Append(" AND (ScheduleName LIKE @q OR AudioName LIKE @q OR Message LIKE @q)");
            ps.Add(("@q", "%" + search.Trim() + "%"));
        }
        sb.Append(" ORDER BY Id DESC LIMIT @lim");
        ps.Add(("@lim", limit));

        return Query(sb.ToString(), r => new LogEntry
        {
            Id = r.GetInt64(0),
            Timestamp = DateTime.ParseExact(r.GetString(1), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            ScheduleName = r.IsDBNull(2) ? "" : r.GetString(2),
            AudioName = r.IsDBNull(3) ? "" : r.GetString(3),
            Status = r.GetString(4),
            Message = r.IsDBNull(5) ? "" : r.GetString(5)
        }, ps.ToArray());
    }

    /// <summary>Hasil kemunculan jadwal (key → "Status|Pesan") sejak waktu tertentu; dipakai untuk mencegah bel ganda.</summary>
    public List<(string Key, string Status, string Message)> GetOccurrenceResults(DateTime since)
    {
        return Query(
            "SELECT OccurrenceKey, Status, COALESCE(Message,'') FROM Logs WHERE OccurrenceKey IS NOT NULL AND Timestamp>=@s ORDER BY Id",
            r => (r.GetString(0), r.GetString(1), r.GetString(2)),
            ("@s", TS(since)));
    }

    public int PurgeLogs(int keepDays)
    {
        return Exec("DELETE FROM Logs WHERE Timestamp<@c", ("@c", TS(DateTime.Now.AddDays(-Math.Max(1, keepDays)))));
    }

    public void ClearLogs() => Exec("DELETE FROM Logs");

    // ------------------------------------------------------------------ backup
    /// <summary>Salinan konsisten database (VACUUM INTO) ke berkas tujuan.</summary>
    public void BackupTo(string targetFile)
    {
        if (File.Exists(targetFile)) File.Delete(targetFile);
        var escaped = targetFile.Replace("'", "''");
        lock (_gate)
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "VACUUM INTO '" + escaped + "'";
            cmd.ExecuteNonQuery();
        }
    }
}
