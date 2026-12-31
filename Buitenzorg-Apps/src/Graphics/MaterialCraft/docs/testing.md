# Laporan Pengujian — MaterialCraft v0.5.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/materialcraft` v0.5.1 (`rev 02bde1cc`, `MIT OR Apache-2.0`)
- **Binary ELF**: `MATERIALCRAFT.ELF` (`25,893,472` bytes · `24.69 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/MaterialCraft/materialcraft.bzpkg` (`25,964,991` bytes · `24.76 MiB`)
- **SHA-256**: `7b014e8f2ec16dc20597c4bc19fd0e88f8a53471ec1b5151ff5c9e50efd2dd14`

## 1. Host PC Self-Test (`17/17 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/MaterialCraft/Cargo.toml -- --selftest
=== MaterialCraft v0.5.1 Self-Test (storytold/materialcraft + craft-bz-ui) ===
  [PASS] 01. Library: ready materials and nodes: 30 materials, 549 nodes (6 of 6 on the Ribbon), 1299 ms
  [PASS] 02. Two materials cook without errors: 41 nodes in 459 ms, 48 nodes in 2156 ms
  [PASS] 03. Cooking in the background, with stop: the next graph was ready after 5 ms
  [PASS] 04. Uniform color: [255, 127, 0, 255]
  [PASS] 05. Wire two nodes with the mouse: 1 wire, the output shows [255, 127, 0, 255]
  [PASS] 06. Take a wire off, undo: 0 wires, after undo 1
  [PASS] 07. Move a node, one undo step: [0.0, 0.0] -> [0.0, 42.857147] -> [0.0, 0.0]
  [PASS] 08. Add, duplicate, delete nodes: 2 -> 3 -> 4 -> undo 4
  [PASS] 09. Slider of a node reaches the output: [255, 127, 247, 255]
  [PASS] 10. Random seed: same seed 0.00, next seed 59.48 apart
  [PASS] 11. 3D render of a sphere: middle 465, corner 45, studio 55, night 34
  [PASS] 12. Eight shapes: 8 different pictures
  [PASS] 13. Orbit with the mouse: -54 degrees, picture changed by 7.3
  [PASS] 14. Relief from the height map: 3.54 apart
  [PASS] 15. Export all maps as PNG: basecolor.png, normal.png, roughness.png, metallic.png, ambient_occlusion.png, height.png, diffuse.png, specular.png, glossiness.png
  [PASS] 16. Save .mcraft and open it again: 48 nodes, maps 0.00 apart, project 127792 bytes, picture 507383 bytes
  [PASS] 17. Phone 430x660 & TV 1440x820: 66% / 73% painted, 32 controls in the drawer
=== Result: 17/17 passed ===
MILESTONE: MATERIALCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`17/17 PASSED`)
- `bz install materialcraft` -> `RC=0` (`terpasang: materialcraft v0.5.1`)
- `run materialcraft --selftest` -> `17/17`, `MILESTONE: MATERIALCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-bricks-dark-id.png` — material bata, model 3D dan grafnya (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-maps-light-id.png` — kayu ceri dengan semua peta keluarannya (Light ID, Tab Berkas)
  3. `docs/screenshot/03-graph-dark-en.png` — graf ubin dengan node Blend terpilih (Dark EN, Tab Node)
  4. `docs/screenshot/04-model-light-en.png` — pelat logam pada bola uji (Light EN, Tab Model)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 3.84% isi jendela berubah |
| Klik tombol tema | lulus: 71.6% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Dibangun ulang 2026-12-31
Paket v0.5.1 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 17/17 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
