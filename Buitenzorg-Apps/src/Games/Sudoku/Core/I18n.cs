using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace Sudoku.Core;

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
        ["app.title"]      = ("Sudoku — Studio Logika 9×9", "Sudoku — 9×9 Logic Studio"),
        ["diff.easy"]      = ("Mudah", "Easy"),
        ["diff.medium"]    = ("Sedang", "Medium"),
        ["diff.hard"]      = ("Sulit", "Hard"),
        ["diff.expert"]    = ("Ahli", "Expert"),
        ["diff.daily"]     = ("Harian", "Daily"),
        ["btn.new"]        = ("Baru", "New"),
        ["btn.notes"]      = ("Catatan (N)", "Notes (N)"),
        ["btn.undo"]       = ("Urung (Z)", "Undo (Z)"),
        ["btn.erase"]      = ("Hapus", "Erase"),
        ["btn.hint"]       = ("Petunjuk (H)", "Hint (H)"),
        ["btn.check"]      = ("Cek", "Check"),
        ["theme.light"]    = ("Terang", "Light"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["lbl.time"]       = ("WAKTU", "TIME"),
        ["lbl.mistakes"]   = ("KESALAHAN", "MISTAKES"),
        ["lbl.progress"]   = ("TERISI", "FILLED"),
        ["lbl.numpad"]     = ("PAPAN ANGKA (1–9)", "NUMBER PAD (1–9)"),
        ["lbl.stats"]      = ("STATISTIK", "STATISTICS"),
        ["stat.won"]       = ("Selesai", "Solved"),
        ["stat.hints"]     = ("Petunjuk", "Hints"),
        ["stat.best"]      = ("Tercepat", "Best"),
        ["notes.on"]       = ("Mode Catatan Pensil AKTIF", "Pencil Notes Mode ON"),
        ["notes.off"]      = ("Mode Isi Angka", "Digit Entry Mode"),
        ["win.banner"]     = ("SEMPURNA! SUDOKU TUNTAS!", "PERFECT! SUDOKU SOLVED!"),
        ["toast.hint"]     = ("Petunjuk logis diterapkan di", "Logical hint placed at"),
        ["toast.new"]      = ("Papan baru solusi tunggal siap", "New unique-solution board ready"),
        ["toast.conflict"] = ("Konflik angka terdeteksi", "Digit conflict detected"),
        ["toast.ok"]       = ("Semua angka terisi sudah valid!", "All filled cells are valid!"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
