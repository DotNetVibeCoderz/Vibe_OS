using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Buitenzorg.Maps;
using TaniSmart.Core;

namespace TaniSmart.UI;

public static class TaniArt
{
    static Color NdviColor(double ndvi)
    {
        if (ndvi >= 0.82) return Color.FromArgb(16, 185, 129);  // Lush emerald canopy
        if (ndvi >= 0.72) return Color.FromArgb(74, 222, 128);  // Healthy green
        if (ndvi >= 0.58) return Color.FromArgb(245, 158, 11);  // Moderate stress amber
        return Color.FromArgb(239, 68, 68);                      // Critical stress red
    }

    public static Bitmap RenderNdviFarmMap(FarmEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(360, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 20, 18) : Color.FromArgb(236, 246, 240));

        // Topographic field contour grid & irrigation canal
        using (var gridP = new Pen(dark ? Color.FromArgb(22, 46, 40) : Color.FromArgb(196, 222, 210), 1f))
        {
            for (int gx = 32; gx < w; gx += 36) g.DrawLine(gridP, gx, 34, gx, h - 38);
            for (int gy = 34; gy < h - 38; gy += 36) g.DrawLine(gridP, 12, gy, w - 12, gy);
        }

        // Main blue irrigation canal running through the estate
        using (var canal = new Pen(Color.FromArgb(160, 56, 189, 248), 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawCurve(canal, new[] { new PointF(14, h * 0.52f), new PointF(w * 0.45f, h * 0.48f), new PointF(w - 14, h * 0.55f) });

        using var fH = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        Color ink = dark ? Color.FromArgb(236, 248, 245) : Color.FromArgb(13, 33, 30);
        using var inkBr = new SolidBrush(ink);

        g.DrawString(I18n.T("PETA PETAK PRESISI & OVERLAY NDVI (SATELLITE SENTINEL-2)",
                            "PRECISION FARM PARCEL MAP & NDVI OVERLAY"), fH, inkBr, 12, 10);

        // 4 Farm Plot Polygons (2x2 agricultural estate layout around the canal)
        int pad = 16, topY = 40, botY = h - 42;
        int midX = (int)(w * 0.50), midY = (topY + botY) / 2;
        PointF[][] polys = {
            new[] { new PointF(pad, topY + 6), new PointF(midX - 10, topY), new PointF(midX - 14, midY - 12), new PointF(pad + 6, midY - 8) },
            new[] { new PointF(midX + 8, topY), new PointF(w - pad, topY + 10), new PointF(w - pad - 8, midY - 8), new PointF(midX + 4, midY - 12) },
            new[] { new PointF(pad + 4, midY + 12), new PointF(midX - 10, midY + 8), new PointF(midX - 4, botY), new PointF(pad, botY - 8) },
            new[] { new PointF(midX + 6, midY + 10), new PointF(w - pad - 6, midY + 14), new PointF(w - pad, botY - 4), new PointF(midX + 12, botY) },
        };

        for (int i = 0; i < Math.Min(4, eng.Plots.Count); i++)
        {
            var p = eng.Plots[i];
            var poly = polys[i];
            Color nc = NdviColor(p.Ndvi);
            bool sel = i == eng.SelectedPlotIdx;

            using (var fill = new SolidBrush(Color.FromArgb(sel ? 168 : 112, nc)))
                g.FillPolygon(fill, poly);
            using (var border = new Pen(sel ? Color.White : nc, sel ? 3f : 1.8f))
                g.DrawPolygon(border, poly);

            // Crop row hatch lines inside parcel
            float cx = (poly[0].X + poly[1].X + poly[2].X + poly[3].X) / 4f;
            float cy = (poly[0].Y + poly[1].Y + poly[2].Y + poly[3].Y) / 4f;
            using (var rowPen = new Pen(Color.FromArgb(55, 255, 255, 255), 1f))
                for (int dy = -22; dy <= 22; dy += 11) g.DrawLine(rowPen, cx - 56, cy + dy, cx + 56, cy + dy);

            using (var tagBg = new SolidBrush(Color.FromArgb(205, 8, 20, 18)))
                g.FillRectangle(tagBg, cx - 72, cy - 26, 144, 52);
            using var wBr = new SolidBrush(Color.White);
            using var nBr = new SolidBrush(nc);
            g.DrawString($"{p.Code} · {p.AreaHa:F2} Ha", fS, nBr, cx - 66, cy - 22);
            g.DrawString(I18n.T(p.CropId, p.CropEn), fS, wBr, cx - 66, cy - 7);
            g.DrawString($"NDVI {p.Ndvi:F2} · ROI {p.RoiPct:F0}%", fS, new SolidBrush(Color.FromArgb(245, 158, 11)), cx - 66, cy + 8);
        }

        // Bottom NDVI Colorbar Legend
        int ly = h - 30;
        g.DrawString("NDVI:", fS, inkBr, 12, ly + 4);
        using (var grad = new LinearGradientBrush(new Rectangle(54, ly + 4, 180, 12), Color.FromArgb(239, 68, 68), Color.FromArgb(16, 185, 129), LinearGradientMode.Horizontal))
            g.FillRectangle(grad, 54, ly + 4, 180, 12);
        g.DrawString("0.35 (Stress)      0.92 (Optimal)   ·   === Kanal Irigasi", fS, new SolidBrush(Color.FromArgb(56, 189, 248)), 242, ly + 4);
        return bmp;
    }

    public static Bitmap RenderCropGantt(FarmEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(420, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(10, 22, 20) : Color.FromArgb(255, 255, 255));

        Color ink = dark ? Color.FromArgb(236, 248, 245) : Color.FromArgb(13, 33, 30);
        Color muted = dark ? Color.FromArgb(148, 186, 178) : Color.FromArgb(78, 108, 102);
        using var fH = new Font("DejaVu Sans", 10f, FontStyle.Bold);
        using var fS = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        g.DrawString(I18n.T($"KALENDER TANAM & IRIGASI 16 MINGGU · MINGGU AKTIF: W{eng.CurrentWeek}",
                            $"16-WEEK PLANTING & IRRIGATION GANTT · CURRENT WEEK: W{eng.CurrentWeek}"), fH, inkBr, 14, 12);

        int padL = 166, padT = 46, padR = 18, padB = 42;
        int gw = w - padL - padR, gh = h - padT - padB;
        float colW = gw / 16f;

        // Vertical Week Gridlines W1..W16
        using var gridP = new Pen(dark ? Color.FromArgb(24, 50, 44) : Color.FromArgb(216, 232, 226), 1f);
        for (int wk = 0; wk < 16; wk++)
        {
            float wx = padL + wk * colW;
            g.DrawLine(gridP, wx, padT, wx, padT + gh);
            g.DrawString($"W{wk + 1}", fS, wk + 1 == eng.CurrentWeek ? new SolidBrush(Color.FromArgb(245, 158, 11)) : mutBr, wx + 4, padT - 16);
        }

        // Draw 4 Plot Gantt Bars (Planting -> Vegetative -> Fertilize -> Generative -> Harvest)
        int rowH = gh / Math.Max(1, eng.Plots.Count);
        for (int i = 0; i < eng.Plots.Count; i++)
        {
            var p = eng.Plots[i];
            int ry = padT + i * rowH;
            using (var bg = new SolidBrush(i % 2 == 0 ? (dark ? Color.FromArgb(14, 30, 27) : Color.FromArgb(244, 250, 248)) : (dark ? Color.FromArgb(11, 24, 22) : Color.FromArgb(255, 255, 255))))
                g.FillRectangle(bg, 10, ry + 4, w - 20, rowH - 8);

            g.DrawString($"{p.Code} · {I18n.T(p.CropId, p.CropEn)}", fS, inkBr, 16, ry + 12);
            g.DrawString($"Irigasi /{p.IrrigIntervalDays}h · {p.AreaHa:F2}Ha", fS, mutBr, 16, ry + 28);

            int start = Math.Clamp(p.PlantWeek - 1, 0, 14);
            int end = Math.Clamp(p.HarvestWeek, start + 2, 16);
            int span = end - start;
            int vegEnd = start + Math.Max(2, span / 2);
            int harvStart = Math.Max(vegEnd + 1, end - 2);

            int barY = ry + 14, barH = Math.Min(26, rowH - 26);
            using (var vegBr = new SolidBrush(Color.FromArgb(20, 184, 166)))
                g.FillRectangle(vegBr, padL + start * colW + 2, barY, (vegEnd - start) * colW - 3, barH);
            using (var genBr = new SolidBrush(Color.FromArgb(56, 189, 248)))
                g.FillRectangle(genBr, padL + vegEnd * colW + 1, barY, (harvStart - vegEnd) * colW - 2, barH);
            using (var hrvBr = new SolidBrush(Color.FromArgb(245, 158, 11)))
                g.FillRectangle(hrvBr, padL + harvStart * colW + 1, barY, (end - harvStart) * colW - 3, barH);

            // Fertilizer marker dots (W3 & W7 after plant)
            foreach (int fwk in new[] { start + 2, start + 6 })
            {
                if (fwk < end)
                {
                    float fx = padL + (fwk + 0.5f) * colW;
                    using var fBr = new SolidBrush(Color.FromArgb(250, 204, 21));
                    g.FillEllipse(fBr, fx - 5, barY + barH / 2 - 5, 10, 10);
                }
            }
        }

        // Current Week Vertical Indicator Line
        float curX = padL + (eng.CurrentWeek - 0.5f) * colW;
        using (var curPen = new Pen(Color.FromArgb(239, 68, 68), 2.4f) { DashStyle = DashStyle.Dash })
            g.DrawLine(curPen, curX, padT - 4, curX, padT + gh);

        // Legend Strip at bottom
        int ly = h - 26;
        using (var b1 = new SolidBrush(Color.FromArgb(20, 184, 166))) g.FillRectangle(b1, 14, ly, 14, 12);
        g.DrawString(I18n.T("Vegetatif", "Vegetative"), fS, inkBr, 34, ly);
        using (var b2 = new SolidBrush(Color.FromArgb(56, 189, 248))) g.FillRectangle(b2, 130, ly, 14, 12);
        g.DrawString(I18n.T("Generatif", "Generative"), fS, inkBr, 150, ly);
        using (var b3 = new SolidBrush(Color.FromArgb(245, 158, 11))) g.FillRectangle(b3, 248, ly, 14, 12);
        g.DrawString(I18n.T("Panen Raya", "Harvest"), fS, inkBr, 268, ly);
        using (var b4 = new SolidBrush(Color.FromArgb(250, 204, 21))) g.FillEllipse(b4, 366, ly, 12, 12);
        g.DrawString(I18n.T("Pemupukan NPK", "NPK Fertilization"), fS, inkBr, 384, ly);
        return bmp;
    }

    public static Bitmap RenderLeafCvView(FarmEngine eng, int w, int h, bool dark)
    {
        w = Math.Max(360, w); h = Math.Max(260, h);
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        bool loaded = MapBackdrop.DrawInto(bmp, g, typeof(TaniArt).Assembly, "leaf_sample.jpg", 0, 0, w, h);
        if (!loaded) g.Clear(Color.FromArgb(16, 48, 32));

        // CV Chlorophyll & Chlorosis Detection Reticle Boxes over the real tropical leaf photo
        var rep = eng.LastLeaf;
        using var fS = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        using (var hud = new SolidBrush(Color.FromArgb(205, 6, 16, 14)))
        {
            g.FillRectangle(hud, 0, 0, w, 26);
            g.FillRectangle(hud, 0, h - 26, w, 26);
        }
        g.DrawString($"CV LEAF SPECTROSCOPY · SPAD {rep.SpadIndex:F1} · {eng.Current.Code}", fS, new SolidBrush(Color.FromArgb(52, 211, 153)), 10, 6);
        g.DrawString($"GREEN {rep.GreenPct}% · CHLOROSIS {rep.YellowPct}% · BLIGHT {rep.BrownPct}%", fS, new SolidBrush(Color.FromArgb(245, 158, 11)), 10, h - 20);

        // Highlight chlorosis/blight target zones on the chili leaf
        var rChloro = new Rectangle((int)(w * 0.41), (int)(h * 0.44), (int)(w * 0.16), (int)(h * 0.25));
        using (var pY = new Pen(Color.FromArgb(245, 158, 11), 2.2f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pY, rChloro);
        using (var tb = new SolidBrush(Color.FromArgb(215, 12, 20, 16))) g.FillRectangle(tb, rChloro.X, rChloro.Y - 18, 134, 17);
        g.DrawString("KLOROSIS (N-DEF)", fS, new SolidBrush(Color.FromArgb(245, 158, 11)), rChloro.X + 4, rChloro.Y - 16);

        var rBlight = new Rectangle((int)(w * 0.53), (int)(h * 0.24), (int)(w * 0.17), (int)(h * 0.28));
        using (var pR = new Pen(Color.FromArgb(239, 68, 68), 2.2f)) g.DrawRectangle(pR, rBlight);
        using (var tb2 = new SolidBrush(Color.FromArgb(215, 12, 20, 16))) g.FillRectangle(tb2, rBlight.X, rBlight.Y - 18, 122, 17);
        g.DrawString("BERCAK DAUN", fS, new SolidBrush(Color.FromArgb(239, 68, 68)), rBlight.X + 4, rBlight.Y - 16);

        return bmp;
    }
}
