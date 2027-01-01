//! FAT12/16/32 access over a [`BlockDevice`] (v0.3 "Batang" milestone: "baca
//! file dari disk"; writes on all three variants since the persistent-`/disk`
//! increment). First FAT partition, **VFAT long file names** and
//! **sub-directories**: paths like `Proyek Saya/catatan harian.txt` (relative
//! to the volume), folders created with `.` / `..` entries, rename / move by
//! relinking the entry.
//!
//! Long names (VFAT, 2026-12-15): a name that is not a plain 8.3 name gets a
//! run of long-name slots (13 UTF-16 units each, checksummed against the
//! short entry) in front of a generated short name (`CATATA~1.TXT`), as
//! Windows and Linux write them. A name of 8.3 shape is stored as a short
//! entry alone and always reads in upper case -- also when other tools gave
//! it lower-case NT bits or a long name that only differs in case (the boot
//! images' files have such long names: `batang.txt` for `BATANG.TXT`) -- as
//! before long names existed, because kernel and apps filter listings by
//! upper-case extensions (`.ELF`, `.TTF`, ...). Look-ups ignore case (Unicode
//! simple case folding) and match the long or the short name.
//!
//! Write ordering: new data clusters -> FAT chain (every FAT copy) ->
//! directory entry -> free the old chain. On a volume with `JOURNAL.SYS`
//! (every Buitenzorg image) the metadata part of each operation is one
//! journaled transaction (`journal.rs`), so a crash leaves either the old or
//! the new state -- no leaked clusters, no half-updated FAT copies. Without a
//! journal a crash can leak clusters but never leaves a directory entry
//! pointing at unwritten data.

use alloc::{string::String, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum FatKind {
    Fat12,
    Fat16,
    Fat32,
}

/// A file in the root of every Buitenzorg disk image.
pub const DISK_MARKER: &str = "BZDISK.ID";

pub struct FatVolume {
    partition_start: u64,
    bytes_per_sector: u64,
    sectors_per_cluster: u64,
    fat_start: u64,
    root_dir_start: u64,   // FAT12/16: sector of root dir; FAT32: unused
    root_dir_sectors: u64, // FAT12/16 only
    data_start: u64,
    root_cluster: u32, // FAT32 only
    kind: FatKind,
    num_fats: u64,
    fat_size: u64,      // sectors per FAT copy
    cluster_count: u64, // data clusters; valid cluster numbers are 2..cluster_count+2
    fsinfo_sector: u64, // FAT32 FSInfo LBA (0 = none)
    /// The last FAT sector read (LBA, bytes): following a cluster chain reads
    /// the same FAT sector for hundreds of consecutive clusters, so without
    /// it every file read did one extra PIO sector read per cluster. Only
    /// `fat_set` writes FAT sectors, and it drops the entry.
    fat_cache: spin::Mutex<(u64, [u8; SECTOR_SIZE])>,
    /// The metadata journal (`JOURNAL.SYS`), when the volume has one.
    journal: Option<crate::journal::Journal>,
}

/// A directory: the volume root (fixed area on FAT12/16, a chain on FAT32)
/// or a sub-directory's cluster chain.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Dir {
    Root,
    Cluster(u32),
}

/// One directory entry as callers see it.
#[derive(Debug, Clone)]
pub struct DirEntry {
    pub name: String,
    pub is_dir: bool,
    pub size: u64,
    pub cluster: u32,
    /// FAT date / time words of the last change.
    pub date: u16,
    pub time: u16,
}

fn parse_entry(e: &[u8]) -> DirEntry {
    DirEntry {
        name: decode_83(&e[..11]),
        is_dir: e[11] & 0x10 != 0,
        size: u32_at(e, 28),
        cluster: (u16_at(e, 20) as u32) << 16 | u16_at(e, 26) as u32,
        date: u16_at(e, 24) as u16,
        time: u16_at(e, 22) as u16,
    }
}

/// `A/B/C.TXT` -> (`A/B`, `C.TXT`); `C.TXT` -> (``, `C.TXT`).
fn split_parent(path: &str) -> (&str, &str) {
    let path = path.trim_matches('/');
    match path.rsplit_once('/') {
        Some((dir, name)) => (dir, name),
        None => ("", path),
    }
}

fn u16_at(buf: &[u8], off: usize) -> u64 {
    u16::from_le_bytes([buf[off], buf[off + 1]]) as u64
}

fn u32_at(buf: &[u8], off: usize) -> u64 {
    u32::from_le_bytes([buf[off], buf[off + 1], buf[off + 2], buf[off + 3]]) as u64
}

impl FatVolume {
    /// Mount `dev`: try every MBR or GPT partition, then LBA 0 as a
    /// superfloppy. A FAT volume carrying [`DISK_MARKER`] wins; otherwise the
    /// first sector that validates as a FAT VBR.
    pub fn mount(dev: &mut dyn BlockDevice) -> Result<Self, &'static str> {
        let mut first = None;
        let booted = crate::driver::booted_from(dev);
        for start in booted.into_iter().chain(Self::partitions(dev)?) {
            if let Ok(vol) = Self::parse_vbr(dev, start) {
                if vol.has_marker(dev) {
                    first = Some(vol);
                    break;
                }
                first.get_or_insert(vol);
            }
        }
        let mut vol = first.ok_or("no FAT volume found on device")?;
        vol.attach_journal(dev);
        Ok(vol)
    }

    /// Mount the FAT volume whose boot sector is at `start` (a partition
    /// the caller already found).
    pub fn mount_at(dev: &mut dyn BlockDevice, start: u64) -> Result<Self, &'static str> {
        let mut vol = Self::parse_vbr(dev, start)?;
        vol.attach_journal(dev);
        Ok(vol)
    }

    /// Find `JOURNAL.SYS` in the root and replay a transaction a crash left.
    fn attach_journal(&mut self, dev: &mut dyn BlockDevice) {
        let Ok((_, _, _, e)) = self.lookup(dev, crate::journal::FILE) else { return };
        if e.is_dir || e.cluster < 2 {
            return;
        }
        let mut lbas = Vec::new();
        let mut c = e.cluster;
        let want = (e.size as u64).div_ceil(SECTOR_SIZE as u64);
        while (lbas.len() as u64) < want {
            let first = self.cluster_to_sector(c);
            for s in 0..self.sectors_per_cluster {
                lbas.push(first + s);
            }
            match self.next_cluster(dev, c) {
                Ok(Some(n)) if lbas.len() < 65536 => c = n,
                _ => break,
            }
        }
        lbas.truncate(want as usize);
        if lbas.len() < 16 {
            return;
        }
        let j = crate::journal::Journal::new(lbas);
        match j.replay(dev) {
            Ok(0) => {}
            Ok(n) => crate::println!("[fat] journal: replayed {} sector(s) of an interrupted transaction", n),
            Err(e) => crate::println!("[fat] journal: {}", e),
        }
        self.drop_fat_cache();
        self.journal = Some(j);
    }

    /// Sectors one journaled transaction can hold (None = no journal).
    pub fn journal_capacity(&self) -> Option<usize> {
        self.journal.as_ref().map(|j| j.capacity())
    }

    /// Run a mutating operation as one transaction.
    fn transact<R>(
        &self,
        dev: &mut dyn BlockDevice,
        f: impl FnOnce(&Self, &mut dyn BlockDevice) -> Result<R, &'static str>,
    ) -> Result<R, &'static str> {
        let mut tx = crate::journal::Tx::new(dev);
        let r = f(self, &mut tx);
        // The FAT cache may hold sectors seen through the transaction.
        self.drop_fat_cache();
        let v = r?;
        tx.commit(self.journal.as_ref())?;
        Ok(v)
    }

    /// The journal file itself is not writable through the file API.
    fn guard(&self, path: &str) -> Result<(), &'static str> {
        if self.journal.is_some() && path.trim_matches('/').eq_ignore_ascii_case(crate::journal::FILE) {
            return Err("JOURNAL.SYS is a system file");
        }
        Ok(())
    }

    /// Whether this is Buitenzorg's own volume. The kernel only ever mounts
    /// such a volume as `/disk` (see `driver::boot_index`): on a real PC the
    /// first FAT partition it finds is likely someone else's EFI system
    /// partition, and `/disk` is written to at every boot.
    pub fn has_marker(&self, dev: &mut dyn BlockDevice) -> bool {
        self.lookup(dev, DISK_MARKER).is_ok()
    }

    /// Start LBAs to try: the MBR's partitions, a GPT's when the MBR is
    /// protective, then 0 (superfloppy).
    fn partitions(dev: &mut dyn BlockDevice) -> Result<Vec<u64>, &'static str> {
        let mut sector = [0u8; SECTOR_SIZE];
        dev.read_sector(0, &mut sector)?;
        if sector[510] != 0x55 || sector[511] != 0xAA {
            return Err("no boot signature in sector 0");
        }
        let mut out = Vec::new();
        let mut gpt = false;
        for entry in 0..4 {
            let off = 0x1BE + entry * 16;
            match sector[off + 4] {
                0 => {}
                0xEE => gpt = true,
                _ => out.push(u32_at(&sector, off + 8)),
            }
        }
        if gpt {
            dev.read_sector(1, &mut sector)?;
            if &sector[..8] == b"EFI PART" {
                let table = u64::from_le_bytes(sector[72..80].try_into().unwrap());
                let count = u32_at(&sector, 80).min(128);
                let size = u32_at(&sector, 84);
                if size >= 128 && size as usize <= SECTOR_SIZE {
                    let mut last = u64::MAX;
                    for i in 0..count {
                        let (lba, off) = (table + i * size / SECTOR_SIZE as u64, (i * size % SECTOR_SIZE as u64) as usize);
                        if lba != last {
                            dev.read_sector(lba, &mut sector)?;
                            last = lba;
                        }
                        if sector[off..off + 16].iter().any(|&b| b != 0) {
                            out.push(u64::from_le_bytes(sector[off + 32..off + 40].try_into().unwrap()));
                        }
                    }
                }
            }
        }
        out.push(0);
        Ok(out)
    }

    fn parse_vbr(dev: &mut dyn BlockDevice, partition_start: u64) -> Result<Self, &'static str> {
        let mut vbr = [0u8; SECTOR_SIZE];
        dev.read_sector(partition_start, &mut vbr)?;

        // A FAT VBR starts with a jump instruction; this rejects bootloader
        // stage sectors that happen to sit in partition slots.
        if vbr[0] != 0xEB && vbr[0] != 0xE9 {
            return Err("not a FAT VBR (no jump instruction)");
        }
        let bytes_per_sector = u16_at(&vbr, 11);
        if bytes_per_sector != SECTOR_SIZE as u64 {
            return Err("unsupported sector size");
        }
        let sectors_per_cluster = vbr[13] as u64;
        if !sectors_per_cluster.is_power_of_two() {
            return Err("invalid sectors per cluster");
        }
        let reserved = u16_at(&vbr, 14);
        let num_fats = vbr[16] as u64;
        let root_entries = u16_at(&vbr, 17);
        let fat_size = match u16_at(&vbr, 22) {
            0 => u32_at(&vbr, 36), // FAT32
            n => n,
        };
        let total_sectors = match u16_at(&vbr, 19) {
            0 => u32_at(&vbr, 32),
            n => n,
        };
        if sectors_per_cluster == 0 || fat_size == 0 || total_sectors == 0 {
            return Err("invalid FAT BPB");
        }

        let fat_start = partition_start + reserved;
        let root_dir_sectors = (root_entries * 32).div_ceil(SECTOR_SIZE as u64);
        let root_dir_start = fat_start + num_fats * fat_size;
        let data_start = root_dir_start + root_dir_sectors;
        let cluster_count = (total_sectors - reserved - num_fats * fat_size - root_dir_sectors)
            / sectors_per_cluster;
        let kind = if cluster_count < 4085 {
            FatKind::Fat12
        } else if cluster_count < 65525 {
            FatKind::Fat16
        } else {
            FatKind::Fat32
        };

        Ok(Self {
            partition_start,
            bytes_per_sector,
            sectors_per_cluster,
            fat_start,
            root_dir_start,
            root_dir_sectors,
            data_start,
            root_cluster: u32_at(&vbr, 44) as u32,
            kind,
            num_fats,
            fat_size,
            cluster_count,
            fsinfo_sector: if kind == FatKind::Fat32 && u16_at(&vbr, 48) != 0 {
                partition_start + u16_at(&vbr, 48)
            } else {
                0
            },
            fat_cache: spin::Mutex::new((u64::MAX, [0u8; SECTOR_SIZE])),
            journal: None,
        })
    }

    /// Read a FAT sector through the one-entry cache.
    fn read_fat_sector(&self, dev: &mut dyn BlockDevice, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if let Some(c) = self.fat_cache.try_lock() {
            if c.0 == lba {
                buf.copy_from_slice(&c.1);
                return Ok(());
            }
        }
        dev.read_sector(lba, buf)?;
        if let Some(mut c) = self.fat_cache.try_lock() {
            *c = (lba, *buf);
        }
        Ok(())
    }

    fn drop_fat_cache(&self) {
        self.fat_cache.lock().0 = u64::MAX;
    }

    pub fn kind_name(&self) -> &'static str {
        match self.kind {
            FatKind::Fat12 => "FAT12",
            FatKind::Fat16 => "FAT16",
            FatKind::Fat32 => "FAT32",
        }
    }

    fn cluster_to_sector(&self, cluster: u32) -> u64 {
        self.data_start + (cluster as u64 - 2) * self.sectors_per_cluster
    }

    fn next_cluster(&self, dev: &mut dyn BlockDevice, cluster: u32) -> Result<Option<u32>, &'static str> {
        let mut sector = [0u8; SECTOR_SIZE];
        let entry = match self.kind {
            FatKind::Fat12 => {
                let offset = cluster as u64 + cluster as u64 / 2;
                let sec = self.fat_start + offset / self.bytes_per_sector;
                let idx = (offset % self.bytes_per_sector) as usize;
                self.read_fat_sector(dev, sec, &mut sector)?;
                let lo = sector[idx] as u32;
                // The 12-bit entry may straddle a sector boundary.
                let hi = if idx + 1 < SECTOR_SIZE {
                    sector[idx + 1] as u32
                } else {
                    self.read_fat_sector(dev, sec + 1, &mut sector)?;
                    sector[0] as u32
                };
                let raw = lo | (hi << 8);
                let val = if cluster & 1 == 0 { raw & 0xFFF } else { raw >> 4 };
                if val >= 0xFF8 { None } else { Some(val) }
            }
            FatKind::Fat16 => {
                let offset = cluster as u64 * 2;
                let sec = self.fat_start + offset / self.bytes_per_sector;
                self.read_fat_sector(dev, sec, &mut sector)?;
                let idx = (offset % self.bytes_per_sector) as usize;
                let val = u16_at(&sector, idx) as u32;
                if val >= 0xFFF8 { None } else { Some(val) }
            }
            FatKind::Fat32 => {
                let offset = cluster as u64 * 4;
                let sec = self.fat_start + offset / self.bytes_per_sector;
                self.read_fat_sector(dev, sec, &mut sector)?;
                let idx = (offset % self.bytes_per_sector) as usize;
                let val = (u32_at(&sector, idx) & 0x0FFF_FFFF) as u32;
                if val >= 0x0FFF_FFF8 { None } else { Some(val) }
            }
        };
        Ok(entry.filter(|&c| c >= 2))
    }

    /// LBAs of the sectors of a cluster chain (guarded against loops).
    fn chain_sectors(&self, dev: &mut dyn BlockDevice, first: u32) -> Result<Vec<u64>, &'static str> {
        let mut out = Vec::new();
        let mut cluster = first;
        let mut steps = 0u64;
        loop {
            if cluster < 2 || cluster as u64 >= self.cluster_count + 2 {
                return Err("corrupt directory chain");
            }
            let lba = self.cluster_to_sector(cluster);
            for s in 0..self.sectors_per_cluster {
                out.push(lba + s);
            }
            steps += 1;
            if steps > self.cluster_count {
                return Err("directory chain loops");
            }
            match self.next_cluster(dev, cluster)? {
                Some(next) => cluster = next,
                None => break,
            }
        }
        Ok(out)
    }

    /// LBAs of every sector of directory `dir`.
    fn dir_sectors(&self, dev: &mut dyn BlockDevice, dir: Dir) -> Result<Vec<u64>, &'static str> {
        match dir {
            Dir::Root => self.root_sectors(dev),
            Dir::Cluster(c) => self.chain_sectors(dev, c),
        }
    }

    /// The entries of `dir` (no deleted, volume-label, `.` or `..`), with
    /// their long names.
    pub fn entries(&self, dev: &mut dyn BlockDevice, dir: Dir) -> Result<Vec<DirEntry>, &'static str> {
        Ok(self.scan(dev, dir)?.items.into_iter().map(|i| i.entry).collect())
    }

    /// Read every slot of `dir`: the live entries with their long-name slots,
    /// and which slots are free (a 0x00 slot ends the directory: every slot
    /// after it is free too).
    fn scan(&self, dev: &mut dyn BlockDevice, dir: Dir) -> Result<Scan, &'static str> {
        let mut out = Scan { items: Vec::new(), slots: Vec::new() };
        let mut ended = false;
        let mut lfn = LfnRun::default();
        let mut sector = [0u8; SECTOR_SIZE];
        for lba in self.dir_sectors(dev, dir)? {
            if ended {
                for off in (0..SECTOR_SIZE).step_by(32) {
                    out.slots.push((lba, off, true));
                }
                continue;
            }
            dev.read_sector(lba, &mut sector)?;
            for off in (0..SECTOR_SIZE).step_by(32) {
                let e = &sector[off..off + 32];
                if ended || e[0] == 0x00 {
                    ended = true;
                    out.slots.push((lba, off, true));
                    continue;
                }
                if e[0] == 0xE5 {
                    out.slots.push((lba, off, true));
                    lfn = LfnRun::default();
                    continue;
                }
                out.slots.push((lba, off, false));
                if e[11] & 0x3F == 0x0F {
                    lfn.add(e, lba, off);
                    continue;
                }
                let run = core::mem::take(&mut lfn);
                if e[0] == b'.' || e[11] & 0x08 != 0 {
                    continue; // "." / ".." / volume label
                }
                let mut short = [0u8; 11];
                short.copy_from_slice(&e[..11]);
                let mut entry = parse_entry(e);
                let mut slots = Vec::new();
                if let Some(long) = run.finish(&short) {
                    // a long name that is only the short one in another case
                    // reads as the short name (the slots still belong to it)
                    if !same_name(&long, &entry.name) {
                        entry.name = long;
                    }
                    slots = run.slots;
                }
                out.items.push(Slotted { lba, off, lfn: slots, short, entry });
            }
        }
        Ok(out)
    }

    /// Find `name` (long or short, any case) in `dir`. Every path goes through
    /// here, folder by folder, so names are compared where they are read and
    /// nothing is kept but the entry that matches.
    fn find(&self, dev: &mut dyn BlockDevice, dir: Dir, name: &str) -> Result<Option<Slotted>, &'static str> {
        let first = name.bytes().next().unwrap_or(0);
        let mut sector = [0u8; SECTOR_SIZE];
        let mut units = [0u16; LFN_MAX];
        // the long name read so far: its length, the slot expected next, its checksum
        let (mut len, mut expect, mut sum) = (0usize, 0u8, 0u8);
        let mut slots = [(0u64, 0usize); LFN_MAX / 13];
        for lba in self.dir_sectors(dev, dir)? {
            dev.read_sector(lba, &mut sector)?;
            for off in (0..SECTOR_SIZE).step_by(32) {
                let e = &sector[off..off + 32];
                if e[0] == 0x00 {
                    return Ok(None);
                }
                if e[0] == 0xE5 {
                    len = 0;
                    continue;
                }
                if e[11] & 0x3F == 0x0F {
                    let seq = e[0] & 0x1F;
                    if e[0] & 0x40 != 0 && seq as usize <= LFN_MAX / 13 {
                        (len, expect, sum) = (13 * seq as usize, seq, e[13]);
                    }
                    if len == 0 || seq == 0 || seq != expect || e[13] != sum {
                        len = 0;
                        continue;
                    }
                    let at = (seq as usize - 1) * 13;
                    for (k, &o) in LFN_UNITS.iter().enumerate() {
                        units[at + k] = u16::from_le_bytes([e[o], e[o + 1]]);
                    }
                    slots[len / 13 - seq as usize] = (lba, off);
                    expect -= 1;
                    continue;
                }
                let read = core::mem::take(&mut len);
                if e[0] == b'.' || e[11] & 0x08 != 0 {
                    continue; // "." / ".." / volume label
                }
                let mut short = [0u8; 11];
                short.copy_from_slice(&e[..11]);
                let long = &units[..if expect == 0 { read } else { 0 }];
                let long = &long[..long.iter().position(|&u| u == 0).unwrap_or(long.len())];
                let named = !long.is_empty() && sum == lfn_checksum(&short);
                // most entries differ in their first letter already
                let maybe_short = !(first.is_ascii_graphic() && short[0].is_ascii_graphic()) || first.eq_ignore_ascii_case(&short[0]);
                if !(named && same_units(long, name)) && !(maybe_short && same_name(&decode_83(&short), name)) {
                    continue;
                }
                let mut entry = parse_entry(e);
                if named && !same_units(long, &entry.name) {
                    entry.name = from_units(long);
                }
                let lfn = if named { slots[..read / 13].to_vec() } else { Vec::new() };
                return Ok(Some(Slotted { lba, off, lfn, short, entry }));
            }
        }
        Ok(None)
    }

    /// The directory a volume-relative path names (`""` = the root).
    pub fn resolve_dir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Dir, &'static str> {
        let mut dir = Dir::Root;
        for comp in path.split('/').filter(|c| !c.is_empty()) {
            let found = self.find(dev, dir, comp)?;
            let e = found.ok_or("folder not found")?.entry;
            if !e.is_dir {
                return Err("not a folder");
            }
            dir = if e.cluster == 0 { Dir::Root } else { Dir::Cluster(e.cluster) };
        }
        Ok(dir)
    }

    /// Entry of a volume-relative path (the root itself has none).
    fn lookup_slots(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(Dir, Slotted), &'static str> {
        let (parent, name) = split_parent(path);
        if name.is_empty() {
            return Err("the root has no entry");
        }
        let dir = self.resolve_dir(dev, parent)?;
        Ok((dir, self.find(dev, dir, name)?.ok_or("not found")?))
    }

    fn lookup(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(Dir, u64, usize, DirEntry), &'static str> {
        let (dir, i) = self.lookup_slots(dev, path)?;
        Ok((dir, i.lba, i.off, i.entry))
    }

    /// List root-directory 8.3 names (for diagnostics).
    pub fn list_root(&self, dev: &mut dyn BlockDevice) -> Result<Vec<String>, &'static str> {
        Ok(self.entries(dev, Dir::Root)?.into_iter().map(|e| e.name).collect())
    }

    /// The entries of the folder at a volume-relative path.
    pub fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let dir = self.resolve_dir(dev, path)?;
        self.entries(dev, dir)
    }

    /// Name, kind, size and date of a volume-relative path (`""` = the root).
    pub fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        if path.trim_matches('/').is_empty() {
            return Ok(DirEntry { name: String::new(), is_dir: true, size: 0, cluster: 0, date: 0, time: 0 });
        }
        Ok(self.lookup(dev, path)?.3)
    }

    /// Read a file by volume-relative path (e.g. "BATANG.TXT", "APPS/A.TXT").
    pub fn read_file(&self, dev: &mut dyn BlockDevice, name: &str) -> Result<Vec<u8>, &'static str> {
        let (_, _, _, e) = self.lookup(dev, name).map_err(|_| "file not found")?;
        if e.is_dir {
            return Err("that is a folder");
        }
        let (mut cluster, size) = (e.cluster as u32, e.size as usize);

        // Whole sectors, read run by run: consecutive clusters (the usual
        // layout of a file written in one go) become one multi-sector read.
        let total = size.div_ceil(SECTOR_SIZE);
        let mut data = alloc::vec![0u8; total * SECTOR_SIZE];
        let mut done = 0usize; // sectors read
        let mut steps = 0u64;
        while done < total {
            if cluster < 2 || cluster as u64 >= self.cluster_count + 2 {
                return Err("corrupt cluster chain");
            }
            // extend the run while the chain continues in the next cluster
            let start = cluster;
            let mut run = 1u64;
            let mut next = self.next_cluster(dev, cluster)?;
            while (done as u64 + run * self.sectors_per_cluster) < total as u64 && next == Some(cluster + 1) && run < 64 {
                cluster += 1;
                run += 1;
                next = self.next_cluster(dev, cluster)?;
            }
            let n = ((run * self.sectors_per_cluster) as usize).min(total - done);
            dev.read_sectors(self.cluster_to_sector(start), &mut data[done * SECTOR_SIZE..(done + n) * SECTOR_SIZE])?;
            done += n;
            steps += run;
            if steps > self.cluster_count + 2 {
                return Err("cluster chain loops");
            }
            match next {
                Some(c) => cluster = c,
                None => break,
            }
        }
        if done < total {
            return Err("cluster chain ended early");
        }
        data.truncate(size);
        Ok(data)
    }
}

impl FatVolume {
    /// Up to `len` bytes of a file from byte `offset` (fewer at its end, none
    /// past it): the chain is walked to the cluster holding `offset`, then
    /// read run by run like [`Self::read_file`]. Lets a program read a large
    /// file (a game's data) in pieces instead of the kernel holding it whole.
    pub fn read_range(&self, dev: &mut dyn BlockDevice, name: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let (_, _, _, e) = self.lookup(dev, name).map_err(|_| "file not found")?;
        if e.is_dir {
            return Err("that is a folder");
        }
        let size = e.size as u64;
        if offset >= size || len == 0 {
            return Ok(Vec::new());
        }
        let len = (len as u64).min(size - offset) as usize;
        let cbytes = self.sectors_per_cluster * SECTOR_SIZE as u64;
        let mut cluster = e.cluster as u32;
        let mut steps = 0u64;
        for _ in 0..offset / cbytes {
            cluster = self.next_cluster(dev, cluster)?.ok_or("cluster chain ended early")?;
            steps += 1;
            if steps > self.cluster_count + 2 {
                return Err("cluster chain loops");
            }
        }
        // whole sectors from the one holding `offset`
        let first_sector = (offset % cbytes) / SECTOR_SIZE as u64;
        let skip = (offset % SECTOR_SIZE as u64) as usize;
        let total = (skip + len).div_ceil(SECTOR_SIZE);
        let mut data = alloc::vec![0u8; total * SECTOR_SIZE];
        let mut done = 0usize;
        let mut in_cluster = first_sector;
        while done < total {
            if cluster < 2 || cluster as u64 >= self.cluster_count + 2 {
                return Err("corrupt cluster chain");
            }
            let start = cluster;
            let mut run = 1u64;
            let mut next = self.next_cluster(dev, cluster)?;
            while (done as u64 + run * self.sectors_per_cluster - in_cluster) < total as u64 && next == Some(cluster + 1) && run < 64 {
                cluster += 1;
                run += 1;
                next = self.next_cluster(dev, cluster)?;
            }
            let n = ((run * self.sectors_per_cluster - in_cluster) as usize).min(total - done);
            dev.read_sectors(self.cluster_to_sector(start) + in_cluster, &mut data[done * SECTOR_SIZE..(done + n) * SECTOR_SIZE])?;
            done += n;
            in_cluster = 0;
            steps += run;
            if steps > self.cluster_count + 2 {
                return Err("cluster chain loops");
            }
            match next {
                Some(c) => cluster = c,
                None => break,
            }
        }
        if done < total {
            return Err("cluster chain ended early");
        }
        data.drain(..skip);
        data.truncate(len);
        Ok(data)
    }
}

/// "BATANG.TXT" → 11-byte space-padded 8.3 directory form.
fn encode_83(name: &str) -> Result<[u8; 11], &'static str> {
    let mut out = [b' '; 11];
    let mut parts = name.split('.');
    let base = parts.next().ok_or("empty name")?;
    let ext = parts.next().unwrap_or("");
    if base.is_empty() || base.len() > 8 || ext.len() > 3 || parts.next().is_some() {
        return Err("not a valid 8.3 name");
    }
    for (i, b) in base.bytes().enumerate() {
        out[i] = b.to_ascii_uppercase();
    }
    for (i, b) in ext.bytes().enumerate() {
        out[8 + i] = b.to_ascii_uppercase();
    }
    Ok(out)
}

fn decode_83(raw: &[u8]) -> String {
    let base: String = raw[..8].iter().map(|&b| b as char).collect();
    let ext: String = raw[8..11].iter().map(|&b| b as char).collect();
    let base = base.trim_end();
    let ext = ext.trim_end();
    if ext.is_empty() {
        String::from(base)
    } else {
        let mut s = String::from(base);
        s.push('.');
        s.push_str(ext);
        s
    }
}

/// Equal names, ignoring case (Unicode simple lower-casing; FAT names are
/// case-insensitive).
fn same_name(a: &str, b: &str) -> bool {
    a.chars().flat_map(char::to_lowercase).eq(b.chars().flat_map(char::to_lowercase))
}

/// [`same_name`] for a long name as the disk has it.
fn same_units(a: &[u16], b: &str) -> bool {
    let a = char::decode_utf16(a.iter().copied()).map(|c| c.unwrap_or(char::REPLACEMENT_CHARACTER));
    a.flat_map(char::to_lowercase).eq(b.chars().flat_map(char::to_lowercase))
}

fn from_units(units: &[u16]) -> String {
    char::decode_utf16(units.iter().copied()).map(|c| c.unwrap_or(char::REPLACEMENT_CHARACTER)).collect()
}

/// The checksum of a short name that every long-name slot carries.
fn lfn_checksum(short: &[u8; 11]) -> u8 {
    short.iter().fold(0u8, |sum, &b| (sum >> 1 | sum << 7).wrapping_add(b))
}

/// Offsets of the 13 UTF-16 units in a long-name slot.
const LFN_UNITS: [usize; 13] = [1, 3, 5, 7, 9, 14, 16, 18, 20, 22, 24, 28, 30];

/// Units of the longest run of long-name slots: 20 of them, 255 and a zero.
const LFN_MAX: usize = 260;

/// Long-name slots seen in a row, waiting for their short entry.
#[derive(Default)]
struct LfnRun {
    units: Vec<u16>,
    /// The sequence number the next slot must carry (counts down to 1).
    expect: u8,
    sum: u8,
    slots: Vec<(u64, usize)>,
    broken: bool,
}

impl LfnRun {
    fn add(&mut self, e: &[u8], lba: u64, off: usize) {
        let seq = e[0] & 0x1F;
        if e[0] & 0x40 != 0 {
            *self = LfnRun { units: alloc::vec![0; 13 * seq as usize], expect: seq, sum: e[13], ..Default::default() };
        }
        if self.broken || seq == 0 || seq != self.expect || e[13] != self.sum || self.units.is_empty() {
            self.broken = true;
            return;
        }
        let at = (seq as usize - 1) * 13;
        for (k, &o) in LFN_UNITS.iter().enumerate() {
            self.units[at + k] = u16::from_le_bytes([e[o], e[o + 1]]);
        }
        self.slots.push((lba, off));
        self.expect -= 1;
    }

    /// The long name, when the run is complete and belongs to `short`.
    fn finish(&self, short: &[u8; 11]) -> Option<String> {
        if self.broken || self.units.is_empty() || self.expect != 0 || self.sum != lfn_checksum(short) {
            return None;
        }
        let end = self.units.iter().position(|&u| u == 0).unwrap_or(self.units.len());
        let name = from_units(&self.units[..end]);
        (!name.is_empty()).then_some(name)
    }
}

/// A live directory entry and where its slots are.
#[derive(Clone)]
struct Slotted {
    /// The short entry.
    lba: u64,
    off: usize,
    /// Its long-name slots, in disk order (none for a plain 8.3 name).
    lfn: Vec<(u64, usize)>,
    short: [u8; 11],
    /// `name` is the long name when there is one.
    entry: DirEntry,
}

/// One pass over a directory.
struct Scan {
    items: Vec<Slotted>,
    /// Every slot in directory order: (sector, offset, free).
    slots: Vec<(u64, usize, bool)>,
}

/// Can `name` be a file name? (What Windows refuses, plus a 255-unit limit.)
pub fn valid_name(name: &str) -> bool {
    !name.is_empty()
        && name != "."
        && name != ".."
        && name.encode_utf16().count() <= 255
        && !name.ends_with('.')
        && !name.ends_with(' ')
        && !name.chars().any(|c| (c as u32) < 0x20 || matches!(c, '"' | '*' | '/' | ':' | '<' | '>' | '?' | '\\' | '|'))
}

/// Characters a short name may hold besides letters and digits.
fn short_char(c: char) -> bool {
    c.is_ascii_alphanumeric() || "$%'-_@~`!(){}^#&".contains(c)
}

/// `name` as a short entry alone when it has 8.3 shape (stored, and read
/// back, in upper case).
fn plain_83(name: &str) -> Option<([u8; 11], u8)> {
    let (base, ext) = match name.split_once('.') {
        Some((b, e)) => (b, e),
        None => (name, ""),
    };
    if base.is_empty() || base.len() > 8 || ext.len() > 3 || ext.contains('.') {
        return None;
    }
    if !base.chars().chain(ext.chars()).all(short_char) || (name.contains('.') && ext.is_empty()) {
        return None;
    }
    Some((encode_83(name).ok()?, 0))
}

/// The short name Windows would make for a long one: the letters and digits
/// that fit, upper case, then `~N` -- the lowest N no other entry uses.
fn generate_short(name: &str, taken: &[[u8; 11]]) -> Result<[u8; 11], &'static str> {
    let (base, ext) = match name.rfind('.') {
        Some(i) if i > 0 => (&name[..i], &name[i + 1..]),
        _ => (name, ""),
    };
    let clean = |part: &str, max: usize| -> Vec<u8> {
        part.chars()
            .filter(|&c| c != ' ' && c != '.')
            .map(|c| if short_char(c) { c.to_ascii_uppercase() as u8 } else { b'_' })
            .take(max)
            .collect()
    };
    let mut base = clean(base, 8);
    if base.is_empty() {
        base.push(b'_');
    }
    let ext = clean(ext, 3);
    for n in 1..1_000_000u32 {
        let mut digits = [0u8; 7];
        let mut k = digits.len();
        let mut v = n;
        while v > 0 {
            k -= 1;
            digits[k] = b'0' + (v % 10) as u8;
            v /= 10;
        }
        let tail = &digits[k..];
        let keep = base.len().min(8 - 1 - tail.len());
        let mut out = [b' '; 11];
        out[..keep].copy_from_slice(&base[..keep]);
        out[keep] = b'~';
        out[keep + 1..keep + 1 + tail.len()].copy_from_slice(tail);
        out[8..8 + ext.len()].copy_from_slice(&ext);
        if !taken.contains(&out) {
            return Ok(out);
        }
    }
    Err("no free short name")
}

/// The long-name slots of `name` for `short`, in disk order (highest first).
fn lfn_slots(name: &str, short: &[u8; 11]) -> Vec<[u8; 32]> {
    let units: Vec<u16> = name.encode_utf16().collect();
    let n = units.len().div_ceil(13);
    let sum = lfn_checksum(short);
    let mut out = Vec::with_capacity(n);
    for seq in (1..=n).rev() {
        let mut e = [0u8; 32];
        e[0] = seq as u8 | if seq == n { 0x40 } else { 0 };
        e[11] = 0x0F;
        e[13] = sum;
        for (k, &o) in LFN_UNITS.iter().enumerate() {
            let i = (seq - 1) * 13 + k;
            let u = match i.cmp(&units.len()) {
                core::cmp::Ordering::Less => units[i],
                core::cmp::Ordering::Equal => 0x0000,
                core::cmp::Ordering::Greater => 0xFFFF,
            };
            e[o..o + 2].copy_from_slice(&u.to_le_bytes());
        }
        out.push(e);
    }
    out
}

impl FatVolume {
    pub fn partition_start(&self) -> u64 {
        self.partition_start
    }

    /// End-of-chain marker for this FAT variant.
    fn eoc(&self) -> u32 {
        match self.kind {
            FatKind::Fat12 => 0xFFF,
            FatKind::Fat16 => 0xFFFF,
            FatKind::Fat32 => 0x0FFF_FFFF,
        }
    }

    /// Sector + byte offset of `cluster`'s entry in FAT copy `copy`.
    fn fat_pos(&self, copy: u64, cluster: u32) -> (u64, usize) {
        let offset = match self.kind {
            FatKind::Fat12 => cluster as u64 + cluster as u64 / 2,
            FatKind::Fat16 => cluster as u64 * 2,
            FatKind::Fat32 => cluster as u64 * 4,
        };
        // Copies are `fat_size` sectors apart. (The FAT12-only writer this
        // replaces used (data_start - fat_start) / 2, which also counts the
        // root directory — so it wrote the second FAT copy *into the root
        // directory*, corrupting entries 64+ of the /ram volume.)
        let base = self.fat_start + copy * self.fat_size;
        (base + offset / self.bytes_per_sector, (offset % self.bytes_per_sector) as usize)
    }

    /// Raw value of `cluster`'s FAT entry (first copy). 0 = free.
    fn fat_get(&self, dev: &mut dyn BlockDevice, cluster: u32) -> Result<u32, &'static str> {
        let (sec, idx) = self.fat_pos(0, cluster);
        let mut s0 = [0u8; SECTOR_SIZE];
        self.read_fat_sector(dev, sec, &mut s0)?;
        Ok(match self.kind {
            FatKind::Fat12 => {
                let hi = if idx + 1 < SECTOR_SIZE {
                    s0[idx + 1] as u32
                } else {
                    let mut s1 = [0u8; SECTOR_SIZE];
                    self.read_fat_sector(dev, sec + 1, &mut s1)?;
                    s1[0] as u32
                };
                let raw = s0[idx] as u32 | (hi << 8);
                if cluster & 1 == 0 { raw & 0xFFF } else { raw >> 4 }
            }
            FatKind::Fat16 => u16_at(&s0, idx) as u32,
            FatKind::Fat32 => (u32_at(&s0, idx) & 0x0FFF_FFFF) as u32,
        })
    }

    /// Write `cluster`'s FAT entry into every FAT copy.
    fn fat_set(&self, dev: &mut dyn BlockDevice, cluster: u32, value: u32) -> Result<(), &'static str> {
        self.drop_fat_cache();
        for copy in 0..self.num_fats {
            let (sec, idx) = self.fat_pos(copy, cluster);
            let mut s0 = [0u8; SECTOR_SIZE];
            dev.read_sector(sec, &mut s0)?;
            match self.kind {
                FatKind::Fat12 => {
                    let straddle = idx + 1 >= SECTOR_SIZE;
                    let mut s1 = [0u8; SECTOR_SIZE];
                    if straddle {
                        dev.read_sector(sec + 1, &mut s1)?;
                    }
                    let (mut b0, mut b1) = (s0[idx], if straddle { s1[0] } else { s0[idx + 1] });
                    if cluster & 1 == 0 {
                        b0 = (value & 0xFF) as u8;
                        b1 = (b1 & 0xF0) | ((value >> 8) & 0x0F) as u8;
                    } else {
                        b0 = (b0 & 0x0F) | ((value << 4) & 0xF0) as u8;
                        b1 = ((value >> 4) & 0xFF) as u8;
                    }
                    s0[idx] = b0;
                    if straddle {
                        s1[0] = b1;
                        dev.write_sector(sec + 1, &s1)?;
                    } else {
                        s0[idx + 1] = b1;
                    }
                }
                FatKind::Fat16 => s0[idx..idx + 2].copy_from_slice(&(value as u16).to_le_bytes()),
                FatKind::Fat32 => {
                    // The top 4 bits are reserved and must be preserved.
                    let old = u32_at(&s0, idx) as u32;
                    let v = (old & 0xF000_0000) | (value & 0x0FFF_FFFF);
                    s0[idx..idx + 4].copy_from_slice(&v.to_le_bytes());
                }
            }
            dev.write_sector(sec, &s0)?;
        }
        Ok(())
    }

    /// Visit (cluster, value) for every data cluster in order until `f`
    /// returns true. FAT16/32 read each FAT sector once (a per-cluster read
    /// cost ~5000 PIO sector reads per scan of the 5 MiB /disk); FAT12's
    /// 1.5-byte entries go through `fat_get`.
    fn scan_fat(
        &self,
        dev: &mut dyn BlockDevice,
        mut f: impl FnMut(u32, u32) -> bool,
    ) -> Result<(), &'static str> {
        let end = (self.cluster_count + 2) as u32;
        if self.kind == FatKind::Fat12 {
            for c in 2..end {
                if f(c, self.fat_get(dev, c)?) {
                    break;
                }
            }
            return Ok(());
        }
        let width = if self.kind == FatKind::Fat16 { 2 } else { 4 };
        let per_sector = SECTOR_SIZE as u32 / width;
        let mut sector = [0u8; SECTOR_SIZE];
        let mut loaded = u64::MAX;
        for c in 2..end {
            let lba = self.fat_start + (c / per_sector) as u64;
            if lba != loaded {
                dev.read_sector(lba, &mut sector)?;
                loaded = lba;
            }
            let idx = ((c % per_sector) * width) as usize;
            let v = if width == 2 {
                u16_at(&sector, idx) as u32
            } else {
                (u32_at(&sector, idx) & 0x0FFF_FFFF) as u32
            };
            if f(c, v) {
                break;
            }
        }
        Ok(())
    }

    /// Find `n` free clusters, lowest first.
    fn alloc_clusters(&self, dev: &mut dyn BlockDevice, n: u64) -> Result<Vec<u32>, &'static str> {
        let mut chain = Vec::new();
        if n > 0 {
            self.scan_fat(dev, |c, v| {
                if v == 0 {
                    chain.push(c);
                }
                chain.len() as u64 >= n
            })?;
        }
        if (chain.len() as u64) < n {
            return Err("not enough free clusters");
        }
        Ok(chain)
    }

    /// Mark every cluster of the chain starting at `first` free.
    fn free_chain(&self, dev: &mut dyn BlockDevice, first: u32) -> Result<(), &'static str> {
        let mut c = first;
        let mut steps = 0u64;
        while c >= 2 && (c as u64) < self.cluster_count + 2 {
            let next = self.fat_get(dev, c)?;
            self.fat_set(dev, c, 0)?;
            dev.discard(self.cluster_to_sector(c), self.sectors_per_cluster);
            steps += 1;
            // Stop at end of chain (>= 0x..FF8) or on a loop in a corrupt FAT.
            if steps > self.cluster_count || next >= (self.eoc() & !7) {
                break;
            }
            c = next;
        }
        Ok(())
    }

    /// LBAs of every root-directory sector.
    fn root_sectors(&self, dev: &mut dyn BlockDevice) -> Result<Vec<u64>, &'static str> {
        let mut out = Vec::new();
        match self.kind {
            FatKind::Fat12 | FatKind::Fat16 => {
                for s in 0..self.root_dir_sectors {
                    out.push(self.root_dir_start + s);
                }
            }
            FatKind::Fat32 => {
                let mut cluster = self.root_cluster;
                loop {
                    let first = self.cluster_to_sector(cluster);
                    for s in 0..self.sectors_per_cluster {
                        out.push(first + s);
                    }
                    match self.next_cluster(dev, cluster)? {
                        Some(next) => cluster = next,
                        None => break,
                    }
                }
            }
        }
        Ok(out)
    }

    /// FAT32 keeps a free-cluster hint in FSInfo; once we change the FAT it
    /// would be stale, so mark it "unknown" (0xFFFFFFFF), which every FAT
    /// implementation must accept and recompute.
    fn invalidate_fsinfo(&self, dev: &mut dyn BlockDevice) -> Result<(), &'static str> {
        if self.fsinfo_sector == 0 {
            return Ok(());
        }
        let mut s = [0u8; SECTOR_SIZE];
        dev.read_sector(self.fsinfo_sector, &mut s)?;
        if u32_at(&s, 0) != 0x4161_5252 || u32_at(&s, 484) != 0x6141_7272 {
            return Ok(()); // not a valid FSInfo sector; leave it alone
        }
        if u32_at(&s, 488) == 0xFFFF_FFFF && u32_at(&s, 492) == 0xFFFF_FFFF {
            return Ok(());
        }
        s[488..492].copy_from_slice(&0xFFFF_FFFFu32.to_le_bytes());
        s[492..496].copy_from_slice(&0xFFFF_FFFFu32.to_le_bytes());
        dev.write_sector(self.fsinfo_sector, &s)
    }

    /// A full directory gets one more cluster (the fixed FAT12/16 root cannot
    /// grow): zeroed first (so it reads as "end of directory"), marked
    /// end-of-chain, then linked after the directory's last cluster. Returns
    /// its first slot.
    fn grow_dir(&self, dev: &mut dyn BlockDevice, dir: Dir) -> Result<(u64, usize), &'static str> {
        let head = match dir {
            Dir::Root if self.kind != FatKind::Fat32 => return Err("root directory is full"),
            Dir::Root => self.root_cluster,
            Dir::Cluster(c) => c,
        };
        self.invalidate_fsinfo(dev)?;
        let new = *self.alloc_clusters(dev, 1)?.first().ok_or("not enough free clusters")?;
        let first = self.cluster_to_sector(new);
        dev.write_data(first, &alloc::vec![0u8; self.sectors_per_cluster as usize * SECTOR_SIZE])?;
        self.fat_set(dev, new, self.eoc())?;
        let mut last = head;
        let mut steps = 0u64;
        while let Some(next) = self.next_cluster(dev, last)? {
            last = next;
            steps += 1;
            if steps > self.cluster_count {
                return Err("directory chain loops");
            }
        }
        self.fat_set(dev, last, new)?;
        Ok((first, 0))
    }

    /// Write 32-byte entries into slots (read-modify-write, one write per
    /// sector).
    fn write_slots(&self, dev: &mut dyn BlockDevice, writes: &[((u64, usize), [u8; 32])]) -> Result<(), &'static str> {
        let mut sector = [0u8; SECTOR_SIZE];
        let mut at: Option<u64> = None;
        for &((lba, off), ref e) in writes {
            if at != Some(lba) {
                if let Some(prev) = at {
                    dev.write_sector(prev, &sector)?;
                }
                dev.read_sector(lba, &mut sector)?;
                at = Some(lba);
            }
            sector[off..off + 32].copy_from_slice(e);
        }
        if let Some(prev) = at {
            dev.write_sector(prev, &sector)?;
        }
        Ok(())
    }

    /// Mark an entry and its long-name slots deleted.
    fn remove_slots(&self, dev: &mut dyn BlockDevice, item: &Slotted) -> Result<(), &'static str> {
        let mut sector = [0u8; SECTOR_SIZE];
        let mut all = item.lfn.clone();
        all.push((item.lba, item.off));
        let mut at: Option<u64> = None;
        for (lba, off) in all {
            if at != Some(lba) {
                if let Some(prev) = at {
                    dev.write_sector(prev, &sector)?;
                }
                dev.read_sector(lba, &mut sector)?;
                at = Some(lba);
            }
            sector[off] = 0xE5;
        }
        if let Some(prev) = at {
            dev.write_sector(prev, &sector)?;
        }
        Ok(())
    }

    /// Add `name` to `dir` as `template` (a filled short entry whose name and
    /// case bits are replaced): a plain 8.3 name takes one slot, any other a
    /// generated short name behind its long-name slots, all in one run of
    /// free slots (the directory grows when it has none long enough).
    /// `exclude` = an entry being renamed, whose short name may be reused.
    /// Returns the short entry's slot.
    fn create_entry(
        &self,
        dev: &mut dyn BlockDevice,
        dir: Dir,
        name: &str,
        template: &[u8; 32],
        exclude: Option<(u64, usize)>,
    ) -> Result<(u64, usize), &'static str> {
        if !valid_name(name) {
            return Err("not a valid file name");
        }
        for _ in 0..4 {
            let scan = self.scan(dev, dir)?;
            let taken: Vec<[u8; 11]> =
                scan.items.iter().filter(|i| Some((i.lba, i.off)) != exclude).map(|i| i.short).collect();
            let (short, case, lfn) = match plain_83(name) {
                Some((short, case)) if !taken.contains(&short) => (short, case, Vec::new()),
                _ => {
                    let short = generate_short(name, &taken)?;
                    (short, 0u8, lfn_slots(name, &short))
                }
            };
            let need = lfn.len() + 1;
            // the first run of `need` free slots
            let mut run = 0usize;
            let mut start = None;
            for (k, &(_, _, free)) in scan.slots.iter().enumerate() {
                run = if free { run + 1 } else { 0 };
                if run == need {
                    start = Some(k + 1 - need);
                    break;
                }
            }
            let Some(start) = start else {
                self.grow_dir(dev, dir)?;
                continue;
            };
            let mut entry = *template;
            entry[..11].copy_from_slice(&short);
            entry[12] = case;
            let mut writes = Vec::with_capacity(need);
            for (k, e) in lfn.iter().chain(core::iter::once(&entry)).enumerate() {
                let (lba, off, _) = scan.slots[start + k];
                writes.push(((lba, off), *e));
            }
            let at = writes[need - 1].0;
            self.write_slots(dev, &writes)?;
            return Ok(at);
        }
        Err("directory is full")
    }

    /// Fill a 32-byte directory entry.
    fn make_entry(entry: &mut [u8], name: &[u8; 11], attr: u8, cluster: u32, size: u32) {
        entry.fill(0);
        entry[..11].copy_from_slice(name);
        entry[11] = attr;
        let (time, date) = fat_timestamp();
        entry[14..16].copy_from_slice(&time.to_le_bytes()); // created
        entry[16..18].copy_from_slice(&date.to_le_bytes());
        entry[18..20].copy_from_slice(&date.to_le_bytes()); // accessed
        entry[20..22].copy_from_slice(&((cluster >> 16) as u16).to_le_bytes());
        entry[22..24].copy_from_slice(&time.to_le_bytes()); // modified
        entry[24..26].copy_from_slice(&date.to_le_bytes());
        entry[26..28].copy_from_slice(&(cluster as u16).to_le_bytes());
        entry[28..32].copy_from_slice(&size.to_le_bytes());
    }

    fn new_entry(attr: u8, cluster: u32, size: u32) -> [u8; 32] {
        let mut e = [0u8; 32];
        Self::make_entry(&mut e, b"           ", attr, cluster, size);
        e
    }

    /// Create the folder `path` (its parent must exist).
    pub fn mkdir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.transact(dev, |v, d| v.mkdir_in(d, path))
    }

    fn mkdir_in(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        let (parent, name) = split_parent(path);
        if !valid_name(name) {
            return Err("not a valid file name");
        }
        let dir = self.resolve_dir(dev, parent)?;
        if self.find(dev, dir, name)?.is_some() {
            return Err("a file or folder with that name exists");
        }
        self.invalidate_fsinfo(dev)?;
        // 1. the folder's own cluster: "." and "..", the rest zero
        let new = *self.alloc_clusters(dev, 1)?.first().ok_or("not enough free clusters")?;
        let first = self.cluster_to_sector(new);
        if self.sectors_per_cluster > 1 {
            dev.write_data(first + 1, &alloc::vec![0u8; (self.sectors_per_cluster as usize - 1) * SECTOR_SIZE])?;
        }
        let mut sector = [0u8; SECTOR_SIZE];
        let parent_cluster = match dir {
            Dir::Root => 0, // ".." of a top-level folder is 0, even on FAT32
            Dir::Cluster(c) => c,
        };
        Self::make_entry(&mut sector[0..32], b".          ", 0x10, new, 0);
        Self::make_entry(&mut sector[32..64], b"..         ", 0x10, parent_cluster, 0);
        dev.write_sector(first, &sector)?;
        self.fat_set(dev, new, self.eoc())?;
        // 2. its entry in the parent
        self.create_entry(dev, dir, name, &Self::new_entry(0x10, new, 0), None)?;
        Ok(())
    }

    /// Rename and / or move `from` to `to` (both volume-relative; the target
    /// must not exist). The 32-byte entry is relinked, so the data stays put;
    /// a moved folder gets its ".." updated.
    pub fn rename(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        self.guard(from)?;
        self.guard(to)?;
        self.transact(dev, |v, d| v.rename_in(d, from, to))
    }

    fn rename_in(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        let (_, src) = self.lookup_slots(dev, from)?;
        let e = src.entry.clone();
        let (to_parent, to_name) = split_parent(to);
        if !valid_name(to_name) {
            return Err("not a valid file name");
        }
        let dest = self.resolve_dir(dev, to_parent)?;
        if e.is_dir {
            // never into itself or below itself
            let mut dir = Dir::Root;
            for comp in to_parent.split('/').filter(|c| !c.is_empty()) {
                let found = self.find(dev, dir, comp)?;
                let d = found.ok_or("folder not found")?.entry;
                if d.cluster == e.cluster {
                    return Err("cannot move a folder into itself");
                }
                dir = Dir::Cluster(d.cluster);
            }
        }
        let existing = self.find(dev, dest, to_name)?;
        if let Some(x) = existing {
            if (x.lba, x.off) != (src.lba, src.off) {
                return Err("a file or folder with that name exists");
            }
            if x.entry.name == to_name {
                return Ok(()); // same name, same place
            }
            // the same entry under another case: written anew below
        }
        // 1. the new entry (a copy of the old one with the new name)
        let mut sector = [0u8; SECTOR_SIZE];
        dev.read_sector(src.lba, &mut sector)?;
        let mut template = [0u8; 32];
        template.copy_from_slice(&sector[src.off..src.off + 32]);
        self.create_entry(dev, dest, to_name, &template, Some((src.lba, src.off)))?;
        // 2. the old one is deleted (its slots are read again: they may share
        // a sector with the new ones)
        self.remove_slots(dev, &src)?;
        // 3. a moved folder's ".." points at its new parent
        if e.is_dir && e.cluster >= 2 {
            let parent_cluster = match dest {
                Dir::Root => 0,
                Dir::Cluster(c) => c,
            };
            let first = self.cluster_to_sector(e.cluster);
            dev.read_sector(first, &mut sector)?;
            if &sector[32..34] == b".." {
                sector[32 + 20..32 + 22].copy_from_slice(&((parent_cluster >> 16) as u16).to_le_bytes());
                sector[32 + 26..32 + 28].copy_from_slice(&(parent_cluster as u16).to_le_bytes());
                dev.write_sector(first, &sector)?;
            }
        }
        Ok(())
    }

    /// `data` into fresh clusters, those side by side in one go; what is left
    /// of the last one reads as zeros.
    fn write_clusters(&self, dev: &mut dyn BlockDevice, chain: &[u32], data: &[u8]) -> Result<(), &'static str> {
        let cluster_bytes = self.sectors_per_cluster as usize * SECTOR_SIZE;
        let mut i = 0;
        while i < chain.len() {
            let n = 1 + chain[i..].windows(2).take_while(|w| w[1] == w[0] + 1).count();
            let part = &data[(i * cluster_bytes).min(data.len())..((i + n) * cluster_bytes).min(data.len())];
            let at = self.cluster_to_sector(chain[i]);
            let (whole, tail) = part.split_at(part.len() / SECTOR_SIZE * SECTOR_SIZE);
            if !whole.is_empty() {
                dev.write_data(at, whole)?;
            }
            if whole.len() < n * cluster_bytes {
                let mut last = alloc::vec![0u8; n * cluster_bytes - whole.len()];
                last[..tail.len()].copy_from_slice(tail);
                dev.write_data(at + (whole.len() / SECTOR_SIZE) as u64, &last)?;
            }
            i += n;
        }
        Ok(())
    }

    /// Create or overwrite the file at a volume-relative path with `data`.
    pub fn write_file(&self, dev: &mut dyn BlockDevice, name: &str, data: &[u8]) -> Result<(), &'static str> {
        self.guard(name)?;
        self.transact(dev, |v, d| v.write_file_in(d, name, data))
    }

    fn write_file_in(&self, dev: &mut dyn BlockDevice, name: &str, data: &[u8]) -> Result<(), &'static str> {
        let (parent, file) = split_parent(name);
        if !valid_name(file) {
            return Err("not a valid file name");
        }
        let dir = self.resolve_dir(dev, parent)?;
        let existing = self.find(dev, dir, file)?;
        if matches!(existing, Some(ref x) if x.entry.is_dir) {
            return Err("a folder with that name exists");
        }
        let existing = existing.map(|x| (x.lba, x.off, x.entry.cluster));
        self.invalidate_fsinfo(dev)?;

        // 1. Data into freshly allocated clusters (an empty file has none).
        let cluster_bytes = self.sectors_per_cluster * self.bytes_per_sector;
        let needed = (data.len() as u64).div_ceil(cluster_bytes);
        let chain = self.alloc_clusters(dev, needed)?;
        self.write_clusters(dev, &chain, data)?;
        // 2. Link the chain (each entry -> next, last -> end of chain).
        for i in 0..chain.len() {
            let value = if i + 1 < chain.len() { chain[i + 1] } else { self.eoc() };
            self.fat_set(dev, chain[i], value)?;
        }
        // 3. Point the directory entry at the new data (archive bit); an
        // existing file keeps its names.
        let first_cluster = chain.first().copied().unwrap_or(0);
        match existing {
            Some((lba, off, _)) => {
                let mut sector = [0u8; SECTOR_SIZE];
                dev.read_sector(lba, &mut sector)?;
                let mut short = [0u8; 11];
                short.copy_from_slice(&sector[off..off + 11]);
                let case = sector[off + 12];
                Self::make_entry(&mut sector[off..off + 32], &short, 0x20, first_cluster, data.len() as u32);
                sector[off + 12] = case;
                dev.write_sector(lba, &sector)?;
            }
            None => {
                self.create_entry(dev, dir, file, &Self::new_entry(0x20, first_cluster, data.len() as u32), None)?;
            }
        }
        // 4. Only now release what the old version occupied.
        if let Some((_, _, old)) = existing {
            self.free_chain(dev, old)?;
        }
        Ok(())
    }

    /// Add `data` to the end of a file (created when missing). Nothing already
    /// written is rewritten: the tail of the last cluster is filled, new
    /// clusters are written and linked, then the entry's size grows -- the
    /// same order as `write_file` (data, FAT, entry), so a crash in between
    /// leaves the old file intact (at worst leaked clusters).
    pub fn append_file(&self, dev: &mut dyn BlockDevice, name: &str, data: &[u8]) -> Result<(), &'static str> {
        self.guard(name)?;
        self.transact(dev, |v, d| v.append_file_in(d, name, data))
    }

    fn append_file_in(&self, dev: &mut dyn BlockDevice, name: &str, data: &[u8]) -> Result<(), &'static str> {
        let (lba, off, e) = match self.lookup(dev, name) {
            Ok((_, lba, off, e)) => (lba, off, e),
            Err(_) => return self.write_file_in(dev, name, data),
        };
        if e.is_dir {
            return Err("a folder with that name exists");
        }
        if data.is_empty() {
            return Ok(());
        }
        let size = e.size as u64;
        let total = size + data.len() as u64;
        if total > u32::MAX as u64 {
            return Err("file would exceed 4 GiB");
        }
        if size == 0 || e.cluster < 2 {
            // nothing on disk yet: the plain writer does exactly this
            return self.write_file_in(dev, name, data);
        }
        self.invalidate_fsinfo(dev)?;
        let bps = self.bytes_per_sector;
        let cluster_bytes = self.sectors_per_cluster * bps;
        // 1. the last cluster of the chain
        let count = size.div_ceil(cluster_bytes);
        let mut last = e.cluster;
        for _ in 1..count {
            last = self.next_cluster(dev, last)?.ok_or("cluster chain shorter than the file")?;
        }
        // 2. fill its unused tail
        let used = size - (count - 1) * cluster_bytes; // 1..=cluster_bytes
        let mut done = 0usize;
        if used < cluster_bytes {
            done = data.len().min((cluster_bytes - used) as usize);
            crate::fs::write_bytes(dev, self.cluster_to_sector(last) * bps + used, &data[..done])?;
        }
        // 3. the rest into new clusters, linked behind the old chain
        let rest = &data[done..];
        if !rest.is_empty() {
            let chain = self.alloc_clusters(dev, (rest.len() as u64).div_ceil(cluster_bytes))?;
            self.write_clusters(dev, &chain, rest)?;
            for i in 0..chain.len() {
                let value = if i + 1 < chain.len() { chain[i + 1] } else { self.eoc() };
                self.fat_set(dev, chain[i], value)?;
            }
            self.fat_set(dev, last, chain[0])?;
        }
        // 4. the entry: new size + modification time
        let mut sector = [0u8; SECTOR_SIZE];
        dev.read_sector(lba, &mut sector)?;
        let (time, date) = fat_timestamp();
        sector[off + 22..off + 24].copy_from_slice(&time.to_le_bytes());
        sector[off + 24..off + 26].copy_from_slice(&date.to_le_bytes());
        sector[off + 28..off + 32].copy_from_slice(&(total as u32).to_le_bytes());
        dev.write_sector(lba, &sector)?;
        Ok(())
    }

    /// Write `data` at byte `offset` of a file that exists. What is there is
    /// overwritten where it lies; what goes past the end is appended.
    pub fn write_range(&self, dev: &mut dyn BlockDevice, name: &str, offset: u64, data: &[u8]) -> Result<(), &'static str> {
        self.guard(name)?;
        let size = self.file_size(dev, name)?;
        if offset > size {
            self.transact(dev, |v, d| v.fill_in(d, name, offset - size))?;
        }
        self.transact(dev, |v, d| v.write_range_in(d, name, offset, data))
    }

    fn file_size(&self, dev: &mut dyn BlockDevice, name: &str) -> Result<u64, &'static str> {
        let (_, _, _, e) = self.lookup(dev, name).map_err(|_| "file not found")?;
        match e.is_dir {
            true => Err("that is a folder"),
            false => Ok(e.size as u64),
        }
    }

    fn fill_in(&self, dev: &mut dyn BlockDevice, name: &str, mut count: u64) -> Result<(), &'static str> {
        let zeros = alloc::vec![0u8; count.min(256 * 1024) as usize];
        while count > 0 {
            let n = count.min(zeros.len() as u64);
            self.append_file_in(dev, name, &zeros[..n as usize])?;
            count -= n;
        }
        Ok(())
    }

    /// The cluster that holds byte `at` of a chain.
    fn cluster_at(&self, dev: &mut dyn BlockDevice, first: u32, at: u64) -> Result<u32, &'static str> {
        let steps = at / (self.sectors_per_cluster * self.bytes_per_sector);
        if steps > self.cluster_count {
            return Err("cluster chain shorter than the file");
        }
        let mut cluster = first;
        for _ in 0..steps {
            cluster = self.next_cluster(dev, cluster)?.ok_or("cluster chain shorter than the file")?;
        }
        Ok(cluster)
    }

    fn write_range_in(&self, dev: &mut dyn BlockDevice, name: &str, offset: u64, data: &[u8]) -> Result<(), &'static str> {
        let (_, _, _, e) = self.lookup(dev, name).map_err(|_| "file not found")?;
        let size = e.size as u64;
        let here = (size.saturating_sub(offset)).min(data.len() as u64) as usize;
        let (over, rest) = data.split_at(here);
        if !over.is_empty() {
            let bps = self.bytes_per_sector;
            let cluster_bytes = self.sectors_per_cluster * bps;
            let mut cluster = self.cluster_at(dev, e.cluster, offset)?;
            let mut pos = offset % cluster_bytes;
            let mut done = 0;
            while done < over.len() {
                // as many clusters as lie side by side
                let first = cluster;
                let mut room = cluster_bytes - pos;
                let mut next = None;
                while room < (over.len() - done) as u64 {
                    let after = self.next_cluster(dev, cluster)?.ok_or("cluster chain shorter than the file")?;
                    if after != cluster + 1 {
                        next = Some(after);
                        break;
                    }
                    cluster = after;
                    room += cluster_bytes;
                }
                let n = (over.len() - done).min(room as usize);
                crate::fs::write_bytes(dev, self.cluster_to_sector(first) * bps + pos, &over[done..done + n])?;
                done += n;
                pos = 0;
                cluster = next.unwrap_or(cluster);
            }
        }
        match rest.is_empty() {
            true => Ok(()),
            false => self.append_file_in(dev, name, rest),
        }
    }

    /// Cut a file to `size` bytes, or fill it up to that with zeros.
    pub fn truncate_file(&self, dev: &mut dyn BlockDevice, name: &str, size: u64) -> Result<(), &'static str> {
        self.guard(name)?;
        if size > u32::MAX as u64 {
            return Err("file would exceed 4 GiB");
        }
        let now = self.file_size(dev, name)?;
        self.transact(dev, |v, d| match size {
            _ if size >= now => v.fill_in(d, name, size - now),
            0 => v.write_file_in(d, name, &[]),
            _ => v.cut_in(d, name, size),
        })
    }

    fn cut_in(&self, dev: &mut dyn BlockDevice, name: &str, size: u64) -> Result<(), &'static str> {
        let (_, lba, off, e) = self.lookup(dev, name)?;
        let last = self.cluster_at(dev, e.cluster, size - 1)?;
        self.invalidate_fsinfo(dev)?;
        // The entry first: until the chain is cut the file only has clusters
        // to spare.
        let mut sector = [0u8; SECTOR_SIZE];
        dev.read_sector(lba, &mut sector)?;
        let (time, date) = fat_timestamp();
        sector[off + 22..off + 24].copy_from_slice(&time.to_le_bytes());
        sector[off + 24..off + 26].copy_from_slice(&date.to_le_bytes());
        sector[off + 28..off + 32].copy_from_slice(&(size as u32).to_le_bytes());
        dev.write_sector(lba, &sector)?;
        if let Some(rest) = self.next_cluster(dev, last)? {
            self.fat_set(dev, last, self.eoc())?;
            self.free_chain(dev, rest)?;
        }
        Ok(())
    }

    /// Delete a file, or an empty folder, and free its clusters.
    pub fn delete_file(&self, dev: &mut dyn BlockDevice, name: &str) -> Result<(), &'static str> {
        self.guard(name)?;
        self.transact(dev, |v, d| v.delete_file_in(d, name))
    }

    fn delete_file_in(&self, dev: &mut dyn BlockDevice, name: &str) -> Result<(), &'static str> {
        let (_, item) = self.lookup_slots(dev, name).map_err(|_| "file not found")?;
        let e = &item.entry;
        if e.is_dir && e.cluster >= 2 && !self.entries(dev, Dir::Cluster(e.cluster))?.is_empty() {
            return Err("folder is not empty");
        }
        let first = e.cluster;
        self.invalidate_fsinfo(dev)?;
        self.remove_slots(dev, &item)?; // the entry and its long-name slots
        self.free_chain(dev, first)
    }

    /// (free data clusters, cluster size in bytes).
    pub fn free_space(&self, dev: &mut dyn BlockDevice) -> Result<(u64, u64), &'static str> {
        let mut free = 0;
        self.scan_fat(dev, |_, v| {
            if v == 0 {
                free += 1;
            }
            false
        })?;
        Ok((free, self.sectors_per_cluster * self.bytes_per_sector))
    }
}

/// Current CMOS time as FAT (time, date) words.
pub fn fat_timestamp() -> (u16, u16) {
    let (year, month, day, hour, min, sec) = crate::clock::now();
    let time = (hour as u16) << 11 | (min as u16) << 5 | (sec as u16) / 2;
    let date = (year.saturating_sub(1980) & 0x7F) << 9 | (month as u16) << 5 | day as u16;
    (time, date)
}

/// Format a device as an empty FAT12 volume (superfloppy, VBR at LBA 0).
pub fn format_fat12(dev: &mut dyn BlockDevice) -> Result<(), &'static str> {
    let total = dev.sector_count();
    if total < 64 || total > 0xFFFF {
        return Err("ramdisk size unsuitable for FAT12");
    }
    let reserved = 1u64;
    let num_fats = 2u64;
    let root_entries = 512u64;
    let root_sectors = root_entries * 32 / SECTOR_SIZE as u64;
    let fat_size = 12u64; // 12 sectors -> 4096 FAT12 entries, enough here

    let mut vbr = [0u8; SECTOR_SIZE];
    vbr[0] = 0xEB;
    vbr[1] = 0x3C;
    vbr[2] = 0x90;
    vbr[3..11].copy_from_slice(b"BZDAHAN ");
    vbr[11..13].copy_from_slice(&(SECTOR_SIZE as u16).to_le_bytes());
    vbr[13] = 1; // sectors per cluster
    vbr[14..16].copy_from_slice(&(reserved as u16).to_le_bytes());
    vbr[16] = num_fats as u8;
    vbr[17..19].copy_from_slice(&(root_entries as u16).to_le_bytes());
    vbr[19..21].copy_from_slice(&(total as u16).to_le_bytes());
    vbr[21] = 0xF8; // media
    vbr[22..24].copy_from_slice(&(fat_size as u16).to_le_bytes());
    vbr[24..26].copy_from_slice(&32u16.to_le_bytes()); // sectors per track
    vbr[26..28].copy_from_slice(&2u16.to_le_bytes()); // heads
    vbr[38] = 0x29; // extended boot signature
    vbr[43..54].copy_from_slice(b"BZ RAMDISK "); // volume label
    vbr[54..62].copy_from_slice(b"FAT12   ");
    vbr[510] = 0x55;
    vbr[511] = 0xAA;
    dev.write_sector(0, &vbr)?;

    // Zero the FATs and root directory.
    let zero = [0u8; SECTOR_SIZE];
    let data_start = reserved + num_fats * fat_size + root_sectors;
    for lba in 1..data_start {
        dev.write_sector(lba, &zero)?;
    }
    // FAT[0] = media | 0xF00, FAT[1] = EOC. In FAT12 packed bytes: F8 FF FF.
    for copy in 0..num_fats {
        let mut fat0 = [0u8; SECTOR_SIZE];
        fat0[0] = 0xF8;
        fat0[1] = 0xFF;
        fat0[2] = 0xFF;
        dev.write_sector(reserved + copy * fat_size, &fat0)?;
    }
    Ok(())
}

/// Make `dev` (a whole partition) an empty FAT32 volume. `hidden` = the
/// sectors before it on the disk, `serial` = any number.
pub fn format_fat32(dev: &mut dyn BlockDevice, label: &str, hidden: u64, serial: u32) -> Result<(), &'static str> {
    let total = dev.sector_count().min(u32::MAX as u64);
    const RESERVED: u64 = 32;
    // cluster sizes as Windows picks them, smaller where FAT32 needs 65525
    let mut cluster: u64 = match total >> 11 {
        0..=8191 => 8,
        8192..=16383 => 16,
        16384..=32767 => 32,
        _ => 64,
    };
    while cluster > 1 && total / cluster < 70_000 {
        cluster /= 2;
    }
    // each FAT sector maps 128 clusters: solve for its size, rounding up
    let fat = (total - RESERVED.min(total)).div_ceil(128 * cluster + 2);
    let data = RESERVED + 2 * fat;
    if total <= data || (total - data) / cluster < 65_525 {
        return Err("FAT32 butuh partisi minimal 34 MiB");
    }
    let mut name = [b' '; 11];
    for (to, c) in name.iter_mut().zip(label.chars().filter(|c| c.is_ascii_alphanumeric() || " -_".contains(*c))) {
        *to = c.to_ascii_uppercase() as u8;
    }
    let mut v = [0u8; SECTOR_SIZE];
    v[..3].copy_from_slice(&[0xEB, 0x58, 0x90]);
    v[3..11].copy_from_slice(b"BUITENZG");
    v[11..13].copy_from_slice(&(SECTOR_SIZE as u16).to_le_bytes());
    v[13] = cluster as u8;
    v[14..16].copy_from_slice(&(RESERVED as u16).to_le_bytes());
    v[16] = 2;
    v[21] = 0xF8;
    v[24..26].copy_from_slice(&63u16.to_le_bytes());
    v[26..28].copy_from_slice(&255u16.to_le_bytes());
    v[28..32].copy_from_slice(&(hidden.min(u32::MAX as u64) as u32).to_le_bytes());
    v[32..36].copy_from_slice(&(total as u32).to_le_bytes());
    v[36..40].copy_from_slice(&(fat as u32).to_le_bytes());
    v[44..48].copy_from_slice(&2u32.to_le_bytes()); // root cluster
    v[48..50].copy_from_slice(&1u16.to_le_bytes()); // FSInfo
    v[50..52].copy_from_slice(&6u16.to_le_bytes()); // backup boot sector
    v[64] = 0x80;
    v[66] = 0x29;
    v[67..71].copy_from_slice(&serial.to_le_bytes());
    v[71..82].copy_from_slice(&name);
    v[82..90].copy_from_slice(b"FAT32   ");
    // started by a BIOS on its own it has nothing to say: `int 18h`, halt
    v[90..94].copy_from_slice(&[0xCD, 0x18, 0xF4, 0xFD]);
    v[510] = 0x55;
    v[511] = 0xAA;
    let mut info = [0u8; SECTOR_SIZE];
    info[..4].copy_from_slice(b"RRaA");
    info[484..488].copy_from_slice(b"rrAa");
    info[488..492].copy_from_slice(&(((total - data) / cluster - 1) as u32).to_le_bytes());
    info[492..496].copy_from_slice(&3u32.to_le_bytes());
    info[510] = 0x55;
    info[511] = 0xAA;
    // what other file systems left at their usual places, the FATs, the root
    let zero = alloc::vec![0u8; 256 * SECTOR_SIZE];
    let end = data + cluster;
    let mut at = 0;
    while at < end.max(2048.min(total)) {
        let n = (end.max(2048.min(total)) - at).min(256);
        dev.write_later(at, &zero[..n as usize * SECTOR_SIZE])?;
        at += n;
    }
    let tail = total.min(2048);
    for i in 0..tail / 256 {
        dev.write_later(total - tail + i * 256, &zero)?;
    }
    let mut first = [0u8; SECTOR_SIZE];
    first[..4].copy_from_slice(&0x0FFF_FFF8u32.to_le_bytes());
    first[4..8].copy_from_slice(&0x0FFF_FFFFu32.to_le_bytes());
    first[8..12].copy_from_slice(&0x0FFF_FFFFu32.to_le_bytes()); // the root's one cluster
    dev.write_later(RESERVED, &first)?;
    dev.write_later(RESERVED + fat, &first)?;
    if name != [b' '; 11] {
        let mut root = [0u8; SECTOR_SIZE];
        root[..11].copy_from_slice(&name);
        root[11] = 0x08;
        dev.write_later(data, &root)?;
    }
    dev.write_later(1, &info)?;
    dev.write_later(6, &v)?;
    dev.write_later(7, &info)?;
    dev.flush()?;
    // last: until now it was no volume
    dev.write_later(0, &v)?;
    dev.flush()
}
