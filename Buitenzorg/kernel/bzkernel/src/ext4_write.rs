//! Writing ext2 / ext3 / ext4 (since 2026-12-20): create, overwrite, append,
//! delete, folders and renames on a volume Linux made.
//!
//! What it keeps exact, because Linux and e2fsck check it:
//! - the block and inode bitmaps, the free / used-folder counts of every
//!   group descriptor and of the superblock, `bg_itable_unused`;
//! - every checksum the volume uses: with `metadata_csum` the superblock,
//!   group descriptors, both bitmaps, inodes, extent blocks and folder blocks
//!   (CRC-32C over the volume's seed, then the inode number and generation);
//!   with the older `gdt_csum` the descriptors' CRC-16;
//! - link counts (a folder's `..` moves with it), `i_blocks`, sizes, times.
//!
//! New files get an extent tree on ext4 (in the inode, or up to four leaf
//! blocks) and the classic block map on ext2/3 (direct, single and double
//! indirect). Folders are linear; a new entry goes into the first gap that
//! fits, else the folder grows by a block. An **htree-indexed folder** is
//! not added to (an entry in the wrong leaf would be invisible to Linux's
//! hashed look-ups), but entries can be removed from it -- that only touches
//! a leaf block. Data are written first, then the inode, then the folder
//! entry, and old blocks are freed last, so a crash can leak blocks but never
//! leaves an entry pointing at garbage.
//!
//! Writes go **around the journal** (as an ext2 driver would on an ext3
//! volume), so they are only allowed while the journal is clean, and only on
//! features this writer knows (`write_refusal`): no inline data, bigalloc,
//! quota, encryption, casefold or pending orphans.

use super::*;
use alloc::collections::BTreeMap;

const INCOMPAT_EXTENTS: u32 = 0x40;
const INCOMPAT_FLEX_BG: u32 = 0x200;
const INCOMPAT_CSUM_SEED: u32 = 0x2000;
/// Incompatible features a volume may have and still be written.
const INCOMPAT_WRITE: u32 = INCOMPAT_FILETYPE | INCOMPAT_META_BG | INCOMPAT_EXTENTS | INCOMPAT_64BIT | INCOMPAT_FLEX_BG | INCOMPAT_CSUM_SEED;
pub(super) const RO_GDT_CSUM: u32 = 0x10;
pub(super) const RO_METADATA_CSUM: u32 = 0x400;
/// Read-only-compatible features this writer keeps right: sparse_super,
/// large_file, huge_file, gdt_csum, dir_nlink, extra_isize, metadata_csum.
const RO_WRITE: u32 = 0x1 | 0x2 | 0x8 | RO_GDT_CSUM | 0x20 | 0x40 | RO_METADATA_CSUM;
const FLAG_INDEX: u32 = 0x1000;
const BG_INODE_UNINIT: u16 = 1;
const BG_BLOCK_UNINIT: u16 = 2;
const MAX_EXTENT: u64 = 32768;
/// The most a file may be when written whole (append reads it back first).
const WRITE_MAX: usize = 256 << 20;

/// Why the volume must stay read-only (None = it may be written).
pub(super) fn write_refusal(sb: &[u8], incompat: u32, block: u64) -> Option<&'static str> {
    let ro = le32(sb, 100);
    let state = le16(sb, 58);
    if le32(sb, 76) == 0 {
        return Some("ext: a revision 0 volume is read-only here");
    }
    if incompat & INCOMPAT_RECOVER != 0 {
        return Some("ext: the journal needs recovery (mount it in Linux first); read-only");
    }
    if incompat & !INCOMPAT_WRITE != 0 || ro & !RO_WRITE != 0 {
        return Some("ext: the volume uses features this writer does not handle; read-only");
    }
    if state & 1 == 0 || state & 2 != 0 {
        return Some("ext: the volume was not unmounted cleanly or has errors (run e2fsck); read-only");
    }
    if ro & RO_METADATA_CSUM != 0 && sb[0x175] != 1 {
        return Some("ext: unknown checksum type; read-only");
    }
    if block > 32768 {
        return Some("ext: 64 KiB blocks are read-only here");
    }
    None
}

/// CRC-32C (Castagnoli), reflected, without the final inversion -- the
/// kernel's `crc32c(seed, ...)` that ext4 chains.
pub(super) fn crc32c(mut c: u32, data: &[u8]) -> u32 {
    const T: [u32; 256] = {
        let mut t = [0u32; 256];
        let mut i = 0;
        while i < 256 {
            let mut c = i as u32;
            let mut k = 0;
            while k < 8 {
                c = if c & 1 != 0 { (c >> 1) ^ 0x82F6_3B78 } else { c >> 1 };
                k += 1;
            }
            t[i] = c;
            i += 1;
        }
        t
    };
    for &b in data {
        c = T[((c ^ b as u32) & 0xFF) as usize] ^ (c >> 8);
    }
    c
}

/// CRC-16 (ARC, reflected 0xA001) for `gdt_csum` descriptors.
fn crc16(mut c: u16, data: &[u8]) -> u16 {
    for &b in data {
        c ^= b as u16;
        for _ in 0..8 {
            c = if c & 1 != 0 { (c >> 1) ^ 0xA001 } else { c >> 1 };
        }
    }
    c
}

fn put16(b: &mut [u8], o: usize, v: u16) {
    b[o..o + 2].copy_from_slice(&v.to_le_bytes());
}
fn put32(b: &mut [u8], o: usize, v: u32) {
    b[o..o + 4].copy_from_slice(&v.to_le_bytes());
}

fn now() -> u32 {
    crate::clock::utc_unix().clamp(0, u32::MAX as i64) as u32
}

fn align4(n: usize) -> usize {
    (n + 3) & !3
}

/// An inode's blocks: data runs (logical, physical, count) in logical order
/// and the tree / indirect blocks that map them.
struct Blocks {
    runs: Vec<(u64, u64, u64)>,
    meta: Vec<u64>,
}

impl Ext {
    fn csum(&self) -> bool {
        self.ro_compat & RO_METADATA_CSUM != 0
    }
    fn filetype(&self) -> bool {
        self.incompat & INCOMPAT_FILETYPE != 0
    }
    pub(super) fn refuse(&self) -> Result<(), &'static str> {
        match self.refusal {
            Some(e) => Err(e),
            None => Ok(()),
        }
    }

    fn blk_read(&self, dev: &mut dyn BlockDevice, b: u64) -> Result<Vec<u8>, &'static str> {
        if b == 0 || b >= self.blocks_count {
            return Err("ext: block number out of range");
        }
        fs::read_bytes(dev, self.start + b * self.block, self.block as usize)
    }
    fn blk_write(&self, dev: &mut dyn BlockDevice, b: u64, data: &[u8]) -> Result<(), &'static str> {
        if b == 0 || b >= self.blocks_count {
            return Err("ext: block number out of range");
        }
        fs::write_bytes(dev, self.start + b * self.block, data)
    }

    // --- superblock and group descriptors -------------------------------

    /// Adds `dblocks` / `dinodes` to the superblock's free counts.
    fn adjust_super(&self, dev: &mut dyn BlockDevice, dblocks: i64, dinodes: i64) -> Result<(), &'static str> {
        let mut sb = fs::read_bytes(dev, self.start + 1024, 1024)?;
        let big = self.incompat & INCOMPAT_64BIT != 0;
        let mut free = le32(&sb, 12) as u64 | if big { (le32(&sb, 0x158) as u64) << 32 } else { 0 };
        free = (free as i64 + dblocks).max(0) as u64;
        put32(&mut sb, 12, free as u32);
        if big {
            put32(&mut sb, 0x158, (free >> 32) as u32);
        }
        let inodes = (le32(&sb, 16) as i64 + dinodes).max(0);
        put32(&mut sb, 16, inodes as u32);
        put32(&mut sb, 0x30, now());
        if self.csum() {
            let c = crc32c(!0, &sb[..0x3FC]);
            put32(&mut sb, 0x3FC, c);
        }
        fs::write_bytes(dev, self.start + 1024, &sb)
    }

    fn free_blocks_now(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        let sb = fs::read_bytes(dev, self.start + 1024, 1024)?;
        let hi = if self.incompat & INCOMPAT_64BIT != 0 { (le32(&sb, 0x158) as u64) << 32 } else { 0 };
        Ok((le32(&sb, 12) as u64 | hi) * self.block)
    }

    fn group_desc(&self, dev: &mut dyn BlockDevice, g: u64) -> Result<Vec<u8>, &'static str> {
        fs::read_bytes(dev, self.start + self.desc_location(g), self.desc_size as usize)
    }
    fn d32(&self, d: &[u8], lo: usize, hi: usize) -> u64 {
        le32(d, lo) as u64 | if self.desc_size >= 64 { (le32(d, hi) as u64) << 32 } else { 0 }
    }
    fn d16(&self, d: &[u8], lo: usize, hi: usize) -> u32 {
        le16(d, lo) as u32 | if self.desc_size >= 64 { (le16(d, hi) as u32) << 16 } else { 0 }
    }
    fn set_d16(&self, d: &mut [u8], lo: usize, hi: usize, v: u32) {
        put16(d, lo, v as u16);
        if self.desc_size >= 64 {
            put16(d, hi, (v >> 16) as u16);
        }
    }
    fn write_group(&self, dev: &mut dyn BlockDevice, g: u64, d: &mut [u8]) -> Result<(), &'static str> {
        let n = self.desc_size as usize;
        if self.csum() {
            let mut c = crc32c(self.seed, &(g as u32).to_le_bytes());
            c = crc32c(c, &d[..0x1E]);
            c = crc32c(c, &[0, 0]);
            if n > 0x20 {
                c = crc32c(c, &d[0x20..n]);
            }
            put16(d, 0x1E, c as u16);
        } else if self.ro_compat & RO_GDT_CSUM != 0 {
            let mut c = crc16(!0, &self.uuid);
            c = crc16(c, &(g as u32).to_le_bytes());
            c = crc16(c, &d[..0x1E]);
            if n > 0x20 {
                c = crc16(c, &d[0x20..n]);
            }
            put16(d, 0x1E, c);
        }
        fs::write_bytes(dev, self.start + self.desc_location(g), &d[..n])
    }
    fn bitmap_csums(&self, d: &mut [u8], bitmap: &[u8], inode: bool) {
        if !self.csum() {
            return;
        }
        let (len, lo, hi) = if inode { (self.inodes_per_group as usize / 8, 0x1A, 0x3A) } else { (self.blocks_per_group as usize / 8, 0x18, 0x38) };
        let c = crc32c(self.seed, &bitmap[..len.min(bitmap.len())]);
        put16(d, lo, c as u16);
        if self.desc_size >= 64 {
            put16(d, hi, (c >> 16) as u16);
        }
    }

    // --- blocks ----------------------------------------------------------

    fn group_span(&self, g: u64) -> (u64, u64) {
        let base = self.first_data_block + g * self.blocks_per_group;
        (base, self.blocks_per_group.min(self.blocks_count - base))
    }

    /// `n` blocks, as runs (physical, count), searched from group `goal`.
    fn alloc_blocks(&self, dev: &mut dyn BlockDevice, n: u64, goal: u64) -> Result<Vec<(u64, u64)>, &'static str> {
        let mut runs: Vec<(u64, u64)> = Vec::new();
        let mut left = n;
        for k in 0..self.groups {
            if left == 0 {
                break;
            }
            let g = (goal + k) % self.groups;
            let mut d = self.group_desc(dev, g)?;
            if le16(&d, 0x12) & BG_BLOCK_UNINIT != 0 {
                continue;
            }
            let free = self.d16(&d, 0xC, 0x2C);
            if free == 0 {
                continue;
            }
            let bb = self.d32(&d, 0x0, 0x20);
            let mut bmp = self.blk_read(dev, bb)?;
            let (base, count) = self.group_span(g);
            let mut taken = 0u64;
            let mut i = 0u64;
            while i < count && left > 0 {
                if i % 8 == 0 && bmp[(i / 8) as usize] == 0xFF {
                    i += 8;
                    continue;
                }
                if bmp[(i / 8) as usize] & (1 << (i % 8)) != 0 {
                    i += 1;
                    continue;
                }
                let s = i;
                while i < count && left > 0 && bmp[(i / 8) as usize] & (1 << (i % 8)) == 0 {
                    bmp[(i / 8) as usize] |= 1 << (i % 8);
                    i += 1;
                    left -= 1;
                }
                runs.push((base + s, i - s));
                taken += i - s;
            }
            if taken == 0 {
                continue;
            }
            self.blk_write(dev, bb, &bmp)?;
            self.set_d16(&mut d, 0xC, 0x2C, free.saturating_sub(taken as u32));
            self.bitmap_csums(&mut d, &bmp, false);
            self.write_group(dev, g, &mut d)?;
            self.adjust_super(dev, -(taken as i64), 0)?;
        }
        if left > 0 {
            self.free_runs(dev, &runs)?;
            return Err("ext: the volume is full");
        }
        Ok(runs)
    }

    /// Frees runs (physical, count); a run may cross group boundaries.
    fn free_runs(&self, dev: &mut dyn BlockDevice, runs: &[(u64, u64)]) -> Result<(), &'static str> {
        let mut per: BTreeMap<u64, Vec<(u64, u64)>> = BTreeMap::new();
        for &(start, len) in runs {
            let mut b = start;
            let end = start + len;
            if b < self.first_data_block || end > self.blocks_count {
                return Err("ext: freeing a block out of range");
            }
            while b < end {
                let g = (b - self.first_data_block) / self.blocks_per_group;
                let gend = (self.first_data_block + (g + 1) * self.blocks_per_group).min(end);
                per.entry(g).or_default().push((b, gend - b));
                b = gend;
            }
        }
        for (g, list) in per {
            let mut d = self.group_desc(dev, g)?;
            if le16(&d, 0x12) & BG_BLOCK_UNINIT != 0 {
                return Err("ext: freeing a block of an uninitialised group");
            }
            let bb = self.d32(&d, 0x0, 0x20);
            let mut bmp = self.blk_read(dev, bb)?;
            let (base, _) = self.group_span(g);
            let mut freed = 0u32;
            for (s, l) in list {
                for b in s..s + l {
                    let i = (b - base) as usize;
                    if bmp[i / 8] & (1 << (i % 8)) != 0 {
                        bmp[i / 8] &= !(1 << (i % 8));
                        freed += 1;
                    }
                }
            }
            self.blk_write(dev, bb, &bmp)?;
            let free = self.d16(&d, 0xC, 0x2C);
            self.set_d16(&mut d, 0xC, 0x2C, free + freed);
            self.bitmap_csums(&mut d, &bmp, false);
            self.write_group(dev, g, &mut d)?;
            self.adjust_super(dev, freed as i64, 0)?;
        }
        Ok(())
    }

    // --- inodes -----------------------------------------------------------

    fn alloc_inode(&self, dev: &mut dyn BlockDevice, dir: bool, goal: u64) -> Result<u32, &'static str> {
        let ipg = self.inodes_per_group as u64;
        for k in 0..self.groups {
            let g = (goal + k) % self.groups;
            let mut d = self.group_desc(dev, g)?;
            if le16(&d, 0x12) & BG_INODE_UNINIT != 0 || self.d16(&d, 0xE, 0x2E) == 0 {
                continue;
            }
            let ib = self.d32(&d, 0x4, 0x24);
            let mut bmp = self.blk_read(dev, ib)?;
            for i in 0..ipg {
                let n = (g * ipg + i + 1) as u32;
                if n < self.first_ino || bmp[(i / 8) as usize] & (1 << (i % 8)) != 0 {
                    continue;
                }
                bmp[(i / 8) as usize] |= 1 << (i % 8);
                self.blk_write(dev, ib, &bmp)?;
                let free = self.d16(&d, 0xE, 0x2E);
                self.set_d16(&mut d, 0xE, 0x2E, free - 1);
                if dir {
                    let used = self.d16(&d, 0x10, 0x30);
                    self.set_d16(&mut d, 0x10, 0x30, used + 1);
                }
                if self.csum() || self.ro_compat & RO_GDT_CSUM != 0 {
                    let unused = self.d16(&d, 0x1C, 0x32) as u64;
                    if i >= ipg - unused.min(ipg) {
                        self.set_d16(&mut d, 0x1C, 0x32, (ipg - i - 1) as u32);
                    }
                }
                self.bitmap_csums(&mut d, &bmp, true);
                self.write_group(dev, g, &mut d)?;
                self.adjust_super(dev, 0, -1)?;
                return Ok(n);
            }
        }
        Err("ext: no free inode")
    }

    fn free_inode(&self, dev: &mut dyn BlockDevice, n: u32, dir: bool) -> Result<(), &'static str> {
        let g = ((n - 1) / self.inodes_per_group) as u64;
        let i = ((n - 1) % self.inodes_per_group) as usize;
        let mut d = self.group_desc(dev, g)?;
        let ib = self.d32(&d, 0x4, 0x24);
        let mut bmp = self.blk_read(dev, ib)?;
        if bmp[i / 8] & (1 << (i % 8)) == 0 {
            return Err("ext: freeing an inode that is not in use");
        }
        bmp[i / 8] &= !(1 << (i % 8));
        self.blk_write(dev, ib, &bmp)?;
        let free = self.d16(&d, 0xE, 0x2E);
        self.set_d16(&mut d, 0xE, 0x2E, free + 1);
        if dir {
            let used = self.d16(&d, 0x10, 0x30);
            self.set_d16(&mut d, 0x10, 0x30, used.saturating_sub(1));
        }
        self.bitmap_csums(&mut d, &bmp, true);
        self.write_group(dev, g, &mut d)?;
        self.adjust_super(dev, 0, 1)
    }

    fn inode_pos(&self, dev: &mut dyn BlockDevice, n: u32) -> Result<u64, &'static str> {
        if n == 0 || n as u64 > self.groups * self.inodes_per_group as u64 {
            return Err("ext: inode number out of range");
        }
        let g = ((n - 1) / self.inodes_per_group) as u64;
        let idx = ((n - 1) % self.inodes_per_group) as u64;
        let d = self.group_desc(dev, g)?;
        Ok(self.d32(&d, 0x8, 0x28) * self.block + idx * self.inode_size)
    }
    fn read_raw(&self, dev: &mut dyn BlockDevice, n: u32) -> Result<Vec<u8>, &'static str> {
        let pos = self.inode_pos(dev, n)?;
        fs::read_bytes(dev, self.start + pos, self.inode_size as usize)
    }
    /// The checksum seed of one inode (number, then generation).
    fn inode_seed(&self, n: u32, raw: &[u8]) -> u32 {
        crc32c(crc32c(self.seed, &n.to_le_bytes()), &raw[0x64..0x68])
    }
    fn write_raw(&self, dev: &mut dyn BlockDevice, n: u32, raw: &mut [u8]) -> Result<(), &'static str> {
        if self.csum() {
            let hi = self.inode_size > 128 && 128 + le16(raw, 0x80) as usize >= 0x84;
            put16(raw, 0x7C, 0);
            if hi {
                put16(raw, 0x82, 0);
            }
            let c = crc32c(self.inode_seed(n, raw), raw);
            put16(raw, 0x7C, c as u16);
            if hi {
                put16(raw, 0x82, (c >> 16) as u16);
            }
        }
        let pos = self.inode_pos(dev, n)?;
        fs::write_bytes(dev, self.start + pos, raw)
    }

    fn fresh_inode(&self, n: u32, mode: u16, links: u16) -> Vec<u8> {
        let t = now();
        let mut raw = vec![0u8; self.inode_size as usize];
        put16(&mut raw, 0, mode);
        for o in [8, 12, 16] {
            put32(&mut raw, o, t);
        }
        put16(&mut raw, 26, links);
        put32(&mut raw, 0x64, t ^ n.wrapping_mul(0x9E37_79B9));
        if self.inode_size > 128 {
            put16(&mut raw, 0x80, (self.inode_size as usize - 128).min(32) as u16);
            if self.inode_size >= 0x98 {
                put32(&mut raw, 0x90, t);
            }
        }
        raw
    }

    fn set_iblocks(&self, raw: &mut [u8], blocks: u64) -> Result<(), &'static str> {
        let sectors = blocks * (self.block / 512);
        if sectors > u32::MAX as u64 && self.ro_compat & 0x8 == 0 {
            return Err("ext: file too large for this volume");
        }
        put32(raw, 0x1C, sectors as u32);
        put16(raw, 0x74, (sectors >> 32) as u16);
        Ok(())
    }
    fn set_size(&self, raw: &mut [u8], size: u64) {
        put32(raw, 4, size as u32);
        put32(raw, 108, (size >> 32) as u32);
    }
    fn touch(raw: &mut [u8]) {
        let t = now();
        put32(raw, 12, t);
        put32(raw, 16, t);
    }

    // --- block mapping ----------------------------------------------------

    fn blocks_of(&self, dev: &mut dyn BlockDevice, raw: &[u8]) -> Result<Blocks, &'static str> {
        let mut b = Blocks { runs: Vec::new(), meta: Vec::new() };
        let flags = le32(raw, 32);
        let sectors = le32(raw, 0x1C) as u64 | (le16(raw, 0x74) as u64) << 32;
        if flags & FLAG_INLINE != 0 || sectors == 0 {
            return Ok(b); // inline data, a fast symlink, an empty file
        }
        if flags & FLAG_EXTENTS != 0 {
            self.extent_blocks(dev, &raw[40..100], &mut b, 6)?;
        } else {
            let per = self.block / 4;
            for i in 0..12 {
                let p = le32(raw, 40 + i * 4) as u64;
                if p != 0 {
                    b.runs.push((i as u64, p, 1));
                }
            }
            let mut base = 12u64;
            for (slot, levels) in [(12usize, 1u32), (13, 2), (14, 3)] {
                let p = le32(raw, 40 + slot * 4) as u64;
                self.indirect_blocks(dev, p, levels, base, &mut b)?;
                base += per.pow(levels);
            }
            // consecutive single blocks into runs
            let mut merged: Vec<(u64, u64, u64)> = Vec::new();
            for r in b.runs.drain(..) {
                match merged.last_mut() {
                    Some(m) if m.0 + m.2 == r.0 && m.1 + m.2 == r.1 => m.2 += 1,
                    _ => merged.push(r),
                }
            }
            b.runs = merged;
        }
        Ok(b)
    }
    fn extent_blocks(&self, dev: &mut dyn BlockDevice, node: &[u8], out: &mut Blocks, left: u32) -> Result<(), &'static str> {
        if le16(node, 0) != 0xF30A || left == 0 {
            return Err("ext: bad extent node");
        }
        let entries = le16(node, 2) as usize;
        if 12 + entries * 12 > node.len() {
            return Err("ext: bad extent node");
        }
        for i in 0..entries {
            let e = &node[12 + i * 12..24 + i * 12];
            if le16(node, 6) == 0 {
                let raw = le16(e, 4) as u64;
                let len = if raw > MAX_EXTENT { raw - MAX_EXTENT } else { raw };
                out.runs.push((le32(e, 0) as u64, (le16(e, 6) as u64) << 32 | le32(e, 8) as u64, len));
            } else {
                let child = (le16(e, 8) as u64) << 32 | le32(e, 4) as u64;
                out.meta.push(child);
                let data = self.blk_read(dev, child)?;
                self.extent_blocks(dev, &data, out, left - 1)?;
            }
        }
        Ok(())
    }
    fn indirect_blocks(&self, dev: &mut dyn BlockDevice, p: u64, levels: u32, base: u64, out: &mut Blocks) -> Result<(), &'static str> {
        if p == 0 {
            return Ok(());
        }
        out.meta.push(p);
        let data = self.blk_read(dev, p)?;
        let per = self.block / 4;
        for j in 0..per {
            let q = le32(&data, (j * 4) as usize) as u64;
            if q == 0 {
                continue;
            }
            if levels == 1 {
                out.runs.push((base + j, q, 1));
            } else {
                self.indirect_blocks(dev, q, levels - 1, base + j * per.pow(levels - 1), out)?;
            }
        }
        Ok(())
    }

    /// Maps `runs` (physical, count; logical blocks from 0, no holes) into
    /// the inode and writes whatever tree / indirect blocks that needs.
    /// Returns the blocks it allocated for that.
    fn build_mapping(&self, dev: &mut dyn BlockDevice, n: u32, raw: &mut [u8], runs: &[(u64, u64)], goal: u64) -> Result<Vec<u64>, &'static str> {
        let mut root = [0u8; 60];
        let mut meta = Vec::new();
        if self.incompat & INCOMPAT_EXTENTS != 0 {
            let mut ext: Vec<(u64, u64, u64)> = Vec::new();
            let mut lb = 0u64;
            for &(p, l) in runs {
                let (mut p, mut l) = (p, l);
                while l > 0 {
                    let k = l.min(MAX_EXTENT);
                    ext.push((lb, p, k));
                    lb += k;
                    p += k;
                    l -= k;
                }
            }
            let put_extent = |buf: &mut [u8], at: usize, e: (u64, u64, u64)| {
                put32(buf, at, e.0 as u32);
                put16(buf, at + 4, e.2 as u16);
                put16(buf, at + 6, (e.1 >> 32) as u16);
                put32(buf, at + 8, e.1 as u32);
            };
            let header = |buf: &mut [u8], entries: usize, max: usize, depth: u16| {
                put16(buf, 0, 0xF30A);
                put16(buf, 2, entries as u16);
                put16(buf, 4, max as u16);
                put16(buf, 6, depth);
            };
            if ext.len() <= 4 {
                header(&mut root, ext.len(), 4, 0);
                for (i, &e) in ext.iter().enumerate() {
                    put_extent(&mut root, 12 + i * 12, e);
                }
            } else {
                let per_leaf = (self.block as usize - 12) / 12;
                let leaves = ext.len().div_ceil(per_leaf);
                if leaves > 4 {
                    return Err("ext: the file would be too fragmented for this writer");
                }
                for (p, l) in self.alloc_blocks(dev, leaves as u64, goal)? {
                    meta.extend(p..p + l);
                }
                let seed = self.inode_seed(n, raw);
                header(&mut root, leaves, 4, 1);
                for (li, chunk) in ext.chunks(per_leaf).enumerate() {
                    let mut leaf = vec![0u8; self.block as usize];
                    header(&mut leaf, chunk.len(), per_leaf, 0);
                    for (i, &e) in chunk.iter().enumerate() {
                        put_extent(&mut leaf, 12 + i * 12, e);
                    }
                    if self.csum() {
                        let at = 12 + per_leaf * 12;
                        let c = crc32c(seed, &leaf[..at]);
                        put32(&mut leaf, at, c);
                    }
                    self.blk_write(dev, meta[li], &leaf)?;
                    let at = 12 + li * 12;
                    put32(&mut root, at, chunk[0].0 as u32);
                    put32(&mut root, at + 4, meta[li] as u32);
                    put16(&mut root, at + 8, (meta[li] >> 32) as u16);
                }
            }
            put32(raw, 32, (le32(raw, 32) | FLAG_EXTENTS) & !FLAG_INDEX);
        } else {
            let blocks: Vec<u64> = runs.iter().flat_map(|&(p, l)| p..p + l).collect();
            let per = (self.block / 4) as usize;
            if blocks.len() > 12 + per + per * per {
                return Err("ext: file too large for the block map this writer builds");
            }
            for (i, &b) in blocks.iter().take(12).enumerate() {
                put32(&mut root, i * 4, b as u32);
            }
            let rest = blocks.len().saturating_sub(12);
            let single = rest.min(per);
            let double = rest - single;
            let need = if rest > 0 { 1 } else { 0 } + if double > 0 { 1 + double.div_ceil(per) } else { 0 };
            if need > 0 {
                for (p, l) in self.alloc_blocks(dev, need as u64, goal)? {
                    meta.extend(p..p + l);
                }
            }
            let mut m = meta.iter().copied();
            let block_of = |list: &[u64]| -> Vec<u8> {
                let mut buf = vec![0u8; self.block as usize];
                for (i, &b) in list.iter().enumerate() {
                    put32(&mut buf, i * 4, b as u32);
                }
                buf
            };
            if rest > 0 {
                let ind = m.next().unwrap();
                self.blk_write(dev, ind, &block_of(&blocks[12..12 + single]))?;
                put32(&mut root, 48, ind as u32);
            }
            if double > 0 {
                let dind = m.next().unwrap();
                let mut list = Vec::new();
                for chunk in blocks[12 + per..].chunks(per) {
                    let ind = m.next().unwrap();
                    self.blk_write(dev, ind, &block_of(chunk))?;
                    list.push(ind);
                }
                self.blk_write(dev, dind, &block_of(&list))?;
                put32(&mut root, 52, dind as u32);
            }
            put32(raw, 32, le32(raw, 32) & !FLAG_EXTENTS & !FLAG_INDEX);
        }
        raw[40..100].copy_from_slice(&root);
        Ok(meta)
    }

    /// Data into freshly allocated blocks: the runs (physical, count).
    fn write_new_data(&self, dev: &mut dyn BlockDevice, data: &[u8], goal: u64) -> Result<Vec<(u64, u64)>, &'static str> {
        if data.is_empty() {
            return Ok(Vec::new());
        }
        let n = (data.len() as u64).div_ceil(self.block);
        let runs = self.alloc_blocks(dev, n, goal)?;
        let mut at = 0usize;
        for &(p, l) in &runs {
            let bytes = (l * self.block) as usize;
            let end = (at + bytes).min(data.len());
            let mut chunk = data[at..end].to_vec();
            chunk.resize(bytes, 0);
            fs::write_bytes(dev, self.start + p * self.block, &chunk)?;
            at = end;
        }
        Ok(runs)
    }

    /// Every block an inode holds, back to the free pool (plus a shared
    /// extended-attribute block's reference).
    fn release_blocks(&self, dev: &mut dyn BlockDevice, n: u32, raw: &[u8]) -> Result<(), &'static str> {
        let b = self.blocks_of(dev, raw)?;
        let mut all: Vec<(u64, u64)> = b.runs.iter().map(|r| (r.1, r.2)).collect();
        all.extend(b.meta.iter().map(|&m| (m, 1)));
        let acl = le32(raw, 0x68) as u64 | (le16(raw, 0x76) as u64) << 32;
        if acl != 0 {
            let mut x = self.blk_read(dev, acl)?;
            let refs = le32(&x, 4);
            if refs <= 1 {
                all.push((acl, 1));
            } else {
                put32(&mut x, 4, refs - 1);
                if self.csum() {
                    put32(&mut x, 0x10, 0);
                    let c = crc32c(crc32c(self.seed, &acl.to_le_bytes()), &x);
                    put32(&mut x, 0x10, c);
                }
                self.blk_write(dev, acl, &x)?;
            }
        }
        let _ = n;
        self.free_runs(dev, &all)
    }

    // --- folders ----------------------------------------------------------

    fn group_of(&self, n: u32) -> u64 {
        ((n - 1) / self.inodes_per_group) as u64
    }

    fn dir_blocks(&self, dev: &mut dyn BlockDevice, raw: &[u8]) -> Result<Vec<u64>, &'static str> {
        if le32(raw, 32) & FLAG_INLINE != 0 {
            return Err("ext: a folder with inline data is read-only here");
        }
        let b = self.blocks_of(dev, raw)?;
        let mut out = Vec::new();
        for (lb, p, l) in b.runs {
            if lb != out.len() as u64 {
                return Err("ext: a folder with a hole");
            }
            out.extend(p..p + l);
        }
        Ok(out)
    }
    fn usable(&self) -> usize {
        self.block as usize - if self.csum() { 12 } else { 0 }
    }
    fn seal_dir_block(&self, buf: &mut [u8], seed: u32) {
        if !self.csum() {
            return;
        }
        let t = self.block as usize - 12;
        buf[t..].fill(0);
        put16(buf, t + 4, 12);
        buf[t + 7] = 0xDE;
        let c = crc32c(seed, &buf[..t]);
        put32(buf, t + 8, c);
    }
    fn name_len_of(&self, buf: &[u8], pos: usize) -> usize {
        if self.filetype() { buf[pos + 6] as usize } else { le16(buf, pos + 6) as usize }
    }
    fn put_entry(&self, buf: &mut [u8], pos: usize, inode: u32, rec: usize, name: &[u8], ftype: u8) {
        put32(buf, pos, inode);
        put16(buf, pos + 4, rec as u16);
        if self.filetype() {
            buf[pos + 6] = name.len() as u8;
            buf[pos + 7] = ftype;
        } else {
            put16(buf, pos + 6, name.len() as u16);
        }
        buf[pos + 8..pos + 8 + name.len()].copy_from_slice(name);
    }

    /// Whether folder `dir` can take a new entry (before anything is
    /// allocated for it).
    fn can_add(&self, dev: &mut dyn BlockDevice, dir: u32) -> Result<(), &'static str> {
        let raw = self.read_raw(dev, dir)?;
        if le32(&raw, 32) & FLAG_INDEX != 0 {
            return Err("ext: an indexed (htree) folder takes no new entries here");
        }
        if le32(&raw, 32) & FLAG_INLINE != 0 {
            return Err("ext: a folder with inline data is read-only here");
        }
        Ok(())
    }

    /// Gives back what a new file or folder took when its entry could not
    /// be added.
    fn undo_new(&self, dev: &mut dyn BlockDevice, n: u32, raw: &[u8], dir: bool) {
        let _ = self.release_blocks(dev, n, raw);
        let mut dead = raw.to_vec();
        put16(&mut dead, 26, 0);
        put32(&mut dead, 20, now());
        let _ = self.write_raw(dev, n, &mut dead);
        let _ = self.free_inode(dev, n, dir);
    }

    fn add_entry(&self, dev: &mut dyn BlockDevice, dir: u32, name: &str, child: u32, ftype: u8) -> Result<(), &'static str> {
        let mut raw = self.read_raw(dev, dir)?;
        if le32(&raw, 32) & FLAG_INDEX != 0 {
            return Err("ext: an indexed (htree) folder takes no new entries here");
        }
        let blocks = self.dir_blocks(dev, &raw)?;
        let seed = self.inode_seed(dir, &raw);
        let need = align4(8 + name.len());
        let end = self.usable();
        for &b in &blocks {
            let mut buf = self.blk_read(dev, b)?;
            let mut pos = 0usize;
            while pos + 8 <= end {
                let ino = le32(&buf, pos);
                let rec = le16(&buf, pos + 4) as usize;
                if rec < 8 || pos + rec > end {
                    break;
                }
                let used = if ino == 0 { 0 } else { align4(8 + self.name_len_of(&buf, pos)) };
                if rec >= used + need {
                    if used == 0 {
                        self.put_entry(&mut buf, pos, child, rec, name.as_bytes(), ftype);
                    } else {
                        put16(&mut buf, pos + 4, used as u16);
                        self.put_entry(&mut buf, pos + used, child, rec - used, name.as_bytes(), ftype);
                    }
                    self.seal_dir_block(&mut buf, seed);
                    self.blk_write(dev, b, &buf)?;
                    Self::touch(&mut raw);
                    return self.write_raw(dev, dir, &mut raw);
                }
                pos += rec;
            }
        }
        // the folder grows by one block
        let fresh = self.alloc_blocks(dev, 1, self.group_of(dir))?[0].0;
        let mut buf = vec![0u8; self.block as usize];
        self.put_entry(&mut buf, 0, child, end, name.as_bytes(), ftype);
        self.seal_dir_block(&mut buf, seed);
        self.blk_write(dev, fresh, &buf)?;
        let old = self.blocks_of(dev, &raw)?;
        let mut runs: Vec<(u64, u64)> = Vec::new();
        for p in blocks.iter().copied().chain(core::iter::once(fresh)) {
            match runs.last_mut() {
                Some(r) if r.0 + r.1 == p => r.1 += 1,
                _ => runs.push((p, 1)),
            }
        }
        let meta = self.build_mapping(dev, dir, &mut raw, &runs, self.group_of(dir))?;
        let size = (blocks.len() as u64 + 1) * self.block;
        self.set_size(&mut raw, size);
        self.set_iblocks(&mut raw, blocks.len() as u64 + 1 + meta.len() as u64)?;
        Self::touch(&mut raw);
        self.write_raw(dev, dir, &mut raw)?;
        let stale: Vec<(u64, u64)> = old.meta.iter().map(|&m| (m, 1)).collect();
        self.free_runs(dev, &stale)
    }

    /// Removes the entry `name` (exact) that points at `child`.
    fn remove_entry(&self, dev: &mut dyn BlockDevice, dir: u32, name: &str, child: u32) -> Result<(), &'static str> {
        let mut raw = self.read_raw(dev, dir)?;
        let blocks = self.dir_blocks(dev, &raw)?;
        let seed = self.inode_seed(dir, &raw);
        let end = self.usable();
        for &b in &blocks {
            let mut buf = self.blk_read(dev, b)?;
            let mut pos = 0usize;
            let mut prev: Option<usize> = None;
            while pos + 8 <= end {
                let ino = le32(&buf, pos);
                let rec = le16(&buf, pos + 4) as usize;
                if rec < 8 || pos + rec > self.block as usize {
                    break;
                }
                let len = self.name_len_of(&buf, pos);
                if ino == child && 8 + len <= rec && &buf[pos + 8..pos + 8 + len] == name.as_bytes() {
                    match prev {
                        Some(p) => {
                            let r = le16(&buf, p + 4) as usize + rec;
                            put16(&mut buf, p + 4, r as u16);
                        }
                        None => put32(&mut buf, pos, 0),
                    }
                    self.seal_dir_block(&mut buf, seed);
                    self.blk_write(dev, b, &buf)?;
                    Self::touch(&mut raw);
                    return self.write_raw(dev, dir, &mut raw);
                }
                prev = Some(pos);
                pos += rec;
            }
        }
        Err("ext: the folder entry was not found")
    }

    /// (exact name, inode) of `name` in folder `dir`: exact, else
    /// case-insensitive (the rest of the system treats names that way).
    fn lookup(&self, dev: &mut dyn BlockDevice, dir: u32, name: &str) -> Result<Option<(String, u32)>, &'static str> {
        let ino = self.inode(dev, dir)?;
        let list = self.entries(dev, &ino)?;
        Ok(list.iter().find(|(n, _)| n == name).or_else(|| list.iter().find(|(n, _)| fs::same_name(n, name))).cloned())
    }

    fn parent_of<'a>(&self, dev: &mut dyn BlockDevice, path: &'a str) -> Result<(u32, &'a str), &'static str> {
        let comps = fs::components(path);
        let (name, up) = comps.split_last().ok_or("ext: no name given")?;
        if !crate::fat::valid_name(name) || name.len() > 255 {
            return Err("invalid file name");
        }
        let parent = self.walk(dev, &up.join("/")).map_err(|_| "the folder does not exist")?;
        if !self.inode(dev, parent)?.is_dir() {
            return Err("not a folder");
        }
        Ok((parent, name))
    }

    fn change_links(&self, dev: &mut dyn BlockDevice, n: u32, delta: i32) -> Result<(), &'static str> {
        let mut raw = self.read_raw(dev, n)?;
        let links = le16(&raw, 26) as i32;
        // dir_nlink: a folder past 65000 links counts 1 and stays there
        if !(links == 1 && le16(&raw, 0) & 0xF000 == 0x4000) {
            put16(&mut raw, 26, (links + delta).clamp(0, 65000) as u16);
        }
        Self::touch(&mut raw);
        self.write_raw(dev, n, &mut raw)
    }

    fn dotdot(&self, dev: &mut dyn BlockDevice, dir: u32) -> Result<(u64, Vec<u8>, usize), &'static str> {
        let raw = self.read_raw(dev, dir)?;
        let blocks = self.dir_blocks(dev, &raw)?;
        let b = *blocks.first().ok_or("ext: an empty folder")?;
        let buf = self.blk_read(dev, b)?;
        let at = le16(&buf, 4) as usize;
        if at + 12 > buf.len() || &buf[at + 8..at + 10] != b".." {
            return Err("ext: a folder without '..'");
        }
        Ok((b, buf, at))
    }

    // --- the operations ---------------------------------------------------

    pub(super) fn w_write(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        self.refuse()?;
        if data.len() > WRITE_MAX {
            return Err("ext: file too large to write whole");
        }
        let (parent, name) = self.parent_of(dev, path)?;
        let goal = self.group_of(parent);
        match self.lookup(dev, parent, name)? {
            Some((_, n)) => {
                let mut raw = self.read_raw(dev, n)?;
                if le16(&raw, 0) & 0xF000 != 0x8000 {
                    return Err("that is not a regular file");
                }
                if le32(&raw, 32) & FLAG_INLINE != 0 {
                    return Err("ext: a file with inline data is read-only here");
                }
                let old = raw.clone();
                let runs = self.write_new_data(dev, data, goal)?;
                let meta = self.build_mapping(dev, n, &mut raw, &runs, goal)?;
                let blocks: u64 = runs.iter().map(|r| r.1).sum::<u64>() + meta.len() as u64;
                self.set_iblocks(&mut raw, blocks)?;
                self.set_size(&mut raw, data.len() as u64);
                Self::touch(&mut raw);
                self.write_raw(dev, n, &mut raw)?;
                // the old blocks last (the xattr block stays with the inode)
                let mut keep = old;
                put32(&mut keep, 0x68, 0);
                put16(&mut keep, 0x76, 0);
                self.release_blocks(dev, n, &keep)
            }
            None => {
                self.can_add(dev, parent)?;
                let runs = self.write_new_data(dev, data, goal)?;
                let n = self.alloc_inode(dev, false, goal)?;
                let mut raw = self.fresh_inode(n, 0o100644, 1);
                let meta = self.build_mapping(dev, n, &mut raw, &runs, goal)?;
                let blocks: u64 = runs.iter().map(|r| r.1).sum::<u64>() + meta.len() as u64;
                self.set_iblocks(&mut raw, blocks)?;
                self.set_size(&mut raw, data.len() as u64);
                self.write_raw(dev, n, &mut raw)?;
                if let Err(e) = self.add_entry(dev, parent, name, n, 1) {
                    self.undo_new(dev, n, &raw, false);
                    return Err(e);
                }
                Ok(())
            }
        }
    }

    pub(super) fn w_append(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        self.refuse()?;
        let mut all = match self.walk(dev, path) {
            Ok(n) => {
                let ino = self.inode(dev, n)?;
                if ino.is_dir() {
                    return Err("that is a folder");
                }
                if ino.size as usize + data.len() > WRITE_MAX {
                    return Err("ext: file too large to write whole");
                }
                self.read_data(dev, &ino, 0, ino.size)?
            }
            Err(_) => Vec::new(),
        };
        all.extend_from_slice(data);
        self.w_write(dev, path, &all)
    }

    pub(super) fn w_delete(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.refuse()?;
        let (parent, name) = self.parent_of(dev, path)?;
        let (exact, n) = self.lookup(dev, parent, name)?.ok_or("not found")?;
        let ino = self.inode(dev, n)?;
        let dir = ino.is_dir();
        if dir && !self.entries(dev, &ino)?.is_empty() {
            return Err("the folder is not empty");
        }
        self.remove_entry(dev, parent, &exact, n)?;
        let mut raw = self.read_raw(dev, n)?;
        let links = le16(&raw, 26);
        if !dir && links > 1 {
            return self.change_links(dev, n, -1);
        }
        if dir {
            self.change_links(dev, parent, -1)?;
        }
        self.release_blocks(dev, n, &raw)?;
        put16(&mut raw, 26, 0);
        put32(&mut raw, 20, now());
        self.write_raw(dev, n, &mut raw)?;
        self.free_inode(dev, n, dir)
    }

    pub(super) fn w_mkdir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.refuse()?;
        let (parent, name) = self.parent_of(dev, path)?;
        if self.lookup(dev, parent, name)?.is_some() {
            return Err("already exists");
        }
        self.can_add(dev, parent)?;
        let goal = self.group_of(parent);
        let b = self.alloc_blocks(dev, 1, goal)?[0].0;
        let n = self.alloc_inode(dev, true, goal)?;
        let mut raw = self.fresh_inode(n, 0o40755, 2);
        let mut buf = vec![0u8; self.block as usize];
        self.put_entry(&mut buf, 0, n, 12, b".", 2);
        self.put_entry(&mut buf, 12, parent, self.usable() - 12, b"..", 2);
        self.seal_dir_block(&mut buf, self.inode_seed(n, &raw));
        self.blk_write(dev, b, &buf)?;
        let meta = self.build_mapping(dev, n, &mut raw, &[(b, 1)], goal)?;
        self.set_size(&mut raw, self.block);
        self.set_iblocks(&mut raw, 1 + meta.len() as u64)?;
        self.write_raw(dev, n, &mut raw)?;
        if let Err(e) = self.add_entry(dev, parent, name, n, 2) {
            self.undo_new(dev, n, &raw, true);
            return Err(e);
        }
        self.change_links(dev, parent, 1)
    }

    pub(super) fn w_rename(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        self.refuse()?;
        let (sp, sname) = self.parent_of(dev, from)?;
        let (exact, n) = self.lookup(dev, sp, sname)?.ok_or("not found")?;
        let (dp, dname) = self.parent_of(dev, to)?;
        if let Some((_, other)) = self.lookup(dev, dp, dname)? {
            if other != n {
                return Err("already exists");
            }
            if sp == dp && exact == dname {
                return Ok(());
            }
        }
        self.can_add(dev, dp)?;
        let dir = self.inode(dev, n)?.is_dir();
        if dir {
            // never into itself: walk up from the destination to the root
            let mut p = dp;
            for _ in 0..4096 {
                if p == n {
                    return Err("a folder cannot move into itself");
                }
                if p == 2 {
                    break;
                }
                let (_, buf, at) = self.dotdot(dev, p)?;
                p = le32(&buf, at);
            }
        }
        self.add_entry(dev, dp, dname, n, if dir { 2 } else { 1 })?;
        self.remove_entry(dev, sp, &exact, n)?;
        if dir && sp != dp {
            let (b, mut buf, at) = self.dotdot(dev, n)?;
            put32(&mut buf, at, dp);
            let raw = self.read_raw(dev, n)?;
            self.seal_dir_block(&mut buf, self.inode_seed(n, &raw));
            self.blk_write(dev, b, &buf)?;
            self.change_links(dev, sp, -1)?;
            self.change_links(dev, dp, 1)?;
        }
        let mut raw = self.read_raw(dev, n)?;
        put32(&mut raw, 12, now());
        self.write_raw(dev, n, &mut raw)
    }

    pub(super) fn w_free(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        self.free_blocks_now(dev)
    }
}
