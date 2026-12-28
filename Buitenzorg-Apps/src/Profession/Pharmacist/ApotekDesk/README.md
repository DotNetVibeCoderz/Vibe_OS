# ApotekDesk — Manajemen Obat Apotek FEFO, Kalkulator Dosis Anak, Interaksi Obat & SQLite 3

**ApotekDesk** (`org.buitenzorg.apotekdesk`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Pharmacist** di **Buitenzorg OS** (`src/Profession/Pharmacist/ApotekDesk`).

## Fitur Utama
- Inventaris 8 batch obat terurut otomatis FEFO dengan penanda kadaluarsa <=60 hari, stok minimum & tombol Serahkan/Restok
- Kalkulator dosis anak berbasis berat badan (mg/kgBB) + visualisasi Spuit Sirup Oral 0–15 mL & grafik horizon FEFO Skia
- Pemeriksa interaksi obat klinis (Warfarin+Aspirin MAJOR, Simvastatin+Amlodipine, Ciprofloxacin+Antasida, Metformin+Kontras)
- Database apotek SQLite 3 asli (`APOTEK.DB`) + ekspor laporan stok FEFO `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Pharmacist/ApotekDesk/ApotekDesk.csproj -- --selftest
bz install apotekdesk
run apotekdesk
```
