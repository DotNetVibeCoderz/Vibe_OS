# BoyEmu — Testing & Verification

## Automated Self-Test Suite (`--selftest`)

`BoyEmu` executes an 11-check hardware-level self-test suite verifying real SM83 instruction execution, PPU rendering, joypad I/O, disassembly, and save states:

| # | Check | Verification Target |
|---|---|---|
| 1 | `CPU_TEST.GB` execution | Verifies SM83 ALU/Stack/CALL/CB and confirms HRAM `$FF80 == $A5` |
| 2 | Multi-frame cycle budget | Executes >5,000 instructions & >70,000 SM83 cycles |
| 3 | PPU 2bpp tile decode | Renders >1,200 non-blank LCD pixels for `CPU_TEST.GB` |
| 4 | `NUSANTARA_DEMO.GB` live run | Scrolls `SCX > 0`, moves Garuda OAM sprite X, draws >2,500 pixels |
| 5 | Joypad `0xFF00` I/O | Holding `GbButton.Right` accelerates `SCX` scroll via ROM poll |
| 6 | `BRICK_BOY.GB` physics | Updates ball X/Y in WRAM `$C001/$C002` & draws arena |
| 7 | Live SM83 Disassembler | Decodes `JP $0150` (3 bytes) at cartridge entry `$0101` |
| 8 | `.GBS` save state round-trip | Serializes & restores CPU registers + full 32 KiB RAM |
| 9 | Skia LCD upscale | Renders crisp `320×288` nearest-neighbor dot-matrix bitmap |
| 10 | Bilingual ID/EN toggle | Switches `Demo Nusantara` <-> `Nusantara Demo` |
| 11 | Headless UI frame | Renders full DMG bezel & SM83 debugger cleanly |

## Verification Results

- **PC `.NET 10`**: `dotnet run --project src/Games/BoyEmu/BoyEmu.csproj -- --selftest` -> `BoyEmu: 11 checks, 0 failed` (`MILESTONE: BOYEMU OK`)
- **Buitenzorg OS QEMU Live**: `bz install boyemu` + `run boyemu --selftest` -> `MILESTONE: BOYEMU OK`
- **Live Screenshots**: 4 verified QEMU frames captured (`01-nusantara-dmg.png`, `02-brickboy-amber.png`, `03-cputest-en.png`, `04-nusantara-light.png`).
