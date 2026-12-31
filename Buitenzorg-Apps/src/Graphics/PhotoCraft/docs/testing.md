# Laporan Pengujian — PhotoCraft v0.26.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-30
- **Upstream**: `storytold/photocraft` v0.26.0 (`rev ec9c8a782809301449c23942e68225dd4878175c`, `Apache-2.0 OR MIT`)
- **Binary ELF**: `PHOTOCRAFT.ELF` (`11,400,352` bytes · `10.87 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/PhotoCraft/photocraft.bzpkg` (`11,494,343` bytes · `10.96 MiB`)
- **SHA-256**: `4380ff89fccc7803ee6497dde47fdd062d413bbac8a610a5fb06ac8e2da66b00`

## 1. Host PC Self-Test (`12/12 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/PhotoCraft/Cargo.toml -- --selftest
=== PhotoCraft v0.26.0 Self-Test (storytold/photocraft + craft-bz-ui) ===
  [PASS] 01. Multi-layer 800x533 project & tiled Surface: 800x533, 6 layers
  [PASS] 02. CPU Layer Compositor & 256-bin RgbHistogram: 426400 samples
  [PASS] 03. Non-destructive Brightness/Contrast & Vibrance layers: bin240 1465->1453
  [PASS] 04. Color presets (CyberTeal, Noir B&W, Sepia): all 3 presets composited
  [PASS] 05. photocraft-algo CPU filters (Unsharp, Blur, Mosaic): Mosaic (14px)
  [PASS] 06. Base layer lossless restore: base surface restored
  [PASS] 07. photocraft-paint soft brush stroke: Brush stroke (Gold)
  [PASS] 08. Adobe Photoshop .PSD multi-layer export (craft-psd): 2335882 bytes (8BPS)
  [PASS] 09. PNG & JPEG raster export: valid PNG & JPEG headers
  [PASS] 10. Light EN theme + Before/After Split Compare: rendered cleanly
  [PASS] 11. Responsive Phone 430x660 + Slide-Over Drawer: Phone chrome OK
  [PASS] 12. Responsive TV 10-Foot 1440x820 mode: TV 10ft chrome OK
=== Result: 12/12 passed ===
MILESTONE: PHOTOCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`12/12 PASSED`)
- `bz install photocraft` -> `RC=0` (`terpasang: photocraft v0.26.0`)
- `run photocraft --selftest` -> `RC=0`, `MILESTONE: PHOTOCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-studio-dark-id.png` — Studio Foto Gunung Salak Preset Emas (Dark ID, Tab Penyesuaian, Histogram RGB 256-bin + 6 lapisan)
  2. `docs/screenshot/02-compare-light-id.png` — Mode Banding `SEBELUM | SESUDAH` Preset CyberTeal (Light ID, Tab Tampilan + Switcher HP/TAB/PC/TV)
  3. `docs/screenshot/03-filter-dark-en.png` — Filter `Unsharp Mask (160%)` + Sapuan Kuas Emas (Dark EN, Tab Filter)
  4. `docs/screenshot/04-noir-studio-id.png` — Preset Monokrom `Noir B&W` + Histogram monokrom (Dark ID, Tab Beranda)
  5. `docs/screenshot/05-mobile-responsive-id.png` — Layout Responsif Ponsel `430×660` (`[☰]` drawer + touch Ribbon `1/3`)

## Uji Jendela & Mouse di Buitenzorg OS (v0.26.1, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v0.26.1 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run photocraft --selftest` | lulus: `MILESTONE: PHOTOCRAFT OK` |

## Dibangun ulang 2026-12-31
Paket v0.26.1 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 12/12 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
