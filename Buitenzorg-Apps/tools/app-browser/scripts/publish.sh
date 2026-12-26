#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJ="$ROOT/BuitenzorgAppBrowser.csproj"
OUT_ROOT="$ROOT/publish"
RIDS=("win-x64" "osx-arm64" "osx-x64" "linux-x64" "linux-arm64")

for rid in "${RIDS[@]}"; do
  echo "==> Publishing BuitenzorgAppBrowser for $rid -> $OUT_ROOT/$rid"
  dotnet publish "$PROJ" -c Release -r "$rid" --self-contained false -o "$OUT_ROOT/$rid" --nologo -v minimal
done
echo "Done! Artifacts written to $OUT_ROOT"
