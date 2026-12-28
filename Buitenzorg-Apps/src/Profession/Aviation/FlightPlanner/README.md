# FlightPlanner — Perencana Rute Penerbangan, Weight & Balance CG & Dekoder METAR

**FlightPlanner** (`org.buitenzorg.flightplanner`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Aviation** di **Buitenzorg OS** (`src/Profession/Aviation/FlightPlanner`).

## Fitur Utama
- Peta jalur udara Nusantara Skia (CGK–DPS, CGK–SIN, CGK–UPG) + jarak Great-Circle Haversine & segitiga angin
- Kalkulator Weight & Balance (% MAC ZFW/TOW/LDW) lengkap grafik amplop aman B737-800 / A320neo
- Kebijakan bahan bakar ICAO otomatis (Trip, Contingency 5%, Alternate, Final Reserve 30m, Taxi & Extra)
- Dekoder cuaca ICAO METAR/TAF real-time (angin, gust, jarak pandang, awan, QNH, VFR/IFR) + ekspor OFP `.TXT`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Aviation/FlightPlanner/FlightPlanner.csproj -- --selftest
bz install flightplanner
run flightplanner
```
