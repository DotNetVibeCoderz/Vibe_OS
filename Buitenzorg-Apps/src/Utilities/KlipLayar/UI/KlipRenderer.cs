using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using KlipLayar.Core;

namespace KlipLayar.UI;

public static class KlipRenderer
{
    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap RenderComposite(KlipDocument doc, int w, int h, MarkupItem preview = null)
    {
        if (w < 80 || h < 60) return null;
        var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawMockCaptureScene(g, doc.SceneIndex, w, h);

            foreach (var it in doc.Items)
                DrawMarkup(g, it, w, h);

            if (preview != null)
                DrawMarkup(g, preview, w, h);

            // Subtle viewfinder corner brackets
            using var vf = new Pen(Color.FromArgb(110, 255, 255, 255), 1.5f);
            int m = 8, len = 14;
            g.DrawLine(vf, m, m, m + len, m); g.DrawLine(vf, m, m, m, m + len);
            g.DrawLine(vf, w - m, m, w - m - len, m); g.DrawLine(vf, w - m, m, w - m, m + len);
            g.DrawLine(vf, m, h - m, m + len, h - m); g.DrawLine(vf, m, h - m, m, h - m - len);
            g.DrawLine(vf, w - m, h - m, w - m - len, h - m); g.DrawLine(vf, w - m, h - m, w - m, h - m - len);
        }
        return bmp;
    }

    public static string ExportPng(KlipDocument doc, string dir, int w = 960, int h = 580)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "KLIP_SHOT.PNG");
        using var bmp = RenderComposite(doc, w, h);
        bmp.Save(path, ImageFormat.Png);
        return path;
    }

    private static void DrawMockCaptureScene(Graphics g, int scene, int w, int h)
    {
        if (scene == 0)
        {
            // Dark Buitenzorg OS Terminal + Kernel Metrics screenshot mockup
            g.Clear(Rgb(0x091017));
            using var topBar = new SolidBrush(Rgb(0x13202E));
            g.FillRectangle(topBar, 0, 0, w, 34);
            // Window dots
            using var d1 = new SolidBrush(Rgb(0xF43F5E));
            using var d2 = new SolidBrush(Rgb(0xF59E0B));
            using var d3 = new SolidBrush(Rgb(0x10B981));
            g.FillEllipse(d1, 14, 11, 11, 11);
            g.FillEllipse(d2, 31, 11, 11, 11);
            g.FillEllipse(d3, 48, 11, 11, 11);

            // Stylized code/terminal line bars (crisp geometric UI screenshot)
            float[] lineWidths = { 0.42f, 0.56f, 0.34f, 0.50f, 0.46f, 0.38f, 0.66f, 0.44f, 0.72f, 0.52f };
            int[] lineCols = { 0x2DD4BF, 0x94A3B8, 0x38BDF8, 0xCBD5E1, 0x10B981, 0x10B981, 0x64748B, 0xF59E0B, 0xF43F5E, 0x94A3B8 };
            for (int i = 0; i < lineWidths.Length; i++)
            {
                float ly = h * (0.14f + i * 0.075f);
                using var pb = new SolidBrush(Rgb(0x1E293B));
                g.FillRectangle(pb, w * 0.04f, ly, w * 0.03f, 8);
                using var lb = new SolidBrush(Rgb(lineCols[i], 205));
                g.FillRectangle(lb, w * 0.09f, ly, w * lineWidths[i], 9);
            }
            // Mini right-side CPU sparkline panel
            using var card = new SolidBrush(Rgb(0x111C28));
            using var rim = new Pen(Rgb(0x263B52), 1.5f);
            float cx = w * 0.64f, cy = h * 0.14f, cw = w * 0.31f, ch = h * 0.48f;
            g.FillRectangle(card, cx, cy, cw, ch);
            g.DrawRectangle(rim, cx, cy, cw, ch);
            // Sparkline bars
            float[] bars = { 0.35f, 0.52f, 0.48f, 0.74f, 0.62f, 0.85f, 0.69f, 0.58f };
            float bw = (cw - 36) / bars.Length;
            for (int i = 0; i < bars.Length; i++)
            {
                float bh = (ch - 48) * bars[i];
                using var bb = new SolidBrush(Rgb(i == 5 ? 0xF43F5E : 0x14B8A6));
                g.FillRectangle(bb, cx + 18 + i * bw, cy + ch - 20 - bh, bw - 6, bh);
            }
        }
        else if (scene == 1)
        {
            // Dashboard UI Audit capture mockup
            g.Clear(Rgb(0x0E1422));
            using var hdr = new SolidBrush(Rgb(0x172136));
            g.FillRectangle(hdr, 0, 0, w, 40);
            // 3 KPI cards
            int[] kCols = { 0x38BDF8, 0x10B981, 0xA855F7 };
            for (int i = 0; i < 3; i++)
            {
                float kx = w * (0.07f + i * 0.30f), ky = h * 0.18f, kw = w * 0.26f, kh = h * 0.18f;
                using var kb = new SolidBrush(Rgb(0x162034));
                using var kp = new Pen(Rgb(kCols[i], 140), 1.5f);
                g.FillRectangle(kb, kx, ky, kw, kh);
                g.DrawRectangle(kp, kx, ky, kw, kh);
                using var ab = new SolidBrush(Rgb(kCols[i]));
                g.FillRectangle(ab, kx + 14, ky + 16, kw * 0.45f, 10);
                using var sb = new SolidBrush(Rgb(0xCBD5E1));
                g.FillRectangle(sb, kx + 14, ky + 36, kw * 0.68f, 14);
            }
            // Chart + Donut panel bottom
            using var p1 = new SolidBrush(Rgb(0x162034));
            g.FillRectangle(p1, w * 0.07f, h * 0.44f, w * 0.42f, h * 0.42f);
            g.FillRectangle(p1, w * 0.53f, h * 0.44f, w * 0.38f, h * 0.42f);
            // Donut in right panel
            float dcx = w * 0.72f, dcy = h * 0.65f, dr = Math.Min(w, h) * 0.12f;
            using var dp1 = new Pen(Rgb(0x38BDF8), 16f);
            using var dp2 = new Pen(Rgb(0xF59E0B), 16f);
            using var dp3 = new Pen(Rgb(0x10B981), 16f);
            g.DrawArc(dp1, dcx - dr, dcy - dr, dr * 2, dr * 2, -90, 150);
            g.DrawArc(dp2, dcx - dr, dcy - dr, dr * 2, dr * 2, 60, 110);
            g.DrawArc(dp3, dcx - dr, dcy - dr, dr * 2, dr * 2, 170, 100);
        }
        else
        {
            // Light paper engineering spec sheet capture
            g.Clear(Rgb(0xF8FAFC));
            using var header = new SolidBrush(Rgb(0x0F172A));
            g.FillRectangle(header, w * 0.08f, h * 0.10f, w * 0.50f, 16);
            using var sub = new SolidBrush(Rgb(0x64748B));
            g.FillRectangle(sub, w * 0.08f, h * 0.15f, w * 0.34f, 9);
            for (int r = 0; r < 8; r++)
            {
                float ry = h * (0.25f + r * 0.075f);
                using var ln = new SolidBrush(Rgb(r % 3 == 0 ? 0x334155 : 0x94A3B8));
                g.FillRectangle(ln, w * 0.10f, ry, w * (0.55f + (r % 3) * 0.09f), 9);
            }
            using var box = new SolidBrush(Rgb(0xE2E8F0));
            g.FillRectangle(box, w * 0.62f, h * 0.42f, w * 0.26f, h * 0.36f);
        }
    }

    private static void DrawMarkup(Graphics g, MarkupItem it, int w, int h)
    {
        float x1 = it.X1 * w, y1 = it.Y1 * h;
        float x2 = it.X2 * w, y2 = it.Y2 * h;
        float rx = Math.Min(x1, x2), ry = Math.Min(y1, y2);
        float rw = Math.Max(8f, Math.Abs(x2 - x1)), rh = Math.Max(8f, Math.Abs(y2 - y1));

        switch (it.Tool)
        {
            case MarkupTool.Rect:
            {
                using var fill = new SolidBrush(Rgb(it.Color, 26));
                using var pen = new Pen(Rgb(it.Color), it.Stroke);
                g.FillRectangle(fill, rx, ry, rw, rh);
                g.DrawRectangle(pen, rx, ry, rw, rh);
                break;
            }
            case MarkupTool.Ellipse:
            {
                using var fill = new SolidBrush(Rgb(it.Color, 24));
                using var pen = new Pen(Rgb(it.Color), it.Stroke);
                g.FillEllipse(fill, rx, ry, rw, rh);
                g.DrawEllipse(pen, rx, ry, rw, rh);
                break;
            }
            case MarkupTool.Highlight:
            {
                using var hb = new SolidBrush(Rgb(it.Color, 95));
                g.FillRectangle(hb, rx, ry, rw, rh);
                break;
            }
            case MarkupTool.Redact:
            {
                // Privacy mosaic redaction block
                int tile = 10;
                int cols = Math.Max(1, (int)(rw / tile));
                int rows = Math.Max(1, (int)(rh / tile));
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int shade = ((r * 7 + c * 13) % 3) switch { 0 => 0x0F172A, 1 => 0x1E293B, _ => 0x334155 };
                        using var tb = new SolidBrush(Rgb(shade));
                        g.FillRectangle(tb, rx + c * tile, ry + r * tile, Math.Min(tile, rx + rw - (rx + c * tile)), Math.Min(tile, ry + rh - (ry + r * tile)));
                    }
                }
                using var rp = new Pen(Rgb(0xF43F5E, 180), 1.5f);
                g.DrawRectangle(rp, rx, ry, rw, rh);
                break;
            }
            case MarkupTool.Arrow:
            {
                using var pen = new Pen(Rgb(it.Color), it.Stroke + 1) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, x1, y1, x2, y2);
                double ang = Math.Atan2(y2 - y1, x2 - x1);
                float head = 14f + it.Stroke * 1.5f;
                var p1 = new PointF(x2, y2);
                var p2 = new PointF(x2 - head * (float)Math.Cos(ang - 0.45), y2 - head * (float)Math.Sin(ang - 0.45));
                var p3 = new PointF(x2 - head * (float)Math.Cos(ang + 0.45), y2 - head * (float)Math.Sin(ang + 0.45));
                using var ab = new SolidBrush(Rgb(it.Color));
                g.FillPolygon(ab, new[] { p1, p2, p3 });
                break;
            }
            case MarkupTool.StepBadge:
            {
                float r = 15f;
                using var shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
                using var fill = new SolidBrush(Rgb(it.Color));
                using var rim = new Pen(Color.White, 2f);
                g.FillEllipse(shadow, x1 - r + 2, y1 - r + 3, r * 2, r * 2);
                g.FillEllipse(fill, x1 - r, y1 - r, r * 2, r * 2);
                g.DrawEllipse(rim, x1 - r, y1 - r, r * 2, r * 2);
                break;
            }
        }
    }
}
