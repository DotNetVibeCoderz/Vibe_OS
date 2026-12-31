# Laporan Pengujian — AniCraft v0.4.0 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/anicraft` v0.4.0 (`rev 5e07c6a5`, `MIT OR Apache-2.0`)
- **Binary ELF**: `ANICRAFT.ELF` (`15,963,280` bytes · `15.22 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Multimedia/AniCraft/anicraft.bzpkg` (`16,025,770` bytes · `15.28 MiB`)
- **SHA-256**: `0185b0466b788969bb30c11ef46f7701ef44997a60ae5382681461640ae4078d`

## 1. Host PC Self-Test (`18/18 PASSED`)
```text
$ cargo run --release --manifest-path src/Multimedia/AniCraft/Cargo.toml -- --selftest
=== AniCraft v0.4.0 Self-Test (storytold/anicraft + craft-bz-ui) ===
  [PASS] 01. Example: the kite: 6 layers, 15 keyframes, 72 frames, 4 symbols
  [PASS] 02. Frames differ, the same frame does not: frame 1 and 31 are 6.0 apart
  [PASS] 03. Playback in time, with loop: 21 frames in 0.9 s, Some(61) to Some(9)
  [PASS] 04. Sound on the timeline: peak 0.36, a note starts every quarter second
  [PASS] 05. Draw a rectangle with the mouse: 1 object, its middle is Some((0.9372549, 0.26666668, 0.26666668))
  [PASS] 06. Oval, star, line, pencil, brush; undo: 6 objects, undo 5, redo 6
  [PASS] 07. Move with the mouse, one undo step: moved by 101, 40
  [PASS] 08. Scale and rotate with the handles: x1.49, a quarter turn makes it 301 wide and 448 high
  [PASS] 09. Symbol, keyframe and classic tween: 100 -> 500 -> 900 (Menjadi simbol di pustaka, Gerak antar-kunci dibuat)
  [PASS] 10. Easing: Quad in is at 0.25 halfway, Back out overshoots to 1.09
  [PASS] 11. Drag a keyframe on the timeline: keyframes at [0, 30]
  [PASS] 12. Shape tween mixes form and color: halfway the middle is Some((0.5, 0.5)) (Gerak antar-kunci dibuat)
  [PASS] 13. Layers: new, hide, mask, delete: 6 -> 7 -> 6, hiding changes 18.8
  [PASS] 14. Onion skin, typing text: ghosts change 0.22, text "Quiz zoo"
  [PASS] 15. Camera, templates: zooming in changes 53.8
  [PASS] 16. Export project, Lottie, SVG, PNG, HTML, sprites: anicraft 228937 bytes, json 55863 bytes, svg 14296 bytes, png 14514 bytes, html 391296 bytes, sprites 65413 bytes
  [PASS] 17. GIF and WebP; open project and Lottie again: 156767 bytes, 171640 bytes; project 6 layers, 72 frames; Lottie 13 layers, 72.0 frames
  [PASS] 18. Phone 430x660 & TV 1440x820: 87% / 87% painted, 24 controls in the drawer
=== Result: 18/18 passed ===
MILESTONE: ANICRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`18/18 PASSED`)
- `bz install anicraft` -> `RC=0` (`terpasang: anicraft v0.4.0`)
- `run anicraft --selftest` -> `18/18`, `MILESTONE: ANICRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-timeline-dark-id.png` — adegan layang-layang dengan bayangan frame dan kurva laju (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-layers-light-id.png` — bola pantul dengan daftar layer (Light ID, Tab Layer)
  3. `docs/screenshot/03-rig-dark-en.png` — lengan tiga layer berangkai (Dark EN, Tab File)
  4. `docs/screenshot/04-tween-light-en.png` — simbol terpilih di tengah gerak klasik (Light EN, Tab Animate)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 3.12% isi jendela berubah |
| Klik tombol tema | lulus: 65.1% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Dibangun ulang 2026-12-31
Paket v0.4.0 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 18/18 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
