# TripGenius — Perencana Itinerary Wisata Terklaster, Kuliner Halal & Anggaran AI

**TripGenius** (`org.buitenzorg.tripgenius`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Lifestyle/TripGenius`).

![TripGenius](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Itinerary harian terklaster per wilayah (Pagi, Sore, Kuliner Halal) untuk 4 destinasi populer Nusantara
- Kalkulator anggaran transparan per orang & total (Hotel, Makan, Transportasi, Tiket, Cadangan 10%) dalam 3 kelas biaya
- Daftar perlengkapan wisata per destinasi & ekspor rencana perjalanan luring ke Markdown `.MD`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Lifestyle/TripGenius/TripGenius.csproj -c Release -- --selftest
bz install tripgenius
run tripgenius
```
