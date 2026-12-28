using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using PlateGate.Core;

namespace PlateGate.UI;

public static class PlateArt
{
    public static Bitmap RenderWebcamView(PlateEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(380, width);
        int h = Math.Max(240, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // 1. Night/Dusk Smart Parking Gate Camera Scene
        using (var sky = new LinearGradientBrush(new Rectangle(0, 0, w, h),
            dark ? Color.FromArgb(10, 18, 32) : Color.FromArgb(24, 38, 60),
            Color.FromArgb(20, 26, 36), LinearGradientMode.Vertical))
            g.FillRectangle(sky, 0, 0, w, h);

        // Asphalt lane trapezoid
        int horizonY = (int)(h * 0.30f);
        PointF[] road = { new(w * 0.16f, horizonY), new(w * 0.84f, horizonY), new(w, h), new(0, h) };
        using (var roadBr = new SolidBrush(Color.FromArgb(30, 36, 46)))
            g.FillPolygon(roadBr, road);

        // Yellow safety lane edges
        using (var lanePen = new Pen(Color.FromArgb(190, 245, 158, 11), 3f))
        {
            g.DrawLine(lanePen, w * 0.16f, horizonY, 12, h);
            g.DrawLine(lanePen, w * 0.84f, horizonY, w - 12, h);
        }

        // 2. Approaching Vehicle Front Silhouette
        var cam = PlateEngine.CameraQueue[eng.CameraPresetIdx];
        int carRgb = cam.BodyColorHex;
        Color carCol = Color.FromArgb((carRgb >> 16) & 0xFF, (carRgb >> 8) & 0xFF, carRgb & 0xFF);
        int carW = cam.Type == "Motorcycle" ? (int)(w * 0.34f) : (int)(w * 0.56f);
        int carH = cam.Type == "Truck" ? (int)(h * 0.54f) : (int)(h * 0.44f);
        int carX = (w - carW) / 2;
        int carY = (int)(h * 0.25f);

        // Shadow under car
        using (var shBr = new SolidBrush(Color.FromArgb(150, 4, 8, 14)))
            g.FillEllipse(shBr, carX - 18, carY + carH - 12, carW + 36, 28);

        // Windshield
        using (var winBr = new SolidBrush(Color.FromArgb(18, 28, 44)))
            g.FillRectangle(winBr, carX + (int)(carW * 0.12f), carY, (int)(carW * 0.76f), (int)(carH * 0.38f));

        // Main hood & bumper body
        using (var bodyBr = new SolidBrush(carCol))
            g.FillRectangle(bodyBr, carX, carY + (int)(carH * 0.34f), carW, (int)(carH * 0.62f));

        // Dark front grille
        int grW = (int)(carW * 0.52f);
        using (var grBr = new SolidBrush(Color.FromArgb(16, 20, 28)))
            g.FillRectangle(grBr, (w - grW) / 2, carY + (int)(carH * 0.48f), grW, (int)(carH * 0.40f));

        // Glowing LED Headlights
        using (var hlGlow = new SolidBrush(Color.FromArgb(110, 224, 242, 254)))
        using (var hlCore = new SolidBrush(Color.FromArgb(245, 250, 255)))
        {
            int hlY = carY + (int)(carH * 0.48f);
            g.FillEllipse(hlGlow, carX + 4, hlY - 6, 46, 28);
            g.FillEllipse(hlGlow, carX + carW - 50, hlY - 6, 46, 28);
            g.FillEllipse(hlCore, carX + 12, hlY, 28, 14);
            g.FillEllipse(hlCore, carX + carW - 40, hlY, 28, 14);
        }

        // 3. Crisp Embossed License Plate & Glowing AI Computer-Vision Detection Box
        int plW = Math.Min(230, (int)(w * 0.44f));
        int plH = 54;
        int plX = (w - plW) / 2;
        int plY = carY + (int)(carH * 0.64f);

        using (var plBg = new SolidBrush(Color.FromArgb(246, 248, 252)))
            g.FillRectangle(plBg, plX, plY, plW, plH);
        using (var plBd = new Pen(Color.FromArgb(24, 30, 40), 2f))
            g.DrawRectangle(plBd, plX + 2, plY + 2, plW - 4, plH - 4);

        using var fPlate = new Font("DejaVu Sans Mono", 16f, FontStyle.Bold);
        using var blk = new SolidBrush(Color.FromArgb(14, 18, 26));
        string plateTxt = eng.LastDetection.PlateText;
        var psz = g.MeasureString(plateTxt, fPlate);
        g.DrawString(plateTxt, fPlate, blk, plX + (plW - psz.Width) / 2f, plY + (plH - psz.Height) / 2f);

        // AI Bounding Box + Corner Brackets around detected plate
        int bx = plX - 10, by = plY - 8, bw = plW + 20, bh = plH + 16;
        using (var aiBox = new Pen(Color.FromArgb(16, 185, 129), 2f) { DashStyle = DashStyle.Dash })
            g.DrawRectangle(aiBox, bx, by, bw, bh);
        using (var brk = new Pen(Color.FromArgb(52, 211, 153), 3.5f))
        {
            int c = 14;
            g.DrawLine(brk, bx, by, bx + c, by); g.DrawLine(brk, bx, by, bx, by + c);
            g.DrawLine(brk, bx + bw, by, bx + bw - c, by); g.DrawLine(brk, bx + bw, by, bx + bw, by + c);
            g.DrawLine(brk, bx, by + bh, bx + c, by + bh); g.DrawLine(brk, bx, by + bh, bx, by + bh - c);
            g.DrawLine(brk, bx + bw, by + bh, bx + bw - c, by + bh); g.DrawLine(brk, bx + bw, by + bh, bx + bw, by + bh - c);
        }

        // Confidence Tag right above AI box
        using var fTag = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        string tag = $"AI OCR {eng.LastDetection.Confidence:F1}% · {eng.LastDetection.SegmentedChars}ch · {eng.LastDetection.LatencyMs:F1}ms";
        var tsz = g.MeasureString(tag, fTag);
        using (var tbg = new SolidBrush(Color.FromArgb(225, 10, 32, 24)))
            g.FillRectangle(tbg, bx, by - 22, tsz.Width + 12, 20);
        using (var tbr = new SolidBrush(Color.FromArgb(52, 211, 153)))
            g.DrawString(tag, fTag, tbr, bx + 6, by - 19);

        // 4. Parking Gate Barrier Post & Animated Arm (Left Side)
        bool open = eng.EntryBarrierOpen || eng.ExitBarrierOpen;
        int postX = 22, postY = h - 98;
        using (var pBr = new SolidBrush(Color.FromArgb(245, 158, 11)))
            g.FillRectangle(pBr, postX, postY, 26, 78);
        using (var armPen = new Pen(open ? Color.FromArgb(16, 185, 129) : Color.FromArgb(239, 68, 68), 8f) { EndCap = LineCap.Round })
        {
            if (open) g.DrawLine(armPen, postX + 14, postY + 12, postX + 42, 34);
            else g.DrawLine(armPen, postX + 14, postY + 12, w - 34, postY + 12);
        }

        // 5. Camera HUD OSD Overlay (top bar)
        using (var osdBg = new SolidBrush(Color.FromArgb(185, 6, 12, 22)))
            g.FillRectangle(osdBg, 0, 0, w, 28);
        using (var recDot = new SolidBrush(Color.FromArgb(239, 68, 68)))
            g.FillEllipse(recDot, 10, 9, 10, 10);
        using var wBr = new SolidBrush(Color.FromArgb(232, 242, 255));
        using var cBr = new SolidBrush(Color.FromArgb(56, 189, 248));
        g.DrawString($"WEBCAM-01 LIVE · {cam.Type.ToUpperInvariant()} · 1080p", fTag, wBr, 26, 7);
        string bState = open ? "BARRIER: OPEN" : "BARRIER: CLOSED";
        var bsz = g.MeasureString(bState, fTag);
        g.DrawString(bState, fTag, open ? new SolidBrush(Color.FromArgb(52, 211, 153)) : cBr, w - bsz.Width - 12, 7);

        return bmp;
    }

    public static Bitmap RenderReportChart(PlateEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(320, width);
        int h = Math.Max(180, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(14, 22, 38) : Color.FromArgb(255, 255, 255));

        Color ink = dark ? Color.FromArgb(236, 244, 255) : Color.FromArgb(14, 26, 46);
        Color muted = dark ? Color.FromArgb(140, 162, 190) : Color.FromArgb(90, 110, 136);
        using var fTitle = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);
        using var fSmall = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        // Left: Occupancy Ring
        int cx = w / 4, cy = h / 2 + 8;
        int rad = Math.Min(w / 4 - 24, h / 2 - 28);
        rad = Math.Max(42, rad);
        var rect = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
        using (var trk = new Pen(dark ? Color.FromArgb(28, 42, 66) : Color.FromArgb(218, 228, 240), 12f))
            g.DrawEllipse(trk, rect);
        float pct = (float)eng.OccupiedSlots / PlateEngine.TotalCapacity;
        using (var act = new Pen(Color.FromArgb(59, 130, 246), 12f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(act, rect, -90f, Math.Max(6f, 360f * pct));

        g.DrawString(I18n.T("Okupansi Lahan", "Lot Occupancy"), fTitle, inkBr, 14, 10);
        string occTxt = $"{eng.OccupiedSlots}/{PlateEngine.TotalCapacity}";
        var osz = g.MeasureString(occTxt, fTitle);
        g.DrawString(occTxt, fTitle, inkBr, cx - osz.Width / 2f, cy - osz.Height / 2f);

        // Right: Revenue by Vehicle Class Bars
        int bx = w / 2 + 10, bw = w - bx - 20;
        g.DrawString(I18n.T("Pendapatan per Jenis Kendaraan", "Revenue by Vehicle Class"), fTitle, inkBr, bx, 10);
        var classes = new (string Key, string Lbl, Color Col)[]
        {
            ("Car",        I18n.T("Mobil", "Car"),         Color.FromArgb(59, 130, 246)),
            ("Truck",      I18n.T("Truk", "Truck"),        Color.FromArgb(245, 158, 11)),
            ("Motorcycle", I18n.T("Motor", "Motorcycle"),  Color.FromArgb(16, 185, 129)),
        };
        long maxRev = Math.Max(10000, Math.Max(eng.RevenueByType("Car"), Math.Max(eng.RevenueByType("Truck"), eng.RevenueByType("Motorcycle"))));
        int by = 44;
        foreach (var cl in classes)
        {
            long val = eng.RevenueByType(cl.Key);
            g.DrawString($"{cl.Lbl}  ·  {PlateEngine.FormatRp(val)}", fSmall, mutBr, bx, by);
            by += 18;
            using (var bgb = new SolidBrush(dark ? Color.FromArgb(24, 36, 58) : Color.FromArgb(224, 232, 242)))
                g.FillRectangle(bgb, bx, by, bw, 14);
            int fillW = (int)Math.Max(6, bw * ((double)val / maxRev));
            using (var fb = new SolidBrush(cl.Col))
                g.FillRectangle(fb, bx, by, fillW, 14);
            by += 26;
        }

        return bmp;
    }
}
