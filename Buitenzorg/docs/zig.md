# Zig programs on Buitenzorg

Buitenzorg runs native programs written in **Zig** next to C, Rust and C#.
A Zig program is an ordinary static ring-3 ELF on all three architectures
(x86-64, ARM64, RISC-V). It links against the C runtime in `userland/c`:
crt0 sets up the stack and arguments, then calls the program's exported
`main`, so the program gets the same heap, `exit` and POSIX layer as a C
program.

## A project of your own

`bz new desktop-zig my-app` (a window) or `console-zig` (a terminal program) makes a
project; `bz pack my-app` builds it for all three processors and makes
[one installer](packages.md) of them, `my-app.bzpkg`. There the module is imported
as `@import("bz")`. It has a window too: `bz.Window.open(title, w, h)`, its
`next()` for events, and `clear` / `rect` / `text` / `present`.

The rest of this page is about the programs that live in the source tree.

## Toolchain

The Zig compiler is the one the C runtime already uses: **zig 0.13**,
downloaded and SHA-256 pinned by `scripts/fetch-doom.*` into
`kernel/target/doom/zig`. It is not committed.

```sh
scripts/fetch-doom.sh                  # once: zig, doomgeneric, Freedoom
scripts/build-c-tests.sh [x86_64|aarch64|riscv64|all]
```

`build-c-tests` builds every `userland/c/tests/*.c` with `zig cc`, then every
`userland/zig/*.zig` except the `bz.zig` module with:

```sh
zig build-exe PROGRAM.zig -target <arch>-freestanding-none -O ReleaseFast \
    -fsingle-threaded -fno-PIE --script userland/c/user.ld rt_crt0.o rt_libc.o ...
```

The result is `kernel/target/c/<arch>/PROGRAM.ELF`. bzimage puts it on
`/disk` of the image for that architecture, where `run /disk/PROGRAM.ELF`
starts it.

## The `bz.zig` module

`userland/zig/bz.zig` is the only OS-specific code a Zig program needs:

| Name | What it does |
|------|--------------|
| `bz.syscall(nr, a0, a1, a2)` | A raw system call (kernel/abi numbers). |
| `bz.write(s)`, `bz.print(fmt, args)` | Console output (`DEBUG_WRITE`), with `std.fmt`. |
| `bz.readLine(&buf)` | The next line typed in the terminal or fed by a pipe; `null` at the end (`Ctrl+D`). |
| `bz.terminalSize()` | `cols` and `rows` of the terminal, `null` without one. |
| `bz.nanos()` | The monotonic clock (`CLOCK_NANOS`). |
| `bz.exit(code)` | Ends the program. |
| `bz.allocator` | A `std.mem.Allocator` over the C runtime's `malloc`/`free`. |
| `bz.panic` | The panic handler: prints the message and exits with 134. |

The system call is a small assembly function with the C calling convention.
That convention makes every register the kernel may change caller-saved: on
x86-64 that is rcx, r11, r8-r10 and the argument registers. The compiler
therefore never keeps a value in one across a call. CLAUDE.md describes the
bug this avoids.

Everything in `std` that needs no operating system works on top of
`bz.allocator`: `fmt`, `mem`, `sort`, `hash`, `ArrayList`, `HashMap` and so
on. Things that need an OS (`std.fs`, `std.os`, `std.Thread`, `std.net`) do
not work. Use the C runtime instead: declare its functions `extern` (for
example `fopen`, `pthread_create`, `socket`), or call `bz.syscall` directly.

## A minimal program

```zig
const std = @import("std");
const bz = @import("bz.zig");

pub const panic = bz.panic;

export fn main(argc: c_int, argv: [*]const [*:0]const u8) c_int {
    _ = argv;
    var list = std.ArrayList(u32).init(bz.allocator);
    defer list.deinit();
    for (0..10) |i| list.append(@intCast(i * i)) catch return 1;
    bz.print("halo dari Zig: {d} argumen, kuadrat {any}\n", .{ argc, list.items });
    return 0;
}
```

Save it as `userland/zig/halo.zig` and run `scripts/build-c-tests.sh`. On the
device, `run /disk/HALO.ELF` starts it.

## Example: the language benchmark

`userland/zig/lbzig.zig` is the Zig version of the language benchmark. It
uses `bz.allocator` with `create`/`destroy` for the trees and `alloc`/`free`
for the arrays. See [language-benchmark.md](language-benchmark.md).

## Limits

- Programs are single-threaded (`-fsingle-threaded`). Threads are possible
  through the C runtime's pthreads, but `std.Thread` is not.
- There is no `std.os` / `std.fs` backend for Buitenzorg. File I/O goes
  through the C runtime (`fopen`/`fread`) or `bz.syscall` with `FS_READ` /
  `FS_WRITE`.
- `bz.allocator` refuses alignments above 16 bytes, which is malloc's
  alignment.
- CI does not fetch zig, so CI images carry no Zig or C programs. Their
  self-test skips them.
