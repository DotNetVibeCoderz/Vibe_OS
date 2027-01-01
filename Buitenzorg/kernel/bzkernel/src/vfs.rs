//! Virtual filesystem (v0.5 "Dahan"): a mount table over block devices, with
//! path resolution `/<mount>/<FILE.EXT>`. Each mount is one filesystem of
//! `fs.rs` (FAT, exFAT, ext2/3/4, NTFS, ISO 9660); FAT volumes with
//! `JOURNAL.SYS` are journaled (`journal.rs`).
//!
//! Paths: `/disk/BATANG.TXT`, `/ram/DAHAN.TXT`, `/disk/APPS/DEMO/A.TXT`
//! (folders inside a volume, VFAT long names per component, case ignored).

use alloc::{boxed::Box, format, string::String, vec::Vec};
use spin::Mutex;

use crate::driver::BlockDevice;
use crate::fat::FatVolume;
use crate::fs::FileSystem;

pub struct Mount {
    pub name: String,
    pub read_only: bool,
    device: Box<dyn BlockDevice>,
    volume: Box<dyn FileSystem>,
}

static MOUNTS: Mutex<Vec<Mount>> = Mutex::new(Vec::new());

/// A whole disk, mounted or not (an empty one has nothing to mount).
#[derive(Clone)]
pub struct WholeDisk {
    /// `disk` = the one Buitenzorg runs from; else `hd0`, `usb0`, ...: its
    /// mounts are `/hd0`, `/hd0-2`, ...
    pub name: String,
    pub read_only: bool,
    pub dev: crate::fs::Disk,
    /// What the other partitions of `disk` are mounted as (`hd1`).
    beside: String,
}

/// Lock order: DISKS, then MOUNTS, then a disk.
static DISKS: Mutex<Vec<WholeDisk>> = Mutex::new(Vec::new());

/// Every disk there is, RAM disks too.
pub fn disks() -> Vec<WholeDisk> {
    DISKS.lock().clone()
}

fn add_disk(name: &str, device: Box<dyn BlockDevice>, read_only: bool) -> WholeDisk {
    let d = WholeDisk { name: String::from(name), read_only, dev: alloc::sync::Arc::new(Mutex::new(device)), beside: String::new() };
    let mut disks = DISKS.lock();
    disks.retain(|x| x.name != name);
    disks.push(d.clone());
    d
}

/// The first of `hd0`, `hd1`, ... (`usb0`, ...) that no disk has.
pub fn free_name(prefix: &str) -> String {
    let disks = DISKS.lock();
    let mounts = mounts();
    let taken = |n: &str| disks.iter().any(|d| d.name == n || d.beside == n) || mounts.iter().any(|m| m[1..] == *n);
    (0..64).map(|n| format!("{}{}", prefix, n)).find(|n| !taken(n)).unwrap_or_else(|| String::from(prefix))
}

/// Mount the filesystem on `device` at `/name` (Buitenzorg's own FAT volume
/// when the device has one, else the first one a driver recognises).
pub fn mount(name: &str, mut device: Box<dyn BlockDevice>, read_only: bool) -> Result<(), &'static str> {
    let volume = crate::fs::probe(device.as_mut())?;
    let start = volume.first_sector();
    let guid = crate::fs::partitions(device.as_mut()).iter().find(|p| start > 0 && p.start == start).and_then(|p| p.guid);
    let (label, sectors) = (device.name(), device.sector_count());
    let disk = add_disk(name, device, read_only);
    attach(name, Box::new(crate::fs::Slice { disk: disk.dev, start: 0, sectors, label, guid }), volume, read_only);
    Ok(())
}

pub(crate) fn attach(name: &str, device: Box<dyn BlockDevice>, volume: Box<dyn FileSystem>, read_only: bool) {
    let read_only = read_only || !volume.writable();
    crate::println!(
        "[vfs] mounted /{} ({}, {}{}{}) on {}",
        name,
        volume.kind_name(),
        if read_only { "ro" } else { "rw" },
        if volume.journal_capacity().is_some() { ", journaled" } else { "" },
        volume.label().map(|l| alloc::format!(", \"{}\"", l)).unwrap_or_default(),
        device.name()
    );
    MOUNTS.lock().push(Mount {
        name: String::from(name),
        read_only,
        device: crate::blockcache::over(device),
        volume,
    });
}

/// `/ram`: memory with a file system, for what need not outlive the boot (it
/// is `/tmp` for ported programs). Up to an eighth of the memory, taken as
/// files fill it; 2 MiB on a small device.
pub fn mount_ram() {
    let mib = (crate::memory::total_usable_mib() / 8).min(1024);
    let large = mib >= 40; // FAT32 has a least size
    let mut ram: Box<dyn BlockDevice> = if large { Box::new(crate::ramdisk::PageDisk::new(mib)) } else { crate::ramdisk::new("ram", 4096) };
    let made = if large { crate::fat::format_fat32(ram.as_mut(), "", 0, 0x425A_524D) } else { crate::fat::format_fat12(ram.as_mut()) };
    if let Err(e) = made.and_then(|_| mount("ram", ram, false)) {
        crate::println!("[vfs] mounting /ram failed: {}", e);
    }
}

/// Mount every filesystem on `device`: the first at `/name`, the next at
/// `/name-2`, `/name-3`, ... (a laptop disk: EFI, Windows, recovery).
/// Returns the mount names; [`unmount`] of `name` removes them all.
///
/// A disk without any file system is still in [`disks`] afterwards.
pub fn mount_all(name: &str, device: Box<dyn BlockDevice>, read_only: bool) -> Result<Vec<String>, &'static str> {
    let disk = add_disk(name, device, read_only);
    mount_parts(name, &disk.dev, None, read_only)
}

fn mount_parts(name: &str, disk: &crate::fs::Disk, except: Option<u64>, read_only: bool) -> Result<Vec<String>, &'static str> {
    let mut names = Vec::new();
    for (i, (dev, fs)) in crate::fs::split(disk, except).into_iter().enumerate() {
        let n = if i == 0 { String::from(name) } else { format!("{}-{}", name, i + 1) };
        attach(&n, dev, fs, read_only);
        names.push(n);
    }
    if names.is_empty() {
        return Err("no filesystem Buitenzorg knows on the disk (FAT, exFAT, NTFS, ext2/3/4, UDF, ISO 9660)");
    }
    Ok(names)
}

/// Mount the disks left in the driver registry once `/disk` is mounted --
/// other internal disks and USB sticks present at boot -- as `/hd0`,
/// `/usb0`, ... A USB disk is read-write (FAT / exFAT); an internal disk is
/// someone's Windows or Linux installation and stays read-only.
pub fn mount_other_disks() {
    while let Some(dev) = crate::driver::take_any_block_device() {
        let usb = dev.name().to_ascii_lowercase().contains("usb");
        let name = free_name(if usb { "usb" } else { "hd" });
        let label = dev.name();
        if usb && !crate::iface::enabled(crate::iface::USB_DISK) {
            crate::println!("[vfs] {}: not mounted (USB disks are switched off)", label);
            continue;
        }
        if let Err(e) = mount_all(&name, dev, !usb) {
            crate::println!("[vfs] {}: {}", label, e);
        }
    }
    mount_beside();
}

/// The other partitions of the disk Buitenzorg runs from -- it may share it
/// with Windows or Linux -- read-only under a name of their own.
fn mount_beside() {
    let Some(own) = disks().into_iter().find(|d| d.name == "disk") else { return };
    let start = MOUNTS.lock().iter().find(|m| m.name == "disk").map(|m| m.device.first_sector() + m.volume.first_sector());
    if own.dev.lock().in_memory() || start.is_none_or(|s| s == 0) {
        return;
    }
    let name = if own.beside.is_empty() { free_name("hd") } else { own.beside };
    if mount_parts(&name, &own.dev, start, true).is_ok() {
        if let Some(d) = DISKS.lock().iter_mut().find(|d| d.name == "disk") {
            d.beside = name;
        }
    }
}

/// The partition table of disk `name` was changed: its mounts are looked for
/// again. `/disk` itself stays as it is.
pub fn rescan(name: &str) {
    let Some(d) = disks().into_iter().find(|d| d.name == name) else { return };
    if name == "disk" {
        if !d.beside.is_empty() {
            drop_mounts(&d.beside);
        }
        mount_beside();
    } else {
        drop_mounts(name);
        let _ = mount_parts(name, &d.dev, None, d.read_only);
    }
}

fn drop_mounts(name: &str) -> bool {
    let mut mounts = MOUNTS.lock();
    let before = mounts.len();
    let sub = format!("{}-", name);
    mounts.retain(|m| m.name != name && !m.name.starts_with(&sub));
    mounts.len() != before
}

/// What is mounted from the partition of `disk` that begins at `start`:
/// (mount name, filesystem, label, free bytes, read-only).
pub fn mounted_at(disk: &WholeDisk, start: u64) -> Option<(String, &'static str, String, u64, bool)> {
    let of = |mount: &str, name: &str| !name.is_empty() && mount.strip_prefix(name).is_some_and(|r| r.is_empty() || r.starts_with('-'));
    let mut mounts = MOUNTS.lock();
    let m = mounts
        .iter_mut()
        .find(|m| (of(&m.name, &disk.name) || of(&m.name, &disk.beside)) && m.device.first_sector() + m.volume.first_sector() == start)?;
    let free = m.volume.free_bytes(m.device.as_mut()).unwrap_or(0);
    Some((m.name.clone(), m.volume.kind_name(), m.volume.label().unwrap_or_default(), free, m.read_only))
}

/// `/disk  FAT32  rw  journaled` lines for the shell's `mount`.
pub fn describe() -> Vec<String> {
    let mut mounts = MOUNTS.lock();
    let mut out = Vec::new();
    for m in mounts.iter_mut() {
        let free = m.volume.free_bytes(m.device.as_mut()).unwrap_or(0);
        out.push(format!(
            "/{:<8} {:<9} {}  {:>9} KiB bebas{}{}  ({})",
            m.name,
            m.volume.kind_name(),
            if m.read_only { "ro" } else { "rw" },
            free / 1024,
            if m.volume.journal_capacity().is_some() { ", jurnal" } else { "" },
            m.volume.label().map(|l| format!(", label \"{}\"", l)).unwrap_or_default(),
            m.device.name()
        ));
    }
    out
}

/// The filesystem type of the mount `path` lives on (`FAT32`, `NTFS`, ...).
pub fn kind_of(path: &str) -> Option<&'static str> {
    let (mount, _) = split_path(path).ok()?;
    MOUNTS.lock().iter().find(|m| m.name == mount).map(|m| m.volume.kind_name())
}

/// Split `/mount/FILE.EXT` into (mount, file). A trailing-less mount path
/// (`/ram`) yields an empty file component (used for listing). `/tmp`, where
/// scripts everywhere put what they need for a moment, is `/ram`
/// (`perm::normalize` says so too).
fn split_path(path: &str) -> Result<(&str, &str), &'static str> {
    let rest = path.strip_prefix('/').ok_or("path must be absolute")?;
    let (mount, file) = rest.split_once('/').unwrap_or((rest, ""));
    Ok((if mount == "tmp" { "ram" } else { mount }, file))
}

fn with_mount<R>(
    mount_name: &str,
    f: impl FnOnce(&mut Mount) -> Result<R, &'static str>,
) -> Result<R, &'static str> {
    let mut mounts = MOUNTS.lock();
    let mount = mounts
        .iter_mut()
        .find(|m| m.name == mount_name)
        .ok_or("no such mount")?;
    f(mount)
}

/// Read a whole file at `path`.
pub fn read(path: &str) -> Result<Vec<u8>, &'static str> {
    let (mount, file) = split_path(path)?;
    if file.is_empty() {
        return Err("path names a directory, not a file");
    }
    with_mount(mount, |m| m.volume.read_file(m.device.as_mut(), file))
}

/// Read `len` bytes of the file at `path` from byte `offset` (fewer at its end).
pub fn read_at(path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
    let (mount, file) = split_path(path)?;
    if file.is_empty() {
        return Err("path names a directory, not a file");
    }
    with_mount(mount, |m| m.volume.read_range(m.device.as_mut(), file, offset, len))
}

/// Write a whole file at `path` (creates or overwrites).
pub fn write(path: &str, data: &[u8]) -> Result<(), &'static str> {
    let (mount, file) = split_path(path)?;
    if file.is_empty() {
        return Err("path names a directory, not a file");
    }
    with_mount(mount, |m| {
        if m.read_only {
            return Err("mount is read-only");
        }
        m.volume.write_file(m.device.as_mut(), file, data)
    })
}

/// Add `data` to the end of the file at `path` (created when missing).
pub fn append(path: &str, data: &[u8]) -> Result<(), &'static str> {
    let (mount, file) = split_path(path)?;
    if file.is_empty() {
        return Err("path names a directory, not a file");
    }
    with_mount(mount, |m| {
        if m.read_only {
            return Err("mount is read-only");
        }
        m.volume.append_file(m.device.as_mut(), file, data)
    })
}

fn change_file(path: &str, f: impl FnOnce(&mut Mount, &str) -> Result<(), &'static str>) -> Result<(), &'static str> {
    let (mount, file) = split_path(path)?;
    if file.is_empty() {
        return Err("path names a directory, not a file");
    }
    with_mount(mount, |m| match m.read_only {
        true => Err("mount is read-only"),
        false => f(m, file),
    })
}

/// Write `data` at byte `offset` of the file at `path`, which has to exist.
pub fn write_at(path: &str, offset: u64, data: &[u8]) -> Result<(), &'static str> {
    change_file(path, |m, file| m.volume.write_range(m.device.as_mut(), file, offset, data))
}

/// Cut the file at `path` to `size` bytes, or fill it up to that with zeros.
pub fn truncate(path: &str, size: u64) -> Result<(), &'static str> {
    change_file(path, |m, file| m.volume.truncate_file(m.device.as_mut(), file, size))
}

/// Delete the file (or empty folder) at `path`, freeing its clusters.
pub fn remove(path: &str) -> Result<(), &'static str> {
    let (mount, file) = split_path(path)?;
    if file.is_empty() {
        return Err("path names a directory, not a file");
    }
    with_mount(mount, |m| {
        if m.read_only {
            return Err("mount is read-only");
        }
        m.volume.delete_file(m.device.as_mut(), file)
    })
}

/// (free bytes, read_only) of the mount `path` lives on.
pub fn free_space(path: &str) -> Result<(u64, bool), &'static str> {
    let (mount, _) = split_path(path)?;
    with_mount(mount, |m| Ok((m.volume.free_bytes(m.device.as_mut())?, m.read_only)))
}

/// Names in the folder at `path` (`/disk`, `/disk/APPS`).
pub fn list(path: &str) -> Result<Vec<String>, &'static str> {
    Ok(list_entries(path)?.into_iter().map(|e| e.name).collect())
}

fn folder(name: &str) -> crate::fat::DirEntry {
    crate::fat::DirEntry { name: String::from(name), is_dir: true, size: 0, cluster: 0, date: 0, time: 0 }
}

/// Entries (name, folder?, size, date) of the folder at `path`; of `/`, the
/// mounts.
pub fn list_entries(path: &str) -> Result<Vec<crate::fat::DirEntry>, &'static str> {
    let (mount, dir) = split_path(path)?;
    if mount.is_empty() && dir.is_empty() {
        return Ok(MOUNTS.lock().iter().map(|m| folder(&m.name)).collect());
    }
    with_mount(mount, |m| m.volume.list(m.device.as_mut(), dir))
}

/// Size, kind and date of `path` (a mount itself is a folder, and so is `/`).
pub fn stat(path: &str) -> Result<crate::fat::DirEntry, &'static str> {
    let (mount, rest) = split_path(path)?;
    if mount.is_empty() && rest.is_empty() {
        return Ok(folder("/"));
    }
    with_mount(mount, |m| m.volume.stat(m.device.as_mut(), rest))
}

/// Create the folder `path`.
pub fn mkdir(path: &str) -> Result<(), &'static str> {
    let (mount, rest) = split_path(path)?;
    if rest.trim_matches('/').is_empty() {
        return Err("a mount already exists");
    }
    with_mount(mount, |m| {
        if m.read_only {
            return Err("mount is read-only");
        }
        m.volume.mkdir(m.device.as_mut(), rest)
    })
}

/// Rename / move `from` to `to`. On one mount the entry is relinked; across
/// mounts a file is copied, then deleted (folders cannot cross mounts).
pub fn rename(from: &str, to: &str) -> Result<(), &'static str> {
    let (m1, r1) = split_path(from)?;
    let (m2, r2) = split_path(to)?;
    if r1.trim_matches('/').is_empty() || r2.trim_matches('/').is_empty() {
        return Err("cannot rename a mount");
    }
    if m1 == m2 {
        return with_mount(m1, |m| {
            if m.read_only {
                return Err("mount is read-only");
            }
            m.volume.rename(m.device.as_mut(), r1, r2)
        });
    }
    if stat(from)?.is_dir {
        return Err("folders cannot move to another drive");
    }
    if stat(to).is_ok() {
        return Err("a file or folder with that name exists");
    }
    let data = read(from)?;
    write(to, &data)?;
    remove(from)
}

/// Rename `from` to `to`; a file that has that name already is replaced (and
/// stays if the new one cannot take its place).
pub fn replace(from: &str, to: &str) -> Result<(), &'static str> {
    let old = match stat(to) {
        Ok(old) if from != to => old,
        _ => return rename(from, to),
    };
    if old.is_dir || stat(from)?.is_dir {
        return Err("a file or folder with that name exists");
    }
    // the same file in other letters (FAT: readme -> README)
    if from.eq_ignore_ascii_case(to) {
        return rename(from, to);
    }
    let folder = to.rsplit_once('/').map_or("", |(f, _)| f);
    let aside = alloc::format!("{}/BZ{:06X}.OLD", folder, crate::arch::cpu::nanos() & 0xFF_FFFF);
    rename(to, &aside)?;
    match rename(from, to) {
        Ok(()) => remove(&aside),
        Err(e) => {
            let _ = rename(&aside, to);
            Err(e)
        }
    }
}

/// Remove the mount `/name` (a USB stick that was pulled out). The device
/// goes with it. Returns false when there was no such mount.
pub fn unmount(name: &str) -> bool {
    DISKS.lock().retain(|d| d.name != name);
    drop_mounts(name)
}

/// Names of all current mounts, e.g. `["/disk", "/ram"]`.
pub fn mounts() -> Vec<String> {
    MOUNTS.lock().iter().map(|m| format!("/{}", m.name)).collect()
}

/// The GPT partition GUID of mount `/name` (None: not a GPT partition).
pub fn partition_guid(name: &str) -> Option<[u8; 16]> {
    let name = name.trim_start_matches('/');
    MOUNTS.lock().iter().find(|m| m.name == name).and_then(|m| m.device.partition_guid())
}

/// Folders end to end on the mount `base` ("/ram", "/disk"): nested
/// mkdir, a sub-folder that outgrows its first cluster, read-back, move a
/// file up a level, rename a folder, refuse to delete a non-empty folder,
/// clean up. Returns a summary for the milestone line.
pub fn folder_self_test(base: &str) -> Result<String, &'static str> {
    let d = format!("{}/BZTEST", base);
    // leftovers of an interrupted run
    if stat(&d).is_ok() {
        for sub in ["SUB", "SUB2"] {
            let p = format!("{}/{}", d, sub);
            for e in list_entries(&p).unwrap_or_default() {
                let _ = remove(&format!("{}/{}", p, e.name));
            }
            let _ = remove(&p);
        }
        for e in list_entries(&d).unwrap_or_default() {
            let _ = remove(&format!("{}/{}", d, e.name));
        }
        let _ = remove(&d);
    }
    mkdir(&d)?;
    mkdir(&format!("{}/SUB", d))?;
    if mkdir(&d).is_ok() {
        return Err("a second mkdir of the same folder succeeded");
    }
    // 20 files: more entries than one 512-byte cluster holds (16), so the
    // folder's chain grows
    for i in 0..20 {
        write(&format!("{}/SUB/F{:02}.TXT", d, i), format!("berkas {}", i).as_bytes())?;
    }
    if read(&format!("{}/SUB/F17.TXT", d))? != b"berkas 17" {
        return Err("read-back in a sub-folder differs");
    }
    let n_sub = list_entries(&format!("{}/SUB", d))?.len();
    if n_sub != 20 {
        return Err("sub-folder listing is not 20 files");
    }
    rename(&format!("{}/SUB/F03.TXT", d), &format!("{}/NAIK.TXT", d))?;
    if read(&format!("{}/NAIK.TXT", d))? != b"berkas 3" || stat(&format!("{}/SUB/F03.TXT", d)).is_ok() {
        return Err("move up a level failed");
    }
    rename(&format!("{}/SUB", d), &format!("{}/SUB2", d))?;
    if !stat(&format!("{}/SUB2", d))?.is_dir || read(&format!("{}/SUB2/F17.TXT", d))? != b"berkas 17" {
        return Err("renamed folder lost its content");
    }
    // append: created when missing, then pieces that end inside a sector,
    // exactly on a sector, and cross cluster boundaries; nothing leaks
    let free_before = free_space(&d)?.0;
    let ap = format!("{}/TUMBUH.BIN", d);
    let mut want: Vec<u8> = Vec::new();
    for (k, len) in [100usize, 412, 1, 3000, 7, 2048].iter().enumerate() {
        let piece: Vec<u8> = (0..*len).map(|i| (i * 7 + k * 31) as u8).collect();
        append(&ap, &piece)?;
        want.extend_from_slice(&piece);
    }
    if read(&ap)? != want || stat(&ap)?.size as usize != want.len() {
        return Err("appended file differs from what was appended");
    }
    remove(&ap)?;
    if free_space(&d)?.0 != free_before {
        return Err("append leaked clusters");
    }
    if remove(&d).is_ok() {
        return Err("a non-empty folder was deleted");
    }
    for e in list_entries(&format!("{}/SUB2", d))? {
        remove(&format!("{}/SUB2/{}", d, e.name))?;
    }
    remove(&format!("{}/SUB2", d))?;
    remove(&format!("{}/NAIK.TXT", d))?;
    remove(&d)?;
    if stat(&d).is_ok() {
        return Err("cleanup left the folder behind");
    }
    Ok(format!("{}: nested mkdir, 20 files in a sub-folder (chain grew), move, rename, non-empty delete refused, append (5568 bytes in 6 pieces, no leak), cleanup", base))
}

/// Writing inside a file against the same changes in memory: over what is
/// there, across cluster boundaries, past the end, after a gap; then cutting
/// it short and filling it up.
pub fn write_at_self_test(base: &str) -> Result<String, &'static str> {
    let path = alloc::format!("{base}/SISIP.TMP");
    let mut want: Vec<u8> = (0..70_000u32).map(|n| (n * 7 >> 3) as u8).collect();
    write(&path, &want)?;
    let free = free_space(base)?.0;
    let mut writes = 0;
    let mut check = |want: &[u8], what: &'static str| match read(&path) {
        Ok(now) if now == want => {
            writes += 1;
            Ok(())
        }
        _ => Err(what),
    };
    for (offset, len) in [(0, 1), (511, 2), (512, 512), (4095, 4098), (32_760, 9000), (69_999, 1), (69_990, 5000), (80_000, 700)] {
        let data: Vec<u8> = (0..len).map(|n: usize| (n * 13 + offset) as u8).collect();
        write_at(&path, offset as u64, &data)?;
        if want.len() < offset + len {
            want.resize(offset + len, 0);
        }
        want[offset..offset + len].copy_from_slice(&data);
        check(&want, "a write inside a file left other bytes than it should")?;
    }
    for size in [80_001, 65_536, 65_537, 4096, 100, 9000, 0, 33_000] {
        truncate(&path, size as u64)?;
        want.resize(size, 0);
        check(&want, "a file cut or filled up reads differently")?;
    }
    write(&path, &alloc::vec![0; 70_000])?;
    if free_space(base)?.0 != free {
        return Err("clusters were lost while a file was cut and filled up");
    }
    remove(&path)?;
    if write_at(&path, 0, b"x").is_ok() || truncate(&path, 1).is_ok() {
        return Err("a file that does not exist was written");
    }
    Ok(alloc::format!("{writes} changes inside a file on {}", kind_of(base).unwrap_or("?")))
}

/// Folders inside each other in the test below.
const NESTED: usize = 200;

/// VFAT long names on the volume of `base`: names with spaces, mixed case,
/// several dots, non-ASCII letters and 255 characters; look-up in any case
/// and by the generated short name; short-name clashes (`~1`, `~2`); an 8.3
/// name in lower case stored and listed in upper case, as before; rename
/// (also to another case of the same name) and move; deep paths; delete
/// frees every slot.
/// Leaves nothing behind.
pub fn long_name_self_test(base: &str) -> Result<String, &'static str> {
    let root = format!("{}/Uji Nama Panjang", base);
    let _ = remove_tree(&root);
    mkdir(&root)?;
    let names = [
        "Catatan Harian Saya.txt",
        "Catatan Harian Teman.txt",
        "laporan.keuangan.2026.final.xlsx",
        "Résumé – Kang Fadhil.md",
        "سورة الفاتحة.txt",
        "MiXeD CaSe.TxT",
    ];
    for (k, n) in names.iter().enumerate() {
        write(&format!("{}/{}", root, n), format!("isi {}", k).as_bytes())?;
    }
    let listed: Vec<String> = list_entries(&root)?.into_iter().map(|e| e.name).collect();
    for n in names {
        if !listed.iter().any(|l| l == n) {
            return Err("a long name is not listed as written");
        }
    }
    if listed.len() != names.len() {
        return Err("the listing has extra or missing entries");
    }
    // any case, and the short names Windows would show
    if read(&format!("{}/CATATAN HARIAN SAYA.TXT", root))? != b"isi 0" {
        return Err("a long name is not found in another case");
    }
    if read(&format!("{}/CATATA~1.TXT", root))? != b"isi 0" || read(&format!("{}/CATATA~2.TXT", root))? != b"isi 1" {
        return Err("the generated short names are not CATATA~1 / CATATA~2");
    }
    write(&format!("{}/readme.txt", root), b"kecil")?;
    if !list_entries(&root)?.iter().any(|e| e.name == "README.TXT") || read(&format!("{}/ReadMe.Txt", root))? != b"kecil" {
        return Err("an 8.3 name in lower case is not stored as README.TXT");
    }
    remove(&format!("{}/README.TXT", root))?;
    // the longest name a FAT entry allows: 255 units = 20 long-name slots
    let long: String = core::iter::repeat("abcdefghij").take(25).collect::<String>() + "12345";
    write(&format!("{}/{}", root, long), b"panjang")?;
    if read(&format!("{}/{}", root, long))? != b"panjang" {
        return Err("a 255-character name does not read back");
    }
    let too_long = long.clone() + "x";
    if write(&format!("{}/{}", root, too_long), b"x").is_ok() {
        return Err("a 256-character name was accepted");
    }
    for bad in ["a:b.txt", "tanya?.txt", "titik.", "spasi "] {
        if write(&format!("{}/{}", root, bad), b"x").is_ok() {
            return Err("an invalid name was accepted");
        }
    }
    // overwrite keeps the name, and a deep path of long folder names
    write(&format!("{}/Catatan Harian Saya.txt", root), b"isi baru")?;
    if read(&format!("{}/catatan harian saya.TXT", root))? != b"isi baru" {
        return Err("overwriting a long-named file lost it");
    }
    let deep = format!("{}/Folder Pertama/Folder Kedua yang Lebih Panjang/Folder Ketiga", root);
    mkdir(&format!("{}/Folder Pertama", root))?;
    mkdir(&format!("{}/Folder Pertama/Folder Kedua yang Lebih Panjang", root))?;
    mkdir(&deep)?;
    write(&format!("{}/Berkas di Dalam.txt", deep), b"dalam")?;
    // rename to another case, then move across folders
    rename(&format!("{}/MiXeD CaSe.TxT", root), &format!("{}/mixed case.txt", root))?;
    if !list_entries(&root)?.iter().any(|e| e.name == "mixed case.txt") || list_entries(&root)?.iter().any(|e| e.name == "MiXeD CaSe.TxT") {
        return Err("a rename that only changes case did not take");
    }
    rename(&format!("{}/Résumé – Kang Fadhil.md", root), &format!("{}/Ringkasan Riwayat Hidup.md", deep))?;
    if read(&format!("{}/Ringkasan Riwayat Hidup.md", deep))? != b"isi 3" || stat(&format!("{}/Résumé – Kang Fadhil.md", root)).is_ok() {
        return Err("moving a long-named file failed");
    }
    rename(&format!("{}/Folder Pertama", root), &format!("{}/Folder Utama (diganti)", root))?;
    let moved = format!("{}/Folder Utama (diganti)/Folder Kedua yang Lebih Panjang/Folder Ketiga/Berkas di Dalam.txt", root);
    if read(&moved)? != b"dalam" {
        return Err("a renamed long-named folder lost its content");
    }
    let path_len = moved.len();
    // deleting frees the long-name slots too, so long names fit again
    remove_tree(&root)?;
    if stat(&root).is_ok() {
        return Err("cleanup left the folder behind");
    }
    mkdir(&root)?;
    for k in 0..4 {
        write(&format!("{}/{}{}", root, long.split_at(240).0, k), b"x")?;
    }
    remove_tree(&root)?;
    // more folders inside each other than a kernel stack has room for calls
    // (in memory: what is tested is the walk, not the disk)
    let root = String::from("/ram/Uji Folder Bertingkat");
    let _ = remove_tree(&root);
    mkdir(&root)?;
    let mut inner = root.clone();
    for _ in 0..NESTED {
        inner.push_str("/d");
        mkdir(&inner)?;
    }
    write(&format!("{}/isi.txt", inner), b"dasar")?;
    let copy = format!("{}/salinan", root);
    copy_tree(&format!("{}/d", root), &{ mkdir(&copy)?; copy.clone() })?;
    if tree_bytes(&root) != 10 || read(&format!("{}{}/isi.txt", copy, "/d".repeat(NESTED - 1)))? != b"dasar" {
        return Err("folders deep inside each other are not measured or copied whole");
    }
    remove_tree(&root)?;
    if stat(&root).is_ok() {
        return Err("folders deep inside each other are not deleted");
    }
    Ok(format!(
        "{}: {} names (spaces, dots, mixed case, Latin-1, Arabic), 255 characters, short names CATATA~1/~2, case-insensitive, 8.3 names upper case, invalid names refused, case-only rename, move, deep path of {} bytes, cleanup",
        base,
        names.len(),
        path_len
    ))
}

/// A longer path than any file has: twice what a program can name
/// (`bz_abi::PATH_MAX`), as a container's files are deeper on the disk than
/// they are in the container.
const DEEPEST: usize = 2048;

/// Calls `visit` with everything below the folder `path`: its place in there
/// (`/a/b.txt`) and its entry, a folder before what is in it.
///
/// Not recursive: a program can put some 500 folders inside each other
/// (`PATH_MAX`), which is more than a kernel stack has room for.
pub fn walk(path: &str, visit: &mut dyn FnMut(&str, &crate::fat::DirEntry) -> Result<(), &'static str>) -> Result<(), &'static str> {
    let mut pending = alloc::vec![String::new()];
    while let Some(folder) = pending.pop() {
        for e in list_entries(&format!("{}{}", path, folder))? {
            let place = format!("{}/{}", folder, e.name);
            if place.len() > DEEPEST {
                return Err("a folder is inside itself");
            }
            visit(&place, &e)?;
            if e.is_dir {
                pending.push(place);
            }
        }
    }
    Ok(())
}

/// Bytes in the files below the folder `path`, as far as it can be read.
pub fn tree_bytes(path: &str) -> u64 {
    let mut bytes = 0;
    let _ = walk(path, &mut |_, e| {
        bytes += if e.is_dir { 0 } else { e.size };
        Ok(())
    });
    bytes
}

/// Copy everything below the folder `from` into the folder `to`.
pub fn copy_tree(from: &str, to: &str) -> Result<(), &'static str> {
    walk(from, &mut |place, e| {
        let target = format!("{}{}", to, place);
        if e.is_dir {
            mkdir(&target)
        } else {
            write(&target, &read(&format!("{}{}", from, place))?)
        }
    })
}

/// Delete a folder and everything below it.
pub fn remove_tree(path: &str) -> Result<(), &'static str> {
    if stat(path)?.is_dir {
        let mut inside = Vec::new();
        walk(path, &mut |place, _| {
            inside.push(String::from(place));
            Ok(())
        })?;
        for place in inside.iter().rev() {
            remove(&format!("{}{}", path, place))?;
        }
    }
    remove(path)
}

/// Whether the mount `/name` keeps a metadata journal, and its capacity.
pub fn journal_info(name: &str) -> Option<usize> {
    MOUNTS.lock().iter().find(|m| m.name == name).and_then(|m| m.volume.journal_capacity())
}

/// Mount the volume of `/name` again from its device (what a reboot does:
/// a committed journal transaction is replayed).
fn remount(name: &str) -> Result<(), &'static str> {
    with_mount(name, |m| {
        m.device.forget();
        m.volume = Box::new(FatVolume::mount(m.device.as_mut())?);
        Ok(())
    })
}

/// Crash consistency of the journal on the mount `base` (`/disk`): a write
/// interrupted after its commit record is replayed by the next mount, one
/// interrupted before it leaves the old version, and nothing leaks.
pub fn journal_self_test(base: &str) -> Result<String, &'static str> {
    let name = base.trim_start_matches('/');
    let cap = journal_info(name).ok_or("the volume has no JOURNAL.SYS")?;
    let p = format!("{}/JTEST.TXT", base);
    let _ = remove(&p);
    let free_before = free_space(base)?.0;
    let v1: &[u8] = b"versi satu";
    let v2: Vec<u8> = (0..3000u32).map(|i| b'a' + (i % 26) as u8).collect();
    let v3: &[u8] = b"versi tiga, tak pernah sampai";
    write(&p, v1)?;
    // 1. crash after the commit record: the home writes never happened
    crate::journal::simulate_crash(1);
    if write(&p, &v2).is_ok() {
        return Err("the simulated crash did not happen");
    }
    if read(&p)? != v1 {
        return Err("home locations changed before the commit was applied");
    }
    remount(name)?;
    if read(&p)? != v2 {
        return Err("the committed transaction was not replayed");
    }
    // 2. crash before the commit record: the old version survives
    crate::journal::simulate_crash(2);
    if write(&p, v3).is_ok() {
        return Err("the second simulated crash did not happen");
    }
    remount(name)?;
    if read(&p)? != v2 {
        return Err("an uncommitted transaction changed the file");
    }
    remove(&p)?;
    // the replayed write freed v1's chain; v3's data clusters were never
    // linked, so they are free as well
    if free_space(base)?.0 != free_before {
        return Err("clusters leaked across the crashes");
    }
    if write(&format!("{}/{}", base, crate::journal::FILE), b"x").is_ok() {
        return Err("JOURNAL.SYS was writable");
    }
    Ok(format!(
        "{}: crash after commit replayed on remount, crash before commit kept the old file, no leak, {} sectors per transaction",
        base, cap
    ))
}
