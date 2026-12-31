using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace OfficeBellSystem.Services;

public sealed record BellSound(string Name, string Path);

public sealed class BellJob
{
    public string Key { get; init; } = "";
    public int ScheduleId { get; init; }
    public string ScheduleName { get; init; } = "";
    public DateTime Scheduled { get; init; }
    public List<BellSound> Sounds { get; init; } = new();
    public int Volume { get; init; } = 100;          // 0-100 (per jadwal)
    public int DurationSeconds { get; init; }         // 0 = putar penuh; >0 = batas waktu (diulang/loop jika file lebih pendek)
    public int RepeatCount { get; init; } = 1;
    public int GapSeconds { get; init; }
    internal int Epoch { get; set; }

    public string AudioNames => string.Join(", ", Sounds.Select(s => s.Name));
}

/// <summary>Memutar audio bel di thread tersendiri (antrean berurutan), tidak pernah memblokir UI maupun scheduler.</summary>
public sealed class BellPlayer : IDisposable
{
    private readonly BlockingCollection<BellJob> _queue = new();
    private readonly Thread _worker;
    private readonly object _ctsLock = new();
    private CancellationTokenSource? _jobCts;
    private int _epoch;

    private volatile AudioFileReader? _activeReader;
    private volatile int _activeBaseVolume = 100;
    private int _masterVolume = 80;

    private CancellationTokenSource? _previewCts;
    private readonly object _previewLock = new();

    public string AudioDevice { get; set; } = "";
    public BellJob? Current { get; private set; }
    public bool IsPreviewing { get; private set; }

    public event Action? PlaybackChanged;
    /// <summary>(job, status: Success|Failed|Stopped|Skipped, pesan)</summary>
    public event Action<BellJob, string, string>? JobFinished;
    public event Action<string>? PreviewFailed;
    /// <summary>Suara pratinjau yang mulai diputar: (urutan mulai 1, jumlah suara, nama).</summary>
    public event Action<int, int, string>? PreviewStep;
    /// <summary>Berapa kali pratinjau dimulai sejak aplikasi berjalan (dipakai panduan interaktif).</summary>
    public int PreviewCount { get; private set; }
    /// <summary>Pengganti perangkat audio, hanya untuk pengujian otomatis.</summary>
    internal static Func<IWavePlayer>? OutputFactory { get; set; }

    public int MasterVolume => Volatile.Read(ref _masterVolume);

    public BellPlayer()
    {
        _worker = new Thread(WorkerLoop) { IsBackground = true, Name = "BellPlayer" };
        _worker.Start();
    }

    public void SetMasterVolume(int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        Volatile.Write(ref _masterVolume, percent);
        var r = _activeReader;
        if (r != null)
        {
            try { r.Volume = Effective(_activeBaseVolume); } catch { /* reader sedang di-dispose */ }
        }
    }

    private float Effective(int scheduleVolume) =>
        Math.Clamp(scheduleVolume / 100f, 0f, 1f) * Math.Clamp(MasterVolume / 100f, 0f, 1f);

    public void Enqueue(BellJob job)
    {
        job.Epoch = Volatile.Read(ref _epoch);
        _queue.Add(job);
    }

    /// <summary>Menghentikan bel yang sedang berbunyi dan mengosongkan antrean.</summary>
    public void StopAll(string reason)
    {
        Interlocked.Increment(ref _epoch);
        while (_queue.TryTake(out var pending))
            SafeFinish(pending, "Skipped", "Dibatalkan (" + reason + ")");
        lock (_ctsLock)
        {
            try { _jobCts?.Cancel(); } catch (ObjectDisposedException) { }
        }
    }

    // ------------------------------------------------------------------ worker
    private void WorkerLoop()
    {
        foreach (var job in _queue.GetConsumingEnumerable())
        {
            if (job.Epoch != Volatile.Read(ref _epoch))
            {
                SafeFinish(job, "Skipped", "Dibatalkan sebelum diputar");
                continue;
            }

            CancellationTokenSource cts;
            lock (_ctsLock) { cts = _jobCts = new CancellationTokenSource(); }

            Current = job;
            RaisePlayback();

            string status, message;
            try
            {
                (status, message) = RunJob(job, cts.Token);
            }
            catch (Exception ex)
            {
                status = "Failed";
                message = ex.Message;
            }

            lock (_ctsLock) { _jobCts = null; cts.Dispose(); }
            Current = null;
            SafeFinish(job, status, message);
            RaisePlayback();
        }
    }

    private (string Status, string Message) RunJob(BellJob job, CancellationToken ct)
    {
        int played = 0;
        var warnings = new List<string>();
        int repeat = Math.Max(1, job.RepeatCount);

        for (int r = 0; r < repeat && !ct.IsCancellationRequested; r++)
        {
            for (int i = 0; i < job.Sounds.Count && !ct.IsCancellationRequested; i++)
            {
                var snd = job.Sounds[i];
                if (!File.Exists(snd.Path))
                {
                    var w = "File audio tidak ditemukan: " + snd.Name;
                    if (!warnings.Contains(w)) warnings.Add(w);
                    continue;
                }

                try
                {
                    PlayFile(snd.Path, job.Volume, job.DurationSeconds, ct);
                    if (!ct.IsCancellationRequested) played++;
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    var w = snd.Name + ": " + ex.Message;
                    if (!warnings.Contains(w)) warnings.Add(w);
                }

                bool last = r == repeat - 1 && i == job.Sounds.Count - 1;
                if (!last && job.GapSeconds > 0 && !ct.IsCancellationRequested)
                    ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(job.GapSeconds));
            }
        }

        if (ct.IsCancellationRequested)
            return ("Stopped", "Pemutaran dihentikan oleh pengguna/sistem");
        if (played == 0)
            return ("Failed", warnings.Count > 0 ? string.Join("; ", warnings) : "Tidak ada audio yang berhasil diputar");
        return ("Success", warnings.Count == 0
            ? "Diputar " + played + "x"
            : "Diputar " + played + "x; peringatan: " + string.Join("; ", warnings));
    }

    /// <summary>Memutar satu file sampai selesai, batas durasi tercapai, atau dibatalkan.</summary>
    private void PlayFile(string path, int baseVolume, int durationSeconds, CancellationToken ct)
    {
        using var reader = new AudioFileReader(path);
        reader.Volume = Effective(baseVolume);
        _activeBaseVolume = baseVolume;
        _activeReader = reader;
        try
        {
            WaveStream source = reader;
            double fileSeconds = reader.TotalTime.TotalSeconds;
            if (durationSeconds > 0 && durationSeconds > fileSeconds + 0.05)
                source = new LoopStream(reader); // putar berulang sampai durasi tercapai

            using var done = new ManualResetEventSlim(false);
            using IWavePlayer output = OutputFactory?.Invoke() ?? new WaveOutEvent { DeviceNumber = ResolveDevice(AudioDevice) };
            Exception? playbackError = null;
            output.PlaybackStopped += (_, e) => { playbackError = e.Exception; done.Set(); };
            output.Init(source);
            output.Play();

            int timeoutMs = durationSeconds > 0
                ? durationSeconds * 1000
                : (int)Math.Min(int.MaxValue / 2, fileSeconds * 1000 + 15000);

            int idx = WaitHandle.WaitAny(new[] { done.WaitHandle, ct.WaitHandle }, timeoutMs);
            output.Stop();
            done.Wait(3000);

            if (playbackError != null) throw playbackError;
            if (idx == 1) ct.ThrowIfCancellationRequested();
        }
        finally
        {
            _activeReader = null;
        }
    }

    private static int ResolveDevice(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return -1;
        try
        {
            for (int i = 0; i < WaveOut.DeviceCount; i++)
                if (string.Equals(WaveOut.GetCapabilities(i).ProductName, name, StringComparison.OrdinalIgnoreCase))
                    return i;
        }
        catch { }
        return -1; // perangkat tidak ditemukan → pakai default Windows
    }

    public static List<string> GetDevices()
    {
        var list = new List<string>();
        try
        {
            for (int i = 0; i < WaveOut.DeviceCount; i++)
                list.Add(WaveOut.GetCapabilities(i).ProductName);
        }
        catch { }
        return list;
    }

    // ------------------------------------------------------------------ preview (tombol "Coba suara")
    public void Preview(BellSound sound, int volumePercent) => PreviewSequence(new[] { sound }, volumePercent, 0, 0);

    /// <summary>Memutar semua suara satu per satu sesuai urutan jadwal (satu putaran), lengkap dengan batas durasi dan jedanya.</summary>
    public void PreviewSequence(IReadOnlyList<BellSound> sounds, int volumePercent, int durationSeconds, int gapSeconds)
    {
        StopPreview();
        PreviewCount++;
        var cts = new CancellationTokenSource();
        var ct = cts.Token;
        lock (_previewLock) { _previewCts = cts; }
        IsPreviewing = true;
        RaisePlayback();

        Task.Run(() =>
        {
            var errors = new List<string>();
            try
            {
                for (int i = 0; i < sounds.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var snd = sounds[i];
                    try { PreviewStep?.Invoke(i + 1, sounds.Count, snd.Name); } catch { }
                    try
                    {
                        if (!File.Exists(snd.Path)) throw new FileNotFoundException("File audio tidak ditemukan.");
                        PlayFile(snd.Path, volumePercent, durationSeconds, ct);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        // Satu file bermasalah tidak menghentikan suara berikutnya.
                        var msg = snd.Name + ": " + ex.Message;
                        if (!errors.Contains(msg)) errors.Add(msg);
                        continue;
                    }
                    if (i < sounds.Count - 1 && gapSeconds > 0) ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(gapSeconds));
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                lock (_previewLock)
                {
                    if (ReferenceEquals(_previewCts, cts)) { _previewCts = null; IsPreviewing = false; }
                }
                cts.Dispose();
                RaisePlayback();
                if (errors.Count > 0) PreviewFailed?.Invoke(string.Join("\n", errors));
            }
        });
    }

    public void StopPreview()
    {
        lock (_previewLock)
        {
            try { _previewCts?.Cancel(); } catch (ObjectDisposedException) { }
        }
    }

    // ------------------------------------------------------------------ misc
    private void RaisePlayback()
    {
        try { PlaybackChanged?.Invoke(); } catch { }
    }

    private void SafeFinish(BellJob job, string status, string message)
    {
        try { JobFinished?.Invoke(job, status, message); } catch { }
    }

    public void Dispose()
    {
        StopAll("aplikasi ditutup");
        StopPreview();
        _queue.CompleteAdding();
    }

    /// <summary>Membungkus WaveStream agar diputar berulang tanpa henti (dihentikan oleh batas durasi).</summary>
    private sealed class LoopStream : WaveStream
    {
        private readonly WaveStream _source;
        public LoopStream(WaveStream source) { _source = source; }
        public override WaveFormat WaveFormat => _source.WaveFormat;
        public override long Length => _source.Length;
        public override long Position
        {
            get => _source.Position;
            set => _source.Position = value;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = _source.Read(buffer, offset + total, count - total);
                if (read == 0)
                {
                    if (_source.Position == 0) break; // sumber kosong, hindari loop tak berujung
                    _source.Position = 0;
                }
                else total += read;
            }
            return total;
        }
    }
}
