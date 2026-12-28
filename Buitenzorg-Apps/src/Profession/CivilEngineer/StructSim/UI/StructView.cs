using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using StructSim.Core;

namespace StructSim.UI;

public sealed class StructView : Control
{
    readonly StructApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _modBmp, _sfdBmp;
    int _mW, _mH, _mVer = -1, _sW, _sH, _sVer = -1;
    bool _mDark, _sDark;

    public StructView(StructApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "ST", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "StructSim", p.Ink, 15, Txt.Bold);
        x += Txt.Width("StructSim", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Model FEM", "FEM Model"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Diagram SFD/BMD", "SFD & BMD"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Gaya Batang", "Member Forces"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderModelTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderSfdTab(dc, body, p);
        else RenderForcesTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"SNI 1727 · L={eng.SpanM:F1}m · Mmax={eng.MaxMomentKnm:F1} kNm · Vmax={eng.MaxShearKn:F1} kN · δ={eng.MaxDeflectMm:F1}mm · SF={eng.SafetyFactor:F2}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderModelTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 310, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int mx = leftRect.X + 12, my = leftRect.Y + 10;
        mx = DrawBtn(dc, 30, mx, my, 25, I18n.T("Truss Pratt 12m", "Pratt Truss"), eng.ModelIdx == 0, "mod:0");
        mx = DrawBtn(dc, 31, mx, my, 25, I18n.T("Balok WF 8m", "WF Beam"), eng.ModelIdx == 1, "mod:1");
        DrawBtn(dc, 32, mx, my, 25, I18n.T("Kantilever 4.5m", "Cantilever"), eng.ModelIdx == 2, "mod:2");

        var badge = new Rect(leftRect.Right - 144, my, 132, 25);
        dc.FillRoundRect(badge, 7, eng.IsSafe ? p.Emerald : p.Danger);
        Txt.DrawCenter(dc, badge, eng.IsSafe ? I18n.T("STRUKTUR AMAN", "SNI SAFE OK") : I18n.T("OVERSTRESS!", "OVERSTRESS!"), p.OnAccent, 11, Txt.Bold);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 52;
        if (_modBmp == null || _mW != cw || _mH != ch || _mVer != eng.StateVersion || _mDark != _app.Dark)
        {
            _modBmp?.Dispose();
            _modBmp = StructArt.RenderStructure(eng, cw, ch, _app.Dark);
            _mW = cw; _mH = ch; _mVer = eng.StateVersion; _mDark = _app.Dark;
        }
        dc.DrawImage(_modBmp, leftRect.X + 8, leftRect.Y + 42);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("HASIL ANALISIS STRUKTUR (SNI)", "STRUCTURAL FEM RESULTS (SNI)"), p.Accent, 11, Txt.Bold); y += 22;
        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Momen Maks (BMD)", "Max Moment"), $"{eng.MaxMomentKnm:F1} kNm", p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Geser Maks (SFD)", "Max Shear"), $"{eng.MaxShearKn:F1} kN", p.Accent);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Lendutan Elastis", "Elastic Deflection"), $"{eng.MaxDeflectMm:F1} mm", eng.MaxDeflectMm <= eng.DeflectLimitMm ? p.Emerald : p.Danger);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Faktor Keamanan", "Safety Factor"), $"{eng.SafetyFactor:F2}x", eng.SafetyFactor >= 1.5 ? p.Emerald : p.Danger);
        y += 54;
        DrawKpi(dc, x, y, w, 46, I18n.T("Tegangan Baja Maks (fy=250 MPa)", "Peak Steel Stress (fy=250 MPa)"), $"{eng.MaxStressMpa:F1} MPa  (Limit L/360 = {eng.DeflectLimitMm:F1} mm)", p.Ink);
        y += 58;

        Txt.Draw(dc, x, y, I18n.T("PEMBEBANAN (1.2 DL + 1.6 LL + P)", "LOAD INPUTS (1.2 DL + 1.6 LL + P)"), p.Gold, 11, Txt.Bold); y += 20;
        DrawStepper(dc, x, y, w, I18n.T("Beban Mati (DL)", "Dead Load (DL)"), $"{eng.DeadLoadKnM:F0} kN/m", 50, "dl:-2", "dl:+2"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Beban Hidup (LL)", "Live Load (LL)"), $"{eng.LiveLoadKnM:F0} kN/m", 52, "ll:-2", "ll:+2"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Beban Terpusat (P)", "Point Load (P)"), $"{eng.PointLoadKn:F0} kN", 54, "p:-10", "p:+10");

        var expBtn = new Rect(x, side.Bottom - 44, w, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor Laporan Struktur .CSV", "Export Structural Report .CSV"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((70, expBtn, "csv"));
    }

    void RenderSfdTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_sfdBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion || _sDark != _app.Dark)
        {
            _sfdBmp?.Dispose();
            _sfdBmp = StructArt.RenderSfdBmd(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion; _sDark = _app.Dark;
        }
        dc.DrawImage(_sfdBmp, card.X + 8, card.Y + 8);
    }

    void RenderForcesTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("TABEL GAYA AKSIAL RANGKA PRATT & RESPON BALOK", "PRATT TRUSS AXIAL MEMBER FORCES & BEAM RESPONSE"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");
        y += 38;
        Txt.Draw(dc, x, y, "MEMBER   NODES    AXIAL FORCE (kN)    MODE            STRESS (MPa)", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        foreach (var tm in eng.TrussMembers)
        {
            double stress = Math.Abs(tm.AxialKn) * 1000.0 / 4200.0;
            string mode = tm.AxialKn < 0 ? "COMPRESSION (-)" : "TENSION (+)    ";
            Txt.Draw(dc, x, y, $"{tm.Id,-8} N{tm.N1}->N{tm.N2}   {tm.AxialKn,+8:F1} kN         {mode}  {stress,6:F1} MPa", tm.AxialKn < 0 ? p.Gold : p.Accent, 11, Txt.Mono);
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
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 12;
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
            else if (a.StartsWith("mod:")) _app.Engine.SelectModel(int.Parse(a[4..]));
            else if (a == "dl:-2") _app.Engine.AdjustDl(-2);
            else if (a == "dl:+2") _app.Engine.AdjustDl(2);
            else if (a == "ll:-2") _app.Engine.AdjustLl(-2);
            else if (a == "ll:+2") _app.Engine.AdjustLl(2);
            else if (a == "p:-10") _app.Engine.AdjustP(-10);
            else if (a == "p:+10") _app.Engine.AdjustP(10);
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
