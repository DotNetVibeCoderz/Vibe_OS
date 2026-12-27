# KunciBrankas (`v1.0.0`)

**Pengelola Kata Sandi Terenkripsi 100% Offline & Autentikator 2FA TOTP (RFC 6238) resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)** dan `Buitenzorg.UI`.

![KunciBrankas Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.kuncibrankas` |
| **Kategori** | `Security` (`UTILITY`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS (implementasi murni FIPS 180-4 SHA-256, HMAC-SHA256, PBKDF2, RFC 6238 TOTP, dan *Encrypt-then-MAC* `.KBR`) |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Obsidian Vault*) & Terang (*Silver Slate*) |
| **Paket Installer** | [`packages/Security/KunciBrankas/kuncibrankas.bzpkg`](../../../packages/Security/KunciBrankas/kuncibrankas.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Enkripsi Terotentikasi 100% Offline (`.KBR`)**: Derivasi kunci **PBKDF2-HMAC-SHA256** dengan garam (*salt*) 128-bit & *nonce* 128-bit, enkripsi aliran CTR berbasis HMAC-SHA256, serta verifikasi integritas **Encrypt-then-MAC** (menolak otomatis sandi salah maupun berkas yang dimodifikasi 1 bit sekalipun).
- **Autentikator 2FA TOTP Langsung (RFC 6238)**: Menghasilkan kode 6 digit standar Google Authenticator / Authy dari rahasia Base32 dengan bilah hitung mundur 30 detik secara offline.
- **Generator Kata Sandi Kriptografis & Meter Entropi**: Atur panjang 12–32 karakter, sakelar `A-Z`, `a-z`, `0-9`, `!@#`, lengkap kalkulator entropi bit (*Sangat Kuat / Kuat / Lemah*).
- **Pengorganisasian & Penguncian Cepat**: Pencarian instan, 4 kategori (*Login*, *Keuangan*, *Server*, *Catatan*), salin ke papan klip, sakelar *Lihat/Tutup* sandi, dan layar kunci brankas (*Master Password*).

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Brankas Sandi + Detail 2FA Langsung (Gelap · ID) | Autentikator 2FA TOTP RFC 6238 (Gelap · ID) |
|---|---|
| ![Vault Dark](docs/screenshot/01-vault-dark.png) | ![TOTP Dark](docs/screenshot/02-totp-dark.png) |
| **Password Generator & Entropy (Dark · English)** | **Brankas Sandi — Tema Terang (ID)** |
| ![Generator EN](docs/screenshot/03-generator-en.png) | ![Vault Light](docs/screenshot/04-vault-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Kriptografi](docs/architecture.md)
- [Panduan Pengguna](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
