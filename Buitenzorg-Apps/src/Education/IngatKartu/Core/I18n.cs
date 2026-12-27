using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace IngatKartu.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = DetectOsLang();
    public static bool IsEn => Current == Lang.En;

    public static Lang DetectOsLang()
    {
        try { return Settings.Get(Settings.LanguageKey) == 1 ? Lang.En : Lang.Id; }
        catch { return Lang.Id; }
    }

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]         = ("IngatKartu — Studio Flashcard SM-2", "IngatKartu — SM-2 Flashcard Studio"),
        ["tab.decks"]         = ("Dek Kartu", "Decks"),
        ["tab.study"]         = ("Belajar", "Study"),
        ["tab.manage"]        = ("Kelola", "Manage"),
        ["tab.stats"]         = ("Statistik", "Stats"),
        ["hero.eyebrow"]      = ("SPACED REPETITION · ALGORITMA SM-2", "SPACED REPETITION · SM-2 ENGINE"),
        ["hero.title"]        = ("Siap mengasah ingatan hari ini?", "Ready to sharpen your memory today?"),
        ["hero.done"]         = ("Semua kartu jatuh tempo hari ini tuntas!", "All due cards for today are complete!"),
        ["hero.streak"]       = ("Streak", "Streak"),
        ["hero.days"]         = ("hari", "days"),
        ["hero.due"]          = ("Jatuh Tempo", "Due Today"),
        ["hero.reviewed"]     = ("Diulas Hari Ini", "Reviewed Today"),
        ["hero.retention"]    = ("Retensi", "Retention"),
        ["deck.study"]        = ("Mulai Belajar", "Study Now"),
        ["deck.cards"]        = ("kartu", "cards"),
        ["deck.due"]          = ("jatuh tempo", "due"),
        ["deck.mastered"]     = ("dikuasai", "mastered"),
        ["deck.new"]          = ("+ Dek Baru", "+ New Deck"),
        ["study.flip_mode"]   = ("Mode Balik", "Flip Mode"),
        ["study.quiz_mode"]   = ("Mode Ketik", "Type Quiz"),
        ["study.show_answer"] = ("Tampilkan Jawaban  [Spasi]", "Show Answer  [Space]"),
        ["study.hint"]        = ("Petunjuk", "Hint"),
        ["study.front"]       = ("PERTANYAAN / DEPAN", "PROMPT / FRONT"),
        ["study.back"]        = ("JAWABAN / BELAKANG", "ANSWER / BACK"),
        ["study.type_ph"]     = ("Ketik jawabanmu di sini lalu tekan Cek...", "Type your answer here then press Check..."),
        ["study.check"]       = ("Cek Jawaban", "Check Answer"),
        ["study.match_ok"]    = ("Tepat! Jawaban cocok.", "Exact match! Well done."),
        ["study.match_no"]    = ("Hampir — bandingkan dengan jawaban benar:", "Compare with the correct answer:"),
        ["study.empty"]       = ("Hebat! Tidak ada kartu tersisa di dek ini. Ulangi semua kartu?", "Awesome! No due cards left in this deck. Practice all cards again?"),
        ["study.practice"]    = ("Latihan Bebas", "Free Practice"),
        ["rate.again"]        = ("1 · Ulang", "1 · Again"),
        ["rate.hard"]         = ("2 · Sulit", "2 · Hard"),
        ["rate.good"]         = ("3 · Baik", "3 · Good"),
        ["rate.easy"]         = ("4 · Mudah", "4 · Easy"),
        ["manage.title"]      = ("Editor Kartu & Dek", "Deck & Card Editor"),
        ["manage.front_ph"]   = ("Teks depan (pertanyaan / kosakata)...", "Front side (question / prompt)..."),
        ["manage.back_ph"]    = ("Teks belakang (jawaban / terjemahan)...", "Back side (answer / translation)..."),
        ["manage.note_ph"]    = ("Catatan / contoh kalimat (opsional)...", "Note / example sentence (optional)..."),
        ["manage.add"]        = ("+ Tambah Kartu", "+ Add Card"),
        ["manage.del"]        = ("Hapus Kartu", "Delete Card"),
        ["manage.csv"]        = ("Ekspor CSV", "Export CSV"),
        ["stats.title"]       = ("Analitik & Konsistensi Belajar", "Learning Analytics & Consistency"),
        ["stats.heatmap"]     = ("Aktivitas 7 Minggu Terakhir", "Last 7 Weeks Activity"),
        ["stats.maturity"]    = ("Distribusi Penguasaan Kartu", "Card Mastery Breakdown"),
        ["stats.new"]         = ("Baru", "New"),
        ["stats.learning"]    = ("Belajar", "Learning"),
        ["stats.young"]       = ("Muda", "Young"),
        ["stats.mature"]      = ("Matang", "Mature"),
        ["stats.total"]       = ("Total Kartu", "Total Cards"),
        ["toast.added"]       = ("Kartu baru ditambahkan", "New card added"),
        ["toast.deleted"]     = ("Kartu dihapus", "Card deleted"),
        ["toast.csv"]         = ("Dek diekspor ke", "Deck exported to"),
        ["toast.saved"]       = ("Progres tersimpan", "Progress saved"),
        ["theme.dark"]        = ("Gelap", "Dark"),
        ["theme.light"]       = ("Terang", "Light"),
    };

    public static string T(string key) => Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
