# Laporan Pengujian — CadCraft v0.22.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/cadcraft` v0.22.1 (`rev e0992d13`, `MIT OR Apache-2.0`)
- **Binary ELF**: `CADCRAFT.ELF` (`25,432,896` bytes · `24.25 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/CadCraft/cadcraft.bzpkg` (`25,493,177` bytes · `24.31 MiB`)
- **SHA-256**: `b3fc40497b2c33401fdda4d20614fe0efbadea67c8da4555c0f0369b889c06db`

## 1. Host PC Self-Test (`20/20 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/CadCraft/Cargo.toml -- --selftest
=== CadCraft v0.22.1 Self-Test (storytold/cadcraft + craft-bz-ui) ===
  [PASS] 01. Example: the house: 67 objects of 8 kinds, 11 layers, 8525 x 9340
  [PASS] 02. The picture of the drawing, dark and light: 23496 pixels of lines; 246 mean brightness on white
  [PASS] 03. LINE by clicks; snapping to endpoints: 3 lines, the third joins their ends exactly: true
  [PASS] 04. Typed: absolute, relative and polar points: corner at Some((400.0, 300.0))
  [PASS] 05. Alias C with spaces; a rectangle by one drag: radius 80, area 20112
  [PASS] 06. OFFSET: 500 x 200 inside, area 100000
  [PASS] 07. FILLET: arc Some((60.0, 540.0, 260.0))
  [PASS] 08. TRIM: lengths [300.0, 400.0]
  [PASS] 09. Window and crossing selection: 1 inside, 2 touched
  [PASS] 10. MOVE a selection; radius with the slider: both at y = 150: true; radius 120: true, 1 undo step
  [PASS] 11. Dragging a grip, with snapping: 3 grips; the end is at Some((700.0, 400.0))
  [PASS] 12. Polar array and a dimension: 8 circles, the dimension says 600
  [PASS] 13. Hatching around an island: area 99894 of 99894
  [PASS] 14. Layers: hidden and locked: 4 objects, 1 left after erasing all
  [PASS] 15. Undo and redo: 1 -> 4 -> 1
  [PASS] 16. Ortho; text on the command line: level: true; text "Buitenzorg OS"
  [PASS] 17. DXF and DWG, saved and opened again: 67 objects; dxf 53512 bytes -> Ok(67), dwg 29262 bytes -> Ok(67)
  [PASS] 18. PDF, SVG and PNG: 15516 bytes, 342544 bytes, 69709 bytes; picture Some((1600, 1100, 16.63933181818182))
  [PASS] 19. An architect's file; a sheet for printing: 58 objects with a table; the sheet's brightness is 152
  [PASS] 20. Phone 430x660 & TV 1440x820: 100% / 100% painted, 38 controls in the drawer
=== Result: 20/20 passed ===
MILESTONE: CADCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`20/20 PASSED`)
- `bz install cadcraft` -> `RC=0` (`terpasang: cadcraft v0.22.1`)
- `run cadcraft --selftest` -> `20/20`, `MILESTONE: CADCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-house-dark-id.png` — denah rumah tipe 36 dengan garis yang sedang digambar dan titik tangkap (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-select-light-id.png` — perabot terpilih dengan sifat objeknya (Light ID, Tab Susun)
  3. `docs/screenshot/03-sheet-dark-en.png` — lembar cetak apartemen (Dark EN, Tab View)
  4. `docs/screenshot/04-gear-light-en.png` — roda gigi dan perintah ukuran garis tengah (Light EN, Tab Annotate)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 4.25% isi jendela berubah |
| Klik tombol tema | lulus: 95.1% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Path pembuat dibersihkan 2026-12-31
Nama pengguna komputer pembuat di dalam path sumber pada ELF v0.22.1 diganti kata netral sepanjang yang sama. ELF tidak dikompilasi ulang: ukuran dan kodenya tetap. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 20/20 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
