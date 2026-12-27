using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Buitenzorg.UI;
using PetaPikir.Core;
using SD = System.Drawing;

namespace PetaPikir.UI;

public sealed class MindPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Muted;
    public int Accent, AccentSoft, OnAccent, Gold, Danger;

    public static MindPalette Of(bool dark) => dark ? new MindPalette
    {
        Dark = true, Bg = 0x0A1014, Surface = 0x111B21, Raised = 0x192730, Line = 0x263B47, LineSoft = 0x1C2C36,
        Ink = 0xF1F5F9, Muted = 0x8AA4B5, Accent = 0x10B981, AccentSoft = 0x13382D, OnAccent = 0x041B12,
        Gold = 0xF59E0B, Danger = 0xF43F5E
    } : new MindPalette
    {
        Dark = false, Bg = 0xEFF4F3, Surface = 0xFFFFFF, Raised = 0xF7FAFA, Line = 0xC8D8D5, LineSoft = 0xE1ECEA,
        Ink = 0x0F1F1D, Muted = 0x4E6864, Accent = 0x059669, AccentSoft = 0xD1FAE5, OnAccent = 0xFFFFFF,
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

public static class MindMapArt
{
    static readonly Dictionary<string, SD.Bitmap> Cache = new();
    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    static GraphicsPath PillPath(RectangleF r, float rad)
    {
        var gp = new GraphicsPath();
        float d = Math.Min(rad * 2f, Math.Min(r.Width, r.Height));
        gp.AddArc(r.X, r.Y, d, d, 180, 90);
        gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    public static SD.Bitmap RenderMap(MindMapDoc doc, bool dark, int w, int h)
    {
        w = Math.Max(280, w); h = Math.Max(220, h);
        string key = $"{doc.Revision}:{doc.SelectedId}:{dark}:{w}x{h}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        if (Cache.Count > 8) Cache.Clear();

        var bmp = new SD.Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(dark ? SD.Color.FromArgb(255, 11, 18, 22) : SD.Color.FromArgb(255, 250, 253, 252));

            // Subtle dot grid
            using (var dotBr = new SolidBrush(dark ? SD.Color.FromArgb(255, 26, 40, 48) : SD.Color.FromArgb(255, 214, 226, 224)))
                for (int gx = 20; gx < w; gx += 26)
                    for (int gy = 20; gy < h; gy += 26)
                        g.FillRectangle(dotBr, gx, gy, 2, 2);

            float sc = Math.Min(w / 760f, h / 470f);
            float ox = (w - 760f * sc) * 0.5f, oy = (h - 470f * sc) * 0.5f;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(sc, sc);

            // 1. Organic Bezier Branches
            foreach (var n in doc.Nodes)
            {
                if (n.ParentId == 0) continue;
                var par = doc.Find(n.ParentId);
                if (par == null) continue;
                bool toLeft = n.X < par.X;
                float x1 = par.X + (toLeft ? -par.W * 0.42f : par.W * 0.42f);
                float y1 = par.Y;
                float x2 = n.X + (toLeft ? n.W * 0.46f : -n.W * 0.46f);
                float y2 = n.Y;
                float mx = (x1 + x2) * 0.5f;

                using var pen = new Pen(C(n.ColorRgb, dark ? 205 : 225), n.Depth == 1 ? 3.2f : 2.0f);
                g.DrawBezier(pen, x1, y1, mx, y1, mx, y2, x2, y2);
            }

            // 2. Nodes
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var fRoot   = new SD.Font(FontFamily.GenericSansSerif, 13.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fBranch = new SD.Font(FontFamily.GenericSansSerif, 11.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fLeaf   = new SD.Font(FontFamily.GenericSansSerif, 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);

            foreach (var n in doc.Nodes)
            {
                bool sel = n.Id == doc.SelectedId;
                var rect = new RectangleF(n.X - n.W * 0.5f, n.Y - n.H * 0.5f, n.W, n.H);
                float rad = n.Depth == 0 ? 22f : (n.Depth == 1 ? 14f : 9f);
                using var gp = PillPath(rect, rad);

                if (n.Depth == 0)
                {
                    using var fill = new SolidBrush(C(n.ColorRgb, 255));
                    g.FillPath(fill, gp);
                    using var rim = new Pen(sel ? SD.Color.White : C(0xFDE68A), sel ? 3f : 2f);
                    g.DrawPath(rim, gp);
                    using var tBr = new SolidBrush(SD.Color.FromArgb(255, 10, 18, 22));
                    g.DrawString(n.Text, fRoot, tBr, rect, sf);
                }
                else
                {
                    var baseBg = dark ? SD.Color.FromArgb(248, 17, 27, 33) : SD.Color.FromArgb(255, 255, 255, 255);
                    using var bgBr = new SolidBrush(baseBg);
                    using var tintBr = new SolidBrush(C(n.ColorRgb, n.Depth == 1 ? (dark ? 45 : 30) : (dark ? 20 : 14)));
                    using var pen = new Pen(sel ? C(0xF59E0B) : C(n.ColorRgb), sel ? 2.8f : (n.Depth == 1 ? 2.2f : 1.5f));
                    g.FillPath(bgBr, gp);
                    g.FillPath(tintBr, gp);
                    g.DrawPath(pen, gp);

                    using var tBr = new SolidBrush(dark ? SD.Color.FromArgb(255, 241, 245, 249) : SD.Color.FromArgb(255, 15, 23, 42));
                    g.DrawString(n.Text, n.Depth == 1 ? fBranch : fLeaf, tBr, rect, sf);
                }
            }
        }

        Cache[key] = bmp;
        return bmp;
    }
}
