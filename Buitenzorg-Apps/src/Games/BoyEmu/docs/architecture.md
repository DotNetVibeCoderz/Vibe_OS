# BoyEmu — Architecture

## Overview

`BoyEmu` (`org.buitenzorg.boyemu`) is an **Original** Sharp SM83 (LR35902) Game Boy DMG emulator built in `C# .NET 10` (`RustCLR` JIT) for Buitenzorg OS. It executes genuine SM83 machine code instructions, renders 2bpp background tilemaps and OAM sprites onto a `160×144` 4-shade LCD buffer, and exposes a live CPU debugger.

## Module Structure

```
src/Games/BoyEmu/
├── BoyEmu.csproj         # .NET 10 + Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # Universal .bzpkg manifest (GAME, id/en)
├── Program.cs            # CLI flags (--rom, --palette, --frames, --lang, --theme, --selftest)
├── Core/
│   ├── I18n.cs           # Bilingual ID/EN localization + Settings.LanguageKey auto-detect
│   ├── Sm83Cpu.cs        # Sharp SM83 CPU interpreter, 64 KiB bus, PPU, Disassembler & .GBS
│   └── BuiltInRoms.cs    # Inline SM83 assembler producing 3 valid 32 KiB homebrew .GB ROMs
└── UI/
    ├── Theme.cs          # Dark/Light console bezel & debugger palettes
    ├── BoyArt.cs         # Nearest-neighbor Skia LCD upscaler + dot-matrix grid (3 palettes)
    ├── BoyView.cs        # Tactile DMG-01 shell, D-Pad/A/B, LCD viewport & SM83 debugger UI
    └── BoyApp.cs         # Cartridge loader, frame runner, button pulse & .GBS slot manager
```

## Hardware Emulation Details

1. **Sharp SM83 CPU (`Sm83Cpu`)**: Implements 8-bit & 16-bit registers (`AF, BC, DE, HL, SP, PC`), `Z/N/H/C` flags, 8-bit ALU (`ADD/ADC/SUB/SBC/AND/XOR/OR/CP`), 16-bit `INC/DEC/ADD HL`, stack `PUSH/POP`, branches `JR/JP/CALL/RET`, `LDH`, OAM DMA (`$FF46`), and `0xCB` bit/rotate/swap opcodes.
2. **64 KiB Memory Bus**: Maps `0x0000–0x7FFF` (read-only 32 KiB ROM), `0x8000–0x9FFF` (VRAM), `0xC000–0xDFFF` (WRAM), `0xFE00–0xFE9F` (OAM), `0xFF00–0xFF7F` (Joypad & PPU I/O registers), and `0xFF80–0xFFFE` (HRAM).
3. **2bpp Tile & Sprite PPU (`RenderPpu`)**: Decodes planar 2bpp tiles with `SCX/SCY` hardware scroll (`0xFF42/0xFF43`) and overlays 40 `8×8` OAM sprites with X/Y flip and transparency shade 0.
4. **3 Real Assembled Homebrew ROMs (`BuiltInRoms`)**:
   - `NUSANTARA_DEMO.GB`: Copies 2bpp archipelago tiles to VRAM, scrolls ocean waves via `SCX`, animates Garuda OAM sprites, and reads Joypad `$FF00`.
   - `BRICK_BOY.GB`: Playable brick-breaker running physics in WRAM `$C000–$C004` with 4 OAM sprites (3-part paddle + bouncing ball).
   - `CPU_TEST.GB`: Diagnostic ROM testing SM83 ALU, Stack, `CALL/RET`, and `CB SWAP A`, writing `$A5` pass signature to HRAM `$FF80`.
