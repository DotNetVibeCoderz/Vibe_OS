using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace SonarSimulator.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Cyan, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x050C0D, Panel: 0x0A1619, Surface: 0x0F2125, Raised: 0x162E34,
        Line: 0x1E3F47, LineSoft: 0x142C32, Ink: 0xE8FBF6, Ink2: 0x8FC4B8, Ink3: 0x568A7F,
        Accent: 0x10B981, AccentSoft: 0x0A3429, OnAccent: 0x031812,
        Cyan: 0x38BDF8, Gold: 0xF59E0B, Danger: 0xEF4444);

    public static readonly Palette Light = new(
        Bg: 0xF0F6F5, Panel: 0xFFFFFF, Surface: 0xE6F1EF, Raised: 0xD8E8E5,
        Line: 0xB8D2CD, LineSoft: 0xD0E3DF, Ink: 0x091F1C, Ink2: 0x345B55, Ink3: 0x5E857E,
        Accent: 0x059669, AccentSoft: 0xD1FAE5, OnAccent: 0xFFFFFF,
        Cyan: 0x0284C7, Gold: 0xD97706, Danger: 0xDC2626);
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
