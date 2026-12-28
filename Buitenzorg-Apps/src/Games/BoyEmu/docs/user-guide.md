# BoyEmu — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```bash
bz install boyemu
run boyemu
```

### Fitur & Kendali Utama
- **3 ROM Homebrew Bawaan**: Pilih tab di bilah atas kapan saja:
  1. **Demo Nusantara (`NUSANTARA_DEMO.GB`)** — Demo grafis 2bpp kepulauan Nusantara, puncaknya Gunung & Candi, ombak bergulir (`SCX`), dan sprite burung Garuda OAM.
  2. **Brick Boy Arcade (`BRICK_BOY.GB`)** — Game pantul bata retro dengan fisika bola & dayung berjalan asli di kode mesin SM83.
  3. **Uji CPU SM83 (`CPU_TEST.GB`)** — Diagnostik instruksi ALU, Stack, `CALL/RET`, dan `CB SWAP A` (memverifikasi `HRAM $FF80 = $A5`).
- **Palet LCD Retro**: Klik tombol palet di bawah layar untuk beralih antara **DMG Zaitun**, **Pocket Mono**, dan **Amber Buitenzorg**.
- **Kendali Konsol**: Gunakan `W/A/S/D` atau tombol panah, `Z`/`Spasi` (`A`), `X` (`B`), atau klik langsung D-Pad & tombol magenta **A/B**.
- **Debugger CPU SM83 Live**: Amati register `AF/BC/DE/HL/SP/PC`, flag `Z/N/H/C`, `SCX/SCY`, disassembly live di `PC`, jalankan **+1 Frame**, **+10 Frame**, atau **Langkah 1 Opcode**, serta simpan/muat state `.GBS`!

---

## English

### Install & Launch
```bash
bz install boyemu
run boyemu --lang en --rom 1 --palette 2 --theme dark --size 1020 620
```

### Controls & Features
- **3 Built-In Assembled ROMs**: Switch via top tabs between *Nusantara Demo*, *Brick Boy Arcade*, and *SM83 CPU Test*.
- **3 Retro LCD Palettes**: Toggle between *DMG Olive*, *Pocket Mono*, and *Buitenzorg Amber* with crisp nearest-neighbor scaling & subtle dot-matrix grid.
- **Gamepad & Debugger Controls**: Use `WASD`/Arrows + `Z`/`Space` (`A`) + `X` (`B`), or click the tactile D-Pad, A/B buttons, `+1 Frame`, `+10 Frames`, `Step 1 Opcode`, and `Save/Load .GBS`.
- **CLI Flags**: `--rom 0|1|2`, `--palette 0|1|2`, `--frames N`, `--lang id|en`, `--theme dark|light`, `--size W H`, `--selftest`.
