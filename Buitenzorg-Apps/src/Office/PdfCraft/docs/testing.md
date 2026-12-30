# Testing Report — PdfCraft v0.24.1 (`storytold/pdfcraft` Port)

## Build & Packaging Summary
- **Upstream**: [`storytold/pdfcraft`](https://github.com/storytold/pdfcraft) rev `58b865115e42fe941dddc5390461ee21bd1e87f5` (`Apache-2.0 OR MIT`)
- **Shared Chrome**: `src/Common/craft-bz-ui` (`v0.1.0` — 5-Tab Office/Acrobat Ribbon + Phone/Tablet/Desktop/TV 10-foot responsive layout)
- **Native ELF**: `src/Office/PdfCraft/PDFCRAFT.ELF` — `8.38 MiB` static non-PIE `ET_EXEC` (`x86_64`)
- **Pasar Package**: `packages/Office/PdfCraft/pdfcraft.bzpkg` — `8.46 MiB`
- **SHA-256**: `51810900869959a601b358ed4b5ad3a4155015fcbecfee271a0accdc66bf2762`

## Host PC & Live QEMU Verification (`--selftest`)
- **Host PC**: **12/12 checks passed, 0 failed** (`MILESTONE: PDFCRAFT OK`)
- **Live QEMU (`Buitenzorg OS x86_64`)**:
  - `bz install pdfcraft` -> `terpasang: pdfcraft v0.24.0 (dari repo)` (exit code `0`)
  - `run pdfcraft --selftest` -> **12/12 checks passed, 0 failed** (`MILESTONE: PDFCRAFT OK`)
  - Verified: 3-page ISO 32000-2 PDF serialization via `pdfcraft-cos`, lossless round-trip `Document::open` + `inspect` (pages, bookmarks, annotations), `pdfcraft-organize` Rotate +90° / Duplicate / Multi-PDF Merge (`3 -> 5` pages), `hayro` + Vello CPU rendering, live Unicode text extraction, Dark/Light & ID/EN switch, live `CONFIDENTIAL` ISO stamp placement with appearance stream, Dark Paper & High-Contrast Reading Color modes, Phone/Tablet/Desktop/TV 10ft responsive layouts, and real disk `.PDF` / Split `.PDF` / `.TXT` / `.PNG` export & re-parse.

## Live QEMU Screenshots Visually Verified
- `docs/screenshot/01-dossier-dark-id.png` — Desktop Dark ID + Beranda Ribbon + Live `APPROVED` Stamp + Highlight + Sticky Note + Bookmarks + Thumbnails
- `docs/screenshot/02-annotate-light-id.png` — Desktop Light ID + Anotasi Ribbon (`APPROVED`, `CONFIDENTIAL`, `DRAFT`, `FINAL`)
- `docs/screenshot/03-benchmark-dark-en.png` — Desktop Dark EN + Organize Ribbon + Page 2 Vector Bar Chart
- `docs/screenshot/04-darkpaper-reading-id.png` — Desktop Dark ID + Tampilan Ribbon + Dark Paper (`WHITE_ON_BLACK`) Reading Mode
- `docs/screenshot/05-mobile-responsive-id.png` — Mobile/Phone Responsive `430×660`

## Uji Jendela & Mouse di Buitenzorg OS (v0.24.1, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v0.24.1 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run pdfcraft --selftest` | lulus: `MILESTONE: PDFCRAFT OK` |
