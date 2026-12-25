# __APPNAME__ -- a desktop app in C

Created by `bz new desktop-c`. The program is `main.c`; it can use `#include <bz_window.h>` (a window), the C library, `SDL.h`; guide `docs/c-programs.md`.

```
bz pack .                 # __APPNAME__ for x86-64, ARM64 and RISC-V in one .bzpkg
bz deploy .               # pack, send to the connected device, install and start
```

Opening the `.bzpkg` on Buitenzorg installs it; the app is then in the Start
menu under *Terpasang*. An `icon.png` beside `app.manifest` becomes its
picture, and files in `assets/` arrive under `/disk/APPS/<name>/assets/`.
The compilers: zig from `scripts/fetch-doom` for C and Zig, rustup for Rust.
