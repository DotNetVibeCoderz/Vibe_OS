// Recitation: one ayah at a time, streamed from the internet. An ayah's MP3 is
// fetched (or taken from the cache of ayahs already heard), played through
// the program's mixer stream, and when it ends the next one follows; the next
// ayah is fetched on a worker thread while the current one plays.

using System.Threading;
using Buitenzorg.Media;
using HttpClient = Buitenzorg.Net.HttpClient;

namespace MQuran;

public sealed class Recitation
{
    readonly Quran _q;
    readonly string _cacheDir;
    public readonly MediaPlayer Player = new MediaPlayer();

    public AyahRef Current { get; private set; }
    public AyahRef RangeEnd;          // stop after this ayah (the end of the surah)
    public Reciter Reciter = Reciters.All[0];
    public bool AutoNext = true;
    public int Repeat;                // extra plays of each ayah
    int _played;
    public bool Active { get; private set; }
    public bool Loading { get; private set; }
    public string Status = "";
    public int Fetched, FromCache;
    /// <summary>Tests: fetch on the caller's thread.</summary>
    public bool Synchronous;

    public event Action<AyahRef> Started;    // an ayah began to play
    public event Action Finished;            // the range ended or playing stopped

    readonly object _lock = new object();
    int _prefetchFor = -1;
    byte[] _prefetched;
    Thread _worker;

    public Recitation(Quran q, string cacheDir)
    {
        _q = q;
        _cacheDir = cacheDir;
        Player.Ended += OnEnded;
    }

    string CacheFile(int global) => _cacheDir + "/" + Reciter.Short + "/" + (global + 1).ToString("D5") + ".MP3";

    /// <summary>The ayah's recording: the cache, else the network (kept in the cache).</summary>
    public byte[] Fetch(int global)
    {
        string path = CacheFile(global);
        try { if (File.Exists(path)) { var b = File.ReadAllBytes(path); if (b.Length > 0) { FromCache++; return b; } } } catch (Exception) { }
        var r = new HttpClient { TimeoutMs = 15000 }.Get(Reciters.Url(Reciter, global));
        if (!r.Ok || r.Body == null || r.Body.Length == 0) throw new Exception("server " + r.Status + " " + r.Reason);
        Fetched++;
        try
        {
            Directory.CreateDirectory(_cacheDir + "/" + Reciter.Short);
            File.WriteAllBytes(path, r.Body);
        }
        catch (Exception) { }
        return r.Body;
    }

    public bool IsCached(AyahRef a) => File.Exists(CacheFile(_q.Global(a)));

    /// <summary>Play from `start` to `end` (inclusive).</summary>
    public bool Play(AyahRef start, AyahRef end)
    {
        Stop();
        RangeEnd = end;
        Active = true;
        return Begin(start);
    }

    bool Begin(AyahRef a)
    {
        Current = a;
        _played = 0;
        int g = _q.Global(a);
        byte[] data = null;
        lock (_lock) if (_prefetchFor == g) { data = _prefetched; _prefetched = null; _prefetchFor = -1; }
        Loading = data == null;
        Status = data == null ? "Memuat " + a + " ..." : "";
        if (data == null)
        {
            try { data = Fetch(g); }
            catch (Exception e) { Status = "Audio " + a + ": " + e.Message; Loading = false; Active = false; Finished?.Invoke(); return false; }
        }
        Loading = false;
        if (!Player.Load(data, a.ToString())) { Status = "Audio " + a + " tidak bisa diputar"; Active = false; Finished?.Invoke(); return false; }
        Player.Play();
        Status = "";
        Started?.Invoke(a);
        Prefetch(Next(a));
        return true;
    }

    AyahRef Next(AyahRef a)
    {
        if (a.Surah == RangeEnd.Surah && a.Ayah >= RangeEnd.Ayah) return default;
        if (a.Ayah < _q.SurahOf(a.Surah).Ayahs) return new AyahRef(a.Surah, a.Ayah + 1);
        return a.Surah < 114 ? new AyahRef(a.Surah + 1, 1) : default;
    }

    void Prefetch(AyahRef a)
    {
        if (!a.IsValid) return;
        int g = _q.Global(a);
        lock (_lock) { if (_prefetchFor == g) return; _prefetchFor = g; _prefetched = null; }
        if (Synchronous) { Load(g); return; }
        _worker?.Join();
        _worker = new Thread(() => Load(g));
        _worker.Start();
    }

    void Load(int g)
    {
        byte[] b = null;
        try { b = Fetch(g); } catch (Exception) { }
        lock (_lock) if (_prefetchFor == g) _prefetched = b;
        if (b == null) lock (_lock) if (_prefetchFor == g) _prefetchFor = -1;
    }

    void OnEnded()
    {
        if (!Active) return;
        if (_played < Repeat) { _played++; Player.Seek(0); Player.Play(); return; }
        var n = AutoNext ? Next(Current) : default;
        if (n.IsValid) { int keep = _played; Begin(n); return; }
        Active = false;
        Finished?.Invoke();
    }

    /// <summary>Call every ~100 ms while active: keeps the mixer fed.</summary>
    public void Pump()
    {
        if (Active && Player.State == PlayState.Playing) Player.Pump();
    }

    public void Toggle()
    {
        if (!Active) return;
        if (Player.State == PlayState.Playing) Player.Pause(); else Player.Play();
    }

    public bool Paused => Active && Player.State == PlayState.Paused;

    public void Skip(int delta)
    {
        if (!Active) return;
        var a = Current;
        if (delta > 0) { var n = Next(a); if (n.IsValid) Begin(n); }
        else if (a.Ayah > 1) Begin(new AyahRef(a.Surah, a.Ayah - 1));
    }

    public void Stop()
    {
        bool was = Active;
        Active = false;
        Player.Stop();
        if (was) Finished?.Invoke();
    }

    public double Progress => Player.Duration > 0 ? Math.Clamp(Player.Position / Player.Duration, 0, 1) : 0;

    public void Wait() => _worker?.Join();
}
