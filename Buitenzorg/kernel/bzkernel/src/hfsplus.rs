//! HFS+ and HFSX, read-only (since 2026-12-20): Mac disks -- an external
//! drive or stick formatted by macOS before APFS, a Time Machine disk, an
//! old Mac's internal disk.
//!
//! The volume header at byte 1024 gives the block size and the forks of the
//! catalog and extents-overflow B-trees. A fork is eight extents plus, when
//! fragmented further, records in the extents-overflow tree keyed by (file,
//! fork, first block). The catalog is keyed by (parent folder id, name);
//! a folder is listed by descending the index nodes to the first key of its
//! id and scanning leaves forward while the id matches, so no name collation
//! is needed (names are matched after the fact, exactly first, then without
//! regard to case -- HFS+ is case-insensitive, HFSX case-sensitive).
//!
//! Names are stored decomposed (NFD); they are composed (NFC) when read, as
//! macOS shows them. Hard links (`hlnk`) are followed to their inode in the
//! private data folder, which is hidden like the journal files. A file
//! compressed by macOS is unpacked as it is read (`decmpfs.rs`), from its
//! attribute in the attributes B-tree or from its resource fork. The resource
//! fork itself is at the path macOS gives it, `FILE/..namedfork/rsrc`.
//!
//! The journal of a disk that was not unmounted is replayed **in memory**
//! (`replay_journal`): what it holds overlays what is on the disk, which is
//! not changed. Not read: the HFS wrapper around an embedded HFS+ volume.
//! Nothing is written.

use alloc::{string::String, vec::Vec};
use spin::Mutex;
use unicode_normalization::UnicodeNormalization;

use crate::decmpfs::Packed;
use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, FileSystem};

fn be16(b: &[u8], o: usize) -> u16 {
    u16::from_be_bytes([b[o], b[o + 1]])
}
fn be32(b: &[u8], o: usize) -> u32 {
    u32::from_be_bytes([b[o], b[o + 1], b[o + 2], b[o + 3]])
}
fn be64(b: &[u8], o: usize) -> u64 {
    (be32(b, o) as u64) << 32 | be32(b, o + 4) as u64
}

const ROOT: u32 = 2;
const EXTENTS_FILE: u32 = 3;
const CATALOG_FILE: u32 = 4;
const ATTRIBUTES_FILE: u32 = 8;
/// Seconds between 1904-01-01 (HFS) and 1970-01-01.
const EPOCH: i64 = 2_082_844_800;
const UF_COMPRESSED: u8 = 0x20;

/// What macOS calls the resource fork of a file, after the file's path.
pub const RESOURCE: &str = "/..namedfork/rsrc";

/// A fork: its size and extents (first block, count) in file order.
#[derive(Clone)]
struct Fork {
    size: u64,
    extents: Vec<(u32, u32)>,
}

fn fork_at(b: &[u8], o: usize) -> Fork {
    let mut extents = Vec::new();
    for i in 0..8 {
        let (s, n) = (be32(b, o + 16 + i * 8), be32(b, o + 20 + i * 8));
        if n == 0 {
            break;
        }
        extents.push((s, n));
    }
    Fork { size: be64(b, o), extents }
}

/// One B-tree: its fork and header fields.
struct Tree {
    fork: Fork,
    node_size: usize,
    root: u32,
}

impl Tree {
    /// No chain of leaves is longer than this, unless a damaged one is a ring.
    fn nodes(&self) -> u64 {
        self.fork.size / self.node_size as u64
    }
}

/// A catalog leaf record: key (parent, name) and data.
struct Rec {
    parent: u32,
    name: String,
    data: Vec<u8>,
}

pub struct HfsPlus {
    start: u64,
    block: u64,
    blocks: u64,
    free: u64,
    hfsx: bool,
    extents: Tree,
    catalog: Tree,
    /// Extended attributes; a volume that never had one has no tree.
    attributes: Option<Tree>,
    label: String,
    /// Folder id of "\0\0\0\0HFS+ Private Data" (hard link inodes), if any.
    private: Option<u32>,
    /// What the replayed journal holds.
    overlay: fs::Overlay,
    /// How many of its transactions were replayed.
    pub replayed: usize,
    /// The file and the block of it unpacked last.
    kept: Mutex<(u32, Option<(u64, Vec<u8>)>)>,
}

impl HfsPlus {
    pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Result<Self, &'static str> {
        let start = start_lba * SECTOR_SIZE as u64;
        let h = fs::read_bytes(dev, start + 1024, 512)?;
        let hfsx = match &h[0..2] {
            b"H+" => false,
            b"HX" => true,
            _ => return Err("not HFS+"),
        };
        if !matches!(be16(&h, 2), 4 | 5) {
            return Err("HFS+: unknown version");
        }
        let block = be32(&h, 0x28) as u64;
        if block < 512 || !block.is_power_of_two() || block > 1 << 20 {
            return Err("HFS+: bad block size");
        }
        let mut v = HfsPlus {
            start,
            block,
            blocks: be32(&h, 0x2C) as u64,
            free: 0,
            hfsx,
            extents: Tree { fork: fork_at(&h, 0xC0), node_size: 0, root: 0 },
            catalog: Tree { fork: fork_at(&h, 0x110), node_size: 0, root: 0 },
            attributes: None,
            label: String::new(),
            private: None,
            overlay: fs::Overlay::new(SECTOR_SIZE as u64),
            replayed: 0,
            kept: Mutex::new((0, None)),
        };
        if be32(&h, 4) & (1 << 13) != 0 {
            match v.replay_journal(dev, be32(&h, 0x0C)) {
                Ok(0) => {}
                Ok(n) => {
                    v.replayed = n;
                    crate::println!("[hfs+] the disk was not unmounted cleanly: {} journal transaction(s) replayed in memory ({} sector(s)); the disk is unchanged", n, v.overlay.len());
                }
                Err(e) => {
                    v.overlay.clear();
                    crate::println!("[hfs+] the journal was not replayed ({}); reading what is on disk", e);
                }
            }
        }
        v.open_volume(dev)?;
        Ok(v)
    }

    /// Finds the trees and the label, through the replayed journal, which may
    /// hold a newer volume header too.
    fn open_volume(&mut self, dev: &mut dyn BlockDevice) -> Result<(), &'static str> {
        let v = self;
        let h = v.read(dev, 1024, 512)?;
        v.free = be32(&h, 0x30) as u64;
        v.extents = v.open_tree(dev, fork_at(&h, 0xC0), EXTENTS_FILE, false)?;
        v.catalog = v.open_tree(dev, fork_at(&h, 0x110), CATALOG_FILE, true)?;
        v.attributes = None;
        if be64(&h, 0x160) != 0 {
            v.attributes = Some(v.open_tree(dev, fork_at(&h, 0x160), ATTRIBUTES_FILE, true)?);
        }
        // the root's thread record carries the volume name
        if let Some(r) = v.records(dev, ROOT)?.into_iter().find(|r| r.name.is_empty()) {
            if r.data.len() >= 10 && matches!(be16(&r.data, 0), 3) {
                v.label = utf16_name(&r.data[8..]);
            }
        }
        v.private = v.records(dev, ROOT)?.iter().find(|r| r.name == "\0\0\0\0HFS+ Private Data" && be16(&r.data, 0) == 1).map(|r| be32(&r.data, 8));
        Ok(())
    }

    /// Drops the replayed journal: reads see the disk as it is (the
    /// self-test's negative control).
    pub fn forget_replay(&mut self, dev: &mut dyn BlockDevice) -> Result<(), &'static str> {
        self.overlay.clear();
        self.open_volume(dev)
    }

    /// Bytes at byte `pos` of the volume, through the replayed journal.
    fn read(&self, dev: &mut dyn BlockDevice, pos: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        self.overlay.read(dev, self.start, pos, len)
    }

    /// Replays the journal into `overlay`, as macOS does when it mounts such a
    /// disk. The journal is a ring of block lists -- which blocks changed, then
    /// their new contents -- from `start` to `end` of its header, one or more
    /// to a transaction. The header is written less often than transactions
    /// are, so lists that go on past the end count too if they are intact and
    /// in sequence. Every list has a checksum and, usually, every block; a
    /// transaction with a damaged one, and whatever follows it, is left out.
    /// Returns how many transactions were replayed.
    fn replay_journal(&mut self, dev: &mut dyn BlockDevice, info_block: u32) -> Result<usize, &'static str> {
        let info = self.read(dev, info_block as u64 * self.block, 52)?;
        let flags = be32(&info, 0);
        if flags & 4 != 0 {
            return Ok(0); // never written yet
        }
        if flags & 1 == 0 {
            return Err("it is on another disk");
        }
        let (at, room) = (be64(&info, 36), be64(&info, 44));
        let mut head = self.read(dev, at, 48)?;
        // in the byte order of the Mac that wrote it
        let little = match &head[..4] {
            b"xLNJ" => true,
            b"JNLx" => false,
            _ => return Err("it has no header"),
        };
        let int = |b: &[u8], o: usize, n: usize| -> u64 {
            let digits = &b[o..o + n];
            let add = |v: u64, d: &u8| v << 8 | *d as u64;
            if little { digits.iter().rev().fold(0, add) } else { digits.iter().fold(0, add) }
        };
        let (start, end, size) = (int(&head, 8, 8), int(&head, 16, 8), int(&head, 24, 8));
        let (list_size, sum, sector) = (int(&head, 32, 4) as usize, int(&head, 36, 4) as u32, int(&head, 40, 4));
        head[36..40].fill(0);
        if checksum(&head[..44]) != sum {
            return Err("its header is damaged");
        }
        if !(512..=65536).contains(&sector) || !sector.is_power_of_two() || size > room || size <= sector || at.checked_add(size).is_none_or(|e| e > self.blocks * self.block)
            || !(32..=1 << 20).contains(&list_size) || start < sector || end < sector || start > size || end > size
        {
            return Err("its header makes no sense");
        }
        // `len` bytes at `pos` of the ring, and where they end
        let take = |me: &Self, dev: &mut dyn BlockDevice, pos: u64, len: usize| -> Result<(Vec<u8>, u64), &'static str> {
            let pos = if pos >= size { sector + pos - size } else { pos };
            let first = (len as u64).min(size - pos);
            let mut got = me.read(dev, at + pos, first as usize)?;
            let rest = len as u64 - first;
            if rest > size - sector {
                return Err("a list longer than the journal");
            }
            got.extend_from_slice(&me.read(dev, at + sector, rest as usize)?);
            Ok((got, if rest > 0 { sector + rest } else { pos + first }))
        };

        let (mut pos, mut sequence, mut past, mut seen) = (start, 0u32, false, 0u64);
        let mut transactions = 0;
        // the blocks of the transaction being read
        let mut waiting: Vec<(u64, Vec<u8>)> = Vec::new();
        while seen < size {
            past |= pos == end;
            if past && sequence == 0 {
                break;
            }
            let (list, mut data) = take(self, dev, pos, list_size)?;
            let mut front = list[..32].to_vec();
            front[8..12].fill(0);
            let (most, count) = (int(&list, 0, 2) as usize, int(&list, 2, 2) as usize);
            let (used, flags, number) = (int(&list, 4, 4), int(&list, 12, 4), int(&list, 28, 4) as u32);
            let follows = sequence == 0 || number == sequence || number == sequence.wrapping_add(1) || (number == 0 && !past);
            if checksum(&front) != int(&list, 8, 4) as u32 || !follows {
                break;
            }
            if count == 0 || count > most || 16 + 16 * count > list_size || used < list_size as u64 || used > size {
                break;
            }
            if flags & 2 != 0 || number != sequence {
                self.apply(&mut waiting, sector, &mut transactions)?;
            }
            let mut intact = true;
            for i in 1..count {
                let e = 16 + 16 * i;
                let (block, bytes, sum) = (int(&list, e, 8), int(&list, e + 8, 4) as usize, int(&list, e + 12, 4) as u32);
                let (piece, next) = take(self, dev, data, bytes)?;
                data = next;
                if block == u64::MAX {
                    continue; // freed again in the same transaction
                }
                if flags & 1 != 0 && checksum(&piece) != sum {
                    intact = false;
                    break;
                }
                waiting.push((block, piece));
            }
            if !intact {
                waiting.clear();
                break;
            }
            sequence = number;
            seen += used;
            pos += used;
            if pos >= size {
                pos = pos - size + sector;
            }
        }
        self.apply(&mut waiting, sector, &mut transactions)?;
        Ok(transactions)
    }

    /// Puts a whole transaction in place.
    fn apply(&mut self, blocks: &mut Vec<(u64, Vec<u8>)>, sector: u64, transactions: &mut usize) -> Result<(), &'static str> {
        *transactions += !blocks.is_empty() as usize;
        for (block, data) in blocks.drain(..) {
            let first = block.checked_mul(sector).ok_or("a block that cannot be on the disk")? / SECTOR_SIZE as u64;
            for (i, piece) in data.chunks_exact(SECTOR_SIZE).enumerate() {
                self.overlay.put(first + i as u64, piece.to_vec())?;
            }
        }
        Ok(())
    }

    fn open_tree(&self, dev: &mut dyn BlockDevice, mut fork: Fork, id: u32, overflow: bool) -> Result<Tree, &'static str> {
        if overflow {
            self.complete_fork(dev, &mut fork, id, 0)?;
        }
        let head = self.read_fork(dev, &fork, 0, 512)?;
        if head.len() < 512 || head[8] != 1 {
            return Err("HFS+: bad B-tree header node");
        }
        let node_size = be16(&head, 14 + 18) as usize;
        if !(512..=32768).contains(&node_size) || !node_size.is_power_of_two() {
            return Err("HFS+: bad B-tree node size");
        }
        Ok(Tree { fork, node_size, root: be32(&head, 14 + 2) })
    }

    /// Bytes `off .. off + len` of a fork.
    fn read_fork(&self, dev: &mut dyn BlockDevice, fork: &Fork, off: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let end = (off + len as u64).min(fork.size);
        let mut out = Vec::with_capacity(end.saturating_sub(off) as usize);
        let mut at = off;
        let mut base = 0u64; // first byte of the current extent within the fork
        for &(s, n) in &fork.extents {
            let bytes = n as u64 * self.block;
            if at < end && at < base + bytes {
                let within = at - base;
                let take = (bytes - within).min(end - at);
                if (s as u64 + n as u64) > self.blocks {
                    return Err("HFS+: extent past the end of the volume");
                }
                out.extend_from_slice(&self.read(dev, s as u64 * self.block + within, take as usize)?);
                at += take;
            }
            base += bytes;
        }
        if at < end {
            return Err("HFS+: fork shorter than its size");
        }
        Ok(out)
    }

    fn node(&self, dev: &mut dyn BlockDevice, tree: &Tree, n: u32) -> Result<Vec<u8>, &'static str> {
        let b = self.read_fork(dev, &tree.fork, n as u64 * tree.node_size as u64, tree.node_size)?;
        if b.len() != tree.node_size {
            return Err("HFS+: node past the end of its tree");
        }
        Ok(b)
    }

    /// Record `i` of a node (bytes between its offset and the next one).
    fn record(node: &[u8], i: usize) -> Option<&[u8]> {
        let ns = node.len();
        let count = be16(node, 10) as usize;
        if i >= count {
            return None;
        }
        let a = be16(node, ns - 2 * (i + 1)) as usize;
        let b = be16(node, ns - 2 * (i + 2)) as usize;
        (a >= 14 && a < b && b <= ns).then(|| &node[a..b])
    }

    /// The first leaf node that may hold keys starting with `id` (the
    /// catalog's parent id or the extents file's file id).
    fn first_leaf(&self, dev: &mut dyn BlockDevice, tree: &Tree, id: u32, key_id: fn(&[u8]) -> u32) -> Result<u32, &'static str> {
        let mut n = tree.root;
        for _ in 0..16 {
            if n == 0 {
                return Ok(0);
            }
            let node = self.node(dev, tree, n)?;
            match node[8] as i8 {
                -1 => return Ok(n),
                0 => {
                    // the last index record whose key is below the id (its
                    // child may end with the id's first keys), else the
                    // first; the leaf scan skips smaller keys
                    let mut pick = None;
                    let mut i = 0;
                    while let Some(r) = Self::record(&node, i) {
                        let kl = be16(r, 0) as usize;
                        if r.len() < kl + 6 {
                            return Err("HFS+: bad index record");
                        }
                        if key_id(r) < id || pick.is_none() {
                            pick = Some(be32(r, 2 + kl));
                        } else {
                            break;
                        }
                        i += 1;
                    }
                    n = pick.ok_or("HFS+: empty index node")?;
                }
                _ => return Err("HFS+: unexpected node kind"),
            }
        }
        Err("HFS+: B-tree too deep")
    }

    /// Every catalog leaf record whose parent is `parent` (thread included).
    fn records(&self, dev: &mut dyn BlockDevice, parent: u32) -> Result<Vec<Rec>, &'static str> {
        let mut out = Vec::new();
        let mut n = self.first_leaf(dev, &self.catalog, parent, cat_parent)?;
        for _ in 0..self.catalog.nodes() {
            if n == 0 {
                break;
            }
            let node = self.node(dev, &self.catalog, n)?;
            let mut i = 0;
            while let Some(r) = Self::record(&node, i) {
                i += 1;
                let kl = be16(r, 0) as usize;
                if kl < 6 || r.len() < 2 + kl {
                    continue;
                }
                let p = be32(r, 2);
                if p > parent {
                    return Ok(out);
                }
                if p < parent {
                    continue;
                }
                let data = &r[2 + kl..];
                // folder, file, and the threads that lead back to them
                let least = match data.get(..2).map(|k| be16(k, 0)) {
                    Some(1) => 88,
                    Some(2) => 248,
                    Some(_) => 2,
                    None => continue,
                };
                if data.len() < least {
                    return Err("HFS+: a catalog record cut short");
                }
                out.push(Rec { parent: p, name: utf16_name(&r[6..2 + kl]), data: data.to_vec() });
            }
            n = be32(&node, 0);
        }
        Ok(out)
    }

    /// Adds a fork's extents beyond the first eight from the overflow tree
    /// (`kind` 0 is a file's data, 0xFF its resource fork).
    fn complete_fork(&self, dev: &mut dyn BlockDevice, fork: &mut Fork, id: u32, kind: u8) -> Result<(), &'static str> {
        let have: u64 = fork.extents.iter().map(|e| e.1 as u64).sum();
        if have * self.block >= fork.size || fork.extents.len() < 8 {
            return Ok(());
        }
        let mut more: Vec<(u32, Vec<(u32, u32)>)> = Vec::new();
        let mut n = self.first_leaf(dev, &self.extents, id, ext_file)?;
        for _ in 0..self.extents.nodes() {
            if n == 0 {
                break;
            }
            let node = self.node(dev, &self.extents, n)?;
            let mut i = 0;
            let mut past = false;
            while let Some(r) = Self::record(&node, i) {
                i += 1;
                if r.len() < 12 + 64 || be16(r, 0) != 10 {
                    continue;
                }
                let (fork_type, file, first) = (r[2], be32(r, 4), be32(r, 8));
                if file > id {
                    past = true;
                    break;
                }
                if file == id && fork_type == kind {
                    let mut ex = Vec::new();
                    for j in 0..8 {
                        let (s, c) = (be32(r, 12 + j * 8), be32(r, 16 + j * 8));
                        if c != 0 {
                            ex.push((s, c));
                        }
                    }
                    more.push((first, ex));
                }
            }
            if past {
                break;
            }
            n = be32(&node, 0);
        }
        more.sort_by_key(|m| m.0);
        for (_, ex) in more {
            fork.extents.extend(ex);
        }
        Ok(())
    }

    /// The catalog record of a path: (name, data); the root is (2, "").
    fn lookup(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(String, Vec<u8>), &'static str> {
        let mut folder = ROOT;
        let mut found: Option<(String, Vec<u8>)> = None;
        let comps = fs::components(path);
        for (i, c) in comps.iter().enumerate() {
            let recs = self.records(dev, folder)?;
            let live: Vec<&Rec> = recs.iter().filter(|r| !r.name.is_empty() && matches!(be16(&r.data, 0), 1 | 2)).collect();
            let r = live
                .iter()
                .find(|r| r.name == *c)
                .or_else(|| if self.hfsx { None } else { live.iter().find(|r| fs::same_name(&r.name, c)) })
                .ok_or("not found")?;
            let is_dir = be16(&r.data, 0) == 1;
            if i + 1 < comps.len() {
                if !is_dir {
                    return Err("not a folder");
                }
                folder = be32(&r.data, 8);
            }
            found = Some((r.name.clone(), r.data.clone()));
        }
        found.ok_or("the root has no record")
    }

    /// The extended attribute `name` of a file.
    fn attribute(&self, dev: &mut dyn BlockDevice, id: u32, name: &str) -> Result<Option<Vec<u8>>, &'static str> {
        let Some(tree) = &self.attributes else { return Ok(None) };
        let mut n = self.first_leaf(dev, tree, id, ext_file)?;
        for _ in 0..tree.nodes() {
            if n == 0 {
                break;
            }
            let node = self.node(dev, tree, n)?;
            let mut i = 0;
            while let Some(r) = Self::record(&node, i) {
                i += 1;
                let kl = be16(r, 0) as usize;
                if kl < 12 || r.len() < 2 + kl + 16 {
                    continue;
                }
                let file = be32(r, 4);
                if file > id {
                    return Ok(None);
                }
                let chars = be16(r, 12) as usize;
                if file != id || 12 + 2 * chars > kl || !(0..chars).map(|c| be16(r, 14 + 2 * c)).eq(name.encode_utf16()) {
                    continue;
                }
                let d = &r[2 + kl..];
                return match be32(d, 0) {
                    0x10 => Ok(Some(d.get(16..16 + be32(d, 12) as usize).ok_or("HFS+: an attribute longer than its record")?.to_vec())),
                    0x20 if d.len() >= 8 + 80 => {
                        let fork = fork_at(d, 8);
                        if fork.size > 1 << 20 {
                            return Err("HFS+: an attribute too large to read");
                        }
                        self.read_fork(dev, &fork, 0, fork.size as usize).map(Some)
                    }
                    _ => Err("HFS+: an attribute of an unknown kind"),
                };
            }
            n = be32(&node, 0);
        }
        Ok(None)
    }

    /// The record that has a file's contents: its own, or for a hard link that
    /// of its inode.
    fn inode(&self, dev: &mut dyn BlockDevice, data: &[u8]) -> Result<Vec<u8>, &'static str> {
        if data.len() < 248 || be16(data, 0) != 2 {
            return Err("that is not a file");
        }
        if &data[48..52] == b"hlnk" && &data[52..56] == b"hfs+" {
            let folder = self.private.ok_or("HFS+: a hard link without the private data folder")?;
            let want = alloc::format!("iNode{}", be32(data, 44));
            let inode = self.records(dev, folder)?.into_iter().find(|r| r.name == want).ok_or("HFS+: the hard link's inode is missing")?;
            if inode.data.len() < 248 || be16(&inode.data, 0) != 2 {
                return Err("HFS+: the hard link's inode is not a file");
            }
            return Ok(inode.data);
        }
        Ok(data.to_vec())
    }

    /// The data or resource fork of a file, by the record `inode` found.
    fn fork(&self, dev: &mut dyn BlockDevice, inode: &[u8], resource: bool) -> Result<Fork, &'static str> {
        let (at, kind) = if resource { (168, 0xFF) } else { (88, 0) };
        let mut fork = fork_at(inode, at);
        self.complete_fork(dev, &mut fork, be32(inode, 8), kind)?;
        Ok(fork)
    }

    /// How macOS compressed the file, if it did.
    fn packed(&self, dev: &mut dyn BlockDevice, inode: &[u8]) -> Result<Option<Packed>, &'static str> {
        if inode[32 + 9] & UF_COMPRESSED == 0 {
            return Ok(None);
        }
        self.attribute(dev, be32(inode, 8), "com.apple.decmpfs")?.map(|a| Packed::parse(&a)).transpose()
    }

    fn size(&self, dev: &mut dyn BlockDevice, data: &[u8], resource: bool) -> Result<u64, &'static str> {
        let inode = self.inode(dev, data)?;
        match self.packed(dev, &inode)? {
            Some(packed) if !resource => Ok(packed.size),
            _ => Ok(be64(&inode, if resource { 168 } else { 88 })),
        }
    }

    fn entry(&self, dev: &mut dyn BlockDevice, name: String, data: &[u8]) -> DirEntry {
        let dir = be16(data, 0) == 1;
        let size = if dir { 0 } else { self.size(dev, data, false).unwrap_or(0) };
        let (date, time) = fs::fat_stamp(be32(data, 16) as i64 - EPOCH);
        DirEntry { name, is_dir: dir, size, cluster: 0, date, time }
    }
}

fn cat_parent(r: &[u8]) -> u32 {
    be32(r, 2)
}
fn ext_file(r: &[u8]) -> u32 {
    be32(r, 4)
}

/// The journal's checksum.
fn checksum(bytes: &[u8]) -> u32 {
    !bytes.iter().fold(0u32, |sum, &b| sum << 8 ^ sum.wrapping_add(b as u32))
}

/// A length-prefixed big-endian UTF-16 name, composed (NFC).
fn utf16_name(b: &[u8]) -> String {
    if b.len() < 2 {
        return String::new();
    }
    let n = (be16(b, 0) as usize).min((b.len() - 2) / 2);
    let units: Vec<u16> = (0..n).map(|i| be16(b, 2 + i * 2)).collect();
    let s = fs::utf16(&units);
    // ':' is stored for '/' (the Finder's separator)
    s.nfc().map(|c| if c == '/' { ':' } else { c }).collect()
}

/// Names the system keeps out of listings: the hard-link folders and the
/// journal files.
fn hidden(name: &str, parent: u32) -> bool {
    name.starts_with('\0') || (parent == ROOT && matches!(name, ".journal" | ".journal_info_block" | ".HFS+ Private Directory Data\r" | ".Trashes" | ".fseventsd"))
}

impl FileSystem for HfsPlus {
    fn kind_name(&self) -> &'static str {
        if self.hfsx { "HFSX" } else { "HFS+" }
    }
    fn label(&self) -> Option<String> {
        Some(self.label.clone()).filter(|l| !l.is_empty())
    }
    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let folder = if fs::components(path).is_empty() {
            ROOT
        } else {
            let (_, data) = self.lookup(dev, path)?;
            if be16(&data, 0) != 1 {
                return Err("not a folder");
            }
            be32(&data, 8)
        };
        let mut out = Vec::new();
        for r in self.records(dev, folder)? {
            if r.name.is_empty() || !matches!(be16(&r.data, 0), 1 | 2) || hidden(&r.name, r.parent) {
                continue;
            }
            out.push(self.entry(dev, r.name, &r.data));
        }
        Ok(out)
    }
    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        if fs::components(path).is_empty() {
            return Ok(fs::root_entry());
        }
        if let Some(file) = path.strip_suffix(RESOURCE) {
            let (_, data) = self.lookup(dev, file)?;
            let size = self.size(dev, &data, true)?;
            return Ok(DirEntry { size, ..self.entry(dev, "rsrc".into(), &data) });
        }
        let (name, data) = self.lookup(dev, path)?;
        Ok(self.entry(dev, name, &data))
    }
    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let (path, resource) = path.strip_suffix(RESOURCE).map_or((path, false), |file| (file, true));
        let (_, data) = self.lookup(dev, path).map_err(|_| "file not found")?;
        if be16(&data, 0) == 1 {
            return Err("that is a folder");
        }
        let inode = self.inode(dev, &data)?;
        if !resource {
            if let Some(packed) = self.packed(dev, &inode)? {
                let fork = self.fork(dev, &inode, true)?;
                let mut kept = self.kept.lock();
                if kept.0 != be32(&inode, 8) {
                    *kept = (be32(&inode, 8), None);
                }
                return packed.read(offset, len, &mut kept.1, &mut |at, n| self.read_fork(dev, &fork, at, n));
            }
        }
        let fork = self.fork(dev, &inode, resource)?;
        if offset >= fork.size {
            return Ok(Vec::new());
        }
        self.read_fork(dev, &fork, offset, len)
    }
    fn free_bytes(&self, _dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        Ok(self.free * self.block)
    }
}
