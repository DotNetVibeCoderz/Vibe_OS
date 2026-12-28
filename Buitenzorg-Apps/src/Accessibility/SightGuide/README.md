# SightGuide — Asisten Tuna Netra & Low Vision: Narasi Adegan, Detektor Uang & Kaca Pembesar

**SightGuide** (`org.buitenzorg.sightguide`) adalah aplikasi **Original** aksesibilitas & dukungan disabilitas berbasis AI Hibrida di **Buitenzorg OS** (`src/Accessibility/SightGuide`).

![SightGuide](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Narasi adegan lingkungan & peringatan keselamatan (meja kerja, zebra cross, label obat, struk kasir)
- Detektor nominal uang **Rupiah (100k/50k/20k/10k) & USD ($20)** dengan nada audio pembeda
- Kaca pembesar OCR kontras tinggi **`2×`, `4×`, hingga `8×`** & ekspor panduan suara `.WAV` / laporan `.TXT`
- Dukungan AI Hibrida penuh: GGUF lokal, Brankas Rahasia OS, atau endpoint Azure/Google/OpenAI manual
- Kontras tinggi ramah aksesibilitas, dwibahasa penuh **Bahasa Indonesia & English**, serta tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan (Azure Cognitive Services, Google, Hugging Face, atau OpenAI), buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Accessibility/SightGuide/SightGuide.csproj -c Release -- --selftest
bz install sightguide
run sightguide
```
