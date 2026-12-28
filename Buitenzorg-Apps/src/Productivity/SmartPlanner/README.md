# SmartPlanner — Perencana Blok Waktu Harian AI, Deteksi Overload & Ekspor .ICS

**SmartPlanner** (`org.buitenzorg.smartplanner`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Productivity/SmartPlanner`).

![SmartPlanner](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Pemecah tujuan otomatis (`task:minutes`) menjadi blok fokus (25/30/45 mnt) & jeda istirahat
- Detektor kelebihan beban jadwal real-time (indikator Sisa / Lebih menit sebelum ekspor)
- Ekspor kalender standar RFC 5545 `.ICS` lengkap pelipatan baris UTF-8 & pergantian tengah malam
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Productivity/SmartPlanner/SmartPlanner.csproj -c Release -- --selftest
bz install smartplanner
run smartplanner
```
