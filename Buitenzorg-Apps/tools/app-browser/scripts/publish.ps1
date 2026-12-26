# Publish Buitenzorg App Browser for Windows, macOS, and Linux
param(
    [string[]]$Runtimes = @("win-x64", "osx-arm64", "osx-x64", "linux-x64", "linux-arm64"),
    [switch]$SelfContained
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "BuitenzorgAppBrowser.csproj"
$outRoot = Join-Path $root "publish"

foreach ($rid in $Runtimes) {
    $outDir = Join-Path $outRoot $rid
    Write-Host "==> Publishing BuitenzorgAppBrowser for $rid -> $outDir"
    $sc = if ($SelfContained) { "true" } else { "false" }
    dotnet publish $proj -c Release -r $rid --self-contained $sc -o $outDir --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $rid" }
}
Write-Host "Done! Artifacts written to $outRoot"
