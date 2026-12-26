using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using Adwam.Core;
using SD = System.Drawing;

namespace Adwam.UI;

/// <summary>
/// Adwam's 3 signature architectural color themes (Zamrud, Emas Pasir, Nila Malam)
/// in both Dark and Light variants.
/// </summary>
public sealed class AdwamPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Card, Line, Ink, Muted, Faint, Accent, AccentSoft, Gold, OnAccent, HeroTop, HeroBot, Danger, Good;

    public static AdwamPalette Of(ColorThemeKind kind, bool dark) => (kind, dark) switch
    {
        (ColorThemeKind.Zamrud, true) => new AdwamPalette
        {
            Dark = true, Bg = 0x081512, Surface = 0x0E201C, Raised = 0x152E28, Card = 0x112722, Line = 0x1F3E36,
            Ink = 0xEEF4EF, Muted = 0x97B3A9, Faint = 0x5A796F, Accent = 0x62C9A2, AccentSoft = 0x1A3D31,
            Gold = 0xDFBA5E, OnAccent = 0x071A14, HeroTop = 0x10352B, HeroBot = 0x0A1F19, Danger = 0xE26A6A, Good = 0x5CC98D
        },
        (ColorThemeKind.Zamrud, false) => new AdwamPalette
        {
            Dark = false, Bg = 0xEDF3EE, Surface = 0xF8FBF8, Raised = 0xFFFFFF, Card = 0xF3F7F3, Line = 0xCFDCD2,
            Ink = 0x112922, Muted = 0x4E6A60, Faint = 0x859E94, Accent = 0x136E52, AccentSoft = 0xD7ECE3,
            Gold = 0x9B7420, OnAccent = 0xFFFFFF, HeroTop = 0x134A3A, HeroBot = 0x0C3228, Danger = 0xC23D3D, Good = 0x1C7C52
        },
        (ColorThemeKind.EmasPasir, true) => new AdwamPalette
        {
            Dark = true, Bg = 0x14110D, Surface = 0x1D1812, Raised = 0x2A231B, Card = 0x221C15, Line = 0x3A3024,
            Ink = 0xF5EFE6, Muted = 0xB8AA95, Faint = 0x7A6D5C, Accent = 0xE2B86B, AccentSoft = 0x372B19,
            Gold = 0xECC678, OnAccent = 0x1B140A, HeroTop = 0x332717, HeroBot = 0x1C150D, Danger = 0xE26D62, Good = 0x72C287
        },
        (ColorThemeKind.EmasPasir, false) => new AdwamPalette
        {
            Dark = false, Bg = 0xF6F1E7, Surface = 0xFCF9F3, Raised = 0xFFFFFF, Card = 0xF3ECE0, Line = 0xDFD4C0,
            Ink = 0x261D12, Muted = 0x6F5E48, Faint = 0x9E8E78, Accent = 0x8F631F, AccentSoft = 0xEFE2CA,
            Gold = 0x9A6D1D, OnAccent = 0xFFFFFF, HeroTop = 0x5B3F19, HeroBot = 0x3D2A11, Danger = 0xBD3F36, Good = 0x2A7C4E
        },
        (ColorThemeKind.NilaMalam, true) => new AdwamPalette
        {
            Dark = true, Bg = 0x09101E, Surface = 0x101A2E, Raised = 0x182642, Card = 0x131F36, Line = 0x243658,
            Ink = 0xEDF2FB, Muted = 0x94A7C6, Faint = 0x5C6F91, Accent = 0x7EA8F2, AccentSoft = 0x1B2E52,
            Gold = 0xDEC176, OnAccent = 0x091326, HeroTop = 0x172A4D, HeroBot = 0x0E1A33, Danger = 0xE46C72, Good = 0x61C99B
        },
        _ => new AdwamPalette
        {
            Dark = false, Bg = 0xECF0F8, Surface = 0xF8FAFD, Raised = 0xFFFFFF, Card = 0xF1F4FA, Line = 0xCDD6E6,
            Ink = 0x121E36, Muted = 0x4E5F80, Faint = 0x8393B0, Accent = 0x264E94, AccentSoft = 0xDAE4F7,
            Gold = 0x987424, OnAccent = 0xFFFFFF, HeroTop = 0x1C3463, HeroBot = 0x122242, Danger = 0xC13E44, Good = 0x1E7B57
        }
    };
}

public enum Glyph
{
    Today, Salat, Duas, Memorize, Settings,
    Qibla, Mosque, Calendar, Fasting, Location, Timetable,
    Search, Play, Pause, Stop, Repeat, Check, Star, StarFilled,
    Plus, Minus, Back, Next, Sun, Moon, Book, Counter, Copy, Compass, Travel
}

/// <summary>
/// Cached System.Drawing renderer for shaped RTL Arabic script (rustybuzz on
/// Buitenzorg OS, GDI+ on Windows), architectural Masjid Art crowns, 3 Qibla
/// compass dial styles (Tetesan, Cincin, Bintang), and anti-aliased icons.
/// </summary>
public static class Art
{
    static PrivateFontCollection _fonts;
    static bool _tried;
    public static bool Available { get; private set; } = true;
    public static string Problem = "";

    public static readonly string[] ArabicFaces = { "Scheherazade New", "Amiri Quran", "Noto Naskh Arabic" };
    static readonly string[] FontFiles = { "SCHEHER.TTF", "AMIRIQ.TTF", "NASKH.TTF" };

    public static void Init(string fontDir)
    {
        if (_tried) return;
        _tried = true;
        try
        {
            _fonts = new PrivateFontCollection();
            if (!string.IsNullOrEmpty(fontDir))
            {
                foreach (var f in FontFiles)
                {
                    string p = Path.Combine(fontDir, f);
                    if (File.Exists(p)) _fonts.AddFontFile(p);
                }
            }
            using var probe = new SD.Bitmap(4, 4);
            using var g = Graphics.FromImage(probe);
            g.Clear(SD.Color.Black);
        }
        catch (Exception e)
        {
            Available = false;
            Problem = e.GetType().Name + ": " + e.Message;
        }
    }

    static FontFamily Family(string name)
    {
        if (_fonts != null)
            foreach (var f in _fonts.Families)
                if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
        try { return new FontFamily(name); }
        catch { return FontFamily.GenericSerif; }
    }

    static readonly Dictionary<string, SD.Font> _fontCache = new Dictionary<string, SD.Font>();

    static SD.Font FontOf(string family, float px, bool bold = false)
    {
        string key = family + "|" + px + "|" + bold;
        if (_fontCache.TryGetValue(key, out var f)) return f;
        try { f = new SD.Font(Family(family), px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        catch { f = new SD.Font(FontFamily.GenericSansSerif, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        _fontCache[key] = f;
        return f;
    }

    public static SD.Color C(int rgb) => SD.Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    public static SD.Color C(int rgb, int a) => SD.Color.FromArgb(Math.Clamp(a, 0, 255), (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static int Mix(int a, int b, int pct)
    {
        int ar = (a >> 16) & 0xFF, ag = (a >> 8) & 0xFF, ab = a & 0xFF;
        int br = (b >> 16) & 0xFF, bg = (b >> 8) & 0xFF, bb = b & 0xFF;
        int r = ar + (br - ar) * pct / 100;
        int g = ag + (bg - ag) * pct / 100;
        int bl = ab + (bb - ab) * pct / 100;
        return (Math.Clamp(r, 0, 255) << 16) | (Math.Clamp(g, 0, 255) << 8) | Math.Clamp(bl, 0, 255);
    }

    // ---- Bounded LRU bitmap cache ----
    sealed class Entry { public SD.Bitmap Pic; public long Used; public int Px; }
    static readonly Dictionary<string, Entry> _cache = new Dictionary<string, Entry>();
    static long _tick, _pixels;
    const long Budget = 4_500_000;

    static SD.Bitmap Cached(string key) { if (_cache.TryGetValue(key, out var e)) { e.Used = ++_tick; return e.Pic; } return null; }

    static SD.Bitmap Keep(string key, SD.Bitmap b)
    {
        int px = b.Width * b.Height;
        while (_pixels + px > Budget && _cache.Count > 0)
        {
            string old = null; long least = long.MaxValue;
            foreach (var kv in _cache) if (kv.Value.Used < least) { least = kv.Value.Used; old = kv.Key; }
            _pixels -= _cache[old].Px;
            _cache.Remove(old);
        }
        _cache[key] = new Entry { Pic = b, Used = ++_tick, Px = px };
        _pixels += px;
        return b;
    }

    public static int CachedCount => _cache.Count;

    static StringFormat Rtl(StringAlignment align) =>
        new StringFormat(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoClip)
        { Alignment = align, LineAlignment = StringAlignment.Near };

    /// <summary>Shaped RTL Arabic block rendered over `bg`.</summary>
    public static SD.Bitmap Arabic(string text, int width, string face, int px, int ink, int bg, bool center = false)
    {
        if (!Available || string.IsNullOrWhiteSpace(text) || width < 40) return null;
        string key = $"AR|{text.GetHashCode()}|{text.Length}|{width}|{face}|{px}|{ink:X6}|{bg:X6}|{center}";
        var hit = Cached(key);
        if (hit != null) return hit;

        var font = FontOf(face, px);
        var fmt = Rtl(center ? StringAlignment.Center : StringAlignment.Near);
        int h;
        using (var probe = new SD.Bitmap(1, 1))
        using (var g0 = Graphics.FromImage(probe))
            h = (int)Math.Ceiling(g0.MeasureString(text, font, width, fmt).Height) + px / 3;
        var b = new SD.Bitmap(width, Math.Max(px + 8, h));
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(bg));
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using var br = new SolidBrush(C(ink));
            g.DrawString(text, font, br, new RectangleF(0, px / 6f, width, h), fmt);
        }
        return Keep(key, b);
    }

    /// <summary>Architectural Masjid Art silhouette banner for the Today Hero card.</summary>
    public static SD.Bitmap MasjidCrown(int width, int height, AdwamPalette p, MasjidShapeKind shape)
    {
        if (!Available || width < 100 || height < 60) return null;
        string key = $"MC|{width}|{height}|{p.HeroTop:X6}|{p.HeroBot:X6}|{p.Gold:X6}|{shape}";
        var hit = Cached(key);
        if (hit != null) return hit;

        var b = new SD.Bitmap(width, height);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var grad = new LinearGradientBrush(new Rectangle(0, 0, width, height), C(p.HeroTop), C(p.HeroBot), LinearGradientMode.Vertical))
                g.FillRectangle(grad, 0, 0, width, height);

            // Soft celestial glow top-right
            float gx = width - 90, gy = 36;
            for (int r = 72; r >= 12; r -= 12)
            {
                using var glow = new SolidBrush(C(p.Gold, 10 + (72 - r) / 4));
                g.FillEllipse(glow, gx - r, gy - r, r * 2, r * 2);
            }
            // Crescent moon
            using (var moon = new SolidBrush(C(p.Gold, 220)))
                g.FillEllipse(moon, gx - 12, gy - 12, 24, 24);
            using (var cut = new SolidBrush(C(p.HeroTop)))
                g.FillEllipse(cut, gx - 6, gy - 15, 22, 22);

            // Subtle geometric stars
            using (var starPen = new Pen(C(p.Gold, 50), 1f))
            {
                DrawOctagram(g, starPen, width - 190, 32, 9);
                DrawOctagram(g, starPen, width - 250, 58, 6);
                DrawOctagram(g, starPen, width - 40, 86, 7);
            }

            // Masjid architectural silhouette on the right half
            int silColor = Mix(p.HeroBot, 0x000000, 32);
            int rimColor = p.Gold;
            using var sil = new SolidBrush(C(silColor, 210));
            using var rim = new Pen(C(rimColor, 115), 1.3f);
            float baseY = height;
            float cx = width - 140;

            if (shape == MasjidShapeKind.Kubah)
            {
                // Twin minarets
                g.FillRectangle(sil, cx - 84, baseY - 82, 12, 82);
                g.FillPolygon(sil, new[] { new PointF(cx - 86, baseY - 82), new PointF(cx - 78, baseY - 102), new PointF(cx - 70, baseY - 82) });
                g.FillRectangle(sil, cx + 72, baseY - 82, 12, 82);
                g.FillPolygon(sil, new[] { new PointF(cx + 70, baseY - 82), new PointF(cx + 78, baseY - 102), new PointF(cx + 86, baseY - 82) });
                // Side domes
                g.FillPie(sil, cx - 68, baseY - 56, 36, 36, 180, 180);
                g.FillPie(sil, cx + 32, baseY - 56, 36, 36, 180, 180);
                // Main grand dome
                g.FillPie(sil, cx - 42, baseY - 88, 84, 78, 180, 180);
                g.DrawArc(rim, cx - 42, baseY - 88, 84, 78, 180, 180);
                g.FillRectangle(sil, cx - 68, baseY - 49, 136, 49);
                g.DrawLine(rim, cx, baseY - 102, cx, baseY - 88);
                // Illuminated arch windows
                using var win = new SolidBrush(C(p.Gold, 80));
                for (int i = -2; i <= 2; i++)
                {
                    float wx = cx + i * 22 - 5;
                    g.FillPie(win, wx, baseY - 30, 10, 12, 180, 180);
                    g.FillRectangle(win, wx, baseY - 24, 10, 14);
                }
            }
            else if (shape == MasjidShapeKind.LengkungMadinah)
            {
                // Colonnade of pointed Madinah arches
                float startX = width - 270;
                for (int i = 0; i < 6; i++)
                {
                    float ax = startX + i * 44;
                    g.FillRectangle(sil, ax, baseY - 52, 42, 52);
                    g.DrawArc(rim, ax + 4, baseY - 72, 34, 40, 180, 180);
                    g.FillPie(sil, ax + 4, baseY - 72, 34, 40, 180, 180);
                    using var inner = new SolidBrush(C(p.Gold, 45));
                    g.FillPie(inner, ax + 11, baseY - 44, 20, 22, 180, 180);
                    g.FillRectangle(inner, ax + 11, baseY - 33, 20, 22);
                }
            }
            else
            {
                // Geometric octagram sanctuary crown
                using var bigPen = new Pen(C(p.Gold, 110), 1.6f);
                DrawOctagram(g, bigPen, cx, baseY - 52, 44);
                DrawOctagram(g, rim, cx, baseY - 52, 30);
                DrawOctagram(g, rim, cx - 76, baseY - 28, 22);
                DrawOctagram(g, rim, cx + 76, baseY - 28, 22);
            }
            // Gold hairline bottom trim
            using var trim = new Pen(C(p.Gold, 90), 1f);
            g.DrawLine(trim, 0, height - 1, width, height - 1);
        }
        return Keep(key, b);
    }

    /// <summary>Qibla Compass rendered in all 3 authentic Adwam dial styles: Tetesan, Cincin, Bintang.</summary>
    public static SD.Bitmap QiblaCompass(int size, double bearingDeg, QiblaDialKind dial, AdwamPalette p)
    {
        if (!Available || size < 100) return null;
        string key = $"QC|{size}|{(int)Math.Round(bearingDeg * 10)}|{dial}|{p.Surface:X6}|{p.Accent:X6}|{p.Gold:X6}";
        var hit = Cached(key);
        if (hit != null) return hit;

        var b = new SD.Bitmap(size, size);
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(p.Surface));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            float cx = size / 2f, cy = size / 2f;
            float r = size / 2f - 18f;

            // Outer double-bezel ring
            using (var outerFill = new SolidBrush(C(p.Bg)))
                g.FillEllipse(outerFill, cx - r - 6, cy - r - 6, (r + 6) * 2, (r + 6) * 2);
            using (var ringPen = new Pen(C(p.Line), 2f))
                g.DrawEllipse(ringPen, cx - r - 6, cy - r - 6, (r + 6) * 2, (r + 6) * 2);
            using (var innerFill = new SolidBrush(C(p.Card)))
                g.FillEllipse(innerFill, cx - r, cy - r, r * 2, r * 2);
            using (var goldRim = new Pen(C(p.Gold, 110), 1.5f))
                g.DrawEllipse(goldRim, cx - r, cy - r, r * 2, r * 2);

            // Degree ticks (every 5°, major every 30°)
            for (int deg = 0; deg < 360; deg += 5)
            {
                double rad = (deg - 90) * Math.PI / 180.0;
                bool major = deg % 30 == 0;
                float r1 = r - (major ? 14 : 7);
                float r2 = r - 3;
                using var tp = new Pen(C(major ? p.Muted : p.Line), major ? 1.6f : 1f);
                g.DrawLine(tp, cx + (float)(Math.Cos(rad) * r1), cy + (float)(Math.Sin(rad) * r1),
                               cx + (float)(Math.Cos(rad) * r2), cy + (float)(Math.Sin(rad) * r2));
            }

            // Cardinal letters U / T / S / B
            var cf = FontOf("Plus Jakarta Sans", 13, true);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            (string lbl, double ang, int col)[] cards =
            {
                ("U", -90, p.Danger), ("T", 0, p.Muted), ("S", 90, p.Muted), ("B", 180, p.Muted)
            };
            foreach (var (lbl, ang, col) in cards)
            {
                double rad = ang * Math.PI / 180.0;
                float lx = cx + (float)(Math.Cos(rad) * (r - 28));
                float ly = cy + (float)(Math.Sin(rad) * (r - 28));
                using var br = new SolidBrush(C(col));
                g.DrawString(lbl, cf, br, lx, ly, sf);
            }

            double qRad = (bearingDeg - 90.0) * Math.PI / 180.0;
            float qx = cx + (float)(Math.Cos(qRad) * (r - 44));
            float qy = cy + (float)(Math.Sin(qRad) * (r - 44));

            if (dial == QiblaDialKind.Cincin)
            {
                // Ring highlight arc sweeping around Qibla bearing
                using var arcBg = new Pen(C(p.Line), 8f);
                g.DrawEllipse(arcBg, cx - (r - 48), cy - (r - 48), (r - 48) * 2, (r - 48) * 2);
                using var arcFg = new Pen(C(p.Gold), 8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(arcFg, cx - (r - 48), cy - (r - 48), (r - 48) * 2, (r - 48) * 2, (float)(bearingDeg - 90 - 22), 44f);
                using var ptr = new Pen(C(p.Accent), 2.5f);
                g.DrawLine(ptr, cx, cy, qx, qy);
            }
            else if (dial == QiblaDialKind.Bintang)
            {
                // 8-point geometric Islamic star centered in compass
                using var sp = new Pen(C(p.Gold, 100), 1.4f);
                DrawOctagram(g, sp, cx, cy, r * 0.42f);
                using var ptr = new Pen(C(p.Gold), 3f) { EndCap = LineCap.ArrowAnchor };
                g.DrawLine(ptr, cx, cy, qx, qy);
            }
            else
            {
                // Tetesan (Teardrop): sleek filled compass needle pointing to Kaaba
                double perp = qRad + Math.PI / 2.0;
                float bw = 11f;
                var tip = new PointF(qx, qy);
                var left = new PointF(cx + (float)(Math.Cos(perp) * bw), cy + (float)(Math.Sin(perp) * bw));
                var right = new PointF(cx - (float)(Math.Cos(perp) * bw), cy - (float)(Math.Sin(perp) * bw));
                var tail = new PointF(cx - (float)(Math.Cos(qRad) * 28), cy - (float)(Math.Sin(qRad) * 28));
                using (var nb = new SolidBrush(C(p.Gold)))
                    g.FillPolygon(nb, new[] { tip, left, right });
                using (var tb = new SolidBrush(C(p.Line)))
                    g.FillPolygon(tb, new[] { tail, left, right });
            }

            // Kaaba cube marker on rim at Qibla bearing
            float kx = cx + (float)(Math.Cos(qRad) * (r - 12));
            float ky = cy + (float)(Math.Sin(qRad) * (r - 12));
            using (var kb = new SolidBrush(C(0x141414)))
                g.FillRectangle(kb, kx - 7, ky - 7, 14, 14);
            using (var kp = new Pen(C(p.Gold), 2f))
                g.DrawRectangle(kp, kx - 7, ky - 7, 14, 14);
            using (var band = new Pen(C(p.Gold), 1.5f))
                g.DrawLine(band, kx - 7, ky - 2, kx + 7, ky - 2);

            // Center pivot
            using (var piv = new SolidBrush(C(p.Accent)))
                g.FillEllipse(piv, cx - 7, cy - 7, 14, 14);
            using (var pivIn = new SolidBrush(C(p.Bg)))
                g.FillEllipse(pivIn, cx - 3, cy - 3, 6, 6);
        }
        return Keep(key, b);
    }

    static void DrawOctagram(Graphics g, Pen pen, float cx, float cy, float r)
    {
        DrawPoly(g, pen, cx, cy, r, 4, Math.PI / 4.0);
        DrawPoly(g, pen, cx, cy, r, 4, 0);
    }

    static void DrawPoly(Graphics g, Pen pen, float cx, float cy, float r, int sides, double start)
    {
        var pts = new PointF[sides];
        for (int i = 0; i < sides; i++)
        {
            double a = start + i * 2 * Math.PI / sides;
            pts[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
        }
        g.DrawPolygon(pen, pts);
    }

    /// <summary>Ultra-light, crisp anti-aliased vector UI glyphs.</summary>
    public static SD.Bitmap Icon(Glyph kind, int size, int fg, int bg)
    {
        if (!Available || size < 8) return null;
        string key = $"IC|{kind}|{size}|{fg:X6}|{bg:X6}";
        var hit = Cached(key);
        if (hit != null) return hit;

        var b = new SD.Bitmap(size, size);
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(bg));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = size;
            float pad = s * 0.16f;
            float m = s * 0.5f;
            using var pen = new Pen(C(fg), Math.Max(1.4f, s * 0.085f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var br = new SolidBrush(C(fg));

            switch (kind)
            {
                case Glyph.Today:
                    g.DrawEllipse(pen, m - s * 0.18f, m - s * 0.18f, s * 0.36f, s * 0.36f);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(pen, m + (float)(Math.Cos(a) * s * 0.28f), m + (float)(Math.Sin(a) * s * 0.28f),
                                        m + (float)(Math.Cos(a) * s * 0.39f), m + (float)(Math.Sin(a) * s * 0.39f));
                    }
                    break;
                case Glyph.Salat:
                case Glyph.Mosque:
                    g.DrawArc(pen, pad + s * 0.08f, pad + s * 0.10f, s - 2 * pad - s * 0.16f, s * 0.44f, 180, 180);
                    g.DrawLine(pen, pad, s - pad, s - pad, s - pad);
                    g.DrawLine(pen, pad + s * 0.08f, pad + s * 0.32f, pad + s * 0.08f, s - pad);
                    g.DrawLine(pen, s - pad - s * 0.08f, pad + s * 0.32f, s - pad - s * 0.08f, s - pad);
                    g.DrawLine(pen, m, pad, m, pad + s * 0.10f);
                    break;
                case Glyph.Duas:
                case Glyph.Book:
                    g.DrawRectangle(pen, pad + s * 0.06f, pad, s - 2 * pad - s * 0.12f, s - 2 * pad);
                    g.DrawLine(pen, m, pad + 2, m, s - pad - 2);
                    break;
                case Glyph.Memorize:
                    DrawOctagram(g, pen, m, m, s * 0.34f);
                    break;
                case Glyph.Settings:
                    g.DrawEllipse(pen, m - s * 0.16f, m - s * 0.16f, s * 0.32f, s * 0.32f);
                    g.DrawEllipse(pen, m - s * 0.33f, m - s * 0.33f, s * 0.66f, s * 0.66f);
                    break;
                case Glyph.Qibla:
                case Glyph.Compass:
                    g.DrawEllipse(pen, pad, pad, s - 2 * pad, s - 2 * pad);
                    g.FillPolygon(br, new[] { new PointF(m, pad + 3), new PointF(m + s * 0.12f, m), new PointF(m, s - pad - 3), new PointF(m - s * 0.12f, m) });
                    break;
                case Glyph.Calendar:
                case Glyph.Timetable:
                    g.DrawRectangle(pen, pad, pad + s * 0.08f, s - 2 * pad, s - 2 * pad - s * 0.08f);
                    g.DrawLine(pen, pad, pad + s * 0.30f, s - pad, pad + s * 0.30f);
                    break;
                case Glyph.Fasting:
                case Glyph.Moon:
                    g.FillEllipse(br, pad + s * 0.04f, pad + s * 0.04f, s * 0.62f, s * 0.62f);
                    using (var cut = new SolidBrush(C(bg)))
                        g.FillEllipse(cut, pad + s * 0.24f, pad - s * 0.02f, s * 0.54f, s * 0.54f);
                    break;
                case Glyph.Sun:
                    g.FillEllipse(br, m - s * 0.20f, m - s * 0.20f, s * 0.40f, s * 0.40f);
                    break;
                case Glyph.Location:
                    g.DrawEllipse(pen, m - s * 0.24f, pad, s * 0.48f, s * 0.48f);
                    g.DrawLine(pen, m - s * 0.20f, pad + s * 0.36f, m, s - pad);
                    g.DrawLine(pen, m + s * 0.20f, pad + s * 0.36f, m, s - pad);
                    break;
                case Glyph.Search:
                    g.DrawEllipse(pen, pad, pad, s * 0.48f, s * 0.48f);
                    g.DrawLine(pen, pad + s * 0.42f, pad + s * 0.42f, s - pad, s - pad);
                    break;
                case Glyph.Play:
                    g.FillPolygon(br, new[] { new PointF(pad + s * 0.10f, pad), new PointF(s - pad, m), new PointF(pad + s * 0.10f, s - pad) });
                    break;
                case Glyph.Pause:
                    g.FillRectangle(br, pad + s * 0.08f, pad, s * 0.20f, s - 2 * pad);
                    g.FillRectangle(br, s - pad - s * 0.28f, pad, s * 0.20f, s - 2 * pad);
                    break;
                case Glyph.Stop:
                    g.FillRectangle(br, pad + s * 0.08f, pad + s * 0.08f, s - 2 * pad - s * 0.16f, s - 2 * pad - s * 0.16f);
                    break;
                case Glyph.Repeat:
                    g.DrawArc(pen, pad, pad + s * 0.06f, s - 2 * pad, s - 2 * pad - s * 0.12f, 200, 300);
                    break;
                case Glyph.Check:
                    g.DrawLines(pen, new[] { new PointF(pad + s * 0.04f, m), new PointF(m - s * 0.04f, s - pad - s * 0.06f), new PointF(s - pad, pad + s * 0.08f) });
                    break;
                case Glyph.Star:
                    DrawOctagram(g, pen, m, m, s * 0.32f);
                    break;
                case Glyph.StarFilled:
                    g.FillEllipse(br, m - s * 0.26f, m - s * 0.26f, s * 0.52f, s * 0.52f);
                    break;
                case Glyph.Plus:
                    g.DrawLine(pen, m, pad, m, s - pad);
                    g.DrawLine(pen, pad, m, s - pad, m);
                    break;
                case Glyph.Minus:
                    g.DrawLine(pen, pad, m, s - pad, m);
                    break;
                case Glyph.Back:
                    g.DrawLines(pen, new[] { new PointF(m + s * 0.12f, pad), new PointF(pad + s * 0.08f, m), new PointF(m + s * 0.12f, s - pad) });
                    break;
                case Glyph.Next:
                    g.DrawLines(pen, new[] { new PointF(m - s * 0.12f, pad), new PointF(s - pad - s * 0.08f, m), new PointF(m - s * 0.12f, s - pad) });
                    break;
                case Glyph.Counter:
                    g.DrawEllipse(pen, pad, pad, s - 2 * pad, s - 2 * pad);
                    g.FillEllipse(br, m - s * 0.10f, m - s * 0.10f, s * 0.20f, s * 0.20f);
                    break;
                case Glyph.Copy:
                    g.DrawRectangle(pen, pad, pad, s * 0.48f, s * 0.52f);
                    g.DrawRectangle(pen, pad + s * 0.20f, pad + s * 0.18f, s * 0.48f, s * 0.52f);
                    break;
                case Glyph.Travel:
                    g.DrawLine(pen, pad, m, s - pad, m);
                    g.DrawLines(pen, new[] { new PointF(m, pad + s * 0.08f), new PointF(s - pad, m), new PointF(m, s - pad - s * 0.08f) });
                    break;
            }
        }
        return Keep(key, b);
    }
}
