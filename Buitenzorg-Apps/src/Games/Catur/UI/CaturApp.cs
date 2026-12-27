using System;
using System.IO;
using Buitenzorg.UI;
using Catur.Core;
using Window = Buitenzorg.UI.Window;

namespace Catur.UI;

public sealed class CaturApp
{
    public readonly ChessBoard Board = new();
    public readonly Window W;
    public readonly CaturWorkspace Workspace;
    public ChessPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public BoardTheme BoardStyle { get; private set; } = BoardTheme.Wood;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _clockTimer = new(1000);
    readonly DispatcherTimer _toastTimer = new(2800);

    public CaturApp(bool headless, string dataDir = null, int width = 980, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDir() : dataDir;
        P = ChessPalette.Of(Dark, BoardStyle);
        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new CaturWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _clockTimer.Tick += () => Workspace.TickClock(1.0);
        if (!headless) _clockTimer.Start();
        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };

        W.Adaptive(_ => Workspace.InvalidateVisual());
        W.UpdateLayout();
    }

    public static string DefaultDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/CATUR";
        if (Directory.Exists("/ram")) return "/ram/CATUR";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgCatur");
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = ChessPalette.Of(Dark, BoardStyle);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void CycleBoardStyle()
    {
        BoardStyle = (BoardTheme)(((int)BoardStyle + 1) % 3);
        P = ChessPalette.Of(Dark, BoardStyle);
        Workspace.InvalidateVisual();
    }

    public void SetBoardStyle(BoardTheme style)
    {
        BoardStyle = style;
        P = ChessPalette.Of(Dark, BoardStyle);
        Workspace.InvalidateVisual();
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

    public string ExportPgn()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "GAME.PGN");
        string pgn = Board.ExportPgn(I18n.T("player.white"), Workspace.Mode == PlayMode.VsAi ? I18n.T("player.ai") : I18n.T("player.black"));
        File.WriteAllText(path, pgn);
        ShowToast(I18n.T("toast.pgn") + " " + path);
        return path;
    }

    /// <summary>Plays a classic Italian Game opening sequence for showcase screenshots.</summary>
    public void PlayDemoOpening()
    {
        Board.LoadFen(ChessBoard.StartFen);
        string[] ucis = { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "f8c5", "c2c3", "g8f6", "d2d4", "e5d4", "c3d4", "c5b4", "b1c3", "f6e4", "e1g1" };
        foreach (var u in ucis)
        {
            foreach (var m in Board.GenerateLegalMoves())
                if (m.Uci == u) { Board.PlayMove(m); break; }
        }
        Workspace.InvalidateVisual();
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--board")
            {
                i++;
                SetBoardStyle(v.ToLowerInvariant() switch { "emerald" => BoardTheme.Emerald, "slate" => BoardTheme.Slate, _ => BoardTheme.Wood });
            }
            else if (a == "--mode")
            {
                i++;
                Workspace.StartNewGame(v.ToLowerInvariant() switch { "local" => PlayMode.TwoPlayer, "puzzle" => PlayMode.Puzzle, _ => PlayMode.VsAi });
            }
            else if (a == "--puzzle" && int.TryParse(v, out int pz)) { i++; Workspace.Mode = PlayMode.Puzzle; Workspace.LoadPuzzle(pz); }
            else if (a == "--demo-opening") { PlayDemoOpening(); }
            else if (a == "--hint") { Workspace.ShowHint(); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Catur");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "CATURTST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new CaturApp(headless: true, dataDir: dir, width: 980, height: 620);
            var b = app.Board;

            // 1. Initial legal moves = 20 & FEN roundtrip
            c.That(b.GenerateLegalMoves().Count == 20, $"initial legal moves = {b.GenerateLegalMoves().Count} (expected 20)");
            c.That(b.ToFen() == ChessBoard.StartFen, "StartFen roundtrip exact");

            // 2. Fool's Mate checkmate detection
            foreach (var u in new[] { "f2f3", "e7e5", "g2g4", "d8h4" })
                foreach (var m in b.GenerateLegalMoves()) if (m.Uci == u) { b.PlayMove(m); break; }
            c.That(b.Status() == GameStatus.BlackWinsMate, $"Fool's Mate status = {b.Status()}");
            c.That(b.SanHistory[^1].EndsWith("#"), $"SAN ends with #: {b.SanHistory[^1]}");

            // 3. Undo restores board completely
            c.That(b.UndoMove() && b.Status() == GameStatus.Playing, "undo exits checkmate");

            // 4. Castling, En Passant, Promotion & Stalemate
            b.LoadFen("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
            bool hasCastleK = false, hasCastleQ = false;
            foreach (var m in b.GenerateLegalMoves()) { if (m.IsCastle && m.To == 62) hasCastleK = true; if (m.IsCastle && m.To == 58) hasCastleQ = true; }
            c.That(hasCastleK && hasCastleQ, "kingside & queenside castling legal");

            b.LoadFen("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1");
            bool hasEp = false;
            foreach (var m in b.GenerateLegalMoves()) if (m.IsEnPassant && m.Uci == "e5d6") hasEp = true;
            c.That(hasEp, "en passant capture legal");

            b.LoadFen("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1");
            c.That(b.Status() == GameStatus.DrawStalemate, "stalemate detected");

            b.LoadFen("4k3/P7/8/8/8/8/8/4K3 w - - 0 1");
            int promos = 0;
            foreach (var m in b.GenerateLegalMoves()) if (m.From == 8 && m.Promo != 0) promos++;
            c.That(promos == 4, $"pawn promotion generates 4 pieces ({promos})");

            // 5. AI finds Mate-in-1 on puzzle #1 (Back-Rank Mate Rd8#)
            b.LoadFen(ChessBoard.Puzzles[0].Fen);
            var best = b.FindBestMove(3);
            c.That(best.HasValue && best.Value.Uci == "d1d8", $"AI solves back-rank mate: {best?.Uci}");

            // 6. All 12 curated puzzles load cleanly and have legal moves
            bool allPuzOk = true;
            foreach (var pz in ChessBoard.Puzzles)
            {
                b.LoadFen(pz.Fen);
                if (b.GenerateLegalMoves().Count == 0) allPuzOk = false;
            }
            c.That(allPuzOk && ChessBoard.Puzzles.Length == 12, $"all {ChessBoard.Puzzles.Length} puzzles valid");

            // 7. Demo opening + PGN export
            app.PlayDemoOpening();
            c.That(b.SanHistory.Count == 15 && b.SanHistory[^1] == "O-O", $"demo opening castled ({b.SanHistory.Count} plies)");
            string pgn = app.ExportPgn();
            c.That(File.Exists(pgn) && File.ReadAllText(pgn).Contains("O-O"), "PGN exported cleanly");

            // 8. Bilingual ID + EN & All 3 board styles + Light theme rendering
            app.SetLang(Lang.En);
            c.That(I18n.T("mode.puzzle") == "Puzzles", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("mode.puzzle") == "Teka-Teki", "Indonesian i18n active");

            foreach (BoardTheme bt in Enum.GetValues(typeof(BoardTheme)))
            {
                app.SetBoardStyle(bt);
                app.W.UpdateLayout();
                app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 30, $"render board {bt} ({app.W.LastFrameOps} ops)");
            }
            app.Workspace.StartNewGame(PlayMode.Puzzle);
            app.Workspace.ShowHint();
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render puzzle mode ({app.W.LastFrameOps} ops)");

            app.SetTheme(false);
            app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 30, $"render light theme ({app.W.LastFrameOps} ops)");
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
