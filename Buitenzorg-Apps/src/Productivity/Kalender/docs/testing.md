# Laporan Pengujian & Verifikasi — Kalender (`v1.0.0`)

**Kalender** dilengkapi **20 cek `--selftest`** otomatis yang memverifikasi hari libur nasional Indonesia 2026–2027, konverter kalender Hijriah offline, CRUD acara & proteksi libur sistem, persistensi `.KLD`, ekspor standar RFC 5545 `.ICS`, dwibahasa **ID ↔ EN**, serta render tampilan Bulan & Agenda pada tema Gelap & Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install kalender
[deploy] exec: run kalender --selftest
[clr] RustCLR managed runtime: Kalender loaded (967 types, 5021 methods, 4005 native bindings)
Kalender: 20 checks, 0 failed
MILESTONE: KALENDER OK
[clr] Kalender exited with 0: 87909 IL instructions, 41412 calls, 11856 managed allocations,
      0 collections (0 objects freed), peak 912 KiB live;
      Rust heap 30528 KiB in use of 32 MiB opened; 2043 ms; JIT: 3892 calls ran compiled
[app] process 1001 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Productivity/Kalender/kalender.bzpkg` (`129.496` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `acfe9a5bb3726a2d08a94dd63769265a5039043d4f607e992a55514e154f7987` |
| **Screenshot 1–4** | `01-month-dark.png`, `02-agenda-dark.png`, `03-month-en.png`, `04-month-light.png` (semua 1280×720, lolos QA visual) |
