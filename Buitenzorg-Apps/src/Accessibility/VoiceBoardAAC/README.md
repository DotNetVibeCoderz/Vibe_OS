# VoiceBoardAAC — Papan Komunikasi AAC 3×3 Fitzgerald Key, Switch Scanning & SQLite 3

**VoiceBoardAAC** (`org.buitenzorg.voiceboardaac`) adalah aplikasi **Original** aksesibilitas & dukungan disabilitas berbasis AI Hibrida di **Buitenzorg OS** (`src/Accessibility/VoiceBoardAAC`).

![VoiceBoardAAC](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Grid simbol `3×3` berkode warna **Fitzgerald Key** WCAG AAA lintas 4 profil (36 ubin frasa siap pakai)
- Mode **Single-Switch Scanning** bersorotan kuning terang untuk akses 1-tombol penyandang disabilitas motorik
- Penyimpanan biner **SQLite 3 asli (`VOICEAAC.DB`)**, sintesis sinyal suara `.WAV`, & ekspor `.TXT`
- Dukungan AI Hibrida penuh untuk memperhalus rangkaian simbol AAC menjadi kalimat natural
- Kontras tinggi ramah aksesibilitas, dwibahasa penuh **Bahasa Indonesia & English**, serta tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan (Azure Cognitive Services, Google, Hugging Face, atau OpenAI), buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Accessibility/VoiceBoardAAC/VoiceBoardAAC.csproj -c Release -- --selftest
bz install voiceboardaac
run voiceboardaac
```
