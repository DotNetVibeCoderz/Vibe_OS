using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using TrafficLightSim.Core;

namespace TrafficLightSim.UI;

public static class TrafficArt
{
    public static Bitmap RenderIntersection(TrafficEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(14, 24, 22) : Color.FromArgb(204, 224, 206)); // urban park blocks

        int cx = w / 2, cy = h / 2;
        int roadW = 92;

        using var asphalt = new SolidBrush(dark ? Color.FromArgb(26, 32, 42) : Color.FromArgb(62, 70, 82));
        g.FillRectangle(asphalt, cx - roadW / 2, 0, roadW, h);
        g.FillRectangle(asphalt, 0, cy - roadW / 2, w, roadW);

        // Center double yellow lane dividers
        using var divPen = new Pen(Color.FromArgb(220, 245, 158, 11), 2f) { DashStyle = DashStyle.Dash };
        g.DrawLine(divPen, cx, 0, cx, cy - roadW / 2 - 14);
        g.DrawLine(divPen, cx, cy + roadW / 2 + 14, cx, h);
        g.DrawLine(divPen, 0, cy, cx - roadW / 2 - 14, cy);
        g.DrawLine(divPen, cx + roadW / 2 + 14, cy, w, cy);

        // Zebra crosswalks
        using var white = new SolidBrush(Color.FromArgb(220, 240, 245, 250));
        for (int s = -34; s <= 34; s += 14)
        {
            g.FillRectangle(white, cx + s - 3, cy - roadW / 2 - 14, 6, 12);
            g.FillRectangle(white, cx + s - 3, cy + roadW / 2 + 2, 6, 12);
            g.FillRectangle(white, cx - roadW / 2 - 14, cy + s - 3, 12, 6);
            g.FillRectangle(white, cx + roadW / 2 + 2, cy + s - 3, 12, 6);
        }

        // Draw 4 Traffic Signal Heads (vertical 3-lens housings)
        void DrawSignal(int sx, int sy, string state)
        {
            using var box = new SolidBrush(Color.FromArgb(12, 16, 22));
            g.FillRectangle(box, sx, sy, 18, 46);
            using var br = new Pen(Color.FromArgb(90, 110, 130), 1);
            g.DrawRectangle(br, sx, sy, 18, 46);
            void Lens(int idx, bool on, Color onCol)
            {
                using var b = new SolidBrush(on ? onCol : Color.FromArgb(40, 48, 56));
                g.FillEllipse(b, sx + 4, sy + 4 + idx * 14, 10, 10);
            }
            Lens(0, state == "RED", Color.FromArgb(239, 68, 68));
            Lens(1, state == "YELLOW", Color.FromArgb(245, 158, 11));
            Lens(2, state == "GREEN", Color.FromArgb(16, 185, 129));
        }
        DrawSignal(cx - roadW / 2 - 24, cy - roadW / 2 - 52, eng.NsLight);
        DrawSignal(cx + roadW / 2 + 6,  cy + roadW / 2 + 6,  eng.NsLight);
        DrawSignal(cx + roadW / 2 + 6,  cy - roadW / 2 - 52, eng.EwLight);
        DrawSignal(cx - roadW / 2 - 24, cy + roadW / 2 + 6,  eng.EwLight);

        // Draw queued vehicles on all 4 arms (Indonesian left-hand drive!)
        Color[] vehCols = { Color.FromArgb(56, 189, 248), Color.FromArgb(244, 246, 250), Color.FromArgb(245, 158, 11), Color.FromArgb(16, 185, 129) };
        void DrawQueueV(int xLane, int yStart, int dirY, int count, bool hasAmb)
        {
            int n = Math.Min(count, 6);
            for (int i = 0; i < n; i++)
            {
                bool amb = hasAmb && i == 0;
                int y = yStart + dirY * (i * 26);
                using var vb = new SolidBrush(amb ? Color.FromArgb(239, 68, 68) : vehCols[i % vehCols.Length]);
                g.FillRectangle(vb, xLane - 8, y - 10, 16, 20);
                if (amb) g.FillRectangle(white, xLane - 3, y - 3, 6, 6);
            }
        }
        void DrawQueueH(int xStart, int yLane, int dirX, int count, bool hasAmb)
        {
            int n = Math.Min(count, 7);
            for (int i = 0; i < n; i++)
            {
                bool amb = hasAmb && i == 0;
                int x = xStart + dirX * (i * 26);
                using var vb = new SolidBrush(amb ? Color.FromArgb(239, 68, 68) : vehCols[(i + 1) % vehCols.Length]);
                g.FillRectangle(vb, x - 10, yLane - 8, 20, 16);
                if (amb) g.FillRectangle(white, x - 3, yLane - 3, 6, 6);
            }
        }
        // Left-hand traffic: N->S uses East half (+22), S->N uses West half (-22), E->W uses South (+22), W->E uses North (-22)
        DrawQueueV(cx + 22, cy - roadW / 2 - 28, -1, eng.Arms[0].QueueLen, eng.Arms[0].HasAmbulance);
        DrawQueueV(cx - 22, cy + roadW / 2 + 28,  1, eng.Arms[1].QueueLen, eng.Arms[1].HasAmbulance);
        DrawQueueH(cx + roadW / 2 + 28, cy + 22,  1, eng.Arms[2].QueueLen, eng.Arms[2].HasAmbulance);
        DrawQueueH(cx - roadW / 2 - 28, cy - 22, -1, eng.Arms[3].QueueLen, eng.Arms[3].HasAmbulance);

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var red = new SolidBrush(Color.FromArgb(239, 68, 68));

        g.DrawString($"POLANTAS SMART INTERSECTION · {(eng.AdaptiveMode ? "ADAPTIVE AI" : "FIXED CYCLE")}", fH, cyan, 12, 10);
        g.DrawString($"N: Q={eng.Arms[0].QueueLen}", fS, gold, cx + 52, 16);
        g.DrawString($"S: Q={eng.Arms[1].QueueLen}", fS, gold, cx - 104, h - 24);
        g.DrawString(eng.Arms[2].HasAmbulance ? $"E: Q={eng.Arms[2].QueueLen} [AMB!]" : $"E: Q={eng.Arms[2].QueueLen}", fS, eng.Arms[2].HasAmbulance ? red : gold, w - 130, cy + 52);
        g.DrawString($"W: Q={eng.Arms[3].QueueLen}", fS, gold, 14, cy - 64);
        g.DrawString($"NS: {eng.NsLight} · EW: {eng.EwLight} · {TrafficEngine.HcmLos(eng.AverageDelaySec())}", fS, em, 12, h - 24);
        return bmp;
    }

    public static Bitmap RenderGreenWave(TrafficEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(10, 14, 20) : Color.FromArgb(244, 247, 251));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var em = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 230, 245) : Color.FromArgb(18, 32, 48));

        int padL = 78, padT = 46, padB = 40, gw = w - padL - 28, gh = h - padT - padB;
        g.DrawString($"CORRIDOR GREEN WAVE PROGRESSION (45 km/h · CYCLE {eng.CycleSec}s)", fH, cyan, padL, 14);

        string[] nodes = { "INT-4 (1.2km)", "INT-3 (0.8km)", "INT-2 (0.4km)", "INT-1 (0.0km)" };
        double totalT = eng.CycleSec * 2.0;

        // Green wave diagonal band
        var band = new[] {
            new PointF(padL + (float)(gw * 0.05), padT + gh),
            new PointF(padL + (float)(gw * (0.05 + eng.NsGreenSec / totalT)), padT + gh),
            new PointF(padL + (float)(gw * Math.Min(0.98, 0.35 + eng.NsGreenSec / totalT)), padT),
            new PointF(padL + (float)(gw * 0.35), padT)
        };
        using (var bb = new SolidBrush(Color.FromArgb(46, 16, 185, 129))) g.FillPolygon(bb, band);
        using (var bp = new Pen(Color.FromArgb(16, 185, 129), 2f) { DashStyle = DashStyle.Dash }) g.DrawPolygon(bp, band);

        for (int i = 0; i < 4; i++)
        {
            float y = padT + gh * i / 3f;
            g.DrawString(nodes[i], fS, ink, 8, y - 6);
            double offset = (3 - i) * 14.0;
            for (double t = 0; t < totalT; t += 2.0)
            {
                double phaseT = (t - offset + eng.CycleSec * 4) % eng.CycleSec;
                Color col = phaseT < eng.NsGreenSec ? Color.FromArgb(16, 185, 129) : Color.FromArgb(239, 68, 68);
                float x1 = padL + (float)(gw * t / totalT);
                float x2 = padL + (float)(gw * Math.Min(totalT, t + 2.0) / totalT);
                using var lp = new Pen(col, 8f);
                g.DrawLine(lp, x1, y, x2, y);
            }
        }
        g.DrawString($"OPTIMAL OFFSET 14s/400m · AVG DELAY {eng.AverageDelaySec():F1}s · {TrafficEngine.HcmLos(eng.AverageDelaySec())}", fS, em, padL, h - 24);
        return bmp;
    }
}
