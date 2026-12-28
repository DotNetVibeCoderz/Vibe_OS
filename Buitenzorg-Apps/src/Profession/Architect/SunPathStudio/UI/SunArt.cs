using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using SunPathStudio.Core;

namespace SunPathStudio.UI;

public static class SunArt
{
    public static Bitmap RenderSunAndShadow(SunEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(10, 14, 24) : Color.FromArgb(250, 246, 238));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var ink = new SolidBrush(dark ? Color.FromArgb(228, 220, 206) : Color.FromArgb(32, 24, 14));
        using var dim = new SolidBrush(dark ? Color.FromArgb(116, 126, 148) : Color.FromArgb(116, 102, 84));

        // Left: Stereographic Polar Sun-Path Diagram
        int cx = w / 4 + 8, cy = h / 2 + 8;
        int rad = Math.Min(w / 4 - 22, h / 2 - 38);
        g.DrawString("STEREOGRAPHIC SUN-PATH", fH, gold, 14, 10);

        using var rPen = new Pen(dark ? Color.FromArgb(36, 48, 76) : Color.FromArgb(204, 192, 174), 1);
        for (int alt = 0; alt <= 60; alt += 30)
        {
            float rr = rad * (90f - alt) / 90f;
            g.DrawEllipse(rPen, cx - rr, cy - rr, rr * 2, rr * 2);
        }
        g.DrawLine(rPen, cx - rad, cy, cx + rad, cy);
        g.DrawLine(rPen, cx, cy - rad, cx, cy + rad);
        g.DrawString("N", fS, cyan, cx - 4, cy - rad - 14);
        g.DrawString("S", fS, dim, cx - 4, cy + rad + 3);
        g.DrawString("E", fS, dim, cx + rad + 4, cy - 5);
        g.DrawString("W", fS, dim, cx - rad - 13, cy - 5);

        PointF Polar(double altDeg, double azDeg)
        {
            double rr = rad * (90.0 - Math.Max(0, altDeg)) / 90.0;
            double a = (azDeg - 90.0) * Math.PI / 180.0;
            return new PointF(cx + (float)(rr * Math.Cos(a)), cy + (float)(rr * Math.Sin(a)));
        }

        void DrawArc(int doy, Color col, float width)
        {
            var pts = new List<PointF>();
            for (double hr = 5.5; hr <= 18.5; hr += 0.25)
            {
                var sp = eng.ComputeSolar(eng.CurrentSite.LatDeg, doy, hr);
                if (sp.AltDeg >= 0) pts.Add(Polar(sp.AltDeg, sp.AzDeg));
            }
            if (pts.Count > 1)
            {
                using var p = new Pen(col, width);
                g.DrawLines(p, pts.ToArray());
            }
        }
        DrawArc(172, Color.FromArgb(145, 56, 189, 248), 1.6f); // June 21
        DrawArc(80,  Color.FromArgb(145, 16, 185, 129), 1.6f); // Equinox
        DrawArc(355, Color.FromArgb(145, 239, 68, 68), 1.6f);  // Dec 21
        DrawArc(SunEngine.DayOfYearForMonth(eng.Month), Color.FromArgb(245, 158, 11), 2.8f);

        var cur = eng.CurrentSolar();
        if (cur.AltDeg > 0)
        {
            var spt = Polar(cur.AltDeg, cur.AzDeg);
            using (var glow = new SolidBrush(Color.FromArgb(85, 245, 158, 11))) g.FillEllipse(glow, spt.X - 11, spt.Y - 11, 22, 22);
            g.FillEllipse(gold, spt.X - 6, spt.Y - 6, 12, 12);
        }

        // Right: 2.5D Building Shadow Projection
        int bx = w * 3 / 4, by = h / 2 + 12;
        g.DrawString("BUILDING SHADOW PROJECTION", fH, cyan, w / 2 + 16, 10);
        // Ground site pad
        int siteR = Math.Min(w / 4 - 22, h / 2 - 42);
        using (var sb = new SolidBrush(dark ? Color.FromArgb(16, 24, 40) : Color.FromArgb(236, 230, 218)))
            g.FillEllipse(sb, bx - siteR, by - siteR, siteR * 2, siteR * 2);

        float bw = 48f, bd = 32f;
        var bRect = new RectangleF(bx - bw * 0.5f, by - bd * 0.5f, bw, bd);
        // Shadow direction is opposite of solar azimuth
        double shAzRad = ((cur.AzDeg + 180.0) % 360.0) * Math.PI / 180.0;
        float shPx = Math.Min(siteR * 0.85f, (float)(cur.ShadowLenM * 3.8));
        float dx = (float)(Math.Sin(shAzRad) * shPx);
        float dy = (float)(-Math.Cos(shAzRad) * shPx);

        if (cur.AltDeg > 1.0)
        {
            var shPoly = new[] {
                new PointF(bRect.Left, bRect.Top), new PointF(bRect.Right, bRect.Top),
                new PointF(bRect.Right + dx, bRect.Top + dy), new PointF(bRect.Right + dx, bRect.Bottom + dy),
                new PointF(bRect.Left + dx, bRect.Bottom + dy), new PointF(bRect.Left, bRect.Bottom)
            };
            using (var shBr = new SolidBrush(dark ? Color.FromArgb(135, 3, 6, 14) : Color.FromArgb(110, 48, 56, 72)))
                g.FillPolygon(shBr, shPoly);

            // Incoming solar ray arrow
            double sunRad = cur.AzDeg * Math.PI / 180.0;
            float rx = bx + (float)(Math.Sin(sunRad) * siteR * 0.86);
            float ry = by - (float)(Math.Cos(sunRad) * siteR * 0.86);
            using var rayPen = new Pen(Color.FromArgb(245, 158, 11), 2.0f) { DashStyle = DashStyle.Dash, EndCap = LineCap.ArrowAnchor };
            g.DrawLine(rayPen, rx, ry, bx, by);
            g.FillEllipse(gold, rx - 5, ry - 5, 10, 10);
        }

        // Building roof mass
        using (var roofBr = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199)))
            g.FillRectangle(roofBr, bRect);
        using (var roofPen = new Pen(Color.FromArgb(255, 245, 224), 1.8f))
            g.DrawRectangle(roofPen, bRect.X, bRect.Y, bRect.Width, bRect.Height);

        g.DrawString($"H={eng.BldgHeightM:F0}m · SHADOW {cur.ShadowLenM:F1}m · SHADE {cur.OverhangShadePct:F0}%", fS, ink, w / 2 + 16, h - 22);
        g.DrawString($"ALT {cur.AltDeg:F1}° · AZ {cur.AzDeg:F0}°", fS, gold, 14, h - 22);
        return bmp;
    }

    public static Bitmap RenderIrradianceChart(SunEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(10, 14, 24) : Color.FromArgb(250, 246, 238));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var ink = new SolidBrush(dark ? Color.FromArgb(228, 220, 206) : Color.FromArgb(32, 24, 14));

        int padL = 56, padT = 44, padB = 42, gw = (int)(w * 0.58) - padL, gh = h - padT - padB;
        g.DrawString($"HOURLY CLEAR-SKY IRRADIANCE (W/m²) · {eng.CurrentSite.Name.ToUpperInvariant()} M{eng.Month:00}", fH, gold, padL, 14);
        using var gp = new Pen(dark ? Color.FromArgb(30, 42, 66) : Color.FromArgb(212, 200, 182), 1);
        for (int i = 0; i <= 4; i++)
        {
            float yy = padT + gh * i / 4f;
            g.DrawLine(gp, padL, yy, padL + gw, yy);
            g.DrawString($"{1200 - i * 300}", fS, ink, 12, yy - 6);
        }
        int doy = SunEngine.DayOfYearForMonth(eng.Month);
        var pts = new PointF[25];
        for (int i = 0; i <= 24; i++)
        {
            double hr = 6.0 + i * 0.5;
            var sp = eng.ComputeSolar(eng.CurrentSite.LatDeg, doy, hr);
            pts[i] = new PointF(padL + (float)(gw * i / 24.0), padT + (float)(gh * (1.0 - Math.Min(1200, sp.GhiWm2) / 1200.0)));
            if (i % 4 == 0) g.DrawString($"{(int)hr:00}h", fS, ink, pts[i].X - 10, padT + gh + 8);
        }
        using (var cp = new Pen(Color.FromArgb(245, 158, 11), 2.8f)) g.DrawLines(cp, pts);

        // Right: Facade Daily Heat Gain (N/E/S/W kWh/m2)
        int fx = padL + gw + 32, fw = w - fx - 24;
        g.DrawString("FACADE SOLAR HEAT GAIN (kWh/m²/day)", fH, cyan, fx, 14);
        var (n, e, s, wv) = eng.FacadeDailyKwhM2();
        (string lbl, double val, Color col)[] bars = {
            ("NORTH FACADE", n, Color.FromArgb(56, 189, 248)),
            ("EAST FACADE",  e, Color.FromArgb(16, 185, 129)),
            ("SOUTH FACADE", s, Color.FromArgb(168, 85, 247)),
            ("WEST FACADE",  wv, Color.FromArgb(245, 158, 11)),
        };
        double maxV = Math.Max(3.5, Math.Max(Math.Max(n, e), Math.Max(s, wv)));
        int by = 60;
        foreach (var (lbl, val, col) in bars)
        {
            g.DrawString(lbl, fS, ink, fx, by);
            g.DrawString($"{val:F2} kWh/m²", fS, gold, fx + fw - 84, by);
            using var bg = new SolidBrush(dark ? Color.FromArgb(22, 32, 52) : Color.FromArgb(228, 220, 206));
            g.FillRectangle(bg, fx, by + 18, fw, 18);
            using var fg = new SolidBrush(col);
            g.FillRectangle(fg, fx, by + 18, Math.Max(4, (int)(fw * val / maxV)), 18);
            by += 62;
        }
        return bmp;
    }
}
