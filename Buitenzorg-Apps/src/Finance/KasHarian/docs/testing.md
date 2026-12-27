# Laporan Pengujian & Verifikasi QEMU — KasHarian v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `KasHarian: 16 checks, 0 failed` (`MILESTONE: KASHARIAN OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: kasharian v1.0.0`, `KasHarian: 16 checks, 0 failed` (`MILESTONE: KASHARIAN OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Buku Kas Gelap ID, Studio Invoice Gelap ID, Cashbook EN, Buku Kas Terang ID) lolos pemeriksaan KPI, donat Skia, dan kolom input.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install kasharian
[deploy] exec: run kasharian --selftest
[clr] RustCLR managed runtime: KasHarian loaded (985 types, 5044 methods, 4005 native bindings)
KasHarian: 16 checks, 0 failed
MILESTONE: KASHARIAN OK
[clr] KasHarian exited with 0: 86773 IL instructions, 26677 calls, 9584 managed allocations,
      0 collections (0 objects freed), peak 1926 KiB live; Rust heap 34020 KiB in use of 40 MiB opened;
      1881 ms; JIT: 2986 calls ran compiled
[app] process 1001 exited with code 0x0
```

## Cakupan 16 Pengujian Otomatis (`KasApp.SelfTest`)

1. Validasi 8 transaksi pembuka, total pemasukan (`Rp 24.550.000`), total pengeluaran (`Rp 8.400.000`), saldo bersih (`Rp 16.150.000`), dan rasio tabungan (`66%`).
2. Agregasi 5 kategori pengeluaran dan rincian saldo multi-dompet.
3. Penambahan transaksi (`AddTx`), simpan/muat bolak-balik `.KAS` (`SaveKas` → `LoadKas`).
4. Ekspor laporan `.CSV` dan validasi header serta baris data.
5. Perhitungan Studio Invoice (subtotal `Rp 13.500.000`, PPN 11% `Rp 1.485.000`, total `Rp 14.985.000`) dan ekspor `INVOICE.HTML`.
6. Render grafik donat Skia `ExpenseDonutArt.Render` pada tema gelap dan terang.
7. Pergantian bahasa `ID ↔ EN` serta render headless 4 skenario antarmuka utama.

## Artefak Paket

- Berkas: `packages/Finance/KasHarian/kasharian.bzpkg` (`122,571 bytes`, universal every processor)
- SHA-256: `7ef9dd5740721fddeb33a7532ce880d7df0bf06505144689a12fda70cec80aed`
