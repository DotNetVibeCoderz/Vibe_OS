using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace PapanKlasik.UI;

public sealed class GamePalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Amber, Crimson;

    public static GamePalette Of(bool dark) => dark ? new GamePalette
    {
        Dark = true,
        Bg = 0x0B100E,
        Surface = 0x121B17,
        Raised = 0x1A2822,
        Line = 0x2B4237,
        LineSoft = 0x20332A,
        Ink = 0xF3F7F5,
        Sub = 0xC9DBD2,
        Muted = 0x7E9C8E,
        Accent = 0x10B981,
        AccentSoft = 0x0E3328,
        OnAccent = 0x05140F,
        Amber = 0xF59E0B,
        Crimson = 0xF43F5E,
    } : new GamePalette
    {
        Dark = false,
        Bg = 0xEFECE6,
        Surface = 0xFFFFFF,
        Raised = 0xF6F3EC,
        Line = 0xD2CBBF,
        LineSoft = 0xE5DFD5,
        Ink = 0x1A1815,
        Sub = 0x453F37,
        Muted = 0x787166,
        Accent = 0x059669,
        AccentSoft = 0xD1FAE5,
        OnAccent = 0xFFFFFF,
        Amber = 0xD97706,
        Crimson = 0xE11D48,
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
