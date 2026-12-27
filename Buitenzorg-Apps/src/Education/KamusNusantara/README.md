# KamusNusantara (`v1.0.0`)

**Kamus 100% Offline KBBI, Inggris↔Indonesia, Istilah Teknologi & Sains dengan Pencarian Fuzzy Levenshtein resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)** dan `Buitenzorg.UI`.

![KamusNusantara Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.kamusnusantara` |
| **Kategori** | `Education` (`EDUCATION`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Midnight Sapphire*) & Terang (*Ivory Library*) |
| **Paket Installer** | [`packages/Education/KamusNusantara/kamusnusantara.bzpkg`](../../../packages/Education/KamusNusantara/kamusnusantara.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Pustaka Leksikal 4 Bidang (100% Luring)**: Mencakup **KBBI baku**, **EN ↔ ID akademik/harian**, **Istilah Teknologi & Sistem Operasi**, serta **Sains**, lengkap dengan fonetik **IPA**, kelas kata, definisi ganda ID & EN, sinonim, antonim, dan contoh kalimat dwibahasa.
- **Pencarian Instan & Fuzzy Levenshtein**: Menemukan kecocokan persis, awalan, terjemahan, sinonim, sekaligus menyarankan koreksi otomatis ketika ada salah ketik (*edit distance ≤ 2*, mis. `Nusantaro → Nusantara`).
- **Kata Hari Ini & Markah**: Tab *Word of the Day* deterministik dan penyimpanan kata favorit ke `/disk/APPDATA/KAMUS/KAMUS.DAT`.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Pencarian Kamus KBBI — Nusantara (Gelap · ID) | Kata Hari Ini / Word of the Day (Gelap · ID) |
|---|---|
| ![Search Dark](docs/screenshot/01-search-dark.png) | ![WotD Dark](docs/screenshot/02-wotd-dark.png) |
| **EN↔ID Dictionary — Resilience (Dark · English)** | **Kamus Teknologi — Kernel (Mode Terang · ID)** |
| ![Search EN](docs/screenshot/03-search-en.png) | ![Search Light](docs/screenshot/04-search-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
