using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

/// <summary>Look = baca lalu Lanjut; Fill = pengguna mengisi; Click = pengguna menekan bagian yang menyala.</summary>
public enum StepMode { Look, Fill, Click }

public sealed class TourStep
{
    public StepMode Mode { get; init; } = StepMode.Look;
    /// <summary>Teks petunjuk. **tebal** didukung.</summary>
    public string Text { get; init; } = "";
    /// <summary>Halaman yang harus terbuka, mis. "NavSchedules".</summary>
    public string? Page { get; init; }
    /// <summary>Jendela tempat langkah ini berlangsung.</summary>
    public Type Window { get; init; } = typeof(MainWindow);
    public Func<FrameworkElement?>? Target { get; init; }
    /// <summary>Click: langkah selesai jika bernilai true. Fill: tombol Lanjut aktif jika bernilai true.</summary>
    public Func<bool>? Done { get; init; }
    /// <summary>Fill: mengisikan contoh.</summary>
    public Action? Example { get; init; }
    public Action? Enter { get; init; }
}

/// <summary>
/// Pemandu interaktif: menggelapkan jendela, menyorot satu bagian, dan menampilkan petunjuk di sebelahnya.
/// Mengikuti dialog (mis. Ubah Jadwal) secara otomatis. Hanya bagian yang menyala yang bisa ditekan.
/// </summary>
public static class Tour
{
    private static List<TourStep> _steps = new();
    private static string _title = "";
    private static bool _practice;
    private static Action<bool>? _finished;
    private static int _i;
    private static DispatcherTimer? _timer;
    private static Window? _host;
    private static Spotlight? _light;
    private static Window? _bubble;
    private static FrameworkElement? _target;
    private static DateTime _entered, _missingSince;
    private static bool _busy;

    // Isi gelembung petunjuk
    private static TextBlock _stepText = null!, _bodyText = null!, _hintText = null!;
    private static Button _next = null!, _back = null!, _example = null!, _skip = null!;

    public static bool Active => _timer != null;
    internal static int Index => _i;
    internal static TourStep? Current => Active ? _steps[_i] : null;
    internal static FrameworkElement? CurrentTarget => _target;
    internal static bool CanNext => _next is { IsVisible: true, IsEnabled: true };

    /// <param name="practice">True: halaman memakai data contoh; data asli tidak berubah.</param>
    /// <param name="finished">Dipanggil saat berakhir; true jika semua langkah selesai.</param>
    public static void Start(string title, List<TourStep> steps, bool practice, Action<bool>? finished = null)
    {
        if (Active || steps.Count == 0) return;
        if (practice)
        {
            AppServices.BeginPractice();
            var filter = Main.Page<SchedulesPage>().GroupFilter;
            if (filter.Items.Count > 0) filter.SelectedIndex = 0;
        }
        _title = title;
        _steps = steps;
        _practice = practice;
        _finished = finished;
        _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => Tick();
        Go(0);
        if (Active) _timer.Start();
    }

    private static MainWindow Main => (MainWindow)Application.Current.MainWindow;

    public static void Stop(bool completed)
    {
        if (!Active) return;
        _timer!.Stop();
        _timer = null;
        Detach();
        // Dialog latihan harus tertutup dulu, supaya isinya tidak tersimpan ke database asli.
        foreach (var w in Application.Current.Windows.OfType<Window>().Where(w => w is ScheduleEditWindow or InputDialog).ToList())
        {
            try { w.Close(); } catch { }
        }
        if (_practice)
        {
            AppServices.EndPractice();
            AppServices.Player.SetMasterVolume(AppServices.Db.GetSettingInt("MasterVolume", 80));
        }
        var done = _finished;
        _finished = null;
        _steps = new List<TourStep>();
        _i = 0;
        done?.Invoke(completed);
        Main.GoTo("NavGuide");
    }

    // ------------------------------------------------------------------ alur
    private static void Go(int i)
    {
        if (i >= _steps.Count) { Stop(true); return; }
        _i = Math.Max(0, i);
        _target = null;
        _entered = DateTime.Now;
        _missingSince = DateTime.MinValue;
        var s = _steps[_i];
        if (s.Page != null) Main.GoTo(s.Page);
        s.Enter?.Invoke();
        if (_bubble != null) FillBubble();
        Tick();
    }

    internal static void Next()
    {
        if (Active) Go(_i + 1);
    }

    private static bool CanGoBack =>
        _i > 0 && _steps[_i - 1].Mode != StepMode.Click && _steps[_i - 1].Window == _steps[_i].Window;

    private static Window? FindWindow(Type t) =>
        Application.Current.Windows.OfType<Window>().LastOrDefault(w => w.GetType() == t && w.IsVisible);

    private static void Tick()
    {
        if (_busy || !Active) return;
        _busy = true;
        int again = -1;
        try
        {
            if (!Main.IsVisible) { _busy = false; Stop(false); return; } // disembunyikan ke System Tray
            if (Main.WindowState == WindowState.Minimized) return;

            var s = _steps[_i];
            var w = FindWindow(s.Window);
            if (s.Mode == StepMode.Click && s.Done?.Invoke() == true) again = _i + 1;
            else if (w == null) again = Recover();
            else
            {
                Attach(w);
                Locate(s, w);
            }
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("Tour: " + ex);
        }
        finally { _busy = false; }
        if (again >= 0) Go(again);
    }

    /// <summary>Dialog tertutup sebelum waktunya: maju jika hasilnya sudah tersimpan, kalau tidak kembali ke langkah yang membukanya.</summary>
    private static int Recover()
    {
        if (_missingSince == DateTime.MinValue) { _missingSince = DateTime.Now; return -1; }
        if ((DateTime.Now - _missingSince).TotalMilliseconds < 600) return -1;
        var type = _steps[_i].Window;
        for (int j = _i; j < _steps.Count && _steps[j].Window == type; j++)
            if (_steps[j].Mode == StepMode.Click && _steps[j].Done?.Invoke() == true) return j + 1;
        for (int j = _i - 1; j >= 0; j--)
            if (_steps[j].Window == typeof(MainWindow)) return j;
        return -1;
    }

    private static void Locate(TourStep s, Window w)
    {
        var el = s.Target?.Invoke();
        if (el != null && (!el.IsVisible || el.ActualWidth < 1)) el = null;

        if (el != null && el != _target)
        {
            _target = el;
            el.BringIntoView();
            if (s.Mode == StepMode.Fill)
            {
                var box = el;
                w.Dispatcher.BeginInvoke(new Action(() =>
                {
                    w.Activate();
                    box.Focus();
                    if (box is TextBox t) t.SelectAll();
                }), DispatcherPriority.Input);
            }
        }
        else if (el == null) _target = null;

        Rect? hole = null;
        if (el != null && _light != null)
        {
            var r = el.TransformToVisual(_light.Layer).TransformBounds(new Rect(el.RenderSize));
            r.Inflate(5, 5);
            r.Intersect(new Rect(_light.Layer.RenderSize));
            if (!r.IsEmpty && r.Width > 2 && r.Height > 2) hole = r;
        }
        _light?.Update(hole, s.Mode != StepMode.Look);

        bool lost = s.Target != null && el == null && (DateTime.Now - _entered).TotalSeconds > 3.5;
        _skip.Visibility = lost ? Visibility.Visible : Visibility.Collapsed;
        if (s.Mode == StepMode.Fill) _next.IsEnabled = s.Done?.Invoke() ?? (el is not TextBox tb || tb.Text.Trim().Length > 0);
        PlaceBubble(w, hole);
    }

    // ------------------------------------------------------------------ tampilan
    private static void Attach(Window w)
    {
        if (_host == w && _bubble != null) return;
        Detach();
        _host = w;
        w.PreviewKeyDown += Host_KeyDown;
        if (w.Content is Visual v && AdornerLayer.GetAdornerLayer(v) is { } layer)
        {
            _light = new Spotlight((UIElement)w.Content, layer);
            layer.Add(_light);
        }
        BuildBubble(w);
        FillBubble();
        _bubble!.Show();
    }

    private static void Detach()
    {
        if (_host != null) _host.PreviewKeyDown -= Host_KeyDown;
        if (_light != null) { try { _light.Layer.Remove(_light); } catch { } }
        var b = _bubble;
        _host = null;
        _light = null;
        _bubble = null;
        _target = null;
        try { b?.Close(); } catch { }
    }

    /// <summary>Enter saat mengisi = Lanjut, bukan menekan tombol utama dialog.</summary>
    private static void Host_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Current?.Mode != StepMode.Fill) return;
        if (e.OriginalSource is not TextBox) return;
        e.Handled = true;
        if (CanNext) Next();
    }

    private static Button MakeButton(string text, bool accent, Action click)
    {
        var b = new Button { Content = text, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(12, 5, 12, 5), MinHeight = 32 };
        if (accent) b.Style = (Style)Application.Current.FindResource("AccentButton");
        b.Click += (_, _) => click();
        return b;
    }

    private static void BuildBubble(Window owner)
    {
        TextBlock Text(double size, string brush)
        {
            var t = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        _stepText = Text(12, "SubtleTextBrush");
        _bodyText = Text(14, "TextBrush");
        _bodyText.LineHeight = 21;
        _hintText = Text(12, "AccentBrush");
        _hintText.Margin = new Thickness(0, 8, 0, 0);

        var close = new Button
        {
            Content = "✕", Width = 28, MinHeight = 28, Height = 28, Padding = new Thickness(0), FontSize = 12,
            BorderThickness = new Thickness(0), Background = Brushes.Transparent, ToolTip = Loc.T("Keluar dari panduan")
        };
        close.Click += (_, _) => Stop(false);
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        _stepText.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(_stepText);

        _skip = MakeButton(Loc.T("Lewati langkah ini"), false, Next);
        _back = MakeButton(Loc.T("Kembali"), false, () => Go(_i - 1));
        _example = MakeButton(Loc.T("Isikan contoh"), false, () =>
        {
            _steps[_i].Example?.Invoke();
            Tick();
        });
        _next = MakeButton("", true, Next);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        foreach (var b in new[] { _skip, _back, _example, _next }) buttons.Children.Add(b);

        var stack = new StackPanel();
        stack.Children.Add(head);
        stack.Children.Add(_bodyText);
        stack.Children.Add(_hintText);
        stack.Children.Add(buttons);

        var card = new Border
        {
            CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(16, 10, 12, 14),
            Margin = new Thickness(12), Child = stack,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.35 }
        };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");

        _bubble = new Window
        {
            Owner = owner, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Title = "BELLin",
            SizeToContent = SizeToContent.Height, Width = 384, Left = -4000, Top = -4000,
            FontFamily = new FontFamily("Segoe UI"), Content = card
        };
        var me = _bubble;
        me.Closed += (_, _) => { if (_bubble == me) _bubble = null; };
    }

    private static void FillBubble()
    {
        var s = _steps[_i];
        _stepText.Text = _title + "  ·  " + (_i + 1) + "/" + _steps.Count + (_practice ? "  ·  " + Loc.T("data contoh") : "");
        _bodyText.Inlines.Clear();
        var parts = s.Text.Split("**");
        for (int k = 0; k < parts.Length; k++)
            if (parts[k].Length > 0)
                _bodyText.Inlines.Add(new Run(parts[k]) { FontWeight = k % 2 == 1 ? FontWeights.SemiBold : FontWeights.Normal });

        _hintText.Text = s.Mode == StepMode.Click ? Loc.T("Klik bagian yang menyala.") : "";
        _hintText.Visibility = s.Mode == StepMode.Click ? Visibility.Visible : Visibility.Collapsed;
        _next.Visibility = s.Mode == StepMode.Click ? Visibility.Collapsed : Visibility.Visible;
        _next.Content = Loc.T(_i == _steps.Count - 1 ? "Selesai" : "Lanjut");
        _next.IsEnabled = s.Mode != StepMode.Fill;
        _example.Visibility = s.Example != null ? Visibility.Visible : Visibility.Collapsed;
        _back.Visibility = CanGoBack ? Visibility.Visible : Visibility.Collapsed;
        _skip.Visibility = Visibility.Collapsed;
    }

    private static void PlaceBubble(Window w, Rect? hole)
    {
        if (_bubble == null || _light == null) return;
        _bubble.UpdateLayout();
        var source = PresentationSource.FromVisual(w);
        if (source?.CompositionTarget == null) return;
        var toDip = source.CompositionTarget.TransformFromDevice;

        var wa = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(w).Handle).WorkingArea;
        var area = new Rect(toDip.Transform(new Point(wa.Left, wa.Top)), toDip.Transform(new Point(wa.Right, wa.Bottom)));
        double bw = _bubble.ActualWidth, bh = _bubble.ActualHeight;

        Rect Screen(Rect r) => new(toDip.Transform(_light!.Layer.PointToScreen(r.TopLeft)), toDip.Transform(_light.Layer.PointToScreen(r.BottomRight)));
        double X(double x) => Math.Max(area.Left, Math.Min(x, area.Right - bw));
        double Y(double y) => Math.Max(area.Top, Math.Min(y, area.Bottom - bh));

        double left, top;
        if (hole == null)
        {
            var win = Screen(new Rect(_light.Layer.RenderSize));
            left = X(win.Left + (win.Width - bw) / 2);
            top = Y(win.Top + (win.Height - bh) / 2);
        }
        else
        {
            var r = Screen(hole.Value);
            double midX = X(r.Left + r.Width / 2 - bw / 2);
            if (r.Bottom + bh <= area.Bottom) { left = midX; top = r.Bottom; }
            else if (r.Top - bh >= area.Top) { left = midX; top = r.Top - bh; }
            else if (r.Right + bw <= area.Right) { left = r.Right; top = Y(r.Top); }
            else if (r.Left - bw >= area.Left) { left = r.Left - bw; top = Y(r.Top); }
            else { left = X(r.Right - bw); top = Y(r.Bottom - bh); }
        }
        if (Math.Abs(_bubble.Left - left) > 0.5) _bubble.Left = left;
        if (Math.Abs(_bubble.Top - top) > 0.5) _bubble.Top = top;
    }

    /// <summary>Lapisan gelap berlubang di atas isi jendela. Klik di luar lubang ditelan.</summary>
    private sealed class Spotlight : Adorner
    {
        private static readonly Brush Shade = Frozen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)));
        public AdornerLayer Layer { get; }
        private Rect? _hole;
        private bool _open;
        private Size _size;

        public Spotlight(UIElement adorned, AdornerLayer layer) : base(adorned) { Layer = layer; }

        private static Brush Frozen(Brush b) { b.Freeze(); return b; }

        public void Update(Rect? hole, bool open)
        {
            if (Nullable.Equals(_hole, hole) && _open == open && _size == Layer.RenderSize) return;
            _hole = hole;
            _open = open;
            _size = Layer.RenderSize;
            InvalidateMeasure();
            InvalidateVisual();
        }

        // Digambar menutupi seluruh jendela, bukan hanya elemen yang diikuti.
        public override GeneralTransform GetDesiredTransform(GeneralTransform transform) => Transform.Identity;
        protected override Size MeasureOverride(Size constraint) => Layer.RenderSize;
        protected override Size ArrangeOverride(Size finalSize) => finalSize;

        protected override void OnRender(DrawingContext dc)
        {
            var full = new RectangleGeometry(new Rect(Layer.RenderSize));
            if (_hole == null) { dc.DrawGeometry(Shade, null, full); return; }
            var hole = new RectangleGeometry(_hole.Value, 9, 9);
            dc.DrawGeometry(Shade, null, new CombinedGeometry(GeometryCombineMode.Exclude, full, hole));
            if (!_open) dc.DrawGeometry(Brushes.Transparent, null, hole); // hanya untuk dibaca: tidak bisa ditekan
            var accent = Application.Current.TryFindResource("AccentBrush") as Brush ?? Brushes.DeepSkyBlue;
            dc.DrawRoundedRectangle(null, new Pen(accent, 2), _hole.Value, 9, 9);
        }
    }
}
