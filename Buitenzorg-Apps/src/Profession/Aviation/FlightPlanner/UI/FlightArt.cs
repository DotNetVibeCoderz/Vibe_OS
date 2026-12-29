using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Buitenzorg.Maps;
using FlightPlanner.Core;

namespace FlightPlanner.UI;

public static class FlightArt
{
    public static Bitmap RenderAirwayMap(FlightPlanEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 15, 29) : Color.FromArgb(228, 240, 252));

        // Lat: +3.5 .. -10.5, Lon: 100.5 .. 122.0 (Western & Central Indonesia + Singapore)
        int mapX = 18, mapY = 34, mapW = Math.Max(100, w - 36), mapH = Math.Max(100, h - 56);
        bool hasRealMap = MapBackdrop.DrawInto(
            bmp, g, typeof(FlightArt).Assembly,
            dark ? "nusantara_dark.jpg" : "nusantara_light.jpg",
            mapX, mapY, mapW, mapH);

        PointF Proj(double lat, double lon) => new(
            (float)((lon - 100.5) / 21.5 * mapW + mapX),
            (float)((3.5 - lat) / 14.0 * mapH + mapY));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var gridPen = new Pen(dark ? Color.FromArgb(hasRealMap ? 65 : 255, 56, 189, 248) : Color.FromArgb(hasRealMap ? 75 : 255, 30, 64, 110), 1);
        using var dim = new SolidBrush(dark ? Color.FromArgb(140, 184, 224) : Color.FromArgb(42, 72, 108));
        using var blue = new SolidBrush(dark ? Color.FromArgb(96, 165, 250) : Color.FromArgb(29, 78, 216));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));

        // Lat/Lon graticule
        for (int lon = 102; lon <= 120; lon += 3)
        {
            var p1 = Proj(3.5, lon); var p2 = Proj(-10.5, lon);
            g.DrawLine(gridPen, p1, p2);
            g.DrawString($"{lon}°E", fS, dim, p1.X - 12, h - 18);
        }
        for (int lat = 2; lat >= -10; lat -= 3)
        {
            var p1 = Proj(lat, 100.5); var p2 = Proj(lat, 122.0);
            g.DrawLine(gridPen, p1, p2);
            g.DrawString(lat >= 0 ? $"{lat}°N" : $"{-lat}°S", fS, dim, 4, p1.Y - 6);
        }

        if (!hasRealMap)
        {
            // Fallback stylized Nusantara archipelago landmasses
            using var landBrush = new SolidBrush(dark ? Color.FromArgb(22, 38, 56) : Color.FromArgb(204, 224, 212));
            using var coastPen = new Pen(dark ? Color.FromArgb(42, 74, 108) : Color.FromArgb(132, 168, 158), 1.3f);
            void Poly((double lat, double lon)[] pts)
            {
                var arr = new PointF[pts.Length];
                for (int i = 0; i < pts.Length; i++) arr[i] = Proj(pts[i].lat, pts[i].lon);
                g.FillPolygon(landBrush, arr);
                g.DrawPolygon(coastPen, arr);
            }
            Poly(new[] { (2.0, 100.6), (0.8, 103.2), (-2.0, 105.6), (-5.8, 105.8), (-5.5, 104.2), (-1.5, 100.8) });
            Poly(new[] { (3.5, 101.2), (3.5, 103.5), (1.3, 104.2), (1.3, 103.5), (2.4, 102.0) });
            Poly(new[] { (-6.0, 105.8), (-6.1, 108.5), (-6.8, 111.5), (-7.2, 114.4), (-8.5, 114.4), (-8.2, 110.5), (-7.4, 106.4) });
            Poly(new[] { (-8.1, 114.5), (-8.3, 115.7), (-8.8, 115.5), (-8.6, 114.6) });
            Poly(new[] { (-8.3, 116.0), (-8.4, 116.7), (-8.9, 116.5), (-8.8, 116.0) });
            Poly(new[] { (3.2, 109.2), (3.4, 117.5), (-1.2, 116.8), (-3.8, 115.6), (-3.2, 111.5), (-1.0, 109.2) });
            Poly(new[] { (1.4, 120.5), (1.4, 121.8), (-1.8, 121.4), (-5.4, 120.4), (-5.2, 119.3), (-2.5, 119.0) });
        }

        // Draw route great-circle legs with glow
        var r = eng.CurrentRoute;
        var rPts = new PointF[r.Fixes.Length];
        for (int i = 0; i < r.Fixes.Length; i++) rPts[i] = Proj(r.Fixes[i].Lat, r.Fixes[i].Lon);
        using (var glow = new Pen(Color.FromArgb(75, 96, 165, 250), 8f) { LineJoin = LineJoin.Round })
            g.DrawLines(glow, rPts);
        using (var routePen = new Pen(Color.FromArgb(96, 165, 250), 2.8f) { LineJoin = LineJoin.Round })
            g.DrawLines(routePen, rPts);

        // VOR waypoints + distance labels
        for (int i = 0; i < r.Fixes.Length; i++)
        {
            var pt = rPts[i];
            bool endpoint = i == 0 || i == r.Fixes.Length - 1;
            Color col = endpoint ? Color.FromArgb(245, 158, 11) : Color.FromArgb(16, 185, 129);
            using var br = new SolidBrush(col);
            if (endpoint) g.FillEllipse(br, pt.X - 6, pt.Y - 6, 12, 12);
            else g.FillPolygon(br, new[] { new PointF(pt.X, pt.Y - 6), new PointF(pt.X + 6, pt.Y), new PointF(pt.X, pt.Y + 6), new PointF(pt.X - 6, pt.Y) });
            g.DrawString(r.Fixes[i].Ident, fS, endpoint ? gold : em, pt.X + 8, pt.Y - 11);
        }
        // Leg distance tags
        for (int i = 0; i < eng.Legs.Count && i < rPts.Length - 1; i++)
        {
            var leg = eng.Legs[i];
            float mx = (rPts[i].X + rPts[i + 1].X) * 0.5f;
            float my = (rPts[i].Y + rPts[i + 1].Y) * 0.5f;
            g.DrawString($"{leg.DistNm:F0}NM", fS, blue, mx - 14, my + 6);
        }

        g.DrawString($"NUSANTARA AIRWAY CHART · {r.Code} · FL{eng.CruiseFl} · WIND {eng.WindDirDeg:000}°/{eng.WindSpdKts:F0}kt", fH, blue, 12, 10);
        return bmp;
    }

    public static Bitmap RenderCgEnvelope(FlightPlanEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 15, 29) : Color.FromArgb(243, 248, 255));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var ink = new SolidBrush(dark ? Color.FromArgb(212, 232, 252) : Color.FromArgb(14, 34, 60));
        using var blue = new SolidBrush(dark ? Color.FromArgb(96, 165, 250) : Color.FromArgb(37, 99, 235));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var danger = new SolidBrush(Color.FromArgb(239, 68, 68));

        // Left: CG Envelope (% MAC 10..36 vs Weight 35t..85t)
        int padL = 62, padT = 44, padB = 42, gw = (int)(w * 0.54) - padL, gh = h - padT - padB;
        g.DrawString("WEIGHT & BALANCE CG ENVELOPE (% MAC vs GROSS WEIGHT)", fH, blue, padL, 14);
        PointF Map(double mac, double kg) => new(
            padL + (float)((mac - 10.0) / 26.0 * gw),
            padT + (float)((85000.0 - kg) / 50000.0 * gh));

        using var gp = new Pen(dark ? Color.FromArgb(24, 46, 78) : Color.FromArgb(194, 212, 236), 1);
        for (int kg = 40000; kg <= 80000; kg += 10000)
        {
            var pt = Map(10, kg);
            g.DrawLine(gp, padL, pt.Y, padL + gw, pt.Y);
            g.DrawString($"{kg / 1000}t", fS, ink, 22, pt.Y - 6);
        }
        for (int mac = 12; mac <= 34; mac += 4)
        {
            var pt = Map(mac, 35000);
            g.DrawLine(gp, pt.X, padT, pt.X, padT + gh);
            g.DrawString($"{mac}%", fS, ink, pt.X - 10, padT + gh + 8);
        }

        // Certified Safe CG Envelope Polygon
        var env = new[] { Map(14, 40000), Map(14, 64000), Map(17, 79015), Map(30, 79015), Map(32, 66360), Map(32, 40000) };
        using (var eb = new SolidBrush(Color.FromArgb(44, 16, 185, 129))) g.FillPolygon(eb, env);
        using (var ep = new Pen(Color.FromArgb(16, 185, 129), 2.2f)) g.DrawPolygon(ep, env);

        // Plot ZFW, LDW, TOW points connected by fuel burn line
        var wb = eng.Wb;
        var pZfw = Map(wb.ZfwMac, wb.ZfwKg);
        var pLdw = Map(wb.LdwMac, wb.LdwKg);
        var pTow = Map(wb.TowMac, wb.TowKg);
        using (var fp = new Pen(Color.FromArgb(245, 158, 11), 2.2f)) { g.DrawLine(fp, pZfw, pLdw); g.DrawLine(fp, pLdw, pTow); }
        void Dot(PointF pt, string lbl, Brush br)
        {
            g.FillEllipse(br, pt.X - 5, pt.Y - 5, 10, 10);
            g.DrawString(lbl, fS, br, pt.X + 8, pt.Y - 6);
        }
        Dot(pZfw, $"ZFW {wb.ZfwKg / 1000:F1}t ({wb.ZfwMac:F1}%)", blue);
        Dot(pLdw, $"LDW {wb.LdwKg / 1000:F1}t ({wb.LdwMac:F1}%)", em);
        Dot(pTow, $"TOW {wb.TowKg / 1000:F1}t ({wb.TowMac:F1}%)", wb.SafeEnvelope ? gold : danger);

        // Right: ICAO Fuel Breakdown Bars
        int fx = padL + gw + 32, fw = w - fx - 24;
        g.DrawString("ICAO FUEL POLICY BREAKDOWN (KG)", fH, gold, fx, 14);
        (string name, double kg, Color col)[] bars = {
            ("TRIP FUEL", wb.TripFuelKg, Color.FromArgb(96, 165, 250)),
            ("CONTINGENCY 5%", wb.ContFuelKg, Color.FromArgb(56, 189, 248)),
            ("ALTERNATE", wb.AltFuelKg, Color.FromArgb(245, 158, 11)),
            ("FINAL RES 30m", wb.FinalResKg, Color.FromArgb(16, 185, 129)),
            ("TAXI + EXTRA", wb.TaxiFuelKg + wb.ExtraFuelKg, Color.FromArgb(168, 85, 247)),
            ("BLOCK TOTAL", wb.BlockFuelKg, Color.FromArgb(236, 72, 153))
        };
        int by = 52;
        foreach (var (name, kg, col) in bars)
        {
            g.DrawString($"{name}", fS, ink, fx, by);
            g.DrawString($"{kg:F0} kg", fS, blue, fx + fw - 62, by);
            int bw = Math.Max(6, (int)(fw * Math.Min(1.0, kg / Math.Max(1.0, wb.BlockFuelKg))));
            using var bg = new SolidBrush(dark ? Color.FromArgb(20, 36, 62) : Color.FromArgb(218, 228, 242));
            g.FillRectangle(bg, fx, by + 17, fw, 14);
            using var fg = new SolidBrush(col);
            g.FillRectangle(fg, fx, by + 17, bw, 14);
            by += 44;
        }
        g.DrawString(wb.SafeEnvelope ? "STATUS: CG & WEIGHTS WITHIN CERTIFIED LIMITS" : "WARNING: EXCEEDS CERTIFIED ENVELOPE!", fS, wb.SafeEnvelope ? em : danger, fx, h - 26);
        return bmp;
    }
}
