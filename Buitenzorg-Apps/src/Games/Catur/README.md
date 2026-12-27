# Catur — Catur Nusantara (`v1.0.0`)

**Permainan Catur FIDE Lengkap, Mesin AI Alpha-Beta & Studio Teka-Teki Skakmat resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, dan `System.Drawing` (`RustBCL Skia`).

![Catur Nusantara Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.catur` |
| **Kategori** | `Games` (`GAME`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS (mesin aturan FIDE, AI Negamax Alpha-Beta + Quiescence, bidak vektor Staunton, dan 12 teka-teki kurasi ditulis langsung dalam C#) |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `System.Drawing`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (mengikuti pengaturan OS + toggle `ID`/`EN` instan) |
| **Tema & Papan** | Tema Gelap & Terang + **3 Gaya Papan Turnamen** (*Kayu Jati / Teak Wood*, *Zamrud / Emerald*, *Batu Sabak / Slate*) |
| **Paket Installer** | [`packages/Games/Catur/catur.bzpkg`](../../../packages/Games/Catur/catur.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Aturan FIDE 100% Lengkap**: Langkah legal seluruh bidak, **rokade sisi raja & menteri (`O-O`, `O-O-O`)**, **en passant**, **promosi pion** dengan dialog pemilihan bidak (Menteri/Benteng/Gajah/Kuda), deteksi **skak**, **skakmat**, **pat (*stalemate*)**, aturan **50 langkah**, dan **materi tidak cukup**.
- **Mesin AI Negamax Alpha-Beta + Quiescence (4 Tingkat)**: *Pemula / Novice* (kedalaman 1 + variasi acak ringan), *Santai / Casual* (kedalaman 2), *Klub / Club* (kedalaman 3 + *Piece-Square Tables* & pengurutan MVV-LVA), hingga *Master* (kedalaman 4 + pencarian *quiescence* bebas efek horizon).
- **3 Mode Bermain**:
  - **Lawan AI (*vs AI*)** — Bertanding melawan komputer dengan 4 level kekuatan dan tombol *Petunjuk (Hint)*.
  - **2 Pemain Lokal (*2P Local*)** — Bermain tatap muka di satu perangkat lengkap dengan opsi *Putar Papan (Flip)*.
  - **12 Teka-Teki Skakmat (*Mate-in-1 Puzzles*)** — Koleksi klasik (*Skakmat Baris Belakang*, *Skakmat Pelajar / Scholar*, *Skakmat Tercekik / Smothered*, *Skakmat Arab*, *Skakmat Anastasia*, dll.) dengan validasi otomatis dan pelacak teka-teki terselesaikan.
- **Bidak Staunton Vektor Anti-Aliased**: Dirender langsung via `System.Drawing` (`RustBCL Skia`) dan di-cache per ukuran kotak sehingga tajam tanpa bergantung pada glif Unicode font sistem.
- **Jam Catur, Notasi SAN & Ekspor PGN**: Kontrol waktu `∞`, `3m`, `5m`, `10m`, daftar bidak tertangkap + keunggulan materi (`+1`), riwayat langkah standar **SAN** (`1. e4 e5 2. Nf3 Nc6 ... 8. O-O`), *Urung (Undo)* multi-langkah, serta ekspor notasi ke `/disk/APPDATA/CATUR/GAME.PGN`.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Pembukaan Italia — Papan Jati (Gelap · ID) | Mode Teka-Teki Skakmat — Papan Zamrud (Gelap · ID) |
|---|---|
| ![Opening Wood Dark](docs/screenshot/01-opening-wood-dark.png) | ![Puzzle Emerald Dark](docs/screenshot/02-puzzle-emerald-dark.png) |
| **Italian Game — Slate Board (Dark · English)** | **Papan Jati (Mode Terang · ID)** |
| ![Opening Slate EN](docs/screenshot/03-opening-slate-en.png) | ![Opening Light](docs/screenshot/04-opening-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis & Mesin AI](docs/architecture.md)
- [Panduan Pengguna & Mode Bermain](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)

---

## Build, Uji & Kemas

```powershell
# Self-test di PC (.NET 10)
dotnet run --project src/Games/Catur/Catur.csproj -- --selftest

# Kemas installer .bzpkg
bz pack src/Games/Catur -o packages/Games/Catur/catur.bzpkg
```
