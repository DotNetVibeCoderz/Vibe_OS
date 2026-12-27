#!/usr/bin/env bash
# Build the Blood runtime & native SDK self-test (userland/blood + sdk/native/blood/bz)
# for x86_64 and aarch64 -> kernel/target/blood/elf/<arch>/BLOOD.ELF, which
# bzimage puts on /disk when present.
# Needs zig (scripts/fetch-doom.sh), userland/posix (scripts/prepare-posix.sh),
# and blood v0.0.24 (scripts/fetch-blood.sh).
#   scripts/build-blood-tests.sh [x86_64|aarch64|all]   (default all)
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
blood_base="$root/kernel/target/blood"
posix_out="$root/kernel/target/posix"
zigdir="$root/kernel/target/doom/zig"
zig="$zigdir/zig"
[ -x "$zig" ] || zig="$zigdir/zig.exe"
[ -x "$zig" ] || { echo "build-blood-tests: zig not found (run scripts/fetch-doom.sh first)" >&2; exit 1; }

BLOOD=""
for candidate in "$blood_base/toolchain/bin/blood.exe" "$blood_base/toolchain/bin/blood" "$blood_base/toolchain/blood"; do
    if [ -x "$candidate" ]; then BLOOD="$candidate"; break; fi
done
[ -n "$BLOOD" ] || { echo "build-blood-tests: blood not found (run scripts/fetch-blood.sh first)" >&2; exit 1; }

arches="${1:-all}"
[ "$arches" = all ] && arches="x86_64 aarch64"

# Ensure userland/posix libbz.a is prepared for requested architectures
for arch in $arches; do
    if [ ! -f "$posix_out/$arch/libbz.a" ]; then
        bash "$root/scripts/prepare-posix.sh" "$arch"
    fi
done

native() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else echo "$1"; fi; }

work="$blood_base/work"
rm -rf "$work"
mkdir -p "$work/app" "$work/lbblood" "$work/heroui" "$work/bz" "$work/hero"
cp -r "$root/userland/blood/." "$work/app/"
cp -r "$root/userland/blood-bench/." "$work/lbblood/"
cp -r "$root/userland/blood-heroui/." "$work/heroui/"
cp -r "$root/sdk/native/blood/bz/." "$work/bz/"
for p in core theme components scene; do
    cp -r "$root/sdk/native/blood/hero/$p" "$work/hero/$p"
done
cp "$root/sdk/native/blood/hero/package.lock" "$work/package.lock"
printf 'Workspace { members: ["app", "lbblood", "heroui", "bz", "hero/core", "hero/theme", "hero/components", "hero/scene"] }\n' > "$work/workspace.blood"

(cd "$work" && BLOOD_TOOLCHAIN=local "$BLOOD" check)

J="${JOBS:-$(nproc 2>/dev/null || sysctl -n hw.ncpu 2>/dev/null || echo 4)}"
ZIG_NATIVE="$(native "$zig")"
ZIG_LIB_NATIVE="$(native "$posix_out/zig-lib")"

build_entry() {
    local arch="$1"
    local cpu="$2"
    local triple="$3"
    local entry="$4"
    local elf_name="$5"

    local ir_dir="$blood_base/ir/$arch/$elf_name"
    local obj_dir="$blood_base/obj/$arch/$elf_name"
    local elf_dir="$blood_base/elf/$arch"
    rm -rf "$ir_dir" "$obj_dir"
    mkdir -p "$ir_dir" "$obj_dir" "$elf_dir"

    (cd "$work" && BLOOD_TOOLCHAIN=local BLOOD_CPU=generic "$BLOOD" build "$entry" --target "$triple" --emit ir --release -o "$(native "$ir_dir")")

    local cache="$HOME/.bz/cache/zig-$arch"
    mkdir -p "$cache"
    export ZIG_LIB_DIR="$ZIG_LIB_NATIVE"
    export ZIG_LOCAL_CACHE_DIR="$(native "$cache")"
    export ZIG_GLOBAL_CACHE_DIR="$(native "$cache")"

    # Compile all LLVM IR shards in parallel
    find "$ir_dir" -maxdepth 1 -name '*.ll' -print0 | xargs -0 -P "$J" -I {} bash -c '
        ll="$1"; base="$(basename "${ll%.ll}")"
        if command -v cygpath >/dev/null 2>&1; then ll="$(cygpath -m "$ll")"; out="$(cygpath -m "$2/$base.o")"; else out="$2/$base.o"; fi
        exec "$3" cc -target "$4-linux-musl" "$5" -O2 -ffp-contract=off -ffunction-sections -fdata-sections \
            -fno-pie -fno-pic -fno-stack-protector -fno-sanitize=all -Wno-override-module -c "$ll" -o "$out"
    ' _ {} "$obj_dir" "$ZIG_NATIVE" "$arch" "$cpu"

    local objs=()
    for o in "$obj_dir"/*.o; do objs+=("$(native "$o")"); done

    local out_elf="$elf_dir/$elf_name"
    "$ZIG_NATIVE" cc -target "$arch-linux-musl" "$cpu" -static -fno-pie -s \
        -Wl,--image-base=0x400000 -Wl,--gc-sections \
        -o "$(native "$out_elf")" "${objs[@]}" "$(native "$posix_out/$arch/libbz.a")" -lm
    echo "build-blood-tests: $out_elf ($(wc -c < "$out_elf") bytes)"
}

build_arch() {
    local arch="$1"
    local cpu triple
    case "$arch" in
        x86_64)  cpu="-mcpu=x86_64";  triple="x86_64-unknown-linux-musl" ;;
        aarch64) cpu="-mcpu=generic"; triple="aarch64-unknown-linux-musl" ;;
        *) echo "build-blood-tests: Blood supports x86_64 and aarch64 (not $arch)" >&2; exit 1 ;;
    esac

    build_entry "$arch" "$cpu" "$triple" "blood_test.main" "BLOOD.ELF"
    build_entry "$arch" "$cpu" "$triple" "lbblood.main" "LBBLOOD.ELF"
    build_entry "$arch" "$cpu" "$triple" "blood_heroui.main" "HEROUI.ELF"
}

for arch in $arches; do
    build_arch "$arch"
done
