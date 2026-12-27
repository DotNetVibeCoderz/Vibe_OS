using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Cuaca.Core;

namespace Cuaca.UI;

public static class WeatherArt
{
    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap RenderEmblem(WeatherKind kind, int size, WeatherPalette p)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Rgb(p.Raised));

        float cx = size * 0.5f, cy = size * 0.5f;

        if (kind == WeatherKind.Sunny || kind == WeatherKind.Partly)
        {
            float sx = kind == WeatherKind.Sunny ? cx : cx - size * 0.14f;
            float sy = kind == WeatherKind.Sunny ? cy : cy - size * 0.14f;
            float sr = size * (kind == WeatherKind.Sunny ? 0.24f : 0.18f);
            using var glow = new SolidBrush(Rgb(0xFBBF24, 55));
            using var sun = new SolidBrush(Rgb(0xF59E0B));
            using var ray = new Pen(Rgb(0xFBBF24), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.FillEllipse(glow, sx - sr * 1.6f, sy - sr * 1.6f, sr * 3.2f, sr * 3.2f);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4.0;
                g.DrawLine(ray, sx + (float)Math.Cos(a) * sr * 1.25f, sy + (float)Math.Sin(a) * sr * 1.25f,
                                sx + (float)Math.Cos(a) * sr * 1.62f, sy + (float)Math.Sin(a) * sr * 1.62f);
            }
            g.FillEllipse(sun, sx - sr, sy - sr, sr * 2, sr * 2);
        }

        if (kind != WeatherKind.Sunny)
        {
            float clY = kind == WeatherKind.Partly ? cy + size * 0.06f : cy - size * 0.04f;
            int cHex = kind == WeatherKind.Storm ? 0x64748B : (p.Dark ? 0xCBD5E1 : 0x94A3B8);
            using var cb = new SolidBrush(Rgb(cHex));
            g.FillEllipse(cb, cx - size * 0.28f, clY - size * 0.10f, size * 0.30f, size * 0.26f);
            g.FillEllipse(cb, cx - size * 0.12f, clY - size * 0.22f, size * 0.34f, size * 0.34f);
            g.FillEllipse(cb, cx + size * 0.06f, clY - size * 0.08f, size * 0.26f, size * 0.24f);
            g.FillRectangle(cb, cx - size * 0.18f, clY, size * 0.38f, size * 0.16f);

            if (kind == WeatherKind.Rain || kind == WeatherKind.Storm)
            {
                using var dp = new Pen(Rgb(0x38BDF8), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                for (int i = -1; i <= 1; i++)
                {
                    float rx = cx + i * size * 0.14f;
                    g.DrawLine(dp, rx, clY + size * 0.20f, rx - 4, clY + size * 0.34f);
                }
            }
            if (kind == WeatherKind.Storm)
            {
                using var bolt = new SolidBrush(Rgb(0xFACC15));
                g.FillPolygon(bolt, new[]
                {
                    new PointF(cx + 2, clY + size * 0.16f),
                    new PointF(cx - 8, clY + size * 0.30f),
                    new PointF(cx, clY + size * 0.30f),
                    new PointF(cx - 5, clY + size * 0.42f),
                    new PointF(cx + 10, clY + size * 0.26f),
                    new PointF(cx + 2, clY + size * 0.26f),
                });
            }
        }
        return bmp;
    }

    public static Bitmap RenderHourlyChart(CityWeather city, bool useF, int w, int h, WeatherPalette p)
    {
        if (w < 120 || h < 70) return null;
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Rgb(p.Raised));

        int padL = 24, padR = 24, padT = 18, padB = 22;
        float cw = w - padL - padR, ch = h - padT - padB;
        int n = city.HourlyC.Length;

        double minT = double.MaxValue, maxT = double.MinValue;
        for (int i = 0; i < n; i++)
        {
            double v = WeatherData.DisplayTemp(city.HourlyC[i], useF);
            if (v < minT) minT = v;
            if (v > maxT) maxT = v;
        }
        minT -= 2.0; maxT += 2.0;

        // Horizontal subtle grid
        using var gp = new Pen(Rgb(p.Line, 110), 1f);
        for (int r = 0; r <= 3; r++)
        {
            float gy = padT + ch * r / 3f;
            g.DrawLine(gp, padL, gy, w - padR, gy);
        }

        // Rain probability soft cyan vertical bars
        float step = cw / (n - 1);
        using var rainBrush = new SolidBrush(Rgb(0x38BDF8, p.Dark ? 55 : 75));
        for (int i = 0; i < n; i++)
        {
            float x = padL + i * step;
            float bh = ch * (city.HourlyRain[i] / 100f) * 0.72f;
            g.FillRectangle(rainBrush, x - 9, padT + ch - bh, 18, bh);
        }

        // Temperature curve + area polygon
        var pts = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            double v = WeatherData.DisplayTemp(city.HourlyC[i], useF);
            float x = padL + i * step;
            float y = padT + ch - (float)((v - minT) / Math.Max(1.0, maxT - minT) * ch);
            pts[i] = new PointF(x, y);
        }

        var area = new PointF[n + 2];
        Array.Copy(pts, area, n);
        area[n] = new PointF(pts[n - 1].X, padT + ch);
        area[n + 1] = new PointF(pts[0].X, padT + ch);
        using var areaBrush = new SolidBrush(Rgb(0xF59E0B, p.Dark ? 42 : 52));
        g.FillPolygon(areaBrush, area);

        using var lineGlow = new Pen(Rgb(0xF59E0B, 70), 6f);
        using var linePen = new Pen(Rgb(0xF59E0B), 2.5f);
        g.DrawCurve(lineGlow, pts, 0.4f);
        g.DrawCurve(linePen, pts, 0.4f);

        using var dotFill = new SolidBrush(Rgb(0xFBBF24));
        using var dotRim = new Pen(Rgb(p.Dark ? 0x080F1B : 0xFFFFFF), 1.8f);
        foreach (var pt in pts)
        {
            g.FillEllipse(dotFill, pt.X - 4.5f, pt.Y - 4.5f, 9, 9);
            g.DrawEllipse(dotRim, pt.X - 4.5f, pt.Y - 4.5f, 9, 9);
        }
        return bmp;
    }
}
