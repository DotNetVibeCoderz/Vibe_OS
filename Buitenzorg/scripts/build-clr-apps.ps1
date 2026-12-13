# The managed C# apps (RustCLR path): `dotnet build` every project under
# userland/clr-apps and copy the assembly to userland/clr-apps/dist under its
# 8.3 /disk name. The results are committed, so images build without the
# .NET SDK; run this after changing an app. RustCLR's own conformance suites
# are copied too when a RustNetRuntime checkout is found ($env:RUSTNET_ROOT).
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$apps = Join-Path $root "userland\clr-apps"
$dist = Join-Path $apps "dist"
New-Item -ItemType Directory -Force $dist | Out-Null
$names = @{ "HelloClr" = "HELLOCLR.DLL"; "Buitenzorg.App" = "BZAPP.DLL"; "Buitenzorg.UI" = "BZUI.DLL"; "HelloGui" = "HELLOGUI.DLL"; "Buitenzorg.Three" = "BZTHREE.DLL"; "Buitenzorg.Game" = "BZGAME.DLL" }
foreach ($proj in Get-ChildItem -Path $apps -Filter *.csproj -Recurse) {
    $name = $proj.BaseName
    $out = if ($names.ContainsKey($name)) { $names[$name] } else { ($name.Substring(0, [Math]::Min(8, $name.Length))).ToUpper() + ".DLL" }
    Write-Host "==> dotnet build $name -> $out"
    dotnet build $proj.FullName -c Release -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed: $name" }
    Copy-Item (Join-Path $proj.DirectoryName "bin\Release\net10.0\$name.dll") (Join-Path $dist $out) -Force
    # its portable PDB beside it (X.DLL -> X.PDB): source-level debugging on
    # the device (`run X --clrdap`)
    $pdb = Join-Path $proj.DirectoryName "bin\Release\net10.0\$name.pdb"
    if (Test-Path $pdb) { Copy-Item $pdb (Join-Path $dist ($out.Substring(0, $out.Length - 4) + ".PDB")) -Force }
}
$rustnet = if ($env:RUSTNET_ROOT) { $env:RUSTNET_ROOT } else { Join-Path $root "..\..\Vibe_Runtime\RustNetRuntime" }
# The RustCLR fixtures (CONFORM.DLL, MODERN.DLL) are committed, built from the
# commit clrhost pins; rebuilding them from a checkout at another commit (or
# with uncommitted work) gives assemblies the pinned runtime cannot run.
# Only on request: $env:BZ_REBUILD_FIXTURES = "1" with the checkout at the pin.
if ($env:BZ_REBUILD_FIXTURES -eq "1" -and (Test-Path (Join-Path $rustnet "tests\fixtures"))) {
    foreach ($pair in @(@("Conformance", "CONFORM.DLL"), @("ModernSyntax", "MODERN.DLL"))) {
        $fx = $pair[0]; $out = $pair[1]
        Write-Host "==> RustCLR fixture $fx -> $out"
        dotnet build (Join-Path $rustnet "tests\fixtures\$fx\$fx.csproj") -c Release -nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "dotnet build failed: $fx" }
        Copy-Item (Join-Path $rustnet "tests\fixtures\$fx\bin\Release\net10.0\$fx.dll") (Join-Path $dist $out) -Force
    }
}
Get-ChildItem $dist
