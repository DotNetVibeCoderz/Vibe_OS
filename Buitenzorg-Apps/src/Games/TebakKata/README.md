# TebakKata v1.0.0 — Permainan Tebak Kata 5 Huruf Luring (Katla ID & Wordle EN)

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Games` (`GAME`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID` / Katla)** & **English (`EN` / Wordle)** · Tema Gelap & Terang · 100% Luring

![TebakKata Katla Dark](docs/screenshot/01-katla-id-dark.png)

## Ringkasan

**TebakKata** adalah permainan asah otak tebak kata 5 huruf luring untuk Buitenzorg OS yang menggabungkan pengalaman **Katla (Bahasa Indonesia)** dan **Wordle (English)** dalam satu aplikasi super ringan (`136 KB`). Dilengkapi **160 kata terkurasi** (80 kosakata Indonesia + 80 kosakata Inggris beserta kategori petunjuk), evaluasi dua-lintasan akurat untuk huruf ganda, papan ketik **QWERTY interaktif berkode warna**, mode **Harian (Daily)** & **Bebas (Free Play)**, sistem **Petunjuk 2-Tingkat**, serta statistik beruntun dan grafik distribusi tebakan (1–6) yang tersimpan permanen dalam `.TKT`.

## Fitur Utama

- **Dwibahasa Lengkap Termasuk Bank Kata (`ID` ↔ `EN`)**: Beralih antara Bahasa Indonesia dan Inggris langsung mengganti antarmuka sekaligus kamus target antara Katla (80 kata ID) dan Wordle (80 kata EN).
- **Evaluasi Huruf Ganda Akurat (2-Pass)**: Menilai ubin *Hijau* (tepat), *Emas* (ada di posisi lain), dan *Abu* (tidak ada) dengan penanganan frekuensi huruf ganda yang presisi.
- **Papan Ketik QWERTY Interaktif + Keyboard Fisik**: Mendukung klik tetikus pada papan layar maupun ketikan langsung (`A–Z`, `Enter`, `Backspace`) dengan pewarnaan prioritas huruf (`Correct > Present > Absent`).
- **Mode Harian & Mode Bebas**: Tantangan Harian deterministik per tanggal kalender ditambah mode Bebas tanpa batas.
- **Petunjuk 2-Tingkat & Statistik `.TKT`**: Buka kategori kata terlebih dahulu, lalu satu huruf posisi jika masih buntu; pantau total main, persentase menang, rekor beruntun, dan distribusi tebakan 1–6.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Katla Harian Gelap (ID) | Kemenangan & Rekor Beruntun (ID) |
| --- | --- |
| ![Katla Dark](docs/screenshot/01-katla-id-dark.png) | ![Victory Dark](docs/screenshot/02-victory-dark.png) |

| Daily Wordle English (EN) | Katla Tema Terang (ID) |
| --- | --- |
| ![Wordle EN](docs/screenshot/03-wordle-en-dark.png) | ![Katla Light](docs/screenshot/04-katla-light.png) |

## Instalasi & Menjalankan

```bash
# Pasang paket universal .bzpkg di Buitenzorg OS
bz install tebakkata
run tebakkata

# Uji mandiri (PC .NET 10 atau terminal Buitenzorg OS)
dotnet run --project src/Games/TebakKata/TebakKata.csproj -c Release -- --selftest
run tebakkata --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Games/TebakKata/README.md](../../../packages/Games/TebakKata/README.md) (`136,006 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md)
- Panduan pengguna: [docs/user-guide.md](docs/user-guide.md)
- Laporan uji QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
