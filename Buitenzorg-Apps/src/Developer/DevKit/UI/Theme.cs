using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace DevKit.UI;

public sealed class DevPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Gold, Cyan;

    public static DevPalette Of(bool dark) => dark ? new DevPalette
    {
        Dark = true, Bg = 0x090D16, Surface = 0x111827, Raised = 0x192338, Line = 0x283652, LineSoft = 0x1D2840,
        Ink = 0xF1F5F9, Sub = 0xCBD5E1, Muted = 0x869AB8, Accent = 0x38BDF8, AccentSoft = 0x12324B, OnAccent = 0x061926,
        Gold = 0xF59E0B, Cyan = 0x10B981
    } : new DevPalette
    {
        Dark = false, Bg = 0xEEF2F7, Surface = 0xFFFFFF, Raised = 0xF8FAFC, Line = 0xCBD5E1, LineSoft = 0xE2E8F0,
        Ink = 0x0F172A, Sub = 0x334155, Muted = 0x526580, Accent = 0x0284C7, AccentSoft = 0xE0F2FE, OnAccent = 0xFFFFFF,
        Gold = 0xB45309, Cyan = 0x059669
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

    public static List<string> WrapMono(string s, int maxW, int px)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(s)) return list;
        int cw = Math.Max(6, Width("M", px, Mono));
        int charsPerLine = Math.Max(16, maxW / cw);
        for (int i = 0; i < s.Length; i += charsPerLine)
            list.Add(s.Substring(i, Math.Min(charsPerLine, s.Length - i)));
        return list;
    }
}
