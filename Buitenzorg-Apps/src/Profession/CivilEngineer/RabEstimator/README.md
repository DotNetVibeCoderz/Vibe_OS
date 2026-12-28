# RabEstimator — Estimator RAB Konstruksi, AHSP PUPR, Kurva-S 12 Minggu & SQLite 3

**RabEstimator** (`org.buitenzorg.rabestimator`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **CivilEngineer** di **Buitenzorg OS** (`src/Profession/CivilEngineer/RabEstimator`).

## Fitur Utama
- 8 item pekerjaan AHSP PUPR lengkap pecahan biaya Material, Upah Tenaga & Alat Berat + stepper volume real-time
- Kalkulasi otomatis Biaya Langsung, Overhead & Profit 10%, PPN 11%, dan Grand Total Rp
- Grafik Kurva-S 12 Minggu (Rencana 100% vs Realisasi Lapangan) dan diagram komposisi biaya Skia
- Database proyek SQLite 3 asli (`RAB_AHSP.DB`) + ekspor lembar BoQ/RAB ke `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/CivilEngineer/RabEstimator/RabEstimator.csproj -- --selftest
bz install rabestimator
run rabestimator
```
