# Ocb for Buitenzorg OS: Architecture

Ocb is upstream's program, built from a pinned commit with a small patch.

| Part | Where | What it does |
|---|---|---|
| Screen, sessions, tools, providers, MCP | upstream, in Blood | everything a user sees |
| Self-test | `port/overlay/buitenzorg.blood`, `port/overlay/engine/buitenzorg.blood` | `ocb --selftest`: edits, patches, settings, commands, files; no model and no network |
| Changes | `port/01-buitenzorg.patch` | three: the self-test's entry; the shell tool runs `sh -c COMMAND` directly; MCP servers start without the guard process |
| Language | `src/Common/blood-port/lang.c` | `LANG` follows the desktop's language |

Upstream wraps every command in a script that uses `trap`, `exec` and job control, so that nothing outlives a program that was killed. Buitenzorg's shell has none of these, and does not need them: what a program starts ends with it.

## How it runs

- **Commands** go through `posix_spawn` of the C library, which gives each one a shell of its own without a screen (permission `system`).
- **Requests** go through the system's `curl`, as upstream does on macOS.
- **The screen** is drawn with terminal sequences; Konsol shows it in 24-bit colour, with the mouse.
- **Signals:** `signalfd` tells of Ctrl+C and of a closing window; sessions are saved before it ends.
- **Files:** sessions in `/disk/.local/share/ocb`, settings in `/disk/.config/opencode`.

These needed new parts in the OS (posix_spawn, signals, `curl`, raw-mode line feeds), so the package wants Buitenzorg OS from 2027-01-01 on.

## Build

`src/Common/blood-port/build.py` fetches the commit and Blood 0.0.25, applies the patch, has Blood write LLVM IR (270 files), compiles that with Zig's clang and links one static ELF.
