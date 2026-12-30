# StencilCraft Architecture (Buitenzorg OS)

## Overview

`storytold/stencilcraft` keeps its document, commands, generators, kerf and file formats in crates that do not depend on its desktop program. On Buitenzorg OS those crates are linked into one static native ELF (`STENCILCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Document** | `stencilcraft-doc`, `stencilcraft-geom` | Board, shapes, layers, passes, groups and images as plain data in millimetres |
| **Engine** | `stencilcraft-engine` | Over 100 commands with undo; every action of the app is one of them |
| **Generators** | `stencilcraft-generate`, `stencilcraft-layout` | Puzzles, fills, rhinestones, lattices, warps, codes, nesting |
| **Cut width** | `stencilcraft-kerf` | Moves outlines outward and holes inward before export |
| **Files** | `stencilcraft-svg`, `-pdf`, `-gcode`, `-import`, `-tiling` | SVG, DXF, HPGL, PDF, EPS, AI, CDR and pictures; laser G-code; sheets |
| **Pictures** | `stencilcraft-raster` | Tracing, thresholds, background removal |
| **Buitenzorg host** | `src/bench.rs`, `src/paint.rs`, `src/ui.rs`, `src/words.rs`, `src/selftest.rs` | Samples, drawing with tiny-skia, work area, panel, bilingual names |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- Every action is a JSON command of the upstream engine, so undo and file contents are those of the desktop program.
- `src/paint.rs` draws the bench with tiny-skia: lines in the color of their pass, fills in the color of the material.
- The result view cuts the shapes out of the sheet by their depth inside each other.
- The tool path view exports the G-code, reads it back with upstream's own preview parser and measures length and time. What is shown is therefore what a machine receives.
- A document measures y from the top, a GRBL laser from the near left corner. The app turns the y axis over in the G-code, since the work would come out mirrored otherwise.
- A slider keeps one undo step however often it moves: the last change is undone before the next one is applied.
- The program and its package are well over 16 MiB. The OS accepts packages of up to 64 MiB, but systems from before 2026-12-30 hold a package in the kernel heap while installing it and stop with a kernel panic on one this large. Newer systems install and start it a piece at a time.

## Differences from Upstream

- The desktop program talks to cutting machines over USB. This port has no machine drivers; it writes files that a machine's own software or a laser controller reads.
- Upstream writes G-code with y downwards as in the document; here y grows upwards as GRBL machines expect.
- Upstream's G-code is made for lasers. Passes for a creaser, a pen, a punch or a printer stay out of it, and the **Machine** panel names them.
- Only part of the engine's commands have a control here: print marks for specific machines, mail merge, pop-up cards and pixel editing of pictures do not.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
