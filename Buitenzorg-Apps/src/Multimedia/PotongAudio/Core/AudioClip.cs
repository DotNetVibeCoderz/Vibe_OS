using System;
using System.IO;
using System.Text;

namespace PotongAudio.Core;

public sealed class AudioClip
{
    public const int SampleRate = 22050;
    public int PresetIndex { get; private set; }
    public float[] Samples { get; private set; } = Array.Empty<float>();
    public double TrimStart { get; set; } = 0.15; // Normalized 0..1
    public double TrimEnd { get; set; } = 0.85;
    public string LastFx { get; private set; } = "Raw Studio PCM";

    public double DurationSec => Samples.Length / (double)SampleRate;
    public double SelectedSec => Math.Max(0, (TrimEnd - TrimStart) * DurationSec);

    public AudioClip() => LoadPreset(0);

    public void LoadPreset(int idx)
    {
        PresetIndex = Math.Clamp(idx, 0, 2);
        TrimStart = 0.12;
        TrimEnd = 0.86;
        LastFx = "Original PCM";

        if (PresetIndex == 0)
        {
            // Melodic Pentatonic Chime + Warm Bass (2.4s)
            int n = (int)(SampleRate * 2.4);
            Samples = new float[n];
            double[] notes = { 261.63, 293.66, 329.63, 392.00, 523.25, 392.00 };
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                int seg = Math.Min(notes.Length - 1, (int)(t / 0.4));
                double lt = t - seg * 0.4;
                double env = Math.Min(1.0, lt / 0.015) * Math.Exp(-lt * 4.5);
                double f = notes[seg];
                double lead = 0.50 * Math.Sin(2 * Math.PI * f * t) + 0.18 * Math.Sin(2 * Math.PI * f * 2 * t);
                double bass = 0.25 * Math.Sin(2 * Math.PI * 130.81 * t) * Math.Exp(-t * 0.6);
                Samples[i] = (float)(lead * env + bass);
            }
        }
        else if (PresetIndex == 1)
        {
            // Podcast Speech Formant Envelopes with Intro/Outro Pauses (3.0s)
            int n = (int)(SampleRate * 3.0);
            Samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                if (t < 0.35 || t > 2.65) { Samples[i] = 0.008f * (float)Math.Sin(t * 120); continue; }
                double syl = Math.Max(0, Math.Sin(2 * Math.PI * 3.2 * t)) * (0.45 + 0.55 * Math.Abs(Math.Sin(2 * Math.PI * 0.9 * t)));
                double v = 0.42 * Math.Sin(2 * Math.PI * 155 * t) + 0.28 * Math.Sin(2 * Math.PI * 465 * t) + 0.15 * Math.Sin(2 * Math.PI * 930 * t);
                Samples[i] = (float)(v * syl * 0.72);
            }
            TrimStart = 0.12; TrimEnd = 0.88;
        }
        else
        {
            // Percussive Gamelan & Kick Transients (2.2s)
            int n = (int)(SampleRate * 2.2);
            Samples = new float[n];
            var rng = new Random(42);
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double beat = (t * 4.0) % 1.0;
                double kick = Math.Exp(-beat * 18.0) * Math.Sin(2 * Math.PI * (55 + 95 * Math.Exp(-beat * 28.0)) * beat);
                double gong = 0.35 * Math.Exp(-((t * 2.0) % 1.0) * 6.0) * Math.Sin(2 * Math.PI * 311.0 * t);
                double hat = (beat > 0.48 && beat < 0.56) ? (rng.NextDouble() * 2 - 1) * 0.28 * Math.Exp(-(beat - 0.48) * 50) : 0;
                Samples[i] = (float)Math.Clamp((kick * 0.75 + gong + hat) * 0.80, -0.95, 0.95);
            }
            TrimStart = 0.08; TrimEnd = 0.92;
        }
    }

    public (int StartIdx, int EndIdx) GetSelectionIndices()
    {
        int s = Math.Clamp((int)(TrimStart * Samples.Length), 0, Math.Max(0, Samples.Length - 1));
        int e = Math.Clamp((int)(TrimEnd * Samples.Length), s + 1, Samples.Length);
        return (s, e);
    }

    public void ApplyTrim()
    {
        var (s, e) = GetSelectionIndices();
        int len = e - s;
        if (len < 128 || len == Samples.Length) return;
        var next = new float[len];
        Array.Copy(Samples, s, next, 0, len);
        Samples = next;
        TrimStart = 0.0;
        TrimEnd = 1.0;
        LastFx = "Trimmed";
    }

    public void ApplyNormalize(double targetLinear = 0.89125) // -1.0 dBFS
    {
        var (s, e) = GetSelectionIndices();
        float peak = 0;
        for (int i = s; i < e; i++)
        {
            float a = Math.Abs(Samples[i]);
            if (a > peak) peak = a;
        }
        if (peak < 1e-5f) return;
        float gain = (float)(targetLinear / peak);
        for (int i = s; i < e; i++)
            Samples[i] = Math.Clamp(Samples[i] * gain, -1.0f, 1.0f);
        LastFx = "Normalized -1.0 dBFS";
    }

    public void ApplyFadeInOut(int fadeMs = 160)
    {
        var (s, e) = GetSelectionIndices();
        int len = e - s;
        int fSamples = Math.Min(len / 3, SampleRate * fadeMs / 1000);
        for (int i = 0; i < fSamples; i++)
        {
            float w = 0.5f * (1f - (float)Math.Cos(Math.PI * i / fSamples));
            Samples[s + i] *= w;
            Samples[e - 1 - i] *= w;
        }
        LastFx = $"Fade {fadeMs}ms In/Out";
    }

    public void ApplyReverse()
    {
        var (s, e) = GetSelectionIndices();
        Array.Reverse(Samples, s, e - s);
        LastFx = "Reversed";
    }

    public (double PeakDb, double RmsDb) MeasureMeters()
    {
        var (s, e) = GetSelectionIndices();
        int len = Math.Max(1, e - s);
        double peak = 1e-6, sumSq = 0;
        for (int i = s; i < e; i++)
        {
            double v = Math.Abs(Samples[i]);
            if (v > peak) peak = v;
            sumSq += v * v;
        }
        double rms = Math.Max(1e-6, Math.Sqrt(sumSq / len));
        return (20.0 * Math.Log10(peak), 20.0 * Math.Log10(rms));
    }

    public string ExportSelectedWav(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "POTONG_OUT.WAV");
        var (s, e) = GetSelectionIndices();
        int count = e - s;
        int dataBytes = count * 2;
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int i = s; i < e; i++)
            bw.Write((short)(Math.Clamp(Samples[i], -1f, 1f) * 32767f));
        return path;
    }
}
