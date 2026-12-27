using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Buitenzorg.UI;
using SketsaVektor.Core;
using SD = System.Drawing;

namespace SketsaVektor.UI;

public sealed class VektorPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Muted;
    public int Accent, AccentSoft, OnAccent, Gold, Danger;

    public static VektorPalette Of(bool dark) => dark ? new VektorPalette
    {
        Dark = true, Bg = 0x0A0F1A, Surface = 0x121A2B, Raised = 0x1A253D, Line = 0x293A57, LineSoft = 0x1D2A42,
        Ink = 0xF1F5F9, Muted = 0x8BA0BD, Accent = 0x38BDF8, AccentSoft = 0x12314A, OnAccent = 0x061926,
        Gold = 0xF59E0B, Danger = 0xF43F5E
    } : new VektorPalette
    {
        Dark = false, Bg = 0xEEF2F7, Surface = 0xFFFFFF, Raised = 0xF8FAFC, Line = 0xCBD5E1, LineSoft = 0xE2E8F0,
        Ink = 0x0F172A, Muted = 0x526580, Accent = 0x0284C7, AccentSoft = 0xE0F2FE, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, Danger = 0xE11D48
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

public static class VektorArt
{
    static readonly Dictionary<string, SD.Bitmap> Cache = new();
    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    static GraphicsPath RoundedRectPath(RectangleF r, float rad)
    {
        var gp = new GraphicsPath();
        float d = Math.Min(rad * 2f, Math.Min(r.Width, r.Height));
        if (d <= 1f) { gp.AddRectangle(r); return gp; }
        gp.AddArc(r.X, r.Y, d, d, 180, 90);
        gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    static PointF BorderAnchor(VecShape s, float tx, float ty)
    {
        float cx = s.Cx, cy = s.Cy;
        float dx = tx - cx, dy = ty - cy;
        if (Math.Abs(dx) < 0.01f && Math.Abs(dy) < 0.01f) return new PointF(cx, cy);
        float hw = s.W * 0.5f, hh = s.H * 0.5f;
        float scale = Math.Min(hw / Math.Max(0.01f, Math.Abs(dx)), hh / Math.Max(0.01f, Math.Abs(dy)));
        if (s.Kind == ShapeKind.Diamond) scale *= 0.78f;
        return new PointF(cx + dx * scale, cy + dy * scale);
    }

    public static SD.Bitmap RenderCanvas(VectorDocument doc, bool dark, int w, int h)
    {
        w = Math.Max(260, w); h = Math.Max(220, h);
        string key = $"{doc.Revision}:{doc.SelectedId}:{doc.ShowGrid}:{dark}:{w}x{h}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        if (Cache.Count > 8) Cache.Clear();

        var bmp = new SD.Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(dark ? SD.Color.FromArgb(255, 13, 19, 31) : SD.Color.FromArgb(255, 250, 252, 255));

            // 1. Subtle dot/line vector grid
            if (doc.ShowGrid)
            {
                using var pMin = new Pen(dark ? SD.Color.FromArgb(255, 22, 32, 50) : SD.Color.FromArgb(255, 232, 238, 246), 1f);
                for (int gx = 24; gx < w; gx += 24) g.DrawLine(pMin, gx, 0, gx, h);
                for (int gy = 24; gy < h; gy += 24) g.DrawLine(pMin, 0, gy, w, gy);
            }

            float sx = w / 720f, sy = h / 470f;
            float sc = Math.Min(sx, sy);
            float ox = (w - 720f * sc) * 0.5f, oy = (h - 470f * sc) * 0.5f;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(sc, sc);

            // 2. Connectors with curved arrows
            var linkCol = dark ? SD.Color.FromArgb(225, 132, 154, 186) : SD.Color.FromArgb(225, 71, 85, 105);
            using var lblFont = new SD.Font(FontFamily.GenericSansSerif, 10f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var lblBg   = new SolidBrush(dark ? SD.Color.FromArgb(220, 18, 26, 43) : SD.Color.FromArgb(230, 255, 255, 255));
            using var lblBr   = new SolidBrush(dark ? SD.Color.FromArgb(255, 203, 213, 225) : SD.Color.FromArgb(255, 51, 65, 85));

            foreach (var l in doc.Links)
            {
                var a = doc.Find(l.FromId); var b = doc.Find(l.ToId);
                if (a == null || b == null) continue;
                var p1 = BorderAnchor(a, b.Cx, b.Cy);
                var p2 = BorderAnchor(b, a.Cx, a.Cy);
                using var pen = new Pen(linkCol, 2.0f);
                if (l.Dashed) pen.DashStyle = DashStyle.Dash;
                g.DrawLine(pen, p1, p2);

                // Arrowhead at p2
                float ang = (float)Math.Atan2(p2.Y - p1.Y, p2.X - p1.X);
                float al = 9.5f;
                var a1 = new PointF(p2.X - al * (float)Math.Cos(ang - 0.42f), p2.Y - al * (float)Math.Sin(ang - 0.42f));
                var a2 = new PointF(p2.X - al * (float)Math.Cos(ang + 0.42f), p2.Y - al * (float)Math.Sin(ang + 0.42f));
                using var arrBr = new SolidBrush(linkCol);
                g.FillPolygon(arrBr, new[] { p2, a1, a2 });

                if (!string.IsNullOrEmpty(l.Label))
                {
                    float mx = (p1.X + p2.X) * 0.5f, my = (p1.Y + p2.Y) * 0.5f;
                    var sz = g.MeasureString(l.Label, lblFont);
                    g.FillRectangle(lblBg, mx - sz.Width * 0.5f - 4, my - sz.Height * 0.5f - 1, sz.Width + 8, sz.Height + 2);
                    g.DrawString(l.Label, lblFont, lblBr, mx - sz.Width * 0.5f, my - sz.Height * 0.5f);
                }
            }

            // 3. Shapes + Selection Handles
            using var fTitle = new SD.Font(FontFamily.GenericSansSerif, 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fSub   = new SD.Font(FontFamily.GenericSansSerif, 10f, FontStyle.Regular, GraphicsUnit.Pixel);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            foreach (var s in doc.Shapes)
            {
                bool sel = s.Id == doc.SelectedId;
                var rect = new RectangleF(s.X, s.Y, s.W, s.H);
                var fillCol = dark ? SD.Color.FromArgb(245, 22, 31, 49) : SD.Color.FromArgb(250, 255, 255, 255);
                var tintCol = C(s.AccentRgb, dark ? 34 : 26);

                using var fillBr = new SolidBrush(fillCol);
                using var tintBr = new SolidBrush(tintCol);
                using var strokePen = new Pen(C(s.AccentRgb, 255), sel ? 2.8f : 2.0f);

                if (s.Kind == ShapeKind.Diamond)
                {
                    var pts = new[]
                    {
                        new PointF(s.Cx, s.Y), new PointF(s.X + s.W, s.Cy),
                        new PointF(s.Cx, s.Y + s.H), new PointF(s.X, s.Cy)
                    };
                    g.FillPolygon(fillBr, pts);
                    g.FillPolygon(tintBr, pts);
                    g.DrawPolygon(strokePen, pts);
                }
                else if (s.Kind == ShapeKind.Circle)
                {
                    g.FillEllipse(fillBr, rect);
                    g.FillEllipse(tintBr, rect);
                    g.DrawEllipse(strokePen, rect);
                }
                else
                {
                    float rad = s.Kind == ShapeKind.Pill ? s.H * 0.48f : 11f;
                    using var gp = RoundedRectPath(rect, rad);
                    g.FillPath(fillBr, gp);
                    g.FillPath(tintBr, gp);
                    g.DrawPath(strokePen, gp);
                }

                using var tBr = new SolidBrush(dark ? SD.Color.FromArgb(255, 241, 245, 249) : SD.Color.FromArgb(255, 15, 23, 42));
                using var subBr = new SolidBrush(C(s.AccentRgb, 235));
                if (string.IsNullOrEmpty(s.Sub))
                {
                    g.DrawString(s.Label, fTitle, tBr, rect, sf);
                }
                else
                {
                    g.DrawString(s.Label, fTitle, tBr, new RectangleF(s.X + 6, s.Y + s.H * 0.16f, s.W - 12, s.H * 0.42f), sf);
                    g.DrawString(s.Sub, fSub, subBr, new RectangleF(s.X + 6, s.Y + s.H * 0.54f, s.W - 12, s.H * 0.34f), sf);
                }

                if (sel)
                {
                    using var selPen = new Pen(C(0xF59E0B, 220), 1.4f) { DashStyle = DashStyle.Dash };
                    g.DrawRectangle(selPen, s.X - 5, s.Y - 5, s.W + 10, s.H + 10);
                    using var hFill = new SolidBrush(SD.Color.White);
                    using var hRim = new Pen(C(0xF59E0B), 1.6f);
                    float[,] corners = { { s.X - 5, s.Y - 5 }, { s.X + s.W + 5, s.Y - 5 }, { s.X - 5, s.Y + s.H + 5 }, { s.X + s.W + 5, s.Y + s.H + 5 } };
                    for (int ci = 0; ci < 4; ci++)
                    {
                        g.FillRectangle(hFill, corners[ci, 0] - 3.5f, corners[ci, 1] - 3.5f, 7f, 7f);
                        g.DrawRectangle(hRim, corners[ci, 0] - 3.5f, corners[ci, 1] - 3.5f, 7f, 7f);
                    }
                }
            }
        }

        Cache[key] = bmp;
        return bmp;
    }
}
