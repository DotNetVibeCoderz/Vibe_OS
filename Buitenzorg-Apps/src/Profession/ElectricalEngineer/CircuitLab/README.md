# CircuitLab — Simulator Rangkaian Elektronik, Osiloskop 2-Kanal, Plot Bode & Logika Digital

**CircuitLab** (`org.buitenzorg.circuitlab`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **ElectricalEngineer** di **Buitenzorg OS** (`src/Profession/ElectricalEngineer/CircuitLab`).

## Fitur Utama
- 3 rangkaian simulasi live: Filter RC Low-Pass AC, Penyearah Dioda 1N4007 + Kapasitor, & Lab Logika Digital (XOR/AND/NAND)
- Osiloskop virtual 2-kanal anti-aliased Skia (CH1 Vin Cyan & CH2 Vout Amber) + stepper real-time f, R, dan C
- Grafik respon frekuensi Plot Bode logaritmik (10 Hz–100 kHz) dengan penanda -3 dB cutoff fc & fase -45°
- Generator & ekspor netlist standar industri SPICE 3f5 (`CIRCUIT.CIR`) + data gelombang (`OSCILLOSCOPE.CSV`)
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/ElectricalEngineer/CircuitLab/CircuitLab.csproj -- --selftest
bz install circuitlab
run circuitlab
```
