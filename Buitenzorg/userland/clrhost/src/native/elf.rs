//! Loads the Linux libraries that NuGet packages bring (`libe_sqlite3.so`)
//! into this process: an ELF shared object of this architecture, relocated,
//! with the C library's functions from [`super::libc`] in place of glibc's.
//!
//! A library that needs something there is none of is refused, and the
//! message says what: a function that is missing would otherwise be a jump to
//! address 0 at some later moment.

use alloc::boxed::Box;
use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;

use rustclr_thread::sync::Mutex;

use crate::{fshost, sys, threads};

const PAGE: usize = 4096;
const PROT_READ: u64 = 1;
const PROT_WRITE: u64 = 2;
const PROT_EXEC: u64 = 4;

#[cfg(target_arch = "x86_64")]
const MACHINE: u16 = 62;
#[cfg(target_arch = "aarch64")]
const MACHINE: u16 = 183;
#[cfg(target_arch = "riscv64")]
const MACHINE: u16 = 243;

/// The relocations of a shared object, by what they do.
mod reloc {
    #[cfg(target_arch = "x86_64")]
    mod here {
        pub const RELATIVE: u32 = 8;
        pub const ABSOLUTE: u32 = 1;
        pub const GOT: u32 = 6;
        pub const JUMP: u32 = 7;
        pub const MODULE: u32 = 16;
        pub const OFFSET: u32 = 17;
        pub const INDIRECT: u32 = 37;
    }
    #[cfg(target_arch = "aarch64")]
    mod here {
        pub const RELATIVE: u32 = 1027;
        pub const ABSOLUTE: u32 = 257;
        pub const GOT: u32 = 1025;
        pub const JUMP: u32 = 1026;
        pub const MODULE: u32 = 1028;
        pub const OFFSET: u32 = 1029;
        pub const INDIRECT: u32 = 1032;
    }
    #[cfg(target_arch = "riscv64")]
    mod here {
        pub const RELATIVE: u32 = 3;
        pub const ABSOLUTE: u32 = 2;
        /// There is none: the linker uses `ABSOLUTE`.
        pub const GOT: u32 = u32::MAX;
        pub const JUMP: u32 = 5;
        pub const MODULE: u32 = 7;
        pub const OFFSET: u32 = 9;
        pub const INDIRECT: u32 = 58;
    }
    pub use here::*;
    /// AArch64's descriptor: a function that gives the variable's place.
    pub const DESCRIPTOR: u32 = if cfg!(target_arch = "aarch64") { 1031 } else { u32::MAX };
}

/// What a RISC-V thread variable's offset is short of.
pub const TLS_BIAS: usize = if cfg!(target_arch = "riscv64") { 0x800 } else { 0 };

struct Segment {
    at: usize,
    size: usize,
    prot: u64,
}

pub struct Library {
    pub path: String,
    base: usize,
    size: usize,
    symbols: usize,
    names: usize,
    names_len: usize,
    hash: Hash,
    /// The first bytes of its thread variables, and their size and alignment.
    pub tls: Option<(usize, usize, usize, usize)>,
    needs: Vec<&'static Library>,
    fini: Vec<usize>,
}

enum Hash {
    Gnu(usize),
    Old(usize),
    None,
}

/// The libraries that are loaded; a module's number is its place, from 1.
/// They stay: the runtime keeps what it opened, and code of one may be
/// anywhere.
static LOADED: Mutex<Vec<&'static Library>> = Mutex::new(Vec::new());
static WHY: Mutex<String> = Mutex::new(String::new());

/// Why the last library was refused.
pub fn why() -> String {
    WHY.lock().unwrap().clone()
}

fn refuse(text: String) -> usize {
    *WHY.lock().unwrap() = text;
    0
}

pub fn module(number: usize) -> Option<&'static Library> {
    LOADED.lock().unwrap().get(number.checked_sub(1)?).copied()
}

/// Opens the library in the file `path`; 0, and [`why`], when it cannot be.
pub fn open(path: &str) -> usize {
    if let Some(l) = LOADED.lock().unwrap().iter().find(|l| l.path == path) {
        return *l as *const Library as usize;
    }
    let Some((size, false)) = fshost::stat(path) else { return refuse(format!("{path}: no such file")) };
    if size > 256 << 20 {
        return refuse(format!("{path}: too large"));
    }
    let Some(file) = fshost::read(path) else { return refuse(format!("{path}: cannot be read")) };
    match load(path, &file) {
        Ok(library) => library as *const Library as usize,
        Err(why) => refuse(format!("{path}: {why}")),
    }
}

/// The function or variable `name` of an open library; 0 if it has none.
pub fn symbol(library: usize, name: &str) -> usize {
    // SAFETY: `open` made it, and it stays.
    unsafe { (library as *const Library).as_ref() }.map_or(0, |l| l.find(name).unwrap_or(0))
}

/// The same in all that are loaded: `dlsym(RTLD_DEFAULT, ...)`.
pub fn anywhere(name: &str) -> usize {
    let all: Vec<&'static Library> = LOADED.lock().unwrap().clone();
    all.iter().find_map(|l| l.find(name)).unwrap_or(0)
}

/// Runs what the libraries want run at the end.
pub fn finish() {
    let all: Vec<&'static Library> = LOADED.lock().unwrap().clone();
    for f in all.iter().rev().flat_map(|l| l.fini.iter()) {
        // SAFETY: the library's own list.
        unsafe { core::mem::transmute::<usize, extern "C" fn()>(*f)() };
    }
}

/// Numbers in the file, which may be anything.
struct Bytes<'a>(&'a [u8]);

impl Bytes<'_> {
    fn part<const N: usize>(&self, at: usize) -> Result<[u8; N], String> {
        self.0.get(at..at.saturating_add(N)).and_then(|b| b.try_into().ok()).ok_or_else(|| "the file ends too early".to_string())
    }
    fn u16(&self, at: usize) -> Result<u16, String> {
        Ok(u16::from_le_bytes(self.part(at)?))
    }
    fn u32(&self, at: usize) -> Result<u32, String> {
        Ok(u32::from_le_bytes(self.part(at)?))
    }
    fn u64(&self, at: usize) -> Result<usize, String> {
        Ok(u64::from_le_bytes(self.part(at)?) as usize)
    }
}

unsafe fn word(at: usize) -> usize {
    (at as *const usize).read_unaligned()
}

unsafe fn half(at: usize) -> u32 {
    (at as *const u32).read_unaligned()
}

/// Entries of a symbol table: 24 bytes each.
struct Symbol {
    name: u32,
    kind: u8,
    bind: u8,
    section: u16,
    value: usize,
}

impl Library {
    unsafe fn symbol_at(&self, n: usize) -> Symbol {
        let at = self.symbols + 24 * n;
        let info = *((at + 4) as *const u8);
        Symbol { name: half(at), kind: info & 15, bind: info >> 4, section: ((at + 6) as *const u16).read_unaligned(), value: word(at + 8) }
    }

    fn name_of(&self, at: u32) -> &'static str {
        let at = at as usize;
        if at >= self.names_len {
            return "";
        }
        // SAFETY: the string table is in the image, which stays.
        let bytes = unsafe { core::slice::from_raw_parts((self.names + at) as *const u8, self.names_len - at) };
        core::str::from_utf8(bytes.split(|b| *b == 0).next().unwrap_or(&[])).unwrap_or("")
    }

    /// The address `s` stands for in this library, if it is one of its own.
    unsafe fn place(&self, s: &Symbol) -> Option<usize> {
        const INDIRECT_FUNCTION: u8 = 10;
        const THREAD: u8 = 6;
        if s.section == 0 || s.kind == THREAD {
            return None;
        }
        let at = if s.section == 0xFFF1 { s.value } else { self.base + s.value };
        Some(if s.kind == INDIRECT_FUNCTION { resolved(at) } else { at })
    }

    fn own(&self, name: &str) -> Option<usize> {
        // SAFETY: the tables were in the image when it was loaded.
        unsafe {
            match self.hash {
                Hash::Gnu(table) => {
                    let mut h = 5381u32;
                    for b in name.bytes() {
                        h = h.wrapping_mul(33).wrapping_add(b as u32);
                    }
                    let (buckets, first, bloom) = (half(table) as usize, half(table + 4) as usize, half(table + 8) as usize);
                    if buckets == 0 {
                        return None;
                    }
                    let bucket = table + 16 + 8 * bloom;
                    let chain = bucket + 4 * buckets;
                    let mut n = half(bucket + 4 * (h as usize % buckets)) as usize;
                    if n < first {
                        return None;
                    }
                    loop {
                        let entry = half(chain + 4 * (n - first));
                        if entry | 1 == h | 1 {
                            let s = self.symbol_at(n);
                            if self.name_of(s.name) == name {
                                return self.place(&s);
                            }
                        }
                        if entry & 1 != 0 {
                            return None;
                        }
                        n += 1;
                    }
                }
                Hash::Old(table) => (1..half(table + 4) as usize).find_map(|n| {
                    let s = self.symbol_at(n);
                    (self.name_of(s.name) == name).then(|| self.place(&s)).flatten()
                }),
                Hash::None => None,
            }
        }
    }

    fn find(&self, name: &str) -> Option<usize> {
        self.own(name).or_else(|| self.needs.iter().find_map(|l| l.find(name)))
    }
}

unsafe fn resolved(at: usize) -> usize {
    core::mem::transmute::<usize, extern "C" fn(usize) -> usize>(at)(0)
}

/// The libraries whose functions are [`super::libc`]'s.
pub fn ours(name: &str) -> bool {
    let stem = name.split(".so").next().unwrap_or(name);
    matches!(stem, "libc" | "libm" | "libpthread" | "libdl" | "librt" | "libutil" | "libresolv" | "libgcc_s" | "ld-linux-x86-64" | "ld-linux-aarch64" | "ld-linux-riscv64-lp64d")
        || stem.starts_with("libc.musl-")
}

fn load(path: &str, file: &[u8]) -> Result<&'static Library, String> {
    let f = Bytes(file);
    if file.get(..4) != Some(b"\x7fELF") {
        return Err("not a Linux library".into());
    }
    if file.get(4..6) != Some(&[2, 1]) || f.u16(16)? != 3 {
        return Err("not a 64-bit shared library".into());
    }
    if f.u16(18)? != MACHINE {
        return Err("made for another processor".into());
    }
    let (table, count) = (f.u64(32)?, f.u16(56)? as usize);
    let (mut segments, mut dynamic, mut tls, mut end) = (Vec::new(), None, None, 0usize);
    for n in 0..count {
        let at = table + 56 * n;
        let (kind, flags) = (f.u32(at)?, f.u32(at + 4)?);
        let (offset, place, in_file, size, align) = (f.u64(at + 8)?, f.u64(at + 16)?, f.u64(at + 32)?, f.u64(at + 40)?, f.u64(at + 48)?);
        let last = place.checked_add(size).filter(|e| *e < 1 << 30).ok_or("a segment out of range")?;
        match kind {
            1 => {
                if in_file > size {
                    return Err("a segment larger than its memory".into());
                }
                let from = file.get(offset..offset.saturating_add(in_file)).ok_or("the file ends too early")?;
                end = end.max(last);
                segments.push((place, size, from, flags));
            }
            2 => dynamic = Some((place, size)),
            7 => tls = Some((place, in_file, size, align.max(1))),
            _ => {}
        }
    }
    let (dynamic, dynamic_size) = dynamic.ok_or("no dynamic section")?;
    if end == 0 {
        return Err("nothing to load".into());
    }
    let size = end.next_multiple_of(PAGE);
    let base = sys::syscall(sys::MMAP, size as u64, sys::PROT_RW, 0);
    if sys::is_err(base) || base == 0 {
        return Err("not enough memory".into());
    }
    let base = base as usize;
    // Whatever goes wrong from here on, the memory goes back.
    let made = place(path, base, size, &segments, (dynamic, dynamic_size), tls);
    if made.is_err() {
        sys::syscall(threads::MUNMAP, base as u64, size as u64, 0);
    }
    let (library, starts) = made?;
    LOADED.lock().unwrap().push(library);
    for f in starts {
        // SAFETY: the library's own list; the arguments are what a program's
        // `main` gets.
        unsafe { core::mem::transmute::<usize, extern "C" fn(i32, *const usize, *const usize)>(f)(0, super::libc::NOTHING.as_ptr(), super::libc::NOTHING.as_ptr()) };
    }
    Ok(library)
}

type Part<'a> = (usize, usize, &'a [u8], u32);

fn place(
    path: &str,
    base: usize,
    size: usize,
    segments: &[Part<'_>],
    (dynamic, dynamic_size): (usize, usize),
    tls: Option<(usize, usize, usize, usize)>,
) -> Result<(&'static Library, Vec<usize>), String> {
    let inside = |at: usize, len: usize| at.checked_add(len).is_some_and(|e| e <= size);
    for (at, _, from, _) in segments {
        // SAFETY: `size` is the end of the last segment.
        unsafe { core::ptr::copy_nonoverlapping(from.as_ptr(), (base + at) as *mut u8, from.len()) };
    }
    let mut d = Dynamic::default();
    let mut needed = Vec::new();
    if !inside(dynamic, dynamic_size) {
        return Err("a dynamic section out of range".into());
    }
    for n in 0..dynamic_size / 16 {
        // SAFETY: in the image, as just checked.
        let (tag, value) = unsafe { (word(base + dynamic + 16 * n), word(base + dynamic + 16 * n + 8)) };
        match tag {
            0 => break,
            1 => needed.push(value),
            2 => d.jumps.1 = value,
            4 => d.old_hash = value,
            5 => d.names = value,
            6 => d.symbols = value,
            7 => d.relocations.0 = value,
            8 => d.relocations.1 = value,
            10 => d.names_len = value,
            12 => d.init = value,
            13 => d.fini = value,
            23 => d.jumps.0 = value,
            25 => d.inits.0 = value,
            26 => d.finis.0 = value,
            27 => d.inits.1 = value,
            28 => d.finis.1 = value,
            35 => d.packed.1 = value,
            36 => d.packed.0 = value,
            0x6FFF_FEF5 => d.gnu_hash = value,
            _ => {}
        }
    }
    let tables = [(d.names, d.names_len), (d.symbols, 24), d.relocations, d.jumps, d.packed, d.inits, d.finis, (d.old_hash, 8), (d.gnu_hash, 16)];
    if tables.iter().any(|(at, len)| !inside(*at, *len)) {
        return Err("a table out of range".into());
    }
    let mut library = Library {
        path: path.to_string(),
        base,
        size,
        symbols: base + d.symbols,
        names: base + d.names,
        names_len: d.names_len,
        hash: match (d.gnu_hash, d.old_hash) {
            (0, 0) => Hash::None,
            (0, old) => Hash::Old(base + old),
            (gnu, _) => Hash::Gnu(base + gnu),
        },
        tls: tls.map(|(at, in_file, size, align)| (base + at, in_file, size, align)),
        needs: Vec::new(),
        fini: Vec::new(),
    };
    for name in needed {
        let name = library.name_of(name as u32);
        if ours(name) {
            continue;
        }
        let beside = format!("{}/{name}", path.rsplit_once('/').map_or("", |(folder, _)| folder));
        match open(&beside) {
            0 => return Err(format!("it needs {name}, which is not beside it")),
            // SAFETY: `open` made it, and it stays.
            other => library.needs.push(unsafe { &*(other as *const Library) }),
        }
    }
    // Its number, should it have thread variables: one library loads at a
    // time (the runtime's lock), and what it needs is loaded by now.
    let number = LOADED.lock().unwrap().len() + 1;
    // SAFETY: the tables are in the image; each place is checked.
    unsafe {
        library.relocate(&d, number, size)?;
    }
    for (at, len, _, flags) in segments {
        let first = at / PAGE * PAGE;
        let segment = Segment {
            at: first,
            size: (at + len).next_multiple_of(PAGE) - first,
            prot: PROT_READ | if flags & 2 != 0 { PROT_WRITE } else { 0 } | if flags & 1 != 0 { PROT_EXEC } else { 0 },
        };
        // The kernel makes the processor see new code when it allows running it.
        if segment.size > 0 && sys::is_err(sys::syscall(sys::MPROTECT, (base + segment.at) as u64, segment.size as u64, segment.prot)) {
            return Err("its memory cannot be protected".into());
        }
    }
    let mut starts = Vec::new();
    if d.init != 0 {
        starts.push(base + d.init);
    }
    let list = |(at, len): (usize, usize)| (0..len / 8).map(move |n| unsafe { word(base + at + 8 * n) }).filter(|f| *f != 0 && *f != usize::MAX);
    starts.extend(list(d.inits));
    let mut fini: Vec<usize> = list(d.finis).collect();
    fini.reverse();
    if d.fini != 0 {
        fini.push(base + d.fini);
    }
    if starts.iter().chain(&fini).any(|f| *f < base || *f >= base + size) {
        return Err("a start-up function out of range".into());
    }
    library.fini = fini;
    Ok((Box::leak(Box::new(library)), starts))
}

#[derive(Default)]
struct Dynamic {
    names: usize,
    names_len: usize,
    symbols: usize,
    old_hash: usize,
    gnu_hash: usize,
    relocations: (usize, usize),
    jumps: (usize, usize),
    packed: (usize, usize),
    init: usize,
    fini: usize,
    inits: (usize, usize),
    finis: (usize, usize),
}

impl Library {
    unsafe fn relocate(&self, d: &Dynamic, number: usize, size: usize) -> Result<(), String> {
        let base = self.base;
        let writable = |at: usize| at.checked_add(8).is_some_and(|e| e <= size);
        // RELR: an address, then bits for the 63 words after it.
        let mut next = 0usize;
        for n in 0..d.packed.1 / 8 {
            let entry = word(base + d.packed.0 + 8 * n);
            let mut one = |at: usize| match writable(at) {
                true => Ok(((base + at) as *mut usize).write_unaligned(word(base + at) + base)),
                false => Err("a relocation out of range".to_string()),
            };
            if entry & 1 == 0 {
                one(entry)?;
                next = entry + 8;
            } else {
                for bit in 0..63 {
                    if entry >> (bit + 1) & 1 != 0 {
                        one(next + 8 * bit)?;
                    }
                }
                next += 8 * 63;
            }
        }
        let mut missing: Vec<&'static str> = Vec::new();
        let mut late = Vec::new();
        for (table, len) in [d.relocations, d.jumps] {
            for n in 0..len / 24 {
                let at = base + table + 24 * n;
                let (place, info, add) = (word(at), word(at + 8), word(at + 16));
                let (kind, of) = (info as u32, info >> 32);
                if !writable(place) {
                    return Err("a relocation out of range".into());
                }
                let put = |v: usize| ((base + place) as *mut usize).write_unaligned(v);
                match kind {
                    0 => {}
                    reloc::RELATIVE => put(base + add),
                    // Once everything else is in place: it runs code.
                    reloc::INDIRECT => late.push((place, base + add)),
                    reloc::ABSOLUTE | reloc::GOT | reloc::JUMP => match self.wanted(of) {
                        Ok(v) => put(if v == 0 { 0 } else { v.wrapping_add(add) }),
                        Err(name) => {
                            if !missing.contains(&name) {
                                missing.push(name);
                            }
                        }
                    },
                    reloc::MODULE if of == 0 || self.symbol_at(of).section != 0 => put(number),
                    reloc::OFFSET if self.symbol_at(of).section != 0 => put(self.symbol_at(of).value.wrapping_add(add).wrapping_sub(TLS_BIAS)),
                    reloc::DESCRIPTOR if of == 0 || self.symbol_at(of).section != 0 => {
                        if !writable(place + 8) {
                            return Err("a relocation out of range".into());
                        }
                        let offset = add + if of == 0 { 0 } else { self.symbol_at(of).value };
                        put(super::tls::descriptor());
                        // The resolver's argument: which variable of which library.
                        ((base + place + 8) as *mut usize).write_unaligned(number << 32 | offset);
                    }
                    other => return Err(format!("relocation {other} is not supported (thread variables of the program's first libraries, for one)")),
                }
            }
        }
        if !missing.is_empty() {
            let more = missing.len().saturating_sub(6);
            missing.truncate(6);
            let more = if more > 0 { format!(" and {more} more") } else { String::new() };
            return Err(format!("it needs functions Buitenzorg does not have: {}{more}", missing.join(", ")));
        }
        for (place, resolver) in late {
            ((base + place) as *mut usize).write_unaligned(resolved(resolver));
        }
        Ok(())
    }

    /// The address of symbol `n`; the name of one that is nowhere.
    unsafe fn wanted(&self, n: usize) -> Result<usize, &'static str> {
        let s = self.symbol_at(n);
        if let Some(at) = self.place(&s) {
            return Ok(at);
        }
        const WEAK: u8 = 2;
        let name = self.name_of(s.name);
        let found = super::libc::find(name).or_else(|| self.needs.iter().find_map(|l| l.find(name)));
        match found {
            Some(at) => Ok(at),
            None if s.bind == WEAK => Ok(0),
            None => Err(name),
        }
    }

    pub fn holds(&self, address: usize) -> bool {
        (self.base..self.base + self.size).contains(&address)
    }
}
