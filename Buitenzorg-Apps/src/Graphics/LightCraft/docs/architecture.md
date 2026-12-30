# LightCraft Architecture (Buitenzorg OS)

## Overview

`storytold/lightcraft` keeps its develop pipeline, settings model, raw decoder and image codecs in crates that do not depend on its desktop program. Its pipeline crate is the CPU reference that the GPU path is checked against. On Buitenzorg OS those crates are linked into one static native ELF (`LIGHTCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and mouse ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported; the interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Settings** | `lightcraft-develop` | `DevelopSettings`: every slider, curve, mask, crop and repair as plain data; presets and their strength |
| **Pipeline** | `lightcraft-pipeline`, `lightcraft-raster`, `lightcraft-color` | Scene-referred development in linear Rec.2020 floats; histogram; automatic settings |
| **Raw** | `lightcraft-raw` | Decoding, demosaicing (AHD), camera color matrices, DNG writing |
| **Files** | `lightcraft-codecs` | JPEG, PNG, TIFF, WebP, GIF, BMP and PSD with their color profiles; JPEG, PNG and TIFF writing |
| **Buitenzorg host** | `src/photo.rs`, `src/ui.rs`, `src/presets.rs`, `src/selftest.rs` | Photos and their history, work area, panel, tools, bilingual names |
| **Shared frame** | `src/Common/craft-bz-app` | Window, event loop, command line, panel with sliders and pads, file browser, undo, self-test |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, saving to `/disk/DOCS`, interface fonts |

## How It Works

- A photo is decoded once to linear light. The settings are applied each time a picture is needed, so the photo itself never changes.
- The screen is rendered from a copy of at most 1100 pixels, with a cache of the stages that an edit does not touch. Zoomed in beyond that, only the visible window is rendered from the full photo.
- While a slider moves, drafts of at most 420 pixels are shown. When it rests for 0.6 seconds or is let go, the full picture follows.
- One drag is one undo step. Every photo has its own history of up to 60 steps.
- Masks and spots are stored in coordinates of the photo. They stay on the same content when the photo is cropped, straightened or turned.
- Raw files are balanced with the as-shot white, demosaiced, and converted with the color matrices of the file. White balance then re-evaluates those matrices in kelvin.

## Differences from Upstream

- The catalog, face search, map, tethering, AI denoise and AI selections of the desktop program are not ported. They need its database, GPU or downloaded models.
- Raw files use the matrices in the file. The desktop program also fits their starting color to the preview of the camera.
- HEIC, JPEG XL and AVIF are left out to keep the package small.

## Build & Linking

`scripts/build-buitenzorg.py` calls the shared `src/Common/craft-bz-app/scripts/craft_build.py`. It builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
