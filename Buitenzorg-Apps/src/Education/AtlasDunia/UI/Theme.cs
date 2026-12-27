using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace AtlasDunia.UI;

public sealed class AtlasPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Emerald, Amber, Danger;

    public static AtlasPalette Of(bool dark) => dark ? new AtlasPalette
    {
        Dark = true,
        Bg = 0x080E18,
        Surface = 0x0F1726,
        Raised = 0x172338,
        Line = 0x253854,
        LineSoft = 0x1B2940,
        Ink = 0xF1F5F9,
        Sub = 0xCBD5E1,
        Muted = 0x7F95B5,
        Accent = 0x38BDF8,
        AccentSoft = 0x0F2D45,
        OnAccent = 0x051522,
        Emerald = 0x10B981,
        Amber = 0xF59E0B,
        Danger = 0xF87171,
    } : new AtlasPalette
    {
        Dark = false,
        Bg = 0xECF3F8,
        Surface = 0xFFFFFF,
        Raised = 0xF3F7FB,
        Line = 0xC6D5E6,
        LineSoft = 0xDFEAEF,
        Ink = 0x0F172A,
        Sub = 0x334155,
        Muted = 0x64748B,
        Accent = 0x0284C7,
        AccentSoft = 0xE0F2FE,
        OnAccent = 0xFFFFFF,
        Emerald = 0x059669,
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
