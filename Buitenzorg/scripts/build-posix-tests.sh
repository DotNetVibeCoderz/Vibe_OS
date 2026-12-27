#!/usr/bin/env bash
# The test program of the ported C library (userland/posix/tests/musl.c) for
# every architecture -> kernel/target/posix/elf/<arch>/MUSL.ELF, which bzimage
# puts on /disk when present. Needs zig (scripts/fetch-doom.sh).
#   scripts/build-posix-tests.sh [x86_64|aarch64|riscv64|all]   (default all)
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/kernel/target/posix"
bash "$root/scripts/prepare-posix.sh" "${1:-all}"
arches="${1:-all}"
[ "$arches" = all ] && arches="x86_64 aarch64 riscv64"
cd "$root"
build() {
    mkdir -p "$out/elf/$1"
    BZ_ARCH=$1 "$out/cc" -O2 -Wall -s -o "kernel/target/posix/elf/$1/MUSL.ELF" userland/posix/tests/musl.c
    echo "build-posix-tests: $out/elf/$1/MUSL.ELF ($(wc -c < "$out/elf/$1/MUSL.ELF") bytes)"
}
jobs=()
for arch in $arches; do build "$arch" & jobs+=($!); done
for j in "${jobs[@]}"; do wait "$j"; done
