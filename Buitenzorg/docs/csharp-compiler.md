# The C# compiler on the device (`csc`)

Buitenzorg compiles C# itself. `csc` is **Roslyn** — the real
`Microsoft.CodeAnalysis.CSharp` 4.12, unmodified — running as a managed app
(`/disk/MCSC.DLL`) on RustCLR. It turns `.cs` files into a .NET assembly and
can run it straight away. No PC, build server or .NET SDK is needed.

```
csc HALO.CS --run                       compile and run
csc /disk/PROYEK/KEBUN                  every .CS in the folder -> /disk/PROYEK/KEBUN/KEBUN.DLL
csc A.CS B.CS -o /disk/ALAT.DLL --lib   a library
csc X.CS -r /disk/BZUI.DLL              an extra reference
csc PROG.CS --run -- satu dua           arguments for the program
csc PROG.CS -w                          show warnings too
csc --selftest                          8 checks, MILESTONE: CSC OK
```

The output name defaults to the first source's name (or the folder's name), cut
to eight letters, with `.DLL`, in the source's folder. A compiled program runs
like any managed app: `run /disk/PROYEK/KEBUN/KEBUN.DLL`.

Errors use the format Studio's Problems panel reads:

```
error: /disk/PROYEK/KEBUN/PROGRAM.CS baris 5: CS0103: The name 'missing' does not exist in the current context
```

## What the program can use

The full C# language of Roslyn 4.12 (`LanguageVersion.Latest`): records,
pattern matching, LINQ, lambdas, async, generics, string interpolation and
so on. It compiles against the .NET 10 **reference assemblies** listed in
`/disk/ROSLYN/REFS.TXT`:

- System.Runtime;
- System.Console;
- System.Collections;
- System.Linq;
- System.Text.RegularExpressions;
- System.Threading and System.Threading.Thread;
- System.Runtime.InteropServices.

At run time RustBCL supplies the implementation, as for every managed app.

A source that mentions `Buitenzorg.UI` or `Buitenzorg.` also gets
`/disk/BZUI.DLL` / `/disk/BZAPP.DLL` as references. Add more with `-r`.

## In Studio

The template **"C# Dikompilasi di Perangkat"** (`cs-csc`) creates a project whose
`BUILD.TXT` says `csc`. On such a project F5 runs `csc <folder> --run` and
fills the Problems panel. (Projects whose BUILD.TXT says `bz build` still go to
the PC build server.)

## Cost

Roslyn is about 9 MB of IL interpreted by RustCLR (with the x86-64 JIT for hot
methods). One small program is about 170 million IL instructions.

| Where | Time |
|---|---|
| PC, .NET | ~1.7 s |
| PC, `rustnet run` | ~13 s |
| QEMU x86-64 (TCG, 2 CPUs) | ~200 s; about 350 MB of host heap |
| QEMU ARM64 (TCG, 2 CPUs) | ~263 s |
| QEMU RISC-V (TCG, 2 CPUs) | ~322 s |

The same 170,272,207 IL instructions on all three architectures; give the VM
2 GB of RAM.

This is why `csc --selftest` is not part of the self-test boot. It has a
boot of its own instead: a normal boot with `bz.test=csc` (QEMU:
`-fw_cfg name=opt/buitenzorg/test,string=csc`, 2 GB of RAM) starts it once
the desktop is up, and the smoke test's `[csc]` step (x86-64, both scripts,
CI included) requires `Csc: 8 checks, 0 failed` and `MILESTONE: CSC OK`. A VM with
KVM/WHPX or real hardware is many times faster than TCG. Give the machine at
least 1 GB of RAM.

## Files on /disk

| File | What |
|---|---|
| `MCSC.DLL` | the `csc` app (`userland/clr-apps/MCsc`) |
| `ROSLYN/MCA.DLL`, `MCACS.DLL` | Microsoft.CodeAnalysis(.CSharp) 4.12.0 |
| `ROSLYN/SRM.DLL` | System.Reflection.Metadata 9.0.0 |
| `ROSLYN/R*.DLL`, `REFS.TXT` | reference assemblies of .NET 10 |
| `ROSLYN/LICENSE.TXT` | MIT, .NET Foundation |
| `ASMMAP.TXT` | maps the long assembly names to those 8.3 files |

`scripts/build-clr-apps.*` copies them into `userland/clr-apps/dist/ROSLYN`,
and bzimage puts that folder on every image.

## Limits

- **One thread by default.** `csc --parallel` turns on Roslyn's concurrent
  build. It used to hang on RustCLR: a loop that only waited (no `ret`, no
  allocation) never reached a GC safe point, and a `Task.Wait` loop published
  every root under the statics lock thousands of times a second while the
  worker it waited for queued on that lock. Both are fixed in the runtime. It
  stays off by default because each pool worker starts with a copy of the
  interpreter, which on the device costs more than a small compile saves.
- There are no NuGet packages and no project files: `csc` takes sources and
  DLLs.
- `csc --selftest` passes 8/8 on x86-64, ARM64 and RISC-V (QEMU, 2026-12-18).
