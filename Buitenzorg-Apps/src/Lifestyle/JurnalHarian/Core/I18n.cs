namespace JurnalHarian.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "JurnalHarian";
    public static string Subtitle => T("Buku Harian Pribadi, Suasana Hati & Syukur", "Private Daily Diary, Mood & Gratitude Studio");
    public static string NewEntry => T("+ Tulis Baru", "+ New Entry");
    public static string SaveBtn => T("Simpan .JRN", "Save .JRN");
    public static string ExportMd => T("Ekspor .MD", "Export .MD");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string EntriesSec => T("LINIMASA CATATAN", "JOURNAL TIMELINE");
    public static string FilterAll => T("Semua", "All");
    public static string MoodSec => T("SUASANA HATI HARI INI", "TODAY'S MOOD");
    public static string TitleLbl => T("Judul Catatan:", "Entry Title:");
    public static string BodyLbl => T("Refleksi & Cerita Hari Ini:", "Daily Reflection & Story:");
    public static string GratitudeLbl => T("Syukur Hari Ini:", "Gratitude Highlight:");
    public static string ApplyEdit => T("Terapkan Perubahan", "Apply Changes");
    public static string MoodDist => T("JEJAK SUASANA HATI", "MOOD SPECTRUM");
    public static string WordsSuffix => T(" kata", " words");
    public static string StreakLbl => T("Beruntun", "Streak");
    public static string SavedJrn => T("Jurnal disimpan ke ", "Journal saved to ");
    public static string ExportedMd => T("Markdown diekspor ke ", "Markdown exported to ");
    public static string FooterNote => T("100% privat & tersimpan lokal · Tanpa sinkronisasi cloud", "100% private & stored locally · Zero cloud tracking");

    public static string MoodName(JournalMood m) => m switch
    {
        JournalMood.Joyful     => T("Bahagia", "Joyful"),
        JournalMood.Calm       => T("Tenang", "Calm"),
        JournalMood.Focused    => T("Fokus", "Focused"),
        JournalMood.Reflective => T("Reflektif", "Reflective"),
        JournalMood.Tired      => T("Lelah", "Tired"),
        _                      => m.ToString(),
    };

    public static string MoodTag(JournalMood m) => m switch
    {
        JournalMood.Joyful     => "JOY",
        JournalMood.Calm       => "CLM",
        JournalMood.Focused    => "FCS",
        JournalMood.Reflective => "RFL",
        JournalMood.Tired      => "TRD",
        _                      => "MOD",
    };
}
