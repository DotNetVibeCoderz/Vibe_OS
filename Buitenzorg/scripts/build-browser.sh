#!/usr/bin/env bash
# Everything Peramban, the browser, needs, in one go: zig (downloaded once,
# pinned), the C library of userland/posix, then the browser itself
# (scripts/build-browser.py). bzimage puts it on the images afterwards.
#   scripts/build-browser.sh [x86_64|aarch64|riscv64|all]   (default all)
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
zig="$here/../kernel/target/doom/zig"
[ -x "$zig/zig" ] || [ -x "$zig/zig.exe" ] || "$here/fetch-doom.sh"
"$here/prepare-posix.sh" "${1:-all}"
py=python3
"$py" -c '' 2>/dev/null || py=python
cd "$here/.."
exec "$py" scripts/build-browser.py "$@"
