# FitCoachAI — Pelatih Kebugaran, Target Kalori/Makro Mifflin-St Jeor & Program Latihan AI

**FitCoachAI** (`org.buitenzorg.fitcoachai`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Lifestyle/FitCoachAI`).

![FitCoachAI](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Kalkulator BMI, BMR, TDEE (Mifflin-St Jeor) & target kalori/makro harian (Protein/Karbo/Lemak)
- Program latihan adaptif 4 hari sesuai ketersediaan alat (*Tanpa Alat*, *Dumbbell*, *Full Gym*)
- Pelacak progres sesi mingguan (0–4 sesi) dengan bilah progres & ekspor rencana latihan Markdown `.MD`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Lifestyle/FitCoachAI/FitCoachAI.csproj -c Release -- --selftest
bz install fitcoachai
run fitcoachai
```
