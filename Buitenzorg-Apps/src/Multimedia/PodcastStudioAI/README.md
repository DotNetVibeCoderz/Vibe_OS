# PodcastStudioAI — Studio Naskah Podcast AI, Chapter Timestamps, Show-Notes & Intro .WAV

**PodcastStudioAI** (`org.buitenzorg.podcaststudioai`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Multimedia/PodcastStudioAI`).

![PodcastStudioAI](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Editor segmen episode dengan perhitungan durasi otomatis & Chapter Timestamps (`00:00`) sesuai pace WPM (120/140/165)
- Synthesizer audio intro jingle PCM 16-bit mono 22.05 kHz ekspor langsung ke `.WAV`
- Pratinjau & ekspor Show-Notes terstruktur ke Markdown `.MD` di `/disk/DOCS/`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Multimedia/PodcastStudioAI/PodcastStudioAI.csproj -c Release -- --selftest
bz install podcaststudioai
run podcaststudioai
```
