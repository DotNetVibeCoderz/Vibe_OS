using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using GuidedMissileSim.Core;

namespace GuidedMissileSim.UI;

public sealed class MissileView : Control
{
    readonly MissileApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _trajBmp, _telBmp;
    int _tW, _tH, _tVer = -1, _cW, _cH, _cVer = -1;
    bool _tDark, _cDark;

    public MissileView(MissileApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "GM", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "GuidedMissileSim", p.Ink, 15, Txt.Bold);
        x += Txt.Width("GuidedMissileSim", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Lintasan", "Trajectory"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Telemetri", "Telemetry"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Data Uji", "Flight Log"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderTrajectoryTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderTelemetryTab(dc, body, p);
        else RenderLogTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var sc = MissileEngine.Scenarios[_app.Engine.ScenarioIdx];
        Txt.Draw(dc, b.X + 14, by + 7, $"Guidance: {sc.GuidanceMode} (N={_app.Engine.NavConstant:F1})  ·  Launch {_app.Engine.LaunchAngleDeg:F0}°  ·  Wind {_app.Engine.CrosswindMs:F0} m/s", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Emerald, 11, Txt.Bold);
    }

    void RenderTrajectoryTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 310, leftW = Math.Max(380, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel);
        dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int sx = leftRect.X + 12, sy = leftRect.Y + 10;
        for (int i = 0; i < MissileEngine.Scenarios.Length; i++)
            sx = DrawBtn(dc, 40 + i, sx, sy, 25, i == 0 ? "SAM APN" : (i == 1 ? "Sea-Skim" : I18n.T("Balistik", "Ballistic")), eng.ScenarioIdx == i, $"sc:{i}");

        string badge = eng.Intercepted ? I18n.T("INTERCEPT SUKSES", "INTERCEPT HIT") : I18n.T("MELESET", "MISS");
        int bw = Txt.Width(badge, 11, Txt.Bold) + 18;
        var br = new Rect(leftRect.Right - bw - 12, sy, bw, 25);
        dc.FillRoundRect(br, 8, eng.Intercepted ? 0x0E3128 : 0x3D1216);
        dc.StrokeRoundRect(br, 8, eng.Intercepted ? p.Emerald : p.Danger, 1);
        Txt.DrawCenter(dc, br, badge, eng.Intercepted ? p.Emerald : p.Danger, 11, Txt.Bold);

        int cw = leftRect.Width - 16, ch = Math.Max(220, leftRect.Height - 50);
        if (_trajBmp == null || _tW != cw || _tH != ch || _tVer != eng.StateVersion || _tDark != _app.Dark)
        {
            _trajBmp?.Dispose();
            _trajBmp = MissileArt.RenderTrajectory(eng, cw, ch, _app.Dark);
            _tW = cw; _tH = ch; _tVer = eng.StateVersion; _tDark = _app.Dark;
        }
        dc.DrawImage(_trajBmp, leftRect.X + 8, sy + 34);

        // Right parameter & result sidebar
        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel);
        dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("HASIL KENDALI & BALISTIK", "GUIDANCE & BALLISTIC SUMMARY"), p.Accent, 11, Txt.Bold); y += 22;
        Txt.Draw(dc, x, y, MissileEngine.Scenarios[eng.ScenarioIdx].Name, p.Ink, 13, Txt.Bold); y += 24;

        var kpis = new (string K, string V, int C)[]
        {
            (I18n.T("Jarak Miss", "Miss Dist"), $"{eng.MinMissDistanceM:F1} m", eng.Intercepted ? p.Emerald : p.Danger),
            (I18n.T("Waktu Terbang", "Flight Time"), $"{eng.FlightTimeS:F1} s", p.Cyan),
            (I18n.T("Kecepatan Maks", "Peak Mach"), $"M {eng.PeakMach:F2}", p.Accent),
            (I18n.T("Ketinggian", "Apogee"), $"{eng.PeakAltM / 1000.0:F2} km", p.Cyan),
            (I18n.T("Beban G Maks", "Peak G-Load"), $"{eng.PeakG:F1} G", p.Accent),
            (I18n.T("Jarak Tempuh", "Downrange"), $"{eng.ImpactRangeKm:F2} km", p.Emerald),
        };
        int kw = (w - 8) / 2;
        for (int i = 0; i < kpis.Length; i++)
        {
            var kr = new Rect(x + (i % 2) * (kw + 8), y + (i / 2) * 56, kw, 50);
            dc.FillRoundRect(kr, 9, p.Surface);
            dc.StrokeRoundRect(kr, 9, p.LineSoft, 1);
            Txt.Draw(dc, kr.X + 9, kr.Y + 6, kpis[i].K, p.Ink3, 10, Txt.Bold);
            Txt.Draw(dc, kr.X + 9, kr.Y + 23, kpis[i].V, kpis[i].C, 14, Txt.Bold);
        }
        y += 3 * 56 + 12;

        // Interactive tuning controls
        y = DrawAdjustRow(dc, 60, x, y, w, I18n.T("Konstanta PN (N)", "Nav Constant (N)"), $"{eng.NavConstant:F1}", "nav:-0.5", "nav:+0.5", p);
        y = DrawAdjustRow(dc, 62, x, y, w, I18n.T("Sudut Luncur", "Launch Angle"), $"{eng.LaunchAngleDeg:F0}°", "ang:-4", "ang:+4", p);
        DrawAdjustRow(dc, 64, x, y, w, I18n.T("Angin Lintas", "Head/Tailwind"), $"{eng.CrosswindMs:F0} m/s", "wnd:-10", "wnd:+10", p);

        var runBtn = new Rect(x, side.Bottom - 46, w, 34);
        dc.FillRoundRect(runBtn, 9, p.Accent);
        Txt.DrawCenter(dc, runBtn, I18n.T("JALANKAN ULANG SIMULASI", "RE-RUN SIMULATION"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((70, runBtn, "rerun"));
    }

    int DrawAdjustRow(DrawingContext dc, int baseId, int x, int y, int w, string label, string val, string decArg, string incArg, Palette p)
    {
        Txt.Draw(dc, x, y + 6, label, p.Ink2, 11, Txt.Bold);
        var mR = new Rect(x + w - 98, y + 2, 24, 24);
        var pR = new Rect(x + w - 24, y + 2, 24, 24);
        dc.FillRoundRect(mR, 6, p.Surface); dc.StrokeRoundRect(mR, 6, p.LineSoft, 1);
        dc.FillRoundRect(pR, 6, p.AccentSoft); dc.StrokeRoundRect(pR, 6, p.Accent, 1);
        Txt.DrawCenter(dc, mR, "-", p.Ink, 13, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(mR.Right + 2, y + 2, 46, 24), val, p.Ink, 11, Txt.Mono);
        Txt.DrawCenter(dc, pR, "+", p.Accent, 13, Txt.Bold);
        _hits.Add((baseId, mR, decArg));
        _hits.Add((baseId + 1, pR, incArg));
        return y + 32;
    }

    void RenderTelemetryTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_telBmp == null || _cW != cw || _cH != ch || _cVer != eng.StateVersion || _cDark != _app.Dark)
        {
            _telBmp?.Dispose();
            _telBmp = MissileArt.RenderTelemetryCharts(eng, cw, ch, _app.Dark);
            _cW = cw; _cH = ch; _cVer = eng.StateVersion; _cDark = _app.Dark;
        }
        dc.DrawImage(_telBmp, card.X + 8, card.Y + 8);
    }

    void RenderLogTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("SAMPEL TELEMETRI LINTASAN (STEP INTEGRATOR)", "FLIGHT TRAJECTORY TELEMETRY SAMPLES"), p.Accent, 13, Txt.Bold);
        y += 32;
        Txt.Draw(dc, x, y, "TIME(s)    RANGE(m)    ALT(m)      MACH      G-LOAD    MISS(m)", p.Ink3, 11, Txt.Mono);
        y += 22;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);

        int stride = Math.Max(1, eng.Trace.Count / 14);
        for (int i = 0; i < eng.Trace.Count; i += stride)
        {
            if (y + 24 > card.Bottom - 10) break;
            var s = eng.Trace[i];
            string row = $"{s.TimeS,6:F2}    {s.Mx,9:F1}   {s.My,8:F1}   {s.Mach,6:F2}    {s.GLoad,6:F1}G   {s.DistM,8:F1}";
            Txt.Draw(dc, x, y, row, i + stride >= eng.Trace.Count ? p.Emerald : p.Ink2, 11, Txt.Mono);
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
            else if (a.StartsWith("sc:")) _app.Engine.LoadScenario(int.Parse(a[3..]));
            else if (a.StartsWith("nav:")) { _app.Engine.NavConstant = Math.Clamp(_app.Engine.NavConstant + double.Parse(a[4..]), 2.0, 6.0); _app.Engine.RunSimulation(); }
            else if (a.StartsWith("ang:")) { _app.Engine.LaunchAngleDeg = Math.Clamp(_app.Engine.LaunchAngleDeg + double.Parse(a[4..]), 10, 78); _app.Engine.RunSimulation(); }
            else if (a.StartsWith("wnd:")) { _app.Engine.CrosswindMs = Math.Clamp(_app.Engine.CrosswindMs + double.Parse(a[4..]), -40, 40); _app.Engine.RunSimulation(); }
            else if (a == "rerun") _app.Engine.RunSimulation();
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
