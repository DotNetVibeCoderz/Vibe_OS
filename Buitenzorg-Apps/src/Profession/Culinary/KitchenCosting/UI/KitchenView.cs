using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Buitenzorg.App;
using Buitenzorg.UI;
using KitchenCosting.Core;

namespace KitchenCosting.UI;

public sealed class KitchenView : Control
{
    readonly DeskView _app;
    readonly List<(Rect Area, Action Click)> _hits = new();
    System.Drawing.Bitmap? _chartBmp;
    int[]? _chartRgb;
    int _chartW, _chartH, _chartVer = -1, _chartTab = -1;
    bool _chartDark, _chartEn;

    public KitchenView(DeskView app) { _app = app; Focusable = true; }

    void Btn(DrawingContext dc, Rect r, string text, Action act, bool active = false, int? customBg = null)
    {
        var P = _app.P;
        int bg = customBg ?? (active ? P.Accent : P.Surface);
        int fg = customBg.HasValue ? 0xFFFFFF : (active ? P.OnAccent : P.Ink);
        dc.FillRoundRect(r, 8, bg);
        if (!active && !customBg.HasValue) dc.StrokeRoundRect(r, 8, P.Line, 1);
        Txt.DrawCenter(dc, r, text, fg, 12, Txt.Bold);
        _hits.Add((r, act));
    }

    void EnsureChart(int tab, int w, int h)
    {
        var k = _app.Engine;
        if (_chartRgb != null && _chartW == w && _chartH == h && _chartVer == k.StateVersion && _chartTab == tab && _chartDark == _app.Dark && _chartEn == I18n.IsEn)
            return;
        _chartBmp?.Dispose();
        _chartBmp = tab == 0
            ? KitchenArt.RenderCostGaugeAndBreakdown(k, w, h, _app.Dark)
            : KitchenArt.RenderMenuEngineeringMatrix(k, w, h, _app.Dark);
        _chartRgb = Pictures2D.ToRgb(_chartBmp, out _chartW, out _chartH);
        _chartVer = k.StateVersion;
        _chartTab = tab;
        _chartDark = _app.Dark;
        _chartEn = I18n.IsEn;
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        var P = _app.P;
        var k = _app.Engine;
        var cur = k.Current;
        int W = Bounds.Width, H = Bounds.Height;
        dc.FillRect(Bounds, P.Bg);

        // Top Navigation Header
        dc.FillRect(new Rect(0, 0, W, 56), P.Panel);
        dc.FillRect(new Rect(0, 55, W, 1), P.Line);
        dc.FillRoundRect(new Rect(14, 12, 32, 32), 8, P.Accent);
        Txt.DrawCenter(dc, new Rect(14, 12, 32, 32), "KC", P.OnAccent, 13, Txt.Bold);
        Txt.Draw(dc, 54, 11, "KitchenCosting", P.Ink, 16, Txt.Bold);
        Txt.Draw(dc, 54, 32, I18n.T("Studio HPP, Rekayasa Menu & KDS", "Culinary HPP, Menu Engineering & KDS"), P.Ink3, 11);

        string[] tabs = {
            I18n.T("Resep & HPP", "Recipes & HPP"),
            I18n.T("Matriks & Stok", "Matrix & Stock"),
            I18n.T($"Antrean KDS ({k.Queue.Count})", $"KDS Queue ({k.Queue.Count})")
        };
        int tx = 290;
        for (int i = 0; i < tabs.Length; i++)
        {
            int idx = i;
            Btn(dc, new Rect(tx, 13, 146, 30), tabs[i], () => { _app.ActiveTab = idx; InvalidateVisual(); }, _app.ActiveTab == i);
            tx += 154;
        }
        Btn(dc, new Rect(W - 188, 13, 52, 30), I18n.IsEn ? "EN" : "ID", () => { _app.ToggleLang(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 128, 13, 114, 30), _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), () => { _app.ToggleTheme(); InvalidateVisual(); });

        // KPI Strip (4 Executive Cards)
        int kpiY = 66, kpiW = (W - 28 - 30) / 4;
        (string lbl, string val, string sub, int col)[] kpis = {
            (I18n.T("HPP / PORSI", "UNIT COST (HPP)"), Kitchen.FormatRp(cur.UnitCost), $"{I18n.T("Jual", "Price")}: {Kitchen.FormatRp(cur.SellingPrice)}", P.Cyan),
            (I18n.T("FOOD COST %", "FOOD COST %"), $"{cur.FoodCostPct:F1}%", I18n.T($"Kelas: {k.MenuMatrixClass(cur)}", $"Class: {k.MenuMatrixClass(cur)}"), cur.FoodCostPct <= 32 ? P.Accent : (cur.FoodCostPct <= 38 ? P.Gold : P.Red)),
            (I18n.T("MARGIN / PORSI", "GROSS MARGIN"), Kitchen.FormatRp(cur.ContributionMargin), $"{I18n.T("Profit/hr", "Profit/d")}: {Kitchen.FormatRp(cur.DailyProfit)}", P.Accent),
            (I18n.T("KAPASITAS STOK", "STOCK CAPACITY"), $"{cur.MaxPortions} " + I18n.T("porsi", "serv"), $"{I18n.T("Stok rendah", "Low stock")}: {k.LowStockCount}", cur.MaxPortions < 15 ? P.Red : P.Gold),
        };
        for (int i = 0; i < 4; i++)
        {
            int kx = 14 + i * (kpiW + 10);
            var kr = new Rect(kx, kpiY, kpiW, 64);
            dc.FillRoundRect(kr, 10, P.Panel);
            dc.StrokeRoundRect(kr, 10, P.Line, 1);
            dc.FillRect(new Rect(kx + 1, kpiY + 8, 3, 48), kpis[i].col);
            Txt.Draw(dc, kx + 14, kpiY + 8, kpis[i].lbl, P.Ink3, 10, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 23, kpis[i].val, kpis[i].col, 17, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 45, kpis[i].sub, P.Ink2, 11);
        }

        int bodyY = 140, bodyH = H - bodyY - 34;
        if (_app.ActiveTab == 0) DrawTabRecipes(dc, 14, bodyY, W - 28, bodyH);
        else if (_app.ActiveTab == 1) DrawTabMatrix(dc, 14, bodyY, W - 28, bodyH);
        else DrawTabKds(dc, 14, bodyY, W - 28, bodyH);

        // Footer Status Bar
        dc.FillRect(new Rect(0, H - 28, W, 28), P.Panel);
        dc.FillRect(new Rect(0, H - 28, W, 1), P.Line);
        Txt.Draw(dc, 14, H - 21, string.IsNullOrEmpty(_app.ToastText)
            ? $"SQLite 3: KITCHEN.DB  ·  {k.Recipes.Count} {I18n.T("Resep", "Recipes")}  ·  {I18n.T("Rata-rata FC", "Avg FC")}: {k.AvgFoodCostPct:F1}%  ·  {I18n.T("Omzet/hr", "Rev/d")}: {Kitchen.FormatRp(k.TotalDailyRevenue)}"
            : _app.ToastText, P.Gold, 11, Txt.Bold);
    }

    void DrawTabRecipes(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var k = _app.Engine;
        var cur = k.Current;

        // Left: Recipe Selector & Ingredient BOM (56%)
        int lw = (int)(w * 0.56);
        dc.FillRoundRect(new Rect(x, y, lw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, lw, h), 10, P.Line, 1);

        // Recipe Selector Chips
        int cx = x + 12;
        for (int i = 0; i < k.Recipes.Count; i++)
        {
            int idx = i;
            var r = k.Recipes[i];
            int cw = (lw - 24 - (k.Recipes.Count - 1) * 6) / k.Recipes.Count;
            Btn(dc, new Rect(cx, y + 10, cw, 28), r.Id + " " + r.Category, () => { k.SelectedRecipeIdx = idx; InvalidateVisual(); }, k.SelectedRecipeIdx == i);
            cx += cw + 6;
        }

        Txt.Draw(dc, x + 14, y + 48, I18n.T(cur.NameId, cur.NameEn), P.Ink, 16, Txt.Bold);
        Txt.Draw(dc, x + 14, y + 70, $"{I18n.T("Skala Batch", "Batch Scale")}: {k.ScalePortions}x   ·   {I18n.T("Total HPP Batch", "Batch HPP")}: {Kitchen.FormatRp((long)cur.UnitCost * k.ScalePortions)}", P.Ink2, 12);

        // Price & Batch Controls
        Btn(dc, new Rect(x + lw - 248, y + 46, 74, 28), "-Rp 2rb", () => { k.UpdateCurrentPrice(cur.SellingPrice - 2000); InvalidateVisual(); });
        Btn(dc, new Rect(x + lw - 168, y + 46, 74, 28), "+Rp 2rb", () => { k.UpdateCurrentPrice(cur.SellingPrice + 2000); InvalidateVisual(); });
        Btn(dc, new Rect(x + lw - 88, y + 46, 76, 28), $"Scale {k.ScalePortions}x", () => { k.ScalePortions = k.ScalePortions switch { 1 => 10, 10 => 25, 25 => 50, _ => 1 }; InvalidateVisual(); }, true);

        // Ingredient BOM Table Header
        int ty = y + 98;
        dc.FillRect(new Rect(x + 12, ty, lw - 24, 24), P.Surface);
        Txt.Draw(dc, x + 18, ty + 5, I18n.T("BAHAN BAKU (BOM)", "INGREDIENT (BOM)"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 208, ty + 5, I18n.T("GRAM", "GRAMS"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 278, ty + 5, I18n.T("YIELD", "YIELD"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 332, ty + 5, I18n.T("BIAYA", "COST"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 422, ty + 5, I18n.T("ATUR GRAM", "ADJUST"), P.Ink3, 10, Txt.Bold);
        ty += 28;

        for (int i = 0; i < cur.Ingredients.Count && ty + 42 < y + h - 46; i++)
        {
            int idx = i;
            var ing = cur.Ingredients[i];
            dc.FillRoundRect(new Rect(x + 12, ty, lw - 24, 38), 6, i % 2 == 0 ? P.Bg : P.Surface);
            Txt.Draw(dc, x + 18, ty + 5, ing.Name, P.Ink, 12, Txt.Bold);
            Txt.Draw(dc, x + 18, ty + 21, $"{Kitchen.FormatRp(ing.PriceKg)}/kg · {I18n.T("Stok", "Stock")} {ing.StockGrams / 1000.0:F1}kg", ing.LowStock ? P.Red : P.Ink3, 10);
            Txt.Draw(dc, x + 208, ty + 11, $"{ing.Grams}g", P.Cyan, 12, Txt.Bold);
            Txt.Draw(dc, x + 278, ty + 11, $"{ing.YieldPct}%", P.Ink2, 12);
            Txt.Draw(dc, x + 332, ty + 11, Kitchen.FormatRp(ing.LineCost), P.Gold, 12, Txt.Bold);
            Btn(dc, new Rect(x + lw - 116, ty + 6, 46, 26), "-10g", () => { k.AdjustIngredientGrams(idx, -10); InvalidateVisual(); });
            Btn(dc, new Rect(x + lw - 64, ty + 6, 46, 26), "+10g", () => { k.AdjustIngredientGrams(idx, +10); InvalidateVisual(); });
            ty += 42;
        }

        // Bottom Quick Actions
        Btn(dc, new Rect(x + 12, y + h - 40, 178, 30), I18n.T("Kirim 2 Porsi ke KDS", "Send 2 Portions to KDS"), () =>
        {
            if (k.Order(2, $"Meja {(k.Serial % 12) + 1:D2}")) _app.ShowToast(I18n.T($"Pesanan #{k.Serial} masuk antrean KDS!", $"Order #{k.Serial} queued to KDS!"));
            else _app.ShowToast(I18n.T("Stok tidak mencukupi!", "Insufficient ingredient stock!"));
            InvalidateVisual();
        }, true);
        Btn(dc, new Rect(x + 198, y + h - 40, 152, 30), I18n.T("Restok +2 kg", "Restock +2 kg"), () =>
        {
            k.RestockCurrentRecipe(2000);
            _app.ShowToast(I18n.T("Stok bahan ditambah +2 kg & disimpan SQLite 3.", "Restocked +2 kg & saved to SQLite 3."));
            InvalidateVisual();
        });
        Btn(dc, new Rect(x + 358, y + h - 40, 146, 30), I18n.T("Ekspor .CSV", "Export .CSV"), () =>
        {
            string p = k.ExportCsv();
            _app.ShowToast("CSV: " + p);
            InvalidateVisual();
        });

        // Right: Skia Food Cost Gauge + Breakdown Chart (44%)
        int rx = x + lw + 12, rw = w - lw - 12;
        dc.FillRoundRect(new Rect(rx, y, rw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(rx, y, rw, h), 10, P.Line, 1);
        EnsureChart(0, rw - 16, h - 16);
        if (_chartRgb != null) dc.Blit(rx + 8, y + 8, _chartW, _chartH, _chartRgb);
    }

    void DrawTabMatrix(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var k = _app.Engine;
        int lw = (int)(w * 0.56);
        dc.FillRoundRect(new Rect(x, y, lw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, lw, h), 10, P.Line, 1);
        EnsureChart(1, lw - 16, h - 16);
        if (_chartRgb != null) dc.Blit(x + 8, y + 8, _chartW, _chartH, _chartRgb);

        // Right: Menu Profitability & Par-Level Stock Audit
        int rx = x + lw + 12, rw = w - lw - 12;
        dc.FillRoundRect(new Rect(rx, y, rw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(rx, y, rw, h), 10, P.Line, 1);
        Txt.Draw(dc, rx + 14, y + 12, I18n.T("RINGKASAN PROFITABILITAS & PAR-LEVEL", "PROFITABILITY & PAR-LEVEL AUDIT"), P.Accent, 12, Txt.Bold);

        int ry = y + 40;
        for (int i = 0; i < k.Recipes.Count && ry + 68 < y + h; i++)
        {
            int idx = i;
            var r = k.Recipes[i];
            string cls = k.MenuMatrixClass(r);
            int badgeCol = cls switch { "STAR" => P.Accent, "PLOWHORSE" => P.Cyan, "PUZZLE" => P.Gold, _ => P.Red };
            var card = new Rect(rx + 12, ry, rw - 24, 62);
            dc.FillRoundRect(card, 8, i == k.SelectedRecipeIdx ? P.AccentSoft : P.Surface);
            dc.StrokeRoundRect(card, 8, i == k.SelectedRecipeIdx ? P.Accent : P.LineSoft, 1);
            Txt.Draw(dc, rx + 22, ry + 8, $"{r.Id} · {I18n.T(r.NameId, r.NameEn)}", P.Ink, 12, Txt.Bold);
            Txt.Draw(dc, rx + 22, ry + 26, $"HPP {Kitchen.FormatRp(r.UnitCost)} · FC {r.FoodCostPct:F1}% · {r.DailySales}/hr", P.Ink2, 11);
            Txt.Draw(dc, rx + 22, ry + 42, $"{I18n.T("Laba/hr", "Profit/d")}: {Kitchen.FormatRp(r.DailyProfit)} · {I18n.T("Kapasitas", "Cap")}: {r.MaxPortions}", P.Gold, 11, Txt.Bold);

            dc.FillRoundRect(new Rect(rx + rw - 102, ry + 10, 78, 22), 6, badgeCol);
            Txt.DrawCenter(dc, new Rect(rx + rw - 102, ry + 10, 78, 22), cls, 0x041210, 10, Txt.Bold);
            _hits.Add((card, () => { k.SelectedRecipeIdx = idx; InvalidateVisual(); }));
            ry += 68;
        }
    }

    void DrawTabKds(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var k = _app.Engine;
        string[] lanes = { I18n.T("1. ANTREAN MASUK", "1. NEW ORDERS"), I18n.T("2. SEDANG DIMASAK", "2. COOKING"), I18n.T("3. SIAP DISAJIKAN", "3. READY TO SERVE") };
        int[] laneCols = { P.Cyan, P.Gold, P.Accent };
        int colW = (w - 24) / 3;

        for (int stage = 0; stage < 3; stage++)
        {
            int lx = x + stage * (colW + 12);
            dc.FillRoundRect(new Rect(lx, y, colW, h - 46), 10, P.Panel);
            dc.StrokeRoundRect(new Rect(lx, y, colW, h - 46), 10, P.Line, 1);
            dc.FillRoundRect(new Rect(lx + 10, y + 10, colW - 20, 28), 6, P.Surface);
            dc.FillRect(new Rect(lx + 10, y + 10, 4, 28), laneCols[stage]);
            int cnt = k.Queue.Count(t => t.Stage == stage);
            Txt.Draw(dc, lx + 22, y + 16, $"{lanes[stage]} ({cnt})", laneCols[stage], 12, Txt.Bold);

            int cy = y + 48;
            for (int i = 0; i < k.Queue.Count; i++)
            {
                var t = k.Queue[i];
                if (t.Stage != stage || cy + 88 > y + h - 52) continue;
                int tidx = i;
                var card = new Rect(lx + 10, cy, colW - 20, 82);
                dc.FillRoundRect(card, 8, P.Surface);
                dc.StrokeRoundRect(card, 8, laneCols[stage], 1);
                Txt.Draw(dc, lx + 20, cy + 8, $"#{t.Id} · {t.TableNo}", laneCols[stage], 12, Txt.Bold);
                Txt.DrawRight(dc, lx + colW - 20, cy + 8, $"{t.ElapsedMin} min", t.ElapsedMin >= 10 ? P.Red : P.Ink2, 11, Txt.Bold);
                Txt.Draw(dc, lx + 20, cy + 28, $"{t.Portions}× {t.DishName}", P.Ink, 12, Txt.Bold);
                Txt.Draw(dc, lx + 20, cy + 48, $"Total {Kitchen.FormatRp((long)t.Price * t.Portions)} · HPP {Kitchen.FormatRp((long)t.Cost * t.Portions)}", P.Ink2, 10);
                Btn(dc, new Rect(lx + colW - 114, cy + 50, 94, 24), stage == 2 ? I18n.T("Selesai ✓", "Serve ✓") : I18n.T("Lanjut →", "Advance →"), () =>
                {
                    k.Advance(tidx);
                    _app.ShowToast(I18n.T("Status KDS diperbarui ke SQLite 3.", "KDS ticket updated in SQLite 3."));
                    InvalidateVisual();
                }, true);
                cy += 90;
            }
        }

        // Quick Add KDS Order Strip at bottom
        Btn(dc, new Rect(x, y + h - 38, 240, 32), I18n.T($"+ Pesanan Baru ({k.Current.NameId})", $"+ New KDS Order ({k.Current.NameEn})"), () =>
        {
            if (k.Order(2, $"Meja {(k.Serial % 14) + 1:D2}")) _app.ShowToast(I18n.T($"Tiket KDS #{k.Serial} dibuat.", $"KDS Ticket #{k.Serial} created."));
            InvalidateVisual();
        }, true);
        Btn(dc, new Rect(x + 250, y + h - 38, 170, 32), I18n.T("Ekspor Laporan .CSV", "Export Report .CSV"), () =>
        {
            string p = k.ExportCsv();
            _app.ShowToast("CSV: " + p);
            InvalidateVisual();
        });
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (area, click) in _hits)
            if (area.Contains(e.X, e.Y)) { click(); return; }
    }
}
