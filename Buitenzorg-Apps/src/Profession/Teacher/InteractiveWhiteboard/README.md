# InteractiveWhiteboard — Papan Tulis Interaktif Kelas, Alat Geometri Virtual & Slide STEM

**InteractiveWhiteboard** (`org.buitenzorg.interactivewhiteboard`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Teacher** di **Buitenzorg OS** (`src/Profession/Teacher/InteractiveWhiteboard`).

## Fitur Utama
- Kanvas papan tulis Skia anti-aliased dengan 5 alat (Pena, Stabilo, Garis, Panah, Lingkaran) & 5 warna kapur/tinta
- Overlay Busur Derajat 180° & Penggaris Metrik virtual interaktif + 4 latar kelas (Kartesius, Polos, Garis, Titik)
- 3 slide templat pelajaran STEM siap mengajar + Timer fokus kelas + Undo & Clear
- Ekspor materi papan tulis langsung menjadi gambar `.PNG` dan vektor `.SVG`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Teacher/InteractiveWhiteboard/InteractiveWhiteboard.csproj -- --selftest
bz install interactivewhiteboard
run interactivewhiteboard
```
