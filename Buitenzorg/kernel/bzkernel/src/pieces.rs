//! Files that need not fit into the kernel heap (since 2026-12-30): read,
//! written, copied and compared a piece at a time.
//!
//! The heap is 72 MiB and shared with the desktop, so a package of 40 MiB held
//! in one block -- or two, while it was downloaded and installed -- was a
//! kernel panic. [`Source`] is a file to read: a small one is held whole as
//! before, a large one stays on the disk and [`PIECE`] bytes of it are in
//! memory at a time. Used by the package installer (`bzpkg.rs`), the
//! repository's downloads (`repo.rs`) and the program loader (`app.rs`).

use alloc::{borrow::Cow, string::String, vec::Vec};
use sha2::{Digest, Sha256};

/// Bytes of a large file in memory at a time.
pub const PIECE: usize = 1 << 20;
/// Files up to this are read whole: one request to the disk, not several.
const WHOLE: u64 = 4 << 20;

type Res<T> = Result<T, &'static str>;

/// A file to read parts of.
pub enum Source<'a> {
    Bytes(Cow<'a, [u8]>),
    File { path: String, size: u64 },
}

impl<'a> From<&'a [u8]> for Source<'a> {
    fn from(b: &'a [u8]) -> Self {
        Source::Bytes(Cow::Borrowed(b))
    }
}

impl Source<'_> {
    /// The file at `path`, in memory if it is small.
    pub fn open(path: &str) -> Res<Source<'static>> {
        match crate::vfs::stat(path) {
            Ok(e) if !e.is_dir && e.size > WHOLE => Ok(Source::File { path: String::from(path), size: e.size }),
            _ => Ok(Source::Bytes(Cow::Owned(crate::vfs::read(path)?))),
        }
    }

    /// The file at `path`, left on the disk whatever its size.
    pub fn on_disk(path: &str) -> Res<Source<'static>> {
        let e = crate::vfs::stat(path)?;
        if e.is_dir {
            return Err("that is a folder");
        }
        Ok(Source::File { path: String::from(path), size: e.size })
    }

    pub fn len(&self) -> u64 {
        match self {
            Source::Bytes(b) => b.len() as u64,
            Source::File { size, .. } => *size,
        }
    }

    /// Exactly `len` bytes from byte `at`.
    pub fn read(&self, at: u64, len: usize) -> Res<Cow<'_, [u8]>> {
        let end = at.checked_add(len as u64).filter(|&end| end <= self.len()).ok_or("past the end of the file")?;
        match self {
            Source::Bytes(b) => Ok(Cow::Borrowed(&b[at as usize..end as usize])),
            Source::File { .. } if len == 0 => Ok(Cow::Borrowed(&[])),
            Source::File { path, .. } => match crate::vfs::read_at(path, at, len)? {
                b if b.len() == len => Ok(Cow::Owned(b)),
                _ => Err("the file became shorter"),
            },
        }
    }
}

/// Reads a [`Source`] mostly forwards: small requests come out of the piece
/// in memory, so that a thousand little files in an archive are not a thousand
/// walks along its cluster chain.
pub struct Window<'a> {
    from: &'a Source<'a>,
    at: u64,
    piece: Cow<'a, [u8]>,
}

impl<'a> Window<'a> {
    pub fn new(from: &'a Source<'a>) -> Window<'a> {
        Window { from, at: 0, piece: Cow::Borrowed(&[]) }
    }

    /// Between 1 and `most` bytes from byte `at` (none for `most` = 0).
    pub fn get(&mut self, at: u64, most: u64) -> Res<&[u8]> {
        if most == 0 {
            return Ok(&[]);
        }
        if at < self.at || at >= self.at + self.piece.len() as u64 {
            let left = self.from.len().checked_sub(at).filter(|&n| n > 0).ok_or("past the end of the file")?;
            self.piece = Cow::Borrowed(&[]); // before the next one is allocated
            self.piece = self.from.read(at, left.min(PIECE as u64) as usize)?;
            self.at = at;
        }
        let b = &self.piece[(at - self.at) as usize..];
        Ok(&b[..(b.len() as u64).min(most) as usize])
    }

    /// The `len` bytes from byte `at`, piece by piece.
    pub fn each<E: From<&'static str>>(&mut self, mut at: u64, len: u64, mut f: impl FnMut(&[u8]) -> Result<(), E>) -> Result<(), E> {
        let end = at + len;
        while at < end {
            let b = self.get(at, end - at)?;
            at += b.len() as u64;
            f(b)?;
        }
        Ok(())
    }
}

/// Writes a file from its beginning; what was there before is replaced.
pub struct Writer {
    path: String,
    held: Vec<u8>,
    begun: bool,
}

impl Writer {
    pub fn new(path: &str) -> Writer {
        Writer { path: String::from(path), held: Vec::new(), begun: false }
    }

    pub fn write(&mut self, mut data: &[u8]) -> Res<()> {
        while !data.is_empty() {
            if self.held.is_empty() && data.len() >= PIECE {
                self.put(&data[..PIECE])?;
                data = &data[PIECE..];
                continue;
            }
            let n = data.len().min(PIECE - self.held.len());
            self.held.extend_from_slice(&data[..n]);
            data = &data[n..];
            if self.held.len() == PIECE {
                self.flush()?;
            }
        }
        Ok(())
    }

    /// Write what is left; an empty file is created too.
    pub fn finish(mut self) -> Res<()> {
        if !self.held.is_empty() || !self.begun {
            self.flush()?;
        }
        Ok(())
    }

    fn flush(&mut self) -> Res<()> {
        let mut held = core::mem::take(&mut self.held);
        self.put(&held)?;
        held.clear();
        self.held = held;
        Ok(())
    }

    fn put(&mut self, data: &[u8]) -> Res<()> {
        match core::mem::replace(&mut self.begun, true) {
            true => crate::vfs::append(&self.path, data),
            false => crate::vfs::write(&self.path, data),
        }
    }
}

/// The SHA-256 of the file at `path`.
pub fn sha256(path: &str) -> Res<[u8; 32]> {
    let from = Source::open(path)?;
    let mut h = Sha256::new();
    Window::new(&from).each(0, from.len(), |b| {
        h.update(b);
        Ok::<_, &'static str>(())
    })?;
    Ok(h.finalize().into())
}

/// Copy the file `from` to `to`; a copy that fails leaves nothing behind.
pub fn copy(from: &str, to: &str) -> Res<()> {
    let source = Source::open(from)?;
    let mut out = Writer::new(to);
    let done = Window::new(&source).each(0, source.len(), |b| out.write(b)).and_then(|_| out.finish());
    if done.is_err() {
        let _ = crate::vfs::remove(to);
    }
    done
}

/// Whether two files exist and hold the same bytes.
pub fn same(a: &str, b: &str) -> bool {
    let size = |p: &str| crate::vfs::stat(p).ok().filter(|e| !e.is_dir).map(|e| e.size);
    let (Some(x), Some(y)) = (size(a), size(b)) else { return false };
    x == y && {
        let (Ok(a), Ok(b)) = (Source::open(a), Source::open(b)) else { return false };
        let mut other = Window::new(&b);
        let mut at = 0;
        Window::new(&a)
            .each(0, x, |mine| {
                let mut mine = mine;
                while !mine.is_empty() {
                    let theirs = other.get(at, mine.len() as u64)?;
                    if theirs != &mine[..theirs.len()] {
                        return Err("different");
                    }
                    at += theirs.len() as u64;
                    mine = &mine[theirs.len()..];
                }
                Ok(())
            })
            .is_ok()
    }
}

/// Boot self-test on `dir`: a file of 2.5 pieces written in odd parts, read
/// back across the edges, copied, compared and changed.
pub fn self_test(dir: &str) -> Result<(), &'static str> {
    let (a, b) = (alloc::format!("{}/PIECES.A", dir), alloc::format!("{}/PIECES.B", dir));
    let data: Vec<u8> = (0..PIECE * 5 / 2 + 7).map(|i| (i ^ (i >> 9)) as u8).collect();
    let run = || {
        let mut w = Writer::new(&a);
        for part in data.chunks(300_001) {
            w.write(part)?;
        }
        w.finish()?;
        let from = Source::on_disk(&a)?;
        let mut back = Vec::with_capacity(data.len());
        let mut window = Window::new(&from);
        window.each(0, 5, |b| {
            back.extend_from_slice(b);
            Ok::<_, &'static str>(())
        })?;
        window.each(5, from.len() - 5, |b| {
            back.extend_from_slice(b);
            Ok::<_, &'static str>(())
        })?;
        if back != data || *from.read(PIECE as u64 - 3, 6)? != data[PIECE - 3..PIECE + 3] || from.read(from.len(), 1).is_ok() {
            return Err("read back");
        }
        if sha256(&a)? != <[u8; 32]>::from(Sha256::digest(&data)) {
            return Err("hash");
        }
        copy(&a, &b)?;
        if !same(&a, &b) {
            return Err("copy");
        }
        crate::vfs::write_at(&b, PIECE as u64 * 2, &[!data[PIECE * 2]])?;
        if same(&a, &b) {
            return Err("a changed byte not seen");
        }
        Ok(())
    };
    let r = run();
    let _ = crate::vfs::remove(&a);
    let _ = crate::vfs::remove(&b);
    r
}
