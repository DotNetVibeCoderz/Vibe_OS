# Testing Report — DeckCraft v0.20.0 (`storytold/deckcraft` Port)

## Build & Packaging Summary
- **Upstream**: [`storytold/deckcraft`](https://github.com/storytold/deckcraft) rev `3ca720e0d327538516214b261213ca0fa32734df` (`Apache-2.0 OR MIT`)
- **Shared Chrome**: `src/Common/craft-bz-ui` (`v0.1.0` — MS-PowerPoint-style 5-Tab Ribbon + Phone/Tablet/Desktop/TV 10-foot responsive layout)
- **Native ELF**: `src/Office/DeckCraft/DECKCRAFT.ELF` — `8.85 MiB` static non-PIE `ET_EXEC` (`x86_64`)
- **Pasar Package**: `packages/Office/DeckCraft/deckcraft.bzpkg` — `8.92 MiB`
- **SHA-256**: `bbb4c487f44f391239cf00b4b7258eeb4623138be1b99af37a98d73570348c3b`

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
