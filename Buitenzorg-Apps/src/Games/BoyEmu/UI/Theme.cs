using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace BoyEmu.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Shell, int Bezel, int Magenta, int Amber, int Led);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg:         0x0D0F16,
        Panel:      0x151824,
        Surface:    0x1C2030,
        Raised:     0x252B40,
        Line:       0x333B57,
        LineSoft:   0x23293E,
        Ink:        0xF3F5FA,
        Ink2:       0xB0B9D1,
        Ink3:       0x7580A0,
        Accent:     0x8B5CF6,
        AccentSoft: 0x281D4D,
        OnAccent:   0xFFFFFF,
        Shell:      0x262A38,
        Bezel:      0x1A1D29,
        Magenta:    0xBE185D,
        Amber:      0xF59E0B,
        Led:        0xEF4444);

    public static readonly Palette Light = new(
        Bg:         0xEAECEF,
        Panel:      0xFFFFFF,
        Surface:    0xF3F5F8,
        Raised:     0xE4E7EE,
        Line:       0xC6CCD8,
        LineSoft:   0xDCE0E8,
        Ink:        0x141824,
        Ink2:       0x444D63,
        Ink3:       0x707B94,
        Accent:     0x6D28D9,
        AccentSoft: 0xEDE9FE,
        OnAccent:   0xFFFFFF,
        Shell:      0xDCDFE6,
        Bezel:      0x525866,
        Magenta:    0x9D174D,
        Amber:      0xD97706,
        Led:        0xDC2626);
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
        if (string.IsNullOrEmpty(s)) return;
        dc.TextIn(rightX - Width(s, px, face), y, s, color, face, px);
    }
}
