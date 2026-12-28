# GroundWarSim — Simulator Operasi Tempur Darat & Satuan Gabungan

**GroundWarSim** (`org.buitenzorg.groundwarsim`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Army** di **Buitenzorg OS** (`src/Profession/Army/GroundWarSim`).

## Fitur Utama
- Peta topografi 16×10 dengan elevasi meter, perlindungan medan (Hutan/Kota/Bukit), dan jembatan penyeberangan sungai
- Mesin kalkulasi Line-of-Sight (LOS) untuk tembakan langsung vs tembakan tidak langsung artileri
- Manajemen satuan gabungan 5v5 (Infanteri, Kavaleri Tank, Artileri, Arhanud), pasok ulang logistik amunisi & BBM
- Simbol taktis gaya NATO Skia, vektor tembakan live, dan ekspor laporan evaluasi AAR `.TXT`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Army/GroundWarSim/GroundWarSim.csproj -- --selftest
bz install groundwarsim
run groundwarsim
```
