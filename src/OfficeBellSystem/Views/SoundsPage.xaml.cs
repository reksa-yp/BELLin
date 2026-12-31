using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using NAudio.Wave;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class SoundsPage : UserControl, IPage
{
    public SoundsPage()
    {
        InitializeComponent();
    }

    public void OnShown() => Reload();

    private SoundItem? Selected => Grid.SelectedItem as SoundItem;

    private void Reload()
    {
        var list = AppServices.Db.GetSounds();
        // Lengkapi durasi yang belum diketahui (mis. audio bawaan) sekali saja.
        foreach (var s in list.Where(x => x.DurationSec <= 0 && x.FileExists))
        {
            var d = ReadDuration(s.DisplayPath);
            if (d > 0)
            {
                s.DurationSec = d;
                try { AppServices.Db.SetSoundDuration(s.Id, d); } catch { }
            }
        }
        Grid.ItemsSource = list;
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        var all = Grid.Items.Cast<SoundItem>().ToList();
        var picked = Grid.SelectedItems.Count;
        InfoText.Text = all.Count + Loc.T(" suara · ") + all.Count(x => !x.FileExists) + Loc.T(" file hilang") + (picked > 0 ? " · " + picked + Loc.T(" dipilih") : "");
        DeleteButton.Content = Loc.T(picked > 1 ? "Hapus Terpilih (" + picked + ")" : "Hapus Terpilih");
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateInfo();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        Grid.Focus();
        Grid.SelectAll();
    }

    private void Grid_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && Grid.SelectedItems.Count > 0) { Delete_Click(sender, e); e.Handled = true; }
    }

    private static double ReadDuration(string path)
    {
        try
        {
            using var r = new AudioFileReader(path);
            return r.TotalTime.TotalSeconds;
        }
        catch { return 0; }
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = Loc.T("Pilih file audio bel"),
            Filter = Loc.T("File audio") + "|*.mp3;*.wav;*.wma;*.aac;*.m4a;*.flac;*.aiff|" + Loc.T("Semua file") + "|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() != true) return;

        var failed = new List<string>();
        foreach (var file in dlg.FileNames)
        {
            try
            {
                var dur = ReadDuration(file);
                if (dur <= 0) throw new InvalidDataException("Format audio tidak dapat dibaca.");
                var stored = AppPaths.ImportSoundFile(file);
                AppServices.Db.AddSound(Path.GetFileNameWithoutExtension(file), stored, dur);
            }
            catch (Exception ex)
            {
                failed.Add(Path.GetFileName(file) + ": " + ex.Message);
            }
        }
        Reload();
        AppServices.Engine.Reload();
        if (failed.Count > 0)
            Loc.Msg("Sebagian file gagal ditambahkan:\n\n" + string.Join("\n", failed), "BELLin",
                MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItems.Count > 1) { Info("Pilih satu suara saja untuk diganti namanya."); return; }
        var s = Selected;
        if (s == null) { Info("Pilih suara yang ingin diganti namanya."); return; }
        var name = InputDialog.Ask(Window.GetWindow(this), "Ganti Nama", "Nama suara:", s.Name);
        if (name == null) return;
        AppServices.Db.RenameSound(s.Id, name);
        Reload();
        AppServices.Engine.Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var selected = Grid.SelectedItems.Cast<SoundItem>().ToList();
        if (selected.Count == 0) { Info("Pilih suara yang ingin dihapus. Tahan Ctrl atau Shift untuk memilih beberapa, atau klik Pilih Semua."); return; }

        var builtIn = selected.Where(x => x.IsBuiltIn).ToList();
        var picked = selected.Where(x => !x.IsBuiltIn).ToList();
        if (picked.Count == 0) { Info("Suara bawaan tidak dapat dihapus."); return; }

        int used = picked.Sum(x => AppServices.Db.CountSoundUsage(x.Id));
        string msg;
        if (picked.Count == 1)
            msg = used > 0
                ? "Suara \"" + picked[0].Name + "\" dipakai oleh " + used + " jadwal. Jika dihapus, suara ini dilepas dari jadwal tersebut.\n\nLanjutkan?"
                : "Hapus suara \"" + picked[0].Name + "\"?";
        else
        {
            var preview = string.Join("\n", picked.Take(8).Select(x => "• " + x.Name));
            if (picked.Count > 8) preview += "\n… dan " + (picked.Count - 8) + " lainnya";
            msg = "Hapus " + picked.Count + " suara terpilih?\n\n" + preview;
            if (used > 0) msg += "\n\nSuara ini dipakai di " + used + " pemakaian pada jadwal, dan akan dilepas dari jadwal tersebut.";
        }
        if (builtIn.Count > 0) msg += "\n\n" + builtIn.Count + " suara bawaan yang ikut terpilih tidak akan dihapus.";

        if (Loc.Msg(msg, "Hapus Suara", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        var files = picked.Where(x => x.FilePath.StartsWith("data:", StringComparison.OrdinalIgnoreCase)).Select(x => x.DisplayPath).ToList();
        AppServices.Db.DeleteSounds(picked.Select(x => x.Id));
        foreach (var f in files)
        {
            try { if (File.Exists(f)) File.Delete(f); } catch { }
        }
        Reload();
        AppServices.Engine.Reload();
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        var s = Selected;
        if (s == null) { Info("Pilih suara yang ingin diputar."); return; }
        AppServices.Player.PreviewFailed -= OnPreviewFailed;
        AppServices.Player.PreviewFailed += OnPreviewFailed;
        AppServices.Player.Preview(new BellSound(s.Name, s.DisplayPath), 100);
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => AppServices.Player.StopPreview();

    private void OnPreviewFailed(string message) =>
        Dispatcher.BeginInvoke(new Action(() => Loc.Msg("Gagal memutar audio:\n" + message, "BELLin",
            MessageBoxButton.OK, MessageBoxImage.Warning)));

    private static void Info(string text) =>
        Loc.Msg(text, "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
}
