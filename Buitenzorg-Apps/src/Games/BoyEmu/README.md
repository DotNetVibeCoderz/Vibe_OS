# BoyEmu

> **Origin / Status:** **Original** application built specifically for **Buitenzorg OS** (`C# .NET 10 Managed JIT` / `RustCLR`, `Buitenzorg.UI` + `System.Drawing.Common` Skia).
> **Category:** `GAME` · **Version:** `1.0.0` · **Languages:** Bahasa Indonesia (`id`) & English (`en`) · **Themes:** Dark & Light

**BoyEmu** adalah emulator konsol genggam **Game Boy DMG-01** klasik berbasis prosesor **Sharp SM83 (LR35902)** dan layar PPU `160×144` 4-warna untuk Buitenzorg OS. Dilengkapi **3 ROM homebrew rakitan kode mesin SM83 asli** (*Demo Nusantara*, *Brick Boy Arcade*, dan *Uji CPU SM83*), 3 palet LCD retro (*DMG Zaitun*, *Pocket Mono*, *Amber Buitenzorg*), **Debugger Register & Disassembler SM83 live**, serta simpan state `.GBS`.

**BoyEmu** is an original **Sharp SM83 (LR35902)** Game Boy DMG-01 emulator for Buitenzorg OS featuring a real `160×144` 2bpp tile+sprite PPU, **3 real assembled SM83 homebrew `.gb` ROMs** (*Nusantara Demo*, *Brick Boy Arcade*, and *SM83 CPU Test*), 3 authentic retro LCD palettes, a **live SM83 register & opcode disassembler sidebar**, and `.GBS` save states.

## Live QEMU Screenshots

| Nusantara Demo · DMG Olive (Dark · ID) | Brick Boy · Amber CRT (Dark · ID) |
|---|---|
| ![Nusantara DMG](docs/screenshot/01-nusantara-dmg.png) | ![Brick Boy Amber](docs/screenshot/02-brickboy-amber.png) |
| **SM83 CPU Test · Pocket Mono (Dark · EN)** | **Nusantara Demo (Light · ID)** |
| ![CPU Test EN](docs/screenshot/03-cputest-en.png) | ![Nusantara Light](docs/screenshot/04-nusantara-light.png) |

## Quick Install & Run

```bash
bz install boyemu
run boyemu --lang id --rom 0 --palette 0 --theme dark --size 1020 620
```

## Documentation

- [Architecture](docs/architecture.md)
- [User Guide](docs/user-guide.md)
- [Testing & Verification](docs/testing.md)
- [Marketing Copy (Bahasa Indonesia)](docs/marketing/id/marketing-copy.md) · [Marketing Copy (English)](docs/marketing/en/marketing-copy.md)
- [Package README](../../../packages/Games/BoyEmu/README.md)
