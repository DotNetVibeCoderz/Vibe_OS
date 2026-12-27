using System;
using System.IO;
using Buitenzorg.UI;
using KetikCepat.Core;
using Window = Buitenzorg.UI.Window;

namespace KetikCepat.UI;

public sealed class TypingApp
{
    public readonly Window W;
    public readonly TypingWorkspace Workspace;
    public readonly TypingEngine Engine = new();
    public TypingPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }

    readonly DispatcherTimer _timer = new(250);

    public TypingApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? TypingEngine.DefaultDataDir() : dataDir;
        Engine.LoadScores(DataDir);
        P = TypingPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new TypingWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _timer.Tick += () => { if (Engine.Started && !Engine.Finished) { Engine.ElapsedSeconds += 0.25; Workspace.InvalidateVisual(); } };
        if (!headless) _timer.Start();

        W.Adaptive(_ => Workspace.InvalidateVisual());
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = TypingPalette.Of(dark);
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

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--lesson" && int.TryParse(v, out int idx)) { i++; Engine.SelectLesson(idx); }
            else if (a == "--demo-progress") { Engine.SimulateDemoProgress(0.45); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("KetikCepat");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KETIK_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new TypingApp(headless: true, dataDir: dir, width: 1020, height: 620);
            var eng = app.Engine;

            // 1. 6 Lessons loaded
            c.That(TypingEngine.Lessons.Length == 6, $"loaded {TypingEngine.Lessons.Length} typing lessons");

            // 2. Typing accuracy, error tracking & weakest keys
            eng.SelectLesson(0); // Home row
            string p0 = eng.Target;
            c.That(eng.TypeChar(p0[0]) && eng.Cursor == 1, "correct char advances cursor");
            c.That(!eng.TypeChar('~') && eng.TotalErrors == 1 && eng.KeyErrors.Count == 1, "wrong char records error & weakest key");
            eng.Backspace();
            c.That(eng.Cursor == 0, "backspace moves cursor back");

            // 3. Complete full lesson -> calculates WPM & updates BestWpm
            eng.Reset();
            eng.ElapsedSeconds = 12.0; // 12 seconds for ~85 chars => ~85 WPM
            foreach (char ch in eng.Target) eng.TypeChar(ch);
            c.That(eng.Finished && eng.AccuracyPercent == 100 && eng.CurrentWpm >= 60, $"completed lesson: {eng.CurrentWpm} WPM, {eng.AccuracyPercent}% acc");

            // 4. Score persistence roundtrip
            string scPath = eng.SaveScores(dir);
            var eng2 = new TypingEngine();
            eng2.LoadScores(dir);
            c.That(File.Exists(scPath) && eng2.BestWpm == eng.BestWpm, "high score persists across restarts");

            // 5. Finger zone mapping
            c.That(TypingEngine.FingerZone('f') == 3 && TypingEngine.FingerZone('j') == 4 && TypingEngine.FingerZone(' ') == 8, "QWERTY finger zones exact");

            // 6. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("hud.wpm") == "SPEED (WPM)" && TypingEngine.FingerLabel(3) == "Left Index", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("hud.wpm") == "KECEPATAN (WPM)" && TypingEngine.FingerLabel(3) == "Jari Telunjuk Kiri", "Indonesian i18n active");

            // 7. Headless UI rendering: ID Prose, C#/Rust Code, EN Prose, Light Theme
            eng.SelectLesson(2); eng.SimulateDemoProgress(0.45);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 80, $"render ID prose + QWERTY dark ({app.W.LastFrameOps} ops)");

            eng.SelectLesson(4); eng.SimulateDemoProgress(0.42);
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 80, $"render C#/Rust code drill ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.En);
            eng.SelectLesson(3); eng.SimulateDemoProgress(0.45);
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 80, $"render EN prose dark ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            eng.SelectLesson(2); eng.SimulateDemoProgress(0.45);
            app.SetTheme(false);
            app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 80, $"render light theme ({app.W.LastFrameOps} ops)");
        }
        catch (Exception ex)
        {
            c.That(false, "exception: " + ex);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
