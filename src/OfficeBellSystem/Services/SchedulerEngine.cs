using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OfficeBellSystem.Data;
using OfficeBellSystem.Models;

namespace OfficeBellSystem.Services;

public sealed class Occurrence
{
    public Schedule Schedule { get; init; } = null!;
    public DateTime Time { get; init; }
    public string? SkipReason { get; init; }
    public string Key => Schedule.Id + "|" + Time.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "|" + Time.ToString("HHmm", CultureInfo.InvariantCulture);
}

/// <summary>
/// Scheduling engine internal (tanpa Windows Task Scheduler).
///
/// Cara kerja:
///  - Satu loop PeriodicTimer (1 detik) di thread pool, terpisah dari UI sehingga tetap berjalan saat jendela disembunyikan.
///  - Setiap tick memeriksa jendela waktu (lastCheck, now]. Semua kemunculan jadwal di dalam jendela itu diproses.
///    Dengan begitu tidak ada jadwal yang hilang saat timer terlambat, komputer sleep, jam Windows dimajukan,
///    atau terjadi pergantian hari.
///  - Jika jam dimundurkan, lastCheck ikut dimundurkan; kunci kemunculan (jadwal|tanggal|jam) mencegah bel berbunyi dua kali.
///  - Saat aplikasi dibuka kembali, lastCheck terakhir dibaca dari database sehingga jadwal yang terlewat saat aplikasi mati
///    diputuskan berdasarkan kebijakan pengguna (lewati / bunyikan jika masih dalam toleransi).
/// </summary>
public sealed class SchedulerEngine : IDisposable
{
    private sealed class Snapshot
    {
        public List<Schedule> Schedules = new();
        public Dictionary<int, BellGroup> Groups = new();
        public Dictionary<int, SoundItem> Sounds = new();
        public List<Holiday> Holidays = new();
        public ConcurrentDictionary<DateTime, List<Occurrence>> DayCache = new();
    }

    private readonly Database _db;
    private readonly BellPlayer _player;
    private volatile Snapshot _snap = new();
    private readonly ConcurrentDictionary<string, string> _results = new(); // key -> "Status|Pesan"

    private DateTime _lastCheck;
    private DateTime _lastPersist = DateTime.MinValue;
    private DateTime _lastPrune = DateTime.MinValue;
    private bool _policySkip;
    private int _graceSeconds = 120;

    private CancellationTokenSource? _cts;
    private Task? _loop;
    private Timer? _watchdog;
    private volatile bool _disposed;
    private volatile EngineState _state = EngineState.Running;

    public EngineState State => _state;
    public event Action<EngineState>? StateChanged;
    /// <summary>Dipicu saat jadwal dimuat ulang atau ada hasil pemutaran baru. Dapat dipanggil dari thread mana pun.</summary>
    public event Action? PlanChanged;

    public SchedulerEngine(Database db, BellPlayer player)
    {
        _db = db;
        _player = player;
        _player.JobFinished += OnJobFinished;
    }

    // ------------------------------------------------------------------ lifecycle
    public void Start()
    {
        _state = (EngineState)_db.GetSettingInt("State", (int)EngineState.Running);

        // Pulihkan hasil pemutaran 2 hari terakhir agar tidak ada bel ganda setelah restart.
        foreach (var (key, status, message) in _db.GetOccurrenceResults(DateTime.Now.AddDays(-2)))
            _results[key] = status + "|" + message;

        Reload();

        var persisted = _db.GetSetting("LastCheck", "");
        if (DateTime.TryParseExact(persisted, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last)
            && last <= DateTime.Now)
        {
            _lastCheck = last;
            var down = DateTime.Now - last;
            if (down.TotalSeconds > 20)
                SafeLog("Info", "Aplikasi aktif kembali setelah tidak berjalan selama " + Format(down) + ". Jadwal yang terlewat diproses sesuai kebijakan.");
        }
        else
        {
            _lastCheck = DateTime.Now;
        }

        SafeLog("Info", "Aplikasi dimulai. Status sistem: " + _state);
        StartLoop();
        _watchdog = new Timer(_ => EnsureLoopAlive(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    private void StartLoop()
    {
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _loop = Task.Run(() => LoopAsync(ct));
    }

    private void EnsureLoopAlive()
    {
        if (_disposed) return;
        try
        {
            if (_loop == null || _loop.IsCompleted)
            {
                SafeLog("Info", "Scheduling engine dimulai ulang oleh watchdog.");
                StartLoop();
            }
        }
        catch { }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                try { Tick(); }
                catch (Exception ex) { SafeLog("Failed", "Kesalahan pada scheduler: " + ex.Message); }
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _watchdog?.Dispose(); } catch { }
        try { _cts?.Cancel(); } catch { }
        PersistCheckpoint(true);
        try { _db.AddLog("Info", "Aplikasi ditutup."); } catch { }
    }

    // ------------------------------------------------------------------ control (Play/Pause/Resume/Stop)
    public void Play() => SetState(EngineState.Running);

    public void Pause()
    {
        if (_state != EngineState.Running) return;
        SetState(EngineState.Paused);
        _player.StopAll("Pause");
    }

    public void Resume()
    {
        if (_state == EngineState.Paused) SetState(EngineState.Running);
    }

    public void Stop()
    {
        SetState(EngineState.Stopped);
        _player.StopAll("Stop");
    }

    private void SetState(EngineState s)
    {
        if (_state == s) return;
        _state = s;
        try { _db.SetSetting("State", ((int)s).ToString()); } catch { }
        SafeLog("Info", "Status sistem diubah menjadi " + s);
        StateChanged?.Invoke(s);
        PlanChanged?.Invoke();
    }

    /// <summary>Dipanggil setelah Restore: reset titik pemeriksaan agar jadwal lama tidak dianggap terlewat.</summary>
    public void AfterRestore()
    {
        _results.Clear();
        _lastCheck = DateTime.Now;
        try { _db.SetSetting("State", ((int)_state).ToString()); } catch { }
        PersistCheckpoint(true);
        Reload();
    }

    public void NotifySystemEvent(string message) => SafeLog("Info", message);

    // ------------------------------------------------------------------ data
    public void Reload()
    {
        var snap = new Snapshot
        {
            Schedules = _db.GetSchedules(),
            Groups = _db.GetGroups().ToDictionary(g => g.Id),
            Sounds = _db.GetSounds().ToDictionary(s => s.Id),
            Holidays = _db.GetHolidays()
        };
        _snap = snap;
        _policySkip = _db.GetSetting("MissedPolicy", "Grace") == "Skip";
        _graceSeconds = Math.Max(10, _db.GetSettingInt("MissedGraceMinutes", 2) * 60);
        PlanChanged?.Invoke();
    }

    // ------------------------------------------------------------------ tick
    private void Tick()
    {
        var now = DateTime.Now;

        if (_lastCheck - now > TimeSpan.FromSeconds(1))
        {
            // Jam Windows dimundurkan. Mulai ulang pemeriksaan dari waktu baru; kunci kemunculan mencegah bel ganda.
            SafeLog("Info", "Perubahan jam sistem (mundur " + Format(_lastCheck - now) + ") terdeteksi.");
            _lastCheck = now;
            PersistCheckpoint(true);
            return;
        }

        if (now > _lastCheck)
        {
            var from = _lastCheck;
            if (now - from > TimeSpan.FromHours(24)) from = now.AddHours(-24);
            if (now - _lastCheck > TimeSpan.FromSeconds(10))
                SafeLog("Info", "Lompatan waktu " + Format(now - _lastCheck) + " terdeteksi (sleep/ubah jam/aplikasi tertahan). Memeriksa jadwal yang terlewat.");

            ProcessWindow(from, now);
            _lastCheck = now;
        }

        if ((now - _lastPersist).TotalSeconds >= 30) PersistCheckpoint(false);
        if ((now - _lastPrune).TotalHours >= 6) Prune(now);
    }

    private void ProcessWindow(DateTime from, DateTime now)
    {
        var snap = _snap;
        for (var d = from.Date; d <= now.Date; d = d.AddDays(1))
        {
            foreach (var occ in GetDay(snap, d).Where(o => o.Time > from && o.Time <= now).OrderBy(o => o.Time))
                Handle(occ, snap, now);
        }
    }

    private void Handle(Occurrence o, Snapshot snap, DateTime now)
    {
        var key = o.Key;
        if (!_results.TryAdd(key, "Queued|")) return; // sudah diproses → tidak boleh bunyi dua kali

        if (_state != EngineState.Running)
        {
            Record(o, "Skipped", "Sistem dalam status " + _state + " saat jadwal tiba");
            return;
        }
        if (o.SkipReason != null)
        {
            Record(o, "Skipped", o.SkipReason);
            return;
        }

        var late = now - o.Time;
        var allowed = TimeSpan.FromSeconds(_policySkip ? 10 : Math.Max(10, _graceSeconds));
        if (late > allowed)
        {
            Record(o, "Skipped", "Terlewat " + Format(late) + " (melebihi toleransi " + Format(allowed) + ")");
            return;
        }

        var sounds = o.Schedule.SoundIds
            .Select(id => snap.Sounds.TryGetValue(id, out var s) ? new BellSound(s.Name, AppPaths.ResolveSoundPath(s.FilePath)) : null)
            .Where(s => s != null).Select(s => s!).ToList();
        if (sounds.Count == 0)
        {
            Record(o, "Failed", "Jadwal tidak memiliki file suara yang valid");
            return;
        }

        _player.Enqueue(new BellJob
        {
            Key = key,
            ScheduleId = o.Schedule.Id,
            ScheduleName = o.Schedule.Name,
            Scheduled = o.Time,
            Sounds = sounds,
            Volume = o.Schedule.Volume,
            DurationSeconds = o.Schedule.DurationSeconds,
            RepeatCount = o.Schedule.RepeatCount,
            GapSeconds = o.Schedule.GapSeconds
        });
    }

    // ------------------------------------------------------------------ hasil & log
    private void Record(Occurrence o, string status, string message)
    {
        _results[o.Key] = status + "|" + message;
        try
        {
            _db.AddLog(status, message, o.Schedule.Name, "", o.Key, o.Schedule.Id);
        }
        catch { }
        PlanChanged?.Invoke();
    }

    private void OnJobFinished(BellJob job, string status, string message)
    {
        _results[job.Key] = status + "|" + message;
        try
        {
            _db.AddLog(status, message, job.ScheduleName, job.AudioNames, job.Key, job.ScheduleId);
        }
        catch { }
        PlanChanged?.Invoke();
    }

    private void SafeLog(string status, string message)
    {
        try { _db.AddLog(status, message); } catch { }
    }

    private void PersistCheckpoint(bool force)
    {
        try
        {
            _db.SetSetting("LastCheck", _lastCheck.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            _lastPersist = DateTime.Now;
        }
        catch { }
    }

    private void Prune(DateTime now)
    {
        _lastPrune = now;
        try
        {
            var cutoff = now.Date.AddDays(-3);
            foreach (var key in _results.Keys.ToList())
            {
                var parts = key.Split('|');
                if (parts.Length == 3 && DateTime.TryParseExact(parts[1], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d < cutoff)
                    _results.TryRemove(key, out _);
            }
            _db.PurgeLogs(_db.GetSettingInt("LogRetentionDays", 90));
        }
        catch { }
    }

    // ------------------------------------------------------------------ perencanaan harian
    private List<Occurrence> GetDay(Snapshot snap, DateTime date)
    {
        var d = date.Date;
        if (snap.DayCache.Count > 16) snap.DayCache.Clear();
        return snap.DayCache.GetOrAdd(d, day => ResolveDay(snap, day));
    }

    private static List<Occurrence> ResolveDay(Snapshot snap, DateTime d)
    {
        var result = new List<Occurrence>();
        var holiday = snap.Holidays.FirstOrDefault(h => h.Enabled && h.DateFrom.Date <= d && d <= h.DateTo.Date);
        var applicable = snap.Schedules.Where(s => s.Enabled && s.AppliesOn(d)).ToList();

        bool GroupOn(Schedule s) => !s.GroupId.HasValue || !snap.Groups.TryGetValue(s.GroupId.Value, out var g) || g.Enabled;

        // Jadwal khusus yang "menggantikan reguler": tanpa grup = menggantikan semua jadwal reguler hari itu,
        // dengan grup = menggantikan jadwal reguler pada grup yang sama.
        var replacers = applicable.Where(s => s.IsSpecial && s.ReplaceRegular && GroupOn(s)).ToList();

        foreach (var s in applicable.OrderBy(x => x.TimeOfDay).ThenBy(x => x.Name))
        {
            string? reason = null;
            if (holiday != null)
                reason = "Hari libur: " + holiday.Name + " (" + holiday.Kind + ")";
            else if (!GroupOn(s))
                reason = "Grup '" + snap.Groups[s.GroupId!.Value].Name + "' dinonaktifkan";
            else if (!s.IsSpecial && replacers.Any(r => !r.GroupId.HasValue || r.GroupId == s.GroupId))
                reason = "Digantikan jadwal khusus";

            result.Add(new Occurrence { Schedule = s, Time = d + s.TimeOfDay, SkipReason = reason });
        }
        return result;
    }

    public Occurrence? GetNext(DateTime now)
    {
        var snap = _snap;
        for (int i = 0; i < 15; i++)
        {
            foreach (var o in GetDay(snap, now.Date.AddDays(i)).OrderBy(x => x.Time))
            {
                if (o.Time > now && o.SkipReason == null && !_results.ContainsKey(o.Key))
                    return o;
            }
        }
        return null;
    }

    public List<PlanItem> GetPlan(DateTime date)
    {
        var snap = _snap;
        var now = DateTime.Now;
        var next = date.Date == now.Date ? GetNext(now) : null;
        var list = new List<PlanItem>();

        foreach (var o in GetDay(snap, date).OrderBy(x => x.Time))
        {
            var sounds = string.Join(" + ", o.Schedule.SoundIds.Select(id => snap.Sounds.TryGetValue(id, out var s) ? s.Name : Loc.T("(dihapus)")));
            string state, text;

            if (_results.TryGetValue(o.Key, out var res))
            {
                var parts = res.Split('|', 2);
                var status = parts[0];
                var msg = parts.Length > 1 ? parts[1] : "";
                switch (status)
                {
                    case "Success": state = "ok"; text = Loc.T("Dibunyikan"); break;
                    case "Failed": state = "fail"; text = Loc.T("Gagal: ") + Loc.T(msg); break;
                    case "Stopped": state = "skip"; text = Loc.T("Dihentikan"); break;
                    case "Queued": state = "next"; text = Loc.T("Sedang diputar"); break;
                    default: state = "skip"; text = Loc.T("Dilewati: ") + Loc.T(msg); break;
                }
            }
            else if (o.SkipReason != null)
            {
                state = "skip"; text = Loc.T("Tidak berbunyi: ") + Loc.T(o.SkipReason);
            }
            else if (o.Time > now)
            {
                bool isNext = next != null && next.Key == o.Key;
                state = isNext ? "next" : "wait";
                text = Loc.T(isNext ? "Berikutnya" : "Menunggu");
            }
            else
            {
                state = "skip"; text = Loc.T("Tidak tercatat");
            }

            list.Add(new PlanItem { Time = o.Time, Name = o.Schedule.Name, Sounds = sounds, State = state, StatusText = text });
        }
        return list;
    }

    private static string Format(TimeSpan t)
    {
        t = t.Duration();
        if (t.TotalHours >= 1) return ((int)t.TotalHours) + " jam " + t.Minutes + " menit";
        if (t.TotalMinutes >= 1) return t.Minutes + " menit " + t.Seconds + " detik";
        return t.Seconds + " detik";
    }
}
