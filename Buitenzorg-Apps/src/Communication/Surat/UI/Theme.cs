using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace Surat.UI;

public sealed class MailPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Sub, Muted;
    public int Accent, AccentSoft, OnAccent, Gold, Blue, Danger;

    public static MailPalette Of(bool dark) => dark ? new MailPalette
    {
        Dark = true, Bg = 0x0A0F1A, Surface = 0x111827, Raised = 0x1A2438, Line = 0x283650, LineSoft = 0x1D283E,
        Ink = 0xF1F5F9, Sub = 0xCBD5E1, Muted = 0x869AB8, Accent = 0x10B981, AccentSoft = 0x13382E, OnAccent = 0x051B12,
        Gold = 0xF59E0B, Blue = 0x38BDF8, Danger = 0xF43F5E
    } : new MailPalette
    {
        Dark = false, Bg = 0xEEF2F7, Surface = 0xFFFFFF, Raised = 0xF8FAFC, Line = 0xCBD5E1, LineSoft = 0xE2E8F0,
        Ink = 0x0F172A, Sub = 0x334155, Muted = 0x526580, Accent = 0x059669, AccentSoft = 0xD1FAE5, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, Blue = 0x0284C7, Danger = 0xE11D48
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

    public static List<string> Wrap(string text, int maxW, int px)
    {
        var lines = new List<string>();
        foreach (string para in (text ?? "").Replace("\r", "").Split('\n'))
        {
            if (string.IsNullOrEmpty(para)) { lines.Add(""); continue; }
            string cur = "";
            foreach (string w in para.Split(' '))
            {
                string cand = cur.Length == 0 ? w : cur + " " + w;
                if (Width(cand, px) <= maxW) cur = cand;
                else { if (cur.Length > 0) lines.Add(cur); cur = w; }
            }
            if (cur.Length > 0) lines.Add(cur);
        }
        return lines;
    }
}
