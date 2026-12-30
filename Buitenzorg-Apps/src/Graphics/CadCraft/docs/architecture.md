# CadCraft Architecture (Buitenzorg OS)

## Overview

`storytold/cadcraft` keeps its command engine, drawing database, display list and file formats in crates that do not depend on its desktop program. On Buitenzorg OS those crates are linked into one static native ELF (`CADCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Drawing** | `cadcraft-doc`, `cadcraft-geom`, `cadcraft-color` | Entities, layers, blocks, styles, layouts; exact geometry with arcs |
| **Display** | `cadcraft-render`, `cadcraft-fonts` | Line types, hatches, dimensions and text as a display list; anti-aliased CPU raster |
| **Engine** | `cadcraft-engine` | 497 commands with their prompts, object snaps, tracking, grips, undo |
| **Files** | `cadcraft-io`, `craft-dwg` | DXF, DWG, PDF, SVG and PNG |
| **Buitenzorg host** | `src/board.rs`, `src/ui.rs`, `src/dwg.rs`, `src/words.rs`, `src/selftest.rs` | Canvas, command line, panel, the DWG helper process, Indonesian prompts |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- A click is given to the running command of the upstream engine as a point, after object snaps, tracking, grid and ortho.
- The display list is kept until the drawing changes or the zoom leaves its range; panning only draws it again.
- On a white background the bright colors of a drawing (yellow, cyan) are shown darker. The file keeps its colors.
- **DWG files are converted by a second process.** The DWG library allocates memory by sizes that a file declares, so a damaged file can end the process that reads it. The app starts itself with `--convert` through `PROC_SPAWN`, waits with `PROC_WAIT`, and reads the result from `/ram`.
- The pointer's moves without a button (for the crosshair and the rubber band) come from the window's MOVE events.
- The program and its package are well over 16 MiB. The OS accepts packages of up to 64 MiB, but systems from before 2026-12-30 hold a package in the kernel heap while installing it and stop with a kernel panic on one this large. Newer systems install and start it a piece at a time.

## Differences from Upstream

- Dialogs of the desktop program (styles, plotter manager, block editor, block libraries) have no counterpart here; their commands still work on the command line where they have prompts.
- 3D views, printers, sharing and script files are not part of this port.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
