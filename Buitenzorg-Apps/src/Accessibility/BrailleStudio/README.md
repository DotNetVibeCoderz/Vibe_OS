# BrailleStudio — Konverter Latin↔Braille 6-Titik UEB, Papan Ketik Perkins & Ekspor Embosser .BRF

**BrailleStudio** (`org.buitenzorg.braillestudio`) adalah aplikasi **Original** aksesibilitas & dukungan disabilitas berbasis AI Hibrida di **Buitenzorg OS** (`src/Accessibility/BrailleStudio`).

![BrailleStudio](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Transliterasi dua arah penuh Latin ↔ Braille 6-titik UEB Grade 1 lengkap indikator angka (`#`)
- Papan ketik **Perkins 6-titik** interaktif (`F/D/S` & `J/K/L`) dengan pratinjau matriks sel `2×3` kontras tinggi
- Ekspor berkas embosser Braille standar **ASCII `.BRF`** (40 sel/baris) & salin 1-klik
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas OS, atau endpoint HTTPS manual
- Kontras tinggi ramah aksesibilitas, dwibahasa penuh **Bahasa Indonesia & English**, serta tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan (Azure Cognitive Services, Google, Hugging Face, atau OpenAI), buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Accessibility/BrailleStudio/BrailleStudio.csproj -c Release -- --selftest
bz install braillestudio
run braillestudio
```
