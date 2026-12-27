using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using PotongAudio.Core;

namespace PotongAudio.UI;

public static class WaveformArt
{
    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap Render(AudioClip clip, int w, int h, AudioPalette p)
    {
        if (w < 120 || h < 80 || clip.Samples.Length == 0) return null;
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Rgb(p.Dark ? 0x0A101B : 0xF1F6FB));

        float midY = h * 0.5f;
        float ampH = h * 0.43f;

        // Horizontal dB reference lines
        using var gridPen = new Pen(Rgb(p.Line, 120), 1f);
        g.DrawLine(gridPen, 0, midY, w, midY);
        g.DrawLine(gridPen, 0, midY - ampH * 0.5f, w, midY - ampH * 0.5f);
        g.DrawLine(gridPen, 0, midY + ampH * 0.5f, w, midY + ampH * 0.5f);

        int selX1 = (int)(clip.TrimStart * w);
        int selX2 = (int)(clip.TrimEnd * w);

        // Selected highlight backdrop
        using var selBg = new SolidBrush(Rgb(p.Accent, p.Dark ? 24 : 30));
        g.FillRectangle(selBg, selX1, 0, Math.Max(2, selX2 - selX1), h);

        // Render Peak & RMS columns across width
        int bins = Math.Max(80, w / 3);
        float binW = w / (float)bins;
        int total = clip.Samples.Length;

        using var peakIn = new SolidBrush(Rgb(p.Accent, 185));
        using var rmsIn  = new SolidBrush(Rgb(p.Amber, 220));
        using var peakOut = new SolidBrush(Rgb(p.Muted, 80));

        for (int b = 0; b < bins; b++)
        {
            int s0 = (int)((long)b * total / bins);
            int s1 = Math.Max(s0 + 1, (int)((long)(b + 1) * total / bins));
            float pk = 0; double sumSq = 0;
            for (int i = s0; i < s1 && i < total; i++)
            {
                float a = Math.Abs(clip.Samples[i]);
                if (a > pk) pk = a;
                sumSq += a * a;
            }
            float rms = (float)Math.Sqrt(sumSq / Math.Max(1, s1 - s0));

            float x = b * binW;
            bool inside = (x + binW * 0.5f) >= selX1 && (x + binW * 0.5f) <= selX2;
            float ph = Math.Max(2f, pk * ampH);
            float rh = Math.Max(1.5f, rms * ampH);
            float bw = Math.Max(1.8f, binW - 1.0f);

            g.FillRectangle(inside ? peakIn : peakOut, x, midY - ph, bw, ph * 2);
            if (inside)
                g.FillRectangle(rmsIn, x, midY - rh, bw, rh * 2);
        }

        // Dim excluded outer margins
        using var dim = new SolidBrush(Color.FromArgb(p.Dark ? 115 : 85, 8, 12, 20));
        if (selX1 > 0) g.FillRectangle(dim, 0, 0, selX1, h);
        if (selX2 < w) g.FillRectangle(dim, selX2, 0, w - selX2, h);

        // Crisp Cyan IN handle & Amber OUT handle lines
        using var inPen = new Pen(Rgb(0x22D3EE), 2.5f);
        using var outPen = new Pen(Rgb(0xF59E0B), 2.5f);
        g.DrawLine(inPen, selX1, 0, selX1, h);
        g.DrawLine(outPen, selX2, 0, selX2, h);

        // Handle flags at top
        using var inBrush = new SolidBrush(Rgb(0x22D3EE));
        using var outBrush = new SolidBrush(Rgb(0xF59E0B));
        g.FillPolygon(inBrush, new[] { new PointF(selX1, 0), new PointF(selX1 + 12, 0), new PointF(selX1, 14) });
        g.FillPolygon(outBrush, new[] { new PointF(selX2, 0), new PointF(selX2 - 12, 0), new PointF(selX2, 14) });

        return bmp;
    }
}
