# Testing Report — GridCraft v0.20.2 (`storytold/gridcraft` Port)

## Build & Packaging Summary
- **Shared Chrome**: `src/Common/craft-bz-ui` (`v0.1.0`, pure Rust, zero external deps — MS-Excel-style 5-Tab Ribbon + adaptive Phone/Tablet/Desktop/TV 10-foot UI)
- **Native ELF**: `src/Office/GridCraft/GRIDCRAFT.ELF` — `6.81 MiB` static non-PIE `ET_EXEC` (`x86_64`)
- **Pasar Package**: `packages/Office/GridCraft/gridcraft.bzpkg` — `6.88 MiB`
- **SHA-256**: `8cd2317c8194f51b0a76ff8d8c8f1a8956861be8e859b34eca1129904b3419f6`

## Host PC Verification (`cargo run -- --selftest`)
- **Result**: **14/14 checks passed, 0 failed** (`MILESTONE: GRIDCRAFT OK`)
- Covered: 3-sheet workbook & dependency graph recalc, live SUM/Gross/Net Profit/Margin formulas, advanced Formula Lab (`PMT`, `FV`, `STDEV`, `PERCENTILE`, `LET`, `INDEX`, `UPPER`), `gridcraft-numfmt` currency/percent formatting, lossless `.XLSX` 3-sheet round-trip, `.CSV`/`.TSV` round-trip, pure-Rust `.PDF` 1.7 export, Desktop Multi-Tab Ribbon + Live Analytics Chart, Dark->Light & ID->EN toggle, live Ribbon Number Format (`0.00` + Bold), Adaptive Multi-Screen layouts (**Phone `420x660`**, **Tablet `780x620`**, **Desktop `1080x640`**, **TV 10ft**), interactive cell edit dependency cascade, multi-sheet navigation, real disk `.XLSX`/`.PDF` export.

## Live QEMU Verification (`Buitenzorg OS x86_64`)
- `bz install gridcraft` -> `terpasang: gridcraft v0.20.1 (dari repo)` (exit code `0`)
- `run gridcraft --selftest` -> **14/14 checks passed, 0 failed** (`MILESTONE: GRIDCRAFT OK`)
- **5 Live QEMU Screenshots Visually Verified**:
  - `docs/screenshot/01-finance-dark-id.png` — Desktop Dark ID + Beranda/Home Multi-Tab Ribbon + Live Chart
  - `docs/screenshot/02-finance-light-id.png` — Desktop Light ID + Rumus/Formulas Ribbon
  - `docs/screenshot/03-finance-dark-en.png` — Desktop Dark EN + Home Multi-Tab Ribbon
  - `docs/screenshot/04-formulalab-dark-id.png` — Formula Lab + Data Ribbon (`±10% What-If`)
  - `docs/screenshot/05-mobile-responsive-id.png` — Mobile/Phone Responsive `430×660` (collapsible Chart drawer + touch Ribbon)

## Uji Jendela & Mouse di Buitenzorg OS (v0.20.2, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v0.20.2 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run gridcraft --selftest` | lulus: `MILESTONE: GRIDCRAFT OK` |

## Dibangun ulang 2026-12-31
Paket v0.20.2 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 14/14 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
