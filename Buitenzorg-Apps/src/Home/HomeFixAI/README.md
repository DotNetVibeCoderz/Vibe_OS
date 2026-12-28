# HomeFixAI — Asisten Diagnosis Perbaikan Rumah & Peralatan AI Berbasis Keamanan

**HomeFixAI** (`org.buitenzorg.homefixai`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Home/HomeFixAI`).

![HomeFixAI](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- 5 domain kerusakan rumah (AC/Pendingin, Listrik/MCB, Pipa/Keran, Mesin Cuci OE/UE, Kulkas) + deteksi keluhan bebas
- Peringatan keselamatan wajib (putus MCB, tutup stop kran, larangan jumper) & penanda kapan wajib panggil teknisi
- Daftar perkakas, langkah pemeriksaan aman bernomor, perbandingan estimasi biaya DIY vs Teknisi & ekspor `.TXT`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Home/HomeFixAI/HomeFixAI.csproj -c Release -- --selftest
bz install homefixai
run homefixai
```
