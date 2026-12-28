# PerambanServo

> **Origin / Status:** **Flagship Port** — Brings **Servo's real engine stack** (`stylo 0.26`, `html5ever 0.40`, `servo_arc`, `selectors 0.44`) paired with **Linebender Vello CPU 0.5** (`anyrender_vello_cpu`), **Taffy 0.17**, **Parley 0.14 / HarfRust**, **Boa ES2025 JS**, and **Rustls TLS 1.3** natively to **Buitenzorg OS** as a **100% pure-Rust static non-PIE ELF** linked against Buitenzorg OS `userland/posix` (patched `musl` + `libbz.a`).
> **Category:** `INTERNET` · **Version:** `1.0.0` · **Languages:** Bahasa Indonesia (`id`) & English (`en`) · **Themes:** Dark & Light

**PerambanServo** adalah peramban web modern native **Rust** untuk **Buitenzorg OS** ("Peramban 2") yang melengkapi `Peramban` NetSurf ringan dengan dukungan penuh **HTML5 WHATWG (`html5ever`)**, **CSS4 (`Servo Stylo 0.26` — CSS Grid, Flexbox, `:has()`, `:nth-child()`, CSS Custom Properties `--var`, gradien linear)**, **Vektor SVG (`usvg` + `anyrender_svg`)**, **Rasterizer CPU SIMD `vello_cpu`** (tanpa wajib OpenGL hardware), **JavaScript ES2025 (`Boa 0.20`)**, **TLS 1.3 HTTPS murni (`rustls`)**, multi-tab, serta **DevTools Inspector** terpadu.

**PerambanServo** is a native **Rust** modern web browser for **Buitenzorg OS** ("Peramban 2"), complementing the lightweight NetSurf browser with full **WHATWG HTML5 (`html5ever`)**, **CSS4 (`Servo Stylo 0.26` — CSS Grid, Flexbox, `:has()`, `:nth-child()`, CSS Custom Properties, linear gradients)**, **inline SVG (`usvg` + `anyrender_svg`)**, **Linebender `vello_cpu` SIMD CPU rasterization** (zero OpenGL dependency), **ES2025 JavaScript (`Boa 0.20`)**, **pure-Rust TLS 1.3 HTTPS (`rustls`)**, multi-tab chrome, and a built-in **DevTools Inspector**.

## Live QEMU Screenshots

| Beranda PerambanServo (Dark · ID) | Uji CSS Grid, Flexbox & `:has()` (Dark · ID) |
|---|---|
| ![Home Dark](docs/screenshot/01-home-dark.png) | ![CSS Grid](docs/screenshot/02-css-grid.png) |
| **ES2025 JS Lab + Live DevTools (Dark · EN)** | **SVG Vello CPU Gallery (Light · ID)** |
| ![JS Lab DevTools EN](docs/screenshot/03-js-devtools-en.png) | ![SVG Vello Light](docs/screenshot/04-home-light.png) |

## Quick Install & Run

```bash
bz install perambanservo
run perambanservo --lang id --url servo://beranda --theme dark --size 1020 620
```

## Cross-Compilation & GitHub Actions CI

- Cross-build script (Windows / Linux): [`scripts/build-buitenzorg.py`](scripts/build-buitenzorg.py)
- Automated GitHub Actions CI workflow (`x86_64` & `aarch64`): [`.github/workflows/peramban-servo.yml`](../../../../.github/workflows/peramban-servo.yml)

## Documentation

- [Architecture & Servo Engine Porting Notes](docs/architecture.md)
- [User Guide](docs/user-guide.md)
- [Testing & Verification](docs/testing.md)
- [Marketing Copy (Bahasa Indonesia)](docs/marketing/id/marketing-copy.md) · [Marketing Copy (English)](docs/marketing/en/marketing-copy.md)
- [Package README](../../../packages/Internet/PerambanServo/README.md)
