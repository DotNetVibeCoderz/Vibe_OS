//! ISO 9660, read-only: CD / DVD images (`.iso`) and hybrid images written to
//! a USB stick.
//!
//! Volume descriptors from byte 32768 (2048-byte sectors): the primary one,
//! and a Joliet supplementary one (UCS-2 names up to 64 characters) that is
//! preferred when present. Without Joliet, Rock Ridge `NM` entries give the
//! long POSIX names; plain ISO names lose their `;1` version and a trailing
//! dot. Directory records never cross a 2048-byte sector.

use alloc::{string::String, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::DirEntry;
use crate::fs::{self, le32, FileSystem};

const SECTOR: u64 = 2048;

pub struct Iso {
    start: u64,
    root: (u32, u32), // extent, length
    joliet: bool,
    label: String,
    kind: &'static str,
}

struct Rec {
    name: String,
    extent: u32,
    size: u32,
    dir: bool,
    date: (u16, u16),
}

impl Iso {
    pub fn open(dev: &mut dyn BlockDevice, start_lba: u64) -> Result<Self, &'static str> {
        let start = start_lba * SECTOR_SIZE as u64;
        let mut primary = None;
        let mut joliet = None;
        for i in 16..48u64 {
            let d = fs::read_bytes(dev, start + i * SECTOR, 2048)?;
            if &d[1..6] != b"CD001" {
                return Err("not ISO 9660");
            }
            match d[0] {
                1 if primary.is_none() => primary = Some(d),
                2 if &d[88..90] == b"%/" && matches!(d[90], b'@' | b'C' | b'E') => joliet = Some(d),
                255 => break,
                _ => {}
            }
        }
        let p = primary.ok_or("ISO 9660: no primary volume descriptor")?;
        if fs::le16(&p, 128) != 2048 {
            return Err("ISO 9660: logical blocks other than 2048 bytes");
        }
        let (d, is_j) = match &joliet {
            Some(j) => (j, true),
            None => (&p, false),
        };
        let root = (le32(d, 156 + 2), le32(d, 156 + 10));
        let label = if is_j {
            let units: Vec<u16> = d[40..72].chunks_exact(2).map(|c| u16::from_be_bytes([c[0], c[1]])).collect();
            fs::utf16(&units).trim_end().into()
        } else {
            String::from_utf8_lossy(&d[40..72]).trim_end().into()
        };
        Ok(Iso { start, root, joliet: is_j, label, kind: if is_j { "ISO 9660 (Joliet)" } else { "ISO 9660" } })
    }

    fn records(&self, dev: &mut dyn BlockDevice, extent: u32, len: u32) -> Result<Vec<Rec>, &'static str> {
        if len > 16 * 1024 * 1024 {
            return Err("ISO 9660: folder too large");
        }
        let data = fs::read_bytes(dev, self.start + extent as u64 * SECTOR, len as usize)?;
        let mut out = Vec::new();
        let mut pos = 0usize;
        while pos < data.len() {
            let l = data[pos] as usize;
            if l == 0 {
                // records do not cross sectors: on to the next one
                pos = (pos / SECTOR as usize + 1) * SECTOR as usize;
                continue;
            }
            if l < 34 || pos + l > data.len() {
                break;
            }
            let r = &data[pos..pos + l];
            let name_len = r[32] as usize;
            if 33 + name_len > l {
                break;
            }
            let raw = &r[33..33 + name_len];
            pos += l;
            if name_len == 1 && (raw[0] == 0 || raw[0] == 1) {
                continue; // . and ..
            }
            let dir = r[25] & 2 != 0;
            let mut name = if self.joliet {
                let units: Vec<u16> = raw.chunks_exact(2).map(|c| u16::from_be_bytes([c[0], c[1]])).collect();
                fs::utf16(&units)
            } else {
                // Rock Ridge NM in the system use area, else the ISO name
                let su_start = 33 + name_len + if name_len % 2 == 0 { 1 } else { 0 };
                Self::rock_ridge_name(&r[su_start.min(l)..]).unwrap_or_else(|| String::from_utf8_lossy(raw).into_owned())
            };
            if let Some(i) = name.rfind(';') {
                name.truncate(i);
            }
            if !dir && name.ends_with('.') {
                name.pop();
            }
            let (y, mo, d, h, mi, s) = (r[18] as i64 + 1900, r[19] as i64, r[20] as i64, r[21] as i64, r[22] as i64, r[23] as i64);
            let date = (((y - 1980).clamp(0, 127) as u16) << 9 | (mo as u16) << 5 | d as u16, (h as u16) << 11 | (mi as u16) << 5 | (s as u16) / 2);
            out.push(Rec { name, extent: le32(r, 2), size: le32(r, 10), dir, date });
        }
        Ok(out)
    }

    fn rock_ridge_name(su: &[u8]) -> Option<String> {
        let mut pos = 0;
        let mut name = String::new();
        while pos + 4 <= su.len() {
            let len = su[pos + 2] as usize;
            if len < 4 || pos + len > su.len() {
                break;
            }
            if &su[pos..pos + 2] == b"NM" && len >= 5 {
                name.push_str(&String::from_utf8_lossy(&su[pos + 5..pos + len]));
            }
            pos += len;
        }
        if name.is_empty() { None } else { Some(name) }
    }

    fn walk(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Option<Rec>, &'static str> {
        let (mut extent, mut len) = self.root;
        let parts = fs::components(path);
        let mut found = None;
        for (i, c) in parts.iter().enumerate() {
            let recs = self.records(dev, extent, len)?;
            let r = recs.into_iter().find(|r| fs::same_name(&r.name, c)).ok_or("not found")?;
            if i + 1 < parts.len() && !r.dir {
                return Err("not a folder");
            }
            extent = r.extent;
            len = r.size;
            found = Some(r);
        }
        Ok(found)
    }
}

impl FileSystem for Iso {
    fn kind_name(&self) -> &'static str {
        self.kind
    }
    fn label(&self) -> Option<String> {
        Some(self.label.clone()).filter(|l| !l.is_empty())
    }

    fn list(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<Vec<DirEntry>, &'static str> {
        let (extent, len) = match self.walk(dev, path)? {
            None => self.root,
            Some(r) if r.dir => (r.extent, r.size),
            Some(_) => return Err("not a folder"),
        };
        Ok(self
            .records(dev, extent, len)?
            .into_iter()
            .map(|r| DirEntry { name: r.name, is_dir: r.dir, size: if r.dir { 0 } else { r.size as u64 }, cluster: 0, date: r.date.0, time: r.date.1 })
            .collect())
    }

    fn stat(&self, dev: &mut dyn BlockDevice, path: &str) -> Result<DirEntry, &'static str> {
        match self.walk(dev, path)? {
            None => Ok(fs::root_entry()),
            Some(r) => Ok(DirEntry { name: r.name, is_dir: r.dir, size: if r.dir { 0 } else { r.size as u64 }, cluster: 0, date: r.date.0, time: r.date.1 }),
        }
    }

    fn read_range(&self, dev: &mut dyn BlockDevice, path: &str, offset: u64, len: usize) -> Result<Vec<u8>, &'static str> {
        let r = self.walk(dev, path).map_err(|_| "file not found")?.ok_or("that is a folder")?;
        if r.dir {
            return Err("that is a folder");
        }
        let size = r.size as u64;
        if offset >= size {
            return Ok(Vec::new());
        }
        let n = (len as u64).min(size - offset);
        fs::read_bytes(dev, self.start + r.extent as u64 * SECTOR + offset, n as usize)
    }
}
