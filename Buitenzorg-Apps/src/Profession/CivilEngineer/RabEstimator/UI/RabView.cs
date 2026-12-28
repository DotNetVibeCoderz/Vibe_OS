using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using RabEstimator.Core;

namespace RabEstimator.UI;

public sealed class RabView : Control
{
    readonly RabApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _scBmp;
    int _sW, _sH, _sVer = -1;
    bool _sDark;

    public RabView(RabApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "RB", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "RabEstimator", p.Ink, 15, Txt.Bold);
        x += Txt.Width("RabEstimator", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("BoQ & AHSP", "BoQ & AHSP"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Kurva-S & Biaya", "S-Curve & Split"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Rekap SQLite", "SQLite Summary"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor RAB", "Export CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderBoqTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderSCurveTab(dc, body, p);
        else RenderSummaryTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.ProjectTitle} · TOTAL {RabEngine.FmtM(eng.GrandTotalRp())} ({RabEngine.FmtM(eng.CostPerM2Rp())}/m²) · PPN 11% · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderBoqTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 308, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int lx = leftRect.X + 14, ly = leftRect.Y + 12;
        Txt.Draw(dc, lx, ly, I18n.T($"RENCANA ANGGARAN BIAYA (AHSP PUPR) — {eng.ProjectTitle}", $"BILL OF QUANTITIES (AHSP) — {eng.ProjectTitle}"), p.Accent, 12, Txt.Bold);
        ly += 26;
        Txt.Draw(dc, lx, ly, "KODE  ITEM PEKERJAAN             VOL      SAT  HARGA SAT    SUBTOTAL     BOBOT", p.Ink3, 10, Txt.Mono); ly += 18;
        dc.Line(leftRect.X + 10, ly - 2, leftRect.Right - 10, ly - 2, p.Line);

        double direct = Math.Max(1.0, eng.DirectCostRp());
        for (int i = 0; i < eng.Items.Count; i++)
        {
            var it = eng.Items[i];
            bool sel = i == eng.SelectedIdx;
            var rr = new Rect(leftRect.X + 10, ly + 2, leftRect.Width - 20, 46);
            dc.FillRoundRect(rr, 8, sel ? p.AccentSoft : (i % 2 == 0 ? p.Surface : p.Panel));
            if (sel) dc.StrokeRoundRect(rr, 8, p.Accent, 1);

            string nm = I18n.T(it.NameId, it.NameEn);
            if (nm.Length > 25) nm = nm[..25];
            double wt = it.SubtotalRp / direct * 100.0;
            string row = $"{it.Code,-5} {nm,-26} {it.Volume,6:F0}  {it.Unit,-3}  {it.UnitPriceRp / 1000,6:F0}k    {RabEngine.FmtM(it.SubtotalRp),-11} {wt,4:F1}%";
            Txt.Draw(dc, rr.X + 8, rr.Y + 15, row, p.Ink, 11, Txt.Mono);
            _hits.Add((40 + i, rr, $"sel:{i}"));
            ly += 50;
        }

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("REKAPITULASI NILAI PROYEK", "PROJECT COST SUMMARY"), p.Accent, 11, Txt.Bold); y += 22;
        DrawKpi(dc, x, y, w, 52, I18n.T("Total RAB + Overhead 10% + PPN 11%", "Grand Total (incl. Overhead & 11% VAT)"), RabEngine.FmtM(eng.GrandTotalRp()), p.Accent); y += 58;
        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Biaya per m²", "Cost per m²"), $"{RabEngine.FmtM(eng.CostPerM2Rp())}/m²", p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, "PPN 11%", RabEngine.FmtM(eng.VatRp()), p.Cyan);
        y += 58;

        if (eng.SelectedIdx < eng.Items.Count)
        {
            var sc = eng.Items[eng.SelectedIdx];
            Txt.Draw(dc, x, y, I18n.T($"KOEFISIEN AHSP: {sc.NameId}", $"AHSP BREAKDOWN: {sc.NameEn}"), p.Gold, 11, Txt.Bold); y += 22;
            DrawStepper(dc, x, y, w, I18n.T($"Volume ({sc.Unit})", $"Quantity ({sc.Unit})"), $"{sc.Volume:F0} {sc.Unit}", 60, "vol:-1", "vol:+1"); y += 36;
            Txt.Draw(dc, x, y, $"Bahan / Material : Rp {sc.MaterialUnitRp:N0}/{sc.Unit}", p.Ink2, 11, Txt.Mono); y += 22;
            Txt.Draw(dc, x, y, $"Upah / Labor     : Rp {sc.LaborUnitRp:N0}/{sc.Unit}", p.Ink2, 11, Txt.Mono); y += 22;
            Txt.Draw(dc, x, y, $"Alat / Equipment : Rp {sc.EquipUnitRp:N0}/{sc.Unit}", p.Ink2, 11, Txt.Mono); y += 22;
            Txt.Draw(dc, x, y, $"Jadwal / Sched   : Week {sc.StartWeek}–{sc.EndWeek} ({sc.ActualPct:F0}%)", p.Accent, 11, Txt.Mono);
        }

        int bw = (w - 8) / 2;
        var dbBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dbBtn, 9, p.Surface); dc.StrokeRoundRect(dbBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, dbBtn, "Simpan SQLite", p.Ink, 11, Txt.Bold);
        _hits.Add((70, dbBtn, "db"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("BoQ .CSV", "BoQ .CSV"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, expBtn, "csv"));
    }

    void RenderSCurveTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_scBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion || _sDark != _app.Dark)
        {
            _scBmp?.Dispose();
            _scBmp = RabArt.RenderSCurve(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion; _sDark = _app.Dark;
        }
        dc.DrawImage(_scBmp, card.X + 8, card.Y + 8);
    }

    void RenderSummaryTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 18;
        Txt.Draw(dc, x, y, I18n.T("REKAPITULASI ANGGARAN & DATABASE SQLITE 3 (RAB_AHSP.DB)", "BUDGET SUMMARY & SQLITE 3 DATABASE (RAB_AHSP.DB)"), p.Accent, 13, Txt.Bold); y += 36;
        Txt.Draw(dc, x, y, $"Proyek / Project     : {eng.ProjectTitle}", p.Ink, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Biaya Langsung       : {RabEngine.FmtM(eng.DirectCostRp())}  (Bahan {RabEngine.FmtM(eng.MaterialTotalRp())}, Upah {RabEngine.FmtM(eng.LaborTotalRp())})", p.Ink2, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Overhead 10% + PPN11 : {RabEngine.FmtM(eng.OverheadRp())} + {RabEngine.FmtM(eng.VatRp())}", p.Ink2, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Grand Total RAB      : {RabEngine.FmtM(eng.GrandTotalRp())}  ({RabEngine.FmtM(eng.CostPerM2Rp())}/m²)", p.Accent, 13, Txt.Bold); y += 30;
        Txt.Draw(dc, x, y, $"SQLite 3 DB Path     : {eng.DbPath}", p.Gold, 12, Txt.Mono); y += 40;
        DrawBtn(dc, 80, x, y, 32, I18n.T("Ekspor RAB Lengkap (.CSV)", "Export Complete BoQ (.CSV)"), true, "csv");
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 24, val, col, 13, Txt.Bold);
    }

    void DrawStepper(DrawingContext dc, int x, int y, int w, string lbl, string val, int idBase, string decArg, string incArg)
    {
        var p = _app.P;
        Txt.Draw(dc, x, y + 5, lbl, p.Ink2, 11, Txt.Reg);
        var bInc = new Rect(x + w - 26, y, 26, 25);
        var bDec = new Rect(x + w - 116, y, 26, 25);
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
            else if (a.StartsWith("sel:")) _app.Engine.SelectedIdx = int.Parse(a[4..]);
            else if (a == "vol:-1") _app.Engine.AdjustVolume(_app.Engine.SelectedIdx, -1);
            else if (a == "vol:+1") _app.Engine.AdjustVolume(_app.Engine.SelectedIdx, 1);
            else if (a == "db") { string f = _app.Engine.SaveSqlite(); _app.ShowToast("SQLite: " + System.IO.Path.GetFileName(f)); }
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
