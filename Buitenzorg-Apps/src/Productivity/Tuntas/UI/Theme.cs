using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Buitenzorg.UI;
using Tuntas.Core;
using SD = System.Drawing;

namespace Tuntas.UI;

public sealed class BoardPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent;
    public int ColTodo, ColDoing, ColDone, PrioHigh, PrioMed, PrioLow;

    public static BoardPalette Of(bool dark) => dark
        ? new BoardPalette
        {
            Dark = true, Bg = 0x0B1314, Surface = 0x111E20, Raised = 0x182A2D, Line = 0x243B3F,
            Ink = 0xEEF5F5, Muted = 0x8EA8AC, Accent = 0x56C79A, AccentSoft = 0x16392E,
            Gold = 0xE5BE62, OnAccent = 0x081712,
            ColTodo = 0x62A8F2, ColDoing = 0xE5BE62, ColDone = 0x56C79A,
            PrioHigh = 0xEB6B6B, PrioMed = 0xE5BE62, PrioLow = 0x56C79A
        }
        : new BoardPalette
        {
            Dark = false, Bg = 0xEDF3F3, Surface = 0xF9FCFC, Raised = 0xFFFFFF, Line = 0xCAD8D9,
            Ink = 0x122628, Muted = 0x506B6E, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF,
            ColTodo = 0x246BB8, ColDoing = 0xB88218, ColDone = 0x157354,
            PrioHigh = 0xC63B3B, PrioMed = 0xB87E14, PrioLow = 0x157354
        };

    public int PrioColor(TaskPriority pr) => pr switch
    {
        TaskPriority.High => PrioHigh,
        TaskPriority.Low  => PrioLow,
        _                 => PrioMed,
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

/// <summary>Anti-aliased circular Pomodoro countdown ring rendered via System.Drawing (RustBCL Skia).</summary>
public static class FocusRingArt
{
    static SD.Bitmap _cache;
    static string _cacheKey = "";

    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap Render(TaskBoard board, int size, BoardPalette p)
    {
        if (size < 140) return null;
        string clock = board.FormatClock();
        string key = $"{size}|{p.Dark}|{board.Phase}|{clock}|{board.TimerRunning}";
        if (key == _cacheKey && _cache != null) return _cache;

        try
        {
            var bmp = new SD.Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(C(p.Surface));

            int stroke = 14;
            int pad = 18;
            var rect = new RectangleF(pad, pad, size - pad * 2, size - pad * 2);

            using var trackPen = new Pen(C(p.Line), stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawEllipse(trackPen, rect);

            int ringCol = board.Phase == PomodoroPhase.Focus ? p.Accent : p.Gold;
            float sweep = Math.Max(6f, (float)((1.0 - board.PhaseProgress) * 360.0));
            using var arcPen = new Pen(C(ringCol), stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(arcPen, rect, -90f, sweep);

            // Subtle inner disc
            using var discBr = new SolidBrush(C(p.Bg));
            g.FillEllipse(discBr, pad + stroke + 6, pad + stroke + 6, size - (pad + stroke + 6) * 2, size - (pad + stroke + 6) * 2);

            // Centered digital timer
            using var fClock = new SD.Font(FontFamily.GenericSansSerif, size * 0.21f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fSub   = new SD.Font(FontFamily.GenericSansSerif, 12f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var inkBr  = new SolidBrush(C(p.Ink));
            using var accBr  = new SolidBrush(C(ringCol));

            float cx = size / 2f;
            float cy = size / 2f;
            g.DrawString(clock, fClock, inkBr, cx - clock.Length * (size * 0.062f), cy - size * 0.14f);
            string tag = board.Phase == PomodoroPhase.Focus ? "POMODORO" : "BREAK";
            g.DrawString(tag, fSub, accBr, cx - tag.Length * 3.8f, cy + size * 0.12f);

            _cacheKey = key;
            _cache = bmp;
            return bmp;
        }
        catch { return null; }
    }
}
