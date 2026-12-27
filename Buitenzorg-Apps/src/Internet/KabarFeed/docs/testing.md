# Laporan Pengujian & Verifikasi QEMU — KabarFeed v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `KabarFeed: 13 checks, 0 failed` (`MILESTONE: KABARFEED OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: kabarfeed v1.0.0`, `KabarFeed: 13 checks, 0 failed` (`MILESTONE: KABARFEED OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Semua Kabar Gelap ID, Disimpan Gelap ID, All Stories EN, Semua Kabar Terang ID) lolos pemeriksaan.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install kabarfeed
[deploy] exec: run kabarfeed --selftest
[clr] RustCLR managed runtime: KabarFeed loaded (968 types, 5011 methods, 4005 native bindings)
KabarFeed: 13 checks, 0 failed
MILESTONE: KABARFEED OK
[clr] KabarFeed exited with 0: 67597 IL instructions, 26762 calls, 12058 managed allocations,
      0 collections (0 objects freed), peak 884 KiB live; Rust heap 29599 KiB in use of 32 MiB opened;
      1800 ms; JIT: 2735 calls ran compiled
[app] process 1003 exited with code 0x0
```

## Artefak Paket

- Berkas: `packages/Internet/KabarFeed/kabarfeed.bzpkg` (`132,262 bytes`, universal)
- SHA-256: `aff894bcbf75476a851cfee7872be165985d198514dd10155e0a9358cc8d6877`
