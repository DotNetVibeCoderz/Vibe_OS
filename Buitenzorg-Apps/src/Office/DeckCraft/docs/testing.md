# Testing Report — DeckCraft v0.20.1 (`storytold/deckcraft` Port)

## Build & Packaging Summary
- **Upstream**: [`storytold/deckcraft`](https://github.com/storytold/deckcraft) rev `3ca720e0d327538516214b261213ca0fa32734df` (`Apache-2.0 OR MIT`)
- **Shared Chrome**: `src/Common/craft-bz-ui` (`v0.1.0` — MS-PowerPoint-style 5-Tab Ribbon + Phone/Tablet/Desktop/TV 10-foot responsive layout)
- **Native ELF**: `src/Office/DeckCraft/DECKCRAFT.ELF` — `8.84 MiB` static non-PIE `ET_EXEC` (`x86_64`)
- **Pasar Package**: `packages/Office/DeckCraft/deckcraft.bzpkg` — `8.91 MiB`
- **SHA-256**: `13b1ee094ca41d3cad6abe8b76cb8dccab0dcc59b3feffd85ed65c80f91e79d0`

## Host PC & Live QEMU Verification (`--selftest`)
- **Host PC**: **12/12 checks passed, 0 failed** (`MILESTONE: DECKCRAFT OK`)
- **Live QEMU (`Buitenzorg OS x86_64`)**:
  - `bz install deckcraft` -> `terpasang: deckcraft v0.20.0 (dari repo)` (exit code `0`)
  - `run deckcraft --selftest` -> **12/12 checks passed, 0 failed** (`MILESTONE: DECKCRAFT OK`)
  - Verified: 4-slide flagship AST validation, lossless `.PPTX` OOXML round-trip import/export, Vello CPU slide rendering across Cover/Chart/Table with `0` panics, `.PNG` image export, searchable `.PDF` via `deckcraft-pdf` + `krilla`, dynamic slide append/insert/theme/morph transition, Desktop Multi-Tab Ribbon + Theme/Lang toggles, Full-Screen Slideshow mode, Phone/Tablet/Desktop/TV 10ft responsive layouts, and real disk `.PPTX`/`.PDF`/`.PNG` export.

## Live QEMU Screenshots Visually Verified
- `docs/screenshot/01-cover-dark-id.png` — Desktop Dark ID + Beranda Ribbon + Cover Slide + Thumbnails + Speaker Notes
- `docs/screenshot/02-chart-light-id.png` — Desktop Light ID + Desain Ribbon + Live DrawingML Column Chart Slide
- `docs/screenshot/03-table-dark-en.png` — Desktop Dark EN + Home Ribbon + Native Styled Table Slide
- `docs/screenshot/04-present-fullscreen.png` — Full-Screen Slideshow Presentation Mode
- `docs/screenshot/05-mobile-responsive-id.png` — Mobile/Phone Responsive `430×660`

## Uji Jendela & Mouse di Buitenzorg OS (v0.20.1, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v0.20.1 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run deckcraft --selftest` | lulus: `MILESTONE: DECKCRAFT OK` |

## Dibangun ulang 2026-12-31
Paket v0.20.1 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 12/12 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
