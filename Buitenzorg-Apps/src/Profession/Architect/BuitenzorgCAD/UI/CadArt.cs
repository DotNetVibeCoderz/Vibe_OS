using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BuitenzorgCAD.Core;

namespace BuitenzorgCAD.UI;

public static class CadArt
{
    public static (float Scale, float Ox, float Oy) ComputeTransform(CadEngine eng, int w, int h)
    {
        float pad = 54f;
        float sc = Math.Min((w - pad * 2) / (float)eng.PlanW, (h - pad * 2 - 20) / (float)eng.PlanH);
        float ox = (w - (float)eng.PlanW * sc) * 0.5f;
        float oy = (h - (float)eng.PlanH * sc) * 0.5f + 8f;
        return (sc, ox, oy);
    }

    public static Bitmap RenderFloorplan(CadEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 17, 32) : Color.FromArgb(245, 249, 255));

        var (sc, ox, oy) = ComputeTransform(eng, w, h);
        PointF P(double x, double y) => new(ox + (float)(x * sc), oy + (float)(y * sc));

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 236, 255) : Color.FromArgb(14, 34, 62));

        // 0.5m Blueprint Grid
        if (eng.ShowGrid)
        {
            using var gp = new Pen(dark ? Color.FromArgb(18, 38, 66) : Color.FromArgb(214, 228, 244), 1);
            for (double gx = -1; gx <= eng.PlanW + 1; gx += 0.5)
            {
                var p1 = P(gx, -0.5); var p2 = P(gx, eng.PlanH + 0.5);
                g.DrawLine(gp, p1, p2);
            }
            for (double gy = -0.5; gy <= eng.PlanH + 0.5; gy += 0.5)
            {
                var p1 = P(-1, gy); var p2 = P(eng.PlanW + 1, gy);
                g.DrawLine(gp, p1, p2);
            }
        }

        // Room floor fills & labels
        Color[] fills = dark
            ? new[] { Color.FromArgb(26, 56, 189, 248), Color.FromArgb(26, 16, 185, 129), Color.FromArgb(26, 245, 158, 11), Color.FromArgb(26, 168, 85, 247) }
            : new[] { Color.FromArgb(30, 2, 132, 199), Color.FromArgb(30, 5, 150, 105), Color.FromArgb(30, 217, 119, 6), Color.FromArgb(30, 124, 58, 237) };
        for (int i = 0; i < eng.Rooms.Count; i++)
        {
            var rm = eng.Rooms[i];
            var tl = P(rm.X, rm.Y);
            using var rb = new SolidBrush(fills[i % fills.Length]);
            g.FillRectangle(rb, tl.X, tl.Y, (float)(rm.W * sc), (float)(rm.H * sc));
            string nm = I18n.T(rm.NameId, rm.NameEn);
            string ar = $"{rm.W * rm.H:F1} m²";
            g.DrawString(nm, fS, ink, tl.X + (float)(rm.W * sc * 0.5) - nm.Length * 3.4f, tl.Y + (float)(rm.H * sc * 0.5) - 10);
            g.DrawString(ar, fS, cyan, tl.X + (float)(rm.W * sc * 0.5) - ar.Length * 3.4f, tl.Y + (float)(rm.H * sc * 0.5) + 3);
        }

        // Parametric Walls (double-stroke masonry effect)
        if (eng.ShowWalls)
        {
            using var wOuter = new Pen(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(14, 52, 92), Math.Max(5f, sc * 0.15f)) { StartCap = LineCap.Square, EndCap = LineCap.Square };
            using var wInner = new Pen(dark ? Color.FromArgb(15, 34, 62) : Color.FromArgb(186, 214, 242), Math.Max(2f, sc * 0.07f));
            foreach (var wl in eng.Walls)
            {
                var p1 = P(wl.X1, wl.Y1); var p2 = P(wl.X2, wl.Y2);
                g.DrawLine(wOuter, p1, p2);
                g.DrawLine(wInner, p1, p2);
            }
        }

        // Doors (with 90° architectural swing arc) & Windows (double glazing bar)
        if (eng.ShowOpenings)
        {
            using var doorPen = new Pen(Color.FromArgb(245, 158, 11), 2.0f);
            using var arcPen = new Pen(Color.FromArgb(165, 245, 158, 11), 1.3f) { DashStyle = DashStyle.Dash };
            using var winPen = new Pen(Color.FromArgb(16, 185, 129), 4.0f);
            foreach (var o in eng.Openings)
            {
                var pt = P(o.X, o.Y);
                float ow = (float)(o.WidthM * sc);
                if (o.Kind == "DOOR")
                {
                    if (Math.Abs(o.AngleDeg) < 45)
                    {
                        g.DrawLine(doorPen, pt.X, pt.Y, pt.X, pt.Y - ow);
                        g.DrawArc(arcPen, pt.X - ow, pt.Y - ow, ow * 2, ow * 2, 270, 90);
                    }
                    else
                    {
                        g.DrawLine(doorPen, pt.X, pt.Y, pt.X + ow, pt.Y);
                        g.DrawArc(arcPen, pt.X - ow, pt.Y - ow, ow * 2, ow * 2, 0, 90);
                    }
                }
                else
                {
                    g.DrawLine(winPen, pt.X - ow * 0.5f, pt.Y, pt.X + ow * 0.5f, pt.Y);
                }
            }
        }

        // Reinforced concrete columns
        using (var cb = new SolidBrush(Color.FromArgb(245, 158, 11)))
        foreach (var col in eng.Columns)
        {
            var pt = P(col.X, col.Y);
            float cs = Math.Max(8f, (float)(col.SizeM * sc));
            g.FillRectangle(cb, pt.X - cs * 0.5f, pt.Y - cs * 0.5f, cs, cs);
        }

        // Dimension Callout Lines (Top & Left)
        if (eng.ShowDims)
        {
            using var dimPen = new Pen(dark ? Color.FromArgb(148, 198, 240) : Color.FromArgb(40, 88, 138), 1.2f);
            var tl = P(0, 0); var tr = P(eng.PlanW, 0); var bl = P(0, eng.PlanH);
            g.DrawLine(dimPen, tl.X, tl.Y - 20, tr.X, tr.Y - 20);
            g.DrawLine(dimPen, tl.X, tl.Y - 26, tl.X, tl.Y - 14);
            g.DrawLine(dimPen, tr.X, tr.Y - 26, tr.X, tr.Y - 14);
            g.DrawString($"{eng.PlanW:F2} m ({eng.PlanW * 1000:F0} mm)", fS, gold, (tl.X + tr.X) * 0.5f - 52, tl.Y - 34);

            g.DrawLine(dimPen, tl.X - 20, tl.Y, bl.X - 20, bl.Y);
            g.DrawLine(dimPen, tl.X - 26, tl.Y, tl.X - 14, tl.Y);
            g.DrawLine(dimPen, bl.X - 26, bl.Y, bl.X - 14, bl.Y);
            g.DrawString($"{eng.PlanH:F1}m", fS, gold, tl.X - 46, (tl.Y + bl.Y) * 0.5f - 6);
        }

        g.DrawString($"CAD 1:50 · SNAP 0.25m · {eng.ProjectName}", fH, cyan, 12, 10);
        g.DrawString($"AREA {eng.TotalFloorAreaM2():F1} m² · WALLS {eng.TotalWallLengthM():F1} m · COLS {eng.Columns.Count}", fS, em, 12, h - 20);
        return bmp;
    }

    public static Bitmap RenderAxonometric25D(CadEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(7, 17, 32) : Color.FromArgb(245, 249, 255));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var ink = new SolidBrush(dark ? Color.FromArgb(204, 232, 252) : Color.FromArgb(14, 38, 68));

        g.DrawString($"2.5D AXONOMETRIC CUTAWAY (H={eng.WallHeightM:F1}m) · {eng.ProjectName}", fH, cyan, 16, 14);
        float sc = Math.Min(w / ((float)(eng.PlanW + eng.PlanH) * 1.15f), h / 11.5f);
        float cx = w * 0.50f, cy = h * 0.54f;

        PointF Iso(double x, double y, double z)
        {
            double mx = x - eng.PlanW * 0.5, my = y - eng.PlanH * 0.5;
            float sx = cx + (float)((mx - my) * 0.866 * sc);
            float sy = cy + (float)((mx + my) * 0.48 * sc - z * sc * 0.78);
            return new PointF(sx, sy);
        }

        // Base floor slab
        var slab = new[] { Iso(0, 0, 0), Iso(eng.PlanW, 0, 0), Iso(eng.PlanW, eng.PlanH, 0), Iso(0, eng.PlanH, 0) };
        using (var sb = new SolidBrush(dark ? Color.FromArgb(22, 46, 78) : Color.FromArgb(204, 224, 244))) g.FillPolygon(sb, slab);
        using (var sp = new Pen(Color.FromArgb(56, 189, 248), 1.6f)) g.DrawPolygon(sp, slab);

        // Extrude walls to WallHeightM (semi-transparent architectural cutaway)
        using var wf = new SolidBrush(dark ? Color.FromArgb(72, 56, 189, 248) : Color.FromArgb(80, 2, 132, 199));
        using var wp = new Pen(dark ? Color.FromArgb(135, 212, 255) : Color.FromArgb(14, 68, 128), 1.6f);
        foreach (var wl in eng.Walls)
        {
            var poly = new[] { Iso(wl.X1, wl.Y1, 0), Iso(wl.X2, wl.Y2, 0), Iso(wl.X2, wl.Y2, eng.WallHeightM), Iso(wl.X1, wl.Y1, eng.WallHeightM) };
            g.FillPolygon(wf, poly);
            g.DrawPolygon(wp, poly);
        }
        // Dashed roof ridge wireframe
        using var rfPen = new Pen(Color.FromArgb(245, 158, 11), 2.0f) { DashStyle = DashStyle.Dash };
        var rL = Iso(0, eng.PlanH * 0.5, eng.WallHeightM + 1.8);
        var rR = Iso(eng.PlanW, eng.PlanH * 0.5, eng.WallHeightM + 1.8);
        g.DrawLine(rfPen, rL, rR);
        g.DrawLine(rfPen, rL, Iso(0, 0, eng.WallHeightM)); g.DrawLine(rfPen, rL, Iso(0, eng.PlanH, eng.WallHeightM));
        g.DrawLine(rfPen, rR, Iso(eng.PlanW, 0, eng.WallHeightM)); g.DrawLine(rfPen, rR, Iso(eng.PlanW, eng.PlanH, eng.WallHeightM));

        g.DrawString($"WALL HEIGHT {eng.WallHeightM:F1}m · RIDGE +{eng.WallHeightM + 1.8:F1}m · WALL SURFACE {eng.TotalWallSurfaceM2():F1} m²", fS, gold, 16, h - 24);
        return bmp;
    }
}
