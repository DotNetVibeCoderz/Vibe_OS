//! RustCLR's file hooks (`Host::file_read` & co., behind `System.IO.File`
//! and `System.IO.Directory`) over the kernel's VFS syscalls, so ordinary
//! .NET file code runs on the device: `/disk/...`, `/ram/...`, `/usb0/...`.

use alloc::string::String;
use alloc::vec::Vec;

use rustclr_core::PathKind;

use crate::sys;

const FS_LIST: u64 = 29;
const FS_LIST_LONG: u64 = 81;
const FS_READ: u64 = 30;
const FS_WRITE: u64 = 32;
const FS_OP: u64 = 54;
const FS_APPEND: u64 = 68;

/// FS_WRITE / FS_APPEND take at most this much per call.
const CHUNK: usize = 1 << 20;

fn cpath(path: &str) -> Vec<u8> {
    let mut c = Vec::with_capacity(path.len() + 1);
    c.extend_from_slice(path.as_bytes());
    c.push(0);
    c
}

/// FS_OP stat: (size, is a directory), None when missing.
pub fn stat(path: &str) -> Option<(u64, bool)> {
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
            return true;
        }
    }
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
    !sys::is_err(sys::syscall(FS_OP, 2, a.as_ptr() as u64, b.as_ptr() as u64))
}

pub fn delete(path: &str) -> bool {
    let c = cpath(path);
    !sys::is_err(sys::syscall(FS_OP, 1, c.as_ptr() as u64, 0))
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
