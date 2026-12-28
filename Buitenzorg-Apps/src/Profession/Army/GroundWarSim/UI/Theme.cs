using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace GroundWarSim.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int BlueForce, int RedForce, int Gold);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x0A0E0A, Panel: 0x121913, Surface: 0x18221A, Raised: 0x223024,
        Line: 0x2F4232, LineSoft: 0x1F2C21, Ink: 0xEFF5F0, Ink2: 0xA8BDA9, Ink3: 0x6E8770,
        Accent: 0x38BDF8, AccentSoft: 0x102F42, OnAccent: 0x051622,
        BlueForce: 0x38BDF8, RedForce: 0xEF4444, Gold: 0xF59E0B);

    public static readonly Palette Light = new(
        Bg: 0xF2F5F2, Panel: 0xFFFFFF, Surface: 0xE8EFE9, Raised: 0xDCE6DE,
        Line: 0xC1D1C4, LineSoft: 0xD6E3D8, Ink: 0x101E13, Ink2: 0x415945, Ink3: 0x6C8470,
        Accent: 0x0284C7, AccentSoft: 0xE0F2FE, OnAccent: 0xFFFFFF,
        BlueForce: 0x0284C7, RedForce: 0xDC2626, Gold: 0xD97706);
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
