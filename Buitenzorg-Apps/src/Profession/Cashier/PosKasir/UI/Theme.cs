using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace PosKasir.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Cyan, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg:         0x080D14,
        Panel:      0x0F1724,
        Surface:    0x152032,
        Raised:     0x1C2B42,
        Line:       0x263854,
        LineSoft:   0x1A273B,
        Ink:        0xF1F6FC,
        Ink2:       0xA2B6CE,
        Ink3:       0x647B96,
        Accent:     0x10B981,
        AccentSoft: 0x0E3128,
        OnAccent:   0x031A12,
        Cyan:       0x38BDF8,
        Gold:       0xFBBF24,
        Danger:     0xF87171);

    public static readonly Palette Light = new(
        Bg:         0xF3F6FA,
        Panel:      0xFFFFFF,
        Surface:    0xEAF0F6,
        Raised:     0xDDE6F0,
        Line:       0xC3D1E0,
        LineSoft:   0xD8E2ED,
        Ink:        0x0D1A2B,
        Ink2:       0x40566E,
        Ink3:       0x6C8199,
        Accent:     0x059669,
        AccentSoft: 0xD1FAE5,
        OnAccent:   0xFFFFFF,
        Cyan:       0x0284C7,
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
