using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace InteractiveWhiteboard.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Cyan, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x071110, Panel: 0x0C1B19, Surface: 0x122624, Raised: 0x193431,
        Line: 0x224642, LineSoft: 0x17312E, Ink: 0xECFBF8, Ink2: 0x97C2BA, Ink3: 0x5E8A82,
        Accent: 0x10B981, AccentSoft: 0x0A352A, OnAccent: 0x031812,
        Cyan: 0x38BDF8, Gold: 0xF59E0B, Danger: 0xF43F5E);

    public static readonly Palette Light = new(
        Bg: 0xF1F6F5, Panel: 0xFFFFFF, Surface: 0xE7F1EF, Raised: 0xD8E8E5,
        Line: 0xB8D2CD, LineSoft: 0xD1E2DF, Ink: 0x0B211E, Ink2: 0x365C56, Ink3: 0x62857F,
        Accent: 0x059669, AccentSoft: 0xD1FAE5, OnAccent: 0xFFFFFF,
        Cyan: 0x0284C7, Gold: 0xD97706, Danger: 0xE11D48);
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
