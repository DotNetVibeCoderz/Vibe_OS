# Halo Blood — Official Blood Sample App

An official sample application written in **Blood** for **Buitenzorg OS**
(x86-64 and ARM64). Demonstrates:

- Native window management & event loop (`bz.Window`, mouse hover/press, `ESC`)
- 2D drawing (`clear`, `rect`, `text`) and procedural ARGB pixel blitting (`win.pixels`)
- Audio synthesis via the kernel mixer (`bz.audio.tone`)
- Headless verification mode (`--selftest`)

## Build & install

```sh
bz pack sdk/samples/halo-blood -o halo-blood.bzpkg
bz inspect halo-blood.bzpkg
bz deploy halo-blood.bzpkg
```

On Buitenzorg OS:
```sh
bz install /disk/halo-blood.bzpkg
halo-blood --selftest
```
