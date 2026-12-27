# Laporan Pengujian & Verifikasi QEMU — TutorBelajar v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `TutorBelajar: 13 checks, 0 failed` (`MILESTONE: TUTORBELAJAR OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: tutorbelajar v1.0.0`, `TutorBelajar: 13 checks, 0 failed` (`MILESTONE: TUTORBELAJAR OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Tutor Gelap ID, Kuis Terjawab Gelap ID, Tutor EN, Tutor Terang ID) lolos pemeriksaan.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install tutorbelajar
[deploy] exec: run tutorbelajar --selftest
[clr] RustCLR managed runtime: TutorBelajar loaded (972 types, 4999 methods, 4005 native bindings)
TutorBelajar: 13 checks, 0 failed
MILESTONE: TUTORBELAJAR OK
[clr] TutorBelajar exited with 0: 62530 IL instructions, 23647 calls, 10402 managed allocations,
      0 collections (0 objects freed), peak 803 KiB live; Rust heap 29707 KiB in use of 32 MiB opened;
      1740 ms; JIT: 2327 calls ran compiled
[app] process 1002 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Education/TutorBelajar/tutorbelajar.bzpkg` (`150,043 bytes`, universal)
- SHA-256: `216a8efe408b5bde130f0fd9972ff61f1d0db7429edcfdc118fb8d5d3413fa5d`
