using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using KitchenCosting.Core;

namespace KitchenCosting.UI;

public static class KitchenArt
{
    public static Bitmap RenderCostGaugeAndBreakdown(Kitchen k, int w, int h, bool dark)
    {
        w = Math.Max(340, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(12, 28, 25) : Color.FromArgb(255, 255, 255));

        var r = k.Current;
        Color ink = dark ? Color.FromArgb(237, 248, 245) : Color.FromArgb(13, 33, 30);
        Color muted = dark ? Color.FromArgb(148, 186, 178) : Color.FromArgb(78, 108, 102);
        using var fH = new Font("DejaVu Sans", 10f, FontStyle.Bold);
        using var fBig = new Font("DejaVu Sans Mono", 18f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        // Top Semi-Circular Food Cost % Gauge
        int cx = w / 2, cy = 124, rad = 76;
        var arcRect = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
        using (var bgArc = new Pen(dark ? Color.FromArgb(24, 52, 46) : Color.FromArgb(218, 234, 230), 16f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(bgArc, arcRect, 180f, 180f);

        // Ideal target marker (30%)
        double pct = Math.Clamp(r.FoodCostPct, 2, 80);
        Color gaugeCol = pct <= 32 ? Color.FromArgb(20, 184, 166) : (pct <= 38 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68));
        using (var valArc = new Pen(gaugeCol, 16f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(valArc, arcRect, 180f, (float)(180.0 * Math.Min(1.0, pct / 60.0)));

        string hdr = I18n.T("GAUGE FOOD COST % (TARGET <= 32%)", "FOOD COST % GAUGE (TARGET <= 32%)");
        g.DrawString(hdr, fS, mutBr, 14, 10);

        string pctStr = $"{r.FoodCostPct:F1}%";
        var psz = g.MeasureString(pctStr, fBig);
        using (var gBr = new SolidBrush(gaugeCol))
            g.DrawString(pctStr, fBig, gBr, cx - psz.Width / 2f, cy - 36);
        string status = pct <= 32 ? I18n.T("MARGIN SEHAT · OPTIMAL", "HEALTHY MARGIN · OPTIMAL")
                      : (pct <= 38 ? I18n.T("WASPADA · NAIKKAN HARGA", "WATCH · REVIEW PRICING")
                                   : I18n.T("TERLALU TINGGI · AUDIT HPP", "TOO HIGH · AUDIT RECIPE"));
        var ssz = g.MeasureString(status, fS);
        g.DrawString(status, fS, mutBr, cx - ssz.Width / 2f, cy - 6);

        // Bottom: Horizontal Cost Contribution Bars per Ingredient
        int by = 152;
        g.DrawString(I18n.T($"KOMPOSISI HPP ({k.ScalePortions} PORSI = {Kitchen.FormatRp((long)r.UnitCost * k.ScalePortions)})",
                            $"HPP BREAKDOWN ({k.ScalePortions} PORTIONS = {Kitchen.FormatRp((long)r.UnitCost * k.ScalePortions)})"), fS, inkBr, 14, by);
        by += 22;

        Color[] cols = { Color.FromArgb(20, 184, 166), Color.FromArgb(56, 189, 248), Color.FromArgb(245, 158, 11), Color.FromArgb(168, 85, 247), Color.FromArgb(244, 63, 94) };
        int totalCost = Math.Max(1, r.UnitCost);
        int barMaxW = w - 28;
        for (int i = 0; i < r.Ingredients.Count && by + 26 < h; i++)
        {
            var ing = r.Ingredients[i];
            double share = ing.LineCost * 100.0 / totalCost;
            g.DrawString($"{ing.Name}", fS, inkBr, 14, by);
            string rightTxt = $"{Kitchen.FormatRp(ing.LineCost)} ({share:F0}%)";
            var rsz = g.MeasureString(rightTxt, fS);
            g.DrawString(rightTxt, fS, mutBr, w - rsz.Width - 14, by);
            by += 15;
            using (var trk = new SolidBrush(dark ? Color.FromArgb(20, 42, 38) : Color.FromArgb(226, 238, 235)))
                g.FillRectangle(trk, 14, by, barMaxW, 8);
            int fw = Math.Max(6, (int)(barMaxW * share / 100.0));
            using (var fb = new SolidBrush(cols[i % cols.Length]))
                g.FillRectangle(fb, 14, by, fw, 8);
            by += 16;
        }
        return bmp;
    }

    public static Bitmap RenderMenuEngineeringMatrix(Kitchen k, int w, int h, bool dark)
    {
        w = Math.Max(360, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(10, 22, 20) : Color.FromArgb(248, 252, 251));

        Color ink = dark ? Color.FromArgb(232, 246, 242) : Color.FromArgb(14, 34, 30);
        Color muted = dark ? Color.FromArgb(132, 174, 165) : Color.FromArgb(78, 108, 102);
        using var fH = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        int padL = 56, padT = 36, padR = 20, padB = 40;
        int gw = w - padL - padR, gh = h - padT - padB;
        g.DrawString(I18n.T("MATRIKS REKAYASA MENU (KASAVANA & SMITH · MARGIN vs POPULARITAS)",
                            "MENU ENGINEERING MATRIX (MARGIN vs DAILY POPULARITY)"), fH, inkBr, 14, 10);

        // 4 Subtle Quadrant Fills
        int mx = padL + gw / 2, my = padT + gh / 2;
        using (var bStar = new SolidBrush(Color.FromArgb(dark ? 32 : 24, 16, 185, 129))) g.FillRectangle(bStar, mx, padT, gw / 2, gh / 2);
        using (var bPuz  = new SolidBrush(Color.FromArgb(dark ? 28 : 22, 245, 158, 11))) g.FillRectangle(bPuz, padL, padT, gw / 2, gh / 2);
        using (var bPlow = new SolidBrush(Color.FromArgb(dark ? 28 : 22, 56, 189, 248))) g.FillRectangle(bPlow, mx, my, gw / 2, gh / 2);
        using (var bDog  = new SolidBrush(Color.FromArgb(dark ? 28 : 20, 239, 68, 68))) g.FillRectangle(bDog, padL, my, gw / 2, gh / 2);

        using (var ax = new Pen(dark ? Color.FromArgb(52, 92, 84) : Color.FromArgb(160, 192, 186), 1.4f))
        {
            g.DrawRectangle(ax, padL, padT, gw, gh);
            ax.DashStyle = DashStyle.Dash;
            g.DrawLine(ax, mx, padT, mx, padT + gh);
            g.DrawLine(ax, padL, my, padL + gw, my);
        }

        // Quadrant Labels
        g.DrawString("★ STAR", fS, new SolidBrush(Color.FromArgb(16, 185, 129)), mx + 8, padT + 6);
        g.DrawString("? PUZZLE", fS, new SolidBrush(Color.FromArgb(245, 158, 11)), padL + 8, padT + 6);
        g.DrawString("◆ PLOWHORSE", fS, new SolidBrush(Color.FromArgb(56, 189, 248)), mx + 8, my + 6);
        g.DrawString("▼ DOG", fS, new SolidBrush(Color.FromArgb(239, 68, 68)), padL + 8, my + 6);

        // Plot each dish!
        double maxSales = Math.Max(80, k.Recipes.Max(r => r.DailySales) * 1.12);
        double maxMargin = Math.Max(32000, k.Recipes.Max(r => r.ContributionMargin) * 1.15);

        for (int i = 0; i < k.Recipes.Count; i++)
        {
            var r = k.Recipes[i];
            string cls = k.MenuMatrixClass(r);
            Color col = cls switch
            {
                "STAR" => Color.FromArgb(16, 185, 129),
                "PLOWHORSE" => Color.FromArgb(56, 189, 248),
                "PUZZLE" => Color.FromArgb(245, 158, 11),
                _ => Color.FromArgb(239, 68, 68),
            };
            float px = padL + (float)(r.DailySales / maxSales * gw);
            float py = padT + gh - (float)(Math.Max(0, r.ContributionMargin) / maxMargin * gh);
            bool sel = i == k.SelectedRecipeIdx;
            float rad = sel ? 11f : 8f;
            using var br = new SolidBrush(col);
            g.FillEllipse(br, px - rad, py - rad, rad * 2, rad * 2);
            if (sel) { using var ring = new Pen(Color.White, 2.2f); g.DrawEllipse(ring, px - rad - 3, py - rad - 3, (rad + 3) * 2, (rad + 3) * 2); }
            string lbl = $"{r.Id} ({r.FoodCostPct:F0}%)";
            g.DrawString(lbl, fS, inkBr, Math.Min(w - 92, px + 10), Math.Max(padT + 18, py - 8));
        }

        g.DrawString(I18n.T("Popularitas (Porsi Terjual / Hari) →", "Popularity (Portions Sold / Day) →"), fS, mutBr, padL + gw / 2 - 110, h - 22);
        g.DrawString("Margin ↑", fS, mutBr, 6, padT + 4);
        return bmp;
    }
}
