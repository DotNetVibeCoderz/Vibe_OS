using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace PlateGate.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Emerald, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg:         0x070B14,
        Panel:      0x0E1626,
        Surface:    0x142036,
        Raised:     0x1C2D4A,
        Line:       0x263B5E,
        LineSoft:   0x1A2942,
        Ink:        0xEFF6FF,
        Ink2:       0xA2B8D4,
        Ink3:       0x657E9E,
        Accent:     0x3B82F6,
        AccentSoft: 0x10274D,
        OnAccent:   0xFFFFFF,
        Emerald:    0x10B981,
        Gold:       0xF59E0B,
        Danger:     0xEF4444);

    public static readonly Palette Light = new(
        Bg:         0xF1F5FA,
        Panel:      0xFFFFFF,
        Surface:    0xE8EEF6,
        Raised:     0xDCE5F0,
        Line:       0xBFD0E2,
        LineSoft:   0xD5E1EE,
        Ink:        0x0C1A2E,
        Ink2:       0x3E5570,
        Ink3:       0x6B809B,
        Accent:     0x2563EB,
        AccentSoft: 0xDBEAFE,
        OnAccent:   0xFFFFFF,
        Emerald:    0x059669,
        Gold:       0xD97706,
        Danger:     0xDC2626);
}

public static class Txt
{
    public const int Reg  = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
    public const int Mono = Fonts.MonoFont;
    static readonly Dictionary<long, int> _lines = new();
    static readonly Dictionary<string, int> _widths = new();

    public static int LineH(int px, int face = Reg)
    {
        long k = ((long)face << 16) | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        var m = Fonts.MetricsOf(face, px);
        h = Math.Max(px + 4, m.Line);
        _lines[k] = h;
        return h;
    }

    public static int Width(string s, int px, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w;
        return w;
    }

    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px = 13, int face = Reg)
    {
        if (!string.IsNullOrEmpty(s)) dc.TextIn(x, y, s, color, face, px);
    }

    public static void DrawCenter(DrawingContext dc, Rect r, string s, int color, int px = 13, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return;
        int w = Width(s, px, face);
        int h = LineH(px, face);
        dc.TextIn(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, s, color, face, px);
    }

    public static void DrawRight(DrawingContext dc, int rightX, int y, string s, int color, int px = 13, int face = Reg)
    {
        if (!string.IsNullOrEmpty(s)) dc.TextIn(rightX - Width(s, px, face), y, s, color, face, px);
    }
}
