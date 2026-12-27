# __APPNAME__ -- a BloodHeroUI desktop app for Buitenzorg OS

Created by `bz new hero-blood`. The program lives in `src/main.blood` and uses
**BloodHeroUI** (`hero/`, 74 typed UI controls, 245 vector Lucide icons, and 7
theme presets) running natively on Buitenzorg OS through `libbz.a`'s built-in
`blood_ui_*` host backend. See `docs/blood.md` for full documentation.

```
bz pack .                 # __APPNAME__ for x86-64 and ARM64 in one .bzpkg
bz deploy .               # pack, send to the connected device, install and start
```

Opening the `.bzpkg` on Buitenzorg OS installs it into the Start menu under
*Terpasang*. Prerequisites (once on your PC): Blood v0.0.24
(`scripts/fetch-blood`), Zig 0.13 (`scripts/fetch-doom`), and `userland/posix`
(`scripts/prepare-posix`).
