//! APFS, read-only (since 2026-12-23): what macOS has formatted disks with
//! since 2017 -- an external drive, a Time Machine disk, the disk of a Mac.
//!
//! A partition is a *container* that several volumes share. Nothing in it is
//! overwritten in place: every change writes new blocks, and a *checkpoint*, a
//! new copy of the container's superblock with a higher transaction number,
//! makes them current. The newest intact one says where everything is, so a
//! disk that was pulled out needs no repair. Every block of metadata has a
//! checksum, which is verified.
//!
//! Most blocks are known by a number, not a place; an *object map*, a B-tree
//! keyed by (number, transaction), has the place. A volume is one more B-tree
//! of records keyed by (object, kind, ...): inodes, the entries of folders,
//! extended attributes, the extents of files. B-tree nodes do not know their
//! neighbours, so a range of records is read by descending again
//! (`Volume::scan`).
//!
//! Clones share extents, hard links share inodes, and snapshots keep old
//! blocks; reading needs to know of none of them. Files compressed by macOS
//! are unpacked as they are read (`decmpfs.rs`), and the resource fork is at
//! `FILE/..namedfork/rsrc`, as on HFS+. A symbolic link reads as its target.
//! Not read: encrypted volumes (FileVault), the sealed system volume, a
//! Fusion Drive. Nothing is written.

use alloc::{collections::BTreeMap, string::String, sync::Arc, vec, vec::Vec};
use core::cmp::Ordering;
use spin::Mutex;
use unicode_normalization::UnicodeNormalization;

use crate::decmpfs::Packed;
use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, le16, le32, le64, FileSystem};
use crate::hfsplus::RESOURCE;

type Res<T> = Result<T, &'static str>;

/// The root folder's inode number.
const ROOT: u64 = 2;
// kinds of records in a volume
const INODE: u8 = 3;
const ATTRIBUTE: u8 = 4;
const EXTENT: u8 = 8;
const ENTRY: u8 = 9;

const UF_COMPRESSED: u32 = 0x20;
const S_IFMT: u16 = 0xF000;
const S_IFDIR: u16 = 0x4000;
const S_IFLNK: u16 = 0xA000;

/// Blocks of metadata kept in memory, shared by a container's volumes.
const KEPT: usize = 256;

/// The container, as one checkpoint has it.
struct Container {
    /// Byte of the device it starts at.
    start: u64,
    block: usize,
    blocks: u64,
    transaction: u64,
    free: u64,
    kept: Mutex<BTreeMap<u64, Arc<Vec<u8>>>>,
}

/// One volume of a container.
pub struct Apfs {
    at: Arc<Container>,
    /// Its object map's tree (a block) and its records' tree (a number).
    map: u64,
    records: u64,
    /// Names differ by case alone.
    exact: bool,
    /// The keys of folder entries have a hash of the name.
    hashed: bool,
    label: String,
    /// The file read last: reads usually go on where the last one ended.
    open: Mutex<Option<Opened>>,
}

/// Bytes that are somewhere on the disk, in extents of (first byte, how many,
/// block or 0 for a hole).
#[derive(Default)]
struct Stream {
    size: u64,
    extents: Vec<(u64, u64, u64)>,
}

struct Opened {
    inode: u64,
    data: Stream,
    /// How it is compressed, its resource fork, and the block unpacked last.
    packed: Option<(Packed, Result<Vec<u8>, Stream>)>,
    kept: Option<(u64, Vec<u8>)>,
}

struct Inode {
    /// The number its extents are under.
    stream: u64,
    size: u64,
    modified: u64,
    flags: u32,
    mode: u16,
}

/// Fletcher's checksum with 32-bit words, over a block without its first eight
/// bytes, which hold it.
fn intact(block: &[u8]) -> bool {
    const M: u64 = 0xFFFF_FFFF;
    let (mut a, mut b) = (0u64, 0u64);
    for w in block[8..].chunks_exact(4) {
        a += le32(w, 0) as u64;
        b += a;
    }
    let low = M - (a % M + b % M) % M;
    let high = M - (a % M + low) % M;
    le64(block, 0) == high << 32 | low
}

/// A node of a B-tree.
struct Node(Arc<Vec<u8>>);

impl Node {
    fn leaf(&self) -> bool {
        le16(&self.0, 32) & 2 != 0
    }
    fn count(&self) -> usize {
        le32(&self.0, 36) as usize
    }
    /// The key and value of entry `i`. In an object map both have a fixed size
    /// and the table does not say it.
    fn entry(&self, i: usize) -> Res<(&[u8], &[u8])> {
        const BAD: &str = "APFS: a damaged B-tree node";
        let b = &self.0[..];
        let flags = le16(b, 32);
        let table = 56 + le16(b, 40) as usize;
        let keys = table + le16(b, 42) as usize;
        // the root ends with facts about the tree
        let end = b.len() - if flags & 1 != 0 { 40 } else { 0 };
        let (key, key_len, value, value_len) = if flags & 4 != 0 {
            let e = b.get(table + 4 * i..table + 4 * i + 4).ok_or(BAD)?;
            (le16(e, 0) as usize, 16, le16(e, 2) as usize, if flags & 2 != 0 { 16 } else { 8 })
        } else {
            let e = b.get(table + 8 * i..table + 8 * i + 8).ok_or(BAD)?;
            (le16(e, 0) as usize, le16(e, 2) as usize, le16(e, 4) as usize, le16(e, 6) as usize)
        };
        let from = end.checked_sub(value).ok_or(BAD)?;
        let k = b.get(keys + key..keys + key + key_len).ok_or(BAD)?;
        let v = b.get(from..from + value_len).filter(|_| value_len <= value).ok_or(BAD)?;
        Ok((k, v))
    }
    /// How many entries, from the first, have a key that `before` accepts.
    fn partition(&self, before: &dyn Fn(&[u8]) -> bool) -> Res<usize> {
        let (mut low, mut high) = (0, self.count());
        while low < high {
            let mid = (low + high) / 2;
            if before(self.entry(mid)?.0) {
                low = mid + 1;
            } else {
                high = mid;
            }
        }
        Ok(low)
    }
}

impl Container {
    /// A block of metadata, its checksum verified.
    fn object(&self, dev: &mut dyn BlockDevice, at: u64) -> Res<Arc<Vec<u8>>> {
        if let Some(b) = self.kept.lock().get(&at) {
            return Ok(b.clone());
        }
        if at == 0 || at >= self.blocks {
            return Err("APFS: a block past the end of the container");
        }
        let b = fs::read_bytes(dev, self.start + at * self.block as u64, self.block)?;
        if !intact(&b) {
            return Err("APFS: a block with a wrong checksum");
        }
        let b = Arc::new(b);
        let mut kept = self.kept.lock();
        if kept.len() >= KEPT {
            kept.clear();
        }
        kept.insert(at, b.clone());
        Ok(b)
    }

    fn node(&self, dev: &mut dyn BlockDevice, at: u64) -> Res<Node> {
        let b = self.object(dev, at)?;
        // a B-tree's root, or another node of one
        if !matches!(le16(&b, 24), 2 | 3) {
            return Err("APFS: not a B-tree node");
        }
        Ok(Node(b))
    }

    /// The tree of the object map in block `at`.
    fn map(&self, dev: &mut dyn BlockDevice, at: u64) -> Res<u64> {
        let b = self.object(dev, at)?;
        if le16(&b, 24) != 0x0B {
            return Err("APFS: not an object map");
        }
        Ok(le64(&b, 48))
    }

    /// Where object `number` is, by the object map with this tree.
    fn find(&self, dev: &mut dyn BlockDevice, tree: u64, number: u64) -> Res<u64> {
        const MISSING: &str = "APFS: an object that is in no map";
        let mut at = tree;
        for _ in 0..16 {
            let node = self.node(dev, at)?;
            let upto = node.partition(&|k| (le64(k, 0), le64(k, 8)) <= (number, self.transaction))?;
            let (k, v) = node.entry(upto.checked_sub(1).ok_or(MISSING)?)?;
            if !node.leaf() {
                at = le64(v, 0);
                continue;
            }
            // flags: 1 deleted, 4 encrypted
            if le64(k, 0) != number || le32(v, 0) & 1 != 0 {
                return Err(MISSING);
            }
            if le32(v, 0) & 4 != 0 {
                return Err("APFS: an encrypted object");
            }
            return Ok(le64(v, 8));
        }
        Err("APFS: a B-tree too deep")
    }

    /// Free bytes: the space manager's count, which the checkpoint keeps with
    /// the objects that have no fixed place.
    fn count_free(&self, dev: &mut dyn BlockDevice, sb: &[u8]) -> Res<u64> {
        let (blocks, base) = (le32(sb, 104) as u64 & 0x7FFF_FFFF, le64(sb, 112));
        let (first, count, wanted) = (le32(sb, 136) as u64, le32(sb, 140) as u64, le64(sb, 152));
        for i in 0..count.min(blocks) {
            let b = self.object(dev, base.saturating_add((first + i) % blocks))?;
            if le16(&b, 24) != 0x0C {
                continue; // the superblock itself
            }
            for e in b[40..].chunks_exact(40).take(le32(&b, 36) as usize) {
                if le64(e, 24) == wanted {
                    // may be longer than a block; its checksum is of all of it
                    let b = fs::read_bytes(dev, self.start + le64(e, 32).min(self.blocks) * self.block as u64, le32(e, 8).clamp(4096, 1 << 20) as usize)?;
                    if le16(&b, 24) != 5 || !intact(&b) {
                        return Err("APFS: a damaged space manager");
                    }
                    return Ok(le64(&b, 72).min(self.blocks) * self.block as u64);
                }
            }
        }
        Err("APFS: no space manager")
    }
}

/// The volumes of the container at `start_lba` that can be read.
pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Res<Vec<Apfs>> {
    let start = start_lba * SECTOR_SIZE as u64;
    let head = fs::read_bytes(dev, start, 4096)?;
    if &head[32..36] != b"NXSB" {
        return Err("not APFS");
    }
    let block = le32(&head, 36) as usize;
    if !(4096..=65536).contains(&block) || !block.is_power_of_two() {
        return Err("APFS: a block size that cannot be");
    }
    if le64(&head, 64) & 0x100 != 0 {
        return Err("APFS: half of a Fusion Drive, which is not read");
    }
    // The checkpoints: a ring of blocks, some of them superblocks. Block 0 is
    // a copy of one, for finding them.
    let (count, base) = (le32(&head, 104), le64(&head, 112));
    if count & 1 << 31 != 0 || count > 1 << 16 {
        return Err("APFS: checkpoints in more than one piece");
    }
    let mut found = Vec::new();
    for i in 0..count as u64 {
        let at = base.checked_add(i).and_then(|n| n.checked_mul(block as u64)).and_then(|n| n.checked_add(start)).ok_or("APFS: checkpoints past the end of the container")?;
        let b = fs::read_bytes(dev, at, block)?;
        if &b[32..36] == b"NXSB" && intact(&b) {
            found.push(b);
        }
    }
    found.sort_by_key(|b| core::cmp::Reverse(le64(b, 16)));
    // The newest that hangs together; an older one if the disk went away in
    // the middle of it.
    let mut why = "APFS: no intact checkpoint";
    for (i, sb) in found.iter().enumerate() {
        match volumes(dev, start, block, sb) {
            Ok(v) => {
                if i > 0 {
                    crate::println!("[apfs] the newest checkpoint is damaged ({}); reading the one of transaction {}", why, le64(sb, 16));
                }
                return if v.is_empty() { Err("APFS: no volume that can be read") } else { Ok(v) };
            }
            Err(e) => why = e,
        }
    }
    Err(why)
}

fn volumes(dev: &mut dyn BlockDevice, start: u64, block: usize, sb: &[u8]) -> Res<Vec<Apfs>> {
    let room = (dev.sector_count() * SECTOR_SIZE as u64).saturating_sub(start) / block as u64;
    let mut at = Container { start, block, blocks: le64(sb, 40).min(room), transaction: le64(sb, 16), free: 0, kept: Mutex::new(BTreeMap::new()) };
    at.free = at.count_free(dev, sb).unwrap_or(0);
    let at = Arc::new(at);
    let map = at.map(dev, le64(sb, 160))?;
    let mut out = Vec::new();
    for i in 0..(le32(sb, 180) as usize).min(100) {
        let number = le64(sb, 184 + 8 * i);
        if number == 0 {
            continue;
        }
        let place = at.find(dev, map, number)?;
        let v = at.object(dev, place)?;
        if &v[32..36] != b"APSB" {
            return Err("APFS: not a volume");
        }
        let name = &v[704..960];
        let label = String::from_utf8_lossy(&name[..name.iter().position(|&b| b == 0).unwrap_or(256)]).into_owned();
        let features = le64(&v, 56);
        // what macOS mounts for itself: Preboot, Recovery, VM, Update ...
        if !matches!(le16(&v, 964), 0 | 1 | 2 | 0x40) {
            continue;
        }
        if le64(&v, 264) & 1 == 0 {
            crate::println!("[apfs] volume \"{}\" is encrypted, which is not read", label);
            continue;
        }
        if features & 0x20 != 0 {
            crate::println!("[apfs] volume \"{}\" is a sealed system volume, which is not read", label);
            continue;
        }
        let volume = Apfs {
            map: at.map(dev, le64(&v, 128))?,
            records: le64(&v, 136),
            exact: features & 1 == 0,
            hashed: features & 9 != 0,
            label,
            open: Mutex::new(None),
            at: at.clone(),
        };
        volume.inode(dev, ROOT)?;
        out.push(volume);
    }
    Ok(out)
}

/// Object and kind, which start the key of every record.
fn head(key: &[u8]) -> (u64, u8) {
    let v = le64(key, 0);
    (v & (1 << 60) - 1, (v >> 60) as u8)
}

impl Apfs {
    /// Calls `visit` with every record of this object and kind, in order.
    fn scan(&self, dev: &mut dyn BlockDevice, id: u64, kind: u8, visit: &mut dyn FnMut(&[u8], &[u8]) -> Res<()>) -> Res<()> {
        self.scan_node(dev, self.records, (id, kind), 0, visit)
    }

    fn scan_node(&self, dev: &mut dyn BlockDevice, number: u64, wanted: (u64, u8), depth: usize, visit: &mut dyn FnMut(&[u8], &[u8]) -> Res<()>) -> Res<()> {
        if depth > 16 {
            return Err("APFS: a B-tree too deep");
        }
        let at = self.at.find(dev, self.map, number)?;
        let node = self.at.node(dev, at)?;
        let first = node.partition(&|k| k.len() >= 8 && head(k) < wanted)?;
        // the child before may end with the first of them
        let first = if node.leaf() { first } else { first.saturating_sub(1) };
        for i in first..node.count() {
            let (k, v) = node.entry(i)?;
            if k.len() < 8 {
                return Err("APFS: a damaged record");
            }
            if head(k).cmp(&wanted) == Ordering::Greater {
                break;
            }
            if node.leaf() {
                visit(k, v)?;
            } else if v.len() >= 8 {
                self.scan_node(dev, le64(v, 0), wanted, depth + 1, visit)?;
            }
        }
        Ok(())
    }

    fn inode(&self, dev: &mut dyn BlockDevice, id: u64) -> Res<Inode> {
        let mut found = None;
        self.scan(dev, id, INODE, &mut |_, v| {
            if v.len() < 92 {
                return Err("APFS: a damaged inode");
            }
            let mut inode = Inode { stream: le64(v, 8), size: 0, modified: le64(v, 24), flags: le32(v, 68), mode: le16(v, 80) };
            // what only some inodes have comes after: kinds and sizes first,
            // then as many values, each at a multiple of eight
            if v.len() >= 96 {
                let fields = le16(v, 92) as usize;
                let mut at = 96 + 4 * fields;
                for e in v[96..].chunks_exact(4).take(fields) {
                    let size = le16(e, 2) as usize;
                    if e[0] == 8 && v.len() >= at + 8 {
                        inode.size = le64(v, at);
                    }
                    at += size.next_multiple_of(8);
                }
            }
            found = Some(inode);
            Ok(())
        })?;
        found.ok_or("APFS: an inode is missing")
    }

    /// The extents of the bytes under this number.
    fn stream(&self, dev: &mut dyn BlockDevice, id: u64, size: u64) -> Res<Stream> {
        let mut extents = Vec::new();
        self.scan(dev, id, EXTENT, &mut |k, v| {
            if k.len() < 16 || v.len() < 16 {
                return Err("APFS: a damaged extent");
            }
            extents.push((le64(k, 8), le64(v, 0) & (1 << 56) - 1, le64(v, 8)));
            Ok(())
        })?;
        Ok(Stream { size, extents })
    }

    fn read_stream(&self, dev: &mut dyn BlockDevice, s: &Stream, offset: u64, len: usize) -> Res<Vec<u8>> {
        let end = offset.saturating_add(len as u64).min(s.size);
        if offset >= end {
            return Ok(Vec::new());
        }
        let mut out = vec![0u8; (end - offset) as usize];
        let first = s.extents.partition_point(|e| e.0.saturating_add(e.1) <= offset);
        for &(at, bytes, block) in &s.extents[first..] {
            if at >= end {
                break;
            }
            let (from, to) = (at.max(offset), at.saturating_add(bytes).min(end));
            if block == 0 || from >= to {
                continue;
            }
            let room = self.at.blocks * self.at.block as u64;
            let place = block.checked_mul(self.at.block as u64).and_then(|p| p.checked_add(from - at)).unwrap_or(room);
            if place >= room || to - from > room - place {
                return Err("APFS: an extent past the end of the container");
            }
            out[(from - offset) as usize..(to - offset) as usize]
                .copy_from_slice(&fs::read_bytes(dev, self.at.start + place, (to - from) as usize)?);
        }
        Ok(out)
    }

    /// An extended attribute: its bytes, or where they are.
    fn attribute(&self, dev: &mut dyn BlockDevice, id: u64, name: &str) -> Res<Option<Result<Vec<u8>, Stream>>> {
        let mut found = None;
        self.scan(dev, id, ATTRIBUTE, &mut |k, v| {
            if k.len() >= 10 && k[10..].split_last() == Some((&0, name.as_bytes())) && v.len() >= 4 {
                found = Some((le16(v, 0), v[4..].to_vec()));
            }
            Ok(())
        })?;
        let Some((flags, v)) = found else { return Ok(None) };
        if flags & 1 == 0 {
            return Ok(Some(Ok(v)));
        }
        if v.len() < 16 {
            return Err("APFS: a damaged attribute");
        }
        self.stream(dev, le64(&v, 0), le64(&v, 8)).map(|s| Some(Err(s)))
    }

    /// An attribute that has to be in memory.
    fn small(&self, dev: &mut dyn BlockDevice, id: u64, name: &str) -> Res<Option<Vec<u8>>> {
        Ok(match self.attribute(dev, id, name)? {
            None => None,
            Some(Ok(bytes)) => Some(bytes),
            Some(Err(s)) if s.size <= 1 << 20 => Some(self.read_stream(dev, &s, 0, s.size as usize)?),
            Some(Err(_)) => return Err("APFS: an attribute too large to read"),
        })
    }

    fn resource(&self, dev: &mut dyn BlockDevice, id: u64) -> Res<Result<Vec<u8>, Stream>> {
        Ok(self.attribute(dev, id, "com.apple.ResourceFork")?.unwrap_or_else(|| Err(Stream::default())))
    }

    /// Reads from a symbolic link's target or a resource fork.
    fn read_either(&self, dev: &mut dyn BlockDevice, from: &Result<Vec<u8>, Stream>, offset: u64, len: usize) -> Res<Vec<u8>> {
        match from {
            Ok(bytes) => {
                let rest = bytes.get(offset.min(bytes.len() as u64) as usize..).unwrap_or(&[]);
                Ok(rest[..len.min(rest.len())].to_vec())
            }
            Err(s) => self.read_stream(dev, s, offset, len),
        }
    }

    fn packed(&self, dev: &mut dyn BlockDevice, id: u64, inode: &Inode) -> Res<Option<Packed>> {
        if inode.flags & UF_COMPRESSED == 0 {
            return Ok(None);
        }
        self.small(dev, id, "com.apple.decmpfs")?.map(|a| Packed::parse(&a)).transpose()
    }

    fn target(&self, dev: &mut dyn BlockDevice, id: u64) -> Res<Vec<u8>> {
        let mut to = self.small(dev, id, "com.apple.fs.symlink")?.unwrap_or_default();
        while to.last() == Some(&0) {
            to.pop();
        }
        Ok(to)
    }

    /// The entries of a folder: name and inode.
    fn entries(&self, dev: &mut dyn BlockDevice, folder: u64) -> Res<Vec<(String, u64)>> {
        let mut out = Vec::new();
        let skip = if self.hashed { 12 } else { 10 };
        self.scan(dev, folder, ENTRY, &mut |k, v| {
            if k.len() < skip || v.len() < 18 {
                return Err("APFS: a damaged folder entry");
            }
            let name = k[skip..].strip_suffix(&[0]).unwrap_or(&k[skip..]);
            // ':' is stored for '/', the Finder's separator
            let name = String::from_utf8_lossy(name).nfc().map(|c| if c == '/' { ':' } else { c }).collect();
            out.push((name, le64(v, 0)));
            Ok(())
        })?;
        Ok(out)
    }

    /// The name and inode a path leads to.
    fn lookup(&self, dev: &mut dyn BlockDevice, path: &str) -> Res<(String, u64)> {
        let mut at = (String::new(), ROOT);
        for part in fs::components(path) {
            if self.inode(dev, at.1)?.mode & S_IFMT != S_IFDIR {
                return Err("not a folder");
            }
            let part: String = part.nfc().collect();
            let mut entries = self.entries(dev, at.1)?;
            let i = entries
                .iter()
                .position(|e| e.0 == part)
                .or_else(|| if self.exact { None } else { entries.iter().position(|e| fs::same_name(&e.0, &part)) })
                .ok_or("not found")?;
            at = entries.swap_remove(i);
        }
        Ok(at)
    }

    fn entry(&self, dev: &mut dyn BlockDevice, name: String, id: u64) -> Res<DirEntry> {
        let inode = self.inode(dev, id)?;
        let size = match inode.mode & S_IFMT {
            S_IFDIR => 0,
            S_IFLNK => self.target(dev, id)?.len() as u64,
            _ => self.packed(dev, id, &inode)?.map_or(inode.size, |p| p.size),
        };
        let (date, time) = fs::fat_stamp((inode.modified / 1_000_000_000) as i64);
        Ok(DirEntry { name, is_dir: inode.mode & S_IFMT == S_IFDIR, size, cluster: 0, date, time })
    }
}

impl FileSystem for Apfs {
    fn kind_name(&self) -> &'static str {
        if self.exact { "APFS (case-sensitive)" } else { "APFS" }
    }
    fn label(&self) -> Option<String> {
        Some(self.label.clone()).filter(|l| !l.is_empty())
    }
    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Res<Vec<DirEntry>> {
        let (_, folder) = self.lookup(dev, path)?;
        if self.inode(dev, folder)?.mode & S_IFMT != S_IFDIR {
            return Err("not a folder");
        }
        let mut out = Vec::new();
        for (name, id) in self.entries(dev, folder)? {
            if folder == ROOT && matches!(name.as_str(), ".fseventsd" | ".Trashes" | ".Spotlight-V100" | ".DocumentRevisions-V100" | ".TemporaryItems") {
                continue;
            }
            out.push(self.entry(dev, name, id)?);
        }
        Ok(out)
    }
    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Res<DirEntry> {
        if fs::components(path).is_empty() {
            return Ok(fs::root_entry());
        }
        if let Some(file) = path.strip_suffix(RESOURCE) {
            let (_, id) = self.lookup(dev, file)?;
            let size = self.resource(dev, id)?.map_or_else(|s| s.size, |b| b.len() as u64);
            return Ok(DirEntry { size, is_dir: false, ..self.entry(dev, "rsrc".into(), id)? });
        }
        let (name, id) = self.lookup(dev, path)?;
        self.entry(dev, name, id)
    }
    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Res<Vec<u8>> {
        let (path, resource) = path.strip_suffix(RESOURCE).map_or((path, false), |file| (file, true));
        let (_, id) = self.lookup(dev, path).map_err(|e| if e == "not found" { "file not found" } else { e })?;
        if resource {
            let fork = self.resource(dev, id)?;
            return self.read_either(dev, &fork, offset, len);
        }
        let mut open = self.open.lock();
        if open.as_ref().is_none_or(|o| o.inode != id) {
            let inode = self.inode(dev, id)?;
            match inode.mode & S_IFMT {
                S_IFDIR => return Err("that is a folder"),
                S_IFLNK => {
                    let to = Ok(self.target(dev, id)?);
                    return self.read_either(dev, &to, offset, len);
                }
                _ => {}
            }
            let packed = match self.packed(dev, id, &inode)? {
                None => None,
                Some(p) => Some((p, self.resource(dev, id)?)),
            };
            let data = if packed.is_some() { Stream::default() } else { self.stream(dev, inode.stream, inode.size)? };
            *open = Some(Opened { inode: id, data, packed, kept: None });
        }
        let o = open.as_mut().expect("just opened");
        match &o.packed {
            None => self.read_stream(dev, &o.data, offset, len),
            Some((packed, fork)) => packed.read(offset, len, &mut o.kept, &mut |at, n| self.read_either(dev, fork, at, n)),
        }
    }
    fn free_bytes(&self, _dev: &mut dyn BlockDevice) -> Res<u64> {
        Ok(self.at.free)
    }
}
