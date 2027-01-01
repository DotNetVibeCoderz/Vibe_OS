# Fcb for Buitenzorg OS: Architecture

Fcb is upstream's program, built from a pinned commit with a small patch. Nothing of its engine is changed.

| Part | Where | What it does |
|---|---|---|
| Fetching, HTML to Markdown, crawling, documents, API, MCP | upstream, 14 packages in Blood | everything a user sees |
| Welcome and self-test | `port/overlay/buitenzorg.blood` | `fcb` alone, `fcb --selftest`; Indonesian and English |
| Entry | `port/01-buitenzorg.patch` | three lines in `main()` that call them |
| Heap settings | `port/glibc_only.c` | `mallopt` and `malloc_trim`, which musl does not have |
| Language | `src/Common/blood-port/lang.c` | `LANG` follows the desktop's language |

## How it runs

- **System calls.** Blood's Linux backend calls the C library. That is musl on Buitenzorg's own calls (`libbz.a`), linked in statically: sockets, `epoll`, threads, files.
- **TLS** is Blood's own TLS 1.3, with Mozilla's root certificates built into the program.
- **Threads.** Blood's thread pool has as many workers as the machine has processors.
- **Terminal.** The manifest says `"kind": "console"`, so the Start menu opens it in Konsol.
- **Permissions:** `network`, `filesystem.read`, `filesystem.write`, and `system` for programs it starts (a browser for `fcb login`).

## Build

`src/Common/blood-port/build.py` fetches the commit and Blood 0.0.26, applies the patch, has Blood write LLVM IR (240 files), compiles that with Zig's clang and links one static ELF.
