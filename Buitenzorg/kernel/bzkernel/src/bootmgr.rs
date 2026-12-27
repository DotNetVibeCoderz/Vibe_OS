//! Boot manager: other operating systems in the boot menu.
//!
//! Buitenzorg's UEFI image boots through Limine, whose menu can chainload
//! another EFI program (`protocol: efi`). `scan` looks through every mounted
//! partition of the other disks (`/hd0`, `/hd0-2`, `/usb0`, ... -- mounted
//! read-only at boot) for the boot loaders of the systems people install:
//! Windows Boot Manager, the shim / GRUB of Ubuntu, Debian, Fedora, openSUSE,
//! systemd-boot, rEFInd, and the removable-media fallback `EFI/BOOT/BOOT*.EFI`.
//! `apply` writes them into `/disk/EFI/BOOT/limine.conf` between two marker
//! lines, each as
//!
//! ```text
//! /Windows Boot Manager
//!     protocol: efi
//!     path: guid(<GPT partition GUID>):/EFI/Microsoft/Boot/bootmgfw.efi
//! ```
//!
//! and gives the menu a timeout (5 s unless set), so the choice is shown at
//! every start; Buitenzorg stays the first entry and the default unless
//! `boot default` says otherwise. Only GPT partitions are offered: a
//! partition GUID is the only stable name Limine has for another disk.
//!
//! On the images that boot through the `bootloader` crate (BIOS, plain UEFI)
//! there is no menu to write into; `boot` says so.

use alloc::{format, string::String, vec::Vec};

/// Where Limine reads its menu: beside the EFI program on the UEFI image, and
/// for BIOS and UEFI alike on a system the installer made.
const CONFIGS: [&str; 2] = ["/disk/EFI/BOOT/limine.conf", "/disk/boot/limine.conf"];

fn config() -> &'static str {
    CONFIGS.into_iter().find(|c| crate::vfs::stat(c).is_ok()).unwrap_or(CONFIGS[0])
}
const BEGIN: &str = "# --- bz boot: other systems (`boot apply` writes this block) ---";
const END: &str = "# --- end bz boot ---";

/// A system found on another disk.
#[derive(Clone, Debug, PartialEq)]
pub struct Os {
    pub name: String,
    /// The mount it was found on ("/hd0-2").
    pub mount: String,
    /// GPT partition GUID in Limine's text form.
    pub guid: String,
    /// The loader inside that partition, from its root ("/EFI/...").
    pub path: String,
    /// A BIOS system instead: the id of its MBR disk and the partition whose
    /// boot sector starts it (0 = the disk's own).
    pub mbr: Option<(u32, u32)>,
}

/// The EFI name suffix of this architecture (`bootx64.efi`, `grubaa64.efi`).
fn arch() -> &'static str {
    if cfg!(target_arch = "aarch64") {
        "aa64"
    } else if cfg!(target_arch = "riscv64") {
        "riscv64"
    } else {
        "x64"
    }
}

/// (menu name, loader paths in order of preference); `{a}` = [`arch`].
const LOADERS: &[(&str, &[&str])] = &[
    ("Windows Boot Manager", &["EFI/Microsoft/Boot/bootmgfw.efi"]),
    ("Ubuntu", &["EFI/ubuntu/shim{a}.efi", "EFI/ubuntu/grub{a}.efi"]),
    ("Debian", &["EFI/debian/shim{a}.efi", "EFI/debian/grub{a}.efi"]),
    ("Fedora", &["EFI/fedora/shim{a}.efi", "EFI/fedora/grub{a}.efi"]),
    ("openSUSE", &["EFI/opensuse/shim.efi", "EFI/opensuse/grub.efi"]),
    ("Linux Mint", &["EFI/linuxmint/shim{a}.efi", "EFI/linuxmint/grub{a}.efi"]),
    ("Pop!_OS / systemd-boot", &["EFI/systemd/systemd-boot{a}.efi"]),
    ("GRUB", &["EFI/grub/grub{a}.efi", "EFI/arch/grub{a}.efi"]),
    ("rEFInd", &["EFI/refind/refind_{a}.efi"]),
];

/// The removable-media loader (offered only when nothing else is found on
/// that partition).
fn fallback() -> String {
    format!("EFI/BOOT/BOOT{}.EFI", arch().to_uppercase())
}

/// A GPT GUID (on-disk order: the first three fields little-endian) as text.
pub fn guid_text(g: &[u8; 16]) -> String {
    format!(
        "{:02x}{:02x}{:02x}{:02x}-{:02x}{:02x}-{:02x}{:02x}-{:02x}{:02x}-{:02x}{:02x}{:02x}{:02x}{:02x}{:02x}",
        g[3], g[2], g[1], g[0], g[5], g[4], g[7], g[6], g[8], g[9], g[10], g[11], g[12], g[13], g[14], g[15]
    )
}

/// What a BIOS starts: Windows and whatever else begins at the boot sector
/// of an MBR disk. On `own`, the disk Buitenzorg's boot sector is on, only a
/// partition's boot sector is left to go by.
fn scan_bios(own: &str) -> Vec<Os> {
    let mut out = Vec::new();
    for d in crate::disks::list() {
        if d.table != crate::partition::Kind::Mbr || d.removable {
            continue;
        }
        let Some(whole) = crate::vfs::disks().into_iter().find(|w| w.name == d.name) else { continue };
        let mut sector = [0u8; crate::driver::SECTOR_SIZE];
        if whole.dev.lock().read_sector(0, &mut sector).is_err() {
            continue;
        }
        let id = u32::from_le_bytes([sector[440], sector[441], sector[442], sector[443]]);
        let windows = d.parts.iter().find(|p| !p.mount.is_empty() && crate::vfs::stat(&format!("{}/bootmgr", p.mount)).is_ok());
        let named = d.parts.iter().map(|p| p.os.as_str()).find(|o| !o.is_empty() && *o != "Buitenzorg OS" && *o != "Boot Windows");
        let (name, number) = match (windows, d.name == own) {
            (Some(p), true) if p.slot <= 4 => ("Windows", p.slot),
            (_, true) => continue,
            (Some(_), false) => ("Windows", 0),
            // its boot sector is somebody's program
            (None, false) if sector[..16] != [0; 16] && named.is_some() => (named.unwrap_or_default(), 0),
            _ => continue,
        };
        if id != 0 {
            out.push(Os { name: format!("{} (BIOS)", name), mount: format!("/{}", d.name), guid: String::new(), path: String::new(), mbr: Some((id, number)) });
        }
    }
    out
}

/// Every other system on the mounted partitions of other disks.
pub fn scan() -> Vec<Os> {
    scan_beside("disk")
}

/// The same for a Buitenzorg on the disk called `own`.
pub fn scan_beside(own: &str) -> Vec<Os> {
    let mut out: Vec<Os> = Vec::new();
    for m in crate::vfs::mounts() {
        if m == "/disk" || m == "/ram" {
            continue;
        }
        let Some(guid) = crate::vfs::partition_guid(&m) else { continue };
        // Buitenzorg's own volume (a second Buitenzorg stick) is not "another OS"
        if crate::vfs::stat(&format!("{}/{}", m, crate::fat::DISK_MARKER)).is_ok() {
            continue;
        }
        let exists = |p: &str| crate::vfs::stat(&format!("{}/{}", m, p)).map_or(false, |e| !e.is_dir);
        let mut found = false;
        for (name, paths) in LOADERS {
            if let Some(p) = paths.iter().map(|p| p.replace("{a}", arch())).find(|p| exists(p)) {
                out.push(Os { name: String::from(*name), mount: m.clone(), guid: guid_text(&guid), path: format!("/{}", p), mbr: None });
                found = true;
            }
        }
        if !found && exists(&fallback()) {
            out.push(Os { name: format!("EFI ({})", m.trim_start_matches('/')), mount: m.clone(), guid: guid_text(&guid), path: format!("/{}", fallback()), mbr: None });
        }
    }
    out.extend(scan_bios(own));
    // the same name twice (two Windows disks): say where each one is
    let names: Vec<String> = out.iter().map(|o| o.name.clone()).collect();
    for o in out.iter_mut() {
        if names.iter().filter(|n| **n == o.name).count() > 1 {
            o.name = format!("{} ({})", o.name, o.mount.trim_start_matches('/'));
        }
    }
    out
}

/// The menu entries of a Limine config (top-level `/Name` lines), in order.
pub fn entries(conf: &str) -> Vec<String> {
    conf.lines().filter(|l| l.starts_with('/') && !l.starts_with("//")).map(|l| String::from(l[1..].trim())).collect()
}

/// A global `key: value` of the config (before the first entry).
fn global(conf: &str, key: &str) -> Option<String> {
    conf.lines()
        .take_while(|l| !l.starts_with('/'))
        .find_map(|l| l.trim().strip_prefix(key).and_then(|r| r.trim_start().strip_prefix(':')).map(|v| String::from(v.trim())))
}

/// Set (or add, after the comment lines at the top) a global option.
fn set_global(conf: &str, key: &str, value: &str) -> String {
    let mut out = Vec::new();
    let mut done = false;
    for l in conf.lines() {
        if !done && !l.starts_with('/') && l.trim().strip_prefix(key).is_some_and(|r| r.trim_start().starts_with(':')) {
            out.push(format!("{}: {}", key, value));
            done = true;
        } else {
            out.push(String::from(l));
        }
    }
    if !done {
        let at = out.iter().position(|l| !l.starts_with('#')).unwrap_or(out.len());
        out.insert(at, format!("{}: {}", key, value));
    }
    let mut s = out.join("\n");
    s.push('\n');
    s
}

/// `conf` with the generated block replaced by `systems` (removed when
/// empty). A timeout of 0 becomes 5 s when there is a choice to show, and
/// goes back to 0 with none (unless `boot timeout` set something else).
pub fn render(conf: &str, systems: &[Os]) -> String {
    let mut kept: Vec<&str> = Vec::new();
    let mut inside = false;
    for l in conf.lines() {
        if l == BEGIN {
            inside = true;
        } else if l == END {
            inside = false;
        } else if !inside {
            kept.push(l);
        }
    }
    while kept.last().is_some_and(|l| l.trim().is_empty()) {
        kept.pop();
    }
    let mut s = kept.join("\n");
    s.push('\n');
    if !systems.is_empty() {
        s.push('\n');
        s.push_str(BEGIN);
        s.push('\n');
        for o in systems {
            if let Some((id, part)) = o.mbr {
                s.push_str(&format!("/{}\n    comment: {}\n    protocol: bios\n    mbr_id: {:08x}\n    partition: {}\n", o.name, o.mount, id, part));
                continue;
            }
            s.push_str(&format!("/{}\n    comment: {} ({})\n    protocol: efi\n    path: guid({}):{}\n", o.name, o.path, o.mount, o.guid, o.path));
        }
        s.push_str(END);
        s.push('\n');
    }
    let timeout = global(&s, "timeout").and_then(|t| t.parse::<u32>().ok()).unwrap_or(0);
    if !systems.is_empty() && timeout == 0 {
        s = set_global(&s, "timeout", "5");
    } else if systems.is_empty() && timeout == 5 {
        s = set_global(&s, "timeout", "0");
    }
    s
}

fn read_config() -> Result<String, String> {
    let bytes = crate::vfs::read(config()).map_err(|_| {
        String::from("boot: tidak ada menu Limine (/disk/EFI/BOOT/limine.conf) -- boot manager hanya ada di image UEFI Limine (buitenzorg-limine-uefi.img)")
    })?;
    String::from_utf8(bytes).map_err(|_| String::from("boot: limine.conf bukan UTF-8"))
}

fn write_config(text: &str) -> Result<(), String> {
    crate::vfs::write(config(), text.as_bytes()).map_err(|e| format!("boot: menulis {} gagal: {}", config(), e))
}

/// Shell `boot [list|scan|apply|clear|timeout N|default N|NAME]`.
pub fn command(args: &[&str]) -> Vec<String> {
    let run = || -> Result<Vec<String>, String> {
        match args.first().copied().unwrap_or("list") {
            "scan" | "pindai" => {
                let found = scan();
                if found.is_empty() {
                    return Ok(alloc::vec![String::from("tidak ada sistem lain (dicari di partisi GPT disk lain: Windows, Ubuntu, Debian, Fedora, openSUSE, Mint, systemd-boot, GRUB, rEFInd, EFI/BOOT)")]);
                }
                let mut v: Vec<String> = found.iter().map(|o| match o.mbr {
                    Some((id, part)) => format!("{:<26} {} partisi {}  id {:08x}", o.name, o.mount, part, id),
                    None => format!("{:<26} {}{}  guid {}", o.name, o.mount, o.path, o.guid),
                }).collect();
                v.push(String::from("'boot apply' menuliskannya ke menu boot"));
                Ok(v)
            }
            "apply" | "terapkan" => {
                let conf = read_config()?;
                let found = scan();
                let next = render(&conf, &found);
                write_config(&next)?;
                Ok(alloc::vec![format!(
                    "menu boot: {} entri ({} sistem lain), timeout {} s",
                    entries(&next).len(),
                    found.len(),
                    global(&next, "timeout").unwrap_or_default()
                )])
            }
            "clear" | "hapus" => {
                let conf = read_config()?;
                write_config(&render(&conf, &[]))?;
                Ok(alloc::vec![String::from("entri sistem lain dihapus dari menu boot")])
            }
            "timeout" => {
                let n = args.get(1).and_then(|v| v.parse::<u32>().ok()).filter(|n| *n <= 600).ok_or("boot timeout: detik 0..600")?;
                let conf = read_config()?;
                write_config(&set_global(&conf, "timeout", &format!("{}", n)))?;
                Ok(alloc::vec![format!("menu boot tampil {} detik", n)])
            }
            "default" | "bawaan" => {
                let conf = read_config()?;
                let list = entries(&conf);
                let want = args[1..].join(" ");
                let index = want
                    .parse::<usize>()
                    .ok()
                    .filter(|i| (1..=list.len()).contains(i))
                    .or_else(|| list.iter().position(|e| crate::fs::same_name(e, &want)).map(|i| i + 1))
                    .ok_or("boot default: nomor atau nama entri (lihat 'boot')")?;
                write_config(&set_global(&conf, "default_entry", &format!("{}", index)))?;
                Ok(alloc::vec![format!("entri bawaan: {} ({})", index, list[index - 1])])
            }
            "list" | "daftar" => {
                let conf = read_config()?;
                let default = global(&conf, "default_entry").and_then(|d| d.parse::<usize>().ok()).unwrap_or(1);
                let mut v: Vec<String> = entries(&conf)
                    .iter()
                    .enumerate()
                    .map(|(i, e)| format!("{} {}. {}", if i + 1 == default { '*' } else { ' ' }, i + 1, e))
                    .collect();
                v.push(format!("timeout {} s; 'boot scan' mencari sistem lain", global(&conf, "timeout").unwrap_or_else(|| String::from("5"))));
                Ok(v)
            }
            other => Err(format!("boot: tidak dikenal '{}' (list|scan|apply|clear|timeout N|default N|NAMA)", other)),
        }
    };
    run().unwrap_or_else(|e| alloc::vec![e])
}

/// A GPT disk in memory with an EFI System Partition holding a Windows
/// Boot Manager, mounted like another disk: `scan` must find it with the
/// partition's GUID; `render` must write the entry, keep the rest, be the
/// same when applied twice, and come back to the original without systems.
pub fn self_test() -> Result<String, &'static str> {
    use crate::driver::{BlockDevice, SECTOR_SIZE};
    let total = 8192u64; // 4 MiB
    let mut disk = crate::ramdisk::RamDisk::new("bootmgr-test", total as usize);
    // protective MBR, GPT header at LBA 1, the entries at LBA 2, one
    // partition (the ESP) at LBA 2048 of 4096 sectors
    let mut s = [0u8; SECTOR_SIZE];
    s[0x1BE + 4] = 0xEE;
    s[0x1BE + 8..0x1BE + 12].copy_from_slice(&1u32.to_le_bytes());
    s[0x1BE + 12..0x1BE + 16].copy_from_slice(&((total - 1) as u32).to_le_bytes());
    s[510] = 0x55;
    s[511] = 0xAA;
    disk.write_sector(0, &s)?;
    let mut h = [0u8; SECTOR_SIZE];
    h[..8].copy_from_slice(b"EFI PART");
    h[72..80].copy_from_slice(&2u64.to_le_bytes());
    h[80..84].copy_from_slice(&1u32.to_le_bytes());
    h[84..88].copy_from_slice(&128u32.to_le_bytes());
    disk.write_sector(1, &h)?;
    let guid: [u8; 16] = [0x78, 0x56, 0x34, 0x12, 0xbc, 0x9a, 0xf0, 0xde, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88];
    let mut e = [0u8; SECTOR_SIZE];
    // type: EFI System Partition C12A7328-F81F-11D2-BA4B-00A0C93EC93B
    e[..16].copy_from_slice(&[0x28, 0x73, 0x2a, 0xc1, 0x1f, 0xf8, 0xd2, 0x11, 0xba, 0x4b, 0x00, 0xa0, 0xc9, 0x3e, 0xc9, 0x3b]);
    e[16..32].copy_from_slice(&guid);
    e[32..40].copy_from_slice(&2048u64.to_le_bytes());
    e[40..48].copy_from_slice(&(2048u64 + 4096 - 1).to_le_bytes());
    disk.write_sector(2, &e)?;
    // the ESP: a FAT12 volume with Windows' loader
    {
        let disk_ref = alloc::sync::Arc::new(spin::Mutex::new(alloc::boxed::Box::new(disk) as alloc::boxed::Box<dyn BlockDevice>));
        let mut esp = crate::fs::Slice { disk: disk_ref.clone(), start: 2048, sectors: 4096, label: String::from("esp"), guid: None };
        crate::fat::format_fat12(&mut esp)?;
        drop(esp);
        let whole = alloc::sync::Arc::try_unwrap(disk_ref).map_err(|_| "bootmgr: disk still shared")?.into_inner();
        crate::vfs::mount_all("bmtest", whole, false)?;
    }
    let result = (|| -> Result<String, &'static str> {
        for d in ["/bmtest/EFI", "/bmtest/EFI/Microsoft", "/bmtest/EFI/Microsoft/Boot"] {
            crate::vfs::mkdir(d).map_err(|_| "bootmgr: mkdir on the test ESP failed")?;
        }
        crate::vfs::write("/bmtest/EFI/Microsoft/Boot/bootmgfw.efi", b"MZ not really").map_err(|_| "bootmgr: write on the test ESP failed")?;
        let found: Vec<Os> = scan().into_iter().filter(|o| o.mount == "/bmtest").collect();
        let want = Os {
            name: String::from("Windows Boot Manager"),
            mount: String::from("/bmtest"),
            guid: String::from("12345678-9abc-def0-1122-334455667788"),
            path: String::from("/EFI/Microsoft/Boot/bootmgfw.efi"),
            mbr: None,
        };
        if found != alloc::vec![want.clone()] {
            crate::println!("[bootmgr] scan found {:?}", found);
            return Err("bootmgr: the Windows loader on the GPT test disk was not found as expected");
        }
        let conf = "# Buitenzorg OS -- Limine boot (multi-arch M1)\ntimeout: 0\nserial: yes\n\n/Buitenzorg OS\n    protocol: limine\n    path: boot():/boot/bzkernel\n";
        let once = render(conf, &found);
        let twice = render(&once, &found);
        let back = render(&once, &[]);
        let ok = entries(&once) == alloc::vec![String::from("Buitenzorg OS"), String::from("Windows Boot Manager")]
            && once.contains("    protocol: efi\n    path: guid(12345678-9abc-def0-1122-334455667788):/EFI/Microsoft/Boot/bootmgfw.efi\n")
            && global(&once, "timeout").as_deref() == Some("5")
            && once.contains("serial: yes\n")
            && once == twice
            && back == conf;
        if !ok {
            crate::println!("[bootmgr] rendered:\n{}", once);
            return Err("bootmgr: the generated Limine menu is wrong");
        }
        let old = Os { name: String::from("Windows (BIOS)"), mount: String::from("/hd1"), guid: String::new(), path: String::new(), mbr: Some((0xCAFE_0123, 2)) };
        if !render(conf, &[old]).contains("/Windows (BIOS)\n    comment: /hd1\n    protocol: bios\n    mbr_id: cafe0123\n    partition: 2\n") {
            return Err("bootmgr: the entry of a BIOS system is wrong");
        }
        let d = set_global(&once, "default_entry", "2");
        if global(&d, "default_entry").as_deref() != Some("2") || entries(&d).len() != 2 {
            return Err("bootmgr: default_entry did not set");
        }
        Ok(format!("found {} on a GPT test disk (guid {}), menu written, idempotent, removable", want.name, want.guid))
    })();
    crate::vfs::unmount("bmtest");
    result
}
