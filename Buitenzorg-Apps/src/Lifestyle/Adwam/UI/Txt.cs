using System;
using System.Collections.Generic;
using Buitenzorg.UI;

namespace Adwam.UI;

/// <summary>Latin text measurement, wrapping, fitting, and rendering via kernel FONT_OP.</summary>
public static class Txt
{
    public const int Regular = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;

    static readonly Dictionary<long, int> _lines = new Dictionary<long, int>();
    static readonly Dictionary<string, int> _widths = new Dictionary<string, int>();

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
        if (_widths.Count > 5000) _widths.Clear();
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
        if (string.IsNullOrEmpty(s) || width <= 0) return "";
        if (Width(s, px, face) <= width) return s;
        int lo = 0, hi = s.Length;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (Width(s.Substring(0, mid) + "…", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "…";
    }

    public static List<string> Wrap(string text, int width, int px, int face = Regular, int maxLines = 0)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text) || width <= 10) return lines;
        foreach (var para in text.Split('\n'))
        {
            if (para.Length == 0) { lines.Add(""); continue; }
            if (Width(para, px, face) <= width)
            {
                lines.Add(para);
                if (maxLines > 0 && lines.Count >= maxLines) return lines;
                continue;
            }
            var words = para.Split(' ');
            string line = "";
            foreach (var w in words)
            {
                string cand = line.Length == 0 ? w : line + " " + w;
                if (line.Length > 0 && Width(cand, px, face) > width)
                {
                    lines.Add(line);
                    if (maxLines > 0 && lines.Count == maxLines)
                    {
                        lines[lines.Count - 1] = Fit(line + " " + w, width, px, face);
                        return lines;
                    }
                    line = w;
                }
                else line = cand;
            }
            if (line.Length > 0)
            {
                lines.Add(line);
                if (maxLines > 0 && lines.Count >= maxLines) return lines;
            }
        }
        return lines;
    }
}
