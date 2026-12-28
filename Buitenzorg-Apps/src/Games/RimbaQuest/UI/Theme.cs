using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace RimbaQuest.UI;

public sealed record Palette(
    int Bg, int Panel, int Surface, int Raised, int Line, int LineSoft,
    int Ink, int Ink2, int Ink3,
    int Accent, int AccentSoft, int OnAccent,
    int HpBar, int MpBar, int XpBar, int Gold, int Crystal, int Danger);

public static class Theme
{
    public static readonly Palette Dark = new(
        Bg:         0x0A120E,
        Panel:      0x101D16,
        Surface:    0x16271E,
        Raised:     0x1F3629,
        Line:       0x2B4938,
        LineSoft:   0x1C3025,
        Ink:        0xECF7F0,
        Ink2:       0xA6C4B2,
        Ink3:       0x6B8A78,
        Accent:     0x10B981,
        AccentSoft: 0x12382A,
        OnAccent:   0x041A12,
        HpBar:      0xEF4444,
        MpBar:      0x38BDF8,
        XpBar:      0xF59E0B,
        Gold:       0xFBBF24,
        Crystal:    0x34D399,
        Danger:     0xF87171);

    public static readonly Palette Light = new(
        Bg:         0xF2F6F3,
        Panel:      0xFFFFFF,
        Surface:    0xEBF2ED,
        Raised:     0xDFEAE2,
        Line:       0xC2D6C8,
        LineSoft:   0xD9E6DD,
        Ink:        0x102318,
        Ink2:       0x3E5B49,
        Ink3:       0x698574,
        Accent:     0x059669,
        AccentSoft: 0xD1FAE5,
        OnAccent:   0xFFFFFF,
        HpBar:      0xDC2626,
        MpBar:      0x0284C7,
        XpBar:      0xD97706,
        Gold:       0xB45309,
        Crystal:    0x059669,
        Danger:     0xDC2626);
}

public static class Txt
{
    public const int Reg  = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
    public const int Mono = Fonts.MonoFont;
    static readonly Dictionary<long, int> _lines = new();
    static readonly Dictionary<string, int> _widths = new();

    public static int LineH(int px, int face = Reg)
    {
        long k = ((long)face << 16) | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        var m = Fonts.MetricsOf(face, px);
        h = Math.Max(px + 4, m.Line);
        _lines[k] = h;
        return h;
    }

    public static int Width(string s, int px, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w;
        return w;
    }

    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px = 13, int face = Reg)
    {
        if (!string.IsNullOrEmpty(s)) dc.TextIn(x, y, s, color, face, px);
    }

    public static void DrawCenter(DrawingContext dc, Rect r, string s, int color, int px = 13, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return;
        int w = Width(s, px, face);
        int h = LineH(px, face);
        dc.TextIn(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, s, color, face, px);
    }

    public static void DrawRight(DrawingContext dc, int rightX, int y, string s, int color, int px = 13, int face = Reg)
    {
        if (string.IsNullOrEmpty(s)) return;
        dc.TextIn(rightX - Width(s, px, face), y, s, color, face, px);
    }
}
