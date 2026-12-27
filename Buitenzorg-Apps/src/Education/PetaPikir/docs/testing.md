# Laporan Pengujian & Verifikasi QEMU — PetaPikir v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `PetaPikir: 14 checks, 0 failed` (`MILESTONE: PETAPIKIR OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: petapikir v1.0.0`, `PetaPikir: 14 checks, 0 failed` (`MILESTONE: PETAPIKIR OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Peta OS Gelap ID, Kerangka Teks ID, STEM EN, Produk Terang ID) lolos pemeriksaan cabang Bezier, pohon hierarki, dan kartu outline.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install petapikir
[deploy] exec: run petapikir --selftest
[clr] RustCLR managed runtime: PetaPikir loaded (993 types, 5017 methods, 4005 native bindings)
PetaPikir: 14 checks, 0 failed
MILESTONE: PETAPIKIR OK
[clr] PetaPikir exited with 0: 130495 IL instructions, 63996 calls, 30793 managed allocations,
      5 collections (22843 objects freed), peak 11373 KiB live; Rust heap 43275 KiB in use of 48 MiB opened;
      2720 ms; JIT: 23038 calls ran compiled
[app] process 1001 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Education/PetaPikir/petapikir.bzpkg` (`135,172 bytes`, universal)
- SHA-256: `a44e86355a05de71558562652539bb93efc1e79b88b122b1bb60ecde2f6eaf82`
