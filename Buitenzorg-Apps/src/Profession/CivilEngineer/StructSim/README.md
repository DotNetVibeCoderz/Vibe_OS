# StructSim — Simulator Struktur Bangunan 2D FEM, Truss Pratt & Diagram SFD/BMD

**StructSim** (`org.buitenzorg.structsim`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **CivilEngineer** di **Buitenzorg OS** (`src/Profession/CivilEngineer/StructSim`).

## Fitur Utama
- 3 model teknik sipil: Rangka Jembatan Pratt 4-Panel (13 batang), Balok WF Tumpuan Sederhana 8m, & Kantilever 4.5m
- Kombinasi pembebanan SNI 1727 (1.2 DL + 1.6 LL + Beban Terpusat P) dengan peta warna Tarik (+kN) & Tekan (-kN)
- Diagram Gaya Geser SFD V(x) & Momen Lentur BMD M(x) Skia + kurva lendutan elastis batas izin L/360
- Verifikasi tegangan baja WF (fy = 250 MPa), Faktor Keamanan (SF >= 1.50) & ekspor laporan `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/CivilEngineer/StructSim/StructSim.csproj -- --selftest
bz install structsim
run structsim
```
