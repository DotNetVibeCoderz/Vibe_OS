#!/usr/bin/env python3
"""Cross-builds a Craft Suite app as a static non-PIE native ELF linked against Buitenzorg OS libbz.a.
Each app calls it from its own scripts/build-buitenzorg.py: build(app_dir, name, toolchain).
"""
import argparse, os, shutil, stat, struct, subprocess, sys

from build_paths import check_no_build_paths, hide_build_paths

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", "..", "..", ".."))
DEFAULT_BZ_ROOT = os.path.join(REPO_ROOT, "Buitenzorg")

CPUS = {"x86_64": "-mcpu=x86_64", "aarch64": "-mcpu=generic"}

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

BZ_STATIC_LD = """ENTRY(_start)
SECTIONS
{
  . = 0x400000 + SIZEOF_HEADERS;
  .rodata : { *(.rodata .rodata.* .gnu.linkonce.r.*) }
  .rela.iplt : {
    PROVIDE_HIDDEN(__rela_iplt_start = .);
    *(.rela.iplt)
    PROVIDE_HIDDEN(__rela_iplt_end = .);
  }
  . = ALIGN(0x1000);
  .text : { *(.init) *(.text .text.* .gnu.linkonce.t.*) *(.fini) }
  . = ALIGN(0x1000);
  .tdata : { *(.tdata .tdata.*) }
  .tbss : { *(.tbss .tbss.*) }
  .preinit_array : {
    PROVIDE_HIDDEN(__preinit_array_start = .);
    KEEP(*(.preinit_array))
    PROVIDE_HIDDEN(__preinit_array_end = .);
  }
  .init_array : {
    PROVIDE_HIDDEN(__init_array_start = .);
    KEEP(*(SORT_BY_INIT_PRIORITY(.init_array.*) SORT_BY_INIT_PRIORITY(.ctors.*)))
    KEEP(*(.init_array .ctors))
    PROVIDE_HIDDEN(__init_array_end = .);
  }
  .fini_array : {
    PROVIDE_HIDDEN(__fini_array_start = .);
    KEEP(*(SORT_BY_INIT_PRIORITY(.fini_array.*) SORT_BY_INIT_PRIORITY(.dtors.*)))
    KEEP(*(.fini_array .dtors))
    PROVIDE_HIDDEN(__fini_array_end = .);
  }
  .data.rel.ro : { *(.data.rel.ro .data.rel.ro.*) }
  .got : { *(.got .got.plt) }
  . = ALIGN(0x1000);
  .data : { *(.data .data.* .gnu.linkonce.d.*) }
  .bss : { *(.bss .bss.* COMMON) }
  /DISCARD/ : { *(.eh_frame*) *(.gcc_except_table*) *(.comment) *(.note*) }
}
"""


def zig_env():
    bz_root = os.environ["BZ_CRAFT_ROOT"]
    arch = os.environ.get("BZ_CRAFT_ARCH", "x86_64")
    zig_exe = "zig.exe" if os.name == "nt" else "zig"
    zig = os.path.join(bz_root, "kernel", "target", "doom", "zig", zig_exe)
    posix = os.path.join(bz_root, "kernel", "target", "posix")
    zig_lib = os.path.join(posix, "zig-lib")
    libbz = os.path.join(posix, arch, "libbz.a")
    cache = os.path.join(os.path.expanduser("~"), ".bz", "cache", f"zig-rust-{arch}")
    os.makedirs(cache, exist_ok=True)
    env = os.environ.copy()
    env["ZIG_LIB_DIR"] = zig_lib
    env["ZIG_LOCAL_CACHE_DIR"] = cache
    env["ZIG_GLOBAL_CACHE_DIR"] = cache
    return zig, arch, CPUS[arch], libbz, cache, env


def expand_response_files(args):
    import shlex
    out = []
    for a in args:
        if a.startswith("@") and os.path.exists(a[1:]):
            with open(a[1:], "r", encoding="utf-8", errors="replace") as f:
                text = f.read()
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
    if "-shared" in raw_args:
        for i, a in enumerate(raw_args):
            if a == "-o" and i + 1 < len(raw_args) and raw_args[i + 1].endswith(".so"):
                open(raw_args[i + 1], "wb").close()
                sys.exit(0)

    zig, arch, cpu, libbz, cache, env = zig_env()
    drop = {
        "-Wl,-Bdynamic", "-Wl,-Bstatic", "-pie", "-Wl,-pie",
        "-Wl,--eh-frame-hdr", "-lc", "-lgcc_s", "-lunwind", "-ldl",
        "-Wl,--as-needed", "-nodefaultlibs",
    }
    filtered = [a for a in raw_args if a not in drop and not a.startswith("-Wl,--dynamic-linker")]

    stub_c = os.path.join(cache, "unwind_stub.c")
    stub_o = os.path.join(cache, "unwind_stub.o")
    if not os.path.exists(stub_o):
        with open(stub_c, "w", encoding="utf-8") as f:
            f.write(UNWIND_STUB_C)
        subprocess.run(
            [zig, "cc", "-target", f"{arch}-linux-musl", cpu, "-O2", "-fno-pie", "-fno-sanitize=all", "-c", stub_c, "-o", stub_o],
            env=env, check=True,
        )

    ld_script = os.path.join(cache, "bz_static_lean.ld")
    with open(ld_script, "w", encoding="utf-8") as f:
        f.write(BZ_STATIC_LD)

    rsp_path = os.path.join(cache, f"link_craft_{os.getpid()}.rsp")
    with open(rsp_path, "w", encoding="utf-8") as f:
        for tok in filtered + [stub_o, libbz]:
            f.write(f'"{tok.replace(chr(92), "/")}"\n')

    cmd = [
        zig, "cc", "-target", f"{arch}-linux-musl", cpu,
        "-static", "-fno-pie", "-fno-sanitize=all", "-fno-stack-protector",
        "-Wl,--image-base=0x400000", "-Wl,--gc-sections",
        "-Wl,--no-eh-frame-hdr", "-Wl,--strip-all",
        f"-Wl,-T,{ld_script}", f"@{rsp_path}",
    ]
    rc = subprocess.run(cmd, env=env).returncode
    try:
        os.remove(rsp_path)
    except OSError:
        pass
    sys.exit(rc)


def make_wrapper(cache, name, mode):
    py = sys.executable
    script = os.path.abspath(__file__)
    if os.name == "nt":
        path = os.path.join(cache, f"{name}.cmd")
        with open(path, "w", encoding="utf-8") as f:
            f.write(f'@echo off\r\n"{py}" "{script}" {mode} %*\r\n')
    else:
        path = os.path.join(cache, f"{name}.sh")
        with open(path, "w", encoding="utf-8") as f:
            f.write(f'#!/usr/bin/env sh\nexec "{py}" "{script}" {mode} "$@"\n')
        os.chmod(path, os.stat(path).st_mode | stat.S_IEXEC)
    return path


def verify_elf(name, elf_path):
    with open(elf_path, "rb") as f:
        hdr = f.read(64)
    assert hdr[:4] == b"\x7fELF", "Not an ELF file!"
    e_type, e_machine = struct.unpack_from("<HH", hdr, 16)
    sz = os.path.getsize(elf_path)
    assert e_type == 2, f"Expected ET_EXEC (2), got {e_type}"
    print(f"[{name}] Built {elf_path}: {sz:,} bytes ({sz / (1024*1024):.2f} MiB), ET_EXEC e_machine={e_machine}")


def build(app_dir, name, toolchain=None):
    low = name.lower()
    ap = argparse.ArgumentParser()
    ap.add_argument("--arch", default="x86_64", choices=["x86_64", "aarch64"])
    ap.add_argument("--bz-root", default=DEFAULT_BZ_ROOT)
    ap.add_argument("--out-elf", default=os.path.join(app_dir, f"{name.upper()}.ELF"))
    args = ap.parse_args()

    cache = os.path.join(os.path.expanduser("~"), ".bz", "cache", f"craft-wrap-{args.arch}")
    os.makedirs(cache, exist_ok=True)
    target = f"{args.arch}-unknown-linux-musl"
    env = os.environ.copy()
    env["BZ_CRAFT_ROOT"] = os.path.abspath(args.bz_root)
    env["BZ_CRAFT_ARCH"] = args.arch
    env[f"CARGO_TARGET_{target.upper().replace('-', '_')}_LINKER"] = make_wrapper(cache, "bz-craft-linker", "--linker")
    env["RUSTFLAGS"] = (
        "-C target-feature=-crt-static "
        "-C link-self-contained=no "
        "-C relocation-model=static "
        "-C panic=abort "
        "-C force-unwind-tables=no"
    )
    hide_build_paths(env)

    # a missing tool shows only after the long compile otherwise
    os.environ.update({k: env[k] for k in ("BZ_CRAFT_ROOT", "BZ_CRAFT_ARCH")})
    zig, _, _, libbz, _, _ = zig_env()
    for need in (zig, libbz):
        if not os.path.exists(need):
            sys.exit(f"[{name}] missing {need}: build the OS once, or pass --bz-root")

    print(f"[{name}] Building native ELF for {target}...", flush=True)
    cargo = ["cargo"] + ([f"+{toolchain}"] if toolchain else [])
    subprocess.run(cargo + ["build", "--release", "--target", target, "--manifest-path", os.path.join(app_dir, "Cargo.toml")], env=env, check=True)
    out = env.get("CARGO_TARGET_DIR", os.path.join(app_dir, "target"))
    built = os.path.join(out, target, "release", f"{low}-buitenzorg")
    check_no_build_paths(built)
    shutil.copy2(built, args.out_elf)
    verify_elf(name, args.out_elf)


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "--linker":
        run_linker_mode()
    sys.exit("run scripts/build-buitenzorg.py of an app")
