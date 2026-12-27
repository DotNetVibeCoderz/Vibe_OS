using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace Catur.Core;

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
        ["app.title"]        = ("Catur Nusantara — FIDE & AI", "Catur Nusantara — FIDE Chess & AI"),
        ["mode.ai"]          = ("Lawan AI", "vs AI"),
        ["mode.local"]       = ("2 Pemain", "2P Local"),
        ["mode.puzzle"]      = ("Teka-Teki", "Puzzles"),
        ["board.wood"]       = ("Jati", "Teak"),
        ["board.emerald"]    = ("Zamrud", "Emerald"),
        ["board.slate"]      = ("Batu", "Slate"),
        ["player.white"]     = ("Putih", "White"),
        ["player.black"]     = ("Hitam", "Black"),
        ["player.ai"]        = ("Mesin AI", "AI Engine"),
        ["player.you"]       = ("Anda", "You"),
        ["turn.white"]       = ("Giliran Putih", "White to move"),
        ["turn.black"]       = ("Giliran Hitam", "Black to move"),
        ["status.check"]     = ("SKAK!", "CHECK!"),
        ["status.mate_w"]    = ("SKAKMAT — Putih Menang!", "CHECKMATE — White Wins!"),
        ["status.mate_b"]    = ("SKAKMAT — Hitam Menang!", "CHECKMATE — Black Wins!"),
        ["status.stale"]     = ("REMIS — Pat (Stalemate)", "DRAW — Stalemate"),
        ["status.draw50"]    = ("REMIS — Aturan 50 Langkah", "DRAW — 50-Move Rule"),
        ["status.drawmat"]   = ("REMIS — Materi Tidak Cukup", "DRAW — Insufficient Material"),
        ["status.time_w"]    = ("WAKTU HABIS — Putih Menang!", "TIME OUT — White Wins!"),
        ["status.time_b"]    = ("WAKTU HABIS — Hitam Menang!", "TIME OUT — Black Wins!"),
        ["status.thinking"]  = ("AI sedang berpikir...", "AI thinking..."),
        ["lvl.title"]        = ("Tingkat AI", "AI Level"),
        ["lvl.1"]            = ("Pemula", "Novice"),
        ["lvl.2"]            = ("Santai", "Casual"),
        ["lvl.3"]            = ("Klub", "Club"),
        ["lvl.4"]            = ("Master", "Master"),
        ["clock.title"]      = ("Jam Catur", "Chess Clock"),
        ["moves.title"]      = ("Notasi Langkah (SAN)", "Move History (SAN)"),
        ["moves.empty"]      = ("Klik bidak untuk memulai langkah pertama.", "Click a piece to play the opening move."),
        ["btn.new"]          = ("Baru", "New"),
        ["btn.undo"]         = ("Urung", "Undo"),
        ["btn.hint"]         = ("Petunjuk", "Hint"),
        ["btn.flip"]         = ("Putar", "Flip"),
        ["btn.pgn"]          = ("PGN", "PGN"),
        ["promo.title"]      = ("Pilih Promosi Bidak", "Choose Promotion Piece"),
        ["puz.header"]       = ("TEKA-TEKI SKAKMAT", "CHECKMATE PUZZLE"),
        ["puz.solved"]       = ("Benar! Skakmat terpecahkan!", "Solved! Brilliant checkmate!"),
        ["puz.try"]          = ("Belum skakmat — coba lagi atau klik Petunjuk.", "Not mate yet — retry or click Hint."),
        ["puz.next"]         = ("Berikutnya →", "Next →"),
        ["puz.prev"]         = ("← Sebelum", "← Prev"),
        ["toast.pgn"]        = ("PGN tersimpan ke", "PGN saved to"),
        ["toast.hint"]       = ("Saran langkah:", "Suggested move:"),
        ["theme.dark"]       = ("Gelap", "Dark"),
        ["theme.light"]      = ("Terang", "Light"),
    };

    public static string T(string key) => Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
