# FigCraft for Buitenzorg OS — Technical Architecture

## Native Pure-Rust UI/UX Design Tool Port

`storytold/figcraft` keeps its scene graph, layout, text, rendering and export code in crates that do not depend on its desktop host. On Buitenzorg OS we link those crates directly into one static native ELF (`FIGCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported: the user interface here is written for Buitenzorg OS.

| Layer | Crate / Module | Responsibility |
|---|---|---|
| **Scene graph** | `figcraft-doc`, `figcraft-geom`, `figcraft-color` | Pages, frames, shapes, text, Boolean groups, corner radii, paints, effects |
| **Auto Layout** | `figcraft-layout` | Horizontal / vertical flow, gap, padding, alignment, sizing |
| **Typography** | `figcraft-text` | Shaping and auto-size for the bundled Inter and JetBrains Mono faces |
| **CPU canvas** | `figcraft-render` | Renders the page to an RGBA buffer, solid or as an outline |
| **Export** | `figcraft-svg`, `figcraft-pdf`, `figcraft-render` (PNG) | `.svg`, `.pdf`, `.png` |
| **Shared chrome** | `src/Common/craft-bz-ui` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, OS window and mouse events (`win`), saving to `/disk/DOCS` (`files`) |
| **Buitenzorg host** | `src/main.rs`, `src/ui.rs`, `src/project.rs`, `src/i18n.rs` | Event loop, selection, dragging, undo, inspector, layers panel, demo design file, ID/EN strings |

## Data Flow

1. `project::build_design` builds the demo file (Mobile, Components, Dashboard frames) in the interface language.
2. A command (`ui::Action`) changes the document. Auto Layout commands run `figcraft_layout::layout_page` afterwards.
3. The canvas is rendered again only when the document, zoom, focus, theme, outline mode or window size changed; otherwise the kept pixels are reused.
4. The Ribbon, inspector and layers panel are painted around the canvas and the frame is sent to the window.

## Build & Linking

`scripts/build-buitenzorg.py` builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped. The rasterizer runs on one thread.
