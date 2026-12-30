# VectorCraft for Buitenzorg OS — Technical Architecture

## Native Pure-Rust Vector Illustration Port

`storytold/vectorcraft` keeps its document model, renderer, text engine and file formats in crates that do not depend on its desktop host. On Buitenzorg OS we link those crates, and the shared `craft-libs` geometry crates, directly into one static native ELF (`VECTORCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported: the user interface here is written for Buitenzorg OS.

| Layer | Crate / Module | Responsibility |
|---|---|---|
| **Document** | `vectorcraft-doc`, `vectorcraft-color` | Artboards, layers, paths, type objects, appearances, gradients, effects |
| **Geometry** | `craft-geom` | Bézier paths, anchors and handles, basic shapes |
| **Path operations** | `craft-pathops` | Pathfinder (Unite, Minus Front, Intersect, Exclude, Divide), Offset Path, Outline Stroke, Simplify |
| **Typography** | `vectorcraft-text` | Shaping, point type and type on a path, with the bundled Inter faces only |
| **CPU canvas** | `vectorcraft-render` | Renders the document (Vello CPU) as a preview or as outlines |
| **File formats** | `vectorcraft-svg`, `vectorcraft-pdf`, `image` (PNG) | Opens `.svg` / `.pdf`; exports `.svg`, `.pdf`, `.png` |
| **Shared chrome** | `src/Common/craft-bz-ui` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, OS window and mouse events (`win`), saving to `/disk/DOCS` (`files`) |
| **Buitenzorg host** | `src/main.rs`, `src/ui.rs`, `src/project.rs`, `src/i18n.rs` | Event loop, selection, dragging and pen tools, undo, panels, demo artwork, ID/EN strings |

## Data Flow

1. `project::build_art` builds the demo document: a poster artboard and a Pathfinder lab artboard, on five layers.
2. An edit takes a snapshot of the document for Undo first. Document nodes are reference-counted, so a snapshot shares unchanged objects. Up to 40 steps are kept.
3. The canvas is rendered again only when the document, zoom, focus, theme, outline mode or window size changed. Selection marks and the pen path are drawn over the kept pixels.
4. Text is converted to outlines in the SVG export, so the file looks the same without the fonts.

## Build & Linking

- The upstream workspace needs Rust 1.100. `scripts/build-buitenzorg.py` uses the pinned toolchain `1.100.0` and does not depend on the default toolchain:
  ```sh
  rustup toolchain install 1.100.0 --profile minimal --target x86_64-unknown-linux-musl
  ```
- The script links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped. The rasterizer runs on one thread.
- `patches/ureq` replaces the HTTP client of the upstream font store with an offline stand-in: it has the same functions, and every request returns an error. The real client brings `rustls` and the C library `aws-lc`, which does not build for this target, and this port only uses its bundled fonts.
- `patches/vectorcraft-plugins` replaces the upstream plug-in host. Upstream runs third-party plug-ins with a WebAssembly and a JavaScript interpreter; this port has no way to install a plug-in, so the list is always empty and both interpreters are left out. An object that carries a plug-in effect is drawn without it and keeps it in the file.
- The program and its package are well over 16 MiB. The OS accepts packages of up to 64 MiB, but systems from before 2026-12-30 hold a package in the kernel heap while installing it and stop with a kernel panic on one this large. Newer systems install and start it a piece at a time.
- The upstream git history is over 2 GB, so the first `cargo fetch` can take a long time.
