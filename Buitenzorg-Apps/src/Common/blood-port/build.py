#!/usr/bin/env python3
"""Builds a program written in Blood for Buitenzorg OS from its upstream sources.

    python build.py <app folder> [--arch x86_64|aarch64] [--jobs N] [--keep-ir] [--check]

The app folder has port/port.json: the upstream repository and commit, the Blood release it is written for (Blood is
pre-1.0, each release has its own language), the entry, the ELF's name and C sources. Every port/*.patch is applied to
the sources, and what is in port/overlay is copied over them. Blood makes LLVM IR, Zig's clang compiles it and links it
with Buitenzorg's C library (Buitenzorg/scripts/prepare-posix.sh) to one static ELF.
"""
import argparse
import concurrent.futures
import glob
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tarfile
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "craft-bz-app", "scripts"))
from build_paths import check_no_build_paths  # noqa: E402

APPS = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BZ = os.environ.get("BZ_ROOT") or os.path.join(os.path.dirname(APPS), "Buitenzorg")
TARGET = os.path.join(HERE, "target")
HOSTS = {"nt": "windows-x86_64.zip", "darwin": "macos-arm64.tar.gz", "posix": "linux-x86_64.tar.gz"}
SHA256 = {
    ("0.0.23", "windows-x86_64.zip"): "5db3eb5c56217271f373b0000e5e6f8943a2eb22bf043af9d9da8aa95a2869dc",
    ("0.0.23", "linux-x86_64.tar.gz"): "22bc7b4896607dfc0d69dab91db54416b94367b81646e77d12054f682866ec9a",
    ("0.0.23", "macos-arm64.tar.gz"): "f211878a859e2c230a952092a10b07979783afc18d68ab321f4ea927c3e34355",
    ("0.0.25", "windows-x86_64.zip"): "5a1b0c39c73243f5371d05e60f9f9880255f1d8e3b5069a86c4c77f4bf81b914",
    ("0.0.25", "linux-x86_64.tar.gz"): "0c5e90877eda2a174500dbe02f37b35b0c5e771a7e60919b3eb42cb517fd7e84",
    ("0.0.25", "macos-arm64.tar.gz"): "d480f13c805a11a829297fd5dcc9cb0cef71fbcbbacae87725dd3edaabdbe566",
    ("0.0.26", "windows-x86_64.zip"): "99ce754484151e748bb0a02d67c5e2889c25ba56f1b1a805a28bc4d96d3f3cbb",
    ("0.0.26", "linux-x86_64.tar.gz"): "48d8559540831112ae35d5699db990eec5176566eee8e3ac29505fd34e62c1e6",
    ("0.0.26", "macos-arm64.tar.gz"): "d057a989731a975d68da322a5cee546b72dff5a0553ae9a7df0bf3cdbe2bf028",
}
CFLAGS = ("-O2 -ffp-contract=off -ffunction-sections -fdata-sections -fno-pie -fno-pic -fno-stack-protector "
          "-fno-sanitize=all -Wno-override-module").split()
# Lets the computer be used while this runs
LOW = {"creationflags": 0x4000} if os.name == "nt" else {"preexec_fn": lambda: os.nice(10)}


def run(cmd, **kw):
    r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", **{**LOW, **kw})
    if r.returncode:
        raise SystemExit(f"{' '.join(map(str, cmd[:6]))} ... failed ({r.returncode}):\n{(r.stdout + r.stderr)[-4000:]}")
    return r.stdout


def toolchain(version):
    """The Blood release, checked against its SHA-256."""
    kind = HOSTS["darwin" if sys.platform == "darwin" else os.name]
    root = os.path.join(TARGET, f"blood-{version}")
    exe = os.path.join(root, "bin", "blood.exe" if os.name == "nt" else "blood")
    if os.path.exists(exe):
        return exe
    os.makedirs(TARGET, exist_ok=True)
    name = f"blood-{version}-{kind}"
    archive = os.path.join(TARGET, name)
    if not os.path.exists(archive):
        print(f"downloading {name}", flush=True)
        urllib.request.urlretrieve(f"https://github.com/anomalyco/blood/releases/download/v{version}/{name}", archive + ".part")
        os.replace(archive + ".part", archive)
    with open(archive, "rb") as f:
        found = hashlib.file_digest(f, "sha256").hexdigest()
    if found != SHA256[version, kind]:
        os.remove(archive)
        raise SystemExit(f"{name}: SHA-256 {found} is not the pinned one")
    new = root + ".new"
    shutil.rmtree(new, ignore_errors=True)
    if kind.endswith(".zip"):
        zipfile.ZipFile(archive).extractall(new)
    else:
        tarfile.open(archive).extractall(new, filter="data")
    inner = os.listdir(new)
    if "bin" not in inner:
        shutil.move(os.path.join(new, inner[0]), root)
        shutil.rmtree(new)
    else:
        os.replace(new, root)
    return exe


def sources(app, port, work):
    """The upstream commit with our changes, always from the start."""
    git = ["git", "-c", "core.autocrlf=false", "-c", "core.longpaths=true", "-C", work]
    if not os.path.isdir(os.path.join(work, ".git")):
        os.makedirs(work, exist_ok=True)
        run(["git", "init", "-q", work])
        run([*git, "remote", "add", "origin", port["repo"]])
    have = subprocess.run([*git, "cat-file", "-e", port["commit"]], capture_output=True).returncode == 0
    if not have:
        print(f"fetching {port['repo']} {port['commit'][:12]}", flush=True)
        run([*git, "fetch", "-q", "--depth", "1", "origin", port["commit"]])
    run([*git, "checkout", "-q", "-f", port["commit"]])
    run([*git, "clean", "-qfd", "-e", ".blood", "-e", ".ir-*", "-e", ".obj-*"])
    for patch in sorted(glob.glob(os.path.join(app, "port", "*.patch"))):
        run([*git, "apply", "--whitespace=nowarn", patch])
    overlay = os.path.join(app, "port", "overlay")
    if os.path.isdir(overlay):
        shutil.copytree(overlay, work, dirs_exist_ok=True)
    # Zig compiles the C sources, so that Blood needs no C compiler of the host
    for p in glob.glob(os.path.join(work, "**", "package.blood"), recursive=True):
        with open(p, encoding="utf-8", newline="") as f:
            text = f.read()
        less = re.sub(r"c_sources:\s*\[[^\]]*\]", "c_sources: []", text)
        if less != text:
            with open(p, "w", encoding="utf-8", newline="") as f:
                f.write(less)


def zig(work):
    exe = os.path.join(BZ, "kernel", "target", "doom", "zig", "zig.exe" if os.name == "nt" else "zig")
    if not os.path.exists(exe):
        raise SystemExit(f"no Zig in {exe}: run scripts/fetch-doom.sh and scripts/prepare-posix.sh in {BZ}")
    cache = os.path.join(TARGET, "zig-cache")
    env = dict(os.environ, ZIG_LIB_DIR=os.path.join(BZ, "kernel", "target", "posix", "zig-lib"),
               ZIG_LOCAL_CACHE_DIR=cache, ZIG_GLOBAL_CACHE_DIR=cache)
    return exe, env


def as_compiler(exe):
    """BLOOD_CC: Blood asks a C compiler of the host for the layout of C types while it compiles some programs."""
    if os.name == "nt":
        out = os.path.join(TARGET, "clang.exe")
        if not os.path.exists(out):
            code = os.path.join(TARGET, "clang.c")
            with open(code, "w", encoding="utf-8") as f:
                f.write(CC_WRAPPER)
            return out, code
        return out, None
    out = os.path.join(TARGET, "clang")
    with open(out, "w", encoding="utf-8") as f:
        f.write(f'#!/bin/sh\nexec "{exe}" cc "$@"\n')
    os.chmod(out, 0o755)
    return out, None


CC_WRAPPER = r"""/* clang.exe: hands its arguments to `zig cc` (the program in BZ_ZIG) */
#include <process.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <windows.h>
int main(void) {
    const char *zig = getenv("BZ_ZIG"), *rest = GetCommandLineA();
    if (*rest == '"') { rest = strchr(rest + 1, '"'); rest = rest ? rest + 1 : ""; }
    else while (*rest && *rest != ' ') rest++;
    size_t n = strlen(zig ? zig : "") + strlen(rest) + 16;
    char *line = malloc(n);
    snprintf(line, n, "\"%s\" cc%s", zig ? zig : "", rest);
    STARTUPINFOA si = {.cb = sizeof si, .dwFlags = STARTF_USESTDHANDLES, .hStdInput = GetStdHandle(STD_INPUT_HANDLE),
        .hStdOutput = GetStdHandle(STD_OUTPUT_HANDLE), .hStdError = GetStdHandle(STD_ERROR_HANDLE)};
    PROCESS_INFORMATION pi;
    if (!CreateProcessA(NULL, line, NULL, NULL, TRUE, 0, NULL, NULL, &si, &pi)) return 127;
    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD code = 1;
    GetExitCodeProcess(pi.hProcess, &code);
    return (int)code;
}
"""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("app")
    ap.add_argument("--arch", default="x86_64", choices=["x86_64", "aarch64"])
    ap.add_argument("--jobs", type=int, default=3)
    ap.add_argument("--keep-ir", action="store_true", help="only compile the IR that is there again")
    ap.add_argument("--check", action="store_true", help="only have Blood check the patched sources")
    ap.add_argument("--symbols", action="store_true", help="also write target/ELF.sym with the function names, for a profiler")
    a = ap.parse_args()
    app = os.path.abspath(a.app)
    with open(os.path.join(app, "port", "port.json"), encoding="utf-8") as f:
        port = json.load(f)
    work = os.path.join(app, "target", "upstream")
    ir, obj = os.path.join(work, f".ir-{a.arch}"), os.path.join(work, f".obj-{a.arch}")
    exe, env = zig(work)
    libbz = os.path.join(BZ, "kernel", "target", "posix", a.arch, "libbz.a")
    if not os.path.exists(libbz):
        raise SystemExit(f"no {libbz}: run scripts/prepare-posix.sh {a.arch} in {BZ}")
    blood = toolchain(port["blood"])
    sources(app, port, work)
    if a.check:
        env = dict(os.environ, BLOOD_TOOLCHAIN="local", NO_COLOR="1")
        subprocess.run([blood, "pkg", "fetch"], cwd=work, env=env, capture_output=True)
        print(run([blood, "check"], cwd=work, env=env))
        return
    if not a.keep_ir:
        cc, code = as_compiler(exe)
        if code:
            run([exe, "cc", "-O1", code, "-o", cc], env=env)
        shutil.rmtree(ir, ignore_errors=True)
        os.makedirs(ir)
        benv = dict(env, BLOOD_TOOLCHAIN="local", BLOOD_CPU="generic", NO_COLOR="1", BLOOD_CC=cc, BZ_ZIG=exe)
        subprocess.run([blood, "pkg", "fetch"], cwd=work, env=benv, capture_output=True)
        run([blood, "build", port["entry"], "--target", f"{a.arch}-unknown-linux-musl", "--emit", "ir", "--release", "-o", ir], cwd=work, env=benv)
        if a.arch == "x86_64":
            # the plain x86-64 we build for has no such instruction, and a call of fmaf for each number is slow
            for name in os.listdir(ir):
                path = os.path.join(ir, name)
                with open(path, "rb") as f:
                    text = f.read()
                if b"@llvm.fma." in text:
                    with open(path, "wb") as f:
                        f.write(text.replace(b"@llvm.fma.", b"@llvm.fmuladd."))
        print(f"IR: {len(os.listdir(ir))} files", flush=True)
    target = ["-target", f"{a.arch}-linux-musl", "-mcpu=x86_64" if a.arch == "x86_64" else "-mcpu=generic"]
    # after the C library's own headers: only bz.h is wanted from there
    include = ["-idirafter", os.path.join(BZ, "userland", "c", "include"), "-I", app] + [x for d in port.get("include", []) for x in ("-I", os.path.join(work, d))]
    os.makedirs(obj, exist_ok=True)

    def compile_one(path):
        with open(path, "rb") as f:
            stamp = hashlib.file_digest(f, "sha256").hexdigest()
        out = os.path.join(obj, os.path.basename(path) + ".o")
        mark = out + ".sha"
        if os.path.exists(out) and os.path.exists(mark) and open(mark).read() == stamp:
            return out
        run([exe, "cc", *target, *CFLAGS, *(include if path.endswith(".c") else []), "-c", path, "-o", out], env=env)
        with open(mark, "w") as f:
            f.write(stamp)
        return out

    files = [os.path.join(ir, f) for f in sorted(os.listdir(ir)) if f.endswith(".ll")]
    places = {"upstream": work, "common": HERE}
    for c in port.get("c_sources", []):
        place, _, rest = c.rpartition(":")
        files.append(os.path.join(places.get(place, app), rest))
    with concurrent.futures.ThreadPoolExecutor(a.jobs) as pool:
        objects = list(pool.map(compile_one, files))
    out = os.path.join(app, port["elf"]) if a.arch == "x86_64" else os.path.join(app, "target", a.arch, port["elf"])
    os.makedirs(os.path.dirname(out), exist_ok=True)
    rsp = os.path.join(work, f".link-{a.arch}.rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join('"' + o.replace("\\", "/") + '"' for o in objects))
    def link(to, *more):
        run([exe, "cc", *target, "-static", "-fno-pie", *more, "-Wl,--image-base=0x400000", "-Wl,--gc-sections", "-o", to, "@" + rsp, libbz, "-lm"], env=env)

    link(out, "-s")
    if a.symbols:
        link(os.path.join(app, "target", port["elf"] + ".sym"))
    check_no_build_paths(out)
    print(f"Built {out} ({os.path.getsize(out):,} bytes, {a.arch})", flush=True)


if __name__ == "__main__":
    main()
