using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace JurnalHarian.UI;

public sealed class JournalPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Emerald, Cyan;

    public static JournalPalette Of(bool dark) => dark ? new JournalPalette
    {
        Dark = true,
        Bg = 0x110E0C,
        Surface = 0x1B1613,
        Raised = 0x261F1B,
        Line = 0x3D322B,
        LineSoft = 0x2E2621,
        Ink = 0xFAF6F2,
        Sub = 0xDACFC5,
        Muted = 0x9C8D80,
        Accent = 0xF59E0B,
        AccentSoft = 0x3A270F,
        OnAccent = 0x1A1107,
        Emerald = 0x10B981,
        Cyan = 0x38BDF8,
    } : new JournalPalette
    {
        Dark = false,
        Bg = 0xF6F1EA,
        Surface = 0xFFFDF9,
        Raised = 0xF3ECE2,
        Line = 0xDDD3C5,
        LineSoft = 0xEAE2D6,
        Ink = 0x1F1813,
        Sub = 0x4A3E35,
        Muted = 0x827366,
        Accent = 0xD97706,
        AccentSoft = 0xFEF3C7,
        OnAccent = 0xFFFFFF,
        Emerald = 0x059669,
        Cyan = 0x0284C7,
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
