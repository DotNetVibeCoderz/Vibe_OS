# Buitenzorg OS

**English** · [Bahasa Indonesia](README.id.md)

> A hybrid, **AI-native operating system**: a **Rust** kernel and drivers (the
> "unsafe world"), a **C#/.NET** application, UI, and AI layer (the "managed
> world"). Written from scratch for x86-64.
>
> *Codename **Buitenzorg** — the old Dutch name for Bogor, "without worries"
> (zonder zorg). Made by [Gravicode Studios](#credits), led by Kang Fadhil.*

**`Status: v1.0` · `boots on a physical PC (Dell Latitude 7290)` · `License: MIT`**

New here? Start with the **[Tutorial](docs/tutorial.md)**. Full documentation
index: **[docs/](docs/README.md)**. Release history: **[CHANGELOG](CHANGELOG.md)**.

> 🌐 The user-facing docs (README, `docs/`) are written in **English**. The
> authoritative technical spec **[requirements.md](requirements.md)** and the
> living trackers **[PLAN.md](PLAN.md)** / **[Progress.md](Progress.md)** are
> maintained in **Bahasa Indonesia**.

![Buitenzorg OS desktop — the official "nature" wallpaper, app icons and the start menu](docs/img/desktop-start-menu.jpg)

---

## Contents

- [What is Buitenzorg?](#what-is-buitenzorg)
- [Status at a glance](#status-at-a-glance)
- [Screenshots](#screenshots)
- [Quickstart](#quickstart)
- [Documentation](#documentation)
- [Architecture](#architecture)
- [Repository layout](#repository-layout)
- [Roadmap](#roadmap)
- [Contributing](#contributing)
- [Credits & License](#credits)

---

## What is Buitenzorg?

Buitenzorg is a **microkernel-leaning, AI-native OS** built on a clear split of
responsibilities:

- **Rust (`no_std`, ring 0)** — bootloader, kernel, memory manager, scheduler,
  interrupts, and hardware drivers.
- **C#/.NET (ring 3)** — system services, the window manager and desktop, the AI
  subsystem, the SDK, and applications. The runtime strategy is NativeAOT first,
  CoreCLR/JIT later.
- **AI-native** — a local LLM, computer vision, and generative AI are OS-level
  services (not add-on apps), with a Hugging Face-style Model Manager.
- **Polyglot apps** — one app model, four variants (console, desktop, web,
  widget), writable in C#, JavaScript, TypeScript, or Python.
- **Every screen** — the same OS picks a shell for the device it boots on:
  desktop, tablet, phone, TV, watch or a locked kiosk. A watch built on a
  microcontroller runs the same .NET apps through the Mikro profile.

Unlike Cosmos (a C# kernel via IL2CPU), Buitenzorg keeps the kernel in Rust and
gives C# the full .NET runtime in user-space. The make-or-break seam is the
**Rust ↔ C# ABI** (`kernel/abi` ↔ `runtime/Buitenzorg.Runtime/Sys`) — a stable,
numbered syscall table guarded by identical contract tests on both sides.

## Status at a glance

Every milestone is verified in QEMU on **four boot media (IDE / AHCI / NVMe /
USB)** via `MILESTONE: … OK` markers that the smoke test greps for.

| Version | Codename | Highlights |
|---|---|---|
| v0.1–0.4 | Benih → Tunas | Boot (BIOS+UEFI) · memory/paging/heap · scheduler · syscall ABI · IPC · PCI · IDE+FAT · **C# in ring 3** |
| v0.5–0.7 | Dahan → Kanopi | VFS + FAT write · service manager · async I/O · networking · compositor + window manager · desktop, terminal, themes, workspaces |
| v0.8–0.10 | Kembang → Buah | App framework + window syscalls · 4 app variants · `Buitenzorg.Drawing` · Task Manager · theme engine (8 themes) · package manager |
| v0.11–0.12 | Cahaya → Nalar | Compute API · screensaver · window controls · **AI subsystem** (LLM + CV + GenAI + Model Manager) · power management |
| v0.13–0.14 | Lapis → Babel | **Virtualization** (software VMM runs a guest OS + snapshots) · **polyglot runtime** (JS / TS / Python) |
| v0.15 | Matang | **Managed C# runtime** — working heap + `Buitenzorg.Bcl` (collections, LINQ, System.IO/Text/Regex/Net/Tasks, …) |
| v0.16 | Panen | **AC'97 audio** · `Buitenzorg.UI` toolkit · **8 preloaded apps** · desktop shell (start menu + tray clock) · JPEG decoder |
| v2.x (in progress) | Sulur | **Every screen**: device profiles, multi-touch + gestures, on-screen keyboard, 12 shells (phone, tablet, TV, watch, kiosk), rotation + safe area, kiosk with assigned access + watchdog, headless mode, apps that declare their form factors, Mikro (.NET on a Cortex-M) |
| **v1.0** | Buitenzorg | *Released 2026-11-05* — security hardening, ABI freeze, GDB debugger + profiler, CI benchmark, USB/VM images, native AHCI/NVMe/USB storage + e1000, MIT license. Runs on a Dell Latitude 7290 and a Raspberry Pi 4 ([hardware](docs/install-hardware.md)) |
| since v1.0 | | ARM64 + RISC-V · managed .NET apps (RustCLR), NuGet, `csc` on the device · **Blood v0.0.24 native support** + 9-language `langbench` · **modern multi-tab graphical Console** (24-bit color, Sixel, 16 themes, Spectre.Console) · **universal polyglot `.bzpkg` installer** (C#, Blood, Rust, Zig, C, JS/TS/Python, Web) · **third-party app ecosystem** ([Buitenzorg-Apps](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg-Apps)) · **upgraded production app suite** (Scientific Calc, World Clock, Markdown Notes, 16-filter Image Studio, Winamp-style Music, VLC-style Video, native PDF/EPUB Reader, 8 original NES homebrew games) · **Bootable Hybrid BIOS+UEFI Installer ISO** ([installer](docs/installer.md)) · **Design Reference Kit** ([design-reference](docs/design-reference/README.md)) · containers · local AI ([changelog](CHANGELOG.md)) |

<details>
<summary><b>Sample boot log</b> (serial output, click to expand)</summary>

```
[kernel] Hello Kernel -- Buitenzorg OS v0.1 'Benih'
[kernel] MILESTONE: HELLO KERNEL OK
[kernel] MILESTONE: MEMORY OK
[kernel] MILESTONE: SYSCALL ABI V1 OK
[kernel] MILESTONE: SCHEDULER OK (two tasks alternated preemptively)
[kernel] MILESTONE: IPC OK (3 messages, checksum verified)
[kernel] MILESTONE: PCI OK (6 devices enumerated)
[kernel] MILESTONE: STORAGE OK (file read from disk via IDE PIO + FAT)
[kernel] MILESTONE: TUNAS OK (C# ran in ring 3 -> 'Hello from C#!')
[kernel] MILESTONE: VFS OK (FAT write + read-back verified on /ram)
[kernel] MILESTONE: SERVICES OK (dependency-ordered parallel init)
[aio] 2001 ops in <1 tick (>36418 ops/sec)
[kernel] MILESTONE: ASYNC IO OK (io_uring-style SQ/CQ, benchmark-able)
[kernel] MILESTONE: NETWORK OK (Ethernet/ARP/IPv4/ICMP stack)
[kernel] MILESTONE: WINDOWS OK (two windows moved & resized)
[kernel] MILESTONE: KANOPI OK (desktop environment: terminal, theme, multi-desktop)
[kernel] MILESTONE: SERBUK OK (System.Drawing library + Task Manager + 4 app variants)
[kernel] MILESTONE: BUAH OK (theme engine + 8 styles + package manager)
[kernel] MILESTONE: CAHAYA OK (GPU compute + window controls + screensaver + personalization)
[kernel] MILESTONE: NALAR OK (AI subsystem + power management)
[kernel] MILESTONE: LAPIS OK (virtualization: software VMM + guest OS)
[kernel] MILESTONE: BABEL OK (polyglot runtime: JS/TS/Python)
[kernel] MILESTONE: BCL OK (Buitenzorg.Bcl) / BCL2 OK (System.IO/Text/Regex/Net/...)
[kernel] MILESTONE: AUDIO OK (AC'97 mixer + PCM) / UI OK / DRAW OK / JPEG OK
[kernel] MILESTONE: SUITE OK (8 preloaded apps) / DESKTOP SHELL OK
[kernel] MILESTONE: SECURITY OK (syscall pointer validation) / PROFILER OK
[kernel] BUITENZORG READY -- terminal ('run calc', 'prof self', 'ask ...', 'vm start nanovm').
```
</details>

## Screenshots

| | |
|---|---|
| **Desktop shell** — start menu, taskbar, live tray clock, app windows | **UI toolkit** — `Buitenzorg.UI` controls |
| [![Desktop shell](docs/img/desktop-session.jpg)](docs/img/desktop-session.jpg) | [![UI toolkit](docs/img/desktop-ui.png)](docs/img/desktop-ui.png) |
| **Clock** — analog + digital, real CMOS time | **2048** — a preloaded game |
| [![Clock](docs/img/desktop-clock.png)](docs/img/desktop-clock.png) | [![2048](docs/img/desktop-2048.png)](docs/img/desktop-2048.png) |
| **AI subsystem** — local LLM + model gallery (v0.12 "Nalar") | **Screensaver** — Mystify, Win 3.1/98 style |
| [![AI subsystem](docs/img/desktop-nalar.png)](docs/img/desktop-nalar.png) | [![Screensaver](docs/img/screensaver-mystify.png)](docs/img/screensaver-mystify.png) |

### Every screen

One kernel image, booted with a different device profile: Buitenzorg chooses
the shell that suits the screen and its input. These are real screenshots
(QEMU `virt` with `kernel8.img`, `bz.profile=...`).

| | | |
|---|---|---|
| **Phone** — Kebun Saku: clock, apps, dock, gesture bar | **Quick settings** — quiet, theme, rotation, brightness | **Taman** — paged grid with a glass dock |
| [![Phone](docs/img/formfactors/phone-kebun-saku.png)](docs/img/formfactors/phone-kebun-saku.png) | [![Quick settings](docs/img/formfactors/phone-shade.png)](docs/img/formfactors/phone-shade.png) | [![Taman](docs/img/formfactors/phone-taman.png)](docs/img/formfactors/phone-taman.png) |
| **Ubin** — live tiles | **Kartu Layanan** — status cards | **Kotak Masuk** — open windows as cards |
| [![Ubin](docs/img/formfactors/phone-ubin.png)](docs/img/formfactors/phone-ubin.png) | [![Kartu Layanan](docs/img/formfactors/phone-kartu.png)](docs/img/formfactors/phone-kartu.png) | [![Kotak Masuk](docs/img/formfactors/phone-kotak-masuk.png)](docs/img/formfactors/phone-kotak-masuk.png) |

| | |
|---|---|
| **Tablet** — full-screen launcher | **TV** — Layar Lebar, driven by a remote's arrows and OK |
| [![Tablet](docs/img/formfactors/tablet.png)](docs/img/formfactors/tablet.png) | [![TV](docs/img/formfactors/tv.png)](docs/img/formfactors/tv.png) |
| **Kiosk** — one locked program, restarted if it hangs | **Watch** — Bezel on a round 452×454 screen · **PDA** — Saku |
| [![Kiosk](docs/img/formfactors/kiosk.png)](docs/img/formfactors/kiosk.png) | [![Watch](docs/img/formfactors/watch-round.png)](docs/img/formfactors/watch-round.png) [![PDA](docs/img/formfactors/phone-saku-pda.png)](docs/img/formfactors/phone-saku-pda.png) |
| **The device changed** — a desktop set to tablet is offered the tablet shell: Ya / Selalu / Tidak pernah / Nanti | **On-screen keyboard** — one-handed, a held "e" offers è é ê ë; the note window is shortened above the keyboard |
| [![Shell offer](docs/img/formfactors/shell-offer.png)](docs/img/formfactors/shell-offer.png) | [![Keyboard](docs/img/formfactors/phone-keyboard.png)](docs/img/formfactors/phone-keyboard.png) |

The guide for app authors: [Form factors](docs/form-factors.md).

### Managed Apps

Apps in ordinary .NET C#, run by RustCLR and built on **Buitenzorg.UI**, an
Avalonia-style toolkit. Double-click **Managed Apps** on the desktop, or see
**[docs/managed-apps.md](docs/managed-apps.md)**.

| | |
|---|---|
| **Managed Apps** — the folder on the desktop | **Galeri Kontrol** — every control, light and dark |
| [![Managed Apps folder](docs/img/managed-apps-folder.png)](docs/img/managed-apps-folder.png) | [![Control gallery](docs/img/managed-gallery.png)](docs/img/managed-gallery.png) |
| **Kalkulator** — keypad, bindings, history | **2048** — custom board, swipe and keys |
| [![Calculator](docs/img/managed-calc.png)](docs/img/managed-calc.png) | [![2048](docs/img/managed-2048.png)](docs/img/managed-2048.png) |
| **Berkas** — tree, sortable grid, preview | **Pemantau** — live stats, processes, end task |
| [![Files](docs/img/managed-files.png)](docs/img/managed-files.png) | [![Task monitor](docs/img/managed-tasks.png)](docs/img/managed-tasks.png) |

### Studio & script apps

**[Games](docs/games.md):** five 2D games of its own -- Ular (snake),
Ranjau (mines), Bata (bricks), Balok (falling crates) and Kartu (patience) --
on `Buitenzorg.Game`, a fixed-timestep game framework over Buitenzorg.UI with
raw key press/release events (`KEY_EVENT`).

![The 2D games](docs/img/games-2d.png)

**[Reading, a 3D maze, CHIP-8](docs/entertainment.md) and
[video](docs/media.md):** Baca reads EPUB and text books, Labirin Kebun is a
first-person maze ray-cast in the host, the CHIP-8 emulator plays two
original programs, and Video plays MJPEG + PCM AVI files with the picture
following the sound. Each ships with original content of its own.

| | |
|---|---|
| [![Baca](docs/img/baca.png)](docs/img/baca.png) | [![Labirin Kebun](docs/img/labirin.png)](docs/img/labirin.png) |
| Baca: *Benih dari Kebun Raya* (EPUB) | Labirin Kebun: ray-cast 3D |
| [![CHIP-8](docs/img/chip8.png)](docs/img/chip8.png) | [![Video](docs/img/video.png)](docs/img/video.png) |
| CHIP-8: *Tangkap Buah* | Video: *Fajar di Kebun Raya* (MJPEG) |

**[Buitenzorg Studio](docs/studio.md)** is the IDE inside the OS, with 52
project templates. Apps with a window can be written in JavaScript,
TypeScript, Python ([guide](docs/script-ui.md)) or C# script
([guide](docs/csharp-script.md)) and run straight away, with no build step.

| | |
|---|---|
| **Buitenzorg Studio** — editor, templates, Run (F5) | **Forms in JS / TS / Python** — sign-up form, Pong, BMI calculator |
| [![Studio](docs/img/studio.png)](docs/img/studio.png) | [![Script UI templates](docs/img/script-ui-templates.png)](docs/img/script-ui-templates.png) |
| **C# script (`.csx`)** — address book, to-do list, function plotter | **Drawing & utilities** — spirograph (TS), mandala (Python), Pomodoro (JS) |
| [![C# script forms](docs/img/csharp-script-forms.png)](docs/img/csharp-script-forms.png) | [![Drawing templates](docs/img/studio-ui-templates.png)](docs/img/studio-ui-templates.png) |

### Official wallpapers

Eight built-in wallpapers ship with the OS — AI-generated artwork in different
moods, from the Bogor Botanical Gardens at dawn to batik-inspired art. Pick one
with `bg <name>` in the terminal (`bg list` shows them all); **nature** is the
default desktop.

[![Official Buitenzorg OS wallpapers](docs/img/wallpapers/gallery.jpg)](docs/img/wallpapers/gallery.jpg)

| `nature` | `futuristic` | `city` | `art` |
|---|---|---|---|
| [![nature](docs/img/wallpapers/wallpaper-nature.jpg)](docs/img/wallpapers/wallpaper-nature.jpg) | [![futuristic](docs/img/wallpapers/wallpaper-futuristic.jpg)](docs/img/wallpapers/wallpaper-futuristic.jpg) | [![city](docs/img/wallpapers/wallpaper-city.jpg)](docs/img/wallpapers/wallpaper-city.jpg) | [![art](docs/img/wallpapers/wallpaper-art.jpg)](docs/img/wallpapers/wallpaper-art.jpg) |
| Bogor Botanical Gardens at dawn | Neon garden city | Rainy city at blue hour | Modern kawung/parang batik |
| **`surreal`** | **`imaginary`** | **`space`** | **`minimal`** |
| [![surreal](docs/img/wallpapers/wallpaper-surreal.jpg)](docs/img/wallpapers/wallpaper-surreal.jpg) | [![imaginary](docs/img/wallpapers/wallpaper-imaginary.jpg)](docs/img/wallpapers/wallpaper-imaginary.jpg) | [![space](docs/img/wallpapers/wallpaper-space.jpg)](docs/img/wallpapers/wallpaper-space.jpg) | [![minimal](docs/img/wallpapers/wallpaper-minimal.jpg)](docs/img/wallpapers/wallpaper-minimal.jpg) |
| Upside-down banyan over the sea | Floating rainforest islands | Ringed planet + nebula | Twilight mountains |

**MagicAppGen** — the host-side AI app generator (`tools/MagicAppGen`) that
writes Buitenzorg apps from a prompt:

[![MagicAppGen](docs/img/magicappgen.png)](docs/img/magicappgen.png)

More screenshots are embedded throughout the [documentation](docs/README.md).

## Quickstart

**Prerequisites**

| Tool | Version | Notes |
|---|---|---|
| Rust (rustup) | nightly (pinned by `kernel/rust-toolchain.toml`) | target `x86_64-unknown-none` |
| .NET SDK | 10.0+ | runtime, SDK, `bz` CLI |
| QEMU | `qemu-system-x86_64` | primary emulator |

**Fastest path (zero setup):** one script installs everything (Rust, .NET, QEMU,
bflat), builds, and boots in QEMU:

```powershell
.\scripts\quickstart.ps1     # Linux/macOS: ./scripts/quickstart.sh
```

**Daily workflow** (dependencies already installed):

```powershell
.\scripts\build.ps1          # build kernel + boot images + .NET  → dist/
.\scripts\run-qemu.ps1       # boot in QEMU (graphical + serial); add -Uefi for UEFI
.\scripts\smoke-test.ps1     # headless boot, assert milestone markers

cd kernel; cargo test -p bz-abi     # Rust-side ABI contract tests
dotnet test Buitenzorg.slnx         # C#-side ABI contract + manifest tests
dotnet run --project sdk\bz -- new console-csharp my-app   # scaffold an app
dotnet run --project sdk\bz -- pack my-app                 # -> my-app.bzpkg, an installer for the device
```

Boot a specific medium with `cargo run --release -p bzimage -- --run --media nvme`
(`ide` / `ahci` / `nvme` / `usb`). Full setup and troubleshooting:
**[Getting Started](docs/getting-started.md)**.

## Documentation

The complete, organized index lives in **[docs/README.md](docs/README.md)**.
Highlights:

| Doc | For |
|---|---|
| **[Tutorial](docs/tutorial.md)** | Zero-to-app walkthrough — **start here** |
| [Getting Started](docs/getting-started.md) | Setup, dependencies, daily workflow, troubleshooting |
| [Your First App](docs/first-app.md) | Build an app + the built-in library catalog |
| [Run in a VM](docs/run-in-vm.md) | VMware, VirtualBox, Hyper-V |
| [Install on Hardware](docs/install-hardware.md) | Flash to USB and boot a physical machine |
| [Raspberry Pi 4](docs/install-raspberry-pi.md) | The desktop on a Pi 4's HDMI, on four cores (verified on a real board) |
| [Form factors](docs/form-factors.md) | Phone, tablet, TV, watch and kiosk apps; shells, kiosk mode, headless, Mikro |
| [Debugging & Profiling](docs/debugging.md) | GDB attach + the TSC zone profiler |
| [Managed Apps + Buitenzorg.UI](docs/managed-apps.md) | The managed app folder and the Avalonia-style UI toolkit |
| [C# compiler on the device](docs/csharp-compiler.md) | `csc`: Roslyn compiles and runs C# inside Buitenzorg |
| [2D graphics](docs/graphics-2d.md) · [Avalonia](docs/avalonia.md) | System.Drawing, SkiaSharp and unmodified Avalonia 11 in C# apps |
| [Al-Qur'an](docs/quran.md) | The Qur'an reader: translations, search, bookmarks, recitation per ayah |
| [Syscall ABI](docs/abi.md) | The v1 ABI table and evolution rules |
| [CHANGELOG](CHANGELOG.md) · [CONTRIBUTING](CONTRIBUTING.md) | Release history · how to contribute |

## Architecture

Ten layers, bottom-up (see [requirements.md](requirements.md) §3):

```
Hardware → Bootloader (Rust) → Kernel (Rust, ring 0) → Drivers →
Managed Runtime (.NET — the critical bridge) → System Services (C#) →
AI Subsystem (C#) → Desktop Environment (C#) → App Framework (polyglot) → Apps
```

The **interop rules** (§4) are the heart of the design: all cross-language calls
go through the C ABI; only primitives, pointers, and `#[repr(C)]` structs cross
the boundary; syscall numbers form a stable, append-only table; large data
(framebuffers, files, tensors) uses zero-copy shared memory; and managed objects
are GC-pinned while Rust holds pointers to them. The kernel side
(`kernel/abi`) and the C# mirror (`runtime/Buitenzorg.Runtime/Sys`) are held in
lockstep by identical contract tests — change one side without the other and the
tests go red.

## Repository layout

```
kernel/            Rust workspace (nightly, no_std)
  abi/               bz-abi — the syscall ABI v1 contract (source of truth)
  bzkernel/          ring-0 kernel: boot, console, GDT/IDT, memory, heap, syscalls, drivers
  bzimage/           boot-image builder (UEFI + BIOS) + QEMU runner
runtime/           C# managed world
  Buitenzorg.Runtime/        ABI mirror, syscall backends, app manifest
  Buitenzorg.Runtime.Tests/  ABI + manifest contract tests
  samples/                   HelloBuitenzorg (host-sim sample)
userland/          ring-3 programs (bflat/zerolib C# + bzstart.rs shim → *.elf)
sdk/               bz CLI + app templates + VS Code extension
tools/             third-party toolchains (bflat) — gitignored
ai/  apps/         AI subsystem (v0.12) · preloaded suite (v0.16)
docs/  scripts/  dist/   documentation · build & run scripts · image output (gitignored)
```

## Roadmap

- **[PLAN.md](PLAN.md)** — product roadmap, version by version (v0.1 → v1.x). *(ID)*
- **[Progress.md](Progress.md)** — per-feature checklist tracker. *(ID)*
- **[requirements.md](requirements.md)** — full technical spec; §16 roadmap, §17 checklist. *(ID)*

## Contributing

See **[CONTRIBUTING.md](CONTRIBUTING.md)** for coding standards and the PR flow.
The golden rule: **any ABI change must touch both sides plus both contract test
suites plus `docs/abi.md` in the same change**, and syscall numbers are
append-only.

## Credits

**Buitenzorg OS** is made by **Gravicode Studios**, led by **Kang Fadhil**. This
attribution also appears inside the OS itself — the boot logo, the desktop
**Welcome** window, and the shell `ver` / `about` commands.

## License

Released under the **MIT License** — see [LICENSE](LICENSE).
© 2026 Gravicode Studios.
