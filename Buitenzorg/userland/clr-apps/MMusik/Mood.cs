// Daftar putar suasana: a playlist from a few words ("tenang", "semangat
// olahraga", "sedih hujan"). The words name a mood; every song is measured
// once from a few seconds of its sound -- energy (loudness), brightness
// (zero crossings: high notes, cymbals) and pulse (how much the loudness
// jumps between 50 ms windows: beats) -- and the songs closest to the mood
// come first. The cover is a picture generated from the same words
// (Buitenzorg.AI.ImageGenerator).
//
// This is matching on measured features, not a trained model: say so where
// it is shown.

using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;

namespace MMusik;

public sealed class SongFeatures
{
    /// <summary>Raw measurements: mean RMS 0..1, zero crossings per second, loudness flux.</summary>
    public double Energy, Crossings, Flux;
    public override string ToString() => "energi " + Energy.ToString("0.000") + ", ZCR " + (int)Crossings + "/s, denyut " + Flux.ToString("0.00");
}

public sealed class Mood
{
    public string Name = "campuran";
    /// <summary>Wanted energy, brightness, pulse, each 0..1 within the library.</summary>
    public double Energy = 0.5, Bright = 0.5, Pulse = 0.5;
    /// <summary>Scene words for the cover.</summary>
    public string Scene = "kebun siang";
    public int Words;
}

public static class MoodPlaylist
{
    static readonly (string name, string[] words, double e, double b, double p, string scene)[] Moods =
    {
        ("tenang", new[] { "tenang", "santai", "kalem", "tidur", "lembut", "damai", "calm", "relax", "relaxing", "sleep", "soft", "chill", "peaceful" }, 0.12, 0.3, 0.12, "danau fajar berkabut"),
        ("semangat", new[] { "semangat", "energik", "pesta", "olahraga", "lari", "cepat", "keras", "energetic", "party", "workout", "run", "fast", "loud", "dance" }, 0.92, 0.7, 0.9, "kota senja"),
        ("ceria", new[] { "ceria", "senang", "gembira", "bahagia", "riang", "happy", "cheerful", "joy", "sunny", "bright" }, 0.7, 0.92, 0.6, "padang bunga cerah"),
        ("sedih", new[] { "sedih", "sendu", "melankolis", "rindu", "galau", "sad", "melancholy", "blue", "lonely" }, 0.3, 0.12, 0.25, "hujan malam"),
        ("fokus", new[] { "fokus", "belajar", "kerja", "membaca", "focus", "study", "work", "reading" }, 0.45, 0.4, 0.15, "hutan pagi"),
    };

    /// <summary>The mood the words ask for (several mood words average).</summary>
    public static Mood Parse(string prompt)
    {
        var m = new Mood();
        double e = 0, b = 0, p = 0;
        var names = new List<string>();
        foreach (var raw in (prompt ?? "").ToLowerInvariant().Split(' ', ',', '.', ';', '-'))
        {
            string w = raw.Trim();
            if (w.Length == 0) continue;
            foreach (var md in Moods)
                if (Array.IndexOf(md.words, w) >= 0)
                {
                    e += md.e; b += md.b; p += md.p;
                    if (!names.Contains(md.name)) names.Add(md.name);
                    m.Words++;
                    m.Scene = md.scene;
                }
        }
        if (m.Words > 0)
        {
            m.Energy = e / m.Words; m.Bright = b / m.Words; m.Pulse = p / m.Words;
            m.Name = string.Join(" + ", names);
        }
        return m;
    }

    /// <summary>Measure a song: up to 6 s of sound from 2 s in (a WAV, or any
    /// format the host decodes). Null when it cannot be read.</summary>
    public static SongFeatures? Analyze(Track t)
    {
        byte[]? file = t.Data ?? Files.ReadAllBytes(t.Path);
        if (file == null) return null;
        var wav = Wav.Parse(file);
        if (wav != null && wav.Bits == 16)
        {
            int fb = wav.FrameBytes;
            long start = Math.Min((long)wav.Rate * 2 * fb, Math.Max(0, wav.DataLength - (long)wav.Rate * fb));
            start -= start % fb;
            int len = (int)Math.Min((long)wav.Rate * 6 * fb, wav.DataLength - start);
            return len <= fb * 64 ? null : FromPcm(file, wav.DataOffset + (int)start, len, wav.Channels, wav.Rate);
        }
        int h = Compressed.OpenStream(file, out var info);
        if (h <= 0 || info == null) return null;
        try
        {
            int fb = info.FrameBytes;
            long start = (long)info.Rate * 2 * fb;
            var pcm = new byte[info.Rate * 6 * fb];
            int got = 0;
            while (got < pcm.Length)
            {
                var chunk = new byte[Math.Min(65536, pcm.Length - got)];
                int n = Compressed.ReadStream(h, start + got, chunk, chunk.Length);
                if (n <= 0) break;
                Array.Copy(chunk, 0, pcm, got, n);
                got += n;
            }
            if (got < fb * 64 && start > 0)
            {
                // a short song: measure from its start
                got = 0;
                while (got < pcm.Length)
                {
                    var chunk = new byte[Math.Min(65536, pcm.Length - got)];
                    int n = Compressed.ReadStream(h, got, chunk, chunk.Length);
                    if (n <= 0) break;
                    Array.Copy(chunk, 0, pcm, got, n);
                    got += n;
                }
            }
            return got <= fb * 64 ? null : FromPcm(pcm, 0, got, info.Channels, info.Rate);
        }
        finally { Compressed.CloseStream(h); }
    }

    /// <summary>The features of 16-bit PCM (first channel, decimated to ~8 kHz).</summary>
    public static SongFeatures FromPcm(byte[] pcm, int offset, int length, int channels, int rate)
    {
        int fb = channels * 2;
        int step = Math.Max(1, rate / 8000);
        int frames = length / fb;
        int win = Math.Max(16, rate / step / 20); // 50 ms
        double sumRms = 0, flux = 0, lastRms = -1;
        int windows = 0, crossings = 0, n = 0, prev = 0;
        long acc = 0;
        int inWin = 0;
        for (int f = 0; f < frames; f += step)
        {
            int i = offset + f * fb;
            int s = (short)(pcm[i] | (pcm[i + 1] << 8));
            if ((s >= 0) != (prev >= 0) && Math.Abs(s - prev) > 64) crossings++;
            prev = s;
            acc += (long)s * s;
            n++;
            if (++inWin == win)
            {
                double rms = Math.Sqrt(acc / (double)inWin) / 32768.0;
                sumRms += rms;
                if (lastRms >= 0) flux += Math.Abs(rms - lastRms);
                lastRms = rms;
                windows++;
                acc = 0;
                inWin = 0;
            }
        }
        double seconds = n / (double)(rate / step);
        double mean = windows > 0 ? sumRms / windows : 0;
        return new SongFeatures
        {
            Energy = mean,
            Crossings = seconds > 0 ? crossings / seconds : 0,
            Flux = windows > 1 && mean > 1e-6 ? flux / (windows - 1) / mean : 0,
        };
    }

    /// <summary>Songs ordered by closeness to the mood (features scaled 0..1
    /// across the songs given); songs that could not be measured go last.</summary>
    public static List<(Track track, double score)> Order(IList<Track> songs, Mood m)
    {
        var measured = new List<Track>();
        foreach (var t in songs)
        {
            t.Features ??= Analyze(t);
            if (t.Features != null) measured.Add(t);
        }
        double Scale(double v, double lo, double hi) => hi - lo < 1e-9 ? 0.5 : (v - lo) / (hi - lo);
        double eLo = double.MaxValue, eHi = double.MinValue, cLo = double.MaxValue, cHi = double.MinValue, fLo = double.MaxValue, fHi = double.MinValue;
        foreach (var t in measured)
        {
            var f = t.Features!;
            eLo = Math.Min(eLo, f.Energy); eHi = Math.Max(eHi, f.Energy);
            cLo = Math.Min(cLo, f.Crossings); cHi = Math.Max(cHi, f.Crossings);
            fLo = Math.Min(fLo, f.Flux); fHi = Math.Max(fHi, f.Flux);
        }
        var scored = new List<(Track, double)>();
        foreach (var t in measured)
        {
            var f = t.Features!;
            double de = Scale(f.Energy, eLo, eHi) - m.Energy, db = Scale(f.Crossings, cLo, cHi) - m.Bright, dp = Scale(f.Flux, fLo, fHi) - m.Pulse;
            scored.Add((t, 1.0 - Math.Sqrt((de * de * 1.5 + db * db + dp * dp) / 3.5)));
        }
        scored.Sort((a, b) => b.Item2.CompareTo(a.Item2));
        foreach (var t in songs) if (t.Features == null) scored.Add((t, 0));
        return scored;
    }
}

/// <summary>The playlist's cover: generated from the words, 56 x 56.</summary>
public sealed class Cover : Control
{
    public const int Side = 56;
    public int[]? Pixels;

    public void Make(string prompt)
    {
        Pixels = Buitenzorg.AI.ImageGenerator.Generate(prompt, Side, Side);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a) => new Size(Pixels == null ? 0 : Side, Pixels == null ? 0 : Side);

    public override void Render(DrawingContext dc)
    {
        if (Pixels != null) dc.Blit(Bounds.X, Bounds.Y, Side, Side, Pixels);
    }
}
