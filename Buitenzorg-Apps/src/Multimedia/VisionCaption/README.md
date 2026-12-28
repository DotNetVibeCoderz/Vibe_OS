# VisionCaption — Pengelola Foto, Tag Semantik Otomatis, Pencarian Alami & Alt-Text AI

**VisionCaption** (`org.buitenzorg.visioncaption`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Multimedia/VisionCaption`).

![VisionCaption](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Pencarian galeri foto berbahasa alami ID/EN dengan ekspansi sinonim (*matahari terbenam/sunset*, *kebun/forest*, *malam/night*)
- Kartu analisis palet warna dominan (HEX), resolusi, tag semantik otomatis & takarir Alt-Text ramah screen reader
- Salin Alt-Text instan ke clipboard & ekspor seluruh indeks galeri ke `.CSV`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Multimedia/VisionCaption/VisionCaption.csproj -c Release -- --selftest
bz install visioncaption
run visioncaption
```
