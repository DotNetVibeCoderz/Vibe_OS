using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using Buitenzorg.UI;
using IramaBeat.Core;
using SD = System.Drawing;

namespace IramaBeat.UI;

public sealed class BeatPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, LineSoft, Ink, Muted;
    public int Accent, AccentSoft, OnAccent, Gold, PadOff, PadAlt;

    public static BeatPalette Of(bool dark) => dark ? new BeatPalette
    {
        Dark = true, Bg = 0x0A0E14, Surface = 0x121924, Raised = 0x1A2434, Line = 0x28364C, LineSoft = 0x1D2839,
        Ink = 0xF1F5F9, Muted = 0x899BB5, Accent = 0x10B981, AccentSoft = 0x13382D, OnAccent = 0x051B12,
        Gold = 0xF59E0B, PadOff = 0x16202E, PadAlt = 0x1C283A
    } : new BeatPalette
    {
        Dark = false, Bg = 0xEEF2F6, Surface = 0xFFFFFF, Raised = 0xF8FAFC, Line = 0xCBD5E1, LineSoft = 0xE2E8F0,
        Ink = 0x0F172A, Muted = 0x526580, Accent = 0x059669, AccentSoft = 0xD1FAE5, OnAccent = 0xFFFFFF,
        Gold = 0xD97706, PadOff = 0xE7EDF5, PadAlt = 0xDCE4EF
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

public static class BeatWaveArt
{
    static readonly Dictionary<string, SD.Bitmap> Cache = new();
    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap RenderScope(BeatEngine eng, bool dark, int w, int h)
    {
        w = Math.Max(260, w); h = Math.Max(80, h);
        string key = $"{eng.Revision}:{eng.CurrentStep}:{dark}:{w}x{h}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        if (Cache.Count > 16) Cache.Clear();

        var bmp = new SD.Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(dark ? SD.Color.FromArgb(255, 12, 18, 28) : SD.Color.FromArgb(255, 248, 250, 253));

            float midY = h * 0.5f;
            using (var pGrid = new Pen(dark ? SD.Color.FromArgb(255, 25, 36, 52) : SD.Color.FromArgb(255, 224, 232, 242), 1f))
            {
                g.DrawLine(pGrid, 0, midY, w, midY);
                for (int b = 1; b < 4; b++)
                {
                    float bx = w * b / 4f;
                    g.DrawLine(pGrid, bx, 0, bx, h);
                }
            }

            // 16-bar translucent spectrum backdrop
            float colW = w / 16f;
            for (int s = 0; s < 16; s++)
            {
                bool cur = s == eng.CurrentStep;
                float bh = eng.Spectrum[s] * (h - 14f);
                var col = cur ? C(0xF59E0B, dark ? 115 : 95) : C(0x10B981, dark ? 44 : 38);
                using var br = new SolidBrush(col);
                g.FillRectangle(br, s * colW + 3f, h - bh, colW - 6f, bh);
            }

            // Symmetric PCM waveform envelope
            int n = eng.WavePreview.Length;
            float dx = w / (float)n;
            using var wavePen = new Pen(C(0x38BDF8, 235), 2.0f);
            using var fillBr = new SolidBrush(C(0x38BDF8, dark ? 64 : 52));
            var topPts = new PointF[n];
            var poly = new PointF[n * 2];
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) * dx;
                float amp = eng.WavePreview[i] * (h * 0.43f);
                topPts[i] = new PointF(x, midY - amp);
                poly[i] = new PointF(x, midY - amp);
                poly[2 * n - 1 - i] = new PointF(x, midY + amp);
            }
            g.FillPolygon(fillBr, poly);
            g.DrawLines(wavePen, topPts);

            // Active Playhead Cursor
            float px = (eng.CurrentStep + 0.5f) * colW;
            using var headPen = new Pen(C(0xF59E0B, 240), 2.2f);
            g.DrawLine(headPen, px, 2, px, h - 2);
        }

        Cache[key] = bmp;
        return bmp;
    }
}
