//! RAR 4 and RAR 5: list every member; extract members stored without
//! compression (method "store"). RAR's compression is proprietary and its
//! licence forbids re-creating the compressor, so compressed members are
//! listed and reported, not extracted.

use super::crc::crc32;
use super::{dos_to_unix, rd16, rd32, safe_name, short, unsupported, Entry, Extracted};
use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;

const NOTE: &str = "dimampatkan dengan metode RAR (tertutup); hanya anggota 'store' yang bisa dibuka";

pub fn read(d: &[u8], with_data: bool) -> Result<Vec<Extracted>, String> {
    if d.len() >= 8 && &d[..8] == b"Rar!\x1a\x07\x01\x00" {
        return rar5(d, with_data);
    }
    if d.len() >= 7 && &d[..7] == b"Rar!\x1a\x07\x00" {
        return rar4(d, with_data);
    }
    Err(short("rar"))
}

fn rar4(d: &[u8], with_data: bool) -> Result<Vec<Extracted>, String> {
    let mut out = Vec::new();
    let mut p = 7usize;
    while p + 7 <= d.len() {
        let kind = d[p + 2];
        let flags = rd16(d, p + 3);
        let hsize = rd16(d, p + 5) as usize;
        if hsize < 7 || p + hsize > d.len() {
            return Err(short("rar"));
        }
        let mut add = 0usize;
        if flags & 0x8000 != 0 && p + 11 <= d.len() {
            add = rd32(d, p + 7) as usize;
        }
        if kind == 0x73 && flags & 0x80 != 0 {
            return Err(String::from("rar: header terenkripsi (kata sandi)"));
        }
        if kind == 0x74 {
            let h = p + 7;
            if h + 25 > d.len() {
                return Err(short("rar"));
            }
            let mut pack = rd32(d, h) as u64;
            let mut unp = rd32(d, h + 4) as u64;
            let crc = rd32(d, h + 9);
            let ftime = rd32(d, h + 13);
            let method = d[h + 18];
            let nsize = rd16(d, h + 19) as usize;
            let mut q = h + 25;
            if flags & 0x100 != 0 && q + 8 <= d.len() {
                pack |= (rd32(d, q) as u64) << 32;
                unp |= (rd32(d, q + 4) as u64) << 32;
                q += 8;
            }
            let raw = &d[q.min(d.len())..(q + nsize).min(d.len())];
            let raw = &raw[..raw.iter().position(|b| *b == 0).unwrap_or(raw.len())];
            let name = String::from_utf8_lossy(raw).into_owned();
            let dir = flags & 0xE0 == 0xE0;
            let mut e = Entry {
                name: safe_name(&name),
                size: if dir { 0 } else { unp },
                packed: pack,
                dir,
                mtime: dos_to_unix((ftime >> 16) as u16, ftime as u16),
                method: String::from(if method == 0x30 { "store" } else { "rar" }),
                supported: true,
                note: String::new(),
            };
            let body = p + hsize;
            if flags & 0x04 != 0 {
                e = unsupported(e, "terenkripsi (kata sandi)");
            } else if flags & 0x03 != 0 {
                e = unsupported(e, "terbagi ke beberapa volume");
            } else if method != 0x30 && !dir {
                e = unsupported(e, NOTE);
            }
            let mut data = Vec::new();
            if with_data && e.supported && !dir {
                let end = body.checked_add(pack as usize).filter(|x| *x <= d.len()).ok_or_else(|| short("rar"))?;
                data = d[body..end].to_vec();
                if crc32(&data) != crc {
                    return Err(format!("rar: {} rusak (CRC tidak cocok)", e.name));
                }
            }
            out.push(Extracted { entry: e, data });
            p = body + pack as usize;
            continue;
        }
        if kind == 0x7B {
            break;
        }
        p += hsize + add;
    }
    Ok(out)
}

fn vint(d: &[u8], p: &mut usize) -> Result<u64, String> {
    let mut v = 0u64;
    for i in 0..10 {
        let b = *d.get(*p).ok_or_else(|| short("rar"))?;
        *p += 1;
        v |= ((b & 0x7F) as u64) << (7 * i);
        if b & 0x80 == 0 {
            return Ok(v);
        }
    }
    Err(short("rar"))
}

fn rar5(d: &[u8], with_data: bool) -> Result<Vec<Extracted>, String> {
    let mut out = Vec::new();
    let mut p = 8usize;
    while p + 4 < d.len() {
        let mut q = p + 4;
        let hsize = vint(d, &mut q)? as usize;
        let hstart = q;
        let hend = hstart.checked_add(hsize).filter(|x| *x <= d.len()).ok_or_else(|| short("rar"))?;
        let kind = vint(d, &mut q)?;
        let hflags = vint(d, &mut q)?;
        let extra = if hflags & 1 != 0 { vint(d, &mut q)? as usize } else { 0 };
        let data_size = if hflags & 2 != 0 { vint(d, &mut q)? } else { 0 };
        match kind {
            4 => return Err(String::from("rar: arsip terenkripsi (kata sandi)")),
            5 => break,
            2 => {
                let fflags = vint(d, &mut q)?;
                let unp = vint(d, &mut q)?;
                let _attr = vint(d, &mut q)?;
                let mut mtime = 0u64;
                if fflags & 2 != 0 && q + 4 <= d.len() {
                    mtime = rd32(d, q) as u64;
                    q += 4;
                }
                let mut crc = None;
                if fflags & 4 != 0 && q + 4 <= d.len() {
                    crc = Some(rd32(d, q));
                    q += 4;
                }
                let comp = vint(d, &mut q)?;
                let _os = vint(d, &mut q)?;
                let nlen = vint(d, &mut q)? as usize;
                let name = String::from_utf8_lossy(&d[q.min(d.len())..(q + nlen).min(d.len())]).into_owned();
                q += nlen;
                let encrypted = extra > 0 && has_crypt(d, q, hend);
                let dir = fflags & 1 != 0;
                let method = (comp >> 7) & 7;
                let mut e = Entry {
                    name: safe_name(&name),
                    size: if dir { 0 } else { unp },
                    packed: data_size,
                    dir,
                    mtime,
                    method: String::from(if method == 0 { "store" } else { "rar" }),
                    supported: true,
                    note: String::new(),
                };
                if encrypted {
                    e = unsupported(e, "terenkripsi (kata sandi)");
                } else if hflags & 0x18 != 0 {
                    e = unsupported(e, "terbagi ke beberapa volume");
                } else if method != 0 && !dir {
                    e = unsupported(e, NOTE);
                }
                let mut data = Vec::new();
                if with_data && e.supported && !dir {
                    let end = hend.checked_add(data_size as usize).filter(|x| *x <= d.len()).ok_or_else(|| short("rar"))?;
                    data = d[hend..end].to_vec();
                    if let Some(c) = crc {
                        if crc32(&data) != c {
                            return Err(format!("rar: {} rusak (CRC tidak cocok)", e.name));
                        }
                    }
                }
                out.push(Extracted { entry: e, data });
            }
            _ => {}
        }
        p = hend + data_size as usize;
    }
    Ok(out)
}

/// The extra area (records: size, type, ...) has an encryption record (type 1).
fn has_crypt(d: &[u8], mut q: usize, end: usize) -> bool {
    while q < end {
        let Ok(size) = vint(d, &mut q) else { return false };
        let at = q;
        let Ok(t) = vint(d, &mut q) else { return false };
        if t == 1 {
            return true;
        }
        q = at + size as usize;
    }
    false
}
