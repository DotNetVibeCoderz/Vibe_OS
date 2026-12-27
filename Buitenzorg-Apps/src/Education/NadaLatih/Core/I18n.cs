namespace NadaLatih.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "NadaLatih";
    public static string Subtitle => T("Teori Musik, Piano Interaktif & Latih Pendengaran", "Music Theory, Interactive Piano & Ear Trainer");
    public static string TabPiano => T("Piano & Akor", "Piano & Chords");
    public static string TabEar => T("Kuis Teori & Interval", "Interval & Ear Quiz");
    public static string ExportWav => T("Ekspor .WAV", "Export .WAV");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string RootSec => T("NADA DASAR (ROOT)", "ROOT NOTE");
    public static string ChordSec => T("JENIS AKOR (HIGHLIGHT EMAS)", "CHORD TYPE (GOLD HIGHLIGHT)");
    public static string ScaleSec => T("TANGGA NADA (HIGHLIGHT UNGU)", "SCALE MODE (VIOLET HIGHLIGHT)");
    public static string WaveSec => T("GELOMBANG HARMONIK & FREKUENSI (SKIA · A4 = 440 Hz)", "HARMONIC WAVEFORM & FREQUENCIES (SKIA · A4 = 440 Hz)");
    public static string KeysSec => T("PIANO INTERAKTIF 2 OKTAF (KLIK TUTS UNTUK GANTI NADA DASAR)", "2-OCTAVE INTERACTIVE PIANO (CLICK ANY KEY TO SET ROOT)");
    public static string TempoLbl => T("Metronom:", "Metronome:");
    public static string NotesLbl => T("Nada Akor:", "Chord Notes:");
    public static string ScaleNotesLbl => T("Tangga Nada:", "Scale Notes:");
    public static string WavToast => T("Audio PCM 16-bit diekspor ke ", "16-bit PCM audio exported to ");
    public static string FooterHint => T("Tuning Equal-Temperament 12-TET · A4 = 440.00 Hz · Sintesis PCM 44.1 kHz", "12-TET Equal Temperament · A4 = 440.00 Hz · 44.1 kHz PCM Synth");

    public static string QuizTitle => T("LATIHAN INTERVAL & TEORI MUSIK", "INTERVAL & MUSIC THEORY QUIZ");
    public static string NextQ => T("Soal Berikutnya ->", "Next Question ->");
    public static string CorrectMsg => T("Tepat! Pendengaran & teori harmonik Anda akurat.", "Correct! Sharp harmonic & interval sense.");
    public static string WrongMsg => T("Belum tepat. Jawaban benar: ", "Not quite. Correct answer: ");
    public static string ScoreLbl => T("Skor", "Score");
    public static string RatioLbl => T("Rasio Frekuensi:", "Freq Ratio:");
}
