# The C# compiler on the device (`csc`)

Buitenzorg compiles C# itself. `csc` is **Roslyn** — the real
`Microsoft.CodeAnalysis.CSharp` 4.12, unmodified — running as a managed app
(`/disk/MCSC.DLL`) on RustCLR. It turns `.cs` files into a .NET assembly and
can run it straight away. It also builds ordinary **`.csproj` projects** and
downloads the **NuGet packages** they use. No PC, build server or .NET SDK is
needed.

```
csc HALO.CS --run                       compile and run
csc /disk/PROYEK/KEBUN                  every .CS in the folder -> /disk/PROYEK/KEBUN/KEBUN.DLL
csc A.CS B.CS -o /disk/ALAT.DLL --lib   a library
csc X.CS -r /disk/BZUI.DLL              an extra reference
csc PROG.CS --run -- satu dua           arguments for the program
csc PROG.CS -w                          show warnings too
csc /disk/PROYEK/KEBUN --run            a folder with a .csproj: build the project and run it
csc KEBUN.csproj -c Debug               a project, in another configuration
csc --selftest                          22 checks, MILESTONE: CSC OK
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
so on. It compiles against the .NET 10 **reference assemblies**: all 167 of
them, in `/disk/ROSLYN/REFS.ZIP`. A program gets the usual ones (System.Runtime,
Console, Collections, Linq, Text.RegularExpressions, Threading,
Runtime.InteropServices) and those whose types it names, found by the index in
the zip; reading all of them for every compile would take half as long again.

At run time RustBCL supplies the implementation, as for every managed app. A
member it does not have compiles and then stops the program when it is called,
with the member's name.

A source that mentions `Buitenzorg.UI` or `Buitenzorg.` also gets
`/disk/BZUI.DLL` / `/disk/BZAPP.DLL` as references. Add more with `-r`.

## Projects

`csc PROJECT.csproj` (or a folder with one in it) reads an SDK-style project
(`<Project Sdk="Microsoft.NET.Sdk">`) the way `dotnet build` does, as far as a
program normally needs it:

- **properties**: `$(...)`, conditions, `Import`, `Directory.Build.props` and
  `.targets`, `-c` and `--property NAME=VALUE`; AssemblyName, OutputType,
  LangVersion, Nullable, ImplicitUsings, DefineConstants, NoWarn,
  TreatWarningsAsErrors, AllowUnsafeBlocks, Optimize, the assembly's version and
  description, and so on;
- **items**: Compile (every `.cs` below the project unless it says otherwise),
  EmbeddedResource, PackageReference, ProjectReference, Reference, Using, and
  Content / None that are copied;
- `Directory.Packages.props` (central package versions) and the package sources
  of `NuGet.config`.

The result goes to `bin/` beside the project: `NAME.dll`, its PDB, and the DLLs
of the packages and projects it uses. `run /disk/PROYEK/KEBUN/bin/KEBUN.dll`
starts it later without compiling. A project whose files have not changed is not
compiled again (`--rebuild` does).

`/disk` is a FAT volume, which gives short names (`rain.txt`) back in upper case. A
file that a pattern finds is therefore spelled the way the pattern is:
`<EmbeddedResource Include="data/*.txt" />` makes `KEBUN.data.rain.txt`, as on a PC.
With a pattern that has no letters (`data/**`), or a name that mixes cases
(`Rain.txt`), name the file itself or give it a `LogicalName`.

Not supported, and said so when met: other SDKs (Web, Razor), targets and tasks,
source generators and analyzers, `.resx` files, several target frameworks at once
(the first that fits is built).

## NuGet packages

```xml
<PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
```

Packages and what they depend on come from nuget.org over HTTPS, are unpacked in
`/disk/NUGET` (the same layout as `~/.nuget/packages`), and stay there: only the
first build needs the network. `--source FOLDER` or a source in `NuGet.config`
takes them from a folder or another feed. A version the project names wins;
otherwise the lowest that satisfies every package is taken. Ranges
(`[1.0,2.0)`) and floating versions (`1.2.*`) work.

Run unmodified on RustCLR, with the same output as on .NET: **Newtonsoft.Json,
Humanizer, CsvHelper, YamlDotNet, Microsoft.Extensions.DependencyInjection and
Serilog**. Others may name a library member RustBCL lacks. A package with native
code (SQLite, SkiaSharp's own binaries) cannot run; SkiaSharp and
System.Drawing.Common are provided by the system.

## In Studio

The template **"C# Dikompilasi di Perangkat"** (`cs-csc`) creates a project whose
`BUILD.TXT` says `csc`. On such a project F5 runs `csc <folder> --run` and
fills the Problems panel. **"Proyek C# dengan Paket NuGet"** (`cs-nuget`) is a
`.csproj` with a package; any folder with a `.csproj` and no BUILD.TXT is built
the same way. (Projects whose BUILD.TXT says `bz build` still go to the PC build
server.)

## Cost

Roslyn is about 9 MB of IL. RustCLR compiles its hot methods to machine code and
interprets the rest. Measured on 2026-12-24, all on one PC (i7-8650U); "first
program" is a cold compile of 30 lines, "self-test" the 22 checks with two
projects and two packages:

| Where | First program | Self-test |
|---|---|---|
| PC, .NET | 1.8 s | 2.6 s |
| PC, `rustnet run` | 14 s | 38 s |
| QEMU x86-64, WHPX (2 CPUs) | 17 s | 45 s |
| QEMU x86-64, TCG (2 CPUs) | 187 s | 526 s |
| QEMU ARM64, TCG (2 CPUs) | 194 s | 528 s |
| QEMU RISC-V, TCG (2 CPUs) | 263 s | 741 s |

Later compiles in the same process start warm: a one-class project took 1.6 s under
WHPX. The self-test ends with 470 MB of memory in use, so give the VM 2 GB of RAM.

This is why `csc --selftest` is not part of the self-test boot. It has a
boot of its own instead: a normal boot with `bz.test=csc` (QEMU:
`-fw_cfg name=opt/buitenzorg/test,string=csc`, 2 GB of RAM) starts it once
the desktop is up, and the smoke test's `[csc]` step (x86-64, both scripts,
CI included) requires `Csc: 22 checks, 0 failed` and `MILESTONE: CSC OK`.

## Files on /disk

| File | What |
|---|---|
| `MCSC.DLL` | the `csc` app (`userland/clr-apps/MCsc`) |
| `ROSLYN/MCA.DLL`, `MCACS.DLL` | Microsoft.CodeAnalysis(.CSharp) 4.12.0 |
| `ROSLYN/SRM.DLL` | System.Reflection.Metadata 9.0.0 |
| `ROSLYN/REFS.ZIP` | the 167 reference assemblies of .NET 10 (2.8 MB) and an index of their types; written by `dotnet MCsc.dll --pack-refs` |
| `NUGET/` | packages downloaded for projects |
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
- `csc --selftest` passes 8/8 on x86-64, ARM64 and RISC-V (QEMU, 2026-12-18).
