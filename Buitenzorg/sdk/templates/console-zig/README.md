# __APPNAME__ -- a console app in Zig

Created by `bz new console-zig`. The program is `main.zig`; it can use the module `bz` (`userland/zig/bz.zig`) and all of `std` that needs no operating system; guide `docs/zig.md`.

```
bz pack .                 # __APPNAME__ for x86-64, ARM64 and RISC-V in one .bzpkg
bz deploy .               # pack, send to the connected device, install and start
```

Opening the `.bzpkg` on Buitenzorg installs it; the app is then in the Start
menu under *Terpasang*. An `icon.png` beside `app.manifest` becomes its
picture, and files in `assets/` arrive under `/disk/APPS/<name>/assets/`.
The compilers: zig from `scripts/fetch-doom` for C and Zig, rustup for Rust.
