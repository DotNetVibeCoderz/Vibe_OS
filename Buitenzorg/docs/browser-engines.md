# Browser Engine Evaluation for Buitenzorg OS

[Bahasa Indonesia](browser-engines.id.md) · ← [Peramban](browser.md) · [Documentation index](README.md)

Buitenzorg OS currently ships **Peramban** (`userland/browser`), a native browser built on `netsurf-switch` + QuickJS-ng + curl/Mbed TLS + FreeType/HarfBuzz + a 595 KB engine patch (`userland/browser/engine.patch`), producing a **6.8–8.1 MB** static ELF per architecture (`x86_64`, `aarch64`, `riscv64`).

While Peramban starts instantaneously and renders documentation, news sites, Wikipedia, GitHub, and simple web apps, it has structural limits inherited from NetSurf (no `<video>`/`<audio>`, no WebGL/WebAssembly, single-threaded JS/layout, no HTTP/2, partial modern SPA compatibility on sites like YouTube or heavy React/Canvas apps).

This document evaluates every realistic native browser engine candidate in 2025–2026 against **Buitenzorg OS's architectural constraints**.

---

## Buitenzorg OS Constraints

Any built-in browser engine must fit inside the realities of the OS today:

| Constraint | Current Buitenzorg OS Reality |
|---|---|
| **Process model** | Single-process userland ELFs; `userland/posix` provides musl, pthreads, futex, sockets, `poll`, `epoll` (`epoll_create1`/`epoll_ctl`/`epoll_wait`/`epoll_pwait2`), `mmap` — **no `fork`/`exec`/Unix `SCM_RIGHTS` multi-process sandboxing** |
| **Executable format** | Static, non-PIE ELF linked against `libbz.a` (musl + Buitenzorg syscalls) |
| **Graphics** | Software framebuffer blit (`WIN_BLIT` / zero-copy surface); optional 3D (`GFX3D` / V3D / virgl), **no full desktop OpenGL / Vulkan / Wayland / X11 compositor stack** |
| **Architectures** | `x86_64`, `aarch64` (Raspberry Pi 4 + QEMU), `riscv64` |
| **Disk & RAM budget** | Live/installed `/disk` FAT32 partition & 77 MiB hybrid ISO; typical target RAM 512 MiB–2 GiB |
| **License & build** | Open-source, cross-compilable cleanly without proprietary blobs |

---

## Candidate Matrix (2025–2026)

| Engine | Language | Binary Size (static musl est.) | Software Rendering | Single-Process | Modern Web / JS / SPA | Porting Effort | Verdict |
|---|---|---|---|---|---|---|---|
| **NetSurf + QuickJS-ng** *(current Peramban)* | C | **7–8 MB** | Native 2D software | Yes | Good for static/docs/light JS; no video/WASM/heavy SPA | **Done** (all 3 archs) | **Keep as default today** |
| **Servo** (`servo` crate + SpiderMonkey + Stylo + `vello_cpu`) | Rust + C++ (SpiderMonkey) | **45–85 MB** (stripped, WebGL/XR off) | **`vello_cpu` (CPU 2D) + SWGL** | Yes (embedder mode) | **High** — SpiderMonkey ES2025 + WASM, Stylo CSS Grid/Flexbox/`:has()`, HTML5 | **Medium-High** (2–4 weeks, x86-64/ARM64 first) | **Best successor for full modern web** |
| **Blitz** (`Stylo` + `Taffy` + `Parley` + `vello_cpu`) + QuickJS-ng / Boa | Pure Rust (+ C for QuickJS) | **14–25 MB** | **`vello_cpu`** (fast SIMD CPU) | Yes | **CSS/Layout: Excellent**; **JS/DOM: Early/Incomplete** (must build DOM bindings) | **Medium** (2–3 weeks for CSS; months for full WebIDL DOM) | **Best <25 MB layout upgrade; not full SPA** |
| **WPE WebKit** | C++ (WebKit + JSC) | 60–120+ MB | Cairo/Skia CPU fallback | Hard (WebProcess + NetworkProcess IPC) | **Full** (Safari-grade) | **Very High** (months; glibc assumptions, GLib/ICU/libsoup) | **Not recommended** |
| **Ladybird** (`LibWeb` + `LibJS`) | C++23 + Rust | 80–150+ MB | Skia CPU | No (multi-process IPC over Unix sockets) | Growing (alpha 2026) | **Very High** (multi-process, Skia, C++23, FFmpeg, SQLite) | **Not ready for hobby OS embedding** |
| **Chromium / Blink / CEF** | C++ | 300–500+ MB | SwiftShader (heavy) | No (mandatory multi-process Mojo IPC) | **Full** | **Infeasible** | **Rejected** |
| **Lightpanda** | Zig + V8 | ~25 MB | **None** (headless only) | Yes | Headless scraping JS only | N/A | **Unsuitable** (no visual renderer) |
| **Gosub** | Rust | Small | Experimental | Yes | Very early | High (unfinished engine) | **Too early** |
| **Ultralight / Sciter** | C++ | 15–30 MB | Yes | Yes | Good | Proprietary / closed binaries | **Rejected** (license & archs) |

---

## Detailed Analysis

### 1. Why Chromium, WPE WebKit, and Ladybird Are Not "Minimum Effort"
- **Chromium / Blink / CEF** requires hundreds of Linux syscalls (`clone`, `pidfd`, `seccomp`, `memfd_create`, `socketpair` + `SCM_RIGHTS` FD passing), a full Skia/ANGLE/Ozone graphics stack, >300 MB of binaries, and multi-gigabyte RAM. Even stripping it down requires months of OS-level POSIX/IPC emulation that Buitenzorg intentionally avoids.
- **WPE WebKit** is much smaller than Chromium, but remains a multi-process C++20 engine deeply coupled to GLib, GObject, libsoup, ICU, Cairo/Skia, and glibc stack-introspection internals (`StackBounds`) that historically break under static `musl` builds.
- **Ladybird** has a clean architecture compared to Chromium, but splits rendering, networking, and image decoding across separate processes (`WebContent`, `RequestServer`, `ImageDecoder`) over Unix sockets and pulls in Skia, FFmpeg, SQLite, and C++23/Rust toolchains.

### 2. Why Servo Is Now Viable — And What Changed in 2025–2026
Earlier notes dismissed Servo because it required OpenGL and a fuller POSIX layer. **Two major breakthroughs changed that equation:**
1. **On Servo's side:** Servo is now published as embeddable crates (`crates.io`), supports single-process embedding, and adopted **`vello_cpu`** (pure-Rust SIMD CPU 2D rasterizer) alongside WebRender SWGL so it no longer requires hardware OpenGL drivers.
2. **On Buitenzorg's side:** `userland/posix` now ships full **`epoll` (`epoll_create1`, `epoll_ctl`, `epoll_wait`, `epoll_pwait2`)** alongside `musl`, pthreads, futex, TLS/sockets, and `mmap` — the exact primitives needed by Rust `std` + `mio`/Tokio networking.

**Remaining hurdles for a Servo port:**
- **Footprint:** Even with WebGL, WebGPU, WebXR, and GStreamer disabled and `opt-level = "z"` + LTO + strip, SpiderMonkey + Stylo + ICU/fonts produces a **~45–85 MB** static binary (vs 8 MB for Peramban). That impacts ISO size (`buitenzorg-installer.iso` is currently 77 MiB) and load time on QEMU TCG / Raspberry Pi.
- **Cross-building SpiderMonkey (`mozjs_sys`):** Compiling SpiderMonkey C++ statically against Buitenzorg's `musl` sysroot requires a Linux/WSL2 build host (or LLVM/Zig C++ cross sysroot) and careful disabling of JIT/W^X assumptions on architectures where JIT memory mappings differ.
- **Embedder glue:** Implementing Servo's `WindowMethods` / `RenderingContext` over Buitenzorg's `WIN_CREATE` + `WIN_BLIT` + `KEY_EVENT`/`MOUSE_EVENT` syscalls (~1,000–2,000 lines of Rust).

### 3. Blitz + QuickJS-ng / Boa (The Lightweight Pure-Rust Alternative)
Dioxus **Blitz** combines Firefox's **Stylo** (full modern CSS, `:has()`, cascade layers, container queries), **Taffy** (Flexbox + CSS Grid), **Parley** (HarfBuzz/bidi text shaping), and **`vello_cpu`** (fast CPU software rasterization) into a **~14–25 MB** single-process static binary with zero C++ JS engine.

**Trade-off:** Blitz intentionally omits a full browser JavaScript/DOM engine. Experimental bridges (`kiln`, `blitsen`, `blitz-vibey-script` using QuickJS or Boa) run basic frameworks, but achieving full real-world SPA compatibility requires building thousands of WebIDL DOM APIs — far more maintenance than adopting Servo's battle-tested SpiderMonkey + WebIDL bindings.

---

## Recommendation & Phased Roadmap

There is **no zero-effort, <15 MB Chromium-class engine** available in open source for a single-process static-musl OS. The highest-leverage two-stage plan for Buitenzorg OS is:

1. **Immediate (Shipped Now — Zero Regression):**
   - Keep **Peramban (`PERAMBAN.ELF`, 7–8 MB)** as the sole user-facing built-in browser across `x86_64`, `aarch64`, and `riscv64`.
   - Retire `MWeb` from user-facing menus (keeping `MWEB.DLL` strictly as the lightweight fallback when `PERAMBAN.ELF` is absent and as the internal HTML layout helper for `Baca`).
   - Incrementally enhance Peramban's `engine.patch` for missing everyday web conveniences (HTTP/2 via `nghttp2` in curl, `<input type="range|color|date">`, `:has()`, CSS `outline`).

2. **Next Major Milestone ("Peramban 2" — Full Modern Web):**
   - Port **Servo** in single-process embedder mode with **`vello_cpu` / SWGL** (no OpenGL requirement), linking statically against `userland/posix` (`musl` + `epoll` + `libbz.a`), disabling WebXR/WebGPU initially, targeting `x86_64` and `aarch64`.
   - Ship Servo as an optional high-compatibility browser package (`peramban-servo.bzpkg` via Pasar, or built into desktop/PC images with ≥256 MiB disk), keeping lightweight Peramban (8 MB) for constrained/RISC-V/small-ISO builds.

---

*Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
