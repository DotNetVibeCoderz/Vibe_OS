using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace TebakKata.UI;

public sealed class WordPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted;
    public int Accent, AccentSoft, OnAccent;
    public int TileEmpty, TileFilled, TileExact, TilePresent, TileAbsent;
    public int KeyBg, KeyText, Gold;

    public static WordPalette Of(bool dark) => dark
        ? new WordPalette
        {
            Dark = true,
            Bg = 0x0B101B,
            Surface = 0x131B2B,
            Raised = 0x1C273D,
            Line = 0x2B3B59,
            Ink = 0xF1F5F9,
            Muted = 0x8EA0BC,
            Accent = 0x22C55E,
            AccentSoft = 0x153B27,
            OnAccent = 0x06190D,
            TileEmpty = 0x111827,
            TileFilled = 0x1E293B,
            TileExact = 0x16A34A,
            TilePresent = 0xD97706,
            TileAbsent = 0x334155,
            KeyBg = 0x25334C,
            KeyText = 0xF8FAFC,
            Gold = 0xF59E0B,
        }
        : new WordPalette
        {
            Dark = false,
            Bg = 0xEFF3F8,
            Surface = 0xFFFFFF,
            Raised = 0xF8FAFC,
            Line = 0xCBD5E1,
            Ink = 0x0F172A,
            Muted = 0x526580,
            Accent = 0x15803D,
            AccentSoft = 0xDCFCE7,
            OnAccent = 0xFFFFFF,
            TileEmpty = 0xFFFFFF,
            TileFilled = 0xF1F5F9,
            TileExact = 0x16A34A,
            TilePresent = 0xD97706,
            TileAbsent = 0x64748B,
            KeyBg = 0xDCE3EC,
            KeyText = 0x0F172A,
            Gold = 0xB45309,
        };
}

public static class Txt
{
    public const int Regular = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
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

    public static string Fit(string s, int width, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s) || width <= 4) return "";
        if (Width(s, px, face) <= width) return s;
        int lo = 0, hi = s.Length;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (Width(s.Substring(0, mid) + "..", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "..";
    }
}
