//! ext2 / ext3 / ext4, read-only: Linux partitions (a Raspberry Pi OS card's
//! root filesystem, a dual-boot laptop's Linux disk).
//!
//! Superblock at byte 1024, block groups with their descriptors (32 bytes,
//! 64 with the 64bit feature; META_BG places them per meta group), inodes in
//! each group's table. File data through an extent tree (ext4) or the
//! direct / indirect block map (ext2/3); holes and uninitialized extents read
//! as zeros. Directories are read linearly -- an htree directory keeps its
//! entries readable that way -- and inline data (small files and folders in
//! the inode itself) is understood. A journal needing recovery (the disk was
//! not unmounted cleanly) is replayed **in memory** (since 2026-12-16): the
//! committed transactions' blocks, minus revoked ones, overlay what is on
//! disk, so files Linux had committed but not yet written home are seen; the
//! disk itself is not changed (`replay_journal`).
//!
//! Writing (since 2026-12-20) lives in `ext4_write.rs`: files, folders and
//! renames with every bitmap, count and checksum kept, while the journal is
//! clean and the volume uses only features the writer knows.

use alloc::collections::BTreeMap;
use alloc::{string::String, vec, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, le16, le32, FileSystem};

#[path = "ext4_write.rs"]
mod write;

const INCOMPAT_FILETYPE: u32 = 0x2;
const INCOMPAT_RECOVER: u32 = 0x4;
const INCOMPAT_META_BG: u32 = 0x10;
const INCOMPAT_64BIT: u32 = 0x80;
/// What this reader understands (anything else refuses the mount):
/// compression 0x1 and dirdata 0x1000 are the ones left out.
const INCOMPAT_KNOWN: u32 = 0x2 | 0x4 | 0x8 | 0x10 | 0x40 | 0x80 | 0x100 | 0x200 | 0x400 | 0x2000 | 0x4000 | 0x8000 | 0x10000 | 0x20000;
const FLAG_EXTENTS: u32 = 0x80000;
const FLAG_INLINE: u32 = 0x1000_0000;

pub struct Ext {
    start: u64,
    block: u64,
    first_data_block: u64,
    blocks_count: u64,
    inodes_per_group: u32,
    blocks_per_group: u64,
    inode_size: u64,
    desc_size: u64,
    incompat: u32,
    first_meta_bg: u64,
    free_blocks: u64,
    groups: u64,
    label: String,
    kind: &'static str,
    /// Blocks a replayed journal holds newer copies of (block -> contents).
    overlay: BTreeMap<u64, Vec<u8>>,
    /// How many journal transactions were replayed.
    pub replayed: usize,
    ro_compat: u32,
    /// The metadata checksum seed (CRC-32C of the UUID, or the stored one).
    seed: u32,
    uuid: [u8; 16],
    first_ino: u32,
    /// Why the volume stays read-only (None = writable).
    refusal: Option<&'static str>,
}

/// The most memory a replayed journal may hold (blocks overlaying the disk);
/// past it the journal is not replayed and the disk is read as it is.
const OVERLAY_MAX: usize = 32 << 20;

/// Big-endian u32 (jbd2 is big-endian; ext4 itself little).
fn be32(b: &[u8], at: usize) -> u32 {
    u32::from_be_bytes([b[at], b[at + 1], b[at + 2], b[at + 3]])
}

struct Inode {
    mode: u16,
    size: u64,
    mtime: u32,
    flags: u32,
    block: [u8; 60],
}

impl Inode {
    fn is_dir(&self) -> bool {
        self.mode & 0xF000 == 0x4000
    }
}

impl Ext {
    pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Result<Self, &'static str> {
        let start = start_lba * SECTOR_SIZE as u64;
        let sb = fs::read_bytes(dev, start + 1024, 1024)?;
        if le16(&sb, 56) != 0xEF53 {
            return Err("not ext2/3/4");
        }
        let log = le32(&sb, 24);
        if log > 6 {
            return Err("ext: bad block size");
        }
        let block = 1024u64 << log;
        let rev = le32(&sb, 76);
        let inode_size = if rev == 0 { 128 } else { le16(&sb, 88) as u64 };
        let compat = le32(&sb, 92);
        let incompat = if rev == 0 { 0 } else { le32(&sb, 96) };
        if incompat & !INCOMPAT_KNOWN != 0 {
            return Err("ext: the filesystem uses features this reader does not know");
        }
        let desc_size = if incompat & INCOMPAT_64BIT != 0 { (le16(&sb, 254) as u64).max(32) } else { 32 };
        let mut blocks_count = le32(&sb, 4) as u64;
        let mut free_blocks = le32(&sb, 12) as u64;
        if incompat & INCOMPAT_64BIT != 0 {
            blocks_count |= (le32(&sb, 0x150) as u64) << 32;
            free_blocks |= (le32(&sb, 0x158) as u64) << 32;
        }
        let blocks_per_group = le32(&sb, 32) as u64;
        let inodes_per_group = le32(&sb, 40);
        if blocks_per_group == 0 || inodes_per_group == 0 || inode_size < 128 || !inode_size.is_power_of_two() || inode_size > block {
            return Err("ext: bad superblock");
        }
        let first_data_block = le32(&sb, 20) as u64;
        let groups = (blocks_count - first_data_block).div_ceil(blocks_per_group);
        let name = &sb[120..136];
        let label = String::from_utf8_lossy(&name[..name.iter().position(|&b| b == 0).unwrap_or(16)]).into_owned();
        let ro_compat = le32(&sb, 100);
        let kind = if incompat & (0x40 | 0x80 | 0x200) != 0 || ro_compat & (0x8 | 0x20 | 0x400) != 0 {
            "ext4"
        } else if compat & 0x4 != 0 {
            "ext3"
        } else {
            "ext2"
        };
        let first_meta_bg = le32(&sb, 0x104) as u64;
        let mut uuid = [0u8; 16];
        uuid.copy_from_slice(&sb[0x68..0x78]);
        let seed = if incompat & 0x2000 != 0 { le32(&sb, 0x270) } else { write::crc32c(!0, &uuid) };
        let first_ino = if rev == 0 { 11 } else { le32(&sb, 84) };
        let refusal = write::write_refusal(&sb, incompat, block);
        let mut ext = Ext {
            start, block, first_data_block, blocks_count, inodes_per_group, blocks_per_group, inode_size, desc_size, incompat,
            first_meta_bg, free_blocks, groups, label, kind, overlay: BTreeMap::new(), replayed: 0,
            ro_compat, seed, uuid, first_ino, refusal,
        };
        if incompat & INCOMPAT_RECOVER != 0 && compat & 0x4 != 0 {
            let journal = le32(&sb, 224);
            match ext.replay_journal(dev, journal) {
                Ok((transactions, blocks)) => {
                    ext.replayed = transactions;
                    crate::println!("[ext] the disk was not unmounted cleanly: {} journal transaction(s) replayed in memory ({} block(s)); the disk is unchanged", transactions, blocks)
                }
                Err(e) => {
                    ext.overlay.clear();
                    crate::println!("[ext] the journal needs recovery but was not replayed ({}); reading what is on disk", e)
                }
            }
        }
        Ok(ext)
    }

    /// Drops the replayed journal: reads see the disk as it is (the
    /// self-test's negative control).
    pub fn forget_replay(&mut self) {
        self.overlay.clear();
    }

    /// Bytes `len` at byte `pos` of the filesystem, through the replayed
    /// journal's blocks where it has newer copies.
    fn read_at(&self, dev: &mut dyn BlockDevice, pos: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        if self.overlay.is_empty() {
            return fs::read_bytes(dev, self.start + pos, len);
        }
        let mut out = Vec::with_capacity(len);
        let end = pos + len as u64;
        let mut at = pos;
        while at < end {
            let b = at / self.block;
            let within = (at % self.block) as usize;
            let n = ((self.block - within as u64).min(end - at)) as usize;
            match self.overlay.get(&b) {
                Some(copy) => out.extend_from_slice(&copy[within..within + n]),
                None => {
                    // the disk up to the next overlaid block, in one read
                    let mut stop = (b + 1) * self.block;
                    while stop < end && !self.overlay.contains_key(&(stop / self.block)) {
                        stop += self.block;
                    }
                    let stop = stop.min(end);
                    out.extend_from_slice(&fs::read_bytes(dev, self.start + at, (stop - at) as usize)?);
                    at = stop;
                    continue;
                }
            }
            at += n as u64;
        }
        Ok(out)
    }

    fn read_block_bytes(&self, dev: &mut dyn BlockDevice, block: u64, off: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        if block >= self.blocks_count {
            return Err("ext: block number past the end");
        }
        self.read_at(dev, block * self.block + off, len)
    }

    /// Replays the jbd2 journal in inode `inum` into `overlay`, as e2fsck's
    /// recovery does: a scan for the committed transactions from the journal
    /// superblock's start, a pass collecting revoked blocks, then each
    /// committed transaction's blocks in order (a later copy wins; a block
    /// revoked by its own or a later transaction is skipped; an escaped
    /// block gets its magic number back). Checksums are not verified.
    /// Returns (transactions, distinct blocks).
    fn replay_journal(&mut self, dev: &mut dyn BlockDevice, inum: u32) -> Result<(usize, usize), &'static str> {
        const MAGIC: u32 = 0xC03B_3998;
        let ino = self.inode(dev, inum)?;
        let bs = self.block as usize;
        let jsb = self.read_data(dev, &ino, 0, self.block)?;
        if jsb.len() < 64 || be32(&jsb, 0) != MAGIC || !matches!(be32(&jsb, 4), 3 | 4) {
            return Err("no jbd2 superblock");
        }
        if be32(&jsb, 12) as usize != bs {
            return Err("the journal's block size differs");
        }
        let maxlen = be32(&jsb, 16) as u64;
        let first = be32(&jsb, 20) as u64;
        let mut seq = be32(&jsb, 24);
        let start = be32(&jsb, 28) as u64;
        if start == 0 {
            return Ok((0, 0));
        }
        let incompat = if be32(&jsb, 4) == 4 { be32(&jsb, 40) } else { 0 };
        let (revoke, bit64, csum2, csum3) = (incompat & 1 != 0, incompat & 2 != 0, incompat & 8 != 0, incompat & 0x10 != 0);
        let tag_bytes = if csum3 { 16 } else { (if bit64 { 12 } else { 8 }) + if csum2 { 2 } else { 0 } };
        let tail = if csum2 || csum3 { 4 } else { 0 };
        if first == 0 || first >= maxlen || start >= maxlen || maxlen > ino.size / self.block {
            return Err("bad journal geometry");
        }
        let next = |b: u64| if b + 1 >= maxlen { first } else { b + 1 };
        let jblock = |me: &Self, dev: &mut dyn BlockDevice, b: u64| me.read_data(dev, &ino, b * me.block, me.block);

        // (blocknr, flags) of a descriptor's tags
        let tags_of = |d: &[u8]| -> Vec<(u64, u32)> {
            let mut out = Vec::new();
            let mut at = 12;
            while at + tag_bytes <= bs - tail {
                let low = be32(d, at) as u64;
                let (flags, high) = if csum3 {
                    (be32(d, at + 4), if bit64 { be32(d, at + 8) as u64 } else { 0 })
                } else {
                    (u16::from_be_bytes([d[at + 6], d[at + 7]]) as u32, if bit64 { be32(d, at + 8) as u64 } else { 0 })
                };
                out.push((high << 32 | low, flags));
                at += tag_bytes;
                if flags & 2 == 0 {
                    at += 16; // the UUID of a tag without SAME_UUID
                }
                if flags & 8 != 0 {
                    break; // LAST_TAG
                }
            }
            out
        };

        // pass 1: how far the committed transactions reach
        let (first_seq, mut b, mut end_seq, mut steps) = (seq, start, seq, 0u64);
        loop {
            if steps > maxlen {
                break;
            }
            let h = jblock(self, dev, b)?;
            if be32(&h, 0) != MAGIC || be32(&h, 8) != seq {
                break;
            }
            steps += 1;
            match be32(&h, 4) {
                1 => {
                    for _ in tags_of(&h) {
                        b = next(b);
                        steps += 1;
                    }
                    b = next(b);
                }
                2 => {
                    seq = seq.wrapping_add(1);
                    end_seq = seq;
                    b = next(b);
                }
                5 => b = next(b),
                _ => break,
            }
        }
        if end_seq == first_seq {
            return Ok((0, 0));
        }

        // pass 2: revoked blocks -> the newest transaction revoking each
        let mut revoked: BTreeMap<u64, u32> = BTreeMap::new();
        let walk = |me: &mut Self, dev: &mut dyn BlockDevice, replay: bool, revoked: &mut BTreeMap<u64, u32>| -> Result<usize, &'static str> {
            let (mut b, mut seq, mut blocks) = (start, first_seq, 0usize);
            while seq != end_seq {
                let h = jblock(me, dev, b)?;
                if be32(&h, 0) != MAGIC || be32(&h, 8) != seq {
                    return Err("the journal changed under the scan");
                }
                match be32(&h, 4) {
                    1 => {
                        for (target, flags) in tags_of(&h) {
                            b = next(b);
                            if !replay {
                                continue;
                            }
                            if revoked.get(&target).is_some_and(|&r| r.wrapping_sub(seq) as i32 >= 0) {
                                continue;
                            }
                            let mut data = jblock(me, dev, b)?;
                            if flags & 1 != 0 {
                                data[..4].copy_from_slice(&MAGIC.to_be_bytes()); // ESCAPE
                            }
                            if target < me.blocks_count {
                                if !me.overlay.contains_key(&target) {
                                    blocks += 1;
                                    if blocks * bs > OVERLAY_MAX {
                                        return Err("more than 32 MiB to replay");
                                    }
                                }
                                me.overlay.insert(target, data);
                            }
                        }
                        b = next(b);
                    }
                    2 => {
                        seq = seq.wrapping_add(1);
                        b = next(b);
                    }
                    5 => {
                        if !replay && revoke {
                            let used = (be32(&h, 12) as usize).min(bs);
                            let width = if bit64 { 8 } else { 4 };
                            let mut at = 16;
                            while at + width <= used {
                                let target = if bit64 { (be32(&h, at) as u64) << 32 | be32(&h, at + 4) as u64 } else { be32(&h, at) as u64 };
                                let e = revoked.entry(target).or_insert(seq);
                                if seq.wrapping_sub(*e) as i32 > 0 {
                                    *e = seq;
                                }
                                at += width;
                            }
                        }
                        b = next(b);
                    }
                    _ => return Err("an unknown journal block"),
                }
            }
            Ok(blocks)
        };
        walk(self, dev, false, &mut revoked)?;
        let blocks = walk(self, dev, true, &mut revoked)?;
        Ok((end_seq.wrapping_sub(first_seq) as usize, blocks))
    }

    /// Where group `g`'s descriptor lives.
    fn desc_location(&self, g: u64) -> u64 {
        let per_block = self.block / self.desc_size;
        let gdt = self.first_data_block + 1;
        if self.incompat & INCOMPAT_META_BG != 0 && g / per_block >= self.first_meta_bg {
            // with META_BG each meta group's descriptors are in its own
            // first block (backups in the 2nd and last group)
            let meta = g / per_block;
            let first_group = meta * per_block;
            let base = self.first_data_block + first_group * self.blocks_per_group;
            // the group's block bitmap etc. follow a superblock copy when
            // the group has one; descriptors sit right after it
            let has_sb = Self::has_super(first_group);
            (base + if has_sb { 1 } else { 0 }) * self.block + (g % per_block) * self.desc_size
        } else {
            gdt * self.block + g * self.desc_size
        }
    }

    fn has_super(g: u64) -> bool {
        // sparse_super: groups 0, 1 and powers of 3, 5, 7
        if g <= 1 {
            return true;
        }
        for p in [3u64, 5, 7] {
            let mut x = p;
            while x < g {
                x *= p;
            }
            if x == g {
                return true;
            }
        }
        false
    }

    fn inode(&self, dev: &mut dyn BlockDevice, n: u32) -> Result<Inode, &'static str> {
        if n == 0 {
            return Err("ext: inode 0");
        }
        let g = ((n - 1) / self.inodes_per_group) as u64;
        if g >= self.groups {
            return Err("ext: inode number past the end");
        }
        let idx = ((n - 1) % self.inodes_per_group) as u64;
        let d = self.read_at(dev, self.desc_location(g), self.desc_size as usize)?;
        let mut table = le32(&d, 8) as u64;
        if self.desc_size >= 64 {
            table |= (le32(&d, 0x28) as u64) << 32;
        }
        let raw = self.read_block_bytes(dev, table, idx * self.inode_size, 128)?;
        let mut block = [0u8; 60];
        block.copy_from_slice(&raw[40..100]);
        Ok(Inode {
            mode: le16(&raw, 0),
            size: le32(&raw, 4) as u64 | (le32(&raw, 108) as u64) << 32,
            mtime: le32(&raw, 16),
            flags: le32(&raw, 32),
            block,
        })
    }

    /// Physical runs (logical block, physical block, count, initialized)
    /// covering logical blocks `lb0 .. lb1` of the inode, from its extent tree.
    fn extent_runs(&self, dev: &mut dyn BlockDevice, node: &[u8], lb0: u64, lb1: u64, out: &mut Vec<(u64, u64, u64, bool)>, depth_left: u32) -> Result<(), &'static str> {
        if le16(node, 0) != 0xF30A {
            return Err("ext: bad extent header");
        }
        let entries = le16(node, 2) as usize;
        let depth = le16(node, 6);
        if 12 + entries * 12 > node.len() || depth_left == 0 {
            return Err("ext: bad extent node");
        }
        for i in 0..entries {
            let e = &node[12 + i * 12..24 + i * 12];
            let first = le32(e, 0) as u64;
            if depth == 0 {
                let raw = le16(e, 4) as u64;
                let (len, init) = if raw > 32768 { (raw - 32768, false) } else { (raw, true) };
                let phys = (le16(e, 6) as u64) << 32 | le32(e, 8) as u64;
                if first + len > lb0 && first < lb1 {
                    out.push((first, phys, len, init));
                }
            } else {
                // an index entry covers up to the next entry's first block
                let next = if i + 1 < entries { le32(&node[24 + i * 12..], 0) as u64 } else { u64::MAX };
                if next <= lb0 || first >= lb1 {
                    continue;
                }
                let leaf = (le16(e, 8) as u64) << 32 | le32(e, 4) as u64;
                let child = self.read_block_bytes(dev, leaf, 0, self.block as usize)?;
                self.extent_runs(dev, &child, lb0, lb1, out, depth_left - 1)?;
            }
        }
        Ok(())
    }

    /// The physical block of logical block `lb` through the ext2/3 block map
    /// (0 = hole).
    fn map_block(&self, dev: &mut dyn BlockDevice, ino: &Inode, lb: u64) -> Result<u64, &'static str> {
        let per = self.block / 4;
        let direct = |i: usize| le32(&ino.block, i * 4) as u64;
        if lb < 12 {
            return Ok(direct(lb as usize));
        }
        let mut lb = lb - 12;
        let chain = |root: u64, levels: u32, mut idx: u64, dev: &mut dyn BlockDevice| -> Result<u64, &'static str> {
            let mut b = root;
            for l in (0..levels).rev() {
                if b == 0 {
                    return Ok(0);
                }
                let span = per.pow(l);
                let slot = idx / span;
                idx %= span;
                let raw = self.read_block_bytes(dev, b, slot * 4, 4)?;
                b = le32(&raw, 0) as u64;
            }
            Ok(b)
        };
        if lb < per {
            return chain(direct(12), 1, lb, dev);
        }
        lb -= per;
        if lb < per * per {
            return chain(direct(13), 2, lb, dev);
        }
        lb -= per * per;
        if lb < per * per * per {
            return chain(direct(14), 3, lb, dev);
        }
        Err("ext: block past the triple indirect map")
    }

    /// Bytes `offset .. offset + len` of an inode's data.
    fn read_data(&self, dev: &mut dyn BlockDevice, ino: &Inode, offset: u64, len: u64) -> Result<Vec<u8>, &'static str> {
        let end = (offset + len).min(ino.size);
        if offset >= end {
            return Ok(Vec::new());
        }
        if ino.flags & FLAG_INLINE != 0 {
            // inline data: the first 60 bytes live in i_block (the rest, in
            // the system.data attribute, is not read)
            let mut out = Vec::new();
            for i in offset..end {
                out.push(if i < 60 { ino.block[i as usize] } else { 0 });
            }
            return Ok(out);
        }
        let mut out = vec![0u8; (end - offset) as usize];
        let lb0 = offset / self.block;
        let lb1 = (end - 1) / self.block + 1;
        if ino.flags & FLAG_EXTENTS != 0 {
            let mut runs = Vec::new();
            self.extent_runs(dev, &ino.block, lb0, lb1, &mut runs, 6)?;
            for (first, phys, count, init) in runs {
                if !init {
                    continue;
                }
                // overlap of [first, first+count) with [lb0, lb1), in bytes
                let a = (first * self.block).max(offset);
                let b = ((first + count) * self.block).min(end);
                if a >= b {
                    continue;
                }
                let src_block = phys + (a / self.block - first);
                let within = a % self.block;
                let data = self.read_block_bytes(dev, src_block, within, (b - a) as usize)?;
                out[(a - offset) as usize..(b - offset) as usize].copy_from_slice(&data);
            }
        } else {
            let mut lb = lb0;
            while lb < lb1 {
                let p = self.map_block(dev, ino, lb)?;
                // a run of consecutive physical blocks: one read
                let mut n = 1;
                if p != 0 {
                    while lb + n < lb1 && n < 256 && self.map_block(dev, ino, lb + n)? == p + n {
                        n += 1;
                    }
                }
                let a = (lb * self.block).max(offset);
                let b = ((lb + n) * self.block).min(end);
                if p != 0 {
                    let data = self.read_block_bytes(dev, p + (a / self.block - lb), a % self.block, (b - a) as usize)?;
                    out[(a - offset) as usize..(b - offset) as usize].copy_from_slice(&data);
                }
                lb += n;
            }
        }
        Ok(out)
    }

    /// (name, inode, file type) of every entry of a folder.
    fn entries(&self, dev: &mut dyn BlockDevice, ino: &Inode) -> Result<Vec<(String, u32)>, &'static str> {
        if ino.size > 64 * 1024 * 1024 {
            return Err("ext: folder too large");
        }
        let (data, skip) = if ino.flags & FLAG_INLINE != 0 {
            // 4 bytes of parent inode, then entries
            (ino.block.to_vec(), 4usize)
        } else {
            (self.read_data(dev, ino, 0, ino.size)?, 0)
        };
        let filetype = self.incompat & INCOMPAT_FILETYPE != 0;
        let mut out = Vec::new();
        let mut pos = skip;
        while pos + 8 <= data.len() {
            let inode = le32(&data, pos);
            let rec = le16(&data, pos + 4) as usize;
            let name_len = if filetype { data[pos + 6] as usize } else { le16(&data, pos + 6) as usize };
            if rec < 8 || pos + rec > data.len() {
                // a broken entry: skip to the next block
                let next = (pos / self.block as usize + 1) * self.block as usize;
                if next <= pos {
                    break;
                }
                pos = next;
                continue;
            }
            if inode != 0 && name_len > 0 && 8 + name_len <= rec {
                let name = String::from_utf8_lossy(&data[pos + 8..pos + 8 + name_len]).into_owned();
                if name != "." && name != ".." {
                    out.push((name, inode));
                }
            }
            pos += rec;
        }
        Ok(out)
    }

    /// Inode number of a path (2 = the root). Exact names first, then
    /// case-insensitive (ext is case-sensitive; people type Dokumen).
    fn walk(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<u32, &'static str> {
        let mut n = 2u32;
        for c in fs::components(path) {
            let ino = self.inode(dev, n)?;
            if !ino.is_dir() {
                return Err("not a folder");
            }
            let list = self.entries(dev, &ino)?;
            n = list
                .iter()
                .find(|(name, _)| name == c)
                .or_else(|| list.iter().find(|(name, _)| fs::same_name(name, c)))
                .map(|(_, i)| *i)
                .ok_or("not found")?;
        }
        Ok(n)
    }

    fn entry_of(&self, name: String, ino: &Inode) -> DirEntry {
        let (date, time) = fs::fat_stamp(ino.mtime as i64);
        DirEntry { name, is_dir: ino.is_dir(), size: if ino.is_dir() { 0 } else { ino.size }, cluster: 0, date, time }
    }
}

impl FileSystem for Ext {
    fn kind_name(&self) -> &'static str {
        self.kind
    }
    fn label(&self) -> Option<String> {
        Some(self.label.clone()).filter(|l| !l.is_empty())
    }
    fn writable(&self) -> bool {
        self.refusal.is_none()
    }
    fn write_file(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        self.w_write(dev, path, data)
    }
    fn append_file(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        self.w_append(dev, path, data)
    }
    fn delete_file(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.w_delete(dev, path)
    }
    fn mkdir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.w_mkdir(dev, path)
    }
    fn rename(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        self.w_rename(dev, from, to)
    }

    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let n = self.walk(dev, path)?;
        let ino = self.inode(dev, n)?;
        if !ino.is_dir() {
            return Err("not a folder");
        }
        let mut out = Vec::new();
        for (name, i) in self.entries(dev, &ino)? {
            if name == "lost+found" {
                continue;
            }
            if let Ok(child) = self.inode(dev, i) {
                out.push(self.entry_of(name, &child));
            }
        }
        Ok(out)
    }

    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        if fs::components(path).is_empty() {
            return Ok(fs::root_entry());
        }
        let n = self.walk(dev, path)?;
        let ino = self.inode(dev, n)?;
        let name = String::from(*fs::components(path).last().unwrap());
        Ok(self.entry_of(name, &ino))
    }

    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let n = self.walk(dev, path).map_err(|_| "file not found")?;
        let ino = self.inode(dev, n)?;
        if ino.is_dir() {
            return Err("that is a folder");
        }
        self.read_data(dev, &ino, offset, len as u64)
    }

    fn free_bytes(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        if self.refusal.is_none() {
            return self.w_free(dev);
        }
        Ok(self.free_blocks * self.block)
    }
}
