# WordCraft for Buitenzorg OS — Technical Architecture

## Why a Native Pure-Rust Port Works on Buitenzorg OS

`storytold/wordcraft` cleanly separates its document engine and CPU rasterizer from its desktop shell (`eframe`/`winit`/`wgpu`). On Buitenzorg OS — which provides a static non-PIE POSIX/musl runtime (`userland/posix` + `libbz.a`) and direct framebuffer windowing (`BZ_WIN_CREATE`, `BZ_DRAW_BLIT`, `BZ_WIN_PRESENT`) without X11, Wayland, D-Bus, or OpenGL/Vulkan — we link the real upstream `wordcraft-*` crates directly into a single static native ELF (`WORDCRAFT.ELF`):

| Layer | Upstream Crate / Module | Responsibility |
|---|---|---|
| **Document AST** | `wordcraft-doc` | Paragraphs, runs, styles, tables, lists, headers, footers, fields |
| **Editing Session** | `wordcraft-engine` | Command registry (`format.*`, `para.*`, `insert.*`, `edit.*`), undo/redo, selection |
| **File Formats** | `wordcraft-docx`, `wordcraft-docbin`, `wordcraft-formats`, `wordcraft-pdf` | `.docx`, `.doc`, `.odt`, `.rtf`, `.md`, `.html`, `.tex`, `.txt`, `.pdf` (`krilla`/`hayro`) |
| **Text Shaping & Fonts** | `wordcraft-fonts` (`harfrust` + `skrifa` + `kurbo`) | OpenType shaping & bundled OFL fonts (`Inter`, `Source Sans 3`, `Source Serif 4`, `JetBrains Mono`) |
| **Page Rasterizer** | `wordcraft-render` (`vello_cpu`) | High-DPI WYSIWYG page rendering + dark-paper lightness inversion |
| **Buitenzorg UI Host** | `src/ui.rs` + `craft-bz-ui/src/win.rs` | Top bar, Ribbon, Inspector/Outline sidebar, 6-format export, keyboard typing & `BZ_DRAW_BLIT` |

## Build & Linking Pipeline

`scripts/build-buitenzorg.py` cross-compiles `wordcraft-buitenzorg` for `x86_64-unknown-linux-musl` using:
- `-C target-feature=-crt-static -C link-self-contained=no -C relocation-model=static -C panic=abort`
- `zig cc -target x86_64-linux-musl -static -fno-pie -Wl,--image-base=0x400000` linked against `Buitenzorg/kernel/target/posix/x86_64/libbz.a` and an `_Unwind_*` abort stub.
- Release size tuning: `opt-level = "z"`, `lto = "thin"`, `codegen-units = 1`, `strip = true`, staying well below Buitenzorg OS's `64 MiB` `.bzpkg` archive limit.
