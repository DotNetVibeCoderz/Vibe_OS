using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace FlightPlanner.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Emerald, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x070C17, Panel: 0x0D1526, Surface: 0x132038, Raised: 0x1B2D4D,
        Line: 0x243B63, LineSoft: 0x192A47, Ink: 0xEDF4FF, Ink2: 0x99B4D8, Ink3: 0x5E7BA3,
        Accent: 0x60A5FA, AccentSoft: 0x142C54, OnAccent: 0x061224,
        Emerald: 0x10B981, Gold: 0xF59E0B, Danger: 0xEF4444);

    public static readonly Palette Light = new(
        Bg: 0xEFF3FA, Panel: 0xFFFFFF, Surface: 0xE6EEF8, Raised: 0xD8E4F4,
        Line: 0xBCCCE3, LineSoft: 0xD2DEF0, Ink: 0x0B1B33, Ink2: 0x365278, Ink3: 0x647FA3,
        Accent: 0x2563EB, AccentSoft: 0xDBEAFE, OnAccent: 0xFFFFFF,
        Emerald: 0x059669, Gold: 0xD97706, Danger: 0xDC2626);
}

public static class Txt
{
    public const int Reg = Fonts.UiFont, Bold = Fonts.UiFont + 1, Mono = Fonts.MonoFont;
    static readonly Dictionary<long, int> _lines = new();
    static readonly Dictionary<string, int> _widths = new();
    public static int LineH(int px, int face = Reg)
    {
        long k = ((long)face << 16) | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        h = Math.Max(px + 4, Fonts.MetricsOf(face, px).Line);
        _lines[k] = h; return h;
    }
    public static int Width(string s, int px, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w; return w;
    }
    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px = 13, int face = Reg) { if (!string.IsNullOrEmpty(s)) dc.TextIn(x, y, s, color, face, px); }
    public static void DrawCenter(DrawingContext dc, Rect r, string s, int color, int px = 13, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return;
        dc.TextIn(r.X + (r.Width - Width(s, px, face)) / 2, r.Y + (r.Height - LineH(px, face)) / 2, s, color, face, px);
    }
    public static void DrawRight(DrawingContext dc, int rightX, int y, string s, int color, int px = 13, int face = Reg) { if (!string.IsNullOrEmpty(s)) dc.TextIn(rightX - Width(s, px, face), y, s, color, face, px); }
}
