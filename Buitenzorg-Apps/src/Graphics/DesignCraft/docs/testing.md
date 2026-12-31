# Laporan Pengujian — DesignCraft v0.23.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-30
- **Upstream**: `storytold/designcraft` v0.23.0 (`rev a7202d5b8dcbb00ba294524d9f4d8f91fa8cbf8c`, `Apache-2.0 OR MIT`)
- **Binary ELF**: `DESIGNCRAFT.ELF` (`16,143,696` bytes · `15.40 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/DesignCraft/designcraft.bzpkg` (`16,228,972` bytes · `15.48 MiB`)
- **SHA-256**: `f2d1a8542a2dc9e56fb28c2ac116ffe012e9dc7b522765e8464fa78f0f125e59`

## 1. Host PC Self-Test (`12/12 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/DesignCraft/Cargo.toml -- --selftest
=== DesignCraft v0.23.0 Self-Test (storytold/designcraft + craft-bz-ui) ===
  [PASS] 01. FontDb OFL families: 247 families, 4 bundled OFL faces
  [PASS] 02. Magazine 3-page layout & embedded JPEG asset: 3 pages, 1 asset, 20 cover items
  [PASS] 03. Vello CPU cover render (Desktop Dark ID): 308062 lit px
  [PASS] 04. Page 2 two-column editorial render: 113068 paper/type px
  [PASS] 05. Page 3 prepress sheet (Light EN): rendered cleanly
  [PASS] 06. Krilla print PDF export (bleed + crop marks): 326665 bytes
  [PASS] 07. PNG raster export (Vello CPU): 60709 bytes
  [PASS] 08. Insert TextFrame, Oval & Add Page: items 32->34, pages=4
  [PASS] 09. Live Swatch fill & opacity transform: opacity=0.85
  [PASS] 10. Brochure (2p) & Poster (1p) templates: brochure=2, poster=1
  [PASS] 11. Responsive Phone 430x660 + Slide-Over Drawer: Phone chrome OK
  [PASS] 12. Responsive TV 10-Foot 1440x820 mode: TV 10ft chrome OK
=== Result: 12/12 passed ===
MILESTONE: DESIGNCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`12/12 PASSED`)
- `bz install designcraft` -> `RC=0` (`terpasang: designcraft v0.23.0`)
- `run designcraft --selftest` -> `RC=0`, `MILESTONE: DESIGNCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-cover-dark-id.png` — Sampul Majalah *Nusantara* (Dark ID, Tab Beranda, panduan kolom & bleed 3mm)
  2. `docs/screenshot/02-editorial-light-id.png` — Artikel 2-Kolom HarfRust + Pull-Quote (Light ID, Tab Tata Letak)
  3. `docs/screenshot/03-prepress-dark-en.png` — Lembar Spesifikasi Pra-Cetak & Swatch (Dark EN, Tab File)
  4. `docs/screenshot/04-poster-preview-id.png` — Poster *Biennale Desain Bogor* Mode Pratinjau (`--preview`)
  5. `docs/screenshot/05-mobile-responsive-id.png` — Layout Responsif Ponsel `430×660` (`[☰]` drawer + touch Ribbon `1/3`)

## Uji Jendela & Mouse di Buitenzorg OS (v0.23.1, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v0.23.1 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run designcraft --selftest` | lulus: `MILESTONE: DESIGNCRAFT OK` |

## Dibangun ulang 2026-12-31
Paket v0.23.1 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 12/12 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
