# Laporan Pengujian & Verifikasi — Naskah (`v1.0.0`)

**Naskah** dilengkapi **19 cek `--selftest`** otomatis yang memverifikasi parser blok dokumen, metrik penulisan, sisip format, seluruh 3 templat dwibahasa, ekspor `.MD`/`.HTML`, raster A4 `RustBCL Skia`, serta render mode Belah/Tulis/Pratinjau pada tema Gelap & Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install naskah
[deploy] exec: run naskah --selftest
[clr] RustCLR managed runtime: Naskah loaded (981 types, 5014 methods, 4005 native bindings)
Naskah: 19 checks, 0 failed
MILESTONE: NASKAH OK
[clr] Naskah exited with 0: 124005 IL instructions, 43542 calls, 15791 managed allocations,
      1 collections (7374 objects freed), peak 7882 KiB live;
      Rust heap 40458 KiB in use of 40 MiB opened; 4012 ms; JIT: 4386 calls ran compiled
[app] process 1000 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Office/Naskah/naskah.bzpkg` (`141.067` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `da4e3ee61378b85c2c585a1a5fd4658c016826ce4a5da6a3ffa410ba6d2511f0` |
| **Screenshot 1–4** | `01-report-split-dark.png`, `02-letter-split-dark.png`, `03-cv-split-en.png`, `04-report-light.png` (semua 1280×720, lolos QA visual) |
