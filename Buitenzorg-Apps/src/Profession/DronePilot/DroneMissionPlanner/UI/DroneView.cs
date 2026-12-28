using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using DroneMissionPlanner.Core;

namespace DroneMissionPlanner.UI;

public sealed class DroneView : Control
{
    readonly DroneApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _mapBmp, _hudBmp;
    int _mW, _mH, _mVer = -1, _hW, _hH, _hVer = -1;
    bool _mDark, _hDark;
    Rect _mapCanvasRect;

    public DroneView(DroneApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "DM", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "DroneMissionPlanner", p.Ink, 15, Txt.Bold);
        x += Txt.Width("DroneMissionPlanner", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Peta Misi", "Mission Map"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("HUD Terbang", "Flight HUD"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, "MAVLink .PLAN", _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Terbangkan", "Step Flight"), true, "step");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderMapTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderHudTab(dc, body, p);
        else RenderPlanTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"WP: {eng.Waypoints.Count} · Route: {eng.TotalRouteMeters():F0}m · Est: {eng.EstFlightMinutes():F1} min · RTH Reserve: {(eng.RthReserveOk ? "SAFE" : "LOW")}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderMapTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 314, leftW = Math.Max(380, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int px = leftRect.X + 12, py = leftRect.Y + 10;
        px = DrawBtn(dc, 40, px, py, 25, I18n.T("Grid Fotogrametri", "Survey Grid"), eng.PresetIdx == 0, "pre:0");
        px = DrawBtn(dc, 41, px, py, 25, I18n.T("Koridor Jembatan", "Corridor"), eng.PresetIdx == 1, "pre:1");
        DrawBtn(dc, 42, px, py, 25, I18n.T("Patroli Perimeter", "Perimeter"), eng.PresetIdx == 2, "pre:2");

        int cw = leftRect.Width - 16, ch = Math.Max(220, leftRect.Height - 50);
        _mapCanvasRect = new Rect(leftRect.X + 8, py + 34, cw, ch);
        if (_mapBmp == null || _mW != cw || _mH != ch || _mVer != eng.StateVersion || _mDark != _app.Dark)
        {
            _mapBmp?.Dispose();
            _mapBmp = DroneArt.RenderMissionMap(eng, cw, ch, _app.Dark);
            _mW = cw; _mH = ch; _mVer = eng.StateVersion; _mDark = _app.Dark;
        }
        dc.DrawImage(_mapBmp, _mapCanvasRect.X, _mapCanvasRect.Y);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("TELEMETRI & KALKULATOR MISI", "MISSION TELEMETRY & RTH"), p.Accent, 11, Txt.Bold); y += 24;
        var kpis = new (string K, string V, int C)[]
        {
            (I18n.T("Total Jarak", "Total Route"), $"{eng.TotalRouteMeters():F0} m", p.Cyan),
            (I18n.T("Durasi Misi", "Est. Flight"), $"{eng.EstFlightMinutes():F1} min", p.Accent),
            (I18n.T("Baterai Pakai", "Batt Used"), $"{eng.EstBatteryUsedPct():F0}%", eng.RthReserveOk ? p.Accent : p.Danger),
            (I18n.T("Baterai Live", "Live Batt"), $"{eng.BatteryPct:F0}%", p.Gold),
            (I18n.T("Ketinggian", "Alt AGL"), $"{eng.DroneAlt:F0} m", p.Cyan),
            ("GEOFENCE", eng.GeofenceSafe ? "SAFE (520m)" : "BREACH", eng.GeofenceSafe ? p.Accent : p.Danger),
        };
        int kw = (w - 8) / 2;
        for (int i = 0; i < kpis.Length; i++)
        {
            var kr = new Rect(x + (i % 2) * (kw + 8), y + (i / 2) * 56, kw, 50);
            dc.FillRoundRect(kr, 9, p.Surface); dc.StrokeRoundRect(kr, 9, p.LineSoft, 1);
            Txt.Draw(dc, kr.X + 9, kr.Y + 6, kpis[i].K, p.Ink3, 10, Txt.Bold);
            Txt.Draw(dc, kr.X + 9, kr.Y + 23, kpis[i].V, kpis[i].C, 14, Txt.Bold);
        }
        y += 3 * 56 + 14;

        Txt.Draw(dc, x, y, I18n.T("Klik peta untuk menambah Waypoint baru!", "Click map canvas to append new Waypoint!"), p.Ink3, 11); y += 24;

        var expBtn = new Rect(x, side.Bottom - 88, w, 34);
        var rstBtn = new Rect(x, side.Bottom - 46, w, 34);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor MAVLink .PLAN JSON", "Export MAVLink .PLAN JSON"), p.OnAccent, 12, Txt.Bold);
        dc.FillRoundRect(rstBtn, 9, p.Surface); dc.StrokeRoundRect(rstBtn, 9, p.Line, 1);
        Txt.DrawCenter(dc, rstBtn, I18n.T("Reset Simulasi ke Home (RTL)", "Reset Flight to Home (RTL)"), p.Ink2, 12, Txt.Bold);
        _hits.Add((60, expBtn, "export_plan"));
        _hits.Add((61, rstBtn, "reset_sim"));
    }

    void RenderHudTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_hudBmp == null || _hW != cw || _hH != ch || _hVer != eng.StateVersion || _hDark != _app.Dark)
        {
            _hudBmp?.Dispose();
            _hudBmp = DroneArt.RenderFlightHud(eng, cw, ch, _app.Dark);
            _hW = cw; _hH = ch; _hVer = eng.StateVersion; _hDark = _app.Dark;
        }
        dc.DrawImage(_hudBmp, card.X + 8, card.Y + 8);
    }

    void RenderPlanTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("DAFTAR WAYPOINT MISI & FORMAT MAVLINK .PLAN", "WAYPOINT MISSION LIST & MAVLINK .PLAN"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .PLAN", "Export .PLAN"), true, "export_plan");
        y += 38;
        Txt.Draw(dc, x, y, "SEQ   ACTION      EAST(m)     NORTH(m)    ALT(m)    SPEED(m/s)", p.Ink3, 11, Txt.Mono); y += 22;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);
        foreach (var wp in eng.Waypoints)
        {
            if (y + 24 > card.Bottom - 10) break;
            Txt.Draw(dc, x, y, $"#{wp.Seq,-4} {wp.Action,-10} {wp.Xm,8:F0}    {wp.Ym,8:F0}    {wp.AltM,6:F0}    {wp.SpeedMs,6:F1}", wp.Seq - 1 == eng.ActiveWpIdx ? p.Accent : p.Ink2, 11, Txt.Mono);
            y += 26;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 12, Txt.Bold);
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
            else if (a == "step") { _app.Engine.StepFlightSim(); _app.ShowToast($"Drone -> WP#{_app.Engine.ActiveWpIdx + 1} ({_app.Engine.BatteryPct:F0}%)"); }
            else if (a.StartsWith("pre:")) _app.Engine.LoadPreset(int.Parse(a[4..]));
            else if (a == "reset_sim") _app.Engine.ResetFlightSim();
            else if (a == "export_plan") { string f = _app.Engine.ExportMavlinkPlan(); _app.ShowToast("Saved: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
        // Click directly on map to add a custom waypoint inside geofence
        if (_app.ActiveTab == 0 && _mapCanvasRect.Contains(e.X, e.Y))
        {
            float scale = Math.Min(_mapCanvasRect.Width, _mapCanvasRect.Height) / 1160f;
            double xm = Math.Round((e.X - (_mapCanvasRect.X + _mapCanvasRect.Width / 2.0)) / scale);
            double ym = Math.Round(((_mapCanvasRect.Y + _mapCanvasRect.Height / 2.0) - e.Y) / scale);
            if (_app.Engine.AddWp(xm, ym, _app.Engine.CruiseAltM, "PHOTO"))
                _app.ShowToast($"+WP #{_app.Engine.Waypoints.Count} ({xm:F0}m, {ym:F0}m)");
            else
                _app.ShowToast(I18n.T("Di luar batas Geofence 520m!", "Outside 520m Geofence!"));
            InvalidateVisual();
        }
    }
}
