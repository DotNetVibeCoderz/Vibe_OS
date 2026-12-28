using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace GuidedMissileSim.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Cyan, int Emerald, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x070A12, Panel: 0x0E1422, Surface: 0x141D30, Raised: 0x1D2A44,
        Line: 0x283959, LineSoft: 0x1B2740, Ink: 0xF1F6FF, Ink2: 0xA2B5CE, Ink3: 0x647996,
        Accent: 0xF59E0B, AccentSoft: 0x3A270B, OnAccent: 0x160E03,
        Cyan: 0x38BDF8, Emerald: 0x10B981, Danger: 0xEF4444);

    public static readonly Palette Light = new(
        Bg: 0xF3F5F9, Panel: 0xFFFFFF, Surface: 0xEAEFF6, Raised: 0xDCE5F0,
        Line: 0xC2CFE0, LineSoft: 0xD7E1EE, Ink: 0x0D1A2B, Ink2: 0x41566F, Ink3: 0x6C819A,
        Accent: 0xD97706, AccentSoft: 0xFEF3C7, OnAccent: 0xFFFFFF,
        Cyan: 0x0284C7, Emerald: 0x059669, Danger: 0xDC2626);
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
