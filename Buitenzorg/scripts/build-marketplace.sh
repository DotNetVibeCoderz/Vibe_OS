#!/usr/bin/env bash
# The official package repository (`bz repo resmi` on a device): builds the
# packages of marketplace/src, signs them, and writes marketplace/INDEX.TXT with
# its signature. Devices read marketplace/ straight from GitHub, so what is
# committed is what they are offered.
#
#   BZ_SIGNING_KEY=~/.bz/market.key bash scripts/build-marketplace.sh [NAME...]
#
# The key is NOT in the repository. Its public half is OFFICIAL_KEY in
# kernel/bzkernel/src/repo.rs: a device takes no index signed by another one, so
# keep a copy of the key somewhere safe. A new version of a package needs a new
# "version" in its app.manifest. Pictures: python marketplace/make-art.py
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
market="$root/marketplace"
export BZ_SIGNING_KEY="${BZ_SIGNING_KEY:-$HOME/.bz/market.key}"
[ -f "$BZ_SIGNING_KEY" ] || { echo "no signing key ($BZ_SIGNING_KEY)" >&2; exit 1; }
dotnet build "$root/sdk/bz" -c Release -v q -nologo > /dev/null
bz() { dotnet "$root/sdk/bz/bin/Release/net10.0/bz.dll" "$@"; }
mkdir -p "$market/ICONS"

for dir in "$market"/src/*/; do
    dir="${dir%/}"
    name="$(basename "$dir")"
    [ -f "$dir/app.manifest" ] || continue
    [ $# -eq 0 ] || [[ " $* " == *" $name "* ]] || continue
    project="$(ls "$dir"/*.csproj 2> /dev/null | head -1 || true)"
    if [ -n "$project" ]; then
        dll="$(basename "$project" .csproj)"
        dotnet build "$project" -c Release -v q -nologo > /dev/null
        dotnet "$dir/bin/Release/net10.0/$dll.dll" --selftest < /dev/null
        # libraries of NuGet: `bz pack` publishes the project itself
        if ! grep -q PackageReference "$project"; then
            mkdir -p "$dir/package"
            cp "$dir/bin/Release/net10.0/$dll.dll" "$dir/package/$(echo "$dll" | tr '[:lower:]' '[:upper:]').DLL"
        fi
    fi
    version="$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' "$dir/app.manifest" | head -1)"
    # one version of each on offer: an older one stays in git's history
    rm -f "$market/$name"-[0-9]*.bzpkg
    bz pack "$dir" --sign -o "$market/$name-$version.bzpkg"
    rm -f "$market/$name-$version.png"
    cp "$dir/icon.png" "$market/ICONS/$name.png"
done
# a language model is a line in the index; its file stays where its makers keep it
for model in "$market"/*.model; do cp "$market/src/model/icon.png" "$market/ICONS/$(basename "$model" .model).png"; done

# Include third-party & community packages from sibling Buitenzorg-Apps/packages/ using absolute GitHub raw URLs
extra_args=()
apps_pkg="$root/../Buitenzorg-Apps/packages"
if [ -d "$apps_pkg" ]; then
    extra_args=(--extra "$apps_pkg" "https://raw.githubusercontent.com/DotNetVibeCoderz/Vibe_OS/main/Buitenzorg-Apps/packages")
fi
bz repo index "$market" --sign "${extra_args[@]}"
