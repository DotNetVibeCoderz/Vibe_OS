//! Filesystems behind the VFS: one trait every driver implements, the
//! partition scan (MBR / GPT) and the probe that picks a driver.
//!
//! Read and written: FAT12/16/32 with VFAT long names (`fat.rs`, journaled),
//! exFAT (`exfat.rs`), ext2/3/4 (`ext4.rs`, `ext4_write.rs`) and NTFS
//! (`ntfs.rs`, `ntfs_write.rs`, `ntfs_index.rs`). Read: HFS+ (`hfsplus.rs`),
//! APFS (`apfs.rs`), UDF (`udf.rs`) and ISO 9660 with Joliet (`iso9660.rs`).
//! Every call gets the block device, so a driver holds no device of its own.
//!
//! A disk with several filesystems (a Windows laptop's EFI + NTFS
//! partitions) is shared between its mounts through [`Slice`]s.

use alloc::{boxed::Box, collections::BTreeMap, string::String, sync::Arc, vec, vec::Vec};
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
    /// The volume's first sector on the device it was opened on.
    fn first_sector(&self) -> u64 {
        0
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
    /// Write `data` at byte `offset` of a file that exists. A driver without a
    /// way of its own writes the file anew.
    fn write_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, data: &[u8]) -> Result<(), &'static str> {
        rewrite(self, dev, path, |held| {
            let (offset, end) = (offset as usize, offset as usize + data.len());
            if held.len() < end {
                held.resize(end, 0);
            }
            held[offset..end].copy_from_slice(data);
        }, offset + data.len() as u64)
    }
    /// Cut a file to `size` bytes, or fill it up to that with zeros.
    fn truncate_file(&self, dev: &mut dyn BlockDevice, path: &str, size: u64) -> Result<(), &'static str> {
        rewrite(self, dev, path, |held| held.resize(size as usize, 0), size)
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

/// Reads a file whole, changes it in memory and writes it back.
fn rewrite<F: FileSystem + ?Sized>(fs: &F, dev: &mut dyn BlockDevice, path: &str, change: impl FnOnce(&mut Vec<u8>), size: u64) -> Result<(), &'static str> {
    if size > 256 * 1024 * 1024 {
        return Err("file too large to write whole");
    }
    if !fs.writable() {
        return Err(READ_ONLY);
    }
    let mut held = fs.read_file(dev, path)?;
    change(&mut held);
    fs.write_file(dev, path, &held)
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
    fn first_sector(&self) -> u64 {
        FatVolume::partition_start(self)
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
    fn write_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, data: &[u8]) -> Result<(), &'static str> {
        FatVolume::write_range(self, dev, path, offset, data)
    }
    fn truncate_file(&self, dev: &mut dyn BlockDevice, path: &str, size: u64) -> Result<(), &'static str> {
        FatVolume::truncate_file(self, dev, path, size)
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
    // a damaged disk may ask for any place
    let last = offset.checked_add(len as u64 - 1).map_or(u64::MAX, |end| end / ss);
    if last >= dev.sector_count() {
        return Err("read past the end of the device");
    }
    let count = (last - first + 1) as usize;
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
        let whole = (data.len() - pos) / SECTOR_SIZE * SECTOR_SIZE;
        if skip == 0 && whole > 0 {
            dev.write_data(lba, &data[pos..pos + whole])?;
            pos += whole;
            continue;
        }
        let n = (SECTOR_SIZE - skip).min(data.len() - pos);
        let mut sector = [0u8; SECTOR_SIZE];
        dev.read_sector(lba, &mut sector)?;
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

/// Newer copies of parts of a disk: what replaying a journal in memory leaves,
/// so that a disk that was not unmounted reads as it should without a write
/// to it (ext4, HFS+).
pub struct Overlay {
    /// Bytes of one part.
    unit: u64,
    parts: BTreeMap<u64, Vec<u8>>,
}

impl Overlay {
    /// The most memory it may hold; past it the journal is not replayed and
    /// the disk is read as it is.
    const MOST: usize = 32 << 20;

    pub fn new(unit: u64) -> Overlay {
        Overlay { unit, parts: BTreeMap::new() }
    }
    pub fn clear(&mut self) {
        self.parts.clear();
    }
    pub fn len(&self) -> usize {
        self.parts.len()
    }

    /// `data`, one part long, is what part `n` holds now.
    pub fn put(&mut self, n: u64, data: Vec<u8>) -> Result<(), &'static str> {
        if !self.parts.contains_key(&n) && (self.parts.len() + 1) * self.unit as usize > Self::MOST {
            return Err("more than 32 MiB to replay");
        }
        self.parts.insert(n, data);
        Ok(())
    }

    /// Bytes `len` at byte `pos` of the volume that starts at byte `start` of
    /// the device, from here where there is a newer copy.
    pub fn read(&self, dev: &mut dyn BlockDevice, start: u64, pos: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        if self.parts.is_empty() {
            return read_bytes(dev, start + pos, len);
        }
        let mut out = Vec::with_capacity(len);
        let end = pos + len as u64;
        let mut at = pos;
        while at < end {
            let n = at / self.unit;
            // the disk up to the next newer part, in one read
            let mut stop = (n + 1) * self.unit;
            if let Some(copy) = self.parts.get(&n) {
                stop = stop.min(end);
                let within = (at % self.unit) as usize;
                out.extend_from_slice(&copy[within..within + (stop - at) as usize]);
            } else {
                while stop < end && !self.parts.contains_key(&(stop / self.unit)) {
                    stop += self.unit;
                }
                stop = stop.min(end);
                out.extend_from_slice(&read_bytes(dev, start + at, (stop - at) as usize)?);
            }
            at = stop;
        }
        Ok(out)
    }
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
    /// A GPT partition's unique GUID (on-disk byte order), for the boot
    /// manager's `guid(...)` paths; None on an MBR.
    pub guid: Option<[u8; 16]>,
}

/// The partitions of a disk from its MBR (or GPT behind a protective MBR).
/// Empty when sector 0 holds no partition table -- the whole device is then
/// one volume (a "superfloppy", an ISO image, a bare ext4 or exFAT stick).
/// The logical partitions of an extended partition at `base`: a chain of
/// extended boot records, each with the logical partition (its start counted
/// from this EBR) in entry 0 and the next EBR (counted from `base`) in entry
/// 1. At most 128 links, and never back to an EBR already read.
fn logical_partitions(dev: &mut dyn BlockDevice, base: u64, total: u64, out: &mut Vec<Partition>) {
    let mut ebr = base;
    let mut seen: Vec<u64> = Vec::new();
    let mut sector = [0u8; SECTOR_SIZE];
    for _ in 0..128 {
        if ebr >= total || seen.contains(&ebr) || dev.read_sector(ebr, &mut sector).is_err() || sector[510] != 0x55 || sector[511] != 0xAA {
            return;
        }
        seen.push(ebr);
        let (kind, rel, count) = (sector[0x1BE + 4], le32(&sector, 0x1BE + 8) as u64, le32(&sector, 0x1BE + 12) as u64);
        if kind != 0 && rel > 0 && ebr + rel < total {
            let start = ebr + rel;
            out.push(Partition { start, sectors: count.min(total - start), guid: None });
        }
        let (next_kind, next) = (sector[0x1CE + 4], le32(&sector, 0x1CE + 8) as u64);
        if !matches!(next_kind, 0x05 | 0x0F | 0x85) || next == 0 {
            return;
        }
        ebr = base + next;
    }
}

/// The logical partitions in the extended partition at `base`.
pub fn logical(dev: &mut dyn BlockDevice, base: u64, total: u64) -> Vec<Partition> {
    let mut out = Vec::new();
    logical_partitions(dev, base, total, &mut out);
    out
}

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
    let mut extended = Vec::new();
    for entry in 0..4 {
        let off = 0x1BE + entry * 16;
        let kind = sector[off + 4];
        let start = le32(&sector, off + 8) as u64;
        let count = le32(&sector, off + 12) as u64;
        match kind {
            0 => {}
            0xEE => gpt = true,
            // an extended partition: its logical partitions follow the
            // primary ones, in chain order (after the table is read)
            0x05 | 0x0F | 0x85 if start > 0 && start < total => extended.push(start),
            0x05 | 0x0F | 0x85 => {}
            _ if start > 0 && start < total => out.push(Partition { start, sectors: count.min(total - start), guid: None }),
            _ => {}
        }
    }
    for base in extended {
        logical_partitions(dev, base, total, &mut out);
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
                            let mut guid = [0u8; 16];
                            guid.copy_from_slice(&sector[off + 16..off + 32]);
                            out.push(Partition { start: first, sectors: (end - first + 1).min(total - first), guid: Some(guid) });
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
    if let Ok(v) = crate::hfsplus::HfsPlus::open(dev, start) {
        return Ok(Box::new(v));
    }
    if let Some(v) = crate::apfs::open(dev, start).ok().and_then(|v| v.into_iter().next()) {
        return Ok(Box::new(v));
    }
    // UDF before ISO 9660: a DVD carries both, and UDF has the long names
    if let Ok(v) = crate::udf::Udf::open(dev, start) {
        return Ok(Box::new(v));
    }
    if let Ok(v) = crate::iso9660::Iso::open(dev, start) {
        return Ok(Box::new(v));
    }
    Err("no filesystem Buitenzorg knows (FAT, exFAT, NTFS, ext2/3/4, HFS+, APFS, UDF, ISO 9660)")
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

/// A whole disk that several mounts share.
pub type Disk = Arc<Mutex<Box<dyn BlockDevice>>>;

/// A window of a shared disk: sectors `start .. start + sectors` seen as a
/// device of its own, so each partition can be a separate mount.
pub struct Slice {
    pub disk: Disk,
    pub start: u64,
    pub sectors: u64,
    pub label: String,
    pub guid: Option<[u8; 16]>,
}

impl BlockDevice for Slice {
    fn discard(&mut self, lba: u64, count: u64) {
        self.disk.lock().discard(self.start + lba, count)
    }
    fn partition_guid(&self) -> Option<[u8; 16]> {
        self.guid
    }
    fn first_sector(&self) -> u64 {
        self.start
    }
    fn in_memory(&self) -> bool {
        self.disk.lock().in_memory()
    }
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
    fn write_data(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        if lba + (buf.len() / SECTOR_SIZE) as u64 > self.sectors {
            return Err("write past the end of the partition");
        }
        self.disk.lock().write_data(self.start + lba, buf)
    }
    fn write_later(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        if lba + (buf.len() / SECTOR_SIZE) as u64 > self.sectors {
            return Err("write past the end of the partition");
        }
        self.disk.lock().write_later(self.start + lba, buf)
    }
    fn flush(&mut self) -> Result<(), &'static str> {
        self.disk.lock().flush()
    }
}

/// Every filesystem on `dev` as (slice device, filesystem): one per
/// recognised partition -- of APFS, one per volume that shares it -- or the
/// whole device when it has no table.
/// `except` = the first sector of a partition to leave out.
pub fn split(disk: &Disk, except: Option<u64>) -> Vec<(Box<dyn BlockDevice>, Box<dyn FileSystem>)> {
    let (name, total) = {
        let d = disk.lock();
        (d.name(), d.sector_count())
    };
    let parts = partitions(disk.lock().as_mut());
    let parts = if parts.is_empty() { vec![Partition { start: 0, sectors: total, guid: None }] } else { parts };
    let mut out = Vec::new();
    for (i, p) in parts.iter().enumerate() {
        if except == Some(p.start) {
            continue;
        }
        let slice = || -> Box<dyn BlockDevice> {
            Box::new(Slice {
                disk: disk.clone(),
                start: p.start,
                sectors: p.sectors,
                label: alloc::format!("{} part {}", name, i + 1),
                guid: p.guid,
            })
        };
        let mut first = slice();
        if let Ok(volumes) = crate::apfs::open(first.as_mut(), 0) {
            out.extend(volumes.into_iter().map(|v| (slice(), Box::new(v) as Box<dyn FileSystem>)));
        } else if let Ok(fs) = probe_at(first.as_mut(), 0) {
            out.push((first, fs));
        }
    }
    out
}

// ---------------------------------------------------------------------------
// self-test

/// The test images on /disk/FSTEST (made by Linux's own mkfs tools, see
/// scripts/make-fs-test-images.py) and the filesystem each must be.
const IMAGES: [(&str, &str); 10] = [
    ("EXT2.SPI", "ext2"),
    ("EXT4.SPI", "ext4"),
    // ext4 copied while still mounted (data=journal): the journal must be
    // replayed for the files to be there
    ("EXT4J.SPI", "ext4"),
    ("EXFAT.SPI", "exFAT"),
    ("NTFS.SPI", "NTFS"),
    // ntfs-3g with compression on for the whole volume: LZNT1 files
    ("NTFSC.SPI", "NTFS"),
    // mkfs.hfsplus + Linux's hfsplus driver (scripts/make-hfs-test-images.py)
    ("HFS.SPI", "HFS+"),
    ("UDF.SPI", "UDF"),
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
    let other_case = fs.read_file(dev, "dokumen/CATATAN harian.TXT");
    if matches!(fs.kind_name(), "HFSX" | "APFS (case-sensitive)") {
        if other_case.is_ok() {
            return Err("a different-case path found a file of a case-sensitive volume");
        }
    } else if other_case? != b"Catatan dari Linux untuk Buitenzorg.\n" {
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

/// Text that compresses (make-mac-test-images.py has the same).
fn prose(n: usize) -> Vec<u8> {
    let mut out = String::new();
    let mut i = 0usize;
    while out.len() < n {
        out += &alloc::format!("baris {}: kebun raya Buitenzorg menanam pohon nomor {} di petak {}.\n", i, i * 7919 % 10007, i * i % 911);
        i += 1;
    }
    out.truncate(n);
    out.into_bytes()
}

/// What macOS put on its images besides the usual files
/// (scripts/make-mac-test-images.py): compressed files of every kind, links.
fn check_mac(fs: &dyn FileSystem, dev: &mut dyn BlockDevice, crashed: bool) -> Result<(), &'static str> {
    let (large, small) = (prose(150_000), prose(3000));
    for kind in ["ditto", "zlib", "lzvn", "lzfse"] {
        for (size, want) in [("besar", &large), ("kecil", &small)] {
            let path = alloc::format!("Mampat/{} {}.txt", kind, size);
            let listed = fs.stat(dev, &path)?.size;
            let got = fs.read_file(dev, &path)?;
            if listed != want.len() as u64 || got != *want {
                crate::println!("[fs] {}: {} bytes listed, {} read, first difference at {:?}", path, listed, got.len(), got.iter().zip(want.iter()).position(|(a, b)| a != b));
                return Err("a compressed file reads wrong");
            }
        }
        // across the end of a 64 KiB block, and past the end of the file
        let path = alloc::format!("Mampat/{} besar.txt", kind);
        if fs.read_range(dev, &path, 65_000, 70_000)? != large[65_000..135_000] || fs.read_range(dev, &path, 149_990, 100)? != large[149_990..] || !fs.read_range(dev, &path, 150_000, 5)?.is_empty() {
            return Err("a range of a compressed file reads wrong");
        }
        // it is compressed: the bytes are in the resource fork, and fewer
        let fork = fs.stat(dev, &alloc::format!("Mampat/{} besar.txt{}", kind, crate::hfsplus::RESOURCE))?.size;
        if fork == 0 || fork > 40_000 {
            return Err("the resource fork of a compressed file is not there");
        }
    }
    if !crashed {
        // 80,000 bytes that do not compress, then some that do
        let mut want: Vec<u8> = (0..20_000u32).flat_map(|i| crate::deploy::crc32(&i.to_le_bytes()).to_le_bytes()).collect();
        want.extend_from_slice(&large);
        if fs.read_file(dev, "Mampat/acak.bin")? != want {
            return Err("a compressed file with blocks stored as they are reads wrong");
        }
    }
    if fs.read_file(dev, "Dokumen/tautan keras.txt")? != b"Catatan dari Linux untuk Buitenzorg.\n" {
        return Err("a hard link reads wrong");
    }
    if fs.read_file(dev, "Dokumen/tautan lunak.txt")? != b"Catatan Harian.txt" {
        return Err("a symbolic link does not read as its target");
    }
    Ok(())
}

/// APFS and HFS+ as macOS writes them.
fn check_mac_images() -> Result<(), &'static str> {
    for (file, kind) in [("MACHFS.SPI", "HFS+"), ("MACHFSX.SPI", "HFSX"), ("HFSJ.SPI", "HFS+"), ("APFS.SPI", "APFS"), ("APFSCS.SPI", "APFS (case-sensitive)"), ("APFS2.SPI", "APFS")] {
        let raw = crate::vfs::read(&alloc::format!("/disk/FSTEST/{}", file)).map_err(|_| "a test image is missing from /disk/FSTEST")?;
        let mut disk = crate::ramdisk::SparseDisk::new(file, raw)?;
        let fs = probe(&mut disk)?;
        if fs.kind_name() != kind {
            crate::println!("[fs] {} is {} (expected {})", file, fs.kind_name(), kind);
            return Err("an image was taken for the wrong filesystem");
        }
        let check = |fs: &dyn FileSystem, dev: &mut dyn BlockDevice| -> Result<(), &'static str> {
            if file == "HFSJ.SPI" {
                // what the last moments before the crash did
                let root = fs.list(dev, "")?;
                let last = fs.list(dev, "Jurnal").map(|l| l.len()).unwrap_or(0);
                if last != 31 || root.iter().any(|e| e.name == "kosong.txt") || fs.stat(dev, "Mampat/acak.bin").is_ok() {
                    return Err("HFS+: what was only in the journal is not there");
                }
                for i in 0..30 {
                    if fs.read_file(dev, &alloc::format!("Jurnal/hanya di jurnal {:02}.txt", i))? != alloc::format!("transaksi {}\n", i).as_bytes() {
                        return Err("HFS+: a file that was only in the journal reads wrong");
                    }
                }
            } else {
                check_contents(fs, dev)?;
            }
            check_mac(fs, dev, file == "HFSJ.SPI")
        };
        if let Err(e) = check(fs.as_ref(), &mut disk) {
            crate::println!("[fs] {} ({}): {}", kind, file, e);
            return Err(e);
        }
        let free = fs.free_bytes(&mut disk)?;
        if free == 0 || free >= disk.sector_count() * SECTOR_SIZE as u64 || fs.writable() {
            return Err("a Mac volume has no free space, or can be written");
        }
        crate::println!("[fs] {}: {} \"{}\", {} KiB free", file, kind, fs.label().unwrap_or_default(), free / 1024);
        match file {
            "MACHFSX.SPI" | "APFSCS.SPI" => {
                if fs.read_file(&mut disk, "Beda.txt")? != b"huruf besar\n" || fs.read_file(&mut disk, "beda.txt")? != b"huruf kecil\n" {
                    return Err("two names that differ by case alone are not two files");
                }
            }
            "HFSJ.SPI" => {
                // The journal must have been needed: the same disk without it
                // lacks what the check found.
                let mut hfs = crate::hfsplus::HfsPlus::open(&mut disk, 0)?;
                if hfs.replayed == 0 {
                    return Err("HFS+: the journal of HFSJ was not replayed");
                }
                hfs.forget_replay(&mut disk)?;
                if check(&hfs, &mut disk).is_ok() {
                    return Err("HFS+: HFSJ reads the same without its journal (the test proves nothing)");
                }
            }
            "APFS.SPI" => {
                let mut clone = big_pattern(200_000);
                clone[100_000..100_022].copy_from_slice(b"DIUBAH SETELAH DIKLONA");
                if fs.read_file(&mut disk, "klona.bin")? != clone {
                    return Err("APFS: a clone that was partly rewritten reads wrong");
                }
                let many = fs.list(&mut disk, "Ratusan")?;
                if many.len() != 400 || fs.stat(&mut disk, "Terhapus").is_ok() || fs.read_file(&mut disk, "ratusan/BERKAS \u{e5}\u{c9} 0399.DAT")? != b"159201" {
                    return Err("APFS: a folder of 400 reads wrong");
                }
            }
            "APFS2.SPI" => {
                // one partition, three volumes, one of them encrypted
                let volumes = split(&Arc::new(Mutex::new(Box::new(disk) as Box<dyn BlockDevice>)), None);
                let names: Vec<String> = volumes.iter().filter_map(|(_, fs)| fs.label()).collect();
                if names != ["BZDUA", "BZKEDUA"] {
                    crate::println!("[fs] APFS2 has the volumes {:?}", names);
                    return Err("APFS: a container with two readable volumes did not give two");
                }
                let (mut dev, fs) = volumes.into_iter().nth(1).ok_or("no second volume")?;
                if fs.read_file(dev.as_mut(), "di volume kedua.txt")? != b"isi volume kedua\n" {
                    return Err("APFS: the second volume reads wrong");
                }
            }
            _ => {}
        }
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

/// Fills an NTFS folder with `count` files in no order, renames some and
/// deletes them again, so that the B-tree of its index grows by levels, splits,
/// merges and is a single node at the end; it is checked as a whole on the way.
/// The second round must not take space the first did not.
pub(crate) fn check_ntfs_folder(dev: &mut dyn BlockDevice, count: usize) -> Result<(), &'static str> {
    const DIR: &str = "Indeks";
    // every number below `count` once, scattered
    let step = (count * 5 / 8..).find(|s| (2..=*s).all(|d| s % d != 0 || count % d != 0)).unwrap_or(1);
    let name = |i: usize| alloc::format!("{}/Berkas {:05} {}.txt", DIR, i * 7 % 100_003, "nama panjang ".repeat(i % 9));
    let fs = crate::ntfs::Ntfs::open(dev, 0)?;
    let mut free = 0;
    for round in 0..2 {
        fs.mkdir(dev, DIR)?;
        let mut there: BTreeMap<usize, String> = BTreeMap::new();
        for k in 0..count {
            let i = k * step % count;
            fs.write_file(dev, &name(i), alloc::format!("isi {}", i).as_bytes())?;
            there.insert(i, name(i));
        }
        let (names, blocks, levels) = fs.verify_index(dev, DIR)?;
        if names != count || levels < 2 || fs.write_file(dev, &name(1), b"isi 1").is_err() || fs.mkdir(dev, &name(1)).is_ok() {
            return Err("NTFS: the index of a folder that was filled is wrong");
        }
        if round == 0 {
            crate::println!("[fs] NTFS folder of {} files: {} blocks, {} levels", names, blocks, levels);
        }
        // a rename that keeps the folder, and one of case alone
        for i in (0..count).step_by(count / 20) {
            let to = if i % 2 == 0 { alloc::format!("{}/a pindah {}.txt", DIR, i) } else { name(i).to_uppercase().replacen("INDEKS", DIR, 1) };
            fs.rename(dev, &name(i), &to)?;
            there.insert(i, to);
        }
        fs.verify_index(dev, DIR)?;
        // what another reader of the disk finds
        let again = crate::ntfs::Ntfs::open(dev, 0)?;
        let mut listed: Vec<String> = again.list(dev, DIR)?.into_iter().map(|e| alloc::format!("{}/{}", DIR, e.name)).collect();
        let mut wanted: Vec<String> = there.values().cloned().collect();
        listed.sort();
        wanted.sort();
        if listed != wanted {
            return Err("NTFS: a folder that was filled lists wrong");
        }
        for (i, path) in there.iter().step_by(count / 25) {
            if again.read_file(dev, path)? != alloc::format!("isi {}", i).as_bytes() {
                return Err("NTFS: a file of a folder that was filled reads wrong");
            }
        }
        let order: Vec<usize> = (0..count).map(|k| k * step % count).collect();
        for (k, i) in order.iter().rev().enumerate() {
            fs.delete_file(dev, &there[i])?;
            if k % (count / 16) == 0 && fs.verify_index(dev, DIR)?.0 != count - 1 - k {
                return Err("NTFS: a folder lost more than was deleted");
            }
        }
        if !fs.list(dev, DIR)?.is_empty() || fs.verify_index(dev, DIR)? != (0, 0, 1) {
            return Err("NTFS: a folder that was emptied is not empty");
        }
        fs.delete_file(dev, DIR)?;
        let now = fs.free_bytes(dev)?;
        if round == 1 && now != free {
            crate::println!("[fs] NTFS free after a round {} and {}", free, now);
            return Err("NTFS: a folder that was filled and emptied leaked space");
        }
        free = now;
    }
    Ok(())
}

/// NTFS's writer: rewrite / append existing files (non-resident `besar.bin`,
/// resident files, an entry in an INDX block), grow them (new clusters, a
/// resident file moved out to clusters), create files and folders, rename,
/// move and delete them (with no clusters leaked), refuse what it does not
/// do (sparse files, a folder with an attribute list),
/// survive a remount, restore the image so the contents check passes again,
/// and refuse all writes on a dirty volume.
fn check_ntfs_writes(fs: &dyn FileSystem, dev: &mut dyn BlockDevice, full: bool) -> Result<(), &'static str> {
    crate::ntfs::check_runs()?;
    if !full {
        // NTFSC: every file there is compressed
        if fs.write_file(dev, "besar.bin", b"x").is_ok() {
            return Err("NTFS rewrote a compressed file");
        }
        return Ok(());
    }
    if !fs.writable() {
        return Err("NTFS.SPI (a clean volume) is not writable");
    }
    let big = big_pattern(200_000);
    let new: Vec<u8> = (0..199_999usize).map(|i| (i * 13 + 5) as u8).collect();
    fs.write_file(dev, "besar.bin", &new)?;
    if fs.read_file(dev, "besar.bin")? != new || fs.stat(dev, "besar.bin")?.size != 199_999 {
        return Err("the rewritten besar.bin reads wrong");
    }
    if fs.list(dev, "")?.iter().find(|e| e.name == "besar.bin").map(|e| e.size) != Some(199_999) {
        return Err("the root index still has besar.bin's old size");
    }
    if fs.write_file(dev, "jarang.bin", b"x").is_ok() {
        return Err("a sparse file was rewritten");
    }
    let note = "Catatan dari Linux untuk Buitenzorg, ditulis ulang oleh Buitenzorg: sekarang lebih panjang dari aslinya.\n";
    fs.write_file(dev, "Dokumen/Catatan Harian.txt", note.as_bytes())?;
    fs.append_file(dev, "Dokumen/Catatan Harian.txt", b"baris tambahan\n")?;
    let want_note = alloc::format!("{}baris tambahan\n", note);
    if fs.read_file(dev, "Dokumen/Catatan Harian.txt")? != want_note.as_bytes() {
        return Err("the rewritten resident file reads wrong");
    }
    let many = "Banyak/berkas nomor 149 dengan nama panjang.txt";
    fs.write_file(dev, many, b"seratus empat puluh sembilan\n")?;
    if fs.list(dev, "Banyak")?.iter().find(|e| e.name == "berkas nomor 149 dengan nama panjang.txt").map(|e| e.size) != Some(29) {
        return Err("Banyak's index (INDX blocks) still has the old size");
    }
    // growing: new clusters for besar.bin, a resident file moved out to clusters
    let grown: Vec<u8> = (0..300_000usize).map(|i| (i * 17 + 3) as u8).collect();
    fs.write_file(dev, "besar.bin", &grown)?;
    let long_note: Vec<u8> = (0..5000usize).map(|i| b'a' + (i % 26) as u8).collect();
    fs.write_file(dev, "Dokumen/Catatan Harian.txt", &long_note)?;
    if fs.read_file(dev, "besar.bin")? != grown || fs.read_file(dev, "Dokumen/Catatan Harian.txt")? != long_note {
        return Err("a grown NTFS file reads wrong");
    }
    // new files and folders, a move, a rename, deletions -- no space leaked
    let free0 = fs.free_bytes(dev)?;
    let data: Vec<u8> = (0..50_000usize).map(|i| (i * 31 + 7) as u8).collect();
    fs.write_file(dev, "Laporan Buitenzorg.txt", b"berkas baru dari Buitenzorg\n")?;
    fs.write_file(dev, "Data Besar dari Buitenzorg.bin", &data)?;
    fs.mkdir(dev, "Folder Baru")?;
    fs.write_file(dev, "Folder Baru/di dalam.txt", b"isi folder baru\n")?;
    fs.rename(dev, "Laporan Buitenzorg.txt", "Folder Baru/Laporan Pindah.txt")?;
    fs.rename(dev, "Data Besar dari Buitenzorg.bin", "data besar dari buitenzorg.bin")?;
    if fs.mkdir(dev, "Folder Baru").is_ok()
        || fs.delete_file(dev, "Folder Baru").is_ok()
        || fs.rename(dev, "Folder Baru", "Folder Baru/Dalam").is_ok()
        || fs.write_file(dev, "Banyak/baru.txt", b"x").is_ok()
    {
        return Err("NTFS took a write it must refuse (existing name, non-empty folder, folder into itself, a folder with an attribute list)");
    }
    let names: Vec<String> = fs.list(dev, "Folder Baru")?.into_iter().map(|e| e.name).collect();
    if names.len() != 2 || !names.iter().any(|n| n == "Laporan Pindah.txt") || fs.stat(dev, "Laporan Buitenzorg.txt").is_ok() {
        return Err("the new NTFS folder lists wrong after a move");
    }
    if fs.free_bytes(dev)? + 13 * 4096 > free0 {
        return Err("a new non-resident NTFS file took no clusters");
    }
    {
        let again = crate::ntfs::Ntfs::open(dev, 0)?;
        if again.read_file(dev, "data besar dari buitenzorg.bin")? != data
            || again.read_file(dev, "Folder Baru/Laporan Pindah.txt")? != b"berkas baru dari Buitenzorg\n"
            || !again.list(dev, "")?.iter().any(|e| e.name == "data besar dari buitenzorg.bin" && e.size == 50_000)
        {
            return Err("new NTFS files did not survive opening the volume again");
        }
    }
    for p in ["Folder Baru/Laporan Pindah.txt", "Folder Baru/di dalam.txt", "Folder Baru", "data besar dari buitenzorg.bin"] {
        fs.delete_file(dev, p)?;
    }
    if fs.free_bytes(dev)? != free0 {
        crate::println!("[fs] NTFS free before {} after {}", free0, fs.free_bytes(dev)?);
        return Err("NTFS leaked clusters (free space differs after the deletions)");
    }
    if fs.list(dev, "")?.iter().any(|e| e.name.starts_with("Folder Baru") || e.name.starts_with("data besar")) {
        return Err("deleted NTFS entries are still listed");
    }
    check_ntfs_folder(dev, 400)?;
    fs.write_file(dev, "besar.bin", &new)?;
    fs.write_file(dev, "Dokumen/Catatan Harian.txt", want_note.as_bytes())?;
    // everything survives opening the volume again
    let again = crate::ntfs::Ntfs::open(dev, 0)?;
    if again.read_file(dev, "besar.bin")? != new
        || again.read_file(dev, "Dokumen/Catatan Harian.txt")? != want_note.as_bytes()
        || again.read_file(dev, many)? != b"seratus empat puluh sembilan
"
    {
        return Err("the NTFS rewrites did not survive opening the volume again");
    }
    // put the image back as Linux made it
    again.write_file(dev, "besar.bin", &big)?;
    again.write_file(dev, "Dokumen/Catatan Harian.txt", b"Catatan dari Linux untuk Buitenzorg.
")?;
    again.write_file(dev, many, b"149
")?;
    let again = crate::ntfs::Ntfs::open(dev, 0)?;
    check_contents(&again, dev)?;
    // a dirty volume takes nothing (negative control)
    again.set_dirty_for_test(dev, true)?;
    let dirty = crate::ntfs::Ntfs::open(dev, 0)?;
    if dirty.writable() || dirty.write_file(dev, "besar.bin", &big).is_ok() {
        return Err("a volume marked dirty was written");
    }
    dirty.set_dirty_for_test(dev, false)?;
    if !crate::ntfs::Ntfs::open(dev, 0)?.writable() {
        return Err("clearing the dirty flag did not make the volume writable again");
    }
    Ok(())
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
        let units = crate::ntfs::LZNT1_UNITS.load(core::sync::atomic::Ordering::Relaxed);
        if let Err(e) = check_contents(fs.as_ref(), &mut disk) {
            crate::println!("[fs] {} ({}): {}", kind, file, e);
            return Err(e);
        }
        if file == "NTFSC.SPI" && crate::ntfs::LZNT1_UNITS.load(core::sync::atomic::Ordering::Relaxed) == units {
            return Err("NTFS: NTFSC was read without decompressing anything (not a compressed volume?)");
        }
        if file == "EXT4J.SPI" {
            // the replay must have been needed: the same disk read as it is,
            // without the journal, lacks what the contents check found
            let mut ext = crate::ext4::Ext::open(&mut disk, 0)?;
            if ext.replayed == 0 {
                return Err("ext4: the journal of EXT4J was not replayed");
            }
            ext.forget_replay();
            crate::println!("[fs] EXT4J without its journal (a negative control, expected to miss files):");
            if check_contents(&ext, &mut disk).is_ok() {
                return Err("ext4: EXT4J reads the same without its journal (the test proves nothing)");
            }
        }
        if kind == "NTFS" {
            // rewrites of existing files only; NTFSC (all compressed) refuses them
            if let Err(e) = check_ntfs_writes(fs.as_ref(), &mut disk, file == "NTFS.SPI") {
                crate::println!("[fs] NTFS ({}) writes: {}", file, e);
                return Err(e);
            }
        } else if fs.writable() {
            // exFAT, ext2 and ext4 write; each is opened again from the device
            let reopen = |d: &mut dyn BlockDevice| -> Result<Box<dyn FileSystem>, &'static str> { probe(d) };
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
    check_mac_images()?;
    done.push("HFS+/HFSX/APFS of macOS");
    // UDF partition maps beyond type 1. Linux's mkudffs made UDFRW (CD-RW:
    // sparable, filled by Linux) and the VAT discs (CD-R; BD-R as UDF 2.50:
    // empty, Linux cannot write a VAT); scripts/make-udf-test-images.py made
    // UDFSPR (UDFRW with a packet moved by the sparing table) and UDFMETA
    // (the UDF image with its entries in a UDF 2.50 metadata partition).
    for (file, want, label, full) in [
        ("UDFRW.SPI", "sparable", "BZUDFRW", true),
        ("UDFSPR.SPI", "sparable", "BZUDFRW", true),
        ("UDFMETA.SPI", "physical+metadata", "BZUDF", true),
        ("UDFVAT.SPI", "physical+virtual", "BZUDFVAT", false),
        ("UDF250.SPI", "physical+virtual", "BZUDF250", false),
    ] {
        let raw = crate::vfs::read(&alloc::format!("/disk/FSTEST/{}", file)).map_err(|_| "a test image is missing from /disk/FSTEST")?;
        let mut disk = RamDisk::from_sparse(file, &raw)?;
        drop(raw);
        let udf = crate::udf::Udf::open(&mut disk, 0).map_err(|e| {
            crate::println!("[fs] {}: {}", file, e);
            "a UDF image with a sparable / virtual / metadata partition did not open"
        })?;
        let (spared, vat) = udf.map_detail();
        crate::println!("[fs] {}: maps {}, {} packet(s) spared, {} VAT entries", file, udf.maps(), spared, vat);
        if udf.maps() != want || udf.label().as_deref() != Some(label) {
            return Err("a UDF image went through the wrong partition maps");
        }
        if file == "UDFSPR.SPI" && spared != 1 {
            return Err("UDF: the sparing table of UDFSPR moves no packet");
        }
        if full {
            if let Err(e) = check_contents(&udf, &mut disk) {
                crate::println!("[fs] UDF ({}): {}", file, e);
                return Err(e);
            }
        } else if vat == 0 || !udf.list(&mut disk, "")?.is_empty() {
            return Err("UDF: a VAT disc's root does not read (empty)");
        }
        if probe(&mut disk)?.kind_name() != "UDF" {
            return Err("UDF: the probe does not take a sparable / VAT / metadata volume");
        }
    }
    done.push("UDF sparable/VAT/2.50");
    // one disk: ext2 as a primary partition at 1 MiB, then an extended
    // partition whose EBR chain holds two logical ones (exFAT, then ext2
    // again), mounted through the VFS as /fstest, /fstest-2 and /fstest-3
    let ext2_len = parts[0].0.len() / SECTOR_SIZE;
    let exfat_len = parts[1].0.len() / SECTOR_SIZE;
    let first = 2048usize;
    let ext_base = first + ext2_len;
    let logical1 = ext_base + 2048;
    let ebr2 = logical1 + exfat_len;
    let logical2 = ebr2 + 2048;
    let total = logical2 + ext2_len;
    let mut disk = RamDisk::new("mbr", total);
    let entry = |sector: &mut [u8; SECTOR_SIZE], i: usize, kind: u8, start: usize, len: usize| {
        let e = 0x1BE + i * 16;
        sector[e + 4] = kind;
        sector[e + 8..e + 12].copy_from_slice(&(start as u32).to_le_bytes());
        sector[e + 12..e + 16].copy_from_slice(&(len as u32).to_le_bytes());
        sector[510] = 0x55;
        sector[511] = 0xAA;
    };
    let mut mbr = [0u8; SECTOR_SIZE];
    entry(&mut mbr, 0, 0x83, first, ext2_len);
    entry(&mut mbr, 1, 0x0F, ext_base, total - ext_base);
    disk.write_sector(0, &mbr)?;
    // EBR 1: logical exFAT (from this EBR), next EBR (from the extended base)
    let mut ebr = [0u8; SECTOR_SIZE];
    entry(&mut ebr, 0, 0x07, logical1 - ext_base, exfat_len);
    entry(&mut ebr, 1, 0x05, ebr2 - ext_base, total - ebr2);
    disk.write_sector(ext_base as u64, &ebr)?;
    // EBR 2: logical ext2, end of the chain
    let mut ebr = [0u8; SECTOR_SIZE];
    entry(&mut ebr, 0, 0x83, logical2 - ebr2, ext2_len);
    disk.write_sector(ebr2 as u64, &ebr)?;
    for (base, bytes) in [(first, &parts[0].0), (logical1, &parts[1].0), (logical2, &parts[0].0)] {
        for (i, s) in bytes.chunks_exact(SECTOR_SIZE).enumerate() {
            if s.iter().any(|&b| b != 0) {
                disk.write_sector((base + i) as u64, s.try_into().unwrap())?;
            }
        }
    }
    drop(parts);
    let names = crate::vfs::mount_all("fstest", Box::new(disk), false)?;
    let mut inside = Vec::new();
    let r = (|| {
        if names.len() != 3
            || crate::vfs::kind_of("/fstest") != Some("ext2")
            || crate::vfs::kind_of("/fstest-2") != Some("exFAT")
            || crate::vfs::kind_of("/fstest-3") != Some("ext2")
        {
            return Err("the primary and two logical partitions were not mounted as /fstest (ext2), /fstest-2 (exFAT), /fstest-3 (ext2)");
        }
        if crate::vfs::read("/fstest/Dokumen/Catatan Harian.txt")? != b"Catatan dari Linux untuk Buitenzorg.\n" {
            return Err("/fstest (ext2) through the VFS is wrong");
        }
        // ext2 is written through the VFS too (since 2026-12-20)
        crate::vfs::write("/fstest/Dokumen/Dari VFS.txt", b"lewat VFS ke ext2")?;
        if crate::vfs::read("/fstest/Dokumen/Dari VFS.txt")? != b"lewat VFS ke ext2" {
            return Err("/fstest (ext2) write through the VFS read back wrong");
        }
        crate::vfs::remove("/fstest/Dokumen/Dari VFS.txt")?;
        if crate::vfs::read("/fstest-3/Dokumen/Sub Folder/dalam.txt")? != b"berkas di dalam folder bersarang\n" {
            return Err("/fstest-3 (the second logical partition) through the VFS is wrong");
        }
        crate::vfs::write("/fstest-2/Dari VFS.txt", b"lewat VFS")?;
        if crate::vfs::read("/fstest-2/Dari VFS.txt")? != b"lewat VFS" {
            return Err("/fstest-2 (exFAT) through the VFS is wrong");
        }
        // inside a file: FAT in place, the others by writing it anew
        for base in ["/fstest", "/fstest-2", "/ram", "/disk"] {
            if base.starts_with("/fs") || crate::vfs::kind_of(base).is_some_and(|k| k.starts_with("FAT")) {
                inside.push(crate::vfs::write_at_self_test(base).inspect_err(|e| crate::println!("[fs] {}: {}", base, e))?);
            }
        }
        Ok(())
    })();
    let gone = crate::vfs::unmount("fstest");
    r?;
    if !gone || crate::vfs::kind_of("/fstest-2").is_some() || crate::vfs::kind_of("/fstest-3").is_some() {
        return Err("unmounting the disk left a partition mounted");
    }
    Ok(alloc::format!(
        "{} read from images Linux's mkfs tools made (long and Unicode names, 150-entry folders, a 200000-byte file, a hole; an ext4 journal replayed in memory, NTFS LZNT1 compression, UDF); exFAT, ext2 and ext4 writes survive a remount without leaking (a journal needing recovery refuses them); NTFS writes files and folders of any size, splitting and merging the index, and refuses a dirty volume; a disk with a primary and two logical partitions (an EBR chain) mounts as /fstest + /fstest-2 + /fstest-3; {}",
        done.join(", "),
        inside.join(", ")
    ))
}
