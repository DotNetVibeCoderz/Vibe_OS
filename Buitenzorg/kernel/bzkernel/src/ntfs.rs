//! NTFS: a Windows disk (a laptop's C: drive, an external disk
//! formatted by Windows).
//!
//! Boot sector ("NTFS    "), the Master File Table (its own $DATA runs say
//! where its records are), records of 1 KiB (usually) with the update
//! sequence fix-ups applied, attributes resident or not (run lists with
//! sparse runs), $ATTRIBUTE_LIST for files whose attributes overflow one
//! record. Folders are walked through their $I30 index: $INDEX_ROOT, then the
//! INDX blocks of $INDEX_ALLOCATION its entries point to. DOS 8.3 aliases and
//! the metadata files ($MFT, $Bitmap, ...) are not listed.
//!
//! Compressed files (LZNT1, in compression units of usually 16 clusters) are
//! read since 2026-12-16. Not read: encrypted files (an error says so).
//!
//! Writes (`ntfs_write.rs`): files are created, rewritten, grown, deleted
//! and renamed, folders made and removed, on a cleanly shut down volume --
//! folders of any size (their B-tree indexes split and merge), without
//! attribute lists. See that module.

use alloc::{collections::BTreeSet, string::String, sync::Arc, vec, vec::Vec};
use spin::Mutex;

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, le16, le32, le64, FileSystem};

#[path = "ntfs_write.rs"]
mod write;
pub(crate) use write::check_runs;

const ATTR_LIST: u32 = 0x20;
const ATTR_FILE_NAME: u32 = 0x30;
const ATTR_VOLUME_NAME: u32 = 0x60;
const ATTR_DATA: u32 = 0x80;
const ATTR_INDEX_ROOT: u32 = 0x90;
const ATTR_INDEX_ALLOCATION: u32 = 0xA0;
const ATTR_STD_INFO: u32 = 0x10;
const ROOT: u64 = 5;

pub struct Ntfs {
    start: u64,
    cluster: u64,
    record_size: u64,
    /// $MFT's data runs: (vcn, lcn, clusters); lcn None = sparse
    mft_runs: Mutex<Vec<(u64, Option<u64>, u64)>>,
    label: Option<String>,
    /// clusters on the volume (bits of $Bitmap that mean something)
    clusters: u64,
    /// why writes are refused (None = existing files may be rewritten)
    refusal: Option<&'static str>,
    /// $UpCase, once a write needed it
    upcase: Mutex<Option<Arc<Vec<u16>>>>,
}

/// One attribute of a file record.
#[derive(Clone)]
struct Attr {
    kind: u32,
    name: String,
    flags: u16,
    resident: Option<Vec<u8>>,
    /// non-resident: runs, data size, initialized size
    runs: Vec<(u64, Option<u64>, u64)>,
    size: u64,
    init: u64,
    /// clusters per compression unit (0 = not compressed)
    unit: u64,
}

/// LZNT1 (the NTFS compression): chunks of up to 4096 bytes, each with a
/// 16-bit header -- bits 0..11 the stored size - 3, bit 15 "compressed". A
/// compressed chunk is groups of a flag byte and 8 items: a literal byte, or
/// a 16-bit back-reference whose split between offset and length bits moves
/// as the chunk's output grows (12 length bits at the start, down to 4).
/// A chunk that decompresses short leaves zeros up to its 4096-byte slot.
pub(crate) fn lznt1(input: &[u8], out: &mut [u8]) -> Result<(), &'static str> {
    let mut ip = 0usize;
    let mut chunk_start = 0usize;
    while ip + 2 <= input.len() && chunk_start < out.len() {
        let header = u16::from_le_bytes([input[ip], input[ip + 1]]);
        if header == 0 {
            break;
        }
        let size = (header & 0x0FFF) as usize + 1;
        ip += 2;
        let chunk = input.get(ip..ip + size).ok_or("NTFS: a compressed chunk runs past its unit")?;
        ip += size;
        let limit = (chunk_start + 4096).min(out.len());
        if header & 0x8000 == 0 {
            // stored: the 4096 bytes as they are
            let n = chunk.len().min(limit - chunk_start);
            out[chunk_start..chunk_start + n].copy_from_slice(&chunk[..n]);
        } else {
            let mut op = chunk_start;
            let mut cp = 0usize;
            'chunk: while cp < chunk.len() {
                let flags = chunk[cp];
                cp += 1;
                for bit in 0..8 {
                    if cp >= chunk.len() || op >= limit {
                        break 'chunk;
                    }
                    if flags & (1 << bit) == 0 {
                        out[op] = chunk[cp];
                        op += 1;
                        cp += 1;
                    } else {
                        if cp + 2 > chunk.len() {
                            return Err("NTFS: a compressed chunk ends inside a back-reference");
                        }
                        let token = u16::from_le_bytes([chunk[cp], chunk[cp + 1]]) as usize;
                        cp += 2;
                        let (mut length_mask, mut offset_shift) = (0x0FFFusize, 12u32);
                        // as ntfs-3g: i = output so far - 1, one bit moves
                        // to the offset for each halving while i >= 16
                        let mut i = (op - chunk_start).saturating_sub(1);
                        while i >= 0x10 {
                            length_mask >>= 1;
                            offset_shift -= 1;
                            i >>= 1;
                        }
                        let back = (token >> offset_shift) + 1;
                        let length = (token & length_mask) + 3;
                        if back > op - chunk_start {
                            return Err("NTFS: a back-reference before its chunk");
                        }
                        for _ in 0..length {
                            if op >= limit {
                                break;
                            }
                            out[op] = out[op - back];
                            op += 1;
                        }
                    }
                }
            }
        }
        chunk_start += 4096;
    }
    Ok(())
}

/// Compression units decompressed so far (the self-test checks a compressed
/// volume really went through LZNT1).
pub static LZNT1_UNITS: core::sync::atomic::AtomicUsize = core::sync::atomic::AtomicUsize::new(0);

fn nt_to_unix(t: u64) -> i64 {
    (t / 10_000_000) as i64 - 11_644_473_600
}

/// Decode a run list into absolute (vcn, lcn, length) runs from `vcn0`.
fn decode_runs(b: &[u8], vcn0: u64) -> Vec<(u64, Option<u64>, u64)> {
    let mut out = Vec::new();
    let (mut pos, mut vcn, mut lcn) = (0usize, vcn0, 0i64);
    while pos < b.len() && b[pos] != 0 {
        let h = b[pos];
        let (ln, on) = ((h & 0xF) as usize, (h >> 4) as usize);
        pos += 1;
        if ln == 0 || ln > 8 || on > 8 || pos + ln + on > b.len() {
            break;
        }
        let mut len = 0u64;
        for i in 0..ln {
            len |= (b[pos + i] as u64) << (8 * i);
        }
        pos += ln;
        if on == 0 {
            out.push((vcn, None, len));
        } else {
            let mut off = 0i64;
            for i in 0..on {
                off |= (b[pos + i] as i64) << (8 * i);
            }
            // sign-extend
            let shift = 64 - 8 * on as u32;
            off = (off << shift) >> shift;
            lcn += off;
            out.push((vcn, Some(lcn as u64), len));
        }
        pos += on;
        vcn += len;
    }
    out
}

impl Ntfs {
    pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Result<Self, &'static str> {
        let start = start_lba * SECTOR_SIZE as u64;
        let b = fs::read_bytes(dev, start, 512)?;
        if &b[3..11] != b"NTFS    " {
            return Err("not NTFS");
        }
        let bps = le16(&b, 11) as u64;
        let spc_raw = b[13];
        let spc = if spc_raw > 0x80 { 1u64 << (256 - spc_raw as u32) } else { spc_raw as u64 };
        if !(512..=4096).contains(&bps) || !bps.is_power_of_two() || spc == 0 {
            return Err("NTFS: bad sector/cluster size");
        }
        let cluster = bps * spc;
        let mft_lcn = le64(&b, 48);
        let rec = b[64] as i8;
        let record_size = if rec < 0 { 1u64 << (-rec as u32) } else { rec as u64 * cluster };
        if !(512..=65536).contains(&record_size) {
            return Err("NTFS: bad record size");
        }
        let clusters = le64(&b, 40) * bps / cluster;
        let mut v = Ntfs { start, cluster, record_size, mft_runs: Mutex::new(vec![(0, Some(mft_lcn), 1 + record_size * 16 / cluster)]), label: None, clusters, refusal: None, upcase: Mutex::new(None) };
        // record 0 = $MFT itself: its $DATA runs map every other record
        let mft = v.attributes(dev, 0)?;
        let data = mft.iter().filter(|a| a.kind == ATTR_DATA && a.name.is_empty()).flat_map(|a| a.runs.clone()).collect::<Vec<_>>();
        if data.is_empty() {
            return Err("NTFS: $MFT has no data runs");
        }
        *v.mft_runs.lock() = data;
        if let Ok(attrs) = v.attributes(dev, 3) {
            if let Some(a) = attrs.iter().find(|a| a.kind == ATTR_VOLUME_NAME) {
                if let Some(r) = &a.resident {
                    let units: Vec<u16> = r.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).collect();
                    v.label = Some(fs::utf16(&units));
                }
            }
        }
        v.refusal = v.write_refusal(dev);
        if let Some(why) = v.refusal {
            crate::println!("[ntfs] read-only: {}", why);
        }
        Ok(v)
    }

    /// Device byte offset of `vcn` through `runs` (None = sparse / unmapped).
    fn lcn_of(runs: &[(u64, Option<u64>, u64)], vcn: u64) -> Option<(Option<u64>, u64)> {
        runs.iter().find(|r| vcn >= r.0 && vcn < r.0 + r.2).map(|r| (r.1.map(|l| l + (vcn - r.0)), r.0 + r.2 - vcn))
    }

    /// Bytes `offset .. offset + len` of a non-resident stream.
    fn read_runs(&self, dev: &mut dyn BlockDevice, runs: &[(u64, Option<u64>, u64)], offset: u64, len: u64) -> Result<Vec<u8>, &'static str> {
        let mut out = vec![0u8; len as usize];
        let mut pos = offset;
        let end = offset + len;
        while pos < end {
            let vcn = pos / self.cluster;
            let within = pos % self.cluster;
            let Some((lcn, left)) = Self::lcn_of(runs, vcn) else { return Err("NTFS: data runs end early") };
            let n = (left * self.cluster - within).min(end - pos);
            if let Some(l) = lcn {
                let data = fs::read_bytes(dev, self.start + l * self.cluster + within, n as usize)?;
                out[(pos - offset) as usize..(pos - offset + n) as usize].copy_from_slice(&data);
            }
            pos += n;
        }
        Ok(out)
    }

    /// Apply the update sequence fix-ups of a record (FILE / INDX).
    fn fixup(buf: &mut [u8], magic: &[u8; 4]) -> Result<(), &'static str> {
        if &buf[..4] != magic {
            return Err("NTFS: bad record magic");
        }
        let usa = le16(buf, 4) as usize;
        let count = le16(buf, 6) as usize;
        if count == 0 || usa + count * 2 > buf.len() {
            return Err("NTFS: bad update sequence");
        }
        let check = [buf[usa], buf[usa + 1]];
        // one sequence number at the end of every 512 bytes
        for i in 1..count {
            let at = i * 512 - 2;
            if at + 2 > buf.len() {
                break;
            }
            if buf[at..at + 2] != check {
                return Err("NTFS: torn record (update sequence mismatch)");
            }
            buf[at] = buf[usa + i * 2];
            buf[at + 1] = buf[usa + i * 2 + 1];
        }
        Ok(())
    }

    /// Where $MFT is; it moves when it grows.
    fn mft_runs(&self) -> Vec<(u64, Option<u64>, u64)> {
        self.mft_runs.lock().clone()
    }

    fn record(&self, dev: &mut dyn BlockDevice, n: u64) -> Result<Vec<u8>, &'static str> {
        let mut r = self.read_runs(dev, &self.mft_runs(), n * self.record_size, self.record_size)?;
        Self::fixup(&mut r, b"FILE")?;
        if le16(&r, 22) & 1 == 0 {
            return Err("NTFS: record not in use");
        }
        Ok(r)
    }

    /// The attributes stored in one record.
    fn parse_attrs(rec: &[u8]) -> Vec<Attr> {
        let mut out = Vec::new();
        let mut pos = le16(rec, 20) as usize;
        while pos + 16 <= rec.len() {
            let kind = le32(rec, pos);
            if kind == 0xFFFF_FFFF {
                break;
            }
            let len = le32(rec, pos + 4) as usize;
            if len < 16 || pos + len > rec.len() {
                break;
            }
            let a = &rec[pos..pos + len];
            let nonres = a[8] != 0;
            let name_len = a[9] as usize;
            let name_off = le16(a, 10) as usize;
            let name = if name_len > 0 && name_off + name_len * 2 <= len {
                let units: Vec<u16> = (0..name_len).map(|i| le16(a, name_off + i * 2)).collect();
                fs::utf16(&units)
            } else {
                String::new()
            };
            let flags = le16(a, 12);
            if nonres {
                if len >= 64 {
                    let vcn0 = le64(a, 16);
                    let roff = le16(a, 32) as usize;
                    let runs = if roff < len { decode_runs(&a[roff..], vcn0) } else { Vec::new() };
                    let shift = le16(a, 34) as u32;
                    let unit = if flags & 0x0001 != 0 && (1..=16).contains(&shift) { 1u64 << shift } else { 0 };
                    out.push(Attr { kind, name, flags, resident: None, runs, size: le64(a, 48), init: le64(a, 56), unit });
                }
            } else if len >= 24 {
                let vlen = le32(a, 16) as usize;
                let voff = le16(a, 20) as usize;
                if voff + vlen <= len {
                    let v = a[voff..voff + vlen].to_vec();
                    out.push(Attr { kind, name, flags, size: vlen as u64, init: vlen as u64, resident: Some(v), runs: Vec::new(), unit: 0 });
                }
            }
            pos += len;
        }
        out
    }

    /// Every attribute of file record `n`, following $ATTRIBUTE_LIST into
    /// extension records; non-resident pieces of one attribute are merged.
    fn attributes(&self, dev: &mut dyn BlockDevice, n: u64) -> Result<Vec<Attr>, &'static str> {
        let rec = self.record(dev, n)?;
        let mut attrs = Self::parse_attrs(&rec);
        let list = attrs.iter().find(|a| a.kind == ATTR_LIST).cloned();
        if let Some(list) = list {
            let bytes = match &list.resident {
                Some(r) => r.clone(),
                None => self.read_runs(dev, &list.runs, 0, list.size.min(1 << 20))?,
            };
            let mut others: Vec<u64> = Vec::new();
            let mut pos = 0;
            while pos + 26 <= bytes.len() {
                let len = le16(&bytes, pos + 4) as usize;
                if len < 26 {
                    break;
                }
                let r = le64(&bytes, pos + 16) & 0xFFFF_FFFF_FFFF;
                if r != n && !others.contains(&r) {
                    others.push(r);
                }
                pos += len;
            }
            for r in others.into_iter().take(64) {
                if let Ok(ext) = self.record(dev, r) {
                    attrs.extend(Self::parse_attrs(&ext));
                }
            }
            // merge non-resident pieces (same type + name)
            let mut merged: Vec<Attr> = Vec::new();
            for a in attrs {
                if a.resident.is_none() {
                    if let Some(m) = merged.iter_mut().find(|m| m.resident.is_none() && m.kind == a.kind && m.name == a.name) {
                        m.runs.extend(a.runs);
                        if a.size > 0 && m.size == 0 {
                            m.size = a.size;
                            m.init = a.init;
                            m.unit = a.unit;
                        }
                        continue;
                    }
                }
                merged.push(a);
            }
            attrs = merged;
        }
        Ok(attrs)
    }

    /// The bytes of a resident or non-resident attribute.
    fn attr_bytes(&self, dev: &mut dyn BlockDevice, a: &Attr, offset: u64, len: u64) -> Result<Vec<u8>, &'static str> {
        let end = offset.saturating_add(len).min(a.size);
        if offset >= end {
            return Ok(Vec::new());
        }
        if let Some(r) = &a.resident {
            return Ok(r[offset as usize..end as usize].to_vec());
        }
        if a.flags & 0x4000 != 0 {
            return Err("NTFS: encrypted files cannot be read");
        }
        if a.flags & 0x0001 != 0 {
            if a.unit == 0 {
                return Err("NTFS: a compressed file without a compression unit");
            }
            return self.compressed_bytes(dev, a, offset, end);
        }
        let init_end = end.min(a.init);
        let mut out = if offset < init_end { self.read_runs(dev, &a.runs, offset, init_end - offset)? } else { Vec::new() };
        out.resize((end - offset) as usize, 0);
        Ok(out)
    }

    /// Bytes `offset .. end` of a compressed stream, a compression unit at a
    /// time: a unit whose clusters are all allocated is stored as it is, one
    /// with none is zeros (sparse), and any other holds LZNT1 data in its
    /// first allocated clusters.
    fn compressed_bytes(&self, dev: &mut dyn BlockDevice, a: &Attr, offset: u64, end: u64) -> Result<Vec<u8>, &'static str> {
        let unit_bytes = a.unit * self.cluster;
        let mut out = Vec::with_capacity((end - offset) as usize);
        let mut u = offset / unit_bytes;
        while u * unit_bytes < end {
            let vcn0 = u * a.unit;
            let mut allocated = 0;
            for v in vcn0..vcn0 + a.unit {
                if matches!(Self::lcn_of(&a.runs, v), Some((Some(_), _))) {
                    allocated += 1;
                }
            }
            let unit = if allocated == 0 {
                vec![0u8; unit_bytes as usize]
            } else {
                let raw = self.read_runs(dev, &a.runs, vcn0 * self.cluster, allocated * self.cluster)?;
                if allocated == a.unit {
                    raw
                } else {
                    let mut buf = vec![0u8; unit_bytes as usize];
                    lznt1(&raw, &mut buf)?;
                    LZNT1_UNITS.fetch_add(1, core::sync::atomic::Ordering::Relaxed);
                    buf
                }
            };
            let from = if u * unit_bytes < offset { (offset - u * unit_bytes) as usize } else { 0 };
            let to = ((end - u * unit_bytes).min(unit_bytes)) as usize;
            out.extend_from_slice(&unit[from..to]);
            u += 1;
        }
        // past the initialized size the stream reads as zeros
        if a.init < end {
            let keep = a.init.saturating_sub(offset) as usize;
            for b in out.iter_mut().skip(keep) {
                *b = 0;
            }
        }
        Ok(out)
    }

    /// (name, record number, FILE_NAME key) of every entry of the index
    /// node `node` (entries start at `node[0]` = the node header).
    fn node_entries(node: &[u8], out: &mut Vec<(String, u64, Vec<u8>)>, subnodes: &mut Vec<u64>) {
        if node.len() < 16 {
            return;
        }
        let first = le32(node, 0) as usize;
        let total = (le32(node, 4) as usize).min(node.len());
        let mut pos = first;
        while pos + 16 <= total {
            let len = le16(node, pos + 8) as usize;
            let key_len = le16(node, pos + 10) as usize;
            let flags = le16(node, pos + 12);
            if len < 16 || pos + len > node.len() {
                break;
            }
            if flags & 1 != 0 && len >= 24 {
                subnodes.push(le64(node, pos + len - 8));
            }
            if flags & 2 != 0 {
                break;
            }
            if key_len >= 66 && pos + 16 + key_len <= node.len() {
                let key = &node[pos + 16..pos + 16 + key_len];
                let name_len = key[64] as usize;
                let namespace = key[65];
                if namespace != 2 && 66 + name_len * 2 <= key.len() {
                    let units: Vec<u16> = (0..name_len).map(|i| le16(key, 66 + i * 2)).collect();
                    let r = le64(node, pos) & 0xFFFF_FFFF_FFFF;
                    out.push((fs::utf16(&units), r, key.to_vec()));
                }
            }
            pos += len;
        }
    }

    /// The entries of folder record `n`.
    fn dir_entries(&self, dev: &mut dyn BlockDevice, n: u64) -> Result<Vec<(String, u64, Vec<u8>)>, &'static str> {
        let attrs = self.attributes(dev, n)?;
        let root = attrs.iter().find(|a| a.kind == ATTR_INDEX_ROOT && a.name == "$I30").ok_or("not a folder")?;
        let r = root.resident.as_ref().ok_or("NTFS: bad index root")?;
        if r.len() < 32 {
            return Err("NTFS: bad index root");
        }
        let block = le32(r, 8) as u64;
        let mut out = Vec::new();
        let mut pending = Vec::new();
        Self::node_entries(&r[16..], &mut out, &mut pending);
        if let Some(alloc) = attrs.iter().find(|a| a.kind == ATTR_INDEX_ALLOCATION && a.name == "$I30") {
            let mut seen = BTreeSet::new();
            while let Some(vcn) = pending.pop() {
                if seen.len() > 100_000 || !seen.insert(vcn) {
                    continue;
                }
                let off = vcn.saturating_mul(if block >= self.cluster { self.cluster } else { 512 });
                let mut buf = self.attr_bytes(dev, alloc, off, block)?;
                if buf.len() < block as usize || Self::fixup(&mut buf, b"INDX").is_err() {
                    continue;
                }
                Self::node_entries(&buf[24..], &mut out, &mut pending);
            }
        }
        // the Win32 and POSIX names of one file appear once each; hard links
        // keep their own names. Metadata files ($MFT ...) are hidden.
        let mut seen = BTreeSet::new();
        out.retain(|e| e.1 >= 16 && !(e.0.starts_with('$') && e.1 < 64) && seen.insert((e.1, e.0.clone())));
        Ok(out)
    }

    /// The record number of a path.
    fn walk(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<u64, &'static str> {
        let mut n = ROOT;
        for c in fs::components(path) {
            let list = self.dir_entries(dev, n)?;
            n = list.iter().find(|(name, _, _)| fs::same_name(name, c)).map(|e| e.1).ok_or("not found")?;
        }
        Ok(n)
    }

    /// A listing entry from an index key (sizes there may lag behind; a
    /// file's own record has the truth -- `stat` reads that).
    fn entry_from_key(name: String, key: &[u8]) -> DirEntry {
        let is_dir = le32(key, 56) & 0x1000_0000 != 0;
        let (date, time) = fs::fat_stamp(nt_to_unix(le64(key, 16)));
        DirEntry { name, is_dir, size: if is_dir { 0 } else { le64(key, 48) }, cluster: 0, date, time }
    }

    fn data_attr(attrs: &[Attr]) -> Option<&Attr> {
        attrs.iter().find(|a| a.kind == ATTR_DATA && a.name.is_empty())
    }
}

impl FileSystem for Ntfs {
    fn kind_name(&self) -> &'static str {
        "NTFS"
    }
    fn label(&self) -> Option<String> {
        self.label.clone().filter(|l| !l.is_empty())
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
    fn free_bytes(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        self.w_free_bytes(dev)
    }

    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let n = self.walk(dev, path)?;
        let mut out: Vec<DirEntry> = Vec::new();
        for (name, r, key) in self.dir_entries(dev, n)? {
            // a file with both a Win32 and a POSIX-namespace name that only
            // differ in case is listed once
            if out.iter().any(|e| e.name == name) {
                continue;
            }
            let mut e = Self::entry_from_key(name, &key);
            if !e.is_dir && e.size == 0 {
                // the index may say 0 for a file that has data: ask the record
                if let Ok(attrs) = self.attributes(dev, r) {
                    if let Some(a) = Self::data_attr(&attrs) {
                        e.size = a.size;
                    }
                }
            }
            out.push(e);
        }
        Ok(out)
    }

    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        let parts = fs::components(path);
        let Some(last) = parts.last() else { return Ok(fs::root_entry()) };
        let n = self.walk(dev, path)?;
        let attrs = self.attributes(dev, n)?;
        let is_dir = attrs.iter().any(|a| a.kind == ATTR_INDEX_ROOT && a.name == "$I30");
        let size = if is_dir { 0 } else { Self::data_attr(&attrs).map(|a| a.size).unwrap_or(0) };
        let mtime = attrs
            .iter()
            .find(|a| a.kind == ATTR_STD_INFO)
            .and_then(|a| a.resident.as_ref().filter(|r| r.len() >= 16).map(|r| le64(r, 8)))
            .or_else(|| attrs.iter().find(|a| a.kind == ATTR_FILE_NAME).and_then(|a| a.resident.as_ref().filter(|r| r.len() >= 24).map(|r| le64(r, 16))))
            .unwrap_or(0);
        let (date, time) = fs::fat_stamp(nt_to_unix(mtime));
        Ok(DirEntry { name: String::from(*last), is_dir, size, cluster: 0, date, time })
    }

    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let n = self.walk(dev, path).map_err(|_| "file not found")?;
        let attrs = self.attributes(dev, n)?;
        if attrs.iter().any(|a| a.kind == ATTR_INDEX_ROOT && a.name == "$I30") {
            return Err("that is a folder");
        }
        let a = Self::data_attr(&attrs).ok_or("NTFS: the file has no data")?;
        self.attr_bytes(dev, a, offset, len as u64)
    }
}
