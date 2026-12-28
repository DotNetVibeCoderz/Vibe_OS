# TriviaArenaAI — Host Kuis & Arena Trivia Pesta AI (1–4 Pemain Lokal) + Topik Kustom

**TriviaArenaAI** (`org.buitenzorg.triviaarenaai`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Games/TriviaArenaAI`).

![TriviaArenaAI](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Mode pesta 1–4 pemain lokal dengan papan skor langsung, giliran otomatis & bonus poin beruntun (*streak*)
- Bank soal dwibahasa ID/EN lintas 4 topik (Sains, Nusantara, Teknologi, Seni) dengan penjelasan fakta menarik tiap ronde
- Ekspor rekap skor pertandingan `.TXT` & generator soal pilihan ganda untuk topik kustom apapun via AI
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Games/TriviaArenaAI/TriviaArenaAI.csproj -c Release -- --selftest
bz install triviaarenaai
run triviaarenaai
```
