using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace Cuaca.UI;

public sealed class WeatherPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Amber, Cyan, Emerald;

    public static WeatherPalette Of(bool dark) => dark ? new WeatherPalette
    {
        Dark = true,
        Bg = 0x080F1B,
        Surface = 0x101A2C,
        Raised = 0x182740,
        Line = 0x263B5C,
        LineSoft = 0x1D2E49,
        Ink = 0xF1F6FC,
        Sub = 0xC6D6EA,
        Muted = 0x7D96B8,
        Accent = 0x38BDF8,
        AccentSoft = 0x10314D,
        OnAccent = 0x051624,
        Amber = 0xFBBF24,
        Cyan = 0x2DD4BF,
        Emerald = 0x10B981,
    } : new WeatherPalette
    {
        Dark = false,
        Bg = 0xECF4FA,
        Surface = 0xFFFFFF,
        Raised = 0xF2F7FC,
        Line = 0xC5D8EA,
        LineSoft = 0xE0ECF6,
        Ink = 0x0F172A,
        Sub = 0x334155,
        Muted = 0x64748B,
        Accent = 0x0284C7,
        AccentSoft = 0xE0F2FE,
        OnAccent = 0xFFFFFF,
        Amber = 0xD97706,
        Cyan = 0x0D9488,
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
