using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using SunPathStudio.Core;

namespace SunPathStudio.UI;

public sealed class SunView : Control
{
    readonly SunApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _sunBmp, _irrBmp;
    int _sW, _sH, _sVer = -1, _iW, _iH, _iVer = -1;
    bool _sDark, _iDark;

    public SunView(SunApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "SP", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "SunPathStudio", p.Ink, 15, Txt.Bold);
        x += Txt.Width("SunPathStudio", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Lintasan & Bayangan", "Sun-Path & Shadow"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Radiasi Fasad", "Facade Irradiance"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Tabel Ephemeris", "Ephemeris Table"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderSunTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderIrrTab(dc, body, p);
        else RenderTableTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine; var cur = eng.CurrentSolar();
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.CurrentSite.Name} ({eng.CurrentSite.LatDeg:F2}°, {eng.CurrentSite.LonDeg:F2}°) · M{eng.Month:00} {eng.SolarHour:00.0}h · ALT {cur.AltDeg:F1}° · AZ {cur.AzDeg:F0}° · GHI {cur.GhiWm2:F0} W/m²", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderSunTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 304, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int sx = leftRect.X + 12, sy = leftRect.Y + 10;
        for (int i = 0; i < eng.Sites.Length; i++)
            sx = DrawBtn(dc, 30 + i, sx, sy, 25, eng.Sites[i].Name, eng.SiteIdx == i, $"site:{i}");

        int cw = leftRect.Width - 16, ch = leftRect.Height - 52;
        if (_sunBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion || _sDark != _app.Dark)
        {
            _sunBmp?.Dispose();
            _sunBmp = SunArt.RenderSunAndShadow(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion; _sDark = _app.Dark;
        }
        dc.DrawImage(_sunBmp, leftRect.X + 8, leftRect.Y + 42);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        var cur = eng.CurrentSolar();
        Txt.Draw(dc, x, y, I18n.T("ANALISA PENCAHAYAAN & BAYANGAN", "DAYLIGHTING & SHADOW METRICS"), p.Accent, 11, Txt.Bold); y += 22;

        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Sudut Elevasi", "Solar Altitude"), $"{cur.AltDeg:F1}°", p.Accent);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Sudut Azimuth", "Solar Azimuth"), $"{cur.AzDeg:F0}°", p.Cyan);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Radiasi GHI", "Irradiance GHI"), $"{cur.GhiWm2:F0} W/m²", p.Accent);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Panjang Bayangan", "Shadow Length"), $"{cur.ShadowLenM:F1} m", p.Ink);
        y += 54;
        DrawKpi(dc, x, y, w, 48, I18n.T("Efisiensi Peneduh Tritisan (Overhang)", "Roof Overhang Shading Efficiency"), $"{cur.OverhangShadePct:F0}% (Overhang {eng.OverhangM:F1}m)", p.Emerald);
        y += 62;

        string[] mNames = { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };
        DrawStepper(dc, x, y, w, I18n.T("Bulan (Solstis)", "Month (Season)"), $"{mNames[eng.Month - 1]} 21", 50, "m:-1", "m:+1"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Jam Surya", "Solar Time"), $"{(int)eng.SolarHour:00}:{(int)((eng.SolarHour % 1) * 60):00}", 52, "h:-0.5", "h:+0.5"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Tinggi Bangunan", "Building Height"), $"{eng.BldgHeightM:F0} m", 54, "bh:-2", "bh:+2"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Lebar Tritisan", "Overhang Depth"), $"{eng.OverhangM:F1} m", 56, "oh:-0.2", "oh:+0.2");

        var expBtn = new Rect(x, side.Bottom - 44, w, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor Tabel Ephemeris .CSV", "Export Ephemeris .CSV"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((70, expBtn, "csv"));
    }

    void RenderIrrTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_irrBmp == null || _iW != cw || _iH != ch || _iVer != eng.StateVersion || _iDark != _app.Dark)
        {
            _irrBmp?.Dispose();
            _irrBmp = SunArt.RenderIrradianceChart(eng, cw, ch, _app.Dark);
            _iW = cw; _iH = ch; _iVer = eng.StateVersion; _iDark = _app.Dark;
        }
        dc.DrawImage(_irrBmp, card.X + 8, card.Y + 8);
    }

    void RenderTableTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T($"TABEL EPHEMERIS SURYA HARIAN — {eng.CurrentSite.Name.ToUpperInvariant()} (BULAN {eng.Month:00})", $"HOURLY SOLAR EPHEMERIS — {eng.CurrentSite.Name.ToUpperInvariant()} (MONTH {eng.Month:00})"), p.Accent, 13, Txt.Bold);
        y += 34;
        Txt.Draw(dc, x, y, "HOUR    ALTITUDE   AZIMUTH    GHI (W/m²)   SHADOW (m)   OVERHANG SHADE", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        int doy = SunEngine.DayOfYearForMonth(eng.Month);
        for (int hr = 6; hr <= 18; hr++)
        {
            var sp = eng.ComputeSolar(eng.CurrentSite.LatDeg, doy, hr);
            Txt.Draw(dc, x, y, $"{hr:00}:00   {sp.AltDeg,6:F1}°    {sp.AzDeg,6:F1}°    {sp.GhiWm2,6:F0} W/m²   {sp.ShadowLenM,6:F1} m     {sp.OverhangShadePct,4:F0}%", p.Ink2, 11, Txt.Mono);
            y += 24;
        }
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
        var bDec = new Rect(x + w - 106, y, 26, 25);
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
            else if (a.StartsWith("site:")) _app.Engine.SelectSite(int.Parse(a[5..]));
            else if (a == "m:-1") _app.Engine.AdjustMonth(-1);
            else if (a == "m:+1") _app.Engine.AdjustMonth(1);
            else if (a == "h:-0.5") _app.Engine.AdjustHour(-0.5);
            else if (a == "h:+0.5") _app.Engine.AdjustHour(0.5);
            else if (a == "bh:-2") _app.Engine.AdjustHeight(-2);
            else if (a == "bh:+2") _app.Engine.AdjustHeight(2);
            else if (a == "oh:-0.2") _app.Engine.AdjustOverhang(-0.2);
            else if (a == "oh:+0.2") _app.Engine.AdjustOverhang(0.2);
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
