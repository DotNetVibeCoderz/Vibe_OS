//! Files compressed by macOS (decmpfs), on HFS+ and APFS (since 2026-12-23).
//!
//! Such a file has no contents of its own. An extended attribute,
//! `com.apple.decmpfs`, says how it is packed and how large it is, and holds
//! the packed bytes if they are few; otherwise they are in the resource fork,
//! in blocks of 64 KiB that unpack independently. The packing is zlib (what
//! `ditto` and old systems use), LZVN or LZFSE, all of them unpacked here; or
//! none. A block that would not have become smaller is kept as it is, behind a
//! byte that cannot start a packed one.
//!
//! LZVN is a byte-oriented LZ77: an opcode names a run of literals, the length
//! of a match and its distance. LZFSE adds an entropy coder (finite state
//! entropy, an asymmetric numeral system) over the same three things and the
//! literals; its streams are read backwards.

use alloc::{vec, vec::Vec};

use crate::fs::{le16, le32, le64};

/// Bytes a block unpacks to.
const BLOCK: usize = 64 << 10;

type Res<T> = Result<T, &'static str>;

/// How a compressed file is packed: its `com.apple.decmpfs` attribute.
#[derive(Clone, Debug, PartialEq)]
pub struct Packed {
    kind: u32,
    /// Bytes of the file once unpacked.
    pub size: u64,
    inline: Vec<u8>,
}

#[derive(Clone, Copy, PartialEq)]
enum Method {
    Stored,
    Zlib,
    Lzvn,
    Lzfse,
}

impl Packed {
    pub fn parse(attribute: &[u8]) -> Res<Packed> {
        if attribute.len() < 16 || &attribute[..4] != b"fpmc" {
            return Err("decmpfs: not a compression attribute");
        }
        let packed = Packed { kind: le32(attribute, 4), size: le64(attribute, 8), inline: attribute[16..].to_vec() };
        packed.method()?;
        Ok(packed)
    }

    /// The packing, and whether the blocks are in the resource fork.
    fn method(&self) -> Res<(Method, bool)> {
        Ok(match self.kind {
            1 | 9 => (Method::Stored, false),
            10 => (Method::Stored, true),
            3 => (Method::Zlib, false),
            4 => (Method::Zlib, true),
            7 => (Method::Lzvn, false),
            8 => (Method::Lzvn, true),
            11 => (Method::Lzfse, false),
            12 => (Method::Lzfse, true),
            _ => return Err("decmpfs: a kind of compression that is not known"),
        })
    }

    /// Bytes `offset ..` of the file, at most `len`. `fork` reads the resource
    /// fork. `kept` is the last block unpacked, for whoever reads on from where
    /// they were.
    pub fn read(
        &self,
        offset: u64,
        len: usize,
        kept: &mut Option<(u64, Vec<u8>)>,
        fork: &mut dyn FnMut(u64, usize) -> Res<Vec<u8>>,
    ) -> Res<Vec<u8>> {
        let end = offset.saturating_add(len as u64).min(self.size);
        if offset >= end {
            return Ok(Vec::new());
        }
        let (method, in_fork) = self.method()?;
        if !in_fork {
            if self.size > 16 << 20 {
                return Err("decmpfs: too large to be in an attribute");
            }
            let all = if self.kind == 1 || self.kind == 9 {
                // kind 9 has the byte in front that says so, kind 1 does not
                let skip = (self.kind == 9) as usize;
                self.inline.get(skip..).unwrap_or(&[]).to_vec()
            } else {
                unpack(method, &self.inline, self.size as usize)?
            };
            return Ok(all.get(offset as usize..end as usize).ok_or("decmpfs: shorter than its size")?.to_vec());
        }
        let blocks = self.size.div_ceil(BLOCK as u64);
        let mut out = Vec::with_capacity((end - offset) as usize);
        for n in offset / BLOCK as u64..=(end - 1) / BLOCK as u64 {
            let start = n * BLOCK as u64;
            let size = (self.size - start).min(BLOCK as u64) as usize;
            if kept.as_ref().is_none_or(|(at, _)| *at != n) {
                let (at, packed) = self.place(method, n, blocks, fork)?;
                let block = unpack(method, &fork(at, packed)?, size)?;
                *kept = Some((n, block));
            }
            let block = &kept.as_ref().expect("just unpacked").1;
            if block.len() != size {
                return Err("decmpfs: a block shorter than its size");
            }
            let from = offset.saturating_sub(start) as usize;
            out.extend_from_slice(&block[from..size.min((end - start) as usize)]);
        }
        Ok(out)
    }

    /// Where block `n` is in the resource fork, and its packed size.
    fn place(&self, method: Method, n: u64, blocks: u64, fork: &mut dyn FnMut(u64, usize) -> Res<Vec<u8>>) -> Res<(u64, usize)> {
        let (at, size) = if method == Method::Zlib {
            // An ordinary resource fork with one resource in it. The first
            // word says where the data is; the resource's own size is in
            // front of a count and that many (offset, size).
            let head = fork(0, 4)?;
            if head.len() < 4 {
                return Err("decmpfs: no resource fork");
            }
            let data = u32::from_be_bytes([head[0], head[1], head[2], head[3]]) as u64 + 4;
            let e = fork(data + 4 + n * 8, 8)?;
            if e.len() < 8 || le32(&fork(data, 4)?, 0) as u64 != blocks {
                return Err("decmpfs: a block table that does not fit the file");
            }
            (data + le32(&e, 0) as u64, le32(&e, 4) as u64)
        } else {
            // Where each block starts, and the end of the last. Some tools
            // leave room after the table.
            let e = fork(n * 4, 8)?;
            if e.len() < 8 || (le32(&fork(0, 4)?, 0) as u64) < (blocks + 1) * 4 {
                return Err("decmpfs: a block table that does not fit the file");
            }
            let (a, b) = (le32(&e, 0) as u64, le32(&e, 4) as u64);
            (a, b.checked_sub(a).ok_or("decmpfs: a block that ends before it starts")?)
        };
        if size == 0 || size > 2 * BLOCK as u64 {
            return Err("decmpfs: a packed block of an impossible size");
        }
        Ok((at, size as usize))
    }
}

/// One block, or all of a small file.
fn unpack(method: Method, packed: &[u8], size: usize) -> Res<Vec<u8>> {
    let first = *packed.first().ok_or("decmpfs: an empty block")?;
    let stored = match method {
        Method::Stored => true,
        // no zlib stream has 15 as its method
        Method::Zlib => first & 0x0F == 0x0F,
        // the end of an LZVN stream, which is not how one starts
        Method::Lzvn => first == 0x06,
        // LZFSE's blocks start with a `b`
        Method::Lzfse => first == 0xFF,
    };
    if stored {
        return Ok(packed.get(1..1 + size).ok_or("decmpfs: a stored block shorter than its size")?.to_vec());
    }
    let mut out = Vec::with_capacity(size);
    match method {
        Method::Stored => {}
        Method::Zlib => {
            out = miniz_oxide::inflate::decompress_to_vec_zlib_with_limit(packed, size).map_err(|_| "decmpfs: a damaged zlib block")?
        }
        Method::Lzvn => {
            lzvn(packed, &mut out, size)?;
        }
        Method::Lzfse => lzfse(packed, &mut out, size)?,
    }
    if out.len() != size {
        return Err("decmpfs: a block unpacked to the wrong size");
    }
    Ok(out)
}

/// Appends `len` bytes from `distance` back, which may overlap.
fn copy_back(out: &mut Vec<u8>, distance: usize, len: usize, most: usize) -> Res<()> {
    if distance == 0 || distance > out.len() || out.len() + len > most {
        return Err("lz: a match outside the block");
    }
    let from = out.len() - distance;
    if distance >= len {
        out.extend_from_within(from..from + len);
    } else {
        for i in 0..len {
            out.push(out[from + i]);
        }
    }
    Ok(())
}

/// Unpacks an LZVN stream until its end mark, to at most `most` bytes in all.
fn lzvn(src: &[u8], out: &mut Vec<u8>, most: usize) -> Res<()> {
    const SHORT: &str = "lzvn: the stream ends too early";
    let mut at = 0usize;
    let mut distance = 0usize;
    loop {
        let op = *src.get(at).ok_or(SHORT)?;
        let byte = |i: usize| src.get(at + i).map(|b| *b as usize).ok_or(SHORT);
        // literals, length of the match, and how long the opcode is
        let (literals, length, size) = match op {
            0x06 => return Ok(()),
            0x0E | 0x16 => (0, 0, 1),
            0xE0 => (byte(1)? + 16, 0, 2),
            0xE1..=0xEF => ((op & 15) as usize, 0, 1),
            0xF0 => (0, byte(1)? + 16, 2),
            0xF1..=0xFF => (0, (op & 15) as usize, 1),
            0x70..=0x7F | 0xD0..=0xDF => return Err("lzvn: an opcode that does not exist"),
            // 101LLMMM DDDDDDMM DDDDDDDD
            0xA0..=0xBF => {
                let more = byte(1)? | byte(2)? << 8;
                distance = more >> 2;
                ((op >> 3 & 3) as usize, ((op & 7) as usize) << 2 | more & 3, 3)
            }
            // LLMMM..., with three forms of the distance
            _ => {
                let size = match op & 7 {
                    7 => {
                        distance = byte(1)? | byte(2)? << 8;
                        3
                    }
                    6 if op >= 0x40 => 1, // the one before
                    6 => return Err("lzvn: an opcode that does not exist"),
                    high => {
                        distance = (high as usize) << 8 | byte(1)?;
                        2
                    }
                };
                ((op >> 6) as usize, (op >> 3 & 7) as usize, size)
            }
        };
        // The forms with a distance count their match from three.
        let length = if op < 0xE0 && !matches!(op, 0x0E | 0x16) { length + 3 } else { length };
        at += size;
        if out.len() + literals > most {
            return Err("lzvn: more than fits the block");
        }
        out.extend_from_slice(src.get(at..at + literals).ok_or(SHORT)?);
        at += literals;
        if length != 0 {
            copy_back(out, distance, length, most)?;
        }
    }
}

// -- LZFSE -------------------------------------------------------------------

const L_SYMBOLS: usize = 20;
const M_SYMBOLS: usize = 20;
const D_SYMBOLS: usize = 64;
const LITERALS: usize = 256;
const SYMBOLS: usize = L_SYMBOLS + M_SYMBOLS + D_SYMBOLS + LITERALS;
const L_BITS: [u8; L_SYMBOLS] = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 3, 5, 8];
const M_BITS: [u8; M_SYMBOLS] = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 5, 8, 11];
const SHORT: &str = "lzfse: the stream ends too early";

/// Bits read from the end of a stream towards its start.
struct Backwards<'a> {
    bytes: &'a [u8],
    /// Bits not read yet.
    left: usize,
}

impl<'a> Backwards<'a> {
    /// `spare` is minus how many bits of the last byte are not part of it.
    fn new(bytes: &'a [u8], spare: i32) -> Res<Self> {
        let left = (bytes.len() * 8) as i64 + spare as i64;
        if !(-7..=0).contains(&spare) || left < 0 {
            return Err("lzfse: a damaged header");
        }
        Ok(Backwards { bytes, left: left as usize })
    }

    /// The next `n` bits, at most 32.
    fn pull(&mut self, n: usize) -> Res<usize> {
        self.left = self.left.checked_sub(n).ok_or(SHORT)?;
        let from = self.left / 8;
        let mut word = [0u8; 8];
        let here = &self.bytes[from..(from + 8).min(self.bytes.len())];
        word[..here.len()].copy_from_slice(here);
        Ok((u64::from_le_bytes(word) >> (self.left % 8)) as usize & ((1usize << n) - 1))
    }
}

/// What a decoder does in one state: the symbol is `base` plus `extra` bits,
/// the next state `delta` plus `bits` bits.
#[derive(Clone, Copy, Default)]
struct State {
    bits: u8,
    extra: u8,
    delta: i16,
    base: u32,
}

/// The states of a coder whose symbols have these frequencies.
fn states(count: usize, freq: &[u16], extra: Option<&[u8]>) -> Res<Vec<State>> {
    let mut out = Vec::with_capacity(count);
    let mut base = 0u32;
    for (symbol, &f) in freq.iter().enumerate() {
        let extra_bits = extra.map_or(0, |e| e[symbol]);
        let value = if extra.is_some() { base } else { symbol as u32 };
        base += 1 << extra_bits;
        let f = f as usize;
        if f == 0 {
            continue;
        }
        if out.len() + f > count {
            return Err("lzfse: frequencies that do not add up");
        }
        // so that count <= f << k < 2 * count
        let k = (f as u32).leading_zeros() - (count as u32).leading_zeros();
        let first = ((2 * count) >> k) - f;
        for j in 0..f {
            let (bits, delta) = if j < first {
                (k, ((f + j) << k) as i32 - count as i32)
            } else {
                (k - 1, ((j - first) << (k - 1)) as i32)
            };
            out.push(State { bits: bits as u8, extra: extra_bits, delta: delta as i16, base: value });
        }
    }
    // A coder nothing uses has no frequencies.
    out.resize(count, State::default());
    Ok(out)
}

fn step(table: &[State], state: &mut usize, from: &mut Backwards<'_>) -> Res<u32> {
    let s = table.get(*state).ok_or("lzfse: a state that does not exist")?;
    let pulled = from.pull((s.bits + s.extra) as usize)?;
    *state = (s.delta as i32 + (pulled >> s.extra) as i32) as usize;
    Ok(s.base + (pulled & ((1 << s.extra) - 1)) as u32)
}

/// The frequencies in the header of a block, each in 2 to 14 bits.
fn frequencies(mut src: &[u8]) -> Res<[u16; SYMBOLS]> {
    const BITS: [u8; 16] = [2, 3, 2, 5, 2, 3, 2, 8, 2, 3, 2, 5, 2, 3, 2, 14];
    const VALUE: [u8; 32] = [0, 2, 1, 4, 0, 3, 1, 0, 0, 2, 1, 5, 0, 3, 1, 0, 0, 2, 1, 6, 0, 3, 1, 0, 0, 2, 1, 7, 0, 3, 1, 0];
    let mut out = [0u16; SYMBOLS];
    if src.is_empty() {
        return Ok(out);
    }
    let (mut word, mut have) = (0u32, 0usize);
    for f in &mut out {
        while have + 8 <= 32 {
            let Some((&b, rest)) = src.split_first() else { break };
            word |= (b as u32) << have;
            have += 8;
            src = rest;
        }
        let bits = BITS[(word & 15) as usize] as usize;
        *f = match bits {
            8 => 8 + (word >> 4 & 0xF) as u16,
            14 => 24 + (word >> 4 & 0x3FF) as u16,
            _ => VALUE[(word & 31) as usize] as u16,
        };
        have = have.checked_sub(bits).ok_or(SHORT)?;
        word >>= bits;
    }
    if have >= 8 || !src.is_empty() {
        return Err("lzfse: a damaged header");
    }
    Ok(out)
}

/// Unpacks an LZFSE stream, a sequence of blocks each of its own kind.
fn lzfse(mut src: &[u8], out: &mut Vec<u8>, most: usize) -> Res<()> {
    loop {
        let magic = src.get(..4).ok_or(SHORT)?;
        if magic == b"bvx$" {
            return Ok(());
        }
        if src.len() < 12 {
            return Err(SHORT);
        }
        let raw = le32(src, 4) as usize;
        if out.len() + raw > most {
            return Err("lzfse: more than fits the block");
        }
        let used = match magic {
            b"bvx-" => {
                out.extend_from_slice(src.get(8..8 + raw).ok_or(SHORT)?);
                8 + raw
            }
            b"bvxn" => {
                let packed = le32(src, 8) as usize;
                let before = out.len();
                // its distances never lead out of it
                let mut own = Vec::with_capacity(raw);
                lzvn(src.get(12..12usize.saturating_add(packed)).ok_or(SHORT)?, &mut own, raw)?;
                out.append(&mut own);
                if out.len() != before + raw {
                    return Err("lzfse: a block unpacked to the wrong size");
                }
                12 + packed
            }
            b"bvx2" | b"bvx1" => lzfse_block(src, out, raw)?,
            _ => return Err("lzfse: a block of an unknown kind"),
        };
        src = &src[used..];
    }
}

/// One block with coded literals and matches. Answers how long it was.
fn lzfse_block(src: &[u8], out: &mut Vec<u8>, raw: usize) -> Res<usize> {
    let literal_states: [usize; 4];
    let (header, literals, literal_bytes, literal_spare, matches, match_bytes, match_spare, mut l, mut m, mut d);
    let freq;
    if src[3] == b'2' {
        if src.len() < 32 {
            return Err(SHORT);
        }
        let (a, b, c) = (le64(src, 8), le64(src, 16), le64(src, 24));
        let field = |v: u64, at: u32, n: u32| (v >> at) as usize & ((1usize << n) - 1);
        literals = field(a, 0, 20);
        literal_bytes = field(a, 20, 20);
        matches = field(a, 40, 20);
        literal_spare = field(a, 60, 3) as i32 - 7;
        literal_states = [field(b, 0, 10), field(b, 10, 10), field(b, 20, 10), field(b, 30, 10)];
        match_bytes = field(b, 40, 20);
        match_spare = field(b, 60, 3) as i32 - 7;
        header = c as u32 as usize;
        (l, m, d) = (field(c, 32, 10), field(c, 42, 10), field(c, 52, 10));
        freq = frequencies(src.get(32..header).ok_or(SHORT)?)?;
    } else {
        // the same without the squeezing
        header = 52 + 2 * SYMBOLS;
        if src.len() < header {
            return Err(SHORT);
        }
        literals = le32(src, 12) as usize;
        matches = le32(src, 16) as usize;
        literal_bytes = le32(src, 20) as usize;
        match_bytes = le32(src, 24) as usize;
        literal_spare = le32(src, 28) as i32;
        literal_states = [0, 2, 4, 6].map(|i| le16(src, 32 + i) as usize);
        match_spare = le32(src, 40) as i32;
        (l, m, d) = (le16(src, 44) as usize, le16(src, 46) as usize, le16(src, 48) as usize);
        let mut all = [0u16; SYMBOLS];
        for (i, f) in all.iter_mut().enumerate() {
            *f = le16(src, 50 + 2 * i);
        }
        freq = all;
    }
    if literals > 40_000 || matches > 10_000 {
        return Err("lzfse: a damaged header");
    }
    let (of_l, rest) = freq.split_at(L_SYMBOLS);
    let (of_m, rest) = rest.split_at(M_SYMBOLS);
    let (of_d, of_literals) = rest.split_at(D_SYMBOLS);
    let mut d_bits = [0u8; D_SYMBOLS];
    for (i, b) in d_bits.iter_mut().enumerate() {
        *b = (i / 4) as u8;
    }
    let end = header + literal_bytes + match_bytes;
    let body = src.get(header..end).ok_or(SHORT)?;
    let (literal_stream, match_stream) = body.split_at(literal_bytes);

    // Four coders take turns, so that a processor can run them side by side.
    let table = states(1024, of_literals, None)?;
    let mut from = Backwards::new(literal_stream, literal_spare)?;
    let mut state = literal_states;
    let mut text = vec![0u8; literals.next_multiple_of(4)];
    for four in text.chunks_exact_mut(4) {
        for (byte, s) in four.iter_mut().zip(&mut state) {
            *byte = step(&table, s, &mut from)? as u8;
        }
    }

    let (table_l, table_m, table_d) =
        (states(64, of_l, Some(&L_BITS))?, states(64, of_m, Some(&M_BITS))?, states(256, of_d, Some(&d_bits))?);
    let mut from = Backwards::new(match_stream, match_spare)?;
    let most = out.len() + raw;
    let mut text = &text[..];
    let mut distance = 0usize;
    for _ in 0..matches {
        let run = step(&table_l, &mut l, &mut from)? as usize;
        let length = step(&table_m, &mut m, &mut from)? as usize;
        let new = step(&table_d, &mut d, &mut from)? as usize;
        if new != 0 {
            distance = new;
        }
        if run > text.len() || out.len() + run > most {
            return Err("lzfse: more literals than there are");
        }
        let (now, later) = text.split_at(run);
        out.extend_from_slice(now);
        text = later;
        if length != 0 {
            copy_back(out, distance, length, most)?;
        }
    }
    if out.len() != most {
        return Err("lzfse: a block unpacked to the wrong size");
    }
    Ok(end)
}
