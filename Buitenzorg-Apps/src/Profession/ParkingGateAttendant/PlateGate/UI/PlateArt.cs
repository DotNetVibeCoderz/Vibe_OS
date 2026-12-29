using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Buitenzorg.Maps;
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

        var cam = PlateEngine.CameraQueue[eng.CameraPresetIdx];
        string photoRes = cam.Type switch
        {
            "Motorcycle" => "gate_moto.jpg",
            "Truck"      => "gate_truck.jpg",
            _            => "gate_car.jpg",
        };

        bool hasPhoto = MapBackdrop.DrawInto(bmp, g, typeof(PlateArt).Assembly, photoRes, 0, 0, w, h);

        int plX, plY, plW, plH;
        if (hasPhoto)
        {
            // Calibrated real license plate bounding region matching each GPT Image Flare CCTV photo
            (float rx, float ry, float rw, float rh) = cam.Type switch
            {
                "Motorcycle" => (0.365f, 0.382f, 0.112f, 0.068f),
                "Truck"      => (0.388f, 0.578f, 0.132f, 0.078f),
                _            => (0.468f, 0.502f, 0.128f, 0.080f),
            };
            plX = (int)(w * rx);
            plY = (int)(h * ry);
            plW = Math.Max(68, (int)(w * rw));
            plH = Math.Max(26, (int)(h * rh));

            // If cycling to an alternate plate of the same vehicle class (e.g., D 7720 AB), render clean plate text overlay
            bool isNativePlate = cam.Plate is "B 1842 KZR" or "F 4091 BG" or "B 9021 TRK";
            if (!isNativePlate)
            {
                using var plBg = new SolidBrush(cam.Type == "Truck" ? Color.FromArgb(245, 200, 32) : Color.FromArgb(246, 248, 252));
                g.FillRectangle(plBg, plX, plY, plW, plH);
                using var plBd = new Pen(Color.FromArgb(24, 30, 40), 1.5f);
                g.DrawRectangle(plBd, plX + 1, plY + 1, plW - 2, plH - 2);
                using var fPlSmall = new Font("DejaVu Sans Mono", Math.Max(8f, plH * 0.42f), FontStyle.Bold);
                using var blk = new SolidBrush(Color.FromArgb(14, 18, 26));
                var psz = g.MeasureString(eng.LastDetection.PlateText, fPlSmall);
                g.DrawString(eng.LastDetection.PlateText, fPlSmall, blk, plX + (plW - psz.Width) / 2f, plY + (plH - psz.Height) / 2f);
            }
        }
        else
        {
            // Fallback vector scene if embedded resource is unavailable
            using (var sky = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                dark ? Color.FromArgb(10, 18, 32) : Color.FromArgb(24, 38, 60),
                Color.FromArgb(20, 26, 36), LinearGradientMode.Vertical))
                g.FillRectangle(sky, 0, 0, w, h);
            plW = Math.Min(210, (int)(w * 0.40f)); plH = 48;
            plX = (w - plW) / 2; plY = (int)(h * 0.54f);
            using var plBg = new SolidBrush(Color.FromArgb(246, 248, 252));
            g.FillRectangle(plBg, plX, plY, plW, plH);
            using var fPlate = new Font("DejaVu Sans Mono", 15f, FontStyle.Bold);
            using var blk = new SolidBrush(Color.FromArgb(14, 18, 26));
            var psz = g.MeasureString(eng.LastDetection.PlateText, fPlate);
            g.DrawString(eng.LastDetection.PlateText, fPlate, blk, plX + (plW - psz.Width) / 2f, plY + (plH - psz.Height) / 2f);
        }

        // Subtle scan grid overlay over camera lens
        using (var gridPen = new Pen(Color.FromArgb(22, 56, 189, 248), 1f))
        {
            g.DrawLine(gridPen, w / 2, 28, w / 2, h);
            g.DrawLine(gridPen, 0, h / 2, w, h / 2);
        }

        // AI ANPR Bounding Box + Glowing Corner Brackets right around the real license plate
        int bx = plX - 7, by = plY - 6, bw = plW + 14, bh = plH + 12;
        using (var aiFill = new SolidBrush(Color.FromArgb(28, 16, 185, 129)))
            g.FillRectangle(aiFill, bx, by, bw, bh);
        using (var aiBox = new Pen(Color.FromArgb(16, 185, 129), 2f) { DashStyle = DashStyle.Dash })
            g.DrawRectangle(aiBox, bx, by, bw, bh);
        using (var brk = new Pen(Color.FromArgb(52, 211, 153), 3.2f))
        {
            int c = 11;
            g.DrawLine(brk, bx, by, bx + c, by); g.DrawLine(brk, bx, by, bx, by + c);
            g.DrawLine(brk, bx + bw, by, bx + bw - c, by); g.DrawLine(brk, bx + bw, by, bx + bw, by + c);
            g.DrawLine(brk, bx, by + bh, bx + c, by + bh); g.DrawLine(brk, bx, by + bh, bx, by + bh - c);
            g.DrawLine(brk, bx + bw, by + bh, bx + bw - c, by + bh); g.DrawLine(brk, bx + bw, by + bh, bx + bw, by + bh - c);
        }

        // Confidence Tag right above AI box
        using var fTag = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Bold);
        string tag = $"ANPR {eng.LastDetection.Confidence:F1}% · {eng.LastDetection.SegmentedChars}ch · {eng.LastDetection.LatencyMs:F1}ms";
        var tsz = g.MeasureString(tag, fTag);
        float tagX = Math.Clamp(bx - 18, 8, Math.Max(8, w - tsz.Width - 18));
        float tagY = Math.Max(32, by - 23);
        using (var tbg = new SolidBrush(Color.FromArgb(228, 8, 28, 22)))
            g.FillRectangle(tbg, tagX, tagY, tsz.Width + 12, 20);
        using (var tbr = new SolidBrush(Color.FromArgb(52, 211, 153)))
            g.DrawString(tag, fTag, tbr, tagX + 6, tagY + 3);

        // Magnified ANPR Plate Crop HUD Inset (bottom-left) for crystal-clear operator reading
        int inW = 196, inH = 62, inX = 10, inY = h - inH - 10;
        using (var inBg = new SolidBrush(Color.FromArgb(228, 8, 15, 26)))
            g.FillRectangle(inBg, inX, inY, inW, inH);
        using (var inBd = new Pen(Color.FromArgb(52, 211, 153), 1.6f))
            g.DrawRectangle(inBd, inX, inY, inW, inH);
        using var fMini = new Font("DejaVu Sans Mono", 7.5f, FontStyle.Bold);
        using var mBr = new SolidBrush(Color.FromArgb(52, 211, 153));
        g.DrawString("OCR CROP · ZOOM 3.5x", fMini, mBr, inX + 8, inY + 5);

        int cpX = inX + 10, cpY = inY + 21, cpW = inW - 20, cpH = 33;
        bool isYellow = cam.Type == "Truck";
        using (var cpBg = new SolidBrush(isYellow ? Color.FromArgb(245, 200, 32) : Color.FromArgb(246, 248, 252)))
            g.FillRectangle(cpBg, cpX, cpY, cpW, cpH);
        using (var cpBd = new Pen(Color.FromArgb(20, 26, 36), 1.5f))
            g.DrawRectangle(cpBd, cpX + 2, cpY + 2, cpW - 4, cpH - 4);
        using var fZoom = new Font("DejaVu Sans Mono", 13.5f, FontStyle.Bold);
        using var zBlk = new SolidBrush(Color.FromArgb(14, 18, 26));
        string plateTxt = eng.LastDetection.PlateText;
        var zsz = g.MeasureString(plateTxt, fZoom);
        g.DrawString(plateTxt, fZoom, zBlk, cpX + (cpW - zsz.Width) / 2f, cpY + (cpH - zsz.Height) / 2f);

        // Gate Barrier Status Pill (bottom-right)
        bool open = eng.EntryBarrierOpen || eng.ExitBarrierOpen;
        string gatePill = open ? "GATE OPEN · PASS" : "BARRIER CLOSED";
        var gsz = g.MeasureString(gatePill, fTag);
        int gpW = (int)gsz.Width + 20, gpH = 26, gpX = w - gpW - 10, gpY = h - gpH - 10;
        using (var gpBg = new SolidBrush(open ? Color.FromArgb(230, 6, 95, 70) : Color.FromArgb(225, 127, 29, 29)))
            g.FillRectangle(gpBg, gpX, gpY, gpW, gpH);
        using (var gpBd = new Pen(open ? Color.FromArgb(52, 211, 153) : Color.FromArgb(248, 113, 113), 1.5f))
            g.DrawRectangle(gpBd, gpX, gpY, gpW, gpH);
        using var gpTxt = new SolidBrush(Color.White);
        g.DrawString(gatePill, fTag, gpTxt, gpX + 10, gpY + 5);

        // Camera HUD OSD Overlay (top bar)
        using (var osdBg = new SolidBrush(Color.FromArgb(196, 6, 12, 22)))
            g.FillRectangle(osdBg, 0, 0, w, 28);
        using (var recDot = new SolidBrush(Color.FromArgb(239, 68, 68)))
            g.FillEllipse(recDot, 10, 9, 10, 10);
        using var wBr = new SolidBrush(Color.FromArgb(232, 242, 255));
        using var cBr = new SolidBrush(Color.FromArgb(56, 189, 248));
        g.DrawString($"WEBCAM-01 LIVE · {cam.Type.ToUpperInvariant()} · 1080p ANPR", fTag, wBr, 26, 7);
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
