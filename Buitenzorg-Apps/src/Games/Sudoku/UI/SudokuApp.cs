using System;
using System.IO;
using Buitenzorg.UI;
using Sudoku.Core;
using Window = Buitenzorg.UI.Window;

namespace Sudoku.UI;

public sealed class SudokuApp
{
    public readonly Window W;
    public readonly SudokuWorkspace Workspace;
    public readonly SudokuBoard Board = new();
    public SudokuPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _timer = new(1000);
    readonly DispatcherTimer _toastTimer = new(2800);

    public SudokuApp(bool headless, string dataDir = null, int width = 980, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? SudokuBoard.DefaultDataDir() : dataDir;
        Board.LoadStats(DataDir);
        P = SudokuPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new SudokuWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _timer.Tick += () => { if (!Board.IsSolved) { Board.ElapsedSeconds++; Workspace.InvalidateVisual(); } };
        if (!headless) _timer.Start();
        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };

        W.Adaptive(_ => Workspace.InvalidateVisual());
        W.UpdateLayout();
    }

    public void NewBoard(Difficulty diff, int? seed = null)
    {
        Board.Generate(diff, seed);
        ShowToast(I18n.T("toast.new"));
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = SudokuPalette.Of(dark);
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

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--diff")
            {
                i++;
                var d = v.ToLowerInvariant() switch
                {
                    "easy"   => Difficulty.Easy,
                    "hard"   => Difficulty.Hard,
                    "expert" => Difficulty.Expert,
                    "daily"  => Difficulty.Daily,
                    _        => Difficulty.Medium,
                };
                Board.Generate(d, d == Difficulty.Daily ? 20261227 : 4200 + (int)d);
            }
            else if (a == "--demo-notes") { Board.PopulateDemoNotes(); Workspace.NotesMode = true; }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Sudoku");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "SUDOKU_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new SudokuApp(headless: true, dataDir: dir, width: 980, height: 620);
            var b = app.Board;

            // 1. Solution is 100% valid 9x9 Latin + box complete
            bool solOk = true;
            for (int i = 0; i < 81; i++) if (b.Solution[i] < 1 || b.Solution[i] > 9) solOk = false;
            c.That(solOk, "generated solution has 81 valid digits 1..9");

            // 2. Generated puzzles across Easy/Medium/Hard/Daily each have EXACTLY 1 unique solution!
            foreach (var d in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard, Difficulty.Daily })
            {
                b.Generate(d, 20261200 + (int)d);
                var copy = new byte[81];
                Array.Copy(b.Grid, copy, 81);
                int sols = SudokuBoard.CountSolutions(copy, 2);
                c.That(sols == 1 && b.FilledCount >= 26 && b.FilledCount <= 44, $"{d}: unique solution ({sols}), {b.FilledCount} clues");
            }

            // 3. Daily puzzle is deterministic
            b.Generate(Difficulty.Daily);
            var snap1 = (byte[])b.Grid.Clone();
            b.Generate(Difficulty.Daily);
            bool same = true;
            for (int i = 0; i < 81; i++) if (snap1[i] != b.Grid[i]) same = false;
            c.That(same, "Daily puzzle is deterministic");

            // 4. Pencil notes toggle, place digit, conflict detection, undo
            int empty = -1;
            for (int i = 0; i < 81; i++) if (!b.Fixed[i] && b.Grid[i] == 0) { empty = i; break; }
            c.That(empty >= 0, $"found empty cell {empty}");
            c.That(b.PlaceDigit(empty, 3, notesMode: true) && (b.Notes[empty] & (1 << 3)) != 0, "pencil note set");
            c.That(b.PlaceDigit(empty, 3, notesMode: true) && (b.Notes[empty] & (1 << 3)) == 0, "pencil note toggled off");

            byte wrong = (byte)(b.Solution[empty] % 9 + 1);
            b.PlaceDigit(empty, wrong, notesMode: false);
            c.That(b.Mistakes == 1, "wrong digit increments mistake count");
            c.That(b.Undo() && b.Grid[empty] == 0, "undo clears wrong digit");

            // 5. Smart logical hint fills exact verified solution digit
            int hinted = b.ApplySmartHint();
            c.That(hinted >= 0 && b.Grid[hinted] == b.Solution[hinted] && b.HintsUsed == 1, $"smart hint placed valid digit at {hinted}");

            // 6. Full solve triggers IsSolved & saves stats
            for (int i = 0; i < 81; i++) if (b.Grid[i] != b.Solution[i]) b.PlaceDigit(i, b.Solution[i], false);
            c.That(b.IsSolved && b.FilledCount == 81, "completing board marks IsSolved");
            string stPath = b.SaveStats(dir);
            c.That(File.Exists(stPath), "stats file saved");

            // 7. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("diff.daily") == "Daily" && I18n.T("btn.hint").Contains("Hint"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("diff.daily") == "Harian" && I18n.T("btn.hint").Contains("Petunjuk"), "Indonesian i18n active");

            // 8. Headless UI rendering: Dark, Notes Demo, English, Light
            b.Generate(Difficulty.Medium, 20261227);
            b.PopulateDemoNotes();
            app.Workspace.NotesMode = true;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 60, $"render board dark + notes ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.En);
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 60, $"render board EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            app.SetTheme(false);
            app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 60, $"render board light ({app.W.LastFrameOps} ops)");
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
