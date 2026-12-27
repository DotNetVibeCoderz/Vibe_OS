//! The disks of the machine and their partitions: what the shell's `disk`
//! shows and changes, and what the installer works with. The tables
//! themselves are `partition.rs`; here is what is *on* them (the file system,
//! which operating system) and what must not be touched.

use alloc::{format, string::String, vec, vec::Vec};

use crate::fs::Slice;
use crate::partition::{self, Kind, Table, Use};
use crate::vfs::WholeDisk;

/// One partition with what is known about it.
pub struct Part {
    pub slot: u32,
    pub start: u64,
    pub sectors: u64,
    pub purpose: Use,
    pub name: String,
    /// File system, label, free bytes and mount ("/hd0-2"), when mounted.
    pub fs: &'static str,
    pub label: String,
    pub free: u64,
    pub mount: String,
    /// The operating system on it ("Windows", "Ubuntu 26.04 LTS").
    pub os: String,
    /// Buitenzorg runs from it right now.
    pub running: bool,
}

pub struct Disk {
    pub name: String,
    pub model: String,
    pub sectors: u64,
    pub table: Kind,
    /// Why the table cannot be used.
    pub broken: &'static str,
    /// Buitenzorg runs from this disk.
    pub own: bool,
    pub removable: bool,
    pub parts: Vec<Part>,
    pub gaps: Vec<(u64, u64)>,
}

/// A fresh random GUID, in on-disk byte order (version 4).
pub fn new_guid() -> [u8; 16] {
    let mut g = crate::rng::bytes::<16>();
    g[7] = g[7] & 0x0F | 0x40;
    g[8] = g[8] & 0x3F | 0x80;
    g
}

/// The operating system a mounted partition holds.
fn system_on(mount: &str) -> String {
    let has = |p: &str| crate::vfs::stat(&format!("{}/{}", mount, p)).is_ok();
    if has(crate::fat::DISK_MARKER) {
        return String::from("Buitenzorg OS");
    }
    if has("Windows/System32/ntoskrnl.exe") {
        return String::from("Windows");
    }
    if has("System/Library/CoreServices/SystemVersion.plist") {
        return String::from("macOS");
    }
    for p in ["etc/os-release", "usr/lib/os-release"] {
        if let Ok(text) = crate::vfs::read(&format!("{}/{}", mount, p)) {
            let text = String::from_utf8_lossy(&text);
            if let Some(n) = text.lines().find_map(|l| l.strip_prefix("PRETTY_NAME=")) {
                return String::from(n.trim_matches('"'));
            }
        }
    }
    if has("EFI/Microsoft/Boot/bootmgfw.efi") || has("bootmgr") {
        return String::from("Boot Windows");
    }
    String::new()
}

/// Every real disk (RAM disks are left out).
pub fn list() -> Vec<Disk> {
    let mut out = Vec::new();
    for d in crate::vfs::disks() {
        let (model, sectors, table) = {
            let mut dev = d.dev.lock();
            if dev.in_memory() {
                continue;
            }
            (dev.name(), dev.sector_count(), partition::read(dev.as_mut()))
        };
        let own = d.name == "disk";
        let (table, broken) = match table {
            Ok(t) => (t, ""),
            Err(e) => (Table::none(sectors), e),
        };
        let mut parts: Vec<Part> = Vec::new();
        for p in &table.parts {
            let m = crate::vfs::mounted_at(&d, p.start);
            let running = m.as_ref().is_some_and(|m| m.0 == "disk");
            let (mount, fs, label, free, _) = m.unwrap_or_default();
            let mount = if mount.is_empty() { mount } else { format!("/{}", mount) };
            let os = if mount.is_empty() { String::new() } else { system_on(&mount) };
            parts.push(Part { slot: p.slot, start: p.start, sectors: p.sectors, purpose: p.purpose, name: p.name.clone(), fs, label, free, mount, os, running });
        }
        // a stick without a table: the whole disk is one volume
        if table.kind == Kind::None && broken.is_empty() {
            if let Some((mount, fs, label, free, _)) = crate::vfs::mounted_at(&d, 0) {
                let mount = format!("/{}", mount);
                let os = system_on(&mount);
                parts.push(Part { slot: 0, start: 0, sectors, purpose: Use::Data, name: String::new(), fs, label, free, running: mount == "/disk", mount, os });
            }
        }
        // "ahci0 (Samsung SSD 870)" -> the name in the brackets
        let shown = model.split_once('(').map_or(model.as_str(), |(_, r)| r.trim_end_matches(')')).trim();
        let shown = if shown.is_empty() { model.as_str() } else { shown };
        out.push(Disk {
            name: d.name.clone(),
            model: String::from(shown),
            sectors,
            table: table.kind,
            broken,
            own,
            removable: model.to_ascii_lowercase().contains("usb"),
            parts,
            gaps: if broken.is_empty() { table.gaps() } else { Vec::new() },
        });
    }
    out
}

fn whole(name: &str) -> Result<WholeDisk, String> {
    let name = name.trim_start_matches('/');
    let d = crate::vfs::disks().into_iter().find(|d| d.name == name).ok_or_else(|| format!("tidak ada disk {}", name))?;
    if d.dev.lock().in_memory() {
        return Err(format!("{} ada di memori, bukan disk", name));
    }
    Ok(d)
}

/// The first sector of the partition Buitenzorg runs from, when it is on `d`.
fn running_from(d: &WholeDisk) -> Option<u64> {
    if d.name != "disk" {
        return None;
    }
    let table = partition::read(d.dev.lock().as_mut()).ok()?;
    table.parts.iter().map(|p| p.start).chain([0]).find(|&s| crate::vfs::mounted_at(d, s).is_some_and(|m| m.0 == "disk"))
}

/// A new, empty GPT. Everything on the disk is gone.
pub fn new_table(name: &str) -> Result<(), String> {
    let d = whole(name)?;
    if running_from(&d).is_some() {
        return Err(String::from("Buitenzorg sedang berjalan dari disk ini"));
    }
    partition::create_gpt(d.dev.lock().as_mut(), new_guid())?;
    crate::println!("[disk] {}: new GPT", d.name);
    crate::vfs::rescan(&d.name);
    Ok(())
}

pub fn create(name: &str, start: u64, sectors: u64, kind: Use, label: &str) -> Result<u32, String> {
    let d = whole(name)?;
    let slot = partition::create(d.dev.lock().as_mut(), start, sectors, kind, label, new_guid())?;
    crate::println!("[disk] {}: partition {} created ({} MiB, {})", d.name, slot, sectors / 2048, kind.id());
    crate::vfs::rescan(&d.name);
    Ok(slot)
}

pub fn delete(name: &str, slot: u32) -> Result<(), String> {
    let d = whole(name)?;
    let p = find(&d, slot)?;
    if running_from(&d) == Some(p.start) {
        return Err(String::from("Buitenzorg sedang berjalan dari partisi ini"));
    }
    partition::delete(d.dev.lock().as_mut(), slot)?;
    crate::println!("[disk] {}: partition {} deleted", d.name, slot);
    crate::vfs::rescan(&d.name);
    Ok(())
}

fn find(d: &WholeDisk, slot: u32) -> Result<partition::Part, String> {
    partition::read(d.dev.lock().as_mut())?.find(slot).cloned().ok_or_else(|| format!("{} tidak punya partisi {}", d.name, slot))
}

/// The partition as a device of its own.
pub fn open(name: &str, slot: u32) -> Result<(Slice, partition::Part), String> {
    let d = whole(name)?;
    let p = find(&d, slot)?;
    if running_from(&d) == Some(p.start) {
        return Err(String::from("Buitenzorg sedang berjalan dari partisi ini"));
    }
    if p.purpose == Use::Extended {
        return Err(String::from("partisi perluasan tidak bisa diformat"));
    }
    let label = format!("{} part {}", d.dev.lock().name(), slot);
    Ok((Slice { disk: d.dev.clone(), start: p.start, sectors: p.sectors, label, guid: p.guid }, p))
}

/// Make the partition an empty FAT32 volume.
pub fn format(name: &str, slot: u32, label: &str) -> Result<(), String> {
    let (mut dev, p) = open(name, slot)?;
    crate::fat::format_fat32(&mut dev, label, p.start, u32::from_le_bytes(crate::rng::bytes::<4>()))?;
    crate::println!("[disk] {}: partition {} formatted as FAT32", name, slot);
    crate::vfs::rescan(name.trim_start_matches('/'));
    Ok(())
}

/// `12,5 GB` from sectors (decimal units, as disks are sold).
pub fn size_text(sectors: u64) -> String {
    let b = sectors as u128 * 512;
    let (unit, div) = if b >= 1_000_000_000_000 {
        ("TB", 1_000_000_000_000u128)
    } else if b >= 1_000_000_000 {
        ("GB", 1_000_000_000)
    } else {
        ("MB", 1_000_000)
    };
    let tenths = (b * 10 + div / 2) / div;
    if tenths >= 1000 || tenths % 10 == 0 {
        format!("{} {}", (tenths + 5) / 10, unit)
    } else {
        format!("{},{} {}", tenths / 10, tenths % 10, unit)
    }
}

/// A size in sectors: `20GB`, `500M`, `4096s`, `penuh` (= all of `room`).
fn parse_size(text: &str, room: u64) -> Option<u64> {
    let t = text.to_ascii_lowercase();
    if matches!(t.as_str(), "penuh" | "semua" | "max") {
        return Some(room);
    }
    let digits = t.trim_end_matches(|c: char| !c.is_ascii_digit());
    let n: u64 = digits.parse().ok()?;
    let mul = match &t[digits.len()..] {
        "s" => return Some(n),
        "k" | "kb" => 1 << 10,
        "" | "m" | "mb" => 1 << 20,
        "g" | "gb" => 1 << 30,
        "t" | "tb" => 1u64 << 40,
        _ => return None,
    };
    n.checked_mul(mul).map(|b| b / 512)
}

const HELP: &str = "disk [daftar] | disk tabel DISK --ya | disk buat DISK UKURAN|penuh [efi|data|bios|linux] [NAMA] | disk hapus DISK NOMOR --ya | disk format DISK NOMOR [LABEL] --ya";

/// Shell `disk`.
pub fn command(args: &[&str]) -> Vec<String> {
    let sure = args.contains(&"--ya");
    let args: Vec<&str> = args.iter().copied().filter(|a| *a != "--ya").collect();
    let done = |r: Result<String, String>| match r {
        Ok(s) => vec![s],
        Err(e) => vec![format!("disk: {}", e)],
    };
    let number = |s: Option<&&str>| s.and_then(|s| s.parse::<u32>().ok()).ok_or_else(|| String::from("nomor partisi?"));
    let confirmed = |what: &str| if sure { Ok(()) } else { Err(format!("{}; ulangi dengan --ya kalau yakin", what)) };
    match args.first().copied() {
        None | Some("daftar") | Some("list") => describe(),
        Some("--raw") => raw(),
        Some("tabel") | Some("table") => done((|| {
            let name = args.get(1).ok_or(HELP)?;
            confirmed("semua isi disk akan hilang")?;
            new_table(name)?;
            Ok(format!("{}: tabel GPT baru, disk kosong", name))
        })()),
        Some("buat") | Some("create") => done((|| {
            let name = args.get(1).ok_or(HELP)?;
            let d = whole(name)?;
            let gaps = partition::read(d.dev.lock().as_mut())?.gaps();
            let (start, room) = gaps.into_iter().max_by_key(|g| g.1).ok_or("tidak ada ruang kosong")?;
            let size = args.get(2).and_then(|s| parse_size(s, room)).ok_or("ukurannya? misalnya 20GB atau penuh")?;
            let (kind, rest) = match args.get(3).copied() {
                Some("efi") => (Use::Esp, 4),
                Some("bios") => (Use::Bios, 4),
                Some("linux") => (Use::Linux, 4),
                Some("data") => (Use::Data, 4),
                _ => (Use::Data, 3),
            };
            let slot = create(name, start, size, kind, &args.get(rest..).unwrap_or(&[]).join(" "))?;
            Ok(format!("{}: partisi {} dibuat ({})", name, slot, size_text(size)))
        })()),
        Some("hapus") | Some("delete") => done((|| {
            let name = args.get(1).ok_or(HELP)?;
            let slot = number(args.get(2))?;
            confirmed("isi partisi itu akan hilang")?;
            delete(name, slot)?;
            Ok(format!("{}: partisi {} dihapus", name, slot))
        })()),
        Some("format") => done((|| {
            let name = args.get(1).ok_or(HELP)?;
            let slot = number(args.get(2))?;
            confirmed("isi partisi itu akan hilang")?;
            format(name, slot, &args.get(3..).unwrap_or(&[]).join(" "))?;
            Ok(format!("{}: partisi {} diformat (FAT32)", name, slot))
        })()),
        _ => vec![format!("pemakaian: {}", HELP)],
    }
}

fn describe() -> Vec<String> {
    let mut out = Vec::new();
    for d in list() {
        let table = match d.table {
            Kind::Gpt => "GPT",
            Kind::Mbr => "MBR",
            Kind::None if d.broken.is_empty() => "tanpa tabel",
            Kind::None => d.broken,
        };
        out.push(format!("{:<6} {}, {}, {}{}", d.name, d.model, size_text(d.sectors), table, if d.own { "  (Buitenzorg berjalan dari sini)" } else { "" }));
        let mut rows: Vec<(u64, String)> = d
            .parts
            .iter()
            .map(|p| {
                let what = [p.os.as_str(), p.label.as_str(), p.name.as_str()].into_iter().find(|s| !s.is_empty()).unwrap_or(p.purpose.id());
                (p.start, format!("  {:>3}  {:>9}  {:<8} {:<8} {}", p.slot, size_text(p.sectors), if p.fs.is_empty() { "-" } else { p.fs }, p.mount, what))
            })
            .collect();
        rows.extend(d.gaps.iter().map(|&(s, n)| (s, format!("    -  {:>9}  (kosong)", size_text(n)))));
        rows.sort();
        out.extend(rows.into_iter().map(|r| r.1));
    }
    if out.is_empty() {
        out.push(String::from("tidak ada disk"));
    }
    out
}

/// For programs: tab-separated `@disk`, `@part` and `@free` lines.
fn raw() -> Vec<String> {
    let mut out = Vec::new();
    for d in list() {
        out.push(format!(
            "@disk\t{}\t{}\t{}\t{}\t{}{}\t{}",
            d.name,
            d.model,
            d.sectors,
            match d.table {
                Kind::Gpt => "gpt",
                Kind::Mbr => "mbr",
                Kind::None => "none",
            },
            if d.own { "o" } else { "" },
            if d.removable { "u" } else { "" },
            d.broken
        ));
        for p in &d.parts {
            out.push(format!(
                "@part\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}",
                p.slot, p.start, p.sectors, p.purpose.id(), p.name, p.fs, p.label, p.free, p.mount, p.os, if p.running { "r" } else { "" }
            ));
        }
        for (s, n) in &d.gaps {
            out.push(format!("@free\t{}\t{}", s, n));
        }
    }
    out
}
