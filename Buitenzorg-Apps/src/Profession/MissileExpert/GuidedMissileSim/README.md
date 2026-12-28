# GuidedMissileSim — Simulator Lintasan Rudal Terpandu & Balistik

**GuidedMissileSim** (`org.buitenzorg.guidedmissilesim`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **MissileExpert** di **Buitenzorg OS** (`src/Profession/MissileExpert/GuidedMissileSim`).

## Fitur Utama
- Integrasi fisika dorong roket, massa propelan berkurang, gravitasi & hambat eksponensial ρ(h)
- Algoritma kendali Proportional Navigation (PN & Augmented PN) dengan pengatur konstanta N, sudut luncur & angin lintas
- 3 skenario taktis: SAM Intercept (Mach 1.2), Anti-Kapal Sea-Skimmer Pop-Up, & Balistik Taktis
- Visualisasi lintasan, vektor target, garis LOS seeker, grafik Mach/G-load Skia, & ekspor trace `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/MissileExpert/GuidedMissileSim/GuidedMissileSim.csproj -- --selftest
bz install guidedmissilesim
run guidedmissilesim
```
