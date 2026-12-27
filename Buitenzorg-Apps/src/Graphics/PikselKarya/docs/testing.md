# Laporan Pengujian & Verifikasi QEMU — PikselKarya v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `PikselKarya: 14 checks, 0 failed` (`MILESTONE: PIKSELKARYA OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: pikselkarya v1.0.0`, `PikselKarya: 14 checks, 0 failed` (`MILESTONE: PIKSELKARYA OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Robot Gelap ID, Kujang Gelap ID, Phoenix Mirror-X EN, Robot Terang ID) lolos pemeriksaan grid 16×16, pratinjau 7×, dan 4 kartu frame.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install pikselkarya
[deploy] exec: run pikselkarya --selftest
[clr] RustCLR managed runtime: PikselKarya loaded (976 types, 4982 methods, 4005 native bindings)
PikselKarya: 14 checks, 0 failed
MILESTONE: PIKSELKARYA OK
[clr] PikselKarya exited with 0: 94302 IL instructions, 24572 calls, 12001 managed allocations,
      0 collections (0 objects freed), peak 1143 KiB live; Rust heap 32045 KiB in use of 40 MiB opened;
      1743 ms; JIT: 3175 calls ran compiled
[app] process 1002 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Graphics/PikselKarya/pikselkarya.bzpkg` (`134,367 bytes`, universal)
- SHA-256: `beef6143531e7f5e9f3b61621c50d7505d9327941596915f471b3ea259911d2a`
