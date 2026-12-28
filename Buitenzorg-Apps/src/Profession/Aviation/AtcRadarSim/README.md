# AtcRadarSim — Simulator Layar Radar Air Traffic Control (ATC) TMA & Flight Strips

**AtcRadarSim** (`org.buitenzorg.atcradarsim`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Aviation** di **Buitenzorg OS** (`src/Profession/Aviation/AtcRadarSim`).

## Fitur Utama
- Layar radar TMA 36 NM berfosfor zamrud: landasan WIII 25L/07R, lokalizer ILS, fix STAR/SID & 2 sel badai cuaca
- 6 pesawat aktif (Arrival/ILS/Departure/Overflight) dengan jejak ekor radar, vektor kecepatan & blok data FL
- Konsol instruksi ATC interaktif (HDG ±15°, ALT ±1000ft, SPD ±20kt, Cleared ILS 25L) & skor keselamatan real-time
- Detektor konflik separasi STCA (<3 NM & <1.000 ft), grafik Profil Glide-Slope 3° Skia & ekspor log `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Aviation/AtcRadarSim/AtcRadarSim.csproj -- --selftest
bz install atcradarsim
run atcradarsim
```
