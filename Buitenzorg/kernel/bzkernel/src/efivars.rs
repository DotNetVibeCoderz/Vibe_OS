//! The firmware's boot menu (UEFI variables `Boot####` and `BootOrder`): the
//! installer adds Buitenzorg there, as Windows and Linux do, so that the
//! computer starts it beside what was installed before.
//!
//! Only on x86-64 booted through Limine under UEFI: Limine hands over the EFI
//! system table and memory map. The runtime services are called at their
//! physical addresses (`SetVirtualAddressMap` is never called), under a page
//! table of their own that maps the firmware's runtime memory where it is and
//! the kernel beside it (`arch/x86/efi.rs`).

use alloc::{format, string::String, vec, vec::Vec};

/// EFI_GLOBAL_VARIABLE.
const GLOBAL: [u8; 16] = [0x61, 0xDF, 0xE4, 0x8B, 0xCA, 0x93, 0xD2, 0x11, 0xAA, 0x0D, 0x00, 0xE0, 0x98, 0x03, 0x2B, 0x8C];
/// Non-volatile, for boot services and at run time.
const ATTRIBUTES: u32 = 7;

#[cfg(target_arch = "x86_64")]
use crate::arch::x86::efi as firmware;
#[cfg(not(target_arch = "x86_64"))]
mod firmware {
    pub fn available() -> bool {
        false
    }
    pub fn get(_: &[u16], _: &[u8; 16]) -> Result<alloc::vec::Vec<u8>, u64> {
        Err(3)
    }
    pub fn set(_: &[u16], _: &[u8; 16], _: u32, _: &[u8]) -> Result<(), u64> {
        Err(3)
    }
}

/// Booted by UEFI, and its variables can be reached.
pub fn available() -> bool {
    firmware::available()
}

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}

fn get(name: &str) -> Option<Vec<u8>> {
    firmware::get(&wide(name), &GLOBAL).ok()
}

fn set(name: &str, data: &[u8]) -> Result<(), String> {
    firmware::set(&wide(name), &GLOBAL, ATTRIBUTES, data).map_err(|e| format!("status EFI {}", e))
}

fn order() -> Vec<u16> {
    get("BootOrder").map(|b| b.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).collect()).unwrap_or_default()
}

/// The firmware's boot entries in their order: (number, name, active).
pub fn boot_entries() -> Vec<(u16, String, bool)> {
    order()
        .into_iter()
        .filter_map(|n| {
            let b = get(&format!("Boot{:04X}", n))?;
            let units: Vec<u16> = b.get(6..)?.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).take_while(|&c| c != 0).collect();
            Some((n, String::from_utf16_lossy(&units), b[0] & 1 != 0))
        })
        .collect()
}

/// EFI_LOAD_OPTION for `file` on a partition.
fn load_option(title: &str, slot: u32, start: u64, sectors: u64, guid: Option<[u8; 16]>, disk: [u8; 16], file: &str) -> Vec<u8> {
    let mut path = Vec::new();
    // hard drive node
    path.extend_from_slice(&[4, 1, 42, 0]);
    path.extend_from_slice(&slot.to_le_bytes());
    path.extend_from_slice(&start.to_le_bytes());
    path.extend_from_slice(&sectors.to_le_bytes());
    match guid {
        Some(g) => {
            path.extend_from_slice(&g);
            path.extend_from_slice(&[2, 2]); // GPT, signature = GUID
        }
        None => {
            path.extend_from_slice(&disk[..4]);
            path.extend_from_slice(&[0; 12]);
            path.extend_from_slice(&[1, 1]); // MBR, signature = its id
        }
    }
    // file path node
    let name: Vec<u8> = wide(file).iter().flat_map(|u| u.to_le_bytes()).collect();
    path.extend_from_slice(&[4, 4]);
    path.extend_from_slice(&(name.len() as u16 + 4).to_le_bytes());
    path.extend_from_slice(&name);
    path.extend_from_slice(&[0x7F, 0xFF, 4, 0]);
    let mut o = vec![1, 0, 0, 0]; // active
    o.extend_from_slice(&(path.len() as u16).to_le_bytes());
    o.extend(wide(title).iter().flat_map(|u| u.to_le_bytes()));
    o.extend_from_slice(&path);
    o
}

/// Add an entry for `file` on a partition and put it first; the same entry a
/// second time is only moved to the front. Returns its number.
pub fn add_boot_entry(title: &str, slot: u32, start: u64, sectors: u64, guid: Option<[u8; 16]>, disk: [u8; 16], file: &str) -> Result<u16, String> {
    if !available() {
        return Err(String::from("tidak dimulai lewat UEFI"));
    }
    let option = load_option(title, slot, start, sectors, guid, disk, file);
    let mut order = order();
    let same = order.iter().copied().find(|n| get(&format!("Boot{:04X}", n)).as_ref() == Some(&option));
    let n = match same {
        Some(n) => n,
        None => {
            let n = (0..=0xFFFFu16).find(|n| !order.contains(n) && get(&format!("Boot{:04X}", n)).is_none()).ok_or("menu boot firmware penuh")?;
            set(&format!("Boot{:04X}", n), &option)?;
            n
        }
    };
    order.retain(|&x| x != n);
    order.insert(0, n);
    let bytes: Vec<u8> = order.iter().flat_map(|n| n.to_le_bytes()).collect();
    set("BootOrder", &bytes)?;
    if get("BootOrder").as_ref() != Some(&bytes) {
        return Err(String::from("urutan boot tidak tersimpan"));
    }
    Ok(n)
}

/// The bytes of a load option, checked against one made by `efibootmgr`.
pub fn self_test() -> Result<String, &'static str> {
    let o = load_option("Uji", 2, 4096, 8192, Some([0x22; 16]), [0; 16], "\\A.EFI");
    let want: [u8; 86] = [
        1, 0, 0, 0, 64, 0, b'U', 0, b'j', 0, b'i', 0, 0, 0, 4, 1, 42, 0, 2, 0, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0, 32, 0, 0, 0, 0, 0, 0, 0x22, 0x22, 0x22, 0x22, 0x22, 0x22, 0x22,
        0x22, 0x22, 0x22, 0x22, 0x22, 0x22, 0x22, 0x22, 0x22, 2, 2, 4, 4, 18, 0, b'\\', 0, b'A', 0, b'.', 0, b'E', 0, b'F', 0, b'I', 0, 0, 0, 0x7F, 0xFF, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];
    if o[..] != want[..o.len()] || o.len() != 78 {
        return Err("a boot entry is built wrongly");
    }
    let n = boot_entries().len();
    Ok(if available() { format!("firmware boot menu readable, {} entries", n) } else { String::from("entry layout; this boot has no EFI variables") })
}
