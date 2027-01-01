//! Buitenzorg syscalls from the host (bz-abi numbers; the same table on every
//! architecture): x86-64 `syscall` (rax = number, rdi/rsi/rdx), ARM64
//! `svc #0` (x8, x0..x2), RISC-V `ecall` (a7, a0..a2). The result comes back
//! in rax / x0 / a0.

use core::sync::atomic::{AtomicI64, Ordering};
use alloc::string::String;
use alloc::vec::Vec;
use core::arch::asm;

pub const DEBUG_WRITE: u64 = 1;
pub const EXIT: u64 = 2;
pub const MMAP: u64 = 13;
pub const MPROTECT: u64 = 14;
pub const FS_READ: u64 = 30;
const FS_READ_AT: u64 = 70;
pub const FS_WRITE: u64 = 32;

/// Write a whole VFS file (FS_WRITE); false when it failed.
pub fn write_file(path: &str, data: &[u8]) -> bool {
    let mut cpath = Vec::with_capacity(path.len() + 1);
    cpath.extend_from_slice(path.as_bytes());
    cpath.push(0);
    !is_err(syscall(FS_WRITE, cpath.as_ptr() as u64, data.as_ptr() as u64, data.len() as u64))
}
pub const CLOCK_RTC: u64 = 33;
pub const PROC_ARGS: u64 = 42;

pub const PROT_NONE: u64 = 0;
pub const PROT_RW: u64 = 1 | 2;
/// With PROT_RW: a page gets its frame when it is first touched (a kernel that
/// does not know the flag commits all of them at once).
pub const PROT_LAZY: u64 = 8;

/// Error results live at the top of the u64 range (bz-abi `syserr`).
pub fn is_err(r: u64) -> bool {
    r >= u64::MAX - 16
}

#[cfg(target_arch = "x86_64")]
#[inline(always)]
pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let ret: u64;
    // The kernel restores only rcx/r11/rsp before sysretq: every argument
    // register and r8-r10 must be declared clobbered (see the notes in
    // userland/hello-csharp/bzstart.rs -- both bugs bit before).
    unsafe {
        asm!(
            "syscall",
            inlateout("rax") nr => ret,
            inlateout("rdi") a0 => _,
            inlateout("rsi") a1 => _,
            inlateout("rdx") a2 => _,
            lateout("rcx") _,
            lateout("r11") _,
            lateout("r8") _,
            lateout("r9") _,
            lateout("r10") _,
            options(nostack),
        );
    }
    ret
}

#[cfg(target_arch = "aarch64")]
#[inline(always)]
pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let ret: u64;
    unsafe {
        asm!(
            "svc #0",
            inlateout("x0") a0 => ret,
            inlateout("x1") a1 => _,
            inlateout("x2") a2 => _,
            in("x8") nr,
            options(nostack),
        );
    }
    ret
}

#[cfg(target_arch = "riscv64")]
#[inline(always)]
pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let ret: u64;
    unsafe {
        asm!(
            "ecall",
            inlateout("a0") a0 => ret,
            inlateout("a1") a1 => _,
            inlateout("a2") a2 => _,
            in("a7") nr,
            options(nostack),
        );
    }
    ret
}

/// Write text to the console (serial + framebuffer), in chunks the kernel
/// accepts.
pub fn print(s: &str) {
    for chunk in s.as_bytes().chunks(16 * 1024) {
        syscall(DEBUG_WRITE, chunk.as_ptr() as u64, chunk.len() as u64, 0);
    }
}

/// Prints to the error stream. False: it goes where the output goes.
pub fn print_error(s: &str) -> bool {
    const TTY_OP: u64 = 86;
    const ERROR: u64 = 7;
    s.as_bytes().chunks(16 * 1024).all(|chunk| !is_err(syscall(TTY_OP, ERROR, chunk.as_ptr() as u64, chunk.len() as u64)))
}

pub fn exit(code: u64) -> ! {
    syscall(EXIT, code, 0, 0);
    loop {}
}

/// Days since 1970-01-01 of a civil date (Howard Hinnant's days_from_civil).
fn days(y: i64, m: i64, d: i64) -> i64 {
    let y = if m <= 2 { y - 1 } else { y };
    let era = y.div_euclid(400);
    let yoe = y - era * 400;
    let mp = (m + 9) % 12;
    let doy = (153 * mp + 2) / 5 + d - 1;
    let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    era * 146_097 + doe - 719_468
}

/// How much memory the machine has, in MiB, if the kernel says so (SYS_STAT).
pub fn memory_mib() -> Option<u64> {
    const SYS_STAT: u64 = 12;
    let mut stat = [0u64; 16];
    let got = syscall(SYS_STAT, stat.as_mut_ptr() as u64, 0, 0);
    Some(stat[5]).filter(|mib| !is_err(got) && *mib != 0)
}

/// The time in UTC as Unix milliseconds (0 if unavailable). CLOCK_RTC gives
/// whole seconds of *local* time: the zone's offset is taken off, and the
/// monotonic clock supplies what is between two seconds.
pub fn unix_millis() -> i64 {
    /// Clock at monotonic 0; corrected when a second of the clock proves it
    /// too early or too late.
    static BASE: AtomicI64 = AtomicI64::new(0);
    let mut t = [0u64; 6];
    if syscall(CLOCK_RTC, t.as_mut_ptr() as u64, 0, 0) != 0 || t[0] < 1970 {
        return 0;
    }
    let second = (days(t[0] as i64, t[1] as i64, t[2] as i64) * 86_400 + (t[3] * 3600 + t[4] * 60 + t[5]) as i64) * 1000;
    let mono = (crate::threads::now_ns() / 1_000_000) as i64;
    let guess = BASE.load(Ordering::Relaxed) + mono;
    let now = guess.clamp(second, second + 999);
    if now != guess {
        BASE.store(now - mono, Ordering::Relaxed);
    }
    now - utc_offset_minutes() as i64 * 60_000
}

/// How far the chosen time zone is ahead of UTC: the `(UTC+5:30)` in the
/// zone's description (SETTING), asked again every two seconds.
pub fn utc_offset_minutes() -> i32 {
    const SETTING: u64 = 53;
    const TIMEZONE: u64 = 6;
    static MINUTES: AtomicI64 = AtomicI64::new(0);
    static ASKED: AtomicI64 = AtomicI64::new(i64::MIN);
    let now = (crate::threads::now_ns() / 1_000_000) as i64;
    let asked = ASKED.load(Ordering::Relaxed);
    if asked == i64::MIN || now - asked >= 2000 {
        let zone = syscall(SETTING, 0, TIMEZONE, 0);
        let mut text = [0u8; 64];
        let n = if is_err(zone) { zone } else { syscall(SETTING, 4, TIMEZONE | zone << 16, text.as_mut_ptr() as u64) };
        let found = if is_err(n) { None } else { core::str::from_utf8(&text[..(n as usize).min(64)]).ok().and_then(zone_minutes) };
        MINUTES.store(found.unwrap_or(0) as i64, Ordering::Relaxed);
        ASKED.store(now, Ordering::Relaxed);
    }
    MINUTES.load(Ordering::Relaxed) as i32
}

fn zone_minutes(text: &str) -> Option<i32> {
    let at = &text[text.rfind("UTC")? + 3..];
    let (sign, rest) = match at.as_bytes().first()? {
        b'-' => (-1, &at[1..]),
        _ => (1, &at[1..]),
    };
    let rest = rest.trim_end_matches(')');
    let (h, m) = rest.split_once(':').unwrap_or((rest, "0"));
    Some(sign * (h.parse::<i32>().ok()? * 60 + m.parse::<i32>().ok()?))
}

/// A FAT date (high half) and time, which are local, as Unix milliseconds in UTC.
pub fn fat_millis(stamp: u64) -> Option<i64> {
    let (d, t) = ((stamp >> 16) as i64 & 0xFFFF, stamp as i64 & 0xFFFF);
    if d == 0 {
        return None;
    }
    let seconds = days(1980 + (d >> 9), (d >> 5 & 15).max(1), (d & 31).max(1)) * 86_400 + (t >> 11) * 3600 + (t >> 5 & 63) * 60 + (t & 31) * 2;
    Some((seconds - utc_offset_minutes() as i64 * 60) * 1000)
}

/// This process's argument string (PROC_ARGS).
pub fn args() -> String {
    about(0)
}

/// The folder this process was started in.
pub fn folder() -> String {
    about(2)
}

fn about(what: u64) -> String {
    let mut buf = alloc::vec![0u8; 1024];
    let mut n = syscall(PROC_ARGS, buf.as_mut_ptr() as u64, buf.len() as u64, what);
    if is_err(n) {
        return String::new();
    }
    // PROC_ARGS returns the whole length: ask again when it did not fit
    // (`arsip buat X.ZIP *` can name many files)
    if n as usize >= buf.len() && n < 1 << 20 {
        buf = alloc::vec![0u8; n as usize + 1];
        n = syscall(PROC_ARGS, buf.as_mut_ptr() as u64, buf.len() as u64, what);
        if is_err(n) {
            return String::new();
        }
    }
    buf.truncate((n as usize).min(buf.len() - 1));
    String::from_utf8_lossy(&buf).into_owned()
}

/// Read a whole VFS file (FS_READ), growing the buffer until it fits.
pub fn read_file(path: &str) -> Option<Vec<u8>> {
    let mut cpath = Vec::with_capacity(path.len() + 1);
    cpath.extend_from_slice(path.as_bytes());
    cpath.push(0);
    let mut cap = 256 * 1024;
    loop {
        let mut buf = alloc::vec![0u8; cap];
        let n = syscall(FS_READ, cpath.as_ptr() as u64, buf.as_mut_ptr() as u64, cap as u64);
        if is_err(n) || n == 0 {
            return None;
        }
        if (n as usize) < cap {
            buf.truncate(n as usize);
            return Some(buf);
        }
        if cap >= 64 * 1024 * 1024 {
            return None;
        }
        cap *= 4;
    }
}

/// Part of a file; `None` when it has no `len` bytes from `offset` on.
pub fn read_at(path: &str, offset: usize, len: usize) -> Option<Vec<u8>> {
    let mut cpath = Vec::with_capacity(path.len() + 1);
    cpath.extend_from_slice(path.as_bytes());
    cpath.push(0);
    let mut buf = alloc::vec![0u8; len];
    let mut done = 0;
    while done < len {
        let n = (len - done).min(1 << 20);
        let at = ((offset + done) as u64) << 24 | n as u64;
        let got = syscall(FS_READ_AT, cpath.as_ptr() as u64, buf[done..].as_mut_ptr() as u64, at);
        if is_err(got) || got == 0 {
            return None;
        }
        done += got as usize;
    }
    Some(buf)
}

/// Run `f` on a fresh stack whose top is `top` (never returns).
pub fn run_on_stack(top: u64, f: extern "C" fn() -> !) -> ! {
    unsafe {
        #[cfg(target_arch = "x86_64")]
        asm!("mov rsp, {0}", "call {1}", "ud2", in(reg) top, in(reg) f, options(noreturn));
        #[cfg(target_arch = "aarch64")]
        asm!("mov sp, {0}", "blr {1}", "brk #0", in(reg) top, in(reg) f, options(noreturn));
        #[cfg(target_arch = "riscv64")]
        asm!("mv sp, {0}", "jalr {1}", "unimp", in(reg) top, in(reg) f, options(noreturn));
    }
}
