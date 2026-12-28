# StoryForge — Fiksi Interaktif & Dungeon Master AI: 3 Dunia, Status RPG & Kronik .MD

**StoryForge** (`org.buitenzorg.storyforge`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Entertainment/StoryForge`).

![StoryForge](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- 3 dunia cerita imersif dwibahasa (*Rimba Pusaka Nusantara*, *Misteri Kota Hujan 1928*, *Stasiun Orbit Garuda*)
- Sistem RPG ringan dengan HP/Energi/Koin, guliran dadu D20, perolehan barang inventaris & log kronik
- Pratinjau & ekspor seluruh kronik petualangan ke Markdown `.MD`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Entertainment/StoryForge/StoryForge.csproj -c Release -- --selftest
bz install storyforge
run storyforge
```
