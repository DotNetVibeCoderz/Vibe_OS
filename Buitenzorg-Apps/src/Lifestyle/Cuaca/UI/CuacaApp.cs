using System;
using System.IO;
using Buitenzorg.UI;
using Cuaca.Core;
using Window = Buitenzorg.UI.Window;

namespace Cuaca.UI;

public sealed class CuacaApp
{
    public readonly Window W;
    public readonly CuacaWorkspace Workspace;
    public WeatherPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public bool UseFahrenheit { get; set; } = false;
    public CityWeather Selected { get; private set; }
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";
    readonly DispatcherTimer _toastTimer = new(2800);

    public CuacaApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        Selected = WeatherData.Cities[0]; // Bogor default!
        P = WeatherPalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new CuacaWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = WeatherPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void SelectCity(string code)
    {
        var c = WeatherData.FindByCode(code);
        if (c != null) { Selected = c; Workspace.InvalidateVisual(); }
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string p = Path.Combine(DataDir, "cuaca-forecast.csv");
        WeatherData.ExportCsv(p, Selected, UseFahrenheit);
        ShowToast(I18n.ExportedToast + p);
        return p;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--city") { i++; SelectCity(v); }
            else if (a == "--unit") { i++; UseFahrenheit = v.Equals("f", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
        Workspace.InvalidateVisual();
        W.UpdateLayout();
    }
}
