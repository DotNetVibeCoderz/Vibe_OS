using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using SonarSimulator.Core;

namespace SonarSimulator.UI;

public sealed class SonarView : Control
{
    readonly SonarApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _ppiBmp, _svpBmp;
    int _pW, _pH, _pVer = -1, _sW, _sH, _sVer = -1;
    bool _pDark, _sDark;

    public SonarView(SonarApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "SN", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "SonarSimulator", p.Ink, 15, Txt.Bold);
        x += Txt.Width("SonarSimulator", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("PPI & LOFAR", "PPI & LOFAR"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Termoklin SVP", "Thermocline"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Log Kontak TMA", "TMA Contacts"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, "PING!", true, "ping");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderScopeTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderSvpTab(dc, body, p);
        else RenderLogTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"OWN SHIP: HDG {eng.OwnCourseDeg:000}° · {eng.OwnSpeedKts:F0} KTS · DEPTH {eng.OwnDepthM:F0}m · SVP0 {eng.SoundVelocityAtDepth(10):F1} m/s · PING #{eng.PingCount}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderScopeTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 304, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        if (_ppiBmp == null || _pW != cw || _pH != ch || _pVer != eng.StateVersion || _pDark != _app.Dark)
        {
            _ppiBmp?.Dispose();
            _ppiBmp = SonarArt.RenderPpiAndLofar(eng, cw, ch, _app.Dark);
            _pW = cw; _pH = ch; _pVer = eng.StateVersion; _pDark = _app.Dark;
        }
        dc.DrawImage(_ppiBmp, leftRect.X + 8, leftRect.Y + 8);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("KONTAK SONAR & ANALISIS TMA", "SONAR CONTACTS & TMA"), p.Accent, 11, Txt.Bold); y += 22;

        // Mode toggle Active vs Passive
        int mx = x;
        mx = DrawBtn(dc, 40, mx, y, 25, I18n.T("Aktif (Ping)", "Active Ping"), eng.ActiveMode, "mode:active");
        DrawBtn(dc, 41, mx, y, 25, I18n.T("Pasif (Senyap)", "Passive Stealth"), !eng.ActiveMode, "mode:passive");
        y += 34;

        for (int i = 0; i < eng.Contacts.Count; i++)
        {
            var c = eng.Contacts[i];
            bool sel = i == eng.SelectedIdx;
            var rr = new Rect(x, y, w, 54);
            dc.FillRoundRect(rr, 9, sel ? p.AccentSoft : p.Surface);
            dc.StrokeRoundRect(rr, 9, sel ? p.Accent : p.LineSoft, 1);
            int cc = c.Hostile ? p.Danger : (c.Classification == "Biological" ? p.Cyan : p.Gold);
            Txt.Draw(dc, rr.X + 10, rr.Y + 6, $"{c.TrackId} · {c.Classification}", cc, 12, Txt.Bold);
            Txt.DrawRight(dc, rr.Right - 10, rr.Y + 7, $"SNR {c.SnrDb:F1} dB", p.Accent, 10, Txt.Mono);
            Txt.Draw(dc, rr.X + 10, rr.Y + 26, $"BRG {c.BearingDeg:000}° · RNG {c.RangeNm:F1}NM · D {c.DepthM:F0}m", p.Ink2, 10, Txt.Mono);
            _hits.Add((50 + i, rr, $"sel:{i}"));
            y += 60;
        }

        // Selected Contact TMA Readout
        if (eng.SelectedIdx < eng.Contacts.Count)
        {
            var sc = eng.Contacts[eng.SelectedIdx];
            var (cpa, tcpa) = eng.ComputeTma(sc);
            var tmaBox = new Rect(x, side.Bottom - 106, w, 52);
            dc.FillRoundRect(tmaBox, 9, p.Surface); dc.StrokeRoundRect(tmaBox, 9, p.Gold, 1);
            Txt.Draw(dc, tmaBox.X + 10, tmaBox.Y + 6, $"TMA {sc.TrackId} · {sc.BaseFreqHz:F0} Hz · {sc.SpeedKts:F1} kts", p.Gold, 10, Txt.Bold);
            Txt.Draw(dc, tmaBox.X + 10, tmaBox.Y + 25, $"CPA: {cpa:F2} NM   ·   TCPA: {tcpa:F1} min", p.Ink, 12, Txt.Mono);
        }

        var expBtn = new Rect(x, side.Bottom - 44, w, 32);
        dc.FillRoundRect(expBtn, 9, p.AccentSoft); dc.StrokeRoundRect(expBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor Log Kontak .CSV", "Export Contact Log .CSV"), p.Accent, 12, Txt.Bold);
        _hits.Add((70, expBtn, "csv"));
    }

    void RenderSvpTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_svpBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion || _sDark != _app.Dark)
        {
            _svpBmp?.Dispose();
            _svpBmp = SonarArt.RenderThermoclineSvp(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion; _sDark = _app.Dark;
        }
        dc.DrawImage(_svpBmp, card.X + 8, card.Y + 8);
    }

    void RenderLogTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("TABEL KLASIFIKASI KONTAK & TARGET MOTION ANALYSIS (TMA)", "CONTACT CLASSIFICATION & TARGET MOTION ANALYSIS (TMA)"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");
        y += 38;
        Txt.Draw(dc, x, y, "ID    CLASS       BRG     RNG(NM)  DEPTH   CRS    SPD    FREQ    SNR     CPA      TCPA", p.Ink3, 11, Txt.Mono); y += 22;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);
        foreach (var c in eng.Contacts)
        {
            var (cpa, tcpa) = eng.ComputeTma(c);
            string row = $"{c.TrackId,-5} {c.Classification,-11} {c.BearingDeg,5:000}°  {c.RangeNm,6:F2}   {c.DepthM,4:F0}m   {c.CourseDeg,3:000}°  {c.SpeedKts,4:F1}kt {c.BaseFreqHz,4:F0}Hz  {c.SnrDb,4:F1}dB  {cpa,5:F2}NM  {tcpa,5:F1}m";
            Txt.Draw(dc, x, y, row, c.Hostile ? p.Danger : p.Ink2, 11, Txt.Mono);
            y += 30;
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
            else if (a == "ping") { _app.Engine.SendPing(); _app.ShowToast($"Sonar Ping #{_app.Engine.PingCount} · Sweep {_app.Engine.SweepDeg:000}°"); }
            else if (a == "mode:active") { _app.Engine.ActiveMode = true; _app.Engine.SendPing(); }
            else if (a == "mode:passive") { _app.Engine.ActiveMode = false; _app.Engine.SendPing(); }
            else if (a.StartsWith("sel:")) _app.Engine.SelectedIdx = int.Parse(a[4..]);
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
