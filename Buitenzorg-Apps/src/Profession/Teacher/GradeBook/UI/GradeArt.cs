using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using GradeBook.Core;

namespace GradeBook.UI;

public static class GradeArt
{
    public static Bitmap RenderAnalytics(GradeEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(11, 16, 32) : Color.FromArgb(244, 246, 253));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fBig = new Font("Consolas", 20, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var ind = new SolidBrush(dark ? Color.FromArgb(129, 140, 248) : Color.FromArgb(79, 70, 229));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var ink = new SolidBrush(dark ? Color.FromArgb(228, 234, 252) : Color.FromArgb(18, 26, 52));

        // Left: Grade Distribution Histogram (A / B / C / D)
        int padL = 46, padT = 48, padB = 46, gw = w / 2 - 64, gh = h - padT - padB;
        g.DrawString("DISTRIBUSI PREDIKAT NILAI (A / B / C / D)", fH, ind, padL, 14);
        int[] b = eng.GradeBuckets();
        int maxB = Math.Max(4, Math.Max(Math.Max(b[0], b[1]), Math.Max(b[2], b[3])));
        string[] lbls = { "A (>=88)", "B (75-87)", "C (62-74)", "D (<62)" };
        Color[] cols = { Color.FromArgb(16, 185, 129), Color.FromArgb(56, 189, 248), Color.FromArgb(245, 158, 11), Color.FromArgb(239, 68, 68) };

        using var gPen = new Pen(dark ? Color.FromArgb(30, 42, 74) : Color.FromArgb(204, 212, 234), 1);
        for (int i = 0; i <= 4; i++)
        {
            float yy = padT + gh * i / 4f;
            g.DrawLine(gPen, padL, yy, padL + gw, yy);
        }
        int barW = gw / 4 - 22;
        for (int i = 0; i < 4; i++)
        {
            float x = padL + i * (gw / 4f) + 12;
            float bh = gh * (b[i] / (float)maxB);
            float y = padT + gh - bh;
            using var br = new SolidBrush(cols[i]);
            g.FillRectangle(br, x, y, barW, Math.Max(4, bh));
            g.DrawString($"{b[i]}", fH, ink, x + barW / 2 - 5, y - 18);
            g.DrawString(lbls[i], fS, ink, x - 2, padT + gh + 10);
        }

        // Right: KKM Mastery Donut Chart
        int cx = w * 3 / 4, cy = h / 2 + 8;
        int r = Math.Min(w / 4 - 44, h / 2 - 52);
        g.DrawString($"KETUNTASAN KKM (>={eng.Kkm}) & PRESENSI", fH, gold, w / 2 + 24, 14);
        double pct = eng.PassRatePct();
        float sweep = (float)(pct / 100.0 * 360.0);
        using (var bgPen = new Pen(Color.FromArgb(239, 68, 68), 22f))
            g.DrawEllipse(bgPen, cx - r, cy - r, r * 2, r * 2);
        using (var fgPen = new Pen(Color.FromArgb(16, 185, 129), 22f))
            g.DrawArc(fgPen, cx - r, cy - r, r * 2, r * 2, -90, sweep);

        string pctTxt = $"{pct:F0}%";
        g.DrawString(pctTxt, fBig, em, cx - pctTxt.Length * 9, cy - 18);
        g.DrawString("TUNTAS KKM", fS, ink, cx - 38, cy + 14);
        g.DrawString($"PASS: {eng.PassCount()} / {eng.Students.Count} · CLASS AVG: {eng.ClassAverage():F1} · MIN {eng.MinScore():F0} / MAX {eng.MaxScore():F0}", fS, ink, w / 2 + 24, h - 24);
        return bmp;
    }
}
