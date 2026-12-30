# MaterialCraft Architecture (Buitenzorg OS)

## Overview

`storytold/materialcraft` keeps its graph evaluator, nodes, file formats and command layer in crates that do not depend on its desktop program. Its CPU renderer exists for the web version and for thumbnails; the port uses it for the 3D view. On Buitenzorg OS those crates are linked into one static native ELF (`MATERIALCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Document** | `materialcraft-core`, `material-document` | Packages, graphs, nodes, parameters and functions as plain data |
| **Nodes** | `materialcraft-nodes` | The atomic nodes: blend, levels, blur, warp, FX map, pixel processor, normal and more |
| **Evaluator** | `materialcraft-eval` | Cooks a graph node by node with a cache of results, on several threads |
| **Session** | `materialcraft-engine` | Commands, undo, library, 3D view settings, files |
| **Files** | `materialcraft-formats` | `.mcraft`, `.sbs` and `.mcmat`; the bundled library |
| **3D view** | `materialcraft-render` | CPU rasterizer with image-based lighting, shadows and relief |
| **Buitenzorg host** | `src/studio.rs`, `src/ui.rs`, `src/words.rs`, `src/selftest.rs` | Cooking thread, pictures, work area, panel, bilingual names |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- Every action is a command of the upstream session, so undo, wiring rules and parameter limits are those of the desktop program.
- A graph is cooked on a second thread. Each finished node sends its small picture to the graph view. A change during a cook of more than 0.4 seconds stops it and starts the next one.
- Results are cached per node, so a slider only cooks the nodes after it.
- The 3D picture is drawn at a third of the resolution while something moves. The full picture follows when it rests for half a second.
- The height map moves the vertices of the model: up to 24,000 triangles in a draft and 90,000 in the full picture.
- The program and its package are well over 16 MiB. The OS accepts packages of up to 64 MiB, but systems from before 2026-12-30 hold a package in the kernel heap while installing it and stop with a kernel panic on one this large. Newer systems install and start it a piece at a time.

## Differences from Upstream

- The desktop program renders the 3D view on the GPU with physical paths and HDR photographs. The port uses upstream's CPU renderer with its procedural lights.
- `.sbs` files made with other programs may use nodes that upstream does not have yet. Such nodes are marked in the graph.
- Function graphs, exposed inputs and MDL graphs can be opened and cooked, but this interface has no editor for them.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
