using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using GuidedMissileSim.Core;

namespace GuidedMissileSim.UI;

public static class MissileArt
{
    public static Bitmap RenderTrajectory(MissileEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width), h = Math.Max(240, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 14, 24) : Color.FromArgb(245, 249, 255));

        int padL = 52, padR = 24, padT = 32, padB = 38;
        int pw = w - padL - padR, ph = h - padT - padB;

        double maxX = Math.Max(10000, eng.Trace.Count > 0 ? Math.Max(eng.Trace.Max(s => s.Mx), eng.Trace.Max(s => s.Tx)) * 1.12 : 20000);
        double maxY = Math.Max(3000, eng.Trace.Count > 0 ? Math.Max(eng.Trace.Max(s => s.My), eng.Trace.Max(s => s.Ty)) * 1.22 : 8000);

        float MapX(double x) => padL + (float)(x / maxX * pw);
        float MapY(double y) => padT + ph - (float)(Math.Max(0, y) / maxY * ph);

        // Tactical Range/Altitude Grid
        using var grPen = new Pen(dark ? Color.FromArgb(26, 38, 60) : Color.FromArgb(208, 220, 236), 1f);
        using var fAxis = new Font("DejaVu Sans Mono", 7.8f, FontStyle.Regular);
        using var axBr = new SolidBrush(dark ? Color.FromArgb(120, 145, 178) : Color.FromArgb(88, 108, 134));

        for (int i = 0; i <= 4; i++)
        {
            float gy = padT + ph * i / 4f;
            g.DrawLine(grPen, padL, gy, padL + pw, gy);
            double altKm = maxY * (1.0 - i / 4.0) / 1000.0;
            g.DrawString($"{altKm:F1}km", fAxis, axBr, 6, gy - 6);
        }
        for (int i = 0; i <= 5; i++)
        {
            float gx = padL + pw * i / 5f;
            g.DrawLine(grPen, gx, padT, gx, padT + ph);
            double rngKm = maxX * (i / 5.0) / 1000.0;
            g.DrawString($"{rngKm:F0}km", fAxis, axBr, gx - 14, padT + ph + 8);
        }

        // Sea / Terrain Ground Line
        using (var gndBr = new SolidBrush(dark ? Color.FromArgb(16, 40, 32) : Color.FromArgb(206, 234, 218)))
            g.FillRectangle(gndBr, padL, padT + ph, pw, 12);

        if (eng.Trace.Count >= 2)
        {
            // Target path (Red dashed)
            var tPts = eng.Trace.Select(s => new PointF(MapX(s.Tx), MapY(s.Ty))).ToArray();
            using (var tPen = new Pen(Color.FromArgb(239, 68, 68), 2.2f) { DashStyle = DashStyle.Dash })
                g.DrawLines(tPen, tPts);

            // Missile trajectory (Glowing Gold/Cyan boost -> coast)
            var mPts = eng.Trace.Select(s => new PointF(MapX(s.Mx), MapY(s.My))).ToArray();
            using (var glowPen = new Pen(Color.FromArgb(70, 245, 158, 11), 7f) { LineJoin = LineJoin.Round })
                g.DrawLines(glowPen, mPts);
            using (var mPen = new Pen(Color.FromArgb(245, 158, 11), 2.8f) { LineJoin = LineJoin.Round })
                g.DrawLines(mPen, mPts);

            // Seeker LOS line at 70% flight
            var mid = eng.Trace[(int)(eng.Trace.Count * 0.68)];
            using (var losPen = new Pen(Color.FromArgb(135, 56, 189, 248), 1.4f) { DashStyle = DashStyle.Dot })
                g.DrawLine(losPen, MapX(mid.Mx), MapY(mid.My), MapX(mid.Tx), MapY(mid.Ty));

            // Launch Site marker
            var p0 = mPts[0];
            using (var lBr = new SolidBrush(Color.FromArgb(56, 189, 248)))
                g.FillEllipse(lBr, p0.X - 5, p0.Y - 5, 10, 10);

            // Intercept / Impact Reticle
            var last = mPts[^1];
            Color pipCol = eng.Intercepted ? Color.FromArgb(16, 185, 129) : Color.FromArgb(239, 68, 68);
            using (var pipGlow = new SolidBrush(Color.FromArgb(75, pipCol.R, pipCol.G, pipCol.B)))
                g.FillEllipse(pipGlow, last.X - 18, last.Y - 18, 36, 36);
            using (var pipPen = new Pen(pipCol, 2.2f))
            {
                g.DrawEllipse(pipPen, last.X - 10, last.Y - 10, 20, 20);
                g.DrawLine(pipPen, last.X - 15, last.Y, last.X + 15, last.Y);
                g.DrawLine(pipPen, last.X, last.Y - 15, last.X, last.Y + 15);
            }
        }

        // Top HUD Legend
        using var fHdr = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        g.DrawString("MISSILE TRAIL", fHdr, new SolidBrush(Color.FromArgb(245, 158, 11)), padL + 8, 8);
        g.DrawString("TARGET VECTOR", fHdr, new SolidBrush(Color.FromArgb(239, 68, 68)), padL + 132, 8);
        g.DrawString("SEEKER LOS", fHdr, new SolidBrush(Color.FromArgb(56, 189, 248)), padL + 260, 8);

        return bmp;
    }

    public static Bitmap RenderTelemetryCharts(MissileEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width), h = Math.Max(220, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(11, 17, 28) : Color.FromArgb(250, 252, 255));

        int half = h / 2 - 12;
        DrawChart(g, eng.Trace.Select(s => s.Mach).ToArray(), 0, Math.Max(3.5, eng.PeakMach * 1.15),
            16, 12, w - 32, half - 8, Color.FromArgb(56, 189, 248), $"SPEED PROFILE (Peak Mach {eng.PeakMach:F2})", dark);
        DrawChart(g, eng.Trace.Select(s => s.GLoad).ToArray(), 0, Math.Max(20, eng.PeakG * 1.15),
            16, half + 18, w - 32, half - 8, Color.FromArgb(245, 158, 11), $"LATERAL GUIDANCE G-LOAD (Peak {eng.PeakG:F1} G)", dark);
        return bmp;
    }

    static void DrawChart(Graphics g, double[] vals, double minV, double maxV, int x, int y, int w, int h, Color col, string title, bool dark)
    {
        using (var bg = new SolidBrush(dark ? Color.FromArgb(7, 12, 21) : Color.FromArgb(236, 243, 252)))
            g.FillRectangle(bg, x, y, w, h);
        using (var bd = new Pen(dark ? Color.FromArgb(32, 46, 70) : Color.FromArgb(192, 208, 226), 1f))
            g.DrawRectangle(bd, x, y, w - 1, h - 1);
        using var fT = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        g.DrawString(title, fT, new SolidBrush(col), x + 10, y + 6);
        if (vals.Length < 2) return;
        var pts = new PointF[vals.Length];
        for (int i = 0; i < vals.Length; i++)
        {
            float px = x + 8 + (float)i / (vals.Length - 1) * (w - 16);
            float norm = (float)Math.Clamp((vals[i] - minV) / Math.Max(0.01, maxV - minV), 0, 1);
            pts[i] = new PointF(px, y + h - 10 - norm * (h - 34));
        }
        using var pen = new Pen(col, 2.3f) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, pts);
    }
}
