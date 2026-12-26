using System;
using System.IO;
using Buitenzorg.Media;

namespace Adwam.Core;

/// <summary>
/// Plays Adwam's bundled Opus recitations via Buitenzorg.Media.MediaPlayer
/// (decoded natively on Buitenzorg OS by RustCLR host's Ogg/Opus decoder).
/// Supports full playback, phrase-segment seeking, and A-B loop repeat.
/// </summary>
public sealed class AudioEngine
{
    readonly DataStore _store;
    public readonly MediaPlayer Player = new MediaPlayer();

    public DuaItem Current { get; private set; }
    public bool Active { get; private set; }
    public bool Loop { get; set; }
    public double LoopStart { get; private set; }
    public double LoopEnd { get; private set; }
    public string Status { get; private set; } = "";

    public event Action Changed;

    public AudioEngine(DataStore store)
    {
        _store = store;
        Player.Ended += OnEnded;
    }

    public bool IsPlaying => Active && Player.State == PlayState.Playing;
    public bool IsPaused => Active && Player.State == PlayState.Paused;

    public double Progress
    {
        get
        {
            if (!Active || Player.Duration <= 0) return 0;
            double dur = LoopEnd > LoopStart ? LoopEnd - LoopStart : Player.Duration;
            return Math.Clamp((Player.Position - LoopStart) / Math.Max(0.01, dur), 0, 1);
        }
    }

    public bool Play(DuaItem dua, int phraseIndex = -1, bool loop = false)
    {
        Stop();
        if (dua == null) return false;
        string path = _store.AudioPathOf(dua);
        if (path.Length == 0)
        {
            Status = "Audio belum tersedia di paket ringkas (salin " + dua.AudioFile + " ke assets/audio/)";
            Changed?.Invoke();
            return false;
        }
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (!Player.Load(bytes, dua.Id))
            {
                Status = "Format Opus diputar pada Buitenzorg OS (host PC tanpa dekoder Opus)";
                Changed?.Invoke();
                return false;
            }
            Current = dua;
            Loop = loop;
            if (phraseIndex >= 0 && phraseIndex < dua.AudioSegments.Count)
            {
                LoopStart = dua.AudioSegments[phraseIndex].Start;
                LoopEnd = dua.AudioSegments[phraseIndex].End;
            }
            else if (dua.AudioEnd > dua.AudioStart)
            {
                LoopStart = dua.AudioStart;
                LoopEnd = dua.AudioEnd;
            }
            else
            {
                LoopStart = 0;
                LoopEnd = Player.Duration;
            }
            if (LoopStart > 0.05) Player.Seek(LoopStart);
            Player.Play();
            Active = true;
            Status = phraseIndex >= 0 ? $"Memutar frasa #{phraseIndex + 1}" : "Memutar " + dua.AudioFile;
            Changed?.Invoke();
            return true;
        }
        catch (Exception e)
        {
            Status = "Gagal memutar audio: " + e.Message;
            Active = false;
            Changed?.Invoke();
            return false;
        }
    }

    public void Toggle()
    {
        if (!Active) return;
        if (Player.State == PlayState.Playing) { Player.Pause(); Status = "Dijeda"; }
        else { Player.Play(); Status = "Memutar " + (Current?.AudioFile ?? ""); }
        Changed?.Invoke();
    }

    public void Stop()
    {
        if (Active) Player.Stop();
        Active = false;
        Current = null;
        Status = "";
        Changed?.Invoke();
    }

    public void Pump()
    {
        if (!Active || Player.State != PlayState.Playing) return;
        Player.Pump();
        if (LoopEnd > LoopStart + 0.1 && Player.Position >= LoopEnd)
        {
            if (Loop) Player.Seek(LoopStart);
            else Stop();
        }
    }

    void OnEnded()
    {
        if (!Active) return;
        if (Loop) { Player.Seek(LoopStart); Player.Play(); return; }
        Active = false;
        Status = "";
        Changed?.Invoke();
    }
}
