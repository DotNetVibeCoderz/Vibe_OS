using System;
using System.IO;
using Buitenzorg.UI;
using TutorBelajar.Core;
using Window = Buitenzorg.UI.Window;

namespace TutorBelajar.UI;

public sealed class TutorApp
{
    public readonly Window W;
    public readonly TutorWorkspace Workspace;
    public TutorEngine Engine { get; }
    public TutorPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public TutorApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? TutorEngine.DefaultDataDir() : dataDir;
        Engine = new TutorEngine(I18n.IsEn);
        P = TutorPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new TutorWorkspace(this);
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
        P = TutorPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Engine.SeedStarterDialog(I18n.IsEn);
        Workspace.RefreshWatermark();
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

    public string SaveProgress()
    {
        string path = Engine.SaveTtr(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportNotes()
    {
        string path = Engine.ExportNotesMd(DataDir, I18n.IsEn);
        ShowToast(I18n.T("toast.md") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Workspace.Tab = v.Equals("quiz", StringComparison.OrdinalIgnoreCase) ? TutorTab.Quiz : TutorTab.Tutor; W.UpdateLayout(); }
            else if (a == "--answer-demo") Engine.AnswerQuiz(Engine.Questions[Engine.QuizIndex].CorrectIndex);
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("TutorBelajar");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "TUTOR_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new TutorApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Engine.Topics.Count == 8 && app.Engine.Questions.Count == 4, "8 STEM topics & 4 quiz tracks loaded");

            var matched = app.Engine.AskQuestion("Bagaimana cara kerja Integral Simpson?", false);
            c.That(matched.Formula.Contains("h/3"), "keyword matcher finds Simpson integral accurately");

            var matched2 = app.Engine.AskQuestion("Apa bedanya PBKDF2 dan SHA256?", false);
            c.That(matched2.Formula.Contains("PBKDF2"), "keyword matcher finds PBKDF2 security topic");

            // Quiz answer + mastery increment
            int m0 = app.Engine.Mastery[0];
            bool ok = app.Engine.AnswerQuiz(2); // Correct for Int[0..pi] sin(x) = 2.0
            c.That(ok && app.Engine.QuizCorrect == 1 && app.Engine.Mastery[0] > m0, "correct quiz answer increases mastery");
            app.Engine.NextQuiz();
            c.That(app.Engine.QuizIndex == 1 && app.Engine.SelectedChoice == -1, "NextQuiz advances cleanly");

            // Save .TTR & Export Markdown notes
            string ttr = app.SaveProgress();
            c.That(File.Exists(ttr) && File.ReadAllText(ttr).Contains("TUTORBELAJAR_V1"), "PROGRESS.TTR saved");

            string md = app.ExportNotes();
            c.That(File.Exists(md) && File.ReadAllText(md).Contains("**Tutor:**"), "CATATAN_TUTOR.MD exported");

            // Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tab.quiz") == "Adaptive Quiz" && app.Engine.Dialog[0].Text.Contains("derivatives"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.quiz") == "Kuis Adaptif" && app.Engine.Dialog[0].Text.Contains("turunan"), "Indonesian i18n active");

            // Headless rendering: Tutor Dark ID, Quiz Answered Dark ID, Tutor Dark EN, Tutor Light ID
            app.Workspace.Tab = TutorTab.Tutor; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Tutor dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = TutorTab.Quiz; app.Engine.QuizIndex = 0; app.Engine.AnswerQuiz(2);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Quiz dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = TutorTab.Tutor; app.SetLang(Lang.En); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Tutor dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Tutor light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
