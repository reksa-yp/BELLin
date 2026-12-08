using System;
using System.Linq;
using System.Windows;

namespace OfficeBellSystem.Services;

public static class ThemeService
{
    public static string Current { get; private set; } = "Dark";
    public static event Action? Changed;

    /// <summary>Alamat gambar tulisan BELLin yang terbaca pada tema aktif.</summary>
    public static Uri WordmarkUri => new("pack://application:,,,/Assets/" + (Current == "Dark" ? "wordmark_light.png" : "wordmark.png"));

    public static void Apply(string theme)
    {
        if (theme != "Light") theme = "Dark";
        var app = Application.Current;
        if (app == null) return;

        var dicts = app.Resources.MergedDictionaries;
        var old = dicts.FirstOrDefault(d => d.Source != null &&
            (d.Source.OriginalString.EndsWith("Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.EndsWith("Light.xaml", StringComparison.OrdinalIgnoreCase)));

        var fresh = new ResourceDictionary { Source = new Uri("Themes/" + theme + ".xaml", UriKind.Relative) };
        if (old != null)
        {
            int idx = dicts.IndexOf(old);
            dicts.RemoveAt(idx);
            dicts.Insert(idx, fresh);
        }
        else
        {
            dicts.Insert(0, fresh);
        }
        Current = theme;
        Changed?.Invoke();
    }
}
