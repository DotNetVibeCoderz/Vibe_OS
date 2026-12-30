# TextureCraft Architecture (Buitenzorg OS)

## Overview

`storytold/texturecraft` keeps its session, layers, brushes, bakers and file formats in crates that do not depend on its desktop program. Its viewport needs a GPU, so the port brings its own 3D renderer for the CPU (`src/view.rs`). On Buitenzorg OS those crates are linked into one static native ELF (`TEXTURECRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Document** | `texturecraft-core` | Projects, texture sets, layers, masks, materials and channels as plain data |
| **Compositor** | `texturecraft-compose`, `texturecraft-texel` | Builds the finished maps from the layers, tile by tile, on the CPU |
| **Brushes** | `texturecraft-paint` | Stamps on the surface, symmetry, smudge, clone, polygon fill |
| **Bakers** | `texturecraft-bake` | Occlusion, curvature, thickness, position and normals of the model |
| **Session** | `texturecraft-engine` | Commands, undo, materials, smart masks, files |
| **Files** | `texturecraft-formats` | `.tcraft`, mesh formats, map export presets |
| **3D view** | `src/view.rs` | Own CPU renderer: tiles of triangles, textures with mip levels, image-based light |
| **Buitenzorg host** | `src/studio.rs`, `src/ui.rs`, `src/models.rs`, `src/words.rs`, `src/selftest.rs` | Sample models, work area, panel, bilingual names |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- Every action is a command of the upstream session, so undo, layers and masks behave as in the desktop program.
- A change marks the tiles it touches. The app composes the open tiles in small portions between events, so the window stays responsive; a bar shows the progress.
- The 3D view keeps the triangle and texture position of every pixel. A brush stroke only shades the pixels whose tiles changed.
- When nothing moves, eight slightly shifted pictures are averaged, which smooths the edges.
- Light comes from upstream's procedural environments, blurred for seven levels of roughness when the light is chosen.
- Models without mesh maps are measured when they are opened: 256 pixels with 16 rays per texel.
- The program and its package are well over 16 MiB. The OS accepts packages of up to 64 MiB, but systems from before 2026-12-30 hold a package in the kernel heap while installing it and stop with a kernel panic on one this large. Newer systems install and start it a piece at a time.

## Differences from Upstream

- The desktop viewport runs on the GPU with coat, sheen, transmission, shadows, bloom and displacement. The CPU view shows base color, metal, roughness, normals, relief, occlusion and glow. Values painted into the other channels are kept and exported.
- The sample project starts at 512 pixels (upstream: 1024), because one processor core composes it four times faster. The **Model** panel goes up to 2048 pixels.
- Particle brushes, the timeline of steps, texture set tables and export presets of the desktop program have no controls in this interface.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
