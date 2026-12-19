//! LZMA / LZMA2 decoder (7z, xz, zip method 14), after the LZMA SDK's
//! specification. Output goes into one growing buffer, which is also the
//! dictionary: archives are decoded whole, in memory.

use alloc::string::String;
use alloc::vec;
use alloc::vec::Vec;

const PROB_INIT: u16 = 1024;
pub(crate) const STATES: usize = 12;
pub(crate) const POS_STATES_MAX: usize = 16;
pub(crate) const END_POS_MODEL: u32 = 14;
pub(crate) const FULL_DISTANCES: usize = 128;
pub(crate) const MATCH_MIN: usize = 2;

struct RangeDec<'a> {
    data: &'a [u8],
    pos: usize,
    range: u32,
    code: u32,
    overrun: bool,
}

impl<'a> RangeDec<'a> {
    fn new(data: &'a [u8]) -> Result<Self, String> {
        if data.len() < 5 || data[0] != 0 {
            return Err(String::from("aliran LZMA rusak (awal)"));
        }
        let code = u32::from_be_bytes([data[1], data[2], data[3], data[4]]);
        Ok(RangeDec { data, pos: 5, range: 0xFFFF_FFFF, code, overrun: false })
    }

    #[inline]
    fn next(&mut self) -> u8 {
        match self.data.get(self.pos) {
            Some(&b) => {
                self.pos += 1;
                b
            }
            None => {
                self.overrun = true;
                0
            }
        }
    }

    #[inline]
    fn normalize(&mut self) {
        if self.range < 1 << 24 {
            self.range <<= 8;
            self.code = (self.code << 8) | self.next() as u32;
        }
    }

    #[inline]
    fn bit(&mut self, p: &mut u16) -> u32 {
        let bound = (self.range >> 11) * *p as u32;
        let b = if self.code < bound {
            self.range = bound;
            *p += (2048 - *p) >> 5;
            0
        } else {
            self.range -= bound;
            self.code -= bound;
            *p -= *p >> 5;
            1
        };
        self.normalize();
        b
    }

    fn direct(&mut self, n: u32) -> u32 {
        let mut r = 0;
        for _ in 0..n {
            self.range >>= 1;
            let t = if self.code >= self.range {
                self.code -= self.range;
                1
            } else {
                0
            };
            r = (r << 1) | t;
            self.normalize();
        }
        r
    }

    fn tree(&mut self, probs: &mut [u16], bits: u32) -> u32 {
        let mut m = 1usize;
        for _ in 0..bits {
            m = (m << 1) | self.bit(&mut probs[m]) as usize;
        }
        (m - (1 << bits)) as u32
    }

    fn tree_rev(&mut self, probs: &mut [u16], base: usize, bits: u32) -> u32 {
        let mut m = 1usize;
        let mut r = 0;
        for i in 0..bits {
            let b = self.bit(&mut probs[base + m]);
            m = (m << 1) | b as usize;
            r |= b << i;
        }
        r
    }
}

#[derive(Clone)]
pub(crate) struct LenProbs {
    pub choice: u16,
    pub choice2: u16,
    pub low: [[u16; 8]; POS_STATES_MAX],
    pub mid: [[u16; 8]; POS_STATES_MAX],
    pub high: [u16; 256],
}

impl LenProbs {
    pub fn new() -> Self {
        LenProbs { choice: PROB_INIT, choice2: PROB_INIT, low: [[PROB_INIT; 8]; POS_STATES_MAX], mid: [[PROB_INIT; 8]; POS_STATES_MAX], high: [PROB_INIT; 256] }
    }
    fn decode(&mut self, rc: &mut RangeDec, ps: usize) -> usize {
        if rc.bit(&mut self.choice) == 0 {
            return rc.tree(&mut self.low[ps], 3) as usize;
        }
        if rc.bit(&mut self.choice2) == 0 {
            return 8 + rc.tree(&mut self.mid[ps], 3) as usize;
        }
        16 + rc.tree(&mut self.high, 8) as usize
    }
}

/// The adaptive model shared by the decoder and the encoder.
#[derive(Clone)]
pub(crate) struct Model {
    pub lc: u32,
    pub lp: u32,
    pub pb: u32,
    pub literal: Vec<u16>,
    pub is_match: [u16; STATES * POS_STATES_MAX],
    pub is_rep: [u16; STATES],
    pub is_rep_g0: [u16; STATES],
    pub is_rep_g1: [u16; STATES],
    pub is_rep_g2: [u16; STATES],
    pub is_rep0_long: [u16; STATES * POS_STATES_MAX],
    pub pos_slot: [[u16; 64]; 4],
    pub pos_special: [u16; 1 + FULL_DISTANCES - END_POS_MODEL as usize],
    pub align: [u16; 16],
    pub len: LenProbs,
    pub rep_len: LenProbs,
    pub state: usize,
    pub reps: [u32; 4],
}

impl Model {
    pub fn new(lc: u32, lp: u32, pb: u32) -> Self {
        Model {
            lc,
            lp,
            pb,
            literal: vec![PROB_INIT; 0x300 << (lc + lp)],
            is_match: [PROB_INIT; STATES * POS_STATES_MAX],
            is_rep: [PROB_INIT; STATES],
            is_rep_g0: [PROB_INIT; STATES],
            is_rep_g1: [PROB_INIT; STATES],
            is_rep_g2: [PROB_INIT; STATES],
            is_rep0_long: [PROB_INIT; STATES * POS_STATES_MAX],
            pos_slot: [[PROB_INIT; 64]; 4],
            pos_special: [PROB_INIT; 1 + FULL_DISTANCES - END_POS_MODEL as usize],
            align: [PROB_INIT; 16],
            len: LenProbs::new(),
            rep_len: LenProbs::new(),
            state: 0,
            reps: [0; 4],
        }
    }

    /// Properties byte (lc + lp*9 + pb*45) -> (lc, lp, pb).
    pub fn props(b: u8) -> Result<(u32, u32, u32), String> {
        if b >= 9 * 5 * 5 {
            return Err(String::from("sifat LZMA tidak sah"));
        }
        let b = b as u32;
        Ok((b % 9, (b / 9) % 5, b / 45))
    }

    fn decode_distance(&mut self, rc: &mut RangeDec, len: usize) -> u32 {
        let ls = len.min(3);
        let slot = rc.tree(&mut self.pos_slot[ls], 6);
        if slot < 4 {
            return slot;
        }
        let direct = (slot >> 1) - 1;
        let mut dist = (2 | (slot & 1)) << direct;
        if slot < END_POS_MODEL {
            dist += rc.tree_rev(&mut self.pos_special, (dist - slot) as usize, direct);
        } else {
            dist += rc.direct(direct - 4) << 4;
            dist += rc.tree_rev(&mut self.align, 0, 4);
        }
        dist
    }

    /// Decode from `packed` into `out` until it holds `limit` bytes (or an
    /// end marker, when `limit` is None). `dict_start` = the first byte of
    /// the current dictionary. Returns the input consumed.
    pub fn decode(&mut self, packed: &[u8], out: &mut Vec<u8>, dict_start: usize, limit: Option<usize>) -> Result<usize, String> {
        let mut rc = RangeDec::new(packed)?;
        let pb_mask = (1usize << self.pb) - 1;
        let lp_mask = (1usize << self.lp) - 1;
        let lc = self.lc;
        loop {
            if let Some(l) = limit {
                if out.len() >= l {
                    break;
                }
            }
            if rc.overrun {
                return Err(String::from("aliran LZMA terpotong"));
            }
            let pos = out.len() - dict_start;
            let ps = pos & pb_mask;
            let st = self.state;
            if rc.bit(&mut self.is_match[(st << 4) + ps]) == 0 {
                let prev = if pos > 0 { out[out.len() - 1] } else { 0 };
                let ls = ((pos & lp_mask) << lc) + ((prev as usize) >> (8 - lc));
                let probs = &mut self.literal[0x300 * ls..0x300 * ls + 0x300];
                let mut sym = 1usize;
                if st >= 7 {
                    let r0 = self.reps[0] as usize;
                    let mut mb = out[out.len() - r0 - 1] as usize;
                    loop {
                        let mbit = (mb >> 7) & 1;
                        mb <<= 1;
                        let b = rc.bit(&mut probs[0x100 + (mbit << 8) + sym]) as usize;
                        sym = (sym << 1) | b;
                        if mbit != b || sym >= 0x100 {
                            break;
                        }
                    }
                }
                while sym < 0x100 {
                    sym = (sym << 1) | rc.bit(&mut probs[sym]) as usize;
                }
                out.push(sym as u8);
                self.state = if st < 4 { 0 } else if st < 10 { st - 3 } else { st - 6 };
                continue;
            }
            let len;
            if rc.bit(&mut self.is_rep[st]) == 1 {
                if pos == 0 {
                    return Err(String::from("aliran LZMA rusak (rep di awal)"));
                }
                if rc.bit(&mut self.is_rep_g0[st]) == 0 {
                    if rc.bit(&mut self.is_rep0_long[(st << 4) + ps]) == 0 {
                        self.state = if st < 7 { 9 } else { 11 };
                        let b = out[out.len() - self.reps[0] as usize - 1];
                        out.push(b);
                        continue;
                    }
                } else {
                    let dist;
                    if rc.bit(&mut self.is_rep_g1[st]) == 0 {
                        dist = self.reps[1];
                    } else {
                        if rc.bit(&mut self.is_rep_g2[st]) == 0 {
                            dist = self.reps[2];
                        } else {
                            dist = self.reps[3];
                            self.reps[3] = self.reps[2];
                        }
                        self.reps[2] = self.reps[1];
                    }
                    self.reps[1] = self.reps[0];
                    self.reps[0] = dist;
                }
                len = self.rep_len.decode(&mut rc, ps);
                self.state = if st < 7 { 8 } else { 11 };
            } else {
                self.reps[3] = self.reps[2];
                self.reps[2] = self.reps[1];
                self.reps[1] = self.reps[0];
                len = self.len.decode(&mut rc, ps);
                self.state = if st < 7 { 7 } else { 10 };
                let d = self.decode_distance(&mut rc, len);
                if d == 0xFFFF_FFFF {
                    break; // end marker
                }
                self.reps[0] = d;
            }
            let d = self.reps[0] as usize;
            if d >= pos {
                return Err(String::from("aliran LZMA rusak (jarak di luar kamus)"));
            }
            let mut n = len + MATCH_MIN;
            if let Some(l) = limit {
                n = n.min(l - out.len());
            }
            let from = out.len() - d - 1;
            for k in 0..n {
                let b = out[from + k];
                out.push(b);
            }
        }
        if rc.overrun {
            return Err(String::from("aliran LZMA terpotong"));
        }
        Ok(rc.pos)
    }
}

/// An LZMA stream with 5 header bytes in `props` (properties + dictionary size).
pub fn decode_lzma(props: &[u8], packed: &[u8], size: Option<usize>) -> Result<Vec<u8>, String> {
    if props.len() < 5 {
        return Err(String::from("sifat LZMA terlalu pendek"));
    }
    let (lc, lp, pb) = Model::props(props[0])?;
    let mut m = Model::new(lc, lp, pb);
    let mut out = Vec::with_capacity(size.unwrap_or(packed.len() * 3).min(1 << 30));
    m.decode(packed, &mut out, 0, size)?;
    if let Some(s) = size {
        if out.len() != s {
            return Err(String::from("aliran LZMA berakhir sebelum waktunya"));
        }
    }
    Ok(out)
}

/// An LZMA2 stream; returns the output and the input consumed (to the end byte).
pub fn decode_lzma2(data: &[u8], size_hint: usize) -> Result<(Vec<u8>, usize), String> {
    let mut out: Vec<u8> = Vec::with_capacity(size_hint.min(1 << 30));
    let mut model: Option<Model> = None;
    let mut dict_start = 0usize;
    let mut i = 0usize;
    let mut need_dict = true;
    loop {
        let Some(&c) = data.get(i) else { return Err(String::from("aliran LZMA2 terpotong")) };
        i += 1;
        if c == 0 {
            return Ok((out, i));
        }
        if c == 1 || c == 2 {
            if data.len() < i + 2 {
                return Err(String::from("aliran LZMA2 terpotong"));
            }
            let n = u16::from_be_bytes([data[i], data[i + 1]]) as usize + 1;
            i += 2;
            if c == 1 {
                dict_start = out.len();
                need_dict = false;
            } else if need_dict {
                return Err(String::from("aliran LZMA2 rusak (tanpa kamus)"));
            }
            if data.len() < i + n {
                return Err(String::from("aliran LZMA2 terpotong"));
            }
            out.extend_from_slice(&data[i..i + n]);
            i += n;
            continue;
        }
        if c < 0x80 {
            return Err(String::from("aliran LZMA2 rusak (kendali)"));
        }
        if data.len() < i + 4 {
            return Err(String::from("aliran LZMA2 terpotong"));
        }
        let unpacked = (((c & 0x1F) as usize) << 16) + u16::from_be_bytes([data[i], data[i + 1]]) as usize + 1;
        let packed = u16::from_be_bytes([data[i + 2], data[i + 3]]) as usize + 1;
        i += 4;
        let reset = (c >> 5) & 3;
        if reset == 3 {
            dict_start = out.len();
            need_dict = false;
        } else if need_dict {
            return Err(String::from("aliran LZMA2 rusak (tanpa kamus)"));
        }
        if reset >= 2 {
            let Some(&p) = data.get(i) else { return Err(String::from("aliran LZMA2 terpotong")) };
            i += 1;
            let (lc, lp, pb) = Model::props(p)?;
            if lc + lp > 4 {
                return Err(String::from("sifat LZMA2 tidak sah"));
            }
            model = Some(Model::new(lc, lp, pb));
        } else if reset == 1 {
            let m = model.as_ref().ok_or_else(|| String::from("aliran LZMA2 rusak (tanpa sifat)"))?;
            model = Some(Model::new(m.lc, m.lp, m.pb));
        }
        let m = model.as_mut().ok_or_else(|| String::from("aliran LZMA2 rusak (tanpa sifat)"))?;
        if data.len() < i + packed {
            return Err(String::from("aliran LZMA2 terpotong"));
        }
        let target = out.len() + unpacked;
        m.decode(&data[i..i + packed], &mut out, dict_start, Some(target))?;
        if out.len() != target {
            return Err(String::from("potongan LZMA2 berakhir sebelum waktunya"));
        }
        i += packed;
    }
}

/// LZMA2 dictionary-size byte -> bytes.
pub fn lzma2_dict(b: u8) -> u64 {
    if b >= 40 {
        return u64::MAX;
    }
    (2 | (b as u64 & 1)) << (b / 2 + 11)
}
