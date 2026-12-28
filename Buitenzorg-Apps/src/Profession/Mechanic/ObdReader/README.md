# ObdReader — Penganalisis Kendaraan OBD-II untuk Buitenzorg OS

**ObdReader** (`org.buitenzorg.obdreader`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Mekanik (*Mechanic*)** di **Buitenzorg OS** (`src/Profession/Mechanic/ObdReader`).

## Fitur Utama
- **Dekoder Protokol ELM327 OBD-II (SAE J1979 & J2012)**: mendukung Mode `01` (RPM `010C`, Kecepatan `010D`, Suhu Coolant `0105`, Beban Mesin `0104`, Throttle `0111`, MAF `0110`, Tegangan Aki `0142`), Mode `03` (baca kode DTC 2-byte `P/C/B/U`), dan Mode `04` (hapus DTC & reset lampu MIL) melalui UART `Buitenzorg.Devices.SerialPort` maupun **Simulator ECU Live** (4 profil: *Idle*, *Kota*, *Tol*, *Uji Kerusakan*).
- **Klaster Instrumen & Osiloskop Skia**: takometer `0–8000 RPM` dengan zona redline, spidometer `0–220 km/jam`, dan osiloskop 3-kanal (RPM, O2 Sensor V, Beban Mesin %) real-time.
- **Kamus Kerusakan DTC & Panduan Perbaikan Dwibahasa**: diagnosis penyebab umum, langkah perbaikan mekanik, dan *Freeze-Frame Snapshot* untuk kode kerusakan otomotif (`P0301`, `P0171`, `P0101`, `P0420`, `P0118`, `C0035`, `U0100`, dll.).
- **Riwayat Servis SQLite 3 (`OBDLOG.DB`)**: simpan log VIN, puncak RPM/suhu, kode DTC, serta ekspor laporan `.CSV`.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Mechanic/ObdReader/ObdReader.csproj -- --selftest
bz install obdreader
run obdreader
```
