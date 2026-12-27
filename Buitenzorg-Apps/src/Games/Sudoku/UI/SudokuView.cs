using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Sudoku.Core;

namespace Sudoku.UI;

public sealed class SudokuWorkspace : Control
{
    readonly SudokuApp _app;

    public int SelIdx { get; set; } = 40; // Center cell (4,4)
    public bool NotesMode { get; set; }

    int _hoverId = -1;
    Rect _boardRect;
    int _cellSz;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;

    public SudokuWorkspace(SudokuApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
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

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "Sudoku 9×9";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("diff.easy"),   brd.CurrentDifficulty == Difficulty.Easy,   "easy");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("diff.medium"), brd.CurrentDifficulty == Difficulty.Medium, "medium");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("diff.hard"),   brd.CurrentDifficulty == Difficulty.Hard,   "hard");
        tx = DrawBtn(dc, 13, tx, ty, bh, I18n.T("diff.expert"), brd.CurrentDifficulty == Difficulty.Expert, "expert");
        tx = DrawBtn(dc, 14, tx, ty, bh, I18n.T("diff.daily"),  brd.CurrentDifficulty == Difficulty.Daily,  "daily");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.new"), false, "new");

        // ---- 2. LAYOUT: 9x9 BOARD LEFT + CONTROL PANEL RIGHT ----
        int bodyY = b.Y + TopBarH + 16;
        int bodyH = b.Height - TopBarH - 32;
        int sideW = Math.Clamp(b.Width - bodyH - 56, 290, 360);
        int maxBoard = Math.Min(bodyH, b.Width - sideW - 48);
        _cellSz = Math.Max(36, maxBoard / 9);
        int boardPx = _cellSz * 9;
        int bx = b.X + 24;
        int by = bodyY + (bodyH - boardPx) / 2;
        _boardRect = new Rect(bx, by, boardPx, boardPx);

        RenderBoard(dc, _boardRect, _cellSz, brd, p);
        RenderSidePanel(dc, new Rect(_boardRect.Right + 24, bodyY, b.Right - _boardRect.Right - 44, bodyH), brd, p);
    }

    void RenderBoard(DrawingContext dc, Rect r, int cs, SudokuBoard brd, SudokuPalette p)
    {
        // Outer double bezel frame
        var frame = new Rect(r.X - 6, r.Y - 6, r.Width + 12, r.Height + 12);
        dc.FillRoundRect(frame, 14, p.Surface);
        dc.StrokeRoundRect(frame, 14, p.BoxLine, 2);

        int sr = SelIdx / 9, sc = SelIdx % 9;
        int sbr = sr / 3, sbc = sc / 3;
        byte selVal = brd.Grid[SelIdx];

        for (int i = 0; i < 81; i++)
        {
            int row = i / 9, col = i % 9;
            var cr = new Rect(r.X + col * cs, r.Y + row * cs, cs, cs);
            _hits.Add((100 + i, cr, i.ToString()));

            bool isSel = i == SelIdx;
            bool isPeer = row == sr || col == sc || (row / 3 == sbr && col / 3 == sbc);
            bool isSame = selVal != 0 && brd.Grid[i] == selVal && !isSel;
            bool conflict = brd.HasConflict(i);

            int bg = conflict ? p.DangerBg
                   : isSel    ? p.SelBg
                   : isSame   ? p.SameBg
                   : isPeer   ? p.PeerBg
                   : ((row / 3 + col / 3) % 2 == 0 ? p.Surface : p.Bg);
            dc.FillRect(cr, bg);

            byte v = brd.Grid[i];
            if (v != 0)
            {
                int ink = conflict ? p.Danger : (brd.Fixed[i] ? p.FixedInk : p.PlayerInk);
                int fs = Math.Max(18, cs * 48 / 100);
                Txt.DrawCenter(dc, cr, v.ToString(), ink, fs, brd.Fixed[i] ? Txt.Bold : Txt.Regular);
            }
            else if (brd.Notes[i] != 0)
            {
                // 3x3 crisp pencil-mark mini-grid
                int sub = cs / 3;
                ushort mask = brd.Notes[i];
                for (int d = 1; d <= 9; d++)
                {
                    if ((mask & (1 << d)) == 0) continue;
                    int nr = (d - 1) / 3, nc = (d - 1) % 3;
                    var nrR = new Rect(cr.X + nc * sub + 1, cr.Y + nr * sub + 1, sub - 1, sub - 1);
                    Txt.DrawCenter(dc, nrR, d.ToString(), p.NoteInk, Math.Max(9, cs / 5), Txt.Bold);
                }
            }

            if (isSel)
                dc.StrokeRoundRect(new Rect(cr.X + 1, cr.Y + 1, cr.Width - 2, cr.Height - 2), 3, p.Gold, 2);
        }

        // Thin cell lines + thick 3x3 subgrid lines
        for (int i = 1; i < 9; i++)
        {
            bool bold = i % 3 == 0;
            int col = bold ? p.BoxLine : p.Line;
            int x = r.X + i * cs;
            int y = r.Y + i * cs;
            dc.Line(x, r.Y, x, r.Bottom, col);
            dc.Line(r.X, y, r.Right, y, col);
            if (bold)
            {
                dc.Line(x + 1, r.Y, x + 1, r.Bottom, col);
                dc.Line(r.X, y + 1, r.Right, y + 1, col);
            }
        }
    }

    void RenderSidePanel(DrawingContext dc, Rect r, SudokuBoard brd, SudokuPalette p)
    {
        int y = r.Y;

        // 1. Live HUD Card (Time / Mistakes / Filled)
        var hud = new Rect(r.X, y, r.Width, 74);
        dc.FillRoundRect(hud, 14, p.Surface);
        dc.StrokeRoundRect(hud, 14, brd.IsSolved ? p.Accent : p.Line, brd.IsSolved ? 2 : 1);

        if (brd.IsSolved)
        {
            Txt.DrawCenter(dc, hud, I18n.T("win.banner"), p.Gold, 15, Txt.Bold);
        }
        else
        {
            int kw = hud.Width / 3;
            DrawHudMetric(dc, new Rect(hud.X, hud.Y, kw, hud.Height), I18n.T("lbl.time"), brd.FormatTime(brd.ElapsedSeconds), p.Gold, p);
            DrawHudMetric(dc, new Rect(hud.X + kw, hud.Y, kw, hud.Height), I18n.T("lbl.mistakes"), $"{brd.Mistakes}", brd.Mistakes > 0 ? p.Danger : p.Ink, p);
            DrawHudMetric(dc, new Rect(hud.X + kw * 2, hud.Y, kw, hud.Height), I18n.T("lbl.progress"), $"{brd.FilledCount}/81", p.Accent, p);
        }
        y += 88;

        // 2. Action Toolbar (Notes / Undo / Erase / Hint)
        int bw = (r.Width - 10) / 2;
        DrawActionBtn(dc, 200, r.X, y, bw, 36, I18n.T("btn.notes"), NotesMode, "notes");
        DrawActionBtn(dc, 201, r.X + bw + 10, y, bw, 36, I18n.T("btn.hint"), false, "hint");
        y += 44;
        DrawActionBtn(dc, 202, r.X, y, bw, 36, I18n.T("btn.undo"), false, "undo");
        DrawActionBtn(dc, 203, r.X + bw + 10, y, bw, 36, I18n.T("btn.erase"), false, "erase");
        y += 46;

        // Mode indicator badge
        string modeTxt = NotesMode ? I18n.T("notes.on") : I18n.T("notes.off");
        Txt.Draw(dc, r.X + 2, y, modeTxt, NotesMode ? p.Gold : p.Muted, 11, Txt.Bold);
        y += 22;

        // 3. 3x3 Number Pad (1..9) with remaining counts
        Txt.Draw(dc, r.X + 2, y, I18n.T("lbl.numpad"), p.Muted, 11, Txt.Bold);
        y += 18;
        int padW = (r.Width - 16) / 3;
        int padH = 54;
        for (int d = 1; d <= 9; d++)
        {
            int pr = (d - 1) / 3, pc = (d - 1) % 3;
            var nr = new Rect(r.X + pc * (padW + 8), y + pr * (padH + 8), padW, padH);
            _hits.Add((300 + d, nr, d.ToString()));
            int rem = brd.RemainingOf(d);
            bool done = rem == 0;
            bool hov = _hoverId == 300 + d;

            dc.FillRoundRect(nr, 10, done ? p.Bg : (hov ? p.AccentSoft : p.Surface));
            dc.StrokeRoundRect(nr, 10, done ? p.Line : (hov ? p.Accent : p.Line), 1);
            Txt.DrawCenter(dc, new Rect(nr.X, nr.Y + 2, nr.Width, 32), d.ToString(), done ? p.Muted : p.Ink, 20, Txt.Bold);
            Txt.DrawCenter(dc, new Rect(nr.X, nr.Y + 32, nr.Width, 18), done ? "✓" : rem.ToString(), done ? p.Accent : p.Muted, 10, Txt.Bold);
        }
        y += (padH + 8) * 3 + 6;

        // 4. Stats & Toast Footer Card
        var statCard = new Rect(r.X, y, r.Width, Math.Max(68, r.Bottom - y));
        dc.FillRoundRect(statCard, 12, p.Surface);
        dc.StrokeRoundRect(statCard, 12, p.Line, 1);
        Txt.Draw(dc, statCard.X + 14, statCard.Y + 10, I18n.T("lbl.stats"), p.Gold, 11, Txt.Bold);
        string stLine = $"{I18n.T("stat.won")}: {brd.GamesWon}   ·   {I18n.T("stat.best")}: {brd.FormatTime(brd.BestSeconds)}   ·   {I18n.T("stat.hints")}: {brd.HintsUsed}";
        Txt.Draw(dc, statCard.X + 14, statCard.Y + 30, Txt.Fit(stLine, statCard.Width - 28, 12), p.Ink, 12);
        if (!string.IsNullOrEmpty(_app.ToastText))
            Txt.Draw(dc, statCard.X + 14, statCard.Y + 50, Txt.Fit(_app.ToastText, statCard.Width - 28, 11), p.Accent, 11, Txt.Bold);
    }

    static void DrawHudMetric(DrawingContext dc, Rect r, string label, string val, int col, SudokuPalette p)
    {
        Txt.DrawCenter(dc, new Rect(r.X, r.Y + 12, r.Width, 18), label, p.Muted, 10, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(r.X, r.Y + 32, r.Width, 30), val, col, 20, Txt.Bold);
    }

    void DrawActionBtn(DrawingContext dc, int id, int x, int y, int w, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 9, active ? p.Gold : (hov ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 9, active ? p.Gold : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 12, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 5;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        foreach (var h in _hits)
        {
            if (h.R.Contains(e.X, e.Y))
            {
                HandleCmd(h.Id, h.Arg);
                e.Handled = true;
                return;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int r = SelIdx / 9, c = SelIdx % 9;
        if (e.Key == Keys.Up)    { SelIdx = ((r + 8) % 9) * 9 + c; InvalidateVisual(); e.Handled = true; return; }
        if (e.Key == Keys.Down)  { SelIdx = ((r + 1) % 9) * 9 + c; InvalidateVisual(); e.Handled = true; return; }
        if (e.Key == Keys.Left)  { SelIdx = r * 9 + (c + 8) % 9;   InvalidateVisual(); e.Handled = true; return; }
        if (e.Key == Keys.Right) { SelIdx = r * 9 + (c + 1) % 9;   InvalidateVisual(); e.Handled = true; return; }

        if (e.Key >= '1' && e.Key <= '9') { Place((byte)(e.Key - '0')); e.Handled = true; return; }
        if (e.Key == '0' || e.Key == Keys.Delete || e.Key == Keys.Backspace) { Place(0); e.Handled = true; return; }
        if (e.Key == 'n' || e.Key == 'N') { NotesMode = !NotesMode; InvalidateVisual(); e.Handled = true; return; }
        if (e.Key == 'h' || e.Key == 'H') { HandleCmd(201, "hint"); e.Handled = true; return; }
        if (e.Key == 'z' || e.Key == 'Z' || e.Key == Keys.CtrlZ) { HandleCmd(202, "undo"); e.Handled = true; return; }
    }

    void Place(byte d)
    {
        if (_app.Board.PlaceDigit(SelIdx, d, NotesMode))
        {
            if (d != 0 && !NotesMode && _app.Board.HasConflict(SelIdx))
                _app.ShowToast(I18n.T("toast.conflict"));
            if (_app.Board.IsSolved) _app.Board.SaveStats(_app.DataDir);
            InvalidateVisual();
        }
    }

    public void HandleCmd(int id, string arg)
    {
        if (id >= 100 && id < 181) { SelIdx = id - 100; InvalidateVisual(); return; }
        if (id >= 301 && id <= 309) { Place((byte)(id - 300)); return; }
        switch (id)
        {
            case 10: _app.NewBoard(Difficulty.Easy); break;
            case 11: _app.NewBoard(Difficulty.Medium); break;
            case 12: _app.NewBoard(Difficulty.Hard); break;
            case 13: _app.NewBoard(Difficulty.Expert); break;
            case 14: _app.NewBoard(Difficulty.Daily); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.NewBoard(_app.Board.CurrentDifficulty); break;
            case 200: NotesMode = !NotesMode; InvalidateVisual(); break;
            case 201:
                int hi = _app.Board.ApplySmartHint();
                if (hi >= 0)
                {
                    SelIdx = hi;
                    _app.ShowToast($"{I18n.T("toast.hint")} R{hi / 9 + 1}C{hi % 9 + 1}");
                    if (_app.Board.IsSolved) _app.Board.SaveStats(_app.DataDir);
                }
                break;
            case 202: _app.Board.Undo(); InvalidateVisual(); break;
            case 203: Place(0); break;
        }
    }
}
