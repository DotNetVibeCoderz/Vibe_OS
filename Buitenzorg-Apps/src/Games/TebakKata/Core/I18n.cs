using System.Collections.Generic;

namespace TebakKata.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("TebakKata — Teka-Teki 5 Huruf", "TebakKata — 5-Letter Word Puzzle"),
        ["mode.daily"]     = ("Harian", "Daily"),
        ["mode.free"]      = ("Bebas", "Free Play"),
        ["btn.hint"]       = ("Petunjuk", "Hint"),
        ["btn.new"]        = ("Kata Baru", "New Word"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["banner.daily"]   = ("TANTANGAN HARIAN KATLA (ID)", "DAILY WORDLE CHALLENGE (EN)"),
        ["banner.free"]    = ("MODE BEBAS — TEBAK 5 HURUF", "FREE PLAY — GUESS 5 LETTERS"),
        ["sec.stats"]      = ("STATISTIK PEMAIN", "PLAYER STATISTICS"),
        ["sec.dist"]       = ("DISTRIBUSI TEBAKAN (1-6)", "GUESS DISTRIBUTION (1-6)"),
        ["sec.legend"]     = ("PANDUAN WARNA", "COLOR GUIDE"),
        ["sec.clue"]       = ("PETUNJUK KATA", "WORD CLUE"),
        ["stat.played"]    = ("Main", "Played"),
        ["stat.winpct"]    = ("Menang", "Win %"),
        ["stat.streak"]    = ("Beruntun", "Streak"),
        ["stat.best"]      = ("Terbaik", "Best"),
        ["leg.exact"]      = ("Huruf tepat di posisi benar", "Letter in exact right spot"),
        ["leg.present"]    = ("Huruf ada, tapi posisi lain", "Letter in word, wrong spot"),
        ["leg.absent"]     = ("Huruf tidak ada di kata", "Letter not in target word"),
        ["clue.hidden"]    = ("Klik 'Petunjuk' untuk melihat kategori kata", "Click 'Hint' to reveal the word category"),
        ["clue.cat"]       = ("Kategori:", "Category:"),
        ["clue.letter"]    = ("Huruf ke-", "Letter #"),
        ["msg.short"]      = ("Isi lengkap 5 huruf dulu!", "Fill all 5 letters first!"),
        ["msg.invalid"]    = ("Gunakan kata 5 huruf valid (mengandung vokal)", "Enter a valid 5-letter word (with vowel)"),
        ["msg.won"]        = ("Luar biasa! Kata terjawab:", "Brilliant! Solved:"),
        ["msg.lost"]       = ("Kesempatan habis! Jawaban:", "Out of tries! Answer:"),
        ["msg.hint_cat"]   = ("Petunjuk kategori dibuka!", "Category clue revealed!"),
        ["msg.hint_pos"]   = ("Satu huruf dibuka sebagai petunjuk!", "One letter revealed as hint!"),
        ["msg.new"]        = ("Teka-teki baru siap dimainkan!", "New puzzle ready!"),
        ["status.tail"]    = ("Kamus Luring 160 Kata (ID/EN) · Statistik .TKT", "Offline 160-Word Lexicon (ID/EN) · .TKT Stats"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
