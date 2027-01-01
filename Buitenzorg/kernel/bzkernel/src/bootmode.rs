//! Boot mode: a normal boot goes straight to the desktop; the **self-test**
//! boot runs every demo, self-test and milestone (what the smoke tests and CI
//! check). The self-test mode is switched on only from outside:
//!
//! * QEMU's fw_cfg file `opt/buitenzorg/selftest` (`-fw_cfg
//!   name=opt/buitenzorg/selftest,string=1`): the I/O ports on PCs, the MMIO
//!   device the Device Tree names (`qemu,fw-cfg-mmio`) on ARM64 / RISC-V
//!   `virt`;
//! * `bz.selftest` in the Device Tree's `/chosen/bootargs` (QEMU `-append` on
//!   the Raspberry Pi's direct boot, or a board's `cmdline.txt`).
//!
//! Real hardware therefore always boots normally.

use alloc::collections::BTreeMap;
use alloc::string::String;
use core::sync::atomic::{AtomicBool, AtomicU64, Ordering};

/// The fw_cfg file that turns the self-test boot on (content "1"; "0" = off).
pub const FW_CFG_FILE: &str = "opt/buitenzorg/selftest";
/// The boot argument that does the same.
#[cfg_attr(target_arch = "x86_64", allow(dead_code))]
pub const BOOTARG: &str = "bz.selftest";

static SELFTEST: AtomicBool = AtomicBool::new(false);
/// `/chosen/bootargs` of the Device Tree (empty on PCs), kept for [`arg`].
static BOOTARGS: spin::Mutex<String> = spin::Mutex::new(String::new());
/// Virtual address of the fw_cfg MMIO window (0 = none / PC ports).
#[cfg_attr(target_arch = "x86_64", allow(dead_code))]
static FW_CFG_MMIO: AtomicU64 = AtomicU64::new(0);

/// A boot override `bz.NAME=value`: from the boot arguments (Device Tree
/// `/chosen/bootargs`: QEMU `-append`, a Pi's cmdline.txt, an Android boot
/// image's cmdline; `cmdline:` in limine.conf), else from QEMU's fw_cfg file `opt/buitenzorg/NAME`.
///
/// What a boot was started with does not change, and fw_cfg hands out its whole
/// directory byte by byte: each name is looked up once.
pub fn arg(name: &str) -> Option<String> {
    static KNOWN: spin::Mutex<BTreeMap<String, Option<String>>> = spin::Mutex::new(BTreeMap::new());
    if let Some(v) = KNOWN.lock().get(name) {
        return v.clone();
    }
    let v = look_up(name);
    KNOWN.lock().insert(String::from(name), v.clone());
    v
}

fn look_up(name: &str) -> Option<String> {
    let key = alloc::format!("bz.{}=", name);
    let find = |args: &str| args.split_whitespace().find_map(|a| a.strip_prefix(key.as_str()).map(String::from));
    // a guard of BOOTARGS must be gone before the next step
    let from_args = find(crate::boot::info().cmdline);
    let from_args = from_args.or_else(|| find(BOOTARGS.lock().as_str()));
    from_args.or_else(|| {
        let mut buf = [0u8; 64];
        let n = fw_cfg_read(&alloc::format!("opt/buitenzorg/{}", name), &mut buf)?;
        let text = core::str::from_utf8(&buf[..n]).ok()?.trim();
        (!text.is_empty()).then(|| String::from(text))
    })
}

/// Read a fw_cfg file (QEMU only; None elsewhere).
pub fn fw_cfg(name: &str, out: &mut [u8]) -> Option<usize> {
    fw_cfg_read(name, out)
}

/// Read a fw_cfg file (QEMU only; None elsewhere).
fn fw_cfg_read(name: &str, out: &mut [u8]) -> Option<usize> {
    #[cfg(target_arch = "x86_64")]
    {
        crate::arch::x86::fwcfg::file_read(name, out)
    }
    #[cfg(not(target_arch = "x86_64"))]
    {
        let base = FW_CFG_MMIO.load(Ordering::Relaxed);
        if base == 0 {
            return None;
        }
        mmio_file_read(base, name, out)
    }
}

/// Whether this is the self-test boot.
pub fn selftest() -> bool {
    SELFTEST.load(Ordering::Relaxed)
}

/// Decide the mode (once, early: after the paging context, before the demos).
pub fn detect(fdt: Option<&crate::dtb::Fdt>) -> bool {
    #[cfg(target_arch = "x86_64")]
    let on = {
        let _ = fdt;
        crate::arch::x86::fwcfg::file_first_byte(FW_CFG_FILE).is_some_and(|b| b != b'0')
            || crate::boot::info().cmdline.split_whitespace().any(|a| a == BOOTARG)
    };
    #[cfg(not(target_arch = "x86_64"))]
    let mut on = false;
    #[cfg(not(target_arch = "x86_64"))]
    if let Some(f) = fdt {
        if let Some(i) = f.nodes.iter().position(|n| n.name == "chosen") {
            on |= f.nodes[i].strings("bootargs").any(|s| s.split_whitespace().any(|a| a == BOOTARG));
            let mut args = BOOTARGS.lock();
            for s in f.nodes[i].strings("bootargs") {
                args.push_str(s);
                args.push(' ');
            }
        }
        if let Some(i) = f.compatible("qemu,fw-cfg-mmio").next() {
            if let Some(&(pa, len)) = f.reg(i).first() {
                if let Some(va) = crate::memory::map_mmio(pa, len.max(0x18)) {
                    FW_CFG_MMIO.store(va, Ordering::Relaxed);
                    let mut b = [0u8; 1];
                    on |= mmio_file_read(va, FW_CFG_FILE, &mut b).is_some_and(|n| n > 0 && b[0] != b'0');
                }
            }
        }
    }
    SELFTEST.store(on, Ordering::Relaxed);
    crate::println!("[boot] mode: {}", if on { "self-test (every demo + milestone)" } else { "normal (straight to the desktop)" });
    on
}

/// fw_cfg over MMIO: data register at +0 (byte reads), selector at +8
/// (16-bit, big-endian). Reads at most `out.len()` bytes of file `name`.
#[cfg(not(target_arch = "x86_64"))]
fn mmio_file_read(base: u64, name: &str, out: &mut [u8]) -> Option<usize> {
    let select = |key: u16| unsafe { ((base + 8) as *mut u16).write_volatile(key.to_be()) };
    let byte = || unsafe { (base as *const u8).read_volatile() };
    let be32 = || u32::from_be_bytes([byte(), byte(), byte(), byte()]);
    select(0);
    if [byte(), byte(), byte(), byte()] != *b"QEMU" {
        return None;
    }
    select(0x19);
    let count = be32().min(1024);
    let mut found = None;
    for _ in 0..count {
        let size = be32();
        let key = u16::from_be_bytes([byte(), byte()]);
        let _ = [byte(), byte()];
        let mut n = [0u8; 56];
        for b in n.iter_mut() {
            *b = byte();
        }
        let len = n.iter().position(|&b| b == 0).unwrap_or(56);
        if found.is_none() && &n[..len] == name.as_bytes() {
            found = Some((key, size as usize));
        }
    }
    let (key, size) = found?;
    select(key);
    let n = size.min(out.len());
    for b in out[..n].iter_mut() {
        *b = byte();
    }
    Some(n)
}
