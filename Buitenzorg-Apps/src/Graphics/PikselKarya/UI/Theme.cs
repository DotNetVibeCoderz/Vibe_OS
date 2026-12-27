using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace PikselKarya.UI;

public sealed class PixelPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Muted;
    public int Accent, AccentSoft, OnAccent, Gold, CheckA, CheckB;

    public static PixelPalette Of(bool dark) => dark ? new PixelPalette
    {
        Dark = true, Bg = 0x0B0E1A, Surface = 0x13192B, Raised = 0x1C2540, Line = 0x2C3A5E, LineSoft = 0x1E2844,
        Ink = 0xF1F5F9, Muted = 0x8E9EBD, Accent = 0x22C55E, AccentSoft = 0x153B27, OnAccent = 0x06190D,
        Gold = 0xF59E0B, CheckA = 0x171F34, CheckB = 0x1E2842
    } : new PixelPalette
    {
        Dark = false, Bg = 0xEEF2F7, Surface = 0xFFFFFF, Raised = 0xF8FAFC, Line = 0xCBD5E1, LineSoft = 0xE2E8F0,
        Ink = 0x0F172A, Muted = 0x526580, Accent = 0x16A34A, AccentSoft = 0xDCFCE7, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, CheckA = 0xE9EEF5, CheckB = 0xF8FAFC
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
}
