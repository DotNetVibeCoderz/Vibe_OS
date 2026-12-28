using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using RoadBridgeInspect.Core;

namespace RoadBridgeInspect.UI;

public static class InspectArt
{
    public static Bitmap RenderCvCameraFeed(InspectEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(260, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Draw high-res road/bridge surface from CV generator
        using (var raw = eng.GenerateSurfaceSample(w, h)) g.DrawImage(raw, 0, 0, w, h);

        using var fH = new Font("Consolas", 9.5f, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var cyan = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var gold = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var red = new SolidBrush(Color.FromArgb(239, 68, 68));

        // Optional Sobel CV laser scan grid
        using (var gPen = new Pen(Color.FromArgb(eng.ShowSobelOverlay ? 72 : 28, 56, 189, 248), 1))
        {
            for (int x = 40; x < w; x += 40) g.DrawLine(gPen, x, 0, x, h);
            for (int y = 40; y < h; y += 40) g.DrawLine(gPen, 0, y, w, y);
        }

        // Draw CV Bounding Boxes scaled from 320x200 analysis space
        float sx = w / 320f, sy = h / 200f;
        foreach (var d in eng.Defects)
        {
            var r = new RectangleF(d.Box.X * sx, d.Box.Y * sy, d.Box.Width * sx, d.Box.Height * sy);
            Color col = d.Severity == "HIGH" ? Color.FromArgb(239, 68, 68) : Color.FromArgb(245, 158, 11);
            using var fill = new SolidBrush(Color.FromArgb(38, col));
            using var pen = new Pen(col, 2.4f);
            g.FillRectangle(fill, r);
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);

            string tag = $"{I18n.T(d.KindId, d.KindEn)} · {d.ConfidencePct}% ({d.AreaM2:F2}m²)";
            using var tb = new SolidBrush(Color.FromArgb(220, 10, 16, 24));
            g.FillRectangle(tb, r.X, Math.Max(28, r.Y - 20), Math.Min(w - r.X - 8, tag.Length * 7.2f + 10), 18);
            using var tf = new SolidBrush(col);
            g.DrawString(tag, fS, tf, r.X + 4, Math.Max(30, r.Y - 18));
        }

        // Top & bottom camera HUD bars
        using (var hud = new SolidBrush(Color.FromArgb(196, 8, 14, 22)))
        {
            g.FillRectangle(hud, 0, 0, w, 28);
            g.FillRectangle(hud, 0, h - 26, w, 26);
        }
        g.DrawString($"CV INSPECTOR LIVE · {eng.CurrentScene.Code} · GPS {eng.CurrentScene.Gps}", fH, cyan, 10, 6);
        g.DrawString($"SOBEL EDGE {eng.EdgeDensityPct:F1}% · DEFECTS {eng.Defects.Count} · PCI {eng.PciScore}/100 · NK {eng.BridgeNk}", fS, gold, 10, h - 20);
        return bmp;
    }

    public static Bitmap RenderPciCorridor(InspectEngine eng, int w, int h, bool dark)
    {
        var bmp = new Bitmap(Math.Max(360, w), Math.Max(240, h));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(9, 15, 24) : Color.FromArgb(244, 248, 253));

        using var fH = new Font("Consolas", 10, FontStyle.Bold);
        using var fS = new Font("Consolas", 8.5f, FontStyle.Bold);
        using var cyan = new SolidBrush(dark ? Color.FromArgb(56, 189, 248) : Color.FromArgb(2, 132, 199));
        using var ink = new SolidBrush(dark ? Color.FromArgb(215, 232, 248) : Color.FromArgb(16, 36, 58));

        int padL = 52, padT = 46, padB = 46, gw = w - padL - 28, gh = h - padT - padB;
        g.DrawString("CORRIDOR PAVEMENT CONDITION INDEX (ASTM D6433 PCI 0-100)", fH, cyan, padL, 14);

        // Threshold lines (70 Satisfactory, 55 Fair)
        using var gp = new Pen(dark ? Color.FromArgb(28, 48, 72) : Color.FromArgb(198, 214, 232), 1);
        for (int v = 0; v <= 100; v += 25)
        {
            float y = padT + gh * (1f - v / 100f);
            g.DrawLine(gp, padL, y, padL + gw, y);
            g.DrawString($"{v}", fS, ink, 16, y - 6);
        }

        (string seg, int pci)[] segs = {
            ("STA 10+000", 88), ("STA 11+200", 76), (eng.CurrentScene.Code, eng.PciScore),
            ("BRG-CILIWUNG", 59), ("TOL KM 34", 71), ("STA 15+800", 84)
        };
        int bw = gw / segs.Length - 20;
        for (int i = 0; i < segs.Length; i++)
        {
            float x = padL + i * (gw / (float)segs.Length) + 10;
            float bh = gh * (segs[i].pci / 100f);
            float y = padT + gh - bh;
            Color col = segs[i].pci >= 80 ? Color.FromArgb(16, 185, 129) : (segs[i].pci >= 60 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68));
            using var br = new SolidBrush(col);
            g.FillRectangle(br, x, y, bw, bh);
            g.DrawString($"{segs[i].pci}", fH, ink, x + bw / 2 - 10, y - 18);
            g.DrawString(segs[i].seg, fS, ink, x - 2, padT + gh + 10);
        }
        return bmp;
    }
}
