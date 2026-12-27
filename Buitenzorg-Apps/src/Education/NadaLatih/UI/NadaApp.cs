using System;
using System.IO;
using Buitenzorg.UI;
using NadaLatih.Core;
using Window = Buitenzorg.UI.Window;

namespace NadaLatih.UI;

public sealed class NadaApp
{
    public readonly Window W;
    public readonly NadaWorkspace Workspace;
    public MusicPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public NadaTab Tab { get; set; } = NadaTab.Piano;
    public int RootPc { get; set; } = 0; // C
    public int ChordIndex { get; set; } = 2; // Major 7th (rich 4-note visual!)
    public int ScaleIndex { get; set; } = 3; // Nusantara Pelog!
    public int Bpm { get; set; } = 110;

    public int QuizIndex { get; private set; } = 0;
    public int QuizPicked { get; private set; } = -1;
    public int QuizScore { get; private set; } = 0;
    public int QuizTotal { get; private set; } = 0;

    public string DataDir { get; }
    public string ToastText { get; private set; } = "";
    readonly DispatcherTimer _toastTimer = new(2800);

    public NadaApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? (Directory.Exists("/data") ? "/data" : Path.GetTempPath()) : dataDir;
        P = MusicPalette.Of(Dark);

        W = new Window($"{I18n.AppTitle} — {I18n.Subtitle}", width, height, headless);
        Workspace = new NadaWorkspace(this);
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
        P = MusicPalette.Of(dark);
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

    public void AnswerQuiz(int idx)
    {
        if (QuizPicked >= 0) return;
        QuizPicked = idx;
        QuizTotal++;
        if (idx == MusicTheory.QuizBank[QuizIndex % MusicTheory.QuizBank.Length].CorrectIndex) QuizScore++;
        Workspace.InvalidateVisual();
    }

    public void NextQuiz()
    {
        QuizIndex = (QuizIndex + 1) % MusicTheory.QuizBank.Length;
        QuizPicked = -1;
        Workspace.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string ExportWav()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "nadalatih-chord.wav");
        MusicTheory.ExportChordWav(path, RootPc, ChordIndex, Bpm);
        ShowToast(I18n.WavToast + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Tab = v.Equals("ear", StringComparison.OrdinalIgnoreCase) ? NadaTab.Ear : NadaTab.Piano; }
            else if (a == "--root" && int.TryParse(v, out int r)) { i++; RootPc = ((r % 12) + 12) % 12; }
            else if (a == "--chord" && int.TryParse(v, out int ch)) { i++; ChordIndex = Math.Clamp(ch, 0, MusicTheory.Chords.Length - 1); }
            else if (a == "--scale" && int.TryParse(v, out int sc)) { i++; ScaleIndex = Math.Clamp(sc, 0, MusicTheory.Scales.Length - 1); }
            else if (a == "--answer-demo") AnswerQuiz(MusicTheory.QuizBank[QuizIndex % MusicTheory.QuizBank.Length].CorrectIndex);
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
