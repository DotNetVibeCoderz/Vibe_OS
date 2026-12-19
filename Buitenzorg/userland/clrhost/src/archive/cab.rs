//! Microsoft Cabinet: read store, MSZIP and LZX (Quantum is reported, not
//! decoded); write one MSZIP folder. Spanned cabinets are not supported.

use super::{deflate, dos_to_unix, inflate_into, rd16, rd32, safe_name, short, unix_to_dos, unsupported, Entry, Extracted, Input};
use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;

struct Fold {
    start: usize,
    blocks: usize,
    kind: u16,
}

fn skip_cstr(d: &[u8], p: &mut usize) {
    while *p < d.len() && d[*p] != 0 {
        *p += 1;
    }
    *p += 1;
}

pub fn read(d: &[u8], with_data: bool) -> Result<Vec<Extracted>, String> {
    if d.len() < 36 || &d[..4] != b"MSCF" {
        return Err(short("cab"));
    }
    let files_off = rd32(d, 16) as usize;
    let nfold = rd16(d, 26) as usize;
    let nfile = rd16(d, 28) as usize;
    let flags = rd16(d, 30);
    let mut p = 36usize;
    let (mut res_fold, mut res_data) = (0usize, 0usize);
    if flags & 4 != 0 {
        if p + 4 > d.len() {
            return Err(short("cab"));
        }
        let res_hdr = rd16(d, p) as usize;
        res_fold = d[p + 2] as usize;
        res_data = d[p + 3] as usize;
        p += 4 + res_hdr;
    }
    // previous / next cabinet: name + disk name each
    for bit in [1u16, 2] {
        if flags & bit != 0 {
            skip_cstr(d, &mut p);
            skip_cstr(d, &mut p);
        }
    }
    let mut folds = Vec::new();
    for _ in 0..nfold {
        if p + 8 > d.len() {
            return Err(short("cab"));
        }
        folds.push(Fold { start: rd32(d, p) as usize, blocks: rd16(d, p + 4) as usize, kind: rd16(d, p + 6) });
        p += 8 + res_fold;
    }
    let mut decoded: Vec<Option<Result<Vec<u8>, String>>> = (0..nfold).map(|_| None).collect();
    let mut out = Vec::new();
    let mut p = files_off;
    for _ in 0..nfile {
        if p + 16 > d.len() {
            return Err(short("cab"));
        }
        let size = rd32(d, p) as usize;
        let off = rd32(d, p + 4) as usize;
        let fi = rd16(d, p + 8) as usize;
        let date = rd16(d, p + 10);
        let time = rd16(d, p + 12);
        let attr = rd16(d, p + 14);
        let ns = p + 16;
        let mut ne = ns;
        while ne < d.len() && d[ne] != 0 {
            ne += 1;
        }
        let raw = &d[ns..ne.min(d.len())];
        let name = if attr & 0x80 != 0 || raw.iter().all(|b| *b < 0x80) {
            String::from_utf8_lossy(raw).into_owned()
        } else {
            raw.iter().map(|&b| b as char).collect()
        };
        p = ne + 1;
        let mut e = Entry { name: safe_name(&name), size: size as u64, mtime: dos_to_unix(date, time), supported: true, ..Default::default() };
        if fi >= 0xFFFD || fi >= folds.len() {
            e = unsupported(e, "berlanjut di kabinet lain");
            out.push(Extracted { entry: e, data: Vec::new() });
            continue;
        }
        let f = &folds[fi];
        e.method = String::from(match f.kind & 0x0F {
            0 => "store",
            1 => "mszip",
            2 => "quantum",
            3 => "lzx",
            _ => "?",
        });
        if f.kind & 0x0F == 2 || f.kind & 0x0F > 3 {
            e = unsupported(e, "Quantum belum didukung (hanya store, MSZIP dan LZX)");
        }
        let mut data = Vec::new();
        if with_data && e.supported {
            if decoded[fi].is_none() {
                decoded[fi] = Some(folder(d, f, res_data));
            }
            match decoded[fi].as_ref().unwrap() {
                Ok(all) => {
                    let end = off.checked_add(size).filter(|x| *x <= all.len()).ok_or_else(|| short("cab"))?;
                    data = all[off..end].to_vec();
                }
                Err(err) => return Err(err.clone()),
            }
        }
        out.push(Extracted { entry: e, data });
    }
    Ok(out)
}

fn folder(d: &[u8], f: &Fold, res_data: usize) -> Result<Vec<u8>, String> {
    if f.kind & 0x0F == 3 {
        // LZX: one bit stream across the blocks
        let mut joined = Vec::new();
        let mut total = 0usize;
        let mut p = f.start;
        for _ in 0..f.blocks {
            if p + 8 + res_data > d.len() {
                return Err(short("cab (CFDATA)"));
            }
            let cb = rd16(d, p + 4) as usize;
            total += rd16(d, p + 6) as usize;
            let body = p + 8 + res_data;
            if body + cb > d.len() {
                return Err(short("cab (CFDATA)"));
            }
            joined.extend_from_slice(&d[body..body + cb]);
            p = body + cb;
        }
        return super::lzx::decode(&joined, ((f.kind >> 8) & 0x1F) as u32, total);
    }
    let mut out = Vec::new();
    let mut p = f.start;
    for _ in 0..f.blocks {
        if p + 8 + res_data > d.len() {
            return Err(short("cab (CFDATA)"));
        }
        let cb = rd16(d, p + 4) as usize;
        let ub = rd16(d, p + 6) as usize;
        let body = p + 8 + res_data;
        if body + cb > d.len() {
            return Err(short("cab (CFDATA)"));
        }
        let blk = &d[body..body + cb];
        let before = out.len();
        if f.kind & 0x0F == 0 {
            out.extend_from_slice(blk);
        } else {
            if blk.len() < 2 || &blk[..2] != b"CK" {
                return Err(String::from("cab: blok MSZIP rusak"));
            }
            // a block may refer back into the previous ones (same window)
            inflate_into(&blk[2..], &mut out, ub)?;
        }
        if out.len() - before != ub {
            return Err(format!("cab: blok berukuran {} bukan {}", out.len() - before, ub));
        }
        p = body + cb;
    }
    Ok(out)
}

pub fn write(files: &[Input], level: u8) -> Result<Vec<u8>, String> {
    let real: Vec<&Input> = files.iter().filter(|f| !f.dir).collect();
    if real.len() > 0xFFFF {
        return Err(String::from("cab: lebih dari 65535 berkas"));
    }
    let mut all: Vec<u8> = Vec::new();
    let mut entries: Vec<u8> = Vec::new();
    for f in &real {
        if all.len() + f.data.len() > 0x7FFF_8000 {
            return Err(String::from("cab: isi melebihi 2 GiB"));
        }
        let (date, time) = unix_to_dos(f.mtime);
        let name = f.name.replace('/', "\\");
        let utf = name.bytes().any(|b| b >= 0x80);
        entries.extend_from_slice(&(f.data.len() as u32).to_le_bytes());
        entries.extend_from_slice(&(all.len() as u32).to_le_bytes());
        entries.extend_from_slice(&0u16.to_le_bytes());
        entries.extend_from_slice(&date.to_le_bytes());
        entries.extend_from_slice(&time.to_le_bytes());
        entries.extend_from_slice(&(0x20u16 | if utf { 0x80 } else { 0 }).to_le_bytes());
        entries.extend_from_slice(name.as_bytes());
        entries.push(0);
        all.extend_from_slice(&f.data);
    }
    let mszip = level > 0;
    let mut blocks: Vec<u8> = Vec::new();
    let mut nblocks = 0u16;
    for chunk in all.chunks(32768) {
        let body = if mszip {
            let mut b = b"CK".to_vec();
            b.extend_from_slice(&deflate(chunk, level));
            b
        } else {
            chunk.to_vec()
        };
        blocks.extend_from_slice(&0u32.to_le_bytes()); // checksum 0 = none
        blocks.extend_from_slice(&(body.len() as u16).to_le_bytes());
        blocks.extend_from_slice(&(chunk.len() as u16).to_le_bytes());
        blocks.extend_from_slice(&body);
        nblocks += 1;
    }
    let files_off = 36 + 8;
    let data_off = files_off + entries.len();
    let total = data_off + blocks.len();
    let mut out = b"MSCF".to_vec();
    out.extend_from_slice(&0u32.to_le_bytes());
    out.extend_from_slice(&(total as u32).to_le_bytes());
    out.extend_from_slice(&0u32.to_le_bytes());
    out.extend_from_slice(&(files_off as u32).to_le_bytes());
    out.extend_from_slice(&0u32.to_le_bytes());
    out.extend_from_slice(&[3, 1]);
    out.extend_from_slice(&1u16.to_le_bytes());
    out.extend_from_slice(&(real.len() as u16).to_le_bytes());
    out.extend_from_slice(&0u16.to_le_bytes());
    out.extend_from_slice(&0x425Au16.to_le_bytes()); // set id
    out.extend_from_slice(&0u16.to_le_bytes());
    out.extend_from_slice(&(data_off as u32).to_le_bytes());
    out.extend_from_slice(&nblocks.to_le_bytes());
    out.extend_from_slice(&(if mszip { 1u16 } else { 0 }).to_le_bytes());
    out.extend_from_slice(&entries);
    out.extend_from_slice(&blocks);
    Ok(out)
}
