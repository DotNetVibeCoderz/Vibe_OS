# ObdReader — Pengujian & Verifikasi

## Automated Self-Test (`--selftest`)

`ObdReader` menjalankan 9 pemeriksaan otomatis di PC `.NET 10` dan **Buitenzorg OS (QEMU)**:

| # | Pemeriksaan | Target Verifikasi |
|---|---|---|
| 1 | ELM327 Mode 01 PID decoder | Parsing frame `41 0C 1A F8`, `41 0D 50`, `41 05 82` |
| 2 | SAE J2012 Mode 03 DTC decoder | Dekode `P0301`, `C0035`, `U0100` dari 2 byte hex |
| 3 | Profil Uji Kerusakan | MIL menyala & 4 DTC aktif terdaftar |
| 4 | Polling telemetri & buffer grafik | Sampel osiloskop terisi & coolant > 95 °C |
| 5 | Mode 04 Clear DTC + SQLite 3 | MIL padam & round-trip berkas `SQLite format 3\0` `OBDLOG.DB` |
| 6 | Ekspor laporan CSV | Berkas `OBD_REPORT.CSV` memuat VIN & kode DTC |
| 7 | Render instrumen Skia | Takometer, spidometer & osiloskop 3-kanal |
| 8 | Dwibahasa ID/EN | Pergantian label live |
| 9 | Headless UI 3-tab (1020×620) | Render penuh 3 tab tanpa error |

## Hasil Verifikasi
- **PC `.NET 10`**: `ObdReader: 9 checks, 0 failed` (`MILESTONE: OBDREADER OK`)
- **Buitenzorg OS QEMU Live**: `bz install obdreader` + `run obdreader --selftest` -> `MILESTONE: OBDREADER OK`
- **Tangkapan Layar QEMU**: `01-gauges-dark.png`, `02-dtc-dark.png`, `03-gauges-en.png`, `04-gauges-light.png`.
