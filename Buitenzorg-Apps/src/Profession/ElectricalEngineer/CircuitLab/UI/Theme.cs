using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace CircuitLab.UI;

public sealed class Palette
{
    public int Bg, Panel, Surface, Line, LineSoft, Ink, Ink2, Ink3, Accent, AccentSoft, OnAccent, Gold, Cyan, Red;
}

public static class Theme
{
    public static readonly Palette Dark = new()
    {
        Bg = 0x070C16, Panel = 0x0D1626, Surface = 0x142238,
        Line = 0x22395B, LineSoft = 0x1A2D4A,
        Ink = 0xECF4FF, Ink2 = 0xA5BDDF, Ink3 = 0x6B88B2,
        Accent = 0xF59E0B, AccentSoft = 0x3A280A, OnAccent = 0x160E02,
        Gold = 0x10B981, Cyan = 0x38BDF8, Red = 0xEF4444,
    };

    public static readonly Palette Light = new()
    {
        Bg = 0xF2F5FA, Panel = 0xFFFFFF, Surface = 0xE8EEF7,
        Line = 0xC4D2E6, LineSoft = 0xD8E2F0,
        Ink = 0x0E1B2E, Ink2 = 0x3B5070, Ink3 = 0x667C9B,
        Accent = 0xD97706, AccentSoft = 0xFEF3C7, OnAccent = 0xFFFFFF,
        Gold = 0x059669, Cyan = 0x0284C7, Red = 0xDC2626,
    };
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
