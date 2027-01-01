//! The kernel's file systems, compiled for the development machine from the
//! kernel's own sources (kernel/bzkernel/src), so that a change to a driver is
//! tested in a second instead of a boot, and a damaged disk that would stop
//! the kernel is found here.
//!
//!     cargo run                         the self-test of fs.rs
//!     cargo run fuzz IMAGE [FROM N]     N damaged copies of a test image
//!     cargo run ntfs-ops N [SEED]       N random operations on NTFS folders
//!     cargo run ls DISK [PATH ...]      a disk image: what is on it
//!     cargo run parts                   partition tables and FAT32 formatting
//!     cargo run make-disk FILE MIB      a GPT disk with a FAT32 volume (sgdisk -v,
//!                                       fsck.fat -n must like it)
//!     cargo run ntfs-fill DISK SEED     change the NTFS volume on a disk image,
//!                                       and print what is on it then
//!
//! IMAGE is one of kernel/bzkernel/testdata/fs, without its extension; DISK is
//! any file with the bytes of a disk (a fixed .vhd too).
#![allow(dead_code)]

extern crate alloc;

macro_rules! say {
    ($($t:tt)*) => { if crate::LOUD.load(std::sync::atomic::Ordering::Relaxed) { std::println!($($t)*) } };
}
pub(crate) use say as println;

pub static LOUD: std::sync::atomic::AtomicBool = std::sync::atomic::AtomicBool::new(true);

#[path = "../../../kernel/bzkernel/src/apfs.rs"]
mod apfs;
#[path = "../../../kernel/bzkernel/src/decmpfs.rs"]
mod decmpfs;
#[path = "../../../kernel/bzkernel/src/blockcache.rs"]
mod blockcache;
#[path = "../../../kernel/bzkernel/src/driver.rs"]
mod driver;
#[path = "../../../kernel/bzkernel/src/exfat.rs"]
mod exfat;
#[path = "../../../kernel/bzkernel/src/ext4.rs"]
mod ext4;
#[path = "../../../kernel/bzkernel/src/fat.rs"]
mod fat;
#[path = "../../../kernel/bzkernel/src/fs.rs"]
mod fs;
#[path = "../../../kernel/bzkernel/src/hfsplus.rs"]
mod hfsplus;
#[path = "../../../kernel/bzkernel/src/iso9660.rs"]
mod iso9660;
#[path = "../../../kernel/bzkernel/src/journal.rs"]
mod journal;
#[path = "../../../kernel/bzkernel/src/ntfs.rs"]
mod ntfs;
#[path = "../../../kernel/bzkernel/src/partition.rs"]
mod partition;
#[path = "../../../kernel/bzkernel/src/ramdisk.rs"]
mod ramdisk;
#[path = "../../../kernel/bzkernel/src/udf.rs"]
mod udf;
#[path = "../../../kernel/bzkernel/src/vfs.rs"]
mod vfs;

// what they need from the rest of the kernel
mod clock {
    pub fn utc_unix() -> i64 {
        std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs() as i64)
    }
    pub fn now() -> (u16, u8, u8, u8, u8, u8) {
        (2026, 12, 23, 9, 0, 0)
    }
}
/// Pages of `/ram`, from the host's memory: their address is where they are.
mod memory {
    use std::alloc::{alloc_zeroed, dealloc, Layout};
    const PAGE: Layout = match Layout::from_size_align(4096, 4096) {
        Ok(l) => l,
        Err(_) => panic!(),
    };
    pub fn phys_to_virt(at: u64) -> u64 {
        at
    }
    pub fn alloc_dma_frame() -> Option<(u64, *mut u8)> {
        let p = unsafe { alloc_zeroed(PAGE) };
        (!p.is_null()).then_some((p as u64, p))
    }
    pub fn free_frame(at: u64) {
        unsafe { dealloc(at as *mut u8, PAGE) }
    }
    pub fn total_usable_mib() -> u64 {
        1024
    }
}
mod arch {
    pub mod cpu {
        pub fn nanos() -> u64 {
            static START: std::sync::OnceLock<std::time::Instant> = std::sync::OnceLock::new();
            START.get_or_init(std::time::Instant::now).elapsed().as_nanos() as u64
        }
    }
}
mod iface {
    pub const USB_DISK: u32 = 1;
    pub fn enabled(_: u32) -> bool {
        true
    }
}
mod deploy {
    pub fn crc32(data: &[u8]) -> u32 {
        !data.iter().fold(!0u32, |c, &b| (0..8).fold(c ^ b as u32, |c, _| if c & 1 != 0 { c >> 1 ^ 0xEDB8_8320 } else { c >> 1 }))
    }
}

mod fuzz;
mod powercut;

use driver::{BlockDevice, SECTOR_SIZE};
use fs::FileSystem;
use std::collections::BTreeMap;
use std::io::{Read, Seek, SeekFrom, Write};

/// A test image as the kernel finds it in /disk/FSTEST (bzimage inflates it).
pub fn image(name: &str) -> Vec<u8> {
    let p = format!("{}/../../kernel/bzkernel/testdata/fs/{name}.SPZ", env!("CARGO_MANIFEST_DIR"));
    let packed = std::fs::read(&p).unwrap_or_else(|e| panic!("{p}: {e}"));
    miniz_oxide::inflate::decompress_to_vec_zlib(&packed).expect("a test image")
}

/// Stands for /disk: only the test images.
struct TestImages;

impl FileSystem for TestImages {
    fn kind_name(&self) -> &'static str {
        "test images"
    }
    fn list(&self, _: &mut dyn BlockDevice, _: &str) -> Result<Vec<fat::DirEntry>, &'static str> {
        Err("not listed")
    }
    fn stat(&self, _: &mut dyn BlockDevice, path: &str) -> Result<fat::DirEntry, &'static str> {
        let size = image(path.trim_start_matches("FSTEST/").trim_end_matches(".SPI")).len() as u64;
        Ok(fat::DirEntry { name: path.into(), is_dir: false, size, cluster: 0, date: 0, time: 0 })
    }
    fn read_range(&self, _: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let all = image(path.trim_start_matches("FSTEST/").trim_end_matches(".SPI"));
        Ok(all[(offset as usize).min(all.len())..(offset as usize + len).min(all.len())].to_vec())
    }
}

/// A file with the bytes of a disk.
struct ImageFile(std::fs::File, u64);

impl BlockDevice for ImageFile {
    fn name(&self) -> String {
        "image".into()
    }
    fn sector_count(&self) -> u64 {
        self.1
    }
    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.read_sectors(lba, buf)
    }
    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        self.0.seek(SeekFrom::Start(lba * SECTOR_SIZE as u64)).and_then(|_| self.0.read_exact(buf)).map_err(|_| "cannot read the image")
    }
    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.0.seek(SeekFrom::Start(lba * SECTOR_SIZE as u64)).and_then(|_| self.0.write_all(buf)).map_err(|_| "cannot write the image")
    }
}

/// A disk that refuses some writes, half done.
struct Moody(Vec<u8>, u64);

impl BlockDevice for Moody {
    fn name(&self) -> String {
        "moody".into()
    }
    fn sector_count(&self) -> u64 {
        (self.0.len() / SECTOR_SIZE) as u64
    }
    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        let at = lba as usize * SECTOR_SIZE;
        buf.copy_from_slice(self.0.get(at..at + SECTOR_SIZE).ok_or("past the end")?);
        Ok(())
    }
    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.1 += 1;
        let at = lba as usize * SECTOR_SIZE;
        let there = self.0.get_mut(at..at + SECTOR_SIZE).ok_or("past the end")?;
        if self.1 % 13 == 0 {
            there[..100].copy_from_slice(&buf[..100]);
            return Err("the disk is moody");
        }
        there.copy_from_slice(buf);
        Ok(())
    }
}

/// What the sector cache answers is what the disk has, also after writes the
/// disk refused.
fn check_cache() {
    use std::sync::{Arc, Mutex};
    struct Shared(Arc<Mutex<Moody>>);
    impl BlockDevice for Shared {
        fn name(&self) -> String {
            self.0.lock().unwrap().name()
        }
        fn sector_count(&self) -> u64 {
            self.0.lock().unwrap().sector_count()
        }
        fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
            self.0.lock().unwrap().read_sector(lba, buf)
        }
        fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
            self.0.lock().unwrap().write_sector(lba, buf)
        }
    }
    const SECTORS: usize = 5003; // more than are kept, and no whole number of runs
    let disk = Arc::new(Mutex::new(Moody((0..SECTORS * SECTOR_SIZE).map(|n| (n * 7 / 3) as u8).collect(), 0)));
    let mut cached = blockcache::over(Box::new(Shared(disk.clone())));
    let mut seed = 1u64;
    let mut next = |below: usize| {
        seed ^= seed << 13;
        seed ^= seed >> 7;
        seed ^= seed << 17;
        (seed % below as u64) as usize
    };
    for round in 0..200_000 {
        // near each other mostly, as files are
        let lba = if round % 5 == 0 { next(SECTORS + 2) } else { SECTORS - 40 + next(42) };
        match next(4) {
            0 => {
                let some = vec![round as u8; (1 + next(12)) * SECTOR_SIZE];
                let _ = match round % 2 {
                    0 => cached.write_sector(lba as u64, some[..SECTOR_SIZE].try_into().unwrap()),
                    _ => cached.write_data(lba as u64, &some),
                };
            }
            1 => {
                let n = 1 + next(12);
                let mut got = vec![0; n * SECTOR_SIZE];
                let answer = cached.read_sectors(lba as u64, &mut got);
                let disk = disk.lock().unwrap();
                match disk.0.get(lba * SECTOR_SIZE..(lba + n) * SECTOR_SIZE) {
                    Some(there) => assert!(answer.is_ok() && got == there, "{n} sectors at {lba}"),
                    None => assert!(answer.is_err()),
                }
            }
            _ => {
                let mut got = [0; SECTOR_SIZE];
                let answer = cached.read_sector(lba as u64, &mut got);
                let disk = disk.lock().unwrap();
                match disk.0.get(lba * SECTOR_SIZE..(lba + 1) * SECTOR_SIZE) {
                    Some(there) => assert!(answer.is_ok() && got == there, "sector {lba}"),
                    None => assert!(answer.is_err()),
                }
            }
        }
    }
}

fn open(path: &str, write: bool) -> Vec<(Box<dyn BlockDevice>, Box<dyn FileSystem>)> {
    let f = std::fs::OpenOptions::new().read(true).write(write).open(path).unwrap_or_else(|e| panic!("{path}: {e}"));
    let sectors = f.metadata().expect("its size").len() / SECTOR_SIZE as u64;
    fs::split(&std::sync::Arc::new(spin::Mutex::new(Box::new(ImageFile(f, sectors)))), None)
}

/// Every file and folder: `d path` or `f size crc path`, sorted.
fn tree(fs: &dyn FileSystem, dev: &mut dyn BlockDevice, at: &str, out: &mut Vec<String>) -> Result<(), String> {
    for e in fs.list(dev, at).map_err(|e| format!("{at}/: {e}"))? {
        let path = if at.is_empty() { e.name.clone() } else { format!("{at}/{}", e.name) };
        if path == "System Volume Information" || path.starts_with("$RECYCLE") {
            continue;
        }
        if e.is_dir {
            out.push(format!("d {path}"));
            tree(fs, dev, &path, out)?;
        } else {
            let data = fs.read_file(dev, &path).map_err(|e| format!("{path}: {e}"))?;
            out.push(format!("f {} {:08x} {path}", data.len(), deploy::crc32(&data)));
        }
    }
    Ok(())
}

/// Numbers that look random and are the same every time.
pub struct Dice(u64);

impl Dice {
    pub fn new(seed: u64) -> Dice {
        Dice(seed.wrapping_mul(0x9E37_79B9_7F4A_7C15) | 1)
    }
    pub fn below(&mut self, n: usize) -> usize {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        (self.0 >> 11) as usize % n
    }
}

/// `n` operations in a few folders, each checked against a list of what should
/// be there and, after each, the index of its folder.
fn ntfs_ops(dev: &mut dyn BlockDevice, n: usize, seed: u64, check: usize) -> Result<(), String> {
    let fs = ntfs::Ntfs::open(dev, 0)?;
    let mut dice = Dice::new(seed);
    let folders = ["Acak A", "Acak B", "Acak B/Dalam"];
    for f in folders {
        fs.mkdir(dev, f)?;
    }
    let mut there: BTreeMap<String, Vec<u8>> = BTreeMap::new();
    let roomy = dev.sector_count() > 400_000;
    for k in 0..n {
        let folder = folders[dice.below(folders.len())];
        // phases that mostly fill and phases that mostly empty
        let filling = k / (n / 6).max(1) % 3 != 2;
        let what = dice.below(10);
        let name = {
            let i = dice.below(4000);
            format!("{folder}/{}{i}{}", ["n", "Nama ", "\u{e9}clair ", "zz_"][i % 4], ".panjang sekali".repeat(i % 14))
        };
        let some = |dice: &mut Dice, there: &BTreeMap<String, Vec<u8>>| there.keys().nth(dice.below(there.len().max(1))).cloned();
        let touched = if what < if filling { 7 } else { 2 } {
            // now and then one of more than 127 clusters in a row
            let size = if roomy && dice.below(40) == 0 { 700_000 } else { [3usize, 40, 700, 5000][dice.below(4)] };
            let data: Vec<u8> = (0..size).map(|i| (i * 7 + k) as u8).collect();
            fs.write_file(dev, &name, &data).map_err(|e| format!("operation {k}, write {name}: {e}"))?;
            there.insert(name.clone(), data);
            name
        } else if what == 9 {
            let Some(from) = some(&mut dice, &there) else { continue };
            let r = fs.rename(dev, &from, &name);
            if there.contains_key(&name) && name != from {
                if r.is_ok() {
                    return Err(format!("operation {k}: {from} replaced {name}"));
                }
            } else {
                r.map_err(|e| format!("operation {k}, rename {from} to {name}: {e}"))?;
                let data = there.remove(&from).expect("it is there");
                there.insert(name.clone(), data);
            }
            let other = from.rsplit_once('/').expect("in a folder").0;
            fs.verify_index(dev, other).map_err(|e| format!("operation {k}, {other}: {e}"))?;
            name
        } else {
            let Some(old) = some(&mut dice, &there) else { continue };
            fs.delete_file(dev, &old).map_err(|e| format!("operation {k}, delete {old}: {e}"))?;
            there.remove(&old);
            old
        };
        if k % check == 0 {
            let folder = touched.rsplit_once('/').expect("in a folder").0;
            let (names, _, _) = fs.verify_index(dev, folder).map_err(|e| format!("operation {k}, {folder}: {e}"))?;
            let wanted = there.keys().filter(|p| p.rsplit_once('/').is_some_and(|x| x.0 == folder)).count() + (folder == "Acak B") as usize;
            if names != wanted {
                return Err(format!("operation {k}: {folder} has {names} names, not {wanted}"));
            }
        }
    }
    let again = ntfs::Ntfs::open(dev, 0)?;
    for (path, data) in &there {
        if again.read_file(dev, path)? != *data {
            return Err(format!("{path} reads wrong"));
        }
    }
    let shape: Vec<_> = folders.iter().map(|f| again.verify_index(dev, f)).collect::<Result<_, _>>()?;
    std::println!("seed {seed}: {n} operations, {} files at the end; (names, blocks, levels) {shape:?}", there.len());
    Ok(())
}

/// Format volumes of many sizes, fill them a little and look at the numbers.
fn check_fat32() -> Result<(), String> {
    for mib in [34u64, 40, 63, 64, 100, 256, 257, 511, 600, 1025] {
        let mut dev = ramdisk::RamDisk::new("fat32", mib as usize * 2048 + 13);
        for lba in (0..dev.sector_count()).step_by(97) {
            dev.write_sector(lba, &[0xE5; SECTOR_SIZE]).unwrap(); // rubbish from before
        }
        let r = fat::format_fat32(&mut dev, "Uji Kebun", 2048, 0x1234_5678);
        if mib == 34 && r.is_err() {
            continue; // allowed to be too small
        }
        r.map_err(|e| format!("{mib} MiB: {e}"))?;
        let v = fat::FatVolume::mount_at(&mut dev, 0).map_err(|e| format!("{mib} MiB: {e}"))?;
        let room = |v: &fat::FatVolume, dev: &mut ramdisk::RamDisk| fs::FileSystem::free_bytes(v, dev).unwrap();
        let free = room(&v, &mut dev);
        if v.kind_name() != "FAT32" || free < mib * 1024 * 1024 * 97 / 100 || !v.list(&mut dev, "").unwrap().is_empty() {
            return Err(format!("{mib} MiB: {} with {free} bytes free, {:?}", v.kind_name(), v.list(&mut dev, "")));
        }
        v.mkdir(&mut dev, "Kebun Raya").unwrap();
        let body: Vec<u8> = (0..3_000_000u32).map(|i| (i ^ i >> 9) as u8).collect();
        v.write_file(&mut dev, "Kebun Raya/besar sekali.bin", &body).unwrap();
        v.append_file(&mut dev, "Kebun Raya/besar sekali.bin", &body).unwrap();
        let back = v.read_file(&mut dev, "Kebun Raya/besar sekali.bin").unwrap();
        if back.len() != 6_000_000 || back[..3_000_000] != body || back[3_000_000..] != body {
            return Err(format!("{mib} MiB: a file came back different"));
        }
        v.delete_file(&mut dev, "Kebun Raya/besar sekali.bin").unwrap();
        v.delete_file(&mut dev, "Kebun Raya").unwrap();
        if room(&v, &mut dev) != free {
            return Err(format!("{mib} MiB: room was lost"));
        }
    }
    Ok(())
}

fn main() {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let number = |i: usize, or: u64| args.get(i).map_or(or, |a| a.parse().expect("a number"));
    match args.first().map(String::as_str) {
        None => {
            check_cache();
            LOUD.store(false, std::sync::atomic::Ordering::Relaxed);
            let whole = powercut::run(1000, 1);
            LOUD.store(true, std::sync::atomic::Ordering::Relaxed);
            vfs::mount_ram();
            vfs::attach("disk", Box::new(ramdisk::RamDisk::new("host", 1)), Box::new(TestImages), true);
            let t = std::time::Instant::now();
            let r = fs::self_test();
            std::println!("{r:?} in {:?}", t.elapsed());
            let names = vfs::long_name_self_test("/ram");
            std::println!("{names:?}");
            std::process::exit((r.is_err() || names.is_err() || !whole) as i32);
        }
        Some("fuzz") => std::process::exit(fuzz::run(&args[1], number(2, 1), number(3, 300)) as i32),
        Some("power-cut") => {
            LOUD.store(false, std::sync::atomic::Ordering::Relaxed);
            std::process::exit(!powercut::run(number(1, 1000) as usize, number(2, 1)) as i32);
        }
        Some("ntfs-ops") => {
            LOUD.store(false, std::sync::atomic::Ordering::Relaxed);
            let mut dev = ramdisk::RamDisk::from_sparse("ntfs", &image("NTFS")).expect("the image");
            if let Err(e) = ntfs_ops(&mut dev, number(1, 2000) as usize, number(2, 1), 1) {
                std::println!("FAILED: {e}");
                std::process::exit(1);
            }
        }
        Some("parts") => {
            let r = (partition::self_test(), check_fat32());
            std::println!("{r:?}");
            std::process::exit((r.0.is_err() || r.1.is_err()) as i32);
        }
        Some("make-disk") => {
            let size = number(2, 256) << 20;
            let file = std::fs::OpenOptions::new().read(true).write(true).create(true).truncate(true).open(&args[1]).expect("the file");
            file.set_len(size).expect("room");
            let mut dev = ImageFile(file, size / 512);
            let last = size / 512;
            partition::create_gpt(&mut dev, [0x5A; 16]).unwrap();
            partition::create(&mut dev, 2048, 2048, partition::Use::Bios, "Boot BIOS", [0x11; 16]).unwrap();
            let slot = partition::create(&mut dev, 4096, last - 8192 - 40960, partition::Use::Esp, "Buitenzorg OS", [0x22; 16]).unwrap();
            partition::create(&mut dev, last - 40960, 20480, partition::Use::Data, "Data", [0x33; 16]).unwrap();
            let p = partition::read(&mut dev).unwrap().find(slot).unwrap().clone();
            let mut part = fs::Slice { disk: std::sync::Arc::new(spin::Mutex::new(Box::new(dev))), start: p.start, sectors: p.sectors, label: "p".into(), guid: p.guid };
            fat::format_fat32(&mut part, "Buitenzorg", p.start, 0xB0_60_12_26).unwrap();
            let v = fat::FatVolume::mount_at(&mut part, 0).unwrap();
            for i in 0..200 {
                v.write_file(&mut part, &format!("Berkas yang panjang {i}.txt"), &vec![i as u8; i * 137]).unwrap();
            }
        }
        Some("ls") => {
            for (mut dev, fs) in open(&args[1], false) {
                std::println!("{} \"{}\"", fs.kind_name(), fs.label().unwrap_or_default());
                for path in args.get(2..).filter(|p| !p.is_empty()).unwrap_or(&[String::new()]) {
                    match fs.list(dev.as_mut(), path) {
                        Ok(l) => l.iter().for_each(|e| std::println!("{:>12} {}{}", e.size, e.name, if e.is_dir { "/" } else { "" })),
                        Err(_) => std::println!("{path}: {:?} bytes", fs.read_file(dev.as_mut(), path).map(|b| b.len())),
                    }
                }
            }
        }
        Some("ntfs-fill") => {
            LOUD.store(false, std::sync::atomic::Ordering::Relaxed);
            let (mut dev, _) = open(&args[1], true).into_iter().find(|v| v.1.kind_name() == "NTFS").expect("an NTFS volume");
            if let Err(e) = ntfs_ops(dev.as_mut(), 6000, number(2, 1), 50) {
                std::println!("FAILED: {e}");
                std::process::exit(1);
            }
            // Opened after that: $MFT has grown, and only the object that made
            // it grow knows where it is now.
            let fs = ntfs::Ntfs::open(dev.as_mut(), 0).expect("the volume again");
            // In folders Windows made: half of their files go, and new ones
            // come between the rest.
            for folder in fs.list(dev.as_mut(), "").expect("the root").into_iter().filter(|e| e.is_dir && e.name.starts_with("Windows")) {
                let dir = folder.name;
                let mut dice = Dice::new(number(2, 1) + 77);
                for e in fs.list(dev.as_mut(), &dir).expect("a folder") {
                    let path = format!("{dir}/{}", e.name);
                    match dice.below(4) {
                        0 | 1 => fs.delete_file(dev.as_mut(), &path),
                        2 => fs.rename(dev.as_mut(), &path, &format!("{dir}/dari Buitenzorg {}", e.name)),
                        _ => fs.write_file(dev.as_mut(), &format!("{path} baru"), b"baru\n"),
                    }
                    .unwrap_or_else(|e| panic!("{path}: {e}"));
                }
                std::println!("{dir}: (names, blocks, levels) {:?}", ntfs::Ntfs::open(dev.as_mut(), 0).and_then(|n| n.verify_index(dev.as_mut(), &dir)).expect("in order"));
            }
            let mut out = Vec::new();
            tree(&fs, dev.as_mut(), "", &mut out).expect("a tree that can be read");
            out.sort();
            std::fs::write(format!("{}.txt", args[1]), out.join("\n") + "\n").expect("the list");
            std::println!("{} files and folders", out.len());
        }
        Some(other) => panic!("{other}? See the top of src/main.rs"),
    }
}
