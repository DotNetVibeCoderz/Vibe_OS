# Blood programs on Buitenzorg

A **Blood** program for Buitenzorg is an ordinary Blood workspace (`package.blood`
+ `workspace.blood`) with the full Blood standard library (`std`, backed by
Buitenzorg's [POSIX / musl layer](posix.md)) and the native **`bz`** SDK package
for Buitenzorg-specific desktop windows, 2D drawing, audio, filesystem, and raw
ABI v1 syscalls. `bz pack` cross-compiles it into static non-PIE ELFs for
**x86-64** and **ARM64** and packs both into [one installer](packages.md).

```sh
bz new hero-blood my-app        # BloodHeroUI app (74 controls + 245 Lucide icons)
bz new desktop-blood my-app     # raw bz.Window app; console-blood = terminal app
cd my-app
bz pack .                       # -> my-app.bzpkg (x86_64 + aarch64)
bz deploy .                     # ... or straight onto a running device
```

## Toolchain setup (once on the PC)

Cross-compiling Blood programs works directly on Windows, Linux, and macOS
without WSL or an external Linux sysroot. Blood emits host-free LLVM IR
(`--emit ir` with `BLOOD_CPU=generic`), which Buitenzorg compiles and links
against `userland/posix` (musl + `libbz.a`) using Zig 0.13:

```sh
scripts/fetch-doom.sh           # once: zig 0.13 (Windows: .\scripts\fetch-doom.ps1)
scripts/prepare-posix.sh        # once: musl + libbz.a (Windows: .\scripts\prepare-posix.ps1)
scripts/fetch-blood.sh          # once: Blood v0.0.24 (Windows: .\scripts\fetch-blood.ps1)
```

Pinning Blood v0.0.24 keeps builds deterministic while Blood is pre-1.0. You can
override the compiler path with `$BZ_BLOOD` (or put `blood` on `PATH`).

## A console program

```blood
namespace halo

pub fn main() -> u8 {
    provide { bz.Sys } {
        let argv = bz.args()
        bz.println("Halo dari Blood, ${argv.len()} argumen")
        0
    }
}
```

Standard Blood services (`std.sys.Stdio`, `std.sys.Fs`, `std.sys.Clock`,
`std.sys.Poll`, `std.sys.Net`, `std.tasks.PoolTasks`, `std.sync.{Atomic, Mutex,
Shared, Channel}`, `std.json`) work natively on top of `userland/posix` —
including multi-threaded work, futex synchronization, and `epoll` + `eventfd`
async polling.

## A desktop window program

```blood
namespace jendela

pub fn main() -> u8 {
    provide { bz.Sys } {
        let .Some(win) = bz.Window.open("Halo Blood", 360, 220) else {
            bz.println("butuh desktop")
            return 0
        }
        while !win.is_closed() {
            while win.next() is .Some(event) {
                match event {
                    .Key { code } => if code == bz.key.ESC { return 0 },
                    .Close => return 0,
                    _ => {},
                }
            }
            win.clear(0x14201A)
            win.text(24, 24, "Halo dari Blood!", 0xE6F0E8, .Heading)
            win.present()
            bz.sleep_ms(16)
        }
        0
    }
}
```

See `sdk/templates/desktop-blood` for a complete interactive window with a
hover/press counter button that redraws only when state changes.

## The `bz` package (`sdk/native/blood/bz`)

Every `bz new *-blood` project carries a local copy of `sdk/native/blood/bz`
(`workspace.blood` lists `[".", "bz"]`), so `blood check`, `blood lint`,
`blood test`, and `bz pack .` all work standalone from any directory.

| Symbol | What it does |
|---|---|
| `bz.print`, `bz.println`, `bz.write_bytes` | Console output (`DEBUG_WRITE`). |
| `bz.read_line()`, `bz.terminal_size()` | Terminal line input and dimensions (`TTY_OP`). |
| `bz.args()` | CLI arguments (`"quoted words"` kept together). |
| `bz.nanos()`, `bz.sleep_ms(ms)`, `bz.yield_now()` | Monotonic clock, sleep, yield. |
| `bz.cpu_count()`, `bz.is_interactive()`, `bz.exit(code)` | System info and immediate exit. |
| `bz.fs.{stat, read, read_text, write, write_text, mkdir, remove, rename}` | Native VFS access (`/disk`, `/ram`, `/usb0`, ...). |
| `bz.Window.open(title, w, h)` | Opens a desktop window (`.None` without a desktop). |
| `win.next()` | Next `bz.Event`: `Move`, `Down`, `Up`, `Leave`, `Wheel`, `Resize`, `Close`, `Key`. |
| `win.{clear, rect, stroke_rect, line, ellipse, gradient_v, text, pixels, present, ctl}` | 2D drawing, ARGB blitting, window control. |
| `bz.audio.{tone, set_volume, write_stream, queued_ms, play_pcm, format}` | Kernel audio mixer playback (`AUDIO_*`). |
| `bz.syscall(nr, a0, a1, a2)` + `bz.nr.*` | Direct access to any syscall in [ABI v1](abi.md). |

All `bz` calls go through `bz.Sys` (`shareable extern service`, backed by
`userland/posix/src/bz_bridge.c` in `libbz.a`) with zero `std.Unsafe` required
in application code.

## BloodHeroUI (`sdk/native/blood/hero`)

Buitenzorg OS includes a native port of
[BloodHeroUI](https://github.com/Porabuild/BloodHeroUI) (v0.1.4, Apache-2.0)
migrated to Blood v0.0.24, backed by a built-in Buitenzorg `blood_ui_*`
`WindowHost` and software renderer in `libbz.a` (`userland/posix/src/bz_blood_ui.c`).

What works out of the box on both **x86-64** and **ARM64** (zero external GPU
drivers required):

- **74 typed UI controls** (`hero.button`, `hero.card`, `hero.tabs`, `hero.input`,
  `hero.switch`, `hero.checkbox`, `hero.radio_group`, `hero.slider`, `hero.progress_bar`,
  `hero.progress_circle`, `hero.alert`, `hero.modal`, `hero.drawer`, `hero.table`,
  `hero.select`, `hero.calendar`, `hero.color_picker`, `hero.toast_region`, …).
- **245 Lucide vector icons** (`hero.hero_icon`) rendered directly as anti-aliased
  quadratic Bézier and arc SDF strokes (`StrokeInst`).
- **7 OKLCH theme presets** (Light & Dark modes: `BloodRed`, `Default`, `Emerald`,
  `Rose`, `Amber`, `Violet`, `Cyan`) with live corner-radius and vibrant toggles.
- **TrueType typography** powered by Buitenzorg's kernel `FONT_OP` (Plus Jakarta
  Sans & JetBrains Mono) with kerning, optical cap-height alignment, and multiline
  word-wrapping.
- **Full desktop integration:** mouse hover/press/right-click/wheel/scroll,
  keyboard navigation and text entry, system clipboard (`CLIPBOARD`), resize,
  cursor shapes, and offscreen PNG screenshots (`Window.screenshot`).

![BloodHeroUI showcase running natively on Buitenzorg OS](img/blood-heroui.png)

Try the built-in showcase app on Buitenzorg OS via Start → *Multimedia* →
**BloodHeroUI** or from the terminal:

```sh
run heroui              # interactive showcase window
run heroui --selftest   # automated harness + native pixel render verification
```

Scaffold a new BloodHeroUI app with:

```sh
bz new hero-blood my-ui-app
cd my-ui-app
bz pack .
```

## Automated QEMU verification

`userland/blood` and `userland/blood-heroui` are compiled into
`kernel/target/blood/elf/<arch>/{BLOOD,LBBLOOD,HEROUI}.ELF` by
`scripts/build-blood-tests.sh` (or `scripts/build-blood-tests.ps1`), embedded on
`/disk` by `bzimage`, and executed automatically during the self-test boot on
x86-64 and ARM64:

```sh
scripts/build-blood-tests.sh        # builds BLOOD.ELF, LBBLOOD.ELF, HEROUI.ELF
```

`BLOOD.ELF` exercises console I/O, zero-RC strings/Vec/Map/Box/Bytes/JSON, clocks &
timers, multi-threaded `PoolTasks` + `Atomic`/`Mutex`/`Channel` (futex), POSIX
file I/O on `/ram` and `/disk`, `std.sys.Poll` (`epoll` + `eventfd` `Waker`),
and the native `bz` SDK (`MILESTONE: BLOOD OK`). `HEROUI.ELF` runs the
BloodHeroUI `hero.scene.Harness` interaction checks and native `blood_ui_*`
headless frame render + pixel readback (`MILESTONE: BLOODHEROUI OK`).

## Limits

- **Architectures:** Blood v0.0.24 targets `x86_64` and `aarch64` (plus `wasm32`),
  not `riscv64`. Packages built with `bz pack` carry `@x86_64/` and `@aarch64/`.
- **Host cross-compile only:** the `blood` compiler runs on the development PC
  and is not self-hosted on Buitenzorg OS.
- **Other programs:** `std.sys.command`, `run` and `spawn_io` work through
  `posix_spawn` ([POSIX programs](posix.md)) for a package with the permission
  `system`: standard error arrives with standard output, and variables reach
  only the shell. `std.sys.signals` works too.
- **Blood `pkg/ui` backend:** Buitenzorg implements Blood's `ui.WindowHost`
  (`blood_ui_*`) as a software SDF + kernel TrueType renderer in `libbz.a`;
  macOS-only extensions (vibrancy glass, SF Symbols `IconRun`, AT-SPI/VoiceOver
  a11y, system haptics) are cleanly capability-gated off.
- **Pre-alpha language:** Blood is pre-1.0; `scripts/fetch-blood.*` pins v0.0.24.

See also [POSIX programs](posix.md), [Rust programs](rust.md), [Zig programs](zig.md), and [C programs](c-programs.md).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
