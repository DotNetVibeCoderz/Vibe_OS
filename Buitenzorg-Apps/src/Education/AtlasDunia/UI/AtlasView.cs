using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using AtlasDunia.Core;

namespace AtlasDunia.UI;

public enum AtlasTab { Map, Quiz }

public sealed class AtlasWorkspace : Control
{
    readonly AtlasApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    Rect _mapRect;

    const int TopBarH = 50;
    const int BottomH = 28;

    public AtlasWorkspace(AtlasApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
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

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 110;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "AtlasDunia", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.TabMap, _app.Tab == AtlasTab.Map, "tab:map");
        DrawBtn(dc, 11, tx, ty, bh, I18n.TabQuiz, _app.Tab == AtlasTab.Quiz, "tab:quiz");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.ExportCsv, false, "export");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        if (_app.Tab == AtlasTab.Map)
            RenderMapView(dc, body, p);
        else
            RenderQuizView(dc, body, p);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.ClickHint, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{_app.Origin.Capital} ({_app.Origin.Code}) -> {_app.Selected.Capital} ({_app.Selected.Code}) · {AtlasData.HaversineKm(_app.Origin, _app.Selected):#,##0} km";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Emerald : p.Muted, 11, Txt.Mono);
    }

    void RenderMapView(DrawingContext dc, Rect body, AtlasPalette p)
    {
        int pad = 14;
        int inspW = Math.Clamp(body.Width / 3 - 22, 290, 326);
        var mapCard = new Rect(body.X + pad, body.Y + 12, body.Width - inspW - pad * 3, body.Height - 24);
        var inspCard = new Rect(mapCard.Right + pad, body.Y + 12, inspW, body.Height - 24);

        // ---- LEFT: Interactive Skia Cartographic Map ----
        dc.FillRoundRect(mapCard, 14, p.Surface);
        dc.StrokeRoundRect(mapCard, 14, p.Line, 1);

        // Region filters
        int fx = mapCard.X + 14, fy = mapCard.Y + 11;
        string[] regs = { "ALL", "ASEAN", "Asia", "Europe", "MENA", "America", "Oceania" };
        for (int i = 0; i < regs.Length; i++)
        {
            string lbl = regs[i] == "ALL" ? I18n.FilterAll : I18n.RegionName(regs[i]);
            fx = DrawBtn(dc, 60 + i, fx, fy, 24, lbl, _app.RegionFilter == regs[i], "reg:" + regs[i]);
        }

        // Skia Map Canvas
        int mapTop = fy + 34;
        int listH = 122;
        _mapRect = new Rect(mapCard.X + 12, mapTop, mapCard.Width - 24, Math.Max(140, mapCard.Bottom - mapTop - listH - 16));
        var bmp = MapArt.RenderMap(_mapRect.Width, _mapRect.Height, p, _app.Origin, _app.Selected, _app.RegionFilter);
        if (bmp != null) dc.DrawImage(bmp, _mapRect.X, _mapRect.Y);
        dc.StrokeRoundRect(_mapRect, 8, p.Line, 1);

        // Crisp city code labels for Origin & Selected right on the map!
        DrawMapPinLabel(dc, _app.Origin, 0x10B981, p);
        if (_app.Selected.Code != _app.Origin.Code)
            DrawMapPinLabel(dc, _app.Selected, 0xF59E0B, p);

        // Quick city chips strip underneath map
        int cy = _mapRect.Bottom + 10;
        int cx = mapCard.X + 12;
        int maxR = mapCard.Right - 12;
        int shown = 0;
        for (int i = 0; i < AtlasData.Places.Length; i++)
        {
            var pl = AtlasData.Places[i];
            if (_app.RegionFilter != "ALL" && pl.Region != _app.RegionFilter) continue;
            string chip = $"{pl.Code} {pl.Capital}";
            int cw = Txt.Width(chip, 10, Txt.Mono) + 14;
            if (cx + cw > maxR) { cx = mapCard.X + 12; cy += 28; }
            if (cy + 24 > mapCard.Bottom - 8) break;
            bool isSel = pl.Code == _app.Selected.Code;
            bool isOrig = pl.Code == _app.Origin.Code;
            var cr = new Rect(cx, cy, cw, 23);
            dc.FillRoundRect(cr, 6, isSel ? p.Amber : (isOrig ? p.Emerald : p.Raised));
            dc.StrokeRoundRect(cr, 6, isSel ? p.Amber : (isOrig ? p.Emerald : p.LineSoft), 1);
            Txt.DrawCenter(dc, cr, chip, (isSel || isOrig) ? 0x06121C : p.Sub, 10, Txt.Mono);
            _hits.Add((500 + i, cr, "city:" + pl.Code));
            cx += cw + 5;
            shown++;
        }

        // ---- RIGHT: Country Inspector & Geodesic Route Card ----
        RenderInspector(dc, inspCard, p);
    }

    void DrawMapPinLabel(DrawingContext dc, PlaceInfo pl, int col, AtlasPalette p)
    {
        var pt = MapArt.Project(pl.Lat, pl.Lon, _mapRect.Width, _mapRect.Height);
        string tag = $"{pl.Capital}";
        int tw = Txt.Width(tag, 10, Txt.Bold) + 12;
        int lx = Math.Clamp(_mapRect.X + (int)pt.X - tw / 2, _mapRect.X + 4, _mapRect.Right - tw - 4);
        int ly = _mapRect.Y + (int)pt.Y - 26;
        if (ly < _mapRect.Y + 4) ly = _mapRect.Y + (int)pt.Y + 10;
        var r = new Rect(lx, ly, tw, 18);
        dc.FillRoundRect(r, 5, p.Dark ? 0x0B1524 : 0xFFFFFF);
        dc.StrokeRoundRect(r, 5, col, 1);
        Txt.DrawCenter(dc, r, tag, col, 10, Txt.Bold);
    }

    void RenderInspector(DrawingContext dc, Rect r, AtlasPalette p)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        var el = _app.Selected;
        int pad = 14, x = r.X + pad, w = r.Width - pad * 2, y = r.Y + 14;

        // Flag emblem (3-band vector flag) + Country Header
        var flagR = new Rect(x, y, 54, 38);
        dc.FillRect(new Rect(flagR.X, flagR.Y, flagR.Width, 13), el.FlagTop);
        dc.FillRect(new Rect(flagR.X, flagR.Y + 13, flagR.Width, 12), el.FlagMid);
        dc.FillRect(new Rect(flagR.X, flagR.Y + 25, flagR.Width, 13), el.FlagBot);
        dc.StrokeRoundRect(flagR, 4, p.Line, 1);

        Txt.Draw(dc, flagR.Right + 12, y - 1, Txt.Fit(el.Country, w - 68, 17, Txt.Bold), p.Ink, 17, Txt.Bold);
        Txt.Draw(dc, flagR.Right + 12, y + 21, $"{el.Capital}  ·  {I18n.RegionName(el.Region)}", p.Accent, 11, Txt.Bold);
        y += 48;

        // Set Origin Button
        DrawBtn(dc, 75, x, y, 26, $"{I18n.SetOrigin} ({el.Code})", _app.Origin.Code == el.Code, "origin");
        y += 36;

        // Geodesic Route Hero Card
        double km = AtlasData.HaversineKm(_app.Origin, el);
        double mi = km * 0.621371;
        double brg = AtlasData.BearingDeg(_app.Origin, el);
        var geoR = new Rect(x, y, w, 102);
        dc.FillRoundRect(geoR, 10, p.AccentSoft);
        dc.StrokeRoundRect(geoR, 10, p.Accent, 1);

        Txt.Draw(dc, geoR.X + 12, geoR.Y + 8, I18n.GeodesicSec, p.Accent, 9, Txt.Bold);
        Txt.Draw(dc, geoR.X + 12, geoR.Y + 23, $"{_app.Origin.Capital} -> {el.Capital}", p.Ink, 13, Txt.Bold);
        Txt.Draw(dc, geoR.X + 12, geoR.Y + 43, $"{km:#,##0} km  ({mi:#,##0} mi)", p.Amber, 18, Txt.Mono);
        Txt.Draw(dc, geoR.X + 12, geoR.Y + 72, $"{I18n.FlightLbl}: {AtlasData.FormatFlightTime(km)}  ·  {brg:0}° {AtlasData.CompassLabel(brg)}", p.Sub, 11, Txt.Mono);
        y += 114;

        // 2x2 Metrics Grid
        int mw = (w - 8) / 2, mh = 42;
        DrawStat(dc, new Rect(x, y, mw, mh), I18n.PopLbl, el.Pop, p.Emerald, p);
        DrawStat(dc, new Rect(x + mw + 8, y, mw, mh), I18n.CurrencyLbl, el.Currency, p.Accent, p);
        y += mh + 6;
        DrawStat(dc, new Rect(x, y, mw, mh), I18n.TzLbl, el.Tz, p.Amber, p);
        DrawStat(dc, new Rect(x + mw + 8, y, mw, mh), I18n.CoordsLbl, $"{el.Lat.ToString("0.0", CultureInfo.InvariantCulture)}, {el.Lon.ToString("0.0", CultureInfo.InvariantCulture)}", p.Sub, p);
        y += mh + 12;

        // Landmark & Fact
        Txt.Draw(dc, x, y, I18n.FactSec, p.Muted, 9, Txt.Bold);
        y += 15;
        foreach (var line in WrapText(el.Fact, w, 11))
        {
            if (y + 15 > r.Bottom - 8) break;
            Txt.Draw(dc, x, y, line, p.Sub, 11);
            y += 16;
        }
    }

    void RenderQuizView(DrawingContext dc, Rect body, AtlasPalette p)
    {
        int pad = 18;
        var card = new Rect(body.X + pad, body.Y + 14, body.Width - pad * 2, body.Height - 28);
        dc.FillRoundRect(card, 14, p.Surface);
        dc.StrokeRoundRect(card, 14, p.Line, 1);

        int x = card.X + 24, y = card.Y + 20, w = card.Width - 48;
        Txt.Draw(dc, x, y, I18n.QuizTitle, p.Accent, 12, Txt.Bold);

        string stat = $"{I18n.ScoreLbl}: {_app.QuizScore}/{_app.QuizTotal}  ·  {I18n.StreakLbl}: {_app.QuizStreak}";
        int sw = Txt.Width(stat, 13, Txt.Mono);
        Txt.Draw(dc, card.Right - sw - 24, y - 1, stat, p.Emerald, 13, Txt.Mono);
        y += 30;

        var q = _app.QuizTarget;
        var hero = new Rect(x, y, w, 124);
        dc.FillRoundRect(hero, 12, p.Raised);
        dc.StrokeRoundRect(hero, 12, p.Line, 1);

        var flagR = new Rect(hero.X + 22, hero.Y + 28, 96, 66);
        dc.FillRect(new Rect(flagR.X, flagR.Y, flagR.Width, 22), q.FlagTop);
        dc.FillRect(new Rect(flagR.X, flagR.Y + 22, flagR.Width, 22), q.FlagMid);
        dc.FillRect(new Rect(flagR.X, flagR.Y + 44, flagR.Width, 22), q.FlagBot);
        dc.StrokeRoundRect(flagR, 6, p.Line, 1);

        Txt.Draw(dc, flagR.Right + 22, hero.Y + 20, I18n.QuizPrompt, p.Muted, 12);
        Txt.Draw(dc, flagR.Right + 22, hero.Y + 44, $"{q.Country} ({q.Code})", p.Ink, 26, Txt.Bold);
        Txt.Draw(dc, flagR.Right + 22, hero.Y + 82, $"{I18n.RegionName(q.Region)}  ·  {q.Pop}  ·  {q.Currency}", p.Accent, 12);
        y += 142;

        // 2x2 Choice Grid
        int cw = (w - 14) / 2, ch = 58;
        for (int i = 0; i < _app.QuizOptions.Count; i++)
        {
            var opt = _app.QuizOptions[i];
            int cx = x + (i % 2) * (cw + 14);
            int cy = y + (i / 2) * (ch + 12);
            var or = new Rect(cx, cy, cw, ch);

            bool answered = _app.QuizPickedIndex >= 0;
            bool isCorrect = opt.Code == q.Code;
            bool isPicked = _app.QuizPickedIndex == i;
            int fill = p.Bg;
            int rim = p.Line;
            if (answered)
            {
                if (isCorrect) { fill = p.Dark ? 0x0F3326 : 0xD1FAE5; rim = p.Emerald; }
                else if (isPicked) { fill = p.Dark ? 0x3A161E : 0xFEE2E2; rim = p.Danger; }
            }
            else if (_hoverId == 800 + i) fill = p.Raised;

            dc.FillRoundRect(or, 10, fill);
            dc.StrokeRoundRect(or, 10, rim, (answered && (isCorrect || isPicked)) ? 2 : 1);
            Txt.Draw(dc, or.X + 16, or.Y + 18, $"{(char)('A' + i)}.  {opt.Capital}", p.Ink, 16, Txt.Bold);
            _hits.Add((800 + i, or, $"ans:{i}"));
        }
        y += 144;

        if (_app.QuizPickedIndex >= 0)
        {
            bool right = _app.QuizOptions[_app.QuizPickedIndex].Code == q.Code;
            var fb = new Rect(x, y, w, 66);
            dc.FillRoundRect(fb, 10, p.Raised);
            dc.StrokeRoundRect(fb, 10, right ? p.Emerald : p.Danger, 1);
            string msg = right ? I18n.CorrectMsg : I18n.WrongMsg + q.Capital;
            Txt.Draw(dc, fb.X + 16, fb.Y + 12, msg, right ? p.Emerald : p.Danger, 13, Txt.Bold);
            Txt.Draw(dc, fb.X + 16, fb.Y + 36, Txt.Fit(q.Fact, w - 180, 12), p.Sub, 12);
            DrawBtn(dc, 820, fb.Right - 156, fb.Y + 18, 32, I18n.NextQ, true, "nextq");
        }
    }

    static void DrawStat(DrawingContext dc, Rect r, string label, string val, int accent, AtlasPalette p)
    {
        dc.FillRoundRect(r, 8, p.Raised);
        dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 9, r.Y + 5, label, p.Muted, 9, Txt.Bold);
        Txt.Draw(dc, r.X + 9, r.Y + 20, Txt.Fit(val, r.Width - 16, 12, Txt.Mono), accent, 12, Txt.Mono);
    }

    static List<string> WrapText(string s, int maxW, int px)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(s)) return lines;
        string cur = "";
        foreach (var word in s.Split(' '))
        {
            string test = cur.Length == 0 ? word : cur + " " + word;
            if (Txt.Width(test, px) <= maxW) cur = test;
            else { if (cur.Length > 0) lines.Add(cur); cur = word; }
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return rightX - w - 5;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int h = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { h = _hits[i].Id; break; }
        if (h != _hoverId) { _hoverId = h; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].R.Contains(e.X, e.Y))
            {
                HandleAction(_hits[i].Arg);
                e.Handled = true;
                return;
            }
        }
        // Direct click on Skia world map selects nearest city pin within 26 px!
        if (_app.Tab == AtlasTab.Map && _mapRect.Contains(e.X, e.Y))
        {
            PlaceInfo best = null;
            double bestD = 26.0;
            foreach (var pl in AtlasData.Places)
            {
                var pt = MapArt.Project(pl.Lat, pl.Lon, _mapRect.Width, _mapRect.Height);
                double dx = (_mapRect.X + pt.X) - e.X;
                double dy = (_mapRect.Y + pt.Y) - e.Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (d < bestD) { bestD = d; best = pl; }
            }
            if (best != null) { _app.SelectPlace(best.Code); e.Handled = true; }
        }
    }

    void HandleAction(string arg)
    {
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "export") _app.ExportCsv();
        else if (arg == "tab:map") _app.SetTab(AtlasTab.Map);
        else if (arg == "tab:quiz") _app.SetTab(AtlasTab.Quiz);
        else if (arg == "origin") _app.SetOrigin(_app.Selected.Code);
        else if (arg == "nextq") _app.NextQuiz();
        else if (arg.StartsWith("reg:")) { _app.RegionFilter = arg.Substring(4); InvalidateVisual(); }
        else if (arg.StartsWith("city:")) _app.SelectPlace(arg.Substring(5));
        else if (arg.StartsWith("ans:") && int.TryParse(arg.Substring(4), out int ai)) _app.AnswerQuiz(ai);
    }
}
