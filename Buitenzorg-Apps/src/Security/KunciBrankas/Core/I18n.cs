using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace KunciBrankas.Core;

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
        ["app.title"]       = ("KunciBrankas — Brankas Sandi & 2FA TOTP", "KunciBrankas — Password Vault & 2FA TOTP"),
        ["tab.vault"]       = ("Brankas", "Vault"),
        ["tab.totp"]        = ("2FA TOTP", "2FA TOTP"),
        ["tab.gen"]         = ("Generator", "Generator"),
        ["cat.all"]         = ("Semua", "All"),
        ["cat.login"]       = ("Login", "Logins"),
        ["cat.finance"]     = ("Keuangan", "Finance"),
        ["cat.server"]      = ("Server", "Servers"),
        ["cat.note"]        = ("Catatan", "Notes"),
        ["btn.lock"]        = ("Kunci", "Lock"),
        ["btn.unlock"]      = ("Buka Brankas", "Unlock Vault"),
        ["btn.copy"]        = ("Salin", "Copy"),
        ["btn.reveal"]      = ("Lihat", "Reveal"),
        ["btn.hide"]        = ("Tutup", "Hide"),
        ["btn.add"]         = ("+ Tambah Entri", "+ Add Entry"),
        ["btn.regen"]       = ("Buat Ulang", "Regenerate"),
        ["btn.save"]        = ("Simpan .KBR", "Save .KBR"),
        ["theme.light"]     = ("Terang", "Light"),
        ["theme.dark"]      = ("Gelap", "Dark"),
        ["search.hint"]     = ("Cari akun, domain, atau catatan...", "Search accounts, domains, or notes..."),
        ["lock.title"]      = ("Brankas Terenkripsi Terkunci", "Encrypted Vault Locked"),
        ["lock.sub"]        = ("PBKDF2-HMAC-SHA256 · Encrypt-then-MAC · 100% Offline", "PBKDF2-HMAC-SHA256 · Encrypt-then-MAC · 100% Offline"),
        ["lock.hint"]       = ("Masukkan sandi utama (demo: buitenzorg2026)...", "Enter master password (demo: buitenzorg2026)..."),
        ["lbl.user"]        = ("NAMA PENGGUNA / EMAIL", "USERNAME / EMAIL"),
        ["lbl.pass"]        = ("KATA SANDI", "PASSWORD"),
        ["lbl.url"]         = ("SITUS / HOST", "WEBSITE / HOST"),
        ["lbl.totp"]        = ("KODE 2FA TOTP (RFC 6238)", "2FA TOTP CODE (RFC 6238)"),
        ["lbl.notes"]       = ("CATATAN AMAN", "SECURE NOTES"),
        ["lbl.entropy"]     = ("Entropi Sandi", "Password Entropy"),
        ["lbl.length"]      = ("Panjang", "Length"),
        ["str.strong"]      = ("Sangat Kuat", "Very Strong"),
        ["str.good"]        = ("Kuat", "Strong"),
        ["str.weak"]        = ("Lemah", "Weak"),
        ["totp.title"]      = ("Autentikator 2FA TOTP Langsung (RFC 6238)", "Live 2FA TOTP Authenticator (RFC 6238)"),
        ["totp.sub"]        = ("Kode 6 digit diperbarui otomatis setiap 30 detik secara offline.", "6-digit codes refresh automatically every 30 seconds offline."),
        ["gen.title"]       = ("Generator Kata Sandi Kriptografis", "Cryptographic Password Generator"),
        ["toast.copied"]    = ("Disalin ke papan klip", "Copied to clipboard"),
        ["toast.saved"]     = ("Brankas terenkripsi disimpan:", "Encrypted vault saved:"),
        ["toast.unlocked"]  = ("Brankas dibuka", "Vault unlocked"),
        ["toast.badpass"]   = ("Sandi utama salah atau berkas korup!", "Wrong master password or tampered vault!"),
        ["toast.added"]     = ("Entri baru ditambahkan", "New vault entry added"),
        ["status.cipher"]   = ("Terenkripsi PBKDF2-SHA256 + HMAC-SHA256 · 100% Offline", "Encrypted PBKDF2-SHA256 + HMAC-SHA256 · 100% Offline"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
