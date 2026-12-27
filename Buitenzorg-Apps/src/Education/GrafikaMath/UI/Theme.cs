using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using Buitenzorg.UI;
using GrafikaMath.Core;
using SD = System.Drawing;

namespace GrafikaMath.UI;

public sealed class MathPalette
{
    public bool Dark;
    public int Bg, Surface, Card, CardAlt, Line, LineSoft, Text, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Blue, Amber, Danger, Rose;

    public static MathPalette Of(bool dark) => dark ? new MathPalette
    {
        Dark = true,
        Bg = 0x0A0E17,
        Surface = 0x111827,
        Card = 0x161F31,
        CardAlt = 0x1E293B,
        Line = 0x2A384F,
        LineSoft = 0x1E293B,
        Text = 0xF1F5F9,
        Sub = 0xCBD5E1,
        Muted = 0x7D8FA8,
        Accent = 0x10B981,
        AccentSoft = 0x13382E,
        OnAccent = 0x041C14,
        Blue = 0x38BDF8,
        Amber = 0xF59E0B,
        Danger = 0xF43F5E,
        Rose = 0xFB7185,
    } : new MathPalette
    {
        Dark = false,
        Bg = 0xF1F5F9,
        Surface = 0xFFFFFF,
        Card = 0xFFFFFF,
        CardAlt = 0xF8FAFC,
        Line = 0xCBD5E1,
        LineSoft = 0xE2E8F0,
        Text = 0x0F172A,
        Sub = 0x334155,
        Muted = 0x64748B,
        Accent = 0x059669,
        AccentSoft = 0xD1FAE5,
        OnAccent = 0xFFFFFF,
        Blue = 0x0284C7,
        Amber = 0xD97706,
        Danger = 0xE11D48,
        Rose = 0xBE123C,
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
            if (Width(s.Substring(0, mid) + "..", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "..";
    }
}

/// <summary>
/// Anti-aliased Skia 2D coordinate plane renderer via System.Drawing (RustBCL Skia).
/// Draws minor/major grid, axes, integral area shading, multi-function curves,
/// tangent line at ProbeX, and real root markers.
/// </summary>
public static class PlotArt
{
    static readonly Dictionary<string, SD.Bitmap> Cache = new();

    static SD.Color FromRgb(uint rgb, int alpha = 255) =>
        SD.Color.FromArgb(alpha, (int)((rgb >> 16) & 0xFF), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF));

    public static SD.Bitmap RenderPlot(GraphState st, bool dark, int w, int h)
    {
        w = Math.Max(200, w); h = Math.Max(160, h);
        string key = $"{st.Revision}:{dark}:{w}x{h}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        if (Cache.Count > 8) Cache.Clear();

        var sdBmp = new SD.Bitmap(w, h);
        using (var g = Graphics.FromImage(sdBmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(dark ? SD.Color.FromArgb(255, 13, 19, 31) : SD.Color.FromArgb(255, 255, 255, 255));

            float ToPx(double x) => (float)((x - st.XMin) / (st.XMax - st.XMin) * w);
            float ToPy(double y) => (float)((1.0 - (y - st.YMin) / (st.YMax - st.YMin)) * h);

            // 1. Grid lines (unit step adaptive)
            double spanX = st.XMax - st.XMin;
            double step = spanX > 18 ? 2.0 : (spanX > 8 ? 1.0 : 0.5);

            var minorCol = dark ? SD.Color.FromArgb(255, 24, 34, 52) : SD.Color.FromArgb(255, 238, 242, 248);
            var majorCol = dark ? SD.Color.FromArgb(255, 34, 48, 72) : SD.Color.FromArgb(255, 219, 228, 240);
            var axisCol  = dark ? SD.Color.FromArgb(255, 100, 122, 156) : SD.Color.FromArgb(255, 71, 85, 105);
            var lblCol   = dark ? SD.Color.FromArgb(255, 138, 156, 184) : SD.Color.FromArgb(255, 100, 116, 139);

            using (var penMinor = new Pen(minorCol, 1f))
            using (var penMajor = new Pen(majorCol, 1f))
            using (var penAxis  = new Pen(axisCol, 1.8f))
            using (var lblBrush = new SolidBrush(lblCol))
            using (var font     = new SD.Font(FontFamily.GenericSansSerif, 10f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                double halfStep = step * 0.5;
                for (double gx = Math.Ceiling(st.XMin / halfStep) * halfStep; gx <= st.XMax; gx += halfStep)
                {
                    float px = ToPx(gx);
                    g.DrawLine(penMinor, px, 0, px, h);
                }
                for (double gy = Math.Ceiling(st.YMin / halfStep) * halfStep; gy <= st.YMax; gy += halfStep)
                {
                    float py = ToPy(gy);
                    g.DrawLine(penMinor, 0, py, w, py);
                }

                float axY = Math.Clamp(ToPy(0), 16, h - 22);
                float axX = Math.Clamp(ToPx(0), 28, w - 24);

                for (double gx = Math.Ceiling(st.XMin / step) * step; gx <= st.XMax; gx += step)
                {
                    float px = ToPx(gx);
                    g.DrawLine(penMajor, px, 0, px, h);
                    if (Math.Abs(gx) > 1e-6 && px > 24 && px < w - 20)
                    {
                        string t = Math.Abs(gx - Math.Round(gx)) < 1e-4
                            ? ((int)Math.Round(gx)).ToString(CultureInfo.InvariantCulture)
                            : gx.ToString("0.0", CultureInfo.InvariantCulture);
                        g.DrawString(t, font, lblBrush, px - 8, axY + 4);
                    }
                }
                for (double gy = Math.Ceiling(st.YMin / step) * step; gy <= st.YMax; gy += step)
                {
                    float py = ToPy(gy);
                    g.DrawLine(penMajor, 0, py, w, py);
                    if (Math.Abs(gy) > 1e-6 && py > 12 && py < h - 18)
                    {
                        string t = Math.Abs(gy - Math.Round(gy)) < 1e-4
                            ? ((int)Math.Round(gy)).ToString(CultureInfo.InvariantCulture)
                            : gy.ToString("0.0", CultureInfo.InvariantCulture);
                        g.DrawString(t, font, lblBrush, axX + 5, py - 7);
                    }
                }

                float y0 = ToPy(0), x0 = ToPx(0);
                if (y0 >= 0 && y0 <= h) g.DrawLine(penAxis, 0, y0, w, y0);
                if (x0 >= 0 && x0 <= w) g.DrawLine(penAxis, x0, 0, x0, h);
                g.DrawString("x", font, lblBrush, w - 16, axY - 16);
                g.DrawString("y", font, lblBrush, axX + 6, 6);
            }

            // 2. Integral area shading under f1(x) on [IntA, IntB]
            var f1 = st.Slots[0];
            if (st.ShowIntegral && f1.Visible && f1.Node != null && st.IntB > st.IntA)
            {
                var poly = new List<PointF>();
                int n = 96;
                float yZero = Math.Clamp(ToPy(0), -20, h + 20);
                poly.Add(new PointF(ToPx(st.IntA), yZero));
                bool ok = true;
                for (int i = 0; i <= n; i++)
                {
                    double x = st.IntA + (st.IntB - st.IntA) * i / n;
                    double y = MathParser.EvalSafe(f1.Node, x);
                    if (double.IsNaN(y) || Math.Abs(y) > 1e4) { ok = false; break; }
                    poly.Add(new PointF(ToPx(x), Math.Clamp(ToPy(y), -20, h + 20)));
                }
                poly.Add(new PointF(ToPx(st.IntB), yZero));
                if (ok && poly.Count >= 4)
                {
                    using var fillBrush = new SolidBrush(FromRgb(f1.ColorRgb, dark ? 52 : 44));
                    g.FillPolygon(fillBrush, poly.ToArray());
                    using var boundPen = new Pen(FromRgb(f1.ColorRgb, 130), 1.2f) { DashStyle = DashStyle.Dash };
                    g.DrawLine(boundPen, ToPx(st.IntA), yZero, ToPx(st.IntA), poly[1].Y);
                    g.DrawLine(boundPen, ToPx(st.IntB), yZero, ToPx(st.IntB), poly[poly.Count - 2].Y);
                }
            }

            // 3. Function curves (f3, f2, f1 so f1 sits crispest on top)
            for (int s = st.Slots.Length - 1; s >= 0; s--)
            {
                var slot = st.Slots[s];
                if (!slot.Visible || slot.Node == null) continue;
                using var pen = new Pen(FromRgb(slot.ColorRgb, 245), s == 0 ? 2.8f : 2.1f);
                var seg = new List<PointF>(256);
                int samples = Math.Max(320, w);
                float prevPy = 0;
                for (int i = 0; i <= samples; i++)
                {
                    double x = st.XMin + (st.XMax - st.XMin) * i / samples;
                    double y = MathParser.EvalSafe(slot.Node, x);
                    float px = ToPx(x);
                    float py = double.IsNaN(y) ? float.NaN : ToPy(y);
                    bool bad = float.IsNaN(py) || py < -h * 1.5f || py > h * 2.5f || (seg.Count > 0 && Math.Abs(py - prevPy) > h * 0.75f);
                    if (bad)
                    {
                        if (seg.Count >= 2) g.DrawLines(pen, seg.ToArray());
                        seg.Clear();
                    }
                    else
                    {
                        seg.Add(new PointF(px, py));
                        prevPy = py;
                    }
                }
                if (seg.Count >= 2) g.DrawLines(pen, seg.ToArray());
            }

            // 4. Real root markers on f1(x)
            if (f1.Visible && f1.Node != null)
            {
                var roots = CalculusEngine.FindRoots(f1.Node, st.XMin, st.XMax);
                using var ringPen = new Pen(SD.Color.FromArgb(255, 245, 158, 11), 2.2f);
                using var innerBrush = new SolidBrush(dark ? SD.Color.FromArgb(255, 13, 19, 31) : SD.Color.White);
                float ry = ToPy(0);
                foreach (double r in roots)
                {
                    float rx = ToPx(r);
                    if (rx >= 6 && rx <= w - 6 && ry >= 6 && ry <= h - 6)
                    {
                        g.FillEllipse(innerBrush, rx - 4.5f, ry - 4.5f, 9f, 9f);
                        g.DrawEllipse(ringPen, rx - 4.5f, ry - 4.5f, 9f, 9f);
                    }
                }
            }

            // 5. Probe point & tangent line on f1(x)
            if (st.ShowTangent && f1.Visible && f1.Node != null)
            {
                double x0 = st.ProbeX;
                double y0 = MathParser.EvalSafe(f1.Node, x0);
                double m = CalculusEngine.Derivative(f1.Node, x0);
                if (!double.IsNaN(y0) && !double.IsNaN(m))
                {
                    float px0 = ToPx(x0), py0 = ToPy(y0);
                    double dx = (st.XMax - st.XMin) * 0.16;
                    float tx1 = ToPx(x0 - dx), ty1 = ToPy(y0 - m * dx);
                    float tx2 = ToPx(x0 + dx), ty2 = ToPy(y0 + m * dx);

                    using var vPen = new Pen(SD.Color.FromArgb(90, 244, 63, 94), 1.2f) { DashStyle = DashStyle.Dot };
                    g.DrawLine(vPen, px0, ToPy(0), px0, py0);

                    using var tanPen = new Pen(SD.Color.FromArgb(235, 244, 63, 94), 2.0f);
                    g.DrawLine(tanPen, tx1, ty1, tx2, ty2);

                    using var glowBrush = new SolidBrush(SD.Color.FromArgb(75, 244, 63, 94));
                    using var dotBrush  = new SolidBrush(SD.Color.FromArgb(255, 244, 63, 94));
                    using var rimPen    = new Pen(SD.Color.White, 1.8f);
                    g.FillEllipse(glowBrush, px0 - 9f, py0 - 9f, 18f, 18f);
                    g.FillEllipse(dotBrush, px0 - 5f, py0 - 5f, 10f, 10f);
                    g.DrawEllipse(rimPen, px0 - 5f, py0 - 5f, 10f, 10f);
                }
            }
        }

        Cache[key] = sdBmp;
        return sdBmp;
    }
}
