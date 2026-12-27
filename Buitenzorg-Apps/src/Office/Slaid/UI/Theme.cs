using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Buitenzorg.UI;
using Slaid.Core;
using SD = System.Drawing;

namespace Slaid.UI;

public sealed class SlaidPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent;

    public static SlaidPalette Of(bool dark) => dark
        ? new SlaidPalette
        {
            Dark = true, Bg = 0x0B1210, Surface = 0x111C19, Raised = 0x182723, Line = 0x243A33,
            Ink = 0xEEF5F2, Muted = 0x8FA9A0, Accent = 0x56C79A, AccentSoft = 0x16392D,
            Gold = 0xE5BE62, OnAccent = 0x071611
        }
        : new SlaidPalette
        {
            Dark = false, Bg = 0xEDF2F0, Surface = 0xF9FCFA, Raised = 0xFFFFFF, Line = 0xC8D6D1,
            Ink = 0x122620, Muted = 0x4F6960, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF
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

/// <summary>Anti-aliased 16:9 Slide Canvas Renderer using System.Drawing (RustBCL Skia).</summary>
public static class SlideArt
{
    static SD.Bitmap _cache;
    static string _cacheKey = "";

    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap RenderSlide(Slide slide, int slideNo, int total, DeckTheme theme, int w, int h)
    {
        if (w < 200 || h < 112 || slide == null) return null;
        string key = $"{w}x{h}|{(int)theme}|{slideNo}/{total}|{(int)slide.Layout}|{slide.Eyebrow}|{slide.Title}|{slide.Subtitle}|{slide.Body}";
        if (key == _cacheKey && _cache != null) return _cache;

        try
        {
            var (bg1, bg2, cardBg, ink, mut, acc, gold) = theme switch
            {
                DeckTheme.Sapphire => (0x0C1628, 0x152542, 0x1A2E50, 0xF0F5FC, 0x99B2D4, 0x62A8F2, 0xE8C266),
                DeckTheme.Ivory    => (0xFAFBF8, 0xEDF3EF, 0xFFFFFF, 0x132620, 0x526B62, 0x157354, 0x9C721D),
                _                  => (0x0D1916, 0x152A24, 0x19332B, 0xF0F7F4, 0x92B2A6, 0x56C79A, 0xE5BE62),
            };

            var bmp = new SD.Bitmap(w, h);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            // Atmospheric gradient slide background
            using (var grad = new LinearGradientBrush(new Rectangle(0, 0, w, h), C(bg1), C(bg2), 35f))
                g.FillRectangle(grad, 0, 0, w, h);

            // Subtle decorative geometric accent orb in upper-right corner
            using (var orb = new SolidBrush(C(acc, theme == DeckTheme.Ivory ? 22 : 28)))
                g.FillEllipse(orb, w - h * 0.65f, -h * 0.25f, h * 0.85f, h * 0.85f);
            using (var orb2 = new SolidBrush(C(gold, theme == DeckTheme.Ivory ? 18 : 20)))
                g.FillEllipse(orb2, -h * 0.20f, h * 0.62f, h * 0.55f, h * 0.55f);

            // Top accent ribbon
            using (var topBr = new SolidBrush(C(acc)))
                g.FillRectangle(topBr, 0, 0, w, 5);

            float sc = w / 720f;
            using var fEye   = new SD.Font(FontFamily.GenericSansSerif, Math.Max(9f, 11f * sc), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fHero  = new SD.Font(FontFamily.GenericSansSerif, Math.Max(18f, 36f * sc), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fTitle = new SD.Font(FontFamily.GenericSansSerif, Math.Max(15f, 26f * sc), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fSub   = new SD.Font(FontFamily.GenericSansSerif, Math.Max(11f, 15f * sc), FontStyle.Regular, GraphicsUnit.Pixel);
            using var fBody  = new SD.Font(FontFamily.GenericSansSerif, Math.Max(10f, 13.5f * sc), FontStyle.Regular, GraphicsUnit.Pixel);
            using var fKpiV  = new SD.Font(FontFamily.GenericSansSerif, Math.Max(16f, 28f * sc), FontStyle.Bold, GraphicsUnit.Pixel);
            using var fSmall = new SD.Font(FontFamily.GenericSansSerif, Math.Max(9f, 10.5f * sc), FontStyle.Regular, GraphicsUnit.Pixel);

            using var inkBr  = new SolidBrush(C(ink));
            using var mutBr  = new SolidBrush(C(mut));
            using var accBr  = new SolidBrush(C(acc));
            using var goldBr = new SolidBrush(C(gold));
            using var cardBr = new SolidBrush(C(cardBg, theme == DeckTheme.Ivory ? 235 : 210));
            using var linePen = new Pen(C(acc, 110), 1.4f);

            float mx = 42f * sc;
            float cw = w - mx * 2;

            if (slide.Layout == SlideLayout.Hero)
            {
                g.DrawString(slide.Eyebrow, fEye, accBr, mx, h * 0.24f);
                g.DrawString(slide.Title, fHero, inkBr, mx, h * 0.32f);
                g.DrawLine(new Pen(C(gold), 3f), mx, h * 0.49f, mx + 96f * sc, h * 0.49f);
                g.DrawString(slide.Subtitle, fSub, goldBr, mx, h * 0.54f);
                g.DrawString(slide.Body, fBody, mutBr, mx, h * 0.68f);
            }
            else if (slide.Layout == SlideLayout.Quote)
            {
                g.DrawString(slide.Eyebrow, fEye, accBr, mx, 38f * sc);
                g.DrawString("“", new SD.Font(FontFamily.GenericSansSerif, 54f * sc, FontStyle.Bold, GraphicsUnit.Pixel), goldBr, mx, 68f * sc);
                DrawWrapped(g, slide.Body, fTitle, inkBr, mx + 24f * sc, 112f * sc, cw - 40f * sc, 34f * sc);
                g.DrawLine(new Pen(C(acc), 2.5f), mx + 24f * sc, h - 108f * sc, mx + 120f * sc, h - 108f * sc);
                g.DrawString(slide.Title, fSub, goldBr, mx + 24f * sc, h - 94f * sc);
                g.DrawString(slide.Subtitle, fSmall, mutBr, mx + 24f * sc, h - 72f * sc);
            }
            else if (slide.Layout == SlideLayout.Metrics)
            {
                g.DrawString(slide.Eyebrow, fEye, accBr, mx, 30f * sc);
                g.DrawString(slide.Title, fTitle, inkBr, mx, 50f * sc);
                g.DrawString(slide.Subtitle, fSub, mutBr, mx, 84f * sc);

                var rows = (slide.Body ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
                int cols = 2;
                float gap = 14f * sc;
                float cardW = (cw - gap) / cols;
                float cardH = (h - 165f * sc - gap) / 2f;
                for (int i = 0; i < Math.Min(rows.Length, 4); i++)
                {
                    var parts = rows[i].Split('|');
                    string lbl = parts.Length > 0 ? parts[0].Trim() : "";
                    string val = parts.Length > 1 ? parts[1].Trim() : "";
                    string sub = parts.Length > 2 ? parts[2].Trim() : "";
                    float cx = mx + (i % 2) * (cardW + gap);
                    float cy = 118f * sc + (i / 2) * (cardH + gap);
                    g.FillRectangle(cardBr, cx, cy, cardW, cardH);
                    g.DrawRectangle(linePen, cx, cy, cardW, cardH);
                    g.FillRectangle(i % 2 == 0 ? accBr : goldBr, cx, cy, 4f * sc, cardH);
                    g.DrawString(lbl.ToUpperInvariant(), fSmall, mutBr, cx + 16f * sc, cy + 12f * sc);
                    g.DrawString(val, fKpiV, i % 2 == 0 ? accBr : goldBr, cx + 16f * sc, cy + 32f * sc);
                    g.DrawString(sub, fSmall, inkBr, cx + 16f * sc, cy + cardH - 24f * sc);
                }
            }
            else // Bullets
            {
                g.DrawString(slide.Eyebrow, fEye, accBr, mx, 30f * sc);
                g.DrawString(slide.Title, fTitle, inkBr, mx, 50f * sc);
                g.DrawString(slide.Subtitle, fSub, goldBr, mx, 84f * sc);
                g.DrawLine(linePen, mx, 112f * sc, mx + cw, 112f * sc);

                var lines = (slide.Body ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
                float y = 128f * sc;
                foreach (var ln in lines)
                {
                    if (y > h - 46f * sc) break;
                    g.FillEllipse(accBr, mx, y + 5f * sc, 7f * sc, 7f * sc);
                    y = DrawWrapped(g, ln.Trim(), fBody, inkBr, mx + 18f * sc, y, cw - 20f * sc, 20f * sc) + 10f * sc;
                }
            }

            // Footer
            g.DrawString("Buitenzorg OS · Slaid Studio", fSmall, mutBr, mx, h - 26f * sc);
            string pstr = $"{slideNo} / {total}";
            g.DrawString(pstr, fSmall, goldBr, w - mx - pstr.Length * 6.5f * sc, h - 26f * sc);

            _cacheKey = key;
            _cache = bmp;
            return bmp;
        }
        catch { return null; }
    }

    static float DrawWrapped(Graphics g, string text, SD.Font font, Brush br, float x, float y, float maxW, float lineH)
    {
        int maxCh = Math.Max(18, (int)(maxW / Math.Max(5f, font.Size * 0.54f)));
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string cur = "";
        foreach (var w in words)
        {
            if (cur.Length == 0) cur = w;
            else if (cur.Length + 1 + w.Length <= maxCh) cur += " " + w;
            else { g.DrawString(cur, font, br, x, y); y += lineH; cur = w; }
        }
        if (cur.Length > 0) { g.DrawString(cur, font, br, x, y); y += lineH; }
        return y;
    }
}
