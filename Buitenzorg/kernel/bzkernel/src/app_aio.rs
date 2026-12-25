//! Asynchronous I/O for applications (`AIO_OP`, io_uring-style): a program
//! puts requests into a ring in its own memory and picks up the results from
//! a second one, instead of waiting inside a system call for each.
//!
//! A request *is* a system call: its number and arguments
//! ([`bz_abi::AioSqe`]). Kernel tasks that live in the program's address space
//! ("aio" in `ps`) take the requests and run them through
//! `syscall::dispatch_from_user`, so permissions, the file sandbox and the
//! checks of user pointers are those of the call made directly. Which calls
//! may be queued is a list ([`allowed`]): those that read, write or wait.
//!
//! The rings are user memory and may change at any time. The kernel keeps its
//! own copy of the indices it writes, reads each request once, and checks the
//! pages before it touches them, as every system call does.
//!
//! Up to [`MAX_WORKERS`] requests of a ring run at the same time; another
//! worker is started when a request could run and all are busy, so a file read
//! does not wait for a DNS lookup. File requests of one ring run one after the
//! other, in order (the VFS does one operation at a time anyway); the others
//! finish in any order. A request with `DRAIN` starts after all before it
//! have finished, and those after it wait for it.

use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, AtomicU64, Ordering};
use spin::Mutex;

use crate::task;
use bz_abi::{aio_op, sysno, syserr, AioCqe, AioRing, AioSqe};

/// Requests of one ring that run at the same time.
const MAX_WORKERS: u32 = 4;
/// Rings of one program.
const MAX_RINGS: u64 = 8;

struct Ring {
    pid: u64,
    id: u64,
    /// The program's [`AioRing`], with the requests and results behind it.
    at: u64,
    entries: u32,
    /// Requests taken (the ring's `sq_head`) and results written (`cq_tail`).
    taken: u32,
    done: u32,
    /// Requests being run, and whether one of them is a `DRAIN`.
    running: u32,
    draining: bool,
    /// A file request is being run.
    in_files: bool,
    workers: u32,
    /// Workers started that have not looked for their ring yet.
    starting: u32,
    /// Workers waiting for requests.
    idle: u32,
    closing: bool,
}

/// Never held while taking the scheduler's lock or running a request.
static RINGS: Mutex<Vec<Ring>> = Mutex::new(Vec::new());
/// Counts everything a sleeping worker may be waiting for (of any ring).
static KICKS: AtomicU64 = AtomicU64::new(0);
static SERVED: AtomicU64 = AtomicU64::new(0);

/// Where the workers of a program sleep.
fn wait_key(pid: u64) -> u64 {
    0xA6 << 48 | pid
}

fn kick(pid: u64) {
    KICKS.fetch_add(1, Ordering::SeqCst);
    task::futex_wake(wait_key(pid), u64::MAX);
}

/// The calls a request may name: nothing (0), files, waiting, names, TCP and
/// compute.
pub fn allowed(nr: u64) -> bool {
    matches!(
        nr,
        sysno::ABI_VERSION
            | sysno::FS_LIST
            | sysno::FS_LIST_LONG
            | sysno::FS_READ
            | sysno::FS_READ_AT
            | sysno::FS_WRITE
            | sysno::FS_APPEND
            | sysno::FS_WRITE_AT
            | sysno::FS_OP
            | sysno::SLEEP_UNTIL
            | sysno::PROC_WAIT
            | sysno::TCP_OP
            | sysno::DNS_RESOLVE
            | sysno::DNS_RESOLVE6
            | sysno::COMPUTE_OP
    )
}

fn is_file(nr: u64) -> bool {
    matches!(nr, sysno::FS_LIST | sysno::FS_LIST_LONG | sysno::FS_READ | sysno::FS_READ_AT | sysno::FS_WRITE | sysno::FS_APPEND | sysno::FS_WRITE_AT | sysno::FS_OP)
}

/// Requests served since the start.
pub fn served() -> u64 {
    SERVED.load(Ordering::Relaxed)
}

impl Ring {
    fn bytes(entries: u32) -> u64 {
        (core::mem::size_of::<AioRing>() + entries as usize * (core::mem::size_of::<AioSqe>() + 2 * core::mem::size_of::<AioCqe>())) as u64
    }

    /// The program may have unmapped its ring.
    fn mapped(&self) -> bool {
        crate::memory::validate_user_range(self.at, Ring::bytes(self.entries), true)
    }

    /// An index of the ring (they are its first four words).
    fn word(&self, n: u64) -> &AtomicU32 {
        unsafe { &*((self.at + 4 * n) as *const AtomicU32) }
    }

    fn requests(&self) -> *const AioSqe {
        (self.at + core::mem::size_of::<AioRing>() as u64) as *const AioSqe
    }

    fn results(&self) -> *mut AioCqe {
        unsafe { self.requests().add(self.entries as usize) as *mut AioCqe }
    }

    /// Requests not taken yet (a nonsense tail counts as none).
    fn waiting(&self) -> u32 {
        let n = self.word(1).load(Ordering::Acquire).wrapping_sub(self.taken);
        if n <= self.entries { n } else { 0 }
    }

    /// Results the program has not picked up.
    fn unread(&self) -> u32 {
        let n = self.done.wrapping_sub(self.word(2).load(Ordering::Acquire));
        n.min(2 * self.entries)
    }

    /// The next request, if it may start now.
    fn next(&self) -> Option<AioSqe> {
        if self.closing || self.draining || self.waiting() == 0 || self.running + self.unread() >= 2 * self.entries {
            return None;
        }
        let at = (self.taken & (self.entries - 1)) as usize;
        let sqe = unsafe { self.requests().add(at).read_volatile() };
        let must_wait = (sqe.flags & aio_op::DRAIN != 0 && self.running > 0) || (self.in_files && is_file(sqe.op as u64));
        (!must_wait).then_some(sqe)
    }

    fn take(&mut self) -> Option<AioSqe> {
        let sqe = self.next()?;
        self.draining = sqe.flags & aio_op::DRAIN != 0;
        self.in_files |= is_file(sqe.op as u64);
        self.taken = self.taken.wrapping_add(1);
        self.word(0).store(self.taken, Ordering::Release);
        self.running += 1;
        Some(sqe)
    }

    /// Counts in one more worker if a request could run now and none is free;
    /// the caller starts it.
    fn grow(&mut self) -> bool {
        let more = self.idle + self.starting == 0 && self.workers < MAX_WORKERS && self.next().is_some();
        self.workers += more as u32;
        self.starting += more as u32;
        more
    }

    fn finish(&mut self, nr: u64, user_data: u64, result: u64) {
        let at = (self.done & (2 * self.entries - 1)) as usize;
        self.running -= 1;
        self.draining = false;
        if is_file(nr) {
            self.in_files = false;
        }
        self.done = self.done.wrapping_add(1);
        if self.mapped() {
            unsafe { self.results().add(at).write_volatile(AioCqe { user_data, result }) };
            self.word(3).store(self.done, Ordering::Release);
        }
    }
}

fn with<R>(pid: u64, id: u64, f: impl FnOnce(&mut Ring) -> R) -> Option<R> {
    RINGS.lock().iter_mut().find(|r| r.pid == pid && r.id == id).map(f)
}

/// A worker: a kernel task in the program's address space.
fn worker() {
    let pid = task::current_space().id;
    let Some(id) = RINGS.lock().iter_mut().find(|r| r.pid == pid && r.starting > 0).map(|r| {
        r.starting -= 1;
        r.id
    }) else {
        return;
    };
    while task::is_alive() {
        let seen = KICKS.load(Ordering::SeqCst);
        // Ok = run this, Err(true) = nothing to do now, Err(false) = the end
        let next = with(pid, id, |r| {
            if r.closing || !r.mapped() {
                return Err(false);
            }
            let sqe = r.take();
            r.idle += sqe.is_none() as u32;
            // this one is busy from here: the next request needs another
            sqe.map(|sqe| (sqe, r.grow())).ok_or(true)
        });
        match next {
            Some(Ok((sqe, more))) => {
                if more {
                    task::spawn_in_space("aio", worker);
                }
                let nr = sqe.op as u64;
                let result = if allowed(nr) { crate::syscall::dispatch_from_user(nr, sqe.a0, sqe.a1, sqe.a2) } else { syserr::INVAL };
                SERVED.fetch_add(1, Ordering::Relaxed);
                let at = with(pid, id, |r| {
                    r.finish(nr, sqe.user_data, result);
                    r.at + 12
                });
                if let Some(at) = at {
                    task::futex_wake_user(at, u64::MAX);
                }
                // a DRAIN may start now, or the ring may have been full
                kick(pid);
            }
            Some(Err(true)) => {
                task::block_while(wait_key(pid), || KICKS.load(Ordering::SeqCst) == seen);
                with(pid, id, |r| r.idle -= 1);
            }
            _ => break,
        }
    }
    with(pid, id, |r| r.workers -= 1);
    kick(pid); // CLOSE waits for the last one
}

/// SETUP: `at` = memory of the program for an [`AioRing`] with `entries`
/// requests; the ring's id.
fn setup(pid: u64, at: u64, entries: u64) -> u64 {
    if !(2..=aio_op::MAX_ENTRIES).contains(&entries) || !entries.is_power_of_two() || at % 64 != 0 {
        return syserr::INVAL;
    }
    let entries = entries as u32;
    if !crate::memory::validate_user_range(at, Ring::bytes(entries), true) {
        return syserr::INVAL;
    }
    let id = {
        let mut rings = RINGS.lock();
        let mine = |id: u64| rings.iter().any(|r| r.pid == pid && r.id == id);
        let Some(id) = (0..MAX_RINGS).find(|&id| !mine(id)) else { return syserr::INVAL };
        unsafe { (at as *mut AioRing).write_volatile(AioRing { entries, ..Default::default() }) };
        rings.push(Ring { pid, id, at, entries, taken: 0, done: 0, running: 0, draining: false, in_files: false, workers: 1, starting: 1, idle: 0, closing: false });
        id
    };
    task::spawn_in_space("aio", worker);
    id
}

/// ENTER: start what is queued and wait until `min` results can be picked up,
/// nothing is left to wait for, or `limit` nanoseconds passed (0 = no limit).
/// How many results there are.
fn enter(pid: u64, id: u64, min: u64, limit: u64) -> u64 {
    let start = crate::arch::cpu::nanos();
    let deadline = if limit == 0 { 0 } else { start.saturating_add(limit) };
    let mut first = true;
    loop {
        let state = with(pid, id, |r| {
            if r.closing || !r.mapped() {
                return None;
            }
            let more = r.grow();
            Some((r.unread() as u64, r.waiting() + r.running, r.at + 12, r.done, min.min(2 * r.entries as u64), more))
        });
        let Some(Some((unread, open, word, done, min, more))) = state else { return syserr::INVAL };
        if more {
            task::spawn_in_space("aio", worker);
        }
        if first {
            kick(pid);
            first = false;
        }
        if unread >= min || open == 0 || !task::is_alive() || (deadline != 0 && crate::arch::cpu::nanos() >= deadline) {
            return unread;
        }
        task::futex_wait_timeout_if(word, done, deadline);
    }
}

/// CLOSE: forget the ring once the requests being run have finished (queued
/// ones are dropped). After it the program may free the memory.
fn close(pid: u64, id: u64) -> u64 {
    if with(pid, id, |r| r.closing = true).is_none() {
        return syserr::INVAL;
    }
    kick(pid);
    loop {
        let seen = KICKS.load(Ordering::SeqCst);
        if with(pid, id, |r| r.workers).unwrap_or(0) == 0 || !task::is_alive() {
            break;
        }
        task::block_while(wait_key(pid), || KICKS.load(Ordering::SeqCst) == seen);
    }
    RINGS.lock().retain(|r| r.pid != pid || r.id != id);
    0
}

/// The `AIO_OP` system call.
pub fn syscall(a0: u64, a1: u64, a2: u64) -> u64 {
    let pid = task::current_space().id;
    if pid == 0 {
        return syserr::NOSYS; // the kernel has `aio.rs`
    }
    let id = a0 >> 8;
    match a0 & 0xFF {
        aio_op::SETUP => setup(pid, a1, a2),
        aio_op::ENTER => enter(pid, id, a1, a2),
        aio_op::CLOSE => close(pid, id),
        _ => syserr::INVAL,
    }
}

/// Whether the kernel still knows a ring of `pid`.
pub fn has_rings(pid: u64) -> bool {
    RINGS.lock().iter().any(|r| r.pid == pid)
}

/// The program ended (its workers with it).
pub fn release(pid: u64) {
    RINGS.lock().retain(|r| r.pid != pid);
}
