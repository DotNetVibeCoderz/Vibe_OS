# PlateGate — Pengujian & Verifikasi

## Automated Self-Test (`--selftest`)

`PlateGate` menjalankan 11 pemeriksaan otomatis di PC `.NET 10` dan **Buitenzorg OS (QEMU)**:

| # | Pemeriksaan | Target Verifikasi |
|---|---|---|
| 1 | Deteksi & OCR Pelat CV | Pembacaan akurat `B 1842 KZR` & `F 4091 BG` (akurasi ≥ 90%) |
| 2 | Kalkulasi tarif progresif | Motor 3j = Rp 4.000, Mobil 2j = Rp 8.000, Truk 4j = Rp 25.000 |
| 3 | Inisialisasi shift & kamera | 4 kendaraan parkir awal + scan awal `B 1842 KZR` |
| 4 | Vehicle-In & buka palang | Tiket baru `IN` tercipta & palang masuk terbuka |
| 5 | Cegah duplikasi masuk | Pelat aktif ganda ditolak otomatis |
| 6 | Vehicle-Out & bayar | Status `OUT`, hitung tarif 3j = Rp 11.000, pendapatan naik |
| 7 | Database SQLite 3 asli | Header `SQLite format 3\0` & reload round-trip `PLATEGATE.DB` |
| 8 | Ekspor laporan CSV | Berkas `PARKING_REPORT.CSV` memuat pelat `B 1842 KZR` |
| 9 | Render Skia kamera & grafik | Viewfinder AI HUD + grafik okupansi & pendapatan |
| 10 | Dwibahasa ID/EN | Pergantian label live |
| 11 | Headless UI 3-tab (1020×620) | Render penuh 3 tab tanpa kesalahan |

## Hasil Verifikasi
- **PC `.NET 10`**: `PlateGate: 11 checks, 0 failed` (`MILESTONE: PLATEGATE OK`)
- **Buitenzorg OS QEMU Live**: `bz install plategate` + `run plategate --selftest` -> `MILESTONE: PLATEGATE OK`
- **Tangkapan Layar QEMU**: `01-scanner-dark.png`, `02-reports-dark.png`, `03-parked-en.png`, `04-scanner-light.png`.
