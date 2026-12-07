using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        InfoText.Text = list.Count + " suara · " + list.Count(s => !s.FileExists) + " file hilang";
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
            Title = "Pilih file audio bel",
            Filter = "File audio|*.mp3;*.wav;*.wma;*.aac;*.m4a;*.flac;*.aiff|Semua file|*.*",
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
            MessageBox.Show("Sebagian file gagal ditambahkan:\n\n" + string.Join("\n", failed), "BELLin",
                MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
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
        var s = Selected;
        if (s == null) { Info("Pilih suara yang ingin dihapus."); return; }
        if (s.IsBuiltIn) { Info("Suara bawaan tidak dapat dihapus."); return; }

        int used = AppServices.Db.CountSoundUsage(s.Id);
        var msg = used > 0
            ? "Suara \"" + s.Name + "\" dipakai oleh " + used + " jadwal. Jika dihapus, suara ini dilepas dari jadwal tersebut.\n\nLanjutkan?"
            : "Hapus suara \"" + s.Name + "\"?";
        if (MessageBox.Show(msg, "Hapus Suara", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        var path = s.DisplayPath;
        AppServices.Db.DeleteSound(s.Id);
        try { if (s.FilePath.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && File.Exists(path)) File.Delete(path); } catch { }
        Reload();
        AppServices.Engine.Reload();
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        var s = Selected;
        if (s == null) { Info("Pilih suara yang ingin diputar."); return; }
        AppServices.Player.PreviewFailed -= OnPreviewFailed;
        AppServices.Player.PreviewFailed += OnPreviewFailed;
        AppServices.Player.Preview(s.DisplayPath, 100, 0);
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => AppServices.Player.StopPreview();

    private void OnPreviewFailed(string message) =>
        Dispatcher.BeginInvoke(new Action(() => MessageBox.Show("Gagal memutar audio:\n" + message, "BELLin",
            MessageBoxButton.OK, MessageBoxImage.Warning)));

    private static void Info(string text) =>
        MessageBox.Show(text, "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
}
