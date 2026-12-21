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
(this run, 2026-12-21 after the RustCLR JIT fix, was about 20 % slower across
the board than the first measurement because of host load).

Times in milliseconds. In brackets: how many times slower than the fastest
language for that workload. Wall = spawn to exit.

| Language | fib(30) | sieve | sort | trees | total | wall | memory |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rust (no_std, -O3) | 3.0 (1.2x) | 8.4 (1.0x) | 26.4 (1.3x) | **7.9** (1.0x) | **45.9** | **74** | **3.6 MiB** |
| Zig (ReleaseFast) | 2.7 (1.1x) | **8.1** (1.0x) | **20.1** (1.0x) | 15.4 (1.9x) | 46.5 | 214 | 4.8 MiB |
| C (zig cc -O2) | **2.4** (1.0x) | 8.4 (1.0x) | 21.0 (1.0x) | 15.0 (1.8x) | 47.0 | 194 | 4.8 MiB |
| C# native (bflat) | 3.5 (1.4x) | 11.7 (1.4x) | 33.8 (1.6x) | 61.3 (7.7x) | 110.5 | 157 | 11.5 MiB |
| C# RustCLR + JIT | 19.1 (8x) | 26.1 (3.2x) | 82.6 (4.1x) | 727 (92x) | 855 | 926 | 90.9 MiB |
| C# RustCLR, interpreter | 674 (272x) | 1295 (159x) | 4152 (206x) | 602 (76x) | 6724 | 6789 | 90.9 MiB |
| Python (interpreter) | 3621 (1460x) | - | - | - | - | 3653 | 34.9 MiB |
| JavaScript (interpreter) | 3699 (1492x) | - | - | - | - | 3727 | 34.9 MiB |

Before the JIT fix (same machine, an earlier and less loaded run), RustCLR +
JIT took 1149 ms for `sieve` and 3832 ms for `sort` -- both interpreted -- and
5597 ms in total.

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
- **C# on RustCLR** is an interpreter with a JIT tier. The JIT compiles
  `fib`, `sieve` and `sort`, which then run 35-50 times faster than
  interpreted and within 3-8x of C. Until 2026-12-21 (Vibe_Runtime `d661e32`)
  the x86-64 backend declined `byte[]` (the sieve), the tuple swap
  `(a[i], a[j]) = (a[j], a[i])` (Roslyn emits `ldelema` + `stind`) and all
  unsigned arithmetic, so only `fib` compiled. The sort now uses `uint` like
  the C version. A method with a loop compiles on its first call, so no
  on-stack replacement is needed for these. `trees` stays interpreted: the
  backend declines methods that return an object (`Make`) and instance
  constructors.

  Its footprint (~90 MB) is the runtime itself: the RustCLR host with the full
  BCL, a 16 MiB interpreter stack and the managed heap.
- **JavaScript and Python** run on the kernel's tree-walking interpreter
  (`script.rs`) inside the same host. They are the slowest. They are meant
  for UI scripts and automation, not computation.

Run `langbench` on real hardware for its own numbers. Under QEMU's TCG
emulator, everything runs 20-50 times slower and the ratios shift.
