# FerryLoadBalance — Simulator Parkir Geladak Feri Ro-Ro, Stabilitas GM & SQLite 3

**FerryLoadBalance** (`org.buitenzorg.ferryloadbalance`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **FerryFieldOfficer** di **Buitenzorg OS** (`src/Profession/FerryFieldOfficer/FerryLoadBalance`).

## Fitur Utama
- Geladak parkir Ro-Ro interaktif KMP Buitenzorg (4 lajur × 10 bay): klik bay untuk muat/bongkar 4 golongan kendaraan
- Kalkulasi fisika stabilitas maritim IMO: Heel/List (°), Trim (m), LCG/TCG & Metacentric Height (GM)
- Klinometer penampang melintang kapal miring + profil trim memanjang + tombol Auto-Balance otomatis
- Database SQLite 3 asli (`FERRYLOAD.DB`) tanpa pustaka eksternal + ekspor Rencana Muat (Stowage Plan `.TXT`)
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/FerryFieldOfficer/FerryLoadBalance/FerryLoadBalance.csproj -- --selftest
bz install ferryloadbalance
run ferryloadbalance
```
