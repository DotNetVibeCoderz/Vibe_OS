//! exFAT, read and write: SDXC cards and large USB sticks come formatted
//! with it. After the specification Microsoft published in 2019.
//!
//! Layout: boot sector ("EXFAT   "), FAT (u32 per cluster; ignored for a
//! stream with NoFatChain = contiguous clusters), allocation bitmap (the
//! real record of free clusters, a 0x81 entry in the root), up-case table
//! (0x82, names are compared and hashed upper-cased), cluster heap.
//! A file is an entry set: 0x85 File (attributes, times, set checksum),
//! 0xC0 Stream extension (name length + hash, valid / data length, first
//! cluster) and one 0xC1 File name entry per 15 UTF-16 units.
//!
//! What this driver writes: files and folders always with a FAT chain
//! (NoFatChain off -- a contiguous stream it extends is converted first),
//! timestamps in local time without a UTC offset, the bitmap and the FAT
//! bit by bit. Order of a write: data, FAT, bitmap, then the entry set, and
//! the old clusters are freed last -- a crash can leak clusters but never
//! leaves an entry pointing at unwritten data. No TexFAT, no journal.

use alloc::{string::String, vec, vec::Vec};
use spin::Mutex;

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, le16, le32, le64, FileSystem};

const END: u32 = 0xFFFF_FFFF;
const ATTR_DIR: u16 = 0x10;
const ATTR_ARCHIVE: u16 = 0x20;
const FLAG_ALLOC: u8 = 1;
const FLAG_NOCHAIN: u8 = 2;

pub struct ExFat {
    start: u64, // byte offset of the volume
    fat_off: u64,
    heap_off: u64,
    cluster_shift: u32,
    cluster_count: u32,
    root: u32,
    upcase: Vec<u16>,
    label: Option<String>,
    /// The allocation bitmap in memory + where it lives.
    bitmap: Mutex<Bitmap>,
    /// One FAT sector (byte offset of the sector, bytes).
    fat_cache: Mutex<(u64, [u8; SECTOR_SIZE])>,
}

struct Bitmap {
    bits: Vec<u8>,
    clusters: Vec<u32>,
    hint: u32,
}

/// Where a directory's entries live.
#[derive(Clone, Copy, Debug)]
struct Loc {
    first: u32,
    /// bytes, for a contiguous (NoFatChain) stream; 0 = follow the FAT
    len: u64,
    nochain: bool,
}

/// One entry set as read from a directory.
#[derive(Clone, Debug)]
struct Item {
    name: String,
    attrs: u16,
    created: u32,
    modified: u32,
    flags: u8,
    first: u32,
    valid: u64,
    size: u64,
    /// index of the 0x85 entry in the directory and how many entries
    index: usize,
    count: usize,
}

impl Item {
    fn is_dir(&self) -> bool {
        self.attrs & ATTR_DIR != 0
    }
    fn loc(&self) -> Loc {
        Loc { first: self.first, len: if self.flags & FLAG_NOCHAIN != 0 { self.size } else { 0 }, nochain: self.flags & FLAG_NOCHAIN != 0 }
    }
    fn entry(&self) -> DirEntry {
        DirEntry {
            name: self.name.clone(),
            is_dir: self.is_dir(),
            size: if self.is_dir() { 0 } else { self.size },
            cluster: self.first,
            date: (self.modified >> 16) as u16,
            time: self.modified as u16,
        }
    }
}

/// A directory read whole: its bytes, the clusters they came from and the
/// entry sets in it.
struct Dir {
    loc: Loc,
    bytes: Vec<u8>,
    clusters: Vec<u32>,
    items: Vec<Item>,
}

fn set_checksum(set: &[u8]) -> u16 {
    let mut sum: u16 = 0;
    for (i, &b) in set.iter().enumerate() {
        if i == 2 || i == 3 {
            continue;
        }
        sum = (sum << 15 | sum >> 1).wrapping_add(b as u16);
    }
    sum
}

fn now_stamp() -> u32 {
    let (time, date) = crate::fat::fat_timestamp();
    (date as u32) << 16 | time as u32
}

impl ExFat {
    pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Result<Self, &'static str> {
        let start = start_lba * SECTOR_SIZE as u64;
        let b = fs::read_bytes(dev, start, 512)?;
        if &b[3..11] != b"EXFAT   " || b[510] != 0x55 || b[511] != 0xAA {
            return Err("not exFAT");
        }
        let bps_shift = b[108] as u32;
        let spc_shift = b[109] as u32;
        if !(9..=12).contains(&bps_shift) || bps_shift + spc_shift > 25 {
            return Err("exFAT: bad sector/cluster size");
        }
        let fat_off = start + ((le32(&b, 80) as u64) << bps_shift);
        let heap_off = start + ((le32(&b, 88) as u64) << bps_shift);
        let cluster_count = le32(&b, 92);
        let root = le32(&b, 96);
        if b[110] != 1 && b[110] != 2 {
            return Err("exFAT: bad FAT count");
        }
        let mut v = ExFat {
            start,
            fat_off,
            heap_off,
            cluster_shift: bps_shift + spc_shift,
            cluster_count,
            root,
            upcase: Vec::new(),
            label: None,
            bitmap: Mutex::new(Bitmap { bits: Vec::new(), clusters: Vec::new(), hint: 2 }),
            fat_cache: Mutex::new((u64::MAX, [0; SECTOR_SIZE])),
        };
        if root < 2 || root >= cluster_count + 2 {
            return Err("exFAT: bad root cluster");
        }
        // root: bitmap, up-case table, label
        let rootdir = v.read_dir_raw(dev, Loc { first: root, len: 0, nochain: false })?;
        let (mut bm, mut up) = (None, None);
        for e in rootdir.0.chunks_exact(32) {
            match e[0] {
                0 => break,
                0x81 if bm.is_none() => bm = Some((le32(e, 20), le64(e, 24))),
                0x82 => up = Some((le32(e, 20), le64(e, 24))),
                0x83 => {
                    let n = (e[1] as usize).min(11);
                    let units: Vec<u16> = (0..n).map(|i| le16(e, 2 + i * 2)).collect();
                    v.label = Some(fs::utf16(&units));
                }
                _ => {}
            }
        }
        let (bm_first, bm_len) = bm.ok_or("exFAT: no allocation bitmap")?;
        let (up_first, up_len) = up.ok_or("exFAT: no up-case table")?;
        // the up-case table, decompressed (0xFFFF n = n identity entries)
        let raw = v.read_stream(dev, Loc { first: up_first, len: 0, nochain: false }, up_len.min(1 << 20))?;
        let mut table: Vec<u16> = Vec::with_capacity(65536);
        let mut i = 0;
        while i + 1 < raw.len() && table.len() < 65536 {
            let u = le16(&raw, i);
            i += 2;
            if u == 0xFFFF && i + 1 < raw.len() {
                let n = le16(&raw, i) as usize;
                i += 2;
                for _ in 0..n {
                    if table.len() >= 65536 {
                        break;
                    }
                    let k = table.len() as u16;
                    table.push(k);
                }
            } else {
                table.push(u);
            }
        }
        while table.len() < 65536 {
            let k = table.len() as u16;
            table.push(k);
        }
        v.upcase = table;
        let need = (cluster_count as u64).div_ceil(8);
        if bm_len < need {
            return Err("exFAT: allocation bitmap too short");
        }
        let clusters = v.chain(dev, Loc { first: bm_first, len: 0, nochain: false })?;
        let bits = v.read_stream(dev, Loc { first: bm_first, len: 0, nochain: false }, need)?;
        *v.bitmap.lock() = Bitmap { bits, clusters, hint: 2 };
        Ok(v)
    }

    fn cluster_bytes(&self) -> u64 {
        1u64 << self.cluster_shift
    }

    fn cluster_off(&self, c: u32) -> u64 {
        self.heap_off + ((c as u64 - 2) << self.cluster_shift)
    }

    fn valid(&self, c: u32) -> bool {
        c >= 2 && c < self.cluster_count + 2
    }

    // --- FAT --------------------------------------------------------------

    fn fat_get(&self, dev: &mut dyn BlockDevice, c: u32) -> Result<u32, &'static str> {
        let at = self.fat_off + c as u64 * 4;
        let sec = at & !(SECTOR_SIZE as u64 - 1);
        let mut cache = self.fat_cache.lock();
        if cache.0 != sec {
            let mut buf = [0u8; SECTOR_SIZE];
            dev.read_sector(sec / SECTOR_SIZE as u64, &mut buf)?;
            *cache = (sec, buf);
        }
        Ok(le32(&cache.1, (at - sec) as usize))
    }

    fn fat_set(&self, dev: &mut dyn BlockDevice, c: u32, v: u32) -> Result<(), &'static str> {
        self.fat_cache.lock().0 = u64::MAX;
        fs::write_bytes(dev, self.fat_off + c as u64 * 4, &v.to_le_bytes())
    }

    /// The clusters of a stream, in order.
    fn chain(&self, dev: &mut dyn BlockDevice, loc: Loc) -> Result<Vec<u32>, &'static str> {
        let mut out = Vec::new();
        if loc.first == 0 {
            return Ok(out);
        }
        if !self.valid(loc.first) {
            return Err("exFAT: bad cluster number");
        }
        if loc.nochain {
            let n = loc.len.div_ceil(self.cluster_bytes()).max(1);
            if loc.first as u64 + n > self.cluster_count as u64 + 2 {
                return Err("exFAT: stream runs past the volume");
            }
            return Ok((0..n as u32).map(|i| loc.first + i).collect());
        }
        let mut c = loc.first;
        loop {
            out.push(c);
            if out.len() as u64 > self.cluster_count as u64 {
                return Err("exFAT: cluster chain loops");
            }
            let n = self.fat_get(dev, c)?;
            if n == END || n >= 0xFFFF_FFF7 {
                break;
            }
            if !self.valid(n) {
                return Err("exFAT: bad cluster in chain");
            }
            c = n;
        }
        Ok(out)
    }

    /// `len` bytes of a stream (clusters read run by run).
    fn read_stream(&self, dev: &mut dyn BlockDevice, loc: Loc, len: u64) -> Result<Vec<u8>, &'static str> {
        let clusters = self.chain(dev, loc)?;
        self.read_clusters(dev, &clusters, 0, len)
    }

    /// `len` bytes from byte `offset` of the stream made of `clusters`.
    fn read_clusters(&self, dev: &mut dyn BlockDevice, clusters: &[u32], offset: u64, len: u64) -> Result<Vec<u8>, &'static str> {
        let cb = self.cluster_bytes();
        let mut out = Vec::with_capacity(len as usize);
        let mut pos = offset;
        let end = offset + len;
        while pos < end {
            let k = (pos / cb) as usize;
            let Some(&c) = clusters.get(k) else { return Err("exFAT: stream shorter than its length") };
            // extend over consecutive clusters
            let mut run = 1usize;
            while k + run < clusters.len() && clusters[k + run] == c + run as u32 && (run as u64) < 64 {
                run += 1;
            }
            let within = pos % cb;
            let n = (run as u64 * cb - within).min(end - pos);
            out.extend_from_slice(&fs::read_bytes(dev, self.cluster_off(c) + within, n as usize)?);
            pos += n;
        }
        Ok(out)
    }

    /// Write `data` at byte `offset` of the stream made of `clusters`.
    fn write_clusters(&self, dev: &mut dyn BlockDevice, clusters: &[u32], offset: u64, data: &[u8]) -> Result<(), &'static str> {
        let cb = self.cluster_bytes();
        let mut pos = 0usize;
        while pos < data.len() {
            let at = offset + pos as u64;
            let c = *clusters.get((at / cb) as usize).ok_or("exFAT: write past the stream")?;
            let within = at % cb;
            let n = ((cb - within) as usize).min(data.len() - pos);
            fs::write_bytes(dev, self.cluster_off(c) + within, &data[pos..pos + n])?;
            pos += n;
        }
        Ok(())
    }

    // --- allocation bitmap --------------------------------------------------

    fn bitmap_write_byte(&self, dev: &mut dyn BlockDevice, bm: &Bitmap, byte: usize) -> Result<(), &'static str> {
        let cb = self.cluster_bytes() as usize;
        let c = *bm.clusters.get(byte / cb).ok_or("exFAT: bitmap shorter than the volume")?;
        fs::write_bytes(dev, self.cluster_off(c) + (byte % cb) as u64, &bm.bits[byte..byte + 1])
    }

    /// Mark `n` free clusters used and return them (lowest first after the
    /// hint, so a file written in one go is contiguous when it can be).
    fn allocate(&self, dev: &mut dyn BlockDevice, n: usize) -> Result<Vec<u32>, &'static str> {
        let mut bm = self.bitmap.lock();
        let total = self.cluster_count;
        let mut out = Vec::with_capacity(n);
        let start = if bm.hint >= 2 && bm.hint < total + 2 { bm.hint } else { 2 };
        let mut c = start;
        let mut scanned = 0u32;
        while out.len() < n && scanned < total {
            let i = (c - 2) as usize;
            if bm.bits[i / 8] & (1 << (i % 8)) == 0 {
                out.push(c);
            }
            c += 1;
            if c >= total + 2 {
                c = 2;
            }
            scanned += 1;
        }
        if out.len() < n {
            return Err("disk full");
        }
        let mut touched = Vec::new();
        for &c in &out {
            let i = (c - 2) as usize;
            bm.bits[i / 8] |= 1 << (i % 8);
            if touched.last() != Some(&(i / 8)) {
                touched.push(i / 8);
            }
        }
        bm.hint = c;
        for b in touched {
            self.bitmap_write_byte(dev, &bm, b)?;
        }
        Ok(out)
    }

    fn release(&self, dev: &mut dyn BlockDevice, clusters: &[u32]) -> Result<(), &'static str> {
        let mut bm = self.bitmap.lock();
        let mut touched = Vec::new();
        for &c in clusters {
            if !self.valid(c) {
                continue;
            }
            let i = (c - 2) as usize;
            bm.bits[i / 8] &= !(1 << (i % 8));
            if !touched.contains(&(i / 8)) {
                touched.push(i / 8);
            }
        }
        for b in touched {
            self.bitmap_write_byte(dev, &bm, b)?;
        }
        Ok(())
    }

    /// Write the FAT chain for `clusters` (each to the next, the last END).
    fn link(&self, dev: &mut dyn BlockDevice, clusters: &[u32]) -> Result<(), &'static str> {
        for (i, &c) in clusters.iter().enumerate() {
            self.fat_set(dev, c, clusters.get(i + 1).copied().unwrap_or(END))?;
        }
        Ok(())
    }

    // --- directories ----------------------------------------------------------

    fn read_dir_raw(&self, dev: &mut dyn BlockDevice, loc: Loc) -> Result<(Vec<u8>, Vec<u32>), &'static str> {
        let clusters = self.chain(dev, loc)?;
        if clusters.len() > 65536 {
            return Err("exFAT: directory too large");
        }
        let len = clusters.len() as u64 * self.cluster_bytes();
        let bytes = self.read_clusters(dev, &clusters, 0, len)?;
        Ok((bytes, clusters))
    }

    fn read_dir(&self, dev: &mut dyn BlockDevice, loc: Loc) -> Result<Dir, &'static str> {
        let (bytes, clusters) = self.read_dir_raw(dev, loc)?;
        let n = bytes.len() / 32;
        let mut items = Vec::new();
        let mut i = 0;
        while i < n {
            let e = &bytes[i * 32..i * 32 + 32];
            if e[0] == 0 {
                break;
            }
            if e[0] != 0x85 {
                i += 1;
                continue;
            }
            let count = e[1] as usize + 1;
            if count < 3 || i + count > n || bytes[(i + 1) * 32] != 0xC0 {
                i += 1;
                continue;
            }
            let set = &bytes[i * 32..(i + count) * 32];
            if set_checksum(set) != le16(e, 2) {
                i += 1;
                continue;
            }
            let s = &set[32..64];
            let name_len = s[3] as usize;
            let mut units = Vec::with_capacity(name_len);
            for k in 2..count {
                let f = &set[k * 32..k * 32 + 32];
                if f[0] != 0xC1 {
                    break;
                }
                for j in 0..15 {
                    if units.len() < name_len {
                        units.push(le16(f, 2 + j * 2));
                    }
                }
            }
            items.push(Item {
                name: fs::utf16(&units),
                attrs: le16(e, 4),
                created: le32(e, 8),
                modified: le32(e, 12),
                flags: s[1],
                first: le32(s, 20),
                valid: le64(s, 8),
                size: le64(s, 24),
                index: i,
                count,
            });
            i += count;
        }
        Ok(Dir { loc, bytes, clusters, items })
    }

    fn upper(&self, name: &str) -> Vec<u16> {
        name.encode_utf16().map(|u| self.upcase[u as usize]).collect()
    }

    fn find<'a>(&self, dir: &'a Dir, name: &str) -> Option<&'a Item> {
        let want = self.upper(name);
        dir.items.iter().find(|it| self.upper(&it.name) == want)
    }

    fn root_loc(&self) -> Loc {
        Loc { first: self.root, len: 0, nochain: false }
    }

    /// The folder at `path`, and (its parent folder, its entry there) unless
    /// it is the root.
    fn resolve(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(Dir, Option<(Dir, Item)>), &'static str> {
        let mut dir = self.read_dir(dev, self.root_loc())?;
        let mut owner = None;
        for c in fs::components(path) {
            let it = self.find(&dir, c).ok_or("folder not found")?.clone();
            if !it.is_dir() {
                return Err("not a folder");
            }
            let next = self.read_dir(dev, it.loc())?;
            owner = Some((dir, it));
            dir = next;
        }
        Ok((dir, owner))
    }

    /// (parent folder, its owner, the item) for a path naming a file or folder.
    fn lookup(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(Dir, Option<(Dir, Item)>, Item), &'static str> {
        let parts = fs::components(path);
        let (last, parent) = parts.split_last().ok_or("not found")?;
        let (dir, owner) = self.resolve(dev, &parent.join("/"))?;
        let it = self.find(&dir, last).ok_or("not found")?.clone();
        Ok((dir, owner, it))
    }

    /// Device byte offset of entry `index` of `dir`.
    fn entry_off(&self, dir: &Dir, index: usize) -> Result<u64, &'static str> {
        let at = index as u64 * 32;
        let c = *dir.clusters.get((at / self.cluster_bytes()) as usize).ok_or("exFAT: entry outside its folder")?;
        Ok(self.cluster_off(c) + at % self.cluster_bytes())
    }

    /// Write a whole entry set at entry `index` of `dir` (checksum filled in).
    fn write_set(&self, dev: &mut dyn BlockDevice, dir: &Dir, index: usize, set: &mut [u8]) -> Result<(), &'static str> {
        let sum = set_checksum(set);
        set[2..4].copy_from_slice(&sum.to_le_bytes());
        // entries may straddle a cluster boundary: write one at a time
        for (k, e) in set.chunks_exact(32).enumerate() {
            fs::write_bytes(dev, self.entry_off(dir, index + k)?, e)?;
        }
        Ok(())
    }

    /// The bytes of an item's entry set as on disk.
    fn set_of(dir: &Dir, it: &Item) -> Vec<u8> {
        dir.bytes[it.index * 32..(it.index + it.count) * 32].to_vec()
    }

    /// A new entry set for `name`.
    fn build_set(&self, name: &str, attrs: u16, created: u32, modified: u32, flags: u8, first: u32, valid: u64, size: u64) -> Vec<u8> {
        let units: Vec<u16> = name.encode_utf16().collect();
        let names = units.len().div_ceil(15);
        let count = 2 + names;
        let mut set = vec![0u8; count * 32];
        set[0] = 0x85;
        set[1] = (count - 1) as u8;
        set[4..6].copy_from_slice(&attrs.to_le_bytes());
        set[8..12].copy_from_slice(&created.to_le_bytes());
        set[12..16].copy_from_slice(&modified.to_le_bytes());
        set[16..20].copy_from_slice(&modified.to_le_bytes());
        let s = &mut set[32..64];
        s[0] = 0xC0;
        s[1] = flags;
        s[3] = units.len() as u8;
        let mut hash: u16 = 0;
        for &u in &self.upper(name) {
            hash = (hash << 15 | hash >> 1).wrapping_add(u & 0xFF);
            hash = (hash << 15 | hash >> 1).wrapping_add(u >> 8);
        }
        s[4..6].copy_from_slice(&hash.to_le_bytes());
        s[8..16].copy_from_slice(&valid.to_le_bytes());
        s[20..24].copy_from_slice(&first.to_le_bytes());
        s[24..32].copy_from_slice(&size.to_le_bytes());
        for k in 0..names {
            let f = &mut set[(2 + k) * 32..(3 + k) * 32];
            f[0] = 0xC1;
            for j in 0..15 {
                let u = units.get(k * 15 + j).copied().unwrap_or(0);
                f[2 + j * 2..4 + j * 2].copy_from_slice(&u.to_le_bytes());
            }
        }
        set
    }

    /// Change an item's stream (first cluster, lengths, flags) and its
    /// modification time, in place.
    fn update_stream(&self, dev: &mut dyn BlockDevice, dir: &Dir, it: &Item, first: u32, valid: u64, size: u64, flags: u8) -> Result<(), &'static str> {
        let mut set = Self::set_of(dir, it);
        let now = now_stamp();
        set[12..16].copy_from_slice(&now.to_le_bytes());
        set[16..20].copy_from_slice(&now.to_le_bytes());
        set[32 + 1] = flags;
        set[32 + 8..32 + 16].copy_from_slice(&valid.to_le_bytes());
        set[32 + 20..32 + 24].copy_from_slice(&first.to_le_bytes());
        set[32 + 24..32 + 32].copy_from_slice(&size.to_le_bytes());
        self.write_set(dev, dir, it.index, &mut set)
    }

    /// Turn a contiguous (NoFatChain) stream into a FAT-chained one, so it
    /// can grow; returns its clusters.
    fn make_chained(&self, dev: &mut dyn BlockDevice, loc: Loc) -> Result<Vec<u32>, &'static str> {
        let clusters = self.chain(dev, loc)?;
        if loc.nochain {
            self.link(dev, &clusters)?;
        }
        Ok(clusters)
    }

    /// Add one zeroed cluster to the folder `dir`; `owner` is its entry in
    /// its parent (None = the root, which has no length to update).
    fn grow_dir(&self, dev: &mut dyn BlockDevice, dir: &mut Dir, owner: Option<&(Dir, Item)>) -> Result<(), &'static str> {
        let mut clusters = self.make_chained(dev, dir.loc)?;
        let new = self.allocate(dev, 1)?[0];
        let zero = vec![0u8; self.cluster_bytes() as usize];
        fs::write_bytes(dev, self.cluster_off(new), &zero)?;
        self.fat_set(dev, new, END)?;
        if let Some(&last) = clusters.last() {
            self.fat_set(dev, last, new)?;
        }
        clusters.push(new);
        if let Some((pdir, it)) = owner {
            let size = clusters.len() as u64 * self.cluster_bytes();
            self.update_stream(dev, pdir, it, clusters[0], size, size, (it.flags | FLAG_ALLOC) & !FLAG_NOCHAIN)?;
        }
        dir.bytes.extend_from_slice(&zero);
        dir.clusters = clusters;
        dir.loc = Loc { first: dir.clusters[0], len: 0, nochain: false };
        Ok(())
    }

    /// Put an entry set into `dir` (growing it when no run of free entries
    /// is long enough); returns its index.
    fn place(&self, dev: &mut dyn BlockDevice, dir: &mut Dir, owner: Option<&(Dir, Item)>, set: &mut [u8]) -> Result<usize, &'static str> {
        let need = set.len() / 32;
        for _ in 0..4 {
            let n = dir.bytes.len() / 32;
            let mut run = 0;
            let mut ended = false;
            for i in 0..n {
                let t = dir.bytes[i * 32];
                if t == 0 {
                    ended = true;
                }
                if ended || t & 0x80 == 0 {
                    run += 1;
                    if run == need {
                        let at = i + 1 - need;
                        self.write_set(dev, dir, at, set)?;
                        return Ok(at);
                    }
                } else {
                    run = 0;
                }
            }
            self.grow_dir(dev, dir, owner)?;
        }
        Err("folder is full")
    }

    /// Mark an item's entries unused.
    fn unlink(&self, dev: &mut dyn BlockDevice, dir: &Dir, it: &Item) -> Result<(), &'static str> {
        for k in 0..it.count {
            let off = self.entry_off(dir, it.index + k)?;
            let t = dir.bytes[(it.index + k) * 32] & 0x7F;
            fs::write_bytes(dev, off, &[t])?;
        }
        Ok(())
    }

    fn check_name(name: &str) -> Result<(), &'static str> {
        if !crate::fat::valid_name(name) {
            return Err("invalid file name");
        }
        Ok(())
    }

    /// Allocate clusters for `data`, write it and the FAT chain. Returns the
    /// first cluster (0 for empty data) and the clusters.
    fn store(&self, dev: &mut dyn BlockDevice, data: &[u8]) -> Result<(u32, Vec<u32>), &'static str> {
        if data.is_empty() {
            return Ok((0, Vec::new()));
        }
        let n = (data.len() as u64).div_ceil(self.cluster_bytes()) as usize;
        let clusters = self.allocate(dev, n)?;
        let r = self.write_clusters(dev, &clusters, 0, data).and_then(|_| self.link(dev, &clusters));
        if let Err(e) = r {
            let _ = self.release(dev, &clusters);
            return Err(e);
        }
        Ok((clusters[0], clusters))
    }
}

impl FileSystem for ExFat {
    fn kind_name(&self) -> &'static str {
        "exFAT"
    }
    fn writable(&self) -> bool {
        true
    }
    fn label(&self) -> Option<String> {
        self.label.clone().filter(|l| !l.is_empty())
    }

    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let (dir, _) = self.resolve(dev, path)?;
        Ok(dir.items.iter().map(Item::entry).collect())
    }

    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        if fs::components(path).is_empty() {
            return Ok(fs::root_entry());
        }
        Ok(self.lookup(dev, path)?.2.entry())
    }

    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let (_, _, it) = self.lookup(dev, path).map_err(|_| "file not found")?;
        if it.is_dir() {
            return Err("that is a folder");
        }
        if offset >= it.size || len == 0 {
            return Ok(Vec::new());
        }
        let len = (len as u64).min(it.size - offset);
        let clusters = self.chain(dev, it.loc())?;
        // bytes past the valid data length read as zeros
        let valid_end = it.valid.min(it.size);
        let mut out = if offset < valid_end {
            let n = len.min(valid_end - offset);
            self.read_clusters(dev, &clusters, offset, n)?
        } else {
            Vec::new()
        };
        out.resize(len as usize, 0);
        Ok(out)
    }

    fn write_file(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        let parts = fs::components(path);
        let (last, parent) = parts.split_last().ok_or("no file name")?;
        Self::check_name(last)?;
        let (mut dir, owner) = self.resolve(dev, &parent.join("/"))?;
        let old = self.find(&dir, last).cloned();
        if old.as_ref().is_some_and(Item::is_dir) {
            return Err("that is a folder");
        }
        let (first, _) = self.store(dev, data)?;
        let flags = FLAG_ALLOC;
        let len = data.len() as u64;
        match old {
            Some(it) => {
                self.update_stream(dev, &dir, &it, first, len, len, flags)?;
                let old_clusters = self.chain(dev, it.loc()).unwrap_or_default();
                self.release(dev, &old_clusters)?;
            }
            None => {
                let now = now_stamp();
                let mut set = self.build_set(last, ATTR_ARCHIVE, now, now, flags, first, len, len);
                if let Err(e) = self.place(dev, &mut dir, owner.as_ref(), &mut set) {
                    let c = self.chain(dev, Loc { first, len: 0, nochain: false }).unwrap_or_default();
                    let _ = self.release(dev, &c);
                    return Err(e);
                }
            }
        }
        Ok(())
    }

    fn append_file(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        let it = match self.lookup(dev, path) {
            Ok((_, _, it)) => it,
            Err(_) => return self.write_file(dev, path, data),
        };
        if it.is_dir() {
            return Err("that is a folder");
        }
        if it.size == 0 || it.first == 0 {
            return self.write_file(dev, path, data);
        }
        if data.is_empty() {
            return Ok(());
        }
        let (dir, _, it) = self.lookup(dev, path)?;
        let mut clusters = self.make_chained(dev, it.loc())?;
        let have = clusters.len() as u64 * self.cluster_bytes();
        let new_size = it.size + data.len() as u64;
        // bytes between the valid length and the size are zeros on read; make
        // them zeros on disk before the size moves past them
        let mut payload = Vec::new();
        if it.valid < it.size {
            payload.resize((it.size - it.valid) as usize, 0);
        }
        payload.extend_from_slice(data);
        let more = new_size.saturating_sub(have).div_ceil(self.cluster_bytes()) as usize;
        let added = if more > 0 { self.allocate(dev, more)? } else { Vec::new() };
        let mut all = clusters.clone();
        all.extend_from_slice(&added);
        let r = self
            .write_clusters(dev, &all, it.valid.min(it.size), &payload)
            .and_then(|_| self.link(dev, &added))
            .and_then(|_| match (clusters.last(), added.first()) {
                (Some(&l), Some(&a)) => self.fat_set(dev, l, a),
                _ => Ok(()),
            });
        if let Err(e) = r {
            let _ = self.release(dev, &added);
            return Err(e);
        }
        clusters = all;
        self.update_stream(dev, &dir, &it, clusters[0], new_size, new_size, (it.flags | FLAG_ALLOC) & !FLAG_NOCHAIN)
    }

    fn delete_file(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        let (dir, _, it) = self.lookup(dev, path).map_err(|_| "file not found")?;
        if it.is_dir() && !self.read_dir(dev, it.loc())?.items.is_empty() {
            return Err("folder is not empty");
        }
        let clusters = self.chain(dev, it.loc()).unwrap_or_default();
        self.unlink(dev, &dir, &it)?;
        self.release(dev, &clusters)
    }

    fn mkdir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        let parts = fs::components(path);
        let (last, parent) = parts.split_last().ok_or("no folder name")?;
        Self::check_name(last)?;
        let (mut dir, owner) = self.resolve(dev, &parent.join("/"))?;
        if self.find(&dir, last).is_some() {
            return Err("a file or folder with that name exists");
        }
        let zero = vec![0u8; self.cluster_bytes() as usize];
        let (first, clusters) = self.store(dev, &zero)?;
        let now = now_stamp();
        let cb = self.cluster_bytes();
        let mut set = self.build_set(last, ATTR_DIR, now, now, FLAG_ALLOC, first, cb, cb);
        if let Err(e) = self.place(dev, &mut dir, owner.as_ref(), &mut set) {
            let _ = self.release(dev, &clusters);
            return Err(e);
        }
        Ok(())
    }

    fn rename(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        let (_, _, it) = self.lookup(dev, from).map_err(|_| "not found")?;
        let tparts = fs::components(to);
        let (last, tparent) = tparts.split_last().ok_or("no target name")?;
        Self::check_name(last)?;
        let fparts = fs::components(from);
        let same_parent = fparts.len() == tparts.len() && fparts[..fparts.len() - 1].iter().zip(tparent).all(|(a, b)| self.upper(a) == self.upper(b));
        if it.is_dir() && tparts.len() > fparts.len() && fparts.iter().zip(&tparts).all(|(a, b)| self.upper(a) == self.upper(b)) {
            return Err("cannot move a folder into itself");
        }
        let (mut tdir, towner) = self.resolve(dev, &tparent.join("/"))?;
        if let Some(t) = self.find(&tdir, last) {
            // a case-only rename finds the item itself
            if !(same_parent && t.index == it.index) {
                return Err("a file or folder with that name exists");
            }
        }
        let mut set = self.build_set(last, it.attrs, it.created, it.modified, it.flags, it.first, it.valid, it.size);
        self.place(dev, &mut tdir, towner.as_ref(), &mut set)?;
        // the source folder again: placing may have changed it (same folder)
        let (sdir, _, sit) = self.lookup_index(dev, from, it.index)?;
        self.unlink(dev, &sdir, &sit)
    }

    fn free_bytes(&self, _dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        let bm = self.bitmap.lock();
        let used: u64 = bm.bits.iter().map(|b| b.count_ones() as u64).sum();
        Ok((self.cluster_count as u64).saturating_sub(used) << self.cluster_shift)
    }
}

impl ExFat {
    /// The item at entry `index` of the parent folder of `path` (after a
    /// rename put a new set with the same name in the same folder).
    fn lookup_index(&self, dev: &mut dyn BlockDevice, path: &str, index: usize) -> Result<(Dir, (), Item), &'static str> {
        let parts = fs::components(path);
        let (_, parent) = parts.split_last().ok_or("not found")?;
        let (dir, _) = self.resolve(dev, &parent.join("/"))?;
        let it = dir.items.iter().find(|i| i.index == index).cloned().ok_or("the old entry vanished")?;
        Ok((dir, (), it))
    }

    /// Byte offset of the volume (for diagnostics).
    #[allow(dead_code)]
    pub fn start(&self) -> u64 {
        self.start
    }
}
