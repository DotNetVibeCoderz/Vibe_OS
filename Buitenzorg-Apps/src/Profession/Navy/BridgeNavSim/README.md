# BridgeNavSim — Simulator Navigasi Anjungan Kapal, ECDIS & Radar ARPA COLREG

**BridgeNavSim** (`org.buitenzorg.bridgenavsim`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Navy** di **Buitenzorg OS** (`src/Profession/Navy/BridgeNavSim`).

## Fitur Utama
- Peta ECDIS batimetri Selat Sunda, jalur Traffic Separation Scheme (TSS), & pita kompas giro Skia
- Radar ARPA anti-tubrukan 4 kapal AIS dengan kalkulasi CPA/TCPA & peringatan COLREG 13/14/15 otomatis
- Kontrol kemudi (-30° s.d. +30°), Telegraf Mesin (STOP/SLOW/HALF/FULL), & kalkulasi COG/SOG arus pasang surut
- Diagram kompas giro 360° + kurva pasang surut 24 jam semi-diurnal + ekspor logbook `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Navy/BridgeNavSim/BridgeNavSim.csproj -- --selftest
bz install bridgenavsim
run bridgenavsim
```
