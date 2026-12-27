using System;
using System.Globalization;
using System.IO;
using Buitenzorg.UI;
using Konversi.Core;
using Window = Buitenzorg.UI.Window;

namespace Konversi.UI;

public sealed class KonversiApp
{
    public readonly Window W;
    public readonly KonversiWorkspace Workspace;
    public UnitEngine Engine { get; }
    public KonversiPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public KonversiApp(bool headless, string dataDir = null, int width = 1040, int height = 640)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        Engine = new UnitEngine();
        P = KonversiPalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new KonversiWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/data")) return "/data";
        return Path.GetTempPath();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = KonversiPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.Current == Lang.En ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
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
        string path = Path.Combine(DataDir, "konversi-history.csv");
        Engine.ExportHistoryCsv(path);
        ShowToast(I18n.ExportedPrefix + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--cat" && UnitEngine.TryParseCategory(v, out var cat)) { i++; Engine.SelectCategory(cat); Workspace.SyncInput(); }
            else if (a == "--from") { i++; Engine.TrySetFromCode(v); }
            else if (a == "--to") { i++; Engine.TrySetToCode(v); }
            else if (a == "--value" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var val)) { i++; Engine.SetValue(val); Workspace.SyncInput(); }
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
