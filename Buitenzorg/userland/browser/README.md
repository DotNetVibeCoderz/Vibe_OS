# Peramban: sources of the browser

The guide is [docs/browser.md](../../docs/browser.md). Here is only what is
ours; the engine and the libraries are downloaded with pinned SHA-256 sums by
`scripts/build-browser.py`.

| | |
|---|---|
| `src/` | the window: tabs, address bar, menus, pages of its own (`bz://...`), input, dialogs, downloads, certificates, the self-test |
| `engine.patch` | our changes to NetSurf in the version of [netsurf-switch](https://github.com/etonedemid/netsurf-switch) |
| `config/` | the settings the libraries are built with |
| `res/internal.css`, `messages.id` | the look of its own pages, the engine's messages in Indonesian |

## Build

```
scripts/build-browser.sh x86_64      # Windows: .\scripts\build-browser.ps1 x86_64
```

The first time takes some minutes (downloads, the libraries), later only what
changed is compiled. Then build the image as usual. To change the engine, edit
`kernel/target/browser/src/netsurf`, build, and save the change with

```
python scripts/build-browser.py x86_64 --make-patch
```

## Test

`run peramban --selftest` in the Terminal: the browser against a web server of
its own, no internet needed. `scripts/smoke-test.*` does it in QEMU.

## Licence

NetSurf is free software under the **GNU General Public License, version 2**.
`engine.patch` changes it and `src/` is linked with it, so both, and the
program `PERAMBAN.ELF` made of them, are under the GPL 2 as well; the
corresponding source is this folder plus the archives named in
`scripts/build-browser.py`. The rest of Buitenzorg runs the browser as a
separate program and keeps its own licence. The libraries keep theirs, and the
texts are in the archives. Two of them offer a choice, of which this program
uses the GPL 2 side: Mbed TLS and FreeType.
