using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Tuntas.Core;
using TaskStatus = Tuntas.Core.TaskStatus;

namespace Tuntas.UI;

public enum TuntasTab { Board, Focus }

public sealed class TuntasWorkspace : Control
{
    readonly TuntasApp _app;
    readonly TextBox _addBox;

    public TuntasTab Tab { get; set; } = TuntasTab.Board;
    public int FilterPriority { get; set; } = -1; // -1 = all, 0/1/2
    public TaskPriority NewPriority { get; set; } = TaskPriority.Medium;

    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int AddBarH = 48;
    const int BottomH = 30;

    public TuntasWorkspace(TuntasApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _addBox = new TextBox
        {
            Watermark = I18n.T("input.task"),
            Padding = new Thickness(10, 4),
            FontSize = 13
        };
        AddVisualChild(_addBox);
    }

    public void RefreshWatermark() => _addBox.Watermark = I18n.T("input.task");

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab != TuntasTab.Board)
        {
            _addBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int inputW = Math.Clamp(bounds.Width - 520, 180, 420);
        _addBox.Arrange(new Rect(bounds.X + 14, bounds.Y + TopBarH + 8, inputW, 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "Tuntas";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.board"), Tab == TuntasTab.Board, "board");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.focus"), Tab == TuntasTab.Focus, "focus");
        tx += 10;

        // Live mini Pomodoro badge in header
        string miniTimer = $"● {_app.Board.FormatClock()}";
        int mw = Txt.Width(miniTimer, 12, Txt.Bold) + 20;
        var mRect = new Rect(tx, ty, mw, bh);
        _hits.Add((12, mRect, "focus"));
        dc.FillRoundRect(mRect, 14, _app.Board.TimerRunning ? p.AccentSoft : p.Bg);
        dc.StrokeRoundRect(mRect, 14, _app.Board.TimerRunning ? p.Accent : p.Gold, 1);
        Txt.DrawCenter(dc, mRect, miniTimer, _app.Board.TimerRunning ? p.Accent : p.Gold, 12, Txt.Bold);

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.export"), false, "export");

        // ---- 2. BODY ----
        if (Tab == TuntasTab.Focus)
            RenderFocusView(dc, new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH), p);
        else
            RenderBoardView(dc, new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH), p);

        // ---- 3. BOTTOM PROGRESS STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);

        int pct = _app.Board.CompletionPercent;
        string stat = $"{_app.Board.DoneCount}/{_app.Board.Tasks.Count} {I18n.T("stat.done")} ({pct}%)   ·   Pomodoro: {_app.Board.CompletedPomodoros} ({_app.Board.TotalFocusMinutes}m)";
        Txt.Draw(dc, b.X + 14, by + 8, stat, p.Muted, 11);

        // Mini progress bar
        int barW = 140, barX = b.X + 360, barY = by + 11;
        if (b.Width > 760)
        {
            dc.FillRoundRect(new Rect(barX, barY, barW, 8), 4, p.Bg);
            dc.FillRoundRect(new Rect(barX, barY, Math.Max(6, barW * pct / 100), 8), 4, p.Accent);
        }

        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 8, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderBoardView(DrawingContext dc, Rect area, BoardPalette p)
    {
        // Quick-add + Filter strip
        dc.FillRect(new Rect(area.X, area.Y, area.Width, AddBarH), p.Raised);
        dc.Line(area.X, area.Y + AddBarH - 1, area.Right, area.Y + AddBarH - 1, p.Line);

        int inputW = Math.Clamp(area.Width - 520, 180, 420);
        int ax = area.X + 14 + inputW + 8;
        int ay = area.Y + 10, ah = 28;

        // Priority selector for new task
        string prLbl = PrioLabel(NewPriority);
        int pw = Txt.Width(prLbl, 11, Txt.Bold) + 18;
        var prR = new Rect(ax, ay, pw, ah);
        _hits.Add((50, prR, "cycle_prio"));
        int pCol = p.PrioColor(NewPriority);
        dc.FillRoundRect(prR, 7, p.Bg);
        dc.StrokeRoundRect(prR, 7, pCol, 1);
        Txt.DrawCenter(dc, prR, prLbl, pCol, 11, Txt.Bold);
        ax += pw + 6;

        // Add button
        int addW = Txt.Width(I18n.T("btn.add"), 11, Txt.Bold) + 18;
        var addR = new Rect(ax, ay, addW, ah);
        _hits.Add((51, addR, "add"));
        dc.FillRoundRect(addR, 7, p.Accent);
        Txt.DrawCenter(dc, addR, I18n.T("btn.add"), p.OnAccent, 11, Txt.Bold);

        // Right-aligned Priority Filters
        int fx = area.Right - 14;
        fx = DrawFilterChip(dc, 63, fx, ay, ah, I18n.T("prio.low"),  FilterPriority == 0, "0");
        fx = DrawFilterChip(dc, 62, fx, ay, ah, I18n.T("prio.med"),  FilterPriority == 1, "1");
        fx = DrawFilterChip(dc, 61, fx, ay, ah, I18n.T("prio.high"), FilterPriority == 2, "2");
        DrawFilterChip(dc, 60, fx, ay, ah, I18n.T("prio.all"), FilterPriority == -1, "-1");

        // 3 Kanban Columns
        int gap = 14;
        int cy = area.Y + AddBarH + 14;
        int ch = area.Height - AddBarH - 26;
        int cw = (area.Width - 28 - gap * 2) / 3;

        (TaskStatus St, string Title, int Accent)[] cols =
        {
            (TaskStatus.Todo,  I18n.T("col.todo"),  p.ColTodo),
            (TaskStatus.Doing, I18n.T("col.doing"), p.ColDoing),
            (TaskStatus.Done,  I18n.T("col.done"),  p.ColDone),
        };

        for (int ci = 0; ci < 3; ci++)
        {
            var col = cols[ci];
            var items = _app.Board.Column(col.St, FilterPriority);
            var colR = new Rect(area.X + 14 + ci * (cw + gap), cy, cw, ch);
            dc.FillRoundRect(colR, 14, p.Surface);
            dc.StrokeRoundRect(colR, 14, p.Line, 1);

            // Column top accent bar
            dc.FillRoundRect(new Rect(colR.X + 12, colR.Y + 10, 4, 20), 2, col.Accent);
            Txt.Draw(dc, colR.X + 24, colR.Y + 12, col.Title, p.Ink, 14, Txt.Bold);

            // Count badge
            string cnt = items.Count.ToString();
            var cntR = new Rect(colR.Right - 36, colR.Y + 10, 24, 20);
            dc.FillRoundRect(cntR, 10, p.Bg);
            dc.StrokeRoundRect(cntR, 10, col.Accent, 1);
            Txt.DrawCenter(dc, cntR, cnt, col.Accent, 11, Txt.Bold);

            dc.Line(colR.X + 10, colR.Y + 38, colR.Right - 10, colR.Y + 38, p.Line);

            // Task Cards
            int ty = colR.Y + 48;
            for (int i = 0; i < items.Count && ty + 92 < colR.Bottom - 6; i++)
            {
                var t = items[i];
                bool isFocus = t.Id == _app.Board.ActiveTaskId;
                var card = new Rect(colR.X + 10, ty, colR.Width - 20, 88);
                dc.FillRoundRect(card, 11, p.Bg);
                dc.StrokeRoundRect(card, 11, isFocus ? p.Gold : p.Line, isFocus ? 2 : 1);

                // Priority pill + Tag + Due date
                int pc = p.PrioColor(t.Priority);
                string pl = PrioLabel(t.Priority);
                int plw = Txt.Width(pl, 10, Txt.Bold) + 12;
                var plR = new Rect(card.X + 10, card.Y + 9, plw, 18);
                dc.FillRoundRect(plR, 9, p.Raised);
                dc.StrokeRoundRect(plR, 9, pc, 1);
                Txt.DrawCenter(dc, plR, pl, pc, 10, Txt.Bold);

                Txt.Draw(dc, plR.Right + 8, card.Y + 11, $"{t.Tag} · {t.Due}", p.Muted, 10);

                // Delete small ×
                var delR = new Rect(card.Right - 26, card.Y + 8, 18, 18);
                _hits.Add((3000 + ci * 100 + i, delR, "del:" + t.Id));
                Txt.DrawCenter(dc, delR, "×", p.Muted, 12, Txt.Bold);

                // Title (2-line safe fit)
                Txt.Draw(dc, card.X + 10, card.Y + 34, Txt.Fit(t.Title, card.Width - 20, 12, Txt.Bold), p.Ink, 12, Txt.Bold);

                // Bottom action row: Move Left, Focus Pin, Move Right
                int by2 = card.Bottom - 26;
                if (t.PomodorosDone > 0)
                    Txt.Draw(dc, card.X + 10, by2 + 3, $"● {t.PomodorosDone}×", p.Gold, 10, Txt.Bold);

                int bx = card.Right - 10;
                if (col.St != TaskStatus.Done)
                {
                    var rBtn = new Rect(bx - 26, by2, 26, 20);
                    _hits.Add((1000 + ci * 100 + i, rBtn, "right:" + t.Id));
                    dc.FillRoundRect(rBtn, 5, p.AccentSoft);
                    dc.StrokeRoundRect(rBtn, 5, p.Accent, 1);
                    Txt.DrawCenter(dc, rBtn, "→", p.Accent, 11, Txt.Bold);
                    bx -= 31;
                }
                if (col.St != TaskStatus.Todo)
                {
                    var lBtn = new Rect(bx - 26, by2, 26, 20);
                    _hits.Add((2000 + ci * 100 + i, lBtn, "left:" + t.Id));
                    dc.FillRoundRect(lBtn, 5, p.Raised);
                    dc.StrokeRoundRect(lBtn, 5, p.Line, 1);
                    Txt.DrawCenter(dc, lBtn, "←", p.Ink, 11, Txt.Bold);
                    bx -= 31;
                }
                var pinBtn = new Rect(bx - 52, by2, 52, 20);
                _hits.Add((4000 + ci * 100 + i, pinBtn, "pin:" + t.Id));
                dc.FillRoundRect(pinBtn, 5, isFocus ? p.Gold : p.Raised);
                Txt.DrawCenter(dc, pinBtn, "Fokus", isFocus ? p.OnAccent : p.Muted, 10, Txt.Bold);

                ty += 96;
            }
        }
    }

    void RenderFocusView(DrawingContext dc, Rect area, BoardPalette p)
    {
        int cardW = Math.Min(area.Width - 60, 820);
        int cardH = Math.Min(area.Height - 40, 460);
        int cx = area.X + (area.Width - cardW) / 2;
        int cy = area.Y + (area.Height - cardH) / 2;

        // Double-Bezel Hero Focus Card
        var outer = new Rect(cx, cy, cardW, cardH);
        dc.FillRoundRect(outer, 20, p.Line);
        var card = outer.Inflate(-1);
        dc.FillRoundRect(card, 19, p.Surface);

        // Left: Skia Pomodoro Ring
        int ringSz = Math.Min(260, cardH - 110);
        var bmp = FocusRingArt.Render(_app.Board, ringSz, p);
        int rx = card.X + 44, ry = card.Y + 46;
        if (bmp != null) dc.DrawImage(bmp, rx, ry);

        // Controls below Ring
        int ctrlY = ry + ringSz + 18;
        int bx = rx;
        bx = DrawFocusBtn(dc, 70, bx, ctrlY, 92, _app.Board.TimerRunning ? I18n.T("focus.pause") : I18n.T("focus.start"), true, "toggle");
        bx = DrawFocusBtn(dc, 71, bx, ctrlY, 74, I18n.T("focus.reset"), false, "reset");
        DrawFocusBtn(dc, 72, bx, ctrlY, 104, I18n.T("focus.skip"), false, "skip");

        // Right: Phase info, Active Task & 3 KPI Tiles
        int ix = rx + ringSz + 44;
        int iw = card.Right - ix - 34;
        int iy = card.Y + 42;

        string phaseLbl = _app.Board.Phase switch
        {
            PomodoroPhase.ShortBreak => I18n.T("focus.short"),
            PomodoroPhase.LongBreak  => I18n.T("focus.long"),
            _                        => I18n.T("focus.work"),
        };
        var pillR = new Rect(ix, iy, Txt.Width(phaseLbl, 11, Txt.Bold) + 22, 26);
        int phCol = _app.Board.Phase == PomodoroPhase.Focus ? p.Accent : p.Gold;
        dc.FillRoundRect(pillR, 13, p.Bg);
        dc.StrokeRoundRect(pillR, 13, phCol, 1);
        Txt.DrawCenter(dc, pillR, phaseLbl, phCol, 11, Txt.Bold);
        iy += 42;

        // Active Task Card
        var taskBox = new Rect(ix, iy, iw, 96);
        dc.FillRoundRect(taskBox, 14, p.Bg);
        dc.StrokeRoundRect(taskBox, 14, p.Gold, 1);
        Txt.Draw(dc, taskBox.X + 16, taskBox.Y + 12, I18n.T("focus.active"), p.Gold, 11, Txt.Bold);
        var act = _app.Board.ActiveTask;
        Txt.Draw(dc, taskBox.X + 16, taskBox.Y + 34, Txt.Fit(act?.Title ?? "—", taskBox.Width - 32, 16, Txt.Bold), p.Ink, 16, Txt.Bold);
        if (act != null)
            Txt.Draw(dc, taskBox.X + 16, taskBox.Y + 62, $"{act.Tag}  ·  {PrioLabel(act.Priority)}  ·  {act.Due}  ·  ● {act.PomodorosDone}× Pomodoro", p.Muted, 12);
        iy += 116;

        // 3 KPI Cards
        int kw = (iw - 20) / 3;
        DrawKpi(dc, new Rect(ix, iy, kw, 94), _app.Board.CompletedPomodoros.ToString(), I18n.T("focus.sessions"), p.Accent, p);
        DrawKpi(dc, new Rect(ix + kw + 10, iy, kw, 94), $"{_app.Board.TotalFocusMinutes}m", I18n.T("focus.minutes"), p.Gold, p);
        DrawKpi(dc, new Rect(ix + (kw + 10) * 2, iy, kw, 94), $"{_app.Board.CompletionPercent}%", I18n.T("focus.done_rate"), p.ColTodo, p);
    }

    static void DrawKpi(DrawingContext dc, Rect r, string val, string lbl, int col, BoardPalette p)
    {
        dc.FillRoundRect(r, 12, p.Bg);
        dc.StrokeRoundRect(r, 12, p.Line, 1);
        Txt.Draw(dc, r.X + 14, r.Y + 16, val, col, 24, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 56, Txt.Fit(lbl, r.Width - 24, 11), p.Muted, 11);
    }

    int DrawFocusBtn(DrawingContext dc, int id, int x, int y, int w, string label, bool primary, string arg)
    {
        var p = _app.P;
        var r = new Rect(x, y, w, 34);
        _hits.Add((id, r, arg));
        dc.FillRoundRect(r, 9, primary ? p.Accent : p.Bg);
        dc.StrokeRoundRect(r, 9, primary ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink, 12, Txt.Bold);
        return x + w + 8;
    }

    int DrawFilterChip(DrawingContext dc, int id, int rightX, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 14;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        dc.FillRoundRect(r, 14, active ? p.AccentSoft : p.Bg);
        dc.StrokeRoundRect(r, 14, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Muted, 11, Txt.Bold);
        return rightX - w - 5;
    }

    static string PrioLabel(TaskPriority pr) => pr switch
    {
        TaskPriority.High => I18n.T("prio.high"),
        TaskPriority.Low  => I18n.T("prio.low"),
        _                 => I18n.T("prio.med"),
    };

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

    public void HandleCmd(int id, string arg)
    {
        if (arg.StartsWith("right:")) { if (_app.Board.MoveTask(arg.Substring(6), +1)) { _app.SaveAll(); _app.ShowToast(I18n.T("toast.moved")); } return; }
        if (arg.StartsWith("left:"))  { if (_app.Board.MoveTask(arg.Substring(5), -1)) { _app.SaveAll(); _app.ShowToast(I18n.T("toast.moved")); } return; }
        if (arg.StartsWith("del:"))   { if (_app.Board.DeleteTask(arg.Substring(4)))   { _app.SaveAll(); _app.ShowToast(I18n.T("toast.deleted")); } return; }
        if (arg.StartsWith("pin:"))   { _app.Board.ActiveTaskId = arg.Substring(4); Tab = TuntasTab.Focus; _app.W.UpdateLayout(); InvalidateVisual(); return; }

        if (id >= 60 && id <= 63 && int.TryParse(arg, out int fp))
        {
            FilterPriority = fp;
            InvalidateVisual();
            return;
        }
        switch (id)
        {
            case 10: Tab = TuntasTab.Board; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 11: case 12: Tab = TuntasTab.Focus; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.ExportMd(); break;
            case 50: NewPriority = (TaskPriority)(((int)NewPriority + 1) % 3); InvalidateVisual(); break;
            case 51:
                string ttl = (_addBox.Text ?? "").Trim();
                if (ttl.Length == 0) ttl = I18n.IsEn ? "New Kanban Task" : "Tugas Baru";
                _app.Board.AddTask(ttl, NewPriority);
                _addBox.Text = "";
                _app.SaveAll();
                _app.ShowToast(I18n.T("toast.added"));
                break;
            case 70: _app.Board.TimerRunning = !_app.Board.TimerRunning; InvalidateVisual(); break;
            case 71: _app.Board.ResetTimer(); InvalidateVisual(); break;
            case 72: _app.Board.NextPhase(completed: false); _app.ShowToast(I18n.T("toast.phase")); break;
        }
    }
}
