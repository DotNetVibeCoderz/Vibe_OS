# Language benchmark (`langbench`)

Buitenzorg runs programs in several languages. `langbench` runs the same four
workloads in each of them as an ordinary ring-3 process, measures them the same
way and prints one table.

| Language | Program | Built by |
|----------|---------|----------|
| C | `/disk/LBC.ELF` (`userland/c/tests/lbc.c`) | `scripts/build-c-tests.*` (zig cc -O2) |
| Zig | `/disk/LBZIG.ELF` (`userland/zig/lbzig.zig`) | `scripts/build-c-tests.*` (zig, ReleaseFast) |
| Rust | `/disk/LBRUST.ELF` (`userland/rust/lbrust.rs`) | bzimage's build.rs (no_std, opt-level 3) |
| Blood | `/disk/LBBLOOD.ELF` (`userland/blood-bench/src/main.blood`) | `scripts/build-blood-tests.*` (Blood v0.0.24 `--release` -> LLVM IR -> zig cc -O2; x86-64 and ARM64) |
| C# native | `/disk/LBCS.ELF` (`userland/hello-csharp/lbcs.cs`) | `scripts/build-hello-csharp*` (bflat/NativeAOT, `--Ot`; x86-64 and ARM64) |
| C# managed | `/disk/MLBENCH.DLL` (`userland/clr-apps/MLBench`) | `dotnet build`; runs on RustCLR with the JIT tier and with `--nojit` |
| JavaScript, Python | `/disk/LBJS.JS`, `/disk/LBPY.PY` (`userland/script/`) | written to /disk by the kernel; run by CLRHOST.ELF's script host |

## Workloads

Every source implements the same algorithm with the same sizes, and every
workload prints a checksum. The runner compares the checksums, so a language
cannot win by computing less.

| Workload | What it measures | Full size | Checksum |
|----------|------------------|-----------|----------|
| `fib` | recursive calls | fib(30) | 832040 |
| `sieve` | a byte array, tight loops | primes below 2,000,000 | 148933 |
| `sort` | array indexing, comparisons | heapsort of 200,000 LCG numbers | 2080514391 |
| `trees` | allocating and freeing | binary trees to depth 12 | 658095 |

The quick sizes (`langbench cepat`, and the self-test boot) are fib(18),
50,000, 5,000 and depth 6.

The script interpreter has no arrays, so JavaScript and Python run `fib` only.

## What is measured

- **Workload time.** Each program times itself with the monotonic clock
  (`CLOCK_NANOS`; the scripts use `ticks()`, in milliseconds).
- **Wall time.** The time from spawn to exit, measured by the kernel. It
  includes loading the program and starting its runtime.
- **Memory.** The peak footprint: image + stack pages, plus the most
  mmap-arena pages the process ever had at once (`memory::take_peak`). Pages
  count when they are touched. The code of the managed runtime
  (`CLRHOST.ELF`, 17 MB) is in memory **once** for all programs that run on it
  and is not in these figures.
- **Relative speed.** Each row also shows how many times slower than the
  fastest language that workload was (1.0x = fastest).

C, Zig and Rust use the same heap algorithm: power-of-two size classes with
free lists, over 4 MiB chunks reserved with `MMAP` and committed 64 KiB at a
time. The C runtime's `malloc` takes a lock (it is thread-safe), so C and Zig
pay for an atomic exchange per `malloc`/`free` where Rust's single-threaded
allocator does not. That is most of the gap in `trees`.

## Running it

```
langbench                 # full sizes, in the background; a notification when done
langbench cepat           # quick sizes
langbench rust blood zig  # only some languages (keys: c zig rust blood csnative csjit csinterp js python)
langbench hasil           # the last table (also /disk/LANGBENCH.TXT)
langbench daftar          # which programs this image carries
```

The self-test boot runs the quick sizes for C, Zig, Rust, Blood, C# native, C# with
the JIT, and JavaScript. Every checksum must match, which gives
`MILESTONE: LANGBENCH OK`. CI images carry no zig, blood or bflat programs, so there
the check covers Rust, C# managed and JavaScript.

## Results

Measured on Buitenzorg's x86-64 BIOS image in QEMU with **WHPX** (Hyper-V
hardware virtualisation), 2 CPUs and 2 GB RAM, second full round after boot
(2026-12-27, with **Blood v0.0.24** added to `langbench`). The code runs at
native CPU speed; timings vary by ~10–20 % between runs.

Times in milliseconds. In brackets: how many times slower than the fastest
language for that workload. Wall = spawn to exit.

| Language | fib(30) | sieve | sort | trees | total | wall | memory |
|---|---:|---:|---:|---:|---:|---:|---:|
| C (zig cc -O2) | **1.9** (1.0x) | **10.3** (1.0x) | **19.4** (1.0x) | 14.6 (1.7x) | **46.4** | 67 | 4.8 MiB |
| Rust (no_std, -O3) | 2.5 (1.3x) | 11.4 (1.1x) | 24.0 (1.2x) | **8.4** (1.0x) | 46.5 | **56** | 3.6 MiB |
| Zig (ReleaseFast) | 2.4 (1.2x) | **10.3** (1.0x) | 22.0 (1.1x) | 17.4 (2.0x) | 52.2 | 64 | 4.8 MiB |
| C# native (bflat) | 2.8 (1.4x) | 17.3 (1.6x) | 28.0 (1.4x) | 78.8 (9.3x) | 127.0 | 136 | 11.5 MiB |
| C# RustCLR + JIT | 13.2 (6.7x) | 17.8 (1.7x) | 62.6 (3.2x) | 72.3 (8.5x) | 166.0 | 200 | 12.2 MiB |
| **Blood (v0.0.24 -O2)** | 7.0 (3.5x) | 17.6 (1.7x) | 61.3 (3.1x) | 817.2 (96.5x) | 903.2 | 926 | **2.6 MiB** |
| C# RustCLR, interpreter | 679.9 (344.4x) | 1132.5 (109.3x) | 3685.3 (189.2x) | 530.0 (62.6x) | 6027.8 | 6066 | 9.9 MiB |
| JavaScript (interpreter) | 3515.0 (1780.6x) | - | - | - | - | 3524 | 1.8 MiB |
| Python (interpreter) | 3595.0 (1821.1x) | - | - | - | - | 3606 | 1.8 MiB |

In the first round after boot RustCLR + JIT took 378 ms of wall time instead of
192: the runtime is read from the disk then, and stays in memory for the next
program.

RustCLR + JIT over time, same machine: 5597 ms in total when only `fib`
compiled, 855 ms once unsigned arithmetic and integer arrays did, 294 ms with
`trees`, 248 ms on 2026-12-23, 161 ms now. Its memory went from 91 to 12.2 MiB:

- a page of the heap or the stack takes memory when it is first touched, not when
  it is reserved;
- the runtime's code is shared by all managed programs;
- a small object holds its fields itself, and garbage is collected when the heap
  is twice what survived the last time, not much later.

The same workloads under QEMU without acceleration, RustCLR + JIT, before and
after 2026-12-23 (before, the JIT on these machines could not allocate, so
`sieve` and `trees` were interpreted):

| | fib(30) | sieve | sort | trees |
|---|---:|---:|---:|---:|
| ARM64 | 121 -> 163 ms | 24.3 -> 0.16 s | 5.0 -> 0.36 s | 8.3 -> 1.9 s |
| RISC-V | 150 -> 181 ms | 32.8 -> 0.13 s | 7.0 -> 0.28 s | 10.9 -> 2.2 s |

`fib` got slower there, most likely because every compiled frame now carries
what a garbage collection and an exception need; the old integer-only tier left
that out.

Memory for C and Zig includes the C runtime's 1 MiB stack and the sieve's
2 MB array. Rust's footprint is smaller because it has no crt0 stack or libc
data. The first run after boot is slower; for example, C's sieve took 25.9 ms
there and 6.3 ms in the next run.

What the numbers say:

- **C, Zig and Rust are effectively tied.** All three compile through LLVM
  with the same algorithms, and the differences are within a few tens of
  percent per workload. Rust is fastest in `trees` because its allocator has
  no lock. Rust also has the smallest footprint: no 1 MiB crt0 stack and no
  libc data.
- **Blood (v0.0.24)** compiles via LLVM IR (`--release`) + `zig cc -O2` and links
  against `userland/posix` (musl) with zero-RC ownership and effect handlers.
  It achieves the **lowest peak memory of any compiled language** (**2.6 MiB**,
  even smaller than `no_std` Rust's 3.6 MiB because `LBBLOOD.ELF` is 412 KiB
  and touches only the pages it uses). On compute loops, `fib(30)` (7.0 ms) is
  nearly **2x faster than C# RustCLR + JIT**, while `sieve` (17.6 ms) and `sort`
  (61.3 ms) match or edge out RustCLR + JIT. The `trees` allocation benchmark
  (817 ms) is the clear outlier because Blood routes every `Box.new()` node
  through musl's thread-safe `mallocng` over Buitenzorg's `MMAP`/`MUNMAP`
  syscalls (unlike C/Zig/Rust which share a custom in-process power-of-two free
  list allocator).
- **C# native (bflat/NativeAOT)** is close to them in compute-bound loops (`fib`,
  `sieve`, `sort`). It is slower in `trees`, because every object goes
  through the `bzgc.rs` collector's allocator and the collector runs.
- **C# on RustCLR** is an interpreter with a JIT tier. The JIT compiles all
  four workloads on all three architectures. They run 4-70 times faster than
  interpreted, and `fib`, `sieve` and `sort` stay within 2-6x of C. `trees` is
  10x slower than Rust, and 1.4x slower than native C#: every node is an allocation in the garbage-collected
  heap, made through a call into the runtime. A method with a loop compiles on
  its first call; a loop that is already running moves to compiled code after
  1,024 turns.

  Since 2026-12-23 (Vibe_Runtime `82ea824`) the JIT takes every method except
  runtime-async ones. What it has no machine code for, such as building a string
  or calling a `List<T>`, the interpreter runs in the middle of the compiled
  method. `rustnet jit X.DLL` lists those places.

  Its footprint is the program's own: what the runtime knows about the types and
  methods in use, and the managed heap. More threads add about half a megabyte
  each.
- **JavaScript and Python** run on the kernel's tree-walking interpreter
  (`script.rs`) inside the same host. They are the slowest. They are meant
  for UI scripts and automation, not computation.

Run `langbench` on real hardware for its own numbers. Under QEMU's TCG
emulator, everything runs 20-50 times slower and the ratios shift.
