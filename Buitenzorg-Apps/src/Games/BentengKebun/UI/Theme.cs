using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace BentengKebun.UI;

public sealed class GardenPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Amber, Cyan, Crimson;

    public static GardenPalette Of(bool dark) => dark ? new GardenPalette
    {
        Dark = true,
        Bg = 0x09110D,
        Surface = 0x101D16,
        Raised = 0x182B21,
        Line = 0x284737,
        LineSoft = 0x1E3629,
        Ink = 0xF2FAF5,
        Sub = 0xC6E0D1,
        Muted = 0x7BA38D,
        Accent = 0x10B981,
        AccentSoft = 0x0D3628,
        OnAccent = 0x05160F,
        Amber = 0xF59E0B,
        Cyan = 0x38BDF8,
        Crimson = 0xF43F5E,
    } : new GardenPalette
    {
        Dark = false,
        Bg = 0xEDF4EE,
        Surface = 0xFFFFFF,
        Raised = 0xF2F8F3,
        Line = 0xC4DAC9,
        LineSoft = 0xDDECE0,
        Ink = 0x102017,
        Sub = 0x314D3D,
        Muted = 0x62806F,
        Accent = 0x059669,
        AccentSoft = 0xD1FAE5,
        OnAccent = 0xFFFFFF,
        Amber = 0xD97706,
        Cyan = 0x0284C7,
        Crimson = 0xE11D48,
    };
}

public static class Txt
{
    public const int Regular = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
    public const int Mono = Fonts.MonoFont;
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
