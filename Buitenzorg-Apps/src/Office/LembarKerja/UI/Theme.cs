using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using Buitenzorg.UI;
using LembarKerja.Core;
using SD = System.Drawing;

namespace LembarKerja.UI;

public sealed class SheetPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, GridBg, HeaderBg, Line, GridLine, Ink, Muted, Faint,
               Accent, AccentSoft, Gold, OnAccent, SelectionFill, Error, Good;

    public static SheetPalette Of(bool dark) => dark
        ? new SheetPalette
        {
            Dark = true,
            Bg = 0x0B1412, Surface = 0x101E1A, Raised = 0x172A24, GridBg = 0x0E1916, HeaderBg = 0x142520,
            Line = 0x223B34, GridLine = 0x1B302A, Ink = 0xEDF4F0, Muted = 0x90ADA3, Faint = 0x57756B,
            Accent = 0x56C79A, AccentSoft = 0x173B2F, Gold = 0xE2BA5E, OnAccent = 0x071711,
            SelectionFill = 0x1A3E33, Error = 0xE86A6A, Good = 0x59CC8F
        }
        : new SheetPalette
        {
            Dark = false,
            Bg = 0xEEF3F0, Surface = 0xF8FBF9, Raised = 0xFFFFFF, GridBg = 0xFFFFFF, HeaderBg = 0xEAF1ED,
            Line = 0xCBD9D1, GridLine = 0xDDE7E1, Ink = 0x122620, Muted = 0x516A61, Faint = 0x8AA098,
            Accent = 0x157354, AccentSoft = 0xD7ECE3, Gold = 0x9C721D, OnAccent = 0xFFFFFF,
            SelectionFill = 0xDDF0E7, Error = 0xC43D3D, Good = 0x1C7C52
        };
}

public static class Txt
{
    public const int Regular = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
    static readonly Dictionary<long, int> _lines = new();
    static readonly Dictionary<string, int> _widths = new();

    public static int LineH(int px, int face = Regular)
    {
        long k = ((long)face << 16) | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        var m = Fonts.MetricsOf(face, px);
        h = Math.Max(px + 4, m.Line);
        _lines[k] = h;
        return h;
    }

    public static int Width(string s, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w;
        return w;
    }

    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px, int face = Regular)
    {
        if (!string.IsNullOrEmpty(s)) dc.TextIn(x, y, s, color, face, px);
    }

    public static void DrawCenter(DrawingContext dc, Rect r, string s, int color, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s)) return;
        int w = Width(s, px, face);
        int h = LineH(px, face);
        dc.TextIn(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, s, color, face, px);
    }

    public static string Fit(string s, int width, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s) || width <= 4) return "";
        if (Width(s, px, face) <= width) return s;
        int lo = 0, hi = s.Length;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (Width(s.Substring(0, mid) + "…", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "…";
    }
}

/// <summary>Anti-aliased Bar, Line, and Donut chart renderer using System.Drawing (RustBCL Skia on Buitenzorg OS).</summary>
public static class ChartArt
{
    static readonly int[] SeriesColors =
    {
        0x56C79A, 0xE2BA5E, 0x6AA8F0, 0xE07A6B, 0xB98CE8, 0x5BC4C9, 0xEB9852, 0x89D17B
    };

    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    static SD.Bitmap _lastBmp;
    static string _lastKey = "";

    public static SD.Bitmap Render(ChartKind kind, string title, List<(string Label, double Value)> pts, int w, int h, SheetPalette p)
    {
        if (kind == ChartKind.None || w < 120 || h < 120 || pts.Count == 0) return null;
        string key = $"{kind}|{title}|{w}x{h}|{p.Dark}|{pts.Count}|" + (pts.Count > 0 ? pts[0].Label + pts[0].Value.ToString("G6", CultureInfo.InvariantCulture) + pts[^1].Value.ToString("G6", CultureInfo.InvariantCulture) : "");
        if (key == _lastKey && _lastBmp != null) return _lastBmp;

        try
        {
            var bmp = new SD.Bitmap(w, h);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(C(p.Surface));

            using var titleFont = new SD.Font(FontFamily.GenericSansSerif, 12f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var smallFont = new SD.Font(FontFamily.GenericSansSerif, 10f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var inkBr = new SolidBrush(C(p.Ink));
            using var mutedBr = new SolidBrush(C(p.Muted));
            using var gridPen = new Pen(C(p.Line, 170), 1f);

            g.DrawString(title, titleFont, inkBr, 12, 10);

            if (kind == ChartKind.Donut)
                DrawDonut(g, pts, w, h, p, smallFont, inkBr, mutedBr);
            else if (kind == ChartKind.Line)
                DrawLine(g, pts, w, h, p, smallFont, mutedBr, gridPen);
            else
                DrawBars(g, pts, w, h, p, smallFont, mutedBr, gridPen);

            _lastKey = key;
            _lastBmp = bmp;
            return bmp;
        }
        catch { return null; }
    }

    static void DrawBars(Graphics g, List<(string Label, double Value)> pts, int w, int h, SheetPalette p, SD.Font font, Brush mutedBr, Pen gridPen)
    {
        int left = 16, top = 36, right = w - 16, bottom = h - 54;
        int plotW = Math.Max(40, right - left);
        int plotH = Math.Max(40, bottom - top);
        double maxV = 1;
        foreach (var pt in pts) maxV = Math.Max(maxV, Math.Abs(pt.Value));

        for (int i = 0; i <= 4; i++)
        {
            float y = bottom - plotH * i / 4f;
            g.DrawLine(gridPen, left, y, right, y);
        }

        int n = Math.Min(pts.Count, 8);
        float slot = plotW / (float)n;
        float barW = Math.Clamp(slot * 0.58f, 12f, 38f);

        for (int i = 0; i < n; i++)
        {
            double v = Math.Max(0, pts[i].Value);
            float bh = (float)(v / maxV * (plotH - 10));
            float bx = left + i * slot + (slot - barW) / 2f;
            float by = bottom - bh;
            int col = SeriesColors[i % SeriesColors.Length];
            using var br = new SolidBrush(C(col));
            g.FillRectangle(br, bx, by, barW, Math.Max(3, bh));

            int maxChars = slot < 36 ? 4 : 5;
            string shortLbl = pts[i].Label.Length > maxChars ? pts[i].Label.Substring(0, maxChars) : pts[i].Label;
            float lblX = bx + (barW - shortLbl.Length * 5.2f) / 2f;
            g.DrawString(shortLbl, font, mutedBr, Math.Max(left - 2, lblX), bottom + 6);
            string numLbl = CompactNum(v);
            float numX = bx + (barW - numLbl.Length * 5.0f) / 2f;
            g.DrawString(numLbl, font, mutedBr, Math.Max(left - 2, numX), Math.Max(top - 12, by - 14));
        }
    }

    static void DrawLine(Graphics g, List<(string Label, double Value)> pts, int w, int h, SheetPalette p, SD.Font font, Brush mutedBr, Pen gridPen)
    {
        int left = 18, top = 38, right = w - 18, bottom = h - 50;
        int plotW = Math.Max(40, right - left);
        int plotH = Math.Max(40, bottom - top);
        double maxV = 1, minV = 0;
        foreach (var pt in pts) { maxV = Math.Max(maxV, pt.Value); minV = Math.Min(minV, pt.Value); }
        double span = Math.Max(1e-6, maxV - minV);

        for (int i = 0; i <= 4; i++)
        {
            float y = bottom - plotH * i / 4f;
            g.DrawLine(gridPen, left, y, right, y);
        }

        int n = Math.Min(pts.Count, 10);
        var coords = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            float x = n == 1 ? left + plotW / 2f : left + plotW * i / (float)(n - 1);
            float y = bottom - (float)((pts[i].Value - minV) / span * (plotH - 12));
            coords[i] = new PointF(x, y);
        }

        // Soft area fill under line
        if (n >= 2)
        {
            var poly = new PointF[n + 2];
            for (int i = 0; i < n; i++) poly[i] = coords[i];
            poly[n] = new PointF(coords[n - 1].X, bottom);
            poly[n + 1] = new PointF(coords[0].X, bottom);
            using var area = new SolidBrush(C(p.Accent, 42));
            g.FillPolygon(area, poly);

            using var linePen = new Pen(C(p.Accent), 2.5f);
            g.DrawLines(linePen, coords);
        }

        using var dotBr = new SolidBrush(C(p.Gold));
        using var ringPen = new Pen(C(p.Surface), 2f);
        for (int i = 0; i < n; i++)
        {
            g.FillEllipse(dotBr, coords[i].X - 4.5f, coords[i].Y - 4.5f, 9f, 9f);
            g.DrawEllipse(ringPen, coords[i].X - 4.5f, coords[i].Y - 4.5f, 9f, 9f);
            string lbl = pts[i].Label.Length > 6 ? pts[i].Label.Substring(0, 5) + "…" : pts[i].Label;
            g.DrawString(lbl, font, mutedBr, Math.Max(6, coords[i].X - 18), bottom + 6);
        }
    }

    static void DrawDonut(Graphics g, List<(string Label, double Value)> pts, int w, int h, SheetPalette p, SD.Font font, Brush inkBr, Brush mutedBr)
    {
        double total = 0;
        foreach (var pt in pts) total += Math.Max(0, pt.Value);
        if (total <= 0) return;

        int diam = Math.Min(w - 40, Math.Min(h - 148, 152));
        if (diam < 70) diam = 70;
        float cx = w / 2f;
        float cy = 38 + diam / 2f;
        var rect = new RectangleF(cx - diam / 2f, cy - diam / 2f, diam, diam);

        float angle = -90f;
        int n = Math.Min(pts.Count, 8);
        for (int i = 0; i < n; i++)
        {
            float sweep = (float)(Math.Max(0, pts[i].Value) / total * 360.0);
            using var br = new SolidBrush(C(SeriesColors[i % SeriesColors.Length]));
            g.FillPie(br, rect.X, rect.Y, rect.Width, rect.Height, angle, Math.Max(1f, sweep));
            angle += sweep;
        }

        // Donut cutout
        float inner = diam * 0.54f;
        using (var hole = new SolidBrush(C(p.Surface)))
            g.FillEllipse(hole, cx - inner / 2f, cy - inner / 2f, inner, inner);

        string totStr = CompactNum(total);
        g.DrawString(totStr, new SD.Font(FontFamily.GenericSansSerif, 12f, FontStyle.Bold, GraphicsUnit.Pixel), inkBr, cx - 22, cy - 8);

        // Legend below
        int ly = (int)(cy + diam / 2f + 10);
        for (int i = 0; i < n && ly + 14 < h; i++)
        {
            int col = SeriesColors[i % SeriesColors.Length];
            using var sw = new SolidBrush(C(col));
            g.FillRectangle(sw, 14, ly + 2, 10, 10);
            double pct = Math.Max(0, pts[i].Value) / total * 100.0;
            string name = pts[i].Label.Length > 15 ? pts[i].Label.Substring(0, 14) + "…" : pts[i].Label;
            g.DrawString($"{name}  {pct:0.0}%", font, mutedBr, 30, ly);
            ly += 15;
        }
    }

    static string CompactNum(double v)
    {
        if (Math.Abs(v) >= 1_000_000) return (v / 1_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        if (Math.Abs(v) >= 1_000) return (v / 1_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";
        return v.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
