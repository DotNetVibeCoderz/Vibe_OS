using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace KamusNusantara.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    public static void DetectOsLanguage()
    {
        try
        {
            int v = Settings.Get(Settings.LanguageKey);
            Current = v == 1 ? Lang.En : Lang.Id;
        }
        catch { Current = Lang.Id; }
    }

    static readonly Dictionary<string, (string Id, string En)> Dict = new()
    {
        ["app.title"]     = ("KamusNusantara — Kamus Offline KBBI & EN↔ID", "KamusNusantara — Offline KBBI & EN↔ID Dictionary"),
        ["tab.search"]    = ("Kamus", "Dictionary"),
        ["tab.wotd"]      = ("Kata Hari Ini", "Word of the Day"),
        ["tab.bookmarks"] = ("Markah", "Bookmarks"),
        ["cat.all"]       = ("Semua", "All"),
        ["cat.kbbi"]      = ("KBBI", "KBBI"),
        ["cat.enid"]      = ("EN↔ID", "EN↔ID"),
        ["cat.tech"]      = ("Teknologi", "Tech"),
        ["cat.sci"]       = ("Sains", "Science"),
        ["search.hint"]   = ("Cari kata Indonesia, English, atau sinonim...", "Search Indonesian, English, or synonyms..."),
        ["theme.light"]   = ("Terang", "Light"),
        ["theme.dark"]    = ("Gelap", "Dark"),
        ["btn.bookmark"]  = ("★ Markah", "★ Bookmark"),
        ["btn.bookmarked"]= ("★ Tersimpan", "★ Saved"),
        ["lbl.trans"]     = ("PADANAN / TERJEMAHAN", "TRANSLATION / EQUIVALENT"),
        ["lbl.def_id"]    = ("DEFINISI (BAHASA INDONESIA)", "DEFINITION (INDONESIAN)"),
        ["lbl.def_en"]    = ("DEFINITION (ENGLISH)", "DEFINITION (ENGLISH)"),
        ["lbl.syn"]       = ("SINONIM", "SYNONYMS"),
        ["lbl.ant"]       = ("ANTONIM", "ANTONYMS"),
        ["lbl.example"]   = ("CONTOH KALIMAT", "USAGE EXAMPLES"),
        ["lbl.wotd"]      = ("KATA PILIHAN HARI INI · 27 DESEMBER 2026", "WORD OF THE DAY · DECEMBER 27, 2026"),
        ["lbl.fuzzy"]     = ("Saran pencarian mirip (Fuzzy Levenshtein):", "Closest fuzzy suggestions (Levenshtein):"),
        ["empty.bm"]      = ("Belum ada kata yang ditandai. Klik ★ Markah pada kata mana pun.", "No bookmarked words yet. Click ★ Bookmark on any word."),
        ["stat.entries"]  = ("entri luring", "offline entries"),
        ["stat.saved"]    = ("markah", "bookmarks"),
        ["toast.bm_add"]  = ("Ditambahkan ke Markah", "Added to Bookmarks"),
        ["toast.bm_rem"]  = ("Dihapus dari Markah", "Removed from Bookmarks"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
