# Fetch the pinned Blood v0.0.24 compiler toolchain into kernel/target/blood
# (SHA-256 verified, long-path safe extraction for Windows std-store).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$base = Join-Path $root 'kernel\target\blood'
New-Item -ItemType Directory -Force -Path $base | Out-Null

$ver = '0.0.24'
$archive = "blood-$ver-windows-x86_64.zip"
$expected = '4ccd1918b849cb54553112a2b00e8241a4e9b2b5f195dd6adef20937a86e1ab2'
$zip = Join-Path $base $archive
$url = "https://github.com/anomalyco/blood/releases/download/v$ver/$archive"

if (-not (Test-Path $zip) -or ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLower() -ne $expected)) {
    Write-Host "fetch-blood: downloading $url"
    & curl.exe -fsSL -o "$zip.part" $url
    if ($LASTEXITCODE -ne 0) { throw "curl failed with exit code $LASTEXITCODE" }
    $actual = (Get-FileHash "$zip.part" -Algorithm SHA256).Hash.ToLower()
    if ($actual -ne $expected) {
        Remove-Item "$zip.part" -Force -ErrorAction SilentlyContinue
        throw "fetch-blood: checksum mismatch for $archive ($actual != $expected)"
    }
    Move-Item -Force "$zip.part" $zip
}

$toolchain = Join-Path $base 'toolchain'
$stamp = Join-Path $toolchain ".version-$ver"
if (-not (Test-Path $stamp)) {
    $py = (Get-Command python -ErrorAction SilentlyContinue).Source
    if (-not $py) { $py = (Get-Command python3 -ErrorAction SilentlyContinue).Source }
    if ($py) {
        & $py -c @"
import os, shutil, sys, zipfile
src_zip, dst = sys.argv[1], os.path.abspath(sys.argv[2])
if os.path.exists(r'\\?\\' + dst):
    shutil.rmtree(r'\\?\\' + dst)
os.makedirs(r'\\?\\' + dst, exist_ok=True)
with zipfile.ZipFile(src_zip) as zf:
    for info in zf.infolist():
        rel = info.filename.replace('/', os.sep)
        out = r'\\?\\' + os.path.join(dst, rel)
        if info.is_dir():
            os.makedirs(out, exist_ok=True)
        else:
            os.makedirs(os.path.dirname(out), exist_ok=True)
            with zf.open(info) as s, open(out, 'wb') as f:
                shutil.copyfileobj(s, f)
"@ $zip $toolchain
        if ($LASTEXITCODE -ne 0) { throw "python extraction failed" }
    } else {
        if (Test-Path $toolchain) { Remove-Item $toolchain -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $toolchain | Out-Null
        & tar.exe -xf $zip -C $toolchain
        if ($LASTEXITCODE -ne 0) { throw "tar extraction failed" }
    }
    Set-Content -Path $stamp -Value $ver -Encoding ascii
}

$bin = Join-Path $toolchain 'bin\blood.exe'
if (-not (Test-Path $bin)) { throw "fetch-blood: $bin not found" }
$v = (& $bin --version | Select-Object -First 1)
Write-Host "fetch-blood: ready in $toolchain ($v)"
