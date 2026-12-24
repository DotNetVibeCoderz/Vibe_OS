# The managed C# runtime host (RustCLR, userland/clrhost) for every
# architecture: userland/clrhost/target/<target>/release/clrhost, which
# bzimage packs as /disk/CLRHOST.ELF into the matching image. Fetches RustCLR
# (github.com/DotNetVibeCoderz/Vibe_Runtime, pinned commit) on first use.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location (Join-Path $root "userland\clrhost")
try {
    # x86-64 uses its own target (x86_64-bz-user.json: SSE2 instead of soft
    # float) with core/alloc rebuilt for it.
    Write-Host "==> clrhost (x86_64-bz-user)"
    cargo build --release --target x86_64-bz-user.json "-Zbuild-std=core,alloc" "-Zbuild-std-features=compiler-builtins-mem" -Zjson-target-spec
    if ($LASTEXITCODE -ne 0) { throw "clrhost build failed for x86_64-bz-user" }
    foreach ($target in @("aarch64-unknown-none", "riscv64gc-unknown-none-elf")) {
        Write-Host "==> clrhost ($target)"
        cargo build --release --target $target
        if ($LASTEXITCODE -ne 0) { throw "clrhost build failed for $target" }
    }
    # .NET's own library for that RustCLR, and its licences: /disk/DOTNET
    $meta = cargo metadata --format-version 1 --filter-platform x86_64-unknown-none | ConvertFrom-Json
    $bcl = Split-Path -Parent ($meta.packages | Where-Object { $_.name -eq "rustclr-bcl" } | Select-Object -First 1).manifest_path
    $lib = Join-Path $bcl "managed\library"
    $out = Join-Path $root "userland\clr-apps\dist\DOTNET"
    New-Item -ItemType Directory -Force $out | Out-Null
    Copy-Item (Join-Path $lib "library.pack") (Join-Path $out "LIBRARY.PAK") -Force
    Copy-Item (Join-Path $lib "LICENSE.dotnet.txt") (Join-Path $out "LICENSE.TXT") -Force
    Copy-Item (Join-Path $lib "THIRD-PARTY-NOTICES.dotnet.txt") (Join-Path $out "NOTICES.TXT") -Force
    Write-Host "==> $out\LIBRARY.PAK"
} finally {
    Pop-Location
}
