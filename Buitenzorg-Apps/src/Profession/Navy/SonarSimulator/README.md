# SonarSimulator — Simulator Sonar Maritim Aktif/Pasif, LOFAR & Termoklin

**SonarSimulator** (`org.buitenzorg.sonarsimulator`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Navy** di **Buitenzorg OS** (`src/Profession/Navy/SonarSimulator`).

## Fitur Utama
- Layar Sonar PPI 360° aktif/pasif + sapuan ping akustik, cincin jarak 4–16 NM, & klasifikasi 4 kontak laut
- Spektrogram Waterfall LOFAR real-time (0–300 Hz) menampilkan harmonik tanda tangan akustik tiap kontak
- Model akustik bawah laut Mackenzie c(T,S,D) & visualisasi lapisan termoklin tropis (60–220 m)
- Analisis Target Motion Analysis (CPA & TCPA) otomatis + ekspor log kontak `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Navy/SonarSimulator/SonarSimulator.csproj -- --selftest
bz install sonarsimulator
run sonarsimulator
```
