// Latin text at any size in the system UI font (the kernel draws it; measured
// through FONT_OP), with word wrapping and ellipsis.

using Buitenzorg.UI;

namespace MQuran;

public static class Txt
{
    public const int Regular = Fonts.UiFont, Bold = Fonts.UiFont + 1;
    static readonly Dictionary<long, int> _lines = new Dictionary<long, int>();
    static readonly Dictionary<string, int> _widths = new Dictionary<string, int>();

    public static int LineH(int px, int face = Regular)
    {
        long k = (long)face << 16 | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        var m = Fonts.MetricsOf(face, px);
        h = Math.Max(px + 4, m.Line);
        _lines[k] = h;
        return h;
    }

    public static int Width(string s, int px, int face = Regular)
    {
        if (s.Length == 0) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w;
        return w;
    }

    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px, int face = Regular)
    {
        if (s.Length > 0) dc.TextIn(x, y, s, color, face, px);
    }

    /// <summary>The text cut to `width` with an ellipsis.</summary>
    public static string Fit(string s, int width, int px, int face = Regular)
    {
        if (Width(s, px, face) <= width) return s;
        int lo = 0, hi = s.Length;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (Width(s.Substring(0, mid) + "…", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "…";
    }

    /// <summary>Lines of at most `width` pixels, broken at spaces.</summary>
    public static List<string> Wrap(string text, int width, int px, int face = Regular, int maxLines = 0)
    {
        var lines = new List<string>();
        if (text.Length == 0 || width <= 0) return lines;
        if (Width(text, px, face) <= width) { lines.Add(text); return lines; }
        var words = text.Split(' ');
        string line = "";
        foreach (var w in words)
        {
            string cand = line.Length == 0 ? w : line + " " + w;
            if (line.Length > 0 && Width(cand, px, face) > width)
            {
                lines.Add(line);
                if (maxLines > 0 && lines.Count == maxLines) { lines[lines.Count - 1] = Fit(line + " " + w + "…", width, px, face); return lines; }
                line = w;
            }
            else line = cand;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }
}
