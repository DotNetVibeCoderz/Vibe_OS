//! bzip2 decoder (.bz2, .tar.bz2, zip method 12, 7z BZip2): Huffman + MTF +
//! inverse BWT + run-length, every block's CRC and the stream CRC checked.
//! Multiple concatenated streams (pbzip2) are read one after another.
//! Randomised blocks (written only by bzip2 0.9.0) are refused.

use alloc::string::String;
use alloc::vec;
use alloc::vec::Vec;

struct Bits<'a> {
    d: &'a [u8],
    pos: usize, // in bits
}

impl<'a> Bits<'a> {
    #[inline]
    fn bit(&mut self) -> Result<u32, String> {
        let byte = *self.d.get(self.pos >> 3).ok_or_else(|| String::from("bzip2: data terpotong"))?;
        let b = (byte >> (7 - (self.pos & 7))) & 1;
        self.pos += 1;
        Ok(b as u32)
    }
    fn bits(&mut self, n: u32) -> Result<u32, String> {
        let mut v = 0;
        for _ in 0..n {
            v = (v << 1) | self.bit()?;
        }
        Ok(v)
    }
}

const fn crc_table() -> [u32; 256] {
    let mut t = [0u32; 256];
    let mut i = 0;
    while i < 256 {
        let mut c = (i as u32) << 24;
        let mut k = 0;
        while k < 8 {
            c = if c & 0x8000_0000 != 0 { (c << 1) ^ 0x04C1_1DB7 } else { c << 1 };
            k += 1;
        }
        t[i] = c;
        i += 1;
    }
    t
}
static CRC: [u32; 256] = crc_table();

fn bad() -> String {
    String::from("bzip2: data rusak")
}

/// `.bz2` bytes (one or more streams) -> the original.
pub fn decode(d: &[u8]) -> Result<Vec<u8>, String> {
    let mut out = Vec::new();
    let mut start = 0usize;
    loop {
        if d.len() < start + 4 || &d[start..start + 3] != b"BZh" || !(b'1'..=b'9').contains(&d[start + 3]) {
            if start == 0 {
                return Err(String::from("bukan data bzip2"));
            }
            return Ok(out);
        }
        let max_block = (d[start + 3] - b'0') as usize * 100_000;
        let mut br = Bits { d, pos: (start + 4) * 8 };
        let mut combined = 0u32;
        loop {
            let magic = (br.bits(24)? as u64) << 24 | br.bits(24)? as u64;
            if magic == 0x1772_4538_5090 {
                let want = br.bits(32)?;
                if want != combined {
                    return Err(String::from("bzip2: data rusak (CRC aliran tidak cocok)"));
                }
                break;
            }
            if magic != 0x3141_5926_5359 {
                return Err(bad());
            }
            let want = br.bits(32)?;
            let before = out.len();
            block(&mut br, max_block, &mut out)?;
            let mut crc = !0u32;
            for &b in &out[before..] {
                crc = (crc << 8) ^ CRC[((crc >> 24) as u8 ^ b) as usize];
            }
            let crc = !crc;
            if crc != want {
                return Err(String::from("bzip2: data rusak (CRC blok tidak cocok)"));
            }
            combined = combined.rotate_left(1) ^ crc;
        }
        // the next stream starts at the next whole byte
        start = (br.pos + 7) / 8;
    }
}

fn block(br: &mut Bits, max_block: usize, out: &mut Vec<u8>) -> Result<(), String> {
    if br.bit()? != 0 {
        return Err(String::from("bzip2: blok acak (bzip2 0.9.0) tidak didukung"));
    }
    let orig_ptr = br.bits(24)? as usize;
    // symbols in use
    let used16 = br.bits(16)?;
    let mut seq: Vec<u8> = Vec::with_capacity(256);
    for i in 0..16 {
        if used16 & (0x8000 >> i) != 0 {
            let w = br.bits(16)?;
            for j in 0..16 {
                if w & (0x8000 >> j) != 0 {
                    seq.push((i * 16 + j) as u8);
                }
            }
        }
    }
    if seq.is_empty() {
        return Err(bad());
    }
    let alpha = seq.len() + 2;
    let ngroups = br.bits(3)? as usize;
    if !(2..=6).contains(&ngroups) {
        return Err(bad());
    }
    let nsel = br.bits(15)? as usize;
    if nsel == 0 {
        return Err(bad());
    }
    let mut mtf_g: Vec<u8> = (0..ngroups as u8).collect();
    let mut selectors = Vec::with_capacity(nsel);
    for _ in 0..nsel {
        let mut j = 0usize;
        while br.bit()? == 1 {
            j += 1;
            if j >= ngroups {
                return Err(bad());
            }
        }
        let v = mtf_g[j];
        mtf_g.copy_within(0..j, 1);
        mtf_g[0] = v;
        selectors.push(v);
    }
    // code lengths, delta coded
    let mut tables: Vec<Table> = Vec::with_capacity(ngroups);
    for _ in 0..ngroups {
        let mut lens = vec![0u8; alpha];
        let mut cur = br.bits(5)? as i32;
        for l in lens.iter_mut() {
            loop {
                if !(1..=20).contains(&cur) {
                    return Err(bad());
                }
                if br.bit()? == 0 {
                    break;
                }
                if br.bit()? == 0 {
                    cur += 1;
                } else {
                    cur -= 1;
                }
            }
            *l = cur as u8;
        }
        tables.push(Table::new(&lens)?);
    }
    // Huffman -> MTF/RLE2 symbols -> bytes, counted for the BWT
    let eob = alpha - 1;
    let mut mtf: Vec<u8> = (0..=255u8).collect();
    let mut tt: Vec<u32> = Vec::with_capacity(max_block);
    let mut counts = [0usize; 256];
    let mut run = 0usize;
    let mut run_w = 1usize;
    let mut gi = 0usize;
    let mut left = 0usize;
    let mut t = &tables[0];
    loop {
        if left == 0 {
            let s = *selectors.get(gi).ok_or_else(bad)? as usize;
            t = tables.get(s).ok_or_else(bad)?;
            gi += 1;
            left = 50;
        }
        left -= 1;
        let sym = t.decode(br)?;
        if sym <= 1 {
            // RUNA / RUNB: bijective base 2
            run += run_w << sym;
            run_w <<= 1;
            if run > max_block {
                return Err(bad());
            }
            continue;
        }
        if run > 0 {
            let b = seq[mtf[0] as usize];
            if tt.len() + run > max_block {
                return Err(bad());
            }
            counts[b as usize] += run;
            for _ in 0..run {
                tt.push(b as u32);
            }
            run = 0;
            run_w = 1;
        }
        if sym == eob {
            break;
        }
        let idx = sym - 1;
        if idx >= seq.len() {
            return Err(bad());
        }
        let v = mtf[idx];
        mtf.copy_within(0..idx, 1);
        mtf[0] = v;
        let b = seq[v as usize];
        if tt.len() >= max_block {
            return Err(bad());
        }
        counts[b as usize] += 1;
        tt.push(b as u32);
    }
    let n = tt.len();
    if n == 0 {
        return Ok(());
    }
    if orig_ptr >= n {
        return Err(bad());
    }
    // inverse BWT: tt[i] low byte = symbol, high bits = next index
    let mut cf = [0usize; 256];
    let mut sum = 0;
    for i in 0..256 {
        cf[i] = sum;
        sum += counts[i];
    }
    for i in 0..n {
        let b = (tt[i] & 0xFF) as usize;
        tt[cf[b]] |= (i as u32) << 8;
        cf[b] += 1;
    }
    // walk + undo the initial run-length coding (4 equal bytes + a count)
    let mut p = (tt[orig_ptr] >> 8) as usize;
    let mut last: i32 = -1;
    let mut same = 0;
    for _ in 0..n {
        let e = tt[p];
        let b = (e & 0xFF) as u8;
        p = (e >> 8) as usize;
        if same == 4 {
            for _ in 0..b {
                out.push(last as u8);
            }
            same = 0;
            last = -1;
            continue;
        }
        if b as i32 == last {
            same += 1;
        } else {
            same = 1;
            last = b as i32;
        }
        out.push(b);
    }
    Ok(())
}

/// Canonical Huffman decoding table (limit / base / perm, as bzip2's).
struct Table {
    min: u32,
    limit: [i32; 22],
    base: [i32; 22],
    perm: Vec<u16>,
}

impl Table {
    fn new(lens: &[u8]) -> Result<Table, String> {
        let min = *lens.iter().min().ok_or_else(bad)? as u32;
        let max = *lens.iter().max().ok_or_else(bad)? as u32;
        let mut perm = Vec::with_capacity(lens.len());
        for l in min..=max {
            for (s, &x) in lens.iter().enumerate() {
                if x as u32 == l {
                    perm.push(s as u16);
                }
            }
        }
        let mut count = [0i32; 22];
        for &l in lens {
            count[l as usize] += 1;
        }
        let mut limit = [-1i32; 22];
        let mut base = [0i32; 22];
        let mut code = 0i32;
        let mut idx = 0i32;
        for l in min..=max {
            let c = count[l as usize];
            base[l as usize] = idx - code;
            code += c;
            idx += c;
            limit[l as usize] = code - 1;
            code <<= 1;
        }
        Ok(Table { min, limit, base, perm })
    }

    fn decode(&self, br: &mut Bits) -> Result<usize, String> {
        let mut l = self.min;
        let mut code = br.bits(l)? as i32;
        loop {
            if l > 20 {
                return Err(bad());
            }
            if code <= self.limit[l as usize] {
                let i = code + self.base[l as usize];
                return self.perm.get(i as usize).map(|v| *v as usize).ok_or_else(bad);
            }
            code = (code << 1) | br.bit()? as i32;
            l += 1;
        }
    }
}
