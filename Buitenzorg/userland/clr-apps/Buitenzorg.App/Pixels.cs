// Buitenzorg.Media.Pixels -- work on whole pictures (int[] of 0xAARRGGBB, row by
// row): smooth scaling, a cross-fade between two pictures, and the filters of the
// image viewer. The host does it (clrhost pixwork.rs); off the device scaling and
// mixing have managed stand-ins and the simple filters too.

namespace Buitenzorg.Media;

using System.Runtime.InteropServices;

/// <summary>What <see cref="Pixels.Apply"/> can do to a picture; the numbers it takes are in the comments.</summary>
public enum PixelFilter
{
    Gray = 1, Sepia, Invert,
    /// <summary>Brightness, contrast, saturation, warmth: -100..100 each.</summary>
    Adjust,
    /// <summary>Radius in pixels.</summary>
    Blur,
    /// <summary>Strength in percent.</summary>
    Sharpen,
    Emboss,
    /// <summary>Levels per colour.</summary>
    Posterize,
    /// <summary>Size of a block.</summary>
    Pixelate,
    /// <summary>Radius: flat patches with sharp edges, as if painted.</summary>
    Paint,
    /// <summary>Softness: a pencil drawing.</summary>
    Sketch,
    /// <summary>Strength in percent.</summary>
    Vignette,
    Vintage,
    /// <summary>Size of a cell.</summary>
    Halftone,
    Comic,
    /// <summary>Two colours: of the dark parts and of the light ones.</summary>
    Duotone,
}

public static class Pixels
{
    static class Host
    {
        [DllImport("buitenzorg")] internal static extern int PixScale(int[] dst, int dw, int dh, int[] src, int sw, int sh, int sx, int sy, int srw, int srh);
        [DllImport("buitenzorg")] internal static extern int PixMix(int[] dst, int w, int h, int[] a, int aw, int ax, int ay, int[] b, int bw, int bx, int by, int t);
        [DllImport("buitenzorg")] internal static extern int PixFilter(int[] px, int w, int h, int kind, int p0, int p1, int p2, int p3);
    }

    /// <summary>The host does the work (false off the device).</summary>
    public static bool IsNative { get; private set; } = true;

    static bool Try(Func<int> f, out bool ok)
    {
        ok = false;
        if (!IsNative) return false;
        try { ok = f() == 0; return true; }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { IsNative = false; return false; }
    }

    /// <summary>The rectangle (sx, sy, srcW, srcH) of a picture smoothly scaled to w x h.</summary>
    public static int[] Scale(int[] src, int sw, int sh, int sx, int sy, int srcW, int srcH, int w, int h)
    {
        var dst = new int[Math.Max(1, w) * Math.Max(1, h)];
        if (w <= 0 || h <= 0 || srcW <= 0 || srcH <= 0) return dst;
        if (Try(() => Host.PixScale(dst, w, h, src, sw, sh, sx, sy, srcW, srcH), out _)) return dst;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                dst[y * w + x] = src[Math.Clamp(sy + (int)((long)y * srcH / h), 0, sh - 1) * sw + Math.Clamp(sx + (int)((long)x * srcW / w), 0, sw - 1)];
        return dst;
    }

    /// <summary>All of a picture so that it covers w x h, cut at the sides or above and below.</summary>
    public static int[] Cover(int[] src, int sw, int sh, int w, int h)
    {
        int cw = sw, ch = (int)((long)sw * h / Math.Max(1, w));
        if (ch > sh) { ch = sh; cw = (int)((long)sh * w / Math.Max(1, h)); }
        return Scale(src, sw, sh, (sw - cw) / 2, (sh - ch) / 2, Math.Max(1, cw), Math.Max(1, ch), w, h);
    }

    /// <summary>`dst` (w x h) = picture `a` seen from (ax, ay) with t/256 of `b`, seen from (bx, by), over it.</summary>
    public static bool Mix(int[] dst, int w, int h, int[] a, int aw, int ax, int ay, int[] b, int bw, int bx, int by, int t)
    {
        if (Try(() => Host.PixMix(dst, w, h, a, aw, ax, ay, b, bw, bx, by, t), out bool ok)) return ok;
        if (dst.Length < w * h || ax + w > aw || bx + w > bw || (ay + h) * aw > a.Length || (by + h) * bw > b.Length) return false;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = a[(ay + y) * aw + ax + x], q = b[(by + y) * bw + bx + x], o = 0;
                for (int s = 0; s <= 16; s += 8) o |= ((p >> s & 255) * (256 - t) + (q >> s & 255) * t >> 8) << s;
                dst[y * w + x] = unchecked((int)0xFF000000) | o;
            }
        return true;
    }

    /// <summary>Change a picture in place. False when the filter is not there (only the simple ones off the device).</summary>
    public static bool Apply(int[] px, int w, int h, PixelFilter filter, int p0 = 0, int p1 = 0, int p2 = 0, int p3 = 0)
    {
        if (Try(() => Host.PixFilter(px, w, h, (int)filter, p0, p1, p2, p3), out bool ok)) return ok;
        for (int i = 0; i < w * h; i++)
        {
            int p = px[i], r = p >> 16 & 255, g = p >> 8 & 255, b = p & 255, l = r * 77 + g * 151 + b * 28 >> 8;
            switch (filter)
            {
                case PixelFilter.Gray: r = g = b = l; break;
                case PixelFilter.Invert: r = 255 - r; g = 255 - g; b = 255 - b; break;
                case PixelFilter.Sepia:
                    (r, g, b) = (Math.Min(255, r * 101 + g * 197 + b * 48 >> 8), Math.Min(255, r * 89 + g * 176 + b * 43 >> 8), r * 70 + g * 137 + b * 34 >> 8);
                    break;
                default: return false;
            }
            px[i] = p & unchecked((int)0xFF000000) | r << 16 | g << 8 | b;
        }
        return true;
    }
}
