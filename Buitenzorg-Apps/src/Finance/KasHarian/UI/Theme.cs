using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using Buitenzorg.UI;
using SD = System.Drawing;

namespace KasHarian.UI;

public sealed class KasPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent, Danger, Blue;

    public static KasPalette Of(bool dark) => dark
        ? new KasPalette
        {
            Dark = true, Bg = 0x0A1210, Surface = 0x101C18, Raised = 0x172822, Line = 0x223932,
            Ink = 0xEEF5F2, Muted = 0x8FA9A0, Accent = 0x56C79A, AccentSoft = 0x16392D,
            Gold = 0xE5BE62, OnAccent = 0x071611, Danger = 0xEB6B6B, Blue = 0x62A8F2
        }
        : new KasPalette
        {
            Dark = false, Bg = 0xEDF2F0, Surface = 0xF9FCFA, Raised = 0xFFFFFF, Line = 0xC8D6D1,
            Ink = 0x122620, Muted = 0x4F6960, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF, Danger = 0xC63B3B, Blue = 0x246BB8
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

public static class ExpenseDonutArt
{
    static readonly int[] Colors = { 0x56C79A, 0xE5BE62, 0x62A8F2, 0xEB6B6B, 0xB88CE8, 0x5BC4C9 };
    static SD.Bitmap _cache;
    static string _key = "";
    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap Render(List<(string Label, double Value)> pts, int w, int h, KasPalette p)
    {
        if (w < 140 || h < 160 || pts.Count == 0) return null;
        string k = $"{w}x{h}|{p.Dark}|{pts.Count}|{pts[0].Label}|{pts[0].Value:F0}";
        if (k == _key && _cache != null) return _cache;
        try
        {
            var bmp = new SD.Bitmap(w, h);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(C(p.Surface));

            double tot = 0; foreach (var pt in pts) tot += pt.Value;
            int diam = Math.Min(w - 50, Math.Min(h - 130, 146));
            float cx = w / 2f, cy = 12 + diam / 2f;
            float ang = -90f;
            for (int i = 0; i < Math.Min(pts.Count, 6); i++)
            {
                float sw = (float)(pts[i].Value / Math.Max(1, tot) * 360.0);
                using var br = new SolidBrush(C(Colors[i % Colors.Length]));
                g.FillPie(br, cx - diam / 2f, cy - diam / 2f, diam, diam, ang, Math.Max(2f, sw));
                ang += sw;
            }
            float hole = diam * 0.56f;
            using (var hb = new SolidBrush(C(p.Surface)))
                g.FillEllipse(hb, cx - hole / 2f, cy - hole / 2f, hole, hole);

            string totLbl = (tot / 1_000_000.0).ToString("0.0", CultureInfo.InvariantCulture) + "M";
            using var fBold = new SD.Font(FontFamily.GenericSansSerif, 13f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fSm = new SD.Font(FontFamily.GenericSansSerif, 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var inkBr = new SolidBrush(C(p.Ink));
            using var mutBr = new SolidBrush(C(p.Muted));
            g.DrawString(totLbl, fBold, inkBr, cx - 18, cy - 8);

            int ly = (int)(cy + diam / 2f + 12);
            for (int i = 0; i < Math.Min(pts.Count, 5) && ly + 15 < h; i++)
            {
                using var swBr = new SolidBrush(C(Colors[i % Colors.Length]));
                g.FillRectangle(swBr, 12, ly + 2, 10, 10);
                double pct = pts[i].Value / Math.Max(1, tot) * 100.0;
                string name = pts[i].Label.Length > 15 ? pts[i].Label.Substring(0, 14) + "…" : pts[i].Label;
                g.DrawString($"{name}  {pct:0.0}%", fSm, mutBr, 28, ly);
                ly += 17;
            }
            _key = k; _cache = bmp;
            return bmp;
        }
        catch { return null; }
    }
}
