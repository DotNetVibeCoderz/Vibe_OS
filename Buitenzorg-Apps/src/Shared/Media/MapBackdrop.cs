using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using Buitenzorg.App;
using Buitenzorg.Media;

namespace Buitenzorg.Maps;

/// <summary>
/// Loads embedded realistic map / photo JPEG/PNG/BMP assets seamlessly on both
/// Buitenzorg OS RustCLR (native Rust imgdecode.rs via Buitenzorg.Media.Picture + direct RGBA blit)
/// and host PC .NET 10 (System.Drawing.Image.FromStream).
/// </summary>
public static class MapBackdrop
{
    static readonly Dictionary<string, byte[]> ResourceBytes = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, int[]> ScaledRgbCache = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Bitmap> HostBmpCache = new(StringComparer.OrdinalIgnoreCase);

    static byte[]? ReadEmbedded(Assembly asm, string suffix)
    {
        string key = asm.GetName().Name + "|" + suffix;
        if (ResourceBytes.TryGetValue(key, out var cached)) return cached;
        foreach (string resName in asm.GetManifestResourceNames())
        {
            if (resName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                using var s = asm.GetManifestResourceStream(resName);
                if (s == null) return null;
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                var data = ms.ToArray();
                ResourceBytes[key] = data;
                return data;
            }
        }
        return null;
    }

    /// <summary>
    /// Draws an embedded JPEG/PNG/BMP backdrop into the destination System.Drawing.Bitmap
    /// at (dstX, dstY, dstW, dstH) before vector overlays are drawn on top.
    /// Returns true if a real raster backdrop was drawn.
    /// </summary>
    public static bool DrawInto(Bitmap target, Graphics g, Assembly asm, string resourceSuffix, int dstX, int dstY, int dstW, int dstH)
    {
        if (dstW <= 0 || dstH <= 0) return false;
        byte[]? data = ReadEmbedded(asm, resourceSuffix);
        if (data == null || data.Length < 16) return false;

        // Path 1: On Buitenzorg OS RustCLR -> fast native Rust imgdecode + direct premultiplied RGBA copy into target.Pixels!
        if (Pictures2D.TryRaw(target, out int[] raw, out int tw, out int th))
        {
            string ckey = $"{asm.GetName().Name}|{resourceSuffix}|{dstW}x{dstH}";
            if (!ScaledRgbCache.TryGetValue(ckey, out int[]? rgb))
            {
                var pic = Picture.FromBytes(data);
                if (pic == null) return false;
                rgb = new int[dstW * dstH];
                if (pic.Render(0, rgb, dstW, dstH, 0, 0, pic.Width, pic.Height, 0x091320, 0x091320) < 0)
                    return false;
                if (ScaledRgbCache.Count > 12) ScaledRgbCache.Clear();
                ScaledRgbCache[ckey] = rgb;
            }

            int x0 = Math.Max(0, dstX), y0 = Math.Max(0, dstY);
            int x1 = Math.Min(tw, dstX + dstW), y1 = Math.Min(th, dstY + dstH);
            for (int y = y0; y < y1; y++)
            {
                int srcRow = (y - dstY) * dstW;
                int dstRow = y * tw;
                for (int x = x0; x < x1; x++)
                {
                    int c = rgb[srcRow + (x - dstX)];
                    // Convert 0x00RRGGBB -> RustBCL premultiplied RGBA (A<<24 | B<<16 | G<<8 | R)
                    raw[dstRow + x] = unchecked((int)0xFF000000) | ((c & 0xFF) << 16) | (c & 0xFF00) | ((c >> 16) & 0xFF);
                }
            }
            return true;
        }

        // Path 2: Host PC (.NET 10 GDI+) -> decode once via MemoryStream and draw via Graphics.DrawImage
        try
        {
            string hkey = asm.GetName().Name + "|" + resourceSuffix;
            if (!HostBmpCache.TryGetValue(hkey, out var srcBmp))
            {
                using var ms = new MemoryStream(data);
                using var tmp = Image.FromStream(ms);
                srcBmp = new Bitmap(tmp);
                HostBmpCache[hkey] = srcBmp;
            }
            g.DrawImage(srcBmp, dstX, dstY, dstW, dstH);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Decodes an embedded JPEG/PNG/BMP into a flat 0x00RRGGBB pixel array of size (w, h)
    /// suitable for direct DrawingContext.Blit(...) calls.
    /// </summary>
    public static int[]? LoadRgb(Assembly asm, string resourceSuffix, int w, int h)
    {
        if (w <= 0 || h <= 0) return null;
        string ckey = $"BLIT|{asm.GetName().Name}|{resourceSuffix}|{w}x{h}";
        if (ScaledRgbCache.TryGetValue(ckey, out var cached)) return cached;

        byte[]? data = ReadEmbedded(asm, resourceSuffix);
        if (data == null || data.Length < 16) return null;

        var pic = Picture.FromBytes(data);
        if (pic != null)
        {
            var rgb = new int[w * h];
            if (pic.Render(0, rgb, w, h, 0, 0, pic.Width, pic.Height, 0x0B151A, 0x0B151A) >= 0)
            {
                if (ScaledRgbCache.Count > 24) ScaledRgbCache.Clear();
                ScaledRgbCache[ckey] = rgb;
                return rgb;
            }
        }

        try
        {
            using var ms = new MemoryStream(data);
            using var img = Image.FromStream(ms);
            using var resized = new Bitmap(w, h);
            using (var gr = Graphics.FromImage(resized))
                gr.DrawImage(img, 0, 0, w, h);
            var rgb = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    rgb[y * w + x] = resized.GetPixel(x, y).ToArgb() & 0xFFFFFF;
            if (ScaledRgbCache.Count > 24) ScaledRgbCache.Clear();
            ScaledRgbCache[ckey] = rgb;
            return rgb;
        }
        catch
        {
            return null;
        }
    }
}
