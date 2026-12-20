// Buitenzorg.AI -- sound from words: speech (text-to-speech), sound effects
// and music, from the device itself or from cloud APIs.
//
// IAudioGenerator follows the shape of the other generators here (and of
// Microsoft.Extensions.AI's ITextToSpeechClient): a request text plus
// options in, DataContent out -- audio/mpeg or audio/wav bytes that
// Buitenzorg.Media.MediaPlayer plays directly (it decodes MP3 and WAV).
//
// Clients: LocalMusicGenerator (a procedural melody from the words -- notes,
// tempo and mood picked from what the prompt says; not a neural model),
// ElevenLabsAudioGenerator (speech, sound effects, music), and
// ReplicateMusicGenerator (meta/musicgen).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Buitenzorg.AI;

public enum AudioKind { Speech, SoundEffect, Music }

public sealed class AudioGenerationOptions
{
    public AudioKind Kind { get; set; } = AudioKind.Music;
    /// <summary>Wanted length (effects and music); null = the service decides.</summary>
    public double? DurationSeconds { get; set; }
    /// <summary>Speech: the voice id (ElevenLabs).</summary>
    public string? Voice { get; set; }
    public string? ModelId { get; set; }
    /// <summary>A variation number for the local generator.</summary>
    public int Variant { get; set; }
}

public sealed class AudioGenerationResponse
{
    public DataContent Audio { get; set; } = new DataContent(Array.Empty<byte>(), "audio/wav");
    public string? ModelId { get; set; }
    public TimeSpan Duration { get; set; }
    /// <summary>What the generator heard in the prompt (the local one says what it chose).</summary>
    public string? Description { get; set; }
}

public interface IAudioGenerator : IDisposable
{
    Task<AudioGenerationResponse> GenerateAsync(string prompt, AudioGenerationOptions? options = null, CancellationToken cancellationToken = default);
}

public abstract class AudioGeneratorBase : IAudioGenerator
{
    protected abstract AudioGenerationResponse Make(string prompt, AudioGenerationOptions options);
    public abstract string ProviderName { get; }

    public AudioGenerationResponse Generate(string prompt, AudioGenerationOptions? options = null)
    {
        var sw = Stopwatch.StartNew();
        var r = Make(prompt, options ?? new AudioGenerationOptions());
        r.Duration = sw.Elapsed;
        return r;
    }

    public Task<AudioGenerationResponse> GenerateAsync(string prompt, AudioGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Generate(prompt, options), cancellationToken);

    public virtual void Dispose() { }
}

// ---------------------------------------------------------------- local

/// <summary>
/// A short piece of music made on the device from the words of a prompt: "sedih"/"sad" picks a minor
/// scale and a slow tempo, "ceria"/"happy" major and quick, "hujan"/"rain" adds a noise bed, "malam"
/// soft pads, "pantai"/"laut" waves ... and the prompt's hash chooses the melody. 22 050 Hz mono WAV,
/// integer synthesis (sine table + envelopes). A procedural generator, not a neural model.
/// </summary>
public sealed class LocalMusicGenerator : AudioGeneratorBase
{
    public override string ProviderName => "local";
    const int Rate = 22050;

    static readonly (string[] Words, string Mood)[] Moods =
    {
        (new[] { "sedih", "sad", "sendu", "rindu", "melankolis", "galau" }, "sedih"),
        (new[] { "ceria", "happy", "gembira", "senang", "riang", "pesta" }, "ceria"),
        (new[] { "tenang", "calm", "damai", "santai", "relax", "meditasi" }, "tenang"),
        (new[] { "semangat", "energik", "cepat", "fast", "lari", "dansa", "dance" }, "semangat"),
        (new[] { "misteri", "mystery", "gelap", "dark", "seram" }, "misteri"),
    };

    protected override AudioGenerationResponse Make(string prompt, AudioGenerationOptions o)
    {
        string p = (prompt ?? "").ToLowerInvariant();
        string mood = "tenang";
        foreach (var (words, m) in Moods) if (words.Any(w => p.Contains(w))) { mood = m; break; }
        bool rain = p.Contains("hujan") || p.Contains("rain");
        bool sea = p.Contains("laut") || p.Contains("pantai") || p.Contains("ombak") || p.Contains("sea") || p.Contains("ocean");
        bool night = p.Contains("malam") || p.Contains("night") || p.Contains("bintang");
        bool bird = p.Contains("burung") || p.Contains("bird") || p.Contains("pagi") || p.Contains("hutan") || p.Contains("kebun");

        uint seed = 2166136261;
        foreach (char ch in p) seed = (seed ^ ch) * 16777619;
        seed ^= (uint)o.Variant * 0x9E3779B9;
        uint rnd = seed | 1;
        int Next(int n) { rnd ^= rnd << 13; rnd ^= rnd >> 17; rnd ^= rnd << 5; return (int)(rnd % (uint)n); }

        int[] scale = mood switch
        {
            "sedih" => new[] { 0, 2, 3, 5, 7, 8, 10 },      // natural minor
            "misteri" => new[] { 0, 1, 3, 5, 6, 8, 10 },    // locrian-ish
            "semangat" => new[] { 0, 2, 4, 7, 9 },          // major pentatonic
            "ceria" => new[] { 0, 2, 4, 5, 7, 9, 11 },      // major
            _ => new[] { 0, 2, 4, 7, 9 },
        };
        int bpm = mood switch { "sedih" => 66, "tenang" => 76, "misteri" => 70, "ceria" => 112, _ => 128 };
        int root = 48 + (mood == "sedih" || mood == "misteri" ? 9 : 12) + Next(5); // A3..C4 + a little
        double seconds = Math.Clamp(o.DurationSeconds ?? 12, 3, 30);
        int total = (int)(seconds * Rate);
        int beat = Rate * 60 / bpm;
        var mix = new int[total];

        // sine table, 1024 entries, amplitude 16384
        var sine = new int[1024];
        for (int i = 0; i < 1024; i++) sine[i] = (int)(Math.Sin(i * Math.PI * 2 / 1024) * 16384);
        int Hz(int midi) => (int)(440.0 * Math.Pow(2, (midi - 69) / 12.0) * 1000);

        void Tone(int start, int len, int milliHz, int amp, int attack, bool soft)
        {
            long step = (long)milliHz * 1024 * 65536 / ((long)Rate * 1000);
            long ph = 0;
            for (int i = 0; i < len && start + i < total; i++)
            {
                int env = i < attack ? i * 256 / Math.Max(1, attack) : (len - i) * 256 / Math.Max(1, len - attack);
                int s = sine[(int)(ph >> 16) & 1023];
                if (!soft) s += sine[(int)((ph * 2) >> 16) & 1023] / 3; // a little second harmonic
                mix[start + i] += s * amp / 256 * env / 256 / 64;
                ph += step;
            }
        }

        // chords: one per bar (4 beats), I - VI - IV - V in the scale, as soft pads
        int[][] prog = { new[] { 0, 2, 4 }, new[] { 5, 0, 2 }, new[] { 3, 5, 0 }, new[] { 4, 6, 1 } };
        int bar = beat * 4;
        for (int b = 0, t = 0; t < total; b++, t += bar)
        {
            var ch = prog[(b + (int)(seed % 2)) % prog.Length];
            foreach (int deg in ch)
            {
                int d = deg % scale.Length;
                Tone(t, bar, Hz(root - 12 + scale[d]), night ? 70 : 55, bar / 4, true);
            }
        }
        // melody: eighth notes mostly, a random walk on the scale
        int degree = Next(scale.Length), octave = 0;
        int eighth = beat / 2;
        for (int t = 0; t < total;)
        {
            int len = Next(4) == 0 ? beat : eighth;
            if (Next(6) != 0)
            {
                degree += Next(5) - 2;
                if (degree < 0) { degree += scale.Length; octave--; }
                if (degree >= scale.Length) { degree -= scale.Length; octave++; }
                octave = Math.Clamp(octave, -1, 1);
                Tone(t, len, Hz(root + 12 * octave + scale[degree] + 12), mood == "semangat" ? 150 : 120, 200, mood == "tenang" || night);
            }
            t += len;
        }
        // beds: rain = filtered noise, sea = slow swelling noise, birds = chirps
        if (rain || sea)
        {
            int lp = 0;
            for (int i = 0; i < total; i++)
            {
                int n = Next(65536) - 32768;
                lp += (n - lp) >> (sea ? 5 : 3);
                int amp = sea ? 40 + (int)(30 * Math.Sin(i * Math.PI * 2 / (Rate * 6.0))) : 45;
                mix[i] += lp * amp / 1024;
            }
        }
        if (bird)
            for (int k = 0; k < (int)seconds; k++)
            {
                int at = Next(Math.Max(1, total - Rate / 4));
                for (int c = 0; c < 3; c++) Tone(at + c * Rate / 14, Rate / 18, (2600 + Next(1200)) * 1000, 60, 80, true);
            }

        // 16-bit WAV with a gentle limiter and fade out
        var pcm = new byte[total * 2];
        int fade = Rate;
        for (int i = 0; i < total; i++)
        {
            int v = mix[i];
            if (i > total - fade) v = (int)((long)v * (total - i) / fade);
            if (v > 24000) v = 24000 + (v - 24000) / 4;
            if (v < -24000) v = -24000 + (v + 24000) / 4;
            v = Math.Clamp(v, -32767, 32767);
            pcm[2 * i] = (byte)v;
            pcm[2 * i + 1] = (byte)(v >> 8);
        }
        var wav = Wav(pcm, Rate, 1);
        string desc = mood + ", " + bpm + " bpm" + (rain ? ", hujan" : "") + (sea ? ", ombak" : "") + (bird ? ", burung" : "") + (night ? ", malam" : "");
        return new AudioGenerationResponse { Audio = new DataContent(wav, "audio/wav"), ModelId = "lokal-musik", Description = desc };
    }

    internal static byte[] Wav(byte[] pcm, int rate, int channels)
    {
        var w = new byte[44 + pcm.Length];
        void S(int at, string s) { for (int i = 0; i < 4; i++) w[at + i] = (byte)s[i]; }
        void U32(int at, int v) { w[at] = (byte)v; w[at + 1] = (byte)(v >> 8); w[at + 2] = (byte)(v >> 16); w[at + 3] = (byte)(v >> 24); }
        void U16(int at, int v) { w[at] = (byte)v; w[at + 1] = (byte)(v >> 8); }
        S(0, "RIFF"); U32(4, 36 + pcm.Length); S(8, "WAVE"); S(12, "fmt "); U32(16, 16); U16(20, 1); U16(22, channels);
        U32(24, rate); U32(28, rate * channels * 2); U16(32, channels * 2); U16(34, 16); S(36, "data"); U32(40, pcm.Length);
        Array.Copy(pcm, 0, w, 44, pcm.Length);
        return w;
    }
}

// ---------------------------------------------------------------- ElevenLabs

/// <summary>
/// ElevenLabs (<c>https://api.elevenlabs.io</c>, header <c>xi-api-key</c>): speech
/// (<c>/v1/text-to-speech/{voice}</c>, eleven_multilingual_v2), sound effects (<c>/v1/sound-generation</c>,
/// 0.5-30 s) and music (<c>/v1/music</c>, 3 s and up). MP3 44.1 kHz 128 kb/s.
/// </summary>
public sealed class ElevenLabsAudioGenerator : AudioGeneratorBase
{
    public const string Api = "https://api.elevenlabs.io";
    /// <summary>A premade multilingual voice ("George").</summary>
    public const string DefaultVoice = "JBFqnCBsd6RMkjVDRZzb";
    readonly string _key;
    readonly AudioKind _kind;
    readonly string? _model, _voice;
    public ElevenLabsAudioGenerator(string apiKey, AudioKind kind, string? model = null, string? voice = null)
    {
        _key = apiKey;
        _kind = kind;
        _model = string.IsNullOrWhiteSpace(model) ? null : model;
        _voice = string.IsNullOrWhiteSpace(voice) ? null : voice;
    }

    public override string ProviderName => "elevenlabs";
    public AudioKind Kind => _kind;

    protected override AudioGenerationResponse Make(string prompt, AudioGenerationOptions o)
    {
        string headers = "xi-api-key: " + _key + "\r\nAccept: audio/mpeg\r\n";
        string fmt = "?output_format=mp3_44100_128";
        Dictionary<string, object?> body;
        string url, model;
        switch (_kind)
        {
            case AudioKind.Speech:
                model = o.ModelId ?? _model ?? "eleven_multilingual_v2";
                url = Api + "/v1/text-to-speech/" + (o.Voice ?? _voice ?? DefaultVoice) + fmt;
                body = Json.Obj("text", prompt, "model_id", model);
                break;
            case AudioKind.SoundEffect:
                model = o.ModelId ?? _model ?? "eleven_text_to_sound_v2";
                url = Api + "/v1/sound-generation" + fmt;
                body = Json.Obj("text", prompt, "model_id", model);
                if (o.DurationSeconds is double d) body["duration_seconds"] = Math.Clamp(d, 0.5, 30);
                break;
            default:
                model = o.ModelId ?? _model ?? "music_v1";
                url = Api + "/v1/music" + fmt;
                body = Json.Obj("prompt", prompt, "model_id", model, "music_length_ms", (int)(Math.Clamp(o.DurationSeconds ?? 10, 3, 120) * 1000));
                break;
        }
        var bytes = Http.PostBytes(url, body, headers, 180000, out string type);
        return new AudioGenerationResponse { Audio = new DataContent(bytes, type.Length > 0 ? type : "audio/mpeg"), ModelId = model };
    }
}

// ---------------------------------------------------------------- Replicate

/// <summary>Music on Replicate (meta/musicgen, "stereo-melody-large" by default; WAV out).</summary>
public sealed class ReplicateMusicGenerator : AudioGeneratorBase
{
    readonly string _key, _model;
    string? _version;
    public ReplicateMusicGenerator(string apiKey, string model = "meta/musicgen") { _key = apiKey; _model = model; }
    public override string ProviderName => "replicate";

    protected override AudioGenerationResponse Make(string prompt, AudioGenerationOptions o)
    {
        _version ??= _model.Contains(':') ? _model.Substring(_model.IndexOf(':') + 1) : Replicate.Latest(_key, _model);
        string model = _model.Contains(':') ? _model : _model + ":" + _version;
        var input = Json.Obj("prompt", prompt, "duration", (int)Math.Clamp(o.DurationSeconds ?? 8, 1, 30), "output_format", "wav", "normalization_strategy", "peak");
        var output = Replicate.Run(_key, model, input);
        string? url = output as string ?? (output as List<object?>)?.OfType<string>().FirstOrDefault();
        if (url == null) throw new AiException("Replicate: tidak ada suara");
        return new AudioGenerationResponse { Audio = new DataContent(Http.GetBytes(url), "audio/wav"), ModelId = _model };
    }
}
