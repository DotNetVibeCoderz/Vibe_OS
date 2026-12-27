using System;
using System.IO;
using Buitenzorg.UI;
using IngatKartu.Core;
using Window = Buitenzorg.UI.Window;

namespace IngatKartu.UI;

public sealed class IngatKartuApp
{
    public readonly SrsStore Store;
    public readonly Window W;
    public readonly IngatKartuWorkspace Workspace;
    public StudyPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public DateTime Today { get; set; } = DateTime.Today;
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public IngatKartuApp(bool headless, string dataDir = null, int width = 980, int height = 610)
    {
        Store = new SrsStore(dataDir);
        P = StudyPalette.Of(Dark);
        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new IngatKartuWorkspace(this);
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
        P = StudyPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.RefreshPlaceholders();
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

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--deck" && int.TryParse(v, out int d)) { i++; Workspace.StartDeck(d); }
            else if (a == "--tab" && Enum.TryParse<StudyTab>(v, true, out var t)) { i++; Workspace.SwitchTab(t); }
            else if (a == "--quiz") { Workspace.QuizMode = true; Workspace.SwitchTab(StudyTab.Study); }
            else if (a == "--reveal") { if (Workspace.ActiveTab != StudyTab.Study) Workspace.StartDeck(Workspace.SelectedDeckIndex); Workspace.RevealAnswer(); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("IngatKartu");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "IKTST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new IngatKartuApp(headless: true, dataDir: dir, width: 980, height: 610);
            app.Today = new DateTime(2026, 12, 27);

            // 1. Starter decks seeded
            c.That(app.Store.Decks.Count == 4, $"starter decks = {app.Store.Decks.Count} (expected 4)");
            c.That(app.Store.TotalCards == 80, $"starter cards = {app.Store.TotalCards} (expected 80)");

            // 2. SM-2 algorithm checks
            var probe = new Flashcard { Id = "p1", Front = "Q", Back = "A", DueDate = app.Today };
            var (d1, ef1, r1) = SrsStore.PreviewSm2(probe, ReviewGrade.Good);
            c.That(d1 == 1 && r1 == 1 && Math.Abs(ef1 - 2.5) < 0.01, $"SM-2 1st Good: {d1}d, reps={r1}, EF={ef1:0.00}");
            app.Store.GradeCard(probe, ReviewGrade.Good, app.Today);
            var (d2, _, r2) = SrsStore.PreviewSm2(probe, ReviewGrade.Good);
            c.That(d2 == 6 && r2 == 2, $"SM-2 2nd Good: {d2}d, reps={r2}");
            app.Store.GradeCard(probe, ReviewGrade.Good, app.Today.AddDays(1));
            var (d3, _, _) = SrsStore.PreviewSm2(probe, ReviewGrade.Easy);
            c.That(d3 >= 15, $"SM-2 3rd Easy grows interval: {d3}d");
            app.Store.GradeCard(probe, ReviewGrade.Again, app.Today.AddDays(7));
            c.That(probe.Repetitions == 0 && probe.IntervalDays == 0 && probe.Lapses == 1, "SM-2 Again resets reps & counts lapse");

            // 3. Quiz fuzzy answer matching
            c.That(SrsStore.CheckTypedAnswer("tangguh", "Tangguh / cepat pulih"), "quiz matches slash alternative");
            c.That(SrsStore.CheckTypedAnswer("O(log n)", "O(log n)"), "quiz matches exact normalized");
            c.That(!SrsStore.CheckTypedAnswer("wrong", "Tangguh / cepat pulih"), "quiz rejects wrong answer");

            // 4. Persistence & CSV export
            app.Workspace.StartDeck(0);
            var firstCard = app.Workspace.CurrentCard;
            c.That(firstCard != null, "deck 0 has due cards");
            app.Workspace.RevealAnswer();
            app.Workspace.RateCurrent(ReviewGrade.Easy);
            var reloaded = new SrsStore(dir);
            c.That(reloaded.TotalReviews == app.Store.TotalReviews && reloaded.Decks[0].Cards.Count == 22, "IKDB persistence roundtrip");

            string csv = app.Store.ExportDeckCsv(app.Store.Decks[0]);
            c.That(File.Exists(csv) && File.ReadAllLines(csv).Length == 23, "CSV export writes header + 22 cards");

            // 5. Bilingual ID + EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tab.decks") == "Decks" && app.Store.Decks[0].Name == "Core English-Indonesian", "English localization active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.decks") == "Dek Kartu" && app.Store.Decks[0].Name == "Kosakata Inggris Inti", "Indonesian localization active");

            // 6. Render all 4 tabs + study revealed + light theme
            foreach (StudyTab t in Enum.GetValues(typeof(StudyTab)))
            {
                app.Workspace.SwitchTab(t);
                app.W.UpdateLayout();
                app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 18, $"render tab {t} ({app.W.LastFrameOps} ops)");
            }
            app.Workspace.StartDeck(2);
            app.Workspace.RevealAnswer();
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 18, $"render study revealed ({app.W.LastFrameOps} ops)");

            app.SetTheme(false);
            app.Workspace.SwitchTab(StudyTab.Decks);
            app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 18, $"render light theme ({app.W.LastFrameOps} ops)");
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
