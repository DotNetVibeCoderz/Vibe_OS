using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace FerryLoadBalance.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Emerald, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x061014, Panel: 0x0B1B22, Surface: 0x112630, Raised: 0x183442,
        Line: 0x204557, LineSoft: 0x16313E, Ink: 0xE8F9FC, Ink2: 0x91BDC8, Ink3: 0x5B8691,
        Accent: 0x14B8A6, AccentSoft: 0x0A3936, OnAccent: 0x031817,
        Emerald: 0x10B981, Gold: 0xF59E0B, Danger: 0xEF4444);

    public static readonly Palette Light = new(
        Bg: 0xEEF6F7, Panel: 0xFFFFFF, Surface: 0xE5F1F3, Raised: 0xD7E8EB,
        Line: 0xB8D4D8, LineSoft: 0xCFE3E6, Ink: 0x092126, Ink2: 0x335B63, Ink3: 0x5F868E,
        Accent: 0x0D9488, AccentSoft: 0xCCFBF1, OnAccent: 0xFFFFFF,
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
