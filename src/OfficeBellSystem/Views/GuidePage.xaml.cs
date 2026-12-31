using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using OfficeBellSystem.Services;

namespace OfficeBellSystem.Views;

/// <summary>Menu Panduan: tur aplikasi, langkah memulai, dan latihan langsung.</summary>
public partial class GuidePage : UserControl, IPage
{
    public GuidePage()
    {
        InitializeComponent();
    }

    public void OnShown()
    {
        SetupList.Children.Clear();
        var setup = Guides.Setup();
        int done = 0;
        foreach (var item in setup)
        {
            bool ok = Guides.IsSetupDone(item);
            if (ok) done++;
            SetupList.Children.Add(Row(item.Title, item.Note, ok, ok ? null : Loc.T("Kerjakan"), () => Guides.StartSetup(item),
                ok ? null : () => { Guides.SkipSetup(item); OnShown(); }));
        }
        SetupCount.Text = Progress(done, setup.Count);

        LessonList.Children.Clear();
        var lessons = Guides.Lessons();
        foreach (var group in lessons.GroupBy(l => l.Group))
        {
            var head = new TextBlock { Text = group.Key, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 0) };
            head.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            LessonList.Children.Add(head);
            foreach (var l in group)
            {
                bool ok = Guides.IsLessonDone(l.Id);
                LessonList.Children.Add(Row(l.Title, l.Note, ok, Loc.T(ok ? "Ulangi" : "Coba"), () => Guides.StartLesson(l), null));
            }
        }
        LessonCount.Text = Progress(lessons.Count(l => Guides.IsLessonDone(l.Id)), lessons.Count);
    }

    private static string Progress(int done, int total) =>
        Loc.IsEnglish ? done + " of " + total + " done" : done + " dari " + total + " selesai";

    private static UIElement Row(string title, string note, bool done, string? action, Action run, Action? skip)
    {
        var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        if (action != null)
        {
            var go = new Button { Content = action, MinWidth = 88, VerticalAlignment = VerticalAlignment.Center };
            go.Click += (_, _) => run();
            DockPanel.SetDock(go, Dock.Right);
            row.Children.Add(go);
        }
        if (skip != null)
        {
            var s = new Button { Content = Loc.T("Lewati"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            s.Click += (_, _) => skip();
            DockPanel.SetDock(s, Dock.Right);
            row.Children.Add(s);
        }
        if (done)
        {
            var ok = new TextBlock { Text = Loc.IsEnglish ? "✓ Done" : "✓ Selesai", FontSize = 12, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            ok.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            DockPanel.SetDock(ok, Dock.Right);
            row.Children.Add(ok);
        }
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinHeight = 38, Margin = new Thickness(0, 0, 12, 0) };
        text.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        var small = new TextBlock { Text = note, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) };
        small.SetResourceReference(TextBlock.ForegroundProperty, "SubtleTextBrush");
        text.Children.Add(small);
        row.Children.Add(text);
        return row;
    }

    private void Tour_Click(object sender, RoutedEventArgs e) => Guides.StartTour();
}
