using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using AtcRadarSim.Core;

namespace AtcRadarSim.UI;

public static class AtcArt
{
    public static Bitmap RenderRadarScope(AtcEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Authentic dark ATC scope even on light UI for phosphor readability
        g.Clear(Color.FromArgb(6, 15, 20));

        int cx = w / 2, cy = h / 2 + 4;
        int rad = Math.Min(w - 36, h - 44) / 2;
        double pxPerNm = rad / 36.0; // 36 NM TMA radius
        PointF Pt(double xNm, double yNm) => new((float)(cx + xNm * pxPerNm), (float)(cy - yNm * pxPerNm));

        using var fH = new Font("Consolas", 9, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var cyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var danger = new SolidBrush(Color.FromArgb(239, 68, 68));
        using var dim = new SolidBrush(Color.FromArgb(72, 124, 118));

        // Scope fill & radar sweep wedge
        using (var bg = new SolidBrush(Color.FromArgb(8, 22, 26))) g.FillEllipse(bg, cx - rad, cy - rad, rad * 2, rad * 2);
        using (var sw = new SolidBrush(Color.FromArgb(24, 16, 185, 129))) g.FillPie(sw, cx - rad, cy - rad, rad * 2, rad * 2, (float)(eng.SweepDeg - 90 - 24), 24);
        double swRad = (eng.SweepDeg - 90) * Math.PI / 180.0;
        using (var swPen = new Pen(Color.FromArgb(120, 16, 185, 129), 1.4f))
            g.DrawLine(swPen, cx, cy, cx + (float)(rad * Math.Cos(swRad)), cy + (float)(rad * Math.Sin(swRad)));

        // Range rings (10, 20, 30 NM)
        using var ringPen = new Pen(Color.FromArgb(26, 66, 70), 1);
        for (int nm = 10; nm <= 30; nm += 10)
        {
            float rr = (float)(nm * pxPerNm);
            g.DrawEllipse(ringPen, cx - rr, cy - rr, rr * 2, rr * 2);
            g.DrawString($"{nm}NM", fS, dim, cx + 4, cy - rr + 2);
        }
        g.DrawEllipse(new Pen(Color.FromArgb(36, 94, 96), 1.4f), cx - rad, cy - rad, rad * 2, rad * 2);

        // Weather radar convective storm cells (green outer, amber mid, red core)
        foreach (var s in eng.Storms)
        {
            var sp = Pt(s.XNm, s.YNm);
            float sr = (float)(s.RadiusNm * pxPerNm);
            using (var b1 = new SolidBrush(Color.FromArgb(52, 16, 185, 129))) g.FillEllipse(b1, sp.X - sr, sp.Y - sr, sr * 2, sr * 2);
            using (var b2 = new SolidBrush(Color.FromArgb(72, 245, 158, 11))) g.FillEllipse(b2, sp.X - sr * 0.68f, sp.Y - sr * 0.68f, sr * 1.36f, sr * 1.36f);
            using (var b3 = new SolidBrush(Color.FromArgb(88, 239, 68, 68))) g.FillEllipse(b3, sp.X - sr * 0.36f, sp.Y - sr * 0.36f, sr * 0.72f, sr * 0.72f);
            g.DrawString($"{s.Name} FL{s.TopFl}", fS, gold, sp.X - 26, sp.Y + sr + 2);
        }

        // WIII Runways 07R/25L & 07L/25R + ILS 25L extended approach feather
        var rwyA = Pt(-1.8, -0.6); var rwyB = Pt(1.8, 0.6);
        using (var rwyPen = new Pen(Color.FromArgb(224, 248, 255), 3.0f)) g.DrawLine(rwyPen, rwyA, rwyB);
        using (var ilsPen = new Pen(Color.FromArgb(145, 56, 189, 248), 1.4f) { DashStyle = DashStyle.Dash })
            g.DrawLine(ilsPen, rwyB, Pt(19.5, 6.2));
        g.DrawString("WIII 25L/07R", fS, cyan, cx - 34, cy + 10);

        // STAR / SID Fixes
        (string n, double fx, double fy)[] fixes = { ("PRIOK", 15, 18), ("BEKASI", 24, -4), ("BOGOR", 8, -22), ("BANTEN", -22, 4) };
        foreach (var (n, fx, fy) in fixes)
        {
            var fp = Pt(fx, fy);
            using var fpPen = new Pen(Color.FromArgb(62, 114, 128), 1.2f);
            g.DrawPolygon(fpPen, new[] { new PointF(fp.X, fp.Y - 4), new PointF(fp.X - 4, fp.Y + 3), new PointF(fp.X + 4, fp.Y + 3) });
            g.DrawString(n, fS, dim, fp.X + 6, fp.Y - 5);
        }

        // STCA conflict lines
        foreach (var al in eng.Alerts)
        {
            var a = eng.Tracks.Find(t => t.Callsign == al.CallA);
            var b = eng.Tracks.Find(t => t.Callsign == al.CallB);
            if (a != null && b != null)
            {
                var pa = Pt(a.XNm, a.YNm); var pb = Pt(b.XNm, b.YNm);
                using var alPen = new Pen(Color.FromArgb(239, 68, 68), 2.2f) { DashStyle = DashStyle.Dash };
                g.DrawLine(alPen, pa, pb);
                g.DrawEllipse(alPen, pa.X - 14, pa.Y - 14, 28, 28);
                g.DrawEllipse(alPen, pb.X - 14, pb.Y - 14, 28, 28);
            }
        }

        // Aircraft blips + trails + velocity leaders + data blocks
        for (int i = 0; i < eng.Tracks.Count; i++)
        {
            var ac = eng.Tracks[i];
            var p = Pt(ac.XNm, ac.YNm);
            bool inStorm = eng.IsInsideStorm(ac);
            bool conflict = eng.Alerts.Exists(al => al.CallA == ac.Callsign || al.CallB == ac.Callsign);
            Color col = conflict ? Color.FromArgb(239, 68, 68) : (inStorm ? Color.FromArgb(245, 158, 11) : (ac.Phase == "DEP" ? Color.FromArgb(56, 189, 248) : Color.FromArgb(16, 185, 129)));

            // Trail dots
            foreach (var tr in ac.Trail)
            {
                var tp = Pt(tr.X, tr.Y);
                using var tb = new SolidBrush(Color.FromArgb(110, col));
                g.FillEllipse(tb, tp.X - 2, tp.Y - 2, 4, 4);
            }
            // 1-minute velocity leader
            double r = ac.HeadingDeg * Math.PI / 180.0;
            float lx = p.X + (float)(ac.SpeedKts * Math.Sin(r) / 60.0 * pxPerNm);
            float ly = p.Y - (float)(ac.SpeedKts * Math.Cos(r) / 60.0 * pxPerNm);
            using (var lp = new Pen(col, 1.6f)) g.DrawLine(lp, p.X, p.Y, lx, ly);

            // Target blip
            using (var br = new SolidBrush(col)) g.FillRectangle(br, p.X - 4, p.Y - 4, 8, 8);
            if (i == eng.SelectedIdx)
            {
                using var sp = new Pen(Color.FromArgb(245, 158, 11), 2f);
                g.DrawEllipse(sp, p.X - 10, p.Y - 10, 20, 20);
            }

            // Data tag
            int fl = (int)Math.Round(ac.AltFt / 100.0);
            string trend = ac.TargetAltFt > ac.AltFt + 80 ? "^" : (ac.TargetAltFt < ac.AltFt - 80 ? "v" : "=");
            using var tagBr = new SolidBrush(col);
            g.DrawString($"{ac.Callsign}", fS, tagBr, p.X + 9, p.Y - 12);
            g.DrawString($"{fl:000}{trend} {ac.SpeedKts:F0}k", fS, tagBr, p.X + 9, p.Y - 1);
        }

        g.DrawString("WIII JAKARTA TMA · 36 NM · ILS RWY 25L", fH, em, 12, 10);
        string st = eng.Alerts.Count > 0 ? $"STCA ALERT ({eng.Alerts.Count})!" : "SEPARATION NOMINAL (>3 NM / 1000 FT)";
        g.DrawString(st, fS, eng.Alerts.Count > 0 ? danger : cyan, 12, h - 22);
        return bmp;
    }

    public static Bitmap RenderVerticalProfile(AtcEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(6, 15, 20) : Color.FromArgb(242, 249, 249));

        int padL = 62, padR = 24, padT = 44, padB = 42;
        int gw = w - padL - padR, gh = h - padT - padB;
        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var ink = new SolidBrush(dark ? Color.FromArgb(204, 236, 230) : Color.FromArgb(14, 42, 46));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var cyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));

        g.DrawString("ILS RWY 25L — 3° GLIDE-SLOPE VERTICAL APPROACH PROFILE (0 - 30 NM / 0 - 12,000 FT)", fH, cyan, padL, 14);
        using var gridPen = new Pen(dark ? Color.FromArgb(24, 56, 62) : Color.FromArgb(196, 218, 218), 1);
        for (int alt = 0; alt <= 12000; alt += 3000)
        {
            float yy = padT + gh * (1f - alt / 12000f);
            g.DrawLine(gridPen, padL, yy, padL + gw, yy);
            g.DrawString($"{alt,5}ft", fS, ink, 6, yy - 6);
        }
        for (int nm = 0; nm <= 30; nm += 5)
        {
            float xx = padL + gw * (nm / 30f);
            g.DrawLine(gridPen, xx, padT, xx, padT + gh);
            g.DrawString($"{nm}NM", fS, ink, xx - 10, padT + gh + 8);
        }

        // Ideal 3-degree glide slope (~318 ft per NM)
        float gsEndAlt = Math.Min(12000f, 30f * 318f);
        using (var gsPen = new Pen(Color.FromArgb(16, 185, 129), 2.2f) { DashStyle = DashStyle.Dash })
            g.DrawLine(gsPen, padL, padT + gh, padL + gw, padT + gh * (1f - gsEndAlt / 12000f));

        // Plot each aircraft by distance from WIII vs altitude
        foreach (var ac in eng.Tracks)
        {
            double dist = Math.Min(29.5, eng.DistanceToRunwayNm(ac));
            float px = padL + (float)(gw * dist / 30.0);
            float py = padT + (float)(gh * (1.0 - Math.Clamp(ac.AltFt, 0, 12000) / 12000.0));
            float ty = padT + (float)(gh * (1.0 - Math.Clamp(ac.TargetAltFt, 0, 12000) / 12000.0));
            Color col = ac.Phase == "ILS" ? Color.FromArgb(16, 185, 129) : (ac.Phase == "DEP" ? Color.FromArgb(56, 189, 248) : Color.FromArgb(245, 158, 11));
            using var tp = new Pen(Color.FromArgb(140, col), 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawLine(tp, px, py, Math.Max(padL, px - 28), ty);
            using var br = new SolidBrush(col);
            g.FillEllipse(br, px - 5, py - 5, 10, 10);
            g.DrawString($"{ac.Callsign} ({ac.AltFt:F0}ft)", fS, br, px + 8, py - 7);
        }
        return bmp;
    }
}
