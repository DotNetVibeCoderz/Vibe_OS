using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using AtlasDunia.Core;
using Buitenzorg.Maps;

namespace AtlasDunia.UI;

public static class MapArt
{
    private static Bitmap _cached;
    private static string _cacheKey = "";

    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static PointF Project(double lat, double lon, int w, int h)
    {
        float x = (float)((lon + 180.0) / 360.0 * w);
        float y = (float)((82.0 - lat) / 142.0 * h); // Lat +82..-60 fills desktop viewport cleanly
        return new PointF(x, y);
    }

    public static Bitmap RenderMap(int w, int h, AtlasPalette p, PlaceInfo origin, PlaceInfo selected, string regionFilter)
    {
        if (w < 120 || h < 80) return null;
        string key = $"{w}|{h}|{(p.Dark ? 1 : 0)}|{origin?.Code}|{selected?.Code}|{regionFilter}";
        if (_cached != null && _cacheKey == key) return _cached;

        _cached?.Dispose();
        var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Rgb(p.Dark ? 0x071321 : 0xD8EAF6));

            bool hasRealMap = MapBackdrop.DrawInto(
                bmp, g, typeof(MapArt).Assembly,
                p.Dark ? "world_dark.jpg" : "world_light.jpg",
                0, 0, w, h);

            // Subtle translucent graticule lines over realistic map
            using var gridPen = new Pen(Rgb(p.Dark ? 0x38BDF8 : 0x1E3A5F, hasRealMap ? 48 : 180), 1f);
            using var eqPen = new Pen(Rgb(p.Dark ? 0x10B981 : 0x047857, hasRealMap ? 95 : 210), 1.2f) { DashStyle = DashStyle.Dash };
            for (int lon = -150; lon <= 150; lon += 30)
            {
                var p1 = Project(82, lon, w, h);
                var p2 = Project(-60, lon, w, h);
                g.DrawLine(gridPen, p1, p2);
            }
            for (int lat = -30; lat <= 60; lat += 30)
            {
                var p1 = Project(lat, -180, w, h);
                var p2 = Project(lat, 180, w, h);
                g.DrawLine(lat == 0 ? eqPen : gridPen, p1, p2);
            }

            if (!hasRealMap)
            {
                // Fallback stylized polygons if offline raster map unavailable
                int landFill = p.Dark ? 0x163837 : 0x8BC8A8;
                int landRim = p.Dark ? 0x2B6A62 : 0x3D8B67;
                int nusFill = p.Dark ? 0x1E5A4E : 0x45A577;

                using var landBrush = new SolidBrush(Rgb(landFill));
                using var landPen = new Pen(Rgb(landRim), 1.2f);
                using var nusBrush = new SolidBrush(Rgb(nusFill));

                foreach (var poly in Continents)
                    DrawGeoPoly(g, poly, w, h, landBrush, landPen);
                foreach (var poly in NusantaraIslands)
                    DrawGeoPoly(g, poly, w, h, nusBrush, landPen);
            }

            // Great-Circle Geodesic Flight Arc (spherical linear interpolation!)
            if (origin != null && selected != null && origin.Code != selected.Code)
            {
                var arcPts = ComputeGeodesicPoints(origin, selected, w, h, 48);
                using var glowPen = new Pen(Rgb(0xF59E0B, 75), 5.5f);
                using var arcPen = new Pen(Rgb(0xFBBF24), 2.2f);
                foreach (var seg in arcPts)
                {
                    if (seg.Count >= 2)
                    {
                        var arr = seg.ToArray();
                        g.DrawLines(glowPen, arr);
                        g.DrawLines(arcPen, arr);
                    }
                }
            }

            // City pins
            foreach (var pl in AtlasData.Places)
            {
                var pt = Project(pl.Lat, pl.Lon, w, h);
                bool isOrig = origin != null && pl.Code == origin.Code;
                bool isSel = selected != null && pl.Code == selected.Code;
                bool match = regionFilter == "ALL" || pl.Region == regionFilter;

                float r = isSel || isOrig ? 6.2f : (match ? 4.2f : 2.8f);
                int col = isSel ? 0xF59E0B : (isOrig ? 0x10B981 : (match ? 0x38BDF8 : 0x64748B));

                if (isSel || isOrig)
                {
                    using var halo = new SolidBrush(Rgb(col, 80));
                    g.FillEllipse(halo, pt.X - r * 2.1f, pt.Y - r * 2.1f, r * 4.2f, r * 4.2f);
                }
                using var b = new SolidBrush(Rgb(col));
                using var rim = new Pen(Rgb(p.Dark ? 0x06101B : 0xFFFFFF), 1.5f);
                g.FillEllipse(b, pt.X - r, pt.Y - r, r * 2, r * 2);
                g.DrawEllipse(rim, pt.X - r, pt.Y - r, r * 2, r * 2);
            }
        }

        _cached = bmp;
        _cacheKey = key;
        return bmp;
    }

    private static void DrawGeoPoly(Graphics g, (double lat, double lon)[] coords, int w, int h, Brush fill, Pen stroke)
    {
        var pts = new PointF[coords.Length];
        for (int i = 0; i < coords.Length; i++)
            pts[i] = Project(coords[i].lat, coords[i].lon, w, h);
        g.FillPolygon(fill, pts);
        g.DrawPolygon(stroke, pts);
    }

    private static List<List<PointF>> ComputeGeodesicPoints(PlaceInfo a, PlaceInfo b, int w, int h, int steps)
    {
        double la1 = a.Lat * Math.PI / 180, lo1 = a.Lon * Math.PI / 180;
        double la2 = b.Lat * Math.PI / 180, lo2 = b.Lon * Math.PI / 180;
        double x1 = Math.Cos(la1) * Math.Cos(lo1), y1 = Math.Cos(la1) * Math.Sin(lo1), z1 = Math.Sin(la1);
        double x2 = Math.Cos(la2) * Math.Cos(lo2), y2 = Math.Cos(la2) * Math.Sin(lo2), z2 = Math.Sin(la2);
        double dot = Math.Clamp(x1 * x2 + y1 * y2 + z1 * z2, -1.0, 1.0);
        double omega = Math.Acos(dot);

        var segs = new List<List<PointF>> { new() };
        PointF? prev = null;
        for (int i = 0; i <= steps; i++)
        {
            double t = i / (double)steps;
            double f1 = omega < 1e-5 ? 1 - t : Math.Sin((1 - t) * omega) / Math.Sin(omega);
            double f2 = omega < 1e-5 ? t : Math.Sin(t * omega) / Math.Sin(omega);
            double x = f1 * x1 + f2 * x2, y = f1 * y1 + f2 * y2, z = f1 * z1 + f2 * z2;
            double lat = Math.Atan2(z, Math.Sqrt(x * x + y * y)) * 180.0 / Math.PI;
            double lon = Math.Atan2(y, x) * 180.0 / Math.PI;
            var pt = Project(lat, lon, w, h);
            // Split line cleanly if crossing the antimeridian (±180°)
            if (prev.HasValue && Math.Abs(pt.X - prev.Value.X) > w * 0.45f)
                segs.Add(new List<PointF>());
            segs[segs.Count - 1].Add(pt);
            prev = pt;
        }
        return segs;
    }

    // Simplified cartographic continent silhouettes (lat, lon)
    private static readonly (double, double)[][] Continents =
    {
        // North America
        new[] { (70.0,-162.0), (70.0,-130.0), (62.0,-94.0), (58.0,-64.0), (47.0,-53.0), (35.0,-75.0), (25.0,-80.0), (28.0,-97.0), (16.0,-93.0), (8.0,-78.0), (16.0,-100.0), (32.0,-117.0), (49.0,-125.0), (60.0,-145.0) },
        // Greenland
        new[] { (80.0,-54.0), (81.0,-22.0), (68.0,-24.0), (60.0,-44.0), (72.0,-56.0) },
        // South America
        new[] { (11.0,-75.0), (10.0,-62.0), (-5.0,-35.0), (-23.0,-42.0), (-38.0,-58.0), (-54.0,-68.0), (-45.0,-75.0), (-18.0,-71.0), (-5.0,-81.0), (5.0,-77.0) },
        // Europe
        new[] { (36.0,-9.0), (44.0,-9.0), (48.0,-4.0), (52.0,4.0), (58.0,6.0), (70.0,20.0), (69.0,42.0), (56.0,45.0), (46.0,38.0), (41.0,28.0), (38.0,22.0), (44.0,14.0), (38.0,15.0), (43.0,5.0) },
        // UK & Ireland
        new[] { (58.0,-5.0), (57.0,-1.5), (51.0,1.5), (50.0,-5.5) },
        // Africa
        new[] { (35.0,-6.0), (37.0,10.0), (31.0,32.0), (12.0,44.0), (11.0,51.0), (-4.0,40.0), (-25.0,34.0), (-34.0,19.0), (-18.0,12.0), (4.0,9.0), (5.0,-8.0), (15.0,-17.0), (28.0,-13.0) },
        // Madagascar
        new[] { (-13.0,49.0), (-16.0,50.0), (-25.0,46.0), (-23.0,44.0) },
        // Asia Mainland
        new[] { (41.0,29.0), (46.0,40.0), (68.0,44.0), (72.0,102.0), (68.0,170.0), (56.0,162.0), (44.0,136.0), (34.0,129.0), (38.0,120.0), (22.0,114.0), (10.0,109.0), (1.5,103.8), (16.0,97.0), (22.0,88.0), (8.0,77.0), (24.0,67.0), (25.0,56.0), (13.0,44.0), (30.0,34.0) },
        // Japan
        new[] { (44.0,145.0), (39.0,142.0), (34.0,137.0), (31.0,130.0), (35.0,133.0), (42.0,140.0) },
        // Philippines
        new[] { (18.0,120.0), (16.0,123.0), (7.0,126.0), (9.0,122.0) },
        // Australia
        new[] { (-12.0,131.0), (-11.0,142.0), (-26.0,153.0), (-38.0,148.0), (-35.0,136.0), (-34.0,115.0), (-21.0,114.0) },
        // New Zealand
        new[] { (-35.0,173.0), (-38.0,178.0), (-46.0,168.0), (-42.0,171.0) },
    };

    // Distinct Nusantara Archipelago highlight polygons!
    private static readonly (double, double)[][] NusantaraIslands =
    {
        // Sumatra
        new[] { (5.5,95.3), (3.0,99.8), (-5.8,105.8), (-5.5,103.5), (1.0,97.5) },
        // Java
        new[] { (-6.0,105.5), (-6.8,112.0), (-8.5,114.4), (-8.2,108.0), (-7.0,105.5) },
        // Kalimantan / Borneo
        new[] { (6.5,117.0), (1.0,118.8), (-3.8,116.0), (-3.0,110.2), (2.0,109.5) },
        // Sulawesi
        new[] { (1.5,125.0), (-1.5,122.8), (-5.5,120.5), (-4.0,119.0), (0.5,120.2) },
        // Papua / New Guinea
        new[] { (-1.0,131.0), (-3.5,141.0), (-9.5,148.0), (-8.5,138.0), (-4.0,133.0) },
    };
}
