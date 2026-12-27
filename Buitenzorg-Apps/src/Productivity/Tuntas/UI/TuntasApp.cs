using System;
using System.IO;
using Buitenzorg.UI;
using Tuntas.Core;
using TaskStatus = Tuntas.Core.TaskStatus;
using Window = Buitenzorg.UI.Window;

namespace Tuntas.UI;

public sealed class TuntasApp
{
    public readonly Window W;
    public readonly TuntasWorkspace Workspace;
    public TaskBoard Board { get; private set; }
    public BoardPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _pomoTimer = new(1000);
    readonly DispatcherTimer _toastTimer = new(2800);

    public TuntasApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? TaskBoard.DefaultDataDir() : dataDir;
        string tnt = Path.Combine(DataDir, "BOARD.TNT");
        Board = File.Exists(tnt) ? TaskBoard.LoadTnt(tnt) : TaskBoard.CreateDefault();
        P = BoardPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new TuntasWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _pomoTimer.Tick += () => { if (Board.TimerRunning) { Board.TickTimer(1); Workspace.InvalidateVisual(); } };
        if (!headless) _pomoTimer.Start();
        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };

        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = BoardPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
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

    public string SaveAll() => Board.SaveTnt(DataDir);

    public string ExportMd()
    {
        string path = Board.ExportMarkdown(DataDir);
        ShowToast(I18n.T("toast.exported") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Workspace.Tab = v.Equals("focus", StringComparison.OrdinalIgnoreCase) ? TuntasTab.Focus : TuntasTab.Board; W.UpdateLayout(); }
            else if (a == "--running") { Board.TimerRunning = true; Board.RemainingSeconds = 18 * 60 + 42; }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Tuntas");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "TUNTAS_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new TuntasApp(headless: true, dataDir: dir, width: 1020, height: 620);

            // 1. Starter Kanban columns populated
            c.That(app.Board.Tasks.Count == 8, $"loaded {app.Board.Tasks.Count} starter tasks");
            c.That(app.Board.Column(TaskStatus.Todo).Count == 3 && app.Board.Column(TaskStatus.Doing).Count == 2 && app.Board.Column(TaskStatus.Done).Count == 3, "3 Kanban columns populated");
            c.That(app.Board.CompletionPercent == 38, $"initial completion = {app.Board.CompletionPercent}%");

            // 2. Add, move across columns, filter & delete
            var nt = app.Board.AddTask("Uji Kanban Otomatis", TaskPriority.High);
            c.That(app.Board.Column(TaskStatus.Todo).Count == 4, "new task enters Todo");
            c.That(app.Board.MoveTask(nt.Id, +1) && nt.Status == TaskStatus.Doing, "move right Todo -> Doing");
            c.That(app.Board.MoveTask(nt.Id, +1) && nt.Status == TaskStatus.Done, "move right Doing -> Done");
            c.That(app.Board.MoveTask(nt.Id, -1) && nt.Status == TaskStatus.Doing, "move left Done -> Doing");
            c.That(app.Board.Column(TaskStatus.Doing, (int)TaskPriority.High).Count >= 2, "priority filter works");

            // 3. Persistence .TNT & Markdown export
            string tnt = app.SaveAll();
            var loaded = TaskBoard.LoadTnt(tnt);
            c.That(loaded.Tasks.Count == app.Board.Tasks.Count && loaded.CompletedPomodoros == app.Board.CompletedPomodoros, "TNT persistence roundtrip exact");
            c.That(app.Board.DeleteTask(nt.Id) && app.Board.Tasks.Count == 8, "delete task works");

            string md = app.ExportMd();
            string mdTxt = File.ReadAllText(md);
            c.That(File.Exists(md) && mdTxt.Contains("# Tuntas") && mdTxt.Contains("- [x]"), "Markdown checklist exported");

            // 4. Pomodoro timer countdown & phase completion
            app.Board.TimerRunning = true;
            app.Board.RemainingSeconds = 2;
            app.Board.TickTimer(1);
            c.That(app.Board.RemainingSeconds == 1 && app.Board.FormatClock() == "00:01", "timer ticks 2s -> 1s");
            int beforePomo = app.Board.CompletedPomodoros;
            app.Board.TickTimer(1);
            c.That(app.Board.CompletedPomodoros == beforePomo + 1 && app.Board.Phase != PomodoroPhase.Focus, "completing focus increments Pomodoro & switches to break");
            app.Board.NextPhase(false);
            c.That(app.Board.Phase == PomodoroPhase.Focus && app.Board.FormatClock() == "25:00", "next phase returns to 25:00 focus");

            // 5. Skia Focus Ring renders cleanly
            var ring = FocusRingArt.Render(app.Board, 240, app.P);
            c.That(ring != null && ring.Width == 240, "Skia Focus ring bitmap rendered");

            // 6. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("col.doing") == "In Progress" && app.Board.Tasks[0].Title.Contains("Servo"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("col.doing") == "Sedang Berjalan" && app.Board.Tasks[0].Title.Contains("Susun"), "Indonesian i18n active");

            // 7. Board, Focus, EN & Light theme rendering
            app.Workspace.Tab = TuntasTab.Board;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Board dark ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = TuntasTab.Focus;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 25, $"render Focus dark ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.En);
            app.Workspace.Tab = TuntasTab.Board;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Board EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 35, $"render Board light ({app.W.LastFrameOps} ops)");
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
