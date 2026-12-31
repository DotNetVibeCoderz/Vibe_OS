# Laporan Pengujian — LightCraft v0.24.0 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/lightcraft` v0.24.0 (`rev 345724cc`, `MIT OR Apache-2.0`)
- **Binary ELF**: `LIGHTCRAFT.ELF` (`12,769,568` bytes · `12.18 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/LightCraft/lightcraft.bzpkg` (`12,843,890` bytes · `12.25 MiB`)
- **SHA-256**: `32a5f6434ef29b87b61ee664b212e28b1bc7e26b70580f7a0578962283932d07`

## 1. Host PC Self-Test (`17/17 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/LightCraft/Cargo.toml -- --selftest
=== LightCraft v0.24.0 Self-Test (storytold/lightcraft + craft-bz-ui) ===
  [PASS] 01. Library: three JPEG photos: [(1440, 960), (1200, 800), (800, 1200)]
  [PASS] 02. Neutral settings keep the photo: mean difference 5.22 of 255 (raw working space 1.76)
  [PASS] 03. Exposure in stops: mean 54.0 / 76.6 / 100.5 at -1 / 0 / +1 EV
  [PASS] 04. White balance: red / blue 1.009 -> 1.206
  [PASS] 05. Automatic settings rescue a dark photo: +1.08 EV, shadows +52, mean 37.2 -> 45.1 (photo 76.6)
  [PASS] 06. HSL mixer: only the greens: field 18.5 -> 3.9, sky 38.1 -> 38.8
  [PASS] 07. Black and white: color 24.4 -> 0.05, mean 77.1
  [PASS] 08. Tone curve with the mouse: 3 points, picture changed by 9.1
  [PASS] 09. Slider with the mouse, undo & redo: +2.50 EV, undo +0.00, redo +2.50
  [PASS] 10. 41 presets with a strength: Teal & Orange changes 5.4; at 0 %: as before
  [PASS] 11. Gradient mask with the mouse: sky x0.52, field x1.00
  [PASS] 12. Brush mask with the mouse: under the stroke +7.6, below it +0.0
  [PASS] 13. Crop, rotate, straighten: 1:1 240x240, turned and straightened 213x319
  [PASS] 14. Remove a spot: 381 pixels repaired around it, 0 elsewhere
  [PASS] 15. Camera raw: write & develop a DNG: DNG of 97586 bytes, 360x240, 6460 K, mean 78.0, color 25.3
  [PASS] 16. Export JPEG, PNG, TIFF 16 bit, settings: 35624 bytes, 152218 bytes, 449264 bytes, 3897 bytes
  [PASS] 17. Phone 430x660 & TV 1440x820: 69% / 82% painted, 19 controls in the drawer
=== Result: 17/17 passed ===
MILESTONE: LIGHTCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`17/17 PASSED`)
- `bz install lightcraft` -> `RC=0` (`terpasang: lightcraft v0.24.0`)
- `run lightcraft --selftest` -> `17/17`, `MILESTONE: LIGHTCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-develop-dark-id.png` — sebelum dan sesudah **Otomatis** dalam layar belah (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-crop-light-id.png` — bingkai potong 16:9 (Light ID, Tab Alat)
  3. `docs/screenshot/03-grading-dark-en.png` — roda grading pada preset Cinematic (Dark EN, Tab Develop)
  4. `docs/screenshot/04-curve-light-en.png` — kurva nada empat titik (Light EN, Tab View)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 25.93% isi jendela berubah |
| Klik tombol tema | lulus: 67.7% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Dibangun ulang 2026-12-31
Paket v0.24.0 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 17/17 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
