using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace KetikCepat.UI;

public sealed class TypingPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent, Danger;
    public int[] ZoneColors;

    public static TypingPalette Of(bool dark) => dark
        ? new TypingPalette
        {
            Dark = true, Bg = 0x0B1115, Surface = 0x111B21, Raised = 0x192730, Line = 0x253844,
            Ink = 0xEFF5F8, Muted = 0x8CA4B4, Accent = 0x56C79A, AccentSoft = 0x16392E,
            Gold = 0xE5BE62, OnAccent = 0x071611, Danger = 0xEB6B6B,
            ZoneColors = new[] { 0xD9778A, 0xE5A85C, 0xE5BE62, 0x56C79A, 0x4EC4C9, 0x62A8F2, 0x9F8CE8, 0xD9778A, 0x8CA4B4 }
        }
        : new TypingPalette
        {
            Dark = false, Bg = 0xEDF2F5, Surface = 0xF9FCFD, Raised = 0xFFFFFF, Line = 0xCAD6DE,
            Ink = 0x12222C, Muted = 0x526675, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF, Danger = 0xC63B3B,
            ZoneColors = new[] { 0xB8465E, 0xB87620, 0x9C721D, 0x157354, 0x177A80, 0x246BB8, 0x6A4EB8, 0xB8465E, 0x526675 }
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
}
