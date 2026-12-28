using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace BalapNusantara.UI;

public sealed class RacePalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Amber, Cyan, Emerald;

    public static RacePalette Of(bool dark) => dark ? new RacePalette
    {
        Dark = true,
        Bg = 0x0B0C14,
        Surface = 0x131524,
        Raised = 0x1B1F35,
        Line = 0x2D3354,
        LineSoft = 0x222742,
        Ink = 0xF8FAFC,
        Sub = 0xCBD5E1,
        Muted = 0x8590B3,
        Accent = 0xF43F5E,
        AccentSoft = 0x3D1221,
        OnAccent = 0xFFFFFF,
        Amber = 0xF59E0B,
        Cyan = 0x38BDF8,
        Emerald = 0x10B981,
    } : new RacePalette
    {
        Dark = false,
        Bg = 0xEFF2F7,
        Surface = 0xFFFFFF,
        Raised = 0xF4F6FA,
        Line = 0xCBD5E1,
        LineSoft = 0xE2E8F0,
        Ink = 0x0F172A,
        Sub = 0x334155,
        Muted = 0x64748B,
        Accent = 0xE11D48,
        AccentSoft = 0xFFE4E6,
        OnAccent = 0xFFFFFF,
        Amber = 0xD97706,
        Cyan = 0x0284C7,
        Emerald = 0x059669,
    };
}

public static class Txt
{
    public const int Regular = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
    public const int Mono = Fonts.MonoFont;
    static readonly Dictionary<long, int> _lines = new();
    static readonly Dictionary<string, int> _widths = new();

    public static int LineH(int px, int face = Regular)
    {
        long k = ((long)face << 16) | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        var m = Fonts.MetricsOf(face, px);
        h = Math.Max(px + 4, m.Line);
        _lines[k] = h;
        return h;
    }

    public static int Width(string s, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w;
        return w;
    }

    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px, int face = Regular)
    {
        if (!string.IsNullOrEmpty(s)) dc.TextIn(x, y, s, color, face, px);
    }

    public static void DrawCenter(DrawingContext dc, Rect r, string s, int color, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s)) return;
        int w = Width(s, px, face);
        int h = LineH(px, face);
        dc.TextIn(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, s, color, face, px);
    }
}
