//! LZMA / LZMA2 encoder: hash-chain match finder, greedy parsing with rep0
//! and short-rep matches. Not 7-Zip's ratio (no optimal parsing), but any
//! LZMA decoder reads its output.

use super::lzma::{LenProbs, Model, END_POS_MODEL, MATCH_MIN, POS_STATES_MAX};
use alloc::vec;
use alloc::vec::Vec;

const MATCH_MAX: usize = 273;
const HASH_BITS: u32 = 16;

struct RangeEnc {
    low: u64,
    range: u32,
    cache: u8,
    cache_size: u64,
    out: Vec<u8>,
}

impl RangeEnc {
    fn new() -> Self {
        RangeEnc { low: 0, range: 0xFFFF_FFFF, cache: 0, cache_size: 1, out: Vec::new() }
    }

    fn shift_low(&mut self) {
        if (self.low as u32) < 0xFF00_0000 || (self.low >> 32) != 0 {
            let carry = (self.low >> 32) as u8;
            let mut temp = self.cache;
            loop {
                self.out.push(temp.wrapping_add(carry));
                temp = 0xFF;
                self.cache_size -= 1;
                if self.cache_size == 0 {
                    break;
                }
            }
            self.cache = (self.low >> 24) as u8;
        }
        self.cache_size += 1;
        self.low = (self.low & 0x00FF_FFFF) << 8;
    }

    #[inline]
    fn bit(&mut self, p: &mut u16, b: u32) {
        let bound = (self.range >> 11) * *p as u32;
        if b == 0 {
            self.range = bound;
            *p += (2048 - *p) >> 5;
        } else {
            self.low += bound as u64;
            self.range -= bound;
            *p -= *p >> 5;
        }
        while self.range < 1 << 24 {
            self.range <<= 8;
            self.shift_low();
        }
    }

    fn direct(&mut self, v: u32, n: u32) {
        for i in (0..n).rev() {
            self.range >>= 1;
            if (v >> i) & 1 != 0 {
                self.low += self.range as u64;
            }
            while self.range < 1 << 24 {
                self.range <<= 8;
                self.shift_low();
            }
        }
    }

    fn tree(&mut self, probs: &mut [u16], bits: u32, sym: u32) {
        let mut m = 1usize;
        for i in (0..bits).rev() {
            let b = (sym >> i) & 1;
            self.bit(&mut probs[m], b);
            m = (m << 1) | b as usize;
        }
    }

    fn tree_rev(&mut self, probs: &mut [u16], base: usize, bits: u32, mut sym: u32) {
        let mut m = 1usize;
        for _ in 0..bits {
            let b = sym & 1;
            sym >>= 1;
            self.bit(&mut probs[base + m], b);
            m = (m << 1) | b as usize;
        }
    }

    /// Bytes the stream would have after `finish`.
    fn pending(&self) -> usize {
        self.out.len() + self.cache_size as usize + 4
    }

    fn finish(mut self) -> Vec<u8> {
        for _ in 0..5 {
            self.shift_low();
        }
        self.out
    }
}

fn enc_len(rc: &mut RangeEnc, p: &mut LenProbs, len: usize, ps: usize) {
    if len < 8 {
        rc.bit(&mut p.choice, 0);
        rc.tree(&mut p.low[ps], 3, len as u32);
    } else if len < 16 {
        rc.bit(&mut p.choice, 1);
        rc.bit(&mut p.choice2, 0);
        rc.tree(&mut p.mid[ps], 3, (len - 8) as u32);
    } else {
        rc.bit(&mut p.choice, 1);
        rc.bit(&mut p.choice2, 1);
        rc.tree(&mut p.high, 8, (len - 16) as u32);
    }
}

/// The match finder: hash chains over the whole input (positions are absolute).
struct Finder {
    head: Vec<i32>,
    prev: Vec<i32>,
    window: usize,
    depth: u32,
    nice: usize,
}

impl Finder {
    fn new(window: usize, depth: u32, nice: usize) -> Self {
        Finder { head: vec![-1; 1 << HASH_BITS], prev: vec![-1; window], window, depth, nice }
    }

    #[inline]
    fn hash(d: &[u8], p: usize) -> usize {
        let v = (d[p] as u32) | ((d[p + 1] as u32) << 8) | ((d[p + 2] as u32) << 16);
        (v.wrapping_mul(2_654_435_761) >> (32 - HASH_BITS)) as usize
    }

    fn insert(&mut self, d: &[u8], p: usize) {
        if p + 3 > d.len() {
            return;
        }
        let h = Self::hash(d, p);
        self.prev[p % self.window] = self.head[h];
        self.head[h] = p as i32;
    }

    /// Longest match at `p` (length, distance-1); length 0 = none.
    fn find(&self, d: &[u8], p: usize, lo: usize) -> (usize, u32) {
        if p + 3 > d.len() {
            return (0, 0);
        }
        let max = (d.len() - p).min(MATCH_MAX);
        let mut best = (0usize, 0u32);
        let mut cand = self.head[Self::hash(d, p)];
        let mut n = self.depth;
        while cand >= 0 && n > 0 {
            let c = cand as usize;
            if c < lo || p - c > self.window {
                break;
            }
            if d[c + best.0.min(max - 1)] == d[p + best.0.min(max - 1)] {
                let mut l = 0;
                while l < max && d[c + l] == d[p + l] {
                    l += 1;
                }
                if l > best.0 {
                    best = (l, (p - c - 1) as u32);
                    if l >= self.nice {
                        break;
                    }
                }
            }
            n -= 1;
            let nx = self.prev[c % self.window];
            if nx >= cand {
                break;
            }
            cand = nx;
        }
        best
    }
}

pub struct Options {
    pub dict: usize,
    pub depth: u32,
    pub nice: usize,
}

/// Compression level 0..9 -> encoder options.
pub fn options(level: u8, input_len: usize) -> Options {
    let (dict, depth, nice) = match level {
        0..=1 => (1 << 18, 4, 16),
        2..=3 => (1 << 20, 8, 32),
        4..=6 => (1 << 22, 24, 64),
        _ => (1 << 23, 64, 128),
    };
    // no bigger than the input (rounded up to a power of two) -- the chain
    // table is as big as the dictionary
    let mut d = 1usize << 12;
    while d < input_len && d < dict {
        d <<= 1;
    }
    Options { dict: d, depth, nice }
}

/// Byte 0 of LZMA's properties: lc=3, lp=0, pb=2.
pub const PROPS: u8 = 3 + 2 * 45;

struct Encoder {
    m: Model,
    rc: RangeEnc,
}

impl Encoder {
    fn new() -> Self {
        Encoder { m: Model::new(3, 0, 2), rc: RangeEnc::new() }
    }

    fn literal(&mut self, d: &[u8], p: usize, start: usize) {
        let pos = p - start;
        let ps = pos & 3;
        let st = self.m.state;
        self.rc.bit(&mut self.m.is_match[(st << 4) + ps], 0);
        let prev = if pos > 0 { d[p - 1] } else { 0 };
        let ls = (prev as usize) >> 5;
        let probs = &mut self.m.literal[0x300 * ls..0x300 * ls + 0x300];
        let sym = d[p] as usize;
        let mut m = 1usize;
        if st >= 7 {
            let mut mb = d[p - self.m.reps[0] as usize - 1] as usize;
            let mut same = true;
            for i in (0..8).rev() {
                let b = (sym >> i) & 1;
                if same {
                    let mbit = (mb >> 7) & 1;
                    mb <<= 1;
                    self.rc.bit(&mut probs[0x100 + (mbit << 8) + m], b as u32);
                    same = mbit == b;
                } else {
                    self.rc.bit(&mut probs[m], b as u32);
                }
                m = (m << 1) | b;
            }
        } else {
            for i in (0..8).rev() {
                let b = (sym >> i) & 1;
                self.rc.bit(&mut probs[m], b as u32);
                m = (m << 1) | b;
            }
        }
        self.m.state = if st < 4 { 0 } else if st < 10 { st - 3 } else { st - 6 };
    }

    fn short_rep(&mut self, pos: usize) {
        let ps = pos & 3;
        let st = self.m.state;
        self.rc.bit(&mut self.m.is_match[(st << 4) + ps], 1);
        self.rc.bit(&mut self.m.is_rep[st], 1);
        self.rc.bit(&mut self.m.is_rep_g0[st], 0);
        self.rc.bit(&mut self.m.is_rep0_long[(st << 4) + ps], 0);
        self.m.state = if st < 7 { 9 } else { 11 };
    }

    fn rep0(&mut self, pos: usize, len: usize) {
        let ps = pos & 3;
        let st = self.m.state;
        self.rc.bit(&mut self.m.is_match[(st << 4) + ps], 1);
        self.rc.bit(&mut self.m.is_rep[st], 1);
        self.rc.bit(&mut self.m.is_rep_g0[st], 0);
        self.rc.bit(&mut self.m.is_rep0_long[(st << 4) + ps], 1);
        enc_len(&mut self.rc, &mut self.m.rep_len, len - MATCH_MIN, ps);
        self.m.state = if st < 7 { 8 } else { 11 };
    }

    fn matched(&mut self, pos: usize, len: usize, dist: u32) {
        let ps = pos & 3;
        let st = self.m.state;
        self.rc.bit(&mut self.m.is_match[(st << 4) + ps], 1);
        self.rc.bit(&mut self.m.is_rep[st], 0);
        enc_len(&mut self.rc, &mut self.m.len, len - MATCH_MIN, ps);
        let slot = if dist < 4 {
            dist
        } else {
            let n = 31 - dist.leading_zeros();
            (n << 1) | ((dist >> (n - 1)) & 1)
        };
        let ls = (len - MATCH_MIN).min(3);
        self.rc.tree(&mut self.m.pos_slot[ls], 6, slot);
        if slot >= 4 {
            let direct = (slot >> 1) - 1;
            let base = (2 | (slot & 1)) << direct;
            let reduced = dist - base;
            if slot < END_POS_MODEL {
                self.rc.tree_rev(&mut self.m.pos_special, (base - slot) as usize, direct, reduced);
            } else {
                self.rc.direct(reduced >> 4, direct - 4);
                self.rc.tree_rev(&mut self.m.align, 0, 4, reduced & 15);
            }
        }
        self.m.reps = [dist, self.m.reps[0], self.m.reps[1], self.m.reps[2]];
        self.m.state = if st < 7 { 7 } else { 10 };
    }

    /// Encode d[p..end]; stops early when `budget` (compressed bytes) is
    /// reached. Returns the position reached.
    fn run(&mut self, f: &mut Finder, d: &[u8], mut p: usize, end: usize, start: usize, budget: usize) -> usize {
        while p < end {
            if self.rc.pending() >= budget {
                break;
            }
            let pos = p - start;
            let avail = end - p;
            // rep0 first: cheapest when it is about as long
            let mut rep_len = 0;
            let r0 = self.m.reps[0] as usize;
            if pos > r0 {
                let from = p - r0 - 1;
                while rep_len < avail.min(MATCH_MAX) && d[from + rep_len] == d[p + rep_len] {
                    rep_len += 1;
                }
            }
            let (mut ml, md) = if avail >= 3 { f.find(d, p, start) } else { (0, 0) };
            ml = ml.min(avail);
            let step;
            if rep_len >= 2 && rep_len + 1 >= ml {
                self.rep0(pos, rep_len);
                step = rep_len;
            } else if ml >= 3 && !(ml == 3 && md >= 1 << 14) {
                self.matched(pos, ml, md);
                step = ml;
            } else if rep_len >= 1 && pos > 0 && self.m.state >= 7 {
                self.short_rep(pos);
                step = 1;
            } else {
                self.literal(d, p, start);
                step = 1;
            }
            for k in 0..step {
                f.insert(d, p + k);
            }
            p += step;
        }
        p
    }
}

/// A raw LZMA stream of `data` (no header, no end marker): 7z's LZMA coder.
/// Returns (stream, 5 property bytes).
pub fn encode_lzma(data: &[u8], level: u8) -> (Vec<u8>, [u8; 5]) {
    let o = options(level, data.len());
    let mut f = Finder::new(o.dict, o.depth, o.nice);
    let mut e = Encoder::new();
    e.run(&mut f, data, 0, data.len(), 0, usize::MAX);
    let d = (o.dict as u32).to_le_bytes();
    (e.rc.finish(), [PROPS, d[0], d[1], d[2], d[3]])
}

/// LZMA2 dictionary byte for a dictionary of at least `dict` bytes.
pub fn lzma2_dict_byte(dict: usize) -> u8 {
    for b in 0..40u8 {
        if super::lzma::lzma2_dict(b) >= dict as u64 {
            return b;
        }
    }
    40
}

/// An LZMA2 stream of `data`, with its end byte. Returns (stream, dict byte).
pub fn encode_lzma2(data: &[u8], level: u8) -> (Vec<u8>, u8) {
    let o = options(level, data.len());
    let mut f = Finder::new(o.dict, o.depth, o.nice);
    let mut out = Vec::new();
    let mut p = 0usize;
    let mut first = true;
    while p < data.len() {
        let end = (p + (1 << 21) - MATCH_MAX).min(data.len());
        let mut e = Encoder::new();
        let to = e.run(&mut f, data, p, end, 0, 65536 - 64);
        let packed = e.rc.finish();
        let unpacked = to - p;
        let control = if first { 0xE0u8 } else { 0xA0 } | (((unpacked - 1) >> 16) as u8);
        out.push(control);
        out.extend_from_slice(&(((unpacked - 1) & 0xFFFF) as u16).to_be_bytes());
        out.extend_from_slice(&((packed.len() - 1) as u16).to_be_bytes());
        if first {
            out.push(PROPS);
        }
        out.extend_from_slice(&packed);
        first = false;
        p = to;
    }
    out.push(0);
    (out, lzma2_dict_byte(o.dict))
}

#[allow(dead_code)]
const _: usize = POS_STATES_MAX;
