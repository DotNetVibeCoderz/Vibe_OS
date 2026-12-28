# SqlPilot — Studio Bahasa Alami ke SQLite 3 AI, Read-Only Guard & EXPLAIN PLAN

**SqlPilot** (`org.buitenzorg.sqlpilot`) adalah aplikasi **Original** berbasis AI Hibrida di **Buitenzorg OS** (`src/Developer/SqlPilot`).

![SqlPilot](docs/screenshot/01-main-dark-id.png)

## Fitur Utama
- Penerjemah pertanyaan bahasa alami ke SQL (`GROUP BY`, `WHERE`, `ORDER BY`, `LIMIT`) + tombol salin SQL
- Read-Only Guard ketat yang otomatis memblokir perintah destruktif (`DROP`, `DELETE`, `UPDATE`, `ALTER`, `INSERT`)
- Inspektor `EXPLAIN QUERY PLAN`, database biner SQLite 3 asli (`SQLPILOT.DB`), & ekspor hasil tabel `.CSV`
- Dukungan AI Hibrida penuh: GGUF lokal (`/disk/STORIES.GGU`), Brankas Rahasia OS, atau endpoint HTTPS manual
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Pengaturan Model AI
Mode lokal memakai `/disk/STORIES.GGU` secara luring. Untuk layanan awan, buka **Pengaturan** lalu pilih **Brankas OS** (`AIPROV.CFG` + `VAULT.BIN`) atau **Manual** (endpoint HTTPS `/v1`, model & API key sesi).

## Cara Build & Jalankan
```bash
dotnet run --project src/Developer/SqlPilot/SqlPilot.csproj -c Release -- --selftest
bz install sqlpilot
run sqlpilot
```
