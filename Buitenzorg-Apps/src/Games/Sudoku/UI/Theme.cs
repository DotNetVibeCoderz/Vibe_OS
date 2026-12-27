using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace Sudoku.UI;

public sealed class SudokuPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, BoxLine, Ink, Muted, FixedInk, PlayerInk, NoteInk;
    public int Accent, AccentSoft, Gold, OnAccent, PeerBg, SameBg, SelBg, Danger, DangerBg;

    public static SudokuPalette Of(bool dark) => dark
        ? new SudokuPalette
        {
            Dark = true, Bg = 0x0B1016, Surface = 0x111923, Raised = 0x182330, Line = 0x243345, BoxLine = 0x56C79A,
            Ink = 0xEFF4F8, Muted = 0x8CA1B5, FixedInk = 0xEFF4F8, PlayerInk = 0x56C79A, NoteInk = 0x99B2C8,
            Accent = 0x56C79A, AccentSoft = 0x16392E, Gold = 0xE5BE62, OnAccent = 0x081611,
            PeerBg = 0x15212E, SameBg = 0x1D3933, SelBg = 0x224B3E, Danger = 0xEB6B6B, DangerBg = 0x3A1B20
        }
        : new SudokuPalette
        {
            Dark = false, Bg = 0xEEF2F5, Surface = 0xFAFCFD, Raised = 0xFFFFFF, Line = 0xC8D4DE, BoxLine = 0x157354,
            Ink = 0x13222E, Muted = 0x536676, FixedInk = 0x13222E, PlayerInk = 0x157354, NoteInk = 0x5A7184,
            Accent = 0x157354, AccentSoft = 0xD7ECE3, Gold = 0x9C721D, OnAccent = 0xFFFFFF,
            PeerBg = 0xE6EEF4, SameBg = 0xCDE7DC, SelBg = 0xBCE2D2, Danger = 0xC63B3B, DangerBg = 0xFADADA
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
