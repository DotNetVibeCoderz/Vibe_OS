using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using InteractiveWhiteboard.Core;

namespace InteractiveWhiteboard.UI;

public static class BoardArt
{
    public static readonly Color[] InkPaletteDark = {
        Color.FromArgb(244, 250, 248), Color.FromArgb(56, 189, 248),
        Color.FromArgb(245, 158, 11),  Color.FromArgb(16, 185, 129), Color.FromArgb(244, 63, 94)
    };
    public static readonly Color[] InkPaletteLight = {
        Color.FromArgb(16, 30, 36),    Color.FromArgb(2, 132, 199),
        Color.FromArgb(217, 119, 6),   Color.FromArgb(5, 150, 105),  Color.FromArgb(225, 29, 72)
    };

    public static Bitmap RenderBoard(BoardEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 24, 22) : Color.FromArgb(252, 253, 252));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        var pal = dark ? InkPaletteDark : InkPaletteLight;

        // Teaching Backgrounds
        Color gridCol = dark ? Color.FromArgb(22, 54, 50) : Color.FromArgb(218, 232, 229);
        if (eng.Background == BoardBg.Cartesian)
        {
            using var gp = new Pen(gridCol, 1);
            for (int x = 32; x < w; x += 32) g.DrawLine(gp, x, 0, x, h);
            for (int y = 32; y < h; y += 32) g.DrawLine(gp, 0, y, w, y);
            using var axPen = new Pen(dark ? Color.FromArgb(62, 120, 112) : Color.FromArgb(118, 152, 146), 1.8f);
            g.DrawLine(axPen, 28, h / 2, w - 24, h / 2);
            g.DrawLine(axPen, w / 2, 28, w / 2, h - 24);
            using var axBr = new SolidBrush(dark ? Color.FromArgb(116, 174, 166) : Color.FromArgb(68, 102, 98));
            g.DrawString("X", fS, axBr, w - 18, h / 2 - 14);
            g.DrawString("Y", fS, axBr, w / 2 + 6, 30);
        }
        else if (eng.Background == BoardBg.Ruled)
        {
            using var rp = new Pen(gridCol, 1);
            for (int y = 40; y < h; y += 28) g.DrawLine(rp, 0, y, w, y);
            using var mp = new Pen(Color.FromArgb(120, 244, 63, 94), 1.4f);
            g.DrawLine(mp, 56, 0, 56, h);
        }
        else if (eng.Background == BoardBg.DotGrid)
        {
            using var db = new SolidBrush(dark ? Color.FromArgb(38, 86, 80) : Color.FromArgb(182, 206, 202));
            for (int x = 24; x < w; x += 28)
                for (int y = 24; y < h; y += 28)
                    g.FillEllipse(db, x - 1.5f, y - 1.5f, 3, 3);
        }

        // Draw all strokes
        foreach (var s in eng.Strokes)
        {
            if (s.Points.Count < 2) continue;
            Color c = pal[s.ColorIdx % pal.Length];
            if (s.Tool == BoardTool.Highlighter) c = Color.FromArgb(88, c);
            using var pen = new Pen(c, s.Width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            if (s.Tool == BoardTool.Arrow) pen.EndCap = LineCap.ArrowAnchor;

            if (s.Tool == BoardTool.Circle)
            {
                float cx = s.Points[0].X * w, cy = s.Points[0].Y * h;
                float r = (float)Math.Sqrt(Math.Pow((s.Points[1].X - s.Points[0].X) * w, 2) + Math.Pow((s.Points[1].Y - s.Points[0].Y) * h, 2));
                if (r > 2) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            }
            else
            {
                var pts = new PointF[s.Points.Count];
                for (int i = 0; i < s.Points.Count; i++) pts[i] = new PointF(s.Points[i].X * w, s.Points[i].Y * h);
                g.DrawLines(pen, pts);
            }
            if (!string.IsNullOrEmpty(s.Label))
            {
                var lp = s.Points[s.Points.Count / 2];
                using var lb = new SolidBrush(pal[s.ColorIdx % pal.Length]);
                g.DrawString(s.Label, fS, lb, lp.X * w + 8, lp.Y * h - 16);
            }
        }

        // Virtual Semi-Transparent Protractor (180° Busur Derajat)
        if (eng.ShowProtractor)
        {
            int px = w - 134, py = h - 76, pr = 86;
            using var pb = new SolidBrush(dark ? Color.FromArgb(42, 245, 158, 11) : Color.FromArgb(48, 217, 119, 6));
            using var pp = new Pen(Color.FromArgb(195, 245, 158, 11), 1.6f);
            g.FillPie(pb, px - pr, py - pr, pr * 2, pr * 2, 180, 180);
            g.DrawPie(pp, px - pr, py - pr, pr * 2, pr * 2, 180, 180);
            using var gBr = new SolidBrush(Color.FromArgb(245, 158, 11));
            for (int deg = 0; deg <= 180; deg += 15)
            {
                double a = (180 + deg) * Math.PI / 180.0;
                int r1 = deg % 45 == 0 ? pr - 14 : pr - 7;
                g.DrawLine(pp, px + (float)(r1 * Math.Cos(a)), py + (float)(r1 * Math.Sin(a)),
                               px + (float)(pr * Math.Cos(a)), py + (float)(pr * Math.Sin(a)));
            }
            g.DrawString("90°", fS, gBr, px - 10, py - pr + 15);
            g.DrawString("0°", fS, gBr, px + pr - 24, py - 14);
            g.DrawString("180°", fS, gBr, px - pr + 6, py - 14);
        }

        // Virtual Metric Ruler (Bottom-Left)
        if (eng.ShowRuler)
        {
            int rx = 18, ry = h - 42, rw = 220, rh = 28;
            using var rb = new SolidBrush(dark ? Color.FromArgb(62, 56, 189, 248) : Color.FromArgb(56, 2, 132, 199));
            using var rp = new Pen(Color.FromArgb(190, 56, 189, 248), 1.4f);
            using var cBr = new SolidBrush(dark ? Color.FromArgb(165, 226, 255) : Color.FromArgb(8, 72, 116));
            g.FillRectangle(rb, rx, ry, rw, rh);
            g.DrawRectangle(rp, rx, ry, rw, rh);
            for (int cm = 0; cm <= 10; cm++)
            {
                float tx = rx + 10 + cm * 20;
                g.DrawLine(rp, tx, ry, tx, ry + (cm % 2 == 0 ? 11 : 7));
                if (cm % 2 == 0) g.DrawString($"{cm}", fS, cBr, tx - 4, ry + 13);
            }
        }

        using var hdrBr = new SolidBrush(dark ? Color.FromArgb(16, 185, 129) : Color.FromArgb(5, 150, 105));
        g.DrawString(eng.SlideTitle.ToUpperInvariant(), fH, hdrBr, 14, 10);
        return bmp;
    }
}
