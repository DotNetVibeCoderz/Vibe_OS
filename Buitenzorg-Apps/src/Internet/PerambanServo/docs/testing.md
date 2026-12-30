# PerambanServo — Testing & Verification

## Automated Self-Test Suite (`--selftest`)

`PerambanServo` ships with an 11-check end-to-end verification suite covering parsing, CSS4 resolution, layout, font loading, CPU SIMD rasterization, SVG vectors, ES2025 JS execution, multi-tab history, DevTools, localization, theming, and TLS 1.3 initialization:

| # | Check | Verification Target |
|---|---|---|
| 1 | TrueType font bank | Loads Plus Jakarta Sans / JetBrains Mono into `parley::FontContext` |
| 2 | Servo `html5ever` DOM | Parses `servo://beranda` with `>= 25` DOM nodes |
| 3 | `vello_cpu` dark render | Rasterizes non-blank RGBA framebuffer (`> 500` lit samples) |
| 4 | Servo `stylo` + `taffy` CSS4 | Resolves & paints CSS Grid + `:has()` showcase (`servo://css-grid`) |
| 5 | Boa ES2025 JS + DOM | Executes `<script>`, computes `fib(20)=6765` & `25 primes`, mutates DOM & logs console |
| 6 | Inline SVG (`usvg` + `vello_cpu`) | Rasterizes `servo://svg-vello` vector gallery cleanly |
| 7 | History Back / Forward | Navigates `js-lab` <-> `svg-vello` accurately |
| 8 | Multi-Tab Switching | Opens second tab (`servo://acid`) & switches cleanly |
| 9 | DevTools Drawer | Renders live telemetry & console inspector bar |
| 10 | Bilingual ID/EN Toggle | Updates Chrome & page titles dynamically |
| 11 | Dark/Light Theme + TLS 1.3 | Confirms luminance shift (`+30` avg luma) & `rustls-rustcrypto` provider init |

## Verification Results

- **PC Rust Host**: `cargo run -- --selftest` -> `PerambanServo: 11 checks, 0 failed` (`MILESTONE: PERAMBANSERVO OK`)
- **Buitenzorg OS QEMU Live (Native `x86_64` ELF)**: Installed via `bz repo` / `bz install perambanservo`, verified `run perambanservo --selftest` -> `MILESTONE: PERAMBANSERVO OK`, and captured 4 live QEMU desktop screenshots (`01-home-dark.png`, `02-css-grid.png`, `03-js-devtools-en.png`, `04-home-light.png`).

## Uji Jendela & Mouse di Buitenzorg OS (v1.0.1, 2026-12-30)
Versi sebelumnya tidak menerima klik mouse di Buitenzorg OS: nomor panggilan sistem untuk pengaturan jendela salah, dan tombol kiri dibaca dengan nomor yang keliru. v1.0.1 memakai modul jendela bersama `craft-bz-ui::win`, yang nomornya diuji terhadap sumber ABI OS. Hasil dengan mouse sungguhan (`virtio-tablet`) di QEMU:

| Aksi | Hasil |
|---|---|
| Klik tombol tema | lulus: isi jendela berganti tema |
| Perbesar jendela | lulus: jendela memenuhi layar dan digambar ulang |
| Tutup jendela | lulus: proses berakhir |
| `run perambanservo --selftest` | lulus: `MILESTONE: PERAMBANSERVO OK` |
