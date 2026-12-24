#!/usr/bin/env bash
# The managed C# apps (RustCLR path): `dotnet build` every project under
# userland/clr-apps and copy the assembly to userland/clr-apps/dist under its
# 8.3 /disk name. The results are committed, so images build without the
# .NET SDK; run this after changing an app. RustCLR's own conformance suites
# are copied too when a RustNetRuntime checkout is found (RUSTNET_ROOT).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
apps="$root/userland/clr-apps"
dist="$apps/dist"
mkdir -p "$dist"
# project name -> 8.3 file name on /disk
declare -A names=([HelloClr]=HELLOCLR.DLL [Buitenzorg.App]=BZAPP.DLL [Buitenzorg.UI]=BZUI.DLL [HelloGui]=HELLOGUI.DLL [Buitenzorg.Three]=BZTHREE.DLL [Buitenzorg.Game]=BZGAME.DLL [Buitenzorg.Avalonia]=BZAVALON.DLL)
for proj in "$apps"/*/*.csproj; do
    name="$(basename "$proj" .csproj)"
    out="${names[$name]:-$(echo "${name:0:8}" | tr '[:lower:]' '[:upper:]').DLL}"
    echo "==> dotnet build $name -> $out"
    dotnet build "$proj" -c Release -nologo -v q
    cp "$(dirname "$proj")/bin/Release/net10.0/$name.dll" "$dist/$out"
    # its portable PDB beside it (X.DLL -> X.PDB): source-level debugging on
    # the device (`run X --clrdap`)
    pdb="$(dirname "$proj")/bin/Release/net10.0/$name.pdb"
    [ -f "$pdb" ] && cp "$pdb" "$dist/${out%.DLL}.PDB"
done
# Avalonia (the NuGet packages, MIT): every assembly starts with the same
# eight letters, so they go to /disk/AVALONIA under fixed 8.3 names and
# ASMMAP.TXT tells clrhost which file holds which assembly. SkiaSharp and
# HarfBuzzSharp are not copied: RustBCL supplies them. Keep in step with
# build-clr-apps.ps1.
declare -A avalonia=([Avalonia]=AVALONIA.DLL [Avalonia.Base]=AVBASE.DLL [Avalonia.Controls]=AVCONTRL.DLL
    [Avalonia.DesignerSupport]=AVDESIGN.DLL [Avalonia.Dialogs]=AVDIALOG.DLL [Avalonia.Headless]=AVHEADLS.DLL
    [Avalonia.Markup]=AVMARKUP.DLL [Avalonia.Markup.Xaml]=AVXAML.DLL [Avalonia.Metal]=AVMETAL.DLL
    [Avalonia.MicroCom]=AVMICROC.DLL [Avalonia.OpenGL]=AVOPENGL.DLL [Avalonia.Remote.Protocol]=AVREMOTE.DLL
    [Avalonia.Skia]=AVSKIA.DLL [Avalonia.Themes.Fluent]=AVFLUENT.DLL [Avalonia.Vulkan]=AVVULKAN.DLL
    [MicroCom.Runtime]=MICROCOM.DLL)
av_out="$apps/MAvalon/bin/Release/net10.0"
map="# Assembly name = file under /disk (clrhost reads this; FAT names are 8.3)"
if [ -d "$av_out" ]; then
    mkdir -p "$dist/AVALONIA"
    for dll in $(ls "$av_out"/*.dll | sort); do
        n="$(basename "$dll" .dll)"
        case "$n" in Avalonia*|MicroCom.Runtime) ;; *) continue ;; esac
        f="${avalonia[$n]:-}"
        [ -n "$f" ] || { echo "no 8.3 name for $n (add it to build-clr-apps)" >&2; exit 1; }
        cp "$dll" "$dist/AVALONIA/$f"
        map="$map"$'\n'"$n=AVALONIA/$f"
    done
    cp "$apps/Buitenzorg.Avalonia/AVALONIA-LICENSE.TXT" "$dist/AVALONIA/LICENSE.TXT"
fi
# Roslyn (MCSC.DLL, `csc`): Microsoft.CodeAnalysis(.CSharp) from MCsc's output,
# System.Reflection.Metadata from the NuGet cache (the .NET SDK resolves it to
# the framework's copy, so it is not in bin/), and the reference assemblies
# programs compile against: the .NET 10 targeting pack in one compressed file,
# written by csc itself. Keep in step with build-clr-apps.ps1.
cs_out="$apps/MCsc/bin/Release/net10.0"
if [ -d "$cs_out" ]; then
    mkdir -p "$dist/ROSLYN"
    cp "$cs_out/Microsoft.CodeAnalysis.dll" "$dist/ROSLYN/MCA.DLL"
    cp "$cs_out/Microsoft.CodeAnalysis.CSharp.dll" "$dist/ROSLYN/MCACS.DLL"
    nuget="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
    cp "$nuget/system.reflection.metadata/10.0.1/lib/net10.0/System.Reflection.Metadata.dll" "$dist/ROSLYN/SRM.DLL"
    map="$map"$'\n'"Microsoft.CodeAnalysis=ROSLYN/MCA.DLL"$'\n'"Microsoft.CodeAnalysis.CSharp=ROSLYN/MCACS.DLL"$'\n'"System.Reflection.Metadata=ROSLYN/SRM.DLL"
    dotnet "$cs_out/MCsc.dll" --pack-refs "$dist/ROSLYN/REFS.ZIP"
    cp "$apps/MCsc/ROSLYN-LICENSE.TXT" "$dist/ROSLYN/LICENSE.TXT"
fi
printf '%s' "$map" > "$dist/ASMMAP.TXT"
rustnet="${RUSTNET_ROOT:-$root/../../Vibe_Runtime/RustNetRuntime}"
# The RustCLR fixtures (CONFORM.DLL, MODERN.DLL) are committed, built from the
# commit clrhost pins; rebuilding them from a checkout that is at another
# commit (or has uncommitted work) gives assemblies the pinned runtime cannot
# run. Only on request: BZ_REBUILD_FIXTURES=1 with the checkout at the pin.
if [ "${BZ_REBUILD_FIXTURES:-0}" = "1" ] && [ -d "$rustnet/tests/fixtures" ]; then
    for pair in Conformance:CONFORM.DLL ModernSyntax:MODERN.DLL; do
        fx="${pair%%:*}"; out="${pair#*:}"
        echo "==> RustCLR fixture $fx -> $out"
        dotnet build "$rustnet/tests/fixtures/$fx/$fx.csproj" -c Release -nologo -v q
        cp "$rustnet/tests/fixtures/$fx/bin/Release/net10.0/$fx.dll" "$dist/$out"
    done
fi
ls -la "$dist"
