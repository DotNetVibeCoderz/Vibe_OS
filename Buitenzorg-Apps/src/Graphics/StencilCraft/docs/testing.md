# Laporan Pengujian — StencilCraft v0.1.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/stencilcraft` v0.1.1 (`rev 58bd68a4`, `MIT OR Apache-2.0`)
- **Binary ELF**: `STENCILCRAFT.ELF` (`33,993,824` bytes · `32.42 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/StencilCraft/stencilcraft.bzpkg` (`34,054,721` bytes · `32.48 MiB`)
- **SHA-256**: `7321d86b6bc3892c4f8f37f992a7c1d1a8469de84dc83dbf52b1bf93460b5d6b`

## 1. Host PC Self-Test (`24/24 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/StencilCraft/Cargo.toml -- --selftest
=== StencilCraft v0.1.1 Self-Test (storytold/stencilcraft + craft-bz-ui) ===
  [PASS] 01. Seven samples: kawung 117, letters 10, keychain 4, puzzle 2, botanical 33, rosette 53, herbs 16
  [PASS] 02. Sixteen templates: all open
  [PASS] 03. A square is turned: 3600 mm2, 81.4 mm wide
  [PASS] 04. Undo and redo: 2 steps
  [PASS] 05. Two shapes united: 4228 mm2, expected 4228
  [PASS] 06. An outline 5 mm outside: 70.00 mm wide
  [PASS] 07. The knife: 2 pieces of 1800 mm2
  [PASS] 08. The eraser: 3000 mm2 of 3600 left
  [PASS] 09. A corner is dragged: 4 nodes, 4200 mm2
  [PASS] 10. Letters: 122, 148 and 109 mm wide
  [PASS] 11. Twenty-four makers: 24 work
  [PASS] 12. A puzzle of 3 x 4: 2 shapes, 10429 mm2
  [PASS] 13. A QR code: 1 shapes, 30.4 mm
  [PASS] 14. Ten kinds of passes: 10 set
  [PASS] 15. The width of the cut: 60 mm becomes 60.40 mm
  [PASS] 16. G-code of the square: 240.0 mm in 1 stroke, 15 lines, y upwards true
  [PASS] 17. The batik on the machine; a fold is left out: 117 strokes, 7.8 m
  [PASS] 18. Divided over sheets: A4 Ok(2), A5 Ok(6)
  [PASS] 19. A project saved and opened: 195530 bytes
  [PASS] 20. SVG, DXF and PDF, out and in: svg 54640 bytes (288 mm), dxf 194789 bytes (288 mm), pdf 8974 bytes (288 mm)
  [PASS] 21. PNG out; a picture becomes lines: 1772 wide, 2 shapes
  [PASS] 22. Drawing and moving with the pointer, arrow keys: 60 x 40 mm, moved by 20, 30, nudged by 1
  [PASS] 23. Four ways to look at the work: 6.1, 8.5 and 1.8 apart
  [PASS] 24. Phone 430x660 & TV 1440x820: 100% / 100% painted, 20 controls in the drawer
=== Result: 24/24 passed ===
MILESTONE: STENCILCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`24/24 PASSED`)
- `bz install stencilcraft` -> `RC=0` (`terpasang: stencilcraft v0.1.1`)
- `run stencilcraft --selftest` -> `24/24`, `MILESTONE: STENCILCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-kawung-dark-id.png` — stensil batik kawung dengan satu bentuk terpilih (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-result-light-en.png` — roset berlapis setelah dipotong (Light EN, Tab Arrange)
  3. `docs/screenshot/03-toolpath-dark-en.png` — jalur alat laser di 60% dan panel Machine (Dark EN, Tab View)
  4. `docs/screenshot/04-puzzle-light-id.png` — puzzle hati dan panel Buat (Light ID, Tab Efek)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 2.55% isi jendela berubah |
| Klik tombol tema | lulus: 60.5% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Path pembuat dibersihkan 2026-12-31
Nama pengguna komputer pembuat di dalam path sumber pada ELF v0.1.1 diganti kata netral sepanjang yang sama. ELF tidak dikompilasi ulang: ukuran dan kodenya tetap. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 24/24 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
