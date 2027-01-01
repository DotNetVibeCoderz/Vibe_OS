# DotCode for Buitenzorg OS: Architecture

DotCode is upstream's program, built from a pinned commit with a small patch. RustCLR runs it as ordinary .NET assemblies.

| Part | Where | What it does |
|---|---|---|
| Screen, sessions, tools, providers, MCP | upstream, in C# | everything a user sees |
| Self-test | `port/overlay/…/DotCode.Cli/SelfTest.cs` | `dotcode --selftest`: the agent at work with a scripted model; no network and no key |
| The system | `port/overlay/…/DotCode.Engine/Util/Buitenzorg.cs` | whether DotCode runs on Buitenzorg, and what the model is told about it |
| Changes | `port/01-buitenzorg.patch` | no Native AOT; the platform's name for the model; the interface follows the desktop's language; updates come from the App Store |
| Guide | `src/Common/agent-guide/BUITENZORG.MD` | how to write console, desktop and web programs here; the model reads it before it writes one |

## How it runs

- **Commands** go through `System.Diagnostics.Process`, which starts Buitenzorg's shell without a screen (permission `system`). Upstream finds it as `/bin/sh`.
- **The screen** is drawn with terminal sequences; Konsol shows it in 24-bit colour.
- **Requests** to the model go through `HttpClient`, with TLS in RustCLR.
- **Files:** settings, sessions and logs in `/disk/.dotcode`; a project's own settings in its `.dotcode` folder. `CLAUDE.md`, `AGENTS.md` and `DOTCODE.md` are read as upstream does.

`Process`, a console in raw mode and starting a program in the folder of the shell are new in the OS and in RustCLR, so the package wants Buitenzorg OS from 2027-01-01 on.

## Build

`src/Common/dotnet-port/build.py` fetches the commit, applies the patch, publishes the project for .NET 10 without a runtime and packs it with `bz pack`. One package serves x86-64, ARM64 and RISC-V.
