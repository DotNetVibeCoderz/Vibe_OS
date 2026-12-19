"""Vendors the VP9 decoder of oximedia-codec into userland/clrhost/vendor/oxi-vp9
as a no_std (alloc) crate for CLRHOST.ELF.

    python -I scripts/vendor-vp9.py <path to the unpacked oximedia-codec-0.2.1 crate>

(cargo fetch puts it under ~/.cargo/registry/src/*/oximedia-codec-0.2.1.)
Takes src/vp9/dec/* (the libvpx port), uncompressed.rs, superframe.rs, mv.rs;
drops every #[cfg(test)] item and the test-only bool encoder; std:: -> core::;
oximedia_io::BitReader -> a local MSB-first reader; a thiserror-free CodecError.
The decoder wrapper (src/lib.rs) is ours.

Then applies vendor/oxi-vp9/highbd.patch, Buitenzorg's profile 1-3 work on the
libvpx port (u16 samples, bit depth through prediction / transforms / motion
compensation / loop filter, 10/12-bit dequant and cat6 tables). Regenerate the
patch with `git diff --relative -- src/vp9 > highbd.patch` in that folder.
After it, segscale.patch (inter-frame segmentation maps + scaled reference
prediction), made the same way against the tree with highbd.patch applied.
"""
import os, re, sys, shutil, subprocess

src = sys.argv[1]
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
out = os.path.join(root, "userland", "clrhost", "vendor", "oxi-vp9")
srcout = os.path.join(out, "src")

def strip_cfg_test(text):
    lines = text.split("\n")
    res = []
    i = 0
    while i < len(lines):
        if lines[i].strip() == "#[cfg(test)]":
            j = i + 1
            # attributes after it belong to the same item
            while j < len(lines) and lines[j].strip().startswith("#["):
                j += 1
            item = lines[j] if j < len(lines) else ""
            if item.rstrip().endswith(";"):
                i = j + 1
                continue
            depth = 0
            k = j
            started = False
            while k < len(lines):
                depth += lines[k].count("{") - lines[k].count("}")
                if "{" in lines[k]:
                    started = True
                if started and depth <= 0:
                    break
                k += 1
            i = k + 1
            continue
        res.append(lines[i])
        i += 1
    return "\n".join(res)

PRELUDE = "#[allow(unused_imports)]\nuse crate::prelude::*;\n"

def convert(text, rel):
    text = strip_cfg_test(text)
    text = text.replace("std::", "core::")
    text = text.replace("use oximedia_io::BitReader;", "use crate::bits::BitReader;")
    # after the leading //! block and inner attributes
    lines = text.split("\n")
    inner = [i for i, l in enumerate(lines) if l.startswith("#![")]
    if inner:
        k = inner[-1] + 1
    else:
        k = 0
        while k < len(lines) and (lines[k].startswith("//!") or lines[k].strip() == ""):
            k += 1
    lines.insert(k, PRELUDE)
    return "\n".join(lines)

# src/lib.rs, error.rs, bits.rs and vp9/mod.rs are ours and stay
for gen in ("dec",):
    d = os.path.join(srcout, "vp9", gen)
    if os.path.exists(d):
        shutil.rmtree(d)
files = []
for base, _, names in os.walk(os.path.join(src, "src", "vp9", "dec")):
    for n in names:
        if not n.endswith(".rs") or n in ("tests.rs", "testutil.rs", "inter_fixture_tests.rs", "boolenc.rs"):
            continue
        files.append(os.path.join(base, n))
for n in ("uncompressed.rs", "superframe.rs", "mv.rs"):
    files.append(os.path.join(src, "src", "vp9", n))
for f in files:
    rel = os.path.relpath(f, os.path.join(src, "src"))
    dst = os.path.join(srcout, rel)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(f, encoding="utf-8") as h:
        text = h.read()
    with open(dst, "w", encoding="utf-8", newline="\n") as h:
        h.write(convert(text, rel))
print(len(files), "files ->", srcout)

for name in ("highbd.patch", "segscale.patch"):
    patch = os.path.join(out, name)
    if not os.path.exists(patch):
        continue
    prefix = subprocess.run(["git", "rev-parse", "--show-prefix"], cwd=out, capture_output=True, text=True, check=True).stdout.strip()
    subprocess.run(["git", "apply", "--directory=" + prefix.rstrip("/"), patch], cwd=out, check=True)
    print("applied", patch)
