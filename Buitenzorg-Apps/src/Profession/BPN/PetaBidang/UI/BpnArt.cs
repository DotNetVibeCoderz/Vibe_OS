using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Buitenzorg.Maps;
using PetaBidang.Core;

namespace PetaBidang.UI;

public static class BpnArt
{
    public static (float Scale, float Ox, float Oy) MapTransform(int w, int h)
    {
        float sc = Math.Min((w - 56f) / 82f, (h - 72f) / 58f);
        float ox = (w - 82f * sc) * 0.5f;
        float oy = (h - 58f * sc) * 0.5f + 10f;
        return (sc, ox, oy);
    }

    public static Bitmap RenderCadastralMap(BpnEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 18, 16) : Color.FromArgb(241, 248, 245));

        bool hasRealMap = MapBackdrop.DrawInto(
            bmp, g, typeof(BpnArt).Assembly,
            dark ? "bogor_cadastral_dark.jpg" : "bogor_cadastral_light.jpg",
            0, 0, w, h);
        if (hasRealMap)
        {
            using var veil = new SolidBrush(dark ? Color.FromArgb(95, 6, 18, 16) : Color.FromArgb(65, 244, 250, 248));
            g.FillRectangle(veil, 0, 0, w, h);
        }

        var (sc, ox, oy) = MapTransform(w, h);
        PointF P(double x, double y) => new(ox + (float)(x * sc), oy + (float)(y * sc));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var red = new SolidBrush(Color.FromArgb(239, 68, 68));
        using var ink = new SolidBrush(dark ? Color.FromArgb(240, 252, 248) : Color.FromArgb(10, 28, 24));

        // TM-3° 10m Survey Grid
        using var gp = new Pen(dark ? Color.FromArgb(hasRealMap ? 72 : 255, 45, 110, 96) : Color.FromArgb(hasRealMap ? 88 : 255, 80, 120, 110), 1);
        for (int gx = 0; gx <= 80; gx += 10) g.DrawLine(gp, P(gx, 0), P(gx, 58));
        for (int gy = 0; gy <= 58; gy += 10) g.DrawLine(gp, P(0, gy), P(82, gy));

        // Road Corridor between North & South blocks (y = 26..32)
        var r1 = P(0, 26.5); var r2 = P(82, 31.5);
        using (var rdBr = new SolidBrush(dark ? Color.FromArgb(180, 16, 26, 32) : Color.FromArgb(170, 214, 224, 228)))
            g.FillRectangle(rdBr, r1.X, r1.Y, r2.X - r1.X, r2.Y - r1.Y);
        g.DrawString("JL. PAJAJARAN / TAMAN MALABAR BOGOR (OSM)", fS, gold, P(18, 27.6));

        // Draw Land Parcels & Building Footprints
        for (int i = 0; i < eng.Parcels.Count; i++)
        {
            var pr = eng.Parcels[i];
            bool sel = i == eng.SelectedIdx;
            Color col = pr.RightType switch
            {
                "SHM"   => Color.FromArgb(16, 185, 129),
                "HGB"   => Color.FromArgb(56, 189, 248),
                "Wakaf" => Color.FromArgb(168, 85, 247),
                _       => Color.FromArgb(245, 158, 11)
            };
            var pts = new PointF[pr.Vertices.Length];
            for (int k = 0; k < pr.Vertices.Length; k++) pts[k] = P(pr.Vertices[k].X, pr.Vertices[k].Y);
            using (var fb = new SolidBrush(Color.FromArgb(sel ? 76 : 42, col))) g.FillPolygon(fb, pts);
            using (var fp = new Pen(sel ? Color.FromArgb(245, 158, 11) : col, sel ? 2.8f : 1.8f)) g.DrawPolygon(fp, pts);

            // Inner building footprint polygon (scaled 60% toward centroid)
            var (cx, cy) = pr.Centroid();
            var bPts = new PointF[pr.Vertices.Length];
            for (int k = 0; k < pr.Vertices.Length; k++)
                bPts[k] = P(cx + (pr.Vertices[k].X - cx) * 0.56, cy + (pr.Vertices[k].Y - cy) * 0.56);
            using (var bb = new SolidBrush(Color.FromArgb(55, 255, 255, 255))) g.FillPolygon(bb, bPts);
            using (var bp = new Pen(Color.FromArgb(130, 224, 245, 255), 1.1f) { DashStyle = DashStyle.Dot }) g.DrawPolygon(bp, bPts);

            // Survey corner pins (Patok BPN)
            foreach (var pt in pts) g.FillEllipse(gold, pt.X - 3, pt.Y - 3, 6, 6);

            // Parcel NIB + Area tag
            var cp = P(cx, cy);
            string shortNib = pr.Nib[^5..];
            g.DrawString($"NIB {shortNib} ({pr.RightType})", fS, ink, cp.X - 46, cp.Y - 12);
            g.DrawString($"{pr.AreaM2():F0} m²", fS, em, cp.X - 20, cp.Y + 2);
        }

        // Highlight Overlap Zone in Crimson!
        if (eng.Overlaps.Count > 0)
        {
            var ov = P(45.5, 9.5);
            using var ob = new SolidBrush(Color.FromArgb(125, 239, 68, 68));
            using var op = new Pen(Color.FromArgb(239, 68, 68), 2.2f);
            g.FillRectangle(ob, ov.X, ov.Y, 2.5f * sc, 16.5f * sc);
            g.DrawRectangle(op, ov.X, ov.Y, 2.5f * sc, 16.5f * sc);
            g.DrawString("OVERLAP!", fS, red, ov.X - 10, ov.Y - 14);
        }

        // Top & bottom readable HUD strips over realistic OSM map
        using (var bar = new SolidBrush(dark ? Color.FromArgb(195, 6, 18, 16) : Color.FromArgb(215, 244, 250, 248)))
        {
            g.FillRectangle(bar, 0, 0, w, 28);
            g.FillRectangle(bar, 0, h - 26, w, 26);
        }
        g.DrawString("N ^", fH, gold, w - 38, 7);
        g.DrawString($"PETA BIDANG KADASTRAL (OSM) · {eng.DistrictName}", fH, em, 12, 7);
        string ovTxt = eng.Overlaps.Count > 0
            ? $"PERINGATAN: {eng.Overlaps.Count} TUMPANG TINDIH ({eng.Overlaps[0].OverlapM2:F1} m²)!"
            : "TOPOLOGI BERSIH: 0 TUMPANG TINDIH · SIAP SERTIPIKAT";
        g.DrawString(ovTxt, fS, eng.Overlaps.Count > 0 ? red : em, 12, h - 19);
        return bmp;
    }

    public static Bitmap RenderSuratUkur(BpnEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 18, 16) : Color.FromArgb(245, 250, 248));

        var pr = eng.Parcels[Math.Clamp(eng.SelectedIdx, 0, eng.Parcels.Count - 1)];
        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var ink = new SolidBrush(dark ? Color.FromArgb(220, 244, 236) : Color.FromArgb(12, 36, 30));

        g.DrawString($"GAMBAR SITUASI / SURAT UKUR · NIB {pr.Nib} ({pr.RightType} — {pr.Owner})", fH, em, 18, 14);

        double minX = 1e9, maxX = -1e9, minY = 1e9, maxY = -1e9;
        foreach (var v in pr.Vertices) { minX = Math.Min(minX, v.X); maxX = Math.Max(maxX, v.X); minY = Math.Min(minY, v.Y); maxY = Math.Max(maxY, v.Y); }
        float sc = Math.Min((w * 0.55f) / (float)Math.Max(1, maxX - minX), (h - 140f) / (float)Math.Max(1, maxY - minY));
        float ox = w * 0.34f - (float)((minX + maxX) * 0.5 * sc);
        float oy = h * 0.52f - (float)((minY + maxY) * 0.5 * sc);
        PointF P((double X, double Y) v) => new(ox + (float)(v.X * sc), oy + (float)(v.Y * sc));

        var pts = new PointF[pr.Vertices.Length];
        for (int i = 0; i < pr.Vertices.Length; i++) pts[i] = P(pr.Vertices[i]);
        using (var fb = new SolidBrush(Color.FromArgb(48, 16, 185, 129))) g.FillPolygon(fb, pts);
        using (var fp = new Pen(Color.FromArgb(16, 185, 129), 2.8f)) g.DrawPolygon(fp, pts);

        for (int i = 0; i < pr.Vertices.Length; i++)
        {
            var a = pr.Vertices[i]; var b = pr.Vertices[(i + 1) % pr.Vertices.Length];
            var pa = pts[i]; var pb = pts[(i + 1) % pts.Length];
            g.FillEllipse(gold, pa.X - 5, pa.Y - 5, 10, 10);
            g.DrawString($"P{i + 1}", fS, gold, pa.X + 7, pa.Y - 12);
            double dist = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            double az = (Math.Atan2(b.X - a.X, -(b.Y - a.Y)) * 180.0 / Math.PI + 360.0) % 360.0;
            g.DrawString($"{dist:F1}m ({az:000}°)", fS, cyan, (pa.X + pb.X) * 0.5f - 28, (pa.Y + pb.Y) * 0.5f - 10);
        }

        // Right-hand Survey Metadata Block
        int tx = (int)(w * 0.66f), ty = 64;
        g.DrawString("DATA TEKNIS BIDANG TANAH", fH, gold, tx, ty); ty += 28;
        g.DrawString($"NIB          : {pr.Nib}", fS, ink, tx, ty); ty += 22;
        g.DrawString($"PEMILIK      : {pr.Owner}", fS, ink, tx, ty); ty += 22;
        g.DrawString($"JENIS HAK    : {pr.RightType}", fS, em, tx, ty); ty += 22;
        g.DrawString($"LUAS TANAH   : {pr.AreaM2():F1} m²", fS, cyan, tx, ty); ty += 22;
        g.DrawString($"KELILING     : {pr.PerimeterM():F1} m", fS, ink, tx, ty); ty += 22;
        g.DrawString($"LUAS BANGUNAN: {pr.BuildingAreaM2:F0} m² (KDB {pr.BuildingAreaM2 / pr.AreaM2() * 100:F0}%)", fS, ink, tx, ty); ty += 22;
        g.DrawString($"EST. NJOP    : Rp {pr.TotalNjopRp() / 1e9:F2} Miliar", fS, gold, tx, ty);
        return bmp;
    }
}
