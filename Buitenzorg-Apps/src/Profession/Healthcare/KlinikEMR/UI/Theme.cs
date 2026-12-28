using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace KlinikEMR.UI;

public sealed class Palette
{
    public int Bg, Panel, Surface, Line, LineSoft, Ink, Ink2, Ink3, Accent, AccentSoft, OnAccent, Gold, Cyan, Red, Purple;
}

public static class Theme
{
    public static readonly Palette Dark = new()
    {
        Bg = 0x071112, Panel = 0x0C1A1C, Surface = 0x122528,
        Line = 0x1E3C40, LineSoft = 0x183135,
        Ink = 0xEBF7F5, Ink2 = 0xA5C7C3, Ink3 = 0x6B938E,
        Accent = 0x10B981, AccentSoft = 0x10342A, OnAccent = 0x04140F,
        Gold = 0xF59E0B, Cyan = 0x38BDF8, Red = 0xEF4444, Purple = 0xA855F7,
    };

    public static readonly Palette Light = new()
    {
        Bg = 0xF1F7F6, Panel = 0xFFFFFF, Surface = 0xE6F1EF,
        Line = 0xC2DBD7, LineSoft = 0xD6E8E5,
        Ink = 0x0D2120, Ink2 = 0x385754, Ink3 = 0x62817D,
        Accent = 0x059669, AccentSoft = 0xD1FAE5, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, Cyan = 0x0284C7, Red = 0xDC2626, Purple = 0x7C3AED,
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
