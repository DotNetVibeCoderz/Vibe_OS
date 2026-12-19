//! LZX decoder for CAB folders (compression type 3), after Microsoft's LZX
//! specification and libmspack's lzxd: verbatim, aligned and uncompressed
//! blocks, the pretree-coded Huffman tables (kept between blocks), the three
//! repeated offsets, and the x86 E8 call translation. Output frames are
//! 32 KiB; the bit stream realigns to 16 bits after each.

use alloc::string::String;
use alloc::vec;
use alloc::vec::Vec;

const FRAME: usize = 32768;
const MAIN_LITERALS: usize = 256;
const LENGTH_SYMS: usize = 249;

fn bad() -> String {
    String::from("cab: data LZX rusak")
}

struct Bits<'a> {
    d: &'a [u8],
    p: usize,
    val: u64,
    n: u32,
}

impl<'a> Bits<'a> {
    #[inline]
    fn ensure(&mut self, need: u32) {
        while self.n < need {
            let lo = self.d.get(self.p).copied().unwrap_or(0) as u64;
            let hi = self.d.get(self.p + 1).copied().unwrap_or(0) as u64;
            self.p += 2;
            self.val = (self.val << 16) | (hi << 8) | lo;
            self.n += 16;
        }
    }
    #[inline]
    fn peek(&mut self, k: u32) -> u32 {
        self.ensure(k);
        ((self.val >> (self.n - k)) & ((1u64 << k) - 1)) as u32
    }
    #[inline]
    fn take(&mut self, k: u32) {
        self.n -= k;
        self.val &= if self.n == 0 { 0 } else { (1u64 << self.n) - 1 };
    }
    fn bits(&mut self, k: u32) -> u32 {
        if k == 0 {
            return 0;
        }
        let v = self.peek(k);
        self.take(k);
        v
    }
    fn overrun(&self) -> bool {
        self.p > self.d.len() + 4
    }
    /// Drop the bits left in the current 16-bit word.
    fn align(&mut self) {
        let r = self.n % 16;
        self.take(r);
    }
}

/// Canonical Huffman table: fast lookup of up to LOOK bits, then a walk.
struct Tree {
    lens: Vec<u8>,
    look: Vec<u16>, // symbol | len << 12, 0xFFFF = longer code / none
    limit: [i32; 17],
    base: [i32; 17],
    perm: Vec<u16>,
    empty: bool,
}

const LOOK: u32 = 10;

impl Tree {
    fn new(n: usize) -> Self {
        Tree { lens: vec![0; n], look: Vec::new(), limit: [-1; 17], base: [0; 17], perm: Vec::new(), empty: true }
    }

    fn build(&mut self) -> Result<(), String> {
        let mut count = [0i32; 17];
        for &l in &self.lens {
            count[l as usize] += 1;
        }
        count[0] = 0;
        self.empty = count.iter().all(|c| *c == 0);
        self.look = vec![0xFFFF; 1 << LOOK];
        if self.empty {
            return Ok(());
        }
        self.perm.clear();
        for l in 1..=16u8 {
            for (s, &x) in self.lens.iter().enumerate() {
                if x == l {
                    self.perm.push(s as u16);
                }
            }
        }
        let mut code = 0i32;
        let mut idx = 0i32;
        self.limit = [-1; 17];
        for l in 1..=16 {
            self.base[l] = idx - code;
            code += count[l];
            idx += count[l];
            self.limit[l] = code - 1;
            if code > (1 << l) {
                return Err(bad()); // over-subscribed
            }
            code <<= 1;
        }
        // fill the lookup for short codes
        let mut code = 0u32;
        let mut k = 0usize;
        for l in 1..=16u32 {
            for _ in 0..count[l as usize] {
                if l <= LOOK {
                    let sym = self.perm[k];
                    let start = (code << (LOOK - l)) as usize;
                    for e in self.look[start..start + (1 << (LOOK - l))].iter_mut() {
                        *e = sym | ((l as u16) << 12);
                    }
                }
                code += 1;
                k += 1;
            }
            code <<= 1;
        }
        Ok(())
    }

    fn decode(&self, b: &mut Bits) -> Result<usize, String> {
        if self.empty {
            return Err(bad());
        }
        let e = self.look[b.peek(LOOK) as usize];
        if e != 0xFFFF {
            b.take((e >> 12) as u32);
            return Ok((e & 0x0FFF) as usize);
        }
        let mut l = LOOK + 1;
        while l <= 16 {
            let c = b.peek(l) as i32;
            if c <= self.limit[l as usize] {
                b.take(l);
                return self.perm.get((c + self.base[l as usize]) as usize).map(|s| *s as usize).ok_or_else(bad);
            }
            l += 1;
        }
        Err(bad())
    }
}

/// Read code lengths [from, to) of `t` through a fresh pretree (delta coded).
fn read_lens(b: &mut Bits, t: &mut Tree, from: usize, to: usize) -> Result<(), String> {
    let mut pre = Tree::new(20);
    for i in 0..20 {
        pre.lens[i] = b.bits(4) as u8;
    }
    pre.build()?;
    let mut x = from;
    while x < to {
        let z = pre.decode(b)?;
        match z {
            17 => {
                let n = b.bits(4) as usize + 4;
                for _ in 0..n.min(to - x) {
                    t.lens[x] = 0;
                    x += 1;
                }
            }
            18 => {
                let n = b.bits(5) as usize + 20;
                for _ in 0..n.min(to - x) {
                    t.lens[x] = 0;
                    x += 1;
                }
            }
            19 => {
                let n = b.bits(1) as usize + 4;
                let z = pre.decode(b)?;
                if z > 16 {
                    return Err(bad());
                }
                let v = ((t.lens[x] as usize + 17 - z) % 17) as u8;
                for _ in 0..n.min(to - x) {
                    t.lens[x] = v;
                    x += 1;
                }
            }
            z => {
                t.lens[x] = ((t.lens[x] as usize + 17 - z) % 17) as u8;
                x += 1;
            }
        }
    }
    Ok(())
}

/// Decode a CAB folder's LZX stream (the CFDATA payloads joined) into
/// `size` bytes. `window_bits` 15..=21 comes from the folder's type.
pub fn decode(input: &[u8], window_bits: u32, size: usize) -> Result<Vec<u8>, String> {
    if !(15..=21).contains(&window_bits) {
        return Err(String::from("cab: ukuran jendela LZX tidak sah"));
    }
    let slots = match window_bits {
        15 => 30,
        16 => 32,
        17 => 34,
        18 => 36,
        19 => 38,
        20 => 42,
        _ => 50,
    };
    let mut extra = [0u32; 51];
    let mut base = [0u32; 51];
    for i in 0..51 {
        extra[i] = if i < 4 { 0 } else { ((i as u32) / 2 - 1).min(17) };
        if i > 0 {
            base[i] = base[i - 1] + (1 << extra[i - 1]);
        }
    }
    let mut main = Tree::new(MAIN_LITERALS + slots * 8);
    let mut length = Tree::new(LENGTH_SYMS);
    let mut aligned = Tree::new(8);
    let mut b = Bits { d: input, p: 0, val: 0, n: 0 };
    let mut win: Vec<u8> = Vec::with_capacity(size);
    let (mut r0, mut r1, mut r2) = (1u32, 1u32, 1u32);
    let e8 = b.bits(1) == 1;
    let trans_size = if e8 { (b.bits(16) << 16) | b.bits(16) } else { 0 };
    let mut block_type = 0u32;
    let mut remaining = 0usize;
    let mut block_len = 0usize;
    let mut frame_end = FRAME.min(size);
    while win.len() < size {
        if b.overrun() {
            return Err(String::from("cab: data LZX terpotong"));
        }
        if remaining == 0 {
            block_type = b.bits(3);
            remaining = ((b.bits(16) << 8) | b.bits(8)) as usize;
            block_len = remaining;
            if remaining == 0 {
                return Err(bad());
            }
            match block_type {
                2 => {
                    for i in 0..8 {
                        aligned.lens[i] = b.bits(3) as u8;
                    }
                    aligned.build()?;
                    read_lens(&mut b, &mut main, 0, MAIN_LITERALS)?;
                    let nm = main.lens.len();
                    read_lens(&mut b, &mut main, MAIN_LITERALS, nm)?;
                    main.build()?;
                    read_lens(&mut b, &mut length, 0, LENGTH_SYMS)?;
                    length.build()?;
                }
                1 => {
                    read_lens(&mut b, &mut main, 0, MAIN_LITERALS)?;
                    let nm = main.lens.len();
                    read_lens(&mut b, &mut main, MAIN_LITERALS, nm)?;
                    main.build()?;
                    read_lens(&mut b, &mut length, 0, LENGTH_SYMS)?;
                    length.build()?;
                }
                3 => {
                    // realign to bytes (1-16 bits), then R0-R2 raw
                    if b.n == 0 {
                        b.ensure(16);
                    }
                    b.take(b.n);
                    if b.p + 12 > input.len() {
                        return Err(bad());
                    }
                    let rd = |o: usize| u32::from_le_bytes([input[o], input[o + 1], input[o + 2], input[o + 3]]);
                    r0 = rd(b.p);
                    r1 = rd(b.p + 4);
                    r2 = rd(b.p + 8);
                    b.p += 12;
                }
                _ => return Err(bad()),
            }
        }
        // decode up to the end of this block or frame
        let stop = (win.len() + remaining).min(frame_end);
        if block_type == 3 {
            let n = stop - win.len();
            if b.p + n > input.len() {
                return Err(bad());
            }
            win.extend_from_slice(&input[b.p..b.p + n]);
            b.p += n;
            remaining -= n;
            if remaining == 0 && block_len % 2 == 1 {
                b.p += 1; // pad byte after an odd-sized uncompressed block
            }
        } else {
            while win.len() < stop {
                let m = main.decode(&mut b)?;
                if m < MAIN_LITERALS {
                    win.push(m as u8);
                    remaining = remaining.saturating_sub(1);
                    continue;
                }
                let m = m - MAIN_LITERALS;
                let mut len = (m & 7) as usize;
                if len == 7 {
                    len += length.decode(&mut b)?;
                }
                len += 2;
                let slot = m >> 3;
                let off = match slot {
                    0 => r0,
                    1 => {
                        core::mem::swap(&mut r0, &mut r1);
                        r0
                    }
                    2 => {
                        core::mem::swap(&mut r0, &mut r2);
                        r0
                    }
                    _ => {
                        let ex = extra[slot];
                        let mut o = base[slot] - 2;
                        if block_type == 2 && ex >= 3 {
                            o += b.bits(ex - 3) << 3;
                            o += aligned.decode(&mut b)? as u32;
                        } else {
                            o += b.bits(ex);
                        }
                        r2 = r1;
                        r1 = r0;
                        r0 = o;
                        o
                    }
                } as usize;
                if off == 0 || off > win.len() {
                    return Err(bad());
                }
                let from = win.len() - off;
                for k in 0..len {
                    let c = win[from + k];
                    win.push(c);
                }
                remaining = remaining.saturating_sub(len);
            }
        }
        if win.len() > size {
            return Err(bad());
        }
        if win.len() >= frame_end {
            b.align(); // (no bits are buffered inside an uncompressed block)
            frame_end = (frame_end + FRAME).min(size);
        }
    }
    // E8 translation is undone per frame on a copy of the window
    if e8 && trans_size != 0 {
        let mut f = 0usize;
        while f < win.len() && f / FRAME < 32768 {
            let end = (f + FRAME).min(win.len());
            if end - f > 10 {
                let mut i = f;
                while i < end - 10 {
                    if win[i] == 0xE8 {
                        let abs = i32::from_le_bytes([win[i + 1], win[i + 2], win[i + 3], win[i + 4]]);
                        let cur = i as i32;
                        if abs >= -cur && (abs as i64) < trans_size as i64 {
                            let rel = if abs >= 0 { abs - cur } else { abs + trans_size as i32 };
                            win[i + 1..i + 5].copy_from_slice(&rel.to_le_bytes());
                        }
                        i += 5;
                    } else {
                        i += 1;
                    }
                }
            }
            f = end;
        }
    }
    Ok(win)
}
