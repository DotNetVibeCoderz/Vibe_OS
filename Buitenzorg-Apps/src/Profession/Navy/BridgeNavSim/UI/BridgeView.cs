using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using BridgeNavSim.Core;

namespace BridgeNavSim.UI;

public sealed class BridgeView : Control
{
    readonly BridgeApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _ecdisBmp, _gyroBmp;
    int _eW, _eH, _eVer = -1, _gW, _gH, _gVer = -1;
    bool _eDark, _gDark;

    public BridgeView(BridgeApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "BN", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "BridgeNavSim", p.Ink, 15, Txt.Bold);
        x += Txt.Width("BridgeNavSim", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Anjungan & ARPA", "Bridge & ARPA"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Giro & Arus", "Gyro & Tide"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Daftar AIS/COLREG", "AIS & COLREG"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Maju +2m", "Step +2m"), true, "step");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderBridgeTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderGyroTab(dc, body, p);
        else RenderAisTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        var (cog, sog, _, _) = eng.ComputeOwnOverGround();
        Txt.Draw(dc, b.X + 14, by + 7, $"HDG {eng.OwnHeadingDeg:000}° · COG {cog:000}° · SOG {sog:F1} kts · RUDDER {eng.RudderDeg:+0;-0;0}° · UKC {eng.UnderKeelClearanceM:F1}m · WARN {eng.DangerCount()}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderBridgeTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 316, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        if (_ecdisBmp == null || _eW != cw || _eH != ch || _eVer != eng.StateVersion || _eDark != _app.Dark)
        {
            _ecdisBmp?.Dispose();
            _ecdisBmp = BridgeArt.RenderEcdisArpa(eng, cw, ch, _app.Dark);
            _eW = cw; _eH = ch; _eVer = eng.StateVersion; _eDark = _app.Dark;
        }
        dc.DrawImage(_ecdisBmp, leftRect.X + 8, leftRect.Y + 8);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("KEMUDI & TELEGRAF MESIN", "HELM & ENGINE TELEGRAPH"), p.Accent, 11, Txt.Bold); y += 20;

        // Rudder row
        int rx = x;
        rx = DrawBtn(dc, 30, rx, y, 25, "P-10°", false, "rud:-10");
        rx = DrawBtn(dc, 31, rx, y, 25, "MID 0°", Math.Abs(eng.RudderDeg) < 1, "rud:0");
        rx = DrawBtn(dc, 32, rx, y, 25, "S+10°", false, "rud:+10");
        Txt.DrawRight(dc, side.Right - 14, y + 5, $"RUD {eng.RudderDeg:+0;-0;0}°", p.Gold, 11, Txt.Mono);
        y += 32;

        // Telegraph row
        int tx = x;
        string[] tLabels = { "STOP", "SLOW", "HALF", "FULL" };
        for (int i = 0; i < 4; i++)
            tx = DrawBtn(dc, 35 + i, tx, y, 25, tLabels[i], eng.TelegraphIdx == i, $"tel:{i}");
        y += 34;

        Txt.Draw(dc, x, y, I18n.T("TARGET AIS & ANTI-TUBRUKAN ARPA", "AIS TARGETS & ARPA ANTI-COLLISION"), p.Gold, 11, Txt.Bold); y += 20;

        for (int i = 0; i < eng.Vessels.Count; i++)
        {
            var v = eng.Vessels[i];
            var sol = eng.SolveArpa(v);
            bool sel = i == eng.SelectedIdx;
            var rr = new Rect(x, y, w, 62);
            dc.FillRoundRect(rr, 9, sel ? p.AccentSoft : p.Surface);
            dc.StrokeRoundRect(rr, 9, sol.Danger ? p.Danger : (sel ? p.Accent : p.LineSoft), 1);
            Txt.Draw(dc, rr.X + 10, rr.Y + 6, v.Name, sol.Danger ? p.Danger : p.Ink, 12, Txt.Bold);
            Txt.DrawRight(dc, rr.Right - 10, rr.Y + 7, $"CPA {sol.CpaNm:F2}NM", sol.Danger ? p.Danger : p.Emerald, 10, Txt.Mono);
            Txt.Draw(dc, rr.X + 10, rr.Y + 24, $"BRG {sol.BearingDeg:000}° · RNG {sol.RangeNm:F1}NM · TCPA {sol.TcpaMin:F0}m", p.Ink2, 10, Txt.Mono);
            Txt.Draw(dc, rr.X + 10, rr.Y + 41, I18n.T(sol.ColregId, sol.ColregEn), sol.Danger ? p.Gold : p.Ink3, 10, Txt.Bold);
            _hits.Add((50 + i, rr, $"sel:{i}"));
            y += 68;
        }

        // Bottom actions
        int bw = (w - 8) / 2;
        var rstBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(rstBtn, 9, p.Surface); dc.StrokeRoundRect(rstBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, rstBtn, I18n.T("Reset Posisi", "Reset"), p.Ink2, 12, Txt.Bold);
        _hits.Add((70, rstBtn, "reset"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.AccentSoft); dc.StrokeRoundRect(expBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor .CSV", "Export .CSV"), p.Accent, 12, Txt.Bold);
        _hits.Add((71, expBtn, "csv"));
    }

    void RenderGyroTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_gyroBmp == null || _gW != cw || _gH != ch || _gVer != eng.StateVersion || _gDark != _app.Dark)
        {
            _gyroBmp?.Dispose();
            _gyroBmp = BridgeArt.RenderGyroAndTide(eng, cw, ch, _app.Dark);
            _gW = cw; _gH = ch; _gVer = eng.StateVersion; _gDark = _app.Dark;
        }
        dc.DrawImage(_gyroBmp, card.X + 8, card.Y + 8);
    }

    void RenderAisTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("TABEL PELACAKAN AIS, ARPA CPA/TCPA & ATURAN COLREG", "AIS TRACKING, ARPA CPA/TCPA & COLREGs TABLE"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");
        y += 38;
        Txt.Draw(dc, x, y, "MMSI       VESSEL           BRG    RNG    COG   SOG    CPA     TCPA   COLREG STATUS", p.Ink3, 11, Txt.Mono); y += 22;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);
        foreach (var v in eng.Vessels)
        {
            var s = eng.SolveArpa(v);
            string st = I18n.T(s.ColregId, s.ColregEn);
            string row = $"{v.Mmsi,-10} {v.Name,-16} {s.BearingDeg,4:000}° {s.RangeNm,5:F1}  {v.CourseDeg,4:000}° {v.SpeedKts,4:F1}kt {s.CpaNm,5:F2}NM {s.TcpaMin,5:F1}m {st}";
            Txt.Draw(dc, x, y, row, s.Danger ? p.Danger : p.Ink2, 11, Txt.Mono);
            y += 32;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return x + w + 5;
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
            else if (a == "step") { _app.Engine.StepSimulation(2.0); _app.ShowToast($"Sim T+{_app.Engine.SimMinutes:F0} min · HDG {_app.Engine.OwnHeadingDeg:000}°"); }
            else if (a == "rud:-10") _app.Engine.AdjustRudder(-10);
            else if (a == "rud:+10") _app.Engine.AdjustRudder(10);
            else if (a == "rud:0") { _app.Engine.RudderDeg = 0; _app.Engine.AdjustRudder(0); }
            else if (a.StartsWith("tel:")) _app.Engine.SetTelegraph(int.Parse(a[4..]));
            else if (a.StartsWith("sel:")) _app.Engine.SelectedIdx = int.Parse(a[4..]);
            else if (a == "reset") { _app.Engine.ResetScenario(); _app.ShowToast(I18n.T("Skenario Selat Sunda direset", "Sunda Strait reset")); }
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
