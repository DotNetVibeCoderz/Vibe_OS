using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Kalender.Core;

namespace Kalender.UI;

public enum CalTab { Month, Agenda }

public sealed class KalenderWorkspace : Control
{
    readonly KalenderApp _app;
    readonly TextBox _titleBox;

    public CalTab Tab { get; set; } = CalTab.Month;
    public int ViewYear { get; set; } = 2026;
    public int ViewMonth { get; set; } = 12;
    public DateTime SelectedDate { get; set; } = new DateTime(2026, 12, 27);
    public DateTime TodayDate { get; set; } = new DateTime(2026, 12, 27);
    public EventCategory NewCategory { get; set; } = EventCategory.Work;

    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 30;

    public KalenderWorkspace(KalenderApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _titleBox = new TextBox
        {
            Watermark = I18n.T("input.title"),
            Padding = new Thickness(9, 4),
            FontSize = 13
        };
        AddVisualChild(_titleBox);
    }

    public void RefreshWatermark() => _titleBox.Watermark = I18n.T("input.title");

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab == CalTab.Agenda)
        {
            _titleBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int sideW = Math.Clamp(bounds.Width / 3, 275, 330);
        int sideX = bounds.Right - sideW;
        int inputY = bounds.Bottom - BottomH - 108;
        _titleBox.Arrange(new Rect(sideX + 16, inputY, sideW - 32, 32));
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
        string brand = "Kalender";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.month"),  Tab == CalTab.Month,  "month");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.agenda"), Tab == CalTab.Agenda, "agenda");
        tx += 10;

        tx = DrawBtn(dc, 20, tx, ty, bh, "◀", false, "prev");
        string monthLbl = $"{I18n.MonthName(ViewMonth)} {ViewYear}";
        int mw = Math.Max(148, Txt.Width(monthLbl, 14, Txt.Bold) + 18);
        Txt.DrawCenter(dc, new Rect(tx, ty, mw, bh), monthLbl, p.Ink, 14, Txt.Bold);
        tx += mw;
        tx = DrawBtn(dc, 21, tx, ty, bh, "▶", false, "next");
        tx = DrawBtn(dc, 22, tx, ty, bh, I18n.T("btn.today"), false, "today");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.ics"), false, "ics");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, Math.Max(120, b.Height - TopBarH - BottomH));
        if (Tab == CalTab.Agenda) RenderAgendaView(dc, body, p);
        else RenderMonthView(dc, body, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);

        var monthEvs = _app.Store.EventsInMonth(ViewYear, ViewMonth);
        int holCount = 0;
        foreach (var e in monthEvs) if (e.IsSystemHoliday) holCount++;
        string hijriStr = CalendarStore.FormatHijri(SelectedDate.Year, SelectedDate.Month, SelectedDate.Day);
        string leftStat = $"{I18n.T("stat.month")}: {monthEvs.Count}   ·   {I18n.T("stat.holidays")}: {holCount}   ·   {hijriStr}";
        Txt.Draw(dc, b.X + 14, by + 8, leftStat, p.Muted, 11);

        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 8, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderMonthView(DrawingContext dc, Rect body, CalPalette p)
    {
        int sideW = Math.Clamp(body.Width / 3, 275, 330);
        var gridArea = new Rect(body.X + 14, body.Y + 12, body.Width - sideW - 24, body.Height - 24);
        var sideArea = new Rect(body.Right - sideW, body.Y, sideW, body.Height);

        // Weekday headers (Mon..Sun)
        int hdrH = 28;
        int cellW = gridArea.Width / 7;
        int cellH = (gridArea.Height - hdrH) / 6;
        var daysShort = I18n.DaysShort;
        for (int col = 0; col < 7; col++)
        {
            var hr = new Rect(gridArea.X + col * cellW, gridArea.Y, cellW - 4, hdrH);
            Txt.DrawCenter(dc, hr, daysShort[col], col == 6 ? p.CatHoliday : p.Muted, 12, Txt.Bold);
        }

        // First day offset (Monday=0 .. Sunday=6)
        var first = new DateTime(ViewYear, ViewMonth, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7;
        var gridStart = first.AddDays(-offset);

        for (int cell = 0; cell < 42; cell++)
        {
            int r = cell / 7, c = cell % 7;
            var dt = gridStart.AddDays(cell);
            bool inMonth = dt.Month == ViewMonth;
            bool isSel = dt.Date == SelectedDate.Date;
            bool isToday = dt.Date == TodayDate.Date;
            var evs = _app.Store.EventsOn(dt.Year, dt.Month, dt.Day);
            bool hasHol = false;
            foreach (var e in evs) if (e.IsSystemHoliday) hasHol = true;

            var cr = new Rect(gridArea.X + c * cellW, gridArea.Y + hdrH + r * cellH, cellW - 5, cellH - 5);
            _hits.Add((1000 + cell, cr, dt.ToString("yyyy-MM-dd")));

            int bg = isSel ? p.AccentSoft : (hasHol && inMonth ? p.HolidayBg : (inMonth ? p.Surface : p.Bg));
            int border = isSel ? p.Accent : (isToday ? p.Gold : p.Line);
            dc.FillRoundRect(cr, 9, bg);
            dc.StrokeRoundRect(cr, 9, border, isSel || isToday ? 2 : 1);

            int dayColor = !inMonth ? p.Faint : (hasHol || c == 6 ? p.CatHoliday : (isToday ? p.Gold : p.Ink));
            Txt.Draw(dc, cr.X + 8, cr.Y + 6, dt.Day.ToString(), dayColor, 13, isSel || isToday ? Txt.Bold : Txt.Regular);

            if (isToday)
            {
                var dot = new Rect(cr.Right - 13, cr.Y + 8, 6, 6);
                dc.FillRoundRect(dot, 3, p.Gold);
            }

            // Up to 2 event mini-chips inside day tile
            int ey = cr.Y + 26;
            for (int k = 0; k < Math.Min(evs.Count, 2) && ey + 15 < cr.Bottom; k++)
            {
                var ev = evs[k];
                int colr = p.ColorOf(ev.Category);
                var pill = new Rect(cr.X + 5, ey, cr.Width - 10, 15);
                dc.FillRoundRect(pill, 4, p.Dark ? p.Raised : p.Bg);
                dc.FillRoundRect(new Rect(pill.X, pill.Y, 3, pill.Height), 1, colr);
                Txt.Draw(dc, pill.X + 6, pill.Y + 1, Txt.Fit(ev.Title, pill.Width - 8, 10), p.Ink, 10);
                ey += 17;
            }
            if (evs.Count > 2 && ey + 11 < cr.Bottom)
                Txt.Draw(dc, cr.X + 7, ey, $"+{evs.Count - 2}", p.Muted, 10, Txt.Bold);
        }

        // ---- RIGHT SIDE INSPECTOR PANEL ----
        dc.FillRect(sideArea, p.Surface);
        dc.Line(sideArea.X, sideArea.Y, sideArea.X, sideArea.Bottom, p.Line);

        int sx = sideArea.X + 16, sw = sideArea.Width - 32, sy = sideArea.Y + 14;
        Txt.Draw(dc, sx, sy, I18n.T("panel.day"), p.Gold, 11, Txt.Bold);
        sy += 18;
        string fullDate = $"{SelectedDate.Day} {I18n.MonthName(SelectedDate.Month)} {SelectedDate.Year}";
        Txt.Draw(dc, sx, sy, fullDate, p.Ink, 18, Txt.Bold);
        sy += 24;
        string hijri = CalendarStore.FormatHijri(SelectedDate.Year, SelectedDate.Month, SelectedDate.Day);
        Txt.Draw(dc, sx, sy, hijri, p.Accent, 12, Txt.Bold);
        sy += 24;
        dc.Line(sx, sy, sideArea.Right - 16, sy, p.Line);
        sy += 10;

        Txt.Draw(dc, sx, sy, I18n.T("panel.events"), p.Muted, 11, Txt.Bold);
        sy += 20;

        var dayEvents = _app.Store.EventsOn(SelectedDate.Year, SelectedDate.Month, SelectedDate.Day);
        int composerTop = sideArea.Bottom - 142;
        if (dayEvents.Count == 0)
        {
            Txt.Draw(dc, sx, sy + 6, Txt.Fit(I18n.T("empty.day"), sw, 12), p.Muted, 12);
        }
        else
        {
            for (int i = 0; i < dayEvents.Count && sy + 56 < composerTop; i++)
            {
                var ev = dayEvents[i];
                int colr = p.ColorOf(ev.Category);
                var card = new Rect(sx, sy, sw, 54);
                dc.FillRoundRect(card, 10, p.Bg);
                dc.StrokeRoundRect(card, 10, p.Line, 1);
                dc.FillRoundRect(new Rect(card.X, card.Y + 6, 4, card.Height - 12), 2, colr);

                string badge = ev.IsSystemHoliday ? I18n.T("holiday.badge") : $"{ev.Time} · {CatName(ev.Category)}";
                Txt.Draw(dc, card.X + 12, card.Y + 7, badge, colr, 10, Txt.Bold);
                Txt.Draw(dc, card.X + 12, card.Y + 23, Txt.Fit(ev.Title, sw - (ev.IsSystemHoliday ? 20 : 62), 12, Txt.Bold), p.Ink, 12, Txt.Bold);
                if (!string.IsNullOrEmpty(ev.Note))
                    Txt.Draw(dc, card.X + 12, card.Y + 38, Txt.Fit(ev.Note, sw - 24, 10), p.Muted, 10);

                if (!ev.IsSystemHoliday)
                {
                    var delR = new Rect(card.Right - 46, card.Y + 14, 38, 22);
                    _hits.Add((2000 + i, delR, ev.Id));
                    dc.FillRoundRect(delR, 6, p.Raised);
                    dc.StrokeRoundRect(delR, 6, p.Line, 1);
                    Txt.DrawCenter(dc, delR, "×", p.CatHoliday, 13, Txt.Bold);
                }
                sy += 60;
            }
        }

        // Quick Add Event Composer at bottom of sidebar
        dc.Line(sx, composerTop, sideArea.Right - 16, composerTop, p.Line);
        Txt.Draw(dc, sx, composerTop + 10, I18n.T("panel.add_title"), p.Ink, 12, Txt.Bold);

        // Category pills below TextBox (TextBox is at sideArea.Bottom - 108, height 32 -> ends at Bottom - 76)
        int cy = sideArea.Bottom - 68;
        int cx = sx;
        for (int ci = 0; ci < 3; ci++)
        {
            var cat = (EventCategory)ci;
            string lbl = CatName(cat);
            int pw = Txt.Width(lbl, 11, Txt.Bold) + 16;
            var pr = new Rect(cx, cy, pw, 24);
            _hits.Add((300 + ci, pr, ci.ToString()));
            bool act = NewCategory == cat;
            int colr = p.ColorOf(cat);
            dc.FillRoundRect(pr, 12, act ? colr : p.Bg);
            dc.StrokeRoundRect(pr, 12, act ? colr : p.Line, 1);
            Txt.DrawCenter(dc, pr, lbl, act ? p.OnAccent : p.Muted, 11, Txt.Bold);
            cx += pw + 6;
        }

        var addR = new Rect(sx, sideArea.Bottom - 38, sw, 30);
        _hits.Add((310, addR, "add"));
        dc.FillRoundRect(addR, 8, p.Accent);
        Txt.DrawCenter(dc, addR, I18n.T("btn.add"), p.OnAccent, 12, Txt.Bold);
    }

    void RenderAgendaView(DrawingContext dc, Rect body, CalPalette p)
    {
        int px = body.X + 24, py = body.Y + 18, pw = body.Width - 48;
        Txt.Draw(dc, px, py, I18n.T("panel.upcoming"), p.Ink, 18, Txt.Bold);
        Txt.Draw(dc, px, py + 24, CalendarStore.FormatHijri(TodayDate.Year, TodayDate.Month, TodayDate.Day), p.Accent, 12, Txt.Bold);
        py += 50;

        var upcoming = _app.Store.UpcomingFrom(new DateTime(ViewYear, ViewMonth, 1), 12);
        int colW = (pw - 16) / 2;
        for (int i = 0; i < upcoming.Count; i++)
        {
            int col = i % 2, row = i / 2;
            int cx = px + col * (colW + 16);
            int cy = py + row * 72;
            if (cy + 64 > body.Bottom - 10) break;

            var ev = upcoming[i];
            int colr = p.ColorOf(ev.Category);
            var card = new Rect(cx, cy, colW, 64);
            dc.FillRoundRect(card, 12, p.Surface);
            dc.StrokeRoundRect(card, 12, p.Line, 1);
            dc.FillRoundRect(new Rect(card.X, card.Y + 8, 5, card.Height - 16), 2, colr);

            var dateBadge = new Rect(card.X + 14, card.Y + 10, 56, 44);
            dc.FillRoundRect(dateBadge, 8, p.Bg);
            dc.StrokeRoundRect(dateBadge, 8, p.Line, 1);
            Txt.DrawCenter(dc, new Rect(dateBadge.X, dateBadge.Y + 2, dateBadge.Width, 22), ev.Day.ToString(), colr, 15, Txt.Bold);
            Txt.DrawCenter(dc, new Rect(dateBadge.X, dateBadge.Y + 23, dateBadge.Width, 18), I18n.MonthName(ev.Month).Substring(0, 3).ToUpperInvariant(), p.Muted, 10, Txt.Bold);

            int tx = dateBadge.Right + 12;
            string meta = ev.IsSystemHoliday ? $"{ev.Year} · {I18n.T("holiday.badge")}" : $"{ev.Time} · {CatName(ev.Category)} · {ev.Year}";
            Txt.Draw(dc, tx, card.Y + 10, meta, colr, 10, Txt.Bold);
            Txt.Draw(dc, tx, card.Y + 26, Txt.Fit(ev.Title, card.Right - tx - 12, 13, Txt.Bold), p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, tx, card.Y + 44, Txt.Fit(ev.Note, card.Right - tx - 12, 10), p.Muted, 10);
        }
    }

    static string CatName(EventCategory c) => c switch
    {
        EventCategory.Personal => I18n.T("cat.personal"),
        EventCategory.Study    => I18n.T("cat.study"),
        EventCategory.Holiday  => I18n.T("cat.holiday"),
        _                      => I18n.T("cat.work"),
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
        if (id >= 1000 && id < 1042 && DateTime.TryParse(arg, out var dt))
        {
            SelectedDate = dt;
            ViewYear = dt.Year; ViewMonth = dt.Month;
            InvalidateVisual();
            return;
        }
        if (id >= 2000 && id < 2100)
        {
            if (_app.Store.RemoveById(arg)) { _app.SaveAll(); _app.ShowToast(I18n.T("toast.deleted")); }
            return;
        }
        if (id >= 300 && id <= 302)
        {
            NewCategory = (EventCategory)(id - 300);
            InvalidateVisual();
            return;
        }
        switch (id)
        {
            case 10: Tab = CalTab.Month; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 11: Tab = CalTab.Agenda; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 20:
                var prev = new DateTime(ViewYear, ViewMonth, 1).AddMonths(-1);
                ViewYear = prev.Year; ViewMonth = prev.Month; InvalidateVisual(); break;
            case 21:
                var next = new DateTime(ViewYear, ViewMonth, 1).AddMonths(1);
                ViewYear = next.Year; ViewMonth = next.Month; InvalidateVisual(); break;
            case 22:
                SelectedDate = TodayDate; ViewYear = TodayDate.Year; ViewMonth = TodayDate.Month; InvalidateVisual(); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.ExportIcs(); break;
            case 310:
                string ttl = (_titleBox.Text ?? "").Trim();
                if (ttl.Length == 0) ttl = I18n.IsEn ? "New Reminder" : "Pengingat Baru";
                _app.Store.AddCustom(SelectedDate.Year, SelectedDate.Month, SelectedDate.Day, "10:00", ttl, ttl, "", NewCategory);
                _titleBox.Text = "";
                _app.SaveAll();
                _app.ShowToast(I18n.T("toast.added"));
                break;
        }
    }
}
