using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using NadaLatih.Core;

namespace NadaLatih.UI;

public static class WaveArt
{
    private static Bitmap _cached;
    private static string _cacheKey = "";

    private static Color Rgb(int hex, int alpha = 255) =>
        Color.FromArgb(alpha, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);

    public static Bitmap RenderChordWave(int[] midiNotes, int w, int h, MusicPalette p)
    {
        if (w < 100 || h < 60 || midiNotes == null || midiNotes.Length == 0) return null;
        string key = $"{string.Join("-", midiNotes)}|{w}|{h}|{(p.Dark ? 1 : 0)}";
        if (_cached != null && _cacheKey == key) return _cached;

        _cached?.Dispose();
        var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Rgb(p.Raised));

            // 5 subtle musical staff grid lines
            using var staffPen = new Pen(Rgb(p.Line, 120), 1f);
            for (int i = 1; i <= 5; i++)
            {
                float sy = h * (0.16f + i * 0.12f);
                g.DrawLine(staffPen, 12, sy, w - 12, sy);
            }

            // Center zero-axis
            float midY = h * 0.5f;
            float amp = h * 0.36f;

            // Individual voice faint harmonics
            int[] voiceCols = { 0xA78BFA, 0xF59E0B, 0x38BDF8, 0x10B981 };
            double baseFreq = MusicTheory.MidiToFreq(midiNotes[0]);
            int steps = Math.Max(120, w / 2);

            for (int v = 0; v < midiNotes.Length; v++)
            {
                double ratio = MusicTheory.MidiToFreq(midiNotes[v]) / baseFreq;
                var pts = new PointF[steps];
                for (int i = 0; i < steps; i++)
                {
                    float u = i / (float)(steps - 1);
                    float x = 12 + u * (w - 24);
                    double env = Math.Sin(u * Math.PI);
                    double yv = Math.Sin(u * 4.0 * Math.PI * ratio) * env * 0.55;
                    pts[i] = new PointF(x, midY - (float)(yv * amp));
                }
                using var vp = new Pen(Rgb(voiceCols[v % voiceCols.Length], p.Dark ? 95 : 115), 1.3f);
                g.DrawLines(vp, pts);
            }

            // Combined composite harmonic waveform (bold golden-violet glow!)
            var sumPts = new PointF[steps];
            for (int i = 0; i < steps; i++)
            {
                float u = i / (float)(steps - 1);
                float x = 12 + u * (w - 24);
                double env = Math.Sin(u * Math.PI);
                double s = 0;
                for (int v = 0; v < midiNotes.Length; v++)
                {
                    double ratio = MusicTheory.MidiToFreq(midiNotes[v]) / baseFreq;
                    s += Math.Sin(u * 4.0 * Math.PI * ratio);
                }
                s = (s / midiNotes.Length) * env;
                sumPts[i] = new PointF(x, midY - (float)(s * amp));
            }
            using var glow = new Pen(Rgb(p.Amber, 70), 6.0f);
            using var main = new Pen(Rgb(p.Amber), 2.4f);
            g.DrawLines(glow, sumPts);
            g.DrawLines(main, sumPts);
        }

        _cached = bmp;
        _cacheKey = key;
        return bmp;
    }
}
