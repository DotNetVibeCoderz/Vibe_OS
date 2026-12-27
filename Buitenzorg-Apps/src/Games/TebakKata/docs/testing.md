# Laporan Pengujian & Verifikasi QEMU — TebakKata v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `TebakKata: 17 checks, 0 failed` (`MILESTONE: TEBAKKATA OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: tebakkata v1.0.0`, `TebakKata: 17 checks, 0 failed` (`MILESTONE: TEBAKKATA OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Katla Gelap ID, Kemenangan Gelap ID, Wordle EN, Katla Terang ID) lolos pemeriksaan grid 6×5, pewarnaan QWERTY, statistik, dan petunjuk.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install tebakkata
[deploy] exec: run tebakkata --selftest
[clr] RustCLR managed runtime: TebakKata loaded (968 types, 5031 methods, 4005 native bindings)
TebakKata: 17 checks, 0 failed
MILESTONE: TEBAKKATA OK
[clr] TebakKata exited with 0: 54925 IL instructions, 19760 calls, 9191 managed allocations,
      0 collections (0 objects freed), peak 626 KiB live; Rust heap 29513 KiB in use of 32 MiB opened;
      1592 ms; JIT: 2962 calls ran compiled
[app] process 1003 exited with code 0x0
```

## Cakupan 17 Pengujian Otomatis (`WordApp.SelfTest`)

1. Validasi integritas seluruh **80 kata ID** dan **80 kata EN**: masing-masing tepat 5 huruf kapital ASCII `A–Z` tanpa duplikat.
2. Pengujian evaluasi 2-lintasan huruf ganda (`OOROO` vs `BOGOR` → `[Absent, Correct, Present, Correct, Absent]`) dan kecocokan penuh (`HUJAN` vs `HUJAN`).
3. Validasi guard kata (`BOGOR` diterima, `ZZZZZ` tanpa vokal ditolak).
4. Alur permainan penuh: pengetikan, pembaruan warna papan ketik, kenaikan prioritas `Present → Correct`, sistem petunjuk 2-tingkat, deteksi kemenangan, dan pencatatan statistik distribusi baris.
5. Persistensi bolak-balik `.TKT` (`SaveTkt` → `LoadTkt`).
6. Peralihan dwibahasa & bank kata `ID ↔ EN`, serta render frame headless (Demo ID Gelap, Demo EN Gelap, Demo ID Terang).

## Artefak Paket

- Berkas: `packages/Games/TebakKata/tebakkata.bzpkg` (`136,006 bytes`, universal every processor)
- SHA-256: `d32cfd57fbde98dadb5f7440ad8f65fe3119566ad5dbf63cde3d90cd3212fb87`
