#!/usr/bin/env bash
# Fetch the pinned Blood compiler toolchain (v0.0.24) into kernel/target/blood
# (not committed: ~124 MB binary + precompiled std-store), checked against a
# pinned SHA-256 per host platform.
# Used by scripts/build-blood-tests.* and `bz pack` for Blood projects.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
base="$root/kernel/target/blood"
mkdir -p "$base"
cd "$base"

BLOOD_VER="0.0.24"
case "$(uname -s)-$(uname -m)" in
    MINGW*-*|MSYS*-*|CYGWIN*-*)
        BLOOD_ARCHIVE="blood-${BLOOD_VER}-windows-x86_64.zip"
        BLOOD_SHA256="4ccd1918b849cb54553112a2b00e8241a4e9b2b5f195dd6adef20937a86e1ab2"
        ;;
    Darwin-arm64|Darwin-aarch64)
        BLOOD_ARCHIVE="blood-${BLOOD_VER}-macos-arm64.tar.gz"
        BLOOD_SHA256="092cfc0b1a1b47b59e237d0ccf419a0c39ccc57e2f88b348fea947490574fac7"
        ;;
    Linux-x86_64)
        BLOOD_ARCHIVE="blood-${BLOOD_VER}-linux-x86_64.tar.gz"
        BLOOD_SHA256="e17a873659d8efbc8b772a50fdfda5d4caa34918f03d69b7bbc519028aceda94"
        ;;
    Linux-aarch64|Linux-arm64)
        BLOOD_ARCHIVE="blood-${BLOOD_VER}-linux-arm64.tar.gz"
        BLOOD_SHA256="668b100fa33ad18a6ecd06977bf758c0c24eccdcdf2ea8f813d37d83c7f483d9"
        ;;
    *)
        echo "fetch-blood: unsupported host $(uname -s)-$(uname -m) for Blood ${BLOOD_VER}" >&2
        exit 1
        ;;
esac

check_sha() {
    if command -v sha256sum >/dev/null 2>&1; then
        echo "$1  $2" | sha256sum -c --status 2>/dev/null
    else
        echo "$1  $2" | shasum -a 256 -c --status 2>/dev/null
    fi
}

URL="https://github.com/anomalyco/blood/releases/download/v${BLOOD_VER}/${BLOOD_ARCHIVE}"
if [ ! -f "$BLOOD_ARCHIVE" ] || ! check_sha "$BLOOD_SHA256" "$BLOOD_ARCHIVE"; then
    echo "fetch-blood: downloading $URL"
    curl -fsSL -o "${BLOOD_ARCHIVE}.part" "$URL"
    if ! check_sha "$BLOOD_SHA256" "${BLOOD_ARCHIVE}.part"; then
        echo "fetch-blood: checksum mismatch for ${BLOOD_ARCHIVE}" >&2
        rm -f "${BLOOD_ARCHIVE}.part"
        exit 1
    fi
    mv "${BLOOD_ARCHIVE}.part" "$BLOOD_ARCHIVE"
fi

if [ ! -f "toolchain/.version-${BLOOD_VER}" ]; then
    rm -rf toolchain.new
    mkdir -p toolchain.new
    case "$BLOOD_ARCHIVE" in
        *.zip)
            # std-store contains long hash paths that exceed Win32 MAX_PATH in
            # naive unzippers; use Python with \\?\ extended paths on Windows.
            if command -v python3 >/dev/null 2>&1; then PY=python3; else PY=python; fi
            if command -v "$PY" >/dev/null 2>&1; then
                "$PY" - "$BLOOD_ARCHIVE" "toolchain.new" <<'PY'
import os, shutil, sys, zipfile
src_zip, dst = sys.argv[1], os.path.abspath(sys.argv[2])
prefix = r'\\?\\' if os.name == 'nt' else ''
with zipfile.ZipFile(src_zip) as zf:
    for info in zf.infolist():
        rel = info.filename.replace('/', os.sep)
        out = prefix + os.path.join(dst, rel)
        if info.is_dir():
            os.makedirs(out, exist_ok=True)
        else:
            os.makedirs(os.path.dirname(out), exist_ok=True)
            with zf.open(info) as s, open(out, 'wb') as f:
                shutil.copyfileobj(s, f)
PY
            else
                unzip -q "$BLOOD_ARCHIVE" -d toolchain.new
            fi
            ;;
        *.tar.gz)
            tar -xzf "$BLOOD_ARCHIVE" -C toolchain.new
            ;;
    esac
    touch "toolchain.new/.version-${BLOOD_VER}"
    if [ -d toolchain ]; then
        chmod -R u+w toolchain 2>/dev/null || true
        rm -rf toolchain
    fi
    mv toolchain.new toolchain
fi

BIN=""
for candidate in "$base/toolchain/bin/blood.exe" "$base/toolchain/bin/blood" "$base/toolchain/blood"; do
    if [ -x "$candidate" ]; then BIN="$candidate"; break; fi
done
[ -n "$BIN" ] || { echo "fetch-blood: blood binary not found in $base/toolchain" >&2; exit 1; }
echo "fetch-blood: ready in $base/toolchain ($("$BIN" --version 2>/dev/null | head -1))"
