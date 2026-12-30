# DesignCraft for Buitenzorg OS — Technical Architecture

## Native Pure-Rust Desktop Publishing Port

`storytold/designcraft` cleanly separates its publication document model, HarfRust multi-column text composition, Vello CPU page rasterizer, and Krilla print-PDF exporter from its desktop shell. On Buitenzorg OS — which provides a static non-PIE POSIX/musl runtime (`userland/posix` + `libbz.a`) and direct framebuffer windowing (`BZ_WIN_CREATE`, `BZ_DRAW_BLIT`, `BZ_WIN_PRESENT`) without X11, Wayland, or GPU drivers — we link the real upstream `designcraft-*` crates into a single static native ELF (`DESIGNCRAFT.ELF`):

| Layer | Upstream Crate / Module | Responsibility |
|---|---|---|
| **Document Model** | `designcraft-doc`, `designcraft-geom`, `designcraft-color` | Spreads, pages, margins, columns, CMYK/RGB swatches, frames, stories, embedded assets |
| **Typography & Fonts** | `designcraft-fonts`, `designcraft-compose` (`harfrust` + `skrifa`) | Bundled OFL fonts (`Source Sans 3`, `Source Serif 4`, `JetBrains Mono`) & 2-column shaping |
| **Page Rasterizer** | `designcraft-render` (`vello_cpu`) | High-DPI WYSIWYG page rendering, page shadows, printing-only preview, overprint preview |
| **Print PDF Exporter** | `designcraft-pdf` (`krilla`) | Print-ready `.PDF` with 3mm bleed, crop marks, font subsetting, and embedded JPEG photography |
| **Shared Office Chrome** | `src/Common/craft-bz-ui` (`v0.1.0`) | 5-Tab Ribbon (`File / Home / Insert / Layout / View`) + Phone/Tablet/Desktop/TV responsive layout |
| **Buitenzorg UI Host** | `src/ui.rs` + `craft-bz-ui/src/win.rs` + `src/docs.rs` | 3 templates (Magazine, Brochure, Poster), interactive bleed/margin/selection overlays, swatches & layers |

## Build & Linking Pipeline

`scripts/build-buitenzorg.py` cross-compiles `designcraft-buitenzorg` for `x86_64-unknown-linux-musl` using:
- `-C target-feature=-crt-static -C link-self-contained=no -C relocation-model=static -C panic=abort -C force-unwind-tables=no`
- `zig cc -target x86_64-linux-musl -static -fno-pie -Wl,--image-base=0x400000 -Wl,--gc-sections -Wl,--strip-all` linked against `Buitenzorg/kernel/target/posix/x86_64/libbz.a` and an `_Unwind_*` abort stub.
- Release size tuning: `opt-level = "z"`, `lto = "thin"`, `codegen-units = 1`, `strip = true`, keeping the `.bzpkg` archive compact for `bz install`.
