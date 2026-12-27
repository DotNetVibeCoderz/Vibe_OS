using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Kalender.Core;

namespace Kalender.UI;

public sealed class CalPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Faint, Accent, AccentSoft, Gold, OnAccent;
    public int CatWork, CatPersonal, CatStudy, CatHoliday, HolidayBg;

    public static CalPalette Of(bool dark) => dark
        ? new CalPalette
        {
            Dark = true, Bg = 0x0B1218, Surface = 0x101A22, Raised = 0x172430, Line = 0x223444,
            Ink = 0xEEF4F8, Muted = 0x8EA3B5, Faint = 0x526778, Accent = 0x56C79A, AccentSoft = 0x16392E,
            Gold = 0xE5BE62, OnAccent = 0x081611,
            CatWork = 0x5EA8F2, CatPersonal = 0x56C79A, CatStudy = 0xB88CE8, CatHoliday = 0xEB6B6B, HolidayBg = 0x26161B
        }
        : new CalPalette
        {
            Dark = false, Bg = 0xEEF2F5, Surface = 0xF9FBFD, Raised = 0xFFFFFF, Line = 0xCCD6DF,
            Ink = 0x13222E, Muted = 0x526575, Faint = 0x8A9CAC, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF,
            CatWork = 0x246BB8, CatPersonal = 0x157354, CatStudy = 0x7A49B8, CatHoliday = 0xC63B3B, HolidayBg = 0xFCEAEA
        };

    public int ColorOf(EventCategory c) => c switch
    {
        EventCategory.Personal => CatPersonal,
        EventCategory.Study    => CatStudy,
        EventCategory.Holiday  => CatHoliday,
        _                      => CatWork,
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
}
