using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using StructSim.Core;

namespace StructSim.UI;

public static class StructArt
{
    public static Bitmap RenderStructure(StructEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 15, 26) : Color.FromArgb(244, 248, 254));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var red = new SolidBrush(Color.FromArgb(239, 68, 68));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 234, 252) : Color.FromArgb(16, 36, 62));

        // Engineering Grid
        using var gp = new Pen(dark ? Color.FromArgb(18, 34, 58) : Color.FromArgb(214, 226, 242), 1);
        for (int gx = 32; gx < w; gx += 32) g.DrawLine(gp, gx, 0, gx, h);
        for (int gy = 32; gy < h; gy += 32) g.DrawLine(gp, 0, gy, w, gy);

        int padL = 52, padR = 44;
        float spanPx = w - padL - padR;
        float baseY = eng.ModelIdx == 0 ? h * 0.66f : h * 0.52f;

        if (eng.ModelIdx == 0)
        {
            // Draw 4-Panel Pratt Bridge Truss with Tension (Cyan) & Compression (Amber/Red) axial stress map!
            float sc = Math.Min(spanPx / (float)eng.SpanM, (h * 0.42f) / 3.0f);
            float ox = (w - (float)eng.SpanM * sc) * 0.5f;
            PointF Nd(int i) => new(ox + (float)(eng.TrussNodes[i].X * sc), baseY - (float)(eng.TrussNodes[i].Y * sc));

            // Uniform distributed & midspan point load arrows on bottom chord
            using var loadPen = new Pen(Color.FromArgb(239, 68, 68), 2.0f) { EndCap = LineCap.ArrowAnchor };
            for (int i = 1; i <= 3; i++)
            {
                var np = Nd(i);
                g.DrawLine(loadPen, np.X, baseY - sc * 3.0f - 36, np.X, baseY - sc * 3.0f - 8);
            }
            g.DrawString($"SNI 1.2DL+1.6LL = {eng.FactoredUdlKnM:F1} kN/m · P={eng.PointLoadKn:F0} kN", fS, red, ox + 12, baseY - sc * 3.0f - 54);

            foreach (var tm in eng.TrussMembers)
            {
                var p1 = Nd(tm.N1); var p2 = Nd(tm.N2);
                bool comp = tm.AxialKn < 0;
                Color col = comp ? Color.FromArgb(245, 158, 11) : Color.FromArgb(56, 189, 248);
                float thick = Math.Clamp((float)(2.4 + Math.Abs(tm.AxialKn) / 140.0 * 4.5), 2.5f, 7.5f);
                using var mp = new Pen(col, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(mp, p1, p2);
                float mx = (p1.X + p2.X) * 0.5f, my = (p1.Y + p2.Y) * 0.5f;
                g.DrawString($"{tm.AxialKn:+0;-0}", fS, comp ? gold : cyan, mx - 14, my - 12);
            }

            // Truss nodes + Pin & Roller supports
            foreach (var i in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
            {
                var np = Nd(i);
                g.FillEllipse(ink, np.X - 4.5f, np.Y - 4.5f, 9, 9);
            }
            DrawPinSupport(g, Nd(0), em);
            DrawRollerSupport(g, Nd(4), em);
            g.DrawString("BLUE = TENSION (+kN)   ·   AMBER = COMPRESSION (-kN)", fS, ink, 14, h - 22);
        }
        else
        {
            // Beam + UDL arrows + Point load + Magnified Elastic Deflection Curve
            float x0 = padL, x1 = w - padR;
            using var beamPen = new Pen(dark ? Color.FromArgb(148, 198, 240) : Color.FromArgb(24, 62, 108), 8f);
            g.DrawLine(beamPen, x0, baseY, x1, baseY);

            // UDL arrows
            using var udlPen = new Pen(Color.FromArgb(245, 158, 11), 1.6f) { EndCap = LineCap.ArrowAnchor };
            g.DrawLine(udlPen, x0, baseY - 46, x1, baseY - 46);
            for (int k = 0; k <= 8; k++)
            {
                float xx = x0 + spanPx * k / 8f;
                g.DrawLine(udlPen, xx, baseY - 46, xx, baseY - 8);
            }
            // Point load P arrow
            float px = eng.ModelIdx == 1 ? (x0 + x1) * 0.5f : x1;
            using (var pp = new Pen(Color.FromArgb(239, 68, 68), 3.0f) { EndCap = LineCap.ArrowAnchor })
                g.DrawLine(pp, px, baseY - 84, px, baseY - 10);
            g.DrawString($"P={eng.PointLoadKn:F0}kN · q={eng.FactoredUdlKnM:F1}kN/m", fS, red, x0 + 8, baseY - 98);

            // Magnified Elastic Deflection Curve
            var dPts = new PointF[eng.Samples.Count];
            double scaleDefl = Math.Min(65.0 / Math.Max(1.0, eng.MaxDeflectMm), 3.5);
            for (int i = 0; i < eng.Samples.Count; i++)
            {
                var s = eng.Samples[i];
                dPts[i] = new PointF(x0 + (float)(spanPx * s.Xm / eng.SpanM), baseY + (float)(s.DeflectMm * scaleDefl));
            }
            using (var dp = new Pen(Color.FromArgb(16, 185, 129), 2.5f) { DashStyle = DashStyle.Dash })
                g.DrawLines(dp, dPts);

            if (eng.ModelIdx == 1) { DrawPinSupport(g, new PointF(x0, baseY + 4), em); DrawRollerSupport(g, new PointF(x1, baseY + 4), em); }
            else
            {
                using var wall = new SolidBrush(Color.FromArgb(120, 148, 180));
                g.FillRectangle(wall, x0 - 16, baseY - 38, 16, 76);
            }
            g.DrawString($"MAX DEFLECTION δ = {eng.MaxDeflectMm:F1} mm (LIMIT L/360 = {eng.DeflectLimitMm:F1} mm)", fS, em, 14, h - 22);
        }

        g.DrawString($"FEM STRUCTURAL MODEL · {eng.ModelName.ToUpperInvariant()}", fH, cyan, 14, 10);
        return bmp;
    }

    static void DrawPinSupport(Graphics g, PointF p, Brush b) =>
        g.FillPolygon(b, new[] { p, new PointF(p.X - 10, p.Y + 16), new PointF(p.X + 10, p.Y + 16) });

    static void DrawRollerSupport(Graphics g, PointF p, Brush b)
    {
        g.FillPolygon(b, new[] { p, new PointF(p.X - 10, p.Y + 13), new PointF(p.X + 10, p.Y + 13) });
        g.FillEllipse(b, p.X - 8, p.Y + 14, 6, 6);
        g.FillEllipse(b, p.X + 2, p.Y + 14, 6, 6);
    }

    public static Bitmap RenderSfdBmd(StructEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 15, 26) : Color.FromArgb(244, 248, 254));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var ink = new SolidBrush(dark ? Color.FromArgb(204, 228, 248) : Color.FromArgb(16, 36, 62));

        int padL = 56, padR = 26, gw = w - padL - padR;
        int mid1 = h / 4 + 8, amp1 = h / 4 - 34;
        int mid2 = h * 3 / 4 - 4, amp2 = h / 4 - 34;

        using var axPen = new Pen(dark ? Color.FromArgb(46, 78, 112) : Color.FromArgb(146, 174, 204), 1.4f);
        g.DrawString($"SHEAR FORCE DIAGRAM — SFD V(x) [Peak {eng.MaxShearKn:F1} kN]", fH, cyan, padL, 10);
        g.DrawLine(axPen, padL, mid1, padL + gw, mid1);

        var sPts = new PointF[eng.Samples.Count + 2];
        sPts[0] = new PointF(padL, mid1);
        double maxV = Math.Max(1.0, eng.MaxShearKn);
        for (int i = 0; i < eng.Samples.Count; i++)
        {
            var s = eng.Samples[i];
            sPts[i + 1] = new PointF(padL + (float)(gw * s.Xm / eng.SpanM), mid1 - (float)(s.ShearKn / maxV * amp1));
        }
        sPts[^1] = new PointF(padL + gw, mid1);
        using (var sb = new SolidBrush(Color.FromArgb(56, 56, 189, 248))) g.FillPolygon(sb, sPts);
        using (var sp = new Pen(Color.FromArgb(56, 189, 248), 2.4f)) g.DrawLines(sp, sPts);

        g.DrawString($"BENDING MOMENT DIAGRAM — BMD M(x) [Peak {eng.MaxMomentKnm:F1} kN·m]", fH, gold, padL, h / 2 + 4);
        g.DrawLine(axPen, padL, mid2, padL + gw, mid2);
        var mPts = new PointF[eng.Samples.Count + 2];
        mPts[0] = new PointF(padL, mid2);
        double maxM = Math.Max(1.0, eng.MaxMomentKnm);
        for (int i = 0; i < eng.Samples.Count; i++)
        {
            var s = eng.Samples[i];
            // Positive sagging moment plotted downward (standard civil engineering convention)
            mPts[i + 1] = new PointF(padL + (float)(gw * s.Xm / eng.SpanM), mid2 + (float)(s.MomentKnm / maxM * amp2));
        }
        mPts[^1] = new PointF(padL + gw, mid2);
        using (var mb = new SolidBrush(Color.FromArgb(56, 245, 158, 11))) g.FillPolygon(mb, mPts);
        using (var mp = new Pen(Color.FromArgb(245, 158, 11), 2.6f)) g.DrawLines(mp, mPts);

        g.DrawString($"0m", fS, ink, padL, h - 18);
        g.DrawString($"{eng.SpanM * 0.5:F1}m", fS, ink, padL + gw / 2 - 14, h - 18);
        g.DrawString($"{eng.SpanM:F1}m", fS, ink, padL + gw - 26, h - 18);
        return bmp;
    }
}
