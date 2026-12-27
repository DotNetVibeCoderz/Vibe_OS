using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KamusNusantara.Core;

namespace KamusNusantara.UI;

public sealed class KamusPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent, Blue, Purple;

    public static KamusPalette Of(bool dark) => dark
        ? new KamusPalette
        {
            Dark = true, Bg = 0x0A1019, Surface = 0x101927, Raised = 0x172436, Line = 0x22344D,
            Ink = 0xEEF4FA, Muted = 0x8EA3BC, Accent = 0x56C79A, AccentSoft = 0x16392E,
            Gold = 0xE5BE62, OnAccent = 0x071611, Blue = 0x62A8F2, Purple = 0xB88CE8
        }
        : new KamusPalette
        {
            Dark = false, Bg = 0xEEF2F6, Surface = 0xFAFCFE, Raised = 0xFFFFFF, Line = 0xCBD5E0,
            Ink = 0x132230, Muted = 0x526578, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF, Blue = 0x246BB8, Purple = 0x7A49B8
        };

    public int CatColor(DictCategory c) => c switch
    {
        DictCategory.EnId    => Blue,
        DictCategory.Tech    => Gold,
        DictCategory.Science => Purple,
        _                    => Accent,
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
            if (Width(s.Substring(0, mid) + "…", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "…";
    }

    public static int DrawWrapped(DrawingContext dc, int x, int y, int maxW, string s, int color, int px, int face = Regular, int maxLines = 3)
    {
        if (string.IsNullOrEmpty(s)) return y;
        int lh = LineH(px, face);
        var words = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string cur = "";
        int drawn = 0;
        foreach (var w in words)
        {
            string cand = cur.Length == 0 ? w : cur + " " + w;
            if (Width(cand, px, face) <= maxW) cur = cand;
            else
            {
                if (drawn + 1 >= maxLines) { Draw(dc, x, y, Fit(cur + " " + w, maxW, px, face), color, px, face); return y + lh; }
                Draw(dc, x, y, cur, color, px, face);
                y += lh; drawn++; cur = w;
            }
        }
        if (cur.Length > 0) { Draw(dc, x, y, cur, color, px, face); y += lh; }
        return y;
    }
}
