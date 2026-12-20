//! NTFS writes: files are created, rewritten, grown, deleted and renamed or
//! moved, folders made and removed -- within limits that keep NTFS's own
//! structures in the shapes they already have:
//!
//! - **No B-tree splits.** A new index entry goes into the node a B-tree
//!   search for it ends in (the folder's $INDEX_ROOT, which may grow inside
//!   its MFT record, or an INDX block with room left); a full node refuses
//!   the write. An entry is removed only from a leaf, and only when that does
//!   not empty a non-root block (both would need the tree rebalanced).
//! - **No MFT growth, no attribute lists.** A new file takes a free record of
//!   the existing $MFT (from record 64 up, as ntfs-3g does); a file whose
//!   attributes would no longer fit its one record is refused.
//! - Clusters come from $Bitmap (one run when there is one, else up to 64);
//!   a rewrite never shrinks a file's allocation, a deletion frees it. No
//!   sparse, compressed or encrypted streams, no hard links (deleting or
//!   renaming a file with several names is refused). A rename drops a DOS
//!   8.3 alias instead of inventing a new one.
//! - New files carry a 48-byte $STANDARD_INFORMATION and their own
//!   $SECURITY_DESCRIPTOR attribute (owner Administrators, Everyone full
//!   control) -- as ntfs-3g writes them -- not a $Secure id.
//!
//! Order of every operation: allocate (bitmaps) -> data -> the record ->
//! the folder index, the reverse to delete, so a crash in between leaks
//! clusters or a record (chkdsk reclaims them) but never leaves an index
//! entry pointing at a record that was not written. $LogFile is not written:
//! the volume is only touched when it was shut down cleanly (see
//! `write_refusal`) and stays one Windows mounts without replaying.

use core::cmp::Ordering;

use super::*;

const ATTR_VOLUME_INFO: u32 = 0x70;
const ATTR_SECURITY: u32 = 0x50;
const ATTR_BITMAP: u32 = 0xB0;
/// Records below this number are NTFS metadata files and their reserve.
const FIRST_USER_RECORD: u64 = 24;
/// New files take records from here up (24..63 stay for metadata).
const FIRST_NEW_RECORD: u64 = 64;
const MAX_RUNS: usize = 64;
const I30: [u16; 4] = [0x24, 0x49, 0x33, 0x30];
const SPLIT: &str = "NTFS: the folder's index node is full (splitting the B-tree is not supported)";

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
fn align8(n: usize) -> usize {
    (n + 7) & !7
}

/// (offset, length) of the first attribute of `kind` with an empty name in
/// a fixed-up record.
fn find_attr(rec: &[u8], kind: u32) -> Option<(usize, usize)> {
    all_attrs(rec, kind).into_iter().find(|&(p, _)| rec[p + 9] == 0)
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

/// (offset, length) of the value of the resident attribute at `p`.
fn value(rec: &[u8], p: usize) -> (usize, usize) {
    (p + le16(rec, p + 20) as usize, le32(rec, p + 16) as usize)
}

/// The namespace byte of the FILE_NAME attribute at `p`.
fn name_ns(rec: &[u8], p: usize) -> u8 {
    let (voff, vlen) = value(rec, p);
    if vlen > 65 && voff + 65 < rec.len() {
        rec[voff + 65]
    } else {
        0
    }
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

/// A FILE_NAME value (attribute value and index key).
fn file_name(parent: u64, name: &[u16], ns: u8, alloc: u64, size: u64, flags: u32, now: u64) -> Vec<u8> {
    let mut v = vec![0u8; 66 + name.len() * 2];
    put64(&mut v, 0, parent);
    for o in [8, 16, 24, 32] {
        put64(&mut v, o, now);
    }
    put64(&mut v, 40, alloc);
    put64(&mut v, 48, size);
    put32(&mut v, 56, flags);
    v[64] = name.len() as u8;
    v[65] = ns;
    for (i, &u) in name.iter().enumerate() {
        put16(&mut v, 66 + i * 2, u);
    }
    v
}

/// The name units of a FILE_NAME value.
fn key_name(key: &[u8]) -> Vec<u16> {
    let n = key.get(64).copied().unwrap_or(0) as usize;
    (0..n).filter(|i| 66 + i * 2 + 2 <= key.len()).map(|i| le16(key, 66 + i * 2)).collect()
}

/// Win32 + DOS (3) for a name that already is an upper-case 8.3 name, else
/// POSIX (0), as ntfs-3g names its files. Not Win32 (1) alone: ntfs-3g takes
/// a Win32 name for half of a Win32/DOS pair and cannot delete the file
/// when the DOS half is missing (found by testing against it).
fn namespace_for(name: &str) -> u8 {
    let (stem, ext) = name.rsplit_once('.').unwrap_or((name, ""));
    let ok = |s: &str, max: usize| !s.is_empty() && s.len() <= max && s.bytes().all(|b| b.is_ascii_uppercase() || b.is_ascii_digit() || b"_-~!#$%&'(){}^@`".contains(&b));
    if ok(stem, 8) && (ext.is_empty() && !name.contains('.') || ok(ext, 3)) {
        3
    } else {
        0
    }
}

/// A resident attribute.
fn res_attr(kind: u32, name: &[u16], v: &[u8], indexed: bool) -> Vec<u8> {
    let voff = align8(24 + name.len() * 2);
    let len = align8(voff + v.len());
    let mut a = vec![0u8; len];
    put32(&mut a, 0, kind);
    put32(&mut a, 4, len as u32);
    a[9] = name.len() as u8;
    put16(&mut a, 10, 24);
    for (i, &u) in name.iter().enumerate() {
        put16(&mut a, 24 + i * 2, u);
    }
    put32(&mut a, 16, v.len() as u32);
    put16(&mut a, 20, voff as u16);
    a[22] = indexed as u8;
    a[voff..voff + v.len()].copy_from_slice(v);
    a
}

/// Mapping pairs of `runs` ((lcn, clusters) from vcn 0), with the terminator.
fn encode_runs(runs: &[(u64, u64)]) -> Vec<u8> {
    let mut out = Vec::new();
    let mut prev = 0i64;
    for &(lcn, len) in runs {
        let lb = (64 - len.leading_zeros() as usize).div_ceil(8).max(1);
        let delta = lcn as i64 - prev;
        let mut ob = 1;
        while ob < 8 && !(-(1i64 << (8 * ob - 1))..(1i64 << (8 * ob - 1))).contains(&delta) {
            ob += 1;
        }
        out.push((ob << 4 | lb) as u8);
        out.extend_from_slice(&len.to_le_bytes()[..lb]);
        out.extend_from_slice(&delta.to_le_bytes()[..ob]);
        prev = lcn as i64;
    }
    out.push(0);
    out
}

/// A non-resident attribute over `runs`.
fn nonres_attr(kind: u32, runs: &[(u64, u64)], cluster: u64, size: u64) -> Vec<u8> {
    let mp = encode_runs(runs);
    let len = align8(64 + mp.len());
    let clusters: u64 = runs.iter().map(|r| r.1).sum();
    let mut a = vec![0u8; len];
    put32(&mut a, 0, kind);
    put32(&mut a, 4, len as u32);
    a[8] = 1;
    put16(&mut a, 10, 64);
    put64(&mut a, 24, clusters.saturating_sub(1));
    put16(&mut a, 32, 64);
    put64(&mut a, 40, clusters * cluster);
    put64(&mut a, 48, size);
    put64(&mut a, 56, size);
    a[64..64 + mp.len()].copy_from_slice(&mp);
    a
}

/// Absolute (vcn, lcn, clusters) runs from (lcn, clusters) pieces.
fn absolute(runs: &[(u64, u64)]) -> Vec<(u64, Option<u64>, u64)> {
    let mut vcn = 0;
    runs.iter()
        .map(|&(l, c)| {
            let r = (vcn, Some(l), c);
            vcn += c;
            r
        })
        .collect()
}

/// A self-relative security descriptor: owner and group Administrators,
/// a DACL giving Everyone full control.
fn security_descriptor() -> Vec<u8> {
    let admins: [u8; 16] = [1, 2, 0, 0, 0, 0, 0, 5, 32, 0, 0, 0, 0x20, 2, 0, 0];
    let everyone: [u8; 12] = [1, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0];
    let mut acl = vec![2u8, 0, 0, 0, 1, 0, 0, 0]; // revision 2, size, one ACE
    acl.extend_from_slice(&[0, 0, 20, 0]); // ACCESS_ALLOWED, no flags, 20 bytes
    acl.extend_from_slice(&0x001F_01FFu32.to_le_bytes());
    acl.extend_from_slice(&everyone);
    let n = acl.len() as u16;
    put16(&mut acl, 2, n);
    let mut sd = vec![1u8, 0, 0x04, 0x80]; // revision 1, SE_DACL_PRESENT | SE_SELF_RELATIVE
    for v in [20u32, 36, 0, 52] {
        sd.extend_from_slice(&v.to_le_bytes()); // owner, group, SACL, DACL
    }
    sd.extend_from_slice(&admins);
    sd.extend_from_slice(&admins);
    sd.extend_from_slice(&acl);
    sd
}

/// Replace the attribute at `pos` (length `old`; 0 = insert) by `new`
/// (empty = remove), keeping the instance number of a replaced one.
fn splice(rec: &[u8], pos: usize, old: usize, new: &[u8], rs: usize) -> Result<Vec<u8>, &'static str> {
    let used = le32(rec, 24) as usize;
    let new_used = used - old + new.len();
    if new_used > rs {
        return Err("NTFS: the file would outgrow its MFT record (attribute lists are not written)");
    }
    let mut a = new.to_vec();
    if old >= 16 && a.len() >= 16 {
        a[14..16].copy_from_slice(&rec[pos + 14..pos + 16]);
    }
    let mut out = rec[..pos].to_vec();
    out.extend_from_slice(&a);
    out.extend_from_slice(&rec[pos + old..used]);
    out.resize(rec.len(), 0);
    put32(&mut out, 24, new_used as u32);
    Ok(out)
}

/// Add attribute `a` to a record, in type order, with the next instance number.
fn add_attr(rec: &[u8], a: &[u8], rs: usize) -> Result<Vec<u8>, &'static str> {
    let kind = le32(a, 0);
    let mut pos = le16(rec, 20) as usize;
    while pos + 8 <= rec.len() {
        let k = le32(rec, pos);
        if k == 0xFFFF_FFFF || k > kind {
            break;
        }
        pos += le32(rec, pos + 4) as usize;
    }
    let inst = le16(rec, 40);
    let mut a = a.to_vec();
    put16(&mut a, 14, inst);
    let mut out = splice(rec, pos, 0, &a, rs)?;
    put16(&mut out, 40, inst.wrapping_add(1));
    Ok(out)
}

/// One entry of an index node.
struct Ent {
    pos: usize,
    len: usize,
    flags: u16,
    rec: u64,
    name: Vec<u16>,
    ns: u8,
}

/// The entries of an index node (header at 0), the end entry included.
fn node_ents(node: &[u8]) -> Result<Vec<Ent>, &'static str> {
    if node.len() < 16 {
        return Err("NTFS: bad index node");
    }
    let mut out = Vec::new();
    let total = (le32(node, 4) as usize).min(node.len());
    let mut pos = le32(node, 0) as usize;
    while pos + 16 <= total {
        let len = le16(node, pos + 8) as usize;
        let key = le16(node, pos + 10) as usize;
        let flags = le16(node, pos + 12);
        if len < 16 || pos + len > total {
            return Err("NTFS: bad index entry");
        }
        let k = if flags & 2 == 0 && key >= 66 && pos + 16 + key <= total { &node[pos + 16..pos + 16 + key] } else { &[][..] };
        out.push(Ent { pos, len, flags, rec: le64(node, pos) & 0xFFFF_FFFF_FFFF, name: key_name(k), ns: k.get(65).copied().unwrap_or(0) });
        if flags & 2 != 0 {
            return Ok(out);
        }
        pos += len;
    }
    Err("NTFS: an index node has no end entry")
}

/// Where an index node lives: the folder's $INDEX_ROOT or an INDX block
/// (byte offset in $INDEX_ALLOCATION).
#[derive(Clone, Copy, PartialEq)]
enum At {
    Root,
    Block(u64),
}

/// A folder's index as read for one change.
struct Folder {
    n: u64,
    rec: Vec<u8>,
    root: usize,
    block: u64,
    alloc: Option<Attr>,
}

/// NTFS's file name order: upper-cased through $UpCase, then exact.
fn upper(up: &[u16], c: u16) -> u16 {
    match up.get(c as usize) {
        Some(&v) => v,
        None if (b'a' as u16..=b'z' as u16).contains(&c) => c - 32,
        None => c,
    }
}
fn collate(up: &[u16], a: &[u16], b: &[u16]) -> Ordering {
    match a.iter().map(|&c| upper(up, c)).cmp(b.iter().map(|&c| upper(up, c))) {
        Ordering::Equal => a.cmp(b),
        o => o,
    }
}
fn same_upper(up: &[u16], a: &[u16], b: &[u16]) -> bool {
    a.len() == b.len() && a.iter().zip(b).all(|(&x, &y)| upper(up, x) == upper(up, y))
}

/// A non-resident bitmap ($Bitmap's data, $MFT's $BITMAP) changed bit by bit.
struct Bits {
    runs: Vec<(u64, Option<u64>, u64)>,
    size: u64,
    bytes: Vec<u8>,
    /// first and last changed byte
    dirty: Option<(usize, usize)>,
}

impl Bits {
    fn get(&self, i: u64) -> bool {
        self.bytes.get((i / 8) as usize).is_some_and(|b| b & (1 << (i % 8)) != 0)
    }
    fn set(&mut self, i: u64, on: bool) {
        let at = (i / 8) as usize;
        if at >= self.bytes.len() {
            return;
        }
        if on {
            self.bytes[at] |= 1 << (i % 8);
        } else {
            self.bytes[at] &= !(1 << (i % 8));
        }
        self.dirty = Some(match self.dirty {
            None => (at, at),
            Some((a, b)) => (a.min(at), b.max(at)),
        });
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
        // the bitmaps this writer changes must be streams of their own
        for (n, kind) in [(6u64, ATTR_DATA), (0, ATTR_BITMAP)] {
            match self.attributes(dev, n) {
                Ok(a) if a.iter().any(|a| a.kind == kind && a.name.is_empty() && a.resident.is_none()) => {}
                _ => return Some("NTFS: a volume bitmap is resident or missing"),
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

    /// The fixed-up base record of `n` for a change, or why not.
    fn record_for_write(&self, dev: &mut dyn BlockDevice, n: u64, folder_ok: bool) -> Result<Vec<u8>, &'static str> {
        if n < FIRST_USER_RECORD {
            return Err("NTFS: metadata files are not written");
        }
        let rec = self.record(dev, n)?;
        if le64(&rec, 32) & 0xFFFF_FFFF_FFFF != 0 {
            return Err("NTFS: not a base record");
        }
        if !folder_ok && le16(&rec, 22) & 0x0002 != 0 {
            return Err("that is a folder");
        }
        if find_attr(&rec, ATTR_LIST).is_some() {
            return Err("NTFS: files spread over several MFT records (attribute list) are not written");
        }
        Ok(rec)
    }

    fn refuse(&self) -> Result<(), &'static str> {
        match self.refusal {
            Some(why) => Err(why),
            None => Ok(()),
        }
    }

    // ---- bitmaps ---------------------------------------------------------

    fn bits(&self, dev: &mut dyn BlockDevice, n: u64, kind: u32) -> Result<Bits, &'static str> {
        let attrs = self.attributes(dev, n)?;
        let a = attrs.iter().find(|a| a.kind == kind && a.name.is_empty()).ok_or("NTFS: a bitmap is missing")?;
        if a.resident.is_some() {
            return Err("NTFS: a resident bitmap is not written");
        }
        let bytes = self.read_runs(dev, &a.runs, 0, a.size)?;
        Ok(Bits { runs: a.runs.clone(), size: a.size, bytes, dirty: None })
    }

    fn flush_bits(&self, dev: &mut dyn BlockDevice, b: &mut Bits) -> Result<(), &'static str> {
        if let Some((a, z)) = b.dirty.take() {
            let z = (z + 1).min(b.size as usize);
            self.write_runs(dev, &b.runs, a as u64, &b.bytes[a..z])?;
        }
        Ok(())
    }

    /// `count` free clusters, marked used on disk: one run if there is one,
    /// else the first free ones (at most `MAX_RUNS` runs).
    fn alloc_clusters(&self, dev: &mut dyn BlockDevice, count: u64) -> Result<Vec<(u64, u64)>, &'static str> {
        if count == 0 {
            return Ok(Vec::new());
        }
        let mut b = self.bits(dev, 6, ATTR_DATA)?;
        let total = self.clusters.min(b.size * 8);
        let mut free: Vec<(u64, u64)> = Vec::new();
        let mut i = 0;
        while i < total {
            if b.get(i) {
                i += 1;
                continue;
            }
            let s = i;
            while i < total && !b.get(i) {
                i += 1;
            }
            free.push((s, i - s));
        }
        let pick: Vec<(u64, u64)> = if let Some(&(s, _)) = free.iter().find(|r| r.1 >= count) {
            vec![(s, count)]
        } else {
            let mut left = count;
            let mut out = Vec::new();
            for &(s, l) in &free {
                if left == 0 {
                    break;
                }
                let take = l.min(left);
                out.push((s, take));
                left -= take;
            }
            if left > 0 {
                return Err("NTFS: the volume is full");
            }
            if out.len() > MAX_RUNS {
                return Err("NTFS: free space is too fragmented for the file");
            }
            out
        };
        for &(s, l) in &pick {
            for c in s..s + l {
                b.set(c, true);
            }
        }
        self.flush_bits(dev, &mut b)?;
        Ok(pick)
    }

    fn free_clusters(&self, dev: &mut dyn BlockDevice, runs: &[(u64, u64)]) -> Result<(), &'static str> {
        if runs.is_empty() {
            return Ok(());
        }
        let mut b = self.bits(dev, 6, ATTR_DATA)?;
        for &(s, l) in runs {
            for c in s..s + l {
                b.set(c, false);
            }
        }
        self.flush_bits(dev, &mut b)
    }

    pub(super) fn w_free_bytes(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        let b = self.bits(dev, 6, ATTR_DATA)?;
        let total = self.clusters.min(b.size * 8);
        Ok((0..total).filter(|&i| !b.get(i)).count() as u64 * self.cluster)
    }

    /// A free MFT record (marked used in $MFT's bitmap) and its sequence
    /// number; the MFT grows into the space it already has when it is full.
    fn alloc_record(&self, dev: &mut dyn BlockDevice) -> Result<(u64, u16), &'static str> {
        let mut b = self.bits(dev, 0, ATTR_BITMAP)?;
        let mut records = self.mft_records(dev)?;
        let n = match (FIRST_NEW_RECORD..records).find(|&i| !b.get(i)) {
            Some(n) => n,
            None => {
                let old = records;
                records = self.grow_mft(dev, b.size * 8)?;
                (old.max(FIRST_NEW_RECORD)..records).find(|&i| !b.get(i)).ok_or("NTFS: the MFT is full")?
            }
        };
        // the sequence number the slot already has (0 if never formatted)
        let mut raw = self.read_runs(dev, &self.mft_runs, n * self.record_size, self.record_size)?;
        let seq = if Self::fixup(&mut raw, b"FILE").is_ok() {
            if le16(&raw, 22) & 1 != 0 {
                return Err("NTFS: $MFT's bitmap and its records disagree");
            }
            le16(&raw, 16)
        } else {
            0
        };
        b.set(n, true);
        self.flush_bits(dev, &mut b)?;
        Ok((n, if seq == 0 { 1 } else { seq }))
    }

    /// Records the $MFT's data holds.
    fn mft_records(&self, dev: &mut dyn BlockDevice) -> Result<u64, &'static str> {
        let mft = self.attributes(dev, 0)?;
        let data = Self::data_attr(&mft).ok_or("NTFS: $MFT has no data")?;
        Ok(data.size.min(data.init) / self.record_size)
    }

    /// Let $MFT's data take up to 16 more records of the clusters it already
    /// owns (formatted as free records), updating $MFTMirr; the new count.
    /// Growing the MFT's allocation itself is not done.
    fn grow_mft(&self, dev: &mut dyn BlockDevice, bitmap_bits: u64) -> Result<u64, &'static str> {
        let rs = self.record_size;
        let mut rec = self.record(dev, 0)?;
        if find_attr(&rec, ATTR_LIST).is_some() {
            return Err("NTFS: the MFT is full ($MFT has an attribute list)");
        }
        let (pos, _) = find_attr(&rec, ATTR_DATA).ok_or("NTFS: $MFT has no data")?;
        if rec[pos + 8] == 0 {
            return Err("NTFS: bad $MFT");
        }
        let records = le64(&rec, pos + 48).min(le64(&rec, pos + 56)) / rs;
        let max = (le64(&rec, pos + 40) / rs).min(bitmap_bits);
        if max <= records {
            return Err("NTFS: the MFT is full (growing its allocation is not supported)");
        }
        let new = (records + 16).min(max);
        for i in records..new {
            let mut blank = self.new_record(i, 1, false, &[])?;
            put16(&mut blank, 22, 0);
            self.write_record(dev, i, &blank)?;
        }
        put64(&mut rec, pos + 48, new * rs);
        put64(&mut rec, pos + 56, new * rs);
        let mut raw = rec;
        unfixup(&mut raw);
        self.write_runs(dev, &self.mft_runs, 0, &raw)?;
        // $MFTMirr keeps a copy of the first records
        let mirror = self.attributes(dev, 1)?;
        if let Some(m) = Self::data_attr(&mirror) {
            self.write_runs(dev, &m.runs, 0, &raw)?;
        }
        crate::println!("[ntfs] MFT grown from {} to {} records", records, new);
        Ok(new)
    }

    fn free_record_bit(&self, dev: &mut dyn BlockDevice, n: u64) -> Result<(), &'static str> {
        let mut b = self.bits(dev, 0, ATTR_BITMAP)?;
        b.set(n, false);
        self.flush_bits(dev, &mut b)
    }

    /// A fresh record `n` holding `attrs`.
    fn new_record(&self, n: u64, seq: u16, folder: bool, attrs: &[Vec<u8>]) -> Result<Vec<u8>, &'static str> {
        let rs = self.record_size as usize;
        let mut r = vec![0u8; rs];
        r[..4].copy_from_slice(b"FILE");
        let count = rs / 512 + 1;
        put16(&mut r, 4, 48);
        put16(&mut r, 6, count as u16);
        put16(&mut r, 16, seq);
        put16(&mut r, 18, 1);
        let first = align8(48 + count * 2);
        put16(&mut r, 20, first as u16);
        put16(&mut r, 22, if folder { 3 } else { 1 });
        put32(&mut r, 24, (first + 8) as u32);
        put32(&mut r, 28, rs as u32);
        put32(&mut r, 44, n as u32);
        put32(&mut r, first, 0xFFFF_FFFF);
        for a in attrs {
            r = add_attr(&r, a, rs)?;
        }
        Ok(r)
    }

    // ---- folder indexes --------------------------------------------------

    fn upcase(&self, dev: &mut dyn BlockDevice) -> Vec<u16> {
        if let Ok(attrs) = self.attributes(dev, 10) {
            if let Some(a) = Self::data_attr(&attrs) {
                if let Ok(b) = self.attr_bytes(dev, a, 0, a.size.min(131_072)) {
                    return b.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).collect();
                }
            }
        }
        Vec::new()
    }

    fn folder(&self, dev: &mut dyn BlockDevice, pn: u64) -> Result<Folder, &'static str> {
        let rec = self.record(dev, pn)?;
        if find_attr(&rec, ATTR_LIST).is_some() {
            return Err("NTFS: folders with an attribute list are not written");
        }
        let root = all_attrs(&rec, ATTR_INDEX_ROOT).into_iter().find(|&(p, _)| rec[p + 9] == 4).map(|p| p.0).ok_or("not a folder")?;
        let (voff, vlen) = value(&rec, root);
        if vlen < 32 || voff + vlen > rec.len() || le32(&rec, voff + 4) != 1 {
            return Err("NTFS: the folder's index is not sorted by file name");
        }
        let block = le32(&rec, voff + 8) as u64;
        let alloc = self.attributes(dev, pn)?.into_iter().find(|a| a.kind == ATTR_INDEX_ALLOCATION && a.name == "$I30");
        Ok(Folder { n: pn, rec, root, block, alloc })
    }

    fn root_node(f: &Folder) -> Vec<u8> {
        let (voff, vlen) = value(&f.rec, f.root);
        f.rec[voff + 16..voff + vlen].to_vec()
    }

    fn block_at(&self, f: &Folder, vcn: u64) -> u64 {
        if f.block >= self.cluster {
            vcn * self.cluster
        } else {
            vcn * 512
        }
    }

    /// An INDX block, fixed up.
    fn read_block(&self, dev: &mut dyn BlockDevice, f: &Folder, off: u64) -> Result<Vec<u8>, &'static str> {
        let a = f.alloc.as_ref().ok_or("NTFS: the index points to blocks it does not have")?;
        let mut buf = self.attr_bytes(dev, a, off, f.block)?;
        if buf.len() != f.block as usize {
            return Err("NTFS: short index block");
        }
        Self::fixup(&mut buf, b"INDX")?;
        Ok(buf)
    }

    /// The node at `at` (header first).
    fn node(&self, dev: &mut dyn BlockDevice, f: &Folder, at: At) -> Result<Vec<u8>, &'static str> {
        match at {
            At::Root => Ok(Self::root_node(f)),
            At::Block(off) => Ok(self.read_block(dev, f, off)?[24..].to_vec()),
        }
    }

    /// Write node `at` back with its entries replaced by `entries` (the bytes
    /// from the first entry through the end entry).
    fn put_node(&self, dev: &mut dyn BlockDevice, f: &mut Folder, at: At, entries: &[u8]) -> Result<(), &'static str> {
        match at {
            At::Root => {
                let (voff, _) = value(&f.rec, f.root);
                let first = le32(&f.rec, voff + 16) as usize;
                let mut v = f.rec[voff..voff + 16 + first].to_vec();
                v.extend_from_slice(entries);
                let total = (first + entries.len()) as u32;
                put32(&mut v, 16 + 4, total);
                put32(&mut v, 16 + 8, total);
                let a = res_attr(ATTR_INDEX_ROOT, &I30, &v, false);
                let alen = le32(&f.rec, f.root + 4) as usize;
                let rec = splice(&f.rec, f.root, alen, &a, self.record_size as usize).map_err(|_| SPLIT)?;
                self.write_record(dev, f.n, &rec)?;
                f.rec = rec;
                Ok(())
            }
            At::Block(off) => {
                let mut buf = self.read_block(dev, f, off)?;
                let first = le32(&buf, 24) as usize;
                let room = le32(&buf, 24 + 8) as usize;
                let end = 24 + first + entries.len();
                if first + entries.len() > room || 24 + room > buf.len() {
                    return Err(SPLIT);
                }
                let old = 24 + le32(&buf, 24 + 4) as usize;
                buf[24 + first..end].copy_from_slice(entries);
                for b in buf[end..old.max(end)].iter_mut() {
                    *b = 0;
                }
                put32(&mut buf, 24 + 4, (first + entries.len()) as u32);
                unfixup(&mut buf);
                let a = f.alloc.as_ref().ok_or("NTFS: no index allocation")?;
                self.write_runs(dev, &a.runs, off, &buf)
            }
        }
    }

    /// Insert index entry `ent` (key `name`) into folder `pn`, in the leaf a
    /// B-tree search for it ends in.
    fn index_insert(&self, dev: &mut dyn BlockDevice, pn: u64, name: &[u16], ent: &[u8], up: &[u16]) -> Result<(), &'static str> {
        let mut f = self.folder(dev, pn)?;
        let mut at = At::Root;
        for _ in 0..32 {
            let node = self.node(dev, &f, at)?;
            let ents = node_ents(&node)?;
            let mut next = None;
            for e in &ents {
                if e.flags & 2 == 0 {
                    if same_upper(up, &e.name, name) {
                        return Err("a file or folder with that name already exists");
                    }
                    if collate(up, &e.name, name) == Ordering::Less {
                        continue;
                    }
                }
                if e.flags & 1 != 0 {
                    next = Some(self.block_at(&f, le64(&node, e.pos + e.len - 8)));
                    break;
                }
                // a leaf: the new entry goes before `e`
                let first = le32(&node, 0) as usize;
                let total = le32(&node, 4) as usize;
                let mut entries = node[first..e.pos].to_vec();
                entries.extend_from_slice(ent);
                entries.extend_from_slice(&node[e.pos..total]);
                return self.put_node(dev, &mut f, at, &entries);
            }
            match next {
                Some(off) => at = At::Block(off),
                None => return Err("NTFS: bad index node"),
            }
        }
        Err("NTFS: the folder's index is too deep")
    }

    /// Remove the entries `pick` chooses from folder `pn`'s index (leaves
    /// only); the number removed. Nothing is written if one of them cannot be.
    fn index_remove(&self, dev: &mut dyn BlockDevice, pn: u64, pick: &dyn Fn(&Ent) -> bool) -> Result<usize, &'static str> {
        let mut f = self.folder(dev, pn)?;
        let mut hits: Vec<(At, Vec<(usize, usize)>)> = Vec::new();
        let mut queue = vec![At::Root];
        let mut seen = 0;
        while let Some(at) = queue.pop() {
            seen += 1;
            if seen > 100_000 {
                return Err("NTFS: the folder's index loops");
            }
            let node = self.node(dev, &f, at)?;
            let ents = node_ents(&node)?;
            let mut mine = Vec::new();
            for e in &ents {
                if e.flags & 1 != 0 {
                    queue.push(At::Block(self.block_at(&f, le64(&node, e.pos + e.len - 8))));
                }
                if e.flags & 2 == 0 && pick(e) {
                    if e.flags & 1 != 0 {
                        return Err("NTFS: the entry sits in an inner index node (rebalancing the B-tree is not supported)");
                    }
                    mine.push((e.pos, e.len));
                }
            }
            if !mine.is_empty() {
                if mine.len() + 1 == ents.len() && at != At::Root {
                    return Err("NTFS: removing the entry would empty an index block (rebalancing the B-tree is not supported)");
                }
                hits.push((at, mine));
            }
        }
        let mut removed = 0;
        for (at, mine) in hits {
            let node = self.node(dev, &f, at)?;
            let first = le32(&node, 0) as usize;
            let total = le32(&node, 4) as usize;
            let mut entries = Vec::new();
            let mut pos = first;
            for &(p, l) in &mine {
                entries.extend_from_slice(&node[pos..p]);
                pos = p + l;
            }
            entries.extend_from_slice(&node[pos..total]);
            self.put_node(dev, &mut f, at, &entries)?;
            removed += mine.len();
        }
        Ok(removed)
    }

    /// An index entry for record `n` with key `key`.
    fn index_entry(n: u64, seq: u16, key: &[u8]) -> Vec<u8> {
        let len = align8(16 + key.len());
        let mut e = vec![0u8; len];
        put64(&mut e, 0, n | (seq as u64) << 48);
        put16(&mut e, 8, len as u16);
        put16(&mut e, 10, key.len() as u16);
        e[16..16 + key.len()].copy_from_slice(key);
        e
    }

    /// A folder path's record and its reference (record | sequence << 48).
    fn parent_of(&self, dev: &mut dyn BlockDevice, parts: &[&str]) -> Result<(u64, u64), &'static str> {
        let pn = self.walk(dev, &parts.join("/"))?;
        let rec = self.record(dev, pn)?;
        if le16(&rec, 22) & 0x0002 == 0 {
            return Err("not a folder");
        }
        Ok((pn, pn | (le16(&rec, 16) as u64) << 48))
    }

    // ---- operations ------------------------------------------------------

    pub(super) fn w_write(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        self.refuse()?;
        let parts = fs::components(path);
        let Some((last, parent)) = parts.split_last() else { return Err("that is a folder") };
        let (pn, pref) = self.parent_of(dev, parent)?;
        match self.walk(dev, path) {
            Ok(n) => self.rewrite(dev, pn, n, data),
            Err("not found") => self.create(dev, pn, pref, last, Some(data)),
            Err(e) => Err(e),
        }
    }

    pub(super) fn w_append(&self, dev: &mut dyn BlockDevice, path: &str, data: &[u8]) -> Result<(), &'static str> {
        self.refuse()?;
        let mut all = match self.read_file(dev, path) {
            Ok(v) => v,
            Err("not found") | Err("file not found") => Vec::new(),
            Err(e) => return Err(e),
        };
        all.extend_from_slice(data);
        self.w_write(dev, path, &all)
    }

    pub(super) fn w_mkdir(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.refuse()?;
        let parts = fs::components(path);
        let Some((last, parent)) = parts.split_last() else { return Err("the root already exists") };
        let (pn, pref) = self.parent_of(dev, parent)?;
        if self.walk(dev, path).is_ok() {
            return Err("a file or folder with that name already exists");
        }
        self.create(dev, pn, pref, last, None)
    }

    /// Rewrite the data of existing file `n` (in folder `pn`).
    fn rewrite(&self, dev: &mut dyn BlockDevice, pn: u64, n: u64, data: &[u8]) -> Result<(), &'static str> {
        let rs = self.record_size as usize;
        let mut rec = self.record_for_write(dev, n, false)?;
        let (pos, alen) = find_attr(&rec, ATTR_DATA).ok_or("NTFS: the file has no data stream")?;
        let flags = le16(&rec, pos + 12);
        if flags & 0x0001 != 0 {
            return Err("NTFS: compressed files are not written");
        }
        if flags & 0x4000 != 0 {
            return Err("NTFS: encrypted files are not written");
        }
        if flags & 0x8000 != 0 {
            return Err("NTFS: sparse files are not written");
        }
        let now = nt_now();
        let size = data.len() as u64;
        let alloc_size;
        if rec[pos + 8] == 0 {
            // resident: kept in the record while it fits, else moved to clusters
            match splice(&rec, pos, alen, &res_attr(ATTR_DATA, &[], data, false), rs) {
                Ok(r) => {
                    rec = r;
                    alloc_size = align8(data.len()) as u64;
                }
                Err(_) => {
                    let runs = self.alloc_clusters(dev, size.div_ceil(self.cluster))?;
                    let a = nonres_attr(ATTR_DATA, &runs, self.cluster, size);
                    let r = match splice(&rec, pos, alen, &a, rs) {
                        Ok(r) => r,
                        Err(e) => {
                            self.free_clusters(dev, &runs)?;
                            return Err(e);
                        }
                    };
                    self.write_runs(dev, &absolute(&runs), 0, data)?;
                    alloc_size = le64(&a, 40);
                    rec = r;
                }
            }
        } else {
            if le64(&rec, pos + 16) != 0 {
                return Err("NTFS: the data stream does not start in the base record");
            }
            let old_alloc = le64(&rec, pos + 40);
            let roff = le16(&rec, pos + 32) as usize;
            let old = decode_runs(&rec[pos + roff..pos + alen], 0);
            if old.iter().any(|r| r.1.is_none()) {
                return Err("NTFS: sparse files are not written");
            }
            let mut runs: Vec<(u64, u64)> = old.iter().map(|r| (r.1.unwrap_or(0), r.2)).collect();
            let have: u64 = runs.iter().map(|r| r.1).sum();
            let mut added = Vec::new();
            if size.div_ceil(self.cluster) > have {
                added = self.alloc_clusters(dev, size.div_ceil(self.cluster) - have)?;
                for &(l, c) in &added {
                    match runs.last_mut() {
                        Some(last) if last.0 + last.1 == l => last.1 += c,
                        _ => runs.push((l, c)),
                    }
                }
            }
            let mut a = nonres_attr(ATTR_DATA, &runs, self.cluster, size);
            let new_alloc = old_alloc.max(le64(&a, 40));
            put64(&mut a, 40, new_alloc);
            let r = match splice(&rec, pos, alen, &a, rs) {
                Ok(r) => r,
                Err(e) => {
                    self.free_clusters(dev, &added)?;
                    return Err(e);
                }
            };
            // the data first: until the record says the new size, the old one stands
            self.write_runs(dev, &absolute(&runs), 0, data)?;
            alloc_size = le64(&a, 40);
            rec = r;
        }
        // the copies of the sizes and times inside the record
        for (p, _) in all_attrs(&rec, ATTR_FILE_NAME) {
            let (voff, vlen) = value(&rec, p);
            if voff + vlen <= rec.len() {
                stamp_file_name(&mut rec[voff..voff + vlen], alloc_size, size, now);
            }
        }
        if let Some((p, _)) = find_attr(&rec, ATTR_STD_INFO) {
            let (voff, _) = value(&rec, p);
            if voff + 32 <= rec.len() {
                put64(&mut rec, voff + 8, now); // modified
                put64(&mut rec, voff + 16, now); // record changed
                put64(&mut rec, voff + 24, now); // accessed
            }
        }
        self.write_record(dev, n, &rec)?;
        self.update_index(dev, pn, n, alloc_size, size, now)
    }

    /// A new file (`data`) or folder (None) `name` in folder `pn`.
    fn create(&self, dev: &mut dyn BlockDevice, pn: u64, pref: u64, name: &str, data: Option<&[u8]>) -> Result<(), &'static str> {
        if !crate::fat::valid_name(name) {
            return Err("that is not a valid file name");
        }
        let units: Vec<u16> = name.encode_utf16().collect();
        let up = self.upcase(dev);
        let now = nt_now();
        let rs = self.record_size as usize;
        let folder = data.is_none();
        let mut std = vec![0u8; 48];
        for o in [0, 8, 16, 24] {
            put64(&mut std, o, now);
        }
        put32(&mut std, 32, 0x20); // archive
        let sd = res_attr(ATTR_SECURITY, &[], &security_descriptor(), false);
        // an empty folder index copies the parent's block geometry
        let pf = self.folder(dev, pn)?;
        let (pvoff, _) = value(&pf.rec, pf.root);
        let geometry = pf.rec[pvoff + 8..pvoff + 13].to_vec();
        drop(pf);
        let (n, seq) = self.alloc_record(dev)?;
        let mut clusters: Vec<(u64, u64)> = Vec::new();
        let undo = |me: &Self, dev: &mut dyn BlockDevice, clusters: &[(u64, u64)], e: &'static str| -> Result<(), &'static str> {
            me.free_clusters(dev, clusters)?;
            me.free_record_bit(dev, n)?;
            Err(e)
        };
        let (alloc, size, body) = match data {
            None => {
                // root header, node header, end entry
                let mut v = vec![0u8; 48];
                put32(&mut v, 0, ATTR_FILE_NAME);
                put32(&mut v, 4, 1); // collation: file names
                v[8..13].copy_from_slice(&geometry);
                put32(&mut v, 16, 16);
                put32(&mut v, 20, 32);
                put32(&mut v, 24, 32);
                put16(&mut v, 32 + 8, 16);
                put16(&mut v, 32 + 12, 2);
                (0, 0, res_attr(ATTR_INDEX_ROOT, &I30, &v, false))
            }
            Some(d) => {
                let res = res_attr(ATTR_DATA, &[], d, false);
                let need = 56 + 8 + 72 + align8(24 + 66 + units.len() * 2) + sd.len() + res.len();
                if need <= rs {
                    (align8(d.len()) as u64, d.len() as u64, res)
                } else {
                    let size = d.len() as u64;
                    clusters = match self.alloc_clusters(dev, size.div_ceil(self.cluster)) {
                        Ok(c) => c,
                        Err(e) => return undo(self, dev, &[], e),
                    };
                    if let Err(e) = self.write_runs(dev, &absolute(&clusters), 0, d) {
                        return undo(self, dev, &clusters, e);
                    }
                    let a = nonres_attr(ATTR_DATA, &clusters, self.cluster, size);
                    (le64(&a, 40), size, a)
                }
            }
        };
        let flags = if folder { 0x1000_0020 } else { 0x20 };
        let key = file_name(pref, &units, namespace_for(name), alloc, size, flags, now);
        let attrs = [res_attr(ATTR_STD_INFO, &[], &std, false), res_attr(ATTR_FILE_NAME, &[], &key, true), sd, body];
        let rec = match self.new_record(n, seq, folder, &attrs) {
            Ok(r) => r,
            Err(e) => return undo(self, dev, &clusters, e),
        };
        if let Err(e) = self.write_record(dev, n, &rec) {
            return undo(self, dev, &clusters, e);
        }
        if let Err(e) = self.index_insert(dev, pn, &units, &Self::index_entry(n, seq, &key), &up) {
            let mut r = rec;
            put16(&mut r, 22, 0);
            self.write_record(dev, n, &r)?;
            return undo(self, dev, &clusters, e);
        }
        Ok(())
    }

    /// Every cluster run of the non-resident attributes of a record.
    fn record_clusters(rec: &[u8]) -> Vec<(u64, u64)> {
        let mut out = Vec::new();
        let mut pos = le16(rec, 20) as usize;
        while pos + 16 <= rec.len() {
            let k = le32(rec, pos);
            let len = le32(rec, pos + 4) as usize;
            if k == 0xFFFF_FFFF || len < 16 || pos + len > rec.len() {
                break;
            }
            if rec[pos + 8] != 0 && len >= 64 {
                let roff = le16(rec, pos + 32) as usize;
                if roff < len {
                    out.extend(decode_runs(&rec[pos + roff..pos + len], 0).into_iter().filter_map(|r| r.1.map(|l| (l, r.2))));
                }
            }
            pos += len;
        }
        out
    }

    /// Names of a record other than DOS aliases (more than one = hard links).
    fn links(rec: &[u8]) -> usize {
        all_attrs(rec, ATTR_FILE_NAME).iter().filter(|&&(p, _)| name_ns(rec, p) != 2).count()
    }

    pub(super) fn w_delete(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<(), &'static str> {
        self.refuse()?;
        let parts = fs::components(path);
        let Some((_, parent)) = parts.split_last() else { return Err("the root cannot be deleted") };
        let (pn, _) = self.parent_of(dev, parent)?;
        let n = self.walk(dev, path)?;
        let mut rec = self.record_for_write(dev, n, true)?;
        if le16(&rec, 22) & 0x0002 != 0 {
            let f = self.folder(dev, n)?;
            let ents = node_ents(&Self::root_node(&f))?;
            if ents.len() != 1 || ents[0].flags & 1 != 0 {
                return Err("the folder is not empty");
            }
        }
        if Self::links(&rec) > 1 {
            return Err("NTFS: files with several names (hard links) are not deleted");
        }
        if self.index_remove(dev, pn, &|e: &Ent| e.rec == n)? == 0 {
            return Err("NTFS: the file is not in its folder's index");
        }
        let clusters = Self::record_clusters(&rec);
        let seq = le16(&rec, 16).wrapping_add(1);
        put16(&mut rec, 16, if seq == 0 { 1 } else { seq });
        put16(&mut rec, 22, 0);
        self.write_record(dev, n, &rec)?;
        self.free_record_bit(dev, n)?;
        self.free_clusters(dev, &clusters)
    }

    pub(super) fn w_rename(&self, dev: &mut dyn BlockDevice, from: &str, to: &str) -> Result<(), &'static str> {
        self.refuse()?;
        let fp = fs::components(from);
        let tp = fs::components(to);
        let (Some((_, fparent)), Some((tname, tparent))) = (fp.split_last(), tp.split_last()) else { return Err("the root cannot be renamed") };
        if !crate::fat::valid_name(tname) {
            return Err("that is not a valid file name");
        }
        let (opn, _) = self.parent_of(dev, fparent)?;
        let (npn, npref) = self.parent_of(dev, tparent)?;
        let n = self.walk(dev, from)?;
        let case_only = match self.walk(dev, to) {
            Ok(m) if m == n => true,
            Ok(_) => return Err("a file or folder with that name already exists"),
            Err(_) => false,
        };
        let mut rec = self.record_for_write(dev, n, true)?;
        if le16(&rec, 22) & 0x0002 != 0 {
            let lf = fp.join("/").to_lowercase();
            let lt = tp.join("/").to_lowercase();
            if lt.starts_with(&lf) && lt.as_bytes().get(lf.len()) == Some(&b'/') {
                return Err("a folder cannot move into itself");
            }
        }
        if Self::links(&rec) > 1 {
            return Err("NTFS: files with several names (hard links) are not renamed");
        }
        let up = self.upcase(dev);
        let names = all_attrs(&rec, ATTR_FILE_NAME);
        let &(main, mlen) = names.iter().find(|&&(p, _)| name_ns(&rec, p) != 2).ok_or("NTFS: the file has no name")?;
        let (voff, vlen) = value(&rec, main);
        let old = rec[voff..voff + vlen].to_vec();
        let old_name = key_name(&old);
        let units: Vec<u16> = tname.encode_utf16().collect();
        let mut key = file_name(npref, &units, namespace_for(tname), le64(&old, 40), le64(&old, 48), le32(&old, 56), nt_now());
        key[8..16].copy_from_slice(&old[8..16]); // created stays
        let ent = Self::index_entry(n, le16(&rec, 16), &key);
        // the new entry first, so a full index node refuses before anything changed
        if case_only {
            self.index_remove(dev, opn, &|e: &Ent| e.rec == n)?;
        }
        self.index_insert(dev, npn, &units, &ent, &up)?;
        // the record: the new name, no DOS alias
        rec = splice(&rec, main, mlen, &res_attr(ATTR_FILE_NAME, &[], &key, true), self.record_size as usize)?;
        while let Some(&(p, l)) = all_attrs(&rec, ATTR_FILE_NAME).iter().find(|&&(p, _)| name_ns(&rec, p) == 2) {
            rec = splice(&rec, p, l, &[], self.record_size as usize)?;
        }
        put16(&mut rec, 18, 1);
        self.write_record(dev, n, &rec)?;
        if !case_only {
            let same = opn == npn;
            self.index_remove(dev, opn, &|e: &Ent| e.rec == n && (e.ns == 2 || e.name == old_name) && !(same && e.name == units))?;
        }
        Ok(())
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
            let (voff, vlen) = value(&prec, p);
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

    /// Test hook: set or clear the dirty flag in $Volume (record 3).
    pub(crate) fn set_dirty_for_test(&self, dev: &mut dyn BlockDevice, dirty: bool) -> Result<(), &'static str> {
        let mut rec = self.record(dev, 3)?;
        let (p, _) = find_attr(&rec, ATTR_VOLUME_INFO).ok_or("NTFS: no volume information")?;
        let (voff, _) = value(&rec, p);
        let f = le16(&rec, voff + 10);
        put16(&mut rec, voff + 10, if dirty { f | 1 } else { f & !1 });
        self.write_record(dev, 3, &rec)
    }
}
