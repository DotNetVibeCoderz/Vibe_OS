# C programs, SDL2 and DOOM

Buitenzorg runs C programs as ordinary ring-3 processes, on all three
architectures (x86-64, ARM64, RISC-V). `userland/c` is a small C runtime made
for porting existing code:

| Part | What it provides |
|---|---|
| `include/` | the libc headers ported programs include (`stdio.h`, `stdlib.h`, `string.h`, `ctype.h`, `math.h`, `unistd.h`, `sys/stat.h`, `time.h`, ...) and `SDL.h` |
| `include/bz_aio.h` | asynchronous I/O: queue file, network and waiting calls in a ring and pick up the results later ([async-io.md](async-io.md)) |
| `src/crt0.c` | `_start`: a 1 MiB stack, `argv` from the program's argument string (`PROC_ARGS`; double quotes group words), `main`, `exit` |
| `src/libc.c` | strings, ctype, `malloc` (4 MiB chunks reserved with `MMAP` and committed 64 KiB at a time with `MPROTECT`, size-class free lists; word-at-a-time `memset` / `memcpy`), files (`fopen` reads the file into memory -- large files in 1 MiB pieces with `FS_READ_AT`; files written are saved with `FS_WRITE` on `fflush` / `fclose`; relative paths are on `/disk`), the `printf` / `scanf` families, `strto*`, `qsort`, time (`CLOCK_NANOS`, `CLOCK_RTC`), basic `math.h` |
| `src/sdl.c` | an SDL2 subset: one window, a streaming texture shown with one `BLIT` draw op, keyboard events (and the USB gamepad's buttons, mapped to keys), `SDL_GetTicks`, `SDL_Delay` |
| `user.ld` | the program layout (image at 0x400000) the kernel's ELF loader expects |

**Asking in the terminal:** `scanf`, `fgets(.., stdin)`, `getchar` and `read(0, ..)`
wait for a line; `termios.h` (`tcgetattr` / `tcsetattr`, without `ICANON` and `ECHO`)
gives single keys, `ioctl(TIOCGWINSZ)` the size. Pipes and `<` arrive in `stdin`
too, `isatty(0)` tells ([the terminal](terminal.md#programs)).

**A project of your own:** `bz new desktop-c my-app` (a window, `bz_window.h`) or
`console-c` (a terminal program), then `bz pack my-app`: it compiles every `.c` of the
project for all three processors and makes [one installer](packages.md) of them.

Programs are compiled with **zig 0.13** (`zig cc`, a freestanding target per
architecture). The same runtime also carries programs written in Zig itself:
see [zig.md](zig.md). There is no POSIX `fork` or signal delivery; pthreads
and BSD sockets are there (`src/pthread.c`, `src/socket.c`, checked by
`tests/posix.c`).

## DOOM

The id Software engine (through [doomgeneric](https://github.com/ozkl/doomgeneric),
GPL-2.0) runs unmodified -- its own SDL2 backend is compiled against the subset
above -- with the [Freedoom](https://freedoom.github.io) IWAD (BSD licence).
Neither is part of this repository: a script fetches them, each download
checked against a pinned SHA-256.

```
scripts/fetch-doom.sh        # zig, doomgeneric at a fixed commit, Freedoom 0.13.0 (Windows: .\scripts\fetch-doom.ps1)
scripts/build-doom.sh        # kernel/target/doom/<arch>/DOOM.ELF for x86_64, aarch64, riscv64
cd kernel && cargo run --release -p bzimage -- --out ../dist   # DOOM.ELF + DOOM.WAD on /disk
```

Open it from **Start > Permainan > DOOM**, or type `doom` (or `run doom`) in the
Terminal. On an image built without DOOM the Start entry answers with a
notification that it is not on `/disk`. Keys: arrows to
move, Ctrl to fire, Space to open doors, Shift to run, Esc for the menu, 1-7
for weapons. A USB gamepad works too: the d-pad moves, A fires, B opens doors,
X / Y strafe, Start is Enter, Select is Esc.

**Sound** (since 2026-11-24): DOOM's SDL_mixer modules are replaced by
`userland/c/doom/bzsound.c` (our code; built with `FEATURE_SOUND`). It mixes
the WAD's sound effects (16 channels, DOOM's volume and stereo separation)
and plays the music -- MUS lumps, or the MIDI songs Freedoom ships -- on a
small synthesizer (a timbre per General MIDI family, envelopes, noise drums;
not an OPL emulation, so the tunes sound like a different instrument). Both go
as one 22050 Hz stereo stream to the kernel mixer through `AUDIO_WRITE`, kept
~120 ms ahead each frame. Where AUDIO_WRITE has no device DOOM stays silent and
logs `bzsound: no sound device`. On the Raspberry Pi 4 the stream reaches the
headphone jack and HDMI through the SoC's DMA engine (`pi_stream.rs`; the boot
log says `[pi-audio] ... DMA stream ok` per output).

The Raspberry Pi 4 card image carries DOOM too (since 2026-11-24; ~58 MiB of
the 127 MiB partition stays free). To add it to a card written earlier without
re-flashing, copy `kernel/target/doom/aarch64/DOOM.ELF` as `DOOM.ELF` and
`kernel/target/doom/FREEDOOM.WAD` as `DOOM.WAD` onto the card's FAT partition
(next to `kernel8.img`).

The self-test boot plays the IWAD's first demo for 40 frames and checks the
picture (`MILESTONE: DOOM OK`, required by the smoke test when DOOM was built).

![DOOM on Buitenzorg](img/doom-freedoom.png)

Licences: DOOM.ELF is GPL-2.0 (the doomgeneric source at the pinned commit is
its corresponding source); the C runtime and SDL subset are part of Buitenzorg
(MIT); Freedoom is BSD-licensed (`kernel/target/doom/FREEDOOM-COPYING.txt`).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
