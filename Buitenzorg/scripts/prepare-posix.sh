#!/usr/bin/env bash
# The C library for ported programs: zig's own musl with the pieces of
# userland/posix/musl laid over it, so that its system calls are calls of
# userland/posix/src (Linux calls in terms of Buitenzorg's). Makes
#   kernel/target/posix/zig-lib         zig's library folder with that musl
#   kernel/target/posix/<arch>/libbz.a  the layer itself
#   kernel/target/posix/cc, c++         compilers:  BZ_ARCH=x86_64 cc -O2 ...
# Needs zig (scripts/fetch-doom.sh downloads it, pinned).
#   scripts/prepare-posix.sh [x86_64|aarch64|riscv64|all]   (default all)
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
zigdir="$root/kernel/target/doom/zig"
zig="$zigdir/zig"
[ -x "$zig" ] || zig="$zigdir/zig.exe"
[ -x "$zig" ] || { echo "prepare-posix: zig not found (run scripts/fetch-doom.sh first)"; exit 1; }
out="$root/kernel/target/posix"
src="$root/userland/posix"
lib="$out/zig-lib"
mkdir -p "$out"
if [ ! -f "$lib/.complete" ]; then
    rm -rf "$lib.new"
    cp -r "$zigdir/lib" "$lib.new"
    touch "$lib.new/.complete"
    rm -rf "$lib"
    mv "$lib.new" "$lib"
fi
cp -r "$src/musl/." "$lib/libc/musl/"

native() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else echo "$1"; fi; }
for tool in cc c++; do
    cat > "$out/$tool" <<SH
#!/usr/bin/env bash
# made by scripts/prepare-posix.sh
arch="\${BZ_ARCH:-x86_64}"
case "\$arch" in
    x86_64) cpu="-mcpu=x86_64" ;;
    aarch64) cpu="-mcpu=generic" ;;
    riscv64) cpu="-mcpu=baseline_rv64" ;;
    *) echo "BZ_ARCH: x86_64, aarch64 or riscv64" >&2; exit 1 ;;
esac
export ZIG_LIB_DIR="$(native "$lib")"
link=(-static -fno-pie -Wl,--image-base=0x400000 "$(native "$out")/\$arch/libbz.a")
for a in "\$@"; do case "\$a" in -c|-S|-E|-M|-MM|--version|-dumpversion|-dumpmachine) link=() ;; esac; done
exec "$(native "$zig")" $tool -target "\$arch-linux-musl" "\$cpu" -fno-sanitize=all -fno-stack-protector "\$@" "\${link[@]}"
SH
    chmod +x "$out/$tool"
done
for tool in ar ranlib; do
    printf '#!/usr/bin/env bash\n# made by scripts/prepare-posix.sh\nexec "%s" %s "$@"\n' "$(native "$zig")" "$tool" > "$out/$tool"
    chmod +x "$out/$tool"
done

arches="${1:-all}"
[ "$arches" = all ] && arches="x86_64 aarch64 riscv64"
build() {
    local arch=$1 dir="$out/$1" objs=() f o
    mkdir -p "$dir/obj"
    for f in "$src"/src/*.c; do
        o="$dir/obj/$(basename "${f%.c}").o"
        BZ_ARCH=$arch "$out/cc" -O2 -Wall -Wextra -Wno-unused-parameter -c "$(native "$f")" -o "$(native "$o")"
        objs+=("$(native "$o")")
    done
    rm -f "$dir/libbz.a"
    "$out/ar" rcs "$(native "$dir/libbz.a")" "${objs[@]}"
    echo "prepare-posix: $dir/libbz.a ($(wc -c < "$dir/libbz.a") bytes)"
}
jobs=()
for arch in $arches; do build "$arch" & jobs+=($!); done
for j in "${jobs[@]}"; do wait "$j"; done
