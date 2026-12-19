//! gzip (RFC 1952): every member of a multi-member file, CRC + size checked.

use super::{crc::crc32, deflate, inflate_into, rd16, rd32, short};
use alloc::string::String;
use alloc::vec::Vec;

pub struct Header {
    pub name: Option<String>,
    pub mtime: u64,
}

pub fn decode(d: &[u8]) -> Result<(Vec<u8>, Header), String> {
    let mut out = Vec::new();
    let mut p = 0usize;
    let mut first: Option<Header> = None;
    while p + 18 <= d.len() && d[p] == 0x1F && d[p + 1] == 0x8B {
        if d[p + 2] != 8 {
            return Err(String::from("gzip: metode bukan deflate"));
        }
        let flg = d[p + 3];
        let mtime = rd32(d, p + 4) as u64;
        let mut q = p + 10;
        if flg & 4 != 0 {
            if q + 2 > d.len() {
                return Err(short("gzip"));
            }
            q += 2 + rd16(d, q) as usize;
        }
        let mut name = None;
        if flg & 8 != 0 {
            let s = q;
            while q < d.len() && d[q] != 0 {
                q += 1;
            }
            name = Some(d[s..q.min(d.len())].iter().map(|&b| b as char).collect::<String>());
            q += 1;
        }
        if flg & 16 != 0 {
            while q < d.len() && d[q] != 0 {
                q += 1;
            }
            q += 1;
        }
        if flg & 2 != 0 {
            q += 2;
        }
        if q > d.len() {
            return Err(short("gzip"));
        }
        let start = out.len();
        let used = inflate_into(&d[q..], &mut out, (d.len() - q) * 3)?;
        q += used;
        if q + 8 > d.len() {
            return Err(short("gzip"));
        }
        let crc = rd32(d, q);
        let isize = rd32(d, q + 4);
        if crc32(&out[start..]) != crc || (out.len() - start) as u32 != isize {
            return Err(String::from("gzip: data rusak (CRC tidak cocok)"));
        }
        if first.is_none() {
            first = Some(Header { name, mtime });
        }
        p = q + 8;
        while p < d.len() && d[p] == 0 {
            p += 1; // padding some tools leave
        }
    }
    first.map(|h| (out, h)).ok_or_else(|| short("gzip"))
}

pub fn encode(data: &[u8], level: u8, name: Option<&str>, mtime: u64) -> Vec<u8> {
    let mut out = alloc::vec![0x1F, 0x8B, 8, if name.is_some() { 8 } else { 0 }];
    out.extend_from_slice(&(mtime as u32).to_le_bytes());
    out.push(if level >= 9 { 2 } else if level <= 1 { 4 } else { 0 });
    out.push(3); // OS: unix
    if let Some(n) = name {
        out.extend(n.chars().map(|c| if (c as u32) < 256 { c as u8 } else { b'_' }));
        out.push(0);
    }
    out.extend_from_slice(&deflate(data, level.max(1)));
    out.extend_from_slice(&crc32(data).to_le_bytes());
    out.extend_from_slice(&(data.len() as u32).to_le_bytes());
    out
}
