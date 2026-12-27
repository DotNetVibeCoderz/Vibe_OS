# Laporan Pengujian & Verifikasi QEMU — IramaBeat v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `IramaBeat: 16 checks, 0 failed` (`MILESTONE: IRAMABEAT OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: iramabeat v1.0.0`, `IramaBeat: 16 checks, 0 failed` (`MILESTONE: IRAMABEAT OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Lo-Fi Gelap ID, Nusantara Gelap ID, Synthwave EN, House Terang ID) lolos pemeriksaan osiloskop Skia, 4 kartu KPI, dan seluruh 96 pad sequencer.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install iramabeat
[deploy] exec: run iramabeat --selftest
[clr] RustCLR managed runtime: IramaBeat loaded (981 types, 4982 methods, 4005 native bindings)
IramaBeat: 16 checks, 0 failed
MILESTONE: IRAMABEAT OK
[clr] IramaBeat exited with 0: 8208874 IL instructions, 4588447 calls, 10487 managed allocations,
      1 collections (3148 objects freed), peak 4283 KiB live; Rust heap 35455 KiB in use of 40 MiB opened;
      18724 ms; JIT: 3951 calls ran compiled
[app] process 1003 exited with code 0x0
```

*(Catatan: tingginya jumlah instruksi IL berasal dari sintesis penuh 2-bar audio 16-bit PCM 22.05 kHz secara murni dalam C# untuk ekspor `BEAT.WAV` yang terverifikasi langsung di RustCLR QEMU.)*

## Artefak Paket

- Berkas: `packages/Multimedia/IramaBeat/iramabeat.bzpkg` (`129,998 bytes`, universal)
- SHA-256: `1b6cc2587bc2a9f405c162d08fff06a4f0ac82f073cf7d29fd1463650380a675`
