# Posts for the December harvest (29-36)

One post per image, ready to paste. The last line of each is the alt text for the image.
The Indonesian versions are in [`../id/POSTING.md`](../id/POSTING.md).

## Year-end harvest

![](29-december-harvest.png)

Year-end harvest in the garden. Seven new things grew in Buitenzorg OS this month: a store, containers, C# that runs 22 times faster, NuGet on the device, Mac disks, a choice of sound devices, and more of .NET.

One source tree, three kinds of processor: x86-64, ARM64 and RISC-V. We'll show them one by one.

github.com/DotNetVibeCoderz/Vibe_OS

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted tropical garden at sunrise with durian, cacao and baskets of fruit; seven green plant labels name the new features.

## The store is open

![](30-store.png)

The store is open. Pasar has apps, games, themes, wallpapers and AI models in one place.

Before you install, it tells you who made the app and what it may do. The list is signed and every file is checked, so a changed download is refused.

In the picture: Congklak, the traditional board game with seeds and holes.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted market stall with kites, paintings and batik; in front of it the Pasar window shows the game Congklak.

## Try it in a container first

![](31-containers.png)

Not sure about a program? Try it in a container first.

It gets its own copy of the system and cannot see your files. You decide how much memory and CPU it may use, and whether it reaches the network. Done? Throw the container away and nothing stays behind.

The picture shows one folder seen twice: 228 files outside, 165 inside.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted glass greenhouse on a stone base; inside it a file manager window lists 165 files, while a label outside says 228.

## 22 times faster C#

![](32-csharp-speed.png)

Four C# programs took 5,597 ms on December 21. Two days later: 248 ms.

Our runtime, RustCLR, used to compile only a few methods and interpret the rest. Now nearly every method becomes machine code while the program runs, on x86-64, ARM64 and RISC-V.

C, Rust and Zig are still faster, and the chart shows by how much. Run `langbench` to see your own numbers.

(i7-8650U, in QEMU with WHPX)

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted kingfisher dives towards two bar charts: C# from 5,597 to 248 milliseconds, and C# next to Zig, Rust and C.

## NuGet, no PC needed

![](33-nuget.png)

A .csproj, a NuGet package, no PC.

`csc` reads the project, downloads its packages from nuget.org, compiles with Microsoft's own Roslyn and runs the result, all inside Buitenzorg OS. Here it does that with Newtonsoft.Json.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted boat full of parcels at a garden jetty; above it a terminal downloads Newtonsoft.Json, compiles a project and prints JSON.

## Mac disks, readable

![](34-mac-disks.png)

Plug in a disk from a Mac and read it. Buitenzorg OS now opens APFS and HFS+, including files macOS compressed.

Mac disks are read only, so nothing on them changes. NTFS disks on USB can be read and written.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted herbarium cabinet with open drawers of leaves and butterflies; below it a terminal lists APFS, HFS+ and NTFS disks.

## Sound, where you want it

![](35-sound-devices.png)

Speaker, headphones or USB audio? Pick one in Settings and the song moves there at once.

You choose the microphone the same way, and the level meters show what is playing and what is heard.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted gamelan gong in a pavilion with ripples on the pond; next to it the Sound page in Settings with a moving level meter.

## More .NET inside

![](36-more-dotnet.png)

DataTable, LINQ to XML, dynamic, System.Text.Json: they now run in managed apps on Buitenzorg OS.

The data, XML and JSON parts are the .NET library's own code, so they behave the way you know. The program in the picture was compiled and run on the device itself.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted workbench with garden tools; below it a short C# program and the XML and JSON it prints.

---

# Late December Update (37-40)

## Blood runs native here

![](37-blood-benchmark.png)

Blood v0.0.24 now compiles and runs natively on Buitenzorg OS (x86-64 and ARM64) over our musl POSIX layer and native `bz` SDK — passing all 24 runtime checks (threads, futex, epoll, JSON, files, and native syscalls).

We added Blood to `langbench` alongside C, Zig, Rust, C#, JS, and Python. Result: Blood takes the **smallest peak memory of any compiled language** on the OS (**2.6 MiB** — even leaner than `no_std` Rust's 3.6 MiB), matches C# JIT on `sieve` (17.6 ms), and beats C# JIT on `fib` (7.0 ms) and `sort` (61.3 ms).

(QEMU WHPX, full `langbench` sizes)

#BuitenzorgOS #BloodLang #rustlang #osdev

**Alt text:** A painted crimson-and-gold Javan kingfisher darting past a Bogor waterfall; a dark glass card compares peak memory (Blood 2.6 MiB smallest) and compute loop speeds across six languages.

## Built-in apps, ready for work

![](38-production-apps.png)

We audited and upgraded the entire built-in app suite so every app feels ready for real daily work:

- **Kalkulator**: Standard, Scientific, and Programmer (`HEX`/`DEC`/`OCT`/`BIN` + bitwise)
- **Jam**: Observatory Analog + Digital + 12-city World Clock
- **Catatan**: 2-pane Markdown Notes with live split preview & Find/Replace
- **Gambar**: 16 native SIMD artistic filters, color sliders & Bulk PNG/JPG/BMP Convert
- **Musik & Video**: 4 live PCM visualizers + 5-band EQ, playlist Video player with subtitles
- **Baca**: Native PDF (`FlateDecode`), EPUB, CBZ & Markdown reader

#BuitenzorgOS #dotnet #UIDesign #osdev

**Alt text:** A painted Bogor pavilion desk with a brass chronometer, sketchbook, gramophone and camera lens; four real screenshots show World Clock, Markdown Notes, 16-filter Image Studio, and the PDF reader.

## One ISO. Boot and install.

![](39-bootable-installer.png)

Flash one hybrid ISO to a USB stick (or mount it in any VM) and install Buitenzorg OS on BIOS or UEFI hardware — complete with interactive partitioning, formatting, multi-boot detection for Windows and Linux, desktop theme selection, and an animated 10-slide feature showcase while files copy.

Nothing touches your hard disk until you confirm on step 4.

#BuitenzorgOS #osdev #installer #Limine

**Alt text:** A painted brass compass and astrolabe beside a Bogor lotus pond; real screenshots of the Pasang Buitenzorg installer show disk partitioning with Windows multi-boot detection and the animated showcase during installation.

## Eight games, built from scratch

![](40-nes-arcade.png)

Our built-in 6502/PPU/APU NES emulator now ships with **8 original homebrew arcade cartridges** assembled from scratch (platformer, run-and-gun, tank defense, balloon archer, bomb arena, maze chaser, street brawler, and *Lebah Kebun*), CRT scanline mode, and USB gamepad support — alongside upgraded multi-level Snake and multi-size Minesweeper.

Zero commercial ROMs, 100% original code.

#BuitenzorgOS #NES #6502 #homebrew #osdev

**Alt text:** A painted twilight Bogor veranda with a classic game controller and colorful cartridges beside a brass lantern; a real screenshot shows the NES emulator with its 8-game cartridge shelf running Lebah Kebun.

## A terminal built for today

![](41-modern-console.png)

Meet the new **Konsol** & kernel terminal engine in Buitenzorg OS — built to feel right at home beside Windows Terminal and modern Unix terminals:

- **Multi-tab** (`Ctrl+T`, `Ctrl+Tab`, `Ctrl+Shift+W`) with reflow on resize
- **24-bit TrueColor**, bold/italic/curly underline, **Sixel inline graphics**, and Twemoji color emoji
- **16 built-in color schemes** (*Kebun*, *Dracula*, *Gruvbox*, *Nord*, *Solarized*, *Campbell*, ...) plus direct **Windows Terminal JSON import** (`terminal impor`)
- Full `System.Console` + `termios` + `TIOCGWINSZ`: **Spectre.Console**, **PrettyConsole**, and **RazorConsole** run unchanged

Try it: `run mkonsol` (or embed `TerminalView` directly inside your own Buitenzorg.UI apps).

#BuitenzorgOS #terminal #dotnet #SpectreConsole #osdev

**Alt text:** A painted twilight Bogor conservatory with a stained-glass optical lantern and fireflies; two real QEMU screenshots show multi-tab Konsol with color scheme picker and full-color Spectre.Console tables and bar charts.

## Open for third-party apps (`Buitenzorg-Apps`)

![](42-third-party-ecosystem.png)

An operating system comes alive through its ecosystem. We launched the official third-party & community app repository — **Buitenzorg-Apps** — ready for developers, porters, and makers to ship real apps for Buitenzorg OS!

Featured first release: **Adwam v1.44** (100% offline Muslim daily companion ported to C# .NET 10 JIT — Kemenag & global prayer schedules, Qibla compass, 75,561 offline OSM mosques, 406 Arabic RTL duas via `rustybuzz`, audio Opus, and Leitner memorization; 34/34 checks passed in QEMU), accompanied by the cross-platform **Buitenzorg App Browser** (Windows, macOS, Linux).

Explore or contribute your own app:
https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg-Apps

#BuitenzorgOS #OpenSource #dotnet #AvaloniaUI #osdev

**Alt text:** A painted sunny Bogor botanical courtyard with artisan workshops around a glass pavilion; real screenshots show Adwam running natively on Buitenzorg OS alongside the cross-platform Buitenzorg App Browser.

## One package. Every language.

![](43-polyglot-packages.png)

Write your app in **C# / .NET**, **Blood**, **Rust**, **Zig**, **C**, **JavaScript**, **TypeScript**, **Python**, or **HTML Web** — and distribute it to every Buitenzorg OS user as **one universal `.bzpkg` file**.

- Pack from CLI (`bz pack my-app`), **Buitenzorg Studio (`F8`)**, **VS Code**, or **Magic App Generator**
- One `.bzpkg` carries binaries for **x86-64, ARM64, and RISC-V** side by side (`@x86_64/`, `@aarch64/`, `@riscv64/`)
- **SHA-256 + Ed25519 signature verification** and plain-language permission review in **Pemasang** before a single byte installs
- Install from **Berkas** (double-click), **Pasar**, USB sticks, or `bz install` / `bz deploy`

#BuitenzorgOS #Polyglot #BloodLang #rustlang #dotnet #osdev

**Alt text:** A painted sunlit Bogor wooden jetty with emerald-ribboned wax-sealed parcels and orchids; a real screenshot of Pemasang opening a .bzpkg package sits beside badges for C#, Blood, Rust, Zig, C, JS/TS/Python, and Web Apps.

## BloodHeroUI, native & crisp.

![](44-blood-heroui.png)

Blood apps on Buitenzorg OS now ship with a full, strongly-typed native UI library: **[BloodHeroUI](https://github.com/Porabuild/BloodHeroUI)** (Apache-2.0, originally by Porabuild), ported to Blood v0.0.24 and wired straight into Buitenzorg's compositor through `libbz.a` — no GPU driver or X11/Wayland stack required.

- **74 typed UI controls** — buttons, tabs, badges, cards, progress rings, spinners, switches, inputs, modals, popovers, tables, and alerts
- **245 vector Lucide icons** drawn live via our quadratic Bézier + circular arc SDF rasterizer
- **7 OKLCH color themes** with instant Dark & Light switching (`theme_dark` / `theme_light`)
- **Crisp TrueType text** rendered by the kernel's `FONT_OP` engine (`Plus Jakarta Sans` & `JetBrains Mono`)
- **Zero-friction workflow**: `bz new hero-blood my-app` scaffolds a ready-to-compile project; try the built-in interactive gallery on the device with `run heroui` (or *Start → Multimedia → BloodHeroUI*)

#BuitenzorgOS #BloodLang #BloodHeroUI #UIDesign #osdev

**Alt text:** A painted sunlit Bogor conservatory glasshouse with crimson hibiscus blooms and emerald foliage on a carved teak desk; two real QEMU screenshots show BloodHeroUI running natively on Buitenzorg OS in both Dark Mode overview and Light Mode 245-icon Lucide vector grid, beside metric badges for 74 Controls, 245 Lucide icons, 7 Themes, and TrueType FONT_OP rendering.
