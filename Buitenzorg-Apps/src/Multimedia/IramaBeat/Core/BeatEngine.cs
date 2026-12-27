using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace IramaBeat.Core;

public enum GroovePreset { LoFi, House, Nusantara, Synthwave }

public sealed class BeatTrack
{
    public readonly string Name;
    public readonly int ColorRgb;
    public readonly bool[] Steps = new bool[BeatEngine.StepCount];
    public bool Muted;

    public BeatTrack(string name, int colorRgb)
    {
        Name = name;
        ColorRgb = colorRgb;
    }
}

public sealed class BeatEngine
{
    public const int TrackCount = 6;
    public const int StepCount = 16;
    public const int SampleRate = 22050; // Crisp, compact, fast JIT PCM synthesis

    public readonly BeatTrack[] Tracks;
    public GroovePreset Preset = GroovePreset.LoFi;
    public int Bpm = 94;
    public int CurrentStep = 0;
    public bool Playing = false;
    public int Revision = 1;

    // Synthesized waveform preview envelope (96 bins) + 16-band spectrum (0..1)
    public readonly float[] WavePreview = new float[96];
    public readonly float[] Spectrum = new float[16];

    public BeatEngine(GroovePreset preset = GroovePreset.LoFi)
    {
        Tracks = new[]
        {
            new BeatTrack("Kick 808",   0x10B981),
            new BeatTrack("Snare",      0x38BDF8),
            new BeatTrack("Hi-Hat",     0xF59E0B),
            new BeatTrack("Clap",       0xF43F5E),
            new BeatTrack("Kendang",    0xA78BFA),
            new BeatTrack("Bass Synth", 0x06B6D4),
        };
        LoadPreset(preset);
    }

    public int TotalHits
    {
        get
        {
            int n = 0;
            foreach (var tr in Tracks)
                if (!tr.Muted)
                    for (int s = 0; s < StepCount; s++) if (tr.Steps[s]) n++;
            return n;
        }
    }

    public double BarDurationSec => 60.0 / Bpm * 4.0;

    public void ToggleStep(int track, int step)
    {
        if (track < 0 || track >= TrackCount || step < 0 || step >= StepCount) return;
        Tracks[track].Steps[step] = !Tracks[track].Steps[step];
        RefreshVisualAudio();
    }

    public void ToggleMute(int track)
    {
        if (track < 0 || track >= TrackCount) return;
        Tracks[track].Muted = !Tracks[track].Muted;
        RefreshVisualAudio();
    }

    public void ClearAll()
    {
        foreach (var tr in Tracks) Array.Clear(tr.Steps, 0, StepCount);
        RefreshVisualAudio();
    }

    void ApplyMask(int tr, string pattern)
    {
        for (int s = 0; s < StepCount && s < pattern.Length; s++)
            Tracks[tr].Steps[s] = pattern[s] == 'X' || pattern[s] == 'x' || pattern[s] == '1';
        Tracks[tr].Muted = false;
    }

    public void LoadPreset(GroovePreset preset)
    {
        Preset = preset;
        if (preset == GroovePreset.LoFi)
        {
            Bpm = 92;
            ApplyMask(0, "X..X..X...X....."); // Kick
            ApplyMask(1, "....X.......X..."); // Snare
            ApplyMask(2, "X.X.X.X.X.X.X.XX"); // Hi-Hat
            ApplyMask(3, "....X.........X."); // Clap
            ApplyMask(4, "..X......X..X..."); // Kendang accent
            ApplyMask(5, "X.....X...X..X.."); // Bass
        }
        else if (preset == GroovePreset.House)
        {
            Bpm = 124;
            ApplyMask(0, "X...X...X...X...");
            ApplyMask(1, "....X.......X...");
            ApplyMask(2, "..X...X...X...XX");
            ApplyMask(3, "....X.......X..X");
            ApplyMask(4, ".......X......X.");
            ApplyMask(5, "X..X..X...X.X...");
        }
        else if (preset == GroovePreset.Nusantara)
        {
            Bpm = 132;
            ApplyMask(0, "X.....X.X...X...");
            ApplyMask(1, "....X.......X...");
            ApplyMask(2, "X.X.X.X.X.X.X.X.");
            ApplyMask(3, "......X.......X.");
            ApplyMask(4, "X.XX..X.XX.XX.X."); // Classic syncopated kendang dut-tak!
            ApplyMask(5, "X...X..XX...X...");
        }
        else
        {
            Bpm = 110;
            ApplyMask(0, "X...X.....X.X...");
            ApplyMask(1, "....X.......X...");
            ApplyMask(2, "XXXXXXXXXXXXXXXX");
            ApplyMask(3, "....X.......X...");
            ApplyMask(4, "..X.....X...X...");
            ApplyMask(5, "X.X.X.X.X.X.X.X.");
        }
        RefreshVisualAudio();
    }

    /// <summary>
    /// Pure-managed 16-bit PCM synthesizer for 1 bar (or N bars) of the active pattern.
    /// </summary>
    public short[] SynthesizePcm(int bars = 1)
    {
        double stepSec = 60.0 / Bpm / 4.0;
        int stepSamples = Math.Max(400, (int)(SampleRate * stepSec));
        int totalSteps = StepCount * bars;
        var mix = new float[totalSteps * stepSamples];
        uint rng = 0x51A7BEEF;
        float NextNoise()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return ((rng & 0xFFFF) / 32768f) - 1f;
        }

        double[] bassNotes = { 55.0, 65.41, 73.42, 82.41, 98.0, 82.41, 73.42, 65.41 };

        for (int b = 0; b < bars; b++)
        {
            for (int s = 0; s < StepCount; s++)
            {
                int off = (b * StepCount + s) * stepSamples;

                // 0: Kick 808 (pitch-swept sine)
                if (!Tracks[0].Muted && Tracks[0].Steps[s])
                {
                    int len = Math.Min((int)(SampleRate * 0.24), mix.Length - off);
                    double phase = 0;
                    for (int i = 0; i < len; i++)
                    {
                        double t = i / (double)SampleRate;
                        double freq = 44.0 + 115.0 * Math.Exp(-t * 28.0);
                        phase += 2.0 * Math.PI * freq / SampleRate;
                        float env = (float)Math.Exp(-t * 11.0);
                        mix[off + i] += (float)Math.Sin(phase) * env * 0.82f;
                    }
                }
                // 1: Snare (body + snappy noise)
                if (!Tracks[1].Muted && Tracks[1].Steps[s])
                {
                    int len = Math.Min((int)(SampleRate * 0.16), mix.Length - off);
                    for (int i = 0; i < len; i++)
                    {
                        double t = i / (double)SampleRate;
                        float body = (float)(Math.Sin(2.0 * Math.PI * 190.0 * t) * Math.Exp(-t * 24.0));
                        float snap = NextNoise() * (float)Math.Exp(-t * 20.0);
                        mix[off + i] += (body * 0.45f + snap * 0.42f);
                    }
                }
                // 2: Hi-Hat (crisp high-passed noise tick)
                if (!Tracks[2].Muted && Tracks[2].Steps[s])
                {
                    int len = Math.Min((int)(SampleRate * 0.055), mix.Length - off);
                    float prev = 0;
                    for (int i = 0; i < len; i++)
                    {
                        double t = i / (double)SampleRate;
                        float n = NextNoise();
                        float hp = n - prev * 0.85f;
                        prev = n;
                        mix[off + i] += hp * (float)Math.Exp(-t * 68.0) * 0.26f;
                    }
                }
                // 3: Clap (triple-burst handclap)
                if (!Tracks[3].Muted && Tracks[3].Steps[s])
                {
                    int len = Math.Min((int)(SampleRate * 0.14), mix.Length - off);
                    for (int i = 0; i < len; i++)
                    {
                        double t = i / (double)SampleRate;
                        float burst = (t < 0.012 || (t > 0.018 && t < 0.028) || t > 0.032) ? 1f : 0.2f;
                        mix[off + i] += NextNoise() * burst * (float)Math.Exp(-t * 22.0) * 0.36f;
                    }
                }
                // 4: Kendang (Nusantara resonant pitched drum)
                if (!Tracks[4].Muted && Tracks[4].Steps[s])
                {
                    int len = Math.Min((int)(SampleRate * 0.17), mix.Length - off);
                    double phase = 0;
                    bool highTak = (s % 2 == 1);
                    for (int i = 0; i < len; i++)
                    {
                        double t = i / (double)SampleRate;
                        double f0 = highTak ? 310.0 : 128.0;
                        double freq = f0 + (highTak ? 95.0 : 120.0) * Math.Exp(-t * 22.0);
                        phase += 2.0 * Math.PI * freq / SampleRate;
                        mix[off + i] += (float)Math.Sin(phase) * (float)Math.Exp(-t * 16.0) * 0.52f;
                    }
                }
                // 5: Bass Synth (warm saw/sine pentatonic groove)
                if (!Tracks[5].Muted && Tracks[5].Steps[s])
                {
                    int len = Math.Min((int)(stepSamples * 0.92), mix.Length - off);
                    double freq = bassNotes[s % bassNotes.Length];
                    for (int i = 0; i < len; i++)
                    {
                        double t = i / (double)SampleRate;
                        double p = (t * freq) % 1.0;
                        float saw = (float)(2.0 * p - 1.0);
                        float sub = (float)Math.Sin(2.0 * Math.PI * freq * t);
                        float env = (float)Math.Exp(-t * 7.5);
                        mix[off + i] += (saw * 0.22f + sub * 0.34f) * env;
                    }
                }
            }
        }

        var pcm = new short[mix.Length];
        for (int i = 0; i < mix.Length; i++)
        {
            double soft = Math.Tanh(mix[i] * 1.15);
            pcm[i] = (short)Math.Clamp((int)(soft * 31000.0), short.MinValue, short.MaxValue);
        }
        return pcm;
    }

    public void RefreshVisualAudio()
    {
        var pcm = SynthesizePcm(1);
        int binLen = Math.Max(1, pcm.Length / WavePreview.Length);
        for (int b = 0; b < WavePreview.Length; b++)
        {
            int peak = 0;
            int start = b * binLen;
            int end = Math.Min(pcm.Length, start + binLen);
            for (int i = start; i < end; i += 4)
            {
                int v = Math.Abs((int)pcm[i]);
                if (v > peak) peak = v;
            }
            WavePreview[b] = Math.Clamp(peak / 31000f, 0.04f, 1.0f);
        }

        // Compute 16-band energy profile driven by step density & active track frequency bands
        for (int s = 0; s < 16; s++)
        {
            float e = 0.08f;
            for (int t = 0; t < TrackCount; t++)
            {
                if (Tracks[t].Muted) continue;
                if (Tracks[t].Steps[s]) e += 0.22f;
                if (Tracks[t].Steps[(s + 1) % 16]) e += 0.06f;
            }
            Spectrum[s] = Math.Clamp(e, 0.08f, 1.0f);
        }
        Revision++;
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "IramaBeat");
    }

    public string SaveIrm(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "PATTERN.IRM");
        var sb = new StringBuilder();
        sb.AppendLine("IRAMABEAT_V1");
        sb.AppendLine($"BPM|{Bpm}|{(int)Preset}");
        for (int t = 0; t < TrackCount; t++)
        {
            var chars = new char[StepCount];
            for (int s = 0; s < StepCount; s++) chars[s] = Tracks[t].Steps[s] ? 'X' : '.';
            sb.AppendLine($"T|{t}|{(Tracks[t].Muted ? 1 : 0)}|{new string(chars)}");
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static BeatEngine LoadIrm(string path)
    {
        var eng = new BeatEngine();
        if (!File.Exists(path)) return eng;
        foreach (string line in File.ReadAllLines(path))
        {
            var p = line.Split('|');
            if (p[0] == "BPM" && p.Length >= 3)
            {
                int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out eng.Bpm);
                if (int.TryParse(p[2], out int pr)) eng.Preset = (GroovePreset)Math.Clamp(pr, 0, 3);
            }
            else if (p[0] == "T" && p.Length >= 4 && int.TryParse(p[1], out int ti) && ti >= 0 && ti < TrackCount)
            {
                eng.Tracks[ti].Muted = p[2] == "1";
                for (int s = 0; s < StepCount && s < p[3].Length; s++)
                    eng.Tracks[ti].Steps[s] = p[3][s] == 'X';
            }
        }
        eng.RefreshVisualAudio();
        return eng;
    }

    /// <summary>
    /// Exports a standard 16-bit mono RIFF/WAVE audio loop (2 bars) directly playable on any OS.
    /// </summary>
    public string ExportWav(string dir, int bars = 2)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "BEAT.WAV");
        var pcm = SynthesizePcm(bars);
        int dataBytes = pcm.Length * 2;
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);                // PCM chunk size
        bw.Write((short)1);          // Format = PCM
        bw.Write((short)1);          // Channels = Mono
        bw.Write(SampleRate);        // Sample rate
        bw.Write(SampleRate * 2);    // Byte rate
        bw.Write((short)2);          // Block align
        bw.Write((short)16);         // Bits per sample
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int i = 0; i < pcm.Length; i++) bw.Write(pcm[i]);
        return path;
    }
}
