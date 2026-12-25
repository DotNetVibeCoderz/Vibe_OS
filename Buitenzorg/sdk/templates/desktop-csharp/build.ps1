# Build & deploy a Buitenzorg desktop app template (Windows / PowerShell).
#
# Compiles app.cs against the Buitenzorg.UI / .Drawing library sources with
# `bflat build-il` (--stdlib:zero, the repo's patched zerolib) and the
# upstream ILCompiler (unwind + exception tables, for try/catch), links it with
# the bzstart shim (garbage collector + exception dispatcher) into a static ELF, and
# deploys it as userland/hello-csharp/userapp.elf — which the kernel image
# embeds as /disk/USERAPP.ELF, launchable in the OS with `run myapp`.
#
#   .\build.ps1              # build + deploy the ELF
#   .\build.ps1 -Run         # build + deploy, then rebuild the image and boot QEMU
#   .\build.ps1 -Libs bzgfx.cs,bzui.cs,bzbcl.cs,bzbcl2.cs   # extra library sources
#
# -RepoRoot is auto-detected (walks up for tools/bflat); pass it if the app
# folder lives outside the repo tree.
param(
    [string]$RepoRoot,
    [string[]]$Libs = @("bzgfx.cs", "bzui.cs"),
    [switch]$Run,
    # `bz pack` only wants the program
    [switch]$NoDeploy
)
$ErrorActionPreference = "Stop"
$here = $PSScriptRoot

# Locate the repo root (the folder that holds tools/bflat + userland).
if (-not $RepoRoot) {
    $d = $here
    while ($d -and -not (Test-Path (Join-Path $d "tools\bflat"))) { $d = Split-Path -Parent $d }
    if (-not $d) { throw "Could not find the Buitenzorg repo root (tools/bflat). Pass -RepoRoot." }
    $RepoRoot = $d
}
$ul = Join-Path $RepoRoot "userland\hello-csharp"
if (-not (Test-Path (Join-Path $RepoRoot "tools\bflat\bflat.exe"))) { throw "bflat not found under tools\bflat (run scripts/quickstart.ps1 first)." }
# the private bflat copy with the patched zerolib, and ILCompiler 8.0.26
$bflat = & (Join-Path $RepoRoot "scripts\prepare-bflat.ps1") | Select-Object -Last 1
$ilc = & (Join-Path $RepoRoot "scripts\prepare-ilc.ps1") | Select-Object -Last 1
$zerolib = Join-Path (Split-Path -Parent $bflat) "lib\linux\x64\zerolib.dll"
$lld = Get-ChildItem "$env:USERPROFILE\.rustup\toolchains\nightly-*\lib\rustlib\x86_64-pc-windows-msvc\bin\rust-lld.exe" |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $lld) { throw "rust-lld not found (install the rust nightly toolchain)." }

# The freestanding startup/PAL shim (shared with every C# app).
$bzstart = Join-Path $ul "bzstart.o"
if (-not (Test-Path $bzstart) -or (Get-Item (Join-Path $ul "bzstart.rs")).LastWriteTime -gt (Get-Item $bzstart).LastWriteTime) {
    Write-Host "==> rustc: bzstart.rs -> bzstart.o"
    Push-Location $ul
    & rustc +nightly --edition 2021 --crate-type staticlib --emit obj `
        --target x86_64-unknown-none -C panic=abort -C opt-level=2 -o bzstart.o bzstart.rs
    Pop-Location
    if ($LASTEXITCODE -ne 0) { throw "rustc failed" }
}

# Full paths to the library sources this app pulls in.
$libPaths = @($Libs + "bzexc.cs") | ForEach-Object { Join-Path $ul $_ }
$appCs = Join-Path $here "app.cs"

Write-Host "==> bflat build-il: app.cs + [$($Libs -join ', ')] -> il\userapp.dll"
New-Item -ItemType Directory -Force (Join-Path $here "il") | Out-Null
$il = Join-Path $here "il\userapp.dll"
& $bflat build-il $appCs @libPaths --stdlib:zero -O -o $il
if ($LASTEXITCODE -ne 0) { throw "bflat failed" }
Write-Host "==> ilc: userapp.dll -> userapp.o"
& $ilc $il $zerolib --systemmodule:zerolib --targetos:linux --targetarch:x64 `
    --Os --reflectiondata:none --directpinvoke:libSystem.Native -o (Join-Path $here "userapp.o")
if ($LASTEXITCODE -ne 0) { throw "ilc failed" }

Write-Host "==> rust-lld: link -> userapp.elf"
& $lld -flavor gnu -o (Join-Path $here "userapp.elf") -T (Join-Path $ul "user.ld") `
    --static --no-dynamic-linker -e _start (Join-Path $here "userapp.o") $bzstart
if ($LASTEXITCODE -ne 0) { throw "link failed" }

if ($NoDeploy) { exit 0 }

# Deploy: drop the ELF where build.rs embeds it as /disk/USERAPP.ELF.
Copy-Item (Join-Path $here "userapp.elf") (Join-Path $ul "userapp.elf") -Force
Write-Host "==> deployed: $ul\userapp.elf ($((Get-Item (Join-Path $here 'userapp.elf')).Length) bytes)" -ForegroundColor Green
Write-Host "    In the OS terminal, launch it with:  run myapp"

if ($Run) {
    Write-Host "==> rebuilding image + booting QEMU (run 'run myapp' at the prompt)"
    Push-Location (Join-Path $RepoRoot "kernel")
    & cargo run --release -p bzimage -- --run
    Pop-Location
}
