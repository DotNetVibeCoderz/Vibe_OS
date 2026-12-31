# Testing Report — WordCraft v0.22.2 (`storytold/wordcraft` Port)

## Build & Packaging Summary
- **Shared Chrome**: `src/Common/craft-bz-ui` (`v0.1.0`, pure Rust, zero external deps — MS-Word-style 5-Tab Ribbon + adaptive Phone/Tablet/Desktop/TV 10-foot UI)
- **Native ELF**: `src/Office/WordCraft/WORDCRAFT.ELF` — `14.84 MiB` static non-PIE `ET_EXEC` (`x86_64`)
- **Pasar Package**: `packages/Office/WordCraft/wordcraft.bzpkg` — `14.92 MiB`
- **SHA-256**: `6fdc18df93f7caa3f00533210b2a9b49c0817692f23752f806a2a5fbbc65a8ae`

## Host PC Verification (`cargo run -- --selftest`)
- **Result**: **14/14 checks passed, 0 failed** (`MILESTONE: WORDCRAFT OK`)
- Covered: Flagship ID AST, `wordcraft-doc` formatting (`insert`, `bold`, `strike`, `sizeUp`, `undo`, `redo`), lossless `.DOCX` PKZIP round-trip, native `.PDF` via `krilla`, `.ODT/.RTF/.MD/.HTML` export, Markdown import, Vello CPU Light/Dark paper rasterizer, Desktop Multi-Tab Ribbon GUI, Dark->Light & ID->EN toggle, Multi-Tab Ribbon Layout commands (`Landscape` & `Narrow` margins), Adaptive Multi-Screen layouts (**Phone `420x660`**, **Tablet `780x620`**, **Desktop `1080x640`**, **TV 10ft**), Template switch + `insert.table` + `insert.callout`, real disk `.DOCX`/`.PDF` export, Dark Paper toggle.

## Live QEMU Verification (`Buitenzorg OS x86_64`)
- `bz install wordcraft` -> `terpasang: wordcraft v0.22.1 (dari repo)` (exit code `0`)
- `run wordcraft --selftest` -> **14/14 checks passed, 0 failed** (`MILESTONE: WORDCRAFT OK`)
- **5 Live QEMU Screenshots Visually Verified**:
  - `docs/screenshot/01-report-dark-id.png` — Desktop Dark ID + Beranda/Home Multi-Tab Ribbon
  - `docs/screenshot/02-report-light-id.png` — Desktop Light ID + Tata Letak/Layout Ribbon
  - `docs/screenshot/03-handbook-dark-en.png` — Desktop Dark EN + Home Multi-Tab Ribbon
  - `docs/screenshot/04-letter-darkpaper-id.png` — Desktop Dark Paper ID + Surat Resmi template
  - `docs/screenshot/05-mobile-responsive-id.png` — Mobile/Phone Responsive `430×660` (collapsible drawer + paginated touch Ribbon + edge-to-edge Vello CPU page)

## Uji Jendela & Mouse di Buitenzorg OS (v0.22.2, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v0.22.2 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run wordcraft --selftest` | lulus: `MILESTONE: WORDCRAFT OK` |

## Dibangun ulang 2026-12-31
Paket v0.22.2 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 14/14 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
