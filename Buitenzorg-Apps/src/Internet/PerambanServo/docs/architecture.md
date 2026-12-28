# PerambanServo — Architecture & Porting Notes

## Architectural Context on Buitenzorg OS

Per Buitenzorg OS's official browser evaluation (`Buitenzorg/docs/browser-engines.id.md`) and kernel constraints (`Buitenzorg/kernel/bzkernel/src/bzpkg.rs`):
- **Single-process static non-PIE ELF** linked to `userland/posix` (Zig-patched `musl` routing all Linux syscalls via `__bz_syscall` in `libbz.a`).
- **Hard `.bzpkg` archive limit**: `MAX_TOTAL = 64 MiB` in `bzpkg.rs`.
- **Software CPU framebuffer blit**: `BZ_WIN_CREATE` -> `BZ_DRAW_BLIT` -> `BZ_WIN_PRESENT`, with zero mandatory hardware OpenGL/Vulkan/X11/Wayland stack.
- **No `mozjs_sys` musl prebuilts**: Upstream `servo/mozjs` publishes Linux glibc/Android/OHOS binaries only and balloons stripped binaries to 45–85+ MiB.

## PerambanServo Solution: 100% Pure-Rust Servo Engine Stack

`PerambanServo` solves every single constraint cleanly by assembling the **real Servo + Linebender + Boa pure-Rust browser stack** and linking full Rust `std` (`x86_64-unknown-linux-musl` / `aarch64-unknown-linux-musl`) directly against Buitenzorg OS's patched musl + `libbz.a` (`-C target-feature=-crt-static -C link-self-contained=no -C relocation-model=static -C panic=abort`):

| Layer | Crate / Engine | Role |
|---|---|---|
| **HTML5 Parser** | `html5ever 0.40` (Servo) via `blitz-html` | Full WHATWG HTML5 & XML5 parsing |
| **CSS4 Style Engine** | `stylo 0.26` + `selectors 0.44` + `cssparser 0.38` (Servo) | CSS cascade, Grid, Flexbox, `:has()`, `:nth-child()`, `--var`, gradients |
| **Layout Engine** | `taffy 0.17` + `stylo_taffy` | Modern CSS Grid & Flexbox box geometry |
| **Text Shaping & Fonts** | `parley 0.14` + `harfrust 0.16` + `skrifa 0.50` + `fontique` | Pure-Rust shaping using `/disk/FONTS/PJSANS-R.TTF` & `JBMONO-R.TTF` (zero `fontconfig`!) |
| **2D SIMD Rasterizer** | `vello_cpu 0.5` + `anyrender_vello_cpu 0.20` + `blitz-paint` | Linebender CPU 2D software renderer adopted by Servo 2025/2026 |
| **Inline SVG** | `usvg 0.51` + `anyrender_svg 0.17` | Native inline `<svg>` gradients, paths & transforms |
| **JavaScript VM** | `boa_engine 0.20` | Pure-Rust ES2025 JS execution + `console.log` & DOM mutation bridge |
| **HTTPS / TLS 1.3** | `ureq 3.6` + `rustls 0.23` + `rustls-rustcrypto` + `webpki-roots` | Pure-Rust TLS 1.3 over Buitenzorg OS POSIX TCP sockets (`net.c`) |
| **OS Window Embedder** | `src/bz_win.rs` -> `libbz.a` (`bz_bridge.c`) | Direct `bz_abi_win_open`, `bz_abi_win_blit`, `BZ_WIN_PRESENT`, mouse/wheel/key events |

## Module Layout

```
src/Internet/PerambanServo/
├── Cargo.toml                  # Pure-Rust Servo Stylo + Vello CPU + Boa + Rustls manifest
├── app.manifest                # Buitenzorg .bzpkg manifest (INTERNET, id/en, PERAMBANSERVO.ELF)
├── scripts/
│   └── build-buitenzorg.py     # Cross-compiler & patched-musl linker wrapper (x86_64 & aarch64)
└── src/
    ├── main.rs                 # CLI flags, 12-check --selftest & live Buitenzorg event loop
    ├── bz_win.rs               # Native Buitenzorg OS ABI v1 windowing & RGBA->XRGB blitter
    ├── engine.rs               # ServoBrowser multi-tab controller, Chrome + WebView + DevTools
    ├── js_runtime.rs           # Boa ES2025 JS evaluator, console log capture & DOM mutator
    ├── net.rs                  # Pure-Rust HTTP/HTTPS (TLS 1.3) & file:// fetcher
    ├── pages.rs                # 5 bilingual interactive servo:// showcase web apps
    └── i18n.rs                 # Bahasa Indonesia & English switcher
```
