# BuitenzorgCAD — Studio CAD Arsitektur 2D/2.5D, Denah Metrik & Ekspor DXF/SVG

**BuitenzorgCAD** (`org.buitenzorg.buitenzorgcad`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Architect** di **Buitenzorg OS** (`src/Profession/Architect/BuitenzorgCAD`).

## Fitur Utama
- Kanvas denah metrik 1:50 dengan klik snap-to-grid 0,25 m (+ Kolom, + Pintu, + Dinding Partisi)
- Manajemen 4 layer CAD (Dinding, Bukaan, Dimensi, Grid) + 3 templat arsitektur siap edit
- Pratinjau potongan aksonometri 2.5D lengkap garis bubungan atap & perhitungan luas permukaan dinding
- Ekspor langsung standar industri AutoCAD R12 `.DXF` & vektor `.SVG`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Architect/BuitenzorgCAD/BuitenzorgCAD.csproj -- --selftest
bz install buitenzorgcad
run buitenzorgcad
```
