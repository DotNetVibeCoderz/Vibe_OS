using System;
using System.IO;
using Buitenzorg.UI;
using UnsurKimia.Core;
using Window = Buitenzorg.UI.Window;

namespace UnsurKimia.UI;

public sealed class UnsurApp
{
    public readonly Window W;
    public readonly UnsurWorkspace Workspace;
    public ChemPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public UnsurTab Tab { get; private set; } = UnsurTab.Table;
    public string FilterKey { get; set; } = "all";
    public ElementInfo Selected { get; private set; }
    public string Formula { get; private set; } = "C6H12O6";
    public MolarResult Molar { get; private set; }
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public UnsurApp(bool headless, string dataDir = null, int width = 1040, int height = 640)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        Selected = PeriodicData.FindByZ(6) ?? PeriodicData.Elements[0]; // Carbon default
        Molar = PeriodicData.CalculateMolarMass(Formula);
        P = ChemPalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new UnsurWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public static string DefaultDataDir() => Directory.Exists("/data") ? "/data" : Path.GetTempPath();

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = ChemPalette.Of(dark);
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

    public void SetTab(UnsurTab tab)
    {
        Tab = tab;
        Workspace.InvalidateMeasure();
        W.UpdateLayout();
        Workspace.InvalidateVisual();
    }

    public void SelectElement(int z)
    {
        var el = PeriodicData.FindByZ(z);
        if (el != null) { Selected = el; Workspace.InvalidateVisual(); }
    }

    public void SetFormula(string formula, bool fromBox)
    {
        Formula = formula ?? "";
        Molar = PeriodicData.CalculateMolarMass(Formula);
        if (!fromBox) Workspace.SyncFormulaBox();
        Workspace.InvalidateVisual();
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
        string path = Path.Combine(DataDir, "unsurkimia-report.csv");
        PeriodicData.ExportReportCsv(path, Selected, Molar);
        ShowToast(I18n.ExportedToast + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; SetTab(v.Equals("molar", StringComparison.OrdinalIgnoreCase) ? UnsurTab.Molar : UnsurTab.Table); }
            else if (a == "--element")
            {
                i++;
                var el = PeriodicData.FindByQuery(v);
                if (el != null) Selected = el;
            }
            else if (a == "--formula") { i++; SetFormula(v, fromBox: false); }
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
