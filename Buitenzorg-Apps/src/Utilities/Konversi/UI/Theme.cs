using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace Konversi.UI;

public sealed class KonversiPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Teal, Amber, Danger;

    public static KonversiPalette Of(bool dark) => dark ? new KonversiPalette
    {
        Dark = true,
        Bg = 0x0A0F18,
        Surface = 0x111A28,
        Raised = 0x18253A,
        Line = 0x263852,
        LineSoft = 0x1C2A40,
        Ink = 0xF1F5F9,
        Sub = 0xB8C7DC,
        Muted = 0x768CA8,
        Accent = 0x14B8A6,
        AccentSoft = 0x0F3338,
        OnAccent = 0x041514,
        Teal = 0x2DD4BF,
        Amber = 0xF59E0B,
        Danger = 0xF87171,
    } : new KonversiPalette
    {
        Dark = false,
        Bg = 0xEFF4F8,
        Surface = 0xFFFFFF,
        Raised = 0xF4F8FC,
        Line = 0xCBD8E6,
        LineSoft = 0xE2EAF2,
        Ink = 0x0F172A,
        Sub = 0x334155,
        Muted = 0x64748B,
        Accent = 0x0D9488,
        AccentSoft = 0xCCFBF1,
        OnAccent = 0xFFFFFF,
        Teal = 0x0F766E,
        Amber = 0xD97706,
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

    public static string Fit(string s, int maxW, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s) || Width(s, px, face) <= maxW) return s ?? "";
        int len = s.Length;
        while (len > 1)
        {
            len--;
            string c = s.Substring(0, len) + "...";
            if (Width(c, px, face) <= maxW) return c;
        }
        return "...";
    }
}
