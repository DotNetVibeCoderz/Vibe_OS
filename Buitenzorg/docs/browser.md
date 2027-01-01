# Peramban: the web browser

Peramban is Buitenzorg's built-in browser: a **native program** (one ELF of
7-8 MB per processor, x86-64, ARM64 and RISC-V) that starts in a fraction of a
second and shows today's web: HTML 5, CSS with flexbox, grid, variables and
gradients, JavaScript (ES2023), canvas, SVG, web fonts, forms, cookies, local
storage, downloads, tabs. It writes the scripts of the archipelago (Sundanese,
Javanese, Balinese) as well as Arabic, Hebrew, Devanagari, Thai, Chinese,
Japanese and Korean, right-to-left pages included.

It replaces the small managed browser (`mweb`), which stays as a fallback on
images that were built without it and as the page engine of *Baca*.

![Peramban with a Wikipedia article](img/browser/wikipedia.png)

## Opening it

The **Peramban** icon on the desktop, **Start > Kantor > Peramban**, a link in
the Terminal (Ctrl+click), an `.HTM` file in Berkas, or

```
run peramban                            # a new tab
run peramban https://id.wikipedia.org /disk/CATATAN.HTM
```

| Option | |
|---|---|
| `--size 1100x700` | size of the window |
| `--app` | one page as a program of its own: no tabs, no address bar |
| `--data DIR` | where cookies, bookmarks, settings and site data are kept |
| `--konsol` | what scripts log also goes to the terminal |
| `--js CODE` or `--js @FILE` | run this script in the page once it is loaded and print what it answers |
| `--selftest` | 50 checks against a web server of its own, no internet needed |

## Using it

| Keys | |
|---|---|
| Ctrl+T, Ctrl+W, Ctrl+Shift+T | new tab, close it, open the closed one again |
| Ctrl+Tab, Ctrl+1 .. 9 | go to another tab |
| Ctrl+L, or type in the bar | an address, or words for the search engine |
| Alt+Left / Alt+Right, F5 | back, forward, load again |
| Ctrl+F, F3 | find in the page |
| Ctrl + `+` / `-` / `0`, Ctrl+wheel | zoom (kept per tab) |
| Ctrl+D, Ctrl+B | bookmark this page, all bookmarks |
| Ctrl+H, Ctrl+J | history, downloads |
| Ctrl+S, Ctrl+U, F12 | save the page, its source, the script console |
| F11 | full screen |

- **The padlock** says how the page came here and opens the site's
  certificate. A certificate that has expired, belongs to another site or was
  issued by someone unknown stops the page, with the reason; *Tetap buka*
  goes on at your own risk.
- **Downloads** go to `/disk/UNDUHAN`; the arrow in the toolbar shows them.
- **Settings** (`bz://setelan/`): search engine, light or dark (or the
  desktop's theme: pages that support both follow at once), what to open at
  start, scripts, pictures, hiding of ad frames, "do not track", clearing
  cookies and site data.
- **The console** (F12, `bz://konsol/`) shows what scripts log, with the file
  and line of every error, and has a field to run JavaScript in the page you
  came from.
- **On a touch screen**: drag to scroll, flick to coast, two fingers zoom, a long
  touch opens the menu.
- Bookmarks, history, cookies and settings live in `/disk/APPDATA/PERAMBAN`.

![A dark new tab, the menu and the settings](img/browser/tampilan.png)

## Web apps

A `.bzpkg` of kind `pages` ([packages](packages.md)) opens in a window of its
own (`--app`), with its own cookies and `localStorage` in
`/disk/APPDATA/<package>`; links that ask for a new window open in the
browser. `bz new web-app` and `bz new notes-web` are ready-made starts: plain
HTML, CSS and JavaScript that also run in any browser on a PC.

`matchMedia('(display-mode: standalone)')` tells a page that it runs this way,
and `(prefers-color-scheme: dark)` follows the desktop's theme.

## What is inside

| Part | Licence | For |
|---|---|---|
| [NetSurf](https://www.netsurf-browser.org/) in the version of [netsurf-switch](https://github.com/etonedemid/netsurf-switch) | GPL 2 | HTML, CSS, layout |
| our patch, [`userland/browser/engine.patch`](../userland/browser/README.md) | GPL 2 | see below |
| [QuickJS-ng](https://github.com/quickjs-ng/quickjs) | MIT | JavaScript |
| [curl](https://curl.se/) + [Mbed TLS](https://github.com/Mbed-TLS/mbedtls) | curl, GPL 2 (or Apache 2) | HTTP/1.1, TLS 1.2 and 1.3 |
| FreeType, HarfBuzz, libpng, libjpeg-turbo, libwebp, zlib, Brotli, Expat | FTL or GPL 2, MIT, BSD-like | letters, joined scripts, pictures, compression |
| Arimo, Tinos, Noto (Sundanese, Javanese, Balinese, Hebrew, Devanagari, Thai), Droid Sans Fallback | OFL, Apache 2 | fonts |
| the window: `userland/browser/src` (C) | GPL 2 | tabs, menus, own pages, input, downloads |

What the patch adds to the engine: laying a page out again without starting
over, a DOM for scripts with events, `fetch`, `WebSocket`, `history`, timers, observers, storage and
CSSOM, custom elements, shadow DOM, `<template>` and modules, transitions and animations, sticky and fixed boxes, transforms,
shadows, web fonts (WOFF2), `<picture>`, `<details>`, lists for `<select>`,
certificates, and dozens of layout corrections found by comparing real sites
with Edge.

It runs on a port of the C library **musl** to Buitenzorg's system calls, made
for this browser and usable for other programs ([POSIX programs](posix.md)).

### Why this engine

See the full 2025–2026 comparative engineering report in **[Browser engine evaluation](browser-engines.md)**.

| Candidate | Verdict for Buitenzorg OS |
|---|---|
| Chromium, Firefox, WPE WebKit | hundreds of megabytes, multi-process IPC/sandbox (`fork`/`exec`/`SCM_RIGHTS`) and GPU stacks a single-process hobby kernel does not have |
| [Ladybird](https://ladybird.org/) | alpha in 2026; multi-process IPC over Unix sockets, C++23 toolchain, Skia, FFmpeg |
| [Servo](https://servo.org/) | **best long-term "full modern web" successor**: embeddable crates, single-process mode, **`vello_cpu`** CPU rasterizer (no OpenGL needed), and Buitenzorg's `userland/posix` now has `epoll` — but still ~45–85 MB static musl + SpiderMonkey cross-build |
| [Blitz](https://blitz.is/about) | promising pure-Rust CSS/Grid/Flexbox (`Stylo` + `Taffy` + `vello_cpu`, ~15–25 MB), but no complete browser JS/DOM runtime yet |
| Lightpanda | headless-only AI/scraper engine (zero visual rendering) |
| **NetSurf + QuickJS-ng** *(current)* | plain C, one process, software rendering, **7–8 MB** across x86-64/ARM64/RISC-V; our fork and 595 KB patch add modern CSS, ES2023 JS and DOM |

## Building

```
scripts/build-browser.sh          # x86_64, aarch64 and riscv64
.\scripts\build-browser.ps1       # the same on Windows (needs Git and Python)
```

It brings zig 0.13 (the C compiler), builds the C library and then the
browser. The sources are downloaded with pinned SHA-256 sums into
`kernel/target/browser`; nothing of them is in this repository except our
patch. `bzimage` then puts `PERAMBAN.ELF` and `/disk/PERAMBAN` (fonts as wide
as Arial and Times, Mozilla's root certificates, style sheets) on every
image. Without that step the image has the small browser only.

The same script makes `CURL.ELF`, the command `curl`, from the libraries it
shares with the browser (`--curl` makes only that one).

`python scripts/build-browser.py x86_64 --make-patch` writes changes of the
engine's sources back into `engine.patch`.

## Limits

- No video or audio in pages, no WebGL, WebRTC, service workers or
  WebAssembly; YouTube and other sites built on them do not work.
- `range`, `color` and `date` inputs are plain text fields; `:has()`, CSS
  columns and `outline` are not drawn.
- Chinese, Japanese and Korean have one face without a bold cut; vertical text
  is not there.
- HTTP/1.1 only. No extensions, no password store, no sync.
- Pages share one process and one thread: a script that works for seconds
  holds up the other tabs (after 10 s it is stopped), and a page that uses up
  the memory ends the browser (tabs can be restored: *Setelan > Tab dari terakhir kali*).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
