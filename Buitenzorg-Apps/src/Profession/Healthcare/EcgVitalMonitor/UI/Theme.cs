using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace EcgVitalMonitor.UI;

public sealed class Palette
{
    public int Bg, Panel, Surface, Line, LineSoft, Ink, Ink2, Ink3, Accent, AccentSoft, OnAccent, Gold, Cyan, Red;
}

public static class Theme
{
    public static readonly Palette Dark = new()
    {
        Bg = 0x060B0F, Panel = 0x0B131A, Surface = 0x111E28,
        Line = 0x1C3344, LineSoft = 0x162836,
        Ink = 0xEBF5FA, Ink2 = 0xA3BED0, Ink3 = 0x6A8CA2,
        Accent = 0x22C55E, AccentSoft = 0x0F311C, OnAccent = 0x031409,
        Gold = 0xF59E0B, Cyan = 0x38BDF8, Red = 0xEF4444,
    };

    public static readonly Palette Light = new()
    {
        Bg = 0xF1F5F8, Panel = 0xFFFFFF, Surface = 0xE6EEF4,
        Line = 0xC2D4E1, LineSoft = 0xD6E3EC,
        Ink = 0x0F1E2A, Ink2 = 0x395266, Ink3 = 0x637C90,
        Accent = 0x16A34A, AccentSoft = 0xDCFCE7, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, Cyan = 0x0284C7, Red = 0xDC2626,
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
