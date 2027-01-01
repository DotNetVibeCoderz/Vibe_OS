# Marbots for Buitenzorg OS: Architecture

Marbots is upstream's server, built from a pinned commit with a small patch. RustCLR runs it as ordinary .NET assemblies; its pages are Blazor pages that Peramban shows.

| Part | Where | What it does |
|---|---|---|
| Bots, orchestration, tools, pages, API | upstream, in C# | everything a user sees |
| Self-test | `port/overlay/…/Marbots.Server/SelfTest.cs` | `marbots --selftest`: a real server and a bot at work with a scripted model; no network and no key |
| The system | `port/overlay/…/Marbots.Abstractions/Buitenzorg.cs` | whether Marbots runs on Buitenzorg, where its data goes, and what the model is told |
| The desktop | `port/overlay/…/Marbots.Server/Desktop.cs` | opens the browser when the server is ready; a second start only opens the browser |
| Changes | `port/01-buitenzorg.patch` | data in `/disk/MARBOTS`, the shell's name for the model, the pages follow the desktop's language |
| Guide | `src/Common/agent-guide/BUITENZORG.MD` | how to write console, desktop and web programs here; a bot reads it before it writes one |

## How it runs

- **ASP.NET Core** is part of the package: only the assemblies that Marbots uses, found by following their references (`"aspnet"` in `port/port.json`).
- **The pages** are Blazor with interactive server rendering. Peramban runs `blazor.web.js` and keeps a WebSocket to the server; every click travels over it.
- **The address** is `http://localhost:5170`. A server on `localhost` takes connections from this device only.
- **The database** is SQLite, the native library of the NuGet package, loaded by RustCLR.
- **Commands** of a bot go through `System.Diagnostics.Process`, which starts Buitenzorg's shell in the bot's workspace (permission `system`).
- **Files:** database, keys and workspaces in `/disk/MARBOTS`. Provider keys are encrypted there with ASP.NET's Data Protection; its key ring is in the same folder.

The server uses 700 to 850 MB of memory. WebSockets in Peramban, addresses of listening sockets, native libraries built with a stack protector and programs larger than 768 MB are new in the OS, so the package wants Buitenzorg OS from 2027-01-01 on.

## Build

`src/Common/dotnet-port/build.py` fetches the commit, applies the patch, publishes the project for .NET 10 without a runtime and packs it with `bz pack`. One package serves x86-64, ARM64 and RISC-V.
