using System;
using System.IO;
using Buitenzorg.UI;
using KlipLayar.Core;
using Window = Buitenzorg.UI.Window;

namespace KlipLayar.UI;

public sealed class KlipApp
{
    public readonly Window W;
    public readonly KlipWorkspace Workspace;
    public KlipDocument Doc { get; }
    public KlipPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public KlipApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        Doc = new KlipDocument();
        P = KlipPalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new KlipWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.MarkDirty(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = KlipPalette.Of(dark);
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

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveKlp()
    {
        string p = Doc.SaveKlp(DataDir);
        ShowToast(I18n.SavedKlp + p);
        return p;
    }

    public string ExportPng()
    {
        string p = KlipRenderer.ExportPng(Doc, DataDir);
        ShowToast(I18n.ExportedPng + p);
        return p;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--scene" && int.TryParse(v, out int sc)) { i++; Doc.LoadScenePreset(sc); Workspace.MarkDirty(); }
            else if (a == "--tool")
            {
                i++;
                Doc.ActiveTool = v.ToLowerInvariant() switch
                {
                    "rect"      => MarkupTool.Rect,
                    "ellipse"   => MarkupTool.Ellipse,
                    "highlight" => MarkupTool.Highlight,
                    "redact"    => MarkupTool.Redact,
                    "step"      => MarkupTool.StepBadge,
                    _           => MarkupTool.Arrow,
                };
            }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
        Workspace.MarkDirty();
        W.UpdateLayout();
    }
}
