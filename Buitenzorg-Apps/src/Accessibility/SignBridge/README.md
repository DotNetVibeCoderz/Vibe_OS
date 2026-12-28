# SignBridge — Penerjemah Bahasa Isyarat BISINDO/ASL & Papan Live Caption Kontras Tinggi

**SignBridge** (`org.buitenzorg.signbridge`) adalah aplikasi **Original** aksesibilitas & dukungan disabilitas berbasis AI Hibrida di **Buitenzorg OS** (`src/Accessibility/SignBridge`).

![SignBridge](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Kamus & simulator pengenalan gestur 5 jari **BISINDO & ASL** dengan indikator kepercayaan CV
- Papan **Live Caption** berhuruf besar kontras tinggi & papan frasa cepat 1-ketuk
- Sintesis audio sinyal TTS Cue PCM 16-bit `.WAV` & ekspor transkrip percakapan `.TXT`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas OS (`AIPROV.CFG`/`VAULT.BIN`), atau manual HTTPS
- Kontras tinggi ramah aksesibilitas, dwibahasa penuh **Bahasa Indonesia & English**, serta tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan (Azure Cognitive Services, Google, Hugging Face, atau OpenAI), buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Accessibility/SignBridge/SignBridge.csproj -c Release -- --selftest
bz install signbridge
run signbridge
```
