using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using Buitenzorg.UI;
using Catur.Core;
using SD = System.Drawing;

namespace Catur.UI;

public enum BoardTheme { Wood, Emerald, Slate }

public sealed class ChessPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent, Danger, Good;
    public int SqLight, SqDark, SqSelected, SqLastFrom, SqLastTo, SqCheck;

    public static ChessPalette Of(bool dark, BoardTheme board)
    {
        var p = dark
            ? new ChessPalette
            {
                Dark = true, Bg = 0x0D1210, Surface = 0x131B18, Raised = 0x1C2722, Line = 0x283831,
                Ink = 0xF0F4F1, Muted = 0x94A89F, Accent = 0x5EC79A, AccentSoft = 0x193B2E,
                Gold = 0xE5BE62, OnAccent = 0x091711, Danger = 0xE35D5D, Good = 0x5EC79A,
                SqSelected = 0xD8B448, SqLastFrom = 0x7A8C43, SqLastTo = 0x99AD4A, SqCheck = 0xD94343
            }
            : new ChessPalette
            {
                Dark = false, Bg = 0xEFF2EE, Surface = 0xFAFBF9, Raised = 0xFFFFFF, Line = 0xD1DAD3,
                Ink = 0x16241E, Muted = 0x556960, Accent = 0x187352, AccentSoft = 0xD7ECE3,
                Gold = 0x9B721D, OnAccent = 0xFFFFFF, Danger = 0xC43B3B, Good = 0x187352,
                SqSelected = 0xE6C65C, SqLastFrom = 0xC6D46B, SqLastTo = 0xB4C754, SqCheck = 0xDE4B4B
            };

        (p.SqLight, p.SqDark) = board switch
        {
            BoardTheme.Emerald => (0xE8EFE6, 0x4E8268),
            BoardTheme.Slate   => (0xDCE3EB, 0x596B82),
            _                  => (0xF0D9B5, 0xB58863), // Classic tournament Teak wood
        };
        return p;
    }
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

/// <summary>
/// Crisp Staunton-style vector chess pieces rendered to cached System.Drawing bitmaps
/// (never relies on missing Unicode chess glyphs; crisp on RustBCL Skia & Windows GDI+).
/// </summary>
public static class PieceArt
{
    static readonly Dictionary<string, SD.Bitmap> _cache = new();

    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap Get(sbyte piece, int sqSize, int sqBg)
    {
        if (piece == 0 || sqSize < 20) return null;
        string key = $"{piece}|{sqSize}|{sqBg:X6}";
        if (_cache.TryGetValue(key, out var hit)) return hit;
        if (_cache.Count > 240) _cache.Clear();

        try
        {
            var bmp = new SD.Bitmap(sqSize, sqSize);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(C(sqBg));

            bool white = piece > 0;
            int pt = Math.Abs(piece);
            float s = sqSize;

            using var fill = new SolidBrush(white ? SD.Color.FromArgb(255, 252, 249, 241) : SD.Color.FromArgb(255, 32, 34, 38));
            using var stroke = new Pen(white ? SD.Color.FromArgb(255, 42, 36, 30) : SD.Color.FromArgb(255, 226, 218, 198), Math.Max(1.6f, s * 0.034f))
            { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var detail = new Pen(white ? SD.Color.FromArgb(190, 95, 84, 70) : SD.Color.FromArgb(200, 198, 190, 174), Math.Max(1.2f, s * 0.024f));
            using var shadow = new SolidBrush(SD.Color.FromArgb(55, 0, 0, 0));

            // Base shadow ellipse
            g.FillEllipse(shadow, s * 0.17f, s * 0.81f, s * 0.66f, s * 0.11f);

            switch (pt)
            {
                case ChessBoard.Pawn:   DrawPawn(g, s, fill, stroke); break;
                case ChessBoard.Rook:   DrawRook(g, s, fill, stroke, detail); break;
                case ChessBoard.Knight: DrawKnight(g, s, fill, stroke, detail); break;
                case ChessBoard.Bishop: DrawBishop(g, s, fill, stroke, detail); break;
                case ChessBoard.Queen:  DrawQueen(g, s, fill, stroke, detail); break;
                case ChessBoard.King:   DrawKing(g, s, fill, stroke, detail); break;
            }

            _cache[key] = bmp;
            return bmp;
        }
        catch { return null; }
    }

    static PointF P(float x, float y, float s) => new(x * s, y * s);

    static void DrawBase(Graphics g, float s, Brush fill, Pen stroke)
    {
        var basePts = new[] { P(0.20f, 0.86f, s), P(0.80f, 0.86f, s), P(0.75f, 0.77f, s), P(0.25f, 0.77f, s) };
        g.FillPolygon(fill, basePts);
        g.DrawPolygon(stroke, basePts);
    }

    static void DrawPawn(Graphics g, float s, Brush fill, Pen stroke)
    {
        var body = new[] { P(0.28f, 0.78f, s), P(0.72f, 0.78f, s), P(0.60f, 0.48f, s), P(0.40f, 0.48f, s) };
        g.FillPolygon(fill, body); g.DrawPolygon(stroke, body);
        g.FillEllipse(fill, s * 0.34f, s * 0.21f, s * 0.32f, s * 0.31f);
        g.DrawEllipse(stroke, s * 0.34f, s * 0.21f, s * 0.32f, s * 0.31f);
        DrawBase(g, s, fill, stroke);
    }

    static void DrawRook(Graphics g, float s, Brush fill, Pen stroke, Pen detail)
    {
        var tower = new[]
        {
            P(0.27f, 0.78f, s), P(0.73f, 0.78f, s), P(0.67f, 0.37f, s), P(0.74f, 0.31f, s),
            P(0.74f, 0.17f, s), P(0.63f, 0.17f, s), P(0.63f, 0.25f, s), P(0.56f, 0.25f, s),
            P(0.56f, 0.17f, s), P(0.44f, 0.17f, s), P(0.44f, 0.25f, s), P(0.37f, 0.25f, s),
            P(0.37f, 0.17f, s), P(0.26f, 0.17f, s), P(0.26f, 0.31f, s), P(0.33f, 0.37f, s),
        };
        g.FillPolygon(fill, tower); g.DrawPolygon(stroke, tower);
        g.DrawLine(detail, s * 0.33f, s * 0.38f, s * 0.67f, s * 0.38f);
        DrawBase(g, s, fill, stroke);
    }

    static void DrawKnight(Graphics g, float s, Brush fill, Pen stroke, Pen detail)
    {
        var horse = new[]
        {
            P(0.27f, 0.78f, s), P(0.74f, 0.78f, s), P(0.72f, 0.45f, s), P(0.62f, 0.23f, s),
            P(0.51f, 0.15f, s), P(0.45f, 0.23f, s), P(0.30f, 0.31f, s), P(0.21f, 0.46f, s),
            P(0.28f, 0.54f, s), P(0.44f, 0.46f, s), P(0.34f, 0.62f, s),
        };
        g.FillPolygon(fill, horse); g.DrawPolygon(stroke, horse);
        g.DrawEllipse(detail, s * 0.37f, s * 0.30f, s * 0.06f, s * 0.06f);
        g.DrawLine(detail, s * 0.58f, s * 0.28f, s * 0.64f, s * 0.54f);
        DrawBase(g, s, fill, stroke);
    }

    static void DrawBishop(Graphics g, float s, Brush fill, Pen stroke, Pen detail)
    {
        var mitre = new[]
        {
            P(0.29f, 0.78f, s), P(0.71f, 0.78f, s), P(0.64f, 0.48f, s), P(0.66f, 0.35f, s),
            P(0.50f, 0.18f, s), P(0.34f, 0.35f, s), P(0.36f, 0.48f, s),
        };
        g.FillPolygon(fill, mitre); g.DrawPolygon(stroke, mitre);
        g.FillEllipse(fill, s * 0.45f, s * 0.11f, s * 0.10f, s * 0.10f);
        g.DrawEllipse(stroke, s * 0.45f, s * 0.11f, s * 0.10f, s * 0.10f);
        g.DrawLine(detail, s * 0.43f, s * 0.34f, s * 0.57f, s * 0.34f);
        g.DrawLine(detail, s * 0.50f, s * 0.27f, s * 0.50f, s * 0.42f);
        DrawBase(g, s, fill, stroke);
    }

    static void DrawQueen(Graphics g, float s, Brush fill, Pen stroke, Pen detail)
    {
        var crown = new[]
        {
            P(0.27f, 0.78f, s), P(0.73f, 0.78f, s), P(0.82f, 0.29f, s), P(0.65f, 0.49f, s),
            P(0.63f, 0.22f, s), P(0.50f, 0.46f, s), P(0.37f, 0.22f, s), P(0.35f, 0.49f, s),
            P(0.18f, 0.29f, s),
        };
        g.FillPolygon(fill, crown); g.DrawPolygon(stroke, crown);
        float[] px = { 0.18f, 0.37f, 0.50f, 0.63f, 0.82f };
        float[] py = { 0.25f, 0.18f, 0.16f, 0.18f, 0.25f };
        for (int i = 0; i < 5; i++)
        {
            g.FillEllipse(fill, (px[i] - 0.045f) * s, (py[i] - 0.045f) * s, 0.09f * s, 0.09f * s);
            g.DrawEllipse(stroke, (px[i] - 0.045f) * s, (py[i] - 0.045f) * s, 0.09f * s, 0.09f * s);
        }
        g.DrawLine(detail, s * 0.30f, s * 0.68f, s * 0.70f, s * 0.68f);
        DrawBase(g, s, fill, stroke);
    }

    static void DrawKing(Graphics g, float s, Brush fill, Pen stroke, Pen detail)
    {
        // Cross on top
        g.DrawLine(stroke, s * 0.50f, s * 0.09f, s * 0.50f, s * 0.25f);
        g.DrawLine(stroke, s * 0.42f, s * 0.15f, s * 0.58f, s * 0.15f);

        var body = new[]
        {
            P(0.27f, 0.78f, s), P(0.73f, 0.78f, s), P(0.80f, 0.40f, s), P(0.67f, 0.27f, s),
            P(0.50f, 0.33f, s), P(0.33f, 0.27f, s), P(0.20f, 0.40f, s),
        };
        g.FillPolygon(fill, body); g.DrawPolygon(stroke, body);
        g.DrawLine(detail, s * 0.50f, s * 0.34f, s * 0.50f, s * 0.66f);
        g.DrawLine(detail, s * 0.30f, s * 0.68f, s * 0.70f, s * 0.68f);
        DrawBase(g, s, fill, stroke);
    }
}
