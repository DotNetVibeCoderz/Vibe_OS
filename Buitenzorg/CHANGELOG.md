# Changelog — Buitenzorg OS

Release history by version codename (following plant growth stages, an homage to
the Bogor Botanical Gardens). Every milestone is verified automatically in QEMU
on 4 media (IDE/AHCI/NVMe/USB) via the `MILESTONE: … OK` markers the smoke test
checks.

The format loosely follows [Keep a Changelog](https://keepachangelog.com);
versioning follows the codenames in [PLAN.md](PLAN.md). Full technical detail is
in [Progress.md](Progress.md) and [requirements.md](requirements.md) §17.

---

## [Unreleased]

### Ported programs start other programs, and `curl` (2026-12-31)

- **Programs written for Linux can run commands:** `posix_spawn`, `popen`, `system`, `waitpid` and `kill` work in the ported C library. Input and output flow while the command runs, its exit code comes back, and ending it ends all it started. Each command has a shell of its own, so its folder and variables disturb nobody ([guide](docs/posix.md)).
- **New for apps:** `TTY_OP` `COMMAND`, `OUTPUT` and `INPUT` run a command or a script without a screen (permission `system`), and `PROC_ARGS` hands over the words the shell split a line into, so `curl -H "A: b"` keeps them whole.
- **So can .NET apps:** `System.Diagnostics.Process` starts commands and programs, talks to them, waits for them and ends them; `UseShellExecute` opens a web address or a document in the app for it ([guide](docs/managed-apps.md)).
- **Programs start in the folder you are in:** `cd /disk/PROJECT`, then `ocb` or a .NET console app works on that folder. They used to begin in `/disk`.
- **Signals:** `signalfd`, `sigprocmask`, `sigpending` and `sigtimedwait`; programs hear of Ctrl+C, of a closing terminal and its new size, and of the end of a child. `kill` no longer ends the program that calls it for another one.
- **`csc` needs no package for windows and pictures:** a program that uses Avalonia, SkiaSharp or System.Drawing compiles on the device as it is; the system has all three ([guide](docs/csharp-compiler.md)).
- **Blazor Server pages react to clicks:** their connection (WebSocket with compression) works in ASP.NET Core sites that run on the device, and Peramban has **`WebSocket`** for the pages that need it ([guide](docs/browser.md)).
- **Programs may use the memory the device has.** One program could hold 1 GB at most, a .NET one 768 MB; now 128 GB of addresses on all three architectures, and pages still get memory only when they are touched ([ABI](docs/abi.md)).
- **.NET apps load native libraries built with a stack protector,** like the SQLite one of `Microsoft.Data.Sqlite` ([guide](docs/managed-apps.md)).
- **A server on `127.0.0.1` or `localhost` takes connections from this device only.** Until now it answered the whole network. `netstat` shows which one is which, and servers learn who is connected (`TCP_OP` `PEER`), in C and in .NET.
- **`curl`** is a command now (HTTP, HTTPS, WebSocket), made from the sources Peramban uses. Ported programs find Mozilla's root certificates where Linux has them, so HTTPS works in them without settings.
- **`open`** (also `xdg-open`) shows a web address, a folder or a file in the app for it, and starts a program that goes on by itself ([guide](docs/shell.md)).
- **The shell does what scripts and coding agents expect:** `sed`, `awk`, `diff`, `cut`, `tr`, `printf`, `date`, `xargs`, `stat`, `cmp`, `mktemp`, `base64`, `sha256sum`, `pkill` and `pgrep` are new, `grep` searches folders and for regular expressions, and `rm -rf`, `mkdir -p`, `cp -r`, `ls -la`, `head -5`, `sh -c`, `command -v`, `2>` and `/dev/null` work ([guide](docs/shell.md)).
- **Scripts in the shell read like `bash`:** a loop or an `if` may stand anywhere in a line, with pipes and redirections of its own (`cd src && for f in *.cs; do ...; done | sort`, `... | while read -r line; do ...; done`, `{ ...; } > FILE`, `( cd x; ... )`), strings and commands go over several lines, and there are `read`, `until`, `break`, `continue`, `for ((...))`, `[[ ]]`, `set -e`, `timeout`, `${X%.md}` and its sisters, `{a,b}`, `[a-z]` and `*` in the middle of a path ([guide](docs/shell.md)). `mv` replaces a file that is there, `wc` names its files, and a variable for one command (`X=1 cmd`) works. Errors go their own way (`2>`, `>&2`, `2>&1`) and stay out of `$(...)` and pipes, and `( ... ) &` runs beside the shell.
- **Double clicks count by when they were made,** not by when a busy app got to them (`WIN_CTL` `EVENT_AGE`): in Buitenzorg.UI, Peramban and ported programs.
- **Ported programs find commands along `PATH`:** `/bin/NAME` exists for every command and installed app, so a program that looks for another one before it starts it finds it ([guide](docs/posix.md)).
- **Fixed:** a ported program with several threads could crash when it closed an `epoll` or a pipe that another thread was still looking at.
- **Fixed:** a line a ported program printed could reach a pipe in two parts, the text and then its end (`writev` was not one piece).
- **Sites that change pages by themselves work in Peramban:** the address bar follows `history.pushState`, and Back and Forward go through the steps of such a page without loading it again. That is how Blazor, React and Vue sites move between pages ([guide](docs/browser.md)).
- **Peramban draws app pages better:** several gradients in one background, columns that stay as wide as their box, grid rows that scroll inside instead of growing, text areas as high as their lines; and a click next to a scrolled list hits what is under the pointer.
- **Programs that wait go before programs that compute.** A server, a window or a shell that was asleep gets a processor at once when it has something to do, for as long as it slept and 5 ms at most; a program that computes keeps its share. A .NET web server used to take many seconds for a page while something compiled next to it.
- **.NET servers leave the processor alone while they wait:** their main thread asked again and again whether the program had ended, and took most of a core for that. They sleep until the network has something for them (`TCP_OP` `WAIT`), and read the clock and their thread's number without asking the kernel.
- **`prof` shows what a program asks the system for:** each system call with its count and time, and the files and folders named most often. `--clrmap` gives it, and crash reports, the names of a .NET program's compiled methods ([guide](docs/debugging.md)).
- **Programs start by a path from your folder:** `run bin/APP.dll`, `../TOOL.ELF` and `bin/APP.dll` alone work, as in other shells. `csc PROJECT --run -- --selftest` hands the option to the program.
- **Pictures within a page follow its style sheet:** `fill`, `stroke`, dashes, line caps, opacity and `var()` in inline SVG, from rules as well as attributes, so icons and charts have the page's colours. A part of a width (`width: 100%`, margins, `max-width`) in a grid is of the cell, not of the whole grid, and a cell with an `aspect-ratio` keeps it.
- **Peramban's own styles are those of the HTML standard** for headings, lists, quotations, tables of terms and form fields, so pages that build on them have the spacing they expect. `scrollIntoView` and `focus()` also scroll the boxes around an element, not only the page.
- **Peramban breaks words that are too long for their box** (`overflow-wrap`, `word-break`), and keeps the place of a scrolled box when the page around it changes.
- **A server on `localhost` can take both of its addresses** (127.0.0.1 and ::1) on one port, as Kestrel does.
- **.NET programs can use `Vector<T>`,** and folder searches keep to their `EnumerationOptions`.
- **`/ram` is as large as programs need:** up to an eighth of the memory instead of 2 MiB, taken as files fill it and given back when they are deleted. Ported programs have it as `/tmp`.
- **Fixed: network connections that never ended.** A connection whose program had ended could stay open for good and keep its memory, when data was still unread, when the server had never accepted it, or when the other side stayed silent. And a sender that had been told "no room" asks again, so a transfer no longer stops when the answer gets lost.
- **Fixed: the whole system could stop when many windows were open.** The kernel's own memory had a fixed size (72 MiB on most screens), and the windows of a few maximised programs filled it. It grows now, up to half of the RAM, and a window that gets no more memory keeps its size.
- **Fixed: a program could miss a datagram sent on the device itself** when it came while another one was being delivered, on PCs with several processors.
- **Fixed: the whole system could stop on a key press.** The keyboard's queue grew while another program was asking for memory; it has a fixed size now.
- **`2> FILE` keeps a program's errors apart** from its output, for .NET and ported programs, and always makes the file. **`/tmp`** is `/ram` for every command and program, not only for ported ones ([guide](docs/shell.md)).
- **Files are found faster in large folders:** a name is compared where it lies on the disk, without a list of the whole folder first.
- **Pages in Peramban follow the window's size:** `@media` rules are looked at again when a window grows or shrinks.
- **Fixed:** `File.Exists` and `Directory.Exists` of .NET programs did not find a path relative to the current folder.
- Ported programs find the system's **fonts** where Linux has them, in `/usr/share/fonts`.
- **Faster in a virtual machine:** a processor used to ask its number of the interrupt controller, which leaves the machine each time, and start options and the clock were read from the emulated hardware again and again. Together that took half the time of a busy system; `csc` now needs about a third of the time it did with another program running beside it. Short waits also set fewer timers, a few instead of some 500 a second while nothing happens.
- **Links within headings and paragraphs reach a page's scripts in Peramban** as what they are, so Blazor and other single-page sites change pages without loading again. **`<base href="/">`** is followed, a colour no longer goes dark on its way to transparent, `♡` and its sisters are drawn, and Reload tries a page that did not come again.
- **Fixed:** Avalonia's text boxes kept their placeholder behind what was typed (`ReadOnlyCollection<T>` copied an array instead of showing it).
- **The Terminal has the signs text interfaces use** and its fonts lack: turning stars, player triangles, boxes, half circles, corners.
- **`ls /`** lists the disks (`disk`, `ram`, ...), and `find /` searches them.
- **Text interfaces draw correctly:** a line feed keeps its column for programs that ask for it (raw mode).
- **Fixed:** a program between two pipes (`a | program | b`) could leave the shell waiting until the next key; `cd` accepted folders that are not there, and refused `/`; `exit 3` in a script now sets `$?` to 3, an unknown command to 127.
- **Fixed:** a program opened with `open` begins in its own folder, so a site finds its `wwwroot`.
- **Fixed:** DOOM could end with an error when it was started with `-playdemo` (it read the demo's name after that was gone).
- **Fixed: the root folder of `/disk` was nearly full.** On the PC images it had room for a dozen more files, whatever space was free; now for some 270 on the BIOS image and 1,800 on the UEFI one.

### Packages of up to 64 MiB really install (2026-12-30)

- **Large packages no longer stop the system.** The limit was 64 MiB on paper, but a package was held in the kernel's 72 MiB heap, twice while downloading: one of 38 MiB ended in a kernel panic. Packages are now downloaded, checked, installed and kept for `bz rollback` a piece of 1 MiB at a time ([guide](docs/packages.md#format-version-1)).
- **Large programs start the same way**: one above 4 MiB is loaded from the disk piece by piece instead of being read into the heap first.
- **More room on the PC images:** `/disk` of the UEFI and BIOS images has at least 128 MiB free (about 41 MiB before), enough for a package of the largest size: its archive, kept for `bz rollback`, and its files.
- **As safe as before:** every hash and the Ed25519 signature are still checked before anything is written, and each file is checked again as it is written. A damaged program file with impossible headers is refused instead of ending in a kernel panic.

### No more gaps in the sound on AC'97 (2026-12-30)

- **A program that is a moment late with its sound no longer causes a gap.** On AC'97 cards (QEMU, VirtualBox, old PCs) the ring was topped up with silence as soon as a program's queue was empty, although up to 680 ms of sound were still waiting to be played; a film played in an emulator had 19 gaps in 24 seconds, now none.
- **Sound starts without a hiccup:** the first piece a program wrote was followed by more than half a second of silence.

### Peramban: a native web browser (2026-12-26)

- **Peramban is a real browser now**: one native program of 7-8 MB for x86-64, ARM64 and RISC-V, with HTML 5, CSS (flexbox, grid, variables, animations, web fonts), JavaScript (ES2023), canvas, SVG, forms, cookies, site storage and custom elements ([guide](docs/browser.md)). Wikipedia, GitHub, MDN, Reddit, detik, Kompas, BMKG, Tokopedia and many others work; sites built on video or WebAssembly, such as YouTube, do not.
- **Everyday things:** tabs that come back after a restart, address bar with suggestions and search, bookmarks, history, downloads, find in page, zoom, full screen, a page's source, a script console with file and line of each error, settings, certificate details, light and dark after the desktop's theme.
- **Scripts of the world:** Sundanese, Javanese, Balinese, Arabic, Hebrew, Devanagari, Thai, Chinese, Japanese and Korean, with right-to-left pages.
- **Mouse, keyboard, touch pad and fingers**: smooth scrolling, a pinch zooms, a long touch opens the menu.
- **Web apps** (`.bzpkg` of kind `pages`) run in windows of their own with their own data; the templates `web-app` and `notes-web` are new.
- It is built from **NetSurf** (GPL 2) with QuickJS-ng, curl and Mbed TLS, a patch of ours and a window of ours. The old managed browser stays as `mweb` for images without it.
- **C programs written for Linux** can be ported: the C library **musl** runs on Buitenzorg's system calls, with threads, sockets, `poll`, `mmap` and DNS ([guide](docs/posix.md)).
- **TCP is faster** over the internet: a window of 192 KiB with scaling, and segments that arrive out of order are kept.
- **The pointer has shapes**: a hand over links, a bar over text, arrows on edges and splitters, and more; programs set them with `Cursor` (Buitenzorg.UI) or `WIN_CTL CURSOR`.
- **New for programs:** `THREAD_TLS`, `WIN_CTL CURSOR` and `TITLE`; ABI count 88.

### A real terminal, touch pad gestures, mouse events (2026-12-26)

- **The Terminal is a terminal emulator now**, in the class of Windows Terminal: 24-bit colours, text styles, colour emoji, box drawing without gaps, links, full-screen programs, mouse reports, Sixel pictures. **Spectre.Console, PrettyConsole and RazorConsole run unmodified**, menus and live displays included; the three packages *Etalase Spectre*, *Etalase Pretty* and *Etalase Razor* in Pasar show it, and `bz new terminal-csharp` starts one of your own ([guide](docs/terminal.md)).
- **Resizing lays the text out again**, the history too, and the text fills the window. Every window can be resized by dragging its edges and corners.
- **16 colour schemes** (`terminal tema`), your own by changing single colours, and Windows Terminal's schemes by `terminal impor`; letter size, line height, padding, cursor and a see-through background. Konsol has a panel for all of it.
- **Konsol shows the same terminals**, so interactive programs work there; other apps can have one with `TerminalView`.
- **Programs read what is typed**: `Console.ReadLine` / `ReadKey`, `stdin` and `termios` in C, `bz.readLine` in Zig. Before, only windowed programs could. Pipes and `<` feed programs as well.
- **`Ctrl+C` ends a program and the loop it runs in**; `Ctrl+Z`, `jobs`, `fg` for the background; `sleep 5` waits (alone it still puts the computer to sleep).
- **Copy and paste everywhere:** right click in the terminal and in text boxes, `Ctrl+Insert` / `Shift+Insert` / `Shift+Delete` beside `Ctrl+C` / `V` / `X`, undo and redo in text boxes, and files in Berkas.
- **Precision touch pads** (HID over I2C, Intel laptops): two fingers scroll by pixels, a pinch zooms, two-finger tap = right click, three fingers change the workspace; choices in Pengaturan > Perangkat. **Untested on hardware**: QEMU has no such device.
- **Buitenzorg.UI has the usual mouse events**: `MouseDown`, `MouseUp`, `MouseMove`, `MouseClick`, `MouseDoubleClick` for all three buttons, `Tapped`, `RightTapped`, `SizeChanged`, `ScrollGesture`, `ZoomRequested`, window `Activated` / `Deactivated` ([list](docs/managed-apps.md#events)). The gallery's page *Penunjuk* shows them live.
- **Title bar buttons show the window's state**: a maximized window has the restore icon.
- **New for programs:** `TTY_OP`, terminal drawing (`draw_op` 15), more window events; ABI count 87.
- **Smooth corners and circles** in every app and the desktop: rounded boxes, their outlines (which had gaps) and ellipses are anti-aliased.
- **Fixed: a strip of an older picture** could stay on the screen beside the pointer when a program drew at the moment the pointer moved.
- **Fixed:** `NAME=$(command)` in the shell kept only the first word; `NAME.SH` packages start with `run NAME`.
- `gfx3d` and `mtaman --ukur` say which GPU calls were refused.
- `CONFORM.DLL` has 2627 checks.
- Not there: a terminal of this kind over SSH, reading from the terminal in native C# (bflat), right-to-left text.

### Installers for every language (2026-12-25)

- **An app is one file: open `NAME.bzpkg` in Berkas and press *Pasang*.** The new app *Pemasang* shows what is in the package, who made it, whether it is signed, which permissions it asks for and what it needs, then installs it and opens it ([guide](docs/packages.md)).
- **The same installer for .NET, JavaScript, TypeScript, Python, web pages, C, Zig and Rust.** Compiled programs travel for x86-64, ARM64 and RISC-V in one file, and the device takes its own; a package without a program for it is refused with the reason.
- **Make one from anywhere:** `bz pack FOLDER` finds out what the project is and builds it; VS Code (*Make Installer*, *Install Package on Device*, *Uninstall*, *Inspect*), Magic App Generator (Ctrl+Shift+B, `--pack DIR --install`, or ask Jack) and Studio on the device (F8). All of them share one packer.
- **Templates for C, Zig and Rust**, console and desktop: `bz new desktop-rust my-app` ([Rust guide](docs/rust.md)). Desktop ones have a small window library (`bz_window.h`, `bz.zig`, the crate `bz`).
- **Installed apps have a place:** the category *Terpasang* in the Start menu, search, and the phone's app list, with the package's own icon or its first letter. Console programs open in Konsol.
- **Uninstall** with a right click in the Start menu, in Pemasang, in Pengaturan > Aplikasi, in Pasar, or with `bz remove NAME`. Data the app saved is kept unless you say otherwise.
- Packages may hold 1024 files (was 64) and a picture; paths with spaces reach managed programs whole.
- **Fixed: Peramban wrote text over itself** after every `</b>`, `</a>` or `</code>`: the line started over.
- **A double click opens a file or a folder in Berkas** (`DataGrid.ItemActivated` for other programs); before, only Enter, the play button and the right-click menu did.
- `Shell.IsAvailable` no longer needs the permission `system`.

### Databases, native NuGet packages, less memory (2026-12-25)

- **Database clients from NuGet run unmodified:** SQLite (Microsoft.Data.Sqlite, EF Core), PostgreSQL (Npgsql), MySQL / MariaDB (MySqlConnector) and LiteDB ([what is checked where](docs/managed-apps.md#databases)).
- **NuGet packages that bring a native Linux library** work: SQLite, LibGit2Sharp and libsodium are checked on the device. Libraries that need the C++ runtime are refused, and so are x86-64 ones with a stack protector ([limits](docs/managed-apps.md#nuget-packages-with-native-libraries)).
- **`System.Net.Http` and TLS** are there for managed programs: `HttpClient` with HTTPS and HTTP/2, `SslStream`.
- **A managed program needs far less memory:** the C# benchmark went from 91 to 12.2 MiB, about what native C# takes (11.5 MiB). Memory gets a frame when it is first touched, all managed programs share one copy of the runtime (17 MB, counted once), and RustCLR's heap was rebuilt. The benchmark's time went from 248 to 161 ms ([figures](docs/language-benchmark.md)).
- **Threads of a managed program** cost about 0.5 MB each instead of 9, and start much faster: 400 of them took 3.7 s on the device and take 0.4 (RustCLR `72af7fc`).
- **`csc` needs a third less memory** (650 -> 440 MB for its self-test): copying an array no longer goes through 24 bytes an element (RustCLR `b8f9c34`). With the changes above it had begun to run out of memory on projects with packages.
- **Disks are faster:** IDE disks move data by DMA, writes go many sectors at a time, and the last sectors read stay in memory. The drive is flushed only where the journal's order matters; a power cut at any write is simulated on the PC (`fshost power-cut`).
- **New for programs:** writing inside a file (`FS_WRITE_AT`), cutting it to a size (`TRUNCATE`) and memory committed on touch (`LAZY`), see [abi.md](docs/abi.md). ABI count 86.
- **Crash reports** name the library a program stopped in.
- **Fixed: a program larger than 16 MB damaged the kernel's page tables** on PCs started from the BIOS image; the system stopped some time after the program had ended.
- **Fixed:** a page table could be used by a second CPU before it was cleared.
- **Fixed:** hundreds of folders inside each other overflowed a kernel stack when they were measured, copied or deleted; a package could stop the system that way.
- **Fixed: a disk that needs several seconds for one write** (the first flush of an emulated disk, a real one under load) was taken for broken on virtio, AHCI and NVMe. They have 30 seconds now, as IDE had; after that the disk takes no more requests, instead of mixing up its answers.
- `CONFORM.DLL` has 2617 checks.
- Not there: SQL Server's client is untested; two programs writing the same SQLite file at once are not protected from each other; the network is not available to native libraries.

### Web projects, source generators and MSBuild targets on the device (2026-12-25)

- **`csc` builds ASP.NET Core sites**: `Microsoft.NET.Sdk.Web`, `.Razor` and `.Worker`, with the real Razor compiler, scoped CSS, static assets and `appsettings.json`. The `dotnet new` templates `webapi`, `mvc`, `webapp`, `blazor` and `worker` build unchanged, and their pages are byte for byte those of the .NET SDK (checked on a PC). `csc FOLDER --run` serves the site ([guide](docs/csharp-compiler.md#web-razor-and-worker-projects)).
- **Source generators** run: those of packages and referenced projects, and .NET's own (`[GeneratedRegex]`, `[JsonSerializable]`, `[LibraryImport]`, `[LoggerMessage]`). CommunityToolkit.Mvvm and Mediator work unmodified.
- **`.resx` files** become resources and satellite assemblies.
- **MSBuild targets** of a project and of its packages run, with the built-in tasks, property and item functions, `Inputs` / `Outputs` and batching.
- Roslyn 5.3 (C# 14); `csc --selftest` has 28 checks, `CONFORM.DLL` 2452 (RustCLR `0efff5e`).
- Not there: Blazor WebAssembly, gzip/Brotli copies of static files, HTTPS development certificates, user secrets, build tasks that come as a DLL.

### Buitenzorg.UI: long lists, templates by type, the right button (2026-12-24)

- **Long lists cost only what is on screen.** `ListBox`, `ItemsControl` and `DataGrid` make controls for the rows in view: 100,000 rows need about 20. Rows may differ in height ([guide](docs/managed-apps.md#long-lists-templates-by-type-the-right-button)).
- **Data templates by type**, for one control or a whole program, in C# and in XAML (`<DataTemplate DataType="...">`).
- **The right mouse button reaches programs.** A right click, a long press or the menu key opens a control's `ContextFlyout` at the pointer. Avalonia programs get Avalonia's own context menus. Programs that open their windows themselves ask with `WIN_CTL BUTTONS` and get `BUTTON_DOWN` / `BUTTON_UP` ([abi.md](docs/abi.md)); the others work as before.
- PageUp, PageDown, Home and End in lists and grids. The gallery (`mgallery`) has a page *Daftar panjang* that shows all of this.

### More of .NET in managed apps (2026-12-24)

- **`System.Xml`, `System.Data`, `System.Text.Json`, PLINQ, Dataflow and Pipelines** work in every managed app, and in programs `csc` builds on the device. They are .NET's own libraries (MIT), packed in `/disk/DOTNET/LIBRARY.PAK` and read only by programs that use them.
- **`dynamic`**, generic math (`INumber<T>`), more of `Encoding`, and LINQ that is evaluated lazily, as on .NET (RustCLR `d2194b5`). `CONFORM.DLL` has 2449 checks.
- Large managed programs need about 40 % less memory, and a program whose pool threads all wait no longer stops for good.
- **SkiaSharp draws with the GPU** where Buitenzorg drives one: `GRContext.CreateGl()` and `SKSurface.Create(context, ...)` ([guide](docs/graphics-2d.md#drawing-with-the-gpu-skiasharp)). Taman Main uses it. Tested on QEMU's virtual GPU only, where it is no faster than the CPU.
- Pictures drawn left of or above a bitmap's edge no longer show a column too many.
- **Fixed:** a program that used a `HashSet<T>` as an `ICollection<T>` and later as an `ISet<T>` stopped with a stack error. `csc` did so on larger sources with lambdas.
- **Fixed: `/disk` was nearly full on the BIOS and UEFI images** (1 MB free). They now have about 35 MB free, like the others.
- Still not there: WPF, Windows Forms and the rest of Windows ([what is](docs/managed-apps.md#how-much-of-net-is-there)).

### Containers (2026-12-24)

- **`wadah` runs programs in a copy of the system of their own** ([guide](docs/containers.md)). They see the system's programs and libraries, but not your files, accounts, keys, other apps' data, other disks or running programs. What they write or delete stays in the container: `wadah isi` lists it, `wadah ambil` copies a file out, `wadah hapus` removes everything. `wadah coba PROGRAM` is a container for one run.
- **Limits:** no network by default, all of it, or only the hosts you name; memory, CPU share, number of programs, bytes written. A container can be frozen and resumed.
- Not Docker images, and not a kernel of its own.

### Pasar, a store for apps, themes, wallpapers and models (2026-12-24)

- **Pasar** (`mpasar`): browse, install, update and remove apps, games, themes, wallpapers and language models, with size, author, licence and permissions in plain words ([guide](docs/packages.md)). The Terminal has the same as `bz market`, `bz install`, `bz apply`.
- **The project's own repository** is `marketplace/` in this source tree: `bz repo resmi`, then `bz update`. It starts with a game (Congklak), a focus timer (Fokus), two themes, two wallpapers and a 42M-parameter story model.
- **Signed indexes:** a device remembers a repository's key and refuses an index that is not signed by it. The index covers every package, icon and model by SHA-256.
- **Publishing over the network:** `bz publish PACKAGE --to URL`; `bz repo serve` takes signed packages with `--open` or `--accept KEYS`. A name belongs to the key that published it first.

### C# projects and NuGet packages on the device (2026-12-23)

- **`csc` builds `.csproj` projects and downloads their NuGet packages**: properties and conditions, `Directory.Build.props`, central package versions, project references, embedded files; packages come from nuget.org once and stay in `/disk/NUGET`. The result in `bin/` runs with `run FOLDER/bin/NAME.dll` ([guide](docs/csharp-compiler.md)). No source generators, `.resx`, Web SDK or MSBuild targets.
- **Six popular packages run unmodified:** Newtonsoft.Json, Humanizer, CsvHelper, YamlDotNet, Microsoft.Extensions.DependencyInjection and Serilog, with the output they have on .NET.
- **RustCLR** gained what they needed: expression trees (`System.Linq.Expressions`), members of framework types through reflection, `SortedDictionary`, `SortedSet`, `LinkedList`, `PriorityQueue`, `BitArray`, `BigInteger`, `Encoder`/`Decoder`, `Convert.ChangeType` and more.
- **Fixed in RustCLR:** every `DynamicMethod` and built type took 8 MB for each thread; `out char` of U+FFFF was read as -1, which corrupted string literals compiled on the device; an enum without `[Flags]` was written as a combination.
- All 167 reference assemblies of .NET 10 are on the image, in one 2.8 MB file. There were eight.
- **Studio:** template "Proyek C# dengan Paket NuGet"; F5 on a file of any `.csproj` folder builds it on the device.

### Asynchronous I/O for programs, `DebuggerDisplay` and vector PDF (2026-12-23)

- **`AIO_OP` (system call 84):** a program puts file, network and waiting calls into a ring in its own memory, goes on working, and picks up the results from a second ring (io_uring-style). Each request passes the checks of the call itself: permissions, sandbox, pointers. C has `bz_aio.h`, native C# has `BzFileAsync`, whose `await` lets the program do other work while the disk is read. Guide: `docs/async-io.md`.
- **RustCLR:** `File.ReadAllBytesAsync`, `WriteAllTextAsync`, `ReadLinesAsync` and the rest of `File`'s Async members, also `ReadLines`, `AppendAllLines` and `AppendAllBytes` (Vibe_Runtime `17c82fc`, clrhost pin bumped).
- **The debugger shows a type as its `[DebuggerDisplay]` says**, and leaves out members marked `[DebuggerBrowsable(Never)]`.
- **Fixed in the debugger:** an object of a derived class showed its base's values in its own fields.
- **Completion in VS Code and other editors:** `bz lsp` is a language server for the Buitenzorg API in `.js`, `.ts`, `.py`, `.csx` and `.cs` files, with the engine of Buitenzorg Studio: completion, signatures, hover. The VS Code extension (1.3.0) uses it, and completes `app.manifest` from its schema.
- **Fixed:** `bz manifest validate` refused five of the SDK's own templates (`"language": "javascript"` and `"typescript"`).
- **`SKDocument.CreatePdf` writes vector pages:** sharp at any zoom, and the text can be selected and searched. Pages used to be pictures.

### Sound devices, level meters, and compute on the host GPU (2026-12-23)

- **Pengaturan > Suara chooses where sound goes and where it comes from:** speaker, headphone, line out, sound card or USB audio on a PC; the 3.5 mm jack, HDMI, sound card or USB audio on a board; the built-in microphone, the microphone jack or the line in for recording. The choice is kept, also while the device is unplugged. Shell: `audio`, `audio keluar ID`, `audio masuk ID`.
- **Level meters** for the output and the input (`Audio.Levels`, `LevelMeter` in Buitenzorg.UI, `AUDIO_READ` op 4). Any program may read the output's level; only the program that records gets the input's.
- **Fixed: HD Audio was silent in QEMU, and a tone could be cut to 0.26 s or repeat forever.** Unmuting a pin that has no amplifier turned QEMU's sound output off; a sound was limited to 12 pages; and when the desktop was busy, the card went round its buffer again and again. The timer now silences it until there is something new to play.
- USB audio can play the mixer next to a sound card, and on ARM64 / RISC-V boards; before, it was used only on a PC without a card.
- **Compute runs on virtio-gpu-gl** (`virgl_compute.rs`): matrix products as an OpenGL 4.3 compute shader on the host. They match the CPU bit for bit. About 2 to 3 GFLOP/s with Mesa's llvmpipe, which is itself a CPU renderer; no host with a real GPU has been measured.
- ABI: settings 27 `AUDIO_OUTPUT` and 28 `AUDIO_INPUT`, `audio_read_op::LEVELS`.
- Choosing a device was tested in QEMU only.

### Disks from Macs, and NTFS folders of any size (2026-12-23)

- **Fixed: NTFS files of 512 KB to 1 MB were corrupt to Windows.** Lengths in NTFS's run lists are signed, and a run of 128 to 255 clusters was written in one byte. Buitenzorg read such files back; Windows' `chkdsk` calls them corrupt. If you wrote files of that size to an NTFS disk with an earlier version, copy them again.
- **APFS** is read (`apfs.rs`): the disks of Macs since 2017. Every volume of a container gets a mount. Clones, snapshots and compressed files read as on a Mac; encrypted volumes and the sealed system volume are not read.
- **HFS+**: files compressed by macOS (zlib, LZVN, LZFSE) are unpacked, a resource fork is at `FILE/..namedfork/rsrc`, and the journal of a disk that was not unmounted is replayed in memory.
- **NTFS writes** split and merge folder indexes, so a folder may hold any number of files, and the MFT grows into new clusters. Attribute lists, compressed and sparse files are still refused.
- The test images for Mac disks come from macOS itself (`.github/workflows/mac-images.yml`), and NTFS writes are checked by Windows (`ntfs-windows.yml`): on volumes with clusters of 1, 4 and 64 KiB, about 2000 files and folders each, `chkdsk` finds nothing and every file reads back as written.
- `tools/fshost` builds the kernel's file system code for the development machine: self-test, a fuzzer, random NTFS changes checked against a model, and listing disk images.
- No physical Mac or NTFS disk has been tried.

### RustCLR: running loops, stack traces and RISC-V floating point (2026-12-23)

- **A loop is compiled while it runs** (on-stack replacement). A `Main` that computes in a loop used to stay interpreted, since it is called once; after 1,024 turns compiled code now takes the loop over. The example in Vibe_Runtime went from 6.9 to 2.2 s.
- **`Exception.StackTrace`** has the frames of compiled methods and reads as .NET's does.
- **RISC-V:** compiled `double` arithmetic, comparisons and conversions are instructions instead of helper calls. `CLRHOST.ELF` is built for `riscv64gc`; the kernel saves the registers of every task.
- `CONFORM.DLL` has 1255 checks. All pass in the x86-64, ARM64 and RISC-V kernels (QEMU).

### RustCLR's JIT compiles everything, on all three architectures (2026-12-23)

- **One code generator for x86-64, ARM64 and RISC-V** (Vibe_Runtime `82ea824`, clrhost pin bumped). It takes every C# method except runtime-async ones: exception handling, `float`, structs and their methods, generics, virtual and interface calls, boxes, `ref`s and allocation. ARM64 and RISC-V used to compile integers and arrays only.
- An instruction without machine code (a string built, a `List<T>` called, a delegate made) is run by the interpreter in the middle of the compiled method. Before, one such line kept the whole method interpreted. Of 34,811 methods in the managed apps' toolkit, Avalonia, SkiaSharp and the conformance suite, none is declined.
- Measured: the self-tests of the 47 managed apps take 30.7 s on the PC under `rustnet`, down from 62.4 s (Ruang 3D 14.4 -> 0.9 s, Panen Buah 2.2 -> 0.19 s, Video 1.8 -> 0.07 s). Under QEMU the sieve went from 24.3 to 0.16 s on ARM64 and from 32.8 to 0.13 s on RISC-V. `fib` is about a third slower there than with the old integer-only tier.
- Fixed in RustCLR along the way, for interpreted code too: an exception passing through a `finally` that contains a `try` or `foreach` was swallowed; `throw;` could rethrow the wrong exception; an exception filter could be asked twice; any array passed `is X[]`; `Math.Max`/`Min`/`Clamp` compared `uint` and `ulong` as signed.
- `CONFORM.DLL` now has 1188 checks. All pass in the x86-64, ARM64 and RISC-V kernels. In CI the managed part of the self-test boot dropped from 100 to 63 s on x86-64, from 146 to 110 s on ARM64 and from 200 to 144 s on RISC-V.
- Compiled code may use 8 MiB of the main thread's 16 MiB stack (was 1 MiB).
- ARM64 and RISC-V were tested under QEMU, not on hardware.

### Zig programs and a language benchmark (2026-12-21)

- **Zig** is a supported language for native programs on all three architectures. `userland/zig/bz.zig` provides system calls, console output, the clock and a `std.mem.Allocator` over the C runtime's heap; programs link against the C runtime, and `scripts/build-c-tests.*` builds them with the pinned zig 0.13. Guide: `docs/zig.md`.
- **Rust** user programs for all three architectures (`userland/rust/`), built with the image.
- **`langbench`** (shell): the same four workloads (recursive calls, byte-array sieve, heapsort, allocate/free trees) in C, Zig, Rust, C# native (bflat), C# on RustCLR (with and without the JIT tier), JavaScript and Python. Each runs as its own process. The table shows per-workload time, wall time, peak memory and speed relative to the fastest; checksums are compared. Results go to `/disk/LANGBENCH.TXT`. The self-test boot runs the quick sizes and gives `MILESTONE: LANGBENCH OK`. Results and analysis: `docs/language-benchmark.md`.
- Kernel (x86): the first program loaded by a kernel task on a secondary CPU faulted on its first instruction. The user half's top-level page-table entry lacked the user bit until a program had been loaded on CPU 0. Fixed at boot.
- C runtime: the heap now commits memory 64 KiB at a time instead of 4 MiB at the first `malloc`, and `memset`/`memcpy` work a word at a time. A small C program needs 1.4 MB instead of 5.3 MB, and the sieve runs about 6 times faster.
- The kernel tracks each process's peak committed memory.
- RustCLR's JIT now compiles unsigned arithmetic (`uint`/`ulong` division, remainder, widening, narrowing), arrays of every integer element (`byte[]`, `uint[]`, `long[]`, `char[]`, ...), and the element references (`ldelema`) behind a tuple swap or `a[i] += x` (Vibe_Runtime `d661e32`, clrhost pin bumped). In `langbench` C# on RustCLR + JIT went from 5.6 s to 0.86 s on the PC (sieve 44x and sort 46x faster than before); only the object-tree workload stays interpreted. MLBench's sort now uses `uint` like the C version. The ARM64 and RISC-V JIT got the unsigned division too, checked on their QEMU images.
- RustCLR's JIT now compiles methods that take and return objects, such as a recursive tree builder (Vibe_Runtime `af6d44f`, clrhost pin bumped). A collection scans compiled frames conservatively, so an object that is only on the evaluation stack survives, and compiled callees allocate the right class through their caller. In `langbench` the object-tree workload went from 727 to 181 ms and C# on RustCLR + JIT from 855 to 294 ms in total (x86, QEMU + WHPX).
- RustCLR's JIT compiles instance methods and constructors of classes (Vibe_Runtime `df3a512`), including `callvirt` of a method only one implementation can answer and `newobj` of a constructor with a body; lambdas compile now too. Two older bugs it exposed are fixed: compiled code converted a `double` field's bit pattern instead of its value (such methods stay interpreted for now), and a negative array length raised the wrong exception. On ARM64 and RISC-V the JIT now takes integer array parameters, element access and element references (`e082428`): MLBench's sort runs 17x faster on ARM64 under QEMU (84.2 -> 5.0 s).
- Buitenzorg's BIOS image runs under QEMU with WHPX (Hyper-V acceleration) at native speed. The UEFI image does not boot there: QEMU's firmware fails under WHPX before Buitenzorg starts.

### Laptop round: piano stutter, TKIP group cipher, tear-free waits (2026-12-20)

Laptop results: `audio test` 10/10 on the ALC256, including the built-in microphone. `gpu tear` and the `gpu` status work. Piano sounded better but stuttered on the first key. Wi-Fi refused a network with "group cipher TKIP is not supported".

- HD Audio streaming: the stream used to start by filling all 16 pages from page 0 while the DMA resumed mid-ring. A key's first 50-70 ms played, then silence until the ring wrapped (341 ms), and every later note was 341 ms late. Now the output pages form one ring:
  - mixer audio is written at most 80 ms ahead of the DMA position;
  - played audio is cleared behind it, so a late write plays silence, not an old sound;
  - a stream that starts, or restarts after an underrun, begins 20 ms ahead;
  - one-shot tones and PCM are written where the DMA resumes;
  - underruns are counted in `audio test`.
- Piano keeps 50 ms queued instead of 70.
- Wi-Fi (Intel 8265): networks with a TKIP group cipher (mixed WPA/WPA2 routers) can be joined. The group key goes to the firmware with its phase-1 key, re-sent when the TSC's upper half moves on. Every broadcast frame's Michael MIC is checked. Unicast traffic stays AES-CCMP; pairwise TKIP is still refused. New `tkip.rs`: Michael and phase 1, checked against IEEE test vectors as part of `WPA2 OK`.
- Tear-free presents wait only while the beam is inside, or 16 lines above, one of the changed rectangles, instead of the union of all of them. The rectangles are then copied in the order the beam reaches them. `gpu tear`'s second phase no longer also waits for the frame counter, which halved it to 30 fps.
- Checked in QEMU (intel-hda + hda-output, WAV): the mixer chord and the Piano notes play without gaps.
- On the laptop: Wi-Fi joins the TKIP-group router (DHCP 192.168.18.x), and `gpu tear` runs at 60 fps in both phases with no skipped vblanks. Piano no longer breaks up on the first key.

### Laptop sound and graphics (Intel HD Audio + Gen9), 2026-12-20

- HD Audio: headphone jack sensed every 250 ms; speakers off while plugged in, with a notification.
- HD Audio: microphone choice prefers a built-in pin (the ALC256 digital array mic), then a plugged jack, then any.
- `audio test` (shell): codec widget dump, tone, mixer stream, 3 s microphone recording with level and playback. Writes `/disk/AUDIOLOG.TXT` and `AUDIOREC.WAV`.
- Piano: a synthesized piano voice (stretched harmonics, hammer attack, two-stage decay) mixed in the app and streamed in 20 ms pieces; chords overlap, keys no longer block. Notes are prerendered on a background thread; `--wav FILE` writes a demo.
- Intel blitter presents wait while the scan line is inside the rows about to change (tear-free, `gpu tearfree|tearing`), with wait statistics in `gpu`; `gpu tear` is a visual test.
- Checked in QEMU (intel-hda + hda-duplex, dsound: 10/10 with the host microphone). Not yet on the laptop.

### Remote desktop, service and I/O switches, startup apps (2026-12-20)

#### Added

- **Remote desktop over VNC and RDP.** One ring-3 system process
  (`CLRHOST.ELF --remote`) serves both protocols:
  - VNC: RFB 3.3/3.7/3.8, VNC password from the secret vault, raw encoding
    in 32/16/8-bit colour.
  - RDP: TLS with a self-signed certificate kept in the vault, login with a
    Buitenzorg account, fast-path bitmap updates of changed tiles,
    keyboard/Unicode/mouse input. There is no NLA.

  New system-only syscall `SCREEN_OP` (83). The compositor copies frames only
  while a viewer is connected. Checked with the outside clients `vncdotool`
  and `aardwolf`. Shell: `vnc`, `rdp`, `remote`. Guide:
  [docs/remote-desktop.md](docs/remote-desktop.md).
- **Services and I/O interfaces can be switched on and off.**
  - Commands: `layanan on|off ssh|vnc|rdp|deploy|firewall` and
    `antarmuka on|off jaringan|wifi|speaker|mikrofon|usb-disk|serial`.
  - Pengaturan has a new **Layanan** page with the same switches.
  - A switched-off interface is refused where it enters the system.
- **Startup apps.** `startup add|remove APP`, or tick **Jalankan setelah masuk
  desktop** on Pengaturan > Aplikasi. They start 2.5 s after the first desktop
  frame, 800 ms apart, so the boot stays fast.
- Self-tests: `IO SWITCHES OK`, `STARTUP APPS OK`, `REMOTE DESKTOP OK` (the
  built-in VNC and RDP test clients connect over the device's own TCP stack).

#### Fixed

- A ring-3 program run on the boot task left the "servicing a ring-3 syscall"
  flag set when it exited. Later kernel-internal syscalls on that task then
  had their kernel pointers checked as user pointers.

### Cloud AI for apps, a secret vault, and Galeri GenAI (2026-12-20)

#### Added

- **`Buitenzorg.AI` talks to cloud AI as well as local models**, with the shape
  of Microsoft.Extensions.AI (`IChatClient`, `IImageGenerator`, plus
  `IAudioGenerator` and `IDecisionClient`):
  - chat: Azure OpenAI, OpenAI-compatible APIs (DeepSeek), Anthropic Claude,
    Llama on Replicate;
  - images: Azure MAI-Image, FLUX on Replicate;
  - sound: ElevenLabs speech and sound effects (music on paid plans), MusicGen on
    Replicate, and a local procedural melody generator;
  - Microsoft Decision (yes/no, choice, score with probabilities);
  - image captions (BLIP).

  Swapping provider is a setting, not code. All of these were tried against the
  real services from a PC, and the app runs them on the device. See
  [docs/genai.md](docs/genai.md).
- **A secret vault in the OS** (`SECRET_OP`, syscall 82).
  - API keys are stored encrypted (ChaCha20 + HMAC-SHA256) in `/disk/VAULT.BIN`.
  - Only system programs may write them.
  - A package reads `ai/...` keys only with the new `ai.cloud` permission.
  - Keys are shown masked and never logged.
  - Shell: `vault`.
  - Self-test: `MILESTONE: VAULT OK`.
- **Pengaturan > AI**: add, edit and remove AI providers; the key goes into a
  password box, straight into the vault.
- **Galeri GenAI** (`mgenai`, Start > Kantor) shows every result as a herbarium
  specimen with its label and a "local, free" or "cloud, paid" stamp. Sections:
  - Gambar: images from several generators side by side;
  - Obrolan: one question to several models;
  - Suara: speech, effects, music;
  - Keputusan: Microsoft Decision;
  - Baca gambar: image captions.

### Suspend to RAM, faster 2D blits, services in Pemantau (2026-12-20)

#### Added

- **Suspend to RAM (ACPI S3) on PCs**: `suspend` (or `bz power suspend`) puts
  the machine to sleep with everything kept in memory; on wake-up the desktop,
  open programs, disks, mouse, keyboard and sound carry on where they were.
  Machines with devices that have no resume support yet (USB, virtio, network
  cards, NVMe/AHCI, HD Audio) fall back to the light sleep. Tested in QEMU, not
  yet on a real PC.
- **Pemantau shows memory, threads and services**: memory and threads per
  program in Proses and Detail (with start time), and a new Layanan tab
  listing the system's services, where SSH, bz-link and the firewall can be
  switched on and off. Shell: `ps --raw`, `layanan [--raw]`.
- **Alpha-blended sprites** for games: `Canvas2D.BlitBlend` / `DrawBlended`.
- **Pictures from words**: `bg ai gunung senja di tepi danau` (or Settings >
  Wallpaper > *Buat dengan AI*) draws a wallpaper from a few words, Indonesian
  or English. Games use it too (Lompat Kodok's backdrop), and Musik builds a
  *mood playlist* from words like `tenang` or `semangat`, ordering songs by
  their measured energy, brightness and beat, with a cover drawn from the same
  words. The pictures come from a procedural scene generator, not a neural
  model.
- **Buitenzorg.GPU**, a WebGPU-style API for apps: buffers, textures,
  pipelines and command buffers with render and compute passes, run by the
  machine's GPU where it has one. The new **Lab GPU** app shows it.
- **A file sandbox for installed apps**: an app reads its own data folder,
  its own files and the shared runtime freely; pictures, music and video need
  the `gallery` permission, AI models `ai.*`, the rest of your files
  `filesystem.read`. No app can read another app's data or the system's
  secrets (accounts, SSH key, Wi-Fi keys, ...) or replace system files, even
  with `filesystem.write`.

#### Changed

- **Faster sprite and tile blits**: scaled blits no longer divide per pixel,
  and on x86-64 transparent sprites and alpha blending run four pixels at a
  time with SSE2 (3.3x and 2.0x faster in QEMU). On ARM64 the compiler's own
  vectorisation was faster than hand-written NEON, so that is what runs.

### Writing NTFS disks (2026-12-20)

#### Added

- **New files and folders on NTFS disks**: files can now be created, grown,
  renamed, moved and deleted, and folders made and removed. The writer stays
  within what keeps the disk's own structures as they are, and refuses the
  rest with a message: a folder index node that is full, a file spread over
  several MFT records, compressed, encrypted or sparse files, hard links.
  Checked against Linux's ntfs-3g in both directions (each reads, moves and
  deletes what the other wrote; `ntfsfix` stays clean). Not yet tried on a
  disk made by Windows or checked with Windows' `chkdsk`.

### Rewriting files on NTFS disks (2026-12-20)

#### Added

- **Existing files on an NTFS disk can be rewritten**: replaced, shortened
  or appended to, as long as the new contents fit the space the file already
  has. Sizes and times are updated in the file and in its folder's listing.
  New files, deletions, renames, folders and growing a file are refused with
  a message; so is any write to a volume Windows did not shut down cleanly
  (marked dirty, Fast Startup, hibernation). Internal disks stay read-only.
  Checked with Linux's ntfs-3g; not yet tried on a disk made by Windows.

### Wi-Fi: WPA3, roaming, power save, 802.11n/ac (2026-12-20)

#### Added

- **WPA3-Personal.** A WPA3-only network is joined with SAE, written in
  Buitenzorg (`sae.rs`, both password-to-element methods) and checked against
  the IEEE 802.11 test vectors, followed by the WPA3 handshake with protected
  management frames. On the Intel 8265 the whole exchange runs in Buitenzorg;
  on the Raspberry Pi 4 it needs firmware with SAE, which the stock firmware
  lacks (`wifi connect` says so).
- **Roaming** on the Intel 8265: the strongest access point first, a refusing
  one skipped for a minute, a rejoin after a drop, and a move to a clearly
  stronger access point when the signal is weak; `wifi roam` by hand.
- **`wifi hemat on|off`** (power save) and **`wifi ht on|off`** (802.11n/ac
  rates on the Intel 8265). Both are off by default.

Tested without the chips (self-tests `WPA3 SAE OK`, `WIFI ROAM OK`, and the
WPA3 handshake inside `WPA2 OK`); not yet tried on hardware.

### Writing Linux disks (2026-12-20)

#### Added

- **ext2, ext3 and ext4 are read-write.** Files and folders can be created,
  overwritten, appended to, deleted, moved and renamed on a Linux USB disk.
  Bitmaps, counts and every checksum are kept exactly as Linux expects;
  `e2fsck` finds nothing wrong afterwards. A volume whose journal needs
  recovery, that was not unmounted cleanly, or that uses features the writer
  does not know stays read-only. Large folders Linux indexed accept
  deletions but no new entries.
- **HFS+ (Mac) disks, read-only.** External drives and Time Machine disks
  formatted by macOS before APFS show their files, with the names as macOS
  shows them; hard links are followed.
- **Every VP9 video plays.** Streams that use segmentation on inter frames
  or change resolution mid-stream (including spatial SVC from video calls)
  decode exactly as libvpx does; before, Video refused them. AV1 is still
  not decoded.
- **Smarter completion in Studio.** Parameter hints list every overload
  (Up / Down switch between them), and C# suggestions follow expressions:
  after `name.Trim().Split(',')[0].` or an element of a
  `Dictionary<string, List<int>>` the right members appear.

### Discs, other systems, the IDE and the runtime (2026-12-19)

#### Added

- **UDF partition maps.** Sparable, virtual (VAT, for write-once discs) and
  metadata (UDF 2.50) partitions are read.
- **Other operating systems at boot.** `boot scan` finds Windows and Linux
  loaders on the machine's EFI partitions and `boot apply` lists them in the
  Limine menu of the UEFI image.
- **Code completion in Studio.** Suggestions while typing and on Ctrl+Space,
  and a parameter hint inside a call, for JavaScript, TypeScript, Python,
  C# and shell scripts.
- **XAML.** Buitenzorg.UI windows can be written in XAML (names, bindings,
  styles, resources, events); the app Formulir XAML shows and opens `.xaml`
  files, and Studio runs them with F5.
- **VP9 profiles 1-3.** 10- and 12-bit video and 4:2:2, 4:4:0 and 4:4:4
  colour, matching ffmpeg bit for bit.
- **`AssemblyBuilder` / `TypeBuilder`.** C# programs can build whole classes
  at run time: fields, constructors, properties, methods, a base class and
  interfaces.
- **Removing apps from Pengaturan.** The new Aplikasi page lists installed
  apps with their size, data and permissions; Hapus asks first, stops the
  app if it runs and offers to delete its data. System apps cannot be
  removed; preloaded ones leave the Start menu and search and can be
  installed again from the App Store.
- **Grid and monocle tiling.** Besides master + stack, a desktop can tile
  its windows as a grid of equal cells or one at a time, full size
  (`tile layout grid|monocle`, Super+Space to switch).
- **Duplicate address detection for IPv6.** An address is used only after a
  probe found nobody else using it; a conflict is reported in `ipconfig` and
  the address is not used.
- **The C# compiler is tested automatically.** A boot of its own compiles and
  runs programs with Roslyn on the device on every test run.
- **Reflection.Emit, complete.** Emitted types can now be generic (and have
  generic methods), nested, structs or enums, and carry events, custom
  attributes, constants and parameter names; `PersistedAssemblyBuilder`
  saves an assembly to a file or stream, which .NET can load too.
- **The managed debugger evaluates C# expressions.** Watches, hovers and the
  debug console take operators, `?:`, casts, string concatenation, static
  members and calls (`Math.Max(a, b)`), struct methods and user-defined
  operators.
- **A shell for each display.** A second screen extends the desktop to the
  right (or mirrors it) and runs a shell chosen for its size: the Kebun
  desktop on a monitor, the TV shell on a large screen, or any shell you pick
  (`monitor shell 2 kios` for a customer display). Drag windows across, or
  `monitor pindah ID 2`. Works with virtio-gpu screens (QEMU `max_outputs`).
- **.NET zip, gzip and tar in managed apps.** `ZipArchive`, `ZipFile`,
  `GZipStream`, `DeflateStream`, `ZLibStream` and `System.Formats.Tar` work in
  plain .NET code on the device.
- **Archives built in.** zip, 7z, tar, tar.gz, tar.xz, gz, xz and cab are
  created and opened; tar.bz2 and bz2 are opened; RAR archives are listed
  and their uncompressed members opened. Use them from the Terminal (`arsip`,
  `zip`, `unzip`, `tar`, `gzip`, `7z`, ...), from Berkas (Kompres /
  Ekstrak), from C# (`Buitenzorg.IO.Compression`) and from UI scripts.
- **XPS documents from SkiaSharp.** `SKDocument.CreateXps` writes XPS files
  (each page as a picture) that Windows' XPS viewer opens.
- **Tiling from the keyboard.** Super+T turns tiling on or off, Super+Enter
  makes the focused window the main one, Super+H / Super+L narrow or widen
  it, Super+J / Super+K move the focus between tiles and Super+Shift+J / K
  move a window along.
- **Faster managed code on ARM64 and RISC-V.** Integer methods that call
  each other, or themselves, now run compiled, not only methods that call
  nothing.

#### Fixed

- **Generic math in managed apps on the device.** `T.Zero`, `+` and the rest
  of `INumber<T>` on `int`, `double` and the other primitives stopped with
  "could not resolve token" on Buitenzorg (they worked off the device).
- **Integer arithmetic in compiled C# code.** `int` overflow wraps as in
  .NET, shift counts above 31 and `>>>` on a negative `int` give .NET's
  answer, and dividing by zero throws `DivideByZeroException` instead of
  ending the program (x86-64) or answering 0 (ARM64 / RISC-V).
- **Less memory for threads in managed apps.** Each worker thread of a
  managed program copied the whole type registry (~8 MiB, up to ~25 MiB after
  a while); the copies now share it (under 1 MiB per thread).
- **`(int)(object)someEnum` in managed apps** threw `InvalidCastException`.
- **`Convert.ToString(value, 8)` for a `long`** gave decimal digits in managed
  apps, and `short` / `byte` in base 16 or 2 lost their two's complement form.
- **Avalonia apps start again.** A comparison between two different brush
  types inside Avalonia's property store stopped every Avalonia app on
  start-up since 2026-12-16.

### Graphics, text, AI, NUMA and the runtime (2026-12-16)

#### Added

- **SkiaSharp and System.Drawing leftovers.** Boolean path operations
  (`SKPath.Op`, `Simplify`, `SKPathOpBuilder`), every path effect, Perlin
  noise, `SKRuntimeEffect` (SkSL run on the CPU), PDF documents
  (`SKDocument.CreatePdf`, pages as pictures), exact region iterators, and
  `Bitmap.LockBits` / `UnlockBits`.
- **Full bidirectional text.** Right-to-left text inside a word and the
  direction-control characters (marks, embeddings, overrides, isolates)
  follow the Unicode bidi algorithm.
- **Quantized language models.** Q8_0 and Q4_0 weights stay quantized in
  memory and are multiplied block by block: stories15M Q4_0 needs ~17.5 MiB.
- **Downloading models.** `bz model pull ID` downloads a gallery model in the
  background, `bz model list` shows its state, the SHA-256 is checked, and
  `llm ID` runs it. `bz model remove` deletes it.
- **NUMA-aware scheduling and a kernel heap per node.** A task prefers CPUs
  of its home node; kernel allocations come from the current node's heap.
- **The C# JIT on ARM64 and RISC-V** for small integer methods (leaf
  methods); everything else stays interpreted.
- **`System.Reflection.Emit`.** `DynamicMethod` and `ILGenerator` build and
  run methods at run time, exception blocks included.

#### Not yet

- A C# compiler inside the OS, `AssemblyBuilder`/`TypeBuilder` (both done
  since, see later entries), and Intel and virgl compute backends.

### SMP, the C# JIT and Qur'an text (2026-12-15)

#### Added

- **NUMA.** On a machine with several memory nodes (ACPI SRAT, distances
  from the SLIT) each CPU takes page frames from its own node first, then
  from the nearest. Shell `numa` shows the nodes. A machine with one node
  works as before.
- **Managed C# programs are compiled to machine code on x86-64.** RustCLR's
  JIT runs on the device: methods called often, or that loop, run natively
  when the code generator supports them; the rest stays interpreted.
  `--nojit` turns it off. ARM64 and RISC-V still interpret everything.
- **Al-Qur'an: colored tajwid.** A switch in the settings sheet colours each
  tajwid rule (madd, ghunnah, ikhfa', qalqalah, ...) in the Arabic text,
  with a legend. The markup is downloaded per surah from api.alquran.cloud
  and kept offline, like the tafsir.
- **Mixed-direction text.** A Latin word inside Arabic or Hebrew text (or the
  other way round) keeps its own reading order, in System.Drawing and
  SkiaSharp alike.
- `Graphics.MeasureCharacterRanges` returns the real position of each range.

#### Changed

- More system calls run without the big kernel lock: board I/O, the
  microphone, device information, long file listings and reading settings.

### Other filesystems (2026-12-15)

#### Added

- **exFAT, read and write.** SDXC cards and large USB sticks now mount.
  Files of any size (no 4 GB limit) and names of up to 255 characters.
- **NTFS, ext2/3/4 and ISO 9660 (Joliet, Rock Ridge), read-only.**
  Windows drives, Linux partitions and `.iso` images can now be opened.
- **Every partition of a disk is mounted**, from MBR or GPT:
  `/usb0`, `/usb0-2`, ... for USB disks, `/hd0`, `/hd0-2`, ... for other
  internal disks, which stay read-only. Disks present at boot are mounted
  too, not only USB sticks plugged in later.
- Shell `mount` lists each mount's filesystem, mode, free space and label.
- Guide: `docs/filesystems.md`.

#### Changed

- File sizes in the kernel are 64-bit, so `FS_OP stat` reports files above
  4 GB in full.

### Long file names (2026-12-15)

#### Added

- **VFAT long file names** on every FAT volume: up to 255 characters, with
  spaces, dots, mixed case and Unicode. Windows-style short names (`~1`) are
  generated, look-ups ignore case, and USB sticks and SD cards keep their
  names when moved between Buitenzorg and other systems. Guide:
  `docs/long-file-names.md`.
- Syscall **`FS_LIST_LONG` (81)**. Every path is now UTF-8 of up to 1024
  bytes; before, paths were limited to 255 bytes and read as Latin-1.

#### Fixed

- The shell's one-line commands (`ls`, `cat`, `rm`, ...) split quoted paths at
  their spaces.

### Android phones and Al-Qur'an tafsir (2026-12-15)

#### Added

- **Booting from a phone's bootloader.** `bzimage bootimg` packs the ARM64
  kernel as an Android `boot.img` (header v0 or v2; presets for MSM8916 with
  lk2nd, SDM845, and QEMU) for `fastboot boot`, which runs it from RAM. On
  such a boot the kernel:
  - draws on the bootloader's `simple-framebuffer`;
  - mounts `/disk` from the boot image's ramdisk;
  - keeps out of reserved memory;
  - logs on the Qualcomm debug UART.

  QEMU stands in for the phone in the new smoke step `[phone-bootimg]`; no
  real phone has run it yet. Guide: `docs/install-android-phone.md`.
- **Tafsir in the Al-Qur'an app.** Jalalayn, al-Muntakhab and al-Muyassar,
  fetched one surah at a time and kept for offline reading. Open it from the
  book button on an ayah, or press T.
- **Download a whole surah's recitation** for offline listening, with
  progress, cancel and delete. The index marks downloaded surahs.

#### Fixed

- RustBCL: on no_std builds with threads, two managed threads formatting
  numbers at once crashed the program ("RefCell already borrowed").

### Avalonia popups (2026-12-14)

#### Added

- **Popups in Avalonia apps.** ComboBox drop-downs, menus, flyouts and tooltips
  now show: `UseBuitenzorg()` draws every popup in the window's overlay layer.
  The Avalonia demo gained a ComboBox and a tooltip (self-test 18 checks).
- **`RUSTCLR_TRACE_THROW=1`** prints every managed throw with its stack, for
  finding where a library throws.

#### Fixed

- RustCLR: `unbox.any` to a reference type kept the value unboxed, so a `bool`
  passed through `x is TResult` (with `TResult = object`) came out as an `Int32`.
  Every Avalonia ComboBox failed to open because of it.

### Al-Qur'an app, right-to-left text (2026-12-13)

#### Added

- **Al-Qur'an** (`mquran`; Start > Kantor, Managed Apps). The reader has:
  - the Tanzil Uthmani text with its marks;
  - Indonesian (Kemenag) and English (Saheeh International) translations,
    downloaded once from tanzil.net;
  - a surah and juz index, and bookmarks;
  - search by address, surah name, Arabic (marks ignored) or translation;
  - copy with the address, and three Arabic faces (Scheherazade New by default,
    Amiri Quran, Noto Naskh Arabic) at 20-64 px;
  - two themes (*Isya* and *Subuh*);
  - recitation streamed per ayah from the Islamic Network CDN, with 15 reciters,
    auto-advance and repeat. An ayah, once heard, plays again offline.

  Surah headers are illuminated, and the window adapts to narrow widths.
  Built with Buitenzorg.UI and System.Drawing. Self-test: 29 checks, with a
  local test server for the translations and the audio. Guide:
  [docs/quran.md](docs/quran.md). The Qur'an text and the fonts are bundled
  in `/disk/QURAN`; the translations are not (Tanzil's non-commercial terms).
- **Right-to-left text in System.Drawing / SkiaSharp.** Arabic, Hebrew, Syriac,
  Thaana and N'Ko paragraphs are shaped with rustybuzz (HarfBuzz in Rust):
  - joining forms;
  - ligatures;
  - mark placement;
  - numbers kept left to right.

  Lines are laid out right to left, and `DirectionRightToLeft` mirrors Near/Far
  as GDI+ does. `PrivateFontCollection` registers a font under its own family
  name.
- **`DrawingContext.DrawImage` cuts a picture to the clip**, so a picture
  scrolled half out of view still shows its visible part. This uses a new
  clrhost native, `WinBlitRgbaAt`.
- **Marketing**: `docs/marketing/13-quran.png`, `14-draw-your-way.png` and
  `15-debug-managed.png` (English; `-id.png` = Indonesian). Each is composed from real screenshots over a
  background generated with GPT Image (Rodin). Post texts are in
  `docs/marketing/README.md`.

#### Fixed

- RustBCL gaps the reader met, fixed in RustCLR:
  - `Path.GetFullPath`, `IsPathRooted` and `IsPathFullyQualified`;
  - `Directory.Delete(path, recursive)`;
  - `Image.Width`/`Height` called directly (`img?.Height`).

  Conformance is at 955 checks and Graphics2D at 57.
- Linux CI: SkiaSharp 3.119 throughout. Avalonia's package brought an old
  `libSkiaSharp.so` that the newer SkiaSharp refused to load.

### Avalonia 11 apps (2026-12-13)

#### Added

- **Real Avalonia apps.** The Avalonia 11 NuGet packages (FluentTheme,
  layout, controls, text, Skia rendering) run unmodified on the device.
  `Buitenzorg.Avalonia` shows an Avalonia window in a Buitenzorg window and
  passes the mouse, wheel, keyboard, resize and close events to it:
  `AppBuilder.Configure<App>().UseBuitenzorg()` and `BuitenzorgHost.Run(window)`.
  Guide: [docs/avalonia.md](docs/avalonia.md).
- **Avalonia demo** (`mavalon`, Managed Apps): a to-do list, a counter, a
  check box and a slider, with a self-test that clicks and types through the
  real controls (13 checks; on the device under QEMU TCG it takes ~63 s and
  peaks at ~360 MB of managed heap -- give it 1 GB of RAM).
- **Templates.** Studio: *Avalonia: daftar belanja*. MagicAppGen:
  `managed-avalonia`, and the assistant knows the Avalonia API.
- **Text shaping (HarfBuzzSharp)** for simple scripts, so Avalonia's text
  works without a native library.

#### Fixed

- The managed runtime gave wrong answers in a dozen corners of C# that a
  large library uses: overloads of generic methods, interfaces implemented
  twice with different type arguments, default values of nested structs,
  rethrowing after a `lock` inside a `catch`, structs in raw memory, and
  more. Each one now has a check in the runtime's conformance suite.
- `Clear` inside a clip in SkiaSharp and System.Drawing cleared outside the
  clip too.

#### Known limits

- Drop-down lists, menus and tooltips are not shown yet.
- The first window takes a few seconds to open on the device.

### System.Drawing, SkiaSharp, Taman Main and the managed debugger in the IDEs (2026-12-13)

#### Added

- **`System.Drawing` and `SkiaSharp` in managed apps.** Apps compile against
  the usual NuGet packages and run unchanged on the device, which supplies
  its own implementation. It draws with a Rust port of Skia's raster
  pipeline: paths, gradients, blending, clipping, text and image files. It
  works the same on x86-64, ARM64 and RISC-V. Show a bitmap in a window with
  `DrawingContext.DrawImage`. Guide: [docs/graphics-2d.md](docs/graphics-2d.md).
- **Taman Main** (`mtaman`, Start menu Hiburan, App Store). Eight original
  mini games (2D, 3D and board games), an animation gallery (2D and 3D) and a
  virtual pet. Every screen can be drawn with SkiaSharp or with
  System.Drawing; F2 switches between them while the app runs.
- **Templates.** Studio: *System.Drawing: kebun berayun* and *SkiaSharp: jam
  bunga*. MagicAppGen: `managed-drawing` and `managed-skia`, each with a
  self-test. Jack, the AI assistant, knows both APIs.
- **Live debugging of managed C# projects in Studio.** F6 builds on the build
  server with `bz build DIR --debug` (the debug symbols come back too) and
  attaches. Breakpoints (F9), stack and variables, step over (F10), step in
  (F11) and pause.
- **A debugger in MagicAppGen.** It can run the app on the PC under the same
  runtime as the device, or attach to the app on the device. It adds a Debug
  tab, breakpoint and current-line markers, and the same keys.
  `--dap-selftest` and `--dap-attach` run headless.

#### Changed

- Debugger steps now go to the next source line, not the next instruction.
- A breakpoint on the first statement of `Main` now stops.
- Arguments are shown by name (`this`, `args`, ...).
- On a line with several statements, a breakpoint stops once.

### Closing the managed runtime's gaps (2026-12-13)

#### Added

- **Plain .NET networking and cryptography in managed apps.** `System.Net.Sockets`
  (`TcpClient`, `TcpListener`, `UdpClient`, `Socket`, `Dns`) and
  `System.Security.Cryptography` (hashes, HMAC, PBKDF2, AES incl. GCM, ECDSA P-256,
  RSA signature checks, a secure random source) now come with RustCLR. On the
  device sockets run over the kernel's TCP/UDP stack. The browser, downloads,
  radio and chat apps now pass their self-tests under `rustnet run` too.
- **Source-level debugging of managed apps on the device.** `run APP --clrdap`
  waits for a debugger on TCP port 4711: breakpoints by source line, call stack
  with file and line, arguments and locals, stepping, and pause while the app
  runs. Debug symbols (`.PDB`) now ship on `/disk`.
- **Syscall `CPU_COUNT` (80).** `Environment.ProcessorCount` reports the real
  number of CPUs instead of 2.

#### Changed

- Long-string searches (`IndexOf` from a start index, `Contains`, `StartsWith`,
  `EndsWith`) no longer copy the whole string on every call.
- Building `CLRHOST.ELF` no longer needs the .NET SDK: RustCLR ships its C#
  library DLLs prebuilt.
- `Assembly.Load` is RustCLR's own on every build; the WebSocket handshake uses
  the standard `SHA1` class instead of its own copy.

### Sulur: the half-finished parts (2026-12-11)

#### Added

- **On-screen keyboard.** Hold a letter for about half a second to get its
  accents (a e i o u c n s y). There is a one-handed mode on screens under
  960 px wide (setting `OSK_HAND` 26, Pengaturan > Perangkat,
  `osk hand left|right|off`), with a strip to swap sides or go back to full
  width. The keyboard policy and the hand are saved in `DESKTOP.CFG`. A
  resizable window too tall to be moved above the keyboard is shortened to
  end at it, and gets its height back afterwards.
- **Shell offers.** After the device changes at run time (rotation, a touch
  screen or keyboard appearing), the better shell is offered: Ya, Selalu,
  Tidak pernah or Nanti (`shell switch ask|always|never`, `switch=` in
  `SHELL.CFG`). A new shell fades in.
- **Suspend to idle.** 30 s after the screen went off, user programs are
  frozen (not scheduled) until input wakes the device. A wake lock
  (`IDLE_INHIBIT`, `Session.KeepAwake`, used by games and players) or a
  locked Kios holds it off. `baterai tidur DETIK` sets the delay.
- Smoke steps `[tablet]` (1280x800, Kebun Tablet) and `[tv]` (1280x720,
  Layar Lebar).

#### Fixed

- Notification text that does not fit ends in "..." instead of being cut.
- `scripts/build-clrhost.ps1` parses under Windows PowerShell 5.1.

#### Not done

- Shells per display, HDMI-CEC, Android emulator / Cuttlefish / Renode, USB
  and I2C touch digitizers, and real boards for the phone/watch profiles:
  none can be tested on this machine.

### Sulur: every screen -- phone, tablet, TV, watch, kiosk (2026-12-08)

#### Added

- **Device profiles and shells.** One kernel classifies the device it boots on
  (desktop / tablet / phone / TV / watch / HMI) and picks a shell. There are
  12 shells: Kebun, Kebun tablet mode, Kebun Saku, Taman, Ubin, Saku (PDA),
  Kotak Masuk, Kartu Layanan, Layar Lebar (TV), Bezel (watch) and Kios, plus
  `.SHL` packages. A phone gets a status bar, a notification shade with quick
  settings and an app switcher. A TV is driven by a remote's arrows and OK,
  and a watch has round screens and a crown. The device can rotate, and apps
  get a safe area and a hand-held layer (battery, backlight, screen off when
  idle). Screenshots are in `docs/img/formfactors/`.
- **Kiosk / HMI.** Assigned access (`kiosk.allow=`) and a watchdog that
  restarts a program that stopped reading its input. The service PIN unlocks
  the kiosk. Headless mode (`bz.headless=1`) gives a shell on the serial
  console. Large touch targets in `Buitenzorg.UI`. A driver for the Pi's
  official DSI touch screen (FT5406; untested on a board).
- **Apps for every screen.** The manifest keys `formFactors=` and `input=`
  let an app say what it suits, and the App Store and `bz list` hide what does
  not fit. `Buitenzorg.UI` adds size classes, XY focus for remotes and
  `BringIntoView`. Phone and TV layouts in Kalkulator, Catatan, Musik,
  Peramban and Pengaturan. New templates: `bz new phone-csharp | tv-csharp |
  watch-csharp | kiosk-csharp`. Guide: `docs/form-factors.md`.
- **Mikro.** A .NET watch app run by RustCLR on a Cortex-M4 with no OS (QEMU
  `mps2-an386`; `scripts/build-mikro.*`, smoke `[mikro]`).

#### Fixed

- A fresh HMI device with no kiosk app was already "locked", so
  `shell kiosk APP PIN` was refused with no PIN ever set.
- Opening the launcher on a touch device raised the on-screen keyboard over
  the apps; it now comes up when the search box is tapped.
- `bz.screen=` widths are rounded to a multiple of 4 (QEMU ramfb needs whole
  16-byte rows; a 454-wide watch was sheared).
- RustBCL: `Array.GetLowerBound` / `GetUpperBound` (a `foreach` over a 2-D
  array), fixed in RustCLR `5edfcb2`.

#### Not done

- Android emulator and Cuttlefish boots, Renode / Robot Framework, Mikro on a
  real MCU, HDMI-CEC, and real suspend (done since, see above). No physical phone, watch or DSI panel
  has been tried yet.

### Network, native C# threading, kernel timing + I/O, Task Manager tabs (2026-11-24)

#### Added

- **Realtek NICs** (`platform/pc/realtek.rs`): RTL8139 (QEMU `-device rtl8139`,
  older PCs) and the RTL8169/8168/8111/8101 "C+" descriptor family, polled,
  behind `net::NetDevice`. The normal boot brings one up after virtio-net,
  e1000 and e1000e: DHCP + ping to the router -> `MILESTONE: NIC OK (rtl8139 ...)`,
  checked by smoke `[fastboot]`. The 8169 family has no QEMU model and is
  **untested on hardware**.
- **IPv6** (`ipv6.rs`, every kernel): link-local address from the MAC, SLAAC
  from router advertisements (EUI-64), neighbour discovery with a cache and
  router solicitation, ICMPv6 echo. Terminal `ping6 ADDR [n]`, `ping6 -r`;
  `ipconfig` lists the IPv6 addresses and router. `MILESTONE: IPV6 OK`
  (self-test of the packet code) and `IPV6 NET OK` (QEMU user-net: SLAAC in
  fec0::/64, then ping6 fec0::2) on x86 virtio and ARM64. Not done: duplicate
  address detection, UDP/TCP over IPv6, DNS AAAA, extension headers,
  fragmentation, DHCPv6.
- **Native C# (`bzbcl4.cs`):** `Tuple<T1,T2>`/`<T1,T2,T3>` + `Tuple.Create`
  and named `ValueTuple`s; `BzMonitor` (reentrant Enter/TryEnter/Exit/Wait/Pulse/
  PulseAll), `BzManualResetEvent`, `BzAutoResetEvent`, `BzSemaphore`,
  `BzCountdownEvent`, `BzThreadPool` (QueueUserWorkItem, `Run<T>` -> `BzFuture<T>`
  that rethrows, WaitIdle, uncaught exceptions counted, workers survive),
  `BzSynchronizationContext` + `BzLoopContext` (Post/Send/Pump/RunUntil).
  **Finalizers:** `~T()` now runs. ZerolibPatch v9 gives `Object` a virtual
  `Finalize`, so ILC emits finalizers and allocates such objects through
  `RhpNewFinalizable`; the shim's collector moves dead finalizable objects to
  a ready queue (they are kept alive, resurrection works) and a lazily started
  finalizer thread runs them. `BzFinalizer.SuppressFinalize` /
  `ReRegisterForFinalize` / `WaitForPendingFinalizers`. `bcl4.cs`: 18 checks
  -> `MILESTONE: BCL4 OK` (x86 + ARM64). GroupBy/OrderBy/Distinct were already
  in `bzbcl3.cs`.
- **Audio by interrupt (AC'97):** buffer descriptors carry IOC and the card's
  PCI line is routed through the I/O APIC (vector 0x50, CPU 0). The interrupt
  only acknowledges the card and wakes an `audio` kernel task, which refills
  the playback and recording rings, so the desktop loop no longer pumps them.
  A line that fires 256 times without the card asking for it is masked again.
  `MILESTONE: AUDIO IRQ OK` (IDE boot). Intel HDA and the Pi still poll.
- **One-shot deadline timer:** CPU 0's Local APIC timer is free while the PIT
  drives the tick, so a timed wait (FUTEX_WAIT_TIMEOUT, SLEEP_UNTIL,
  `Thread.Sleep`) arms it in one-shot mode for the earliest deadline. Waits on
  CPU 0 used to end at the next 55 ms PIT tick; now they are ~0.8 ms late on
  average (QEMU TCG) -> `MILESTONE: DEADLINE TIMER OK`. On a PC whose PIT does
  not count, the LAPIC timer is the tick and waits keep its resolution. HPET is
  not used.
- **Zero-copy async I/O:** the io_uring-style ring takes registered,
  physically contiguous buffers (`aio::register_buffers`) and
  `ReadFixed`/`WriteFixed` requests with a buffer index + offset. The device
  reads and writes in place: no per-request allocation, no bounce copy.
  Bounds are checked. `MILESTONE: ZERO-COPY AIO OK` (16 KiB round trip, offset
  read, 3 refusals; 400 x 4 KiB: 6.6 ms vs 10.7 ms for the copying path).
  Kernel-internal: there is no ring-3 syscall for it yet.
- **Task Manager (Pemantau) tabs:** Proses (sortable process grid, an "apps
  only" toggle, end task), Kinerja (stat cards + CPU and kernel-heap history
  graphs), and Detail (every task with its CPU share and state).

#### Changed

- **Process teardown and threads leave the BKL:** EXIT, THREAD_EXIT,
  PROC_KILL, THREAD_CREATE and THREAD_JOIN no longer take the Big Kernel
  Lock. A process's teardown is claimed once (`app::claim_teardown`), so an
  exit and a kill on two CPUs cannot both free it. `THREAD_JOIN` blocks on a
  scheduler key (woken by the exiting thread) instead of yielding in a loop.

#### Fixed

- **Searching in the Start menu while an app has the focus:** the focused
  program's `KEY_READ` / `KEY_EVENT` took the typed characters before the
  search box saw them (`KEY_EVENT` even discarded them). While the Start menu
  or the power dialog is open, no program owns the keyboard now.
- `audio::is_streaming` used a `try_lock` and said "not streaming" while the
  audio task held the card, so a tone could take the hardware from a running
  stream. It reads an atomic flag now.

#### Not done: Wi-Fi

QEMU has no Wi-Fi device to develop against. The Pi 4's CYW43455 (SDIO) and
the laptop's Intel card both need vendor firmware blobs plus an 802.11
station with WPA2 (4-way handshake, CCMP) before a single frame can be sent.
That stays on the long-term list; Ethernet (virtio, e1000, e1000e, Realtek,
GENET) covers the networking for now.

### Raspberry Pi 4 test round (2026-11-24)

docs/hardware-test-checklist.md passed on the board: `gpu` reports the virtual
60 Hz vsync clock and 120 `vsync()` calls take 1995 ms, `crashme null` /
`crashme throw` leave backtraces naming `Null3`/`Null2`/`Null1` and
`Throw2`/`Throw1`, notifications reach the action center, the Calculator
maximizes and fills its window, Pengaturan at 125 % shows no clipped labels,
and the power dialog is in place. The DOOM shortcut answered "app not found",
as expected for that image.

### Changed

- **DOOM on the Raspberry Pi 4:** the card image now carries `DOOM.ELF` +
  `DOOM.WAD`. It had been left out for space, but the fixed 127 MiB partition
  still has ~58 MiB free with it. For a card written earlier, copying the two
  files onto its FAT partition is enough (docs/c-programs.md).

### Fixed -- after the laptop test (2026-11-23)

The Latitude 7290 run of docs/hardware-test-checklist.md passed steps 1, 2,
4, 6, 7, 10 and 11 (step 5 not run). Three findings:

- **Vsync on a laptop panel:** `gpu` said `virtual 60 Hz clock`. The check
  looked for a running pipe in transcoder A's register only; a laptop's eDP
  panel runs on transcoder EDP. Both are checked now, the frame counter must
  be seen moving, and its rate is measured. Retest on the laptop: `vsync: pipe A
  frame counter, 6 vblanks in 100 ms (~60.155 Hz)`, vsync at 60.000 Hz; the
  crash report (step 5), the maximized Calculator and the 125 % labels passed
  too.
- **Maximized windows:** a managed app kept its old size in a maximized
  window. New `WIN_CTL RESIZABLE` (op 6) and pointer event `RESIZE` (6):
  maximize and restore resize the window's pixels and tell the program, and
  every Buitenzorg.UI window opts in, so Calculator's keys fill the window.
- **Text size:** labels were re-measured only after switching pages.
  Buitenzorg.UI now lays the whole window out again when the font
  generation changes.

### Fixed -- crash reports, ATA, desktop defects; DOOM shortcut (2026-11-22)

- **Uncaught native C# exceptions are crash reports again** (syscall
  `CRASH_REPORT`, 76): backtrace of the throw or the faulting instruction,
  debugger stop, exit 134 (`MILESTONE: UNHANDLED REPORT OK`).
- **ATA:** a slow host no longer fails a read or write with "timeout waiting
  for BSY clear": a command gives up only after 1M polls and 30 seconds.
- **Self-test boot without the native C# programs** (CI) says it skips those
  demos, where it used to print failure lines. A partly missing payload still
  fails.
- **Mouse:** the IRQ handler reads the 8042 only when a mouse byte is
  waiting, so a late interrupt from a polled ACK cannot inject one.
- **Resolution setting:** the kernel heap grows for the larger screen and
  widths are rounded to the 8 pixels Bochs VBE needs (1366 shows as 1360).
- **125 % text:** FONT_OP and draw op 14 scale the UI-font aliases like the
  styled draw ops, so managed apps measure what is drawn. Settings no longer
  clips; desktop and Start menu labels are centred by the font they use.
- **Desktop frozen on an animation frame:** two CPUs could present their
  frames out of order. An older frame is now dropped, and the session's own
  windows no longer animate before the first frame (A/B at 1360x768: 4 of 21
  boots frozen before, 0 of 21 after).
- **Terminal:** the output and the end of a program running in a tab are
  drawn when they happen (they waited for the next key or mouse move).
- **Precise sleeps on a single x86 CPU:** vsync waits and `SLEEP_UNTIL` no
  longer round up to 55 ms timer ticks (120 vsyncs took 12.4 s, want 2 s).
- **DOOM** has a card and an original icon under Start > Permainan;
  **Ruang 3D moved to Hiburan** (a category holds 9 cards).
- Tested in QEMU only: docs/hardware-test-checklist.md has the laptop and
  Raspberry Pi 4 steps.

### Changed -- native C# behaviour (2026-11-22)

- A null dereference or integer division by zero is an exception now. When
  nobody catches it the program ends with `Unhandled exception: ...`, a crash
  report and, under `dbg`, a debugger stop (see Fixed above).
- The collector also runs while threads are alive, so an object reachable
  only through a raw address outside the roots is freed. `pthread.cs` relied
  on the old behaviour; it now holds managed references and fails if no
  collection ran while its threads were alive.

### Added -- the remaining small/medium features (2026-11-22)

- **Notifications and an action center:** syscall `NOTIFY` (73) posts a
  toast (top right, ~4.5 s) and keeps the last 50 behind a bell in the tray
  (unread dot, remove, clear). Managed `Notifications.Show`, UI-script
  `notify`, shell `notify`. The kernel posts its own (USB disk plugged in,
  screenshot saved, an app that failed to start) -> `MILESTONE: NOTIFY OK`.
- **Global search:** the Start menu's search box and shell `cari` look
  through apps, settings pages and the files/folders of every mount; a file
  hit opens Berkas at it (`mfiles --open PATH`) -> `MILESTONE: SEARCH OK`.
- **Windows:** open/close animations, double-click a title bar to maximize /
  restore, a confirmation dialog before shutdown and restart.
- **Settings:** `RESOLUTION` (12; std VGA, applied at the next start when the
  heap allows it), `UI_SCALE` (13; 100/110/125 % text), `ICON_PACK` (14).
  Theme, wallpaper, screensaver + delay, animations, cursor, scale, icon pack
  and resolution are saved to `/disk/DESKTOP.CFG` when they change and
  restored at start-up -> `MILESTONE: SETTINGS SAVED OK`. Pengaturan shows the
  new choices (22 checks off the device).
- **Theme packages** (`/disk/THEMES/*.THM`, key=value over a built-in base;
  sample `SENJA.THM`; `theme reload`) -> `MILESTONE: THEME PACKAGES OK`, and
  **icon packs** (`/disk/ICONS/*.BIN` laid over the built-in icons; sample
  `DAUN.BIN`; shell `icons`) -> `MILESTONE: ICON PACKS OK`.
- **Display:** syscall `WIN_CTL` (74) -- zero-copy shared surfaces (two
  pinned buffers the compositor reads in place), `VSYNC_WAIT`/`VSYNC_INFO`
  (Intel pipe frame counter when the display is on, else 60 Hz -- the Intel
  source is untested on hardware), exclusive `FULLSCREEN`. The SDL layer (and
  so DOOM), `Display.WaitVsync`/`Window.SetFullscreen` and UI-script
  `vsync`/`fullscreen` use it -> `MILESTONE: VSYNC OK`, `SURFACE OK` (RISC-V
  test program).
- **Templates:** `bz new web-app`, `widget-csharp`, `game-csharp`, `game-js`
  (VS Code's list too); MagicAppGen `managed-game` and `js-game` plus a
  `game` API reference. UI scripts gained `keydown`, `sprite`, `hit`, `near`
  and `sound`.
- **Native C#:** null dereferences, array bounds, division by zero, failed
  casts, bad array stores and checked overflow now throw catchable
  exceptions (ZerolibPatch v8 moves the exception types into zerolib; the
  kernel redirects null/divide faults to a handler registered with the new
  `FAULT_HANDLER` syscall, 75; `exc.cs` 18 checks). The collector no longer
  skips while threads are alive: threads park at safepoints (allocation and
  blocking calls) and the collector stops the world (`gc.cs` with two
  allocating workers). A thread computing > 50 ms without a safepoint still
  makes a collection give up.
- ABI: `COUNT` 76; setting keys 12-14 (both mirrors, both contract tests,
  `docs/abi.md`). Guide `docs/desktop-features.md` (+ `.id.md`).

### Changed -- `ask` answers with the local GGUF model; RustCLR 8500b96 (2026-11-22)

- **`ask PROMPT`** now runs the GGUF language model on every image
  (`/disk/STORIES.GGU`, 48 new tokens; `--steps`, `--temp`, `--cpu`, `--gpu`
  pass through) instead of the kernel's bigram toy. In a Terminal tab the
  answer streams in as a foreground job (Ctrl+C stops it); through
  `SHELL_RUN`, bz-link or ssh the shell waits and returns the answer (from
  the program's log, `applog::text_of`). `ask --bigram`, or a medium without
  the model, keeps the old model. `ask kernel` used to drop the first word of
  the prompt and refuse a one-word one; fixed.
- Self-test boot: `ask --cpu --steps 8 Once upon a time` must give the known
  greedy continuation -> `MILESTONE: ASK OK` (smoke: x86, ARM64, RISC-V).
- **RustCLR pin `187e842` -> `8500b96`** (Vibe_Runtime: .NET concurrency
  surface, swappable scheduler, sharded heap, nanosecond Stopwatch,
  RustNet.Concurrency, intrinsics). `CONFORM.DLL` rebuilt from that commit:
  **575 checks** (was 515); the smoke tests require `checks=575 failures=`.
- RustBCL now writes `System.Collections.Concurrent`, `System.Threading.Channels`,
  `SemaphoreSlim` and `ThreadLocal<T>` in C# (`RustBCL.Concurrent.dll`, built
  by its build script with the .NET SDK and embedded). clrhost turns on the
  `managed` feature; without it the new Conformance stopped at
  `could not resolve token` (`ConcurrentQueue<int>`). CI's build job installs
  the .NET 10 SDK for it.
- The NALAR boot demo types `ask --bigram kernel buitenzorg` into the
  Terminal: a GGUF `ask` there would be a foreground job holding the tab while
  the terminal self-test types into it.

### Added -- the OS's AI for app authors, Asisten AI, icons for every app (2026-11-21)

- **`Buitenzorg.AI`** (in `BZAPP.DLL`): managed C# reaches the local
  language model and the vision functions.
  - `LanguageModel.Load(path?, Accelerator)` with `Generate`, streamed
    `Begin(...).Next()` and `Stream(...)`, `CountTokens`, plus model facts and
    the speed of the last run.
  - `Vision.Edges / Grayscale / Histogram / Sharpness`; `ComputeDevice.Name`.
  - Off the device a deterministic simulated model answers, so `--selftest`
    runs on a PC.
  - Host side: `clrhost/src/aiapi.rs`, 13 natives. `llm.rs` gained a
    token-by-token `Stream`; `generate` is built on it, and the boot's
    `LLM OK` check still compares exact tokens.
- **UI scripts** (JS/TS/Python/C# script) have `aiload`, `aistart` +
  `ainext`, `aigenerate`, `aibackend`, `aiinfo`, `aispeed` (C# script:
  `Ai.*`).
- **Asisten AI** (`run masisten`, Start menu Kantor): streams the model's
  story with its speed and backend; a vision tab shows edges, grayscale, a
  brightness histogram and sharpness for the photos on `/disk`. Its 13-check
  self-test is part of the boot's managed suite.
- **Templates:**
  - Studio: three AI templates (JS, Python, C# script); the catalog grew to
    56.
  - MagicAppGen: `managed-ai` and `js-ai`. Jack has `GetApiReference("ai")`,
    and Run starts any script that calls `window(` with `run`.
  - VS Code / `bz new`: `ai-csharp` and `ai-js`. `bz new` now fills
    `__APPNAME__`, `__NAME83__` and `__BZROOT__` in template files and file
    names.
- **App icons:** 15 apps that only had a coloured letter tile now have an
  icon: Musik, Video, Perekam, Ular, Ranjau, Bata, Balok, Kartu, Konsol,
  Unduhan, Baca, Labirin, CHIP-8, Lompat Kodok and Asisten AI. They are
  drawn by `scripts/make-icons.py` (Pillow, no image generator), in the
  style of the earlier ones. `ICONS.BIN` now has 38 icons.
- **Marketing:** `docs/marketing/09-local-ai.png` and `10-crafted.png`.

### Fixed -- managed apps saw at most 128 files of a folder (2026-11-21)

- `FS_LIST` refused `max` above 128, and clrhost asked for exactly 128. The
  Raspberry Pi's `/disk` root holds about 120 files, so anything created after
  them was invisible to managed apps: Musik's library check failed on the Pi
  only.
- The kernel now accepts up to 4096 entries. Smaller requests behave as before.
- clrhost retries with a doubled buffer while the answer comes back full, and
  keeps the last good answer if an older kernel refuses the larger size.
- Musik's check now reports each step when it fails.

### Fixed -- `Thread.Join` stalling in managed apps (2026-11-21)

- Joining a thread that had just finished could take 30 s or more on the
  device; Pengaturan's font test worked around it with a flag.
- **Cause:** clrhost's heap, not RustCLR. `linked_list_allocator` walks its
  whole free list on every allocation and every free. An exiting thread drops
  its copy of the interpreter (thousands of frees) before it marks itself
  done. On a fragmented heap that took minutes: a PC replay of 160k small
  strings took 265 s, against 0.55 s with the system allocator.
- **Fix:** `clrhost/src/heap.rs` now serves blocks up to 4 KiB from 28 size
  classes (free lists in 64 KiB slabs). Only larger blocks use the list
  allocator. The same replay takes 0.39 s.
- RustCLR's Conformance (515) and ModernSyntax (35) pass on that allocator.
- Pengaturan's test is back to a plain `Thread.Join`, and it now checks that
  the join returns within 5 s.

### Added -- native C#: a reclaiming garbage collector and exceptions (2026-11-21)

- **Garbage collector** (`userland/hello-csharp/bzgc.rs`, in the startup
  shim): a non-moving mark-sweep collector behind `RhpNewFast` /
  `RhpNewArray`. It replaces the bump heap, which freed nothing until the
  program exited.
  - Memory: reserved address space, committed in 64 KiB blocks. Small
    blocks hold one size class (16 B .. 8 KiB) with allocated and mark
    bitmaps; larger objects take a run of whole blocks.
  - Roots, found conservatively: data + bss, plus the stack and the
    callee-saved registers. Arrays are scanned only when their MethodTable
    says they hold references.
  - Collections are skipped while the program has other threads alive.
  - `BzGC.Collect()` now really collects, with new statistics
    (`CollectionCount`, `LiveBytes`, `FreedBytes`, `SkippedCount`, ...).
  - `gc.cs` (`MILESTONE: GC OK`, x86-64 + ARM64): 128 MiB of garbage, 18
    collections, 187 MiB freed, peak committed 14 MiB, live data intact.
- **Exceptions** (`bzeh.rs`): `try` / `catch (T)` / `catch ... when` /
  `finally` / `using` / `throw;` all work, as do exceptions thrown inside
  catch and finally blocks, in generic code, through delegates and on
  worker threads.
  - Dispatch runs in two passes over DWARF CFI and NativeAOT's clause
    tables.
  - `bzexc.cs` (System.Exception and the usual types) is compiled into
    every program.
  - `await`, `.Result` and `Wait()` rethrow the exception of a faulted task.
  - `exc.cs` (`MILESTONE: EXCEPTIONS OK`, x86-64 + ARM64) runs 13 checks.
  - zerolib's own checks (null, bounds, division by zero, failed casts)
    still end the program instead of throwing.
- **New native build pipeline:** `bflat build-il` (C# -> IL) + the upstream
  **ILCompiler 8.0.26**. bflat switches the unwind and exception-clause
  tables off for zerolib; the upstream compiler emits them.
  `scripts/prepare-ilc.*` takes it from the NuGet cache or downloads it into
  `kernel/target/ilc`, SHA-256 pinned. The ILC flags include
  `--directpinvoke:libSystem.Native`, which bflat passed implicitly.
  - The four build scripts, the `desktop-csharp` SDK template and
    MagicAppGen's native builder now use it.
  - `tools/ZerolibPatch` now also adds `System.IDisposable` (`using`),
    renames zerolib's `RhpNewFast` / `RhpNewArray`, patches the reference
    assembly too, and drops the unused mscorlib reference Cecil adds (the
    C# compiler then found no core library).
  - The shim gained `strlen` and `__security_cookie` (ILC's stack guard);
    `user.ld` keeps `.eh_frame` and has a `PT_TLS` segment.
  - Program symbols keep their `<program>_` prefix (the IL goes to
    `il/<name>.dll`), and `crash.rs` skips ILC's `_lsda` labels.

### Added -- GPU compute and a local LLM (2026-11-20)

- **`COMPUTE_OP` (syscall 72, `COUNT` 73):** GPU buffers + GEMV for programs
  (`compute.rs`). The buffers are owned per process. A kernel CPU reference
  backend is always present; a GPU backend is used only after an exact GEMV
  self-test passes. Shell `compute [test|gpu|ref]`. Self-test markers:
  `MILESTONE: COMPUTE OK` on every kernel, and `MILESTONE: COMPUTE GPU OK`
  when a GPU backend passes.
- **V3D compute backend (Pi 4, untested on the board):** GEMV as a QPU
  compute job through the CSD (8 threads x 16 lanes, 8 loads in flight,
  butterfly lane sum). The kernel is generated by `scripts/v3d-compute.py`
  (py-videocore6 assembler); a job that hangs or faults resets the V3D.
- **Local LLM** (`userland/clrhost/src/llm.rs`):
  - GGUF v2/v3 reader (F32 / F16 / Q8_0 / Q4_0);
  - llama forward pass (RMSNorm, RoPE, GQA + KV cache, SwiGLU);
  - SentencePiece tokenizer;
  - greedy / temperature sampling;
  - matrix products on the GPU through `COMPUTE_OP` when there is a backend.

  Its output is token-for-token identical to a numpy reference on
  stories260K and stories15M-q4_0. `/disk/STORIES.GGU` (stories260K, MIT) is
  on every image. Run it with `llm [prompt]` or `run X.GGU`. Self-test:
  `MILESTONE: LLM OK`, which checks CPU against the reference, then CPU
  against `COMPUTE_OP`. Guide: `docs/ai-compute.md`.
- **3D timing:** `gfx3d time [reset]` splits a frame into the vertex stage,
  GPU submit and read-back, to find where Ruang 3D's frame time goes on the
  Pi. V3D vertex uploads and read-backs now copy whole words.

### Added -- 3D on the Raspberry Pi 4's GPU (2026-11-20, verified on the board)

- **V3D steps 2b-2e** (`platform/virt/v3d_draw.rs`): triangles through the
  real V3D pipeline -- a binning job (CT0) sorts primitives into tile lists,
  the render job (CT1) runs hand-assembled **QPU shaders** (coordinate,
  vertex, fragment and a texturing fragment shader, generated by
  `scripts/v3d-shaders.py`, whose encoder is cross-checked against
  py-videocore6) per tile. Colour per vertex, depth test in the tile buffer,
  textures through the TMU (UIF layout, nearest + repeat, multiplied by the
  vertex colour), alpha blending and wireframe. The 3D API (`gfx3d`) uses V3D
  as its native backend on a Pi when gfx3d's self-test passes on it
  (`MILESTONE: GFX3D NATIVE OK (V3D 4.2 ...)`), else stays in software.
  `gpu v3d` adds three read-back checks (triangle, Gouraud + depth, texture
  -> `MILESTONE: V3D 3D OK`); `gpu on` / `gpu cpu` present the desktop
  through a V3D copy job. **Verified on a Pi 4:** `GFX3D NATIVE OK (V3D 4.2:
  depth, culling, lighting, texture, cube ...)` at boot, `gpu v3d` 2/2 clear
  jobs + 3/3 3D checks (triangle ~0.5 ms incl. read-back). The first board run
  hung on the texture shader: like Mesa, a thread switch is now required
  between starting a TMU lookup and reading it (`ldtmu`). A hung or faulted
  job now resets V3D (bridges stopped, reset pulsed in PM_GRAFX, MMU
  reprogrammed) instead of leaving every later job hanging. `gpu on` (the
  desktop through V3D) is not verified yet.

### Added -- fonts (2026-11-20)

- **TrueType / OpenType fonts** (`font.rs`, every kernel): outlines and
  metrics from `ttf-parser`, anti-aliased coverage from `ab_glyph_rasterizer`,
  kerning from the `kern` table or GPOS pair adjustments, variable fonts (a
  weight axis gives Regular + Bold), quarter-pixel glyph positions (spacing
  like FreeType's), a 3 MiB glyph cache, fallback to another face or the
  bitmap font. The desktop (titles, Start menu, taskbar, managed apps) uses
  **Plus Jakarta Sans**, the terminal and text windows **JetBrains Mono** on
  the same 8 x 16 cell grid -- both SIL OFL, shipped in `/disk/FONTS` with
  their licences. The boot splash keeps the bitmap font (it draws inside the
  print path).
- ABI: syscall **`FONT_OP` (71)** (count / info / find / metrics / measure /
  install / remove / generation), draw op **14 `DRAW_TEXT_FONT`** (any face,
  any size, optional monospace cells), setting keys **10 `UI_FONT`** and
  **11 `MONO_FONT`**; `TEXT_METRICS` now reports the monospace grid cell.
- **Font catalog** (`assets/fonts/catalog.txt`, like fontist's formulas): 13
  families pinned to fixed commits with size + SHA-256 + licence. Terminal
  `font list|ui|mono|catalog|info|install|remove|add`; installing downloads
  over HTTPS through the Settings app (headless `--font-install`) and the
  kernel checks the SHA-256 and that the file is a font; licences other than
  OFL / Apache / MIT need `--accept-license`. PC: `bz font
  search|info|install [--device]` (`sdk/bz/FontCli.cs`, `bz font --selftest`
  in CI).
- **Pengaturan > Fon**: desktop and terminal font, a preview, the catalog.
- **Buitenzorg.UI** measures text in the real font (`Fonts.Measure`, `Fit`,
  `IndexAt`, `MeasurePrefix`, `TextBlock.WrapPx`); text boxes place the caret,
  selection and clicks by measured widths; `DrawingContext.MonoText` (code
  editor, Konsol) keeps the grid, `TextIn` draws in any face. The browser's
  page layout measures words with the font (`htmlpage.rs`). Script UI apps:
  `font()`, `textfont()`, `measure()`; Studio template *Pameran Fon*.

### Added -- video files, DOOM, HD Audio microphone (2026-11-20)

- **Video files:** Matroska / WebM and MP4 / QuickTime are demuxed in the
  host (clrhost `movie.rs`) and played by Video through
  `Buitenzorg.Media.Movie`. Pictures: **VP8** -- `vp8.rs`, a Rust port of the
  RFC 6386 reference decoder ("dixie"), checked bit-exact against ffmpeg on
  every frame of seven test clips -- or Motion JPEG. Sound: Opus and Vorbis
  (repackaged as an Ogg stream for the existing decoders), MP3, PCM. H.264 /
  AAC are reported as not decoded (patent-encumbered). Clips on every image:
  `KEBUN.WEB` (VP8 + Opus), `SENJA.MP4` (Motion JPEG + MP3).
- **C programs and DOOM:** `userland/c` is a C runtime (crt0, a small libc
  with files, heap and printf, an SDL2 subset) built with zig. DOOM
  (doomgeneric, GPL-2.0, its SDL2 backend unchanged) with the Freedoom IWAD
  runs on x86-64, ARM64 and RISC-V: `doom` in the Terminal, keyboard or
  gamepad. Fetched and built by `scripts/fetch-doom.*` / `build-doom.*`
  (pinned SHA-256s; nothing GPL in the repository); the self-test boot plays
  40 frames of demo1 (`MILESTONE: DOOM OK`).
- New syscall **`FS_READ_AT` (70)**: part of a file, so a program reads a
  large file in pieces instead of the kernel holding it whole
  (`FatVolume::read_range`, `vfs::read_at`).
- **Microphone on Intel HD Audio:** an input path (ADC <- mixer / selector <-
  microphone or line-in pin, bias, unmuted) on the first input stream; the
  recorder and `AUDIO_READ` work on HDA machines. The smoke test's NVMe boot
  now uses `intel-hda` + `hda-duplex` and requires playback and capture.

### Added -- media, games and 3D (2026-11-20)

- **2D game engine** in `Buitenzorg.Game` (`Engine.cs`): sprites from pixel-art
  strings or pictures, sprite sheets and animations, tile maps with box
  collision against tiles, a following camera, scenes, a 3x5 pixel font,
  `SaveData` and looping `GameMusic`. The canvas is drawn by three host
  natives (`PixFill`/`PixBlit`/`PixTiles`, clrhost `pix.rs`): a per-pixel loop
  in the interpreter is far too slow for this.
- **Lompat Kodok** (`mlompat`, Start > Hiburan): an original platformer made
  with it -- leaf platforms, dew drops, thorns, a snail, a flag, parallax,
  best time saved; keyboard or gamepad.
- **USB gamepads:** a generic HID report-descriptor parser (buttons, X/Y,
  hat switch, d-pad usages, report ids) plus the fixed Xbox 360 (XInput)
  report, mapped to one standard layout of raw key codes (`RawKey.PadA` ..
  `PadRight`) that arrive as ordinary key events. `MILESTONE: GAMEPAD OK`
  checks it with a sample descriptor and reports: QEMU has no gamepad model,
  and it has not been tried with a real pad yet.
- **CSS in Peramban:** `<style>` blocks, fetched `<link rel=stylesheet>`
  files and `style=""`; selectors by tag / class / id, compounds and
  descendants; color, background, border, bold / size, text-align, display
  none / block / inline, left indents. Engine in clrhost (`css.rs`), copy for
  .NET (`Css.cs`); new native `HtmlAddCss`.
- **glTF 2.0** in `Buitenzorg.Three` (`Gltf.cs`): .glb and .gltf (embedded or
  external buffers), the node tree with quaternions / matrices, several
  primitives per mesh, vertex colors, base-color materials with
  transparency. Textures, skins and animations are not read. Sample model
  `/disk/POHON.GLB` (`scripts/make-gltf-model.py`).
- **Physics and 3D audio** in `Buitenzorg.Three` (`Physics.cs`): spheres and
  boxes under gravity with bounce, friction and sleeping; sounds panned and
  attenuated by their position relative to the camera. Ruang 3D drops fruit
  with J.
- **Sound on ARM64 and RISC-V:** virtio-snd now streams the mixer (8 periods
  in flight) and records from its input stream, so music, games, Piano and
  the recorder work there (`VIRTIO SND STREAM OK`, `VIRTIO SND CAPTURE OK`).
- **Music library** in Musik (folders two levels deep, USB sticks, sorted,
  search box), **Now Playing** (a taskbar button whose app is sounding gets a
  note), **thumbnails** in Gambar.

### Fixed

- **ARM64: a new user program could start at a kernel address.**
  `bz_enter_user_thread` wrote ELR_EL1/SPSR_EL1 with interrupts unmasked; an
  IRQ between the two left ELR = the kernel PC it interrupted, and `eret` then
  entered EL0 there (seen once in CI as an "undefined instruction" crash of a
  Studio template). DAIF is now masked first.

- **Native C#: interface calls on types with references read the wrong
  table:** the startup shim took MethodTable flag `0x0020` for "optional
  fields" and skipped a pointer that bflat's ILC no longer emits (the bit
  means "has GC pointers"). Every lookup in the sealed-virtual table of a
  type that holds references and implements an interface (a struct with a
  reference field, an async state machine) read one slot off and faulted.
- `run /disk/X.ELF` was refused ("tidak dikenal") although the launcher
  takes any ELF path; the check now accepts one.
- `bz build-server --check` gave up after 16 s while the PC was still
  compiling on a busy machine; the check warms the .NET SDK first and waits
  up to a minute.

- **A killed thread came back to life:** a thread killed while it was inside
  a syscall on another CPU could still go to sleep afterwards (FUTEX_WAIT,
  timed waits, `block_while`), which overwrote its Finished state with
  Blocked. Once the kill had freed its address space, a timeout woke it and
  it returned to ring 3 in freed memory -- a user page fault after `kill`,
  then a kernel panic in the frame allocator (a corrupted free list). Seen
  when restarting a game; the blocking paths now refuse to block a finished
  task, and `kernel_exit` ends it.
- **ARM64/RISC-V kernel stack overflow:** syscalls there run on the task's
  kernel stack, which was 32 KiB; a deep syscall (Studio's script debugger)
  reached 30 KiB and, in CI's image layout, overflowed into the kernel heap
  (allocator panic). Task stacks are 96 KiB on those architectures, with a
  canary checked on every switch and a high-water report.

### Added
- **Permissions:** a package's programs may only use what its manifest asked
  for (`network`, `audio`, `devices`, `system`, `filesystem.write`); `bz perm`
  changes the grant; refused calls get the new error `DENIED` and are logged
  (`MILESTONE: PERMISSIONS OK`).
- **Hot reload:** `run APP.JS --watch` restarts a UI script in its window on
  every save (Studio's Run uses it); `bz deploy FILE --watch` from the PC.
- **`bz debug --remote`:** a console debugger on the PC for scripts (record +
  replay, breakpoints, variables) and native programs (the device's `dbg`).
- **Konsol:** a standalone terminal app -- tabs with their own folders,
  scrollback, ANSI colours, copy/paste, two font sizes, jobs.
- **System keys:** Print Screen saves the screen to `/disk/LAYAR` (shell
  `layar` too), volume up / down / mute change the sound card's volume with an
  on-screen display -- from any window (`MILESTONE: MEDIA KEYS OK`).
- **Packages in folders:** a `.bzpkg` may carry sub-folders (`bz pack` takes
  everything under `package/`, up to 4 levels); install creates them, remove
  and upgrade prune the ones left empty.
- **Shell:** `case ... esac` (glob patterns, alternatives), `local` variables
  restored when a function returns, and here-documents (`<<EOF`, `<<'EOF'`,
  `<<-EOF`) in scripts.
- **Downloads:** the **Unduhan** app (Start > Utilitas) -- a download manager
  with a queue, progress and speed, pause / continue (HTTP `Range`), and a
  list that survives a restart; `HttpClient.Download` streams a body straight
  to a file; new syscall **`FS_APPEND`** (68) appends to a FAT file without
  rewriting it (`Files.AppendAllBytes`, `Files.WriteAllBytes`).
- **WebSocket:** `Buitenzorg.Net.WebSocket` -- RFC 6455 client over `ws://`
  and `wss://` (TLS), text/binary messages of any length, fragments, pings
  answered, close handshake, and the server side for a `TcpServer`; checked by
  Peramban's self-test against its own echo server.
- **Sound recorder:** the **Perekam Suara** app records from the microphone
  (AC'97) and saves WAV files; new syscall **`AUDIO_READ`** (69), gated by the
  `microphone` permission, and `Buitenzorg.Media.Recorder`
  (`MILESTONE: AUDIO CAPTURE OK`).
- **Ogg Vorbis and Ogg Opus music:** decoded in the CLR host (`ogg.rs` +
  vendored no_std ports of stb_vorbis and a pure-Rust Opus decoder), within one
  step of ffmpeg's output; two original pieces (`LAGU6.OGG`, `LAGU7.OPU`).
- **MIDI music:** a small integer synthesizer in the CLR host plays Standard
  MIDI Files (General MIDI families, drums on channel 10, tempo changes);
  Musik plays `.MID`; an original piece (`LAGU5.MID`) on every image.
- **MP3 music:** the CLR host decodes MP3 (MP1/MP2/MP3) through `nanomp3`
  (a safe no_std port of minimp3); Musik plays `.MP3` files with their ID3v2
  title; `LAGU4.MP3` on every image.
- **FLAC music:** a no_std FLAC decoder in the CLR host (fixed / LPC
  predictors, Rice residuals, stereo decorrelation, 8-24 bit; bit-exact with
  ffmpeg) behind `AudioDecodeInfo` / `AudioDecodeInto`; Musik plays `.FLA` /
  `.FLAC` files, and every image carries an original FLAC song.
- **Comics:** Baca opens `.CBZ` archives -- one picture per page, natural
  page order (new natives `ZipEntrySize` / `ZipEntryInto`).
- **Signed packages:** `bz keygen` + `bz pack --sign` append an Ed25519
  signature to a `.bzpkg`; the device verifies it (a broken signature is
  always refused), names trusted keys with `bz trust add`, and `bz trust
  require on` refuses unsigned or untrusted packages (also from a repository).
- **Shell:** `$(command)` substitution (word-split when unquoted, nestable),
  `$((expr))` integer arithmetic, functions (`name() { ...; }`, arguments,
  `return`, recursion, `functions`), `echo -e`, `top` / `free` / `uptime`,
  `clip` / `paste`. Self-test `MILESTONE: SHELL SCRIPT OK` on every kernel.
- **System clipboard:** syscall `CLIPBOARD` (67: GET / SET / SEQ, 64 KiB),
  shared by every program and the Terminal (Ctrl+V pastes); managed
  `Buitenzorg.App.Clipboard`.
- **Text selection:** Shift + arrows / Home / End / PgUp / PgDn now reach
  programs as their own key codes (U+F720..), so `TextBox` (Buitenzorg.UI)
  and Studio's code editor select text -- also by dragging the mouse and with
  Ctrl+A -- and copy / cut / paste with Ctrl+C / X / V through the clipboard.
- **Terminal colours:** ANSI SGR codes (foreground, background, bright) are
  drawn in the Terminal and every text window.
- **USB hot-plug:** keyboards, mice, hubs and USB sticks can be plugged in
  and pulled out while the system runs -- root ports through xHCI Port Status
  Change events, ports behind USB 2.0 hubs through each hub's status-change
  endpoint. An unplugged device gives its slot and memory back (held keys are
  released); a stick plugged in later is mounted at `/usb0`, `/usb1`, ... and
  unmounted when it is pulled out. Shell `lsusb`. Smoke step `[hotplug]`
  (QEMU `device_add` / `device_del`).
- **async/await in native C#** (bflat zerolib): `bzasync.cs` supplies `Task`,
  `Task<T>`, the async method builders, awaiters and a single-thread event
  loop (`BzAsync.Run`: Yield, Delay, WhenAll, WhenAny, Task.Run, Result)
  -> `MILESTONE: ASYNC OK` on x86-64 and ARM64. The shim gained the x86-64
  `RhpByRefAssignRef` barrier.
- **Raspberry Pi 4: new kernels over the network** (R6): `bz pi update
  kernel8.img` uploads a kernel, boots it once through the firmware's tryboot
  flag (`pi tryboot`), guarded by the PM watchdog so a hang returns the board
  to the old kernel, checks it and keeps it (`pi promote`). Workflow
  `.github/workflows/pi.yml` for a self-hosted runner next to a board; guide
  `docs/raspberry-pi-ci.md`. Verified under QEMU raspi4b except the parts
  only the board has (the tryboot flag, the watchdog's timeout).
- **Raspberry Pi 4 GPU, step 2a** (`gpu v3d`, verified on the board): V3D
  powered through the SoC power manager (reset + AXI bridges, as Linux's
  bcm2835-power), its own MMU (4 MiB page table) and render-only jobs on the
  control list executor -- a render control list that clears an image and
  stores it to memory (23 us for 256x128), read back pixel by pixel.
- **Entertainment:** **Baca**, an e-book reader for EPUB and text (ZIP inflate
  in the host, chapters laid out by Peramban's page engine, pages, bookmarks;
  an original story `BENIH.EPU`), **Labirin Kebun**, a first-person maze
  game ray-cast in the host (`RayRender`), a **CHIP-8** emulator with two
  original programs and their assembler (`scripts/chip8asm.py`), the **Video**
  player (MJPEG + PCM in AVI, picture synced to the sound; an original clip
  `FAJAR.AVI`), and game mode: syscall `IDLE_INHIBIT` (66) holds off the
  screensaver while a game or song plays. New Start menu category Hiburan.
- **Sound mixer and music:** `mixer.rs` keeps one stream per program
  (converted to 48 kHz stereo, up to 2 s), mixes them at per-program
  volumes with saturation, and the PC drivers stream it through a ring
  (AC'97: 32 DMA buffers with a moving last-valid index; Intel HDA: 16
  cyclic pages behind the link position). Syscalls `AUDIO_WRITE` (62) and
  `AUDIO_APP_VOLUME` (63), shell `mixer`. `Buitenzorg.Media` (WAV parser with
  titles, `MediaPlayer`) and the **Musik** app; two original pieces are
  synthesized into every image (`LAGU1.WAV`, `LAGU2.WAV`). Boot checks
  `MILESTONE: MIXER OK` and `MILESTONE: AUDIO STREAM OK`.
- **Internet:** a DNS resolver in the kernel (`nslookup`, `ping NAME`), TCP for
  programs (syscalls `TCP_OP` 64, `DNS_RESOLVE` 65), and `Buitenzorg.Net` --
  `TcpConnection`, `TcpServer`, `TlsConnection` (rustls in the managed host,
  certificates checked against Mozilla's roots) and an HTTP/1.1 `HttpClient`.
  **Peramban**, the web browser: HTTP and HTTPS pages, links, images, history,
  local files. Boot check `MILESTONE: DNS OK`.
- **Pictures:** managed programs open BMP, PNG, JPEG (incl. progressive) and
  animated GIF through `Buitenzorg.Media.Picture`; the host decodes and scales
  (`imgdecode.rs`, natives `ImageInfo`/`ImageDecodeScaled`). The **Gambar**
  viewer gained zoom, panning, GIF playback and a slide show; three sample
  photos ship on `/disk`.
- **Games:** `Buitenzorg.Game` (`BZGAME.DLL`), a fixed-timestep 2D game
  framework on Buitenzorg.UI (raw key input with edges and axes, seeded RNG,
  collisions, particles, sound effects, high scores), and five original
  games: Ular (snake), Ranjau (mines), Bata (bricks), Balok (falling
  crates), Kartu (Klondike patience) -- Start > Permainan (the start menu
  grew a third row of cards). Syscalls `KEY_EVENT` (59), `KEY_STATE` (60)
  and `SLEEP_UNTIL` (61, ~1 ms); Buitenzorg.UI `Window.RawKeys` /
  `Control.OnKeyEvent`. `MILESTONE: KEY EVENTS OK`; every game has a
  self-test (Ular in the boot's managed suite).
- **bz-link over TCP and serial:** the deploy service also listens on TCP
  7070 and reads the PC's COM2, with the packets framed as
  `"BZ" | len | packet | CRC-32`; the client takes `tcp://HOST:PORT` and
  `serial://COM5[@baud]`. END carries a SHA-256 of the file (checked before
  it is written). An audit log (`/disk/DEPLOY.LOG`, `deploy log`) records
  every write, RUN, EXEC, KILL and refused pairing code with the time and
  the peer.
- **Per-program logs:** `applog.rs` keeps the last 8 KiB each program printed
  (also after it ended): shell `logs [APP|PID]`, PC `bz logs APP [-f]`.
- **Packages:** `bz publish PKG --repo DIR` (PC) and `bz rollback NAME`
  (device, `/disk/PKGHIST`); a repository index offers the newest of several
  versions of a package.
- **GDB stub:** memory writes (`M`), Ctrl+C / `dbg pause` (the next timer
  interrupt in the program makes it trap), and `kgdb PORT` -- read-only
  access to the running kernel's memory with `qOffsets`.
- **VS Code extension:** Connect / Deploy / Run / Logs commands over bz-link.
- **GDB remote stub for ring-3 programs:** `gdbserver PORT APP [args]`
  (`gdbstub.rs`) starts APP under the debugger and serves the GDB Remote
  Serial Protocol on TCP: registers in GDB's order on x86-64 / ARM64 /
  RISC-V, memory reads, software breakpoints, continue, step, kill,
  detach, `monitor` (`sym NAME`, else `dbg`). `debug.rs` gained raw
  register / memory requests. Tested by `bz gdb-check` (GDB's packets over
  TCP, smoke `[bzlink]`); a real GDB has not been run against it yet.
- **Remote C# build server:** `bz build-server [--port N]` on a PC compiles a
  project for the device (`dotnet build` against Buitenzorg.App/UI/Three) and
  answers with the assembly or with the errors as
  `error: FILE baris N: CSxxxx: ...`. Device: `rbuild.rs`, `bz buildsrv URL`,
  `bz build DIR [--run]` (HTTP POST; `repo.rs` gained `http_request`).
  Studio F5 on the managed C# template builds and runs it. Tests:
  `bz build-server --selftest` (CI), `--check` (smoke `[bzlink]`); Studio
  self-test 32 checks on the device.
- **Remote package repository:** `repo.rs` -- a minimal HTTP/1.0 client over
  `tcp.rs`, an index format (`BZREPO 1`: name, version, file, SHA-256,
  depends, title), dependency resolution (depth first, cycles refused) and
  part-wise version comparison. Device: `bz repo URL|off`, `bz update`,
  `bz search` (with the repository), `bz install NAME` (dependencies first,
  every download checked against the index), `bz upgrade`. PC:
  `bz repo serve DIR [--port N]`, `bz repo index DIR`, `bz pack --depends`.
  Tests: `MILESTONE: REPO OK`, `bz repo --selftest` (CI), `bz repo --check`
  (smoke `[bzlink]`).
- **Terminal tabs and job control:** up to 8 tabs in the Terminal window
  (Ctrl+T new, Ctrl+N/P switch, Ctrl+D closes, `tab [new|N|close]`), each
  with its own scrollback, working directory and variables (a
  `shell::ShellState` swapped in while its command runs). A program started
  from a tab is a job: its DEBUG_WRITE output shows in the tab; `run X`
  waits in the foreground (Ctrl+C ends it, Ctrl+Z backgrounds it), `run X &`
  starts it in the background; `jobs`, `fg [%N]`, `kill %N`. Self-test boot:
  `MILESTONE: TERMINAL TABS OK` on every architecture.
- **Per-app profiler:** `appprof.rs` samples one process from every timer
  interrupt on every CPU (user pc, or a kernel tick during its syscalls) and
  groups the samples by function with the ELF symbols kept for crash
  reports. Shell `prof app NAME [args] | pid N | show | stop | last`; host
  `bz prof APP [args] [--seconds N]` / `--pid N`. `crashme spin` (1.2 s in
  Hot, 0.3 s in Cold) is the boot check: `MILESTONE: APP PROFILER OK` on
  x86-64, ARM64 and RISC-V.
- **Debugger for UI scripts:** a script that opens a window (JS/TS/Python/
  C# script) runs as an app in its window while the debugger records its
  stops (`CLRHOST.ELF FILE --bzdebug LINES REPORT`); `script debug` answers
  `@dbgui PID FILE` and `script debug status PID FILE` returns the report
  once the app has ended. Studio (F6) and `bz dap` (VS Code F5) wait for the
  window to close, then replay the stops. The report format moved to
  `script::debug_report`, shared by the shell and the host. Studio self-test:
  31 checks on the device.
- **VS Code debugging on a running device (`bz dap`):** a Debug Adapter
  Protocol server in the `bz` CLI (`sdk/bz/Dap.cs`) over bz-link. Scripts
  (.js/.ts/.py/.csx) are uploaded and replayed from the kernel's recording
  debugger: line breakpoints, continue, step over/in/out, step back and
  reverse continue, call stack, locals/globals, hover, output, the runtime
  error as an exception stop. Native ELF programs go through `dbg`: function
  breakpoints, instruction step, step out, editable registers, the Debug
  Console passes text to `dbg`. The VS Code extension registers the
  `buitenzorg` debugger (F5 debugs the active file). Kernel: `dbg wait [ms]`.
  Tests: `bz dap --selftest` (simulated device, CI) and `bz dap --check`
  (smoke `[bzlink]`, x86: a script + crashme).
- **Script debugger + Studio integration:** JavaScript, TypeScript, Python
  (`script.rs`) and C# script (`csx.rs`) can run under a recording debugger
  -- at every breakpoint line (or every line) it keeps the line, the call
  stack, locals, globals (lists / dictionaries with their items) and the
  output so far (`script debug LANG FILE LINES|all`, `@dbg` records).
  Studio: F9 / click a line number = breakpoint, F6 = debug, a Debug tab
  with the stops, F10 / F11 walk forward / back, the line is marked in the
  editor. Script runtime errors now carry their line (`baris N: ...`), and
  TypeScript keeps its line numbers through the transpile.
- **Debugger for ring-3 programs** (`debug.rs`, shell `dbg`, every
  architecture): `dbg run APP` stops at the entry; `break` on a symbol or
  address, `cont`, `step`, `regs`, `set`, `mem`, `bt` (symbolized), `kill`,
  `detach`; a debugged program that faults stops there. Breakpoints are
  `int3` / `brk #0` / `c.ebreak` patched into the code page; the stopped
  program executes each request in its own task and address space. Step:
  x86 trap flag, ARM64 software step, RISC-V temporary breakpoints on every
  possible next instruction. Works from a PC through `bz run "dbg ..."`.
  x86 #BP/#DB now go through stubs that save every GPR (#BP callable from
  ring 3). `MILESTONE: DEBUGGER OK`.
- **Crash reports for ring-3 programs** (`crash.rs`, every architecture): a
  faulting program is still ended, and now a report -- the fault, pc / sp
  (+ link register), and a backtrace symbolized from the program's own ELF
  symbol table (kept at load; Rust v0 and legacy names demangled) -- goes to
  the log and to `/ram/CRASH/P<pid>.TXT` (`/disk/CRASH` without `/ram`).
  The backtrace scans the user stack for return addresses that follow a
  call instruction (no frame pointers needed). Shell `crash [PID|last]`.
  `CRASHME.ELF` (C#, x86 + ARM64) and `crashme` (Rust, RISC-V) fault three
  calls deep on purpose -> `MILESTONE: CRASH REPORT OK`. RISC-V user
  programs now keep their symbol table (`strip=debuginfo`).
- **bz-link: `bz` drives a running device** -- `bz device connect HOST CODE`,
  `bz deploy FILE|DIR` (upload to /disk and start it: programs and scripts
  `run`, `.SH` `sh`, packages `bz install` + run, a project folder is packed
  first; then the device log), `bz run LINE` (output + exit status),
  `bz shell`, `bz push/pull/ls/logs [-f]/kill`. The device side
  (`deploy.rs`, BZDP over UDP 7070) gained READ, EXEC and OUTPUT and starts
  at boot when `deploy on` was left on (`/disk/DEPLOY.CFG`) or QEMU passes a
  code (`-fw_cfg name=opt/buitenzorg/deploy,string=NNNN`). Replies were cut
  to fit the 1024-byte UDP payload limit (a 1 KiB READ chunk was silently
  dropped). Smoke step `[bzlink]`. Guide: `docs/bz-link.md`.
- **GC statics for native C# apps:** the `bzstart.rs` shim now runs NativeAOT's
  static initialization (walks the `__ReadyToRunHeader` GC-static region,
  allocates each static base object and copies its pre-initialized data) before
  `Main`. `static` reference fields, method-group → delegate conversions and
  lambdas (with captures) now work under zerolib — verified by `statics.cs`
  (`MILESTONE: STATICS OK`, x86-64 and ARM64). A `static readonly string` set
  from a literal still crashes the bflat compiler; use `const`.
- **Shell (Developer Workstation phase 1):** pipes `|`, redirection `>` `>>`
  `<`, `;` `&&` `||`, variables (`NAME=value`, `$NAME`, `${NAME}`, `$?`,
  `export`/`env`/`unset`), single/double quotes and `\` escapes, `*`/`?` globs,
  `.`/`..` in paths, and `ls` with several operands.
- **C# script (`.csx`)** -- `kernel/bzkernel/src/csx.rs`, a C# subset compiled
  to bytecode (locals in frame slots, names resolved at compile time) and run by
  a stack VM: methods and recursion, `List<T>`, `Dictionary<K,V>`, arrays,
  `foreach`, `switch`, `try/catch/finally`/`throw`, interpolated strings with
  formats, `Math`, string methods, `StringBuilder`, `Random`. `Fib(25)` 16x
  faster than the tree-walking JS interpreter. Console scripts run in the
  kernel (`csx FILE`, `script cs FILE`, 50M-instruction budget); UI scripts
  (`Ui.Window/Button/Text/...`) run in `CLRHOST.ELF` (`run FILE.CSX`). Studio:
  `.CSX` highlighting, F5, nine templates (42 in all). Guide:
  `docs/csharp-script.md`.
- **Forms in script UI apps:** `input(x, y, w, id [, placeholder])` (C#
  script: `Ui.Input`) is a text field -- click to focus, type, Backspace,
  Enter/Tab/Esc leave it -- plus `setinput`/`focus`, and text helpers in the
  interpreter (`int`/`parseInt`/`Number`, `indexOf`, `trim`, `upper`,
  `lower`). Ten new UI templates so every language has a form, a utility, a
  game and a drawing: sign-up form and Pomodoro timer (JS), currency converter,
  Pong and spirograph (TS), BMI calculator, number guessing and mandala
  (Python), address book and to-do list (C# script) -- 52 templates in all.
  `run mstudio --list` / `--export DIR` lists the catalog / writes every
  template's main file for trying it from the Terminal.
- **UI apps in JavaScript, TypeScript and Python:** a script that calls
  `window(...)` runs as its own process in `CLRHOST.ELF` (the kernel's
  interpreter compiled into the host, `scriptui.rs`) with an immediate-mode
  API -- `window`, `clear`, `rect`, `frame`, `gradient`, `line`, `circle`,
  `text`, `button`, `present`, `running`, mouse, `key`, `ticks`, `wait`,
  `random`, `rgb`. `run FILE.JS|TS|PY`, Studio F5, or a package entry. Eight UI
  templates in Studio (33 in all); Studio's self-test runs every template.
  Interpreter: a `Host` hook, hex literals, `chr`/`ord`/`substr`/`min`/`max`,
  and **`let`/`var`/`const` now declare a local** (they used to overwrite a
  variable of the caller with the same name). Guide: `docs/script-ui.md`.
- **Buitenzorg Studio** (`userland/clr-apps/MStudio`, `run mstudio`, desktop
  icon, Start menu → Kantor): an IDE inside the OS — project explorer, tabs, a
  code editor (line numbers, syntax colors for C#/JS/TS/Python/shell/JSON,
  undo/redo, auto-indent, find/replace, go to line), **Run (F5)** for
  JavaScript/TypeScript/Python/shell, Output, Problems (parse errors with their
  line, click to jump) and a Terminal panel; **25 project templates** across
  JavaScript, TypeScript, Python, shell, C#, packages and JSON. Self-test 23
  checks (`Studio: 23 checks, 0 failed`). Guide: `docs/studio.md`.
- **Syscall `SHELL_RUN` (58, ABI `COUNT` 59):** run a command line in the
  built-in shell and get its output (`Buitenzorg.App.Shell.Run`).
- **Script errors carry a line:** the interpreter reports parse/lex errors as
  `parse: baris N: ...`.
- Buitenzorg.UI: `Control.AcceptsTab` lets a control take Tab instead of moving
  the focus.
- **Native C#: casts, interfaces, arrays of references.** The shim implements
  the runtime's `RhTypeCast_*` helpers (casts, `is`/`as`, pattern matching,
  `switch` on types — before, a program with a cast did not even link),
  interface dispatch (`RhpInitialDynamicInterfaceDispatch`: dispatch cell ->
  DispatchMap -> vtable or sealed-virtual slot, x86-64 and ARM64) and a real
  covariant `RhpStelemRef`, so `object[]`, `Base[]` and `IFoo[]` arrays hold
  what C# allows (zerolib's own export is renamed by `tools/ZerolibPatch`; the
  C# build scripts now use a private patched bflat, `scripts/prepare-bflat.*`).
- **Buitenzorg.Bcl part 3** (`bzbcl3.cs`): `System.Func/Action/Predicate/
  Comparison`, `BzInterlocked`, `BzTimeSpan` ("c" format + parse), `BzGuid`
  (random v4, "D" format + parse) and LINQ over `BzList<T>` as extension
  methods (Where, Select, stable OrderBy + ThenBy, GroupBy, Distinct, DistinctBy,
  Sum/MinBy/MaxBy, Zip, Aggregate, ...). `bcl3.cs` -> `MILESTONE: BCL3 OK`.
- **Syscall `RANDOM` (57, ABI `COUNT` 58):** bytes from the kernel's ChaCha20
  DRBG (`bz_random` in the shim).
- **Shell scripts and aliases** (`bzsh.rs`): `alias`/`unalias`, `.SH` scripts
  (`sh`, `source`, `.`, or by name through `$PATH`) with `$0..$9 $# $@`,
  `if/elif/else/fi`, `for/do/done`, `while`, `exit`; `test`/`[ ]`; `which`/
  `type`; `/disk/PROFILE.SH` at terminal start; programs start by name.
  Guide: `docs/shell.md`.
- **Packages (`.bzpkg`, `bzpkg.rs`):** `bz install /disk/X.BZP` (SHA-256 of
  the archive and of every file, 8.3 names, no overwriting of system files or
  other packages' files, upgrades), `bz remove`, `bz info`, installed state in
  `/disk/PKGS.CFG` (registry installs too) restored at boot, packages in the
  App Store list; host `bz pack` / `bz inspect`; a sample `HALOPKT.BZP` on every
  image. `MILESTONE: BZPKG OK`. Guide: `docs/packages.md`.
- **Coreutils** (`coreutils.rs`): `cat grep head tail wc sort uniq tee cp mv
  mkdir rmdir touch find hexdump/xxd seq basename dirname true false env set
  export unset history`.
- **Terminal line editing:** caret, Left/Right, Home/End, Delete, Ctrl+A/E/U/K/W/
  L/C, history on Up/Down saved to `/disk/HISTORY.TXT`, Tab completion of
  commands and file names. Scrolling the terminal is PageUp/PageDown and the
  mouse wheel (Home/End now edit the line).

### Fixed
- CI: Ubuntu 26.04 runners split `qemu-system-riscv64` out of
  `qemu-system-misc`, so the strict RISC-V smoke leg failed as "skipped"; the
  workflow installs it.
- The backslash key (`\` and `|`) produced no character on any keyboard:
  pc-keyboard 0.7 decodes set-1 0x2B as `Oem7`, which its `Us104Key` layout
  does not map; the kernel now feeds it as `Oem5`.

## [1.0] — "Buitenzorg" — 2026-11-05

The stable x86-64 release. It boots on a physical PC -- a Dell Latitude 7290
(UEFI, from a USB stick): desktop, files on the stick, keyboard and touchpad,
sound, wired network, and the Intel GPU drawing the desktop and 3D. Not yet
verified on real Hyper-V, VirtualBox or VMware.

### Added
- **On-board Intel Ethernet (I217/I218/I219)**, verified on the Latitude 7290's
  I219-LM: DHCP and ping to the router. It took the Kaby Lake "Tx hang"
  erratum the right way round and keeping the transmit register's reset bits.
- **Intel blitter self-test** (`gpu blit`, GPU support step 2a): fills and copies
  rectangles on screen with the GPU's blitter engine and reports each step.
  On the Latitude 7290 the GPU filled 1024x512 pixels 40x faster than the CPU.
- **Textured 3D surfaces are lit on the Intel GPU** like in software (the
  texture is multiplied by the lighting).

### Fixed
- **Screensaver blinking with a 3D app open:** the app's frames no longer
  draw the desktop over the screensaver.

### Added (continued)
- **Terminal scrollback:** scroll back through earlier output with the mouse
  wheel or PageUp/PageDown (End, typing or Enter go back to the bottom);
  1000 lines are kept until `clear`.
- **3D on the Intel GPU** (GPU support step 3): the render engine draws
  triangles with color gradients, a depth buffer and textures (verified on the
  Latitude 7290 with `gpu render`), and becomes a backend of the 3D API, so
  apps like Ruang 3D are drawn by the GPU when its self-test passes at boot.
  Verified on the Latitude 7290: the self-test passes and Ruang 3D and Panen
  Buah 3D run visibly smoother.
- **The desktop reaches the screen through the Intel blitter** (step 2b): the
  CPU writes changed pixels to ordinary memory and the GPU copies them to the
  screen; `gpu cpu` / `gpu on` switch, and a failing GPU falls back to the CPU.
- **Intel GPU step 1 confirmed on the Latitude 7290** (`gpu`): the display plane's
  GGTT entry leads to stolen memory, which is exactly what the firmware's
  framebuffer shows through the aperture.
- **`ipconfig` tells why there is no network** (no card / unsupported card /
  driver error / link down / no DHCP answer) and **`netup`** tries again, e.g.
  after plugging in the cable.
- **Network commands in the terminal:** `ipconfig` (also `ifconfig` / `ip`:
  address, mask, gateway, MAC, device, frame counters), `ping <ip> [n]` (real
  ICMP echo with round-trip time), `arp`, `route`, `netstat` (TCP connections
  and listeners, UDP sockets), `hostname`, `nslookup` (says plainly there is
  no DNS client yet). They work over SSH too (`ssh status` and `ipconfig`
  typed over SSH used to hang the desktop: they waited for a lock the SSH
  session itself held).
- **Faster desktop drawing (G1, step 1).** The screen is updated per 64-pixel
  tile and only tiles that changed are written; covered parts of windows,
  shadows and app canvases are no longer drawn. A desktop frame costs ~3.5x
  less (x86 under QEMU: 786M -> 223M cycles). `prof` shows the tile counts.
- **Smoother pointer (G1, step 2).** Moving the mouse over the desktop now
  redraws only the cursor (about 50x less work per move than a full frame),
  and the desktop icons and taskbar are reused from the last frame when
  nothing about them changed.
- **Faster text and fills (G1, step 3).** Letters are drawn from a glyph
  cache and solid areas are filled with block copies: a desktop frame with
  three text windows composes ~20% faster, and every app's text benefits.
- **3D graphics (G3, first step).** Apps can draw 3D scenes. The kernel has
  a 3D renderer that works on every architecture: meshes, textures, depth,
  lighting (ambient, directional and point lights, highlights), fog,
  transparency and wireframe, behind one new syscall (`GFX3D`, 56). Managed C#
  apps use it through `Buitenzorg.Graphics3D` (meshes, textures, matrices) and
  `Buitenzorg.Three`, a scene graph in the style of ThreeNet / three.js
  (scene, nodes, box / sphere / cylinder / cone / torus / plane, OBJ models,
  Basic / Lambert / Phong materials, lights, cameras). The new **Ruang 3D**
  app (Start menu > Permainan, `run mruang`) shows a small garden you can
  orbit with the mouse or arrow keys; shell `gfx3d` shows what 3D resources are
  in use. GPU backends (virgl, Raspberry Pi V3D) come later.
- **Ready for a real PC (v1.0-rc1).** Buitenzorg now reads and writes its files
  on SATA (AHCI), NVMe and USB sticks, so a PC can boot from a stick and have its
  apps, icons and wallpaper. It only ever uses a disk with its own marker file, so
  the other disks in the machine are left alone. Intel e1000 network cards work and
  get an address by DHCP. Larger screens no longer run the kernel out of memory
  (tested at 2560x1440). A kernel panic now stays on the screen, and each boot saves
  its log as `BOOTLOG.TXT`. Tested on a QEMU machine built to resemble a modern PC;
  a physical PC is still to come, see `docs/install-hardware.md`.
- **Boots straight to the desktop.** A normal boot now skips every demo,
  test program and self-test and goes straight to the desktop: under QEMU
  the desktop is on screen ~7-10 s after QEMU starts (it used to take more
  than 3 minutes), and the kernel's own part is 0.2-1.5 s -- the rest is
  the emulated firmware and boot loader. A second pass made the kernel
  half its size (built for size: 3.1 -> 1.5 MB) and the PC desktop now
  appears ~4.5 s after QEMU starts (kernel part ~0.14 s; ARM64 ~0.12 s,
  RISC-V ~0.24 s), with faster disk reads (multi-sector IDE reads), a 32-bit
  display mode on QEMU's standard VGA and quicker CPU start-up. The wallpaper, sound, network
  (DHCP), USB and accounts load in the background behind the desktop. The
  full test boot is still there for the smoke tests and CI (QEMU
  `-fw_cfg name=opt/buitenzorg/selftest,string=1`, or
  `scripts/run-qemu.ps1 -SelfTest`); real hardware always boots normally.
- **3D on the GPU (G3 done).** With a 3D-capable virtio GPU (QEMU
  `virtio-gpu-gl`) the 3D API draws on the host's graphics card: the
  kernel still computes the vertices and lighting, the GPU does the pixels.
  Elsewhere the software renderer keeps working, with the same picture.
  `scripts/setup-virgl.ps1` prepares a QEMU that can do this on Windows.
  On a Raspberry Pi 4 the VideoCore VI GPU (V3D) is now switched on and
  identified at boot; drawing on it comes later.
- **Picking and a 3D game.** Apps can find the object under the mouse
  (`Renderer.Pick`, `Scene.Raycast`) and animate nodes (`Scene.Update`).
  New game **Panen Buah 3D** (Start menu > Permainan, `run mbuah`): catch
  the falling fruit, dodge the rocks. Ruang 3D shows the name of the object
  you click. Guide: `docs/graphics-3d.md`.
- **Fixed in the managed runtime (RustCLR `187e842`), found by the 3D work:**
  a struct's `ToString` that used its own fields crashed when called on a
  boxed value or through string concatenation; `MathF` and the `float`
  versions of `Math.Min/Max/Abs/Sign/Clamp` were missing; `List<float>.ToArray()`
  did not give a real `float[]`; and `GetType()` of an array said `Array`
  instead of e.g. `Single[]`.
- **Hardware cursor (G2).** With a virtio GPU the pointer is drawn by the
  GPU itself and only changed rows are transferred to it; on a Raspberry Pi
  the firmware's cursor plane is used when it answers (otherwise the desktop
  keeps its own cursor).
- **Only what changed reaches the screen (G1 done).** The compositor tracks
  which windows, icons, taskbar and cursor changed and sends only those rows
  to the display; window text uses the glyph cache, native apps' image
  blits are block copies, and a full redraw is split over two CPUs.
- **Boot watchdog.** If the boot prints nothing for two minutes, the kernel
  writes where the CPU is, the task table and, for each blocked thread of an
  app, where in the app it waits (serial log).
- **Fixed: the intermittent single-CPU boot hang in CI.** A `Monitor.Pulse`
  could be lost in the managed runtime (RustCLR, now `b97c88d`): a thread in
  `Monitor.Wait` missed a pulse sent right after it released the lock, so
  the Conformance test's `Thread.Join` never returned.
- **SSH server.** `ssh on` in the terminal starts an SSH-2 server on port 22
  (curve25519-sha256, ssh-ed25519 host key, chacha20-poly1305@openssh.com):
  `ssh administrator@<ip>` gives the Buitenzorg shell, `ssh ... <command>`
  runs one command. Off by default; it stays on across reboots once enabled.
- **User accounts.** Default account `administrator` / `ganteng@ku` (change
  it!). Pengaturan has a new **Pengguna** page: add, delete, change password,
  pick one of six Kebun Raya profile pictures. Passwords are stored as salted
  PBKDF2-HMAC-SHA256 hashes; changes need an administrator's password.
- **TCP** in the network stack (servers and clients), a kernel random number
  generator, and the cryptography SSH needs.
- **Folders.** The file system now has sub-folders on every drive, and
  **Berkas** can create folders and files, rename, move (also between `/ram`
  and `/disk`), delete and show properties (F2, Delete, Backspace = up).
- **Deploy from the Magic App Generator.** `deploy on [code]` lets the
  generator (redesigned, with a Perangkat panel) upload, run, watch and stop
  native, managed, Python, TypeScript and JavaScript apps over the network.
- **F1-F12** reach apps (F2 rename, F5 refresh in Berkas).
- **Date, time and region ("Tanggal & Waktu").** Click the clock on the
  taskbar: a live clock, a month calendar, set date and time, time zone (WIB,
  WITA, WIT, UTC and eight more), interface language (Bahasa Indonesia /
  English: the taskbar date follows) and a 12/24-hour switch. Settings are kept
  in `/disk/REGION.CFG`. The hardware clock is now read as UTC everywhere
  (the Pi's SNTP time too) and shown in the chosen zone, WIB by default.
- **Desktop buttons 1-4 on the taskbar** replace the small workspace dots.
- **Mouse wheel.** PS/2 (IntelliMouse), virtio and USB mice report the wheel;
  it scrolls lists, scroll views and the text editor of managed apps under the
  pointer (new `WHEEL` pointer event, ABI-compatible).
- **Catatan saves by itself** 1.5 s after you stop typing and when you switch
  notes -- no more lost edits without Ctrl+S.
- **New app icons** for Pengaturan, Tanggal & Waktu, Galeri Kontrol and Lab
  Perangkat (they borrowed other apps' icons or had none).
- **Boot splash.** After the first lines of boot text, an opening screen
  takes over: the Kebun Raya artwork (`assets/splash/splash.jpg`, shipped as
  `/disk/SPLASH.BMP`), the BUITENZORG title, a progress bar that advances with
  every boot milestone and the current boot step underneath. The boot demos'
  windows no longer flash up mid-boot and log lines no longer scroll the
  screen; the desktop appears once, when everything is done. The milestone
  count of the last boot is kept in `/disk/BOOTPROG.TXT`, so the bar is
  accurate from the second boot on. Same on PC, ARM64, RISC-V and the Pi.
- **Raspberry Pi 4: sound on the headphone jack and over HDMI.** The 3.5 mm
  jack plays the test tone, Piano notes and other sounds; so does a display on
  HDMI0 that takes audio (a monitor without speakers sends it to its own audio
  jack). Both play at once. Settings' volume applies. Verified on a real Pi 4.
  Very short sounds may only click on HDMI: a display needs a moment to lock
  onto a new audio stream.
- **`tone <Hz> <ms>`** in the terminal plays a tone (for example `tone 440 3000`).
- **Picture viewer, Paint and Piano you can use.** *Gambar* shows the pictures on
  `/disk` (the wallpapers, `PHOTO.BMP`) fitted to its window; *Paint* draws with
  the mouse in eight colours and five brush sizes, with undo; *Piano* plays one
  octave from the mouse or the keyboard (A-K, black keys W E T Y U). They are in
  the Start menu under Multimedia and in *Managed Apps*, on every computer.
- **Settings app.** *Pengaturan* changes the theme, wallpaper, screensaver (and
  how long the desktop waits before it starts), window animations, cursor size
  and the sound volume, and the desktop changes at once. Open it from the Start
  menu, the right-click menu or *Managed Apps*.
- **Right-click menu on the desktop**: Settings, next wallpaper, change theme,
  tidy windows, Files, Task Manager, all apps.
- **The Start menu and desktop icons open apps you can use.** Calculator, 2048,
  Tic-Tac-Toe, Clock, Task Manager, Files and Notes now open the interactive
  versions, on every computer (they used to open demo programs that closed
  straight away). The demo programs still run from the terminal (`run calc`).
- **Raspberry Pi 4: GPIO, I2C, SPI, serial ports, LEDs and board sensors for
  apps.** A library with the same API for managed apps (`Buitenzorg.Devices` in
  `BZAPP.DLL`, shaped after .NET IoT; a simulated board when run with `dotnet` on
  a PC) and native apps (`bzhw.cs`). It reads the board's built-in sensors (SoC
  temperature, clocks, voltages, under-voltage and throttling) and switches the
  green and red LEDs. Two samples: **Lab Perangkat** in *Managed Apps* (live
  temperature chart, LEDs, GPIO table, I2C scan, SPI and serial loopback tests)
  and the console program **hwdemo**. Guide: `docs/raspberry-pi-io.md`.
- **Raspberry Pi 4: the clock runs and is set from the internet.** The Pi has no
  battery-backed clock, so the time stood still at 1970-01-01. The clock now
  runs from the kernel's build time and is set from an internet time server at
  boot when the network cable is in (WIB).
- **USB keyboards and mice.** A new USB stack (xHCI host controllers, USB 2.0
  hubs, keyboards and mice) works on PCs and, through the PCIe bus and the VL805
  controller, on the Raspberry Pi 4. Plug the devices in before power-on.
  Verified on a real Pi 4 with a full-speed keyboard and a mouse; low-speed
  keyboards don't work yet on the Pi.
- **Raspberry Pi 4: Ethernet.** The Pi's Gigabit Ethernet port works: the
  kernel asks the router for an address (a new DHCP client, which also serves
  virtual machines' network cards) and reaches it. Verified on a real Pi 4.
- **Raspberry Pi 4: restart, shut down and sleep work.** Restart and shut down
  go through the Pi's watchdog, since the Pi has no firmware power interface on
  this boot route. After shut down the red LED stays on: the Pi can't cut its
  own power.
- **Raspberry Pi 4: the SD card is `/disk`.** A new SD card driver (SDHCI, the
  Pi 4's EMMC2 slot) mounts the card the Pi booted from, read-write. The
  wallpaper, the app icons, the C# programs and the managed apps now load from
  the card. The card image carries all the `/disk` files and is 128 MiB.
  Verified on a real Pi 4 with a 32 GB card.
- **Typing over the serial cable.** Characters typed into a terminal program
  connected to the serial port go to the desktop terminal or the focused app,
  including arrow keys. On a Raspberry Pi 4, which has no USB keyboard support
  yet, this is how you use the desktop.
- **Raspberry Pi 4: the desktop on HDMI, on all four cores.** The ARM64 kernel
  boots on a real Raspberry Pi 4 (tested on an 8 GB Model B) and on QEMU's Pi 4
  machine, shows the desktop on the HDMI screen and uses all four cores. Flash
  `dist/buitenzorg-rpi4.img` to an SD card. There is no keyboard, mouse or SD
  card access on the Pi yet. See
  [docs/install-raspberry-pi.md](docs/install-raspberry-pi.md).
- **Managed Apps and a new UI toolkit.** The desktop has a **Managed Apps**
  icon that opens a folder of apps written in ordinary .NET C#: a calculator
  with history, 2048, notes, a file browser, a task monitor, XOX, a clock with
  stopwatch, timer and calendar, and a gallery of every control. They are built
  on **Buitenzorg.UI**, a toolkit modelled on Avalonia: styles with selectors
  and hover/press states, color transitions, data binding, commands, Grid and
  the other panels, menus, flyouts, tooltips, dialogs, notifications, and a
  light and a dark theme. See [docs/managed-apps.md](docs/managed-apps.md).
- **Apps can use the mouse.** A window now receives clicks, drags and pointer
  movement over its content; before, apps could only read the keyboard. Arrow,
  Home, End, Page and Delete keys and Ctrl+letter shortcuts now reach apps too.
- **Windows can be drawn with rounded corners, gradients, bold and large text,
  and translucent shadows,** and sized by their content area.
- **Accented Latin text and symbols** such as × ÷ ° ± now display.
- **Preemptive multi-process ring 3 (increment 1).** Several ring-3 programs
  run at once, timer-preempted, each in its own address space (`aspace.rs`:
  two private page directories per process covering the 2 GiB user half,
  swapped in the shared PDPT on a switch). Per-task SYSCALL stack + TSS rsp0 +
  FXSAVE state; spawn/kill; a ring-3 #PF/#GP ends only the faulting program;
  the desktop and the shell's `run` launch apps as processes; `KEY_READ`
  follows window focus. `mproc.cs` + `multiproc_demo` → `MILESTONE: MULTIPROC
  OK`, with a negative control (fails with ring-3 preemption disabled).
- **Process control (increment 2).** Closing a process's last window ends it;
  shell `ps` / `kill <pid>`; an idle `KEY_READ` yields the CPU for spawned
  processes instead of spinning.

- **Multi-arch M0 (increment 1): HAL boundary.** x86 CPU code moved to
  `src/arch/x86/`, PC port-I/O devices to `src/platform/pc/`; generic code uses
  the `arch::cpu` facade; `scripts/check-arch-boundary.sh` enforces it in CI
  (paging, context switch and boot glue are the remaining allowlisted files).
- **Multi-arch M0 (increment 2): context-switch HAL.** `arch::context`
  (`FpuState`, `prepare_stack`, `switch`) holds the x86 FXSAVE + stack-switch
  assembly; the scheduler (`task.rs`) is now architecture-neutral.
- **Managed C# (increment 3): windows, and starting managed apps like any
  other.** Managed C# apps can open windows, draw shapes, text and images, and
  read the keyboard through a small `Buitenzorg.App` library. `run <name>`,
  `run file.dll` and the Start menu start them; the Start menu has a managed
  analog clock, "Jam C#", that keeps time on a background thread and closes on
  Esc.
- **Managed C# (increment 2): real threads.** Managed programs can start
  threads, use `lock`, `Monitor.Wait`/`Pulse`, `Task.Run`, `Parallel` and
  `async`/`await`, and the garbage collector stops every thread safely. RustCLR's
  conformance suite (488 checks) passes on ARM64 and RISC-V; on x86 under
  emulation one timing-only check is too slow. Two new system calls: a futex
  wait with a timeout and a nanosecond clock.
- **Managed C# (increment 1): RustCLR as a second way to run C#.** Next to
  the native bflat apps, Buitenzorg now runs ordinary `dotnet build` programs
  unmodified on RustCLR, our Rust re-implementation of the .NET runtime, with
  a real garbage collector: generics, LINQ, lambdas, exceptions, strings and
  collections all work. The same program runs on x86-64, ARM64 and RISC-V --
  the first C# on RISC-V.
- **Multi-arch M5: CI matrix.** Every push now builds the kernels for
  x86-64, ARM64 and RISC-V once and boots each architecture in its own CI job
  with the same milestone checks; a job fails if it would have skipped one of
  its own boots, and every boot log is kept for download. The x86-64 UEFI and
  Limine boots run in CI for the first time.
- **Multi-arch M4 (increment 6): SMP on RISC-V -- the RISC-V port is
  complete.** Secondary harts start through the SBI firmware and join the
  shared scheduler; processes run in parallel on every core (4 copies of a
  CPU-bound program on 4 harts at once). Page-table changes are flushed on all
  harts, and idle harts are woken by inter-processor interrupts.
- **Multi-arch M4 (increment 5): the full kernel and the desktop on RISC-V.**
  RISC-V now runs the same kernel as the PC and ARM64: the window system and
  the interactive desktop (keyboard, mouse, terminal, Start menu), the
  network, the shell, packages, and the JavaScript / TypeScript / Python
  runtime. RISC-V apps can open windows and start other programs. Shutdown
  and restart go through the SBI firmware.
- **Multi-arch M4 (increment 4): disk, clock, display and device interrupts on
  RISC-V.** The RISC-V kernel now mounts `/disk` from a virtio disk (read and
  write, through the same FAT code as the PC) and loads its programs from it,
  reads the date and time from the board's clock, shows its screen through
  virtio-gpu, and receives device interrupts through the PLIC.
- **Multi-arch M4 (increment 3): programs and processes on RISC-V.** RISC-V
  user programs (written in Rust for now -- the C# compiler has no RISC-V
  target yet) run as real processes under the same scheduler as on the PC and
  ARM64: two programs share the CPU through timer preemption, a program can
  start threads, and threads can wait on each other with a mutex. Every
  program's memory is returned when it exits.
- **Multi-arch M4 (increments 1-2): the RISC-V port starts.** The same
  kernel source now also builds for 64-bit RISC-V and boots on QEMU `virt`
  (OpenSBI, edk2, Limine): serial console, Device Tree, paging with an address
  space per process, the timer, kernel-thread switching, and user-mode
  programs calling the kernel with `ECALL` -- a faulting program is ended
  without taking the kernel down.
- **Multi-arch M3 (increment 9): SMP on ARM64 — the ARM64 port is complete.**
  Secondary CPUs start through PSCI and join the shared scheduler; processes
  run in parallel on all cores (4 copies of a CPU-bound program on 4 CPUs at
  once), with per-CPU interrupt controllers and timers.
- **Multi-arch M3 (increment 8): the interactive desktop on ARM64.** The
  desktop session loop is now shared code; on ARM64 the terminal takes typing
  from a virtio keyboard, the pointer comes from a virtio tablet, and the live
  desktop is shown through virtio-gpu.
- **Multi-arch M3 (increment 7): the whole kernel on ARM64.** Every generic
  subsystem of the PC kernel — syscalls, app launcher, window manager, shell,
  network, packages, VMM, scripting — now builds and runs on ARM64 unchanged,
  with PSCI power, virtio input/net and a pointer driver as the ARM platform
  parts. C# GUI apps (Calculator, 2048, the UI toolkit, Drawing, XOX) run on
  ARM64 and are composited into a desktop frame. A small tool patches the
  arm64 zerolib with the division-overflow helper bflat's code generator needs.
- **Multi-arch M3 (increment 6): disk, clock and display on ARM64.** A
  virtio-mmio transport lets the existing virtio drivers run on ARM64: `/disk`
  is mounted from a virtio disk through the shared FAT and VFS code (read and
  write), programs are loaded from it, the PL031 clock dates files, and
  virtio-gpu shows frames (`ARM64 DISK OK`, `ARM64 RTC OK`, `VIRTIO GPU OK`).
- **Multi-arch M3 (increment 5): processes and threads on ARM64.** The
  scheduler and process registry are shared with x86 unchanged; programs run
  as preemptively scheduled processes, two CPU-bound C# programs share the CPU
  through timer preemption with their own FP state and memory, and ring-3
  threads and futex mutexes work (`ARM64 MULTIPROC OK`, `THREAD OK`,
  `SYNC OK`).
- **Multi-arch M3 (increment 4): C# apps on ARM64.** The C# programs are
  compiled by bflat for linux-arm64 and linked with an ARM64 build of the
  runtime shim; Limine hands them to the kernel as boot modules and the
  generic ELF loader runs them in user mode. `Hello from C#!` and the C#
  runtime tests (mmap, managed heap growth, reserve/commit) pass on ARM64.
- **Multi-arch M3 (increment 3): threads and user mode on ARM64.** Kernel
  threads switch with their own FP/SIMD state, and programs run in EL0 in
  their own address space, calling the kernel with `SVC` and exiting back to
  it; a program that touches kernel memory is terminated on its own
  (`ARM64 CONTEXT OK`, `ARM64 EL0 OK`).
- **Multi-arch M3 (increment 2): memory on ARM64.** The generic frame
  allocator, paging context and kernel heap run on ARM64 over a new AArch64
  paging layer (TTBR1 kernel half, TTBR0 user half), and every process gets its
  own TTBR0 address space (`ARM64 MEMORY OK`, `ARM64 ASPACE OK`).
- **Multi-arch M3 (increment 1): the ARM64 kernel boots.** The kernel crate
  builds for `aarch64-unknown-none-softfloat`; Limine loads it on QEMU `virt`
  (UEFI). It installs its exception vectors, reads the live Device Tree,
  maps the PL011 console and the GICv3 into the MMU, and takes timer
  interrupts at 100 Hz (`MILESTONE: ARM64 BOOT OK`, smoke step `[arm64]`).
  The x86 kernel moved to `pc_main.rs`; `main.rs` picks the architecture.
- **Desktop: `tile` / `tutup` shell commands; console no longer scrolls the
  desktop.** `tile` arranges the current workspace's windows side by side,
  `tutup` closes them (except the terminal). Kernel log lines printed after the
  desktop came up used to scroll the framebuffer, shifting the desktop up and
  leaving log text under the taskbar; they now go to serial only. The
  wallpaper screenshots were retaken with different apps open on each.
- **Multi-arch M2: virtio drivers — blk, input, net, gpu, sound.** A generic
  virtio core (split virtqueues, feature negotiation) over the modern
  virtio-PCI transport. The whole OS boots from a virtio-blk disk; virtio
  keyboard and tablet drive the desktop; virtio-net replaces the loopback
  device (ARP + ping of QEMU's gateway, local traffic still works); virtio-gpu
  mirrors the desktop pixel for pixel; virtio-snd plays a test tone. New smoke
  step `[virtio]` with all five devices. Fixed on the way: the AC'97 driver
  claimed a virtio sound card (same PCI class).
- **Multi-arch M1 (increment 2): Limine boot — M1 complete.** The same
  kernel ELF boots through the Limine protocol (base revision 6, requests
  declared in `arch/x86/limine.rs`): higher-half load, no identity map,
  HHDM-relative RSDP. `bzimage` builds `buitenzorg-limine-uefi.img` (MBR + FAT
  partition with Limine, the kernel and all /disk files) when
  `scripts/fetch-limine.*` has fetched the pinned Limine v12.9.3 binaries; a
  new `[limine]` smoke step boots it to READY on 2 CPUs with /disk and
  processes, reaching the same milestones as the IDE boot.
- **Multi-arch M1 (increment 1): boot-protocol HAL + Device Tree.** The
  `bootloader` crate is confined to `arch/x86/boot.rs`, which converts its
  hand-off into a neutral `boot::BootInfo` (memory map, framebuffer,
  ACPI RSDP / DTB, physical-memory offset); the boundary check forbids
  `bootloader_api` elsewhere. New `dtb.rs` parses flattened Device Trees and
  discovers RAM, CPUs, UART, interrupt controller, timer, virtio-mmio slots and
  PSCI — verified against real QEMU `virt` trees for aarch64 and riscv64, with
  malformed blobs rejected (`MILESTONE: DTB OK`).
- **Multi-arch M0 (increment 3): paging HAL — M0 complete.** `arch::paging`
  maps/unmaps/protects pages with neutral `Flags { write, user, exec }` and
  `u64` frames, and answers the ring-3 access check used by syscall pointer
  validation. `memory.rs` is generic policy (frame allocator `alloc`/`free`,
  mmap arena, validation); the ELF loader, kernel heap and boot path go
  through `MemCtx`, which is now installed before the heap; `aspace` (the
  PDPT-swap model) moved to `arch/x86`. The boundary checker's allowlist is
  empty. The kernel heap is now mapped non-executable.
- **Desktop UI/UX overhaul.** New default theme "kebun" (from the lotus-pond
  wallpaper: moss glass panels, mist text, a single lotus-pink accent, pollen
  time). The start menu is organised by category (Kantor, Multimedia,
  Permainan, Utilitas, Pengaturan) with a leaf-colored rail, icon cards, the
  date, and Sleep/Restart/Shut down; Wallpaper and Tema are system actions.
  Glass taskbar with a leaf Start button, quiet window labels and a date +
  time tray; Bold/24 px type for hierarchy; legible desktop icon labels. The
  session starts tidy: frozen boot-demo windows are closed and the terminal
  opens fresh next to a Tips card.
- **App icons.** Ten AI-generated icons in one style (files, editor, calc,
  store, image viewer, clock, piano, 2048, task manager, paint) replace the
  identical placeholder tiles on the desktop and in the start menu. `bzimage`
  packs them (44 px + 18 px, anti-aliased rounded alpha) into
  `/disk/ICONS.BIN`; without `/disk` each app gets its own colored tile.
  `MILESTONE: ICONS OK`.
- **Eight official wallpapers.** AI-generated artwork (nature — the default,
  Bogor Botanical Gardens at dawn — futuristic, city, art, surreal, imaginary,
  space, minimal) in `assets/wallpapers/`; `bzimage` converts them to 800×450
  BMPs on `/disk`, the kernel resamples once (bilinear) and caches. `bg list` /
  `bg <name>`; `MILESTONE: WALLPAPERS OK`; gallery in the README and docs.
- **Processes, network, packages and audio without the BKL.** PROC_SPAWN,
  PROC_WAIT, NET_*, PKG_* and AUDIO_* run under their subsystems' own locks.
  PROC_WAIT decides "child still alive?" and blocks in one step under the
  scheduler lock, so a child exiting on another CPU cannot be missed (SMPPROC
  workload; a deliberately racy variant hangs and fails the test).
- **Fixed: rare UEFI hang/fault in the scheduler demo.** New tasks started with
  interrupts enabled while still finishing the context switch; a timer tick
  there (kernel preemption, demo only) could switch away holding the scheduler
  lock or corrupt the BKL ticket order. Tasks now start with interrupts off.
- **Syscalls with interrupts on; files without the BKL.** A 4-CPU livelock
  (CPU 0 spinning with interrupts off froze the PIT tick count) led to serving
  every syscall with interrupts enabled and to coalescing presents. FS_LIST /
  FS_READ / FS_WRITE run without the BKL under the VFS mount lock (SMPFS
  workload). Process arguments are recorded before the child can be
  scheduled (on SMP it could start reading them on another CPU).
- **Parallel threads.** Threads of one process run on several CPUs at once.
  The ring-3 runtime became SMP-safe: the heap allocator is locked,
  `bz_mutex_lock` uses a compare-and-swap (it was a plain read-then-write),
  and new `bz_atomic_add` / `bz_atomic_add32` / `bz_atomic_cas32` exports
  replace racy shared-counter updates. `PTHREAD.ELF`: `MILESTONE: SMP THREADS
  OK` (4 threads on 4 CPUs at once; disabling the heap lock makes it detect
  overlapping allocations).
- **I/O APIC.** Device interrupts are routed through the I/O APIC (MADT +
  ISA overrides) instead of the 8259, which is now masked; handlers EOI the
  Local APIC. The PIT stays on CPU 0, keyboard and mouse go to another CPU.
  Self-test raises real keyboard/mouse IRQs through the 8042 (0xD2/0xD3) and
  checks the CPU that handled them: `MILESTONE: IOAPIC OK`.
- **SMP increment 5: fine-grained locking.** Memory-management, scheduler
  and console syscalls run without the Big Kernel Lock, in parallel on all
  CPUs. The "from ring 3" pointer-validation flag became per-task (it was
  global); TLB shootdowns no longer happen under a lock and frames are freed
  only after every CPU acknowledged; futex check-and-block is atomic under the
  scheduler lock. The window system (WIN_*, KEY_READ, FB_INFO), process registry (PROC_LIST,
  PROC_ARGS, SYS_STAT) and CLOCK_RTC followed (the CMOS port pair got its own
  lock). The WM lock was then split: each window canvas has its own lock and a
  compose works on a snapshot, so apps keep drawing while another CPU
  composes. New test programs SMPSYS and SMPGUI: `MILESTONE: SMP FINELOCK OK`
  (4 syscalls in the kernel at once with `-smp 4`, BKL waits ~4000 -> ~8,
  throughput x2.25).
- **SMP increment 4: symmetric SMP kernel.** Every CPU runs the same
  scheduler and executes kernel code: syscalls are served on the CPU that made
  them and kernel tasks run on any core, serialized by a Big Kernel Lock (FIFO
  ticket lock, dropped in ring 3, while idle and across context switches).
  Each CPU has an idle task; user-space mappings go through the running CPU's
  page tables; the exit context lives in the task. `MILESTONE: SMP KERNEL OK`
  (kernel tasks on all 4 CPUs with `-smp 4`, syscalls served on the APs).
  Replaces the asymmetric design of increment 3.
- **SMP increment 3: ring-3 processes run on every core.** Asymmetric
  multiprocessing: the kernel stays on the boot CPU, user programs run in
  parallel on the APs. Tasks move to an idle AP when they return to ring 3 and
  come back for syscalls, faults and kills; hand-offs only complete after the
  task's context is saved. Each AP has its own page-table root, SYSCALL entry
  stub and TSS stack; TLB shootdowns follow unmap/mprotect; a dead process's
  address space is freed only once none of its threads is on an AP. Threads of
  one process are still serialized. `MILESTONE: SMP SCHED OK` (3 APs busy at
  once with `-smp 4`); the IDE smoke boot now uses 2 CPUs, plus a 1-CPU run.
- **SMP increment 2: per-CPU state, AP interrupts, IPIs.** Each AP gets its
  own GDT + TSS (private double-fault and ring-0 stacks), loads the IDT, and
  runs a 100 Hz Local APIC timer calibrated against the PIT; per-CPU state is
  found by LAPIC id (`arch::cpu::id()`). IPIs: ping and a broadcast TLB
  shootdown with acknowledgement. `MILESTONE: SMP PERCPU OK` (required on the
  AHCI and UEFI smoke boots); shell `cpu` lists per-CPU counters. The APs still
  run no tasks.
- **SMP increment 1.** CPUs discovered from the ACPI MADT; the BSP's Local
  APIC enabled; every AP started with INIT-SIPI-SIPI through a real-mode ->
  long-mode trampoline at 0x8000 (temporary page tables with an identity map;
  memory below 1 MiB is never allocated) and parked → `MILESTONE: SMP OK`
  (3 APs online with `-smp 4`; smoke boots AHCI and UEFI with 2 CPUs). The
  scheduler is still single-core.
- **Every app is a process.** `app::run_named` (the boot demos) is now spawn +
  blocking wait instead of running the app on the launching task, so no app
  shares the boot task's privilege stack any more and every app can be killed;
  the "attached" mode is gone.
- **Frame reclamation.** The frame allocator has an intrusive free list; a dead
  process's pages, page tables and directories go back to it (`aspace::destroy`),
  and `MUNMAP` frees frames too. `multiproc_demo` requires 0 frames leaked and 0
  growth over 20 spawn/exit cycles.
- **Spawn + argv + wait from ring 3.** New syscalls `PROC_SPAWN` (40),
  `PROC_WAIT` (41, a real blocking wait woken on exit) and `PROC_ARGS` (42);
  `COUNT` = 43, both ABI mirrors + contract tests + `docs/abi.md` updated.
  `BzProcess.Start/WaitForExit/GetArgs`; shell `run <app> <args>`.
  `proctest.cs` → `MILESTONE: PROCCTL OK`.
- **Persistent `/disk`.** ATA PIO sector writes + cache flush; generic FAT12/16/32
  writing (cluster allocation, every FAT copy, timestamps, old chain freed after
  the new entry is written, delete, free space, FAT32 FSInfo invalidated);
  `/disk` mounted read-write; shell `echo > / >>`, `rm`, `df`; the Editor saves
  to `/disk/NOTE.TXT`. A boot counter survives reboots; the smoke test finds the
  written bytes inside the host image → `MILESTONE: DISK WRITE OK`.

### Fixed
- **Raspberry Pi 4: an I2C scan no longer finds devices that are not there.**
  After an address that did not answer, the next one was reported as present.
- **Managed apps no longer flicker.** A managed app redraws its whole window
  when the pointer moves over it; on a computer with several cores the desktop
  sometimes showed that window half drawn. App windows that redraw themselves
  are now double-buffered, so only finished frames are shown. Drawing the
  desktop to the screen is also faster.
- **Sleep no longer wakes up at once.** Releasing the click that chose Sleep
  woke the computer straight away; the first second after going to sleep is now
  ignored. USB keyboards and mice wake it too.
- **A full FAT32 root directory now grows.** Creating a file in a FAT32 root
  directory with no free entry failed with "root directory is full", although
  FAT32 roots can be extended. The kernel now adds a cluster to the root. Found
  on the Raspberry Pi card image, whose root holds 54 files: the Notes app
  could not save.
- **ARM64 programs could run stale code on real hardware.** After loading a
  program the kernel didn't make the new code visible to the processor's
  instruction fetch. QEMU hides this; a real Raspberry Pi 4 showed it.
- **A quick click could be lost while an app was busy redrawing.** The desktop
  only looked at the current button state; a press and release between two
  looks went unnoticed. Clicks are now counted, so none are missed.
- **Managed C# could hang or fail on common code.** Several gaps in the managed
  runtime are fixed: casting with `as` in generic code, types nested in a
  library, more string search overloads, sorting boxed numbers, and a hang when
  a thread ended during garbage collection. Call-heavy managed code also runs
  faster, because the runtime allocates far less on each call.
- **An app that exited left a frozen window on the desktop.** It now closes.
- **Every managed app appeared as `clrhost` in task lists.** Each is now listed
  under its own name.
- **On a single processor, a sleeping program could sleep for ever.** A
  program's timed wait was only checked when the processor switched tasks,
  which the idle desktop does not do; it is now checked on every timer tick.
- **The screensaver started while someone was typing into an app.** Keys meant
  for an app did not count as activity on the desktop; they do now, and the
  key that wakes the screensaver no longer reaches the app.
- **A futex wake-up could reach the wrong program.** Futex keys were plain
  user addresses, which are the same in every process, so waking one
  program's waiting thread could wake another program's thread instead and
  leave the first asleep for ever. Wake-ups now stay inside the caller's
  process.
- **The RISC-V user-mode self-test failed on fast machines.** It counted loop
  iterations instead of time, so a fast CI runner finished before enough timer
  interrupts arrived; it now waits a fixed 300 ms.
- **The I/O APIC self-test could miss a mouse interrupt on a busy host.** It
  injected the next test byte before the previous one had been read and gave
  the interrupts a fixed 0.1 s; it now waits for each byte to be consumed and
  up to a second for all of them.
- **virtio: the device could overwrite 4 bytes of an unrelated page.** A
  virtqueue's used ring was 6 bytes too small for 256 entries; once a queue
  wrapped (after 255 disk reads, for example), the device wrote past the end
  of the ring's page into the next physical frame. Affected every
  architecture; surfaced as a crash on RISC-V. The used ring now has a page of
  its own.
- **UEFI boots hung at the first timer wait** (pre-existing; the BIOS-only
  smoke test never saw it). `pic8259::initialize` restores the firmware's IRQ
  masks, and UEFI firmware (OVMF) leaves the 8259 fully masked (0xff/0xff), so
  no timer interrupt ever arrived. The kernel now unmasks the lines it uses
  (and puts the BSP LAPIC in virtual-wire mode); the smoke tests boot UEFI too.
- **FAT12 writer corrupted the `/ram` root directory** — it located the second
  FAT copy at `(data_start - fat_start) / 2`, which includes the root directory
  sectors, so FAT entries were written into directory entries 64+. Overwriting a
  file also leaked its old cluster chain.
- **Recurring layout-sensitive boot crash — root cause found.** The static
  kernel stacks (`PRIVILEGE_STACK`, `DOUBLE_FAULT_STACK`) were `[u8; N]` with
  alignment 1; in some layouts the privilege stack landed on an odd address,
  so every ring-3 syscall ran on a misaligned stack and the boot died with a
  rodata dump at the first syscall. Now 16-byte aligned; proven causally by
  forcing an odd stack top on a working layout (identical crash).
- **Mouse position was not clamped** to the screen, leaving a dead zone after
  overshooting an edge.
- **Frame allocator was O(n) per frame** (`usable_frames().nth(next)` re-walked
  the memory map every allocation) — now a cursor; boot-to-READY ~35 s → ~20 s
  (tick estimate), ~83 s → ~52 s wall on IDE.
- **Keyboard queue deadlock risk** — `keyboard::pop` now holds interrupts off
  while taking the lock the keyboard IRQ also takes.

### Added (earlier on this track)
- **Security hardening — syscall pointer validation.** Every pointer from ring 3
  is validated (`memory::validate_user_range`/`validate_user_cstr`): no wrap,
  entirely below `USER_ADDR_MAX`, every page *present* & `USER_ACCESSIBLE`
  (writable for output buffers). Closes real holes (a kernel-memory leak via
  `DEBUG_WRITE`, arbitrary kernel writes via `SYS_STAT`/`PROC_LIST`/`FS_READ`/
  `NET_RECV`, a kernel page-fault from an unmapped pointer). Checked only on the
  ring-3 path (`dispatch_from_user`). 14 hostile probes → `MILESTONE: SECURITY OK`.
- **ABI v1 freeze.** `abi_v1_is_frozen` (Rust) + `AbiV1IsFrozen` (C#) pin the
  version, `COUNT`, the size+alignment of all 10 boundary structs, and the error
  codes.
- **Debugger** — `scripts/debug-kernel.ps1`/`.sh`/`.gdb`: attach GDB to a paused
  QEMU with the kernel symbols + break/fault/register helpers.
- **Profiler** — `profile.rs`: an instrumented TSC zone profiler, inert when off,
  with the syscall/compositor hot paths instrumented, shell `prof` →
  `MILESTONE: PROFILER OK`.
- **CI regression benchmark** — `scripts/bench.sh` (boot-to-READY + async-I/O
  throughput vs a budget) as a CI job.
- **USB hardware boot** — `scripts/flash-usb.ps1`/`.sh` (write the image to USB,
  layered safeguards + read-back verification) + `docs/install-hardware.md`.
  *(Physical-machine validation to follow — marked experimental.)*
- **Hyper-V VHDX image** — `make-vm-images` emits `dist/buitenzorg.vhdx` (64 MiB
  whole-MiB, Hyper-V friendly) + `scripts/make-hyperv-vm.ps1` (creates a
  Generation 1 / BIOS VM, guarded). Documented in `docs/run-in-vm.md`.
- **MIT license** — the `LICENSE` file.

### Fixed
- **CI never ran on push** — the trigger was `branches: [main]` while the repo's
  branch is `master`; now `[master, main]` + `workflow_dispatch`.
- **`build-hello-csharp.sh` (Linux/CI) was missing `imgview`+`jpgtest`** (only in
  the `.ps1`) → Linux builds lacked those ELFs; both scripts now build 27 programs.
- The long-standing address-validation TODOs in `sys_win_create`/`sys_debug_write`
  are honored.

---

## v0.16 "Panen" — Preloaded Suite, Audio & Optimization

A complete preloaded app suite on top of the v0.15 BCL, an audio subsystem, and
an optimization pass.

### Added
- **OS audio subsystem** — an **AC'97** driver (`audio.rs`): PCI enumeration,
  codec cold-reset, mixer (master + PCM-out), 16-bit stereo 48 kHz PCM playback
  via bus-master DMA + a BDL. The `AUDIO_STAT`/`SET_VOLUME`/`TONE`/`PLAY`
  syscalls + the `Buitenzorg.Audio` library + an audio settings panel
  (`MILESTONE: AUDIO OK`).
- **`Buitenzorg.Drawing`** as a client-side software renderer (`bzgfx.cs`):
  Graphics/Color/Bitmap, transforms (Matrix), GraphicsPath, clipping, hatch, an
  8×8 `DrawString`/`Font`, rounded/gradient/shadow/anti-aliasing, BMP load/save,
  and a **baseline JPEG decoder** (`Jpeg.Load`, integer IDCT). One-syscall blit
  (`draw_op::BLIT`) — the WPF/Avalonia compositor model (`MILESTONE: DRAW OK`).
- **`Buitenzorg.UI`** (`bzui.cs`) — a WPF/Avalonia-style retained toolkit: a
  `UIElement` tree, Measure/Arrange layout (Stack/Grid/Canvas), a full control
  set (Button/CheckBox/Slider/ListBox/TextBox/Menu/ComboBox/TabControl/TreeView/
  ScrollViewer/DataGrid), a popup/overlay layer, mouse routing (`MILESTONE: UI OK`).
- **Preloaded suite (8 apps)**: Calculator, Text Editor (productivity), 2048
  (game), Clock, File Manager (utility), Piano, Image Viewer (multimedia), App
  Store (wired to `pkg.rs` via `PKG_LIST`/`PKG_SET`).
- **Desktop UX shell** — taskbar + Start button + start menu + desktop icons + a
  live RTC tray clock (blending macOS/Ubuntu/Win XP) in `wm.rs`
  (`MILESTONE: DESKTOP SHELL OK`).
- **Interactive Editor & File Manager** when `run` from the shell (keyboard
  routing via `KEY_READ` + the `IS_INTERACTIVE` syscall).
- New syscalls: `PKG_LIST`/`PKG_SET`, `FS_LIST`, `FS_READ`.
- **MagicAppGen** (`tools/MagicAppGen`) — an Avalonia code editor with the AI
  assistant "Jack - The Code Bender" (Semantic Kernel, multi-LLM) that generates
  Buitenzorg apps; 8 project templates (5 C# ones verified to compile with bflat).
- **BCL completion** — `bzbcl2.cs`: System.IO/Text/RegularExpressions/
  Globalization/Diagnostics/Management/Net(+Sockets)/Threading.Tasks/Timers/GC/
  Pkg. New syscalls `FS_WRITE`, `CLOCK_RTC`, `NET_*` (real UDP) (`MILESTONE: BCL2 OK`).
- Onboarding: `quickstart.ps1`/`.sh`, `docs/getting-started.md`,
  `docs/first-app.md`, `docs/run-in-vm.md` + `make-vm-images`.

### Fixed (Heisenbugs — all binary-layout-sensitive)
- **`from_raw_parts` over user memory** in string syscalls → boot corruption;
  fixed with `copy_user_bytes`/`read_volatile`.
- **Syscall argument registers (`rdi`/`rsi`/`rdx`) must be `inlateout`** in the
  userland shim — the kernel only restores rcx/r11/rsp; `in` corrupted `HEAP_CAP`.
- **A 20 KiB `PRIVILEGE_STACK` overflow** in `compose_into` via `WIN_PRESENT` →
  fixed with a 64 KiB `PRIV_STACK_SIZE` + `PRESENT_BUF` reuse + a 32 MiB kernel heap.

---

## v0.15 "Matang" — Managed C# Runtime (heap + hand-written BCL)

Raises ring-3 apps from pure zerolib to a working heap + a BCL.

### Added
- **Memory PAL** — the `MMAP`/`MPROTECT`/`MUNMAP` syscalls; a user arena; lazy
  reserve (PROT_NONE) + commit-on-demand (the .NET GC heap pattern).
- **Cooperative ring-3 threads** — `THREAD_CREATE`/`JOIN`/`EXIT` (a per-thread
  SYSCALL stack).
- **Sync/TLS/clock** — `FUTEX_WAIT`/`WAKE` (a scheduler `Blocked` state),
  `THREAD_SELF`, `CLOCK_MONO` (TSC).
- **A working managed heap** — `new`/arrays/objects/generics work (a bump heap
  that grows via mmap) + libc `malloc`/`free`/`calloc`/`realloc`.
- **`Buitenzorg.Bcl`** (`bzbcl.cs`) — `BzList/Stack/Queue/IntMap/StrMap/IntSet/
  RefList`, LINQ (function pointers), `BzStringBuilder`, `BzMath`/`BzRandom`/
  `BzConvert`/`BzStr`/`BzHex`/`BzBase64`/`BzBitConverter` (`MILESTONE: BCL OK`).

---

## v0.14 "Babel" — Polyglot Runtime

- **`script.rs`** — one tree-walking interpreter with 3 front-ends:
  **JavaScript**, **TypeScript** (a real transpile that strips annotations),
  **Python** (INDENT/DEDENT indentation). Functions + recursion, if/while/for,
  operators, a step budget. Shell `script <lang>` + `js`/`ts`/`py`
  (`MILESTONE: BABEL OK`).

## v0.13 "Lapis" — Virtualization

- **`vmx.rs`** detects VT-x/AMD-V; **`vmm.rs`** is a software VMM (the BZVM
  virtual CPU, virtio, a RAM disk, full snapshot/restore). A tiny guest "NanoOS"
  (assembled by an in-kernel two-pass assembler) boots and runs. A VM manager +
  the `vm` shell command (`MILESTONE: LAPIS OK`).

## v0.12 "Nalar" — AI Subsystem & Power

- **`ai.rs`** — a char-level bigram LLM, Sobel edge-detect CV, procedural
  text-to-image (CPU-local); **`model.rs`** is a Hugging Face-style model gallery;
  the `ask` shell command. **`power.rs`** — ACPI shutdown/restart + light sleep
  (`MILESTONE: NALAR OK`).

## v0.11 "Cahaya" — GPU Compute API & Desktop Polish

- **`compute.rs`** (SAXPY/blend, a CPU backend, a reserved GPU backend); the
  screensaver (6 classic styles); wallpaper (a user BMP); window controls
  (min/max/close + rounded); micro-interactions. **A latent bugfix:** re-enable
  interrupts after a ring-3 app exits (`MILESTONE: CAHAYA OK`).

## v0.10 "Buah" — Theme Engine & Package Manager

- **`theme.rs`** design tokens + 8 built-in themes + dark/light; **`pkg.rs`**
  registry + `bz install/remove/list/search` (`MILESTONE: BUAH OK`).

## v0.9 "Serbuk" — 4 App Variants, Drawing, Task Manager

- 4 app variants (console/desktop/web/widget); `Buitenzorg.Drawing`
  (System.Drawing-style); Task Manager + the `process.rs` process registry
  (`PROC_LIST`/`PROC_KILL`/`SYS_STAT`) (`MILESTONE: SERBUK OK`).

## v0.8 "Kembang" — App Framework

- The window syscall ABI (`WIN_CREATE`/`WIN_CMD`/`WIN_PRESENT`/`KEY_READ`) +
  `DrawCmd`; the `app.rs` launcher; the XOX app; the desktop SDK template
  (`MILESTONE: KEMBANG OK`).

## v0.7 "Kanopi" — Desktop Environment

- `theme.rs` (dark/light), 4 workspaces, `terminal.rs` + `shell.rs`,
  `keyboard.rs` (`MILESTONE: KANOPI OK`).

## v0.6 "Daun" — Compositor & Window Manager

- `gfx.rs` + `wm.rs` (a double-buffered compositor, floating windows, taskbar,
  cursor) (`MILESTONE: WINDOWS OK`).

## v0.5 "Dahan" — VFS, Services, Async I/O, Networking

- VFS + FAT12 write; a parallel service/init manager; io_uring-style async I/O;
  a loopback Ethernet/ARP/IPv4/ICMP stack; a C# service as a process
  (`MILESTONE: DAHAN OK`).

## v0.4 "Tunas" — C# in Ring 3

- SYSCALL/SYSRET, an ELF64 loader, ring-3 user segments + TSS; `hello.cs` via
  bflat (zerolib) + the `bzstart.rs` shim → "Hello from C#!" (`MILESTONE: TUNAS OK`).

## v0.3 "Batang" — Drivers, Storage, Boot on 4 Media

- PCI, a block-device registry, IDE/ATA PIO, FAT12/16/32 read, a PS/2 mouse, a
  pixel demo, boot on 4 media (the `MILESTONE: BATANG` group).

## v0.2 "Akar" — Kernel Core

- Memory management + paging + heap, the scheduler + context switch, the syscall
  ABI v1, kernel IPC (`MILESTONE: MEMORY/SYSCALL/SCHEDULER/IPC OK`).

## v0.1 "Benih" — Bootloader + Minimal Kernel

- Boot on BIOS + UEFI in QEMU, a framebuffer console, GDT/IDT/PIC (timer +
  keyboard), the ASCII boot logo (`MILESTONE: HELLO KERNEL OK`).

---

## License

Released under the **MIT License** — see the [LICENSE](LICENSE) file.
© 2026 Gravicode Studios (led by Kang Fadhil).
