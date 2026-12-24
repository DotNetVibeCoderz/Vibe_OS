#!/usr/bin/env bash
# The managed C# runtime host (RustCLR, userland/clrhost) for every
# architecture: userland/clrhost/target/<target>/release/clrhost, which
# bzimage packs as /disk/CLRHOST.ELF into the matching image. Fetches RustCLR
# (github.com/DotNetVibeCoderz/Vibe_Runtime, pinned commit) on first use.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root/userland/clrhost"
# x86-64 uses its own target (x86_64-bz-user.json: SSE2 instead of soft
# float) with core/alloc rebuilt for it.
echo "==> clrhost (x86_64-bz-user)"
cargo build --release --target x86_64-bz-user.json -Zbuild-std=core,alloc -Zbuild-std-features=compiler-builtins-mem -Zjson-target-spec
for target in aarch64-unknown-none riscv64gc-unknown-none-elf; do
    echo "==> clrhost ($target)"
    cargo build --release --target "$target"
done
# .NET's own library for that RustCLR, and its licences: /disk/DOTNET
bcl="$(cargo metadata --format-version 1 --filter-platform x86_64-unknown-none 2>/dev/null | tr ',' '\n' | tr -s '\\' '/' | sed -n 's|.*"manifest_path":"\(.*/rustclr-bcl\)/Cargo.toml".*|\1|p' | head -1)"
lib="$bcl/managed/library"
out="$root/userland/clr-apps/dist/DOTNET"
mkdir -p "$out"
cp "$lib/library.pack" "$out/LIBRARY.PAK"
cp "$lib/LICENSE.dotnet.txt" "$out/LICENSE.TXT"
cp "$lib/THIRD-PARTY-NOTICES.dotnet.txt" "$out/NOTICES.TXT"
echo "==> $out/LIBRARY.PAK ($(wc -c < "$out/LIBRARY.PAK") bytes)"
