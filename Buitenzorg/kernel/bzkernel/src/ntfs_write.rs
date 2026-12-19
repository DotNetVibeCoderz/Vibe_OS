//! NTFS writes, deliberately narrow: an existing file's contents may be
//! rewritten, shortened or appended to **within the space it already has**
//! (resident data inside its MFT record, or the clusters its $DATA already
//! owns). Nothing is allocated or freed, no index changes shape, so the
//! $Bitmap, $MFT bitmap, B-tree layout and security descriptors are never
//! touched. Creating, deleting, renaming and growing past the allocation are
//! refused with a message that says so.
//!
//! A write updates, in this order: the data clusters, the file's record
//! ($DATA sizes, the sizes duplicated in its $FILE_NAME attributes, the
//! $STANDARD_INFORMATION times) and the parent folder's index entry (its copy
//! of the sizes and modification time, in $INDEX_ROOT or an INDX block).
//! Records and INDX blocks are written back with fresh update-sequence
//! numbers. A crash in between leaves at worst a stale size in the index,
//! which Windows' chkdsk corrects.
//!
//! The volume is only written when it is safe to: NTFS 3.x, not marked dirty
//! in $Volume, a clean $LogFile restart area (Windows shut it down, rather
//! than hibernating it or Fast Startup), and no hibernation file with a live
//! image in the root. The VFS mounts internal disks (`hdN`) read-only anyway;
//! this is for USB disks and test images.

use super::*;

const ATTR_VOLUME_INFO: u32 = 0x70;
/// Records below this number are NTFS metadata files and their reserve.
const FIRST_USER_RECORD: u64 = 24;
const NOT_SUPPORTED: &str = "NTFS: only existing files can be rewritten (within their current size on disk); no new files, deletions, folders or renames";

fn nt_now() -> u64 {
    ((crate::clock::utc_unix() + 11_644_473_600).max(0) as u64) * 10_000_000
}

fn put16(b: &mut [u8], o: usize, v: u16) {
    b[o..o + 2].copy_from_slice(&v.to_le_bytes());
}
fn put32(b: &mut [u8], o: usize, v: u32) {
    b[o..o + 4].copy_from_slice(&v.to_le_bytes());
}
fn put64(b: &mut [u8], o: usize, v: u64) {
    b[o..o + 8].copy_from_slice(&v.to_le_bytes());
}

/// (offset, length) of the first attribute of `kind` with an empty name in
/// a fixed-up record.
fn find_attr(rec: &[u8], kind: u32) -> Option<(usize, usize)> {
    let mut pos = le16(rec, 20) as usize;
    while pos + 16 <= rec.len() {
        let k = le32(rec, pos);
        if k == 0xFFFF_FFFF {
            return None;
        }
        let len = le32(rec, pos + 4) as usize;
        if len < 16 || pos + len > rec.len() {
            return None;
        }
        if k == kind && rec[pos + 9] == 0 {
            return Some((pos, len));
        }
        pos += len;
    }
    None
}

/// Every attribute of `kind` (any name): (offset, length).
fn all_attrs(rec: &[u8], kind: u32) -> Vec<(usize, usize)> {
    let mut out = Vec::new();
    let mut pos = le16(rec, 20) as usize;
    while pos + 16 <= rec.len() {
        let k = le32(rec, pos);
        let len = le32(rec, pos + 4) as usize;
        if k == 0xFFFF_FFFF || len < 16 || pos + len > rec.len() {
            break;
        }
        if k == kind {
            out.push((pos, len));
        }
        pos += len;
    }
    out
}

/// Undo `fixup`: a new update sequence number at the end of every 512
/// bytes, the bytes it covers saved in the update sequence array.
fn unfixup(buf: &mut [u8]) {
    let usa = le16(buf, 4) as usize;
    let count = le16(buf, 6) as usize;
    let mut usn = le16(buf, usa).wrapping_add(1);
    if usn == 0 || usn == 0xFFFF {
        usn = 1;
    }
    put16(buf, usa, usn);
    for i in 1..count {
        let at = i * 512 - 2;
        if at + 2 > buf.len() {
            break;
        }
        buf[usa + i * 2] = buf[at];
        buf[usa + i * 2 + 1] = buf[at + 1];
        put16(buf, at, usn);
    }
}

/// The parts of a FILE_NAME value (also an index key) a rewrite changes.
fn stamp_file_name(v: &mut [u8], alloc: u64, size: u64, now: u64) {
    if v.len() >= 0x38 {
        put64(v, 0x10, now); // modified
        put64(v, 0x18, now); // record changed
        put64(v, 0x28, alloc);
        put64(v, 0x30, size);
    }
}

impl Ntfs {
    /// Why this volume must not be written (None = writes allowed).
    pub(super) fn write_refusal(&self, dev: &mut dyn BlockDevice) -> Option<&'static str> {
        let Ok(vol) = self.attributes(dev, 3) else { return Some("NTFS: $Volume does not read") };
        let Some(vi) = vol.iter().find(|a| a.kind == ATTR_VOLUME_INFO).and_then(|a| a.resident.clone()) else {
            return Some("NTFS: $Volume has no volume information");
        };
        if vi.len() < 12 || vi[8] != 3 {
            return Some("NTFS: not version 3.x");
        }
        if le16(&vi, 10) & 0x0001 != 0 {
            return Some("NTFS: the volume is marked dirty (let Windows check it first)");
        }
        // $LogFile: Windows marks its restart area clean at a real shutdown
        let Ok(log) = self.attributes(dev, 2) else { return Some("NTFS: $LogFile does not read") };
        let Some(data) = Self::data_attr(&log) else { return Some("NTFS: $LogFile has no data") };
        let Ok(mut page) = self.attr_bytes(dev, data, 0, 4096) else { return Some("NTFS: $LogFile does not read") };
        if page.len() < 512 {
            return Some("NTFS: $LogFile is too short");
        }
        if page.iter().all(|&b| b == 0xFF) {
            // emptied by chkdsk / ntfsfix: nothing to replay
        } else if &page[..4] == b"RSTR" {
            if Self::fixup(&mut page, b"RSTR").is_err() {
                return Some("NTFS: $LogFile restart page is torn");
            }
            let ra = le16(&page, 0x18) as usize;
            if ra + 16 > page.len() {
                return Some("NTFS: bad $LogFile restart area");
            }
            let in_use = le16(&page, ra + 0x0C);
            let flags = le16(&page, ra + 0x0E);
            if in_use != 0xFFFF && flags & 0x0002 == 0 {
                return Some("NTFS: Windows did not shut this volume down cleanly ($LogFile in use; Fast Startup or hibernation?)");
            }
        } else {
            return Some("NTFS: $LogFile needs checking (no clean restart page)");
        }
        // a hibernation file holding an image = Windows will resume over it
        if let Ok(root) = self.dir_entries(dev, ROOT) {
            if let Some((_, r, _)) = root.iter().find(|(n, _, _)| n.eq_ignore_ascii_case("hiberfil.sys")) {
                if let Ok(attrs) = self.attributes(dev, *r) {
                    if let Some(a) = Self::data_attr(&attrs) {
                        if let Ok(h) = self.attr_bytes(dev, a, 0, 4) {
                            let m: Vec<u8> = h.iter().map(|b| b.to_ascii_lowercase()).collect();
                            if m == b"hibr" || m == b"wake" {
                                return Some("NTFS: Windows is hibernated on this volume (hiberfil.sys holds an image)");
                            }
                        }
                    }
                }
            }
        }
        None
    }

    /// Write `data` at byte `offset` of a stream through its runs (holes refused).
    fn write_runs(&self, dev: &mut dyn BlockDevice, runs: &[(u64, Option<u64>, u64)], offset: u64, data: &[u8]) -> Result<(), &'static str> {
        let mut pos = 0usize;
        while pos < data.len() {
            let at = offset + pos as u64;
            let vcn = at / self.cluster;
            let within = at % self.cluster;
            let Some((lcn, left)) = Self::lcn_of(runs, vcn) else { return Err("NTFS: data runs end early") };
            let Some(l) = lcn else { return Err("NTFS: the stream has a hole there") };
            let n = ((left * self.cluster - within) as usize).min(data.len() - pos);
            fs::write_bytes(dev, self.start + l * self.cluster + within, &data[pos..pos + n])?;
            pos += n;
        }
        Ok(())
    }

    /// Write a fixed-up file record back (new update sequence numbers).
    fn write_record(&self, dev: &mut dyn BlockDevice, n: u64, rec: &[u8]) -> Result<(), &'static str> {
        let mut raw = rec.to_vec();
        unfixup(&mut raw);
        self.write_runs(dev, &self.mft_runs, n * self.record_size, &raw)
    }

    /// The fixed-up base record of `n` for a rewrite, or why not.
    fn record_for_write(&self, dev: &mut dyn BlockDevice, n: u64) -> Result<Vec<u8>, &'static str> {
        if n < FIRST_USER_RECORD {
            return Err("NTFS: metadata files are not written");
        }
        let rec = self.record(dev, n)?;
        if le64(&rec, 32) & 0xFFFF_FFFF_FFFF != 0 {
            return Err("NTFS: not a base record");
        }
        if le16(&rec, 22) & 0x0002 != 0 {
            return Err("that is a folder");
        }
        if find_attr(&rec, ATTR_LIST).is_some() {
            return Err("NTFS: files spread over several MFT records (attribute list) are not rewritten");
        }
        Ok(rec)
    }

    pub(super) fn w_write(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        if let Some(why) = self.refusal {
            return Err(why);
        }
        let parts = fs::components(path);
        let Some((_, parent)) = parts.split_last() else { return Err("that is a folder") };
        let parent_path = parent.join("/");
        let pn = self.walk(dev, &parent_path)?;
        let n = self.walk(dev, path).map_err(|_| NOT_SUPPORTED)?;
        let mut rec = self.record_for_write(dev, n)?;
        let (pos, alen) = find_attr(&rec, ATTR_DATA).ok_or("NTFS: the file has no data stream")?;
        let flags = le16(&rec, pos + 12);
        if flags & 0x0001 != 0 {
            return Err("NTFS: compressed files are not rewritten");
        }
        if flags & 0x4000 != 0 {
            return Err("NTFS: encrypted files are not rewritten");
        }
        if flags & 0x8000 != 0 {
            return Err("NTFS: sparse files are not rewritten");
        }
        let now = nt_now();
        let size = data.len() as u64;
        let alloc_size;
        if rec[pos + 8] == 0 {
            // resident: the value lives in the record, which must keep fitting
            let voff = le16(&rec, pos + 20) as usize;
            let new_len = (voff + data.len() + 7) & !7;
            let used = le32(&rec, 24) as usize;
            let room = le32(&rec, 28) as usize;
            let new_used = used - alen + new_len;
            if new_used > room {
                return Err("NTFS: the file would outgrow its MFT record (growing files is not supported)");
            }
            let mut attr = rec[pos..pos + voff].to_vec();
            put32(&mut attr, 4, new_len as u32);
            put32(&mut attr, 16, data.len() as u32);
            attr.extend_from_slice(data);
            attr.resize(new_len, 0);
            let mut out = rec[..pos].to_vec();
            out.extend_from_slice(&attr);
            out.extend_from_slice(&rec[pos + alen..used]);
            out.resize(rec.len(), 0);
            put32(&mut out, 24, new_used as u32);
            rec = out;
            alloc_size = ((data.len() + 7) & !7) as u64;
        } else {
            if le64(&rec, pos + 16) != 0 {
                return Err("NTFS: the data stream does not start in the base record");
            }
            alloc_size = le64(&rec, pos + 40);
            if size > alloc_size {
                return Err("NTFS: the file would need more clusters (growing files is not supported)");
            }
            let roff = le16(&rec, pos + 32) as usize;
            let runs = decode_runs(&rec[pos + roff..pos + alen], 0);
            let need = size.div_ceil(self.cluster);
            if runs.iter().any(|r| r.1.is_none() && r.0 < need) {
                return Err("NTFS: sparse files are not rewritten");
            }
            // the data first: until the record says the new size, the old one stands
            self.write_runs(dev, &runs, 0, data)?;
            put64(&mut rec, pos + 48, size);
            put64(&mut rec, pos + 56, size);
        }
        // the copies of the sizes and times inside the record
        for (p, _) in all_attrs(&rec, ATTR_FILE_NAME) {
            let voff = p + le16(&rec, p + 20) as usize;
            let vlen = le32(&rec, p + 16) as usize;
            if voff + vlen <= rec.len() {
                stamp_file_name(&mut rec[voff..voff + vlen], alloc_size, size, now);
            }
        }
        if let Some((p, _)) = find_attr(&rec, ATTR_STD_INFO) {
            let voff = p + le16(&rec, p + 20) as usize;
            if voff + 32 <= rec.len() {
                put64(&mut rec, voff + 8, now); // modified
                put64(&mut rec, voff + 16, now); // record changed
                put64(&mut rec, voff + 24, now); // accessed
            }
        }
        self.write_record(dev, n, &rec)?;
        self.update_index(dev, pn, n, alloc_size, size, now)
    }

    /// Bring the parent folder's index entries for record `n` up to date.
    fn update_index(&self, dev: &mut dyn BlockDevice, pn: u64, n: u64, alloc: u64, size: u64, now: u64) -> Result<(), &'static str> {
        fn patch(node: &mut [u8], n: u64, alloc: u64, size: u64, now: u64) -> usize {
            let mut hits = 0;
            if node.len() < 16 {
                return 0;
            }
            let first = le32(node, 0) as usize;
            let total = (le32(node, 4) as usize).min(node.len());
            let mut pos = first;
            while pos + 16 <= total {
                let len = le16(node, pos + 8) as usize;
                let key_len = le16(node, pos + 10) as usize;
                let flags = le16(node, pos + 12);
                if len < 16 || pos + len > node.len() || flags & 2 != 0 {
                    break;
                }
                if le64(node, pos) & 0xFFFF_FFFF_FFFF == n && key_len >= 0x38 && pos + 16 + key_len <= node.len() {
                    stamp_file_name(&mut node[pos + 16..pos + 16 + key_len], alloc, size, now);
                    hits += 1;
                }
                pos += len;
            }
            hits
        }
        let mut prec = self.record(dev, pn)?;
        let mut hits = 0;
        // $INDEX_ROOT "$I30" (resident, in the folder's base record)
        let root = all_attrs(&prec, ATTR_INDEX_ROOT).into_iter().find(|&(p, _)| prec[p + 9] == 4);
        if let Some((p, _)) = root {
            let voff = p + le16(&prec, p + 20) as usize;
            let vlen = le32(&prec, p + 16) as usize;
            if vlen >= 32 && voff + vlen <= prec.len() {
                let h = patch(&mut prec[voff + 16..voff + vlen], n, alloc, size, now);
                if h > 0 {
                    self.write_record(dev, pn, &prec)?;
                    hits += h;
                }
            }
        }
        // INDX blocks of $INDEX_ALLOCATION
        let attrs = self.attributes(dev, pn)?;
        let block = attrs
            .iter()
            .find(|a| a.kind == ATTR_INDEX_ROOT && a.name == "$I30")
            .and_then(|a| a.resident.as_ref().filter(|r| r.len() >= 12).map(|r| le32(r, 8) as u64))
            .unwrap_or(4096);
        if let Some(a) = attrs.iter().find(|a| a.kind == ATTR_INDEX_ALLOCATION && a.name == "$I30") {
            let mut off = 0;
            while off + block <= a.size && block >= 512 {
                if let Ok(mut buf) = self.attr_bytes(dev, a, off, block) {
                    if buf.len() == block as usize && Self::fixup(&mut buf, b"INDX").is_ok() {
                        let h = patch(&mut buf[24..], n, alloc, size, now);
                        if h > 0 {
                            unfixup(&mut buf);
                            self.write_runs(dev, &a.runs, off, &buf)?;
                            hits += h;
                        }
                    }
                }
                off += block;
            }
        }
        if hits == 0 {
            crate::println!("[ntfs] record {} has no entry in folder {}'s index (sizes there left as they were)", n, pn);
        }
        Ok(())
    }

    pub(super) fn w_append(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        let mut all = self.read_file(dev, path).map_err(|e| if e == "not found" || e == "file not found" { NOT_SUPPORTED } else { e })?;
        all.extend_from_slice(data);
        self.w_write(dev, path, &all)
    }

    pub(super) fn not_supported() -> &'static str {
        NOT_SUPPORTED
    }

    /// Test hook: set or clear the dirty flag in $Volume (record 3).
    pub(crate) fn set_dirty_for_test(&self, dev: &mut dyn BlockDevice, dirty: bool) -> Result<(), &'static str> {
        let mut rec = self.record(dev, 3)?;
        let (p, _) = find_attr(&rec, ATTR_VOLUME_INFO).ok_or("NTFS: no volume information")?;
        let voff = p + le16(&rec, p + 20) as usize;
        let f = le16(&rec, voff + 10);
        put16(&mut rec, voff + 10, if dirty { f | 1 } else { f & !1 });
        self.write_record(dev, 3, &rec)
    }
}
