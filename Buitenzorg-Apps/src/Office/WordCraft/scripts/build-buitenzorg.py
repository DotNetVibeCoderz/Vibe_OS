#!/usr/bin/env python3
"""Cross-builds WordCraft (storytold/wordcraft engine + Vello CPU) as a static non-PIE
native ELF linked against Buitenzorg OS userland/posix (patched musl + libbz.a).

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


def zig_env():
    bz_root = os.environ["BZ_WC_ROOT"]
    arch = os.environ.get("BZ_WC_ARCH", "x86_64")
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


def run_cc_mode():
    zig, arch, cpu, _, _, env = zig_env()
    args = sys.argv[2:]
    filtered = [a for a in args if a not in ("-fPIC", "-fpic", "-pie", "-fstack-protector-strong", "-fstack-protector")]
    cmd = [
        zig, "cc",
        "-target", f"{arch}-linux-musl",
        cpu,
        "-fno-pie",
        "-fno-PIC",
        "-fno-sanitize=all",
        "-fno-stack-protector",
    ] + filtered
    sys.exit(subprocess.run(cmd, env=env).returncode)


def run_ar_mode():
    zig, _, _, _, _, env = zig_env()
    sys.exit(subprocess.run([zig, "ar"] + sys.argv[2:], env=env).returncode)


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
        "-Wl,--eh-frame-hdr", "-lc", "-lgcc_s", "-lunwind",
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

    rsp_path = os.path.join(cache, f"link_wc_{os.getpid()}.rsp")
    with open(rsp_path, "w", encoding="utf-8") as f:
        for tok in filtered + [stub_o, libbz]:
            escaped = tok.replace("\\", "/")
            f.write(f'"{escaped}"\n')

    discard_ld = os.path.join(cache, "bz_static_lean.ld")
    with open(discard_ld, "w", encoding="utf-8") as f:
        f.write(
            "ENTRY(_start)\n"
            "SECTIONS\n"
            "{\n"
            "  . = 0x400000 + SIZEOF_HEADERS;\n"
            "  .rodata : { *(.rodata .rodata.* .gnu.linkonce.r.*) }\n"
            "  .rela.iplt : {\n"
            "    PROVIDE_HIDDEN(__rela_iplt_start = .);\n"
            "    *(.rela.iplt)\n"
            "    PROVIDE_HIDDEN(__rela_iplt_end = .);\n"
            "  }\n"
            "  . = ALIGN(0x1000);\n"
            "  .text : { *(.init) *(.text .text.* .gnu.linkonce.t.*) *(.fini) }\n"
            "  . = ALIGN(0x1000);\n"
            "  .tdata : { *(.tdata .tdata.*) }\n"
            "  .tbss : { *(.tbss .tbss.*) }\n"
            "  .preinit_array : {\n"
            "    PROVIDE_HIDDEN(__preinit_array_start = .);\n"
            "    KEEP(*(.preinit_array))\n"
            "    PROVIDE_HIDDEN(__preinit_array_end = .);\n"
            "  }\n"
            "  .init_array : {\n"
            "    PROVIDE_HIDDEN(__init_array_start = .);\n"
            "    KEEP(*(SORT_BY_INIT_PRIORITY(.init_array.*) SORT_BY_INIT_PRIORITY(.ctors.*)))\n"
            "    KEEP(*(.init_array .ctors))\n"
            "    PROVIDE_HIDDEN(__init_array_end = .);\n"
            "  }\n"
            "  .fini_array : {\n"
            "    PROVIDE_HIDDEN(__fini_array_start = .);\n"
            "    KEEP(*(SORT_BY_INIT_PRIORITY(.fini_array.*) SORT_BY_INIT_PRIORITY(.dtors.*)))\n"
            "    KEEP(*(.fini_array .dtors))\n"
            "    PROVIDE_HIDDEN(__fini_array_end = .);\n"
            "  }\n"
            "  .data.rel.ro : { *(.data.rel.ro .data.rel.ro.*) }\n"
            "  .got : { *(.got .got.plt) }\n"
            "  . = ALIGN(0x1000);\n"
            "  .data : { *(.data .data.* .gnu.linkonce.d.*) }\n"
            "  .bss : { *(.bss .bss.* COMMON) }\n"
            "  /DISCARD/ : { *(.eh_frame*) *(.gcc_except_table*) *(.comment) *(.note*) }\n"
            "}\n"
        )

    cmd = [
        zig, "cc",
        "-target", f"{arch}-linux-musl",
        cpu,
        "-static",
        "-fno-pie",
        "-fno-sanitize=all",
        "-fno-stack-protector",
        "-Wl,--image-base=0x400000",
        "-Wl,--gc-sections",
        "-Wl,--no-eh-frame-hdr",
        "-Wl,--strip-all",
        f"-Wl,-T,{discard_ld}",
        f"@{rsp_path}",
    ]
    rc = subprocess.run(cmd, env=env).returncode
    try:
        os.remove(rsp_path)
    except OSError:
        pass
    sys.exit(rc)


def make_wrapper(wrapper_dir, name, mode):
    py = sys.executable
    me = os.path.abspath(__file__)
    if os.name == "nt":
        path = os.path.join(wrapper_dir, f"{name}.cmd")
        with open(path, "w", encoding="utf-8") as f:
            f.write(f'@echo off\r\n"{py}" "{me}" {mode} %*\r\n')
    else:
        path = os.path.join(wrapper_dir, f"{name}.sh")
        with open(path, "w", encoding="utf-8") as f:
            f.write(f'#!/usr/bin/env bash\nexec "{py}" "{me}" {mode} "$@"\n')
        os.chmod(path, os.stat(path).st_mode | stat.S_IEXEC)
    return path


def build_arch(bz_root, arch, out_elf):
    target = f"{arch}-unknown-linux-musl"
    t_env = target.replace("-", "_")
    wrapper_dir = os.path.join(APP_DIR, "target", "bz-link")
    os.makedirs(wrapper_dir, exist_ok=True)

    link_wrap = make_wrapper(wrapper_dir, f"link-{arch}", "--linker")
    cc_wrap = make_wrapper(wrapper_dir, f"cc-{arch}", "--cc")
    ar_wrap = make_wrapper(wrapper_dir, f"ar-{arch}", "--ar")

    env = os.environ.copy()
    env["BZ_WC_ROOT"] = bz_root
    env["BZ_WC_ARCH"] = arch
    env[f"CARGO_TARGET_{t_env.upper()}_LINKER"] = link_wrap
    env[f"CC_{t_env}"] = cc_wrap
    env[f"AR_{t_env}"] = ar_wrap
    env["RUSTFLAGS"] = "-C target-feature=-crt-static -C link-self-contained=no -C relocation-model=static -C panic=abort -C force-unwind-tables=no"
    hide_build_paths(env)

    print(f"[WordCraft] Building native ELF for {target}...", flush=True)
    subprocess.run(
        ["cargo", "build", "--release", "--target", target],
        cwd=APP_DIR, env=env, check=True,
    )

    built = os.path.join(env.get("CARGO_TARGET_DIR") or os.path.join(APP_DIR, "target"), target, "release", "wordcraft-buitenzorg")
    os.makedirs(os.path.dirname(os.path.abspath(out_elf)), exist_ok=True)
    check_no_build_paths(built)
    shutil.copyfile(built, out_elf)

    data = open(out_elf, "rb").read()
    magic = data[:4]
    e_type, e_mach = struct.unpack_from("<HH", data, 16)
    assert magic == b"\x7fELF", f"Not an ELF file: {magic!r}"
    assert e_type == 2, f"Expected ET_EXEC (2) static non-PIE, got e_type={e_type}"
    mb = len(data) / (1024 * 1024)
    print(f"[WordCraft] Built {out_elf}: {len(data):,} bytes ({mb:.2f} MiB), ET_EXEC e_machine={e_mach}", flush=True)


def main():
    if len(sys.argv) >= 2:
        if sys.argv[1] == "--linker":
            run_linker_mode()
            return
        if sys.argv[1] == "--cc":
            run_cc_mode()
            return
        if sys.argv[1] == "--ar":
            run_ar_mode()
            return
    ap = argparse.ArgumentParser()
    ap.add_argument("--arch", default="x86_64", choices=["x86_64", "aarch64"])
    ap.add_argument("--bz-root", default=DEFAULT_BZ_ROOT)
    ap.add_argument("--out-elf", default=os.path.join(APP_DIR, "WORDCRAFT.ELF"))
    args = ap.parse_args()
    build_arch(args.bz_root, args.arch, args.out_elf)


if __name__ == "__main__":
    main()
