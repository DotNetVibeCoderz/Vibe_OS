using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using FlightPlanner.Core;

namespace FlightPlanner.UI;

public sealed class FlightView : Control
{
    readonly FlightApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _mapBmp, _wbBmp;
    int _mW, _mH, _mVer = -1, _wW, _wH, _wVer = -1;
    bool _mDark, _wDark;

    public FlightView(FlightApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "FP", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "FlightPlanner", p.Ink, 15, Txt.Bold);
        x += Txt.Width("FlightPlanner", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Rute & Peta", "Airway Route"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Berat & CG", "Weight & CG"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("METAR & OFP", "METAR & OFP"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor OFP", "Export OFP"), true, "ofp");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderRouteTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderWbTab(dc, body, p);
        else RenderMetarTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.CurrentRoute.Code} · {eng.TotalDistNm:F0} NM · ETE {eng.TotalEteMin:F0} min · BLOCK FUEL {eng.Wb.BlockFuelKg:F0} kg · TOW {eng.Wb.TowKg / 1000:F1}t ({eng.Wb.TowMac:F1}% MAC)", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderRouteTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 318, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int rx = leftRect.X + 12, ry = leftRect.Y + 10;
        for (int i = 0; i < eng.Routes.Count; i++)
            rx = DrawBtn(dc, 30 + i, rx, ry, 25, eng.Routes[i].Code, eng.RouteIdx == i, $"route:{i}");

        var pill = new Rect(leftRect.Right - 134, ry, 122, 25);
        dc.FillRoundRect(pill, 7, eng.Wb.SafeEnvelope ? p.Emerald : p.Danger);
        Txt.DrawCenter(dc, pill, eng.Wb.SafeEnvelope ? I18n.T("CG AMAN", "CG IN LIMITS") : I18n.T("OVERWEIGHT!", "OVER LIMIT!"), p.OnAccent, 11, Txt.Bold);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 52;
        if (_mapBmp == null || _mW != cw || _mH != ch || _mVer != eng.StateVersion || _mDark != _app.Dark)
        {
            _mapBmp?.Dispose();
            _mapBmp = FlightArt.RenderAirwayMap(eng, cw, ch, _app.Dark);
            _mW = cw; _mH = ch; _mVer = eng.StateVersion; _mDark = _app.Dark;
        }
        dc.DrawImage(_mapBmp, leftRect.X + 8, leftRect.Y + 42);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("RINGKASAN DISPATCH PENERBANGAN", "FLIGHT DISPATCH SUMMARY"), p.Accent, 11, Txt.Bold); y += 20;
        Txt.Draw(dc, x, y, eng.CurrentRoute.Title, p.Ink, 12, Txt.Bold); y += 24;

        // 2x3 KPI grid
        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Jarak Great-Circle", "Great-Circle Dist"), $"{eng.TotalDistNm:F0} NM", p.Accent);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Durasi Terbang", "Est. Flight Time"), $"{eng.TotalEteMin:F0} min", p.Emerald);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Block Fuel ICAO", "ICAO Block Fuel"), $"{eng.Wb.BlockFuelKg:F0} kg", p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Berat Lepas Landas", "Takeoff Weight"), $"{eng.Wb.TowKg / 1000:F1} t", p.Ink);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, "CG TOW (% MAC)", $"{eng.Wb.TowMac:F1}% MAC", eng.Wb.SafeEnvelope ? p.Emerald : p.Danger);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Cuaca Tujuan", "Dest Weather"), $"{eng.ArrWx.Category} · {eng.ArrWx.Qnh}", p.Accent);
        y += 62;

        // Interactive Steppers (FL, Pax, Cargo)
        DrawStepper(dc, x, y, w, I18n.T("Ketinggian Jelajah", "Cruise Level"), $"FL{eng.CruiseFl}", 60, "fl:-20", "fl:+20"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Jumlah Penumpang", "Passengers (PAX)"), $"{eng.PaxCount} pax", 62, "pax:-10", "pax:+10"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Muatan Kargo", "Cargo Load"), $"{eng.CargoKg} kg", 64, "cgo:-400", "cgo:+400"); y += 40;

        // Decoded DEP/ARR short METAR strip
        var mBox = new Rect(x, y, w, 58);
        dc.FillRoundRect(mBox, 8, p.Surface); dc.StrokeRoundRect(mBox, 8, p.LineSoft, 1);
        Txt.Draw(dc, mBox.X + 9, mBox.Y + 6, $"DEP {eng.DepWx.Station}: {eng.DepWx.Wind} · {eng.DepWx.Qnh}", p.Ink2, 10, Txt.Mono);
        Txt.Draw(dc, mBox.X + 9, mBox.Y + 24, $"ARR {eng.ArrWx.Station}: {eng.ArrWx.Wind} · {eng.ArrWx.Qnh}", p.Accent, 10, Txt.Mono);
        Txt.Draw(dc, mBox.X + 9, mBox.Y + 41, $"CLD: {eng.ArrWx.Clouds}", p.Ink3, 10, Txt.Mono);

        var expBtn = new Rect(x, side.Bottom - 44, w, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor Operational Flight Plan (.TXT)", "Export Operational Flight Plan (.TXT)"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((70, expBtn, "ofp"));
    }

    void RenderWbTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_wbBmp == null || _wW != cw || _wH != ch || _wVer != eng.StateVersion || _wDark != _app.Dark)
        {
            _wbBmp?.Dispose();
            _wbBmp = FlightArt.RenderCgEnvelope(eng, cw, ch, _app.Dark);
            _wW = cw; _wH = ch; _wVer = eng.StateVersion; _wDark = _app.Dark;
        }
        dc.DrawImage(_wbBmp, card.X + 8, card.Y + 8);
    }

    void RenderMetarTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14, w = card.Width - 32;

        Txt.Draw(dc, x, y, I18n.T("DEKODER CUACA METAR/TAF & NAVLOG OPERATIONAL FLIGHT PLAN", "METAR/TAF WEATHER DECODER & OFP NAVLOG"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor OFP .TXT", "Export OFP .TXT"), true, "ofp");
        y += 36;

        // 2 Decoded METAR cards side-by-side
        int mw = (w - 12) / 2;
        DrawMetarCard(dc, x, y, mw, 114, I18n.T("KEBERANGKATAN", "DEPARTURE"), eng.DepWx, p);
        DrawMetarCard(dc, x + mw + 12, y, mw, 114, I18n.T("TUJUAN", "DESTINATION"), eng.ArrWx, p);
        y += 128;

        Txt.Draw(dc, x, y, "LEG         TRACK    DIST      GS       ETE      LEG FUEL    FUEL REM", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        foreach (var l in eng.Legs)
        {
            string row = $"{l.From,-4} -> {l.To,-4} {l.TrueTrackDeg,4:000}°   {l.DistNm,5:F0} NM  {l.GroundSpeedKts,3:F0} kt   {l.EteMin,4:F0} min  {l.LegFuelKg,6:F0} kg   {l.FuelRemKg,6:F0} kg";
            Txt.Draw(dc, x, y, row, p.Ink2, 11, Txt.Mono);
            y += 26;
        }
    }

    void DrawMetarCard(DrawingContext dc, int x, int y, int w, int h, string role, DecodedMetar m, Palette p)
    {
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 10, p.Surface); dc.StrokeRoundRect(r, 10, p.LineSoft, 1);
        Txt.Draw(dc, x + 12, y + 8, $"{role} · {m.Station} ({m.Category})", p.Accent, 12, Txt.Bold);
        Txt.Draw(dc, x + 12, y + 28, m.Raw, p.Ink3, 10, Txt.Mono);
        Txt.Draw(dc, x + 12, y + 48, $"Wind: {m.Wind}   ·   Vis: {m.Visibility}", p.Ink, 11, Txt.Mono);
        Txt.Draw(dc, x + 12, y + 68, $"Clouds: {m.Clouds}", p.Ink2, 11, Txt.Mono);
        Txt.Draw(dc, x + 12, y + 88, $"Temp/Dew: {m.TempDew}   ·   QNH: {m.Qnh}", p.Gold, 11, Txt.Mono);
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 23, val, col, 13, Txt.Bold);
    }

    void DrawStepper(DrawingContext dc, int x, int y, int w, string lbl, string val, int idBase, string decArg, string incArg)
    {
        var p = _app.P;
        Txt.Draw(dc, x, y + 5, lbl, p.Ink2, 11, Txt.Reg);
        var bInc = new Rect(x + w - 26, y, 26, 25);
        var bDec = new Rect(x + w - 108, y, 26, 25);
        dc.FillRoundRect(bDec, 6, p.Surface); dc.StrokeRoundRect(bDec, 6, p.LineSoft, 1);
        Txt.DrawCenter(dc, bDec, "-", p.Ink, 13, Txt.Bold);
        dc.FillRoundRect(bInc, 6, p.AccentSoft); dc.StrokeRoundRect(bInc, 6, p.Accent, 1);
        Txt.DrawCenter(dc, bInc, "+", p.Accent, 13, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(bDec.Right, y, bInc.X - bDec.Right, 25), val, p.Ink, 11, Txt.Mono);
        _hits.Add((idBase, bDec, decArg));
        _hits.Add((idBase + 1, bInc, incArg));
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(rightX - w, y, w, h);
        dc.FillRoundRect(r, 8, primary ? p.Accent : (_hoverId == id ? p.Raised : p.Surface));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg)); return r.X - 8;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int next = -1; foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { next = h.Id; break; }
        if (next != _hoverId) { _hoverId = next; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            string a = h.Arg;
            if (a.StartsWith("tab:")) _app.ActiveTab = int.Parse(a[4..]);
            else if (a == "theme") _app.ToggleTheme();
            else if (a == "lang") _app.ToggleLang();
            else if (a.StartsWith("route:")) _app.Engine.SelectRoute(int.Parse(a[6..]));
            else if (a == "fl:-20") _app.Engine.AdjustFl(-20);
            else if (a == "fl:+20") _app.Engine.AdjustFl(20);
            else if (a == "pax:-10") _app.Engine.AdjustPax(-10);
            else if (a == "pax:+10") _app.Engine.AdjustPax(10);
            else if (a == "cgo:-400") _app.Engine.AdjustCargo(-400);
            else if (a == "cgo:+400") _app.Engine.AdjustCargo(400);
            else if (a == "ofp") { string f = _app.Engine.ExportOfp(); _app.ShowToast("OFP: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
