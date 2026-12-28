# RoadBridgeInspect — Inspeksi Kerusakan Jalan & Jembatan Computer Vision, PCI & SQLite 3

**RoadBridgeInspect** (`org.buitenzorg.roadbridgeinspect`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **CivilEngineer** di **Buitenzorg OS** (`src/Profession/CivilEngineer/RoadBridgeInspect`).

## Fitur Utama
- Pipeline Computer Vision murni C# (Sobel edge + dark-blob + rust-chroma detector) pada 3 ruas: Aspal Puncak, Girder Beton Jembatan Ciliwung & Tol Jagorawi
- Bounding-box deteksi cacat otomatis dengan skor confidence, luas (m²), tingkat keparahan & overlay kamera inspeksi Skia
- Perhitungan skor PCI (Pavement Condition Index 0–100) & Nilai Kondisi Jembatan Bina Marga (NK 0–5) lengkap peta koridor KM
- Database inspeksi lapangan SQLite 3 asli (`INSPECT.DB`) + ekspor laporan kerusakan `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/CivilEngineer/RoadBridgeInspect/RoadBridgeInspect.csproj -- --selftest
bz install roadbridgeinspect
run roadbridgeinspect
```
