//! tar: ustar + GNU long names + PAX paths (read), ustar / PAX (write).

use super::{safe_name, short, unsupported, Entry, Extracted, Input};
use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;

fn octal(f: &[u8]) -> u64 {
    if !f.is_empty() && f[0] & 0x80 != 0 {
        // base-256 (GNU, big sizes)
        let mut v = (f[0] & 0x7F) as u64;
        for &b in &f[1..] {
            v = (v << 8) | b as u64;
        }
        return v;
    }
    let mut v = 0u64;
    for &b in f {
        if (b'0'..=b'7').contains(&b) {
            v = v * 8 + (b - b'0') as u64;
        } else if b == 0 || (b == b' ' && v > 0) {
            break;
        }
    }
    v
}

fn checksum_ok(h: &[u8]) -> bool {
    let want = octal(&h[148..156]);
    let mut sum = 0u64;
    for (i, &b) in h[..512].iter().enumerate() {
        sum += if (148..156).contains(&i) { b' ' as u64 } else { b as u64 };
    }
    sum == want
}

/// A tar archive's first header looks valid.
pub fn looks_like(d: &[u8]) -> bool {
    d.len() >= 512 && d[..512].iter().any(|b| *b != 0) && checksum_ok(&d[..512])
}

fn cstr(f: &[u8]) -> String {
    let end = f.iter().position(|b| *b == 0).unwrap_or(f.len());
    match core::str::from_utf8(&f[..end]) {
        Ok(s) => String::from(s),
        // not UTF-8: an old tar in a single-byte code page -- read as Latin-1
        Err(_) => f[..end].iter().map(|&b| b as char).collect(),
    }
}

pub fn read(d: &[u8], with_data: bool) -> Result<Vec<Extracted>, String> {
    let mut out = Vec::new();
    let mut p = 0usize;
    let mut long_name: Option<String> = None;
    let mut pax: Vec<(String, String)> = Vec::new();
    while p + 512 <= d.len() {
        let h = &d[p..p + 512];
        if h.iter().all(|b| *b == 0) {
            break;
        }
        if !checksum_ok(h) {
            return Err(short("tar (checksum header)"));
        }
        let mut size = octal(&h[124..136]);
        let kind = h[156];
        let body = p + 512;
        let end = body.checked_add(size as usize).filter(|e| *e <= d.len()).ok_or_else(|| short("tar"))?;
        p = body + ((size as usize + 511) & !511);
        match kind {
            b'L' => {
                long_name = Some(cstr(&d[body..end]));
                continue;
            }
            b'x' => {
                pax = parse_pax(&d[body..end]);
                continue;
            }
            b'g' | b'K' => continue,
            _ => {}
        }
        let mut name = if &h[257..262] == b"ustar" && h[345] != 0 {
            format!("{}/{}", cstr(&h[345..500]), cstr(&h[..100]))
        } else {
            cstr(&h[..100])
        };
        let mut mtime = octal(&h[136..148]);
        if let Some(n) = long_name.take() {
            name = n;
        }
        for (k, v) in pax.drain(..) {
            match k.as_str() {
                "path" => name = v,
                "size" => size = v.parse().unwrap_or(size),
                "mtime" => mtime = v.split('.').next().and_then(|s| s.parse().ok()).unwrap_or(mtime),
                _ => {}
            }
        }
        let dir = kind == b'5' || name.ends_with('/');
        let mut entry = Entry { name: safe_name(&name), size: if dir { 0 } else { size }, packed: 0, dir, mtime, method: String::from("store"), supported: true, note: String::new() };
        if matches!(kind, b'1' | b'2') {
            entry.size = 0;
            entry = unsupported(entry, if kind == b'1' { "tautan keras" } else { "tautan simbolik" });
        } else if !matches!(kind, 0 | b'0' | b'7' | b'5') {
            entry = unsupported(entry, "jenis entri khusus");
        }
        let data = if with_data && entry.supported && !dir { d[body..end].to_vec() } else { Vec::new() };
        if !entry.name.is_empty() {
            out.push(Extracted { entry, data });
        }
    }
    Ok(out)
}

fn parse_pax(b: &[u8]) -> Vec<(String, String)> {
    let mut v = Vec::new();
    let mut i = 0;
    while i < b.len() {
        let sp = match b[i..].iter().position(|c| *c == b' ') {
            Some(s) => i + s,
            None => break,
        };
        let len: usize = core::str::from_utf8(&b[i..sp]).ok().and_then(|s| s.parse().ok()).unwrap_or(0);
        if len == 0 || i + len > b.len() {
            break;
        }
        let rec = &b[sp + 1..i + len - 1];
        if let Some(eq) = rec.iter().position(|c| *c == b'=') {
            v.push((String::from_utf8_lossy(&rec[..eq]).into_owned(), String::from_utf8_lossy(&rec[eq + 1..]).into_owned()));
        }
        i += len;
    }
    v
}

fn put_octal(f: &mut [u8], v: u64) {
    let n = f.len() - 1;
    let s = format!("{:0width$o}", v, width = n);
    f[..n].copy_from_slice(&s.as_bytes()[s.len() - n..]);
    f[n] = 0;
}

fn header(name: &str, size: u64, mtime: u64, kind: u8, prefix: &str) -> [u8; 512] {
    let mut h = [0u8; 512];
    let nb = name.as_bytes();
    h[..nb.len().min(100)].copy_from_slice(&nb[..nb.len().min(100)]);
    put_octal(&mut h[100..108], if kind == b'5' { 0o755 } else { 0o644 });
    put_octal(&mut h[108..116], 0);
    put_octal(&mut h[116..124], 0);
    put_octal(&mut h[124..136], size);
    put_octal(&mut h[136..148], mtime);
    h[156] = kind;
    h[257..263].copy_from_slice(b"ustar\0");
    h[263..265].copy_from_slice(b"00");
    h[265..269].copy_from_slice(b"root");
    h[297..301].copy_from_slice(b"root");
    let pb = prefix.as_bytes();
    h[345..345 + pb.len().min(155)].copy_from_slice(&pb[..pb.len().min(155)]);
    h[148..156].copy_from_slice(b"        ");
    let sum: u64 = h.iter().map(|b| *b as u64).sum();
    let s = format!("{:06o}\0 ", sum);
    h[148..156].copy_from_slice(s.as_bytes());
    h
}

fn push_body(out: &mut Vec<u8>, data: &[u8]) {
    out.extend_from_slice(data);
    let pad = (512 - data.len() % 512) % 512;
    out.resize(out.len() + pad, 0);
}

pub fn write(files: &[Input]) -> Vec<u8> {
    let mut out = Vec::new();
    for f in files {
        let mut name = f.name.replace('\\', "/");
        if f.dir && !name.ends_with('/') {
            name.push('/');
        }
        let kind = if f.dir { b'5' } else { b'0' };
        let size = if f.dir { 0 } else { f.data.len() as u64 };
        let (short_name, prefix) = split(&name);
        if short_name.is_none() {
            // PAX extended header with the whole path
            let rec_body = format!(" path={}\n", name);
            let mut len = rec_body.len() + 1;
            while format!("{}{}", len, rec_body).len() != len {
                len = format!("{}{}", len, rec_body).len();
            }
            let rec = format!("{}{}", len, rec_body);
            out.extend_from_slice(&header("././@PaxHeader", rec.len() as u64, f.mtime, b'x', ""));
            push_body(&mut out, rec.as_bytes());
        }
        let nm = short_name.unwrap_or_else(|| name.chars().take(99).collect());
        out.extend_from_slice(&header(&nm, size, f.mtime, kind, &prefix));
        if !f.dir {
            push_body(&mut out, &f.data);
        }
    }
    out.resize(out.len() + 1024, 0);
    out
}

/// ustar name + prefix for `name`, or None when it needs PAX.
fn split(name: &str) -> (Option<String>, String) {
    if name.len() <= 100 {
        return (Some(String::from(name)), String::new());
    }
    let b = name.as_bytes();
    let trimmed = name.trim_end_matches('/');
    for (i, &c) in b.iter().enumerate() {
        if c == b'/' && i <= 155 && name.len() - i - 1 <= 100 && i < trimmed.len() {
            return (Some(String::from(&name[i + 1..])), String::from(&name[..i]));
        }
    }
    (None, String::new())
}
