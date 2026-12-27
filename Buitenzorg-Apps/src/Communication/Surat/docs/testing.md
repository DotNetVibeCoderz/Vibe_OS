# Laporan Pengujian & Verifikasi QEMU — Surat v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `Surat: 12 checks, 0 failed` (`MILESTONE: SURAT OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: surat v1.0.0`, `Surat: 12 checks, 0 failed` (`MILESTONE: SURAT OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Inbox Gelap ID, Compose Gelap ID, Inbox EN, Inbox Terang ID) lolos pemeriksaan.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install surat
[deploy] exec: run surat --selftest
[clr] RustCLR managed runtime: Surat loaded (965 types, 5008 methods, 4005 native bindings)
Surat: 12 checks, 0 failed
MILESTONE: SURAT OK
[clr] Surat exited with 0: 83537 IL instructions, 29286 calls, 10976 managed allocations,
      0 collections (0 objects freed), peak 897 KiB live; Rust heap 29763 KiB in use of 32 MiB opened;
      2689 ms; JIT: 3631 calls ran compiled
[app] process 1000 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Communication/Surat/surat.bzpkg` (`123,341 bytes`, universal)
- SHA-256: `77764ee62548d0061f0c66748528626e0b9096e3e1bdb44f5108e348fffff2ac`
