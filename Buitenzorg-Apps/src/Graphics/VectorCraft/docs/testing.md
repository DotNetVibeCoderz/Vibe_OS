# Laporan Pengujian — VectorCraft v0.25.3 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-30
- **Upstream**: `storytold/vectorcraft` v0.25.3 (`rev 0f0382f5`, `Apache-2.0 OR MIT`)
- **Binary ELF**: `VECTORCRAFT.ELF` (`37,681,632` bytes · `35.94 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/VectorCraft/vectorcraft.bzpkg` (`37,761,160` bytes · `36.01 MiB`)
- **SHA-256**: `8c56f371e9b5ead130850ed4a562c576c4eaf6db7a218b97d829269863810a64`

## 1. Host PC Self-Test (`13/13 PASSED`)
```text
$ cargo +1.100.0 run --release --manifest-path src/Graphics/VectorCraft/Cargo.toml -- --selftest
=== VectorCraft v0.25.3 Self-Test (storytold/vectorcraft + craft-bz-ui) ===
  [PASS] 01. vectorcraft-text fonts & layout: 2 faces, title ink 328x72 pt
  [PASS] 02. vectorcraft-doc artwork: 2 artboards, 5 layers, 243 objects
  [PASS] 03. craft-pathops shape modes: Unite/Minus/Intersect/Exclude = [15000, 5000, 5000, 10000]
  [PASS] 04. vectorcraft-render CPU canvas: 80.3% painted, sun rgb [255, 234, 181]
  [PASS] 05. Pathfinder Unite + undo/redo: 243 -> 242 -> undo 243 -> redo 242
  [PASS] 06. Bézier pen tool: 5 anchors, 3 smooth
  [PASS] 07. Offset path & outline stroke: width 112.0, ring area 3142
  [PASS] 08. Insert, gradient, stroke, shadow: +7 objects, Radial #FDE68A→#BE185D, stroke 5 pt
  [PASS] 09. vectorcraft-svg round trip: 351280 bytes, 972 objects read back, mean difference 0.06/255
  [PASS] 10. vectorcraft-pdf export: 60263 bytes, 2 pages read back
  [PASS] 11. PNG export + Light EN Phone 430x660: PNG Some((540, 720)) 197635 bytes, phone chrome true
  [PASS] 12. Responsive TV 10-Foot 1440x820 mode: TV 10ft chrome OK
  [PASS] 13. Mouse drag, Shift select, pan, undo: moved 47 x 31 pt, undone=true, pair=true, panned=true from (148, 200)
=== Result: 13/13 passed ===
MILESTONE: VECTORCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`13/13 PASSED`)
- `bz install vectorcraft` -> `RC=0` (`terpasang: vectorcraft v0.25.3`)
- `run vectorcraft --selftest` -> `13/13`, `MILESTONE: VECTORCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-illustration-dark-id.png` — poster ilustrasi dengan bunga terpilih (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-pathfinder-lab-light-id.png` — lab Pathfinder dengan sepasang bentuk terpilih (Light ID)
  3. `docs/screenshot/03-bezier-pen-dark-en.png` — pena Bézier dengan titik dan gagang kurva (Dark EN, Tab Insert)
  4. `docs/screenshot/04-outline-view-light-en.png` — tampilan garis luar (Light EN, Tab View)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 0.54% isi jendela berubah |
| Klik tombol tema | lulus: 54.1% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Path pembuat dibersihkan 2026-12-31
Nama pengguna komputer pembuat di dalam path sumber pada ELF v0.25.3 diganti kata netral sepanjang yang sama. ELF tidak dikompilasi ulang: ukuran dan kodenya tetap. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 13/13 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
