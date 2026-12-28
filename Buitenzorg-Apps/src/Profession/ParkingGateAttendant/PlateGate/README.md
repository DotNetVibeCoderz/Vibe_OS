# PlateGate — Detektor Pelat Nomor, OCR & Manajemen Gerbang Parkir untuk Buitenzorg OS

**PlateGate** (`org.buitenzorg.plategate`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Petugas Gerbang Parkir (*Parking Gate Attendant*)** di **Buitenzorg OS** (`src/Profession/ParkingGateAttendant/PlateGate`).

## Fitur Utama
- **Detektor Pelat Nomor & OCR Computer Vision (Kamera / Webcam)**: melokalisasi kotak pelat nomor secara otomatis dari bingkai kamera, mensegmentasi karakter berbasis proyeksi kolom vertikal, dan membaca karakter pelat nomor Indonesia (`B 1842 KZR`, `F 4091 BG`, `D 7720 AB`, dll.) lengkap dengan skor kepercayaan & latensi OCR.
- **Alur Lengkap Kendaraan Masuk (*Vehicle-In*) & Keluar (*Vehicle-Out*)**: catat kendaraan masuk otomatis, buka animasi palang gerbang, tolak duplikasi pelat aktif, hitung tarif progresif per jam (*Motor*, *Mobil*, *Truk*), dan proses pembayaran (**QRIS**, **Tunai**, **E-Money**).
- **Laporan Shift & Database SQLite 3 Asli (`PLATEGATE.DB`)**: grafik okupansi lahan parkir (`Terisi / 80 slot`) & pendapatan per jenis kendaraan berbasis Skia, penyimpanan tabel `parking_logs` dalam format biner **SQLite 3** standar, dan ekspor `PARKING_REPORT.CSV`.
- **Dwibahasa ID/EN & Tema Gelap/Terang**.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/ParkingGateAttendant/PlateGate/PlateGate.csproj -- --selftest
bz install plategate
run plategate
```
