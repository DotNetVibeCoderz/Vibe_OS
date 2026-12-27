using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using UnsurKimia.Core;

namespace UnsurKimia.UI;

public static class BohrArt
{
    private static Bitmap _cached;
    private static string _cacheKey = "";

    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap Render(ElementInfo el, int w, int h, ChemPalette p)
    {
        if (w < 60 || h < 60 || el == null) return null;
        string key = $"{el.Z}|{w}|{h}|{(p.Dark ? 1 : 0)}";
        if (_cached != null && _cacheKey == key) return _cached;

        _cached?.Dispose();
        var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Rgb(p.Raised));

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float maxR = Math.Min(w, h) * 0.44f;
            int famCol = PeriodicData.FamilyColor(el.Family);

            // Soft radial glow behind nucleus
            for (int r = 3; r >= 1; r--)
            {
                float gr = 20f + r * 11f;
                using var gb = new SolidBrush(Rgb(famCol, p.Dark ? 20 : 28));
                g.FillEllipse(gb, cx - gr, cy - gr, gr * 2, gr * 2);
            }

            // Concentric quantized K-Q electron shells
            int shellCount = Math.Max(1, el.Shells.Length);
            float innerR = Math.Min(30f, maxR * 0.36f);
            float step = shellCount > 1 ? (maxR - innerR) / (shellCount - 1) : 0f;

            for (int s = 0; s < shellCount; s++)
            {
                float radius = shellCount == 1 ? maxR * 0.62f : innerR + s * step;
                bool isValence = s == shellCount - 1;
                using var ringPen = new Pen(Rgb(isValence ? famCol : p.Line, isValence ? 185 : 150), isValence ? 1.6f : 1.1f);
                g.DrawEllipse(ringPen, cx - radius, cy - radius, radius * 2, radius * 2);

                int electrons = el.Shells[s];
                float dotR = shellCount >= 6 ? 3.2f : (isValence ? 4.5f : 3.6f);
                int eCol = isValence ? (p.Dark ? 0xFBBF24 : 0xD97706) : famCol;

                using var eBrush = new SolidBrush(Rgb(eCol));
                using var eHalo = new SolidBrush(Rgb(eCol, 70));

                for (int k = 0; k < electrons; k++)
                {
                    double ang = -Math.PI / 2.0 + (2.0 * Math.PI * k / electrons) + s * 0.35;
                    float ex = cx + (float)(Math.Cos(ang) * radius);
                    float ey = cy + (float)(Math.Sin(ang) * radius);
                    if (isValence)
                        g.FillEllipse(eHalo, ex - dotR * 1.8f, ey - dotR * 1.8f, dotR * 3.6f, dotR * 3.6f);
                    g.FillEllipse(eBrush, ex - dotR, ey - dotR, dotR * 2, dotR * 2);
                }
            }

            // Crisp nucleus disc (text symbol drawn on top via Buitenzorg.UI Txt)
            float nucR = 17f;
            using var nucBrush = new SolidBrush(Rgb(famCol));
            using var nucRim = new Pen(Rgb(p.Dark ? 0xFFFFFF : 0x0F172A, 120), 1.5f);
            g.FillEllipse(nucBrush, cx - nucR, cy - nucR, nucR * 2, nucR * 2);
            g.DrawEllipse(nucRim, cx - nucR, cy - nucR, nucR * 2, nucR * 2);
        }

        _cached = bmp;
        _cacheKey = key;
        return bmp;
    }
}
