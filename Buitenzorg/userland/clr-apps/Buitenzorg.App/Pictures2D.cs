// Pixels of the 2D libraries' images, for presenting in a window.
//
// Buitenzorg.App does not reference System.Drawing.Common or SkiaSharp (an
// app that never draws with them should not pay for them), so this works by
// reflection on the object it is given:
//
// * On the device the types are RustBCL's: a System.Drawing.Bitmap keeps its
//   pixels in an int[] field `Pixels`, an SKBitmap / SKImage in `Px`, an
//   SKSurface in its SKBitmap `bitmap` -- premultiplied RGBA words, which the
//   host's WinBlitRgba copies to the window as they are.
// * Off the device they are the real GDI+ / libSkiaSharp objects: their
//   pixels are read through the public API (slow, but off-device runs at full
//   .NET speed) and simulated like any other blit.

using System;
using System.Reflection;

namespace Buitenzorg.App;

public static class Pictures2D
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static Type _surface;
    static MethodInfo _present;

    /// <summary>Shows an <c>SKSurface</c> that the GPU draws (one made with a
    /// <c>GRContext</c>) in a window, without its pixels passing through the
    /// program. False for every other image: read its pixels then.</summary>
    public static bool TryPresent(object image, int window, int x, int y)
    {
        if (image == null) return false;
        Type t = image.GetType();
        if (t != _surface)
        {
            if (t.FullName != "SkiaSharp.SKSurface") return false;
            _present = t.GetMethod("Present", Any, null, new[] { typeof(int), typeof(int), typeof(int) }, null);
            _surface = t;
        }
        return _present != null && _present.Invoke(image, new object[] { window, x, y }) is true;
    }

    /// <summary>How large an <c>SKSurface</c> of RustBCL is, without bringing
    /// it back from the GPU.</summary>
    public static bool SizeOfSurface(object image, out int width, out int height)
    {
        width = height = 0;
        if (image?.GetType().FullName != "SkiaSharp.SKSurface") return false;
        object bmp = image.GetType().GetField("bitmap", Any)?.GetValue(image);
        if (bmp == null) return false;
        width = Int(bmp, "Width");
        height = Int(bmp, "Height");
        return width > 0 && height > 0;
    }

    /// <summary>The image's raw RustBCL pixel array (premultiplied RGBA), if it is one.</summary>
    public static bool TryRaw(object image, out int[] pixels, out int width, out int height)
    {
        pixels = null; width = height = 0;
        if (image == null) return false;
        Type t = image.GetType();
        if (t.FullName == "SkiaSharp.SKSurface")
        {
            // (the property brings the picture back from the GPU first)
            object bmp = t.GetProperty("Bitmap", Any)?.GetValue(image) ?? t.GetField("bitmap", Any)?.GetValue(image);
            return bmp != null && TryRaw(bmp, out pixels, out width, out height);
        }
        FieldInfo f = t.GetField("Pixels", Any) ?? t.GetField("Px", Any);
        if (f == null || !(f.GetValue(image) is int[] px)) return false;
        width = Int(image, "Width");
        height = Int(image, "Height");
        if (width <= 0 || height <= 0 || px.Length < width * height) return false;
        pixels = px;
        return true;
    }

    static int Int(object o, string prop) => o.GetType().GetProperty(prop)?.GetValue(o) is int v ? v : 0;

    /// <summary>The image as 0xRRGGBB words (opaque; transparent pixels come
    /// out black), whichever library and runtime it is from.</summary>
    public static int[] ToRgb(object image, out int width, out int height)
    {
        if (image == null) throw new ArgumentNullException(nameof(image));
        if (TryRaw(image, out int[] raw, out width, out height))
        {
            int[] r = new int[width * height];
            for (int i = 0; i < r.Length; i++)
            {
                uint p = (uint)raw[i];
                r[i] = (int)((p & 0xFF) << 16 | (p & 0xFF00) | (p >> 16) & 0xFF);
            }
            return r;
        }
        Type t = image.GetType();
        switch (t.FullName)
        {
            case "SkiaSharp.SKSurface":
                {
                    object snap = t.GetMethod("Snapshot", Type.EmptyTypes).Invoke(image, null);
                    return ToRgb(snap, out width, out height);
                }
            case "SkiaSharp.SKImage":
                {
                    Type bt = t.Assembly.GetType("SkiaSharp.SKBitmap");
                    object bmp = bt.GetMethod("FromImage", new[] { t }).Invoke(null, new[] { image });
                    return ToRgb(bmp, out width, out height);
                }
            case "SkiaSharp.SKBitmap":
                {
                    width = Int(image, "Width");
                    height = Int(image, "Height");
                    byte[] b = (byte[])t.GetProperty("Bytes").GetValue(image);
                    string ct = t.GetProperty("ColorType").GetValue(image).ToString();
                    bool rgba = ct == "Rgba8888";
                    int[] r = new int[width * height];
                    for (int i = 0; i < r.Length && i * 4 + 3 < b.Length; i++)
                    {
                        int c0 = b[i * 4], c1 = b[i * 4 + 1], c2 = b[i * 4 + 2];
                        r[i] = rgba ? (c0 << 16 | c1 << 8 | c2) : (c2 << 16 | c1 << 8 | c0);
                    }
                    return r;
                }
            default:
                {
                    // System.Drawing.Image / Bitmap: GetPixel(x, y).ToArgb()
                    width = Int(image, "Width");
                    height = Int(image, "Height");
                    MethodInfo get = t.GetMethod("GetPixel", new[] { typeof(int), typeof(int) })
                        ?? throw new ArgumentException("Not an image this window can draw: " + t.FullName, nameof(image));
                    MethodInfo argb = get.ReturnType.GetMethod("ToArgb", Type.EmptyTypes);
                    int[] r = new int[width * height];
                    object[] args = new object[2];
                    for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++)
                        {
                            args[0] = x; args[1] = y;
                            int c = (int)argb.Invoke(get.Invoke(image, args), null);
                            r[y * width + x] = c & 0xFFFFFF;
                        }
                    return r;
                }
        }
    }
}
