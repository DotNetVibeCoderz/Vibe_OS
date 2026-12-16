//! UDF (ECMA-167 / OSTA UDF), read-only: DVDs and Blu-ray discs, and disks
//! formatted with UDF to be readable by Windows, macOS and Linux alike.
//!
//! The volume recognition sequence at byte 32768 (`BEA01`, `NSR02`/`NSR03`)
//! says it is UDF; the Anchor Volume Descriptor Pointer at block 256 (the
//! block size is whichever of 512 / 1024 / 2048 / 4096 puts a valid anchor
//! there) leads to the Volume Descriptor Sequence: the Partition Descriptor
//! (where the partition starts), the Logical Volume Descriptor (the label,
//! the type-1 partition map, the File Set Descriptor). The File Set names the
//! root's ICB; every file and folder is a File Entry or an Extended File
//! Entry whose allocation descriptors (short, long, or data embedded in the
//! entry) hold its bytes; a folder's bytes are File Identifier Descriptors.
//! Names are OSTA compressed Unicode (8-bit or 16-bit).
//!
//! Not read: metadata partitions (UDF 2.50+), virtual and sparable
//! partitions (CD-R/RW packet writing), extended allocation descriptors.
//! Nothing is written.

use alloc::{string::String, vec, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, le16, le32, le64, FileSystem};

const TAG_ANCHOR: u16 = 2;
const TAG_PARTITION: u16 = 5;
const TAG_LOGICAL_VOLUME: u16 = 6;
const TAG_TERMINATOR: u16 = 8;
const TAG_FILE_SET: u16 = 256;
const TAG_FILE_ID: u16 = 257;
const TAG_FILE_ENTRY: u16 = 261;
const TAG_EXT_FILE_ENTRY: u16 = 266;

pub struct Udf {
    start: u64,
    block: u64,
    /// The partition's first block (device-relative, in blocks).
    part_start: u64,
    part_len: u64,
    root: u64,
    label: String,
}

/// A file or folder's entry: its type, size, time and where its bytes are.
struct Node {
    dir: bool,
    size: u64,
    mtime: i64,
    /// (partition-relative block, bytes) runs; None in the block = not
    /// recorded (reads as zeros)
    runs: Vec<(Option<u64>, u64)>,
    /// the bytes themselves, when they are embedded in the entry
    embedded: Option<Vec<u8>>,
}

/// A descriptor tag: identifier, and whether its checksum holds.
fn tag(b: &[u8]) -> Option<u16> {
    if b.len() < 16 {
        return None;
    }
    let sum = b[..16].iter().enumerate().filter(|(i, _)| *i != 4).fold(0u8, |a, (_, &x)| a.wrapping_add(x));
    (sum == b[4]).then(|| le16(b, 0))
}

/// OSTA compressed Unicode: a compression id (8 = one byte per character,
/// 16 = big-endian UTF-16), then the characters.
fn dstring(b: &[u8]) -> String {
    match b.first() {
        Some(8) => b[1..].iter().map(|&c| c as char).collect(),
        Some(16) => {
            let units: Vec<u16> = b[1..].chunks_exact(2).map(|c| u16::from_be_bytes([c[0], c[1]])).collect();
            fs::utf16(&units)
        }
        _ => String::new(),
    }
}

/// A fixed-length dstring field: its last byte is the used length.
fn dstring_field(b: &[u8]) -> String {
    let used = *b.last().unwrap_or(&0) as usize;
    if used == 0 || used >= b.len() {
        return String::new();
    }
    dstring(&b[..used])
}

/// An ECMA-167 timestamp to seconds since 1970 (UTC, offset applied when
/// the stamp carries one).
fn timestamp(b: &[u8]) -> i64 {
    let tz = le16(b, 0);
    let year = le16(b, 2) as i64;
    let (month, day, hour, minute, second) = (b[4] as i64, b[5] as i64, b[6] as i64, b[7] as i64, b[8] as i64);
    if year < 1970 || !(1..=12).contains(&month) || !(1..=31).contains(&day) {
        return 0;
    }
    // days from civil (Howard Hinnant)
    let y = if month <= 2 { year - 1 } else { year };
    let era = y.div_euclid(400);
    let yoe = y - era * 400;
    let mp = (month + 9) % 12;
    let doy = (153 * mp + 2) / 5 + day - 1;
    let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    let days = era * 146_097 + doe - 719_468;
    let mut t = days * 86400 + hour * 3600 + minute * 60 + second;
    // type 1 = local time with an offset in minutes (12 bits, signed)
    if tz >> 12 == 1 {
        let mut off = (tz & 0x0FFF) as i64;
        if off & 0x800 != 0 {
            off -= 0x1000;
        }
        if off != -2047 {
            t -= off * 60;
        }
    }
    t
}

impl Udf {
    pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Result<Self, &'static str> {
        let start = start_lba * SECTOR_SIZE as u64;
        // the volume recognition sequence: 2048-byte descriptors from 32768
        let mut nsr = false;
        for i in 0..16u64 {
            let d = fs::read_bytes(dev, start + 32768 + i * 2048, 8)?;
            match &d[1..6] {
                b"NSR02" | b"NSR03" => nsr = true,
                b"BEA01" | b"CD001" | b"CDW02" | b"BOOT2" | b"TEA01" => {}
                _ => break,
            }
        }
        if !nsr {
            return Err("not UDF");
        }
        // the anchor at block 256 tells the block size
        let (block, anchor) = [512u64, 1024, 2048, 4096]
            .iter()
            .find_map(|&bs| {
                let a = fs::read_bytes(dev, start + 256 * bs, 512).ok()?;
                (tag(&a) == Some(TAG_ANCHOR) && le32(&a, 12) == 256).then_some((bs, a))
            })
            .ok_or("UDF: no anchor volume descriptor at block 256")?;
        let (vds_len, vds_loc) = (le32(&anchor, 16) as u64, le32(&anchor, 20) as u64);
        let mut part: Option<(u16, u64, u64)> = None;
        let mut lvd: Option<Vec<u8>> = None;
        for i in 0..(vds_len / block).min(64) {
            let d = fs::read_bytes(dev, start + (vds_loc + i) * block, block as usize)?;
            match tag(&d) {
                Some(TAG_PARTITION) if part.is_none() => part = Some((le16(&d, 22), le32(&d, 188) as u64, le32(&d, 192) as u64)),
                Some(TAG_LOGICAL_VOLUME) if lvd.is_none() => lvd = Some(d),
                Some(TAG_TERMINATOR) | None => break,
                _ => {}
            }
        }
        let (part_num, part_start, part_len) = part.ok_or("UDF: no partition descriptor")?;
        let lvd = lvd.ok_or("UDF: no logical volume descriptor")?;
        if le32(&lvd, 212) as u64 != block {
            return Err("UDF: the logical block size differs from the sector size");
        }
        // partition maps: only a type-1 map of that partition is read
        let maps = le32(&lvd, 268);
        let map = &lvd[440..];
        if maps == 0 || map[0] != 1 || le16(map, 4) != part_num {
            return Err("UDF: metadata / virtual / sparable partitions are not supported");
        }
        let label = dstring_field(&lvd[84..212]);
        // the File Set Descriptor (long_ad in the logical volume contents use)
        let fsd_block = le32(&lvd, 248 + 4) as u64;
        let mut udf = Udf { start, block, part_start, part_len, root: 0, label };
        let fsd = udf.read_block(dev, fsd_block)?;
        if tag(&fsd) != Some(TAG_FILE_SET) {
            return Err("UDF: no file set descriptor");
        }
        udf.root = le32(&fsd, 400 + 4) as u64;
        udf.node(dev, udf.root)?;
        Ok(udf)
    }

    /// One block of the partition.
    fn read_block(&self, dev: &mut dyn BlockDevice, b: u64) -> Result<Vec<u8>, &'static str> {
        if b >= self.part_len {
            return Err("UDF: block past the partition");
        }
        fs::read_bytes(dev, self.start + (self.part_start + b) * self.block, self.block as usize)
    }

    /// The (extended) file entry at partition block `b`.
    fn node(&self, dev: &mut dyn BlockDevice, b: u64) -> Result<Node, &'static str> {
        let e = self.read_block(dev, b)?;
        let (ea_at, mtime_at) = match tag(&e) {
            Some(TAG_FILE_ENTRY) => (168, 84),
            Some(TAG_EXT_FILE_ENTRY) => (208, 92),
            _ => return Err("UDF: not a file entry"),
        };
        let file_type = e[16 + 11];
        let ad_type = le16(&e, 16 + 18) & 7;
        let size = le64(&e, 56);
        let l_ea = le32(&e, ea_at) as usize;
        let l_ad = le32(&e, ea_at + 4) as usize;
        let ads_at = ea_at + 8 + l_ea;
        if ads_at + l_ad > e.len() {
            return Err("UDF: a file entry overflows its block");
        }
        let ads = &e[ads_at..ads_at + l_ad];
        let mut node = Node { dir: file_type == 4, size, mtime: timestamp(&e[mtime_at..mtime_at + 12]), runs: Vec::new(), embedded: None };
        match ad_type {
            3 => node.embedded = Some(ads.to_vec()),
            0 | 1 => self.collect_runs(dev, ads, ad_type, &mut node.runs, 0)?,
            _ => return Err("UDF: extended allocation descriptors are not supported"),
        }
        Ok(node)
    }

    /// Allocation descriptors (short: 8 bytes, long: 16) into runs; a
    /// descriptor of extent type 3 continues the list in another block.
    fn collect_runs(&self, dev: &mut dyn BlockDevice, ads: &[u8], ad_type: u16, out: &mut Vec<(Option<u64>, u64)>, depth: u32) -> Result<(), &'static str> {
        let width = if ad_type == 0 { 8 } else { 16 };
        let mut at = 0;
        while at + width <= ads.len() {
            let raw = le32(ads, at);
            let (len, kind) = ((raw & 0x3FFF_FFFF) as u64, raw >> 30);
            let pos = le32(ads, at + 4) as u64;
            if len == 0 {
                break;
            }
            match kind {
                0 => out.push((Some(pos), len)),
                1 | 2 => out.push((None, len)),
                _ => {
                    // an Allocation Extent Descriptor: 24-byte header, then more
                    if depth > 64 {
                        return Err("UDF: allocation descriptor chain too long");
                    }
                    let next = self.read_block(dev, pos)?;
                    let used = (le32(&next, 20) as usize).min(next.len().saturating_sub(24));
                    return self.collect_runs(dev, &next[24..24 + used], ad_type, out, depth + 1);
                }
            }
            at += width;
        }
        Ok(())
    }

    /// Bytes `offset .. offset + len` of a node.
    fn bytes(&self, dev: &mut dyn BlockDevice, n: &Node, offset: u64, len: u64) -> Result<Vec<u8>, &'static str> {
        let end = (offset + len).min(n.size);
        if offset >= end {
            return Ok(Vec::new());
        }
        if let Some(e) = &n.embedded {
            let e_end = (end as usize).min(e.len());
            let mut out = e.get(offset as usize..e_end).map(|s| s.to_vec()).unwrap_or_default();
            out.resize((end - offset) as usize, 0);
            return Ok(out);
        }
        let mut out = vec![0u8; (end - offset) as usize];
        let mut file_pos = 0u64;
        for (block, run_len) in &n.runs {
            let (a, b) = (file_pos.max(offset), (file_pos + run_len).min(end));
            if a < b {
                if let Some(first) = block {
                    if *first + run_len.div_ceil(self.block) > self.part_len {
                        return Err("UDF: an extent runs past the partition");
                    }
                    let dev_pos = self.start + (self.part_start + first) * self.block + (a - file_pos);
                    let data = fs::read_bytes(dev, dev_pos, (b - a) as usize)?;
                    out[(a - offset) as usize..(b - offset) as usize].copy_from_slice(&data);
                }
            }
            file_pos += run_len;
            if file_pos >= end {
                break;
            }
        }
        Ok(out)
    }

    /// (name, ICB block, is folder) of the entries of a folder node.
    fn entries(&self, dev: &mut dyn BlockDevice, n: &Node) -> Result<Vec<(String, u64)>, &'static str> {
        if n.size > 64 << 20 {
            return Err("UDF: folder too large");
        }
        let data = self.bytes(dev, n, 0, n.size)?;
        let mut out = Vec::new();
        let mut at = 0usize;
        while at + 38 <= data.len() {
            let d = &data[at..];
            if le16(d, 0) != TAG_FILE_ID {
                break;
            }
            let characteristics = d[18];
            let l_fi = d[19] as usize;
            let icb = le32(d, 20 + 4) as u64;
            let l_iu = le16(d, 36) as usize;
            let name_at = 38 + l_iu;
            if name_at + l_fi > d.len() {
                break;
            }
            // bit 2 deleted, bit 3 the parent's entry
            if characteristics & 0x0C == 0 && l_fi > 0 {
                out.push((dstring(&d[name_at..name_at + l_fi]), icb));
            }
            at += (name_at + l_fi + 3) & !3;
        }
        Ok(out)
    }

    fn walk(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Node, &'static str> {
        let mut node = self.node(dev, self.root)?;
        for c in fs::components(path) {
            if !node.dir {
                return Err("not found");
            }
            let list = self.entries(dev, &node)?;
            let icb = list.iter().find(|(name, _)| fs::same_name(name, c)).map(|e| e.1).ok_or("not found")?;
            node = self.node(dev, icb)?;
        }
        Ok(node)
    }
}

impl FileSystem for Udf {
    fn kind_name(&self) -> &'static str {
        "UDF"
    }
    fn label(&self) -> Option<String> {
        Some(self.label.clone()).filter(|l| !l.is_empty())
    }

    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let node = self.walk(dev, path)?;
        if !node.dir {
            return Err("not a folder");
        }
        let mut out = Vec::new();
        for (name, icb) in self.entries(dev, &node)? {
            let Ok(n) = self.node(dev, icb) else { continue };
            let (date, time) = fs::fat_stamp(n.mtime);
            out.push(DirEntry { name, is_dir: n.dir, size: if n.dir { 0 } else { n.size }, cluster: 0, date, time });
        }
        Ok(out)
    }

    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        let parts = fs::components(path);
        let Some(last) = parts.last() else { return Ok(fs::root_entry()) };
        let n = self.walk(dev, path)?;
        let (date, time) = fs::fat_stamp(n.mtime);
        Ok(DirEntry { name: String::from(*last), is_dir: n.dir, size: if n.dir { 0 } else { n.size }, cluster: 0, date, time })
    }

    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let n = self.walk(dev, path).map_err(|_| "file not found")?;
        if n.dir {
            return Err("that is a folder");
        }
        self.bytes(dev, &n, offset, len as u64)
    }
}
