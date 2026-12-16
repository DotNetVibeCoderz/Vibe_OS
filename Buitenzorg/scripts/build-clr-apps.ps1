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
$names = @{ "HelloClr" = "HELLOCLR.DLL"; "Buitenzorg.App" = "BZAPP.DLL"; "Buitenzorg.UI" = "BZUI.DLL"; "HelloGui" = "HELLOGUI.DLL"; "Buitenzorg.Three" = "BZTHREE.DLL"; "Buitenzorg.Game" = "BZGAME.DLL"; "Buitenzorg.Avalonia" = "BZAVALON.DLL" }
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
# Avalonia (the NuGet packages, MIT): every assembly starts with the same
# eight letters, so they go to /disk/AVALONIA under fixed 8.3 names and
# ASMMAP.TXT tells clrhost which file holds which assembly. SkiaSharp and
# HarfBuzzSharp are not copied: RustBCL supplies them.
$avalonia = @{
    "Avalonia" = "AVALONIA.DLL"; "Avalonia.Base" = "AVBASE.DLL"; "Avalonia.Controls" = "AVCONTRL.DLL";
    "Avalonia.DesignerSupport" = "AVDESIGN.DLL"; "Avalonia.Dialogs" = "AVDIALOG.DLL"; "Avalonia.Headless" = "AVHEADLS.DLL";
    "Avalonia.Markup" = "AVMARKUP.DLL"; "Avalonia.Markup.Xaml" = "AVXAML.DLL"; "Avalonia.Metal" = "AVMETAL.DLL";
    "Avalonia.MicroCom" = "AVMICROC.DLL"; "Avalonia.OpenGL" = "AVOPENGL.DLL"; "Avalonia.Remote.Protocol" = "AVREMOTE.DLL";
    "Avalonia.Skia" = "AVSKIA.DLL"; "Avalonia.Themes.Fluent" = "AVFLUENT.DLL"; "Avalonia.Vulkan" = "AVVULKAN.DLL";
    "MicroCom.Runtime" = "MICROCOM.DLL"
}
$avOut = Join-Path $apps "MAvalon\bin\Release\net10.0"
$map = @("# Assembly name = file under /disk (clrhost reads this; FAT names are 8.3)")
if (Test-Path $avOut) {
    $avDist = Join-Path $dist "AVALONIA"
    New-Item -ItemType Directory -Force $avDist | Out-Null
    foreach ($dll in (Get-ChildItem $avOut -Filter *.dll | Sort-Object Name)) {
        $n = $dll.BaseName
        if (-not ($n.StartsWith("Avalonia") -or $n -eq "MicroCom.Runtime")) { continue }
        if (-not $avalonia.ContainsKey($n)) { throw "no 8.3 name for $n (add it to build-clr-apps)" }
        Copy-Item $dll.FullName (Join-Path $avDist $avalonia[$n]) -Force
        $map += "$n=AVALONIA/$($avalonia[$n])"
    }
    Copy-Item (Join-Path $apps "Buitenzorg.Avalonia\AVALONIA-LICENSE.TXT") (Join-Path $avDist "LICENSE.TXT") -Force
}
# Roslyn (MCSC.DLL, `csc`): Microsoft.CodeAnalysis(.CSharp) from MCsc's output,
# System.Reflection.Metadata from the NuGet cache (the .NET SDK resolves it to
# the framework's copy, so it is not in bin\), and the reference assemblies
# programs compile against, from the .NET 10 targeting pack. REFS.TXT lists
# those for MCsc. Keep in step with build-clr-apps.sh.
$csOut = Join-Path $apps "MCsc\bin\Release\net10.0"
if (Test-Path $csOut) {
    $rz = Join-Path $dist "ROSLYN"
    New-Item -ItemType Directory -Force $rz | Out-Null
    Copy-Item (Join-Path $csOut "Microsoft.CodeAnalysis.dll") (Join-Path $rz "MCA.DLL") -Force
    Copy-Item (Join-Path $csOut "Microsoft.CodeAnalysis.CSharp.dll") (Join-Path $rz "MCACS.DLL") -Force
    $nuget = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE ".nuget\packages" }
    Copy-Item (Join-Path $nuget "system.reflection.metadata\9.0.0\lib\net9.0\System.Reflection.Metadata.dll") (Join-Path $rz "SRM.DLL") -Force
    $map += "Microsoft.CodeAnalysis=ROSLYN/MCA.DLL"
    $map += "Microsoft.CodeAnalysis.CSharp=ROSLYN/MCACS.DLL"
    $map += "System.Reflection.Metadata=ROSLYN/SRM.DLL"
    $dotnetRoot = Split-Path (Get-Command dotnet).Source
    $pack = Get-ChildItem (Join-Path $dotnetRoot "packs\Microsoft.NETCore.App.Ref") -Directory | Where-Object { $_.Name -like "10.*" } |
        Sort-Object { [version]($_.Name -replace '-.*$', '') } | Select-Object -Last 1
    $refPack = Join-Path $pack.FullName "ref\net10.0"
    $refs = [ordered]@{ "System.Runtime" = "RRUNTIME.DLL"; "System.Console" = "RCONSOLE.DLL"; "System.Collections" = "RCOLLECT.DLL";
        "System.Linq" = "RLINQ.DLL"; "System.Text.RegularExpressions" = "RREGEX.DLL"; "System.Threading" = "RTHREAD.DLL";
        "System.Threading.Thread" = "RTHREADT.DLL"; "System.Runtime.InteropServices" = "RINTEROP.DLL" }
    $list = @()
    foreach ($k in $refs.Keys) {
        Copy-Item (Join-Path $refPack "$k.dll") (Join-Path $rz $refs[$k]) -Force
        $list += $refs[$k]
    }
    Set-Content -Path (Join-Path $rz "REFS.TXT") -Value (($list -join "`n") + "`n") -Encoding ascii -NoNewline
    Copy-Item (Join-Path $apps "MCsc\ROSLYN-LICENSE.TXT") (Join-Path $rz "LICENSE.TXT") -Force
}
Set-Content -Path (Join-Path $dist "ASMMAP.TXT") -Value ($map -join "`n") -Encoding ascii -NoNewline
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
