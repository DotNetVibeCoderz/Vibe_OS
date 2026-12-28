# TrafficLightSim — Simulator Lampu Lalu Lintas, Sensor Adaptif, Prioritas Ambulans & LOS

**TrafficLightSim** (`org.buitenzorg.trafficlightsim`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **TrafficPolice** di **Buitenzorg OS** (`src/Profession/TrafficPolice/TrafficLightSim`).

## Fitur Utama
- Simulasi persimpangan 4 lengan real-time (Jl. Pajajaran, Juanda, Sudirman, Merdeka) bervisual Skia
- Mode Adaptif Sensor Antrean AI + tombol Prioritas Ambulans Darurat (Preemption)
- Kalkulasi tunda rata-rata Webster, derajat pelayanan HCM Level of Service (LOS A–F) & Diagram Green Wave
- Pengaturan durasi fase Hijau NS/EW interaktif + ekspor laporan kinerja simpang `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/TrafficPolice/TrafficLightSim/TrafficLightSim.csproj -- --selftest
bz install trafficlightsim
run trafficlightsim
```
