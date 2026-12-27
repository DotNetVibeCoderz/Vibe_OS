using System;
using System.Collections.Generic;
using System.IO;
using Buitenzorg.UI;
using TebakKata.Core;
using Window = Buitenzorg.UI.Window;

namespace TebakKata.UI;

public sealed class WordApp
{
    public readonly Window W;
    public readonly WordWorkspace Workspace;
    public WordGameEngine Engine { get; }
    public WordStats Stats { get; }
    public WordPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public WordApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? WordStats.DefaultDataDir() : dataDir;
        string tkt = Path.Combine(DataDir, "TEBAK.TKT");
        Stats = File.Exists(tkt) ? WordStats.LoadTkt(tkt) : new WordStats();
        Engine = new WordGameEngine(I18n.Current);
        P = WordPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new WordWorkspace(this);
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
        P = WordPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Engine.StartNew(Engine.Mode, lang);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void SaveStats() => Stats.SaveTkt(DataDir);

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public void ApplyArgs(string[] args)
    {
        bool demo = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--mode") { i++; Engine.StartNew(v.Equals("free", StringComparison.OrdinalIgnoreCase) ? GameMode.Free : GameMode.Daily, I18n.Current); }
            else if (a == "--demo-play") demo = true;
            else if (a == "--win-demo")
            {
                Engine.LoadDemoBoard(Stats);
                // Complete the winning guess!
                Engine.Backspace(); Engine.Backspace(); Engine.Backspace();
                foreach (char c in Engine.Target.Word) Engine.TypeLetter(c);
                Engine.SubmitGuess(Stats);
            }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
        if (demo) Engine.LoadDemoBoard(Stats);
        Workspace.InvalidateVisual();
    }

    public static Checks SelfTest()
    {
        var c = new Checks("TebakKata");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "TEBAK_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;

            // 1. Validate all 80 ID + 80 EN words are strictly 5 uppercase A-Z letters with zero duplicates
            static bool ValidateBank(WordEntry[] bank)
            {
                var seen = new HashSet<string>();
                foreach (var e in bank)
                {
                    if (e.Word.Length != 5 || !seen.Add(e.Word)) return false;
                    foreach (char ch in e.Word) if (ch < 'A' || ch > 'Z') return false;
                }
                return true;
            }
            c.That(WordGameEngine.IdBank.Length == 80 && ValidateBank(WordGameEngine.IdBank), "80 unique valid 5-letter Indonesian words");
            c.That(WordGameEngine.EnBank.Length == 80 && ValidateBank(WordGameEngine.EnBank), "80 unique valid 5-letter English words");

            // 2. Exact 2-pass evaluation including duplicate letters
            // Secret: BOGOR (two O's at idx 1,3), Guess: OOROO -> idx1=Correct(O), idx3=Correct(O), remaining O's = 0 -> idx0,4 Absent!
            var dupEval = WordGameEngine.EvaluateGuess("OOROO", "BOGOR");
            c.That(dupEval[0] == TileState.Absent && dupEval[1] == TileState.Correct && dupEval[2] == TileState.Present && dupEval[3] == TileState.Correct && dupEval[4] == TileState.Absent,
                "duplicate-letter 2-pass evaluation exact");

            var exactEval = WordGameEngine.EvaluateGuess("HUJAN", "HUJAN");
            c.That(exactEval[0] == TileState.Correct && exactEval[4] == TileState.Correct, "exact match all green");

            // 3. Plausibility guard (blocks gibberish without vowels, accepts valid words)
            c.That(WordGameEngine.IsPlausibleWord("BOGOR", Lang.Id) && !WordGameEngine.IsPlausibleWord("ZZZZZ", Lang.Id), "word plausibility check works");

            // 4. Gameplay loop, keyboard priority merge, hint, win & streak update
            var app = new WordApp(headless: true, dataDir: dir, width: 1020, height: 620);
            app.Engine.StartNew(GameMode.Free, Lang.Id, new WordEntry("HUJAN", "Cuaca & Alam"));
            foreach (char ch in "KARYA") app.Engine.TypeLetter(ch);
            var r1 = app.Engine.SubmitGuess(app.Stats);
            c.That(r1.Accepted && !r1.Finished && app.Engine.CurrentRow == 1, "first guess accepted");
            c.That(app.Engine.KeyStates['A'] == TileState.Present && app.Engine.KeyStates['K'] == TileState.Absent, "keyboard color state updated");

            string h1 = app.Engine.RevealHint();
            string h2 = app.Engine.RevealHint();
            c.That(h1 == "msg.hint_cat" && h2 == "msg.hint_pos" && app.Engine.HintLetterIndex >= 0, "2-tier hint system works");

            foreach (char ch in "HUJAN") app.Engine.TypeLetter(ch);
            var r2 = app.Engine.SubmitGuess(app.Stats);
            c.That(r2.Accepted && r2.Finished && app.Engine.Outcome == GameOutcome.Won, "winning guess detected");
            c.That(app.Engine.KeyStates['A'] == TileState.Correct, "keyboard state upgraded Present -> Correct");
            c.That(app.Stats.Played == 1 && app.Stats.Wins == 1 && app.Stats.Streak == 1 && app.Stats.Dist[1] == 1, "stats & row-2 distribution recorded");

            // 5. .TKT persistence roundtrip
            string tkt = app.Stats.SaveTkt(dir);
            var reloaded = WordStats.LoadTkt(tkt);
            c.That(File.Exists(tkt) && reloaded.Wins == 1 && reloaded.BestStreak == 1 && reloaded.Dist[1] == 1, "TKT stats roundtrip exact");

            // 6. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("mode.daily") == "Daily" && app.Engine.Lexicon == Lang.En, "English i18n & lexicon active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("mode.daily") == "Harian" && app.Engine.Lexicon == Lang.Id, "Indonesian i18n & lexicon active");

            // 7. Headless UI rendering: Demo ID dark, Win ID dark, Demo EN dark, Demo ID light
            app.Engine.LoadDemoBoard(app.Stats);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 60, $"render Demo dark ID ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.En); app.Engine.LoadDemoBoard(app.Stats);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 60, $"render Demo dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.Engine.LoadDemoBoard(app.Stats); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 60, $"render Demo light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
