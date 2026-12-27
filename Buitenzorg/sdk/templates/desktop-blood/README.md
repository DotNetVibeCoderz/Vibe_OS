# __APPNAME__ -- a desktop app in Blood

Created by `bz new desktop-blood`. The program is `src/main.blood`; it uses the
native `bz` SDK (`bz/`) for window management, 2D drawing and events alongside
Blood's `std` library on `userland/posix` (musl); guide `docs/blood.md`.

```
bz pack .                 # __APPNAME__ for x86-64 and ARM64 in one .bzpkg
bz deploy .               # pack, send to the connected device, install and start
```

Opening the `.bzpkg` on Buitenzorg installs it; the app is then in the Start
menu under *Terpasang*. An `icon.png` beside `app.manifest` becomes its
picture, and files in `assets/` arrive under `/disk/APPS/<name>/assets/`.
The compilers: Blood v0.0.24 from `scripts/fetch-blood`, zig 0.13 from
`scripts/fetch-doom`, and `userland/posix` from `scripts/prepare-posix`.
