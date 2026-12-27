using System;
using System.Collections.Generic;
using System.IO;

namespace NadaLatih.Core;

public sealed class MusicSpec
{
    public string NameId { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string Short { get; init; } = "";
    public int[] Semitones { get; init; } = Array.Empty<int>();
    public string Name => I18n.IsEn ? NameEn : NameId;
}

public sealed class EarQuestion
{
    public string PromptId { get; init; } = "";
    public string PromptEn { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Ratio { get; init; } = "";
    public int[] Semitones { get; init; } = Array.Empty<int>();
    public string[] OptionsId { get; init; } = Array.Empty<string>();
    public string[] OptionsEn { get; init; } = Array.Empty<string>();
    public int CorrectIndex { get; init; }
    public string ExplainId { get; init; } = "";
    public string ExplainEn { get; init; } = "";

    public string Prompt => I18n.IsEn ? PromptEn : PromptId;
    public string[] Options => I18n.IsEn ? OptionsEn : OptionsId;
    public string Explain => I18n.IsEn ? ExplainEn : ExplainId;
}

public static class MusicTheory
{
    public static readonly string[] NoteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
    public static readonly bool[] IsBlack = { false, true, false, true, false, false, true, false, true, false, true, false };

    public static readonly MusicSpec[] Chords =
    {
        new() { NameId = "Mayor",       NameEn = "Major",       Short = "Maj",  Semitones = new[] { 0, 4, 7 } },
        new() { NameId = "Minor",       NameEn = "Minor",       Short = "min",  Semitones = new[] { 0, 3, 7 } },
        new() { NameId = "Mayor 7",     NameEn = "Major 7th",   Short = "Maj7", Semitones = new[] { 0, 4, 7, 11 } },
        new() { NameId = "Dominan 7",   NameEn = "Dominant 7",  Short = "7",    Semitones = new[] { 0, 4, 7, 10 } },
        new() { NameId = "Diminished",  NameEn = "Diminished",  Short = "dim",  Semitones = new[] { 0, 3, 6 } },
        new() { NameId = "Sus4",        NameEn = "Suspended 4", Short = "sus4", Semitones = new[] { 0, 5, 7 } },
    };

    public static readonly MusicSpec[] Scales =
    {
        new() { NameId = "Mayor (Ionian)",   NameEn = "Major (Ionian)",  Short = "Maj",   Semitones = new[] { 0, 2, 4, 5, 7, 9, 11 } },
        new() { NameId = "Minor Alami",      NameEn = "Natural Minor",   Short = "Min",   Semitones = new[] { 0, 2, 3, 5, 7, 8, 10 } },
        new() { NameId = "Pentatonik Mayor", NameEn = "Major Pentatonic",Short = "Pent",  Semitones = new[] { 0, 2, 4, 7, 9 } },
        new() { NameId = "Pelog Nusantara",  NameEn = "Nusantara Pelog", Short = "Pelog", Semitones = new[] { 0, 1, 3, 7, 8 } },
        new() { NameId = "Blues Hexatonik",  NameEn = "Blues Scale",     Short = "Blues", Semitones = new[] { 0, 3, 5, 6, 7, 10 } },
        new() { NameId = "Dorian Jazz",      NameEn = "Dorian Mode",     Short = "Dor",   Semitones = new[] { 0, 2, 3, 5, 7, 9, 10 } },
    };

    public static readonly EarQuestion[] QuizBank =
    {
        new()
        {
            PromptId = "Interval dari C4 ke G4 (jarak 7 seminada) disebut...",
            PromptEn = "The interval from C4 to G4 (7 semitones apart) is called...",
            Detail = "C4 (261.63 Hz)  +  G4 (392.00 Hz)", Ratio = "~ 3 : 2",
            Semitones = new[] { 0, 7 },
            OptionsId = new[] { "Kuart Murni (P4)", "Kuint Murni (P5)", "Terts Mayor (M3)", "Oktaf (P8)" },
            OptionsEn = new[] { "Perfect Fourth (P4)", "Perfect Fifth (P5)", "Major Third (M3)", "Octave (P8)" },
            CorrectIndex = 1,
            ExplainId = "Kuint Murni (7 seminada, rasio 3:2) adalah dasar power chord dan harmoni konsonan.",
            ExplainEn = "A Perfect Fifth (7 semitones, ~3:2 ratio) is the pillar of harmonic consonance.",
        },
        new()
        {
            PromptId = "Akor dengan jarak seminada [0, 3, 7] (mis. A - C - E) adalah...",
            PromptEn = "A triad built from semitones [0, 3, 7] (e.g. A - C - E) is...",
            Detail = "A4 (440.00 Hz) + C5 (523.25 Hz) + E5 (659.25 Hz)", Ratio = "10 : 12 : 15",
            Semitones = new[] { 0, 3, 7 },
            OptionsId = new[] { "Triad Mayor", "Triad Minor", "Triad Augmented", "Akor Sus4" },
            OptionsEn = new[] { "Major Triad", "Minor Triad", "Augmented Triad", "Sus4 Chord" },
            CorrectIndex = 1,
            ExplainId = "Terts minor (3 seminada) + kuint murni (7 seminada) membentuk karakter melankolis triad Minor.",
            ExplainEn = "A minor third (3 semitones) plus a perfect fifth (7 semitones) creates a Minor triad.",
        },
        new()
        {
            PromptId = "Tangga nada 5 nada [0, 1, 3, 7, 8] khas karawitan Jawa & Bali adalah...",
            PromptEn = "The 5-note scale [0, 1, 3, 7, 8] iconic in Javanese & Balinese gamelan is...",
            Detail = "C - Db - Eb - G - Ab", Ratio = "Pentatonik 5 Nada",
            Semitones = new[] { 0, 1, 3, 7, 8 },
            OptionsId = new[] { "Tangga Nada Pelog", "Tangga Nada Blues", "Mode Dorian", "Kromatik" },
            OptionsEn = new[] { "Pelog Scale", "Blues Scale", "Dorian Mode", "Chromatic" },
            CorrectIndex = 0,
            ExplainId = "Pelog adalah laras tradisional Nusantara dengan nuansa khidmat dan eksotis.",
            ExplainEn = "Pelog is a signature Indonesian gamelan scale featuring expressive half-step tension.",
        },
        new()
        {
            PromptId = "Nada standar konser internasional A4 memiliki frekuensi...",
            PromptEn = "International concert pitch standard A4 vibrates at...",
            Detail = "MIDI #69 · Standar ISO 16", Ratio = "1 : 1 (Ref)",
            Semitones = new[] { 9 },
            OptionsId = new[] { "256.00 Hz", "432.00 Hz", "440.00 Hz", "523.25 Hz" },
            OptionsEn = new[] { "256.00 Hz", "432.00 Hz", "440.00 Hz", "523.25 Hz" },
            CorrectIndex = 2,
            ExplainId = "ISO 16 menetapkan A4 = 440 Hz sebagai acuan penalaan orkestra dan synthesizer digital.",
            ExplainEn = "ISO 16 establishes A4 = 440 Hz as the standard tuning reference worldwide.",
        },
    };

    // Equal temperament 12-TET: f(midi) = 440 * 2^((midi - 69) / 12)
    public static double MidiToFreq(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

    public static string MidiName(int midi)
    {
        int pc = ((midi % 12) + 12) % 12;
        int oct = midi / 12 - 1;
        return $"{NoteNames[pc]}{oct}";
    }

    public static int[] ChordMidiNotes(int rootPc, int chordIdx)
    {
        int baseMidi = 60 + (rootPc % 12); // C4..B4
        var semi = Chords[Math.Clamp(chordIdx, 0, Chords.Length - 1)].Semitones;
        var res = new int[semi.Length];
        for (int i = 0; i < semi.Length; i++) res[i] = baseMidi + semi[i];
        return res;
    }

    public static HashSet<int> ScalePitchClasses(int rootPc, int scaleIdx)
    {
        var set = new HashSet<int>();
        foreach (int s in Scales[Math.Clamp(scaleIdx, 0, Scales.Length - 1)].Semitones)
            set.Add((rootPc + s) % 12);
        return set;
    }

    // Synthesize 16-bit 44.1 kHz Mono PCM WAV playing arpeggio + sustained harmonic chord!
    public static string ExportChordWav(string path, int rootPc, int chordIdx, int bpm = 110)
    {
        const int sr = 44100;
        var midi = ChordMidiNotes(rootPc, chordIdx);
        double beatSec = 60.0 / Math.Clamp(bpm, 60, 200);
        double totalSec = Math.Clamp(beatSec * 3.0, 1.2, 2.5);
        int samples = (int)(sr * totalSec);
        short[] pcm = new short[samples];

        double[] freqs = new double[midi.Length];
        for (int k = 0; k < midi.Length; k++) freqs[k] = MidiToFreq(midi[k]);

        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            double mix = 0;
            for (int k = 0; k < freqs.Length; k++)
            {
                double start = k * 0.14;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt / 0.015) * Math.Exp(-dt * 1.8);
                double f = freqs[k];
                double tone = 0.65 * Math.Sin(2 * Math.PI * f * dt)
                            + 0.25 * Math.Sin(2 * Math.PI * f * 2 * dt)
                            + 0.10 * Math.Sin(2 * Math.PI * f * 3 * dt);
                mix += tone * env;
            }
            double norm = Math.Clamp(mix / Math.Max(1.0, freqs.Length * 0.72), -0.95, 0.95);
            pcm[i] = (short)(norm * 32767.0);
        }

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        int dataBytes = samples * 2;
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);     // PCM
        bw.Write((short)1);     // Mono
        bw.Write(sr);
        bw.Write(sr * 2);       // ByteRate
        bw.Write((short)2);     // BlockAlign
        bw.Write((short)16);    // BitsPerSample
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int i = 0; i < samples; i++) bw.Write(pcm[i]);
        return path;
    }
}
