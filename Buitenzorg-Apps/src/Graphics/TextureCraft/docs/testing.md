# Laporan Pengujian — TextureCraft v0.7.4 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-31
- **Upstream**: `storytold/texturecraft` v0.7.4 (`rev 13a354e1`, `MIT OR Apache-2.0`)
- **Binary ELF**: `TEXTURECRAFT.ELF` (`18,242,848` bytes · `17.40 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/TextureCraft/texturecraft.bzpkg` (`18,339,024` bytes · `17.49 MiB`)
- **SHA-256**: `2f6d54a592827d5d22df1ab5accaeb8bd0b30f62e430ffac2e6b46dc5802076d`

## 1. Host PC Self-Test (`21/21 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/TextureCraft/Cargo.toml -- --selftest
=== TextureCraft v0.7.4 Self-Test (storytold/texturecraft + craft-bz-ui) ===
  [PASS] 01. The sample project on the model: 22016 triangles, 2 texture sets, contrast 29
  [PASS] 02. A model of this port: the kendi, measured: 27312 triangles, 7 mesh maps
  [PASS] 03. The smooth picture: 7 passes, 0.12 apart, 480000 bytes
  [PASS] 04. A smart material: 6 layers, 3.6 apart
  [PASS] 05. A fill layer above it: the middle is [53, 95, 220]
  [PASS] 06. Blending, opacity, visibility: 4.8 from normal, hidden 0.00 from before
  [PASS] 07. A smart mask finds the top: 5.8 from the fill, 1.0 from the copper
  [PASS] 08. A generator by height: 4.3 / 2.5
  [PASS] 09. The mask turned around: 2.2 apart
  [PASS] 10. A brush stroke on the model: the middle is [233, 126, 116], 8948 pixels drawn again of 120000
  [PASS] 11. Undo and redo of the stroke: 0.000 and 0.000 apart
  [PASS] 12. The eraser: 0.02 left of 2.05
  [PASS] 13. Painting on the flat texture: 5202 red texels
  [PASS] 14. Filling the whole model: the middle is [123, 223, 141]
  [PASS] 15. A text sticker: 2.57 apart
  [PASS] 16. Another light; one channel alone: brightness 67 to 46, roughness [77, 77, 77]
  [PASS] 17. A project saved and opened: 4041622 bytes
  [PASS] 18. Maps for games as PNG: baseColor, metallic, roughness, height, normal, ambientOcclusion
  [PASS] 19. GLB out, OBJ out and in: GLB 989016 bytes, OBJ 3406502 bytes
  [PASS] 20. The pointer paints on the model: last step: Paint on Layer 2
  [PASS] 21. Phone 430x660 & TV 1440x820: 100% / 100% painted, 30 controls in the drawer
=== Result: 21/21 passed ===
MILESTONE: TEXTURECRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`21/21 PASSED`)
- `bz install texturecraft` -> `RC=0` (`terpasang: texturecraft v0.7.4`)
- `run texturecraft --selftest` -> `21/21`, `MILESTONE: TEXTURECRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-kendi-dark-id.png` — kendi tanah liat dengan motif yang dilukis di layer sendiri (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-split-uv-light-en.png` — model 3D dan tekstur datarnya, panel Kuas (Light EN, Tab View)
  3. `docs/screenshot/03-materials-dark-en.png` — material pintar tembaga berpatina dan pustakanya (Dark EN, Tab Home)
  4. `docs/screenshot/04-mask-light-id.png` — lapisan cat dengan masker Noda di atas motif kendi (Light ID, Tab Efek)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 9.62% isi jendela berubah |
| Klik tombol tema | lulus: 87.6% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Dibangun ulang 2026-12-31
Paket v0.7.4 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 21/21 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
