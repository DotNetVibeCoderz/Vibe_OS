//! ZIP: store, deflate (and LZMA, method 14, read); zip64 read; UTF-8 names.

use super::{bzip2, crc::crc32, deflate, dos_to_unix, inflate_into, lzma, rd16, rd32, rd64, safe_name, short, unix_to_dos, unsupported, Entry, Extracted, Input};
use alloc::string::String;
use alloc::vec::Vec;

struct Central {
    entry: Entry,
    method: u16,
    flags: u16,
    crc: u32,
    offset: u64,
}

fn method_name(m: u16) -> &'static str {
    match m {
        0 => "store",
        8 => "deflate",
        9 => "deflate64",
        12 => "bzip2",
        14 => "lzma",
        93 => "zstd",
        95 => "xz",
        98 => "ppmd",
        99 => "aes",
        _ => "?",
    }
}

fn central(d: &[u8]) -> Result<Vec<Central>, String> {
    if d.len() < 22 {
        return Err(short("zip"));
    }
    let lo = d.len().saturating_sub(22 + 65535);
    let mut eocd = None;
    let mut i = d.len() - 22;
    loop {
        if rd32(d, i) == 0x0605_4b50 {
            eocd = Some(i);
            break;
        }
        if i == lo {
            break;
        }
        i -= 1;
    }
    let e = eocd.ok_or_else(|| short("zip (tanpa direktori pusat)"))?;
    let mut count = rd16(d, e + 10) as u64;
    let mut off = rd32(d, e + 16) as u64;
    if (count == 0xFFFF || off == 0xFFFF_FFFF) && e >= 20 && rd32(d, e - 20) == 0x0706_4b50 {
        let z = rd64(d, e - 12) as usize;
        if z + 56 <= d.len() && rd32(d, z) == 0x0606_4b50 {
            count = rd64(d, z + 32);
            off = rd64(d, z + 48);
        }
    }
    let mut v = Vec::new();
    let mut p = off as usize;
    for _ in 0..count {
        if p + 46 > d.len() || rd32(d, p) != 0x0201_4b50 {
            return Err(short("zip (direktori pusat)"));
        }
        let flags = rd16(d, p + 8);
        let method = rd16(d, p + 10);
        let time = rd16(d, p + 12);
        let date = rd16(d, p + 14);
        let crc = rd32(d, p + 16);
        let mut csize = rd32(d, p + 20) as u64;
        let mut usize_ = rd32(d, p + 24) as u64;
        let nlen = rd16(d, p + 28) as usize;
        let xlen = rd16(d, p + 30) as usize;
        let clen = rd16(d, p + 32) as usize;
        let eattr = rd32(d, p + 38);
        let mut offset = rd32(d, p + 42) as u64;
        if p + 46 + nlen + xlen + clen > d.len() {
            return Err(short("zip (direktori pusat)"));
        }
        let raw = &d[p + 46..p + 46 + nlen];
        let name = if flags & 0x800 != 0 || raw.iter().all(|b| *b < 0x80) {
            String::from_utf8_lossy(raw).into_owned()
        } else {
            raw.iter().map(|&b| cp437(b)).collect()
        };
        // zip64 extra field
        let mut x = p + 46 + nlen;
        let xe = x + xlen;
        while x + 4 <= xe {
            let id = rd16(d, x);
            let sz = rd16(d, x + 2) as usize;
            if id == 1 {
                let mut q = x + 4;
                if usize_ == 0xFFFF_FFFF && q + 8 <= x + 4 + sz {
                    usize_ = rd64(d, q);
                    q += 8;
                }
                if csize == 0xFFFF_FFFF && q + 8 <= x + 4 + sz {
                    csize = rd64(d, q);
                    q += 8;
                }
                if offset == 0xFFFF_FFFF && q + 8 <= x + 4 + sz {
                    offset = rd64(d, q);
                }
            }
            x += 4 + sz;
        }
        let dir = name.ends_with('/') || name.ends_with('\\') || eattr & 0x10 != 0;
        let mut entry = Entry {
            name: safe_name(&name),
            size: usize_,
            packed: csize,
            dir,
            mtime: dos_to_unix(date, time),
            method: String::from(method_name(method)),
            supported: true,
            note: String::new(),
        };
        if flags & 1 != 0 {
            entry = unsupported(entry, "terenkripsi (kata sandi)");
        } else if !dir && !matches!(method, 0 | 8 | 12 | 14) {
            entry = unsupported(entry, "metode pemampatan belum didukung");
        }
        v.push(Central { entry, method, flags, crc, offset });
        p += 46 + nlen + xlen + clen;
    }
    Ok(v)
}

/// The IBM PC code page for names without the UTF-8 flag (the common case).
fn cp437(b: u8) -> char {
    const HI: &str = "ÇüéâäàåçêëèïîìÄÅÉæÆôöòûùÿÖÜ¢£¥₧ƒáíóúñÑªº¿⌐¬½¼¡«»░▒▓│┤╡╢╖╕╣║╗╝╜╛┐└┴┬├─┼╞╟╚╔╩╦╠═╬╧╨╤╥╙╘╒╓╫╪┘┌█▄▌▐▀αßΓπΣσµτΦΘΩδ∞φε∩≡±≥≤⌠⌡÷≈°∙·√ⁿ²■\u{a0}";
    if b < 0x80 {
        b as char
    } else {
        HI.chars().nth((b - 0x80) as usize).unwrap_or('?')
    }
}

pub fn list(d: &[u8]) -> Result<Vec<Entry>, String> {
    Ok(central(d)?.into_iter().map(|c| c.entry).collect())
}

pub fn extract(d: &[u8]) -> Result<Vec<Extracted>, String> {
    let mut out = Vec::new();
    for c in central(d)? {
        if c.entry.dir || !c.entry.supported {
            out.push(Extracted { entry: c.entry, data: Vec::new() });
            continue;
        }
        let p = c.offset as usize;
        if p + 30 > d.len() || rd32(d, p) != 0x0403_4b50 {
            return Err(short("zip (header lokal)"));
        }
        let start = p + 30 + rd16(d, p + 26) as usize + rd16(d, p + 28) as usize;
        let end = start.checked_add(c.entry.packed as usize).filter(|e| *e <= d.len()).ok_or_else(|| short("zip"))?;
        let raw = &d[start..end];
        let size = c.entry.size as usize;
        let data = match c.method {
            0 => raw.to_vec(),
            8 => {
                let mut v = Vec::with_capacity(size);
                inflate_into(raw, &mut v, size)?;
                v
            }
            12 => bzip2::decode(raw)?,
            _ => {
                // method 14: version (2), properties size (2), properties, stream
                if raw.len() < 4 {
                    return Err(short("zip (lzma)"));
                }
                let ps = rd16(raw, 2) as usize;
                if raw.len() < 4 + ps {
                    return Err(short("zip (lzma)"));
                }
                lzma::decode_lzma(&raw[4..4 + ps], &raw[4 + ps..], if c.flags & 2 != 0 { None } else { Some(size) })?
            }
        };
        if data.len() != size || crc32(&data) != c.crc {
            return Err(alloc::format!("zip: {} rusak (CRC tidak cocok)", c.entry.name));
        }
        out.push(Extracted { entry: c.entry, data });
    }
    Ok(out)
}

pub fn write(files: &[Input], level: u8) -> Vec<u8> {
    let mut out: Vec<u8> = Vec::new();
    let mut cd: Vec<u8> = Vec::new();
    let mut n = 0u16;
    for f in files {
        let mut name = f.name.replace('\\', "/");
        if f.dir && !name.ends_with('/') {
            name.push('/');
        }
        let (date, time) = unix_to_dos(f.mtime);
        let crc = if f.dir { 0 } else { crc32(&f.data) };
        let mut method = 0u16;
        let mut body: Vec<u8> = Vec::new();
        if !f.dir && level > 0 && f.data.len() > 64 {
            let c = deflate(&f.data, level);
            if c.len() < f.data.len() {
                method = 8;
                body = c;
            }
        }
        let body: &[u8] = if method == 8 { &body } else if f.dir { &[] } else { &f.data };
        let flags: u16 = if name.bytes().any(|b| b >= 0x80) { 0x800 } else { 0 };
        let off = out.len() as u32;
        let hdr = |sig: u32, central_dir: bool, buf: &mut Vec<u8>| {
            buf.extend_from_slice(&sig.to_le_bytes());
            if central_dir {
                buf.extend_from_slice(&0x031Eu16.to_le_bytes()); // made by: unix, 3.0
            }
            buf.extend_from_slice(&20u16.to_le_bytes());
            buf.extend_from_slice(&flags.to_le_bytes());
            buf.extend_from_slice(&method.to_le_bytes());
            buf.extend_from_slice(&time.to_le_bytes());
            buf.extend_from_slice(&date.to_le_bytes());
            buf.extend_from_slice(&crc.to_le_bytes());
            buf.extend_from_slice(&(body.len() as u32).to_le_bytes());
            buf.extend_from_slice(&(if f.dir { 0 } else { f.data.len() as u32 }).to_le_bytes());
            buf.extend_from_slice(&(name.len() as u16).to_le_bytes());
            buf.extend_from_slice(&0u16.to_le_bytes());
            if central_dir {
                buf.extend_from_slice(&0u16.to_le_bytes()); // comment
                buf.extend_from_slice(&0u16.to_le_bytes()); // disk
                buf.extend_from_slice(&0u16.to_le_bytes()); // internal attributes
                let ext: u32 = if f.dir { (0o40755 << 16) | 0x10 } else { 0o100644 << 16 };
                buf.extend_from_slice(&ext.to_le_bytes());
                buf.extend_from_slice(&off.to_le_bytes());
            }
            buf.extend_from_slice(name.as_bytes());
        };
        hdr(0x0403_4b50, false, &mut out);
        out.extend_from_slice(body);
        hdr(0x0201_4b50, true, &mut cd);
        n = n.wrapping_add(1);
    }
    let cd_off = out.len() as u32;
    out.extend_from_slice(&cd);
    out.extend_from_slice(&0x0605_4b50u32.to_le_bytes());
    out.extend_from_slice(&[0, 0, 0, 0]);
    out.extend_from_slice(&n.to_le_bytes());
    out.extend_from_slice(&n.to_le_bytes());
    out.extend_from_slice(&(cd.len() as u32).to_le_bytes());
    out.extend_from_slice(&cd_off.to_le_bytes());
    out.extend_from_slice(&0u16.to_le_bytes());
    out
}
