# Rust programs on Buitenzorg

A Rust program for Buitenzorg is an ordinary Cargo project: `no_std` with
`alloc`, and the crate **`bz`** for what the system offers. `bz pack` builds it
for x86-64, ARM64 and RISC-V and makes [one installer](packages.md) of the three.

```sh
bz new desktop-rust my-app      # a window; console-rust = a terminal program
cd my-app
bz pack .                       # -> my-app.bzpkg, all three processors
bz deploy .                     # ... or straight onto a device (`deploy on` there)
```

Needed on the PC: Rust from [rustup](https://rustup.rs). The project's
`rust-toolchain.toml` names the toolchain and its three targets
(`x86_64-unknown-none`, `aarch64-unknown-none-softfloat`,
`riscv64imac-unknown-none-elf`), so rustup fetches them on the first build.

## A program

```rust
#![no_std]
#![no_main]
extern crate alloc;

use bz::println;

bz::main!(run);

fn run() -> i32 {
    println!("Halo dari Rust, {} argumen", bz::args().len());
    0
}
```

`bz::main!` makes the entry point: it reads the arguments, calls the function and
ends the program with its result as the exit code. A panic prints its message
and ends the program with 101.

## The crate `bz`

`sdk/native/rust/bz` is one file without dependencies:

| Name | What it does |
|------|--------------|
| `print!`, `println!` | The console (Terminal, Konsol, the log). |
| `args()` | The arguments, `"quoted words"` kept whole. |
| `nanos()`, `sleep_ms(ms)` | The clock, a pause. |
| `exit(code)` | Ends the program. |
| `fs::read(name)`, `fs::write(name, data)` | Whole files, below `/disk`, `/ram`, `/usb0`, ... |
| `Window::open(title, w, h)` | A window, `None` without a desktop. |
| `window.next()` | The next `Event`: `Move`, `Leave`, `Down`, `Up`, `Wheel`, `Key`. |
| `clear`, `rect`, `line`, `ellipse`, `text`, `pixels`, `present` | Drawing; `present` shows it. |
| `syscall(nr, a0, a1, a2)` | Anything else in the [ABI](abi.md). |

The heap (`Vec`, `String`, `Box`, ...) is there without further ado. Crates from
crates.io that work with `no_std` + `alloc` work here.

The example in `sdk/templates/desktop-rust` is a window with a button that counts;
it draws only when something changed, which is what keeps the desktop smooth.

## Limits

- No `std`: no `std::fs`, `std::net`, `std::thread`. Files are in `bz::fs`; the
  rest is reachable through `syscall`.
- One thread.
- The programs are built without the floating point unit, so `f64` is slow on all
  three processors.
- `lto = true` does not work on RISC-V: the precompiled `core` uses another code
  model, and the linker refuses to mix them.

See also [C programs](c-programs.md) and [Zig programs](zig.md).

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
