# AniCraft Architecture (Buitenzorg OS)

## Overview

`storytold/anicraft` keeps its document model, evaluator, CPU renderer and command engine in crates that do not depend on its desktop program. On Buitenzorg OS those crates are linked into one static native ELF (`ANICRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Document** | `anicraft-doc`, `anicraft-geom` | Scenes, layers, keyframes, tweens, symbols; a frame number in, a list of things to draw out |
| **Renderer** | `anicraft-render` | Anti-aliased CPU raster, blend modes, filters, masks; SVG, Lottie and HTML writers |
| **Engine** | `anicraft-engine` | 437 commands, undo, selection, files, exports |
| **Text and sound** | `anicraft-text`, `anicraft-audio` | Text layout with outlines; decoding and mixing |
| **Buitenzorg host** | `src/movie.rs`, `src/ui.rs`, `src/selftest.rs` | Playback clock, sound stream, stage, timeline, panel, bilingual names |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- Every action is a command of the upstream engine. A drag is one gesture and so one undo step.
- The stage is drawn at the size of its view and kept until the document, the frame or the view changes.
- Playback follows the clock: a frame that would come too late is skipped, so speed and sound stay right.
- Sound is mixed from the timeline in blocks of 0.1 seconds, and about 0.26 seconds are kept waiting in the sound card.
- The engine writes exports into memory; the app then saves the bytes in `/disk/DOCS`.
- Inter and JetBrains Mono are registered with the text engine, since the OS has no font folder.

## Differences from Upstream

- Video import and export of the desktop program need external codecs and are left out. WebAssembly plug-ins are not loaded.
- Bones, warps, data binding and scripts of an opened document are played back, but this interface has no editor for them.
- Animate `.fla` files are read as far as upstream supports them.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
