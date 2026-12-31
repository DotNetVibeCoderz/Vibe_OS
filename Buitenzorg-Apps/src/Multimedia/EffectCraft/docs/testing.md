# Laporan Pengujian — EffectCraft v0.27.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/effectcraft` v0.27.1 (`rev 79446981`, `MIT OR Apache-2.0`)
- **Binary ELF**: `EFFECTCRAFT.ELF` (`37,073,216` bytes · `35.36 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Multimedia/EffectCraft/effectcraft.bzpkg` (`37,151,633` bytes · `35.43 MiB`)
- **SHA-256**: `824a37e2a7b790a1dfd3dce310f264daa33cd057cc1a90f9c7c321ab16bcc36a`

## 1. Host PC Self-Test (`23/23 PASSED`)
```text
$ cargo run --release --manifest-path src/Multimedia/EffectCraft/Cargo.toml -- --selftest
=== EffectCraft v0.27.1 Self-Test (storytold/effectcraft + craft-bz-ui) ===
  [PASS] 01. Example: Rain City: layers, effects, seconds: Some((9, 4, 8.0))
  [PASS] 02. Frames differ, the same frame does not: 0 s and 4 s are 16.5 apart
  [PASS] 03. A thread draws, the window goes on: window painted in 17 ms, the frame took 55 ms
  [PASS] 04. Playback in time, over and over: frame Some(42) to Some(34) in 0.7 s, 12 frames ready
  [PASS] 05. Rectangle, ellipse, star and pen: 4 layers in 320x180: [40, 160, 220] [250, 196, 34] [240, 128, 48] [40, 160, 220] [16, 19, 28]
  [PASS] 06. Move with the mouse, one undo step: [350.0492610837439, 300.5911330049261, 0.0] -> [451.0, 341.0, 0.0], undo [350.0492610837439, 300.5911330049261, 0.0]
  [PASS] 07. Scale and rotate with the handles: scale [149.7, 149.7, 100.0], rotation [90.0]
  [PASS] 08. Keyframes and easing: at 0.5, 1 and 2 s: 150, 300, 600; eased 0.5 s: 94
  [PASS] 09. Timeline: keyframe, trim, move, playhead: keys [0.00, 3.04], trimmed (0.00, 4.00), moved (1.00, 5.00), playhead 4.46 s
  [PASS] 10. Typing, size and text animations: ("Quiz zoo", 150.0), 9 of 9 animations change the picture
  [PASS] 11. Effects on a layer: 40 of 40 change it at once; [] need other settings
  [PASS] 12. Effect settings, switch, order, remove: blur changes 2.17, 1 effect left
  [PASS] 13. Motion, transitions, backgrounds: 52 presets, not working: []
  [PASS] 14. Blending, 3D, parent, matte, mask: 13 modes (2.3), 3D true, parent true, matte 14.2, mask 12.9
  [PASS] 15. New layers, split, duplicate, precompose: 6 kinds, split into [(2.0, 6.0), (0.0, 2.0)], 3 after duplicating, precomposed true, 2 left
  [PASS] 16. Templates: 10 projects, not working: []
  [PASS] 17. Library of effects: 308 effects in 21 groups, without a place: []
  [PASS] 18. Save and open a project, PNG: project 844995 bytes, PNG 1152737 bytes, opening Ok(())
  [PASS] 19. Lottie there and back: 841 bytes, 1 layers, 1275 blue points
  [PASS] 20. MP4 in the background, and as a layer: 51578 bytes in 165 ms, window painted 4 times; back as a layer of 0.50 s Ok(())
  [PASS] 21. GIF, WebM, and stopping an export: GIF 54405 bytes, WebM 6286 bytes, stopped: true
  [PASS] 22. Sound as a layer, WAV: 1152044 bytes, loudest 12000, Ok(())
  [PASS] 23. Phone 430x660 & TV 1440x820: 81% / 81% painted, 11 controls in the drawer
=== Result: 23/23 passed ===
MILESTONE: EFFECTCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`23/23 PASSED`)
- `bz install effectcraft` -> `RC=0` (`terpasang: effectcraft v0.27.1`)
- `run effectcraft --selftest` -> `23/23`, `MILESTONE: EFFECTCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-kota-hujan-dark-id.png` — Kota Hujan dengan payung terpilih dan linimasanya (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-effects-light-en.png` — setelan efek Hujan (Light EN, Tab Effects)
  3. `docs/screenshot/03-3d-library-dark-en.png` — adegan 3D dengan kamera dan lampu, serta pustaka (Dark EN, Tab Layer)
  4. `docs/screenshot/04-comp-light-id.png` — huruf bergerak dan panel Komposisi dengan ekspor video (Light ID, Tab Berkas)
  5. `docs/screenshot/05-mobile-responsive-id.png` — cerita 9:16 di tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 3.37% isi jendela berubah |
| Klik tombol tema | lulus: 76.7% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Path pembuat dibersihkan 2026-12-31
Nama pengguna komputer pembuat di dalam path sumber pada ELF v0.27.1 diganti kata netral sepanjang yang sama. ELF tidak dikompilasi ulang: ukuran dan kodenya tetap. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 23/23 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
