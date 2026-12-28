using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using AtcRadarSim.Core;

namespace AtcRadarSim.UI;

public sealed class AtcView : Control
{
    readonly AtcApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _scopeBmp, _vertBmp;
    int _sW, _sH, _sVer = -1, _vW, _vH, _vVer = -1;
    bool _vDark;

    public AtcView(AtcApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "AT", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "AtcRadarSim", p.Ink, 15, Txt.Bold);
        x += Txt.Width("AtcRadarSim", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Radar TMA", "TMA Radar"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Profil Glide-Slope", "Vertical ILS"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Flight Strips", "Flight Strips"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Sapuan +15d", "Sweep +15s"), true, "step");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderScopeTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderVerticalTab(dc, body, p);
        else RenderStripsTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"WIII APP · TRACKS {eng.Tracks.Count} · STCA {eng.Alerts.Count} · SAFETY {eng.SafetyScore}% · T+{eng.SimSeconds}s · QNH 1009", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderScopeTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 322, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        if (_scopeBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion)
        {
            _scopeBmp?.Dispose();
            _scopeBmp = AtcArt.RenderRadarScope(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion;
        }
        dc.DrawImage(_scopeBmp, leftRect.X + 8, leftRect.Y + 8);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("FLIGHT STRIPS (PILIH PESAWAT)", "FLIGHT STRIPS (SELECT AIRCRAFT)"), p.Accent, 11, Txt.Bold);
        Txt.DrawRight(dc, side.Right - 14, y, $"SAFE {eng.SafetyScore}%", eng.SafetyScore >= 90 ? p.Accent : p.Danger, 11, Txt.Mono);
        y += 20;

        for (int i = 0; i < eng.Tracks.Count; i++)
        {
            var ac = eng.Tracks[i];
            bool sel = i == eng.SelectedIdx;
            var rr = new Rect(x, y, w, 40);
            dc.FillRoundRect(rr, 8, sel ? p.AccentSoft : p.Surface);
            dc.StrokeRoundRect(rr, 8, sel ? p.Accent : p.LineSoft, 1);
            int pc = ac.Phase == "ILS" ? p.Accent : (ac.Phase == "DEP" ? p.Cyan : p.Gold);
            Txt.Draw(dc, rr.X + 9, rr.Y + 5, $"{ac.Callsign} ({ac.TypeCode})", p.Ink, 11, Txt.Bold);
            Txt.DrawRight(dc, rr.Right - 9, rr.Y + 5, ac.Phase, pc, 10, Txt.Mono);
            Txt.Draw(dc, rr.X + 9, rr.Y + 21, $"H {ac.HeadingDeg:000}->{ac.TargetHeadingDeg:000} · A {ac.AltFt:F0}ft · {ac.SpeedKts:F0}kt", p.Ink2, 10, Txt.Mono);
            _hits.Add((50 + i, rr, $"sel:{i}"));
            y += 45;
        }

        // Clearance Controls for Selected Aircraft
        if (eng.SelectedIdx < eng.Tracks.Count)
        {
            var sc = eng.Tracks[eng.SelectedIdx];
            y += 4;
            Txt.Draw(dc, x, y, I18n.T($"INSTRUKSI ATC: {sc.Callsign}", $"ATC CLEARANCE: {sc.Callsign}"), p.Gold, 11, Txt.Bold);
            y += 20;

            int cx1 = x;
            cx1 = DrawBtn(dc, 70, cx1, y, 26, "HDG -15°", false, "hdg:-15");
            cx1 = DrawBtn(dc, 71, cx1, y, 26, "HDG +15°", false, "hdg:+15");
            DrawBtn(dc, 72, cx1, y, 26, "ILS 25L", sc.Phase == "ILS", "ils");
            y += 32;

            int cx2 = x;
            cx2 = DrawBtn(dc, 73, cx2, y, 26, "ALT -1k", false, "alt:-1000");
            cx2 = DrawBtn(dc, 74, cx2, y, 26, "ALT +1k", false, "alt:+1000");
            cx2 = DrawBtn(dc, 75, cx2, y, 26, "-20kt", false, "spd:-20");
            DrawBtn(dc, 76, cx2, y, 26, "+20kt", false, "spd:+20");
        }

        int bw = (w - 8) / 2;
        var rstBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(rstBtn, 9, p.Surface); dc.StrokeRoundRect(rstBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, rstBtn, I18n.T("Reset Sektor", "Reset Sector"), p.Ink2, 12, Txt.Bold);
        _hits.Add((80, rstBtn, "reset"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.AccentSoft); dc.StrokeRoundRect(expBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor .CSV", "Export .CSV"), p.Accent, 12, Txt.Bold);
        _hits.Add((81, expBtn, "csv"));
    }

    void RenderVerticalTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_vertBmp == null || _vW != cw || _vH != ch || _vVer != eng.StateVersion || _vDark != _app.Dark)
        {
            _vertBmp?.Dispose();
            _vertBmp = AtcArt.RenderVerticalProfile(eng, cw, ch, _app.Dark);
            _vW = cw; _vH = ch; _vVer = eng.StateVersion; _vDark = _app.Dark;
        }
        dc.DrawImage(_vertBmp, card.X + 8, card.Y + 8);
    }

    void RenderStripsTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("PAPAN FLIGHT STRIP & LOG KOMUNIKASI RADIO ATC", "FLIGHT STRIP BOARD & ATC CLEARANCE LOG"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 90, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");
        y += 36;
        Txt.Draw(dc, x, y, "CALLSIGN  TYPE  SQWK  PHASE  DIST   HDG->CMD    ALT->CMD       SPD   WEATHER", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        foreach (var ac in eng.Tracks)
        {
            bool st = eng.IsInsideStorm(ac);
            string row = $"{ac.Callsign,-9} {ac.TypeCode,-5} {ac.Squawk,-5} {ac.Phase,-6} {eng.DistanceToRunwayNm(ac),4:F1}NM {ac.HeadingDeg,3:000}->{ac.TargetHeadingDeg:000}°   {ac.AltFt,5:F0}->{ac.TargetAltFt,5:F0}ft  {ac.SpeedKts,3:F0}kt {(st ? "STORM!" : "CLEAR")}";
            Txt.Draw(dc, x, y, row, st ? p.Danger : p.Ink2, 11, Txt.Mono);
            y += 26;
        }
        y += 14;
        Txt.Draw(dc, x, y, I18n.T("RIWAYAT INSTRUKSI RADIO TERAKHIR:", "RECENT ATC CLEARANCES:"), p.Gold, 11, Txt.Bold); y += 20;
        for (int i = 0; i < Math.Min(6, eng.ClearanceLog.Count); i++)
        {
            Txt.Draw(dc, x, y, eng.ClearanceLog[i], p.Ink2, 11, Txt.Mono);
            y += 20;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 14;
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
            else if (a == "step") { _app.Engine.StepRadar(15); _app.ShowToast($"Radar Sweep T+{_app.Engine.SimSeconds}s · Safety {_app.Engine.SafetyScore}%"); }
            else if (a.StartsWith("sel:")) _app.Engine.SelectedIdx = int.Parse(a[4..]);
            else if (a == "hdg:-15") _app.Engine.IssueHeading(_app.Engine.SelectedIdx, -15);
            else if (a == "hdg:+15") _app.Engine.IssueHeading(_app.Engine.SelectedIdx, 15);
            else if (a == "alt:-1000") _app.Engine.IssueAltitude(_app.Engine.SelectedIdx, -1000);
            else if (a == "alt:+1000") _app.Engine.IssueAltitude(_app.Engine.SelectedIdx, 1000);
            else if (a == "spd:-20") _app.Engine.IssueSpeed(_app.Engine.SelectedIdx, -20);
            else if (a == "spd:+20") _app.Engine.IssueSpeed(_app.Engine.SelectedIdx, 20);
            else if (a == "ils") { _app.Engine.DirectIls25L(_app.Engine.SelectedIdx); _app.ShowToast("Cleared ILS RWY 25L"); }
            else if (a == "reset") { _app.Engine.ResetSector(); _app.ShowToast("WIII TMA Reset"); }
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
