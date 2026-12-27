# Reading, a 3D maze, CHIP-8, NES and game mode

## Baca, the document & e-book reader

![Baca rendering PANDUAN.PDF on Sepia paper](img/baca.png)

`run mbaca`, or **Start > Hiburan > Baca**. The library lists **PDF** (`.PDF`, native pure-C# PDF 1.x parser with built-in RFC 1951 `FlateDecode` decompression), **EPUB** (`.EPU`), **CBZ** comics, **Markdown** (`.MD`), **HTML**, and text files on `/disk` and `/disk/DOCS`. Features 3 reading themes (**Kertas** sepia, **Terang** light, **Malam** dark), **Paginated** and **Continuous Scroll** view modes, text scale (`A-`/`A+`), collapsible sidebar, in-book search (`Cari di buku`), and automatic bookmarking (`/disk/BACA.CFG`).

Every image ships with both an original 3-page PDF quick guide (`/disk/DOCS/PANDUAN.PDF`) and an original 4-chapter EPUB short story, *Benih dari Kebun Raya* (`/disk/BENIH.EPU`).

How it works: the host opens the archive (`userland/clrhost/src/zipapi.rs`,
natives `ZipList` / `ZipText`, stored and deflated entries through
`miniz_oxide`), the app reads `META-INF/container.xml`, the OPF's title,
author, manifest and spine, and lays every chapter out with `mweb`'s page
engine. A text file becomes paragraphs at its blank lines.

**Comics:** a `.CBZ` (a ZIP of pictures -- PNG, JPEG, GIF, BMP) on `/disk`
opens as a comic: one picture per page, fitted to the window, in natural name
order (`page2` before `page10`); the page list replaces the chapters and the
position is remembered like a book's.

Limits: no CSS (so no fonts or layouts of the book's own), images in books
show as gray boxes, no DRM-protected books, no table-of-contents file (the
chapter titles come from each chapter's `<title>`).

## Labirin Kebun

![Labirin Kebun](img/labirin.png)

`run mlabirin`, or **Start > Hiburan > Labirin Kebun**: a first-person maze
between clipped hedges. Find the five golden flowers; then the gate in the
old stone wall (east side) opens -- walk out through it. Up / Down (or W / S)
walk, Left / Right turn, A / D step sideways, P pauses, Enter starts a new
maze after a win. Every maze is generated (depth-first carving, 8x8 cells)
and checked to have every flower and the gate reachable.

The picture is ray-cast in the host: one native call (`RayRender`,
`userland/clrhost/src/raycast.rs`) draws the whole frame -- textured hedge,
stone and gate walls with distance shading, sky and lawn gradients, the
flowers as billboard sprites behind a depth buffer -- into an `int[]` the
game blits. The interpreter only runs the rules. Off the device (`dotnet`)
a flat-colored managed renderer stands in.

## CHIP-8

![CHIP-8 playing *Tangkap Buah*](img/chip8.png)

`run mchip8`, or **Start > Hiburan > CHIP-8**: an emulator of the 1977
CHIP-8 virtual machine -- 4 KiB of memory, 16 registers, a 64x32 screen,
delay and sound timers, 600 instructions per second. Two original programs
come with every image:

| | |
|---|---|
| **TANGKAP.CH8** -- *Tangkap Buah* | catch the falling fruit with the basket: Q = left, E = right; three misses end it, any key starts again |
| **DAUN.CH8** -- *Daun* | a leaf drifts and bounces off the edges |

Any other `.CH8` file on `/disk` appears in the list. The keypad
`1 2 3 C / 4 5 6 D / 7 8 9 E / A 0 B F` is on the keys
`1 2 3 4 / Q W E R / A S D F / Z X C V`; P pauses. The sources are in
`assets/chip8/*.asm`, assembled by `scripts/chip8asm.py` (a small assembler
for the usual mnemonics: `ld`, `add`, `drw`, `skp`, `db`, labels, constants):

```
python scripts/chip8asm.py assets/chip8/tangkap.asm assets/chip8/TANGKAP.CH8
```

The emulator follows the CHIP-48 conventions for the two ambiguous groups
(`8xy6`/`8xyE` shift VX in place; `Fx55`/`Fx65` leave I unchanged).

## NES

![Konsol NES & Koleksi Arcade showing all 8 built-in homebrew games](img/nes-arcade.png)

`run mnes`, or **Start > Hiburan > NES**: an emulator of the Nintendo
Entertainment System / Famicom with a built-in **8-Game Homebrew Cartridge Shelf**, CRT scanline mode, Pause (`P`), Mute (`M`), Reset (`R`), and Fullscreen (`F` / `F11`). The machine is clrhost's native core `userland/clrhost/src/nes.rs`.

- **CPU**: the 6502 with every official opcode and the common unofficial
  ones (NOPs with operands, LAX, SAX, DCP, ISB, SLO, RLA, SRE, RRA), cycle
  counts with page-cross penalties, NMI, BRK, OAM DMA. It matches the
  reference log of kevtris' *nestest* line for line (8,991 instructions,
  registers and cycle counts; checked on a PC, the ROM is not shipped).
- **PPU**: background with the loopy scroll registers, 8x8 and 8x16
  sprites, priority, sprite 0 hit, sprite overflow, the left-column masks,
  vblank NMI, palette mirroring. Rendering is per scanline, so mid-line
  tricks are not modelled.
- **APU**: two pulse channels (envelope, sweep, length counter), triangle
  (linear counter), noise; the non-linear mixer, 48 kHz mono into the
  program's mixer stream. No DMC.
- **Cartridges**: iNES files with mapper 0 (NROM), 2 (UxROM) or 3 (CNROM);
  another mapper is reported by number.
- **Controls**: arrows = d-pad, X = A, Z = B, Enter = Start, Space or Right
  Shift = Select; a USB gamepad works too. The core zooms the picture itself
  (an `int[]` of 2x / 3x the size gets the zoomed frame), one blit per frame.

Every image carries **8 original homebrew NES cartridges** (built cleanly by the two-pass 6502 assembler in `scripts/make-nes-rom.py`, `KEBUN.NES` at `/disk/` and 7 cartridges under `/disk/NES/`):

| Cartridge | Title | Genre |
|---|---|---|
| `KEBUN.NES` | **Lebah Kebun** | Classic garden bee flower-catcher |
| `LOMPAT.NES` | **Super Lompat** | Jump/coin/stomp platformer |
| `KOMANDO.NES` | **Komando Rimba** | Side-scrolling run-and-gun shooter |
| `TANK90.NES` | **Tank 1990: Benteng Garuda** | Top-down tank base defense |
| `BALON.NES` | **Panah Balon** | Vertical elevator bow-and-balloon shooter |
| `BOMBA.NES` | **Raja Bomba** | Grid arena bomb blaster |
| `MAKAN.NES` | **Makan Titik** | Neon maze pellet chaser |
| `NAGA.NES` | **Naga Jalanan** | 2.5D street brawler |

**No commercial copyrighted ROMs are included**; drop your own `.NES` files into `/disk` or `/disk/NES` and they appear automatically in the shelf.

Natives (clrhost `nesapi.rs`): `NesLoad(byte[])`, `NesFrame(id, buttons,
int[])`, `NesAudio(id, byte[])`, `NesPeek`, `NesInfo`, `NesFree`. Under QEMU
TCG one frame takes ~5 ms (the self-test prints it).

## Game mode

A game or a playing song keeps the desktop awake: syscall **`IDLE_INHIBIT`
(66)** holds off the screensaver while the calling program runs (released
when it ends). `Buitenzorg.Game.GameView` turns it on while its loop runs,
`Buitenzorg.Media.MediaPlayer` while it plays; other programs call
`Buitenzorg.App.Session.KeepAwake(true / false)`.


## Video files: WebM, MKV, MP4, MOV

Video plays AVI (Motion JPEG + PCM) and, through `Buitenzorg.Media.Movie`,
Matroska / WebM and MP4 / QuickTime files. Pictures can be:

- **VP8**, a port of the RFC 6386 reference decoder, bit-exact with ffmpeg;
- **VP9**, all four profiles: 8, 10 and 12 bits with 4:2:0, 4:2:2, 4:4:0
  or 4:4:4 chroma. Profile 0 has been decoded since 2026-12-16 and profiles
  1-3 since 2026-12-19. The decoder is oximedia-codec's port of libvpx,
  vendored as `userland/clrhost/vendor/oxi-vp9`, with Buitenzorg's
  high-bit-depth patch (`highbd.patch`). It is bit-exact with ffmpeg/libvpx,
  including hidden ALTREF frames, tiles, segmentation maps and references
  of another size (streams that change resolution, spatial SVC). A
  10/12-bit frame is rounded to 8 bits for display;
- Motion JPEG.

Sound can be Opus, Vorbis, MP3 or PCM. `run mvideo /disk/EMBUN.WEB` opens a
clip and plays it. Five original clips ship on every image:

- `/disk/KEBUN.WEB`: VP8 + Opus;
- `/disk/EMBUN.WEB`: VP9 + Opus;
- `/disk/TUNAS.WEB`: VP9 profile 3 (10-bit 4:4:4) + Opus;
- `/disk/TETES.WEB`: VP9 with segmentation on every frame + Opus;
- `/disk/SENJA.MP4`: Motion JPEG + MP3.

These are recognised and reported as not decoded:

- H.264 and AAC, which are patent-encumbered;
- H.265;
- AV1.

FAT keeps 8.3 names: a WebM file is `NAME.WEB`.

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
