# DroneMissionPlanner — Perencana Misi UAV, Rute Waypoint & Simulator HUD Drone

**DroneMissionPlanner** (`org.buitenzorg.dronemissionplanner`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **DronePilot** di **Buitenzorg OS** (`src/Profession/DronePilot/DroneMissionPlanner`).

## Fitur Utama
- Peta misi taktis interaktif (klik untuk menambah Waypoint) + 3 preset: Grid Fotogrametri, Koridor Jembatan, & Patroli Perimeter
- Validasi Geofence radius 520m, kompensasi angin, estimasi waktu terbang & cadangan baterai RTH
- Simulator kinematika drone + kokpit Primary Flight Display (Artificial Horizon Roll/Pitch, Kompas, Kecepatan & Alt AGL)
- Ekspor rencana misi standar MAVLink / QGroundControl `.PLAN` JSON
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/DronePilot/DroneMissionPlanner/DroneMissionPlanner.csproj -- --selftest
bz install dronemissionplanner
run dronemissionplanner
```
