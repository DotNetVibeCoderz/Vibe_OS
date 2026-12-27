# Laporan Pengujian & Verifikasi QEMU — ApiLab v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `ApiLab: 12 checks, 0 failed` (`MILESTONE: APILAB OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: apilab v1.0.0`, `ApiLab: 12 checks, 0 failed` (`MILESTONE: APILAB OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (GET Gelap ID, POST 201 Gelap ID, Health EN, GET Terang ID) lolos pemeriksaan.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install apilab
[deploy] exec: run apilab --selftest
[clr] RustCLR managed runtime: ApiLab loaded (975 types, 5003 methods, 4005 native bindings)
ApiLab: 12 checks, 0 failed
MILESTONE: APILAB OK
[clr] ApiLab exited with 0: 81251 IL instructions, 28213 calls, 9348 managed allocations,
      0 collections (0 objects freed), peak 679 KiB live; Rust heap 39114 KiB in use of 40 MiB opened;
      2209 ms; JIT: 3808 calls ran compiled
[app] process 1001 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Developer/ApiLab/apilab.bzpkg` (`111,567 bytes`, universal)
- SHA-256: `e110f91813585311bee069c39b43ba0ec04092ff62c7f1a162bf9413730fd5f3`
