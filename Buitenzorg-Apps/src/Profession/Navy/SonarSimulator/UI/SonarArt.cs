using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SonarSimulator.Core;

namespace SonarSimulator.UI;

public static class SonarArt
{
    public static Bitmap RenderPpiAndLofar(SonarEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(420, width), h = Math.Max(260, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(6, 15, 17) : Color.FromArgb(236, 248, 245));

        // Left: 360-degree Phosphor Sonar PPI Scope
        int ppiW = (int)(w * 0.56f);
        int cx = ppiW / 2, cy = h / 2 + 4;
        int rad = Math.Min(ppiW / 2 - 24, h / 2 - 24);
        rad = Math.Max(70, rad);

        using (var bg = new SolidBrush(Color.FromArgb(4, 16, 15)))
            g.FillEllipse(bg, cx - rad, cy - rad, rad * 2, rad * 2);

        // Acoustic phosphor sweep wedge
        float swStart = (float)(eng.SweepDeg - 90.0 - 42.0);
        using (var swBr = new SolidBrush(Color.FromArgb(48, 16, 185, 129)))
            g.FillPie(swBr, cx - rad, cy - rad, rad * 2, rad * 2, swStart, 42f);

        // Concentric range rings (4, 8, 12, 16 NM) & crosshairs
        using var ringPen = new Pen(Color.FromArgb(95, 16, 185, 129), 1.2f);
        for (int i = 1; i <= 4; i++)
        {
            int rr = rad * i / 4;
            g.DrawEllipse(ringPen, cx - rr, cy - rr, rr * 2, rr * 2);
        }
        for (int deg = 0; deg < 360; deg += 30)
        {
            double r = (deg - 90) * Math.PI / 180.0;
            g.DrawLine(ringPen, cx + (float)(Math.Cos(r) * rad * 0.15), cy + (float)(Math.Sin(r) * rad * 0.15),
                                cx + (float)(Math.Cos(r) * rad), cy + (float)(Math.Sin(r) * rad));
        }
        using (var beamPen = new Pen(Color.FromArgb(52, 211, 153), 2.5f))
        {
            double br = (eng.SweepDeg - 90.0) * Math.PI / 180.0;
            g.DrawLine(beamPen, cx, cy, cx + (float)(Math.Cos(br) * rad), cy + (float)(Math.Sin(br) * rad));
        }

        // Contacts on PPI
        using var fTag = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        for (int i = 0; i < eng.Contacts.Count; i++)
        {
            var c = eng.Contacts[i];
            double br = (c.BearingDeg - 90.0) * Math.PI / 180.0;
            float distPx = (float)(Math.Clamp(c.RangeNm / eng.MaxRangeNm, 0.05, 0.96) * rad);
            float tx = cx + (float)(Math.Cos(br) * distPx);
            float ty = cy + (float)(Math.Sin(br) * distPx);
            Color col = c.Hostile ? Color.FromArgb(239, 68, 68) : (c.Classification == "Biological" ? Color.FromArgb(56, 189, 248) : Color.FromArgb(251, 191, 36));
            using (var glow = new SolidBrush(Color.FromArgb(80, col.R, col.G, col.B)))
                g.FillEllipse(glow, tx - 11, ty - 11, 22, 22);
            using (var dot = new SolidBrush(col))
                g.FillEllipse(dot, tx - 5, ty - 5, 10, 10);
            if (i == eng.SelectedIdx)
            {
                using var selPen = new Pen(Color.FromArgb(251, 191, 36), 2f);
                g.DrawRectangle(selPen, tx - 9, ty - 9, 18, 18);
            }
            g.DrawString(c.TrackId, fTag, new SolidBrush(col), tx + 8, ty - 6);
        }

        // Right: LOFAR Acoustic Waterfall Spectrogram (0..300 Hz)
        int lx = ppiW + 10, ly = 32, lw = w - lx - 14, lh = h - 52;
        using (var lbg = new SolidBrush(Color.FromArgb(4, 14, 16)))
            g.FillRectangle(lbg, lx, ly, lw, lh);
        using (var lbd = new Pen(Color.FromArgb(26, 78, 72), 1.4f))
            g.DrawRectangle(lbd, lx, ly, lw - 1, lh - 1);

        var rng = new Random(eng.PingCount * 313 + 7);
        int rows = 36, cols = 48;
        float cw = (float)lw / cols, rh = (float)lh / rows;
        for (int r = 0; r < rows; r++)
        {
            for (int cIdx = 0; cIdx < cols; cIdx++)
            {
                double freq = (cIdx / (double)cols) * 300.0;
                double energy = 0.08 + rng.NextDouble() * 0.14;
                foreach (var ct in eng.Contacts)
                {
                    double df = Math.Abs(freq - ct.BaseFreqHz);
                    double df2 = Math.Abs(freq - ct.BaseFreqHz * 1.5);
                    if (df < 9.0) energy += (1.0 - df / 9.0) * (ct.SnrDb / 28.0);
                    if (df2 < 7.0) energy += (1.0 - df2 / 7.0) * 0.35;
                }
                energy = Math.Clamp(energy, 0, 1);
                int gVal = (int)(energy * 230);
                int rVal = energy > 0.72 ? (int)((energy - 0.72) * 800) : 0;
                int bVal = (int)(energy * 110);
                using var cellBr = new SolidBrush(Color.FromArgb(Math.Clamp(rVal, 0, 255), Math.Clamp(gVal, 16, 255), Math.Clamp(bVal, 18, 255)));
                g.FillRectangle(cellBr, lx + cIdx * cw, ly + r * rh, cw + 0.5f, rh + 0.5f);
            }
        }

        using var fHdr = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        var emBr = new SolidBrush(Color.FromArgb(52, 211, 153));
        g.DrawString($"PPI {(eng.ActiveMode ? "ACTIVE PING" : "PASSIVE")} · {eng.MaxRangeNm:F0} NM", fHdr, emBr, 12, 8);
        g.DrawString("LOFAR WATERFALL (0 - 300 Hz)", fHdr, emBr, lx, 8);
        return bmp;
    }

    public static Bitmap RenderThermoclineSvp(SonarEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(360, width), h = Math.Max(220, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 17, 20) : Color.FromArgb(245, 252, 250));

        int padL = 60, padR = 24, padT = 36, padB = 34;
        int pw = w - padL - padR, ph = h - padT - padB;

        // Highlight tropical thermocline band (60m - 220m)
        float ty0 = padT + (float)(60.0 / 400.0 * ph);
        float ty1 = padT + (float)(220.0 / 400.0 * ph);
        using (var thBr = new SolidBrush(Color.FromArgb(dark ? 36 : 42, 245, 158, 11)))
            g.FillRectangle(thBr, padL, ty0, pw, ty1 - ty0);

        using var grPen = new Pen(dark ? Color.FromArgb(24, 52, 58) : Color.FromArgb(196, 222, 218), 1f);
        using var fAx = new Font("DejaVu Sans Mono", 8f, FontStyle.Bold);
        using var axBr = new SolidBrush(dark ? Color.FromArgb(130, 184, 174) : Color.FromArgb(62, 102, 96));

        for (int i = 0; i <= 4; i++)
        {
            float gy = padT + ph * i / 4f;
            g.DrawLine(grPen, padL, gy, padL + pw, gy);
            g.DrawString($"{i * 100}m", fAx, axBr, 10, gy - 6);
        }

        // Plot Mackenzie Sound Velocity Profile (1470..1550 m/s)
        var pts = new PointF[41];
        for (int i = 0; i <= 40; i++)
        {
            double depth = i * 10.0;
            double c = eng.SoundVelocityAtDepth(depth);
            float px = padL + (float)(Math.Clamp((c - 1470.0) / 80.0, 0, 1) * pw);
            float py = padT + (float)(depth / 400.0 * ph);
            pts[i] = new PointF(px, py);
        }
        using (var pen = new Pen(Color.FromArgb(56, 189, 248), 3f) { LineJoin = LineJoin.Round })
            g.DrawLines(pen, pts);

        g.DrawString("SOUND VELOCITY PROFILE c(z) [1470 - 1550 m/s] · THERMOCLINE LAYER (60-220m)", fAx,
            new SolidBrush(Color.FromArgb(245, 158, 11)), padL, 10);
        return bmp;
    }
}
