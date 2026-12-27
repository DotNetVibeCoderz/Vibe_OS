//! Partition tables that can be changed: GPT (both copies, with their CRCs)
//! and the four primary entries of an MBR. `fs.rs` only looks for file
//! systems; this module knows every entry, its type and name, the room between
//! them, and writes them.
//!
//! What it promises: a table is checked before anything is written, no two
//! partitions overlap, partitions start at whole MiB, and entries it does not
//! change are written back byte for byte. On a GPT disk the alternate copy is
//! written first, so a power cut leaves one good table.
//!
//! No kernel dependencies besides `BlockDevice`: `tools/fshost` runs the
//! self-test on the PC, and `sfdisk` / `sgdisk` agree with what it writes.

use alloc::{string::String, vec, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fs::{le32, le64};

/// Partitions start at multiples of this many sectors (1 MiB).
pub const ALIGN: u64 = 2048;
const ENTRIES: usize = 128;
const ENTRY: usize = 128;
/// Sectors of the entry array.
const TABLE: u64 = (ENTRIES * ENTRY / SECTOR_SIZE) as u64;

/// Type GUIDs as they are on the disk (first three fields little-endian).
pub const TYPE_ESP: [u8; 16] = [0x28, 0x73, 0x2A, 0xC1, 0x1F, 0xF8, 0xD2, 0x11, 0xBA, 0x4B, 0x00, 0xA0, 0xC9, 0x3E, 0xC9, 0x3B];
pub const TYPE_DATA: [u8; 16] = [0xA2, 0xA0, 0xD0, 0xEB, 0xE5, 0xB9, 0x33, 0x44, 0x87, 0xC0, 0x68, 0xB6, 0xB7, 0x26, 0x99, 0xC7];
pub const TYPE_BIOS: [u8; 16] = *b"Hah!IdontNeedEFI";
const TYPE_RESERVED: [u8; 16] = [0x16, 0xE3, 0xC9, 0xE3, 0x5C, 0x0B, 0xB8, 0x4D, 0x81, 0x7D, 0xF9, 0x2D, 0xF0, 0x02, 0x15, 0xAE];
const TYPE_RECOVERY: [u8; 16] = [0xA4, 0xBB, 0x94, 0xDE, 0xD1, 0x06, 0x40, 0x4D, 0xA1, 0x6A, 0xBF, 0xD5, 0x01, 0x79, 0xD6, 0xAC];
const TYPE_LINUX: [u8; 16] = [0xAF, 0x3D, 0xC6, 0x0F, 0x83, 0x84, 0x72, 0x47, 0x8E, 0x79, 0x3D, 0x69, 0xD8, 0x47, 0x7D, 0xE4];
const TYPE_SWAP: [u8; 16] = [0x6D, 0xFD, 0x57, 0x06, 0xAB, 0xA4, 0xC4, 0x43, 0x84, 0xE5, 0x09, 0x33, 0xC8, 0x4B, 0x4F, 0x4F];
const TYPE_APFS: [u8; 16] = [0xEF, 0x57, 0x34, 0x7C, 0x00, 0x00, 0xAA, 0x11, 0xAA, 0x11, 0x00, 0x30, 0x65, 0x43, 0xEC, 0xAC];
const TYPE_HFS: [u8; 16] = [0x00, 0x53, 0x46, 0x48, 0x00, 0x00, 0xAA, 0x11, 0xAA, 0x11, 0x00, 0x30, 0x65, 0x43, 0xEC, 0xAC];

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Kind {
    /// No table (or not one we know).
    None,
    Mbr,
    Gpt,
}

/// What a partition is for.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Use {
    Esp,
    Data,
    Bios,
    Reserved,
    Recovery,
    Linux,
    Swap,
    Apple,
    /// An MBR's extended partition, which holds the logical ones.
    Extended,
    Other,
}

impl Use {
    pub fn id(self) -> &'static str {
        match self {
            Use::Esp => "efi",
            Use::Data => "data",
            Use::Bios => "bios",
            Use::Reserved => "reserved",
            Use::Recovery => "recovery",
            Use::Linux => "linux",
            Use::Swap => "swap",
            Use::Apple => "apple",
            Use::Extended => "extended",
            Use::Other => "other",
        }
    }
}

#[derive(Clone, Debug)]
pub struct Part {
    /// 1-based place in the table; 5 and up are an MBR's logical partitions.
    pub slot: u32,
    pub start: u64,
    pub sectors: u64,
    pub purpose: Use,
    /// GPT: the partition's own GUID and name.
    pub guid: Option<[u8; 16]>,
    pub name: String,
    /// The entry as it is on the disk.
    raw: Vec<u8>,
}

#[derive(Clone, Debug)]
pub struct Table {
    pub kind: Kind,
    /// Sectors of the disk.
    pub total: u64,
    /// First and last sector a partition may use.
    pub first: u64,
    pub last: u64,
    pub parts: Vec<Part>,
    disk: [u8; 16],
}

pub fn crc32(data: &[u8]) -> u32 {
    let mut table = [0u32; 256];
    for (i, t) in table.iter_mut().enumerate() {
        *t = (0..8).fold(i as u32, |c, _| if c & 1 != 0 { c >> 1 ^ 0xEDB8_8320 } else { c >> 1 });
    }
    !data.iter().fold(!0u32, |c, &b| c >> 8 ^ table[(c as u8 ^ b) as usize])
}

fn purpose_of(kind: &[u8; 16]) -> Use {
    match *kind {
        TYPE_ESP => Use::Esp,
        TYPE_DATA => Use::Data,
        TYPE_BIOS => Use::Bios,
        TYPE_RESERVED => Use::Reserved,
        TYPE_RECOVERY => Use::Recovery,
        TYPE_LINUX => Use::Linux,
        TYPE_SWAP => Use::Swap,
        TYPE_APFS | TYPE_HFS => Use::Apple,
        _ => Use::Other,
    }
}

fn purpose_of_mbr(kind: u8) -> Use {
    match kind {
        0xEF => Use::Esp,
        0x01 | 0x04 | 0x06 | 0x07 | 0x0B | 0x0C | 0x0E => Use::Data,
        0x27 => Use::Recovery,
        0x82 => Use::Swap,
        0x83 | 0x8E | 0xFD => Use::Linux,
        0xAF => Use::Apple,
        0x05 | 0x0F | 0x85 => Use::Extended,
        _ => Use::Other,
    }
}

/// Whether sector 0 is a volume's own boot sector rather than a table.
fn is_volume(s: &[u8; SECTOR_SIZE]) -> bool {
    (s[0] == 0xEB || s[0] == 0xE9)
        && (&s[3..11] == b"EXFAT   " || &s[3..11] == b"NTFS    " || &s[54..59] == b"FAT12" || &s[54..59] == b"FAT16" || &s[82..87] == b"FAT32")
}

/// A GPT header at `lba` whose checksums are right, with its entries.
fn gpt_at(dev: &mut dyn BlockDevice, lba: u64) -> Option<([u8; SECTOR_SIZE], Vec<u8>)> {
    let mut h = [0u8; SECTOR_SIZE];
    dev.read_sector(lba, &mut h).ok()?;
    let size = le32(&h, 12) as usize;
    if &h[..8] != b"EFI PART" || !(92..=SECTOR_SIZE).contains(&size) || le64(&h, 24) != lba {
        return None;
    }
    let mut plain = h;
    plain[16..20].fill(0);
    if crc32(&plain[..size]) != le32(&h, 16) {
        return None;
    }
    let (count, entry) = (le32(&h, 80) as usize, le32(&h, 84) as usize);
    if entry != ENTRY || count == 0 || count > 1024 {
        return None;
    }
    let mut table = vec![0u8; (count * ENTRY).div_ceil(SECTOR_SIZE) * SECTOR_SIZE];
    dev.read_sectors(le64(&h, 72), &mut table).ok()?;
    if crc32(&table[..count * ENTRY]) != le32(&h, 88) {
        return None;
    }
    table.truncate(count * ENTRY);
    Some((h, table))
}

/// The table on `dev`. A disk without one gives `Kind::None` and the range a
/// new GPT would have.
pub fn read(dev: &mut dyn BlockDevice) -> Result<Table, &'static str> {
    let total = dev.sector_count();
    let mut t = Table::none(total);
    let mut s = [0u8; SECTOR_SIZE];
    dev.read_sector(0, &mut s)?;
    if s[510] != 0x55 || s[511] != 0xAA || is_volume(&s) {
        return Ok(t);
    }
    if (0..4).any(|i| s[0x1BE + i * 16 + 4] == 0xEE) {
        let Some((h, table)) = gpt_at(dev, 1).or_else(|| gpt_at(dev, total - 1)) else {
            return Err("tabel GPT disk ini rusak");
        };
        t.kind = Kind::Gpt;
        t.first = le64(&h, 40).max(TABLE + 2);
        t.disk.copy_from_slice(&h[56..72]);
        for (i, e) in table.chunks_exact(ENTRY).enumerate() {
            let kind: [u8; 16] = e[..16].try_into().unwrap();
            let (first, end) = (le64(e, 32), le64(e, 40));
            if kind == [0; 16] || end < first || end >= total {
                continue;
            }
            let units: Vec<u16> = e[56..128].chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).take_while(|&c| c != 0).collect();
            t.parts.push(Part {
                slot: i as u32 + 1,
                start: first,
                sectors: end - first + 1,
                purpose: purpose_of(&kind),
                guid: Some(e[16..32].try_into().unwrap()),
                name: String::from_utf16_lossy(&units),
                raw: e.to_vec(),
            });
        }
    } else {
        t.kind = Kind::Mbr;
        t.first = ALIGN;
        t.last = (total - 1).min(u32::MAX as u64);
        t.disk[..4].copy_from_slice(&s[0x1B8..0x1BC]);
        let mut any = false;
        for i in 0..4 {
            let e = &s[0x1BE + i * 16..0x1CE + i * 16];
            let (kind, start, count) = (e[4], le32(e, 8) as u64, le32(e, 12) as u64);
            // a boot sector full of code is not a table
            if e[0] & 0x7F != 0 {
                t.parts.clear();
                t.kind = Kind::None;
                return Ok(t);
            }
            if kind == 0 || count == 0 || start == 0 || start >= total {
                continue;
            }
            any = true;
            let purpose = purpose_of_mbr(kind);
            t.parts.push(Part { slot: i as u32 + 1, start, sectors: count.min(total - start), purpose, guid: None, name: String::new(), raw: e.to_vec() });
            if purpose == Use::Extended {
                let mut slot = 5;
                for p in crate::fs::logical(dev, start, total) {
                    t.parts.push(Part { slot, start: p.start, sectors: p.sectors, purpose: Use::Other, guid: None, name: String::new(), raw: Vec::new() });
                    slot += 1;
                }
            }
        }
        if !any && t.disk[..4] == [0; 4] {
            // boot code alone: a "hybrid" medium or an erased disk
            t.kind = Kind::None;
            t.last = total.saturating_sub(TABLE + 2);
        }
    }
    t.parts.sort_by_key(|p| (p.start, p.slot));
    Ok(t)
}

impl Table {
    /// What a disk without a table looks like.
    pub fn none(total: u64) -> Table {
        Table { kind: Kind::None, total, first: ALIGN, last: total.saturating_sub(TABLE + 2), parts: Vec::new(), disk: [0; 16] }
    }

    /// The free ranges (start, sectors), whole MiBs, 1 MiB at least.
    pub fn gaps(&self) -> Vec<(u64, u64)> {
        let mut out = Vec::new();
        let mut at = self.first;
        let mut used: Vec<(u64, u64)> = self.parts.iter().filter(|p| p.slot <= 4 || self.kind == Kind::Gpt).map(|p| (p.start, p.start + p.sectors)).collect();
        used.push((self.last + 1, self.last + 1));
        used.sort_unstable();
        for (start, end) in used {
            let from = at.next_multiple_of(ALIGN);
            let to = start / ALIGN * ALIGN;
            if to >= from + ALIGN {
                out.push((from, to - from));
            }
            at = at.max(end);
        }
        out
    }

    pub fn find(&self, slot: u32) -> Option<&Part> {
        self.parts.iter().find(|p| p.slot == slot)
    }

    /// An MBR disk with a partition marked as the one to start.
    pub fn has_active(&self) -> bool {
        self.kind == Kind::Mbr && self.parts.iter().any(|p| p.slot <= 4 && p.raw.first() == Some(&0x80))
    }

    /// The disk's GPT GUID, or an MBR's 4-byte id.
    pub fn disk_id(&self) -> [u8; 16] {
        self.disk
    }
}

/// Write both copies of a GPT holding `entries` (exactly `ENTRIES`).
fn write_gpt(dev: &mut dyn BlockDevice, disk: &[u8; 16], entries: &[u8]) -> Result<(), &'static str> {
    let total = dev.sector_count();
    let crc = crc32(entries);
    let header = |at: u64, other: u64, table: u64| {
        let mut h = [0u8; SECTOR_SIZE];
        h[..8].copy_from_slice(b"EFI PART");
        h[8..12].copy_from_slice(&0x0001_0000u32.to_le_bytes());
        h[12..16].copy_from_slice(&92u32.to_le_bytes());
        h[24..32].copy_from_slice(&at.to_le_bytes());
        h[32..40].copy_from_slice(&other.to_le_bytes());
        h[40..48].copy_from_slice(&(TABLE + 2).to_le_bytes());
        h[48..56].copy_from_slice(&(total - TABLE - 2).to_le_bytes());
        h[56..72].copy_from_slice(disk);
        h[72..80].copy_from_slice(&table.to_le_bytes());
        h[80..84].copy_from_slice(&(ENTRIES as u32).to_le_bytes());
        h[84..88].copy_from_slice(&(ENTRY as u32).to_le_bytes());
        h[88..92].copy_from_slice(&crc.to_le_bytes());
        let c = crc32(&h[..92]);
        h[16..20].copy_from_slice(&c.to_le_bytes());
        h
    };
    dev.write_later(total - TABLE - 1, entries)?;
    dev.write_later(total - 1, &header(total - 1, 1, total - TABLE - 1))?;
    dev.flush()?;
    dev.write_later(2, entries)?;
    dev.write_later(1, &header(1, total - 1, 2))?;
    dev.flush()
}

/// The entry array of a GPT disk, unchanged entries byte for byte.
fn entries_of(t: &Table) -> Result<Vec<u8>, &'static str> {
    let mut out = vec![0u8; ENTRIES * ENTRY];
    for p in &t.parts {
        let i = p.slot as usize - 1;
        if i >= ENTRIES {
            return Err("tabel partisi disk ini lebih besar dari biasanya; ubah dengan alat asalnya");
        }
        out[i * ENTRY..(i + 1) * ENTRY].copy_from_slice(&p.raw);
    }
    Ok(out)
}

/// A new, empty GPT: everything that was on the disk is given up. What older
/// tables and file systems left where they are looked for is cleared.
pub fn create_gpt(dev: &mut dyn BlockDevice, disk: [u8; 16]) -> Result<(), &'static str> {
    let total = dev.sector_count();
    if total < 3 * ALIGN {
        return Err("disk ini terlalu kecil");
    }
    let zero = vec![0u8; ALIGN as usize * SECTOR_SIZE];
    dev.write_later(0, &zero)?;
    dev.write_later(total - ALIGN, &zero)?;
    dev.flush()?;
    let mut mbr = [0u8; SECTOR_SIZE];
    mbr[0x1BE + 1..0x1BE + 16].copy_from_slice(&[0, 2, 0, 0xEE, 0xFF, 0xFF, 0xFF, 1, 0, 0, 0, 0, 0, 0, 0]);
    mbr[0x1BE + 12..0x1BE + 16].copy_from_slice(&((total - 1).min(u32::MAX as u64) as u32).to_le_bytes());
    mbr[510] = 0x55;
    mbr[511] = 0xAA;
    dev.write_later(0, &mbr)?;
    write_gpt(dev, &disk, &vec![0u8; ENTRIES * ENTRY])
}

/// The cylinder/head/sector form of an address, as old tables want it.
fn chs(lba: u64) -> [u8; 3] {
    let c = lba / (255 * 63);
    if c > 1023 {
        return [254, 0xFF, 0xFF];
    }
    let (h, s) = (lba / 63 % 255, lba % 63 + 1);
    [h as u8, s as u8 | (c >> 8 << 6) as u8, c as u8]
}

/// Add a partition; returns its slot. `start` is rounded up to a MiB (0 = the
/// first one there is), `guid`
/// must be new. On an MBR disk a free primary entry is needed.
pub fn create(dev: &mut dyn BlockDevice, start: u64, sectors: u64, kind: Use, name: &str, guid: [u8; 16]) -> Result<u32, &'static str> {
    let t = read(dev)?;
    let start = start.max(t.first).next_multiple_of(ALIGN);
    let end = (start + sectors) / ALIGN * ALIGN;
    if end <= start || !t.gaps().iter().any(|&(s, n)| start >= s && end <= s + n) {
        return Err("tidak ada ruang kosong sebesar itu di sana");
    }
    match t.kind {
        Kind::None => Err("disk ini belum punya tabel partisi"),
        Kind::Gpt => {
            let mut table = entries_of(&t)?;
            let i = table.chunks_exact(ENTRY).position(|e| e[..16] == [0; 16]).ok_or("tabel partisi penuh")?;
            let e = &mut table[i * ENTRY..(i + 1) * ENTRY];
            e[..16].copy_from_slice(match kind {
                Use::Esp => &TYPE_ESP,
                Use::Bios => &TYPE_BIOS,
                Use::Linux => &TYPE_LINUX,
                _ => &TYPE_DATA,
            });
            e[16..32].copy_from_slice(&guid);
            e[32..40].copy_from_slice(&start.to_le_bytes());
            e[40..48].copy_from_slice(&(end - 1).to_le_bytes());
            for (j, u) in name.encode_utf16().take(35).enumerate() {
                e[56 + j * 2..58 + j * 2].copy_from_slice(&u.to_le_bytes());
            }
            write_gpt(dev, &t.disk, &table)?;
            Ok(i as u32 + 1)
        }
        Kind::Mbr => {
            let i = (1..=4u32).find(|&s| t.find(s).is_none()).ok_or("keempat partisi utama disk MBR ini sudah terpakai")?;
            let mut s = [0u8; SECTOR_SIZE];
            dev.read_sector(0, &mut s)?;
            let e = &mut s[0x1BE + (i as usize - 1) * 16..0x1BE + i as usize * 16];
            e.fill(0);
            e[1..4].copy_from_slice(&chs(start));
            e[4] = match kind {
                Use::Linux => 0x83,
                Use::Esp => 0xEF,
                _ => 0x0C,
            };
            e[5..8].copy_from_slice(&chs(end - 1));
            e[8..12].copy_from_slice(&(start as u32).to_le_bytes());
            e[12..16].copy_from_slice(&((end - start) as u32).to_le_bytes());
            dev.write_sector(0, &s)?;
            dev.flush()?;
            Ok(i)
        }
    }
}

/// Take a partition out of the table. Its first and last MiB are cleared, so
/// that no old file system is found in a new partition at the same place.
pub fn delete(dev: &mut dyn BlockDevice, slot: u32) -> Result<(), &'static str> {
    let mut t = read(dev)?;
    let p = t.find(slot).cloned().ok_or("tidak ada partisi itu")?;
    match t.kind {
        Kind::Gpt => {
            t.parts.retain(|x| x.slot != slot);
            let table = entries_of(&t)?;
            write_gpt(dev, &t.disk, &table)?;
        }
        Kind::Mbr if slot <= 4 => {
            let mut s = [0u8; SECTOR_SIZE];
            dev.read_sector(0, &mut s)?;
            s[0x1BE + (slot as usize - 1) * 16..0x1BE + slot as usize * 16].fill(0);
            dev.write_sector(0, &s)?;
            dev.flush()?;
        }
        _ => return Err("partisi logis hanya bisa dihapus bersama partisi perluasannya"),
    }
    erase_edges(dev, p.start, p.sectors)
}

/// Clear the first and last MiB of a range: every file system's signature is
/// in one of them.
pub fn erase_edges(dev: &mut dyn BlockDevice, start: u64, sectors: u64) -> Result<(), &'static str> {
    let n = sectors.min(ALIGN);
    let zero = vec![0u8; n as usize * SECTOR_SIZE];
    dev.write_later(start, &zero)?;
    dev.write_later(start + sectors - n, &zero)?;
    dev.flush()
}

/// Mark `slot` as the active partition of an MBR disk (some BIOSes start only
/// a disk that has one).
pub fn activate(dev: &mut dyn BlockDevice, slot: u32) -> Result<(), &'static str> {
    let mut s = [0u8; SECTOR_SIZE];
    dev.read_sector(0, &mut s)?;
    for i in 0..4 {
        s[0x1BE + i * 16] = if i as u32 + 1 == slot { 0x80 } else { 0 };
    }
    dev.write_sector(0, &s)?;
    dev.flush()
}

/// Put Limine's BIOS stages on the disk: the boot sector (keeping the table,
/// the disk's id and its time stamp) and stage 2 in the gap before the first
/// partition of an MBR disk, or in the BIOS boot partition of a GPT disk --
/// what `limine bios-install` does. `image` is the array of
/// `limine-bios-hdd.h`.
pub fn install_bios(dev: &mut dyn BlockDevice, image: &[u8]) -> Result<(), &'static str> {
    if image.len() < 1024 || image.len() > 512 * 1024 || image[510..512] != [0x55, 0xAA] {
        return Err("pemuat BIOS tidak lengkap");
    }
    let t = read(dev)?;
    let stage2 = &image[SECTOR_SIZE..];
    let (at, room) = match t.kind {
        Kind::Gpt => {
            let p = t.parts.iter().find(|p| p.purpose == Use::Bios).ok_or("disk GPT ini tidak punya partisi boot BIOS")?;
            (p.start, p.sectors)
        }
        Kind::Mbr => {
            let first = t.parts.iter().map(|p| p.start).min().unwrap_or(ALIGN);
            (8, first.min(63).saturating_sub(8))
        }
        Kind::None => return Err("disk ini belum punya tabel partisi"),
    };
    if stage2.len().div_ceil(SECTOR_SIZE) as u64 > room {
        return Err("tidak cukup ruang untuk pemuat BIOS di depan partisi pertama");
    }
    let mut padded = stage2.to_vec();
    padded.resize(stage2.len().next_multiple_of(SECTOR_SIZE), 0);
    dev.write_later(at, &padded)?;
    dev.flush()?;
    let mut s = [0u8; SECTOR_SIZE];
    dev.read_sector(0, &mut s)?;
    let mut boot: [u8; SECTOR_SIZE] = image[..SECTOR_SIZE].try_into().unwrap();
    boot[0x1A4..0x1AC].copy_from_slice(&(at * SECTOR_SIZE as u64).to_le_bytes());
    boot[218..224].copy_from_slice(&s[218..224]);
    boot[440..510].copy_from_slice(&s[440..510]);
    dev.write_sector(0, &boot)?;
    dev.flush()
}

pub fn self_test() -> Result<String, &'static str> {
    let mut dev = crate::ramdisk::RamDisk::new("partisi", 64 * 2048);
    let d: &mut dyn BlockDevice = &mut dev;
    let check = |ok: bool, what: &'static str| if ok { Ok(()) } else { Err(what) };
    check(read(d)?.kind == Kind::None, "empty disk")?;
    create_gpt(d, [7; 16])?;
    let t = read(d)?;
    check(t.kind == Kind::Gpt && t.parts.is_empty() && t.disk == [7; 16], "new GPT")?;
    check(t.gaps() == [(2048, 62 * 2048)], "room of a new GPT")?;
    let a = create(d, 0, 2048, Use::Bios, "Boot BIOS", [1; 16])?;
    let b = create(d, 4096, 20 * 2048, Use::Esp, "Buitenzorg OS", [2; 16])?;
    let c = create(d, 30 * 2048, 10 * 2048 + 77, Use::Data, "Data", [3; 16])?;
    check((a, b, c) == (1, 2, 3), "slots")?;
    check(create(d, 25 * 2048, 10 * 2048, Use::Data, "tumpang", [4; 16]).is_err(), "overlap refused")?;
    check(create(d, 60 * 2048, 10 * 2048, Use::Data, "keluar", [4; 16]).is_err(), "past the end refused")?;
    let t = read(d)?;
    check(t.gaps() == [(22 * 2048, 8 * 2048), (40 * 2048, 23 * 2048)], "gaps")?;
    check(t.find(2).is_some_and(|p| p.name == "Buitenzorg OS" && p.guid == Some([2; 16]) && p.sectors == 20 * 2048), "entry")?;
    check(crate::fs::partitions(d).len() == 3, "fs.rs sees them")?;
    // the primary copy is lost: the alternate one is used, and mended by the next change
    d.write_sector(1, &[0; SECTOR_SIZE])?;
    check(read(d)?.parts.len() == 3, "alternate table")?;
    delete(d, 1)?;
    check(gpt_at(d, 1).is_some() && read(d)?.parts.len() == 2, "delete mends the primary table")?;
    check(create(d, 2048, 2048, Use::Bios, "Boot BIOS", [5; 16])? == 1, "slot used again")?;
    // boot stages
    let mut stage: Vec<u8> = (0..20_000u32).map(|i| (i * 7) as u8).collect();
    stage[510..512].copy_from_slice(&[0x55, 0xAA]);
    install_bios(d, &stage)?;
    let mut s = [0u8; SECTOR_SIZE];
    d.read_sector(0, &mut s)?;
    check(le64(&s, 0x1A4) == 2048 * 512 && s[0..218] == stage[0..218] && s[0x1C2] == 0xEE && read(d)?.parts.len() == 3, "boot sector")?;
    d.read_sector(2048, &mut s)?;
    check(s[..] == stage[512..1024], "stage 2")?;
    // MBR
    d.write_sector(1, &[0; SECTOR_SIZE])?;
    d.write_sector(64 * 2048 - 1, &[0; SECTOR_SIZE])?;
    let mut m = [0u8; SECTOR_SIZE];
    m[0x1B8..0x1BC].copy_from_slice(&[9, 8, 7, 6]);
    m[0x1BE..0x1CE].copy_from_slice(&[0x80, 0, 0, 0, 7, 0, 0, 0, 0, 8, 0, 0, 0, 0x50, 0, 0]);
    m[510] = 0x55;
    m[511] = 0xAA;
    d.write_sector(0, &m)?;
    let t = read(d)?;
    check(t.kind == Kind::Mbr && t.gaps() == [(11 * 2048, 53 * 2048)], "MBR")?;
    check(create(d, 11 * 2048, 20 * 2048, Use::Data, "", [0; 16])? == 2, "MBR create")?;
    install_bios(d, &stage)?;
    activate(d, 2)?;
    let t = read(d)?;
    d.read_sector(0, &mut m)?;
    check(t.parts.len() == 2 && t.disk[..4] == [9, 8, 7, 6] && le64(&m, 0x1A4) == 4096 && m[0x1BE] == 0 && m[0x1CE] == 0x80, "MBR boot sector")?;
    delete(d, 1)?;
    check(read(d)?.parts.len() == 1, "MBR delete")?;
    Ok(String::from("GPT with both copies and checksums, MBR, gaps, overlaps refused, a lost table mended, BIOS boot stages"))
}
