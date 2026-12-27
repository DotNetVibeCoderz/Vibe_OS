# Laporan Pengujian & Verifikasi — Sudoku (`v1.0.0`)

**Sudoku** dilengkapi **19 cek `--selftest`** otomatis yang memverifikasi papan solusi 9×9 valid, jaminan **solusi tunggal** (`CountSolutions == 1`) pada level Mudah/Sedang/Sulit/Harian, determinisme Tantangan Harian, mode Catatan Pensil 3×3, deteksi konflik, Petunjuk Cerdas MRV, Urung multi-langkah, penyelesaian penuh + simpan statistik, dwibahasa **ID ↔ EN**, serta render tema Gelap & Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install sudoku
[deploy] exec: run sudoku --selftest
[clr] RustCLR managed runtime: Sudoku loaded (968 types, 4998 methods, 4005 native bindings)
Sudoku: 19 checks, 0 failed
MILESTONE: SUDOKU OK
[clr] Sudoku exited with 0: 60101 IL instructions, 26433 calls, 9846 managed allocations,
      0 collections (0 objects freed), peak 641 KiB live;
      Rust heap 29359 KiB in use of 32 MiB opened; 2559 ms; JIT: 2676 calls ran compiled
[app] process 1003 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Games/Sudoku/sudoku.bzpkg` (`143.286` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `2f4401d12104fd2ae862f8c2cebda0fa254b4fb974f132e0f575f83e291b8dc7` |
| **Screenshot 1–4** | `01-medium-notes-dark.png`, `02-daily-dark.png`, `03-hard-en.png`, `04-medium-light.png` (semua 1280×720, lolos QA visual) |
