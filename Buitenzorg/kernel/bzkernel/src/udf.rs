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
//! Every address is (partition reference, block): the reference is an index
//! into the Logical Volume's partition maps, and each map turns its blocks
//! into device blocks:
//!
//! * type 1 (physical): the Partition Descriptor's start + the block;
//! * sparable (CD-RW, DVD-RW): as physical, except packets the sparing
//!   table moved elsewhere after a defect;
//! * virtual (CD-R, BD-R written once: the VAT): the Virtual Allocation
//!   Table -- a file at the end of the written area -- gives each virtual
//!   block a block of the physical partition;
//! * metadata (UDF 2.50 / 2.60): the Metadata File (or its Mirror) is a
//!   file of the physical (or virtual) partition whose bytes *are* the
//!   metadata partition: its allocation descriptors map the blocks.
//!
//! A short allocation descriptor refers to the partition of the entry it is
//! in; a long one names its partition. Not read: extended allocation
//! descriptors, a volume spanning several partitions of different discs.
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

/// An address: (partition reference = map index, block in that partition).
type Addr = (u16, u64);

/// One partition map of the Logical Volume.
enum Map {
    /// The Partition Descriptor's extent: first device block, length.
    Physical { start: u64, len: u64 },
    /// As physical, but packets of `packet` blocks listed in the sparing
    /// table (partition block of the packet -> device block) moved.
    Sparable { start: u64, len: u64, packet: u64, spared: Vec<(u64, u64)> },
    /// The VAT: virtual block -> block of map `phys`.
    Virtual { phys: u16, vat: Vec<u32> },
    /// The Metadata File's extents in blocks: (address or not recorded, count).
    Metadata { runs: Vec<(Option<Addr>, u64)> },
}

pub struct Udf {
    start: u64,
    block: u64,
    maps: Vec<Map>,
    root: Addr,
    label: String,
}

/// A file or folder's entry: its type, size, time and where its bytes are.
struct Node {
    dir: bool,
    size: u64,
    mtime: i64,
    file_type: u8,
    /// (address, bytes) runs; None = not recorded (reads as zeros)
    runs: Vec<(Option<Addr>, u64)>,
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
        let mut parts: Vec<(u16, u64, u64)> = Vec::new();
        let mut lvd: Option<Vec<u8>> = None;
        for i in 0..(vds_len / block).min(64) {
            let d = fs::read_bytes(dev, start + (vds_loc + i) * block, block as usize)?;
            match tag(&d) {
                Some(TAG_PARTITION) => {
                    let num = le16(&d, 22);
                    if !parts.iter().any(|p| p.0 == num) {
                        parts.push((num, le32(&d, 188) as u64, le32(&d, 192) as u64));
                    }
                }
                Some(TAG_LOGICAL_VOLUME) if lvd.is_none() => lvd = Some(d),
                Some(TAG_TERMINATOR) | None => break,
                _ => {}
            }
        }
        if parts.is_empty() {
            return Err("UDF: no partition descriptor");
        }
        let lvd = lvd.ok_or("UDF: no logical volume descriptor")?;
        if le32(&lvd, 212) as u64 != block {
            return Err("UDF: the logical block size differs from the sector size");
        }
        let label = dstring_field(&lvd[84..212]);
        let mut udf = Udf { start, block, maps: Vec::new(), root: (0, 0), label };

        // the partition maps; virtual and metadata ones are filled in once
        // the physical ones exist
        enum Later {
            Vat(u16),
            Meta(u16, u64, u64),
        }
        let (table_len, count) = (le32(&lvd, 264) as usize, le32(&lvd, 268) as usize);
        let table = lvd.get(440..440 + table_len).ok_or("UDF: partition map table overflows its descriptor")?;
        let mut later: Vec<(usize, Later)> = Vec::new();
        let pd = |num: u16| parts.iter().find(|p| p.0 == num).map(|p| (p.1, p.2)).ok_or("UDF: a partition map names a partition with no descriptor");
        let mut at = 0usize;
        for i in 0..count.min(8) {
            let m = table.get(at..).filter(|m| m.len() >= 2).ok_or("UDF: partition map table too short")?;
            let (kind, len) = (m[0], m[1] as usize);
            if len < 6 || m.len() < len {
                return Err("UDF: bad partition map");
            }
            match kind {
                1 => {
                    let (s0, l0) = pd(le16(m, 4))?;
                    udf.maps.push(Map::Physical { start: s0, len: l0 });
                }
                2 if len >= 64 => {
                    let ident = &m[5..28];
                    let num = le16(m, 38);
                    if ident.starts_with(b"*UDF Sparable Partition") {
                        let (s0, l0) = pd(num)?;
                        let packet = (le16(m, 40) as u64).max(1);
                        let spared = Self::sparing_table(dev, start, block, m)?;
                        udf.maps.push(Map::Sparable { start: s0, len: l0, packet, spared });
                    } else if ident.starts_with(b"*UDF Virtual Partition") {
                        udf.maps.push(Map::Virtual { phys: 0, vat: Vec::new() });
                        later.push((i, Later::Vat(num)));
                    } else if ident.starts_with(b"*UDF Metadata Partition") {
                        udf.maps.push(Map::Metadata { runs: Vec::new() });
                        later.push((i, Later::Meta(num, le32(m, 40) as u64, le32(m, 44) as u64)));
                    } else {
                        return Err("UDF: unknown partition map");
                    }
                }
                _ => return Err("UDF: unknown partition map type"),
            }
            at += len;
        }
        if udf.maps.is_empty() {
            return Err("UDF: no partition map");
        }
        // the map of a partition number that a virtual / metadata map sits on
        let base = |udf: &Udf, num: u16| -> Result<u16, &'static str> {
            let (s0, _) = pd(num)?;
            udf.maps
                .iter()
                .position(|m| matches!(m, Map::Physical { start, .. } | Map::Sparable { start, .. } if *start == s0))
                .map(|i| i as u16)
                .ok_or("UDF: a virtual / metadata partition with no physical map under it")
        };
        for (i, what) in &later {
            if let Later::Vat(num) = what {
                let phys = base(&udf, *num)?;
                let vat = udf.load_vat(dev, phys)?;
                udf.maps[*i] = Map::Virtual { phys, vat };
            }
        }
        for (i, what) in &later {
            if let Later::Meta(num, file, mirror) = what {
                // on a VAT disc the metadata file is in the virtual partition
                let under = udf.maps.iter().position(|m| matches!(m, Map::Virtual { .. })).map(|v| v as u16);
                let under = match under {
                    Some(v) => v,
                    None => base(&udf, *num)?,
                };
                let mut runs = None;
                for (loc, want) in [(*file, 250u8), (*mirror, 251u8)] {
                    if let Ok(n) = udf.node(dev, (under, loc)) {
                        if n.file_type == want && n.embedded.is_none() {
                            runs = Some(n.runs.iter().map(|(a, bytes)| (*a, bytes.div_ceil(block))).collect());
                            break;
                        }
                    }
                }
                udf.maps[*i] = Map::Metadata { runs: runs.ok_or("UDF: neither the metadata file nor its mirror reads")? };
            }
        }

        // the File Set Descriptor (long_ad in the logical volume contents use)
        let fsd_at = (le16(&lvd, 248 + 8), le32(&lvd, 248 + 4) as u64);
        let fsd = udf.read_block(dev, fsd_at)?;
        if tag(&fsd) != Some(TAG_FILE_SET) {
            return Err("UDF: no file set descriptor");
        }
        udf.root = (le16(&fsd, 400 + 8), le32(&fsd, 400 + 4) as u64);
        udf.node(dev, udf.root)?;
        Ok(udf)
    }

    /// The first sparing table of a sparable map that reads: packets moved,
    /// as (partition block of the packet, device block of its new place).
    fn sparing_table(dev: &mut dyn BlockDevice, start: u64, block: u64, m: &[u8]) -> Result<Vec<(u64, u64)>, &'static str> {
        let (tables, size) = (m[42] as usize, (le32(m, 44) as usize).clamp(64, 1 << 20));
        for k in 0..tables.min(4) {
            let loc = le32(m, 48 + 4 * k) as u64;
            let Ok(t) = fs::read_bytes(dev, start + loc * block, size.div_ceil(block as usize) * block as usize) else { continue };
            if !t[16..].starts_with(b"\0*UDF Sparing Table") && !t[17..].starts_with(b"*UDF Sparing Table") {
                continue;
            }
            let n = le16(&t, 48) as usize;
            let mut out = Vec::new();
            for e in 0..n {
                let at = 56 + 8 * e;
                if at + 8 > t.len() {
                    break;
                }
                let (orig, mapped) = (le32(&t, at), le32(&t, at + 4));
                if orig < 0xFFFF_FFF0 {
                    out.push((orig as u64, mapped as u64));
                }
            }
            return Ok(out);
        }
        Err("UDF: no sparing table reads")
    }

    /// The Virtual Allocation Table: a file entry (file type 248, UDF 2.00+)
    /// in the last written block of the disc, its bytes a header then one
    /// u32 per virtual block. (UDF 1.50's VAT -- file type 0 with an
    /// identifier at its end -- is read too.)
    fn load_vat(&self, dev: &mut dyn BlockDevice, phys: u16) -> Result<Vec<u32>, &'static str> {
        let (Map::Physical { start: pstart, .. } | Map::Sparable { start: pstart, .. }) = self.maps[phys as usize] else {
            return Err("UDF: VAT on a non-physical map");
        };
        let total = (dev.sector_count() * SECTOR_SIZE as u64).saturating_sub(self.start) / self.block;
        for back in 1..=32u64 {
            let Some(last) = total.checked_sub(back) else { break };
            if last < pstart {
                break;
            }
            let Ok(n) = self.node(dev, (phys, last - pstart)) else { continue };
            if n.dir || n.size > 64 << 20 {
                continue;
            }
            let data = self.bytes(dev, &n, 0, n.size)?;
            let entries: &[u8] = if n.file_type == 248 {
                let header = le16(&data, 0) as usize;
                data.get(header..).ok_or("UDF: VAT shorter than its header")?
            } else if n.file_type == 0 && data.len() >= 36 && data[data.len() - 36 + 1..].starts_with(b"*UDF Virtual Alloc Tbl") {
                &data[..data.len() - 36]
            } else {
                continue;
            };
            return Ok(entries.chunks_exact(4).map(|c| u32::from_le_bytes([c[0], c[1], c[2], c[3]])).collect());
        }
        Err("UDF: no VAT at the end of the disc")
    }

    /// The device block of an address.
    fn device_block(&self, (part, b): Addr, depth: u32) -> Result<u64, &'static str> {
        if depth > 4 {
            return Err("UDF: partition maps refer to each other");
        }
        match self.maps.get(part as usize).ok_or("UDF: an address names no partition map")? {
            Map::Physical { start, len } => (b < *len).then_some(start + b).ok_or("UDF: block past the partition"),
            Map::Sparable { start, len, packet, spared } => {
                if b >= *len {
                    return Err("UDF: block past the partition");
                }
                let (first, off) = (b - b % packet, b % packet);
                Ok(spared.iter().find(|s| s.0 == first).map(|s| s.1 + off).unwrap_or(start + b))
            }
            Map::Virtual { phys, vat } => match vat.get(b as usize) {
                Some(&p) if p != 0xFFFF_FFFF => self.device_block((*phys, p as u64), depth + 1),
                _ => Err("UDF: a virtual block the VAT does not map"),
            },
            Map::Metadata { runs } => {
                let mut first = 0u64;
                for (a, count) in runs {
                    if b < first + count {
                        let (p, at) = a.ok_or("UDF: a metadata block that is not recorded")?;
                        return self.device_block((p, at + (b - first)), depth + 1);
                    }
                    first += count;
                }
                Err("UDF: block past the metadata partition")
            }
        }
    }

    /// One block at an address.
    fn read_block(&self, dev: &mut dyn BlockDevice, at: Addr) -> Result<Vec<u8>, &'static str> {
        let d = self.device_block(at, 0)?;
        fs::read_bytes(dev, self.start + d * self.block, self.block as usize)
    }

    /// The (extended) file entry at an address.
    fn node(&self, dev: &mut dyn BlockDevice, at: Addr) -> Result<Node, &'static str> {
        let e = self.read_block(dev, at)?;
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
        let mut node = Node { dir: file_type == 4, size, mtime: timestamp(&e[mtime_at..mtime_at + 12]), file_type, runs: Vec::new(), embedded: None };
        match ad_type {
            3 => node.embedded = Some(ads.to_vec()),
            0 | 1 => self.collect_runs(dev, ads, ad_type, at.0, &mut node.runs, 0)?,
            _ => return Err("UDF: extended allocation descriptors are not supported"),
        }
        Ok(node)
    }

    /// Allocation descriptors (short: 8 bytes, in partition `part` of their
    /// entry; long: 16, naming their partition) into runs; a descriptor of
    /// extent type 3 continues the list in another block.
    fn collect_runs(&self, dev: &mut dyn BlockDevice, ads: &[u8], ad_type: u16, part: u16, out: &mut Vec<(Option<Addr>, u64)>, depth: u32) -> Result<(), &'static str> {
        let width = if ad_type == 0 { 8 } else { 16 };
        let mut at = 0;
        while at + width <= ads.len() {
            let raw = le32(ads, at);
            let (len, kind) = ((raw & 0x3FFF_FFFF) as u64, raw >> 30);
            let pos = le32(ads, at + 4) as u64;
            let p = if ad_type == 0 { part } else { le16(ads, at + 8) };
            if len == 0 {
                break;
            }
            match kind {
                0 => out.push((Some((p, pos)), len)),
                1 | 2 => out.push((None, len)),
                _ => {
                    // an Allocation Extent Descriptor: 24-byte header, then more
                    if depth > 64 {
                        return Err("UDF: allocation descriptor chain too long");
                    }
                    let next = self.read_block(dev, (p, pos))?;
                    let used = (le32(&next, 20) as usize).min(next.len().saturating_sub(24));
                    return self.collect_runs(dev, &next[24..24 + used], ad_type, p, out, depth + 1);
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
        let bs = self.block;
        for (addr, run_len) in &n.runs {
            let (a, b) = (file_pos.max(offset), (file_pos + run_len).min(end));
            if a < b {
                if let Some((part, first)) = *addr {
                    // block by block through the map, one read per stretch
                    // that is contiguous on the device
                    let mut pos = a;
                    while pos < b {
                        let rel = pos - file_pos;
                        let (k, in_off) = (rel / bs, rel % bs);
                        let d0 = self.device_block((part, first + k), 0)?;
                        let mut n_blocks = 1u64;
                        while n_blocks < 2048
                            && pos + n_blocks * bs - in_off < b
                            && self.device_block((part, first + k + n_blocks), 0)? == d0 + n_blocks
                        {
                            n_blocks += 1;
                        }
                        let take = (b - pos).min(n_blocks * bs - in_off);
                        let data = fs::read_bytes(dev, self.start + d0 * bs + in_off, take as usize)?;
                        out[(pos - offset) as usize..(pos - offset + take) as usize].copy_from_slice(&data);
                        pos += take;
                    }
                }
            }
            file_pos += run_len;
            if file_pos >= end {
                break;
            }
        }
        Ok(out)
    }

    /// (name, entry address) of the entries of a folder node.
    fn entries(&self, dev: &mut dyn BlockDevice, n: &Node) -> Result<Vec<(String, Addr)>, &'static str> {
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
            let icb = (le16(d, 20 + 8), le32(d, 20 + 4) as u64);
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

impl Udf {
    /// The partition maps, e.g. "physical+virtual" (the self-test checks
    /// each image really went through the map it was made for).
    pub fn maps(&self) -> String {
        let names: Vec<&str> = self
            .maps
            .iter()
            .map(|m| match m {
                Map::Physical { .. } => "physical",
                Map::Sparable { .. } => "sparable",
                Map::Virtual { .. } => "virtual",
                Map::Metadata { .. } => "metadata",
            })
            .collect();
        names.join("+")
    }

    /// Packets the sparing table moves, VAT entries (self-test detail).
    pub fn map_detail(&self) -> (usize, usize) {
        let mut d = (0, 0);
        for m in &self.maps {
            match m {
                Map::Sparable { spared, .. } => d.0 += spared.len(),
                Map::Virtual { vat, .. } => d.1 += vat.len(),
                _ => {}
            }
        }
        d
    }
}

impl FileSystem for Udf {
    fn kind_name(&self) -> &'static str {
        // (`maps()` says which partition maps the volume has)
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
