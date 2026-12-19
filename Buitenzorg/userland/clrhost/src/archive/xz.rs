//! xz (.xz): LZMA2 blocks, CRC32 / CRC64 checks verified (SHA-256 skipped),
//! concatenated streams. Written with one LZMA2 block and a CRC64.

use super::crc::{crc32, crc64};
use super::{lzma, lzma_enc, rd32, rd64, short};
use alloc::string::String;
use alloc::vec::Vec;

const MAGIC: [u8; 6] = [0xFD, b'7', b'z', b'X', b'Z', 0];

fn varint(d: &[u8], p: &mut usize) -> Result<u64, String> {
    let mut v = 0u64;
    for i in 0..9 {
        let b = *d.get(*p).ok_or_else(|| short("xz"))?;
        *p += 1;
        v |= ((b & 0x7F) as u64) << (7 * i);
        if b & 0x80 == 0 {
            return Ok(v);
        }
    }
    Err(short("xz"))
}

fn put_varint(out: &mut Vec<u8>, mut v: u64) {
    while v >= 0x80 {
        out.push((v as u8) | 0x80);
        v >>= 7;
    }
    out.push(v as u8);
}

pub fn decode(d: &[u8]) -> Result<Vec<u8>, String> {
    let mut out = Vec::new();
    let mut p = 0usize;
    loop {
        if p + 12 > d.len() || d[p..p + 6] != MAGIC {
            return Err(short("xz"));
        }
        let check = d[p + 7] & 0x0F;
        if crc32(&d[p + 6..p + 8]) != rd32(d, p + 8) {
            return Err(String::from("xz: header aliran rusak"));
        }
        let check_len = match check {
            0 => 0,
            1 => 4,
            4 => 8,
            10 => 32,
            c => 4 << ((c - 1) / 3),
        };
        p += 12;
        // blocks until the index (a 0 byte)
        loop {
            let hs = *d.get(p).ok_or_else(|| short("xz"))?;
            if hs == 0 {
                break;
            }
            let hlen = (hs as usize + 1) * 4;
            if p + hlen > d.len() || crc32(&d[p..p + hlen - 4]) != rd32(d, p + hlen - 4) {
                return Err(String::from("xz: header blok rusak"));
            }
            let flags = d[p + 1];
            let mut q = p + 2;
            if flags & 0x40 != 0 {
                varint(d, &mut q)?;
            }
            if flags & 0x80 != 0 {
                varint(d, &mut q)?;
            }
            let nf = (flags & 3) + 1;
            let mut lzma2 = false;
            let mut bcj = false;
            for i in 0..nf {
                let id = varint(d, &mut q)?;
                let psz = varint(d, &mut q)? as usize;
                if id == 0x21 && i + 1 == nf && psz == 1 {
                    lzma2 = true;
                } else if id == 0x04 && i + 1 < nf && psz == 0 {
                    bcj = true;
                } else {
                    return Err(String::from("xz: filter selain LZMA2 dan BCJ x86 belum didukung"));
                }
                q += psz;
            }
            if !lzma2 {
                return Err(String::from("xz: tanpa LZMA2"));
            }
            let body = p + hlen;
            let start = out.len();
            let (mut dec, used) = lzma::decode_lzma2(&d[body..], 0)?;
            if bcj {
                super::sevenz::bcj_x86_decode(&mut dec);
            }
            out.extend_from_slice(&dec);
            let mut e = body + used;
            while e % 4 != 0 {
                e += 1;
            }
            if e + check_len > d.len() {
                return Err(short("xz"));
            }
            let ok = match check {
                1 => crc32(&out[start..]) == rd32(d, e),
                4 => crc64(&out[start..]) == rd64(d, e),
                _ => true,
            };
            if !ok {
                return Err(String::from("xz: data rusak (CRC tidak cocok)"));
            }
            p = e + check_len;
        }
        // index: records, padding, CRC32 -- then the footer
        let ip = p;
        p += 1;
        let n = varint(d, &mut p)?;
        for _ in 0..n {
            varint(d, &mut p)?;
            varint(d, &mut p)?;
        }
        while (p - ip) % 4 != 0 {
            p += 1;
        }
        p += 4 + 12;
        if p > d.len() || &d[p - 2..p] != b"YZ" {
            return Err(short("xz (footer)"));
        }
        while p + 4 <= d.len() && rd32(d, p) == 0 {
            p += 4; // stream padding
        }
        if p >= d.len() {
            return Ok(out);
        }
    }
}

pub fn encode(data: &[u8], level: u8) -> Vec<u8> {
    let mut out = MAGIC.to_vec();
    out.extend_from_slice(&[0, 4]);
    let c = crc32(&[0, 4]);
    out.extend_from_slice(&c.to_le_bytes());
    let (stream, dict) = lzma_enc::encode_lzma2(data, level);
    // block header: size, flags (1 filter), LZMA2 id + props, padding, CRC32
    let mut bh = alloc::vec![0u8, 0x00, 0x21, 0x01, dict];
    while (bh.len() + 4) % 4 != 0 {
        bh.push(0);
    }
    bh[0] = ((bh.len() + 4) / 4 - 1) as u8;
    let c = crc32(&bh);
    bh.extend_from_slice(&c.to_le_bytes());
    let unpadded = bh.len() + stream.len() + 8;
    out.extend_from_slice(&bh);
    out.extend_from_slice(&stream);
    while out.len() % 4 != 0 {
        out.push(0);
    }
    out.extend_from_slice(&crc64(data).to_le_bytes());
    // index
    let mut idx = alloc::vec![0u8];
    put_varint(&mut idx, 1);
    put_varint(&mut idx, unpadded as u64);
    put_varint(&mut idx, data.len() as u64);
    while idx.len() % 4 != 0 {
        idx.push(0);
    }
    let c = crc32(&idx);
    idx.extend_from_slice(&c.to_le_bytes());
    let backward = (idx.len() / 4 - 1) as u32;
    out.extend_from_slice(&idx);
    let mut f = backward.to_le_bytes().to_vec();
    f.extend_from_slice(&[0, 4]);
    let c = crc32(&f);
    out.extend_from_slice(&c.to_le_bytes());
    out.extend_from_slice(&f);
    out.extend_from_slice(b"YZ");
    out
}
