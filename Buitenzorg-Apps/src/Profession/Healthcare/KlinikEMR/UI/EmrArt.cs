using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using KlinikEMR.Core;

namespace KlinikEMR.UI;

public static class EmrArt
{
    public static Bitmap RenderVitalsTrend(EmrEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 20, 22) : Color.FromArgb(244, 249, 248));

        var p = eng.Current;
        var visits = p.Visits;
        using var titleF = new Font("DejaVu Sans Mono", 10f, FontStyle.Bold);
        using var smallF = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Regular);
        using var ink = new SolidBrush(dark ? Color.FromArgb(230, 246, 243) : Color.FromArgb(16, 36, 34));
        using var muted = new SolidBrush(dark ? Color.FromArgb(130, 170, 166) : Color.FromArgb(88, 114, 110));
        using var gridP = new Pen(dark ? Color.FromArgb(26, 52, 56) : Color.FromArgb(210, 226, 224), 1f);

        int padL = 56, padR = 26;
        int topH = (h - 76) / 2;
        int c1Top = 40, c1Bot = c1Top + topH;
        int c2Top = c1Bot + 42, c2Bot = h - 32;
        int cw = w - padL - padR;

        // Chart 1: Blood Pressure (Systolic & Diastolic)
        using var accB = new SolidBrush(Color.FromArgb(16, 185, 129));
        g.DrawString(I18n.T($"TREN TEKANAN DARAH (mmHg) — {p.Name} ({p.RmNo})", $"BLOOD PRESSURE TREND (mmHg) — {p.Name} ({p.RmNo})"), titleF, accB, padL, 14);
        for (int bp = 60; bp <= 180; bp += 30)
        {
            float gy = c1Bot - (bp - 50) / 140f * (c1Bot - c1Top);
            g.DrawLine(gridP, padL, gy, padL + cw, gy);
            g.DrawString($"{bp}", smallF, muted, 14, gy - 6);
        }
        // Hypertension 140 threshold dashed
        float y140 = c1Bot - (140 - 50) / 140f * (c1Bot - c1Top);
        using (var warnP = new Pen(Color.FromArgb(180, 239, 68, 68), 1.3f) { DashStyle = DashStyle.Dash })
            g.DrawLine(warnP, padL, y140, padL + cw, y140);
        using (var rb = new SolidBrush(Color.FromArgb(239, 68, 68)))
            g.DrawString("HTN >=140", smallF, rb, padL + cw - 74, y140 - 14);

        var sysPts = new PointF[visits.Count];
        var diaPts = new PointF[visits.Count];
        for (int i = 0; i < visits.Count; i++)
        {
            float px = padL + (visits.Count > 1 ? i * cw / (float)(visits.Count - 1) : cw * 0.5f);
            sysPts[i] = new PointF(px, c1Bot - (Math.Clamp(visits[i].Sys, 50, 190) - 50) / 140f * (c1Bot - c1Top));
            diaPts[i] = new PointF(px, c1Bot - (Math.Clamp(visits[i].Dia, 50, 190) - 50) / 140f * (c1Bot - c1Top));
            g.DrawString(visits[i].Date, smallF, muted, px - 12, c1Bot + 5);
        }
        if (visits.Count >= 2)
        {
            using var sysP = new Pen(Color.FromArgb(245, 158, 11), 2.8f);
            using var diaP = new Pen(Color.FromArgb(56, 189, 248), 2.5f);
            g.DrawLines(sysP, sysPts);
            g.DrawLines(diaP, diaPts);
        }
        for (int i = 0; i < visits.Count; i++)
        {
            using var sb1 = new SolidBrush(Color.FromArgb(245, 158, 11));
            using var sb2 = new SolidBrush(Color.FromArgb(56, 189, 248));
            g.FillEllipse(sb1, sysPts[i].X - 4, sysPts[i].Y - 4, 8, 8);
            g.FillEllipse(sb2, diaPts[i].X - 4, diaPts[i].Y - 4, 8, 8);
            g.DrawString($"{visits[i].Sys}/{visits[i].Dia}", smallF, ink, sysPts[i].X - 18, sysPts[i].Y - 16);
        }

        // Chart 2: Temperature & Heart Rate
        using var cyB = new SolidBrush(Color.FromArgb(56, 189, 248));
        g.DrawString(I18n.T("TREN SUHU TUBUH (°C) & NADI (bpm) · SpO2", "BODY TEMPERATURE (°C) & HEART RATE (bpm) · SpO2"), titleF, cyB, padL, c2Top - 22);
        for (double tc = 36.0; tc <= 40.0; tc += 1.0)
        {
            float gy = c2Bot - (float)((tc - 35.5) / 4.5) * (c2Bot - c2Top);
            g.DrawLine(gridP, padL, gy, padL + cw, gy);
            g.DrawString($"{tc:F1}°", smallF, muted, 12, gy - 6);
        }
        var tPts = new PointF[visits.Count];
        for (int i = 0; i < visits.Count; i++)
        {
            float px = padL + (visits.Count > 1 ? i * cw / (float)(visits.Count - 1) : cw * 0.5f);
            tPts[i] = new PointF(px, c2Bot - (float)((Math.Clamp(visits[i].TempC, 35.5, 40.0) - 35.5) / 4.5) * (c2Bot - c2Top));
            g.DrawString(visits[i].Date, smallF, muted, px - 12, c2Bot + 5);
        }
        if (visits.Count >= 2)
        {
            using var tp = new Pen(Color.FromArgb(16, 185, 129), 2.8f);
            g.DrawLines(tp, tPts);
        }
        for (int i = 0; i < visits.Count; i++)
        {
            bool fever = visits[i].TempC >= 37.8;
            using var b = new SolidBrush(fever ? Color.FromArgb(239, 68, 68) : Color.FromArgb(16, 185, 129));
            g.FillEllipse(b, tPts[i].X - 4, tPts[i].Y - 4, 8, 8);
            g.DrawString($"{visits[i].TempC:F1}° ({visits[i].Hr}bpm)", smallF, ink, tPts[i].X - 32, tPts[i].Y - 16);
        }
        return bmp;
    }
}
