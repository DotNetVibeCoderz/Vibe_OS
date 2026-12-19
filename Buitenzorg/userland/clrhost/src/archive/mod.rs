//! Archives and compression: zip, tar, gzip, tar.gz, xz, tar.xz, 7z and cab
//! (create + extract), RAR (list + extract stored members only: RAR's
//! compression is proprietary). Pure Rust on `alloc` + miniz_oxide, no
//! `crate::` references, so the same code runs in clrhost (Terminal, C#,
//! scripts) and in a host test crate (`#[path]`).
//!
//! Everything works in memory: `list` / `extract` take the archive's bytes,
//! `create` takes the files' bytes and returns the archive's.

pub mod crc;
pub mod lzma;
pub mod lzma_enc;
pub mod bzip2;
mod lzx;
mod zip;
mod tar;
mod gz;
mod xz;
mod sevenz;
mod cab;
mod rar;

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Format {
    Zip,
    Tar,
    TarGz,
    Gz,
    TarXz,
    Xz,
    TarBz2,
    Bz2,
    SevenZ,
    Cab,
    Rar,
}

impl Format {
    pub fn name(self) -> &'static str {
        match self {
            Format::Zip => "zip",
            Format::Tar => "tar",
            Format::TarGz => "tar.gz",
            Format::Gz => "gzip",
            Format::TarXz => "tar.xz",
            Format::Xz => "xz",
            Format::TarBz2 => "tar.bz2",
            Format::Bz2 => "bzip2",
            Format::SevenZ => "7z",
            Format::Cab => "cab",
            Format::Rar => "rar",
        }
    }

    /// Single-file compressors (one member, named after the archive).
    pub fn single(self) -> bool {
        matches!(self, Format::Gz | Format::Xz | Format::Bz2)
    }

    /// The format a new archive gets from its file name.
    pub fn from_name(name: &str) -> Option<Format> {
        let n = name.to_ascii_lowercase();
        Some(if n.ends_with(".tar.gz") || n.ends_with(".tgz") {
            Format::TarGz
        } else if n.ends_with(".tar.xz") || n.ends_with(".txz") {
            Format::TarXz
        } else if n.ends_with(".tar.bz2") || n.ends_with(".tbz2") || n.ends_with(".tbz") {
            Format::TarBz2
        } else if n.ends_with(".bz2") {
            Format::Bz2
        } else if n.ends_with(".zip") {
            Format::Zip
        } else if n.ends_with(".tar") {
            Format::Tar
        } else if n.ends_with(".gz") {
            Format::Gz
        } else if n.ends_with(".xz") {
            Format::Xz
        } else if n.ends_with(".7z") {
            Format::SevenZ
        } else if n.ends_with(".cab") {
            Format::Cab
        } else if n.ends_with(".rar") {
            Format::Rar
        } else {
            return None;
        })
    }

    pub fn parse(s: &str) -> Option<Format> {
        let s = s.trim_start_matches('.').to_ascii_lowercase();
        Some(match s.as_str() {
            "zip" => Format::Zip,
            "tar" => Format::Tar,
            "tar.gz" | "tgz" | "targz" => Format::TarGz,
            "gz" | "gzip" => Format::Gz,
            "tar.xz" | "txz" | "tarxz" => Format::TarXz,
            "xz" => Format::Xz,
            "tar.bz2" | "tbz2" | "tbz" | "tarbz2" => Format::TarBz2,
            "bz2" | "bzip2" => Format::Bz2,
            "7z" | "7zip" => Format::SevenZ,
            "cab" => Format::Cab,
            "rar" => Format::Rar,
            _ => return None,
        })
    }
}

/// One member of an archive.
#[derive(Clone, Debug, Default)]
pub struct Entry {
    /// Path inside the archive, '/' separated, made safe (see `safe_name`).
    pub name: String,
    pub size: u64,
    /// Compressed size, when the format stores it per member (else 0).
    pub packed: u64,
    pub dir: bool,
    /// Seconds since 1970 (UTC), 0 = unknown.
    pub mtime: u64,
    /// "store", "deflate", "lzma", ...
    pub method: String,
    /// False: listed, but its contents cannot be extracted (encrypted,
    /// RAR compression, an unknown method). `note` says why.
    pub supported: bool,
    pub note: String,
}

/// A file or folder to put into an archive.
pub struct Input {
    /// Path inside the archive, '/' separated.
    pub name: String,
    pub data: Vec<u8>,
    pub dir: bool,
    pub mtime: u64,
}

/// What `extract` returns for each member: the entry and its bytes (empty
/// for folders and for members that are not `supported`).
pub struct Extracted {
    pub entry: Entry,
    pub data: Vec<u8>,
}

/// Which format `data` is in, by its first bytes.
pub fn detect(data: &[u8]) -> Option<Format> {
    if data.len() >= 4 && &data[..2] == b"PK" && matches!((data[2], data[3]), (3, 4) | (5, 6) | (7, 8)) {
        return Some(Format::Zip);
    }
    if data.len() >= 6 && data[..6] == [b'7', b'z', 0xBC, 0xAF, 0x27, 0x1C] {
        return Some(Format::SevenZ);
    }
    if data.len() >= 4 && &data[..4] == b"MSCF" {
        return Some(Format::Cab);
    }
    if data.len() >= 7 && &data[..7] == b"Rar!\x1a\x07\x00" || data.len() >= 8 && &data[..8] == b"Rar!\x1a\x07\x01\x00" {
        return Some(Format::Rar);
    }
    if data.len() >= 3 && data[0] == 0x1F && data[1] == 0x8B && data[2] == 8 {
        return Some(match gz::decode(data) {
            Ok((inner, _)) if tar::looks_like(&inner) => Format::TarGz,
            _ => Format::Gz,
        });
    }
    if data.len() >= 6 && data[..6] == [0xFD, b'7', b'z', b'X', b'Z', 0] {
        return Some(match xz::decode(data) {
            Ok(inner) if tar::looks_like(&inner) => Format::TarXz,
            _ => Format::Xz,
        });
    }
    if data.len() >= 10 && &data[..3] == b"BZh" && (b'1'..=b'9').contains(&data[3]) && (data[4..10] == [0x31, 0x41, 0x59, 0x26, 0x53, 0x59] || data[4..10] == [0x17, 0x72, 0x45, 0x38, 0x50, 0x90]) {
        return Some(match bzip2::decode(data) {
            Ok(inner) if tar::looks_like(&inner) => Format::TarBz2,
            _ => Format::Bz2,
        });
    }
    if tar::looks_like(data) {
        return Some(Format::Tar);
    }
    None
}

fn need(f: Option<Format>) -> Result<Format, String> {
    f.ok_or_else(|| String::from("bukan arsip yang dikenal (zip, tar, tar.gz, gz, tar.xz, xz, tar.bz2, bz2, 7z, cab, rar)"))
}

/// The members of an archive. Single-file formats report one member whose
/// name is `single_name` (or the name stored in the gzip header).
pub fn list(data: &[u8], single_name: &str) -> Result<(Format, Vec<Entry>), String> {
    let f = need(detect(data))?;
    let v = match f {
        Format::Zip => zip::list(data)?,
        Format::Tar => tar::read(data, false)?.into_iter().map(|x| x.entry).collect(),
        Format::TarGz => tar::read(&gz::decode(data)?.0, false)?.into_iter().map(|x| x.entry).collect(),
        Format::TarXz => tar::read(&xz::decode(data)?, false)?.into_iter().map(|x| x.entry).collect(),
        Format::TarBz2 => tar::read(&bzip2::decode(data)?, false)?.into_iter().map(|x| x.entry).collect(),
        Format::SevenZ => sevenz::read(data, false)?.into_iter().map(|x| x.entry).collect(),
        Format::Cab => cab::read(data, false)?.into_iter().map(|x| x.entry).collect(),
        Format::Rar => rar::read(data, false)?.into_iter().map(|x| x.entry).collect(),
        Format::Gz | Format::Xz | Format::Bz2 => single(f, data, single_name, false)?.into_iter().map(|x| x.entry).collect(),
    };
    Ok((f, v))
}

/// Every member with its bytes (checksums verified where the format has them).
pub fn extract(data: &[u8], single_name: &str) -> Result<(Format, Vec<Extracted>), String> {
    let f = need(detect(data))?;
    let v = match f {
        Format::Zip => zip::extract(data)?,
        Format::Tar => tar::read(data, true)?,
        Format::TarGz => tar::read(&gz::decode(data)?.0, true)?,
        Format::TarXz => tar::read(&xz::decode(data)?, true)?,
        Format::TarBz2 => tar::read(&bzip2::decode(data)?, true)?,
        Format::SevenZ => sevenz::read(data, true)?,
        Format::Cab => cab::read(data, true)?,
        Format::Rar => rar::read(data, true)?,
        Format::Gz | Format::Xz | Format::Bz2 => single(f, data, single_name, true)?,
    };
    Ok((f, v))
}

fn single(f: Format, data: &[u8], name: &str, with_data: bool) -> Result<Vec<Extracted>, String> {
    let (out, stored, mtime) = if f == Format::Gz {
        let (o, h) = gz::decode(data)?;
        (o, h.name, h.mtime)
    } else if f == Format::Xz {
        (xz::decode(data)?, None, 0)
    } else {
        (bzip2::decode(data)?, None, 0)
    };
    let mut nm = stored.map(|s| safe_name(&s)).filter(|s| !s.is_empty()).unwrap_or_else(|| String::from(name));
    if nm.contains('/') {
        nm = String::from(nm.rsplit('/').next().unwrap_or(""));
    }
    let entry = Entry {
        name: nm,
        size: out.len() as u64,
        packed: data.len() as u64,
        dir: false,
        mtime,
        method: String::from(match f {
            Format::Gz => "deflate",
            Format::Xz => "lzma2",
            _ => "bzip2",
        }),
        supported: true,
        note: String::new(),
    };
    Ok(alloc::vec![Extracted { entry, data: if with_data { out } else { Vec::new() } }])
}

/// Build an archive. `level` 0..9 (0 = store where the format allows).
pub fn create(f: Format, files: &[Input], level: u8) -> Result<Vec<u8>, String> {
    let level = level.min(9);
    match f {
        Format::Zip => Ok(zip::write(files, level)),
        Format::Tar => Ok(tar::write(files)),
        Format::TarGz => Ok(gz::encode(&tar::write(files), level, None, 0)),
        Format::TarXz => Ok(xz::encode(&tar::write(files), level)),
        Format::SevenZ => Ok(sevenz::write(files, level)),
        Format::Cab => cab::write(files, level),
        Format::Gz | Format::Xz => {
            let real: Vec<&Input> = files.iter().filter(|i| !i.dir).collect();
            if real.len() != 1 {
                return Err(format!("{} memampatkan tepat satu berkas (untuk folder pakai .tar.{})", f.name(), if f == Format::Gz { "gz" } else { "xz" }));
            }
            let i = real[0];
            Ok(if f == Format::Gz {
                let base = i.name.rsplit('/').next().unwrap_or("");
                gz::encode(&i.data, level, Some(base), i.mtime)
            } else {
                xz::encode(&i.data, level)
            })
        }
        Format::TarBz2 | Format::Bz2 => Err(String::from("bzip2 hanya bisa dibuka (pemampatnya belum ada). Pakai .tar.gz, .tar.xz atau .7z")),
        Format::Rar => Err(String::from("RAR tidak bisa dibuat: formatnya tertutup (lisensi RAR melarang membuat pemampatnya). Pakai .zip atau .7z")),
    }
}

/// gzip / xz of a byte buffer (the in-memory API).
pub fn compress(f: Format, data: &[u8], level: u8) -> Result<Vec<u8>, String> {
    match f {
        Format::Gz => Ok(gz::encode(data, level.min(9), None, 0)),
        Format::Xz => Ok(xz::encode(data, level.min(9))),
        _ => Err(String::from("pemampatan data mentah hanya gzip atau xz")),
    }
}

/// gzip or xz bytes -> the original.
pub fn decompress(data: &[u8]) -> Result<Vec<u8>, String> {
    if data.len() >= 2 && data[0] == 0x1F && data[1] == 0x8B {
        return Ok(gz::decode(data)?.0);
    }
    if data.len() >= 6 && data[..6] == [0xFD, b'7', b'z', b'X', b'Z', 0] {
        return xz::decode(data);
    }
    if data.len() >= 4 && &data[..3] == b"BZh" {
        return bzip2::decode(data);
    }
    Err(String::from("bukan data gzip, xz atau bzip2"))
}

/// A member's path made safe to extract: '\' -> '/', no leading '/' or
/// drive letter, no '.' / '..' / empty parts. Empty = refuse.
pub fn safe_name(raw: &str) -> String {
    let s = raw.replace('\\', "/");
    let mut parts: Vec<&str> = Vec::new();
    for (i, p) in s.split('/').enumerate() {
        if p.is_empty() || p == "." || p == ".." {
            continue;
        }
        if i == 0 && p.len() == 2 && p.ends_with(':') {
            continue;
        }
        parts.push(p);
    }
    parts.join("/")
}

pub(crate) fn rd16(d: &[u8], o: usize) -> u16 {
    u16::from_le_bytes([d[o], d[o + 1]])
}
pub(crate) fn rd32(d: &[u8], o: usize) -> u32 {
    u32::from_le_bytes([d[o], d[o + 1], d[o + 2], d[o + 3]])
}
pub(crate) fn rd64(d: &[u8], o: usize) -> u64 {
    rd32(d, o) as u64 | (rd32(d, o + 4) as u64) << 32
}

pub(crate) fn short(what: &str) -> String {
    format!("{}: arsip terpotong atau rusak", what)
}

/// Raw deflate -> (output, input consumed). `out` may already hold earlier
/// output that back-references reach (CAB's MSZIP blocks).
pub(crate) fn inflate_into(data: &[u8], out: &mut Vec<u8>, expect: usize) -> Result<usize, String> {
    use miniz_oxide::inflate::core::{decompress, inflate_flags, DecompressorOxide};
    use miniz_oxide::inflate::TINFLStatus;
    let mut r = DecompressorOxide::new();
    let mut pos = out.len();
    let mut used = 0usize;
    out.resize(pos + expect.max(1024), 0);
    loop {
        let flags = inflate_flags::TINFL_FLAG_USING_NON_WRAPPING_OUTPUT_BUF;
        let (st, inb, outb) = decompress(&mut r, &data[used..], out, pos, flags);
        used += inb;
        pos += outb;
        match st {
            TINFLStatus::Done => {
                out.truncate(pos);
                return Ok(used);
            }
            TINFLStatus::HasMoreOutput => {
                let n = out.len();
                out.resize(n * 2, 0);
            }
            TINFLStatus::NeedsMoreInput => return Err(String::from("deflate terpotong")),
            _ => return Err(String::from("deflate rusak")),
        }
    }
}

pub(crate) fn deflate(data: &[u8], level: u8) -> Vec<u8> {
    miniz_oxide::deflate::compress_to_vec(data, level.clamp(1, 9))
}

/// Unix seconds <-> DOS date/time (zip, cab), UTC.
pub(crate) fn dos_to_unix(date: u16, time: u16) -> u64 {
    let y = 1980 + (date >> 9) as i64;
    let mo = ((date >> 5) & 15).clamp(1, 12) as i64;
    let d = (date & 31).max(1) as i64;
    let days = days_from_civil(y, mo, d);
    let secs = (time >> 11) as i64 * 3600 + ((time >> 5) & 63) as i64 * 60 + (time & 31) as i64 * 2;
    (days * 86400 + secs).max(0) as u64
}

pub(crate) fn unix_to_dos(t: u64) -> (u16, u16) {
    let t = t.max(315_532_800); // 1980-01-01
    let days = (t / 86400) as i64;
    let s = t % 86400;
    let (y, m, d) = civil_from_days(days);
    let date = (((y - 1980).clamp(0, 127) as u16) << 9) | ((m as u16) << 5) | d as u16;
    let time = (((s / 3600) as u16) << 11) | ((((s / 60) % 60) as u16) << 5) | (((s % 60) / 2) as u16);
    (date, time)
}

fn days_from_civil(y: i64, m: i64, d: i64) -> i64 {
    let y = if m <= 2 { y - 1 } else { y };
    let era = if y >= 0 { y } else { y - 399 } / 400;
    let yoe = y - era * 400;
    let doy = (153 * (if m > 2 { m - 3 } else { m + 9 }) + 2) / 5 + d - 1;
    let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    era * 146_097 + doe - 719_468
}

fn civil_from_days(z: i64) -> (i64, i64, i64) {
    let z = z + 719_468;
    let era = if z >= 0 { z } else { z - 146_096 } / 146_097;
    let doe = z - era * 146_097;
    let yoe = (doe - doe / 1460 + doe / 36_524 - doe / 146_096) / 365;
    let y = yoe + era * 400;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let m = if mp < 10 { mp + 3 } else { mp - 9 };
    (if m <= 2 { y + 1 } else { y }, m, d)
}

/// Windows FILETIME (100 ns since 1601) <-> unix seconds (7z).
pub(crate) fn filetime_to_unix(ft: u64) -> u64 {
    (ft / 10_000_000).saturating_sub(11_644_473_600)
}
pub(crate) fn unix_to_filetime(t: u64) -> u64 {
    (t + 11_644_473_600) * 10_000_000
}

pub(crate) fn unsupported(mut e: Entry, why: &str) -> Entry {
    e.supported = false;
    e.note = why.to_string();
    e
}
