//! 7z: read (Copy, LZMA, LZMA2, Deflate, and BCJ x86 in front of one of
//! those; encoded headers; empty files and folders) and write (one solid
//! LZMA folder). Not read: BCJ2, PPMd, BZip2, AES (encrypted) -- reported
//! per member, not guessed.

use super::crc::crc32;
use super::{bzip2, filetime_to_unix, inflate_into, lzma, lzma_enc, rd32, rd64, safe_name, short, unix_to_filetime, unsupported, Entry, Extracted, Input};
use alloc::format;
use alloc::string::String;
use alloc::vec;
use alloc::vec::Vec;

const SIG: [u8; 6] = [b'7', b'z', 0xBC, 0xAF, 0x27, 0x1C];

mod id {
    pub const END: u64 = 0x00;
    pub const HEADER: u64 = 0x01;
    pub const ARCHIVE_PROPS: u64 = 0x02;
    pub const ADDITIONAL: u64 = 0x03;
    pub const MAIN_STREAMS: u64 = 0x04;
    pub const FILES: u64 = 0x05;
    pub const PACK_INFO: u64 = 0x06;
    pub const UNPACK_INFO: u64 = 0x07;
    pub const SUBSTREAMS: u64 = 0x08;
    pub const SIZE: u64 = 0x09;
    pub const CRC: u64 = 0x0A;
    pub const FOLDER: u64 = 0x0B;
    pub const CODERS_UNPACK_SIZE: u64 = 0x0C;
    pub const NUM_UNPACK_STREAM: u64 = 0x0D;
    pub const EMPTY_STREAM: u64 = 0x0E;
    pub const EMPTY_FILE: u64 = 0x0F;
    pub const NAME: u64 = 0x11;
    pub const MTIME: u64 = 0x14;
    pub const ATTRIBUTES: u64 = 0x15;
    pub const ENCODED_HEADER: u64 = 0x17;
}

struct R<'a> {
    d: &'a [u8],
    p: usize,
}

impl<'a> R<'a> {
    fn byte(&mut self) -> Result<u8, String> {
        let b = *self.d.get(self.p).ok_or_else(|| short("7z (header)"))?;
        self.p += 1;
        Ok(b)
    }
    fn num(&mut self) -> Result<u64, String> {
        let first = self.byte()?;
        let mut mask = 0x80u8;
        let mut v = 0u64;
        for i in 0..8 {
            if first & mask == 0 {
                let high = (first & mask.wrapping_sub(1)) as u64;
                return Ok(v | (high << (8 * i)));
            }
            v |= (self.byte()? as u64) << (8 * i);
            mask >>= 1;
        }
        Ok(v)
    }
    fn u32(&mut self) -> Result<u32, String> {
        if self.p + 4 > self.d.len() {
            return Err(short("7z (header)"));
        }
        let v = rd32(self.d, self.p);
        self.p += 4;
        Ok(v)
    }
    fn u64(&mut self) -> Result<u64, String> {
        if self.p + 8 > self.d.len() {
            return Err(short("7z (header)"));
        }
        let v = rd64(self.d, self.p);
        self.p += 8;
        Ok(v)
    }
    fn bits(&mut self, n: usize) -> Result<Vec<bool>, String> {
        let mut v = Vec::with_capacity(n);
        let mut cur = 0u8;
        for i in 0..n {
            if i % 8 == 0 {
                cur = self.byte()?;
            }
            v.push(cur & (0x80 >> (i % 8)) != 0);
        }
        Ok(v)
    }
    fn defined(&mut self, n: usize) -> Result<Vec<bool>, String> {
        if self.byte()? != 0 {
            Ok(vec![true; n])
        } else {
            self.bits(n)
        }
    }
    fn digests(&mut self, n: usize) -> Result<Vec<Option<u32>>, String> {
        let def = self.defined(n)?;
        let mut v = Vec::with_capacity(n);
        for d in def {
            v.push(if d { Some(self.u32()?) } else { None });
        }
        Ok(v)
    }
    fn skip(&mut self, n: u64) -> Result<(), String> {
        let n = n as usize;
        if self.p + n > self.d.len() {
            return Err(short("7z (header)"));
        }
        self.p += n;
        Ok(())
    }
}

#[derive(Clone)]
struct Coder {
    id: Vec<u8>,
    props: Vec<u8>,
    ins: usize,
    outs: usize,
}

#[derive(Clone, Default)]
struct Folder {
    coders: Vec<Coder>,
    bind: Vec<(usize, usize)>, // (in index, out index)
    packed: Vec<usize>,        // in indices fed by pack streams
    sizes: Vec<u64>,           // per out stream
    crc: Option<u32>,
}

impl Folder {
    fn total_outs(&self) -> usize {
        self.coders.iter().map(|c| c.outs).sum()
    }
    /// The final output: the out stream no bind pair consumes.
    fn main_out(&self) -> usize {
        (0..self.total_outs()).find(|o| !self.bind.iter().any(|b| b.1 == *o)).unwrap_or(0)
    }
    fn size(&self) -> u64 {
        self.sizes.get(self.main_out()).copied().unwrap_or(0)
    }
}

#[derive(Default)]
struct Streams {
    pack_pos: u64,
    pack_sizes: Vec<u64>,
    folders: Vec<Folder>,
    // per folder: sizes and CRCs of its files' streams
    sub_sizes: Vec<Vec<u64>>,
    sub_crcs: Vec<Vec<Option<u32>>>,
}

fn method_name(id: &[u8]) -> &'static str {
    match id {
        [0x00] => "copy",
        [0x03, 0x01, 0x01] => "lzma",
        [0x21] => "lzma2",
        [0x04, 0x01, 0x08] => "deflate",
        [0x03, 0x03, 0x01, 0x03] => "bcj",
        [0x03, 0x03, 0x01, 0x1B] => "bcj2",
        [0x03, 0x04, 0x01] => "ppmd",
        [0x04, 0x02, 0x02] => "bzip2",
        [0x06, 0xF1, 0x07, 0x01] => "aes",
        [0x03] => "delta",
        _ => "?",
    }
}

fn read_folder(r: &mut R) -> Result<Folder, String> {
    let mut f = Folder::default();
    let nc = r.num()? as usize;
    if nc == 0 || nc > 8 {
        return Err(short("7z (folder)"));
    }
    for _ in 0..nc {
        let flag = r.byte()?;
        let mut idv = Vec::new();
        for _ in 0..(flag & 0x0F) {
            idv.push(r.byte()?);
        }
        let (ins, outs) = if flag & 0x10 != 0 { (r.num()? as usize, r.num()? as usize) } else { (1, 1) };
        let mut props = Vec::new();
        if flag & 0x20 != 0 {
            let ps = r.num()? as usize;
            for _ in 0..ps {
                props.push(r.byte()?);
            }
        }
        f.coders.push(Coder { id: idv, props, ins, outs });
    }
    let tin: usize = f.coders.iter().map(|c| c.ins).sum();
    let tout = f.total_outs();
    for _ in 0..tout.saturating_sub(1) {
        let i = r.num()? as usize;
        let o = r.num()? as usize;
        f.bind.push((i, o));
    }
    let np = tin.saturating_sub(f.bind.len());
    if np == 1 {
        let free = (0..tin).find(|i| !f.bind.iter().any(|b| b.0 == *i)).unwrap_or(0);
        f.packed.push(free);
    } else {
        for _ in 0..np {
            f.packed.push(r.num()? as usize);
        }
    }
    Ok(f)
}

fn read_streams(r: &mut R) -> Result<Streams, String> {
    let mut s = Streams::default();
    loop {
        match r.num()? {
            id::END => break,
            id::PACK_INFO => {
                s.pack_pos = r.num()?;
                let n = r.num()? as usize;
                loop {
                    match r.num()? {
                        id::END => break,
                        id::SIZE => {
                            for _ in 0..n {
                                let v = r.num()?;
                                s.pack_sizes.push(v);
                            }
                        }
                        id::CRC => {
                            r.digests(n)?;
                        }
                        _ => return Err(short("7z (PackInfo)")),
                    }
                }
            }
            id::UNPACK_INFO => {
                if r.num()? != id::FOLDER {
                    return Err(short("7z (UnpackInfo)"));
                }
                let n = r.num()? as usize;
                if r.byte()? != 0 {
                    return Err(String::from("7z: folder eksternal belum didukung"));
                }
                for _ in 0..n {
                    let f = read_folder(r)?;
                    s.folders.push(f);
                }
                loop {
                    match r.num()? {
                        id::END => break,
                        id::CODERS_UNPACK_SIZE => {
                            for f in s.folders.iter_mut() {
                                for _ in 0..f.total_outs() {
                                    let v = r.num()?;
                                    f.sizes.push(v);
                                }
                            }
                        }
                        id::CRC => {
                            let c = r.digests(s.folders.len())?;
                            for (f, c) in s.folders.iter_mut().zip(c) {
                                f.crc = c;
                            }
                        }
                        _ => return Err(short("7z (UnpackInfo)")),
                    }
                }
            }
            id::SUBSTREAMS => read_substreams(r, &mut s)?,
            _ => return Err(short("7z (StreamsInfo)")),
        }
    }
    if s.sub_sizes.is_empty() {
        s.sub_sizes = s.folders.iter().map(|f| vec![f.size()]).collect();
        s.sub_crcs = s.folders.iter().map(|f| vec![f.crc]).collect();
    }
    Ok(s)
}

fn read_substreams(r: &mut R, s: &mut Streams) -> Result<(), String> {
    let nf = s.folders.len();
    let mut counts = vec![1usize; nf];
    let mut t = r.num()?;
    if t == id::NUM_UNPACK_STREAM {
        for c in counts.iter_mut() {
            *c = r.num()? as usize;
        }
        t = r.num()?;
    }
    s.sub_sizes = Vec::new();
    for (i, f) in s.folders.iter().enumerate() {
        let mut v = Vec::new();
        if counts[i] > 0 {
            let mut sum = 0u64;
            if t == id::SIZE {
                for _ in 1..counts[i] {
                    let x = r.num()?;
                    sum += x;
                    v.push(x);
                }
            }
            v.push(f.size().saturating_sub(sum));
        }
        s.sub_sizes.push(v);
    }
    if t == id::SIZE {
        t = r.num()?;
    }
    // CRCs are already known for one-stream folders with a folder CRC
    let mut need = 0;
    for (i, f) in s.folders.iter().enumerate() {
        if !(counts[i] == 1 && f.crc.is_some()) {
            need += counts[i];
        }
    }
    let mut got: Vec<Option<u32>> = vec![None; need];
    loop {
        match t {
            id::END => break,
            id::CRC => got = r.digests(need)?,
            _ => return Err(short("7z (SubStreams)")),
        }
        t = r.num()?;
    }
    let mut k = 0;
    s.sub_crcs = Vec::new();
    for (i, f) in s.folders.iter().enumerate() {
        if counts[i] == 1 && f.crc.is_some() {
            s.sub_crcs.push(vec![f.crc]);
        } else {
            let mut v = Vec::new();
            for _ in 0..counts[i] {
                v.push(got.get(k).copied().flatten());
                k += 1;
            }
            s.sub_crcs.push(v);
        }
    }
    Ok(())
}

/// Why a folder cannot be decoded, or None.
fn folder_problem(f: &Folder) -> Option<&'static str> {
    let names: Vec<&str> = f.coders.iter().map(|c| method_name(&c.id)).collect();
    if names.contains(&"aes") {
        return Some("terenkripsi (kata sandi)");
    }
    let known = names.iter().all(|n| matches!(*n, "copy" | "lzma" | "lzma2" | "deflate" | "bzip2" | "bcj"));
    if !known || chain(f).is_none() {
        return Some("metode 7z belum didukung (BCJ2, PPMd, ...)");
    }
    None
}

/// The order to run a folder's coders in: one-in one-out coders linked by
/// bind pairs, from the one the pack stream feeds to the one whose output
/// is the folder's. (With such coders, in / out index i = coder i.)
fn chain(f: &Folder) -> Option<Vec<usize>> {
    if f.coders.iter().any(|c| c.ins != 1 || c.outs != 1) || f.packed.len() != 1 {
        return None;
    }
    let mut order = vec![*f.packed.first()?];
    while order.len() < f.coders.len() {
        let cur = *order.last()?;
        let next = f.bind.iter().find(|b| b.1 == cur)?.0;
        if order.contains(&next) {
            return None;
        }
        order.push(next);
    }
    if *order.last()? != f.main_out() {
        return None;
    }
    Some(order)
}

fn run_coder(c: &Coder, input: &[u8], size: u64) -> Result<Vec<u8>, String> {
    let size = size as usize;
    match method_name(&c.id) {
        "copy" => Ok(input.to_vec()),
        "lzma" => lzma::decode_lzma(&c.props, input, Some(size)),
        "lzma2" => Ok(lzma::decode_lzma2(input, size)?.0),
        "deflate" => {
            let mut v = Vec::with_capacity(size);
            inflate_into(input, &mut v, size)?;
            Ok(v)
        }
        "bzip2" => bzip2::decode(input),
        "bcj" => {
            let mut v = input.to_vec();
            bcj_x86_decode(&mut v);
            Ok(v)
        }
        _ => Err(String::from("7z: metode belum didukung")),
    }
}

fn decode_folder(f: &Folder, pack: &[u8]) -> Result<Vec<u8>, String> {
    if let Some(p) = folder_problem(f) {
        return Err(format!("7z: {}", p));
    }
    if f.sizes.len() < f.coders.len() {
        return Err(short("7z (ukuran)"));
    }
    let order = chain(f).ok_or_else(|| short("7z (rantai coder)"))?;
    let mut out = pack.to_vec();
    for c in order {
        out = run_coder(&f.coders[c], &out, f.sizes[c])?;
    }
    if out.len() as u64 != f.size() {
        return Err(String::from("7z: ukuran hasil tidak cocok"));
    }
    if let Some(c) = f.crc {
        if crc32(&out) != c {
            return Err(String::from("7z: data rusak (CRC tidak cocok)"));
        }
    }
    Ok(out)
}

fn pack_slices<'a>(d: &'a [u8], s: &Streams) -> Result<Vec<&'a [u8]>, String> {
    let mut v = Vec::new();
    let mut at = 32usize.checked_add(s.pack_pos as usize).ok_or_else(|| short("7z"))?;
    let mut k = 0;
    for f in &s.folders {
        let n = f.packed.len();
        let len: u64 = s.pack_sizes.get(k..k + n).ok_or_else(|| short("7z"))?.iter().sum();
        let end = at.checked_add(len as usize).filter(|e| *e <= d.len()).ok_or_else(|| short("7z (data)"))?;
        v.push(&d[at..end]);
        at = end;
        k += n;
    }
    Ok(v)
}

#[derive(Default)]
struct Files {
    n: usize,
    names: Vec<String>,
    empty_stream: Vec<bool>,
    empty_file: Vec<bool>,
    mtimes: Vec<Option<u64>>,
    attrs: Vec<Option<u32>>,
}

fn read_files(r: &mut R, header: &[u8]) -> Result<Files, String> {
    let mut f = Files { n: r.num()? as usize, ..Default::default() };
    loop {
        let t = r.num()?;
        if t == id::END {
            break;
        }
        let sz = r.num()?;
        let next = r.p.checked_add(sz as usize).filter(|e| *e <= header.len()).ok_or_else(|| short("7z (FilesInfo)"))?;
        match t {
            id::EMPTY_STREAM => f.empty_stream = r.bits(f.n)?,
            id::EMPTY_FILE => {
                let ne = f.empty_stream.iter().filter(|b| **b).count();
                f.empty_file = r.bits(ne)?;
            }
            id::NAME => {
                if r.byte()? != 0 {
                    return Err(String::from("7z: nama eksternal belum didukung"));
                }
                let mut units: Vec<u16> = Vec::new();
                while r.p + 1 < next {
                    let u = u16::from_le_bytes([header[r.p], header[r.p + 1]]);
                    r.p += 2;
                    if u == 0 {
                        f.names.push(String::from_utf16_lossy(&units));
                        units.clear();
                    } else {
                        units.push(u);
                    }
                }
            }
            id::MTIME => {
                let def = r.defined(f.n)?;
                if r.byte()? == 0 {
                    for dd in def {
                        f.mtimes.push(if dd { Some(filetime_to_unix(r.u64()?)) } else { None });
                    }
                }
            }
            id::ATTRIBUTES => {
                let def = r.defined(f.n)?;
                if r.byte()? == 0 {
                    for dd in def {
                        f.attrs.push(if dd { Some(r.u32()?) } else { None });
                    }
                }
            }
            _ => {}
        }
        r.p = next;
    }
    Ok(f)
}

pub fn read(d: &[u8], with_data: bool) -> Result<Vec<Extracted>, String> {
    if d.len() < 32 || d[..6] != SIG {
        return Err(short("7z"));
    }
    if crc32(&d[12..32]) != rd32(d, 8) {
        return Err(String::from("7z: header awal rusak"));
    }
    let off = rd64(d, 12) as usize;
    let size = rd64(d, 20) as usize;
    let hcrc = rd32(d, 28);
    if size == 0 {
        return Ok(Vec::new());
    }
    let start = 32usize.checked_add(off).ok_or_else(|| short("7z"))?;
    let end = start.checked_add(size).filter(|e| *e <= d.len()).ok_or_else(|| short("7z (header)"))?;
    if crc32(&d[start..end]) != hcrc {
        return Err(String::from("7z: header rusak (CRC tidak cocok)"));
    }
    let mut header: Vec<u8> = d[start..end].to_vec();
    // an encoded header: a folder whose output is the real header
    for _ in 0..4 {
        let mut r = R { d: &header, p: 0 };
        match r.num()? {
            id::HEADER => break,
            id::ENCODED_HEADER => {
                let s = read_streams(&mut r)?;
                let packs = pack_slices(d, &s)?;
                let f = s.folders.first().ok_or_else(|| short("7z"))?;
                header = decode_folder(f, packs[0])?;
            }
            _ => return Err(short("7z (header)")),
        }
    }
    let mut r = R { d: &header, p: 1 };
    let mut streams = Streams::default();
    let mut files = Files::default();
    loop {
        match r.num()? {
            id::END => break,
            id::ARCHIVE_PROPS => loop {
                let t = r.num()?;
                if t == 0 {
                    break;
                }
                let n = r.num()?;
                r.skip(n)?;
            },
            id::ADDITIONAL => {
                read_streams(&mut r)?;
            }
            id::MAIN_STREAMS => streams = read_streams(&mut r)?,
            id::FILES => files = read_files(&mut r, &header)?,
            _ => return Err(short("7z (header)")),
        }
    }
    let packs = if streams.folders.is_empty() { Vec::new() } else { pack_slices(d, &streams)? };
    let mut out = Vec::new();
    let mut fi = 0usize; // folder
    let mut si = 0usize; // stream within the folder
    let mut folder_data: Option<Result<Vec<u8>, String>> = None;
    let mut folder_off = 0usize;
    let mut empty_k = 0usize;
    for i in 0..files.n {
        let name = files.names.get(i).cloned().unwrap_or_default();
        let is_empty = files.empty_stream.get(i).copied().unwrap_or(false);
        let attr = files.attrs.get(i).copied().flatten().unwrap_or(0);
        let mut e = Entry { name: safe_name(&name), mtime: files.mtimes.get(i).copied().flatten().unwrap_or(0), supported: true, ..Default::default() };
        if is_empty {
            let file = files.empty_file.get(empty_k).copied().unwrap_or(false);
            empty_k += 1;
            e.dir = !file || attr & 0x10 != 0;
            e.method = String::from("store");
            out.push(Extracted { entry: e, data: Vec::new() });
            continue;
        }
        while fi < streams.folders.len() && si >= streams.sub_sizes[fi].len() {
            fi += 1;
            si = 0;
            folder_data = None;
            folder_off = 0;
        }
        let f = streams.folders.get(fi).ok_or_else(|| short("7z (berkas tanpa data)"))?;
        e.size = streams.sub_sizes[fi][si];
        e.method = match chain(f) {
            Some(o) => o.iter().rev().map(|c| method_name(&f.coders[*c].id)).collect::<Vec<_>>().join("+"),
            None => f.coders.iter().map(|c| method_name(&c.id)).collect::<Vec<_>>().join("+"),
        };
        if let Some(p) = folder_problem(f) {
            e = unsupported(e, p);
        }
        let mut data = Vec::new();
        if with_data && e.supported {
            if folder_data.is_none() {
                folder_data = Some(decode_folder(f, packs[fi]));
            }
            match folder_data.as_ref().unwrap() {
                Ok(all) => {
                    let end = folder_off + e.size as usize;
                    if end > all.len() {
                        return Err(short("7z"));
                    }
                    data = all[folder_off..end].to_vec();
                    if let Some(c) = streams.sub_crcs[fi].get(si).copied().flatten() {
                        if crc32(&data) != c {
                            return Err(format!("7z: {} rusak (CRC tidak cocok)", e.name));
                        }
                    }
                }
                Err(err) => return Err(err.clone()),
            }
        }
        folder_off += e.size as usize;
        si += 1;
        out.push(Extracted { entry: e, data });
    }
    Ok(out)
}

/// BCJ x86 filter, decode direction (after the LZMA SDK's x86_Convert).
pub(crate) fn bcj_x86_decode(data: &mut [u8]) {
    const MASK_TO_ALLOWED: [bool; 8] = [true, true, true, false, true, false, false, false];
    const MASK_TO_BIT: [u32; 8] = [0, 1, 2, 2, 3, 3, 3, 3];
    let size = data.len();
    if size < 5 {
        return;
    }
    let mut prev_mask: u32 = 0;
    let mut prev_pos: isize = -5;
    let mut i = 0usize;
    while i + 5 <= size {
        let b = data[i];
        if b != 0xE8 && b != 0xE9 {
            i += 1;
            continue;
        }
        let off = i as isize - prev_pos;
        prev_pos = i as isize;
        if off > 5 {
            prev_mask = 0;
        } else {
            for _ in 0..off {
                prev_mask &= 0x77;
                prev_mask <<= 1;
            }
        }
        let b4 = data[i + 4];
        if (b4 == 0 || b4 == 0xFF) && MASK_TO_ALLOWED[((prev_mask >> 1) & 7) as usize] && (prev_mask >> 1) < 0x10 {
            let mut src = u32::from_le_bytes([data[i + 1], data[i + 2], data[i + 3], data[i + 4]]);
            let mut dest;
            loop {
                dest = src.wrapping_sub(i as u32 + 5);
                if prev_mask == 0 {
                    break;
                }
                let idx = MASK_TO_BIT[(prev_mask >> 1) as usize] * 8;
                let bb = (dest >> (24 - idx)) as u8;
                if !(bb == 0 || bb == 0xFF) {
                    break;
                }
                src = dest ^ ((1u32 << (32 - idx)) - 1);
            }
            let dest = (dest & 0x01FF_FFFF) | if dest & 0x0100_0000 != 0 { 0xFF00_0000 } else { 0 };
            data[i + 1..i + 5].copy_from_slice(&dest.to_le_bytes());
            i += 5;
            prev_mask = 0;
        } else {
            i += 1;
            prev_mask |= 1;
            if b4 == 0 || b4 == 0xFF {
                prev_mask |= 0x10;
            }
        }
    }
}

struct W(Vec<u8>);

impl W {
    fn num(&mut self, v: u64) {
        let mut first = 0u8;
        let mut mask = 0x80u8;
        let mut i = 0;
        while i < 8 {
            if v < (1u64 << (7 * (i + 1))) {
                first |= (v >> (8 * i)) as u8;
                break;
            }
            first |= mask;
            mask >>= 1;
            i += 1;
        }
        self.0.push(first);
        let mut v = v;
        for _ in 0..i {
            self.0.push(v as u8);
            v >>= 8;
        }
    }
    fn bits(&mut self, b: &[bool]) {
        let mut cur = 0u8;
        for (i, &x) in b.iter().enumerate() {
            if x {
                cur |= 0x80 >> (i % 8);
            }
            if i % 8 == 7 {
                self.0.push(cur);
                cur = 0;
            }
        }
        if b.len() % 8 != 0 {
            self.0.push(cur);
        }
    }
    fn prop(&mut self, t: u64, body: &[u8]) {
        self.num(t);
        self.num(body.len() as u64);
        self.0.extend_from_slice(body);
    }
}

pub fn write(files: &[Input], level: u8) -> Vec<u8> {
    let mut solid: Vec<u8> = Vec::new();
    let mut sizes: Vec<u64> = Vec::new();
    let mut crcs: Vec<u32> = Vec::new();
    for f in files.iter().filter(|f| !f.dir && !f.data.is_empty()) {
        solid.extend_from_slice(&f.data);
        sizes.push(f.data.len() as u64);
        crcs.push(crc32(&f.data));
    }
    let (packed, props) = if solid.is_empty() { (Vec::new(), [0u8; 5]) } else { lzma_enc::encode_lzma(&solid, level) };
    let mut h = W(Vec::new());
    h.num(id::HEADER);
    if !solid.is_empty() {
        h.num(id::MAIN_STREAMS);
        h.num(id::PACK_INFO);
        h.num(0);
        h.num(1);
        h.num(id::SIZE);
        h.num(packed.len() as u64);
        h.num(id::END);
        h.num(id::UNPACK_INFO);
        h.num(id::FOLDER);
        h.num(1);
        h.0.push(0);
        h.num(1); // one coder
        h.0.push(0x23); // id size 3, has properties
        h.0.extend_from_slice(&[0x03, 0x01, 0x01]);
        h.num(5);
        h.0.extend_from_slice(&props);
        h.num(id::CODERS_UNPACK_SIZE);
        h.num(solid.len() as u64);
        h.num(id::END);
        h.num(id::SUBSTREAMS);
        if sizes.len() != 1 {
            h.num(id::NUM_UNPACK_STREAM);
            h.num(sizes.len() as u64);
            h.num(id::SIZE);
            for s in &sizes[..sizes.len() - 1] {
                h.num(*s);
            }
        }
        h.num(id::CRC);
        h.0.push(1);
        for c in &crcs {
            h.0.extend_from_slice(&c.to_le_bytes());
        }
        h.num(id::END);
        h.num(id::END);
    }
    if !files.is_empty() {
        h.num(id::FILES);
        h.num(files.len() as u64);
        let empty: Vec<bool> = files.iter().map(|f| f.dir || f.data.is_empty()).collect();
        if empty.iter().any(|b| *b) {
            let mut b = W(Vec::new());
            b.bits(&empty);
            h.prop(id::EMPTY_STREAM, &b.0);
            let ef: Vec<bool> = files.iter().filter(|f| f.dir || f.data.is_empty()).map(|f| !f.dir).collect();
            if ef.iter().any(|b| *b) {
                let mut b = W(Vec::new());
                b.bits(&ef);
                h.prop(id::EMPTY_FILE, &b.0);
            }
        }
        let mut nm = vec![0u8];
        for f in files {
            for u in f.name.trim_end_matches('/').encode_utf16() {
                nm.extend_from_slice(&u.to_le_bytes());
            }
            nm.extend_from_slice(&[0, 0]);
        }
        h.prop(id::NAME, &nm);
        let mut mt = vec![1u8, 0];
        for f in files {
            mt.extend_from_slice(&unix_to_filetime(f.mtime).to_le_bytes());
        }
        h.prop(id::MTIME, &mt);
        let mut at = vec![1u8, 0];
        for f in files {
            let a: u32 = if f.dir { 0x10 | 0x8000 | (0o40755 << 16) } else { 0x20 | 0x8000 | (0o100644 << 16) };
            at.extend_from_slice(&a.to_le_bytes());
        }
        h.prop(id::ATTRIBUTES, &at);
        h.num(id::END);
    }
    h.num(id::END);
    let header = h.0;
    let mut out = SIG.to_vec();
    out.extend_from_slice(&[0, 4]);
    let mut start = Vec::new();
    start.extend_from_slice(&(packed.len() as u64).to_le_bytes());
    start.extend_from_slice(&(header.len() as u64).to_le_bytes());
    start.extend_from_slice(&crc32(&header).to_le_bytes());
    out.extend_from_slice(&crc32(&start).to_le_bytes());
    out.extend_from_slice(&start);
    out.extend_from_slice(&packed);
    out.extend_from_slice(&header);
    out
}
