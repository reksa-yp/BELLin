using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class DashboardPage : UserControl, IPage
{
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _volTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private bool _loading = true;
    private bool _planDirty = true;
    private bool _animating;
    private int _lastMinute = -1;

    public DashboardPage()
    {
        InitializeComponent();
        _loading = false;

        _timer.Tick += (_, _) => UpdateClock();
        _volTimer.Tick += (_, _) =>
        {
            _volTimer.Stop();
            AppServices.SetMasterVolume((int)Math.Round(VolumeSlider.Value), true);
        };

        AppServices.Engine.StateChanged += _ => Dispatcher.BeginInvoke(new Action(UpdateState));
        AppServices.Engine.PlanChanged += () => Dispatcher.BeginInvoke(new Action(() => _planDirty = true));
        AppServices.Player.PlaybackChanged += () => Dispatcher.BeginInvoke(new Action(UpdatePlayback));

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { OnShown(); _timer.Start(); }
            else { _timer.Stop(); }
        };
    }

    public void OnShown()
    {
        _loading = true;
        VolumeSlider.Value = AppServices.MasterVolume;
        VolumeText.Text = AppServices.MasterVolume + "%";
        _loading = false;
        _planDirty = true;
        UpdateState();
        UpdatePlayback();
        UpdateClock();
    }

    // ------------------------------------------------------------------ tampilan
    private void UpdateClock()
    {
        try
        {
            var now = DateTime.Now;
            ClockText.Text = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            DateText.Text = now.ToString("dddd, dd MMMM yyyy", Loc.Culture);

            var engine = AppServices.Engine;
            var next = engine.GetNext(now);
            if (next == null)
            {
                NextName.Text = Loc.T("Tidak ada jadwal berikutnya");
                NextTime.Text = "";
                Countdown.Text = "--:--:--";
            }
            else
            {
                var left = next.Time - now;
                if (left < TimeSpan.Zero) left = TimeSpan.Zero;
                NextName.Text = next.Schedule.Name;
                NextTime.Text = (next.Time.Date == now.Date ? Loc.T("Hari ini") : next.Time.ToString("dddd, dd MMM", Loc.Culture))
                                + (Loc.IsEnglish ? " at " : " pukul ") + next.Time.ToString("HH:mm", CultureInfo.InvariantCulture)
                                + (engine.State == EngineState.Running ? "" : Loc.T("  (sistem tidak aktif — bel tidak akan berbunyi)"));
                Countdown.Text = left.TotalDays >= 1
                    ? (int)left.TotalDays + (Loc.IsEnglish ? "d " : "h ") + left.Hours.ToString("00") + ":" + left.Minutes.ToString("00") + ":" + left.Seconds.ToString("00")
                    : ((int)left.TotalHours).ToString("00") + ":" + left.Minutes.ToString("00") + ":" + left.Seconds.ToString("00");
            }

            if (_planDirty || now.Minute != _lastMinute)
            {
                _lastMinute = now.Minute;
                _planDirty = false;
                RefreshPlan();
            }
        }
        catch { /* tampilan saja */ }
    }

    private void RefreshPlan()
    {
        var plan = AppServices.Engine.GetPlan(DateTime.Today);
        PlanGrid.ItemsSource = plan;
        int done = plan.Count(p => p.State == "ok");
        PlanSummary.Text = Loc.T(plan.Count + " bel · " + done + " sudah berbunyi");
        var next = plan.FirstOrDefault(p => p.State == "next");
        if (next != null) PlanGrid.ScrollIntoView(next);
    }

    private void UpdateState()
    {
        var s = AppServices.Engine.State;
        switch (s)
        {
            case EngineState.Running:
                StatusText.Text = "● RUNNING";
                StatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
                break;
            case EngineState.Paused:
                StatusText.Text = "● PAUSED";
                StatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarnBrush");
                break;
            default:
                StatusText.Text = "● STOPPED";
                StatusText.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
                break;
        }
        PlayButton.IsEnabled = s == EngineState.Stopped;
        PauseButton.IsEnabled = s == EngineState.Running;
        ResumeButton.IsEnabled = s == EngineState.Paused;
        StopButton.IsEnabled = s != EngineState.Stopped;
        _planDirty = true;
    }

    private void UpdatePlayback()
    {
        var job = AppServices.Player.Current;
        bool playing = job != null || AppServices.Player.IsPreviewing;

        if (job != null)
            AudioStatus.Text = Loc.T("Sedang membunyikan: ") + job.ScheduleName + " — " + job.AudioNames;
        else if (AppServices.Player.IsPreviewing)
            AudioStatus.Text = Loc.T("Memutar pratinjau audio");
        else
            AudioStatus.Text = Loc.T("Audio: siap");

        if (playing && !_animating)
        {
            _animating = true;
            PlayDot.SetResourceReference(Shape.FillProperty, "AccentBrush");
            PlayDot.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1.0, 0.2, TimeSpan.FromMilliseconds(450)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            AudioStatus.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }
        else if (!playing && _animating)
        {
            _animating = false;
            PlayDot.BeginAnimation(OpacityProperty, null);
            PlayDot.Opacity = 1;
            PlayDot.SetResourceReference(Shape.FillProperty, "SubtleTextBrush");
            AudioStatus.SetResourceReference(TextBlock.ForegroundProperty, "SubtleTextBrush");
        }
        _planDirty = true;
    }

    // ------------------------------------------------------------------ kontrol
    private void Play_Click(object sender, RoutedEventArgs e) => AppServices.Engine.Play();
    private void Pause_Click(object sender, RoutedEventArgs e) => AppServices.Engine.Pause();
    private void Resume_Click(object sender, RoutedEventArgs e) => AppServices.Engine.Resume();
    private void Stop_Click(object sender, RoutedEventArgs e) => AppServices.Engine.Stop();

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        int v = (int)Math.Round(VolumeSlider.Value);
        VolumeText.Text = v + "%";
        AppServices.SetMasterVolume(v, false);
        _volTimer.Stop();
        _volTimer.Start();
    }
}
