using System;
using System.IO;
using Buitenzorg.UI;
using BalapNusantara.Core;
using Window = Buitenzorg.UI.Window;

namespace BalapNusantara.UI;

public sealed class RaceApp
{
    public readonly Window W;
    public readonly RaceWorkspace Workspace;
    public RaceEngine Engine { get; } = new();
    public RacePalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public bool Running { get; set; } = false;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _simTimer = new(45);
    readonly DispatcherTimer _toastTimer = new(2800);

    public RaceApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        P = RacePalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new RaceWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        _simTimer.Tick += () =>
        {
            if (Running && !Engine.Finished)
            {
                Engine.Step(0.045f);
                Workspace.InvalidateVisual();
            }
        };
        if (!headless) _simTimer.Start();

        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = RacePalette.Of(dark);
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

    public string SaveRecord()
    {
        string p = Engine.SaveRecord(DataDir);
        ShowToast(I18n.SavedToast + p);
        return p;
    }

    public void ApplyArgs(string[] args)
    {
        int track = 0;
        bool demo = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--track" && int.TryParse(v, out int ti)) { i++; track = ti; Engine.LoadTrack(track); }
            else if (a == "--demo") demo = true;
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
        if (demo) { Engine.LoadDemoAction(track); Running = false; }
        Workspace.InvalidateVisual();
        W.UpdateLayout();
    }
}
