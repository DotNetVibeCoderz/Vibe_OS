# EcgVitalMonitor — Simulator Monitor Pasien ICU, EKG Multi-Lead, SpO2 & Pelatihan Aritmia

**EcgVitalMonitor** (`org.buitenzorg.ecgvitalmonitor`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Healthcare** di **Buitenzorg OS** (`src/Profession/Healthcare/EcgVitalMonitor`).

## Fitur Utama
- Osiloskop ICU 3-kanal Skia (EKG Lead II 25 mm/s, Pletismograf SpO2 dicrotic notch, Kapnografi EtCO2)
- 4 skenario aritmia medis (NSR, VTach CRITICAL, AFib RVR, Bradikardia) lengkap interval PR/QRS/QTc & NIBP/MAP
- Tampilan strip kertas medis 4-Lead EKG (Lead I, II, III, V1) + protokol ACLS & Kardioversi sinkron 100J
- Log alarm klinis ICU & ekspor sampel gelombang telemetri `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Healthcare/EcgVitalMonitor/EcgVitalMonitor.csproj -- --selftest
bz install ecgvitalmonitor
run ecgvitalmonitor
```
