#!/usr/bin/env python3
"""Cross-builds PerambanServo (Servo Stylo + html5ever + Taffy + Parley + Vello CPU + Boa ES2025)
as a static non-PIE native ELF linked against Buitenzorg OS userland/posix (patched musl + libbz.a).

Works identically on Windows hosts and Linux/GitHub Actions runners!
Usage:
    python scripts/build-buitenzorg.py [--arch x86_64] [--bz-root PATH] [--out-elf PATH]
"""
import argparse, os, shutil, stat, struct, subprocess, sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
APP_DIR = os.path.dirname(SCRIPT_DIR)
sys.path.insert(0, os.path.join(APP_DIR, "..", "..", "Common", "craft-bz-app", "scripts"))
from build_paths import check_no_build_paths, hide_build_paths
REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(APP_DIR))))
DEFAULT_BZ_ROOT = os.path.join(REPO_ROOT, "Buitenzorg")

CPUS = {
    "x86_64": "-mcpu=x86_64",
    "aarch64": "-mcpu=generic",
}

UNWIND_STUB_C = """
#include <stdint.h>
#include <stdlib.h>
void _Unwind_Resume(void *e) { (void)e; abort(); }
void *_Unwind_GetLanguageSpecificData(void *c) { (void)c; return 0; }
uintptr_t _Unwind_GetIPInfo(void *c, int *ip) { (void)c; if (ip) *ip = 0; return 0; }
uintptr_t _Unwind_GetIP(void *c) { (void)c; return 0; }
uintptr_t _Unwind_GetRegionStart(void *c) { (void)c; return 0; }
uintptr_t _Unwind_GetTextRelBase(void *c) { (void)c; return 0; }
uintptr_t _Unwind_GetDataRelBase(void *c) { (void)c; return 0; }
void _Unwind_SetGR(void *c, int i, uintptr_t v) { (void)c; (void)i; (void)v; }
void _Unwind_SetIP(void *c, uintptr_t v) { (void)c; (void)v; }
int _Unwind_Backtrace(void *cb, void *arg) { (void)cb; (void)arg; return 5; }
int _Unwind_RaiseException(void *e) { (void)e; abort(); }
void _Unwind_DeleteException(void *e) { (void)e; }
"""


def expand_response_files(args):
    import shlex
    out = []
    for a in args:
        if a.startswith("@") and os.path.exists(a[1:]):
            with open(a[1:], "r", encoding="utf-8", errors="replace") as f:
                text = f.read()
            # rustc writes one quoted/unquoted argument per line in linker-arguments
            for line in text.splitlines():
                line = line.strip()
                if not line:
                    continue
                if len(line) >= 2 and line[0] == '"' and line[-1] == '"':
                    out.append(line[1:-1].replace('\\\\', '\\').replace('\\"', '"'))
                else:
                    out.extend(shlex.split(line, posix=False))
        else:
            out.append(a)
    return out


def run_linker_mode():
    raw_args = expand_response_files(sys.argv[2:])
    # Dependency crates like boa_engine declare crate-type=["cdylib","lib"]; Cargo links
    # an unused .so alongside the .rlib we statically link into PERAMBANSERVO.ELF.
    if "-shared" in raw_args:
        for i, a in enumerate(raw_args):
            if a == "-o" and i + 1 < len(raw_args) and raw_args[i + 1].endswith(".so"):
                open(raw_args[i + 1], "wb").close()
                sys.exit(0)

    bz_root = os.environ["BZ_SERVO_ROOT"]
    arch = os.environ.get("BZ_SERVO_ARCH", "x86_64")
    zig_exe = "zig.exe" if os.name == "nt" else "zig"
    zig = os.path.join(bz_root, "kernel", "target", "doom", "zig", zig_exe)
    posix = os.path.join(bz_root, "kernel", "target", "posix")
    zig_lib = os.path.join(posix, "zig-lib")
    libbz = os.path.join(posix, arch, "libbz.a")
    cpu = CPUS[arch]

    drop = {
        "-Wl,-Bdynamic", "-Wl,-Bstatic", "-pie", "-Wl,-pie",
        "-Wl,--eh-frame-hdr", "-lc", "-lgcc_s", "-lunwind",
        "-Wl,--as-needed", "-nodefaultlibs",
        # rustc passes this GCC option for every aarch64 Linux target. Zig 0.13 knows neither it nor
        # -Wl,--fix-cortex-a53-843419, so the ELF has no workaround for that Cortex-A53 erratum (like
        # the OS's other zig-linked ARM64 programs). A Raspberry Pi 4 (Cortex-A72) does not need it.
        "-mfix-cortex-a53-843419",
    }
    filtered = [a for a in raw_args if a not in drop and not a.startswith("-Wl,--dynamic-linker")]

    cache = os.path.join(os.path.expanduser("~"), ".bz", "cache", f"zig-rust-{arch}")
    os.makedirs(cache, exist_ok=True)
    env = os.environ.copy()
    env["ZIG_LIB_DIR"] = zig_lib
    env["ZIG_LOCAL_CACHE_DIR"] = cache
    env["ZIG_GLOBAL_CACHE_DIR"] = cache

    stub_c = os.path.join(cache, "unwind_stub.c")
    stub_o = os.path.join(cache, "unwind_stub.o")
    if not os.path.exists(stub_o):
        with open(stub_c, "w", encoding="utf-8") as f:
            f.write(UNWIND_STUB_C)
        subprocess.run(
            [zig, "cc", "-target", f"{arch}-linux-musl", cpu, "-O2", "-fno-pie", "-fno-sanitize=all", "-c", stub_c, "-o", stub_o],
            env=env, check=True,
        )

    rsp_path = os.path.join(cache, f"link_filtered_{os.getpid()}.rsp")
    with open(rsp_path, "w", encoding="utf-8") as f:
        for tok in filtered + [stub_o, libbz]:
            escaped = tok.replace("\\", "/")
            f.write(f'"{escaped}"\n')

    cmd = [
        zig, "cc",
        "-target", f"{arch}-linux-musl",
        cpu,
        "-static",
        "-fno-pie",
        "-fno-sanitize=all",
        "-fno-stack-protector",
        "-Wl,--image-base=0x400000",
        f"@{rsp_path}",
    ]
    rc = subprocess.run(cmd, env=env).returncode
    try:
        os.remove(rsp_path)
    except OSError:
        pass
    sys.exit(rc)


def build_arch(bz_root, arch, out_elf):
    target = f"{arch}-unknown-linux-musl"
    wrapper_dir = os.path.join(APP_DIR, "target", "bz-link")
    os.makedirs(wrapper_dir, exist_ok=True)

    py = sys.executable
    if os.name == "nt":
        wrapper = os.path.join(wrapper_dir, f"link-{arch}.cmd")
        with open(wrapper, "w", encoding="utf-8") as f:
            f.write(f'@echo off\r\n"{py}" "{os.path.abspath(__file__)}" --linker %*\r\n')
    else:
        wrapper = os.path.join(wrapper_dir, f"link-{arch}.sh")
        with open(wrapper, "w", encoding="utf-8") as f:
            f.write(f'#!/usr/bin/env bash\nexec "{py}" "{os.path.abspath(__file__)}" --linker "$@"\n')
        os.chmod(wrapper, os.stat(wrapper).st_mode | stat.S_IEXEC)

    env = os.environ.copy()
    env["BZ_SERVO_ROOT"] = bz_root
    env["BZ_SERVO_ARCH"] = arch
    env_key = f"CARGO_TARGET_{target.upper().replace('-', '_')}_LINKER"
    env[env_key] = wrapper
    env["RUSTFLAGS"] = "-C target-feature=-crt-static -C link-self-contained=no -C relocation-model=static -C panic=abort"
    hide_build_paths(env)

    print(f"[PerambanServo] Building native ELF for {target}...", flush=True)
    subprocess.run(
        ["cargo", "build", "--release", "--target", target],
        cwd=APP_DIR, env=env, check=True,
    )

    built = os.path.join(env.get("CARGO_TARGET_DIR") or os.path.join(APP_DIR, "target"), target, "release", "peramban-servo")
    data = open(built, "rb").read()
    magic = data[:4]
    e_type, e_mach = struct.unpack_from("<HH", data, 16)
    e_entry = struct.unpack_from("<Q", data, 24)[0]
    assert magic == b"\x7fELF", "Not an ELF file"
    assert e_type == 2, f"Expected ET_EXEC (2), got {e_type}"
    check_no_build_paths(built)
    print(f"[PerambanServo] Built {built}: {len(data):,} bytes (ET_EXEC, machine={e_mach}, entry=0x{e_entry:x})", flush=True)

    if out_elf:
        os.makedirs(os.path.dirname(out_elf), exist_ok=True)
        shutil.copyfile(built, out_elf)
        print(f"[PerambanServo] Copied ELF -> {out_elf}", flush=True)


def main():
    if len(sys.argv) >= 2 and sys.argv[1] == "--linker":
        run_linker_mode()
        return

    ap = argparse.ArgumentParser()
    ap.add_argument("--arch", default="x86_64", choices=["x86_64", "aarch64"])
    ap.add_argument("--bz-root", default=DEFAULT_BZ_ROOT)
    ap.add_argument("--out-elf", default=None)
    args = ap.parse_args()
    build_arch(args.bz_root, args.arch, args.out_elf)


if __name__ == "__main__":
    main()
