using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KunciBrankas.Core;

namespace KunciBrankas.UI;

public sealed class VaultPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent, Danger, Blue, Purple;

    public static VaultPalette Of(bool dark) => dark
        ? new VaultPalette
        {
            Dark = true, Bg = 0x0A1110, Surface = 0x101B19, Raised = 0x172724, Line = 0x223834,
            Ink = 0xEEF5F2, Muted = 0x8CA8A0, Accent = 0x56C79A, AccentSoft = 0x16392D,
            Gold = 0xE5BE62, OnAccent = 0x071611, Danger = 0xEB6B6B, Blue = 0x62A8F2, Purple = 0xB88CE8
        }
        : new VaultPalette
        {
            Dark = false, Bg = 0xEDF2F0, Surface = 0xF9FCFA, Raised = 0xFFFFFF, Line = 0xC8D6D1,
            Ink = 0x122620, Muted = 0x4F6960, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF, Danger = 0xC63B3B, Blue = 0x246BB8, Purple = 0x7A49B8
        };

    public int CatColor(VaultCategory c) => c switch
    {
        VaultCategory.Finance => Gold,
        VaultCategory.Server  => Blue,
        VaultCategory.Note    => Purple,
        _                     => Accent,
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
