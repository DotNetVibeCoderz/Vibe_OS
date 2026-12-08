# Buitenzorg Mikro (Sulur S6): the MCU watch profile. Builds the .NET watch
# app (userland\mikro\app) and the Cortex-M firmware that runs it with RustCLR
# (userland\mikro -> target\thumbv7em-none-eabihf\release\bzmikro).
# Needs the .NET SDK and the nightly thumbv7em-none-eabihf target.
# Run it: qemu-system-arm -M mps2-an386 -nographic -semihosting -kernel <bzmikro>
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location (Join-Path $root "userland\mikro\app")
try { dotnet build -c Release -nologo -v q; if ($LASTEXITCODE -ne 0) { throw "app build failed" } } finally { Pop-Location }
Push-Location (Join-Path $root "userland\mikro")
try { cargo build --release; if ($LASTEXITCODE -ne 0) { throw "firmware build failed" } } finally { Pop-Location }
Write-Host "mikro: $(Join-Path $root 'userland\mikro\target\thumbv7em-none-eabihf\release\bzmikro')"
