using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Buitenzorg.UI;
using IngatKartu.Core;
using SD = System.Drawing;

namespace IngatKartu.UI;

public sealed class StudyPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Card, Line, Ink, Muted, Faint,
               Accent, AccentSoft, Gold, OnAccent, HeroTop, HeroBot, Danger, Good, Warn, Blue;

    public static StudyPalette Of(bool dark) => dark
        ? new StudyPalette
        {
            Dark = true,
            Bg = 0x0A1118, Surface = 0x101A24, Raised = 0x172432, Card = 0x13202D, Line = 0x22364A,
            Ink = 0xEFF4FA, Muted = 0x91A7BD, Faint = 0x566D82,
            Accent = 0x56C79A, AccentSoft = 0x16382E, Gold = 0xE5BE62, OnAccent = 0x071A14,
            HeroTop = 0x122C3B, HeroBot = 0x0C1C27, Danger = 0xE66D6D, Good = 0x56C79A, Warn = 0xE5A852, Blue = 0x6AA8F0
        }
        : new StudyPalette
        {
            Dark = false,
            Bg = 0xEEF2F6, Surface = 0xF9FBFD, Raised = 0xFFFFFF, Card = 0xFFFFFF, Line = 0xCFD9E3,
            Ink = 0x132231, Muted = 0x516579, Faint = 0x899CAE,
            Accent = 0x157354, AccentSoft = 0xD7ECE3, Gold = 0x9E731D, OnAccent = 0xFFFFFF,
            HeroTop = 0x163D52, HeroBot = 0x0F2938, Danger = 0xC43D3D, Good = 0x1A7C54, Warn = 0xB8731A, Blue = 0x255EA8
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

    public static List<string> Wrap(string text, int width, int px, int face = Regular, int maxLines = 4)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text) || width <= 20) return lines;
        foreach (var para in text.Split('\n'))
        {
            var words = para.Split(' ');
            string line = "";
            foreach (var w in words)
            {
                string cand = line.Length == 0 ? w : line + " " + w;
                if (line.Length > 0 && Width(cand, px, face) > width)
                {
                    lines.Add(line);
                    if (maxLines > 0 && lines.Count >= maxLines) { lines[^1] = Fit(lines[^1] + " " + w, width, px, face); return lines; }
                    line = w;
                }
                else line = cand;
            }
            if (line.Length > 0) lines.Add(line);
            if (maxLines > 0 && lines.Count >= maxLines) return lines;
        }
        return lines;
    }
}

/// <summary>Anti-aliased 7-week study heatmap and card maturity chart rendered via System.Drawing.</summary>
public static class StatsArt
{
    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap RenderHeatmap(SrsStore store, DateTime today, int w, int h, StudyPalette p)
    {
        try
        {
            var bmp = new SD.Bitmap(w, h);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(C(p.Surface));

            int cols = 10, rows = 7;
            int cell = Math.Min((w - 50) / cols - 5, (h - 42) / rows - 4);
            cell = Math.Clamp(cell, 12, 22);
            int gap = 5;
            int startX = 34, startY = 16;

            using var font = new SD.Font(FontFamily.GenericSansSerif, 10f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var mutedBr = new SolidBrush(C(p.Muted));
            string[] dayLbls = I18n.IsEn ? new[] { "M", "", "W", "", "F", "", "S" } : new[] { "S", "", "R", "", "J", "", "M" };
            for (int r = 0; r < rows; r++)
                if (dayLbls[r].Length > 0) g.DrawString(dayLbls[r], font, mutedBr, 12, startY + r * (cell + gap) + 2);

            int totalDays = cols * rows;
            var startDate = today.Date.AddDays(-(totalDays - 1));
            for (int i = 0; i < totalDays; i++)
            {
                int col = i / rows;
                int row = i % rows;
                var d = startDate.AddDays(i);
                int count = store.ReviewsOn(d);
                int x = startX + col * (cell + gap);
                int y = startY + row * (cell + gap);
                int fill = count == 0 ? p.Bg
                         : count < 10 ? Mix(p.Bg, p.Accent, 42)
                         : count < 20 ? Mix(p.Bg, p.Accent, 72)
                         : p.Accent;
                using var br = new SolidBrush(C(fill));
                g.FillRectangle(br, x, y, cell, cell);
                using var pen = new Pen(C(d == today.Date ? p.Gold : p.Line, d == today.Date ? 255 : 140), d == today.Date ? 1.5f : 1f);
                g.DrawRectangle(pen, x, y, cell, cell);
            }
            return bmp;
        }
        catch { return null; }
    }

    public static SD.Bitmap RenderMasteryDonut(SrsStore store, int w, int h, StudyPalette p)
    {
        try
        {
            int nNew = 0, nLearn = 0, nYoung = 0, nMature = 0;
            foreach (var d in store.Decks)
                foreach (var c in d.Cards)
                    switch (c.Maturity)
                    {
                        case CardMaturity.New: nNew++; break;
                        case CardMaturity.Learning: nLearn++; break;
                        case CardMaturity.Young: nYoung++; break;
                        case CardMaturity.Mature: nMature++; break;
                    }

            int total = Math.Max(1, nNew + nLearn + nYoung + nMature);
            var bmp = new SD.Bitmap(w, h);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(C(p.Surface));

            int diam = Math.Min(h - 28, Math.Min(w / 2 - 20, 150));
            float cx = 24 + diam / 2f, cy = h / 2f;
            var rect = new RectangleF(cx - diam / 2f, cy - diam / 2f, diam, diam);

            (string Lbl, int Cnt, int Col)[] segs =
            {
                (I18n.T("stats.mature"),   nMature, p.Accent),
                (I18n.T("stats.young"),    nYoung,  p.Blue),
                (I18n.T("stats.learning"), nLearn,  p.Gold),
                (I18n.T("stats.new"),      nNew,    p.Faint),
            };

            float ang = -90f;
            foreach (var seg in segs)
            {
                if (seg.Cnt <= 0) continue;
                float sw = seg.Cnt * 360f / total;
                using var br = new SolidBrush(C(seg.Col));
                g.FillPie(br, rect.X, rect.Y, rect.Width, rect.Height, ang, sw);
                ang += sw;
            }
            float hole = diam * 0.56f;
            using (var hb = new SolidBrush(C(p.Surface)))
                g.FillEllipse(hb, cx - hole / 2f, cy - hole / 2f, hole, hole);

            using var bigFont = new SD.Font(FontFamily.GenericSansSerif, 14f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var smFont = new SD.Font(FontFamily.GenericSansSerif, 11f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var inkBr = new SolidBrush(C(p.Ink));
            using var mutBr = new SolidBrush(C(p.Muted));
            g.DrawString($"{total}", bigFont, inkBr, cx - 14, cy - 9);

            int lx = (int)(cx + diam / 2f + 24);
            int ly = Math.Max(18, (int)(cy - 44));
            foreach (var seg in segs)
            {
                using var sw = new SolidBrush(C(seg.Col));
                g.FillRectangle(sw, lx, ly + 3, 10, 10);
                g.DrawString($"{seg.Lbl}: {seg.Cnt}", smFont, inkBr, lx + 16, ly);
                ly += 22;
            }
            return bmp;
        }
        catch { return null; }
    }

    static int Mix(int a, int b, int pct)
    {
        int r = ((a >> 16) & 0xFF) + (((b >> 16) & 0xFF) - ((a >> 16) & 0xFF)) * pct / 100;
        int g = ((a >> 8) & 0xFF) + (((b >> 8) & 0xFF) - ((a >> 8) & 0xFF)) * pct / 100;
        int bl = (a & 0xFF) + ((b & 0xFF) - (a & 0xFF)) * pct / 100;
        return (Math.Clamp(r, 0, 255) << 16) | (Math.Clamp(g, 0, 255) << 8) | Math.Clamp(bl, 0, 255);
    }
}
