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
    foreach ($target in @("aarch64-unknown-none", "riscv64imac-unknown-none-elf")) {
        Write-Host "==> clrhost ($target)"
        cargo build --release --target $target
        if ($LASTEXITCODE -ne 0) { throw "clrhost build failed for $target" }
    }
} finally {
    Pop-Location
}
