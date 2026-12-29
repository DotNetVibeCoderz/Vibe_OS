using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace RlStudio.UI;

public sealed class Palette
{
    public int Bg, Panel, Surface, Line, LineSoft, Ink, Ink2, Ink3, Accent, AccentSoft, OnAccent, Gold, Cyan, Red, Violet;
}

public static class Theme
{
    public static readonly Palette Dark = new()
    {
        Bg = 0x070E18, Panel = 0x0D1829, Surface = 0x152338,
        Line = 0x243B5C, LineSoft = 0x1B2E48,
        Ink = 0xEDF4FF, Ink2 = 0x9BB5D6, Ink3 = 0x6783A8,
        Accent = 0x10B981, AccentSoft = 0x0B322C, OnAccent = 0x031410,
        Gold = 0xF59E0B, Cyan = 0x38BDF8, Red = 0xEF4444, Violet = 0x8B5CF6,
    };

    public static readonly Palette Light = new()
    {
        Bg = 0xF1F5FA, Panel = 0xFFFFFF, Surface = 0xE6EEF8,
        Line = 0xC2D3E8, LineSoft = 0xD8E3F2,
        Ink = 0x0E1B2E, Ink2 = 0x3A5170, Ink3 = 0x627B9B,
        Accent = 0x059669, AccentSoft = 0xD1FAE5, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, Cyan = 0x0284C7, Red = 0xDC2626, Violet = 0x7C3AED,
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
