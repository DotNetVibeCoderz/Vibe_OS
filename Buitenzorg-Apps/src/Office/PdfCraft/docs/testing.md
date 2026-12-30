# Testing Report — PdfCraft v0.24.0 (`storytold/pdfcraft` Port)

## Build & Packaging Summary
- **Upstream**: [`storytold/pdfcraft`](https://github.com/storytold/pdfcraft) rev `58b865115e42fe941dddc5390461ee21bd1e87f5` (`Apache-2.0 OR MIT`)
- **Shared Chrome**: `src/Common/craft-bz-ui` (`v0.1.0` — 5-Tab Office/Acrobat Ribbon + Phone/Tablet/Desktop/TV 10-foot responsive layout)
- **Native ELF**: `src/Office/PdfCraft/PDFCRAFT.ELF` — `8.38 MiB` static non-PIE `ET_EXEC` (`x86_64`)
- **Pasar Package**: `packages/Office/PdfCraft/pdfcraft.bzpkg` — `8.46 MiB`
- **SHA-256**: `48e54a95c45aa36994a7cd584b2b7c6e27bc34ce0c102f52807ecbf3d2bf89bd`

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
