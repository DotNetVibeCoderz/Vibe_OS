// Buitenzorg.Media -- sound files and a player on the kernel mixer.
//
// Wav parses RIFF/WAVE PCM (8-bit unsigned or 16-bit signed, mono or stereo,
// any rate; the title from a LIST/INFO "INAM" chunk). MediaPlayer keeps the
// program's mixer stream (AUDIO_WRITE) about 0.6 s ahead: the app calls Pump()
// from a UI timer (every 100 ms is plenty) -- no thread, so it is safe in any
// app. The kernel converts the format and mixes it with every other program's
// sound; Audio.AppVolume sets this program's level in the mix.
//
// FLAC and MP3 files are decoded to PCM by the host (`AudioDecode*` natives:
// clrhost flac.rs, nanomp3) when loaded, then play like a WAV; off the device
// they cannot be decoded (Load returns false).
//
// Off the device (no sound card) the player still runs: Audio.Write takes
// everything, and the position follows the clock -- so the self-tests work
// on a PC.

namespace Buitenzorg.Media;

using Buitenzorg.App;

public sealed class WavInfo
{
    public int Rate { get; init; }
    public int Channels { get; init; }
    public int Bits { get; init; }
    public int DataOffset { get; init; }
    public int DataLength { get; init; }
    public string Title { get; init; } = "";
    public int FrameBytes => Channels * Bits / 8;
    public double Seconds => FrameBytes == 0 || Rate == 0 ? 0 : (double)DataLength / FrameBytes / Rate;
    public int Format => Audio.Format(Rate, Channels, Bits);
}

public static class Wav
{
    static int U32(byte[] b, int i) => b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24;
    static int U16(byte[] b, int i) => b[i] | b[i + 1] << 8;
    static bool Tag(byte[] b, int i, string t) => i + 4 <= b.Length && b[i] == t[0] && b[i + 1] == t[1] && b[i + 2] == t[2] && b[i + 3] == t[3];

    /// <summary>The header of a PCM WAV file, or null when it is not one this player plays.</summary>
    public static WavInfo? Parse(byte[] b)
    {
        if (b.Length < 44 || !Tag(b, 0, "RIFF") || !Tag(b, 8, "WAVE")) return null;
        int p = 12, rate = 0, ch = 0, bits = 0, fmt = 0, off = 0, len = 0;
        string title = "";
        while (p + 8 <= b.Length)
        {
            int size = U32(b, p + 4);
            int body = p + 8;
            if (size < 0 || body + size > b.Length) size = b.Length - body;
            if (Tag(b, p, "fmt ") && size >= 16)
            {
                fmt = U16(b, body); ch = U16(b, body + 2); rate = U32(b, body + 4); bits = U16(b, body + 14);
            }
            else if (Tag(b, p, "data")) { off = body; len = size; }
            else if (Tag(b, p, "LIST") && Tag(b, body, "INFO"))
            {
                int q = body + 4;
                while (q + 8 <= body + size)
                {
                    int s = U32(b, q + 4);
                    if (Tag(b, q, "INAM"))
                    {
                        int n = 0;
                        while (n < s && q + 8 + n < b.Length && b[q + 8 + n] != 0) n++;
                        title = System.Text.Encoding.UTF8.GetString(b, q + 8, n);
                    }
                    q += 8 + s + (s & 1);
                }
            }
            p = body + size + (size & 1);
        }
        if (fmt != 1 || (bits != 8 && bits != 16) || (ch != 1 && ch != 2) || rate < 4000 || off == 0) return null;
        return new WavInfo { Rate = rate, Channels = ch, Bits = bits, DataOffset = off, DataLength = len - len % (ch * bits / 8), Title = title };
    }

    /// <summary>A WAV file of 16-bit mono samples (tests, generated sounds).</summary>
    public static byte[] Build(short[] samples, int rate, string title = "")
    {
        byte[] name = System.Text.Encoding.UTF8.GetBytes(title);
        int pad = (name.Length + 1) & 1;
        int listLen = title.Length > 0 ? 4 + 8 + name.Length + 1 + pad : 0;
        int dataLen = samples.Length * 2;
        var o = new byte[12 + 24 + (listLen > 0 ? 8 + listLen : 0) + 8 + dataLen];
        int p = 0;
        Tag(o, ref p, "RIFF"); I32(o, ref p, o.Length - 8); Tag(o, ref p, "WAVE");
        Tag(o, ref p, "fmt "); I32(o, ref p, 16); I16(o, ref p, 1); I16(o, ref p, 1);
        I32(o, ref p, rate); I32(o, ref p, rate * 2); I16(o, ref p, 2); I16(o, ref p, 16);
        if (listLen > 0)
        {
            Tag(o, ref p, "LIST"); I32(o, ref p, listLen); Tag(o, ref p, "INFO");
            Tag(o, ref p, "INAM"); I32(o, ref p, name.Length + 1);
            for (int i = 0; i < name.Length; i++) o[p++] = name[i];
            p += 1 + pad;
        }
        Tag(o, ref p, "data"); I32(o, ref p, dataLen);
        for (int i = 0; i < samples.Length; i++) I16(o, ref p, samples[i]);
        return o;
    }

    /// <summary>The 44-byte header of a 16-bit PCM WAV file whose data (already
    /// interleaved, little-endian) is <paramref name="dataBytes"/> long.</summary>
    public static byte[] Header(int dataBytes, int rate, int channels)
    {
        var o = new byte[44];
        int p = 0;
        Tag(o, ref p, "RIFF"); I32(o, ref p, 36 + dataBytes); Tag(o, ref p, "WAVE");
        Tag(o, ref p, "fmt "); I32(o, ref p, 16); I16(o, ref p, 1); I16(o, ref p, channels);
        I32(o, ref p, rate); I32(o, ref p, rate * channels * 2); I16(o, ref p, channels * 2); I16(o, ref p, 16);
        Tag(o, ref p, "data"); I32(o, ref p, dataBytes);
        return o;
    }

    static void Tag(byte[] o, ref int p, string t) { for (int i = 0; i < 4; i++) o[p++] = (byte)t[i]; }
    static void I16(byte[] o, ref int p, int v) { o[p++] = (byte)v; o[p++] = (byte)(v >> 8); }
    static void I32(byte[] o, ref int p, int v) { I16(o, ref p, v); I16(o, ref p, v >> 16); }
}

/// <summary>Compressed formats the host decodes to 16-bit PCM (FLAC).</summary>
public static class Compressed
{
    [System.Runtime.InteropServices.DllImport("buitenzorg")] static extern long AudioDecodeInfo(byte[] file);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] static extern int AudioDecodeInto(byte[] file, byte[] pcm);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] static extern int AudioStreamOpen(byte[] file);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] static extern long AudioStreamInfo(int stream);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] static extern int AudioStreamRead(int stream, long offset, byte[] pcm, int count);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] static extern void AudioStreamFree(int stream);

    /// <summary>Open a compressed file for decoding as it plays: a handle
    /// (0 = not available here) and its WavInfo, whose DataLength is what the
    /// file states (the stream may end a little earlier: Read then returns 0).
    /// The first sound comes after one frame instead of after the whole file.</summary>
    public static int OpenStream(byte[] file, out WavInfo? info)
    {
        info = null;
        if (!IsCompressed(file)) return 0;
        int h;
        try { h = AudioStreamOpen(file); }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return 0; }
        if (h <= 0) return 0;
        long word = AudioStreamInfo(h);
        int rate = (int)(word & 0xFFFFF), channels = (int)((word >> 20) & 0xF);
        long bytes = (word >> 32) * channels * 2;
        if (rate <= 0 || channels <= 0 || bytes <= 0 || bytes > int.MaxValue) { AudioStreamFree(h); return 0; }
        info = new WavInfo { Rate = rate, Channels = channels, Bits = 16, DataOffset = 0, DataLength = (int)bytes, Title = IsFlac(file) ? FlacTitle(file) : IsMidi(file) ? MidiTitle(file) : IsOgg(file) ? OggTitle(file) : Id3Title(file) };
        return h;
    }

    /// <summary>Up to `count` bytes of PCM from byte `offset` of an open stream
    /// into `pcm` (from index 0); 0 at the end.</summary>
    public static int ReadStream(int stream, long offset, byte[] pcm, int count) => AudioStreamRead(stream, offset, pcm, count);

    public static void CloseStream(int stream) { if (stream > 0) AudioStreamFree(stream); }

    public static bool IsFlac(byte[] b) => b.Length > 4 && b[0] == (byte)'f' && b[1] == (byte)'L' && b[2] == (byte)'a' && b[3] == (byte)'C';

    /// <summary>An MP3: an ID3v2 tag, or an MPEG audio frame sync at the start.</summary>
    public static bool IsMp3(byte[] b) =>
        b.Length > 4 && ((b[0] == (byte)'I' && b[1] == (byte)'D' && b[2] == (byte)'3') || (b[0] == 0xFF && (b[1] & 0xE0) == 0xE0));

    /// <summary>A Standard MIDI File (rendered by the host's synthesizer).</summary>
    public static bool IsMidi(byte[] b) => b.Length > 14 && b[0] == (byte)'M' && b[1] == (byte)'T' && b[2] == (byte)'h' && b[3] == (byte)'d';

    /// <summary>An Ogg file (Vorbis or Opus, decoded by the host).</summary>
    public static bool IsOgg(byte[] b) => b.Length > 36 && b[0] == (byte)'O' && b[1] == (byte)'g' && b[2] == (byte)'g' && b[3] == (byte)'S';

    public static bool IsCompressed(byte[] b) => IsFlac(b) || IsMp3(b) || IsMidi(b) || IsOgg(b);

    /// <summary>The TITLE= comment of an Ogg Vorbis / Opus file ("" when none): the
    /// comment header holds length-prefixed "KEY=value" strings.</summary>
    public static string OggTitle(byte[] b)
    {
        int end = Math.Min(b.Length, 65536);
        for (int i = 4; i + 6 < end; i++)
        {
            if ((b[i] | 0x20) != 't' || (b[i + 1] | 0x20) != 'i' || (b[i + 2] | 0x20) != 't' || (b[i + 3] | 0x20) != 'l' || (b[i + 4] | 0x20) != 'e' || b[i + 5] != '=') continue;
            int len = b[i - 4] | b[i - 3] << 8 | b[i - 2] << 16 | b[i - 1] << 24;
            if (len < 7 || len > 512 || i + len > b.Length) continue;
            var sb = new System.Text.StringBuilder();
            for (int k = 6; k < len; k++) sb.Append((char)b[i + k]);
            return sb.ToString().Trim();
        }
        return "";
    }

    /// <summary>The first track-name meta event (FF 03) of a MIDI file ("" when none).</summary>
    public static string MidiTitle(byte[] b)
    {
        for (int i = 14; i + 3 < b.Length && i < 4096; i++)
        {
            if (b[i] == 0xFF && b[i + 1] == 0x03)
            {
                int n = b[i + 2];
                if (n > 0 && i + 3 + n <= b.Length)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int k = 0; k < n; k++) if (b[i + 3 + k] != 0) sb.Append((char)b[i + 3 + k]);
                    return sb.ToString().Trim();
                }
            }
        }
        return "";
    }

    /// <summary>Decode a FLAC or MP3 file: the PCM and its WavInfo (null when not decodable here).</summary>
    public static WavInfo? Decode(byte[] file, out byte[] pcm)
    {
        pcm = Array.Empty<byte>();
        if (!IsCompressed(file)) return null;
        long word;
        try { word = AudioDecodeInfo(file); }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return null; }
        if (word == 0) return null;
        int rate = (int)(word & 0xFFFFF), channels = (int)((word >> 20) & 0xF);
        long frames = word >> 32;
        long bytes = frames * channels * 2;
        if (bytes <= 0 || bytes > 256L * 1024 * 1024) return null;
        pcm = new byte[bytes];
        if (AudioDecodeInto(file, pcm) <= 0) return null;
        return new WavInfo { Rate = rate, Channels = channels, Bits = 16, DataOffset = 0, DataLength = pcm.Length, Title = IsFlac(file) ? FlacTitle(file) : IsMidi(file) ? MidiTitle(file) : IsOgg(file) ? OggTitle(file) : Id3Title(file) };
    }

    /// <summary>The TIT2 frame of an ID3v2.3 / 2.4 tag ("" when none).</summary>
    public static string Id3Title(byte[] b)
    {
        if (b.Length < 10 || b[0] != (byte)'I' || b[1] != (byte)'D' || b[2] != (byte)'3') return "";
        int ver = b[3];
        int size = (b[6] & 0x7F) << 21 | (b[7] & 0x7F) << 14 | (b[8] & 0x7F) << 7 | (b[9] & 0x7F);
        int p = 10, end = Math.Min(b.Length, 10 + size);
        while (p + 10 <= end && b[p] != 0)
        {
            int len = ver >= 4
                ? (b[p + 4] & 0x7F) << 21 | (b[p + 5] & 0x7F) << 14 | (b[p + 6] & 0x7F) << 7 | (b[p + 7] & 0x7F)
                : b[p + 4] << 24 | b[p + 5] << 16 | b[p + 6] << 8 | b[p + 7];
            if (len <= 0 || p + 10 + len > end) break;
            if (b[p] == (byte)'T' && b[p + 1] == (byte)'I' && b[p + 2] == (byte)'T' && b[p + 3] == (byte)'2')
            {
                int enc = b[p + 10], q = p + 11, n = len - 1;
                if (enc == 1 || enc == 2)
                {
                    // UTF-16 (with a BOM for 1): little-endian unless the BOM says otherwise
                    bool be = enc == 2;
                    if (enc == 1 && n >= 2) { be = b[q] == 0xFE; q += 2; n -= 2; }
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i + 1 < n; i += 2)
                    {
                        int c = be ? b[q + i] << 8 | b[q + i + 1] : b[q + i] | b[q + i + 1] << 8;
                        if (c == 0) break;
                        sb.Append((char)c);
                    }
                    return sb.ToString();
                }
                while (n > 0 && b[q + n - 1] == 0) n--;
                if (enc == 3) return System.Text.Encoding.UTF8.GetString(b, q, n);
                var l = new System.Text.StringBuilder();
                for (int i = 0; i < n; i++) l.Append((char)b[q + i]);
                return l.ToString();
            }
            p += 10 + len;
        }
        return "";
    }

    /// <summary>TITLE from the VORBIS_COMMENT metadata block ("" when none).</summary>
    public static string FlacTitle(byte[] b)
    {
        int p = 4;
        while (p + 4 <= b.Length)
        {
            int h = b[p], len = b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3];
            int body = p + 4;
            if ((h & 0x7F) == 4 && body + len <= b.Length)
            {
                int q = body;
                int vlen = b[q] | b[q + 1] << 8 | b[q + 2] << 16 | b[q + 3] << 24;
                q += 4 + vlen;
                int count = b[q] | b[q + 1] << 8 | b[q + 2] << 16 | b[q + 3] << 24;
                q += 4;
                for (int k = 0; k < count && q + 4 <= body + len; k++)
                {
                    int n = b[q] | b[q + 1] << 8 | b[q + 2] << 16 | b[q + 3] << 24;
                    q += 4;
                    if (n < 0 || q + n > body + len) break;
                    string c = System.Text.Encoding.UTF8.GetString(b, q, n);
                    q += n;
                    if (c.Length > 6 && c.Substring(0, 6).ToUpperInvariant() == "TITLE=") return c.Substring(6);
                }
                return "";
            }
            p = body + len;
            if ((h & 0x80) != 0) break;
        }
        return "";
    }
}

public enum PlayState { Stopped, Playing, Paused }

/// <summary>Plays one WAV at a time through the program's mixer stream.</summary>
public sealed class MediaPlayer
{
    byte[] _data = Array.Empty<byte>();
    WavInfo? _info;
    int _written;          // bytes of the data chunk handed to the mixer
    long _startMs;          // off the device: the clock when play started (position source)
    double _base;           // seconds played before the last (re)start
    bool _sim;
    int _stream;            // a compressed file decoded as it plays (0 = _data holds the PCM)
    readonly short[] _scope = new short[256];
    int _scopeLen;
    public int LevelLeft { get; private set; }
    public int LevelRight { get; private set; }

    public PlayState State { get; private set; }
    public string Title { get; private set; } = "";
    public WavInfo? Info => _info;
    public double Duration => _info?.Seconds ?? 0;
    /// <summary>The loudness of the last chunk handed out, 0..100 (for meters).</summary>
    public int Level { get; private set; }
    /// <summary>Copies up to 256 recent mono PCM samples (-32768..32767) into dst for visualizers.</summary>
    public int CopyRecentSamples(short[] dst)
    {
        if (State != PlayState.Playing || _scopeLen == 0 || dst.Length == 0) return 0;
        int n = Math.Min(dst.Length, _scopeLen);
        Array.Copy(_scope, 0, dst, 0, n);
        return n;
    }
    /// <summary>The track ended (played to its end).</summary>
    public event Action? Ended;

    /// <summary>Seconds played (what is still queued in the mixer is not counted).</summary>
    public double Position
    {
        get
        {
            if (_info == null) return 0;
            if (State == PlayState.Paused) return _base; // also right after a Seek while paused
            if (_sim) return State == PlayState.Playing ? Math.Min(Duration, _base + (Environment.TickCount64 - _startMs) / 1000.0) : _base;
            double written = (double)_written / _info.FrameBytes / _info.Rate;
            return Math.Max(0, written - (State == PlayState.Stopped ? 0 : Audio.QueuedMs / 1000.0));
        }
    }

    public bool Load(byte[] bytes, string fallbackTitle)
    {
        var info = Wav.Parse(bytes);
        int stream = 0;
        if (info == null && Compressed.IsCompressed(bytes))
        {
            stream = Compressed.OpenStream(bytes, out info);
            if (stream > 0) bytes = Array.Empty<byte>();
            else
            {
                info = Compressed.Decode(bytes, out var pcm);
                if (info == null) return false;
                bytes = pcm;
            }
        }
        if (info == null) return false;
        Stop();
        Compressed.CloseStream(_stream);
        _stream = stream;
        _data = stream > 0 ? new byte[info.Rate / 4 * info.FrameBytes] : bytes;
        _info = info;
        Title = info.Title.Length > 0 ? info.Title : fallbackTitle;
        return true;
    }

    public bool Load(string path)
    {
        try { var b = Files.ReadAllBytes(path); return b != null && Load(b, BaseName(path)); }
        catch (Exception) { return false; }
    }

    static string BaseName(string path)
    {
        int s = path.LastIndexOf('/'), d = path.LastIndexOf('.');
        return d > s ? path.Substring(s + 1, d - s - 1) : path.Substring(s + 1);
    }

    public void Play()
    {
        if (_info == null) return;
        if (State == PlayState.Playing) return;
        if (_written >= _info.DataLength) { _written = 0; _base = 0; }
        _sim = !Audio.CanStream;
        _startMs = Environment.TickCount64;
        State = PlayState.Playing;
        Session.KeepAwake(true); // no screensaver while music plays
        Pump();
    }

    public void Pause()
    {
        if (State != PlayState.Playing) return;
        _base = Position;
        // what is queued (at most ~0.6 s) still plays out; resuming continues after it
        State = PlayState.Paused;
        Session.KeepAwake(false);
    }

    public void Stop()
    {
        State = PlayState.Stopped;
        Session.KeepAwake(false);
        _written = 0;
        _base = 0;
        Level = 0;
        LevelLeft = 0;
        LevelRight = 0;
        _scopeLen = 0;
    }

    /// <summary>Jump to `seconds` (from the next pump on).</summary>
    public void Seek(double seconds)
    {
        if (_info == null) return;
        int frame = (int)(Math.Clamp(seconds, 0, Duration) * _info.Rate);
        _written = Math.Min(_info.DataLength, frame * _info.FrameBytes);
        _base = (double)_written / _info.FrameBytes / _info.Rate;
        _startMs = Environment.TickCount64;
    }

    /// <summary>Keep the stream ~0.6 s ahead (call every ~100 ms while playing).</summary>
    public void Pump()
    {
        if (State != PlayState.Playing || _info == null) return;
        int chunk = _info.Rate / 4 * _info.FrameBytes; // a quarter second
        int guard = 0;
        while (_written < _info.DataLength && (_sim ? _written < SimTarget() : Audio.QueuedMs < 600) && guard++ < 8)
        {
            int n = Math.Min(chunk, _info.DataLength - _written);
            int at = _info.DataOffset + _written;
            if (_stream > 0)
            {
                // decode the next piece (the host keeps what it decoded, so a
                // part the mixer refused is read again next time)
                n = Compressed.ReadStream(_stream, _written, _data, Math.Min(n, _data.Length));
                if (n <= 0) { EndsAt(_written); break; }
                at = 0;
            }
            // no streaming card (ARM64 / RISC-V, a PC without sound): the clock plays it
            int took = _sim ? n : Audio.Write(_data, at, n, _info.Format);
            if (took <= 0) break;
            Level = Loudness(at, took);
            _written += took;
        }
        if (_written >= _info.DataLength && (_sim ? Position >= Duration : Audio.QueuedMs == 0))
        {
            State = PlayState.Stopped;
            Session.KeepAwake(false);
            _base = Duration;
            Level = 0;
            Ended?.Invoke();
        }
    }

    /// <summary>A stream ended before the length its file stated.</summary>
    void EndsAt(int bytes)
    {
        if (_info == null || bytes >= _info.DataLength) return;
        var i = _info;
        _info = new WavInfo { Rate = i.Rate, Channels = i.Channels, Bits = i.Bits, DataOffset = i.DataOffset, DataLength = bytes, Title = i.Title };
    }

    int SimTarget() => (int)Math.Min(_info!.DataLength, (Position + 0.6) * _info.Rate * _info.FrameBytes);

    /// <summary>Peak of a range, 0..100, and capture up to 256 recent mono samples for visualizers.</summary>
    int Loudness(int from, int count)
    {
        if (_info == null || count <= 0) { LevelLeft = LevelRight = _scopeLen = 0; return 0; }
        int fb = Math.Max(1, _info.FrameBytes);
        int frames = Math.Min(count, Math.Max(0, _data.Length - from)) / fb;
        if (frames <= 0) { LevelLeft = LevelRight = _scopeLen = 0; return 0; }
        int peakL = 0, peakR = 0;
        int n = Math.Min(_scope.Length, frames);
        int stride = Math.Max(1, frames / n);
        int k = 0;
        for (int f = 0; f < frames && k < n; f += stride)
        {
            int i = from + f * fb;
            int vl, vr;
            if (_info.Bits == 8)
            {
                vl = (_data[i] - 128) << 8;
                vr = _info.Channels == 2 && i + 1 < _data.Length ? (_data[i + 1] - 128) << 8 : vl;
            }
            else
            {
                vl = i + 1 < _data.Length ? (short)(_data[i] | _data[i + 1] << 8) : 0;
                vr = _info.Channels == 2 && i + 3 < _data.Length ? (short)(_data[i + 2] | _data[i + 3] << 8) : vl;
            }
            peakL = Math.Max(peakL, Math.Abs(vl));
            peakR = Math.Max(peakR, Math.Abs(vr));
            _scope[k++] = (short)((vl + vr) >> 1);
        }
        _scopeLen = k;
        LevelLeft = peakL * 100 / 32768;
        LevelRight = peakR * 100 / 32768;
        return Math.Max(LevelLeft, LevelRight);
    }
}

/// <summary>Records from the microphone (AUDIO_READ): 48 kHz stereo 16-bit
/// PCM. One program records at a time; a package needs the `microphone`
/// permission. Off the device a simulated microphone gives a soft 440 Hz tone
/// in real time, so a recorder app can be tested on a development machine.</summary>
public sealed class Recorder
{
    public const int Rate = 48000, Channels = 2;
    bool _sim;
    long _simStart;
    long _simSent;
    /// <summary>Why the last Start failed ("" = it did not).</summary>
    public string Error { get; private set; } = "";
    public bool Recording { get; private set; }

    /// <summary>Start recording; false (and <see cref="Error"/>) when it cannot.</summary>
    public bool Start()
    {
        int r;
        try { r = Buitenzorg.App.Native.AudioRead(0, null); }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            _sim = true;
            _simStart = Environment.TickCount64;
            _simSent = 0;
            Recording = true;
            Error = "";
            return true;
        }
        Error = r == -1 ? "tidak ada perangkat perekam (kartu suara tanpa input)"
              : r == -3 ? "aplikasi ini tidak punya izin mikrofon"
              : r < 0 ? "mikrofon sedang dipakai program lain" : "";
        Recording = r == 0;
        return Recording;
    }

    /// <summary>Recorded bytes into <paramref name="buffer"/> (whole frames); 0 = nothing yet.</summary>
    public int Read(byte[] buffer)
    {
        if (!Recording) return 0;
        if (_sim)
        {
            long due = (Environment.TickCount64 - _simStart) * Rate / 1000;
            int frames = (int)Math.Min(due - _simSent, buffer.Length / 4);
            for (int i = 0; i < frames; i++)
            {
                long n = _simSent + i;
                // a triangle wave approximating 440 Hz, at a quarter of full scale
                int ph = (int)(n * 440 * 4 % (Rate * 4));
                int v = ph < Rate * 2 ? ph - Rate : Rate * 3 - ph;
                short sm = (short)(v * 8000 / Rate);
                buffer[i * 4] = (byte)sm; buffer[i * 4 + 1] = (byte)(sm >> 8);
                buffer[i * 4 + 2] = (byte)sm; buffer[i * 4 + 3] = (byte)(sm >> 8);
            }
            _simSent += Math.Max(0, frames);
            return Math.Max(0, frames) * 4;
        }
        int r = Buitenzorg.App.Native.AudioRead(1, buffer);
        return Math.Max(0, r);
    }

    public void Stop()
    {
        if (!Recording) return;
        Recording = false;
        if (!_sim) Buitenzorg.App.Native.AudioRead(2, null);
    }

    /// <summary>The loudest sample of a chunk, 0..100 (a level meter).</summary>
    public static int Level(byte[] pcm, int count)
    {
        int peak = 0;
        for (int i = 0; i + 1 < count; i += 8)
        {
            int v = (short)(pcm[i] | pcm[i + 1] << 8);
            if (v < 0) v = -v;
            if (v > peak) peak = v;
        }
        return peak * 100 / 32768;
    }
}
