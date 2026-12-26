//! Files for native code: descriptors, `stat`, folders, over the kernel's
//! calls, which know paths and nothing that is open.
//!
//! So what Unix promises about open files is kept here. All descriptors of a
//! file share one [`Node`]; it follows a rename, and when the file is deleted
//! or replaced its contents move into memory until the last one is closed.
//! Locks are always granted: they only hold off other processes, and the
//! kernel cannot do that.

use alloc::borrow::ToOwned;
use alloc::boxed::Box;
use alloc::collections::BTreeMap;
use alloc::format;
use alloc::string::String;
use alloc::sync::{Arc, Weak};
use alloc::vec::Vec;
use core::ffi::{c_char, c_int};
use core::sync::atomic::{AtomicI32, Ordering::Relaxed};

use rustclr_bcl::paths;
use rustclr_core::PathKind;
use rustclr_thread::sync::Mutex;

use super::libc::*;
use super::{memory, tls};
use crate::{crypto, fshost, sys};

const FS_OP: u64 = 54;
const OP_MKDIR: u64 = 0;
const OP_RENAME: u64 = 2;
const OP_STAT: u64 = 3;
const OP_TRUNCATE: u64 = 4;

/// The user and group everything belongs to.
pub const OWNER: u32 = 1000;
/// How many files may be open.
pub const MOST: usize = 1024;

const ENOSPC: c_int = 28;
const EROFS: c_int = 30;

const O_ACCESS: c_int = 3;
const O_CREAT: c_int = 0o100;
const O_EXCL: c_int = 0o200;
const O_TRUNC: c_int = 0o1000;
const O_APPEND: c_int = 0o2000;
const O_DIRECTORY: c_int = if cfg!(target_arch = "aarch64") { 0o40000 } else { 0o200000 };

type Outcome<T> = Result<T, c_int>;

/// A file that somebody has open.
struct Node {
    path: Mutex<String>,
    /// All of it, once it has no name any more.
    kept: Mutex<Option<Vec<u8>>>,
}

enum What {
    File(Arc<Node>),
    Folder(String),
    Random,
    Nothing,
    Console,
}

pub struct Open {
    what: What,
    at: Mutex<u64>,
    flags: AtomicI32,
}

/// By path, as [`same`] spells it.
static NODES: Mutex<BTreeMap<String, Weak<Node>>> = Mutex::new(BTreeMap::new());
static TABLE: Mutex<Vec<Option<Arc<Open>>>> = Mutex::new(Vec::new());

/// The volumes do not tell upper from lower case.
fn same(path: &str) -> String {
    path.to_lowercase()
}

pub fn absolute(path: &str) -> String {
    let full = paths::full_path(path, &paths::current_dir());
    match full.trim_end_matches('/') {
        "" => "/".to_owned(),
        cut => cut.to_owned(),
    }
}

unsafe fn path_at(at: *const c_char) -> Outcome<String> {
    match string(at) {
        s if s.is_empty() => Err(ENOENT),
        s => Ok(absolute(&s)),
    }
}

fn zero_ended(path: &str) -> Vec<u8> {
    path.bytes().chain([0]).collect()
}

/// The kernel says that it did not work, not why: a look around tells most.
fn why_not(path: &str, answer: u64) -> c_int {
    if answer == u64::MAX - 2 {
        return EACCES;
    }
    let folder = path.rsplit_once('/').map_or("/", |(f, _)| if f.is_empty() { "/" } else { f });
    match fshost::kind(folder) {
        PathKind::Missing => ENOENT,
        PathKind::File => ENOTDIR,
        _ => EROFS,
    }
}

fn op(what: u64, path: &str, with: u64) -> Outcome<()> {
    let c = zero_ended(path);
    match sys::syscall(FS_OP, what, c.as_ptr() as u64, with) {
        r if sys::is_err(r) => Err(why_not(path, r)),
        _ => Ok(()),
    }
}

// -- reading and writing ----------------------------------------------------

pub fn read_at(open: &Open, to: usize, bytes: usize, from: u64) -> Outcome<usize> {
    let node = match &open.what {
        What::File(node) => node,
        What::Folder(_) => return Err(EISDIR),
        What::Nothing | What::Console => return Ok(0),
        What::Random => {
            // SAFETY: the caller's buffer.
            let room = unsafe { core::slice::from_raw_parts_mut(to as *mut u8, bytes) };
            return if crypto::random(room) { Ok(bytes) } else { Err(EIO) };
        }
    };
    let kept = node.kept.lock().unwrap();
    if let Some(all) = &*kept {
        let part = all.get(from as usize..).unwrap_or(&[]);
        let n = part.len().min(bytes);
        // SAFETY: the caller's buffer.
        unsafe { core::ptr::copy_nonoverlapping(part.as_ptr(), to as *mut u8, n) };
        return Ok(n);
    }
    let path = node.path.lock().unwrap().clone();
    // SAFETY: the caller's buffer.
    unsafe { fshost::read_at(&path, to as *mut u8, bytes, from) }.map_err(|r| if r == u64::MAX - 2 { EACCES } else { EIO })
}

pub fn write_at(open: &Open, from: usize, bytes: usize, to: u64) -> Outcome<usize> {
    // SAFETY: the caller's buffer.
    let data = unsafe { core::slice::from_raw_parts(from as *const u8, if bytes == 0 { 0 } else { bytes }) };
    let node = match &open.what {
        What::File(node) => node,
        What::Folder(_) => return Err(EISDIR),
        What::Nothing | What::Random => return Ok(bytes),
        What::Console => {
            sys::print(&String::from_utf8_lossy(data));
            return Ok(bytes);
        }
    };
    let mut kept = node.kept.lock().unwrap();
    if let Some(all) = &mut *kept {
        let to = to as usize;
        if all.len() < to + bytes {
            all.resize(to + bytes, 0);
        }
        all[to..to + bytes].copy_from_slice(data);
        return Ok(bytes);
    }
    let path = node.path.lock().unwrap().clone();
    fshost::write_at(&path, data, to).map(|()| bytes).map_err(|r| match why_not(&path, r) {
        EROFS if fshost::kind(&path) == PathKind::File => ENOSPC,
        code => code,
    })
}

pub fn size(open: &Open) -> Option<u64> {
    let What::File(node) = &open.what else { return Some(0) };
    if let Some(all) = &*node.kept.lock().unwrap() {
        return Some(all.len() as u64);
    }
    let path = node.path.lock().unwrap().clone();
    fshost::stat(&path).map(|(size, _)| size)
}

fn cut(open: &Open, size: u64) -> Outcome<()> {
    let What::File(node) = &open.what else { return Err(EINVAL) };
    if let Some(all) = &mut *node.kept.lock().unwrap() {
        all.resize(size as usize, 0);
        return Ok(());
    }
    let path = node.path.lock().unwrap().clone();
    op(OP_TRUNCATE, &path, size)
}

// -- names ------------------------------------------------------------------

/// The node of `path`, if somebody has it open.
fn node(path: &str) -> Option<Arc<Node>> {
    NODES.lock().unwrap().get(&same(path)).and_then(Weak::upgrade)
}

/// The file at `path` goes, but not for those who have it open.
fn unname(path: &str) {
    let Some(node) = node(path) else { return };
    let mut kept = node.kept.lock().unwrap();
    if kept.is_none() {
        *kept = Some(fshost::read(path).unwrap_or_default());
    }
    NODES.lock().unwrap().remove(&same(path));
}

fn drop_name(path: &str) -> Outcome<()> {
    match fshost::remove(path) {
        answer if sys::is_err(answer) => Err(why_not(path, answer)),
        _ => Ok(()),
    }
}

fn remove_file(path: &str) -> Outcome<()> {
    match fshost::kind(path) {
        PathKind::Missing => return Err(ENOENT),
        PathKind::Directory => return Err(EISDIR),
        PathKind::File => unname(path),
    }
    drop_name(path)
}

fn remove_folder(path: &str) -> Outcome<()> {
    match fshost::kind(path) {
        PathKind::Missing => return Err(ENOENT),
        PathKind::File => return Err(ENOTDIR),
        PathKind::Directory if fshost::list(path).is_some_and(|l| !l.is_empty()) => return Err(ENOTEMPTY),
        PathKind::Directory => {}
    }
    drop_name(path)
}

/// Unix replaces what is already called `to`; the kernel refuses. The old
/// file steps aside first and comes back if the new one cannot take its name.
fn move_to(from: &str, to: &str) -> Outcome<()> {
    let kind = fshost::kind(from);
    if kind == PathKind::Missing {
        return Err(ENOENT);
    }
    let change = |from: &str, to: &str| {
        let c = zero_ended(to);
        op(OP_RENAME, from, c.as_ptr() as u64).map(|_| fshost::renamed(from, to))
    };
    let there = fshost::kind(to);
    if there == PathKind::Missing || same(from) == same(to) {
        change(from, to)?;
    } else {
        match (kind, there) {
            (PathKind::File, PathKind::Directory) => return Err(EISDIR),
            (PathKind::Directory, PathKind::File) => return Err(ENOTDIR),
            (PathKind::Directory, _) => {
                remove_folder(to)?;
                change(from, to)?;
            }
            _ => {
                unname(to);
                let aside = (0..100).map(|n| format!("{to}.{n:02}~")).find(|p| fshost::kind(p) == PathKind::Missing).ok_or(EEXIST)?;
                change(to, &aside)?;
                if let Err(code) = change(from, to) {
                    let _ = change(&aside, to);
                    return Err(code);
                }
                let _ = fshost::delete(&aside);
            }
        }
    }
    // Who has it open, or something in it, goes along.
    let (old, inside) = (same(from), same(from) + "/");
    let mut nodes = NODES.lock().unwrap();
    let moved: Vec<String> = nodes.keys().filter(|k| **k == old || k.starts_with(&inside)).cloned().collect();
    for key in moved {
        let Some(weak) = nodes.remove(&key) else { continue };
        if let Some(node) = weak.upgrade() {
            let now = format!("{to}{}", &node.path.lock().unwrap()[from.len()..]);
            nodes.insert(same(&now), weak);
            *node.path.lock().unwrap() = now;
        }
    }
    Ok(())
}

// -- descriptors ------------------------------------------------------------

fn add(open: Arc<Open>, from: usize) -> Outcome<c_int> {
    let mut table = TABLE.lock().unwrap();
    while table.len() < 3 {
        table.push(Some(Arc::new(Open { what: What::Console, at: Mutex::new(0), flags: AtomicI32::new(2) })));
    }
    let free = (from..table.len()).find(|n| table[*n].is_none()).unwrap_or(table.len().max(from));
    if free >= MOST {
        return Err(EMFILE);
    }
    if table.len() <= free {
        table.resize(free + 1, None);
    }
    table[free] = Some(open);
    Ok(free as c_int)
}

pub fn get(fd: c_int) -> Option<Arc<Open>> {
    let table = TABLE.lock().unwrap();
    match table.get(usize::try_from(fd).ok()?) {
        Some(slot) => slot.clone(),
        None if fd < 3 => Some(Arc::new(Open { what: What::Console, at: Mutex::new(0), flags: AtomicI32::new(2) })),
        None => None,
    }
}

pub fn open_path(path: &str, flags: c_int) -> Outcome<c_int> {
    let what = match path {
        "/dev/urandom" | "/dev/random" => What::Random,
        "/dev/null" => What::Nothing,
        "/dev/stdout" | "/dev/stderr" | "/dev/tty" => What::Console,
        _ => match fshost::kind(path) {
            PathKind::Directory if flags & O_ACCESS != 0 || flags & O_CREAT != 0 => return Err(EISDIR),
            PathKind::Directory => What::Folder(path.to_owned()),
            _ if flags & O_DIRECTORY != 0 => return Err(ENOTDIR),
            PathKind::Missing if flags & O_CREAT == 0 => return Err(ENOENT),
            PathKind::File if flags & O_CREAT != 0 && flags & O_EXCL != 0 => return Err(EEXIST),
            kind => {
                if kind == PathKind::Missing && !fshost::write(path, &[], false) {
                    return Err(why_not(path, 0));
                }
                let mut nodes = NODES.lock().unwrap();
                nodes.retain(|_, n| n.strong_count() > 0);
                let node = nodes.get(&same(path)).and_then(Weak::upgrade).unwrap_or_else(|| {
                    let node = Arc::new(Node { path: Mutex::new(path.to_owned()), kept: Mutex::new(None) });
                    nodes.insert(same(path), Arc::downgrade(&node));
                    node
                });
                What::File(node)
            }
        },
    };
    let open = Open { what, at: Mutex::new(0), flags: AtomicI32::new(flags) };
    if flags & O_TRUNC != 0 && flags & O_ACCESS != 0 && size(&open).is_some_and(|s| s > 0) {
        cut(&open, 0)?;
    }
    add(Arc::new(open), 0)
}

fn answer(result: Outcome<c_int>) -> c_int {
    result.unwrap_or_else(failed)
}
fn done(result: Outcome<()>) -> c_int {
    answer(result.map(|_| 0))
}
fn count(result: Outcome<usize>) -> isize {
    result.map_or_else(failed, |n| n as isize)
}
fn known(fd: c_int) -> Outcome<Arc<Open>> {
    get(fd).ok_or(EBADF)
}

// `open` takes a mode only when it creates; nobody asks for it here. The
// arguments of a variadic call are where a normal one has them.
unsafe extern "C" fn open(path: *const c_char, flags: c_int, _mode: u32) -> c_int {
    answer(path_at(path).and_then(|p| open_path(&p, flags)))
}
unsafe extern "C" fn openat(_folder: c_int, path: *const c_char, flags: c_int, mode: u32) -> c_int {
    open(path, flags, mode)
}
unsafe extern "C" fn creat(path: *const c_char, mode: u32) -> c_int {
    open(path, 1 | O_CREAT | O_TRUNC, mode)
}
pub extern "C" fn close(fd: c_int) -> c_int {
    // Dropped after the table is free again.
    let was = usize::try_from(fd).ok().and_then(|n| TABLE.lock().unwrap().get_mut(n).and_then(Option::take));
    if was.is_some() || (0..3).contains(&fd) { 0 } else { failed(EBADF) }
}

pub fn read_some(fd: c_int, to: usize, bytes: usize) -> Outcome<usize> {
    if fd == 0 && bytes > 0 {
        // the keyboard, or what is piped in; nothing more = 0
        let into = unsafe { core::slice::from_raw_parts_mut(to as *mut u8, bytes) };
        let n = crate::console::terminal(rustclr_core::terminal::TerminalOp::Read { into, timeout_ms: u32::MAX });
        return Ok(n.max(0) as usize);
    }
    let open = known(fd)?;
    let mut at = open.at.lock().unwrap();
    let n = read_at(&open, to, bytes, *at)?;
    *at += n as u64;
    Ok(n)
}
pub fn write_some(fd: c_int, from: usize, bytes: usize) -> Outcome<usize> {
    let open = known(fd)?;
    let mut at = open.at.lock().unwrap();
    if open.flags.load(Relaxed) & O_APPEND != 0 {
        *at = size(&open).ok_or(EIO)?;
    }
    let n = write_at(&open, from, bytes, *at)?;
    *at += n as u64;
    Ok(n)
}
pub fn seek(fd: c_int, by: i64, from: c_int) -> Outcome<i64> {
    let open = known(fd)?;
    if matches!(open.what, What::Console) {
        return Err(ESPIPE);
    }
    let mut at = open.at.lock().unwrap();
    let base = match from {
        0 => 0,
        1 => *at as i64,
        2 => size(&open).ok_or(EIO)? as i64,
        _ => return Err(EINVAL),
    };
    let to = base.checked_add(by).filter(|t| *t >= 0).ok_or(EINVAL)?;
    *at = to as u64;
    Ok(to)
}

extern "C" fn read(fd: c_int, to: usize, bytes: usize) -> isize {
    count(read_some(fd, to, bytes))
}
extern "C" fn write(fd: c_int, from: usize, bytes: usize) -> isize {
    count(write_some(fd, from, bytes))
}
extern "C" fn pread(fd: c_int, to: usize, bytes: usize, at: i64) -> isize {
    count(known(fd).and_then(|o| read_at(&o, to, bytes, at as u64)))
}
extern "C" fn pwrite(fd: c_int, from: usize, bytes: usize, at: i64) -> isize {
    count(known(fd).and_then(|o| write_at(&o, from, bytes, at as u64)))
}
unsafe extern "C" fn readv(fd: c_int, parts: *const [usize; 2], n: c_int) -> isize {
    let mut all = 0;
    for i in 0..n as usize {
        let [to, bytes] = *parts.add(i);
        match read_some(fd, to, bytes) {
            Ok(n) => all += n,
            Err(code) => return if all > 0 { all as isize } else { failed(code) },
        }
    }
    all as isize
}
unsafe extern "C" fn writev(fd: c_int, parts: *const [usize; 2], n: c_int) -> isize {
    let mut all = 0;
    for i in 0..n as usize {
        let [from, bytes] = *parts.add(i);
        match write_some(fd, from, bytes) {
            Ok(n) => all += n,
            Err(code) => return if all > 0 { all as isize } else { failed(code) },
        }
    }
    all as isize
}
extern "C" fn lseek(fd: c_int, by: i64, from: c_int) -> i64 {
    seek(fd, by, from).unwrap_or_else(failed)
}
extern "C" fn ftruncate(fd: c_int, size: i64) -> c_int {
    done(known(fd).and_then(|o| cut(&o, size as u64)))
}
unsafe extern "C" fn truncate(path: *const c_char, size: i64) -> c_int {
    done(path_at(path).and_then(|p| if fshost::kind(&p) == PathKind::Missing { Err(ENOENT) } else { op(OP_TRUNCATE, &p, size as u64) }))
}
/// The kernel has written by the time a call is back.
extern "C" fn fsync(fd: c_int) -> c_int {
    done(known(fd).map(|_| ()))
}
unsafe extern "C" fn posix_fallocate(fd: c_int, from: i64, bytes: i64) -> c_int {
    match known(fd).and_then(|o| match size(&o) {
        Some(now) if now < (from + bytes) as u64 => cut(&o, (from + bytes) as u64),
        _ => Ok(()),
    }) {
        Ok(()) => 0,
        Err(code) => code,
    }
}
extern "C" fn dup(fd: c_int) -> c_int {
    answer(known(fd).and_then(|o| add(o, 0)))
}
extern "C" fn dup2(fd: c_int, to: c_int) -> c_int {
    let Ok(open) = known(fd) else { return failed(EBADF) };
    if fd != to {
        close(to);
        // Free now, so it is the first one from there.
        return answer(usize::try_from(to).map_err(|_| EBADF).and_then(|n| add(open, n)));
    }
    to
}
unsafe extern "C" fn fcntl(fd: c_int, what: c_int, with: usize) -> c_int {
    let Ok(open) = known(fd) else { return failed(EBADF) };
    match what {
        0 | 1030 => answer(add(open, with)), // F_DUPFD, F_DUPFD_CLOEXEC
        3 => open.flags.load(Relaxed),
        4 => {
            open.flags.store(open.flags.load(Relaxed) & !O_APPEND | with as c_int & O_APPEND, Relaxed);
            0
        }
        5 | 36 => {
            // F_GETLK: nobody has one.
            *(with as *mut i16) = 2;
            0
        }
        1 | 2 | 6 | 7 | 37 | 38 => 0,
        _ => failed(EINVAL),
    }
}
extern "C" fn nothing_to_do() -> c_int {
    0
}
extern "C" fn isatty(fd: c_int) -> c_int {
    let yes = match fd {
        0 => crate::console::input_is_terminal(),
        1 | 2 => crate::console::is_terminal(),
        _ => false,
    };
    if !yes {
        tls::errno().set(ENOTTY);
    }
    yes as c_int
}
extern "C" fn ioctl(fd: c_int, what: u64, to: *mut u16) -> c_int {
    const TIOCGWINSZ: u64 = 0x5413;
    let size = crate::console::terminal(rustclr_core::terminal::TerminalOp::Size);
    if what != TIOCGWINSZ || !(0..=2).contains(&fd) || size < 0 || to.is_null() {
        return failed(ENOTTY);
    }
    // rows, columns, and their pixels, which nobody asks for
    let all = [(size >> 16) as u16, size as u16, 0, 0];
    unsafe { core::ptr::copy_nonoverlapping(all.as_ptr(), to, 4) };
    0
}

// -- stat -------------------------------------------------------------------

const FOLDER: u32 = 0o040_755;
const REGULAR: u32 = 0o100_644;
const DEVICE: u32 = 0o020_666;

struct Facts {
    mode: u32,
    links: u32,
    size: u64,
    /// Which file this is: its volume and its name.
    volume: u64,
    number: u64,
    /// When it was written, in milliseconds.
    when: i64,
}

fn hash(text: &str) -> u64 {
    // FNV-1a
    text.bytes().fold(0xcbf2_9ce4_8422_2325, |h, b| (h ^ b as u64).wrapping_mul(0x100_0000_01b3)) >> 1
}

fn facts(path: &str) -> Outcome<Facts> {
    let name = same(path);
    let volume = hash(name.split('/').nth(1).unwrap_or("")) & 0xFFFF_FFFF;
    let number = hash(&name) | 1;
    let c = zero_ended(path);
    let mut st = [0u64; 4];
    if !sys::is_err(sys::syscall(FS_OP, OP_STAT, c.as_ptr() as u64, st.as_mut_ptr() as u64)) {
        let folder = st[1] != 0;
        let when = sys::fat_millis(st[2]).unwrap_or(0);
        return Ok(Facts { mode: if folder { FOLDER } else { REGULAR }, links: 1, size: st[0], volume, number, when });
    }
    match fshost::kind(path) {
        PathKind::Directory => Ok(Facts { mode: FOLDER, links: 1, size: 0, volume, number, when: 0 }),
        _ if path.starts_with("/dev/") && matches!(&path[5..], "urandom" | "random" | "null") => Ok(Facts { mode: DEVICE, links: 1, size: 0, volume, number, when: 0 }),
        _ => match fshost::kind(path.rsplit_once('/').map_or("/", |(f, _)| if f.is_empty() { "/" } else { f })) {
            PathKind::File => Err(ENOTDIR),
            _ => Err(ENOENT),
        },
    }
}

fn facts_of(open: &Open) -> Outcome<Facts> {
    match &open.what {
        What::File(node) => {
            let path = node.path.lock().unwrap().clone();
            if let Some(all) = &*node.kept.lock().unwrap() {
                return Ok(Facts { mode: REGULAR, links: 0, size: all.len() as u64, volume: 0, number: Arc::as_ptr(node) as u64, when: sys::unix_millis() });
            }
            facts(&path)
        }
        What::Folder(path) => facts(path),
        _ => Ok(Facts { mode: DEVICE, links: 1, size: 0, volume: 0, number: 1, when: 0 }),
    }
}

/// `struct stat`, which x86-64 has its own of.
unsafe fn tell(result: Outcome<Facts>, to: *mut u8) -> c_int {
    let f = match result {
        Ok(f) => f,
        Err(code) => return failed(code),
    };
    let long = |at: usize, v: u64| (to.add(at) as *mut u64).write(v);
    let int = |at: usize, v: u32| (to.add(at) as *mut u32).write(v);
    to.write_bytes(0, if cfg!(target_arch = "x86_64") { 144 } else { 128 });
    long(0, f.volume);
    long(8, f.number);
    if cfg!(target_arch = "x86_64") {
        long(16, f.links as u64);
        int(24, f.mode);
        int(28, OWNER);
        int(32, OWNER);
        long(56, 4096);
    } else {
        int(16, f.mode);
        int(20, f.links);
        int(24, OWNER);
        int(28, OWNER);
        int(56, 4096);
    }
    long(48, f.size);
    long(64, f.size.div_ceil(512));
    for at in [72, 88, 104] {
        long(at, f.when.div_euclid(1000) as u64);
        long(at + 8, f.when.rem_euclid(1000) as u64 * 1_000_000);
    }
    0
}

unsafe extern "C" fn stat(path: *const c_char, to: *mut u8) -> c_int {
    tell(path_at(path).and_then(|p| facts(&p)), to)
}
unsafe extern "C" fn fstat(fd: c_int, to: *mut u8) -> c_int {
    tell(known(fd).and_then(|o| facts_of(&o)), to)
}
unsafe extern "C" fn fstatat(fd: c_int, path: *const c_char, to: *mut u8, _flags: c_int) -> c_int {
    if string(path).is_empty() { fstat(fd, to) } else { stat(path, to) }
}
unsafe extern "C" fn xstat(_version: c_int, path: *const c_char, to: *mut u8) -> c_int {
    stat(path, to)
}
unsafe extern "C" fn fxstat(_version: c_int, fd: c_int, to: *mut u8) -> c_int {
    fstat(fd, to)
}
unsafe extern "C" fn access(path: *const c_char, _how: c_int) -> c_int {
    done(path_at(path).and_then(|p| facts(&p)).map(|_| ()))
}
unsafe extern "C" fn faccessat(_folder: c_int, path: *const c_char, how: c_int, _flags: c_int) -> c_int {
    access(path, how)
}

// -- names and folders ------------------------------------------------------

unsafe extern "C" fn unlink(path: *const c_char) -> c_int {
    done(path_at(path).and_then(|p| remove_file(&p)))
}
unsafe extern "C" fn rmdir(path: *const c_char) -> c_int {
    done(path_at(path).and_then(|p| remove_folder(&p)))
}
unsafe extern "C" fn remove(path: *const c_char) -> c_int {
    done(path_at(path).and_then(|p| if fshost::kind(&p) == PathKind::Directory { remove_folder(&p) } else { remove_file(&p) }))
}
unsafe extern "C" fn rename(from: *const c_char, to: *const c_char) -> c_int {
    done(path_at(from).and_then(|a| move_to(&a, &path_at(to)?)))
}
unsafe extern "C" fn mkdir(path: *const c_char, _mode: u32) -> c_int {
    done(path_at(path).and_then(|p| if fshost::kind(&p) == PathKind::Missing { op(OP_MKDIR, &p, 0).map(|_| fshost::note_name(&p)) } else { Err(EEXIST) }))
}
/// There are no links on these volumes, and nobody makes any.
extern "C" fn no_links() -> c_int {
    failed(EPERM)
}
unsafe extern "C" fn readlink(path: *const c_char, _to: *mut u8, _room: usize) -> isize {
    match path_at(path).and_then(|p| facts(&p)) {
        Ok(_) => failed(EINVAL),
        Err(code) => failed(code),
    }
}
unsafe extern "C" fn chdir(path: *const c_char) -> c_int {
    done(path_at(path).and_then(|p| match fshost::kind(&p) {
        PathKind::Directory => {
            paths::set_current_dir(&p);
            Ok(())
        }
        PathKind::File => Err(ENOTDIR),
        PathKind::Missing => Err(ENOENT),
    }))
}

/// `text` into the caller's `room` bytes at `to`, or into new memory.
unsafe fn give(text: &str, to: *mut u8, room: usize) -> *mut u8 {
    let to = if to.is_null() { memory::allocate(room.max(text.len() + 1), 16) as *mut u8 } else { to };
    if !to.is_null() {
        core::ptr::copy_nonoverlapping(text.as_ptr(), to, text.len());
        *to.add(text.len()) = 0;
    }
    to
}
unsafe extern "C" fn getcwd(to: *mut u8, room: usize) -> *mut u8 {
    let now = paths::current_dir();
    if !to.is_null() && room <= now.len() {
        tls::errno().set(ERANGE);
        return core::ptr::null_mut();
    }
    give(&now, to, room)
}
unsafe extern "C" fn realpath(path: *const c_char, to: *mut u8) -> *mut u8 {
    match path_at(path).and_then(|p| facts(&p).map(|_| p)) {
        // PATH_MAX is what the caller's buffer has.
        Ok(p) if p.len() < 4096 => give(&p, to, 0),
        Ok(_) => {
            tls::errno().set(ERANGE);
            core::ptr::null_mut()
        }
        Err(code) => {
            tls::errno().set(code);
            core::ptr::null_mut()
        }
    }
}

struct Listing {
    names: Vec<(String, bool)>,
    at: usize,
    path: String,
    /// `struct dirent`: number, offset, length, kind, name.
    entry: [u64; 35],
}

unsafe extern "C" fn opendir(path: *const c_char) -> *mut Listing {
    let listing = path_at(path).and_then(|p| match fshost::kind(&p) {
        PathKind::Directory => Ok((fshost::list(&p).ok_or(EIO)?, p)),
        PathKind::File => Err(ENOTDIR),
        PathKind::Missing => Err(ENOENT),
    });
    match listing {
        Ok((found, path)) => {
            let names = [".", ".."].map(|n| (n.to_owned(), true)).into_iter().chain(found.into_iter().map(|(n, d)| (fshost::spelled(&path, n.trim_matches('/').to_owned()), d))).collect();
            Box::into_raw(Box::new(Listing { names, at: 0, path, entry: [0; 35] }))
        }
        Err(code) => {
            tls::errno().set(code);
            core::ptr::null_mut()
        }
    }
}
unsafe extern "C" fn readdir(d: *mut Listing) -> *mut u64 {
    let d = &mut *d;
    let Some((name, folder)) = d.names.get(d.at) else { return core::ptr::null_mut() };
    d.at += 1;
    d.entry = [0; 35];
    d.entry[0] = hash(&same(&format!("{}/{name}", d.path))) | 1;
    d.entry[1] = d.at as u64;
    let to = d.entry.as_mut_ptr() as *mut u8;
    *(to.add(16) as *mut u16) = 280;
    *to.add(18) = if *folder { 4 } else { 8 };
    core::ptr::copy_nonoverlapping(name.as_ptr(), to.add(19), name.len().min(255));
    d.entry.as_mut_ptr()
}
unsafe extern "C" fn closedir(d: *mut Listing) -> c_int {
    drop(Box::from_raw(d));
    0
}
unsafe extern "C" fn rewinddir(d: *mut Listing) {
    (*d).at = 0;
}

/// Puts letters for the `XXXXXX` at the end, so that nothing has the name.
unsafe fn unused_name(pattern: *mut u8, tail: usize, make: impl Fn(&str) -> Outcome<c_int>) -> Outcome<c_int> {
    let whole = super::text::length(pattern);
    if whole < 6 + tail || (whole - tail - 6..whole - tail).any(|n| *pattern.add(n) != b'X') {
        return Err(EINVAL);
    }
    for _ in 0..100 {
        let mut random = [0u8; 6];
        crypto::random(&mut random);
        for (n, r) in random.iter().enumerate() {
            *pattern.add(whole - tail - 6 + n) = b"abcdefghijklmnopqrstuvwxyz012345"[*r as usize % 32];
        }
        match make(&path_at(pattern as *const c_char)?) {
            Err(EEXIST) => {}
            result => return result,
        }
    }
    Err(EEXIST)
}
unsafe extern "C" fn mkostemps(pattern: *mut u8, tail: c_int, _flags: c_int) -> c_int {
    answer(unused_name(pattern, tail as usize, |p| open_path(p, 2 | O_CREAT | O_EXCL)))
}
unsafe extern "C" fn mkostemp(pattern: *mut u8, flags: c_int) -> c_int {
    mkostemps(pattern, 0, flags)
}
unsafe extern "C" fn mkstemp(pattern: *mut u8) -> c_int {
    mkostemps(pattern, 0, 0)
}
unsafe extern "C" fn mkdtemp(pattern: *mut u8) -> *mut u8 {
    match unused_name(pattern, 0, |p| if fshost::kind(p) == PathKind::Missing { op(OP_MKDIR, p, 0).map(|_| 0) } else { Err(EEXIST) }) {
        Ok(_) => pattern,
        Err(code) => {
            tls::errno().set(code);
            core::ptr::null_mut()
        }
    }
}
/// Owners, modes and times: there is nothing to change, but whether the file
/// is there matters (libgit2 asks that way).
unsafe extern "C" fn change(path: *const c_char) -> c_int {
    access(path, 0)
}
unsafe extern "C" fn change_at(_folder: c_int, path: *const c_char) -> c_int {
    access(path, 0)
}
extern "C" fn umask(_mode: u32) -> u32 {
    0o022
}

pub static FUNCTIONS: &[Function] = functions![
    open, "open64" => open, "__open_2" => open, "__open64_2" => open, openat, "openat64" => openat, creat, "creat64" => creat, close,
    read, "__read_chk" => read, write, pread, "pread64" => pread, "__pread_chk" => pread, "__pread64_chk" => pread, pwrite, "pwrite64" => pwrite,
    readv, writev, lseek, "lseek64" => lseek, ftruncate, "ftruncate64" => ftruncate, truncate, "truncate64" => truncate,
    fsync, "fdatasync" => fsync, "sync" => nothing_to_do, "syncfs" => nothing_to_do, posix_fallocate, "posix_fallocate64" => posix_fallocate,
    "posix_fadvise" => nothing_to_do, "posix_fadvise64" => nothing_to_do,
    dup, dup2, "dup3" => dup2, fcntl, "fcntl64" => fcntl, "flock" => nothing_to_do, "lockf" => nothing_to_do, "lockf64" => nothing_to_do, isatty, ioctl,
    stat, "stat64" => stat, "lstat" => stat, "lstat64" => stat, fstat, "fstat64" => fstat, fstatat, "fstatat64" => fstatat, "newfstatat" => fstatat,
    "__xstat" => xstat, "__xstat64" => xstat, "__lxstat" => xstat, "__lxstat64" => xstat, "__fxstat" => fxstat, "__fxstat64" => fxstat,
    access, faccessat, "euidaccess" => access, "eaccess" => access, unlink, rmdir, remove, rename, mkdir,
    "link" => no_links, "symlink" => no_links, readlink, chdir, getcwd, "__getcwd_chk" => getcwd, realpath, "__realpath_chk" => realpath,
    opendir, readdir, "readdir64" => readdir, closedir, rewinddir, mkostemps, mkostemp, "mkostemp64" => mkostemp, mkstemp, "mkstemp64" => mkstemp, mkdtemp,
    umask, "chmod" => change, "fchmod" => nothing_to_do, "fchmodat" => change_at, "chown" => change, "fchown" => nothing_to_do, "lchown" => change,
    "utime" => change, "utimes" => change, "lutimes" => change, "futimes" => nothing_to_do, "futimens" => nothing_to_do, "utimensat" => change_at,
];
