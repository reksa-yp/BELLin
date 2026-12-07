using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using OfficeBellSystem.Models;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

public partial class LogPage : UserControl, IPage
{
    private const int Limit = 3000;
    private List<LogEntry> _current = new();

    public LogPage()
    {
        InitializeComponent();
        FromBox.Text = DateInput.FormatDate(DateTime.Today);
        ToBox.Text = DateInput.FormatDate(DateTime.Today);
    }

    public void OnShown() => Reload();

    private void Reload()
    {
        if (!DateInput.TryParseDate(FromBox.Text, out var from)) from = DateTime.Today;
        if (!DateInput.TryParseDate(ToBox.Text, out var to)) to = from;
        if (to < from) to = from;

        var status = (StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (status == "Semua") status = null;

        _current = AppServices.Db.GetLogs(from, to, status, SearchBox.Text, Limit);
        Grid.ItemsSource = _current;
        CountText.Text = _current.Count + " entri" + (_current.Count >= Limit ? " (dibatasi " + Limit + " terbaru; persempit filter untuk melihat lainnya)" : "");
    }

    private void Apply_Click(object sender, RoutedEventArgs e) => Reload();

    private void Today_Click(object sender, RoutedEventArgs e)
    {
        FromBox.Text = DateInput.FormatDate(DateTime.Today);
        ToBox.Text = DateInput.FormatDate(DateTime.Today);
        Reload();
    }

    private void Search_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Reload();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_current.Count == 0)
        {
            MessageBox.Show("Tidak ada data log pada filter ini.", "BELLin", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new SaveFileDialog
        {
            Title = "Ekspor log",
            Filter = "CSV|*.csv",
            FileName = "BELLin-log-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv"
        };
        if (dlg.ShowDialog() != true) return;

        static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
        var sb = new StringBuilder("Waktu,Jadwal,Audio,Status,Keterangan\r\n");
        foreach (var l in _current)
            sb.Append(Q(l.TimestampText)).Append(',').Append(Q(l.ScheduleName)).Append(',').Append(Q(l.AudioName))
              .Append(',').Append(Q(l.Status)).Append(',').Append(Q(l.Message)).Append("\r\n");
        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
        }
        catch (Exception ex)
        {
            MessageBox.Show("Gagal menyimpan file:\n" + ex.Message, "BELLin", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Hapus SEMUA riwayat log? Tindakan ini tidak dapat dibatalkan.", "Hapus Log",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        AppServices.Db.ClearLogs();
        Reload();
    }
}
