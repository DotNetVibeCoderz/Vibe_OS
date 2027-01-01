#!/usr/bin/env python3
"""Builds and packs a .NET program for Buitenzorg OS from its upstream sources.

    python build.py <app folder> [--keep]

The app folder has app.manifest, icon.png and port/port.json: the upstream repository, the commit, the folder in it, the
project and the package's name. Every port/*.patch is applied to the sources, and what is in port/overlay is copied over
them (both from the root of the repository). `bz pack` publishes the project and makes the package, which goes to
packages/<Category>/<App>/. Its folder ASSETS has LICENSE.TXT with the licences of everything in the package, and the
files port.json names in "assets" (from the root of this repository). A program that uses ASP.NET Core says which one in
"aspnet" ("10.0.15"): the libraries of it that the program needs are packed beside it.

--keep: build what is in target/upstream now, with changes made there by hand.
"""
import argparse
import glob
import hashlib
import json
import os
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
APPS = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BZ = os.environ.get("BZ_ROOT") or os.path.join(os.path.dirname(APPS), "Buitenzorg")
BZ_DLL = os.path.join(BZ, "sdk", "bz", "bin", "Release", "net10.0", "bz.dll")
NUGET = os.environ.get("NUGET_PACKAGES") or os.path.join(os.path.expanduser("~"), ".nuget", "packages")
MOST = 64 * 1024 * 1024  # bzpkg.rs MAX_TOTAL


def run(cmd, **kw):
    r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", **kw)
    if r.returncode:
        raise SystemExit(f"{' '.join(map(str, cmd[:6]))} ... failed ({r.returncode}):\n{(r.stdout + r.stderr)[-4000:]}")
    return r.stdout


def sources(app, port, work):
    """The upstream commit with our changes, always from the start."""
    git = ["git", "-c", "core.autocrlf=false", "-c", "core.longpaths=true", "-C", work]
    if not os.path.isdir(os.path.join(work, ".git")):
        os.makedirs(work, exist_ok=True)
        run(["git", "init", "-q", work])
        run([*git, "remote", "add", "origin", port["repo"]])
        run([*git, "sparse-checkout", "set", *port["folders"]])
    if subprocess.run([*git, "cat-file", "-e", port["commit"]], capture_output=True).returncode:
        print(f"fetching {port['repo']} {port['commit'][:12]}", flush=True)
        run([*git, "fetch", "-q", "--depth", "1", "--filter=blob:none", "origin", port["commit"]])
    run([*git, "checkout", "-q", "-f", port["commit"]])
    run([*git, "clean", "-qfd", "-e", "bin", "-e", "obj"])
    for patch in sorted(glob.glob(os.path.join(app, "port", "*.patch"))):
        run([*git, "apply", "--whitespace=nowarn", patch])
    overlay = os.path.join(app, "port", "overlay")
    if os.path.isdir(overlay):
        shutil.copytree(overlay, work, dirs_exist_ok=True)


def aspnet(version, project, env):
    """Has the build publish the libraries of ASP.NET Core the program asks for, and those they ask for."""
    place = os.path.dirname(project)
    name = "microsoft.aspnetcore.app.runtime.linux-x64"
    package = os.path.join(NUGET, name, version)
    asks = os.path.join(place, "obj", "aspnet")
    if not os.path.isdir(package):
        os.makedirs(asks, exist_ok=True)
        with open(os.path.join(asks, "fetch.csproj"), "w", encoding="utf-8") as f:
            f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>'
                    f'<ItemGroup><PackageDownload Include="{name}" Version="[{version}]" /></ItemGroup></Project>')
        run(["dotnet", "restore", os.path.join(asks, "fetch.csproj")], env=env)
    libraries = {os.path.basename(p)[:-4]: p for p in glob.glob(os.path.join(package, "runtimes", "linux-x64", "lib", "*", "*.dll"))}
    seen = os.path.join(asks, "publish")
    shutil.rmtree(seen, ignore_errors=True)
    run(["dotnet", "publish", place, "-c", "Release", "-o", seen, "--no-self-contained"], env=env)
    own = {os.path.basename(p)[:-4] for p in glob.glob(os.path.join(seen, "*.dll"))}
    todo, need = glob.glob(os.path.join(seen, "*.dll")), set()
    while todo:
        with open(todo.pop(), "rb") as f:
            data = f.read()
        for lib, path in libraries.items():
            if lib not in need and lib not in own and b"\0" + lib.encode() + b"\0" in data:
                need.add(lib)
                todo.append(path)
    more = os.path.join(asks, "aspnet.targets")
    with open(more, "w", encoding="utf-8") as f:
        f.write(f"<Project><ItemGroup Condition=\"'$(MSBuildProjectFullPath)' == '{project}'\">\n"
                + "".join(f'  <None Include="{libraries[lib]}" Link="{lib}.dll" CopyToPublishDirectory="PreserveNewest" />\n' for lib in sorted(need)) + "</ItemGroup></Project>\n")
    env["CustomAfterMicrosoftCommonTargets"] = more
    env["GenerateDependencyFile"] = "false"  # it would say that ASP.NET Core is elsewhere
    print(f"ASP.NET Core {version}: {len(need)} of {len(libraries)} libraries")
    texts = []
    for p in ("LICENSE.txt", "THIRD-PARTY-NOTICES.TXT"):
        with open(os.path.join(package, p), encoding="utf-8-sig", errors="replace") as f:
            texts.append("\n".join(line.rstrip() for line in f.read().strip().splitlines()))
    return ("Microsoft.AspNetCore.App", version, "MIT", "(c) Microsoft Corporation. All rights reserved.", "https://github.com/dotnet/dotnet", texts)


def brought(project):
    """The NuGet packages the program is made with: (name, version, licence, whose, address, its licence files)."""
    with open(os.path.join(os.path.dirname(project), "obj", "project.assets.json"), encoding="utf-8") as f:
        assets = json.load(f)
    out = []
    for key in sorted(next(iter(assets["targets"].values())), key=str.lower):
        name, version = key.split("/")
        entry = next(iter(assets["targets"].values()))[key]
        if entry["type"] != "package" or not (entry.get("runtime") or entry.get("runtimeTargets")):
            continue
        folder = os.path.join(NUGET, name.lower(), version.lower())
        spec = ET.parse(next(iter(glob.glob(os.path.join(folder, "*.nuspec"))))).getroot()
        say = {re.sub(r"\{.*\}", "", e.tag): e for e in spec.iter()}
        said = say.get("license")
        files = [p for p in sorted(os.listdir(folder)) if re.match(r"(licen[cs]e|notice|third.?party)", p, re.I) and os.path.isfile(os.path.join(folder, p))]
        if said is not None and said.get("type") == "file" and said.text not in files:
            files.append(said.text)
        texts = []
        for p in files:
            with open(os.path.join(folder, p.replace("\\", "/")), encoding="utf-8-sig", errors="replace") as f:
                texts.append("\n".join(line.rstrip() for line in f.read().strip().splitlines()))
        kind = said.text if said is not None and said.get("type") == "expression" else "its own, below" if texts else say["licenseUrl"].text if "licenseUrl" in say else ""
        if not kind:
            raise SystemExit(f"{name} {version} does not say under what licence it is")
        whose = (say["copyright"].text if "copyright" in say else None) or (say["authors"].text if "authors" in say else "")
        site = say["repository"].get("url") if "repository" in say else (say["projectUrl"].text if "projectUrl" in say else "")
        out.append((name, version, kind, (whose or "").strip(), site or "", texts))
    return out


def licence_text(app, port, manifest, work, project, more=()):
    rel = os.path.relpath(app, APPS).replace("\\", "/")
    out = [f"{manifest['name']} {manifest['version']} for Buitenzorg OS\n\nBuilt from {port['repo']}\ncommit {port['commit']}, folder {', '.join(port['folders'])}. Our changes:\n"
           f"https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg-Apps/{rel}/port\n"]
    line = "=" * 78
    for want in port["licenses"]:
        with open(os.path.join(work, want), encoding="utf-8-sig", errors="replace") as f:
            out.append(f"\n{line}\n{want}\n{line}\n\n{f.read().strip()}\n")
    packages = sorted([*brought(project), *more], key=lambda p: p[0].lower())
    if packages:
        out.append(f"\n{line}\nLibraries in this package\n{line}\n")
        for name, version, kind, whose, site, _ in packages:
            out.append(f"\n{name} {version}\n  Licence: {kind}\n  {whose}\n  {site}\n")
        kinds = {k for _, _, kind, _, _, _ in packages for k in re.findall(r"[A-Za-z0-9.+-]+", kind) if os.path.exists(os.path.join(HERE, "licences", k + ".txt"))}
        for kind in sorted(kinds):
            with open(os.path.join(HERE, "licences", kind + ".txt"), encoding="utf-8") as f:
                out.append(f"\n{line}\n{kind}\n{line}\n\n{f.read().strip()}\n")
        whose = {}
        for name, _, _, _, _, texts in packages:
            for text in texts:
                whose.setdefault(text, []).append(name)
        for text, names in whose.items():
            out.append(f"\n{line}\n{', '.join(names)}\n{line}\n\n{text}\n")
    return "".join(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("app")
    ap.add_argument("--keep", action="store_true")
    a = ap.parse_args()
    app = os.path.abspath(a.app)
    with open(os.path.join(app, "app.manifest"), encoding="utf-8") as f:
        manifest = json.load(f)
    with open(os.path.join(app, "port", "port.json"), encoding="utf-8") as f:
        port = json.load(f)
    work = os.path.join(app, "target", "upstream")
    if not a.keep:
        sources(app, port, work)
    project = os.path.normpath(os.path.join(work, port["project"]))
    place = os.path.dirname(project)
    # the paths of this computer stay out of the program
    env = dict(os.environ, PathMap=f"{work}{os.sep}=/_/", DebugType="none", Deterministic="true", DeterministicSourcePaths="true", BZ_ROOT=BZ)
    run(["dotnet", "restore", project], env=env)
    shutil.copy2(os.path.join(app, "app.manifest"), place)
    shutil.copy2(os.path.join(app, "icon.png"), place)
    os.makedirs(os.path.join(place, "assets"), exist_ok=True)
    more = [aspnet(port["aspnet"], project, env)] if "aspnet" in port else []
    with open(os.path.join(place, "assets", "LICENSE.TXT"), "w", encoding="utf-8", newline="\n") as f:
        f.write(licence_text(app, port, manifest, work, project, more))
    for asset in port.get("assets", []):  # from the root of this repository
        shutil.copy2(os.path.join(APPS, asset), os.path.join(place, "assets"))
    out = os.path.join(APPS, "packages", os.path.relpath(app, os.path.join(APPS, "src")))
    os.makedirs(out, exist_ok=True)
    package = os.path.join(out, port["package"] + ".bzpkg")
    print(run(["dotnet", BZ_DLL, "pack", place, "--name", port["package"], "-o", package], env=env).strip())
    with open(package, "rb") as f:
        data = f.read()
    if len(data) > MOST:
        raise SystemExit(f"{len(data):,} bytes is more than the 64 MiB a package may have")
    for word in (os.path.basename(os.path.expanduser("~")), work):
        for form in (word.encode(), word.encode("utf-16-le")):
            if form.lower() in data.lower():
                raise SystemExit(f"{package} names this computer: {word}")
    name, sha = port["package"], hashlib.sha256(data).hexdigest()
    with open(package + ".sha256", "w", encoding="utf-8", newline="\n") as f:
        f.write(f"{sha}  {name}.bzpkg\n")
    for f in ("icon.png", name + ".png"):
        shutil.copy2(os.path.join(app, "icon.png"), os.path.join(out, f))
    with open(os.path.join(out, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {manifest['name']} (`{name}` v{manifest['version']})\n\n- **Package**: `{name}.bzpkg` (`{len(data):,}` bytes · `{len(data) / 1048576:.2f} MiB`)\n"
                f"- **SHA-256**: `{sha}`\n- **Category**: `{manifest['category']}`\n- **Processors**: x86_64, aarch64, riscv64 (.NET)\n"
                f"- **Upstream**: [`{port['repo'].removeprefix('https://github.com/')}/{port['folders'][0]}`]({port['repo']}/tree/{port['commit']}/{port['folders'][0]}) `{port['commit'][:12]}` (`{manifest['license']}`)\n"
                f"- **Install**: `bz install {name}` · **Run**: `run {name}`\n")
    print(f"{package}: {len(data):,} bytes, SHA-256 {sha}")


if __name__ == "__main__":
    main()
