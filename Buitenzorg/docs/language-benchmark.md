# Language benchmark (`langbench`)

Buitenzorg runs programs in several languages. `langbench` runs the same four
workloads in each of them as an ordinary ring-3 process, measures them the same
way and prints one table.

| Language | Program | Built by |
|----------|---------|----------|
| C | `/disk/LBC.ELF` (`userland/c/tests/lbc.c`) | `scripts/build-c-tests.*` (zig cc -O2) |
| Zig | `/disk/LBZIG.ELF` (`userland/zig/lbzig.zig`) | `scripts/build-c-tests.*` (zig, ReleaseFast) |
| Rust | `/disk/LBRUST.ELF` (`userland/rust/lbrust.rs`) | bzimage's build.rs (no_std, opt-level 3) |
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
  mmap-arena pages the process ever had committed at once
  (`memory::take_peak`). This counts committed memory, not touched memory.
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
langbench rust zig        # only some languages (keys: c zig rust csnative csjit csinterp js python)
langbench hasil           # the last table (also /disk/LANGBENCH.TXT)
langbench daftar          # which programs this image carries
```

The self-test boot runs the quick sizes for C, Zig, Rust, C# native, C# with
the JIT, and JavaScript. Every checksum must match, which gives
`MILESTONE: LANGBENCH OK`. CI images carry no zig or bflat programs, so there
the check covers Rust, C# managed and JavaScript.

## Results

Measured on the development PC: an i7-8650U (the same CPU as the Dell Latitude
7290), with Buitenzorg's BIOS image in QEMU with **WHPX** (Hyper-V hardware
virtualisation), 2 CPUs and 2 GB. The code runs at the CPU's own speed; the table
is one run (the second after boot), and times vary by about 10-20 % between runs
(this run: 2026-12-23, after the RustCLR JIT was rewritten).

Times in milliseconds. In brackets: how many times slower than the fastest
language for that workload. Wall = spawn to exit.

| Language | fib(30) | sieve | sort | trees | total | wall | memory |
|---|---:|---:|---:|---:|---:|---:|---:|
| Zig (ReleaseFast) | 2.6 (1.2x) | **7.4** (1.0x) | **16.0** (1.0x) | 12.9 (2.1x) | **39.1** | 184 | 4.8 MiB |
| Rust (no_std, -O3) | 2.8 (1.3x) | 7.5 (1.0x) | 23.3 (1.5x) | **6.2** (1.0x) | 39.9 | **65** | **3.6 MiB** |
| C (zig cc -O2) | **2.2** (1.0x) | **7.4** (1.0x) | 19.2 (1.2x) | 14.7 (2.4x) | 43.6 | 180 | 4.8 MiB |
| C# native (bflat) | 3.2 (1.5x) | 10.6 (1.4x) | 28.1 (1.8x) | 54.2 (8.7x) | 96.3 | 138 | 11.5 MiB |
| C# RustCLR + JIT | 11.9 (5.4x) | 16.4 (2.2x) | 60.6 (3.8x) | 159 (26x) | 248 | 309 | 91.1 MiB |
| C# RustCLR, interpreter | 623 (283x) | 1175 (159x) | 3911 (244x) | 587 (95x) | 6296 | 6355 | 91.1 MiB |
| JavaScript (interpreter) | 3526 (1600x) | - | - | - | - | 3553 | 35.1 MiB |
| Python (interpreter) | 3594 (1630x) | - | - | - | - | 3627 | 35.1 MiB |

This is the second round after boot. In the first round `trees` took 342 ms for
RustCLR + JIT; the other workloads ran at about the same speed.

RustCLR + JIT over time, same machine: 5597 ms in total when only `fib`
compiled, 855 ms once unsigned arithmetic and integer arrays did, 294 ms with
`trees`, 248 ms now.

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
- **C# native (bflat/NativeAOT)** is close to them in compute-bound loops (`fib`,
  `sieve`, `sort`). It is slower in `trees`, because every object goes
  through the `bzgc.rs` collector's allocator and the collector runs.
- **C# on RustCLR** is an interpreter with a JIT tier. The JIT compiles all
  four workloads on all three architectures. They run 4-70 times faster than
  interpreted, and `fib`, `sieve` and `sort` stay within 2-6x of C. `trees` is
  26x slower than Rust: every node is an allocation in the garbage-collected
  heap, made through a call into the runtime. A method with a loop compiles on
  its first call; a loop that is already running moves to compiled code after
  1,024 turns.

  Since 2026-12-23 (Vibe_Runtime `82ea824`) the JIT takes every method except
  runtime-async ones. What it has no machine code for, such as building a string
  or calling a `List<T>`, the interpreter runs in the middle of the compiled
  method. `rustnet jit X.DLL` lists those places.

  Its footprint (~90 MB) is the runtime itself: the RustCLR host with the full
  BCL, a 16 MiB interpreter stack and the managed heap.
- **JavaScript and Python** run on the kernel's tree-walking interpreter
  (`script.rs`) inside the same host. They are the slowest. They are meant
  for UI scripts and automation, not computation.

Run `langbench` on real hardware for its own numbers. Under QEMU's TCG
emulator, everything runs 20-50 times slower and the ratios shift.
