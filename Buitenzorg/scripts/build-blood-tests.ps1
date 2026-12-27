# Windows wrapper: runs scripts/build-blood-tests.sh with Git Bash.
#   .\scripts\build-blood-tests.ps1 [x86_64|aarch64|all]
param([string]$Arch = 'all')
$ErrorActionPreference = 'Stop'
$bash = (Get-Command bash -ErrorAction SilentlyContinue).Source
if (-not $bash -or $bash -like '*\System32\*') { $bash = 'C:\Program Files\Git\bin\bash.exe' }
& $bash (Join-Path $PSScriptRoot 'build-blood-tests.sh') $Arch
exit $LASTEXITCODE
