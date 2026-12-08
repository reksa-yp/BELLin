using System;
using System.IO;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;
using OfficeBellSystem.Models;

namespace OfficeBellSystem.Services;

/// <summary>Ikon System Tray (NotifyIcon) dengan menu klik-kanan: Open Dashboard, Play, Pause, Resume, Stop, Exit Application.</summary>
public sealed class TrayService : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ToolStripMenuItem _play, _pause, _resume, _stop;
    private bool _balloonShown;

    /// <summary>Dipicu saat pengguna mengklik balloon notifikasi (mis. pemberitahuan update).</summary>
    public event Action? BalloonClicked;

    public TrayService(Action openDashboard, Action exitApp)
    {
        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "BELLin",
            Visible = true
        };

        var menu = new WinForms.ContextMenuStrip();
        var open = new WinForms.ToolStripMenuItem("Open Dashboard") { Font = new Drawing.Font(menu.Font, Drawing.FontStyle.Bold) };
        open.Click += (_, _) => openDashboard();
        _play = new WinForms.ToolStripMenuItem("Play");
        _play.Click += (_, _) => AppServices.Engine.Play();
        _pause = new WinForms.ToolStripMenuItem("Pause");
        _pause.Click += (_, _) => AppServices.Engine.Pause();
        _resume = new WinForms.ToolStripMenuItem("Resume");
        _resume.Click += (_, _) => AppServices.Engine.Resume();
        _stop = new WinForms.ToolStripMenuItem("Stop");
        _stop.Click += (_, _) => AppServices.Engine.Stop();
        var exit = new WinForms.ToolStripMenuItem("Exit Application");
        exit.Click += (_, _) => exitApp();

        menu.Items.Add(open);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_play);
        menu.Items.Add(_pause);
        menu.Items.Add(_resume);
        menu.Items.Add(_stop);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(exit);
        menu.Opening += (_, _) => UpdateMenu();
        _icon.ContextMenuStrip = menu;

        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) openDashboard();
        };
        _icon.DoubleClick += (_, _) => openDashboard();
        _icon.BalloonTipClicked += (_, _) => BalloonClicked?.Invoke();
    }

    private static Drawing.Icon LoadIcon()
    {
        try
        {
            var path = Path.Combine(AppPaths.BaseDir, "Assets", "app.ico");
            if (File.Exists(path)) return new Drawing.Icon(path);
            if (Environment.ProcessPath != null)
            {
                var ico = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                if (ico != null) return ico;
            }
        }
        catch { }
        return Drawing.SystemIcons.Application;
    }

    private void UpdateMenu()
    {
        var s = AppServices.Engine.State;
        _play.Enabled = s == EngineState.Stopped;
        _pause.Enabled = s == EngineState.Running;
        _resume.Enabled = s == EngineState.Paused;
        _stop.Enabled = s != EngineState.Stopped;
    }

    /// <summary>Tooltip ikon tray (maks. 63 karakter).</summary>
    public void SetTooltip(string text)
    {
        if (text.Length > 63) text = text.Substring(0, 63);
        try { _icon.Text = text; } catch { }
    }

    public void ShowRunningBalloon()
    {
        if (_balloonShown) return;
        _balloonShown = true;
        try
        {
            _icon.ShowBalloonTip(3000, "BELLin",
                Loc.T("Aplikasi tetap berjalan di System Tray. Bel otomatis tetap aktif."), WinForms.ToolTipIcon.Info);
        }
        catch { }
    }

    public void ShowBalloon(string title, string text)
    {
        try { _icon.ShowBalloonTip(10000, title, text, WinForms.ToolTipIcon.Info); } catch { }
    }

    public void Dispose()
    {
        try
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
        catch { }
    }
}
