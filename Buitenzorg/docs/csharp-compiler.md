# The C# compiler on the device (`csc`)

Buitenzorg compiles C# itself. `csc` is **Roslyn** — the real
`Microsoft.CodeAnalysis.CSharp` 5.3, unmodified — running as a managed app
(`/disk/MCSC.DLL`) on RustCLR. It turns `.cs` files into a .NET assembly and
can run it straight away. It also builds ordinary **`.csproj` projects** --
console programs, libraries, workers and **ASP.NET Core sites** (Razor Pages,
MVC, Blazor, minimal APIs) -- with their MSBuild targets, source generators and
`.resx` files, and downloads the **NuGet packages** they use. No PC, build server or .NET SDK is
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
csc KEBUN.csproj -t Cetak               one target of the project
csc SITUS --run -- --urls http://0.0.0.0:8080   a web project: build it and serve it
csc --selftest                          30 checks, MILESTONE: CSC OK
```

The output name defaults to the first source's name (or the folder's name), cut
to eight letters, with `.DLL`, in the source's folder. A compiled program runs
like any managed app: `run /disk/PROYEK/KEBUN/KEBUN.DLL`.

Errors use the format Studio's Problems panel reads:

```
error: /disk/PROYEK/KEBUN/PROGRAM.CS baris 5: CS0103: The name 'missing' does not exist in the current context
```

## What the program can use

The full C# language of Roslyn 5.3 (C# 14) (`LanguageVersion.Latest`): records,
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

Three more libraries need no package either, because the system has them:
**`System.Drawing`** (`Bitmap`, `Graphics`, ...), **`SkiaSharp`** and **Avalonia**
(`using Avalonia...` gets the assemblies of `/disk/AVALONIA` and
`/disk/BZAVALON.DLL`; see [avalonia.md](avalonia.md)). The first two are compiled
against the API of the packages System.Drawing.Common 8.0 and SkiaSharp 3.119,
which REFS.ZIP has; a project that names a version of its own is compiled against
that one. `DrawImage` of a `Buitenzorg.App` window or a `Buitenzorg.UI` canvas shows such a
picture.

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
  of `NuGet.config`;
- **functions**: property functions (`$(Name.Replace('a','b'))`,
  `$([System.IO.Path]::Combine(...))`, `$([MSBuild]::...)`), item transforms
  (`@(Buah->'%(Identity)=%(Warna)', ' ')`), item functions, `Choose`, `ItemGroup`
  conditions with metadata.

The result goes to `bin/` beside the project: `NAME.dll`, its PDB, and the DLLs
of the packages and projects it uses. `run /disk/PROYEK/KEBUN/bin/KEBUN.dll`
starts it later without compiling. A project whose files have not changed is not
compiled again (`--rebuild` does).

`/disk` is a FAT volume, which gives short names (`rain.txt`) back in upper case. A
file that a pattern finds is therefore spelled the way the pattern is:
`<EmbeddedResource Include="data/*.txt" />` makes `KEBUN.data.rain.txt`, as on a PC.
With a pattern that has no letters (`data/**`), or a name that mixes cases
(`Rain.txt`), name the file itself or give it a `LogicalName`.

### Targets and tasks

A project's own targets, and those packages bring (`build/*.props` and
`.targets`), run in MSBuild's order: `DependsOnTargets`, `BeforeTargets`,
`AfterTargets`, conditions, `Inputs` / `Outputs`, batching (`%(...)`), `Returns`,
`CallTarget`, the `MSBuild` task. They hook on to the SDK's well-known names
(`BeforeBuild`, `CoreCompile`, `Build`, `AfterBuild`, `Clean`, `Publish`,
`CopyFilesToOutputDirectory`, ...). The SDK's own work is done by `csc` itself, not
by the SDK's target files.

Built-in tasks: Message, Warning, Error, Copy, Delete, MakeDir, RemoveDir, Touch,
Move, WriteLinesToFile, ReadLinesFromFile, CreateItem, CreateProperty,
RemoveDuplicates, FindUnderPath, ConvertToAbsolutePath, AssignTargetPath, Exec and
a few more; one it does not have stops the build and says its name. `Exec` runs a
command of the OS's shell. Tasks compiled into a DLL (`UsingTask`) are not run.

### `.resx` files

Compiled into `.resources` the way the SDK names them (`LogicalName`,
`DependentUpon`), strings, files and typed values alike. `Kata.id.resx` makes the
satellite assembly `bin/id/KEBUN.resources.dll`, which `ResourceManager` finds.

### Source generators

Generators run inside `csc`: those of packages (`analyzers/dotnet/cs`), those of a
referenced project (`OutputItemType="Analyzer"`), and .NET's own when a program
asks for them: `[GeneratedRegex]`, `[JsonSerializable]`, `[LibraryImport]`,
`[GeneratedComInterface]`, and with ASP.NET Core `[LoggerMessage]`,
`[OptionsValidator]` and validation. `AdditionalFiles`, `CompilerVisibleProperty` and
`CompilerVisibleItemMetadata` reach them. Analyzers, which only give advice, are not
run.

### Web, Razor and Worker projects

`Microsoft.NET.Sdk.Web`, `.Razor` and `.Worker` work: `.razor` and `.cshtml` files go
through the real Razor compiler, `*.razor.css` / `*.cshtml.css` are scoped and
bundled into `NAME.styles.css`, `wwwroot` is published with fingerprints and ETags for
`MapStaticAssets`, and `appsettings.json` and `launchSettings.json` count as usual.
ASP.NET Core itself (its reference assemblies and the DLLs a site runs with) comes
from nuget.org, once, like a package.

The templates `webapi`, `mvc`, `webapp` (Razor Pages), `blazor` and `worker` of
`dotnet new` build without a change, and every page of them, styles and scripts
included, is byte for byte what the site built by the .NET SDK answers, on .NET and
on RustCLR (checked on a PC, 2026-12-25). `csc FOLDER --run` serves the site
straight away.

Not there: Blazor WebAssembly, gzip/Brotli copies of the static files, HTTPS
development certificates, user secrets, and several target frameworks at once (the
first that fits is built).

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
Serilog**, and with their source generators **CommunityToolkit.Mvvm** and
**Mediator**. Others may name a library member RustBCL lacks. A package with native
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
interprets the rest. "First program" is a cold compile of 30 lines, measured on
2026-12-24 (i7-8650U); "self-test" is the 28 checks (30 now) with projects, packages,
generators, targets and a web project, measured on 2026-12-25 on the same PC (ARM64
and RISC-V while it had other work to do):

| Where | First program | Self-test |
|---|---|---|
| PC, `rustnet run` | 14 s | 48 s |
| QEMU x86-64, WHPX (2 CPUs) | 17 s | 52 s |
| QEMU ARM64, TCG (2 CPUs) | 194 s | 840 s |
| QEMU RISC-V, TCG (2 CPUs) | 263 s | 1364 s |

Later compiles in the same process start warm: a one-class project took 1.6 s under
WHPX. A web project takes about two minutes on the PC the first time, most of it
the Razor compiler and the generators being compiled themselves. The self-test ends
with 440 MB of memory in use, so give the VM 2 GB of RAM.

This is why `csc --selftest` is not part of the self-test boot. It has a
boot of its own instead: a normal boot with `bz.test=csc` (QEMU:
`-fw_cfg name=opt/buitenzorg/test,string=csc`, 2 GB of RAM) starts it once
the desktop is up, and the smoke test's `[csc]` step (x86-64, both scripts,
CI included) requires `Csc: 30 checks, 0 failed` and `MILESTONE: CSC OK`.

## Files on /disk

| File | What |
|---|---|
| `MCSC.DLL` | the `csc` app (`userland/clr-apps/MCsc`) |
| `ROSLYN/MCA.DLL`, `MCACS.DLL` | Microsoft.CodeAnalysis(.CSharp) 5.3.0 |
| `ROSLYN/SRM.DLL` | System.Reflection.Metadata 10.0.1 |
| `ROSLYN/REFS.ZIP` | the 167 reference assemblies of .NET 10, an index of their types, and in `gen/` .NET's own source generators and the Razor compiler (5.1 MB); written by `dotnet MCsc.dll --pack-refs` |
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
- `Exec` needs a program to start; what a package's targets do with `cmd` or `sh`
  scripts will not work here.
