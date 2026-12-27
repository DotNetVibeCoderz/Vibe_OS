namespace PotongAudio.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "PotongAudio";
    public static string Subtitle => T("Pemotong Waveform & Studio DSP Audio", "Waveform Trimmer & Audio DSP Studio");
    public static string TrimApply => T("Potong Pilihan", "Trim Selection");
    public static string Normalize => T("Normalisasi -1dB", "Normalize -1dB");
    public static string FadeEdges => T("Fade In/Out", "Fade In/Out");
    public static string Reverse => T("Balik Audio", "Reverse");
    public static string ResetBtn => T("Muat Ulang", "Reset");
    public static string ExportWav => T("Ekspor .WAV", "Export .WAV");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string PresetsSec => T("KLIP AUDIO STUDIO", "STUDIO AUDIO CLIPS");
    public static string TrimCtrlSec => T("KONTROL BATAS POTONG (IN / OUT)", "TRIM REGION CONTROLS (IN / OUT)");
    public static string WaveSec => T("WAVEFORM PEAK & RMS (SKIA · KLIK/SERET UNTUK PILIH RENTANG)", "PEAK & RMS WAVEFORM (SKIA · CLICK/DRAG TO SET RANGE)");
    public static string DspSec => T("PROSESOR EFEK DSP", "DSP EFFECTS CHAIN");
    public static string DurLbl => T("Durasi Total", "Total Duration");
    public static string SelLbl => T("Rentang Pilihan", "Selected Span");
    public static string PeakLbl => T("Puncak (Peak)", "Peak Level");
    public static string RmsLbl => T("Kekerasan (RMS)", "RMS Loudness");
    public static string FormatLbl => T("Format PCM", "PCM Format");
    public static string ExportToast => T("Audio hasil potong disimpan ke ", "Trimmed WAV exported to ");
    public static string FooterHint => T("DSP 32-bit float -> 16-bit PCM WAV · Klik kiri/kanan pada gelombang untuk geser batas", "32-bit float DSP -> 16-bit PCM WAV · Drag on waveform to adjust trim region");

    public static string ClipName(int i) => i switch
    {
        0 => T("Jingle Buitenzorg (2.4s)", "Buitenzorg Jingle (2.4s)"),
        1 => T("Demo Podcast Vokal (3.0s)", "Voice Podcast Demo (3.0s)"),
        _ => T("Ketukan Perkusi (2.2s)", "Percussion Groove (2.2s)"),
    };
}
