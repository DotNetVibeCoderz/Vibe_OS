# PetaBidang — Pendataan & Pemetaan Bidang Tanah BPN, Surat Ukur, Detektor Overlap & GeoJSON

**PetaBidang** (`org.buitenzorg.petabidang`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **BPN** di **Buitenzorg OS** (`src/Profession/BPN/PetaBidang`).

## Fitur Utama
- Peta bidang tanah kadastral sistem koordinat TM-3° dengan kalkulasi luas (m²) & keliling poligon rumus Shoelace
- Detektor tumpang tindih batas (Overlap) otomatis antar-bidang + alat 1-klik perbaikan batas topologi bersih
- Pratinjau Surat Ukur (Survey Deed) diperbesar dengan panah utara, patok batas, panjang sisi & sudut azimut
- Database BPN SQLite 3 asli (`PETABIDANG.DB`) + ekspor GIS standar RFC 7946 `.GEOJSON` & `SURAT_UKUR_*.TXT`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/BPN/PetaBidang/PetaBidang.csproj -- --selftest
bz install petabidang
run petabidang
```
