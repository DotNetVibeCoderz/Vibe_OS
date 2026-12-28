using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using RabEstimator.Core;

namespace RabEstimator.UI;

public static class RabArt
{
    public static Bitmap RenderSCurve(RabEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 20, 18) : Color.FromArgb(244, 250, 248));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 242, 234) : Color.FromArgb(12, 38, 32));

        // Left: 12-Week S-Curve (Kurva-S Planned vs Actual)
        int padL = 52, padT = 46, padB = 46, gw = (int)(w * 0.58) - padL, gh = h - padT - padB;
        g.DrawString("KURVA-S JADWAL PROYEK 12 MINGGU (PLANNED vs ACTUAL)", fH, em, padL, 14);

        using var gp = new Pen(dark ? Color.FromArgb(24, 56, 50) : Color.FromArgb(196, 222, 214), 1);
        for (int i = 0; i <= 4; i++)
        {
            float yy = padT + gh * i / 4f;
            g.DrawLine(gp, padL, yy, padL + gw, yy);
            g.DrawString($"{100 - i * 25}%", fS, ink, 12, yy - 6);
        }

        var (planned, actual) = eng.ComputeSCurve12Weeks();
        var pPts = new PointF[13];
        var aPts = new PointF[9];
        for (int wk = 0; wk <= 12; wk++)
        {
            float xx = padL + gw * wk / 12f;
            pPts[wk] = new PointF(xx, padT + (float)(gh * (1.0 - planned[wk] / 100.0)));
            if (wk % 2 == 0) g.DrawString($"W{wk}", fS, ink, xx - 8, padT + gh + 8);
            if (wk <= 8) aPts[wk] = new PointF(xx, padT + (float)(gh * (1.0 - actual[wk] / 100.0)));
        }
        using (var pp = new Pen(Color.FromArgb(56, 189, 248), 2.8f)) g.DrawLines(pp, pPts);
        using (var ap = new Pen(Color.FromArgb(16, 185, 129), 3.0f)) g.DrawLines(ap, aPts);
        foreach (var pt in aPts) g.FillEllipse(em, pt.X - 3.5f, pt.Y - 3.5f, 7, 7);

        double sv = actual[8] - planned[8];
        g.DrawString($"W8 PLANNED: {planned[8]:F1}% (Cyan)  ·  ACTUAL: {actual[8]:F1}% (Green)  ·  SV: {sv:+0.0;-0.0}%", fS, gold, padL, h - 22);

        // Right: AHSP Cost Breakdown (Material / Labor / Equipment / Overhead / PPN)
        int fx = padL + gw + 32, fw = w - fx - 24;
        g.DrawString("KOMPOSISI BIAYA AHSP & PAJAK", fH, gold, fx, 14);
        double tot = Math.Max(1.0, eng.GrandTotalRp());
        (string lbl, double rp, Color col)[] bars = {
            ("BAHAN / MATERIAL", eng.MaterialTotalRp(), Color.FromArgb(16, 185, 129)),
            ("UPAH TENAGA KERJA", eng.LaborTotalRp(),   Color.FromArgb(56, 189, 248)),
            ("ALAT & PERALATAN", eng.EquipTotalRp(),    Color.FromArgb(245, 158, 11)),
            ("OVERHEAD 10%",     eng.OverheadRp(),      Color.FromArgb(168, 85, 247)),
            ("PPN 11%",          eng.VatRp(),           Color.FromArgb(236, 72, 153)),
        };
        int by = 56;
        foreach (var (lbl, rp, col) in bars)
        {
            g.DrawString(lbl, fS, ink, fx, by);
            g.DrawString($"{RabEngine.FmtM(rp)} ({rp / tot * 100:F0}%)", fS, cyan, fx + fw - 122, by);
            using var bg = new SolidBrush(dark ? Color.FromArgb(20, 42, 38) : Color.FromArgb(218, 234, 228));
            g.FillRectangle(bg, fx, by + 17, fw, 16);
            using var fg = new SolidBrush(col);
            g.FillRectangle(fg, fx, by + 17, Math.Max(6, (int)(fw * rp / tot)), 16);
            by += 52;
        }
        return bmp;
    }
}
