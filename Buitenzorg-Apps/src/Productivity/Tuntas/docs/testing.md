# Laporan Pengujian & Verifikasi — Tuntas (`v1.0.0`)

**Tuntas** dilengkapi **21 cek `--selftest`** otomatis yang memverifikasi 3 kolom Kanban, perpindahan status, filter prioritas, persistensi `.TNT`, ekspor checklist Markdown, mesin hitung mundur Pomodoro 25/5 & pergantian fase, cincin progres `RustBCL Skia`, dwibahasa **ID ↔ EN**, serta render tema Gelap & Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install tuntas
[deploy] exec: run tuntas --selftest
[clr] RustCLR managed runtime: Tuntas loaded (984 types, 5019 methods, 4005 native bindings)
Tuntas: 21 checks, 0 failed
MILESTONE: TUNTAS OK
[clr] Tuntas exited with 0: 75649 IL instructions, 25438 calls, 9590 managed allocations,
      0 collections (0 objects freed), peak 1209 KiB live;
      Rust heap 33103 KiB in use of 40 MiB opened; 1909 ms; JIT: 3117 calls ran compiled
[app] process 1002 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Productivity/Tuntas/tuntas.bzpkg` (`143.473` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `0cae53a9a5da2b13f6669f6bfad1fd0abae570691d7726905e2acbcc42775cb8` |
| **Screenshot 1–4** | `01-kanban-dark.png`, `02-focus-dark.png`, `03-kanban-en.png`, `04-kanban-light.png` (semua 1280×720, lolos QA visual) |
