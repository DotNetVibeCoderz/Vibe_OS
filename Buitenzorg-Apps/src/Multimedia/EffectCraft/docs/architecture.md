# EffectCraft Architecture (Buitenzorg OS)

## Overview

`storytold/effectcraft` keeps its project model, CPU renderer, effects, expressions, video writers and command engine in crates that do not depend on its desktop program. On Buitenzorg OS those crates are linked into one static native ELF (`EFFECTCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Project** | `effectcraft-project`, `-keyframe`, `-time` | Compositions, layers, properties, keyframes; time in exact ticks |
| **Renderer** | `effectcraft-render`, `-raster`, `-effects`, `-text` | Linear-light CPU compositing, 308 effects, 3D layers, audio mix |
| **Expressions** | `effectcraft-expr` | The small language behind ready motion such as sway and wiggle |
| **Media** | `effectcraft-media`, `-export` | Reading pictures, video and sound; writing H.264, VP9/AV1, ProRes, GIF, WAV |
| **Engine** | `effectcraft-engine` | 709 commands, undo, selection, templates, presets |
| **Buitenzorg host** | `src/studio.rs`, `src/ui.rs`, `src/words.rs`, `src/selftest.rs` | Frame thread, playback, export thread, stage, timeline, panel, bilingual names |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- Every action is a command of the upstream engine. All steps of one drag carry the same name, so they are one undo step.
- Frames are drawn by one worker thread from shared, unchanging copies of the project. The window shows the last picture until the new one arrives, and never waits for it except for the very first one.
- Finished frames are kept until the project changes, up to 96 MiB; the green bar over the timeline shows them.
- Playback follows the clock at about 12 pictures per second and draws ahead of the playhead, around the end and back.
- Sound is mixed from the layers in blocks of 0.1 seconds, and about 0.26 seconds are kept waiting in the sound card.
- An export runs in a second thread with its own copy of the project, so editing can go on. The finished file is saved in `/disk/DOCS`.
- Settings of an effect are read from its description in the engine: sliders, colors, choices and points need no code of their own.
- The program and its package are well over 16 MiB. The OS accepts packages of up to 64 MiB, but systems from before 2026-12-30 hold a package in the kernel heap while installing it and stop with a kernel panic on one this large. Newer systems install and start it a piece at a time.

## Differences from Upstream

- The desktop program's segmentation model (SAM 2) for the roto brush needs a neural network runtime and is left out (`patches/`).
- There is no graphics card path: everything is drawn by the CPU.
- Curves, gradients, mask outlines and expressions of an opened project are played back, but this interface has no editor for them.
- The desktop program's scripting, plug-ins and collaboration are not part of this port.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
