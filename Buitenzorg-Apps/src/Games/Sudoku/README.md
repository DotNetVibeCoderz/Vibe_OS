# Sudoku (`v1.0.0`)

**Studio Sudoku Klasik 9×9, Generator Solusi Tunggal & Tantangan Harian resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)** dan `Buitenzorg.UI`.

![Sudoku Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.sudoku` |
| **Kategori** | `Games` (`GAME`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Midnight Botanical Slate*) & Terang (*Paper Ivory*) |
| **Paket Installer** | [`packages/Games/Sudoku/sudoku.bzpkg`](../../../packages/Games/Sudoku/sudoku.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Generator Papan Solusi Tunggal (*Unique Solution*)**: Setiap papan baru diuji oleh solver *backtracking* MRV (`CountSolutions(limit: 2) == 1`) sehingga dijamin dapat diselesaikan secara logis tanpa tebak-tebakan.
- **4 Tingkat Kesulitan + Tantangan Harian**: *Mudah (42 petunjuk)*, *Sedang (35)*, *Sulit (29)*, *Ahli (26)*, serta ***Harian (Daily Puzzle)*** deterministik.
- **Mode Catatan Pensil 3×3 (*Pencil Marks*)**: Simpan kandidat angka `1–9` per sel dalam kisi mini 3×3 dengan pembersihan otomatis catatan pada baris/kolom/kotak saat angka diisi.
- **Sorotan Cerdas & Deteksi Konflik**: Menyorot baris, kolom, kotak 3×3, angka kembar, serta konflik secara instan.
- **Petunjuk Cerdas MRV (`H`), Urung Multi-Langkah (`Z`), Papan Angka & Statistik**: Dilengkapi tombol angka 3×3 dengan penghitung sisa per digit, timer langsung, dan rekor tercepat di `/disk/APPDATA/SUDOKU/STATS.SDK`.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Mode Sedang + Catatan Pensil 3×3 (Gelap · ID) | Tantangan Harian / Daily Puzzle (Gelap · ID) |
|---|---|
| ![Medium Notes Dark](docs/screenshot/01-medium-notes-dark.png) | ![Daily Dark](docs/screenshot/02-daily-dark.png) |
| **Hard Mode + Notes (Dark · English)** | **Mode Sedang (Mode Terang · ID)** |
| ![Hard EN](docs/screenshot/03-hard-en.png) | ![Medium Light](docs/screenshot/04-medium-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis & Solver MRV](docs/architecture.md)
- [Panduan Pengguna & Pintasan Keyboard](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
