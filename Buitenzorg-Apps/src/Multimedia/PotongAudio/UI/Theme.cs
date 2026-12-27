using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace PotongAudio.UI;

public sealed class AudioPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Amber, Emerald;

    public static AudioPalette Of(bool dark) => dark ? new AudioPalette
    {
        Dark = true,
        Bg = 0x090D14,
        Surface = 0x101723,
        Raised = 0x172233,
        Line = 0x263752,
        LineSoft = 0x1C293E,
        Ink = 0xF1F5F9,
        Sub = 0xCBD5E1,
        Muted = 0x7D92B0,
        Accent = 0x06B6D4,
        AccentSoft = 0x0D313F,
        OnAccent = 0x04151B,
        Amber = 0xF59E0B,
        Emerald = 0x10B981,
    } : new AudioPalette
    {
        Dark = false,
        Bg = 0xEEF3F8,
        Surface = 0xFFFFFF,
        Raised = 0xF4F8FC,
        Line = 0xC8D6E5,
        LineSoft = 0xE2EAF2,
        Ink = 0x0F172A,
        Sub = 0x334155,
        Muted = 0x64748B,
        Accent = 0x0891B2,
        AccentSoft = 0xCFFAFE,
        OnAccent = 0xFFFFFF,
        Amber = 0xD97706,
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
