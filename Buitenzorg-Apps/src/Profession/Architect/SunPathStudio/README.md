# SunPathStudio — Diagram Lintasan Matahari, Proyeksi Bayangan & Analisa Fasad Tropis

**SunPathStudio** (`org.buitenzorg.sunpathstudio`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Architect** di **Buitenzorg OS** (`src/Profession/Architect/SunPathStudio`).

## Fitur Utama
- Diagram polar stereografik matahari untuk 5 kota (Bogor, Jakarta, Bali, Medan, Tokyo)
- Proyeksi bayangan bangunan 2.5D real-time berdasarkan bulan, jam surya & tinggi bangunan
- Kalkulator efisiensi tritisan/overhang + kurva radiasi GHI & beban panas fasad 4 arah mata angin
- Tabel ephemeris surya lengkap (06:00–18:00) & ekspor `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Architect/SunPathStudio/SunPathStudio.csproj -- --selftest
bz install sunpathstudio
run sunpathstudio
```
