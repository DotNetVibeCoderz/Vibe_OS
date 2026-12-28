using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using ObdReader.Core;

namespace ObdReader.UI;

public static class ObdArt
{
    public static Bitmap RenderCluster(ObdEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width);
        int h = Math.Max(260, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(11, 18, 29) : Color.FromArgb(248, 251, 255));

        int dialAreaH = (int)(h * 0.57f);
        int rad = Math.Min(w / 4 - 22, dialAreaH / 2 - 14);
        rad = Math.Max(54, rad);

        int cy = dialAreaH / 2 + 8;
        DrawDial(g, w / 4 + 8, cy, rad, eng.Rpm, 8000, "RPM", $"{(int)Math.Round(eng.Rpm)}",
            Color.FromArgb(56, 189, 248), Color.FromArgb(239, 68, 68), redlineFrac: 0.78f, dark);
        DrawDial(g, (w * 3) / 4 - 8, cy, rad, eng.SpeedKmh, 220, "KM/H", $"{(int)Math.Round(eng.SpeedKmh)}",
            Color.FromArgb(16, 185, 129), Color.FromArgb(245, 158, 11), redlineFrac: 0.85f, dark);

        // Live Dual-Channel Sensor Oscilloscope at bottom
        int sx = 16, sy = dialAreaH + 14;
        int sw = w - 32, sh = Math.Max(80, h - sy - 14);
        using (var bgBr = new SolidBrush(dark ? Color.FromArgb(7, 12, 20) : Color.FromArgb(234, 242, 250)))
            g.FillRectangle(bgBr, sx, sy, sw, sh);
        using (var bdPen = new Pen(dark ? Color.FromArgb(34, 52, 78) : Color.FromArgb(192, 208, 226), 1f))
            g.DrawRectangle(bdPen, sx, sy, sw - 1, sh - 1);

        // Graticule grid
        using (var grPen = new Pen(dark ? Color.FromArgb(22, 34, 52) : Color.FromArgb(212, 224, 238), 1f))
        {
            for (int i = 1; i < 4; i++) g.DrawLine(grPen, sx, sy + sh * i / 4f, sx + sw, sy + sh * i / 4f);
            for (int i = 1; i < 8; i++) g.DrawLine(grPen, sx + sw * i / 8f, sy, sx + sw * i / 8f, sy + sh);
        }

        DrawTrace(g, eng.HistRpm, 0, 6000, sx + 4, sy + 20, sw - 8, sh - 26, Color.FromArgb(56, 189, 248), 2.2f);
        DrawTrace(g, eng.HistO2, 0, 1.0, sx + 4, sy + 20, sw - 8, sh - 26, Color.FromArgb(245, 158, 11), 2.0f);
        DrawTrace(g, eng.HistLoad, 0, 100, sx + 4, sy + 20, sw - 8, sh - 26, Color.FromArgb(16, 185, 129), 1.6f);

        using var fCap = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var bCyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var bGold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var bGrn = new SolidBrush(Color.FromArgb(16, 185, 129));
        g.DrawString($"CH1 RPM: {(int)eng.Rpm}", fCap, bCyan, sx + 10, sy + 5);
        g.DrawString($"CH2 O2: {eng.O2Voltage:F2}V", fCap, bGold, sx + 155, sy + 5);
        g.DrawString($"CH3 LOAD: {eng.EngineLoadPct:F0}%", fCap, bGrn, sx + 285, sy + 5);

        return bmp;
    }

    static void DrawDial(Graphics g, int cx, int cy, int rad, double val, double maxVal, string unit, string valueStr, Color accent, Color warn, float redlineFrac, bool dark)
    {
        var rect = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
        using (var bgBr = new SolidBrush(dark ? Color.FromArgb(16, 24, 38) : Color.FromArgb(255, 255, 255)))
            g.FillEllipse(bgBr, rect);
        using (var ringPen = new Pen(dark ? Color.FromArgb(38, 56, 84) : Color.FromArgb(196, 210, 226), 2f))
            g.DrawEllipse(ringPen, rect);

        float startDeg = 135f;
        float sweepMax = 270f;
        var arcRect = new RectangleF(cx - rad + 10, cy - rad + 10, (rad - 10) * 2, (rad - 10) * 2);

        // Background track arc
        using (var trk = new Pen(dark ? Color.FromArgb(28, 42, 64) : Color.FromArgb(218, 228, 238), 10f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(trk, arcRect, startDeg, sweepMax);

        // Redline zone
        using (var rl = new Pen(Color.FromArgb(150, warn.R, warn.G, warn.B), 10f))
            g.DrawArc(rl, arcRect, startDeg + sweepMax * redlineFrac, sweepMax * (1f - redlineFrac));

        // Active value sweep arc
        float frac = (float)Math.Clamp(val / maxVal, 0.0, 1.0);
        Color activeCol = frac >= redlineFrac ? warn : accent;
        using (var act = new Pen(activeCol, 10f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(act, arcRect, startDeg, Math.Max(3f, sweepMax * frac));

        // Tick marks
        using var tickPen = new Pen(dark ? Color.FromArgb(120, 148, 180) : Color.FromArgb(95, 118, 144), 1.4f);
        for (int i = 0; i <= 8; i++)
        {
            double ang = (startDeg + sweepMax * (i / 8.0)) * Math.PI / 180.0;
            float x1 = cx + (float)(Math.Cos(ang) * (rad - 18));
            float y1 = cy + (float)(Math.Sin(ang) * (rad - 18));
            float x2 = cx + (float)(Math.Cos(ang) * (rad - 26));
            float y2 = cy + (float)(Math.Sin(ang) * (rad - 26));
            g.DrawLine(tickPen, x1, y1, x2, y2);
        }

        // Needle
        double nAng = (startDeg + sweepMax * frac) * Math.PI / 180.0;
        float nx = cx + (float)(Math.Cos(nAng) * (rad - 24));
        float ny = cy + (float)(Math.Sin(nAng) * (rad - 24));
        using (var nPen = new Pen(activeCol, 3f) { EndCap = LineCap.Round })
            g.DrawLine(nPen, cx, cy, nx, ny);
        using (var hub = new SolidBrush(dark ? Color.FromArgb(228, 240, 252) : Color.FromArgb(22, 36, 56)))
            g.FillEllipse(hub, cx - 6, cy - 6, 12, 12);

        // Digital Readout
        using var fVal = new Font("DejaVu Sans Mono", 15f, FontStyle.Bold);
        using var fUnit = new Font("DejaVu Sans", 8.5f, FontStyle.Bold);
        using var inkBr = new SolidBrush(dark ? Color.FromArgb(240, 248, 255) : Color.FromArgb(14, 24, 40));
        using var mutBr = new SolidBrush(dark ? Color.FromArgb(140, 165, 195) : Color.FromArgb(88, 108, 132));
        var vsz = g.MeasureString(valueStr, fVal);
        var usz = g.MeasureString(unit, fUnit);
        g.DrawString(valueStr, fVal, inkBr, cx - vsz.Width / 2f, cy + rad * 0.25f);
        g.DrawString(unit, fUnit, mutBr, cx - usz.Width / 2f, cy + rad * 0.56f);
    }

    static void DrawTrace(Graphics g, List<double> hist, double minV, double maxV, int x, int y, int w, int h, Color col, float width)
    {
        if (hist.Count < 2) return;
        var pts = new PointF[hist.Count];
        for (int i = 0; i < hist.Count; i++)
        {
            float tx = x + (float)i / (hist.Count - 1) * w;
            float norm = (float)Math.Clamp((hist[i] - minV) / Math.Max(0.001, maxV - minV), 0.0, 1.0);
            float ty = y + h - norm * h;
            pts[i] = new PointF(tx, ty);
        }
        using var pen = new Pen(col, width) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, pts);
    }
}
