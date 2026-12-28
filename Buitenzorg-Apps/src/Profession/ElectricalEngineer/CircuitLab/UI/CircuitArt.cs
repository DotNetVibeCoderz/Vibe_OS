using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using CircuitLab.Core;

namespace CircuitLab.UI;

public static class CircuitArt
{
    public static Bitmap RenderSchematicAndScope(CircuitEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 14, 25) : Color.FromArgb(245, 248, 253));

        using var fTitle = new Font("DejaVu Sans Mono", 9.5f, FontStyle.Bold);
        using var fSmall = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Regular);
        using var ink = new SolidBrush(dark ? Color.FromArgb(232, 242, 255) : Color.FromArgb(14, 28, 48));
        using var muted = new SolidBrush(dark ? Color.FromArgb(128, 160, 200) : Color.FromArgb(90, 112, 142));
        using var amber = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var cyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var green = new SolidBrush(Color.FromArgb(16, 185, 129));
        using var wireP = new Pen(dark ? Color.FromArgb(170, 204, 240) : Color.FromArgb(30, 58, 95), 2.2f);

        if (eng.Mode == 2)
        {
            RenderDigitalLab(g, eng, w, h, dark, fTitle, fSmall, ink, cyan, amber, green, muted);
            return bmp;
        }

        // Top 44%: Analog Schematic
        int schH = (int)(h * 0.44);
        using (var gridP = new Pen(dark ? Color.FromArgb(18, 30, 50) : Color.FromArgb(224, 232, 244), 1f))
        {
            for (int gx = 0; gx < w; gx += 22) g.DrawLine(gridP, gx, 0, gx, schH);
            for (int gy = 0; gy < schH; gy += 22) g.DrawLine(gridP, 0, gy, w, gy);
        }
        g.DrawString(eng.Mode == 0
            ? $"SCHEMATIC: RC LOW-PASS FILTER (R={eng.ResistanceOhm:F0}Ω · C={eng.CapacitanceNf:F0}nF · fc={eng.CutoffHz():F0}Hz)"
            : $"SCHEMATIC: 1N4007 HALF-WAVE RECTIFIER + SMOOTHING CAP (RL={eng.ResistanceOhm:F0}Ω · C={eng.CapacitanceNf:F0}nF)",
            fTitle, amber, 16, 10);

        int yTop = 58, yBot = schH - 26;
        int xSrc = 96, xMid1 = 210, xMid2 = 340, xCap = 420, xOut = 520;

        // Wires
        g.DrawLine(wireP, xSrc, yTop, xMid1, yTop);
        g.DrawLine(wireP, xMid2, yTop, xOut, yTop);
        g.DrawLine(wireP, xSrc, yBot, xOut, yBot);
        g.DrawLine(wireP, xSrc, yTop, xSrc, yTop + 18);
        g.DrawLine(wireP, xSrc, yBot - 18, xSrc, yBot);

        // AC Source circle
        int cy = (yTop + yBot) / 2;
        using (var srcP = new Pen(Color.FromArgb(56, 189, 248), 2.4f))
            g.DrawEllipse(srcP, xSrc - 22, cy - 22, 44, 44);
        g.DrawString("~", fTitle, cyan, xSrc - 5, cy - 8);
        g.DrawString($"Vin\n{eng.VinPeakV:F0}Vpk\n{eng.FreqHz:F0}Hz", fSmall, cyan, 18, cy - 22);

        if (eng.Mode == 0)
        {
            // Zigzag resistor R1
            using var resP = new Pen(Color.FromArgb(245, 158, 11), 2.4f);
            var pts = new PointF[9];
            pts[0] = new PointF(xMid1, yTop);
            for (int k = 1; k <= 7; k++)
                pts[k] = new PointF(xMid1 + k * (xMid2 - xMid1) / 8f, yTop + (k % 2 == 1 ? -11 : 11));
            pts[8] = new PointF(xMid2, yTop);
            g.DrawLines(resP, pts);
            g.DrawString($"R1 = {eng.ResistanceOhm:F0} Ω", fSmall, amber, xMid1 + 26, yTop - 28);
        }
        else
        {
            // Silicon Diode D1 symbol
            int dx = (xMid1 + xMid2) / 2;
            g.DrawLine(wireP, xMid1, yTop, dx - 14, yTop);
            g.DrawLine(wireP, dx + 14, yTop, xMid2, yTop);
            using var dioB = new SolidBrush(Color.FromArgb(245, 158, 11));
            using var dioP = new Pen(Color.FromArgb(245, 158, 11), 2.6f);
            g.FillPolygon(dioB, new[] { new PointF(dx - 14, yTop - 12), new PointF(dx - 14, yTop + 12), new PointF(dx + 12, yTop) });
            g.DrawLine(dioP, dx + 13, yTop - 13, dx + 13, yTop + 13);
            g.DrawString("D1 1N4007 (Vf=0.7V)", fSmall, amber, xMid1 + 6, yTop - 28);
        }

        // Shunt Capacitor C1
        g.DrawLine(wireP, xCap, yTop, xCap, cy - 7);
        g.DrawLine(wireP, xCap, cy + 7, xCap, yBot);
        using (var capP = new Pen(Color.FromArgb(16, 185, 129), 3f))
        {
            g.DrawLine(capP, xCap - 16, cy - 7, xCap + 16, cy - 7);
            g.DrawLine(capP, xCap - 16, cy + 7, xCap + 16, cy + 7);
        }
        g.DrawString($"C1\n{eng.CapacitanceNf:F0}nF", fSmall, green, xCap + 22, cy - 14);

        // Probe dots CH1 & CH2
        g.FillEllipse(cyan, xMid1 - 18, yTop - 5, 10, 10);
        g.DrawString("CH1", fSmall, cyan, xMid1 - 24, yTop + 8);
        g.FillEllipse(amber, xOut - 5, yTop - 5, 10, 10);
        g.DrawString("CH2 (Vout)", fSmall, amber, xOut + 10, yTop - 7);

        // GND symbol
        g.DrawLine(wireP, xCap, yBot, xCap, yBot + 8);
        g.DrawLine(wireP, xCap - 12, yBot + 8, xCap + 12, yBot + 8);
        g.DrawLine(wireP, xCap - 7, yBot + 13, xCap + 7, yBot + 13);

        // Bottom 56%: 2-Channel Virtual Oscilloscope
        int scTop = schH + 6, scH = h - scTop - 8;
        using (var scBg = new SolidBrush(dark ? Color.FromArgb(5, 10, 18) : Color.FromArgb(236, 242, 250)))
            g.FillRectangle(scBg, 10, scTop, w - 20, scH);
        using (var gr = new Pen(dark ? Color.FromArgb(20, 38, 60) : Color.FromArgb(204, 218, 236), 1f))
        {
            for (int i = 0; i <= 10; i++) g.DrawLine(gr, 10 + i * (w - 20) / 10f, scTop, 10 + i * (w - 20) / 10f, scTop + scH);
            for (int j = 0; j <= 4; j++) g.DrawLine(gr, 10, scTop + j * scH / 4f, w - 10, scTop + j * scH / 4f);
        }
        g.DrawString("OSCILLOSCOPE 2-CH · CH1 Vin (Cyan) · CH2 Vout (Amber) · 5V/div", fTitle, cyan, 18, scTop + 8);

        int samples = 220;
        var pIn = new PointF[samples];
        var pOut = new PointF[samples];
        float midY = scTop + scH * 0.54f;
        float vScale = scH * 0.34f / (float)Math.Max(1.0, eng.VinPeakV);
        for (int i = 0; i < samples; i++)
        {
            double cyc = i / (double)(samples - 1) * 3.0;
            var (vi, vo) = eng.SampleWave(cyc);
            float px = 14 + i * (w - 28f) / (samples - 1);
            pIn[i] = new PointF(px, midY - (float)vi * vScale);
            pOut[i] = new PointF(px, midY - (float)vo * vScale);
        }
        using (var ch1P = new Pen(Color.FromArgb(56, 189, 248), 2.2f)) g.DrawLines(ch1P, pIn);
        using (var ch2P = new Pen(Color.FromArgb(245, 158, 11), 2.6f)) g.DrawLines(ch2P, pOut);
        return bmp;
    }

    static void RenderDigitalLab(Graphics g, CircuitEngine eng, int w, int h, bool dark, Font fTitle, Font fSmall, Brush ink, Brush cyan, Brush amber, Brush green, Brush muted)
    {
        g.DrawString($"DIGITAL LOGIC LAB · HALF-ADDER + NAND GATE (A={(eng.LogicA ? 1 : 0)}, B={(eng.LogicB ? 1 : 0)})", fTitle, amber, 16, 14);
        Color hi = Color.FromArgb(56, 189, 248), lo = dark ? Color.FromArgb(62, 82, 108) : Color.FromArgb(148, 163, 184);
        using var pA = new Pen(eng.LogicA ? hi : lo, 3f);
        using var pB = new Pen(eng.LogicB ? hi : lo, 3f);

        int xIn = 58, xGate = 240, xOut = 470;
        int yA = 96, yB = 196;
        // Input nodes
        using (var bA = new SolidBrush(eng.LogicA ? hi : lo)) g.FillEllipse(bA, xIn - 16, yA - 16, 32, 32);
        using (var bB = new SolidBrush(eng.LogicB ? hi : lo)) g.FillEllipse(bB, xIn - 16, yB - 16, 32, 32);
        g.DrawString($"A={(eng.LogicA ? 1 : 0)}", fTitle, ink, xIn - 14, yA - 36);
        g.DrawString($"B={(eng.LogicB ? 1 : 0)}", fTitle, ink, xIn - 14, yB + 22);

        // Gates: XOR (SUM), AND (CARRY), NAND
        (string Name, int Y, bool OutVal, string OutLbl)[] gates =
        {
            ("XOR",  82,  eng.OutXorSum,   "SUM"),
            ("AND",  166, eng.OutAndCarry, "CARRY"),
            ("NAND", 250, eng.OutNand,     "Y_NAND"),
        };

        foreach (var gt in gates)
        {
            g.DrawLine(pA, xIn + 16, yA, xGate - 44, yA);
            g.DrawLine(pA, xGate - 44, yA, xGate - 44, gt.Y - 10);
            g.DrawLine(pA, xGate - 44, gt.Y - 10, xGate, gt.Y - 10);

            g.DrawLine(pB, xIn + 16, yB, xGate - 26, yB);
            g.DrawLine(pB, xGate - 26, yB, xGate - 26, gt.Y + 10);
            g.DrawLine(pB, xGate - 26, gt.Y + 10, xGate, gt.Y + 10);

            using var gBg = new SolidBrush(dark ? Color.FromArgb(20, 34, 58) : Color.FromArgb(228, 236, 248));
            using var gBd = new Pen(gt.OutVal ? Color.FromArgb(16, 185, 129) : Color.FromArgb(100, 120, 150), 2f);
            g.FillRectangle(gBg, xGate, gt.Y - 24, 92, 48);
            g.DrawRectangle(gBd, xGate, gt.Y - 24, 92, 48);
            g.DrawString(gt.Name, fTitle, ink, xGate + 24, gt.Y - 7);

            using var pOut = new Pen(gt.OutVal ? Color.FromArgb(16, 185, 129) : lo, 3f);
            g.DrawLine(pOut, xGate + 92, gt.Y, xOut - 14, gt.Y);
            using var ledB = new SolidBrush(gt.OutVal ? Color.FromArgb(16, 185, 129) : lo);
            g.FillEllipse(ledB, xOut - 14, gt.Y - 14, 28, 28);
            g.DrawString($"{gt.OutLbl} = {(gt.OutVal ? 1 : 0)}", fTitle, gt.OutVal ? green : muted, xOut + 22, gt.Y - 7);
        }

        // Bottom Truth Table
        int ty = 312;
        g.DrawString("TRUTH TABLE:   A   B   |  SUM (XOR)   CARRY (AND)   NAND", fSmall, amber, 36, ty); ty += 22;
        for (int a = 0; a <= 1; a++)
        for (int b = 0; b <= 1; b++)
        {
            bool cur = (a == 1) == eng.LogicA && (b == 1) == eng.LogicB;
            if (cur)
            {
                using var hl = new SolidBrush(dark ? Color.FromArgb(28, 52, 82) : Color.FromArgb(220, 236, 252));
                g.FillRectangle(hl, 30, ty - 2, w - 60, 20);
            }
            string row = $"               {a}   {b}   |      {a ^ b}            {a & b}           {1 - (a & b)}    {(cur ? "<-- ACTIVE" : "")}";
            g.DrawString(row, fSmall, cur ? cyan : ink, 36, ty);
            ty += 22;
        }
    }

    public static Bitmap RenderBodePlot(CircuitEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(320, w), Math.Max(220, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(8, 14, 25) : Color.FromArgb(245, 248, 253));

        using var fTitle = new Font("DejaVu Sans Mono", 10f, FontStyle.Bold);
        using var fSmall = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Regular);
        using var amber = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var cyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var muted = new SolidBrush(dark ? Color.FromArgb(128, 160, 200) : Color.FromArgb(90, 112, 142));
        using var gridP = new Pen(dark ? Color.FromArgb(24, 42, 68) : Color.FromArgb(212, 224, 240), 1f);

        int padL = 56, padR = 26, cw = w - padL - padR;
        int mTop = 44, mBot = h / 2 - 14;
        int pTop = h / 2 + 28, pBot = h - 32;

        double fc = eng.CutoffHz();
        g.DrawString($"BODE MAGNITUDE |H(jω)| dB  (fc = {fc:F1} Hz · -3 dB @ fc)", fTitle, amber, padL, 14);
        for (int db = -40; db <= 0; db += 10)
        {
            float gy = mBot - (db + 40) / 40f * (mBot - mTop);
            g.DrawLine(gridP, padL, gy, padL + cw, gy);
            g.DrawString($"{db}dB", fSmall, muted, 10, gy - 6);
        }
        // Decades 10Hz .. 100kHz (log10: 1..5)
        for (int dec = 1; dec <= 5; dec++)
        {
            float gx = padL + (dec - 1) / 4f * cw;
            g.DrawLine(gridP, gx, mTop, gx, mBot);
            g.DrawLine(gridP, gx, pTop, gx, pBot);
            string lbl = dec == 1 ? "10Hz" : (dec == 2 ? "100Hz" : (dec == 3 ? "1kHz" : (dec == 4 ? "10kHz" : "100kHz")));
            g.DrawString(lbl, fSmall, muted, gx - 16, pBot + 6);
        }

        // Cutoff vertical dashed line
        float xFc = padL + (float)((Math.Log10(Math.Clamp(fc, 10, 100000)) - 1.0) / 4.0) * cw;
        using (var fcP = new Pen(Color.FromArgb(16, 185, 129), 1.6f) { DashStyle = DashStyle.Dash })
        {
            g.DrawLine(fcP, xFc, mTop, xFc, mBot);
            g.DrawLine(fcP, xFc, pTop, xFc, pBot);
        }

        g.DrawString("BODE PHASE ∠H(jω) (deg · -45° @ fc)", fTitle, cyan, padL, pTop - 22);
        for (int deg = -90; deg <= 0; deg += 30)
        {
            float gy = pBot - (deg + 90) / 90f * (pBot - pTop);
            g.DrawLine(gridP, padL, gy, padL + cw, gy);
            g.DrawString($"{deg}°", fSmall, muted, 14, gy - 6);
        }

        int n = 160;
        var magPts = new PointF[n];
        var phPts = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            double lg = 1.0 + i / (double)(n - 1) * 4.0;
            double f = Math.Pow(10.0, lg);
            float px = padL + i * cw / (float)(n - 1);
            double db = Math.Clamp(eng.RcGainDb(f), -40.0, 0.0);
            double ph = Math.Clamp(eng.RcPhaseDeg(f), -90.0, 0.0);
            magPts[i] = new PointF(px, mBot - (float)((db + 40.0) / 40.0) * (mBot - mTop));
            phPts[i] = new PointF(px, pBot - (float)((ph + 90.0) / 90.0) * (pBot - pTop));
        }
        using (var mp = new Pen(Color.FromArgb(245, 158, 11), 2.8f)) g.DrawLines(mp, magPts);
        using (var pp = new Pen(Color.FromArgb(56, 189, 248), 2.6f)) g.DrawLines(pp, phPts);
        return bmp;
    }
}
