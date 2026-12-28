using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BridgeNavSim.Core;

namespace BridgeNavSim.UI;

public static class BridgeArt
{
    public static Bitmap RenderEcdisArpa(BridgeEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 16, 28) : Color.FromArgb(228, 241, 250));

        // Top gyrocompass ribbon
        int ribH = 34;
        using (var rb = new SolidBrush(dark ? Color.FromArgb(11, 24, 40) : Color.FromArgb(245, 250, 255)))
            g.FillRectangle(rb, 0, 0, w, ribH);
        using var fRibbon = new Font("Consolas", 9, FontStyle.Bold);
        using var fLbl = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var ink = new SolidBrush(dark ? Color.FromArgb(185, 224, 248) : Color.FromArgb(15, 42, 68));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var danger = new SolidBrush(Color.FromArgb(239, 68, 68));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));

        int cx = w / 2, cy = ribH + (h - ribH) / 2;
        int rad = Math.Min(w - 50, h - ribH - 36) / 2;
        double pxPerNm = rad / 8.0; // 8 NM radar range

        // Gyro tape ticks
        using var tickPen = new Pen(dark ? Color.FromArgb(56, 102, 138) : Color.FromArgb(130, 164, 194), 1);
        for (int off = -60; off <= 60; off += 5)
        {
            int deg = ((int)Math.Round(eng.OwnHeadingDeg) + off + 360) % 360;
            float tx = cx + off * 4.5f;
            if (tx < 14 || tx > w - 14) continue;
            bool major = deg % 15 == 0;
            g.DrawLine(tickPen, tx, ribH - (major ? 10 : 6), tx, ribH - 1);
            if (major) g.DrawString($"{deg:000}", fLbl, ink, tx - 11, 4);
        }
        using (var lub = new SolidBrush(Color.FromArgb(245, 158, 11)))
            g.FillPolygon(lub, new[] { new PointF(cx - 6, ribH - 1), new PointF(cx + 6, ribH - 1), new PointF(cx, ribH - 9) });
        using (var pSep = new Pen(dark ? Color.FromArgb(30, 58, 88) : Color.FromArgb(184, 207, 227), 1))
            g.DrawLine(pSep, 0, ribH, w, ribH);

        // ECDIS Bathymetry contours & Sunda Strait landmasses
        PointF MapPt(double xNm, double yNm) => new((float)(cx + (xNm - eng.OwnXNm) * pxPerNm), (float)(cy - (yNm - eng.OwnYNm) * pxPerNm));
        using (var deepBrush = new SolidBrush(dark ? Color.FromArgb(10, 26, 44) : Color.FromArgb(208, 232, 247)))
            g.FillEllipse(deepBrush, cx - rad, cy - rad, rad * 2, rad * 2);

        // Shoal polygons (Sumatra NW & Java SE margins clipped to scope)
        using (var pathClip = new GraphicsPath())
        {
            pathClip.AddEllipse(cx - rad, cy - rad, rad * 2, rad * 2);
            g.SetClip(pathClip);
            using var landBrush = new SolidBrush(dark ? Color.FromArgb(36, 48, 42) : Color.FromArgb(215, 224, 198));
            using var shoalBrush = new SolidBrush(dark ? Color.FromArgb(18, 52, 72) : Color.FromArgb(174, 218, 240));
            // NW shoal + land
            g.FillPolygon(shoalBrush, new[] { MapPt(-9, 9), MapPt(-3.2, 9), MapPt(-6.5, 1.5), MapPt(-9, 0.5) });
            g.FillPolygon(landBrush, new[] { MapPt(-9, 9), MapPt(-5.2, 9), MapPt(-7.6, 3.0), MapPt(-9, 2.2) });
            // SE shoal + land
            g.FillPolygon(shoalBrush, new[] { MapPt(9, -9), MapPt(2.5, -9), MapPt(6.8, -1.0), MapPt(9, 1.2) });
            g.FillPolygon(landBrush, new[] { MapPt(9, -9), MapPt(4.8, -9), MapPt(7.8, -2.5), MapPt(9, -1.0) });

            // Traffic Separation Scheme (TSS) magenta lanes
            using var tssPen = new Pen(Color.FromArgb(135, 192, 132, 252), 1.6f) { DashStyle = DashStyle.Dash };
            g.DrawLine(tssPen, MapPt(-2.5, -7), MapPt(4.5, 8));
            g.DrawLine(tssPen, MapPt(-0.3, -7), MapPt(6.7, 8));
            g.ResetClip();
        }

        // Radar range rings (2, 4, 6, 8 NM) & bearing radials
        using var ringPen = new Pen(dark ? Color.FromArgb(34, 82, 108) : Color.FromArgb(136, 174, 200), 1);
        for (int i = 1; i <= 4; i++)
        {
            int rr = rad * i / 4;
            g.DrawEllipse(ringPen, cx - rr, cy - rr, rr * 2, rr * 2);
            g.DrawString($"{i * 2}NM", fLbl, ink, cx + 4, cy - rr + 2);
        }
        for (int deg = 0; deg < 360; deg += 30)
        {
            double a = (deg - 90) * Math.PI / 180.0;
            g.DrawLine(ringPen, cx, cy, cx + (float)(rad * Math.Cos(a)), cy + (float)(rad * Math.Sin(a)));
            float lx = cx + (float)((rad + 14) * Math.Cos(a)) - 10;
            float ly = cy + (float)((rad + 14) * Math.Sin(a)) - 6;
            g.DrawString($"{deg:000}", fLbl, ink, lx, ly);
        }

        // Own ship COG & HDG vectors
        var (cog, sog, ovx, ovy) = eng.ComputeOwnOverGround();
        double hRad = eng.OwnHeadingDeg * Math.PI / 180.0;
        double cRad = cog * Math.PI / 180.0;
        using (var hdgPen = new Pen(Color.FromArgb(245, 158, 11), 2.0f))
            g.DrawLine(hdgPen, cx, cy, cx + (float)(Math.Sin(hRad) * rad * 0.92), cy - (float)(Math.Cos(hRad) * rad * 0.92));
        using (var cogPen = new Pen(Color.FromArgb(56, 189, 248), 2.0f) { DashStyle = DashStyle.Dot })
            g.DrawLine(cogPen, cx, cy, cx + (float)(ovx * 0.25 * pxPerNm), cy - (float)(ovy * 0.25 * pxPerNm)); // 15-min vector

        // Own ship symbol (double ring)
        using (var ownPen = new Pen(Color.FromArgb(245, 158, 11), 2.2f))
        {
            g.DrawEllipse(ownPen, cx - 7, cy - 7, 14, 14);
            g.DrawEllipse(ownPen, cx - 2, cy - 2, 4, 4);
        }

        // AIS / ARPA vessels + 15-minute velocity vectors + CPA warning lines
        for (int i = 0; i < eng.Vessels.Count; i++)
        {
            var v = eng.Vessels[i];
            var sol = eng.SolveArpa(v);
            var pt = MapPt(v.XNm, v.YNm);
            if (Math.Sqrt((pt.X - cx) * (pt.X - cx) + (pt.Y - cy) * (pt.Y - cy)) > rad + 10) continue;

            Color col = sol.Danger ? Color.FromArgb(239, 68, 68) : Color.FromArgb(16, 185, 129);
            double vr = v.CourseDeg * Math.PI / 180.0;
            float vxEnd = pt.X + (float)(v.SpeedKts * Math.Sin(vr) * 0.25 * pxPerNm);
            float vyEnd = pt.Y - (float)(v.SpeedKts * Math.Cos(vr) * 0.25 * pxPerNm);
            using var vp = new Pen(col, 2.0f);
            g.DrawLine(vp, pt.X, pt.Y, vxEnd, vyEnd);

            // Triangle AIS target
            var tri = new[] { new PointF(pt.X, pt.Y - 7), new PointF(pt.X - 6, pt.Y + 6), new PointF(pt.X + 6, pt.Y + 6) };
            using (var tb = new SolidBrush(col)) g.FillPolygon(tb, tri);
            if (i == eng.SelectedIdx)
            {
                using var selPen = new Pen(Color.FromArgb(245, 158, 11), 2f);
                g.DrawRectangle(selPen, pt.X - 11, pt.Y - 11, 22, 22);
            }
            if (sol.Danger)
            {
                using var dPen = new Pen(Color.FromArgb(170, 239, 68, 68), 1.4f) { DashStyle = DashStyle.Dash };
                g.DrawLine(dPen, cx, cy, pt.X, pt.Y);
            }
            g.DrawString(v.Name.Split(' ')[1], fLbl, sol.Danger ? danger : em, pt.X + 9, pt.Y - 7);
        }

        // Bottom-left HUD overlay inside chart
        g.DrawString($"ECDIS · SUNDA STRAIT TSS · 8 NM", fRibbon, cyan, 12, ribH + 8);
        g.DrawString($"HDG {eng.OwnHeadingDeg:000}° · COG {cog:000}° · SOG {sog:F1} kt · UKC {eng.UnderKeelClearanceM:F1}m", fLbl, gold, 12, h - 22);
        return bmp;
    }

    public static Bitmap RenderGyroAndTide(BridgeEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 16, 28) : Color.FromArgb(242, 248, 254));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var ink = new SolidBrush(dark ? Color.FromArgb(214, 236, 250) : Color.FromArgb(12, 34, 56));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));

        // Left: 360° Gyrocompass + Rudder Angle Indicator
        int gx = w / 4, gy = h / 2, gr = Math.Min(w / 4 - 36, h / 2 - 44);
        g.DrawString("GYROCOMPASS & CURRENT VECTOR", fH, cyan, 18, 14);
        using var ringPen = new Pen(dark ? Color.FromArgb(40, 86, 120) : Color.FromArgb(148, 180, 208), 2);
        g.DrawEllipse(ringPen, gx - gr, gy - gr, gr * 2, gr * 2);

        for (int deg = 0; deg < 360; deg += 15)
        {
            double a = (deg - 90) * Math.PI / 180.0;
            bool maj = deg % 45 == 0;
            float r1 = gr - (maj ? 14 : 7);
            g.DrawLine(ringPen, gx + (float)(r1 * Math.Cos(a)), gy + (float)(r1 * Math.Sin(a)),
                                gx + (float)(gr * Math.Cos(a)), gy + (float)(gr * Math.Sin(a)));
            if (deg % 90 == 0)
            {
                string card = deg switch { 0 => "N", 90 => "E", 180 => "S", _ => "W" };
                g.DrawString(card, fH, gold, gx + (float)((gr - 28) * Math.Cos(a)) - 6, gy + (float)((gr - 28) * Math.Sin(a)) - 7);
            }
        }
        var (cog, sog, _, _) = eng.ComputeOwnOverGround();
        void DrawVec(double deg, double frac, Color col, float width)
        {
            double a = (deg - 90) * Math.PI / 180.0;
            using var p = new Pen(col, width) { EndCap = LineCap.ArrowAnchor };
            g.DrawLine(p, gx, gy, gx + (float)(gr * frac * Math.Cos(a)), gy + (float)(gr * frac * Math.Sin(a)));
        }
        DrawVec(eng.OwnHeadingDeg, 0.72, Color.FromArgb(245, 158, 11), 3.0f);
        DrawVec(cog, 0.85, Color.FromArgb(56, 189, 248), 2.5f);
        DrawVec(eng.TideSetDeg, 0.42, Color.FromArgb(16, 185, 129), 2.2f);
        g.DrawString($"HDG {eng.OwnHeadingDeg:000}° (Gold) · COG {cog:000}° (Cyan) · TIDE {eng.TideSetDeg:000}°/{eng.TideDriftKts:F1}kt (Green)", fS, ink, 16, h - 24);

        // Right: 24-Hour Semi-Diurnal Tide Curve
        int tx = w / 2 + 12, ty = 52, tw = w / 2 - 36, th = h - 104;
        g.DrawString("24H TIDAL HEIGHT CURVE (SUNDA STRAIT · LAT m)", fH, gold, tx, 14);
        using var gPen = new Pen(dark ? Color.FromArgb(24, 52, 76) : Color.FromArgb(196, 214, 232), 1);
        for (int i = 0; i <= 4; i++)
        {
            float yy = ty + th * i / 4f;
            g.DrawLine(gPen, tx, yy, tx + tw, yy);
            g.DrawString($"{(3.0 - i * 0.75):F1}m", fS, ink, tx - 36, yy - 6);
        }
        var pts = new PointF[49];
        for (int i = 0; i <= 48; i++)
        {
            double hr = i * 0.5;
            double z = eng.TideHeightAtHour(hr);
            pts[i] = new PointF(tx + (float)(tw * hr / 24.0), ty + (float)(th * (1.0 - z / 3.0)));
        }
        using (var cp = new Pen(Color.FromArgb(56, 189, 248), 2.6f)) g.DrawLines(cp, pts);
        double curHr = (6.0 + eng.SimMinutes / 60.0) % 24.0;
        float curX = tx + (float)(tw * curHr / 24.0);
        float curY = ty + (float)(th * (1.0 - eng.TideHeightAtHour(curHr) / 3.0));
        using (var mp = new Pen(Color.FromArgb(245, 158, 11), 1.6f) { DashStyle = DashStyle.Dash }) g.DrawLine(mp, curX, ty, curX, ty + th);
        g.FillEllipse(gold, curX - 5, curY - 5, 10, 10);
        g.DrawString($"NOW +{eng.TideHeightAtHour(curHr):F2}m · UKC {eng.UnderKeelClearanceM:F1}m", fS, em, tx, ty + th + 12);
        return bmp;
    }
}
