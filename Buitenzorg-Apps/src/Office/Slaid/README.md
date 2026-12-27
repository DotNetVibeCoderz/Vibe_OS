# Slaid v1.0.0 — Studio Presentasi 16:9 untuk Buitenzorg OS

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Office` (`OFFICE`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![Slaid Editor Dark](docs/screenshot/01-editor-dark.png)

## Ringkasan

**Slaid** adalah studio pembuat dan penampil presentasi 16:9 ringan untuk Buitenzorg OS. Dirancang untuk rapat kerja, materi kuliah, hingga keynote panggung, Slaid merender setiap slide melalui mesin grafis vektor anti-aliased **Skia** (`System.Drawing` pada RustBCL), lengkap dengan 3 tema dek eksekutif (**Obsidian**, **Sapphire**, **Ivory**), 4 tata letak profesional (**Sampul/Hero**, **Poin/Bullets**, **Metrik 2×2/Metrics**, **Kutipan/Quote**), catatan pembicara, mode **Presentasi Layar Penuh (`F5`)**, persistensi dek `.SLD`, serta ekspor dek HTML mandiri.

## Fitur Utama

- **Kanvas Slide 16:9 Anti-Aliased (Skia)**: Render tipografi, aksen geometris, kartu metrik, dan nomor slide dengan ketajaman tinggi di `Buitenzorg.UI`.
- **3 Tema Dek Profesional**: Beralih instan antara *Obsidian* (gelap zamrud), *Sapphire* (biru eksekutif), dan *Ivory* (gading terang).
- **4 Tata Letak Keynote**: *Hero* (sampul), *Bullets* (daftar poin), *Metrics* (grid KPI 2×2), dan *Quote* (kutipan inspiratif).
- **Mode Presentasi Layar Penuh (`F5` / `Esc`)**: Tampilkan dek tanpa distraksi dengan navigasi tombol panah kiri/kanan.
- **Persistensi `.SLD` & Ekspor `.HTML`**: Simpan berkas dek luring ke `/ram/Slaid/DECK.SLD` dan ekspor presentasi HTML siap buka di peramban mana pun.
- **Dwibahasa ID/EN & Tema Gelap/Terang**: Deteksi otomatis bahasa OS (`Settings.LanguageKey`) plus tombol beralih instan `ID`/`EN`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Mode Editor Gelap (ID) | Mode Presentasi Safir (F5) |
| --- | --- |
| ![Editor Dark](docs/screenshot/01-editor-dark.png) | ![Present Sapphire](docs/screenshot/02-present-dark.png) |

| Mode Editor English (EN) | Tema Gading / Terang (ID) |
| --- | --- |
| ![Editor EN](docs/screenshot/03-editor-en.png) | ![Ivory Light](docs/screenshot/04-ivory-light.png) |

## Instalasi & Menjalankan

```bash
# Pasang paket universal .bzpkg di Buitenzorg OS
bz install slaid
run slaid

# Uji mandiri (PC .NET 10 atau terminal Buitenzorg OS)
dotnet run --project src/Office/Slaid/Slaid.csproj -c Release -- --selftest
run slaid --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Office/Slaid/README.md](../../../packages/Office/Slaid/README.md) (`116,681 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md)
- Panduan pengguna: [docs/user-guide.md](docs/user-guide.md)
- Laporan uji QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
