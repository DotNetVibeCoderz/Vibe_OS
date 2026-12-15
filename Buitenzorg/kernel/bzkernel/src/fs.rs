//! Filesystems behind the VFS: one trait every driver implements, the
//! partition scan (MBR / GPT) and the probe that picks a driver.
//!
//! Drivers: FAT12/16/32 with VFAT long names (`fat.rs`, read-write,
//! journaled), exFAT (`exfat.rs`, read-write), ext2/3/4 (`ext4.rs`,
//! read-only), NTFS (`ntfs.rs`, read-only) and ISO 9660 with Joliet
//! (`iso9660.rs`, read-only). Every call gets the block device, so a driver
//! holds no device of its own.
//!
//! A disk with several filesystems (a Windows laptop's EFI + NTFS
//! partitions) is shared between its mounts through [`Slice`]s.

use alloc::{boxed::Box, string::String, sync::Arc, vec, vec::Vec};
use spin::Mutex;

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::{DirEntry, FatVolume};

pub const READ_ONLY: &str = "the filesystem is read-only in Buitenzorg";

/// One mounted filesystem. Paths are volume-relative (`A/B.TXT`, `""` =
/// the root); names are matched as the filesystem does (case-insensitive on
/// FAT / exFAT / NTFS / ISO, exact first then case-insensitive on ext).
pub trait FileSystem: Send {
    /// `FAT32`, `exFAT`, `ext4`, `NTFS`, `ISO 9660`, ...
    fn kind_name(&self) -> &'static str;
    /// Whether the driver can write (the mount may still be read-only).
    fn writable(&self) -> bool {
        false
    }
    /// Sectors per journal transaction (None = no journal).
    fn journal_capacity(&self) -> Option<usize> {
        None
    }
    /// The volume label, when it has one.
    fn label(&self) -> Option<String> {
        None
    }
    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str>;
    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str>;
    /// Up to `len` bytes from byte `offset` (fewer at the end, none past it).
    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str>;
    fn read_file(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<u8>, &'static str> {
        let e = self.stat(dev, path)?;
        if e.is_dir {
            return Err("that is a folder");
        }
        if e.size > 512 * 1024 * 1024 {
            return Err("file too large to read whole");
        }
        self.read_range(dev, path, 0, e.size as usize)
    }
    fn write_file(&self, _dev: &mut dyn BlockDevice, _path: &str, _data: &[u8]) -> Result<(), &'static str> {
        Err(READ_ONLY)
    }
    fn append_file(&self, _dev: &mut dyn BlockDevice, _path: &str, _data: &[u8]) -> Result<(), &'static str> {
        Err(READ_ONLY)
    }
    fn delete_file(&self, _dev: &mut dyn BlockDevice, _path: &str) -> Result<(), &'static str> {
        Err(READ_ONLY)
    }
    fn mkdir(&self, _dev: &mut dyn BlockDevice, _path: &str) -> Result<(), &'static str> {
        Err(READ_ONLY)
    }
    fn rename(&self, _dev: &mut dyn BlockDevice, _from: &str, _to: &str) -> Result<(), &'static str> {
        Err(READ_ONLY)
    }
    /// Free bytes (0 on a read-only filesystem that does not say).
    fn free_bytes(&self, _dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        Ok(0)
    }
}

impl FileSystem for FatVolume {
    fn kind_name(&self) -> &'static str {
        FatVolume::kind_name(self)
    }
    fn writable(&self) -> bool {
        true
    }
    fn journal_capacity(&self) -> Option<usize> {
        FatVolume::journal_capacity(self)
    }
    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        FatVolume::list(self, dev, path)
    }
    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        FatVolume::stat(self, dev, path)
    }
    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        FatVolume::read_range(self, dev, path, offset, len)
    }
    fn read_file(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<u8>, &'static str> {
        FatVolume::read_file(self, dev, path)
    }
    fn write_file(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        FatVolume::write_file(self, dev, path, data)
    }
    fn append_file(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        FatVolume::append_file(self, dev, path, data)
    }
    fn delete_file(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        FatVolume::delete_file(self, dev, path)
    }
    fn mkdir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        FatVolume::mkdir(self, dev, path)
    }
    fn rename(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        FatVolume::rename(self, dev, from, to)
    }
    fn free_bytes(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        let (clusters, bytes) = FatVolume::free_space(self, dev)?;
        Ok(clusters * bytes)
    }
}

// ---------------------------------------------------------------------------
// byte-level helpers shared by the drivers

pub fn le16(b: &[u8], o: usize) -> u16 {
    u16::from_le_bytes([b[o], b[o + 1]])
}
pub fn le32(b: &[u8], o: usize) -> u32 {
    u32::from_le_bytes([b[o], b[o + 1], b[o + 2], b[o + 3]])
}
pub fn le64(b: &[u8], o: usize) -> u64 {
    u64::from_le_bytes(b[o..o + 8].try_into().unwrap())
}

/// Read `len` bytes from byte `offset` of the device (any alignment).
pub fn read_bytes(dev: &mut dyn BlockDevice, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
    if len == 0 {
        return Ok(Vec::new());
    }
    let ss = SECTOR_SIZE as u64;
    let first = offset / ss;
    let last = (offset + len as u64 - 1) / ss;
    let count = (last - first + 1) as usize;
    if last >= dev.sector_count() {
        return Err("read past the end of the device");
    }
    let mut buf = vec![0u8; count * SECTOR_SIZE];
    // a few hundred sectors per command keeps any driver's bounce buffers happy
    let mut done = 0usize;
    while done < count {
        let n = (count - done).min(256);
        dev.read_sectors(first + done as u64, &mut buf[done * SECTOR_SIZE..(done + n) * SECTOR_SIZE])?;
        done += n;
    }
    let skip = (offset % ss) as usize;
    buf.drain(..skip);
    buf.truncate(len);
    Ok(buf)
}

/// Write `data` at byte `offset` (read-modify-write of partial sectors).
pub fn write_bytes(dev: &mut dyn BlockDevice, offset: u64, data: &[u8]) -> Result<(), &'static str> {
    let ss = SECTOR_SIZE as u64;
    let mut pos = 0usize;
    while pos < data.len() {
        let at = offset + pos as u64;
        let lba = at / ss;
        let skip = (at % ss) as usize;
        let n = (SECTOR_SIZE - skip).min(data.len() - pos);
        let mut sector = [0u8; SECTOR_SIZE];
        if n != SECTOR_SIZE {
            dev.read_sector(lba, &mut sector)?;
        }
        sector[skip..skip + n].copy_from_slice(&data[pos..pos + n]);
        dev.write_data(lba, &sector)?;
        pos += n;
    }
    Ok(())
}

/// Volume-relative path components (`/a//b/` -> `["a", "b"]`).
pub fn components(path: &str) -> Vec<&str> {
    path.split('/').filter(|c| !c.is_empty() && *c != ".").collect()
}

/// Case-insensitive name comparison (Unicode simple lower case).
pub fn same_name(a: &str, b: &str) -> bool {
    a.chars().flat_map(char::to_lowercase).eq(b.chars().flat_map(char::to_lowercase))
}

/// UTF-16 code units (little- or big-endian already decoded) to a String;
/// unpaired surrogates become U+FFFD.
pub fn utf16(units: &[u16]) -> String {
    char::decode_utf16(units.iter().copied()).map(|r| r.unwrap_or('\u{FFFD}')).collect()
}

/// Seconds since 1970 -> FAT (date, time) words, UTC.
pub fn fat_stamp(unix: i64) -> (u16, u16) {
    if unix < 315_532_800 {
        return (0x21, 0); // before 1980: 1980-01-01
    }
    let days = unix.div_euclid(86400);
    let secs = unix.rem_euclid(86400);
    // Howard Hinnant's civil_from_days
    let z = days + 719_468;
    let era = z.div_euclid(146_097);
    let doe = z - era * 146_097;
    let yoe = (doe - doe / 1460 + doe / 36_524 - doe / 146_096) / 365;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let m = if mp < 10 { mp + 3 } else { mp - 9 };
    let y = yoe + era * 400 + if m <= 2 { 1 } else { 0 };
    let y = (y - 1980).clamp(0, 127);
    let date = (y << 9 | m << 5 | d) as u16;
    let time = ((secs / 3600) << 11 | (secs / 60 % 60) << 5 | (secs % 60) / 2) as u16;
    (date, time)
}

/// The root of a volume as a `DirEntry`.
pub fn root_entry() -> DirEntry {
    DirEntry { name: String::new(), is_dir: true, size: 0, cluster: 0, date: 0, time: 0 }
}

// ---------------------------------------------------------------------------
// partitions and probing

/// One partition: start LBA and length in sectors (0 = to the end).
#[derive(Debug, Clone, Copy)]
pub struct Partition {
    pub start: u64,
    pub sectors: u64,
}

/// The partitions of a disk from its MBR (or GPT behind a protective MBR).
/// Empty when sector 0 holds no partition table -- the whole device is then
/// one volume (a "superfloppy", an ISO image, a bare ext4 or exFAT stick).
pub fn partitions(dev: &mut dyn BlockDevice) -> Vec<Partition> {
    let mut out = Vec::new();
    // an ISO 9660 image (a hybrid one has an MBR too) is one volume
    if dev.sector_count() > 70 {
        if let Ok(d) = read_bytes(dev, 32768, 8) {
            if &d[1..6] == b"CD001" {
                return out;
            }
        }
    }
    let mut sector = [0u8; SECTOR_SIZE];
    if dev.read_sector(0, &mut sector).is_err() || sector[510] != 0x55 || sector[511] != 0xAA {
        return out;
    }
    // a volume boot sector (FAT / exFAT / NTFS) has the signature too, but
    // starts with a jump and names its filesystem: then there is no table
    if (sector[0] == 0xEB || sector[0] == 0xE9)
        && (&sector[3..11] == b"EXFAT   " || &sector[3..11] == b"NTFS    " || &sector[54..59] == b"FAT12" || &sector[54..59] == b"FAT16" || &sector[82..87] == b"FAT32")
    {
        return out;
    }
    let total = dev.sector_count();
    let mut gpt = false;
    for entry in 0..4 {
        let off = 0x1BE + entry * 16;
        let kind = sector[off + 4];
        let start = le32(&sector, off + 8) as u64;
        let count = le32(&sector, off + 12) as u64;
        match kind {
            0 => {}
            0xEE => gpt = true,
            // extended partitions hold logical ones; not followed
            0x05 | 0x0F | 0x85 => {}
            _ if start > 0 && start < total => out.push(Partition { start, sectors: count.min(total - start) }),
            _ => {}
        }
    }
    if gpt {
        if dev.read_sector(1, &mut sector).is_ok() && &sector[..8] == b"EFI PART" {
            let table = le64(&sector, 72);
            let count = le32(&sector, 80).min(128) as u64;
            let size = le32(&sector, 84) as u64;
            if (128..=SECTOR_SIZE as u64).contains(&size) {
                let mut last = u64::MAX;
                for i in 0..count {
                    let (lba, off) = (table + i * size / SECTOR_SIZE as u64, (i * size % SECTOR_SIZE as u64) as usize);
                    if lba != last {
                        if dev.read_sector(lba, &mut sector).is_err() {
                            break;
                        }
                        last = lba;
                    }
                    if sector[off..off + 16].iter().any(|&b| b != 0) {
                        let first = le64(&sector, off + 32);
                        let end = le64(&sector, off + 40);
                        if first > 0 && first < total && end >= first {
                            out.push(Partition { start: first, sectors: (end - first + 1).min(total - first) });
                        }
                    }
                }
            }
        }
    }
    out
}

/// The filesystem at `start` (a partition's first sector), whichever driver
/// recognises it.
pub fn probe_at(dev: &mut dyn BlockDevice, start: u64) -> Result<Box<dyn FileSystem>, &'static str> {
    if let Ok(v) = crate::exfat::ExFat::open(dev, start) {
        return Ok(Box::new(v));
    }
    if let Ok(v) = crate::ntfs::Ntfs::open(dev, start) {
        return Ok(Box::new(v));
    }
    if let Ok(v) = FatVolume::mount_at(dev, start) {
        return Ok(Box::new(v));
    }
    if let Ok(v) = crate::ext4::Ext::open(dev, start) {
        return Ok(Box::new(v));
    }
    if let Ok(v) = crate::iso9660::Iso::open(dev, start) {
        return Ok(Box::new(v));
    }
    Err("no filesystem Buitenzorg knows (FAT, exFAT, NTFS, ext2/3/4, ISO 9660)")
}

/// The filesystem of a whole device for a single mount: Buitenzorg's own
/// FAT volume (with `BZDISK.ID`) first, then the first partition any driver
/// recognises, then the whole device.
pub fn probe(dev: &mut dyn BlockDevice) -> Result<Box<dyn FileSystem>, &'static str> {
    if let Ok(v) = FatVolume::mount(dev) {
        if v.has_marker(dev) {
            return Ok(Box::new(v));
        }
    }
    for p in partitions(dev) {
        if let Ok(fs) = probe_at(dev, p.start) {
            return Ok(fs);
        }
    }
    probe_at(dev, 0)
}

/// A window of a shared disk: sectors `start .. start + sectors` seen as a
/// device of its own, so each partition can be a separate mount.
pub struct Slice {
    pub disk: Arc<Mutex<Box<dyn BlockDevice>>>,
    pub start: u64,
    pub sectors: u64,
    pub label: String,
}

impl BlockDevice for Slice {
    fn name(&self) -> String {
        self.label.clone()
    }
    fn sector_count(&self) -> u64 {
        self.sectors
    }
    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= self.sectors {
            return Err("read past the end of the partition");
        }
        self.disk.lock().read_sector(self.start + lba, buf)
    }
    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        if lba + (buf.len() / SECTOR_SIZE) as u64 > self.sectors {
            return Err("read past the end of the partition");
        }
        self.disk.lock().read_sectors(self.start + lba, buf)
    }
    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= self.sectors {
            return Err("write past the end of the partition");
        }
        self.disk.lock().write_sector(self.start + lba, buf)
    }
    fn write_data(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= self.sectors {
            return Err("write past the end of the partition");
        }
        self.disk.lock().write_data(self.start + lba, buf)
    }
}

/// Every filesystem on `dev` as (slice device, filesystem): one per
/// recognised partition, or the whole device when it has no table.
pub fn split(dev: Box<dyn BlockDevice>) -> Vec<(Box<dyn BlockDevice>, Box<dyn FileSystem>)> {
    let name = dev.name();
    let total = dev.sector_count();
    let disk = Arc::new(Mutex::new(dev));
    let parts = partitions(disk.lock().as_mut());
    let parts = if parts.is_empty() { vec![Partition { start: 0, sectors: total }] } else { parts };
    let mut out = Vec::new();
    for (i, p) in parts.iter().enumerate() {
        let mut slice: Box<dyn BlockDevice> = Box::new(Slice {
            disk: disk.clone(),
            start: p.start,
            sectors: p.sectors,
            label: alloc::format!("{} part {}", name, i + 1),
        });
        if let Ok(fs) = probe_at(slice.as_mut(), 0) {
            out.push((slice, fs));
        }
    }
    out
}

// ---------------------------------------------------------------------------
// self-test

/// The test images on /disk/FSTEST (made by Linux's own mkfs tools, see
/// scripts/make-fs-test-images.py) and the filesystem each must be.
const IMAGES: [(&str, &str); 6] = [
    ("EXT2.SPI", "ext2"),
    ("EXT4.SPI", "ext4"),
    ("EXFAT.SPI", "exFAT"),
    ("NTFS.SPI", "NTFS"),
    ("ISO.SPI", "ISO 9660 (Joliet)"),
    ("RR.SPI", "ISO 9660"),
];

fn big_pattern(n: usize) -> Vec<u8> {
    (0..n).map(|i| ((i * 7) + (i / 4096)) as u8).collect()
}

/// The checks every image passes: the files the image script put there.
/// (The ISO images are made from the payload folder, without the file with
/// a hole: ISO 9660 has no holes.)
fn check_contents(fs: &dyn FileSystem, dev: &mut dyn BlockDevice) -> Result<(), &'static str> {
    let root = fs.list(dev, "")?;
    let hole = !fs.kind_name().starts_with("ISO");
    for want in ["Dokumen", "Banyak", "besar.bin", "kosong.txt", "R\u{e9}sum\u{e9} \u{2013} Kang.md", if hole { "jarang.bin" } else { "Dokumen" }] {
        if !root.iter().any(|e| e.name == want) {
            crate::println!("[fs] missing {} in the root of {}", want, fs.kind_name());
            return Err("a file of the image is missing from its root");
        }
    }
    if fs.read_file(dev, "Dokumen/Catatan Harian.txt")? != b"Catatan dari Linux untuk Buitenzorg.\n" {
        return Err("Dokumen/Catatan Harian.txt read wrong");
    }
    if fs.read_file(dev, "dokumen/CATATAN harian.TXT")? != b"Catatan dari Linux untuk Buitenzorg.\n" {
        return Err("a different-case path did not find the file");
    }
    if fs.read_file(dev, "Dokumen/Sub Folder/dalam.txt")? != b"berkas di dalam folder bersarang\n" {
        return Err("the nested file read wrong");
    }
    if fs.read_file(dev, "R\u{e9}sum\u{e9} \u{2013} Kang.md")? != b"nama Unicode\n" {
        return Err("the Unicode-named file read wrong");
    }
    let big = big_pattern(200_000);
    if fs.stat(dev, "besar.bin")?.size != 200_000 || fs.read_file(dev, "besar.bin")? != big {
        return Err("besar.bin (200000 bytes) read wrong");
    }
    if fs.read_range(dev, "besar.bin", 150_001, 5000)? != big[150_001..155_001] || !fs.read_range(dev, "besar.bin", 200_000, 10)?.is_empty() {
        return Err("a range of besar.bin read wrong");
    }
    let e = fs.stat(dev, "kosong.txt")?;
    if e.size != 0 || e.is_dir || !fs.read_file(dev, "kosong.txt")?.is_empty() {
        return Err("the empty file is not empty");
    }
    if hole {
        let j = fs.read_range(dev, "jarang.bin", 1_048_000, 1000)?;
        if fs.stat(dev, "jarang.bin")?.size != 1_048_581 || j.len() != 581 || j[..576].iter().any(|&b| b != 0) || &j[576..] != b"AKHIR" {
            return Err("the file with a hole read wrong");
        }
    }
    let many = fs.list(dev, "Banyak")?;
    if many.len() != 150 || many.iter().any(|e| e.is_dir) {
        return Err("Banyak does not list its 150 files");
    }
    if fs.read_file(dev, "Banyak/berkas nomor 149 dengan nama panjang.txt")? != b"149\n" {
        return Err("the last file of Banyak read wrong");
    }
    if !fs.stat(dev, "Dokumen/Sub Folder")?.is_dir || fs.stat(dev, "Dokumen/tidak ada.txt").is_ok() {
        return Err("stat of a folder / a missing file is wrong");
    }
    Ok(())
}

/// Writes on a writable filesystem, checked by reading back and by opening
/// the volume again from the device.
fn check_writes(fs: &dyn FileSystem, dev: &mut dyn BlockDevice, reopen: &dyn Fn(&mut dyn BlockDevice) -> Result<Box<dyn FileSystem>, &'static str>) -> Result<(), &'static str> {
    let free0 = fs.free_bytes(dev)?;
    let name = "Laporan Bulanan Desember 2026 dari Buitenzorg.txt";
    fs.write_file(dev, name, b"versi satu")?;
    fs.write_file(dev, name, b"versi dua, lebih panjang")?;
    if fs.read_file(dev, name)? != b"versi dua, lebih panjang" {
        return Err("overwrite read back wrong");
    }
    // appends across cluster boundaries
    let piece = big_pattern(5000);
    let mut want = Vec::new();
    for _ in 0..3 {
        fs.append_file(dev, "Tambah.bin", &piece)?;
        want.extend_from_slice(&piece);
    }
    if fs.read_file(dev, "Tambah.bin")? != want {
        return Err("appended data read back wrong");
    }
    // folders, a folder that grows past one cluster, nested writes
    fs.mkdir(dev, "Proyek Baru")?;
    fs.mkdir(dev, "Proyek Baru/Gambar")?;
    for i in 0..40 {
        fs.write_file(dev, &alloc::format!("Proyek Baru/catatan ke-{} yang cukup panjang.txt", i), alloc::format!("{}", i).as_bytes())?;
    }
    if fs.list(dev, "Proyek Baru")?.len() != 41 || fs.read_file(dev, "proyek baru/CATATAN KE-39 yang cukup panjang.txt")? != b"39" {
        return Err("a folder of 41 entries read back wrong");
    }
    if fs.mkdir(dev, "PROYEK BARU").is_ok() || fs.write_file(dev, "a:b.txt", b"x").is_ok() {
        return Err("a duplicate folder or an invalid name was accepted");
    }
    // moves and renames, case only too
    fs.rename(dev, "Tambah.bin", "Proyek Baru/Gambar/Tambah.bin")?;
    fs.rename(dev, name, "laporan bulanan desember 2026 dari buitenzorg.txt")?;
    fs.rename(dev, "Proyek Baru", "Proyek Lama")?;
    if fs.rename(dev, "Proyek Lama", "Proyek Lama/Gambar/x").is_ok() {
        return Err("a folder moved into itself");
    }
    let root = fs.list(dev, "")?;
    if !root.iter().any(|e| e.name == "laporan bulanan desember 2026 dari buitenzorg.txt") || root.iter().any(|e| e.name == name) {
        return Err("the case-only rename did not show");
    }
    if fs.read_file(dev, "Proyek Lama/Gambar/Tambah.bin")? != want {
        return Err("the moved file read back wrong");
    }
    // the image's own files are untouched, and all of it survives a remount
    let again = reopen(dev)?;
    check_contents(again.as_ref(), dev)?;
    if again.read_file(dev, "Proyek Lama/Gambar/Tambah.bin")? != want || again.read_file(dev, "laporan bulanan desember 2026 dari buitenzorg.txt")? != b"versi dua, lebih panjang" {
        return Err("the writes did not survive opening the volume again");
    }
    if fs.delete_file(dev, "Proyek Lama").is_ok() {
        return Err("a non-empty folder was deleted");
    }
    // clean up; every cluster comes back
    for e in fs.list(dev, "Proyek Lama")? {
        if !e.is_dir {
            fs.delete_file(dev, &alloc::format!("Proyek Lama/{}", e.name))?;
        }
    }
    fs.delete_file(dev, "Proyek Lama/Gambar/Tambah.bin")?;
    fs.delete_file(dev, "Proyek Lama/Gambar")?;
    fs.delete_file(dev, "Proyek Lama")?;
    fs.delete_file(dev, "laporan bulanan desember 2026 dari buitenzorg.txt")?;
    let again = reopen(dev)?;
    if again.free_bytes(dev)? != free0 || fs.free_bytes(dev)? != free0 {
        crate::println!("[fs] free before {} after {}", free0, again.free_bytes(dev)?);
        return Err("clusters leaked (free space differs after cleaning up)");
    }
    check_contents(again.as_ref(), dev)
}

/// Every filesystem driver against images Linux's own tools made, the
/// exFAT writer through a remount, a two-partition disk through the VFS.
pub fn self_test() -> Result<String, &'static str> {
    use crate::ramdisk::RamDisk;
    let mut done = Vec::new();
    let mut parts: Vec<(Vec<u8>, &str)> = Vec::new();
    for (file, kind) in IMAGES {
        let raw = crate::vfs::read(&alloc::format!("/disk/FSTEST/{}", file)).map_err(|_| "a test image is missing from /disk/FSTEST")?;
        let mut disk = RamDisk::from_sparse(file, &raw)?;
        drop(raw);
        let fs = probe(&mut disk).map_err(|e| {
            crate::println!("[fs] {}: {}", file, e);
            "an image was not recognised"
        })?;
        if fs.kind_name() != kind {
            crate::println!("[fs] {} is {} (expected {})", file, fs.kind_name(), kind);
            return Err("an image was taken for the wrong filesystem");
        }
        if let Err(e) = check_contents(fs.as_ref(), &mut disk) {
            crate::println!("[fs] {}: {}", kind, e);
            return Err(e);
        }
        if fs.writable() {
            let reopen = |d: &mut dyn BlockDevice| -> Result<Box<dyn FileSystem>, &'static str> { Ok(Box::new(crate::exfat::ExFat::open(d, 0)?)) };
            if let Err(e) = check_writes(fs.as_ref(), &mut disk, &reopen) {
                crate::println!("[fs] {} writes: {}", kind, e);
                return Err(e);
            }
        } else if fs.write_file(&mut disk, "x.txt", b"x").is_ok() || fs.mkdir(&mut disk, "x").is_ok() {
            return Err("a read-only filesystem took a write");
        }
        if kind == "ext2" || kind == "exFAT" {
            parts.push((disk.bytes().to_vec(), kind));
        }
        done.push(kind);
    }
    // one disk, an MBR with two partitions (ext2 at 1 MiB, exFAT after it),
    // mounted through the VFS as /fstest and /fstest-2
    let first = 2048usize;
    let second = first + parts[0].0.len() / SECTOR_SIZE;
    let total = second + parts[1].0.len() / SECTOR_SIZE;
    let mut disk = RamDisk::new("mbr", total);
    let mut mbr = [0u8; SECTOR_SIZE];
    for (i, (start, len, kind)) in [(first, parts[0].0.len() / SECTOR_SIZE, 0x83u8), (second, parts[1].0.len() / SECTOR_SIZE, 0x07)].iter().enumerate() {
        let e = 0x1BE + i * 16;
        mbr[e + 4] = *kind;
        mbr[e + 8..e + 12].copy_from_slice(&(*start as u32).to_le_bytes());
        mbr[e + 12..e + 16].copy_from_slice(&(*len as u32).to_le_bytes());
    }
    mbr[510] = 0x55;
    mbr[511] = 0xAA;
    disk.write_sector(0, &mbr)?;
    for (base, (bytes, _)) in [(first, &parts[0]), (second, &parts[1])] {
        for (i, s) in bytes.chunks_exact(SECTOR_SIZE).enumerate() {
            if s.iter().any(|&b| b != 0) {
                disk.write_sector((base + i) as u64, s.try_into().unwrap())?;
            }
        }
    }
    drop(parts);
    let names = crate::vfs::mount_all("fstest", Box::new(disk), false)?;
    let r = (|| {
        if names.len() != 2 || crate::vfs::kind_of("/fstest") != Some("ext2") || crate::vfs::kind_of("/fstest-2") != Some("exFAT") {
            return Err("the two partitions were not mounted as /fstest (ext2) and /fstest-2 (exFAT)");
        }
        if crate::vfs::read("/fstest/Dokumen/Catatan Harian.txt")? != b"Catatan dari Linux untuk Buitenzorg.\n" || crate::vfs::write("/fstest/x.txt", b"x").is_ok() {
            return Err("/fstest (ext2) through the VFS is wrong");
        }
        crate::vfs::write("/fstest-2/Dari VFS.txt", b"lewat VFS")?;
        if crate::vfs::read("/fstest-2/Dari VFS.txt")? != b"lewat VFS" {
            return Err("/fstest-2 (exFAT) through the VFS is wrong");
        }
        Ok(())
    })();
    let gone = crate::vfs::unmount("fstest");
    r?;
    if !gone || crate::vfs::kind_of("/fstest-2").is_some() {
        return Err("unmounting the disk left a partition mounted");
    }
    Ok(alloc::format!(
        "{} read from images Linux's mkfs tools made (long and Unicode names, 150-entry folders, a 200000-byte file, a hole); exFAT writes survive a remount without leaking; a two-partition disk mounts as /fstest + /fstest-2",
        done.join(", ")
    ))
}
