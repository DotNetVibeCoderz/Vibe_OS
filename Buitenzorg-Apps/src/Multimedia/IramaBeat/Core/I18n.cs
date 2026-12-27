using System.Collections.Generic;

namespace IramaBeat.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]     = ("IramaBeat — Studio Drum & Sequencer 16-Langkah", "IramaBeat — 16-Step Drum & Beat Studio"),
        ["grv.lofi"]      = ("Lo-Fi", "Lo-Fi"),
        ["grv.house"]     = ("House", "House"),
        ["grv.nusantara"] = ("Nusantara", "Nusantara"),
        ["grv.synth"]     = ("Synthwave", "Synthwave"),
        ["btn.play"]      = ("Putar", "Play"),
        ["btn.stop"]      = ("Henti", "Stop"),
        ["btn.clear"]     = ("Bersih", "Clear"),
        ["btn.save"]      = ("Simpan .IRM", "Save .IRM"),
        ["btn.wav"]       = ("Ekspor WAV", "Export WAV"),
        ["theme.dark"]    = ("Gelap", "Dark"),
        ["theme.light"]   = ("Terang", "Light"),
        ["sec.wave"]      = ("OSILOSKOP GELOMBANG & SPEKTRUM AUDIO PCM 44.1 KHZ", "LIVE 44.1 KHZ PCM WAVEFORM & SPECTRUM VISUALIZER"),
        ["sec.grid"]      = ("SEQUENCER 16-LANGKAH (KLIK PAD UNTUK AKTIFKAN KETUKAN)", "16-STEP BEAT SEQUENCER (CLICK PADS TO TOGGLE HITS)"),
        ["lbl.tempo"]     = ("TEMPO", "TEMPO"),
        ["lbl.active"]    = ("KETUKAN", "HITS"),
        ["lbl.step"]      = ("LANGKAH", "STEP"),
        ["lbl.len"]       = ("DURASI 2-BAR", "2-BAR LENGTH"),
        ["toast.saved"]   = ("Pola tersimpan:", "Pattern saved:"),
        ["toast.wav"]     = ("Audio PCM WAV diekspor:", "PCM WAV exported:"),
        ["status.tail"]   = ("Synthesizer PCM 16-Bit · 44.1 kHz · 100% Luring .IRM & .WAV", "16-Bit PCM Synth · 44.1 kHz · 100% Offline .IRM & .WAV"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
