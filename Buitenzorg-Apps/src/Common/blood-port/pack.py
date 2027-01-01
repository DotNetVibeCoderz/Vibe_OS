#!/usr/bin/env python3
"""Packs a Blood port that build.py built into packages/<Category>/<App>/.

    python pack.py <app folder>

Next to the program goes LICENSE.TXT: the licence of the upstream project and of everything it brought, the commit it
was built from, and where our changes are.
"""
import glob
import hashlib
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
APPS = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BZ = os.environ.get("BZ_ROOT") or os.path.join(os.path.dirname(APPS), "Buitenzorg")
BZ_DLL = os.path.join(BZ, "sdk", "bz", "bin", "Release", "net10.0", "bz.dll")
MOST = 64 * 1024 * 1024  # bzpkg.rs MAX_TOTAL


def licence_text(app, port, manifest):
    work, rel = os.path.join(app, "target", "upstream"), os.path.relpath(app, APPS).replace("\\", "/")
    out = [f"{manifest['name']} {manifest['version']} for Buitenzorg OS\n\nBuilt from {port['repo']}\ncommit {port['commit']}\nwith Blood {port['blood']}. Our changes:\n"
           f"https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg-Apps/{rel}/port\nHow to build it: src/Common/blood-port/build.py in the same repository.\n"]
    blood = os.path.join(HERE, "target", "blood-" + port["blood"])
    files = [(p, os.path.relpath(p, work).replace("\\", "/")) for want in port["licenses"] for p in sorted(glob.glob(os.path.join(work, want)))]
    files += [(os.path.join(blood, n), "Blood/" + n) for n in ("LICENSE", "THIRD-PARTY-NOTICES.md", "UNICODE-LICENSE.txt")]
    said = set()
    for path, name in files:
        with open(path, encoding="utf-8", errors="replace") as f:
            text = f.read().strip()
        if text in said:
            continue
        said.add(text)
        out.append(f"\n{'=' * 78}\n{name}\n{'=' * 78}\n\n{text}\n")
    return "".join(out)


def main():
    app = os.path.abspath(sys.argv[1])
    with open(os.path.join(app, "app.manifest"), encoding="utf-8") as f:
        manifest = json.load(f)
    with open(os.path.join(app, "port", "port.json"), encoding="utf-8") as f:
        port = json.load(f)
    elf = manifest["entry"]
    name = elf.split(".")[0].lower()
    stage, out = os.path.join(app, "target", "stage"), os.path.join(APPS, "packages", os.path.relpath(app, os.path.join(APPS, "src")))
    shutil.rmtree(stage, ignore_errors=True)
    shared = os.path.join(stage, "package", "APPS", name.upper())
    os.makedirs(shared)
    os.makedirs(out, exist_ok=True)
    arches = []
    for arch, built in (("x86_64", os.path.join(app, elf)), ("aarch64", os.path.join(app, "target", "aarch64", elf))):
        if os.path.exists(built):
            place = os.path.join(stage, "package", "@" + arch, "APPS", name.upper())
            os.makedirs(place)
            shutil.copy2(built, place)
            arches.append(f"{arch} {os.path.getsize(built) / 1048576:.1f} MiB")
    shutil.copy2(os.path.join(app, "app.manifest"), stage)
    shutil.copy2(os.path.join(app, "icon.png"), stage)
    shutil.copy2(os.path.join(app, "icon.png"), os.path.join(shared, "ICON.PNG"))
    with open(os.path.join(shared, "LICENSE.TXT"), "w", encoding="utf-8", newline="\n") as f:
        f.write(licence_text(app, port, manifest))
    for asset in port.get("assets", []):  # from the root of this repository
        shutil.copy2(os.path.join(APPS, asset), shared)
    r = subprocess.run(["dotnet", BZ_DLL, "pack", stage], cwd=os.path.dirname(stage), capture_output=True, text=True, encoding="utf-8", errors="replace")
    made = [os.path.join(d, f) for d, _, fs in os.walk(os.path.dirname(stage)) if "upstream" not in d for f in fs if f.endswith(".bzpkg")]
    if r.returncode or not made:
        raise SystemExit(f"bz pack failed:\n{r.stdout}{r.stderr}")
    package = os.path.join(out, name + ".bzpkg")
    shutil.move(max(made, key=os.path.getmtime), package)
    with open(package, "rb") as f:
        data = f.read()
    if len(data) > MOST:
        raise SystemExit(f"{len(data):,} bytes is more than the 64 MiB a package may have")
    sha = hashlib.sha256(data).hexdigest()
    with open(package + ".sha256", "w", encoding="utf-8", newline="\n") as f:
        f.write(f"{sha}  {name}.bzpkg\n")
    for f in ("icon.png", name + ".png"):
        shutil.copy2(os.path.join(app, "icon.png"), os.path.join(out, f))
    with open(os.path.join(out, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {manifest['name']} (`{name}` v{manifest['version']})\n\n- **Package**: `{name}.bzpkg` (`{len(data):,}` bytes · `{len(data) / 1048576:.2f} MiB`)\n"
                f"- **SHA-256**: `{sha}`\n- **Category**: `{manifest['category']}`\n- **Processors**: {', '.join(arches)}\n"
                f"- **Upstream**: [`{port['repo'].removeprefix('https://github.com/')}`]({port['repo']}) `{port['commit'][:12]}` (`{manifest['license']}`)\n"
                f"- **Install**: `bz install {name}` · **Run**: `run {name}`\n")
    print(f"{package}: {len(data):,} bytes ({', '.join(arches)}), SHA-256 {sha}")


if __name__ == "__main__":
    main()
