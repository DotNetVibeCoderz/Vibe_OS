# Documentation

The complete documentation index for **Buitenzorg OS**. Docs are written in
**English**; the technical spec and planning trackers in the repo root are in
**Bahasa Indonesia** (marked *ID* below).

**English** · [Bahasa Indonesia](README.id.md) · ← Back to the [project README](../README.md).

## Start here

| Doc | What it covers |
|---|---|
| [**Tutorial**](tutorial.md) | A sequential zero-to-app walkthrough: build → explore the desktop → shell → write an app → debug/profile → leave QEMU. **Read this first.** |
| [Getting Started](getting-started.md) | Prerequisites, one-command quickstart, the daily workflow, and troubleshooting. |
| [Your First App](first-app.md) | Both ways to build an app (SDK and native), the built-in library catalog, and the zerolib rules every app author must know. |

## Run & install

| Doc | What it covers |
|---|---|
| [Bootable OS Installer (*Pasang Buitenzorg*)](installer.md) | Hybrid BIOS+UEFI installer ISO for USB sticks and VMs: partitioning, formatting, multi-boot with Windows/Linux, and animated showcase. |
| [Run in a VM](run-in-vm.md) | Convert the image and run it in VMware Player, VirtualBox, or Hyper-V. |
| [Form factors](form-factors.md) | Apps for phone, tablet, TV, watch and kiosk: `formFactors=` / `input=`, size classes, XY focus, kiosk mode, headless, the Mikro MCU profile, with screenshots in `img/formfactors/`. |
| [Raspberry Pi 4](install-raspberry-pi.md) | The desktop on a Pi 4's HDMI screen, on all four cores: verified on a real 8 GB board and on QEMU. |
| [New kernels on a Pi without the SD card](raspberry-pi-ci.md) | `bz pi update`: a kernel over the network, booted once under a watchdog, kept only if it passes; CI on a self-hosted runner. |
| [Hardware test checklist](hardware-test-checklist.md) | What to run and photograph on the laptop and the Pi 4 for the changes QEMU cannot prove. |
| [Install on Hardware](install-hardware.md) | Flash the image to a USB stick and boot a physical machine (BIOS/UEFI), with an honest capability matrix. |
| [Buitenzorg Studio](studio.md) | The IDE inside the OS: projects from 52 templates, a code editor, Run (F5), Output, Problems, Terminal. |
| [C# Script (`.csx`)](csharp-script.md) | C# without a build step: a bytecode engine for top-level C#, console and UI (`Ui.Window`), 16x faster than the tree interpreter. |
| [C# Compiler on the Device](csharp-compiler.md) | `csc`: Roslyn inside Buitenzorg compiles files and `.csproj` projects, downloads NuGet packages, and runs the result. |
| [UI Apps in JS/TS/Python](script-ui.md) | Windowed apps without C#: `window`, `button`, `text`, ... in immediate mode, run as their own process. |
| [The terminal](terminal.md) | Colours, emoji and full-screen programs; keys, 16 colour schemes and your own, reading input in C, Zig and .NET, a terminal inside an app. |
| [The Shell & Scripts](shell.md) | Line editing, pipes/redirection, variables, coreutils, aliases, `.SH` scripts with if/for/while, the startup profile. |
| [bz-link: a running device from your PC](bz-link.md) | `bz deploy` an app or script to a running OS (no image rebuild), `bz run`/`shell`/`push`/`pull`/`logs` over the network. |
| [Packages (`.bzpkg`)](packages.md) | One file that installs an app (.NET, JS, TS, Python, C, Zig, Rust) when opened: making it with `bz pack`, VS Code, Magic App Generator or Studio, installing, removing, the format and its safety rules. |
| [Containers](containers.md) | `wadah`: run a program in a copy of the system of its own, with limits on network, memory, CPU and disk. |
| [Reading, a 3D maze, CHIP-8](entertainment.md) | Baca (EPUB/TXT), Labirin Kebun (ray-cast 3D), the CHIP-8 emulator with two original programs, game mode. |
| [Asynchronous I/O](async-io.md) | `AIO_OP`, io_uring-style rings for ring-3 programs: files, timers, DNS and TCP without waiting; the C and native C# APIs. |
| [C programs, SDL2 and DOOM](c-programs.md) | The C runtime (`userland/c`) and its SDL2 subset; DOOM with Freedoom on all three architectures. |
| [POSIX programs](posix.md) | The musl C library on Buitenzorg: threads, sockets, `poll`, `mmap` for programs written for Linux. |
| [Zig programs](zig.md) | Native Zig programs on the C runtime: `bz.zig` (syscalls, clock, `std.mem.Allocator`), building with zig 0.13. |
| [Rust programs](rust.md) | Cargo projects with the crate `bz`: console, files, heap, a window. |
| [Blood programs](blood.md) | Blood workspaces on `userland/posix` (musl + `epoll`) with the native `bz` SDK (x86-64 and ARM64). |
| [Language benchmark](language-benchmark.md) | The same workloads in C, Zig, Rust, C# (native and RustCLR), JavaScript and Python: time and peak memory (`langbench`). |
| [Desktop features](desktop-features.md) | Notifications and the action center, global search, resolution / text size / icon packs / theme packages (kept in DESKTOP.CFG), zero-copy surfaces, vsync, full screen. |
| [Fonts](fonts.md) | TrueType / OpenType fonts for the desktop, terminal and apps; choosing them, the catalog, `font` / `bz font install`. |
| [Peramban, the web browser](browser.md) | The native browser: tabs, modern CSS, JavaScript, web apps in windows of their own; its engine and how it is built. See also [browser engine evaluation](browser-engines.md). |
| [Internet and the web browser](internet.md) | `nslookup`, downloads, Wi-Fi, firewall, and `Buitenzorg.Net` (DNS, TCP, TLS, HttpClient) for programs. |
| [Remote desktop, services and startup apps](remote-desktop.md) | VNC and RDP to this screen, switching services and I/O interfaces on and off, apps that start after the desktop appears. |
| [Sound and media](media.md) | Musik, Video and Gambar, the kernel mixer (a stream per program, per-app volume), WAV, MediaPlayer and PNG/JPEG/GIF pictures for programs. |
| [Games and Buitenzorg.Game](games.md) | Ular, Ranjau, Bata, Balok, Kartu, and the 2D game framework (fixed-timestep loop, raw key events, particles, high scores). |
| [Debugging & Profiling](debugging.md) | Attach GDB to the running kernel, and the instrumented TSC zone profiler. |

## Screenshots: script apps

| | |
|---|---|
| [![JS / TS / Python forms](img/script-ui-templates.png)](script-ui.md) | [![C# script](img/csharp-script-forms.png)](csharp-script.md) |
| Sign-up form, Pong, BMI calculator ([UI apps in JS/TS/Python](script-ui.md)) | Address book, to-do list, plotter ([C# script](csharp-script.md)) |
| [![Drawing and utilities](img/studio-ui-templates.png)](studio.md) | [![Studio](img/studio.png)](studio.md) |
| Spirograph, mandala, Pomodoro ([Studio templates](studio.md)) | [Buitenzorg Studio](studio.md) |

## Technical reference

| Doc | What it covers |
|---|---|
| [**Design Reference & Brand System**](design-reference/README.md) | Official SVG logo suite, Kebun Dark/Light color tokens (`tokens.css`/`tokens.json`), typography, `Buitenzorg.UI` guidelines, and reusable 16:9 slide deck & A4 document templates. |
| [Managed Apps + Buitenzorg.UI](managed-apps.md) | The managed app folder, the Avalonia-style UI toolkit, how it draws, and how apps are tested. |
| [Syscall ABI](abi.md) | The v1 syscall table, cross-boundary structs, the pointer security model, and the evolution rules. |
| [C# in Ring 3](csharp-userland.md) | How C# runs in user-space: the bflat pipeline, the ELF loader, and the `bzstart` shim. |
| [App Framework](app-framework.md) | The app model, manifest, SDK, and window syscalls. |
| [System Services](system-services.md) | VFS, the service/init manager, async I/O, and networking. |
| [Desktop Environment](desktop-environment.md) | Compositor, window manager, themes, workspaces, and the shell. |
| [Graphics & Window System](window-system.md) | The rendering stack and window management. |
| [GPU Compute & Local LLM](ai-compute.md) | GGUF language models on the device (`llm`), the `COMPUTE_OP` GEMV and the V3D compute backend. |
| [AI Subsystem & Power](ai-power.md) | The local LLM / CV / GenAI subsystem, the Model Manager, and power management. |

## Planning & history (repo root)

| Doc | What it covers |
|---|---|
| [PLAN.md](../PLAN.md) *(ID)* | Product roadmap, version by version (v0.1 → v1.x). |
| [Progress.md](../Progress.md) *(ID)* | Per-feature checklist tracker (done / partial / pending). |
| [CHANGELOG.md](../CHANGELOG.md) | Release history by version codename. |
| [requirements.md](../requirements.md) *(ID)* | The full technical spec; §17 is the development checklist. |
| [CONTRIBUTING.md](../CONTRIBUTING.md) | Coding standards and the contribution flow. |

---

*Buitenzorg OS is made by Gravicode Studios, led by Kang Fadhil.*
