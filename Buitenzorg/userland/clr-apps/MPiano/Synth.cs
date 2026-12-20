// A small piano voice for Piano: every key is rendered once (harmonics of a
// slightly stiff string, a hammer attack, a two-stage decay) into 22.05 kHz
// mono PCM, and the notes that sound are mixed here and fed to this program's
// mixer stream in 20 ms pieces -- so chords overlap and a key never blocks
// the UI (the old Audio.Beep was a flat triangle wave held for 220 ms, which
// is why it sounded like a cheap MIDI beep).

using Audio = Buitenzorg.App.Audio;

namespace MPiano;

public sealed class PianoSynth
{
    public const int Rate = 22050;
    /// <summary>Length of a rendered note (the self-test uses short ones).</summary>
    public double Seconds = 1.3;
    const int Chunk = Rate / 50; // 20 ms
    const int AheadMs = 50;

    readonly Dictionary<int, short[]> _notes = new();
    readonly List<Voice> _voices = new();
    readonly byte[] _out = new byte[Chunk * 2];
    readonly int[] _mix = new int[Chunk];

    sealed class Voice
    {
        public short[] Pcm = Array.Empty<short>();
        public int Pos;
        public int Key;
        public int Release = -1; // samples of fade left once the key is up
    }

    readonly object _lock = new();

    /// <summary>The PCM of one note (cached; rendered now if the background
    /// thread has not got to it yet).</summary>
    public short[] Note(int hz)
    {
        lock (_lock)
            if (_notes.TryGetValue(hz, out var have)) return have;
        var pcm = Render(hz, (int)(Rate * Seconds));
        lock (_lock) _notes[hz] = pcm;
        return pcm;
    }

    public int Rendered { get { lock (_lock) return _notes.Count; } }

    /// <summary>Render every key on a background thread, so the first press
    /// of a key does not wait for the interpreter.</summary>
    public void Prerender(int[] hz)
    {
        var t = new Thread(() =>
        {
            foreach (int f in hz) Note(f);
        });
        t.IsBackground = true;
        t.Start();
    }

    /// <summary>Render a piano-like note: harmonics n = 1..6 with stretched
    /// frequencies f_n = n f0 sqrt(1 + B n^2), louder low harmonics, higher
    /// ones dying sooner, a 4 ms attack with a short hammer click, and a fast
    /// then slow decay. Oscillators run by recurrence (two multiplies per
    /// sample), not Math.Sin, which is slow in the interpreter.</summary>
    public static short[] Render(int hz, int length)
    {
        var acc = new double[length];
        const double B = 0.0004;
        for (int n = 1; n <= 6; n++)
        {
            double f = n * hz * Math.Sqrt(1 + B * n * n);
            if (f >= Rate / 2 - 500) break;
            double w = 2 * Math.PI * f / Rate;
            double c2 = 2 * Math.Cos(w);
            double s1 = 0, s2 = -Math.Sin(w); // sin(0), sin(-w)
            double amp = 1.0 / Math.Pow(n, 1.15) * (n == 2 ? 0.8 : 1.0);
            // per-sample decay factors of the two stages, faster for higher harmonics
            double tFast = 0.22 / (1 + 0.35 * (n - 1));
            double tSlow = 1.5 / (1 + 0.25 * (n - 1));
            double dFast = Math.Exp(-1.0 / (tFast * Rate));
            double dSlow = Math.Exp(-1.0 / (tSlow * Rate));
            double eFast = 0.65 * amp, eSlow = 0.35 * amp;
            for (int i = 0; i < length; i++)
            {
                double s0 = c2 * s1 - s2;
                s2 = s1;
                s1 = s0;
                acc[i] += s2 * (eFast + eSlow);
                eFast *= dFast;
                eSlow *= dSlow;
            }
        }
        // attack ramp + a short decaying click (the hammer), then scale and fade out
        int attack = Rate * 4 / 1000;
        int click = Rate * 12 / 1000;
        uint seed = (uint)hz * 2654435761u;
        double peak = 0;
        for (int i = 0; i < length; i++)
        {
            double v = acc[i];
            if (i < attack) v *= (double)i / attack;
            if (i < click)
            {
                seed = seed * 1664525u + 1013904223u;
                double noise = ((seed >> 9) & 0xFFFF) / 32768.0 - 1.0;
                v += noise * 0.18 * (1 - (double)i / click);
            }
            acc[i] = v;
            double a = Math.Abs(v);
            if (a > peak) peak = a;
        }
        double scale = peak > 0 ? 9000 / peak : 0;
        int tail = Rate / 10;
        var pcm = new short[length];
        for (int i = 0; i < length; i++)
        {
            double v = acc[i] * scale;
            if (i > length - tail) v *= (double)(length - i) / tail;
            pcm[i] = (short)Math.Clamp((int)v, -32767, 32767);
        }
        return pcm;
    }

    public int Sounding => _voices.Count;

    public void NoteOn(int key, int hz)
    {
        _voices.Add(new Voice { Pcm = Note(hz), Key = key });
        if (_voices.Count > 8) _voices.RemoveAt(0);
        Pump();
    }

    /// <summary>The key is up: the note fades over 120 ms (a damper).</summary>
    public void NoteOff(int key)
    {
        foreach (var v in _voices)
            if (v.Key == key && v.Release < 0) v.Release = Rate * 12 / 100;
    }

    /// <summary>Keep about 50 ms queued (the kernel holds another 80 ms) while notes sound (called on a timer).</summary>
    public void Pump()
    {
        int guard = 0;
        while (_voices.Count > 0 && Audio.QueuedMs < AheadMs && guard++ < 8)
        {
            Array.Clear(_mix, 0, Chunk);
            for (int k = _voices.Count - 1; k >= 0; k--)
            {
                var v = _voices[k];
                int n = Math.Min(Chunk, v.Pcm.Length - v.Pos);
                for (int i = 0; i < n; i++)
                {
                    int s = v.Pcm[v.Pos + i];
                    if (v.Release >= 0)
                    {
                        int left = Math.Max(0, v.Release - i);
                        s = s * left / (Rate * 12 / 100);
                    }
                    _mix[i] += s;
                }
                v.Pos += n;
                if (v.Release >= 0) v.Release = Math.Max(0, v.Release - n);
                if (v.Pos >= v.Pcm.Length || v.Release == 0) _voices.RemoveAt(k);
            }
            for (int i = 0; i < Chunk; i++)
            {
                int s = Math.Clamp(_mix[i], -32767, 32767);
                _out[i * 2] = (byte)s;
                _out[i * 2 + 1] = (byte)(s >> 8);
            }
            Audio.Write(_out, 0, _out.Length, Audio.Format(Rate, 1, 16));
        }
    }
}
