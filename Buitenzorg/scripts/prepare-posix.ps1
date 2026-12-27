# Windows wrapper: runs scripts/prepare-posix.sh with Git Bash.
#   .\scripts\prepare-posix.ps1 [x86_64|aarch64|riscv64|all]
param([string]$Arch = 'all')
$ErrorActionPreference = 'Stop'
$bash = (Get-Command bash -ErrorAction SilentlyContinue).Source
if (-not $bash -or $bash -like '*\System32\*') { $bash = 'C:\Program Files\Git\bin\bash.exe' }
& $bash (Join-Path $PSScriptRoot 'prepare-posix.sh') $Arch
exit $LASTEXITCODE
