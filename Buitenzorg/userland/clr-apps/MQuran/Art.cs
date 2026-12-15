// Pictures drawn with System.Drawing: the Arabic text (shaped -- on the device
// by RustBCL's rustybuzz, on a PC by GDI+), the illuminated surah headers,
// the basmala and the icons. Each picture is cached; it is painted over the
// colour it will sit on, since a window blit is opaque.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using SD = System.Drawing;

namespace MQuran;

/// <summary>The two colour schemes: Isya (night, malachite and gold leaf) and Subuh (dawn, celadon).</summary>
public sealed class Palette
{
    public int Bg, Surface, Raised, Line, Ink, Muted, Faint, Gold, GoldSoft, Lapis, Wash, Panel, OnGold;
    public bool Dark;

    public static readonly Palette Isya = new Palette
    {
        Dark = true, Bg = 0x0B1A18, Surface = 0x10231F, Raised = 0x163029, Line = 0x21403A, Ink = 0xEAF0EA, Muted = 0x96AEA6,
        Faint = 0x5E7A72, Gold = 0xD9B45A, GoldSoft = 0x8D7537, Lapis = 0x86AEDD, Wash = 0x1E2C20, Panel = 0x0F2C27, OnGold = 0x1A1406,
    };

    public static readonly Palette Subuh = new Palette
    {
        Dark = false, Bg = 0xE9EFE8, Surface = 0xF6F9F4, Raised = 0xFFFFFF, Line = 0xD2DDD4, Ink = 0x142E28, Muted = 0x546E66,
        Faint = 0x8CA29A, Gold = 0x9A7320, GoldSoft = 0xD6C08A, Lapis = 0x2F5F96, Wash = 0xF5ECD2, Panel = 0xDCE8DF, OnGold = 0xFFFDF5,
    };
}

public enum Glyph { Play, Pause, Next, Prev, Mark, Marked, Copy, Settings, Search, Back, Menu, Repeat, Close, Sun, Moon, Book, Download, Plus, Minus, Check }

public static class Art
{
    static PrivateFontCollection _fonts;
    static bool _tried;
    /// <summary>False where System.Drawing cannot draw (a Linux PC has no GDI+): pictures are skipped.</summary>
    public static bool Available { get; private set; } = true;
    public static string Problem = "";

    public static readonly string[] ArabicFaces = { "Scheherazade New", "Amiri Quran", "Noto Naskh Arabic" };
    static readonly string[] Files = { "SCHEHER.TTF", "AMIRIQ.TTF", "NASKH.TTF" };

    public static void Init(string dataDir)
    {
        if (_tried) return;
        _tried = true;
        try
        {
            _fonts = new PrivateFontCollection();
            foreach (var f in Files)
            {
                string p = dataDir + "/" + f;
                if (File.Exists(p)) _fonts.AddFontFile(p);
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
            foreach (var f in _fonts.Families) if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
        return new FontFamily(name);
    }

    static readonly Dictionary<string, SD.Font> _fontCache = new Dictionary<string, SD.Font>();

    static SD.Font FontOf(string family, float px, bool bold = false)
    {
        string key = family + "|" + px + "|" + bold;
        if (_fontCache.TryGetValue(key, out var f)) return f;
        try { f = new SD.Font(Family(family), px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        catch (Exception) { f = new SD.Font(FontFamily.GenericSansSerif, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        _fontCache[key] = f;
        return f;
    }

    static SD.Color C(int rgb) => SD.Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    static SD.Color C(int rgb, int alpha) => SD.Color.FromArgb(alpha, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    // ---- the cache: pictures by key, oldest dropped past a budget -------------------

    sealed class Entry { public SD.Bitmap Pic; public long Used; public int Px; }
    static readonly Dictionary<string, Entry> _cache = new Dictionary<string, Entry>();
    static long _tick, _pixels;
    const long Budget = 6_000_000; // pixels (24 MB)

    static SD.Bitmap Cached(string key) { if (_cache.TryGetValue(key, out var e)) { e.Used = ++_tick; return e.Pic; } return null; }

    static SD.Bitmap Keep(string key, SD.Bitmap b)
    {
        int px = b.Width * b.Height;
        while (_pixels + px > Budget && _cache.Count > 0)
        {
            string old = null; long least = long.MaxValue;
            foreach (var kv in _cache) if (kv.Value.Used < least) { least = kv.Value.Used; old = kv.Key; }
            // not disposed: a view may still hold it for this frame; the collector frees it
            _pixels -= _cache[old].Px;
            _cache.Remove(old);
        }
        _cache[key] = new Entry { Pic = b, Used = ++_tick, Px = px };
        _pixels += px;
        return b;
    }

    public static int CachedPictures => _cache.Count;
    public static void Forget() { _cache.Clear(); _pixels = 0; }

    static StringFormat Rtl(StringAlignment a)
    {
        var f = new StringFormat(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoClip) { Alignment = a, LineAlignment = StringAlignment.Near };
        return f;
    }

    // ---- Arabic -------------------------------------------------------------

    /// <summary>The ayah's Arabic with its end-of-ayah medallion, right aligned in `width`.</summary>
    public static SD.Bitmap Ayah(string text, int number, int width, string face, int px, int ink, int bg) =>
        Ayah(text, number, width, face, px, ink, bg, null, false);

    /// <summary>The same, with the tajwid rules' letters in their colours
    /// (`spans` index into `text`; null = plain).</summary>
    public static SD.Bitmap Ayah(string text, int number, int width, string face, int px, int ink, int bg, TajweedSpan[] spans, bool dark)
    {
        string full = number > 0 ? text + " " + AyahMark(face, number) : text;
        string key = "A|" + full.GetHashCode() + "|" + full.Length + "|" + width + "|" + face + "|" + px + "|" + ink + "|" + bg
            + (spans != null && spans.Length > 0 ? "|T" + Tajweed.Hash(spans) + (dark ? "d" : "l") : "");
        var hit = Cached(key);
        if (hit != null) return hit;
        if (!Available || width < 40) return null;
        var font = FontOf(face, px);
        var fmt = Rtl(StringAlignment.Near);
        int h;
        using (var probe = new SD.Bitmap(1, 1))
        using (var g0 = Graphics.FromImage(probe))
            h = (int)Math.Ceiling(g0.MeasureString(full, font, width, fmt).Height) + px / 3;
        var b = new SD.Bitmap(width, Math.Max(px, h));
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(bg));
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using var br = new SolidBrush(C(ink));
            var box = new RectangleF(0, px / 6, width, h);
            g.DrawString(full, font, br, box, fmt);
            if (spans != null && spans.Length > 0) Colour(g, full, font, box, spans, dark);
        }
        return Keep(key, b);
    }

    /// <summary>Draws each tajwid rule's letters again in its colour: the text
    /// clipped to the cells of those letters. Outer marks first, inner over them;
    /// one draw per (depth, colour), measured 32 ranges at a time (GDI+'s limit).</summary>
    static void Colour(Graphics g, string full, Font font, RectangleF box, TajweedSpan[] spans, bool dark)
    {
        int k = 0;
        while (k < spans.Length)
        {
            int depth = spans[k].Depth, end = k;
            while (end < spans.Length && spans[end].Depth == depth) end++;
            var groups = new Dictionary<int, List<CharacterRange>>();
            var order = new List<int>();
            for (int n = k; n < end; n++)
            {
                var sp = spans[n];
                int col = Tajweed.ColorOf(sp.Code, dark);
                if (col < 0 || sp.Start + sp.Length > full.Length) continue;
                if (!groups.TryGetValue(col, out var list)) { list = new List<CharacterRange>(); groups[col] = list; order.Add(col); }
                list.Add(new CharacterRange(sp.Start, sp.Length));
            }
            foreach (int col in order)
            {
                var ranges = groups[col];
                Region clip = null;
                for (int at = 0; at < ranges.Count; at += 32)
                {
                    var f = Rtl(StringAlignment.Near);
                    f.SetMeasurableCharacterRanges(ranges.GetRange(at, Math.Min(32, ranges.Count - at)).ToArray());
                    foreach (var r in g.MeasureCharacterRanges(full, font, box, f))
                    {
                        if (clip == null) clip = r; else clip.Union(r);
                    }
                }
                if (clip == null) continue;
                g.Clip = clip;
                using (var cb = new SolidBrush(C(col))) g.DrawString(full, font, cb, box, Rtl(StringAlignment.Near));
                g.ResetClip();
            }
            k = end;
        }
    }

    /// <summary>The end-of-ayah sign: Noto Naskh encloses the number in its U+06DD
    /// medallion; Scheherazade and Amiri draw ornate parentheses around it.</summary>
    public static string AyahMark(string face, int number) =>
        face == "Noto Naskh Arabic" ? "\u06DD" + Quran.ArabicDigits(number) : "\uFD3F" + Quran.ArabicDigits(number) + "\uFD3E";

    /// <summary>The basmala, centred, in gold.</summary>
    public static SD.Bitmap Basmala(int width, string face, int px, Palette p, int bg)
    {
        string key = "B|" + width + "|" + face + "|" + px + "|" + p.Gold + "|" + bg;
        var hit = Cached(key);
        if (hit != null) return hit;
        if (!Available) return null;
        var font = FontOf(face, px);
        var fmt = Rtl(StringAlignment.Center);
        int h;
        using (var probe = new SD.Bitmap(1, 1))
        using (var g0 = Graphics.FromImage(probe))
            h = (int)Math.Ceiling(g0.MeasureString(Quran.Basmala, font, width, fmt).Height) + px / 3;
        var b = new SD.Bitmap(width, h);
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(bg));
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using var br = new SolidBrush(C(p.Dark ? p.Ink : p.Ink));
            g.DrawString(Quran.Basmala, font, br, new RectangleF(0, px / 6, width, h), fmt);
        }
        return Keep(key, b);
    }

    // ---- the illuminated surah header (sarlauh) -------------------------------------

    /// <summary>A band framed in gold with an eight-point-star border and a cartouche
    /// holding the surah's Arabic name; its Latin name and meaning either side.</summary>
    public static SD.Bitmap Header(Surah s, int width, Palette p, string face, bool english)
    {
        int h = width < 520 ? 150 : 132;
        string key = "H|" + s.Number + "|" + width + "|" + p.Dark + "|" + face + "|" + english;
        var hit = Cached(key);
        if (hit != null) return hit;
        if (!Available || width < 200) return null;
        var b = new SD.Bitmap(width, h);
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(p.Bg));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            var band = new RectangleF(1.5f, 6.5f, width - 3, h - 13);
            using (var path = Rounded(band, 16))
            {
                using var fill = new LinearGradientBrush(band, C(p.Panel), C(Mix(p.Panel, p.Bg, 50)), LinearGradientMode.Vertical);
                g.FillPath(fill, path);
                using var pen = new Pen(C(p.Gold), 2f);
                g.DrawPath(pen, path);
            }
            var inner = RectangleF.Inflate(band, -6, -6);
            using (var path = Rounded(inner, 11))
            using (var pen = new Pen(C(p.Gold, 150), 1f))
                g.DrawPath(pen, path);
            // the star border: eight-point stars (two squares) along the top and bottom
            using (var star = new Pen(C(p.Gold, p.Dark ? 90 : 120), 1f))
            {
                float sy1 = inner.Top + 10, sy2 = inner.Bottom - 10;
                for (float x = inner.Left + 18; x < inner.Right - 12; x += 26)
                {
                    Star(g, star, x, sy1, 5.5f);
                    Star(g, star, x, sy2, 5.5f);
                }
            }
            // the cartouche: a lozenge with pointed ends
            float cw = Math.Min(width * 0.46f, 300), ch = h * 0.42f;
            float cx = width / 2f, cy = h / 2f;
            var lozenge = new GraphicsPath();
            lozenge.AddPolygon(new[]
            {
                new PointF(cx - cw / 2, cy), new PointF(cx - cw / 2 + ch / 2, cy - ch / 2), new PointF(cx + cw / 2 - ch / 2, cy - ch / 2),
                new PointF(cx + cw / 2, cy), new PointF(cx + cw / 2 - ch / 2, cy + ch / 2), new PointF(cx - cw / 2 + ch / 2, cy + ch / 2),
            });
            using (var fill = new SolidBrush(C(p.Bg))) g.FillPath(fill, lozenge);
            using (var pen = new Pen(C(p.Gold), 1.5f)) g.DrawPath(pen, lozenge);
            Diamond(g, C(p.Gold), cx - cw / 2 - 9, cy, 4);
            Diamond(g, C(p.Gold), cx + cw / 2 + 9, cy, 4);
            using (var gold = new SolidBrush(C(p.Gold)))
            {
                var af = FontOf(face, ch * 0.62f);
                var fmt = Rtl(StringAlignment.Center);
                fmt.LineAlignment = StringAlignment.Center;
                g.DrawString("سورة " + s.Arabic, af, gold, new RectangleF(cx - cw / 2, cy - ch / 2 - ch * 0.06f, cw, ch), fmt);
            }
            // the Latin name and meaning: left and right of the cartouche, or below it on a narrow screen
            var ink = new SolidBrush(C(p.Ink));
            var muted = new SolidBrush(C(p.Muted));
            var name = FontOf("Plus Jakarta Sans", width < 520 ? 15 : 17, true);
            var small = FontOf("Plus Jakarta Sans", 12);
            string place = s.Place(english) + " · " + s.Ayahs + (english ? " ayahs" : " ayat");
            string meaning = english ? s.MeaningEn : s.MeaningId;
            if (width >= 520)
            {
                float side = (width - cw) / 2 - 34;
                var left = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
                var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                g.DrawString(s.Number + ". " + s.Latin, name, ink, new RectangleF(inner.Left + 16, cy - 22, side, 24), left);
                g.DrawString(meaning, small, muted, new RectangleF(inner.Left + 16, cy + 2, side, 20), left);
                g.DrawString(place, small, muted, new RectangleF(cx + cw / 2 + 18, cy - 10, side, 20), right);
            }
            else
            {
                var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
                g.DrawString(s.Number + ". " + s.Latin + " · " + meaning, small, ink, new RectangleF(inner.Left, cy + ch / 2 + 4, inner.Width, 18), centre);
            }
            ink.Dispose();
            muted.Dispose();
        }
        return Keep(key, b);
    }

    static void Star(Graphics g, Pen pen, float x, float y, float r)
    {
        g.DrawRectangle(pen, x - r * 0.72f, y - r * 0.72f, r * 1.44f, r * 1.44f);
        var d = new PointF[] { new PointF(x, y - r), new PointF(x + r, y), new PointF(x, y + r), new PointF(x - r, y) };
        g.DrawPolygon(pen, d);
    }

    static void Diamond(Graphics g, SD.Color c, float x, float y, float r)
    {
        using var b = new SolidBrush(c);
        g.FillPolygon(b, new[] { new PointF(x, y - r), new PointF(x + r, y), new PointF(x, y + r), new PointF(x - r, y) });
    }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static int Mix(int a, int b, int t)
    {
        int r = (((a >> 16) & 255) * (100 - t) + ((b >> 16) & 255) * t) / 100;
        int gg = (((a >> 8) & 255) * (100 - t) + ((b >> 8) & 255) * t) / 100;
        int bb = ((a & 255) * (100 - t) + (b & 255) * t) / 100;
        return (r << 16) | (gg << 8) | bb;
    }

    // ---- a font sample for the settings sheet ------------------------------------

    public static SD.Bitmap Sample(string face, int width, int px, int ink, int bg)
    {
        string key = "S|" + face + "|" + width + "|" + px + "|" + ink + "|" + bg;
        var hit = Cached(key);
        if (hit != null) return hit;
        if (!Available) return null;
        var b = new SD.Bitmap(width, px * 2);
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(bg));
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using var br = new SolidBrush(C(ink));
            var fmt = Rtl(StringAlignment.Center);
            fmt.LineAlignment = StringAlignment.Center;
            g.DrawString("ٱلْحَمْدُ لِلَّهِ رَبِّ ٱلْعَٰلَمِينَ", FontOf(face, px), br, new RectangleF(0, 0, width, px * 2), fmt);
        }
        return Keep(key, b);
    }

    // ---- icons: anti-aliased vector shapes ------------------------------------------

    public static SD.Bitmap Icon(Glyph k, int size, int ink, int bg)
    {
        string key = "I|" + (int)k + "|" + size + "|" + ink + "|" + bg;
        var hit = Cached(key);
        if (hit != null) return hit;
        if (!Available) return null;
        var b = new SD.Bitmap(size, size);
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(C(bg));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = size / 24f;
            using var pen = new Pen(C(ink), 1.8f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var fill = new SolidBrush(C(ink));
            PointF P(float x, float y) => new PointF(x * s, y * s);
            switch (k)
            {
                case Glyph.Play: g.FillPolygon(fill, new[] { P(8, 5), P(19, 12), P(8, 19) }); break;
                case Glyph.Pause: g.FillRectangle(fill, 7 * s, 5 * s, 3.4f * s, 14 * s); g.FillRectangle(fill, 13.6f * s, 5 * s, 3.4f * s, 14 * s); break;
                case Glyph.Next: g.FillPolygon(fill, new[] { P(6, 6), P(15, 12), P(6, 18) }); g.FillRectangle(fill, 16 * s, 6 * s, 2.4f * s, 12 * s); break;
                case Glyph.Prev: g.FillPolygon(fill, new[] { P(18, 6), P(9, 12), P(18, 18) }); g.FillRectangle(fill, 5.6f * s, 6 * s, 2.4f * s, 12 * s); break;
                case Glyph.Mark:
                case Glyph.Marked:
                    {
                        var rib = new[] { P(7, 4), P(17, 4), P(17, 20), P(12, 16), P(7, 20) };
                        if (k == Glyph.Marked) g.FillPolygon(fill, rib); else g.DrawPolygon(pen, rib);
                        break;
                    }
                case Glyph.Copy:
                    g.DrawRectangle(pen, 9 * s, 8 * s, 10 * s, 12 * s);
                    g.DrawLines(pen, new[] { P(6, 16), P(5, 16), P(5, 4), P(15, 4), P(15, 5) });
                    break;
                case Glyph.Settings:
                    {
                        // "Aa": the text settings
                        var f = FontOf("Plus Jakarta Sans", 13 * s, true);
                        var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        g.DrawString("Aa", f, fill, new RectangleF(0, 0, size, size), fmt);
                        break;
                    }
                case Glyph.Search: g.DrawEllipse(pen, 4 * s, 4 * s, 11 * s, 11 * s); g.DrawLine(pen, P(13.5f, 13.5f), P(20, 20)); break;
                case Glyph.Back: g.DrawLines(pen, new[] { P(15, 5), P(8, 12), P(15, 19) }); break;
                case Glyph.Menu: for (int i = 0; i < 3; i++) g.DrawLine(pen, P(5, 7 + i * 5), P(19, 7 + i * 5)); break;
                case Glyph.Repeat:
                    g.DrawLines(pen, new[] { P(5, 11), P(5, 8), P(17, 8) });
                    g.FillPolygon(fill, new[] { P(16, 5), P(20, 8), P(16, 11) });
                    g.DrawLines(pen, new[] { P(19, 13), P(19, 16), P(7, 16) });
                    g.FillPolygon(fill, new[] { P(8, 13), P(4, 16), P(8, 19) });
                    break;
                case Glyph.Close: g.DrawLine(pen, P(6, 6), P(18, 18)); g.DrawLine(pen, P(18, 6), P(6, 18)); break;
                case Glyph.Sun:
                    g.FillEllipse(fill, 8 * s, 8 * s, 8 * s, 8 * s);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(pen, P(12 + (float)Math.Cos(a) * 7, 12 + (float)Math.Sin(a) * 7), P(12 + (float)Math.Cos(a) * 9.5f, 12 + (float)Math.Sin(a) * 9.5f));
                    }
                    break;
                case Glyph.Moon:
                    {
                        g.FillEllipse(fill, 4 * s, 4 * s, 16 * s, 16 * s);
                        using var cut = new SolidBrush(C(bg));
                        g.FillEllipse(cut, 9 * s, 1.5f * s, 15 * s, 15 * s);
                        break;
                    }
                case Glyph.Book:
                    g.DrawLines(pen, new[] { P(12, 7), P(12, 19) });
                    g.DrawLines(pen, new[] { P(12, 7), P(8, 5), P(3, 5), P(3, 17), P(8, 17), P(12, 19), P(16, 17), P(21, 17), P(21, 5), P(16, 5), P(12, 7) });
                    break;
                case Glyph.Download:
                    g.DrawLine(pen, P(12, 4), P(12, 15)); g.DrawLines(pen, new[] { P(7, 10), P(12, 15), P(17, 10) });
                    g.DrawLine(pen, P(5, 20), P(19, 20)); break;
                case Glyph.Plus: g.DrawLine(pen, P(12, 5), P(12, 19)); g.DrawLine(pen, P(5, 12), P(19, 12)); break;
                case Glyph.Minus: g.DrawLine(pen, P(5, 12), P(19, 12)); break;
                case Glyph.Check: g.DrawLines(pen, new[] { P(5, 12), P(10, 17), P(19, 7) }); break;
            }
        }
        return Keep(key, b);
    }

    /// <summary>A picture's darkest-pixel count (tests: did text get drawn).</summary>
    /// <summary>Pixels (sampled every second row and column) close to colour `rgb`.</summary>
    public static int PixelsNear(SD.Bitmap b, int rgb, int tolerance = 60)
    {
        int n = 0;
        var want = C(rgb);
        for (int y = 0; y < b.Height; y += 2)
            for (int x = 0; x < b.Width; x += 2)
            {
                var c = b.GetPixel(x, y);
                if (Math.Abs(c.R - want.R) + Math.Abs(c.G - want.G) + Math.Abs(c.B - want.B) <= tolerance) n++;
            }
        return n;
    }

    public static int InkPixels(SD.Bitmap b, int bg)
    {
        int n = 0;
        var bc = C(bg);
        for (int y = 0; y < b.Height; y += 2)
            for (int x = 0; x < b.Width; x += 2)
            {
                var c = b.GetPixel(x, y);
                if (Math.Abs(c.R - bc.R) + Math.Abs(c.G - bc.G) + Math.Abs(c.B - bc.B) > 90) n++;
            }
        return n;
    }
}
