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
//! private data folder, which is hidden like the journal files. Not read:
//! files compressed by macOS (decmpfs, the UF_COMPRESSED flag), resource
//! forks, the HFS wrapper around an embedded HFS+ volume. A journaled volume
//! is read as it is (a journal with unreplayed transactions is not applied).
//! Nothing is written.

use alloc::{string::String, vec::Vec};
use unicode_normalization::UnicodeNormalization;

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
/// Seconds between 1904-01-01 (HFS) and 1970-01-01.
const EPOCH: i64 = 2_082_844_800;
const UF_COMPRESSED: u8 = 0x20;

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
    journaled: bool,
    extents: Tree,
    catalog: Tree,
    label: String,
    /// Folder id of "\0\0\0\0HFS+ Private Data" (hard link inodes), if any.
    private: Option<u32>,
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
            free: be32(&h, 0x30) as u64,
            hfsx,
            journaled: be32(&h, 4) & (1 << 13) != 0,
            extents: Tree { fork: fork_at(&h, 0xC0), node_size: 0, root: 0 },
            catalog: Tree { fork: fork_at(&h, 0x110), node_size: 0, root: 0 },
            label: String::new(),
            private: None,
        };
        v.extents = v.open_tree(dev, fork_at(&h, 0xC0), EXTENTS_FILE, false)?;
        v.catalog = v.open_tree(dev, fork_at(&h, 0x110), CATALOG_FILE, true)?;
        // the root's thread record carries the volume name
        if let Some(r) = v.records(dev, ROOT)?.into_iter().find(|r| r.name.is_empty()) {
            if r.data.len() >= 10 && matches!(be16(&r.data, 0), 3) {
                v.label = utf16_name(&r.data[8..]);
            }
        }
        v.private = v.records(dev, ROOT)?.iter().find(|r| r.name == "\0\0\0\0HFS+ Private Data" && be16(&r.data, 0) == 1).map(|r| be32(&r.data, 8));
        if v.journaled {
            crate::println!("[hfs+] {}: journaled volume, read as it is (the journal is not replayed)", v.label);
        }
        Ok(v)
    }

    fn open_tree(&self, dev: &mut dyn BlockDevice, mut fork: Fork, id: u32, overflow: bool) -> Result<Tree, &'static str> {
        if overflow {
            self.complete_fork(dev, &mut fork, id)?;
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
                out.extend_from_slice(&fs::read_bytes(dev, self.start + s as u64 * self.block + within, take as usize)?);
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
        let mut guard = 0;
        while n != 0 && guard < 1 << 20 {
            guard += 1;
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
                let name = utf16_name(&r[6..2 + kl]);
                out.push(Rec { parent: p, name, data: r[2 + kl..].to_vec() });
            }
            n = be32(&node, 0);
        }
        Ok(out)
    }

    /// Adds a fork's extents beyond the first eight from the overflow tree.
    fn complete_fork(&self, dev: &mut dyn BlockDevice, fork: &mut Fork, id: u32) -> Result<(), &'static str> {
        let have: u64 = fork.extents.iter().map(|e| e.1 as u64).sum();
        if have * self.block >= fork.size || fork.extents.len() < 8 {
            return Ok(());
        }
        let mut more: Vec<(u32, Vec<(u32, u32)>)> = Vec::new();
        let mut n = self.first_leaf(dev, &self.extents, id, ext_file)?;
        while n != 0 {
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
                if file == id && fork_type == 0 {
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

    /// A file's data fork (a hard link followed to its inode).
    fn data_fork(&self, dev: &mut dyn BlockDevice, data: &[u8]) -> Result<Fork, &'static str> {
        if data.len() < 248 || be16(data, 0) != 2 {
            return Err("that is not a file");
        }
        if &data[64..68] == b"hlnk" && &data[68..72] == b"hfs+" {
            let folder = self.private.ok_or("HFS+: a hard link without the private data folder")?;
            let want = alloc::format!("iNode{}", be32(data, 44));
            let inode = self.records(dev, folder)?.into_iter().find(|r| r.name == want).ok_or("HFS+: the hard link's inode is missing")?;
            return self.data_fork(dev, &inode.data);
        }
        if data[32 + 9] & UF_COMPRESSED != 0 {
            return Err("HFS+: the file is compressed by macOS (decmpfs), which is not read");
        }
        let mut fork = fork_at(data, 88);
        self.complete_fork(dev, &mut fork, be32(data, 8))?;
        Ok(fork)
    }

    fn entry(&self, dev: &mut dyn BlockDevice, name: String, data: &[u8]) -> DirEntry {
        let dir = be16(data, 0) == 1;
        let size = if dir { 0 } else { self.data_fork(dev, data).map(|f| f.size).unwrap_or(0) };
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
        let (name, data) = self.lookup(dev, path)?;
        Ok(self.entry(dev, name, &data))
    }
    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let (_, data) = self.lookup(dev, path).map_err(|_| "file not found")?;
        if be16(&data, 0) == 1 {
            return Err("that is a folder");
        }
        let fork = self.data_fork(dev, &data)?;
        if offset >= fork.size {
            return Ok(Vec::new());
        }
        self.read_fork(dev, &fork, offset, len)
    }
    fn free_bytes(&self, _dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        Ok(self.free * self.block)
    }
}
