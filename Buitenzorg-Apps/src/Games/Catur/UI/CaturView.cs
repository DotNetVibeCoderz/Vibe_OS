using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Catur.Core;

namespace Catur.UI;

public enum PlayMode { VsAi, TwoPlayer, Puzzle }

/// <summary>
/// Interactive FIDE tournament chess board, player clocks, AI panel, Puzzle navigator,
/// SAN move history, and promotion picker overlay.
/// </summary>
public sealed class CaturWorkspace : Control
{
    readonly CaturApp _app;

    public PlayMode Mode { get; set; } = PlayMode.VsAi;
    public int AiLevel { get; set; } = 3;
    public int ClockMinutes { get; set; } = 5; // 0 = unlimited
    public bool Flipped { get; set; }
    public int PuzzleIndex { get; set; }
    public int PuzzlesSolved { get; set; }
    public string PuzzleFeedback { get; set; } = "";

    public double WhiteSeconds { get; set; } = 300;
    public double BlackSeconds { get; set; } = 300;
    public bool TimeOutWhite { get; private set; }
    public bool TimeOutBlack { get; private set; }

    int _selectedSq = -1;
    List<ChessMove> _legalFromSel = new();
    ChessMove? _hintMove;
    (int From, int To)? _pendingPromo;
    int _hoverId = -1;
    Rect _boardRect;
    int _sqSize;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;

    public CaturWorkspace(CaturApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public void TickClock(double dtSec)
    {
        if (ClockMinutes <= 0 || Mode == PlayMode.Puzzle) return;
        var st = _app.Board.Status();
        if (st != GameStatus.Playing && st != GameStatus.Check) return;
        if (_app.Board.SanHistory.Count == 0) return;

        if (_app.Board.WhiteToMove)
        {
            WhiteSeconds = Math.Max(0, WhiteSeconds - dtSec);
            if (WhiteSeconds <= 0) TimeOutWhite = true;
        }
        else
        {
            BlackSeconds = Math.Max(0, BlackSeconds - dtSec);
            if (BlackSeconds <= 0) TimeOutBlack = true;
        }
        InvalidateVisual();
    }

    public void StartNewGame(PlayMode mode)
    {
        Mode = mode;
        _selectedSq = -1;
        _legalFromSel.Clear();
        _hintMove = null;
        _pendingPromo = null;
        TimeOutWhite = TimeOutBlack = false;
        WhiteSeconds = BlackSeconds = ClockMinutes * 60.0;
        PuzzleFeedback = "";

        if (mode == PlayMode.Puzzle)
            LoadPuzzle(PuzzleIndex);
        else
            _app.Board.LoadFen(ChessBoard.StartFen);

        InvalidateVisual();
    }

    public void LoadPuzzle(int idx)
    {
        PuzzleIndex = ((idx % ChessBoard.Puzzles.Length) + ChessBoard.Puzzles.Length) % ChessBoard.Puzzles.Length;
        var pz = ChessBoard.Puzzles[PuzzleIndex];
        _app.Board.LoadFen(pz.Fen);
        Flipped = !_app.Board.WhiteToMove;
        _selectedSq = -1;
        _legalFromSel.Clear();
        _hintMove = null;
        _pendingPromo = null;
        PuzzleFeedback = "";
        InvalidateVisual();
    }

    public void ShowHint()
    {
        _hintMove = _app.Board.FindBestMove(3);
        if (_hintMove.HasValue)
            _app.ShowToast($"{I18n.T("toast.hint")} {_hintMove.Value.Uci}");
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var brd = _app.Board;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 16, ty = b.Y + 9, th = 30;
        string brand = "Catur Nusantara";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 24;
        dc.FillRoundRect(new Rect(tx, ty, bw, th), 9, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, th), 9, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, th), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 12;

        tx = DrawPill(dc, 10, tx, ty, th, I18n.T("mode.ai"),     Mode == PlayMode.VsAi);
        tx = DrawPill(dc, 11, tx, ty, th, I18n.T("mode.local"),  Mode == PlayMode.TwoPlayer);
        tx = DrawPill(dc, 12, tx, ty, th, I18n.T("mode.puzzle"), Mode == PlayMode.Puzzle);

        int rx = b.Right - 14;
        rx = DrawRightPill(dc, 20, rx, ty, th, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false);
        rx = DrawRightPill(dc, 21, rx, ty, th, I18n.IsEn ? "EN" : "ID", true);
        rx = DrawRightPill(dc, 22, rx, ty, th, _app.BoardStyle switch { BoardTheme.Emerald => I18n.T("board.emerald"), BoardTheme.Slate => I18n.T("board.slate"), _ => I18n.T("board.wood") }, false);

        // ---- 2. BOARD + SIDEBAR LAYOUT ----
        int pad = 18;
        int availH = b.Height - TopBarH - pad * 2;
        int sideW = Math.Clamp(b.Width - availH - pad * 3, 270, 360);
        int boardSide = Math.Min(availH, b.Width - sideW - pad * 3);
        _sqSize = Math.Max(36, (boardSide - 16) / 8);
        int actualBoard = _sqSize * 8;

        int bx = b.X + pad + 8;
        int by = b.Y + TopBarH + (b.Height - TopBarH - actualBoard) / 2;
        _boardRect = new Rect(bx, by, actualBoard, actualBoard);

        RenderBoard(dc, brd, p);
        RenderSidebar(dc, new Rect(_boardRect.Right + 22, b.Y + TopBarH + pad, b.Right - (_boardRect.Right + 22) - pad, availH), brd, p);

        if (_pendingPromo.HasValue)
            RenderPromotionOverlay(dc, p);

        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 12, Txt.Bold) + 28;
            var tr = new Rect(_boardRect.X + (_boardRect.Width - tw) / 2, b.Bottom - 38, tw, 26);
            dc.FillRoundRect(tr, 13, p.Raised);
            dc.StrokeRoundRect(tr, 13, p.Gold, 1);
            Txt.DrawCenter(dc, tr, _app.ToastText, p.Gold, 12, Txt.Bold);
        }
    }

    void RenderBoard(DrawingContext dc, ChessBoard brd, ChessPalette p)
    {
        // Wooden / metallic Double-Bezel frame around the 8x8 board
        var frame = _boardRect.Inflate(8);
        dc.FillRoundRect(frame, 12, p.Line);
        dc.FillRoundRect(frame.Inflate(-1), 11, p.Surface);

        int whiteKingSq = brd.InCheck(true) ? brd.FindKing(true) : -1;
        int blackKingSq = brd.InCheck(false) ? brd.FindKing(false) : -1;

        for (int vr = 0; vr < 8; vr++)
        {
            for (int vc = 0; vc < 8; vc++)
            {
                int r = Flipped ? 7 - vr : vr;
                int c = Flipped ? 7 - vc : vc;
                int sq = r * 8 + c;
                int x = _boardRect.X + vc * _sqSize;
                int y = _boardRect.Y + vr * _sqSize;
                var sqR = new Rect(x, y, _sqSize, _sqSize);

                bool isLight = ((r + c) & 1) == 0;
                int bg = isLight ? p.SqLight : p.SqDark;
                if (sq == brd.LastFrom) bg = p.SqLastFrom;
                else if (sq == brd.LastTo) bg = p.SqLastTo;
                if (sq == _selectedSq) bg = p.SqSelected;
                if (_hintMove.HasValue && (sq == _hintMove.Value.From || sq == _hintMove.Value.To)) bg = p.Accent;
                if (sq == whiteKingSq || sq == blackKingSq) bg = p.SqCheck;

                dc.FillRect(sqR, bg);

                sbyte pc = brd.Sq[sq];
                if (pc != 0)
                {
                    var bmp = PieceArt.Get(pc, _sqSize, bg);
                    if (bmp != null) dc.DrawImage(bmp, x, y);
                }

                // Legal move indicator dot or capture ring
                bool isLegalTarget = false;
                foreach (var lm in _legalFromSel) if (lm.To == sq) { isLegalTarget = true; break; }
                if (isLegalTarget)
                {
                    if (pc == 0)
                    {
                        int d = _sqSize / 4;
                        dc.Ellipse(new Rect(x + (_sqSize - d) / 2, y + (_sqSize - d) / 2, d, d), 0x1A2E25, true);
                    }
                    else
                    {
                        dc.StrokeRoundRect(sqR.Inflate(-3), _sqSize / 2, p.Gold, 3);
                    }
                }

                // Algebraic rank & file coordinates on edges
                int coordCol = isLight ? p.SqDark : p.SqLight;
                if (vc == 0) Txt.Draw(dc, x + 3, y + 2, (8 - r).ToString(), coordCol, 10, Txt.Bold);
                if (vr == 7) Txt.Draw(dc, x + _sqSize - 11, y + _sqSize - 14, ((char)('a' + c)).ToString(), coordCol, 10, Txt.Bold);
            }
        }
        dc.StrokeRoundRect(_boardRect, 0, p.Line, 1);
    }

    void RenderSidebar(DrawingContext dc, Rect r, ChessBoard brd, ChessPalette p)
    {
        int y = r.Y;
        var st = CurrentStatus();
        int mat = brd.MaterialAdvantageWhite();

        // Status Banner Card
        var stCard = new Rect(r.X, y, r.Width, 50);
        dc.FillRoundRect(stCard, 12, p.Line);
        var stIn = stCard.Inflate(-1);
        int stBg = (st == GameStatus.Check || st == GameStatus.WhiteWinsMate || st == GameStatus.BlackWinsMate) ? p.AccentSoft : p.Surface;
        dc.FillRoundRect(stIn, 11, stBg);
        string statusText = StatusLabel(st);
        int statusCol = st == GameStatus.Check ? p.Danger
            : (st == GameStatus.WhiteWinsMate || st == GameStatus.BlackWinsMate) ? p.Gold : p.Ink;
        Txt.Draw(dc, stIn.X + 14, stIn.Y + 8, Txt.Fit(statusText, stIn.Width - 28, 14, Txt.Bold), statusCol, 14, Txt.Bold);
        string sub = Mode == PlayMode.Puzzle
            ? $"{I18n.T("puz.header")} #{PuzzleIndex + 1}/{ChessBoard.Puzzles.Length}  ·  {PuzzlesSolved} ✓"
            : $"{I18n.T("player.white")} vs {(Mode == PlayMode.VsAi ? $"{I18n.T("player.ai")} (Lv {AiLevel})" : I18n.T("player.black"))}";
        Txt.Draw(dc, stIn.X + 14, stIn.Y + 29, sub, p.Muted, 11);
        y += 58;

        // Player Cards + Clocks (Top = Black unless flipped)
        bool topBlack = !Flipped;
        DrawPlayerCard(dc, new Rect(r.X, y, r.Width, 48), topBlack ? false : true, mat, p);
        y += 54;
        DrawPlayerCard(dc, new Rect(r.X, y, r.Width, 48), topBlack ? true : false, mat, p);
        y += 58;

        // Mode-specific Controls Card (AI Level + Clock OR Puzzle Card)
        if (Mode == PlayMode.Puzzle)
        {
            var pz = ChessBoard.Puzzles[PuzzleIndex];
            var pCard = new Rect(r.X, y, r.Width, 106);
            dc.FillRoundRect(pCard, 12, p.Line);
            var pIn = pCard.Inflate(-1);
            dc.FillRoundRect(pIn, 11, p.Surface);
            Txt.Draw(dc, pIn.X + 12, pIn.Y + 10, Txt.Fit(pz.Title, pIn.Width - 24, 14, Txt.Bold), p.Gold, 14, Txt.Bold);
            Txt.Draw(dc, pIn.X + 12, pIn.Y + 32, Txt.Fit(string.IsNullOrEmpty(PuzzleFeedback) ? pz.Goal : PuzzleFeedback, pIn.Width - 24, 12),
                PuzzleFeedback == I18n.T("puz.solved") ? p.Good : p.Muted, 12);
            int bx = pIn.X + 12;
            bx = DrawSmallBtn(dc, 60, bx, pIn.Bottom - 36, I18n.T("puz.prev"), false);
            DrawSmallBtn(dc, 61, bx, pIn.Bottom - 36, I18n.T("puz.next"), true);
            y += 114;
        }
        else
        {
            var cCard = new Rect(r.X, y, r.Width, 88);
            dc.FillRoundRect(cCard, 12, p.Line);
            var cIn = cCard.Inflate(-1);
            dc.FillRoundRect(cIn, 11, p.Surface);

            Txt.Draw(dc, cIn.X + 12, cIn.Y + 10, I18n.T("lvl.title"), p.Muted, 11, Txt.Bold);
            int lx = cIn.X + 12;
            for (int lv = 1; lv <= 4; lv++)
                lx = DrawSmallBtn(dc, 40 + lv, lx, cIn.Y + 26, I18n.T("lvl." + lv), Mode == PlayMode.VsAi && AiLevel == lv);

            int cx = cIn.X + 12;
            int[] mins = { 0, 3, 5, 10 };
            for (int i = 0; i < mins.Length; i++)
                cx = DrawSmallBtn(dc, 50 + i, cx, cIn.Y + 56, mins[i] == 0 ? "∞" : mins[i] + "m", ClockMinutes == mins[i]);
            y += 96;
        }

        // Action Toolbar (New, Undo, Hint, Flip, PGN)
        int ax = r.X;
        ax = DrawSmallBtn(dc, 70, ax, y, I18n.T("btn.new"), false);
        ax = DrawSmallBtn(dc, 71, ax, y, I18n.T("btn.undo"), false);
        ax = DrawSmallBtn(dc, 72, ax, y, I18n.T("btn.hint"), false);
        ax = DrawSmallBtn(dc, 73, ax, y, I18n.T("btn.flip"), false);
        DrawSmallBtn(dc, 74, ax, y, I18n.T("btn.pgn"), false);
        y += 36;

        // SAN Move List Panel
        int mh = Math.Max(90, r.Bottom - y);
        var mOuter = new Rect(r.X, y, r.Width, mh);
        dc.FillRoundRect(mOuter, 12, p.Line);
        var mIn = mOuter.Inflate(-1);
        dc.FillRoundRect(mIn, 11, p.Surface);

        Txt.Draw(dc, mIn.X + 12, mIn.Y + 8, I18n.T("moves.title"), p.Muted, 11, Txt.Bold);
        if (brd.SanHistory.Count == 0)
        {
            Txt.Draw(dc, mIn.X + 12, mIn.Y + 32, Txt.Fit(I18n.T("moves.empty"), mIn.Width - 24, 11), p.Muted, 11);
        }
        else
        {
            int pairCount = (brd.SanHistory.Count + 1) / 2;
            int maxVis = Math.Max(1, (mIn.Height - 32) / 20);
            int startPair = Math.Max(0, pairCount - maxVis);
            int my = mIn.Y + 28;
            for (int pr = startPair; pr < pairCount; pr++)
            {
                string wSan = brd.SanHistory[pr * 2];
                string bSan = pr * 2 + 1 < brd.SanHistory.Count ? brd.SanHistory[pr * 2 + 1] : "";
                Txt.Draw(dc, mIn.X + 12, my, $"{pr + 1}.", p.Muted, 12);
                Txt.Draw(dc, mIn.X + 44, my, wSan, p.Ink, 12, Txt.Bold);
                Txt.Draw(dc, mIn.X + 124, my, bSan, p.Ink, 12, Txt.Bold);
                my += 20;
            }
        }
    }

    void DrawPlayerCard(DrawingContext dc, Rect r, bool white, int matWhite, ChessPalette p)
    {
        bool active = _app.Board.WhiteToMove == white && (CurrentStatus() == GameStatus.Playing || CurrentStatus() == GameStatus.Check);
        dc.FillRoundRect(r, 11, active ? p.Accent : p.Line);
        var inn = r.Inflate(-1);
        dc.FillRoundRect(inn, 10, p.Surface);

        // Color badge dot
        dc.FillRoundRect(new Rect(inn.X + 10, inn.Y + 11, 24, 24), 12, white ? 0xF5F1E6 : 0x22252A);
        dc.StrokeRoundRect(new Rect(inn.X + 10, inn.Y + 11, 24, 24), 12, p.Line, 1);

        string name = white
            ? $"{I18n.T("player.white")} ({(Mode == PlayMode.VsAi ? I18n.T("player.you") : "P1")})"
            : $"{I18n.T("player.black")} ({(Mode == PlayMode.VsAi ? I18n.T("player.ai") : "P2")})";
        int adv = white ? matWhite : -matWhite;
        string advStr = adv > 0 ? $"  +{adv}" : "";
        Txt.Draw(dc, inn.X + 42, inn.Y + 7, Txt.Fit(name + advStr, inn.Width - 122, 12, Txt.Bold), p.Ink, 12, Txt.Bold);

        var caps = white ? _app.Board.CapturedByWhite : _app.Board.CapturedByBlack;
        Txt.Draw(dc, inn.X + 42, inn.Y + 25, FormatCaps(caps), p.Muted, 11);

        string clk = ClockMinutes <= 0 || Mode == PlayMode.Puzzle ? "∞" : FormatClock(white ? WhiteSeconds : BlackSeconds);
        var clkR = new Rect(inn.Right - 72, inn.Y + 9, 62, 28);
        dc.FillRoundRect(clkR, 7, active ? p.AccentSoft : p.Bg);
        Txt.DrawCenter(dc, clkR, clk, active ? p.Accent : p.Muted, 12, Txt.Bold);
    }

    static string FormatClock(double sec)
    {
        int s = Math.Max(0, (int)Math.Ceiling(sec));
        return $"{s / 60:00}:{s % 60:00}";
    }

    static string FormatCaps(List<sbyte> caps)
    {
        if (caps.Count == 0) return "—";
        string res = "";
        foreach (var pt in caps)
            res += pt switch { 5 => "Q", 4 => "R", 3 => "B", 2 => "N", 1 => "p", _ => "" };
        return res.Length > 14 ? res.Substring(0, 14) + "…" : res;
    }

    void RenderPromotionOverlay(DrawingContext dc, ChessPalette p)
    {
        int w = 264, h = 112;
        var box = new Rect(_boardRect.X + (_boardRect.Width - w) / 2, _boardRect.Y + (_boardRect.Height - h) / 2, w, h);
        dc.FillRoundRect(box, 14, p.Gold);
        var inn = box.Inflate(-2);
        dc.FillRoundRect(inn, 12, p.Surface);
        Txt.DrawCenter(dc, new Rect(inn.X, inn.Y + 10, inn.Width, 20), I18n.T("promo.title"), p.Gold, 13, Txt.Bold);

        sbyte[] opts = { ChessBoard.Queen, ChessBoard.Rook, ChessBoard.Bishop, ChessBoard.Knight };
        bool white = _app.Board.WhiteToMove;
        for (int i = 0; i < 4; i++)
        {
            var pr = new Rect(inn.X + 16 + i * 58, inn.Y + 38, 52, 52);
            _hits.Add((90 + opts[i], pr, ""));
            dc.FillRoundRect(pr, 8, p.SqLight);
            var bmp = PieceArt.Get(white ? opts[i] : (sbyte)-opts[i], 50, p.SqLight);
            if (bmp != null) dc.DrawImage(bmp, pr.X + 1, pr.Y + 1);
            dc.StrokeRoundRect(pr, 8, p.Line, 1);
        }
    }

    public GameStatus CurrentStatus()
    {
        if (TimeOutWhite) return GameStatus.BlackWinsTime;
        if (TimeOutBlack) return GameStatus.WhiteWinsTime;
        return _app.Board.Status();
    }

    string StatusLabel(GameStatus st) => st switch
    {
        GameStatus.Check => $"{(_app.Board.WhiteToMove ? I18n.T("turn.white") : I18n.T("turn.black"))} — {I18n.T("status.check")}",
        GameStatus.WhiteWinsMate => I18n.T("status.mate_w"),
        GameStatus.BlackWinsMate => I18n.T("status.mate_b"),
        GameStatus.DrawStalemate => I18n.T("status.stale"),
        GameStatus.Draw50Move => I18n.T("status.draw50"),
        GameStatus.DrawMaterial => I18n.T("status.drawmat"),
        GameStatus.WhiteWinsTime => I18n.T("status.time_w"),
        GameStatus.BlackWinsTime => I18n.T("status.time_b"),
        _ => _app.Board.WhiteToMove ? I18n.T("turn.white") : I18n.T("turn.black"),
    };

    int DrawPill(DrawingContext dc, int id, int x, int y, int h, string label, bool active)
    {
        var p = _app.P;
        int w = Txt.Width(label, 12, Txt.Bold) + 22;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, ""));
        dc.FillRoundRect(r, 8, active ? p.Accent : (_hoverId == id ? p.Raised : p.Bg));
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 12, Txt.Bold);
        return x + w + 6;
    }

    int DrawRightPill(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 18;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, ""));
        dc.FillRoundRect(r, 8, accent ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 8, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 6;
    }

    int DrawSmallBtn(DrawingContext dc, int id, int x, int y, string label, bool active)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, 26);
        _hits.Add((id, r, ""));
        dc.FillRoundRect(r, 7, active ? p.Accent : (_hoverId == id ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 5;
    }

    void ExecuteMoveAndRespond(ChessMove m)
    {
        _app.Board.PlayMove(m);
        _selectedSq = -1;
        _legalFromSel.Clear();
        _hintMove = null;
        _pendingPromo = null;

        var st = CurrentStatus();
        if (Mode == PlayMode.Puzzle)
        {
            if (st == GameStatus.WhiteWinsMate || st == GameStatus.BlackWinsMate)
            {
                PuzzlesSolved++;
                PuzzleFeedback = I18n.T("puz.solved");
            }
            else
            {
                PuzzleFeedback = I18n.T("puz.try");
            }
            InvalidateVisual();
            return;
        }

        // AI plays Black automatically in VsAi mode
        if (Mode == PlayMode.VsAi && !_app.Board.WhiteToMove && (st == GameStatus.Playing || st == GameStatus.Check))
        {
            var aiMove = _app.Board.FindBestMove(AiLevel);
            if (aiMove.HasValue) _app.Board.PlayMove(aiMove.Value);
        }
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);

        // Check promotion picker first if active
        if (_pendingPromo.HasValue)
        {
            foreach (var h in _hits)
            {
                if (h.Id >= 92 && h.Id <= 95 && h.R.Contains(e.X, e.Y))
                {
                    sbyte promo = (sbyte)(h.Id - 90);
                    foreach (var lm in _legalFromSel)
                        if (lm.From == _pendingPromo.Value.From && lm.To == _pendingPromo.Value.To && lm.Promo == promo)
                        { ExecuteMoveAndRespond(lm); e.Handled = true; return; }
                }
            }
            _pendingPromo = null;
            InvalidateVisual();
            return;
        }

        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            HandleClick(h.Id);
            e.Handled = true;
            return;
        }

        if (_boardRect.Contains(e.X, e.Y))
        {
            var st = CurrentStatus();
            if (st != GameStatus.Playing && st != GameStatus.Check) return;
            int vc = (e.X - _boardRect.X) / _sqSize;
            int vr = (e.Y - _boardRect.Y) / _sqSize;
            if (vc < 0 || vc > 7 || vr < 0 || vr > 7) return;
            int r = Flipped ? 7 - vr : vr;
            int c = Flipped ? 7 - vc : vc;
            int sq = r * 8 + c;

            // Clicking a legal target square?
            var matching = new List<ChessMove>();
            foreach (var lm in _legalFromSel) if (lm.To == sq) matching.Add(lm);
            if (matching.Count == 1)
            {
                ExecuteMoveAndRespond(matching[0]);
                e.Handled = true;
                return;
            }
            if (matching.Count > 1)
            {
                _pendingPromo = (matching[0].From, matching[0].To);
                InvalidateVisual();
                e.Handled = true;
                return;
            }

            // Select friendly piece
            sbyte pc = _app.Board.Sq[sq];
            if (pc != 0 && (pc > 0) == _app.Board.WhiteToMove)
            {
                _selectedSq = sq;
                _legalFromSel.Clear();
                foreach (var m in _app.Board.GenerateLegalMoves())
                    if (m.From == sq) _legalFromSel.Add(m);
            }
            else
            {
                _selectedSq = -1;
                _legalFromSel.Clear();
            }
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    void HandleClick(int id)
    {
        if (id >= 41 && id <= 44) { AiLevel = id - 40; InvalidateVisual(); return; }
        if (id >= 50 && id <= 53)
        {
            int[] mins = { 0, 3, 5, 10 };
            ClockMinutes = mins[id - 50];
            WhiteSeconds = BlackSeconds = ClockMinutes * 60.0;
            InvalidateVisual();
            return;
        }
        switch (id)
        {
            case 10: StartNewGame(PlayMode.VsAi); break;
            case 11: StartNewGame(PlayMode.TwoPlayer); break;
            case 12: StartNewGame(PlayMode.Puzzle); break;
            case 20: _app.SetTheme(!_app.Dark); break;
            case 21: _app.ToggleLang(); break;
            case 22: _app.CycleBoardStyle(); break;
            case 60: LoadPuzzle(PuzzleIndex - 1); break;
            case 61: LoadPuzzle(PuzzleIndex + 1); break;
            case 70: StartNewGame(Mode); break;
            case 71:
                _app.Board.UndoMove();
                if (Mode == PlayMode.VsAi && !_app.Board.WhiteToMove) _app.Board.UndoMove();
                _selectedSq = -1; _legalFromSel.Clear(); _hintMove = null;
                InvalidateVisual();
                break;
            case 72: ShowHint(); break;
            case 73: Flipped = !Flipped; InvalidateVisual(); break;
            case 74: _app.ExportPgn(); break;
        }
    }
}
