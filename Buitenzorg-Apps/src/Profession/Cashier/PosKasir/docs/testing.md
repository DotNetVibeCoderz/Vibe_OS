# PosKasir — Pengujian & Verifikasi

## Automated Self-Test (`--selftest`)

`PosKasir` menjalankan 9 pemeriksaan otomatis di PC `.NET 10` dan emulator **Buitenzorg OS (QEMU)**:

| # | Pemeriksaan | Target Verifikasi |
|---|---|---|
| 1 | Seed katalog & shift | 12 SKU ritel + 5 transaksi shift awal |
| 2 | Pemindai barcode | Kode valid menambah keranjang; kode asing ditolak |
| 3 | Kalkulasi pajak & diskon | Diskon 10% + PPN 11% presisi hingga rupiah |
| 4 | Checkout tunai | Pengurangan stok & perhitungan uang kembalian |
| 5 | Database SQLite 3 asli | Header biner `SQLite format 3\0` & reload round-trip `POSKASIR.DB` |
| 6 | Ekspor struk & CSV | Berkas `.TXT` termal & `SHIFT_REPORT.CSV` tercipta valid |
| 7 | Render grafik Skia | Render grafik analitik shift & struk termal 58mm |
| 8 | Dwibahasa ID/EN | Pergantian label `Kasir` ↔ `Register` |
| 9 | Headless UI 1020×620 | Layout & render multi-tab tanpa kesalahan |

## Hasil Verifikasi
- **PC `.NET 10`**: `PosKasir: 9 checks, 0 failed` (`MILESTONE: POSKASIR OK`)
- **Buitenzorg OS QEMU Live**: `bz install poskasir` + `run poskasir --selftest` -> `MILESTONE: POSKASIR OK`
- **Tangkapan Layar QEMU**: 4 tampilan terverifikasi (`01-register-dark.png`, `02-reports-dark.png`, `03-receipt-en.png`, `04-register-light.png`).
