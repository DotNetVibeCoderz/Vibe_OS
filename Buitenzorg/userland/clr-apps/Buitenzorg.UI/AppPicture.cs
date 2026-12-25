// The picture of an app that did not come with the system: a package's own
// icon, or a glyph on a colour made from the app's name. The band behind it
// (`AppBand`, the head of an app's page) is mixed from the icon itself, so
// every app is recognised by a colour nobody had to pick. Used by the App
// Store (MPasar) and the installer (MPasang).

using Buitenzorg.App;
using Buitenzorg.Media;

namespace Buitenzorg.UI;

public sealed class AppPicture
{
    /// <summary>0xAARRGGBB, <see cref="Size"/> x <see cref="Size"/>.</summary>
    public readonly int[] Pixels;
    public readonly int Size;
    int _tint = -1;
    readonly Dictionary<long, Bitmap> _drawn = new();

    public AppPicture(int[] pixels, int size) { Pixels = pixels; Size = size; }

    public static AppPicture? Load(string path) => From(Picture.Load(path));
    public static AppPicture? From(byte[]? file) => file == null ? null : From(Picture.FromBytes(file));

    /// <summary>A PNG with its transparency. The decoder draws over a colour: what
    /// differs between black and white behind it is what one sees through.</summary>
    public static AppPicture? From(Picture? p)
    {
        const int s = 96;
        if (p == null) return null;
        var dark = new int[s * s];
        var light = new int[s * s];
        if (p.Render(0, dark, s, s, 0, 0, p.Width, p.Height, 0, 0) < 0 || p.Render(0, light, s, s, 0, 0, p.Width, p.Height, 0xFFFFFF, 0xFFFFFF) < 0) return null;
        for (int k = 0; k < dark.Length; k++)
        {
            int a = 255 - ((light[k] >> 8 & 255) - (dark[k] >> 8 & 255));
            int C(int shift) => a <= 0 ? 0 : Math.Min(255, (dark[k] >> shift & 255) * 255 / a);
            dark[k] = Math.Clamp(a, 0, 255) << 24 | C(16) << 16 | C(8) << 8 | C(0);
        }
        return new AppPicture(dark, s);
    }

    static readonly int[] Own = { 0x7CC4A4, 0xE9B44C, 0x7FB2D9, 0xD98C6B, 0xA9C46C, 0xC59BD1, 0x5FB7B0, 0xD9B77F };

    /// <summary>The colour of an app without an icon.</summary>
    public static int TintOf(string name)
    {
        int h = 0;
        foreach (char c in name) h = h * 31 + c;
        return Own[(h & 0x7FFFFFFF) % Own.Length];
    }

    /// <summary>The mean of the icon's livelier pixels.</summary>
    public int Tint
    {
        get
        {
            if (_tint >= 0) return _tint;
            long r = 0, g = 0, b = 0, n = 0;
            for (int k = 0; k < Pixels.Length; k += 7)
            {
                int c = Pixels[k];
                if ((c >>> 24) < 200) continue;
                int cr = c >> 16 & 255, cg = c >> 8 & 255, cb = c & 255;
                int life = Math.Max(cr, Math.Max(cg, cb)) - Math.Min(cr, Math.Min(cg, cb)) + 8;
                r += cr * life; g += cg * life; b += cb * life; n += life;
            }
            return _tint = n > 0 ? (int)(r / n) << 16 | (int)(g / n) << 8 | (int)(b / n) : Own[0];
        }
    }

    /// <summary>The colour behind an app of this tint.</summary>
    public static int Tile(int tint) => Color.Mix(Theme.Surface, tint, Theme.Variant == ThemeVariant.Dark ? 96 : 70);

    /// <summary>Draw it <paramref name="size"/> pixels wide on <paramref name="tile"/>.</summary>
    public void Draw(DrawingContext dc, int x, int y, int size, int tile)
    {
        long key = (long)size << 32 | (uint)tile;
        if (!_drawn.TryGetValue(key, out var b))
        {
            if (_drawn.Count > 12) _drawn.Clear();
            b = new Bitmap(size, size);
            for (int dy = 0; dy < size; dy++)
                for (int dx = 0; dx < size; dx++) b.Pixels[dy * size + dx] = Sample(dx, dy, size, tile);
            _drawn[key] = b;
        }
        Blit(dc, b, x, y);
    }

    /// <summary>What an app without an icon gets.</summary>
    public static void DrawGlyph(DrawingContext dc, IconKind kind, int tint, int x, int y, int size)
    {
        dc.FillGradient(new Rect(x, y, size, size), size / 5, Color.Lighten(tint, 30), Color.Darken(tint, 40));
        int g = size * 9 / 20;
        Icon.Draw(dc, kind, new Rect(x + (size - g) / 2, y + (size - g) / 2, g, g), 0x0B1A12);
    }

    /// <summary>The tile of an app without a picture: its first letter on its own
    /// colour, as in the Start menu.</summary>
    public static void DrawInitial(DrawingContext dc, string title, int tint, int x, int y, int size)
    {
        dc.FillGradient(new Rect(x, y, size, size), size / 5, Color.Lighten(tint, 30), Color.Darken(tint, 40));
        string s = title.Length > 0 ? title.Substring(0, 1).ToUpperInvariant() : "?";
        int px = size / 2, font = Fonts.UiFont + 2;
        if (!Fonts.Proportional) { dc.Text(x + (size - Fonts.Measure(s, 2)) / 2, y + (size - Fonts.LineHeight(2)) / 2, s, 0x0B1A12, 2); return; }
        // a capital letter's height is some seven tenths of the size
        dc.TextIn(x + (size - Fonts.MeasureIn(font, px, s)) / 2, y + size / 2 + px * 7 / 20 - Fonts.MetricsOf(font, px).Ascent, s, 0x0B1A12, font, px);
    }

    /// <summary>The mean of the pixels under one pixel of the picture, over the tile.</summary>
    int Sample(int dx, int dy, int size, int tile)
    {
        int x0 = dx * Size / size, x1 = Math.Max(x0 + 1, (dx + 1) * Size / size), y0 = dy * Size / size, y1 = Math.Max(y0 + 1, (dy + 1) * Size / size);
        int r = 0, g = 0, b = 0, count = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++, count++)
            {
                int c = Pixels[y * Size + x], a = c >>> 24;
                r += (c >> 16 & 255) * a + (tile >> 16 & 255) * (255 - a);
                g += (c >> 8 & 255) * a + (tile >> 8 & 255) * (255 - a);
                b += (c & 255) * a + (tile & 255) * (255 - a);
            }
        count *= 255;
        return r / count << 16 | g / count << 8 | b / count;
    }

    /// <summary>Blit the part of a picture inside the clip (the kernel takes whole blits only).</summary>
    static void Blit(DrawingContext dc, Bitmap b, int x, int y)
    {
        var c = dc.Clip;
        int x0 = Math.Max(x, c.X), y0 = Math.Max(y, c.Y), x1 = Math.Min(x + b.Width, c.Right), y1 = Math.Min(y + b.Height, c.Bottom);
        if (x1 <= x0 || y1 <= y0) return;
        if (x1 - x0 == b.Width && y1 - y0 == b.Height) { dc.Blit(x, y, b.Width, b.Height, b.Pixels); return; }
        int w = x1 - x0, h = y1 - y0;
        var part = new int[w * h];
        for (int row = 0; row < h; row++) Array.Copy(b.Pixels, (y0 - y + row) * b.Width + x0 - x, part, row * w, w);
        dc.Blit(x0, y0, w, h, part);
    }
}

/// <summary>The head of an app's page: its colour, its icon, its name, who made it, and one line more.</summary>
public sealed class AppBand : Control
{
    readonly string _title, _line, _mark;
    readonly int _tint;
    readonly Action<DrawingContext, int, int, int, int> _icon;

    /// <param name="icon">draws the icon: (dc, x, y, size, tile colour)</param>
    public AppBand(string title, string line, string mark, int tint, Action<DrawingContext, int, int, int, int> icon)
    {
        _title = title; _line = line; _mark = mark; _tint = tint; _icon = icon;
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size a) => new Size(a.Width, 132);

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        int tile = AppPicture.Tile(_tint);
        dc.FillRoundRect(b, 14, tile);
        _icon(dc, b.X + 18, b.Y + 18, 96, tile);
        int x = b.X + 132, y = b.Y + 28, w = b.Right - 16 - x;
        dc.Text(x, y, Trim(_title, w, 2), Theme.Text, 2);
        y += Fonts.LineHeight(2) + 4;
        dc.Text(x, y, Trim(_line, w, 0), Theme.Text, 0);
        dc.Text(x, y + Fonts.LineHeight(0) + 4, Trim(_mark, w, 1), Theme.Text, 1);
    }

    /// <summary>The text cut to a width, with dots.</summary>
    public static string Trim(string s, int width, int style)
    {
        if (Fonts.Measure(s, style) <= width) return s;
        int n = Fonts.Fit(s, width - Fonts.Measure("...", style), style);
        return s.Substring(0, Math.Max(0, n)).TrimEnd() + "...";
    }
}
