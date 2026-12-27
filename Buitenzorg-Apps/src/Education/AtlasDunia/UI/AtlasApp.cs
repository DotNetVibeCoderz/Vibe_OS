using System;
using System.Collections.Generic;
using System.IO;
using Buitenzorg.UI;
using AtlasDunia.Core;
using Window = Buitenzorg.UI.Window;

namespace AtlasDunia.UI;

public sealed class AtlasApp
{
    public readonly Window W;
    public readonly AtlasWorkspace Workspace;
    public AtlasPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public AtlasTab Tab { get; private set; } = AtlasTab.Map;
    public string RegionFilter { get; set; } = "ALL";
    public PlaceInfo Origin { get; private set; }
    public PlaceInfo Selected { get; private set; }

    public PlaceInfo QuizTarget { get; private set; }
    public List<PlaceInfo> QuizOptions { get; } = new();
    public int QuizPickedIndex { get; private set; } = -1;
    public int QuizScore { get; private set; }
    public int QuizTotal { get; private set; }
    public int QuizStreak { get; private set; }

    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly Random _rng = new(20261228);
    readonly DispatcherTimer _toastTimer = new(2800);

    public AtlasApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        Origin = AtlasData.FindByCode("ID") ?? AtlasData.Places[0];
        Selected = AtlasData.FindByCode("JP") ?? AtlasData.Places[1];
        P = AtlasPalette.Of(Dark);
        NextQuiz(initial: true);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new AtlasWorkspace(this);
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
        P = AtlasPalette.Of(dark);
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

    public void SetTab(AtlasTab tab)
    {
        Tab = tab;
        Workspace.InvalidateVisual();
    }

    public void SelectPlace(string code)
    {
        var pl = AtlasData.FindByCode(code);
        if (pl != null) { Selected = pl; Workspace.InvalidateVisual(); }
    }

    public void SetOrigin(string code)
    {
        var pl = AtlasData.FindByCode(code);
        if (pl != null) { Origin = pl; Workspace.InvalidateVisual(); }
    }

    public void NextQuiz(bool initial = false)
    {
        QuizPickedIndex = -1;
        QuizOptions.Clear();
        int idx = initial ? 6 : _rng.Next(AtlasData.Places.Length); // Start with Japan (Tokyo) cleanly
        QuizTarget = AtlasData.Places[idx];
        var pool = new List<PlaceInfo> { QuizTarget };
        while (pool.Count < 4)
        {
            var cand = AtlasData.Places[_rng.Next(AtlasData.Places.Length)];
            if (!pool.Contains(cand)) pool.Add(cand);
        }
        // Shuffle options
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        QuizOptions.AddRange(pool);
        if (!initial) Workspace.InvalidateVisual();
    }

    public void AnswerQuiz(int idx)
    {
        if (QuizPickedIndex >= 0 || idx < 0 || idx >= QuizOptions.Count) return;
        QuizPickedIndex = idx;
        QuizTotal++;
        if (QuizOptions[idx].Code == QuizTarget.Code) { QuizScore++; QuizStreak++; }
        else QuizStreak = 0;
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
        string path = Path.Combine(DataDir, "atlasdunia-routes.csv");
        AtlasData.ExportCsv(path, Origin);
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
            else if (a == "--tab") { i++; SetTab(v.Equals("quiz", StringComparison.OrdinalIgnoreCase) ? AtlasTab.Quiz : AtlasTab.Map); }
            else if (a == "--from") { i++; SetOrigin(v); }
            else if (a == "--to") { i++; SelectPlace(v); }
            else if (a == "--answer-demo")
            {
                for (int k = 0; k < QuizOptions.Count; k++)
                    if (QuizOptions[k].Code == QuizTarget.Code) { AnswerQuiz(k); break; }
            }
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
