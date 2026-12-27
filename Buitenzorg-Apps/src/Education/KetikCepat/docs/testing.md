# Laporan Pengujian & Verifikasi — KetikCepat (`v1.0.0`)

**KetikCepat** dilengkapi **13 cek `--selftest`** otomatis yang memvalidasi 6 kurikulum latihan, deteksi karakter benar/salah & pelacak tombol terlemah, penghitungan **WPM & akurasi**, persistensi skor terbaik `SCORES.KTC`, pemetaan zona 10 jari QWERTY, dwibahasa **ID ↔ EN**, serta render tema Gelap & Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install ketikcepat
[deploy] exec: run ketikcepat --selftest
[clr] RustCLR managed runtime: KetikCepat loaded (968 types, 4999 methods, 4005 native bindings)
KetikCepat: 13 checks, 0 failed
MILESTONE: KETIKCEPAT OK
[clr] KetikCepat exited with 0: 65018 IL instructions, 27434 calls, 11516 managed allocations,
      0 collections (0 objects freed), peak 737 KiB live;
      Rust heap 29393 KiB in use of 32 MiB opened; 1751 ms; JIT: 5177 calls ran compiled
[app] process 1002 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Education/KetikCepat/ketikcepat.bzpkg` (`124.996` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `8936ff1ee29b9e6c7b096be646e85be102b2ea8826a07a54d80e1a17243d5612` |
| **Screenshot 1–4** | `01-prose-id-dark.png`, `02-code-drill-dark.png`, `03-prose-en-dark.png`, `04-prose-light.png` (semua 1280×720, lolos QA visual) |
