# Laporan Pengujian & Verifikasi QEMU — SketsaVektor v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `SketsaVektor: 13 checks, 0 failed` (`MILESTONE: SKETSAVEKTOR OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: sketsavektor v1.0.0`, `SketsaVektor: 13 checks, 0 failed` (`MILESTONE: SKETSAVEKTOR OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Arsitektur Gelap ID, Flowchart Gelap ID, Jaringan EN, Arsitektur Terang ID) lolos pemeriksaan bentuk, panah, handle seleksi, dan kotak teks.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install sketsavektor
[deploy] exec: run sketsavektor --selftest
[clr] RustCLR managed runtime: SketsaVektor loaded (995 types, 5032 methods, 4005 native bindings)
SketsaVektor: 13 checks, 0 failed
MILESTONE: SKETSAVEKTOR OK
[clr] SketsaVektor exited with 0: 114186 IL instructions, 30291 calls, 12625 managed allocations,
      4 collections (10392 objects freed), peak 12015 KiB live; Rust heap 41164 KiB in use of 48 MiB opened;
      3347 ms; JIT: 4193 calls ran compiled
[app] process 1000 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Graphics/SketsaVektor/sketsavektor.bzpkg` (`119,679 bytes`, universal)
- SHA-256: `b82860643362814440270b48f927b2fee920d70c79d46be9c47bb320e0c612a0`
