using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using ApotekDesk.Core;

namespace ApotekDesk.UI;

public sealed class ApotekView : Control
{
    readonly ApotekApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _dBmp;
    int _dW, _dH, _dVer = -1;
    bool _dDark;

    public ApotekView(ApotekApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "Rx", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "ApotekDesk", p.Ink, 15, Txt.Bold);
        x += Txt.Width("ApotekDesk", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Stok FEFO", "FEFO Stock"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Dosis Anak", "Pediatric Dose"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Interaksi Obat", "Interactions"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderFefoTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderPediatricTab(dc, body, p);
        else RenderInteractionTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"APOTEK FEFO · BATCHES {eng.Batches.Count} · NEAR EXP {eng.FefoAlertCount()} · LOW STOCK {eng.LowStockCount()} · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderFefoTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 308, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var left = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(left, 12, p.Panel); dc.StrokeRoundRect(left, 12, p.Line, 1);

        int lx = left.X + 14, ly = left.Y + 12;
        Txt.Draw(dc, lx, ly, I18n.T("INVENTARIS OBAT APOTEK (URUT FEFO — KADALUARSA TERDEKAT)", "PHARMACY BATCH INVENTORY (FEFO SORTED — SOONEST EXPIRY)"), p.Accent, 11, Txt.Bold); ly += 24;
        Txt.Draw(dc, lx, ly, "BATCH    NAMA OBAT                 RAK     STOK   SISA   STATUS", p.Ink3, 10, Txt.Mono); ly += 18;
        dc.Line(left.X + 10, ly - 2, left.Right - 10, ly - 2, p.Line);

        for (int i = 0; i < eng.Batches.Count; i++)
        {
            var bt = eng.Batches[i]; bool sel = i == eng.SelectedBatchIdx;
            var rr = new Rect(left.X + 10, ly + 2, left.Width - 20, 44);
            dc.FillRoundRect(rr, 8, sel ? p.AccentSoft : (i % 2 == 0 ? p.Surface : p.Panel));
            if (sel) dc.StrokeRoundRect(rr, 8, p.Accent, 1);
            int stCol = bt.Status == "FEFO ALERT" ? p.Red : (bt.Status == "LOW STOCK" ? p.Gold : p.Accent);
            string nm = bt.DrugName.Length > 23 ? bt.DrugName[..23] : bt.DrugName;
            string row = $"{bt.BatchNo,-8} {nm,-24} {bt.Rack,-6} {bt.Stock,4} {bt.Form,-3} {bt.DaysToExpiry,3}d";
            Txt.Draw(dc, rr.X + 8, rr.Y + 14, row, p.Ink, 11, Txt.Mono);
            Txt.DrawRight(dc, rr.Right - 10, rr.Y + 14, bt.Status, stCol, 10, Txt.Bold);
            _hits.Add((40 + i, rr, $"bat:{i}"));
            ly += 48;
        }

        var side = new Rect(left.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int sx = side.X + 14, sy = side.Y + 12, sw = side.Width - 28, kw = (sw - 8) / 2;

        Txt.Draw(dc, sx, sy, I18n.T("PERINGATAN FEFO & KALKULATOR", "FEFO ALERTS & QUICK DOSE"), p.Accent, 11, Txt.Bold); sy += 22;
        DrawKpi(dc, sx, sy, kw, 50, I18n.T("Kadaluarsa <=60h", "Near Exp <=60d"), $"{eng.FefoAlertCount()} Batch", eng.FefoAlertCount() > 0 ? p.Red : p.Accent);
        DrawKpi(dc, sx + kw + 8, sy, kw, 50, I18n.T("Stok Menipis", "Low Stock"), $"{eng.LowStockCount()} Item", p.Gold);
        sy += 60;

        var cur = eng.Batches[eng.SelectedBatchIdx];
        Txt.Draw(dc, sx, sy, $"{cur.DrugName}", p.Ink, 13, Txt.Bold); sy += 20;
        Txt.Draw(dc, sx, sy, $"Batch {cur.BatchNo} · Exp {cur.ExpiryDate} ({cur.DaysToExpiry}d)", cur.DaysToExpiry <= 60 ? p.Red : p.Ink2, 11, Txt.Mono); sy += 22;
        Txt.Draw(dc, sx, sy, $"Rak: {cur.Rack} · Stok: {cur.Stock} {cur.Form} (Min {cur.MinStock})", p.Ink2, 11, Txt.Mono); sy += 26;

        int bw = (sw - 8) / 2;
        var dBtn = new Rect(sx, sy, bw, 30);
        dc.FillRoundRect(dBtn, 8, p.Surface); dc.StrokeRoundRect(dBtn, 8, p.Gold, 1);
        Txt.DrawCenter(dc, dBtn, I18n.T("Serahkan (-1)", "Dispense (-1)"), p.Gold, 11, Txt.Bold);
        _hits.Add((60, dBtn, "stk:-1"));

        var rBtn = new Rect(sx + bw + 8, sy, bw, 30);
        dc.FillRoundRect(rBtn, 8, p.Surface); dc.StrokeRoundRect(rBtn, 8, p.Accent, 1);
        Txt.DrawCenter(dc, rBtn, I18n.T("Restok (+10)", "Restock (+10)"), p.Accent, 11, Txt.Bold);
        _hits.Add((61, rBtn, "stk:+10"));
        sy += 44;

        var (sMg, sMl, _, _) = eng.CalcPediatricDose();
        var pedBox = new Rect(sx, sy, sw, 92);
        dc.FillRoundRect(pedBox, 9, p.Surface); dc.StrokeRoundRect(pedBox, 9, p.LineSoft, 1);
        Txt.Draw(dc, sx + 10, sy + 8, I18n.T("CEK DOSIS ANAK CEPAT:", "QUICK PEDIATRIC DOSE:"), p.Cyan, 10, Txt.Bold);
        Txt.Draw(dc, sx + 10, sy + 26, $"{eng.PedDrugs[eng.SelectedPedIdx].Name}", p.Ink, 11, Txt.Bold);
        Txt.Draw(dc, sx + 10, sy + 46, $"BB {eng.ChildWeightKg:F0} kg -> {sMg:F0} mg ({sMl:F1} mL)", p.Accent, 12, Txt.Mono);
        Txt.Draw(dc, sx + 10, sy + 68, I18n.T("Buka tab 'Dosis Anak' untuk spuit", "Open 'Pediatric Dose' for syringe"), p.Ink3, 10, Txt.Reg);

        var dbBtn = new Rect(sx, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dbBtn, 9, p.Surface); dc.StrokeRoundRect(dbBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, dbBtn, "Simpan SQLite", p.Ink, 11, Txt.Bold);
        _hits.Add((70, dbBtn, "db"));

        var expBtn = new Rect(sx + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, "FEFO .CSV", p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, expBtn, "csv"));
    }

    void RenderPediatricTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);

        int bx = card.X + 14, by = card.Y + 10;
        for (int i = 0; i < eng.PedDrugs.Count; i++)
            bx = DrawBtn(dc, 80 + i, bx, by, 26, eng.PedDrugs[i].Name.Split(' ')[0], eng.SelectedPedIdx == i, $"ped:{i}");
        bx = DrawBtn(dc, 86, bx + 8, by, 26, "BB -2kg", false, "wt:-2");
        DrawBtn(dc, 87, bx, by, 26, $"BB {eng.ChildWeightKg:F0}kg (+2)", true, "wt:+2");

        int cw = card.Width - 16, ch = card.Height - 54;
        if (_dBmp == null || _dW != cw || _dH != ch || _dVer != eng.StateVersion || _dDark != _app.Dark)
        {
            _dBmp?.Dispose();
            _dBmp = ApotekArt.RenderDoseAndFefo(eng, cw, ch, _app.Dark);
            _dW = cw; _dH = ch; _dVer = eng.StateVersion; _dDark = _app.Dark;
        }
        dc.DrawImage(_dBmp, card.X + 8, card.Y + 46);
    }

    void RenderInteractionTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 16, w = card.Width - 36;
        Txt.Draw(dc, x, y, I18n.T("PEMERIKSA INTERAKSI OBAT KLINIS & DATABASE SQLITE 3 (APOTEK.DB)", "CLINICAL DRUG-DRUG INTERACTION CHECKER & SQLITE 3 (APOTEK.DB)"), p.Accent, 12, Txt.Bold); y += 32;

        for (int i = 0; i < eng.Interactions.Count; i++)
        {
            var ix = eng.Interactions[i];
            int col = ix.Severity == "MAJOR" ? p.Red : (ix.Severity == "MODERATE" ? p.Gold : p.Accent);
            var rr = new Rect(x, y, w, 68);
            dc.FillRoundRect(rr, 9, p.Surface); dc.StrokeRoundRect(rr, 9, col, 1);
            Txt.Draw(dc, x + 12, y + 10, $"{ix.DrugA}  +  {ix.DrugB}", p.Ink, 13, Txt.Bold);
            Txt.DrawRight(dc, x + w - 12, y + 10, ix.Severity, col, 11, Txt.Bold);
            Txt.Draw(dc, x + 12, y + 36, I18n.T(ix.EffectId, ix.EffectEn), p.Ink2, 11, Txt.Reg);
            y += 76;
        }
        Txt.Draw(dc, x, card.Bottom - 28, $"SQLite 3 DB: {eng.DbPath}", p.Gold, 11, Txt.Mono);
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 24, val, col, 13, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 18; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Surface : p.Panel));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, active ? Txt.Bold : Txt.Reg);
        _hits.Add((id, r, arg)); return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rx, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 18; var r = new Rect(rx - w, y, w, h);
        dc.FillRoundRect(r, 8, primary ? p.Accent : (_hoverId == id ? p.Surface : p.Panel));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return r.X - 6;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int prev = _hoverId; _hoverId = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { _hoverId = h.Id; break; }
        if (prev != _hoverId) InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            var a = h.Arg;
            if (a.StartsWith("tab:")) _app.ActiveTab = int.Parse(a[4..]);
            else if (a == "theme") _app.ToggleTheme();
            else if (a == "lang") _app.ToggleLang();
            else if (a.StartsWith("bat:")) _app.Engine.SelectedBatchIdx = int.Parse(a[4..]);
            else if (a == "stk:-1") { _app.Engine.AdjustStock(-1); _app.ShowToast("Dispensed -1"); }
            else if (a == "stk:+10") { _app.Engine.AdjustStock(10); _app.ShowToast("Restocked +10"); }
            else if (a.StartsWith("ped:")) { _app.Engine.SelectedPedIdx = int.Parse(a[4..]); _app.Engine.AdjustWeight(0); }
            else if (a == "wt:-2") _app.Engine.AdjustWeight(-2);
            else if (a == "wt:+2") _app.Engine.AdjustWeight(2);
            else if (a == "db") { _app.Engine.SaveSqlite(); _app.ShowToast("Saved APOTEK.DB"); }
            else if (a == "csv") { _app.Engine.ExportCsv(); _app.ShowToast("Exported FEFO .CSV"); }
            InvalidateVisual(); return;
        }
    }
}
