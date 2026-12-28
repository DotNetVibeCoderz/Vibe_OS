using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using EcgVitalMonitor.Core;

namespace EcgVitalMonitor.UI;

public static class EcgArt
{
    public static Bitmap RenderIcuMonitor(EcgEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(6, 11, 15) : Color.FromArgb(245, 249, 252));

        using var gridThin = new Pen(dark ? Color.FromArgb(16, 30, 38) : Color.FromArgb(224, 234, 240), 1f);
        using var gridMajor = new Pen(dark ? Color.FromArgb(24, 48, 58) : Color.FromArgb(196, 214, 224), 1f);
        for (int gx = 0; gx < w; gx += 18) g.DrawLine((gx / 18) % 5 == 0 ? gridMajor : gridThin, gx, 0, gx, h);
        for (int gy = 0; gy < h; gy += 18) g.DrawLine((gy / 18) % 5 == 0 ? gridMajor : gridThin, 0, gy, w, gy);

        using var fTitle = new Font("DejaVu Sans Mono", 9.5f, FontStyle.Bold);
        using var fSmall = new Font("DejaVu Sans Mono", 8f, FontStyle.Regular);

        int laneH = (h - 32) / 3;
        int samples = Math.Max(180, w - 32);
        double spanSec = 4.2;

        // Lane 1: ECG Lead II (Neon Green)
        int y1 = 16 + laneH / 2 + 8;
        using (var br = new SolidBrush(Color.FromArgb(34, 197, 94)))
            g.DrawString($"II · 25 mm/s · 10 mm/mV · {eng.Current.Code} ({eng.Current.HrBpm} bpm)", fTitle, br, 14, 10);
        var pts1 = new PointF[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = eng.PhaseSec + (i / (double)samples) * spanSec;
            float px = 14 + i * (w - 28f) / samples;
            float py = y1 - (float)(eng.SampleEcgMv(t, 1) * (laneH * 0.36));
            pts1[i] = new PointF(px, Math.Clamp(py, 22, 16 + laneH - 6));
        }
        using (var glow = new Pen(Color.FromArgb(65, 34, 197, 94), 5f)) g.DrawLines(glow, pts1);
        using (var pen1 = new Pen(Color.FromArgb(34, 197, 94), 2.2f)) g.DrawLines(pen1, pts1);

        // Lane 2: SpO2 Plethysmograph (Cyan)
        int y2Top = 16 + laneH + 6;
        int y2Base = y2Top + laneH - 22;
        using (var br = new SolidBrush(Color.FromArgb(56, 189, 248)))
            g.DrawString($"PLETH · SpO2 {eng.Current.Spo2}% · PERFUSION OK", fTitle, br, 14, y2Top + 2);
        var pts2 = new PointF[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = eng.PhaseSec + (i / (double)samples) * spanSec;
            float px = 14 + i * (w - 28f) / samples;
            float py = y2Base - (float)(eng.SamplePleth(t) * (laneH * 0.56));
            pts2[i] = new PointF(px, py);
        }
        using (var pen2 = new Pen(Color.FromArgb(56, 189, 248), 2.2f)) g.DrawLines(pen2, pts2);

        // Lane 3: Capnography EtCO2 (Amber Gold)
        int y3Top = 16 + laneH * 2 + 12;
        int y3Base = h - 18;
        using (var br = new SolidBrush(Color.FromArgb(245, 158, 11)))
            g.DrawString($"CO2 · EtCO2 {eng.Current.EtCo2} mmHg · RR {eng.Current.RespRate} /min", fTitle, br, 14, y3Top + 2);
        var pts3 = new PointF[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = eng.PhaseSec + (i / (double)samples) * (spanSec * 2.2);
            float px = 14 + i * (w - 28f) / samples;
            float py = y3Base - (float)(eng.SampleEtCo2(t) * (laneH * 0.52));
            pts3[i] = new PointF(px, py);
        }
        using (var pen3 = new Pen(Color.FromArgb(245, 158, 11), 2.1f)) g.DrawLines(pen3, pts3);

        // Sweep bar indicator
        using var swP = new Pen(dark ? Color.FromArgb(90, 255, 255, 255) : Color.FromArgb(80, 0, 0, 0), 1.2f) { DashStyle = DashStyle.Dash };
        g.DrawLine(swP, w - 26, 8, w - 26, h - 8);
        return bmp;
    }

    public static Bitmap RenderMultiLead(EcgEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 13, 18) : Color.FromArgb(254, 246, 246));

        using var pinkThin = new Pen(dark ? Color.FromArgb(24, 34, 44) : Color.FromArgb(246, 206, 206), 1f);
        using var pinkMaj = new Pen(dark ? Color.FromArgb(36, 52, 66) : Color.FromArgb(232, 166, 166), 1f);
        for (int gx = 0; gx < w; gx += 14) g.DrawLine((gx / 14) % 5 == 0 ? pinkMaj : pinkThin, gx, 0, gx, h);
        for (int gy = 0; gy < h; gy += 14) g.DrawLine((gy / 14) % 5 == 0 ? pinkMaj : pinkThin, 0, gy, w, gy);

        string[] leads = { "Lead I", "Lead II", "Lead III", "V1 (Precordial)" };
        using var f = new Font("DejaVu Sans Mono", 9.5f, FontStyle.Bold);
        using var ink = new SolidBrush(dark ? Color.FromArgb(34, 197, 94) : Color.FromArgb(15, 23, 42));
        using var pen = new Pen(dark ? Color.FromArgb(34, 197, 94) : Color.FromArgb(15, 23, 42), 2.0f);

        int band = (h - 24) / 4;
        int samples = Math.Max(180, w - 40);
        for (int l = 0; l < 4; l++)
        {
            int cy = 20 + l * band + band / 2;
            g.DrawString($"{leads[l]} · PR {eng.Current.PrMs}ms · QRS {eng.Current.QrsMs}ms · QTc {eng.Current.QtcMs}ms", f, ink, 16, 12 + l * band);
            var pts = new PointF[samples];
            for (int i = 0; i < samples; i++)
            {
                double t = eng.PhaseSec + i / (double)samples * 3.8;
                pts[i] = new PointF(16 + i * (w - 32f) / samples, cy - (float)(eng.SampleEcgMv(t, l) * (band * 0.34)));
            }
            g.DrawLines(pen, pts);
        }
        return bmp;
    }
}
