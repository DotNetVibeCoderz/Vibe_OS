//! RustCLR's file hooks (`Host::file_read` & co., behind `System.IO.File`
//! and `System.IO.Directory`) over the kernel's VFS syscalls, so ordinary
//! .NET file code runs on the device: `/disk/...`, `/ram/...`, `/usb0/...`.

use alloc::borrow::ToOwned;
use alloc::collections::BTreeMap;
use alloc::string::String;
use alloc::vec::Vec;

use rustclr_core::PathKind;
use rustclr_thread::sync::Mutex;

use crate::sys;

const FS_LIST: u64 = 29;
const FS_LIST_LONG: u64 = 81;
const FS_READ: u64 = 30;
const FS_WRITE: u64 = 32;
const FS_OP: u64 = 54;
const FS_APPEND: u64 = 68;
const FS_READ_AT: u64 = 70;
const FS_WRITE_AT: u64 = 85;

/// FS_WRITE / FS_APPEND take at most this much per call.
const CHUNK: usize = 1 << 20;

/// How this program spelled the names it gave: FAT keeps a name of 8.3 shape
/// in upper case (kernel and apps count on that), and a listing says
/// `DAUN.TXT` for `daun.txt`. Native libraries compare names letter by letter
/// -- git stores them -- so `spelled` tells them what was written. Managed code
/// sees the volume's own names. Lower-cased path -> name.
static SPELLED: Mutex<BTreeMap<String, String>> = Mutex::new(BTreeMap::new());

/// `path` was given this name. The first spelling stays, as on any volume that
/// ignores case.
pub fn note_name(path: &str) {
    let name = path.rsplit('/').next().unwrap_or(path);
    let mut spelled = SPELLED.lock().unwrap();
    if name.len() <= 12 && name.bytes().any(|b| b.is_ascii_lowercase()) && spelled.len() < 1 << 16 {
        spelled.entry(path.to_lowercase()).or_insert_with(|| name.to_owned());
    }
}

/// `from`, and what is in it, is gone, or is called `to` now.
fn forget_name(from: &str, to: Option<&str>) {
    let (old, inside) = (from.to_lowercase(), from.to_lowercase() + "/");
    let mut spelled = SPELLED.lock().unwrap();
    spelled.remove(&old);
    let moved: Vec<String> = spelled.range(inside.clone()..).map(|(k, _)| k.clone()).take_while(|k| k.starts_with(&inside)).collect();
    for key in moved {
        let name = spelled.remove(&key);
        if let (Some(to), Some(name)) = (to, name) {
            spelled.insert(to.to_lowercase() + &key[old.len()..], name);
        }
    }
}

/// `name` in `folder` as this program wrote it.
pub fn spelled(folder: &str, name: String) -> String {
    if name.bytes().any(|b| b.is_ascii_lowercase()) {
        return name; // the volume keeps the case of this one
    }
    let key = alloc::format!("{}/{name}", folder.trim_end_matches('/')).to_lowercase();
    SPELLED.lock().unwrap().get(&key).cloned().unwrap_or(name)
}

/// After FS_OP moved `from`.
pub fn renamed(from: &str, to: &str) {
    forget_name(from, Some(to));
    note_name(to);
}

fn cpath(path: &str) -> Vec<u8> {
    let mut c = Vec::with_capacity(path.len() + 1);
    c.extend_from_slice(path.as_bytes());
    c.push(0);
    c
}

/// FS_OP stat: (size, is a directory), None when missing.
pub fn stat(path: &str) -> Option<(u64, bool)> {
    // Process starts them (proghost.rs); programs look whether they are there
    if matches!(path, "/bin/sh" | "/bin/bash" | "/usr/bin/bash" | "/usr/bin/env") {
        return Some((0, false));
    }
    let c = cpath(path);
    let mut st = [0u64; 4];
    let r = sys::syscall(FS_OP, 3, c.as_ptr() as u64, st.as_mut_ptr() as u64);
    if sys::is_err(r) {
        None
    } else {
        Some((st[0], st[1] != 0))
    }
}

pub fn read(path: &str) -> Option<Vec<u8>> {
    let (size, dir) = stat(path)?;
    if dir {
        return None;
    }
    if size == 0 {
        return Some(Vec::new());
    }
    let c = cpath(path);
    // One byte more than the size, so a file that grew in between shows as
    // a full buffer and is read again bigger.
    let mut cap = size as usize + 1;
    loop {
        let mut buf = alloc::vec![0u8; cap];
        let n = sys::syscall(FS_READ, c.as_ptr() as u64, buf.as_mut_ptr() as u64, cap as u64);
        if sys::is_err(n) {
            return None;
        }
        if (n as usize) < cap {
            buf.truncate(n as usize);
            return Some(buf);
        }
        if cap >= 256 << 20 {
            return None;
        }
        cap *= 2;
    }
}

pub fn write(path: &str, data: &[u8], append: bool) -> bool {
    let c = cpath(path);
    let mut rest = data;
    let mut first = !append;
    loop {
        let piece = &rest[..rest.len().min(CHUNK)];
        let op = if first { FS_WRITE } else { FS_APPEND };
        if sys::is_err(sys::syscall(op, c.as_ptr() as u64, piece.as_ptr() as u64, piece.len() as u64)) {
            return false;
        }
        first = false;
        rest = &rest[piece.len()..];
        if rest.is_empty() {
            note_name(path);
            return true;
        }
    }
}

/// What one FS_READ_AT / FS_WRITE_AT takes.
const PIECE: usize = 1 << 20;

/// Up to `bytes` bytes from `from` on into the memory at `to`; else the
/// kernel's answer.
///
/// # Safety
/// `to` has room for `bytes`.
pub unsafe fn read_at(path: &str, to: *mut u8, bytes: usize, from: u64) -> Result<usize, u64> {
    let c = cpath(path);
    let mut done = 0;
    while done < bytes {
        let piece = (bytes - done).min(PIECE);
        let r = sys::syscall(FS_READ_AT, c.as_ptr() as u64, to as u64 + done as u64, (from + done as u64) << 24 | piece as u64);
        if sys::is_err(r) {
            return Err(r);
        }
        done += r as usize;
        if (r as usize) < piece {
            break;
        }
    }
    Ok(done)
}

/// Writes over what is there from `to` on, and past its end.
pub fn write_at(path: &str, data: &[u8], to: u64) -> Result<(), u64> {
    let c = cpath(path);
    let mut at = to;
    for piece in data.chunks(PIECE) {
        let r = sys::syscall(FS_WRITE_AT, c.as_ptr() as u64, piece.as_ptr() as u64, at << 24 | piece.len() as u64);
        if sys::is_err(r) || r == 0 {
            return Err(r);
        }
        at += piece.len() as u64;
    }
    Ok(())
}

pub fn set_length(path: &str, length: u64) -> bool {
    let c = cpath(path);
    !sys::is_err(sys::syscall(FS_OP, 4, c.as_ptr() as u64, length))
}

pub fn kind(path: &str) -> PathKind {
    match stat(path) {
        Some((_, true)) => PathKind::Directory,
        Some((_, false)) => PathKind::File,
        // A mount point ("/disk") is a directory too, though not an entry --
        // looked up in the mount list: FS_LIST of a name that is not mounted
        // can still succeed (empty), which made "/ram" exist on ARM64.
        None if path == "/" || is_mount(path) => PathKind::Directory,
        None => PathKind::Missing,
    }
}

fn is_mount(path: &str) -> bool {
    let name = path.trim_matches('/');
    !name.is_empty()
        && !name.contains('/')
        && list("/").map_or(false, |m| m.iter().any(|(n, _)| n.trim_matches('/').eq_ignore_ascii_case(name)))
}

/// When `path` was last written, in Unix milliseconds (UTC).
pub fn written(path: &str) -> Option<i64> {
    let c = cpath(path);
    let mut st = [0u64; 4];
    let r = sys::syscall(FS_OP, 3, c.as_ptr() as u64, st.as_mut_ptr() as u64);
    (!sys::is_err(r)).then(|| sys::fat_millis(st[2])).flatten()
}

/// Rename or move (another mount: the kernel copies).
pub fn rename(from: &str, to: &str) -> bool {
    let (a, b) = (cpath(from), cpath(to));
    let done = !sys::is_err(sys::syscall(FS_OP, 2, a.as_ptr() as u64, b.as_ptr() as u64));
    if done {
        renamed(from, to);
    }
    done
}

pub fn delete(path: &str) -> bool {
    !sys::is_err(remove(path))
}

/// `delete`, with the kernel's answer.
pub fn remove(path: &str) -> u64 {
    let c = cpath(path);
    let answer = sys::syscall(FS_OP, 1, c.as_ptr() as u64, 0);
    if !sys::is_err(answer) {
        forget_name(path, None);
    }
    answer
}

/// mkdir for every missing component of `path`.
pub fn mkdir_all(path: &str) -> bool {
    let mut at = 0;
    while at < path.len() {
        let end = path[at + 1..].find('/').map(|p| p + at + 1).unwrap_or(path.len());
        let part = &path[..end];
        if !part.is_empty() && part != "/" && kind(part) == PathKind::Missing {
            let c = cpath(part);
            if sys::is_err(sys::syscall(FS_OP, 0, c.as_ptr() as u64, 0)) {
                return false;
            }
            note_name(part);
        }
        at = end;
    }
    kind(path) == PathKind::Directory
}

/// FS_LIST: (name, is a directory); "/" lists the mounts.
pub fn list(path: &str) -> Option<Vec<(String, bool)>> {
    let target = if path == "/" { "" } else { path.trim_end_matches('/') };
    let c = cpath(target);
    if let Some(mut out) = list_long(&c) {
        out.retain(|(n, _)| n != "." && n != "..");
        out.sort();
        return Some(out);
    }
    let mut cap = 128usize;
    loop {
        let mut buf = alloc::vec![0u8; 32 * cap];
        let n = sys::syscall(FS_LIST, c.as_ptr() as u64, buf.as_mut_ptr() as u64, cap as u64);
        if sys::is_err(n) {
            return None;
        }
        if (n as usize) < cap || cap >= 4096 {
            let mut out = Vec::new();
            for e in buf.chunks(32).take(n as usize) {
                let len = e[..24].iter().position(|&b| b == 0).unwrap_or(24);
                let name = String::from_utf8_lossy(&e[..len]).into_owned();
                if name != "." && name != ".." {
                    out.push((name, e[24] != 0));
                }
            }
            out.sort();
            return Some(out);
        }
        cap *= 2;
    }
}

/// FS_LIST_LONG (whole VFAT names, UTF-8); None on a kernel without it or a
/// missing folder.
pub fn list_long(c: &[u8]) -> Option<Vec<(String, bool)>> {
    let mut cap = 16 * 1024usize;
    loop {
        let mut buf = alloc::vec![0u8; cap];
        let n = sys::syscall(FS_LIST_LONG, c.as_ptr() as u64, buf.as_mut_ptr() as u64, cap as u64);
        if sys::is_err(n) {
            return None;
        }
        let n = n as usize;
        if n > cap {
            cap = n;
            continue;
        }
        let mut out = Vec::new();
        let mut at = 0usize;
        while at + 3 <= n {
            let len = u16::from_le_bytes([buf[at], buf[at + 1]]) as usize;
            let dir = buf[at + 2] & 1 != 0;
            let end = (at + 3 + len).min(n);
            out.push((String::from_utf8_lossy(&buf[at + 3..end]).into_owned(), dir));
            at = end;
        }
        return Some(out);
    }
}
