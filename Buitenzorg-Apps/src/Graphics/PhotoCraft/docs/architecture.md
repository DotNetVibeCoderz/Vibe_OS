# PhotoCraft for Buitenzorg OS — Technical Architecture

## Native Pure-Rust Layered Photo Editor & `.PSD` Port

`storytold/photocraft` separates its tiled pixel raster storage, non-destructive layer compositor, CPU filter/histogram algorithms, brush stroke renderer, and Adobe Photoshop `.PSD` encoder (`craft-psd`) from its desktop host. On Buitenzorg OS — which provides a static non-PIE POSIX/musl runtime (`userland/posix` + `libbz.a`) and direct framebuffer windowing (`BZ_WIN_CREATE`, `BZ_DRAW_BLIT`, `BZ_WIN_PRESENT`) — we link the real upstream `photocraft-*` crates directly into a single static native ELF (`PHOTOCRAFT.ELF`):

| Layer | Upstream Crate / Module | Responsibility |
|---|---|---|
| **Tiled Raster & Color** | `photocraft-raster`, `photocraft-color`, `photocraft-geom` | Tiled `Surface`, `RGBA8` / linear float buffers, Photoshop blend modes |
| **Document & Layer Stack** | `photocraft-doc` | Multi-layer stack (`Raster`, `Fill` gradient, `Adjustment::Light`, `Adjustment::Vibrance`, `PhotoFilter`) |
| **CPU Compositor** | `photocraft-compose` | Full non-destructive layer compositing & blending pipeline |
| **Filters & Histogram** | `photocraft-algo` | Real CPU filters (`GaussianBlur`, `UnsharpMask`, `Mosaic`, `Emboss`, `FindEdges`, `Solarize`) + 256-bin `RgbHistogram` |
| **Brush Engine** | `photocraft-paint` | Soft-dab pressure-aware brush strokes (`render_stroke`) onto raster retouch layers |
| **File Formats** | `craft-psd`, `image` | Authentic multi-layer Adobe Photoshop `.PSD` (`8BPS`, RLE channels) plus `.PNG` & `.JPG` export |
| **Shared Office Chrome** | `src/Common/craft-bz-ui` (`v0.1.0`) | 5-Tab Ribbon (`File / Home / Adjust / Filter / View`) + Phone/Tablet/Desktop/TV responsive layout |
| **Buitenzorg UI Host** | `src/ui.rs` + `craft-bz-ui/src/win.rs` + `src/project.rs` | Viewport with Before/After Split Compare, live 256-bin RGB histogram, inspector & Photoshop-order layers panel |

## Build & Linking Pipeline

`scripts/build-buitenzorg.py` cross-compiles `photocraft-buitenzorg` for `x86_64-unknown-linux-musl` using:
- `-C target-feature=-crt-static -C link-self-contained=no -C relocation-model=static -C panic=abort -C force-unwind-tables=no`
- `zig cc -target x86_64-linux-musl -static -fno-pie -Wl,--image-base=0x400000 -Wl,--gc-sections -Wl,--strip-all` linked against `Buitenzorg/kernel/target/posix/x86_64/libbz.a` and an `_Unwind_*` abort stub.
- Release size tuning: `opt-level = "z"`, `lto = "thin"`, `codegen-units = 1`, `strip = true`.
