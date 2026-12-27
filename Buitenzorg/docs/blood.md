# Blood programs on Buitenzorg

A **Blood** program for Buitenzorg is an ordinary Blood workspace (`package.blood`
+ `workspace.blood`) with the full Blood standard library (`std`, backed by
Buitenzorg's [POSIX / musl layer](posix.md)) and the native **`bz`** SDK package
for Buitenzorg-specific desktop windows, 2D drawing, audio, filesystem, and raw
ABI v1 syscalls. `bz pack` cross-compiles it into static non-PIE ELFs for
**x86-64** and **ARM64** and packs both into [one installer](packages.md).

```sh
bz new desktop-blood my-app     # a native window; console-blood = terminal app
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

## Automated QEMU verification

`userland/blood` is compiled into `kernel/target/blood/elf/<arch>/BLOOD.ELF` by
`scripts/build-blood-tests.sh` (or `scripts/build-blood-tests.ps1`), embedded on
`/disk` by `bzimage`, and executed automatically during the self-test boot on
x86-64 and ARM64:

```sh
scripts/build-blood-tests.sh        # builds x86_64 and aarch64 BLOOD.ELF
```

It exercises console I/O, zero-RC strings/Vec/Map/Box/Bytes/JSON, clocks &
timers, multi-threaded `PoolTasks` + `Atomic`/`Mutex`/`Channel` (futex), POSIX
file I/O on `/ram` and `/disk`, `std.sys.Poll` (`epoll` + `eventfd` `Waker`),
and the native `bz` SDK, printing `MILESTONE: BLOOD OK`.

## Limits

- **Architectures:** Blood v0.0.24 targets `x86_64` and `aarch64` (plus `wasm32`),
  not `riscv64`. Packages built with `bz pack` carry `@x86_64/` and `@aarch64/`.
- **Host cross-compile only:** the `blood` compiler runs on the development PC
  and is not self-hosted on Buitenzorg OS.
- **No `fork`/`exec`/`wait`:** `std.sys.Process` is unavailable under
  `userland/posix`; launch child apps with `bz.syscall(bz.nr.PROC_SPAWN, ...)`.
- **Blood `pkg/ui`:** Blood's upstream `pkg/ui` depends on host GPU/windowing
  backends (Cocoa/Wayland/Win32); use `bz.Window` for Buitenzorg desktop apps.
- **Pre-alpha language:** Blood is pre-1.0; `scripts/fetch-blood.*` pins v0.0.24.

See also [POSIX programs](posix.md), [Rust programs](rust.md), [Zig programs](zig.md), and [C programs](c-programs.md).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
