using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace NadaLatih.UI;

public sealed class MusicPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Amber, Emerald, Danger;

    public static MusicPalette Of(bool dark) => dark ? new MusicPalette
    {
        Dark = true,
        Bg = 0x0B0916,
        Surface = 0x131126,
        Raised = 0x1C1938,
        Line = 0x312C59,
        LineSoft = 0x242044,
        Ink = 0xF5F3FF,
        Sub = 0xD4D0EC,
        Muted = 0x8E89B3,
        Accent = 0xA78BFA,
        AccentSoft = 0x2A1F4D,
        OnAccent = 0x0E0A1F,
        Amber = 0xF59E0B,
        Emerald = 0x10B981,
        Danger = 0xF87171,
    } : new MusicPalette
    {
        Dark = false,
        Bg = 0xF3F1FA,
        Surface = 0xFFFFFF,
        Raised = 0xF7F5FC,
        Line = 0xD5CFF0,
        LineSoft = 0xE6E2F6,
        Ink = 0x16122B,
        Sub = 0x3B355C,
        Muted = 0x6D6690,
        Accent = 0x7C3AED,
        AccentSoft = 0xEDE9FE,
        OnAccent = 0xFFFFFF,
        Amber = 0xD97706,
        Emerald = 0x059669,
        Danger = 0xDC2626,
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
