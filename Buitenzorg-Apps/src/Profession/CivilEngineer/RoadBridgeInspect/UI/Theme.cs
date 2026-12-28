using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace RoadBridgeInspect.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int Emerald, int Gold, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg: 0x080D14, Panel: 0x0F1722, Surface: 0x162232, Raised: 0x1E2E44,
        Line: 0x283E5C, LineSoft: 0x1B2B40, Ink: 0xECF4FC, Ink2: 0x97B2CF, Ink3: 0x607B99,
        Accent: 0x38BDF8, AccentSoft: 0x0D324D, OnAccent: 0x041524,
        Emerald: 0x10B981, Gold: 0xF59E0B, Danger: 0xEF4444);

    public static readonly Palette Light = new(
        Bg: 0xEEF3F9, Panel: 0xFFFFFF, Surface: 0xE6EEF7, Raised: 0xD8E4F2,
        Line: 0xBACCE2, LineSoft: 0xD2DFEE, Ink: 0x0B1D30, Ink2: 0x365272, Ink3: 0x6480A0,
        Accent: 0x0284C7, AccentSoft: 0xDBEAFE, OnAccent: 0xFFFFFF,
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
