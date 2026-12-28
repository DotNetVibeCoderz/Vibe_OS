using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using FerryLoadBalance.Core;

namespace FerryLoadBalance.UI;

public static class FerryArt
{
    public static Rectangle DeckGridRect(int w, int h) => new(94, 62, w - 160, h - 116);

    public static Bitmap RenderVehicleDeck(FerryEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(6, 18, 26) : Color.FromArgb(224, 241, 246));

        var dr = DeckGridRect(w, h);
        // Ship Hull Silhouette (Pointed Bow on Left, Stern Ramp on Right)
        var hull = new[] {
            new PointF(20, dr.Top + dr.Height * 0.5f),
            new PointF(dr.Left, dr.Top - 16),
            new PointF(dr.Right + 24, dr.Top - 14),
            new PointF(dr.Right + 32, dr.Top + 10),
            new PointF(dr.Right + 32, dr.Bottom - 10),
            new PointF(dr.Right + 24, dr.Bottom + 14),
            new PointF(dr.Left, dr.Bottom + 16)
        };
        using (var hb = new SolidBrush(dark ? Color.FromArgb(16, 36, 46) : Color.FromArgb(204, 224, 232))) g.FillPolygon(hb, hull);
        using (var hp = new Pen(Color.FromArgb(20, 184, 166), 2.4f)) g.DrawPolygon(hp, hull);

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8, FontStyle.Bold);
        using var teal = new SolidBrush(dark ? Color.FromArgb(45, 212, 191) : Color.FromArgb(13, 148, 136));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 240, 246) : Color.FromArgb(12, 36, 44));
        using var red = new SolidBrush(Color.FromArgb(239, 68, 68));

        // Deck lanes & bays grid
        float cellW = dr.Width / (float)FerryEngine.Bays;
        float cellH = dr.Height / (float)FerryEngine.Lanes;
        using var gp = new Pen(dark ? Color.FromArgb(30, 68, 82) : Color.FromArgb(156, 188, 200), 1);
        using var clPen = new Pen(Color.FromArgb(145, 245, 158, 11), 1.6f) { DashStyle = DashStyle.Dash };

        g.DrawRectangle(gp, dr);
        for (int b = 1; b < FerryEngine.Bays; b++)
            g.DrawLine(gp, dr.Left + b * cellW, dr.Top, dr.Left + b * cellW, dr.Bottom);
        for (int l = 1; l < FerryEngine.Lanes; l++)
            g.DrawLine(l == 2 ? clPen : gp, dr.Left, dr.Top + l * cellH, dr.Right, dr.Top + l * cellH);

        g.DrawString("PORT (KIRI)", fS, red, dr.Left + 4, dr.Top - 32);
        g.DrawString("STBD (KANAN)", fS, teal, dr.Left + 4, dr.Bottom + 18);
        g.DrawString("BOW", fS, gold, 32, dr.Top + dr.Height * 0.5f - 6);
        g.DrawString("RAMP", fS, gold, dr.Right + 36, dr.Top + dr.Height * 0.5f - 6);

        // Draw parked vehicles
        foreach (var v in eng.Vehicles)
        {
            float vx = dr.Left + v.Bay * cellW + 4;
            float vy = dr.Top + v.Lane * cellH + 5;
            float vw = v.BaysLen * cellW - 8;
            float vh = cellH - 10;
            Color col = v.Kind switch
            {
                VehicleKind.Tronton => Color.FromArgb(245, 158, 11),
                VehicleKind.Bus     => Color.FromArgb(56, 189, 248),
                VehicleKind.Sedan   => Color.FromArgb(16, 185, 129),
                _                   => Color.FromArgb(168, 85, 247)
            };
            using var vb = new SolidBrush(Color.FromArgb(215, col));
            using var vp = new Pen(Color.FromArgb(240, 250, 255), 1.2f);
            g.FillRectangle(vb, vx, vy, vw, vh);
            g.DrawRectangle(vp, vx, vy, vw, vh);

            string tag = v.Kind switch { VehicleKind.Tronton => $"TRK {v.WeightTons:F0}t", VehicleKind.Bus => $"BUS {v.WeightTons:F0}t", VehicleKind.Sedan => "MPV", _ => "MTR" };
            using var darkTxt = new SolidBrush(Color.FromArgb(10, 16, 22));
            g.DrawString(tag, fS, darkTxt, vx + 4, vy + vh * 0.5f - 6);
        }

        // Live Center of Gravity (CoG) Crosshair on Deck
        var st = eng.ComputeStability();
        float cogX = dr.Left + dr.Width * 0.5f - (float)(st.LcgM * 5.0);
        float cogY = dr.Top + dr.Height * 0.5f + (float)(st.TcgM * 26.0);
        Color cogCol = st.Safe ? Color.FromArgb(16, 185, 129) : Color.FromArgb(239, 68, 68);
        using (var cp = new Pen(cogCol, 2.4f))
        {
            g.DrawEllipse(cp, cogX - 10, cogY - 10, 20, 20);
            g.DrawLine(cp, cogX - 15, cogY, cogX + 15, cogY);
            g.DrawLine(cp, cogX, cogY - 15, cogX, cogY + 15);
        }

        g.DrawString($"RO-RO VEHICLE DECK · {eng.VesselName}", fH, teal, 12, 10);
        g.DrawString($"CoG: HEEL {st.HeelDeg:+0.0;-0.0;0.0}° · TRIM {st.TrimM:+0.00;-0.00;0.00}m · GM {st.GmM:F2}m · CLICK BAY TO LOAD/UNLOAD", fS, st.Safe ? teal : red, 12, h - 22);
        return bmp;
    }

    public static Bitmap RenderStabilityGauges(FerryEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(6, 18, 26) : Color.FromArgb(242, 249, 251));

        var st = eng.ComputeStability();
        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var teal = new SolidBrush(dark ? Color.FromArgb(45, 212, 191) : Color.FromArgb(13, 148, 136));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var red = new SolidBrush(Color.FromArgb(239, 68, 68));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 240, 246) : Color.FromArgb(12, 36, 44));

        // Left: Transverse Heel / Roll Cross-Section
        int cx = w / 4 + 10, cy = h / 2 + 12;
        g.DrawString("TRANSVERSE HEEL / LIST CLINOMETER", fH, teal, 18, 14);
        using (var seaBr = new SolidBrush(Color.FromArgb(45, 20, 184, 166))) g.FillRectangle(seaBr, 18, cy + 16, w / 2 - 36, h - cy - 54);
        using (var seaPen = new Pen(Color.FromArgb(56, 189, 248), 2f)) g.DrawLine(seaPen, 18, cy + 16, w / 2 - 18, cy + 16);

        // Rotate ferry cross-section by HeelDeg * 3 (visual amplification for clear bridge reading)
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform((float)(st.HeelDeg * 3.0));
        var hullCross = new[] { new PointF(-72, -32), new PointF(72, -32), new PointF(56, 36), new PointF(-56, 36) };
        using (var hb = new SolidBrush(dark ? Color.FromArgb(24, 52, 68) : Color.FromArgb(182, 208, 222))) g.FillPolygon(hb, hullCross);
        using (var hp = new Pen(st.Safe ? Color.FromArgb(16, 185, 129) : Color.FromArgb(239, 68, 68), 2.5f))
        {
            g.DrawPolygon(hp, hullCross);
            g.DrawRectangle(hp, -46, -64, 92, 32);
        }
        // Points M, G, B
        g.FillEllipse(teal, -4, -38, 8, 8); g.DrawString("M", fS, teal, 7, -42);
        g.FillEllipse(gold, -4, -8, 8, 8);  g.DrawString("G", fS, gold, 7, -12);
        g.FillEllipse(ink, -4, 18, 8, 8);   g.DrawString("B", fS, ink, 7, 14);
        g.Restore(state);
        g.DrawString($"HEEL: {st.HeelDeg:+0.00;-0.00;0.00}° ({(st.HeelDeg < -0.05 ? "PORT" : (st.HeelDeg > 0.05 ? "STBD" : "EVEN"))}) · GM={st.GmM:F2}m", fS, st.Safe ? teal : red, 18, h - 26);

        // Right: Longitudinal Trim Profile (Bow Left -> Stern Right)
        int rx = w * 3 / 4, ry = h / 2 + 12;
        g.DrawString("LONGITUDINAL TRIM & FREEBOARD PROFILE", fH, gold, w / 2 + 16, 14);
        using (var seaBr = new SolidBrush(Color.FromArgb(45, 20, 184, 166))) g.FillRectangle(seaBr, w / 2 + 16, ry + 16, w / 2 - 34, h - ry - 54);
        using (var seaPen = new Pen(Color.FromArgb(56, 189, 248), 2f)) g.DrawLine(seaPen, w / 2 + 16, ry + 16, w - 18, ry + 16);

        var st2 = g.Save();
        g.TranslateTransform(rx, ry);
        g.RotateTransform((float)(-st.TrimM * 5.0));
        var sideHull = new[] { new PointF(-124, -18), new PointF(112, -18), new PointF(118, 28), new PointF(-102, 28) };
        using (var hb = new SolidBrush(dark ? Color.FromArgb(24, 52, 68) : Color.FromArgb(182, 208, 222))) g.FillPolygon(hb, sideHull);
        using (var hp = new Pen(Color.FromArgb(245, 158, 11), 2.4f))
        {
            g.DrawPolygon(hp, sideHull);
            g.DrawRectangle(hp, -70, -48, 130, 30);
        }
        g.Restore(st2);
        g.DrawString($"TRIM: {st.TrimM:+0.00;-0.00;0.00}m · CARGO {st.CargoTons:F1}t / 680t · DISP {st.DisplacementTons:F0}t", fS, ink, w / 2 + 16, h - 26);
        return bmp;
    }
}
