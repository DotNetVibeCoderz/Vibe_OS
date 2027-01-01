# Napkin Canvas for Buitenzorg OS: Architecture

Napkin Canvas is upstream's program, built from a pinned commit with a small patch and one new C file.

| Part | Where | What it does |
|---|---|---|
| Board, HTML and CSS engine, server, commands | upstream, in Blood | everything a user sees |
| Drawing | upstream `pkg/{gfx,ras,pix,ot}`: Skia's, FreeType's and HarfBuzz's way of drawing, written again in Blood, on the processor | the same picture on every system |
| Window | `port/buitenzorg.c` (680 lines) | one window with mouse, touch, keys and text input; the clipboard; a folder dialog; it takes the place of upstream's `window.c`, `vulkan.c` and `desktop.c` for Linux |
| Self-test | `port/overlay/pkg/napkin/buitenzorg.blood` | `napkin --selftest`: draws a page, exports a PDF, asks for elements |
| Changes | `port/01-buitenzorg.patch` | three: the self-test's entry and a start without arguments; `napkin update` points to the App Store; files and folders open with `xdg-open` |
| Language | `src/Common/blood-port/lang.c` | `LANG` follows the desktop's language |

## The window

Upstream draws with Vulkan and falls back to the processor when there is no graphics card. Here the fallback is the way: a "texture" is memory, and a finished frame is copied into the window's surface (`WIN_SURFACE`), only where it changed.

- **Events** come from `WIN_EVENT` and `KEY_READ` and are turned into upstream's own. Pinch and two-finger scrolling work on a touch screen.
- **Size:** the window opens as large as upstream asks, but never larger than the screen.
- **Theme, language and scale** are the desktop's (`SETTING`), read again when they change.
- **Text input** uses the system's text mode, so the on-screen keyboard appears on a tablet.
- **The folder dialog** is drawn by the port, in Indonesian and English, because upstream uses the desktop's own on Linux.

## Files and ports

Boards are plain folders; `.canvas-data` in each holds positions, notes and drawings. The list of boards is in `/disk/.napkin`. Agents reach the open window at `127.0.0.1:4318` (HTTP and server-sent events); `napkin mcp` bridges that to a program that speaks MCP over its input and output.

## Build

`src/Common/blood-port/build.py` fetches the commit and Blood 0.0.23, applies the patch, has Blood write LLVM IR (280 files), compiles that with Zig's clang and links one static ELF of 38 MB.
