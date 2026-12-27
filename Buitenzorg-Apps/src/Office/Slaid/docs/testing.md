# Laporan Pengujian & Verifikasi QEMU — Slaid v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `Slaid: 15 checks, 0 failed` (`MILESTONE: SLAID OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: slaid v1.0.0`, `Slaid: 15 checks, 0 failed` (`MILESTONE: SLAID OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Editor Gelap ID, Presentasi Safir F5, Editor EN, Gading Terang ID) lolos pemeriksaan kontras, tata letak, dan bebas teks terpotong.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install slaid
[deploy] exec: run slaid --selftest
[clr] RustCLR managed runtime: Slaid loaded (982 types, 4996 methods, 4005 native bindings)
Slaid: 15 checks, 0 failed
MILESTONE: SLAID OK
[clr] Slaid exited with 0: 104285 IL instructions, 28907 calls, 10992 managed allocations,
      2 collections (8728 objects freed), peak 6741 KiB live; Rust heap 35752 KiB in use of 40 MiB opened;
      4857 ms; JIT: 3606 calls ran compiled
[app] process 1000 exited with code 0x0
```

## Cakupan 15 Pengujian Otomatis (`SlaidApp.SelfTest`)

1. Verifikasi 4 slide awal mencakup seluruh tata letak (*Hero*, *Bullets*, *Metrics*, *Quote*).
2. Operasi tambah slide (`AddSlide`) dan hapus slide aktif (`DeleteActive`).
3. Persistensi bolak-balik berkas `.SLD` (`SaveSld` → `LoadSld`) dengan kesesuaian judul persis.
4. Validasi ekspor dek `.HTML` memuat elemen `<section class="slide">`.
5. Render kanvas Skia `SlideArt.RenderSlide` pada ketiga tema dek (`Obsidian`, `Sapphire`, `Ivory`) pada resolusi `640×360`.
6. Pergantian bahasa dwibahasa `ID ↔ EN` (label UI & konten dek terlokalisasi).
7. Render frame headless untuk 4 mode utama: Editor Gelap ID, Mode Presentasi F5, Editor EN, dan Tema Terang/Ivory.

## Artefak Paket

- Berkas: `packages/Office/Slaid/slaid.bzpkg` (`116,681 bytes`, universal every processor)
- SHA-256: `d7f55c1af7525c859e46887fe48e093646e4d89508f29fef9d68f8e636e04810`
