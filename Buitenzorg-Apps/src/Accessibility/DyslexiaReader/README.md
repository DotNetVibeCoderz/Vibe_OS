# DyslexiaReader — Pembaca Ramah Disleksia & ADHD: Bionic Reading, Reading Ruler & Suku Kata

**DyslexiaReader** (`org.buitenzorg.dyslexiareader`) adalah aplikasi **Original** aksesibilitas & dukungan disabilitas berbasis AI Hibrida di **Buitenzorg OS** (`src/Accessibility/DyslexiaReader`).

![DyslexiaReader](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Mode **Bionic Reading** & **Reading Ruler** (penggaris sorot baris) anti-loncat baris
- 4 palet kertas rendah-silau (*Krem Hangat*, *Mint Lembut*, *Biru Tenang*, *Gelap Fokus*) + spasi baris `+45%`
- Pemecah suku kata otomatis ID/EN, tempo Read-Aloud `.WAV`, & ekspor dokumen Markdown `.MD`
- Penyederhana kalimat *Easy-Read / Plain Language* berbasis AI Hibrida (GGUF lokal + Brankas OS/Cloud)
- Kontras tinggi ramah aksesibilitas, dwibahasa penuh **Bahasa Indonesia & English**, serta tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan (Azure Cognitive Services, Google, Hugging Face, atau OpenAI), buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Accessibility/DyslexiaReader/DyslexiaReader.csproj -c Release -- --selftest
bz install dyslexiareader
run dyslexiareader
```
