//! TCP for ring-3 programs (syscall `TCP_OP`): a per-process handle table
//! over the kernel's `tcp.rs` connections and listeners. A handle belongs to
//! the process that made it; `on_exit` closes whatever a program left open.
//! Only [`wait`] blocks: programs ask STATE / RECV (the syscalls run
//! `net::poll` first, so the stack moves while they wait).

use alloc::vec::Vec;
use bz_abi::tcp_state;
use core::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use spin::Mutex;

use crate::tcp::{self, State};

#[derive(Clone, Copy, PartialEq)]
enum Kind {
    Conn(u64),
    /// Port and what LISTEN was given: 0 from anywhere, 1 for 127.0.0.1, 2 for ::1.
    Listen(u16, u64),
    /// The other loopback address on the port of such a `Listen`. Connections
    /// come to that one; this takes over when it is closed.
    Also(u16, u64),
}

struct Handle {
    id: u64,
    pid: u64,
    kind: Kind,
}

struct Table {
    next: u64,
    handles: Vec<Handle>,
}

static TABLE: Mutex<Table> = Mutex::new(Table { next: 1, handles: Vec::new() });

/// Most a program may have queued and unsent on one connection.
const MAX_UNSENT: usize = 256 * 1024;
/// Largest single SEND / RECV.
pub const MAX_IO: usize = 64 * 1024;

fn add(pid: u64, kind: Kind) -> u64 {
    let mut t = TABLE.lock();
    let id = t.next;
    t.next += 1;
    t.handles.push(Handle { id, pid, kind });
    id
}

fn lookup(pid: u64, id: u64) -> Option<Kind> {
    TABLE.lock().handles.iter().find(|h| h.id == id && h.pid == pid).map(|h| h.kind)
}

pub fn connect(pid: u64, ip: [u8; 4], port: u16) -> Result<u64, &'static str> {
    if port == 0 {
        return Err("port 0");
    }
    crate::net::poll();
    let c = tcp::connect(ip, port)?;
    Ok(add(pid, Kind::Conn(c)))
}

pub fn connect6(pid: u64, ip: [u8; 16], port: u16) -> Result<u64, &'static str> {
    if port == 0 {
        return Err("port 0");
    }
    crate::net::poll();
    let c = tcp::connect6(&ip, port)?;
    Ok(add(pid, Kind::Conn(c)))
}

/// `scope`: 0 connections from anywhere, 1 and 2 from this machine only.
pub fn listen(pid: u64, port: u16, scope: u64) -> Result<u64, &'static str> {
    if port == 0 {
        return Err("port 0");
    }
    if scope != 0 && TABLE.lock().handles.iter().any(|h| h.pid == pid && h.kind == Kind::Listen(port, 3 - scope)) {
        if TABLE.lock().handles.iter().any(|h| h.pid == pid && h.kind == Kind::Also(port, scope)) {
            return Err("port already listening");
        }
        return Ok(add(pid, Kind::Also(port, scope)));
    }
    tcp::listen_from(port, scope != 0)?;
    Ok(add(pid, Kind::Listen(port, scope)))
}

pub fn accept(pid: u64, id: u64) -> Option<u64> {
    let Some(Kind::Listen(port, _)) = lookup(pid, id) else { return None };
    crate::net::poll();
    tcp::accept(port).map(|c| add(pid, Kind::Conn(c)))
}

/// Things that happened on sockets since boot, from 1; what [`wait`] waits on.
static ACTIVITY: AtomicU64 = AtomicU64::new(1);
static WAITERS: AtomicU64 = AtomicU64::new(0);
/// Frames to this machine itself wait to be looked at (by whoever polls).
static STIRRED: AtomicBool = AtomicBool::new(false);
const WAIT_KEY: u64 = 0x7C9 << 40;

/// Something happened on a socket. No lock but the caller's own.
pub fn happened() {
    ACTIVITY.fetch_add(1, Ordering::SeqCst);
    wake();
}

/// A frame for this machine itself was queued.
pub fn stirred() {
    STIRRED.store(true, Ordering::SeqCst);
    wake();
}

fn wake() {
    if WAITERS.load(Ordering::SeqCst) > 0 {
        crate::task::futex_wake(WAIT_KEY, u64::MAX);
    }
}

/// Wait until `ACTIVITY` is not `seen`, for `most_ns` at most. No network card
/// here interrupts, so the waiter looks at it: every millisecond, and less
/// often when nothing came for a while.
pub fn wait(seen: u64, most_ns: u64) -> u64 {
    if seen == u64::MAX {
        happened();
        return ACTIVITY.load(Ordering::SeqCst);
    }
    let start = crate::arch::cpu::nanos();
    let end = start.saturating_add(most_ns);
    WAITERS.fetch_add(1, Ordering::SeqCst);
    let n = loop {
        STIRRED.store(false, Ordering::SeqCst);
        crate::net::poll();
        let (n, now) = (ACTIVITY.load(Ordering::SeqCst), crate::arch::cpu::nanos());
        if n != seen || now >= end || crate::task::current_killed() {
            break n;
        }
        let nap = ((now - start) / 64).clamp(1_000_000, 8_000_000);
        crate::task::block_while_until(WAIT_KEY, end.min(now + nap), || {
            ACTIVITY.load(Ordering::SeqCst) == seen && !STIRRED.load(Ordering::SeqCst)
        });
    };
    WAITERS.fetch_sub(1, Ordering::SeqCst);
    n
}

/// The other end of a connection: its address (IPv4 mapped into IPv6) and port.
pub fn peer(pid: u64, id: u64) -> Option<[u8; 18]> {
    let Some(Kind::Conn(c)) = lookup(pid, id) else { return None };
    let (ip, port) = tcp::peer(c)?;
    let mut out = [0u8; 18];
    match ip {
        tcp::Addr::V4(a) => {
            out[10..12].fill(0xFF);
            out[12..16].copy_from_slice(&a);
        }
        tcp::Addr::V6(a) => out[..16].copy_from_slice(&a),
    }
    out[16..].copy_from_slice(&port.to_be_bytes());
    Some(out)
}

/// Bytes queued (0 when the send queue is full: try again later), or None
/// for a bad handle / a connection that can no longer send.
pub fn send(pid: u64, id: u64, data: &[u8]) -> Option<usize> {
    let Some(Kind::Conn(c)) = lookup(pid, id) else { return None };
    crate::net::poll();
    if !matches!(tcp::state(c), State::Established | State::CloseWait) {
        return None;
    }
    if tcp::unsent(c) > MAX_UNSENT {
        return Some(0);
    }
    Some(tcp::send(c, data))
}

pub fn recv(pid: u64, id: u64, max: usize) -> Option<Vec<u8>> {
    let Some(Kind::Conn(c)) = lookup(pid, id) else { return None };
    crate::net::poll();
    Some(tcp::recv(c, max.min(MAX_IO)))
}

pub fn state(pid: u64, id: u64) -> Option<u64> {
    let kind = lookup(pid, id)?;
    crate::net::poll();
    Some(match kind {
        Kind::Listen(..) | Kind::Also(..) => tcp_state::OPEN,
        Kind::Conn(c) => match tcp::state(c) {
            State::SynSent | State::SynReceived => tcp_state::CONNECTING,
            State::Established | State::FinWait => tcp_state::OPEN,
            State::CloseWait | State::LastAck if tcp::at_eof(c) => tcp_state::PEER_CLOSED,
            State::CloseWait | State::LastAck => tcp_state::OPEN,
            State::Closed if tcp::at_eof(c) || tcp::recv_pending(c) == 0 => tcp_state::CLOSED,
            State::Closed => tcp_state::OPEN, // closed, but data is still to be read
        },
    })
}

fn release(kind: Kind) {
    match kind {
        Kind::Conn(c) => tcp::close(c),
        Kind::Listen(port, _) => {
            let mut t = TABLE.lock();
            match t.handles.iter_mut().find(|h| matches!(h.kind, Kind::Also(p, _) if p == port)) {
                Some(h) => {
                    let Kind::Also(_, scope) = h.kind else { return };
                    h.kind = Kind::Listen(port, scope);
                }
                None => tcp::unlisten(port),
            }
        }
        Kind::Also(..) => {}
    }
}

pub fn close(pid: u64, id: u64) -> bool {
    let kind = {
        let mut t = TABLE.lock();
        let Some(i) = t.handles.iter().position(|h| h.id == id && h.pid == pid) else { return false };
        t.handles.remove(i).kind
    };
    release(kind);
    happened(); // another thread of the program may wait for it
    true
}

/// A program ended: close what it left open.
pub fn on_exit(pid: u64) {
    let gone: Vec<Kind> = {
        let mut t = TABLE.lock();
        let (mine, keep): (Vec<Handle>, Vec<Handle>) = core::mem::take(&mut t.handles).into_iter().partition(|h| h.pid == pid);
        t.handles = keep;
        mine.into_iter().map(|h| h.kind).collect()
    };
    for k in gone {
        release(k);
    }
}

/// How many handles a process holds (tests, `netstat`).
#[allow(dead_code)]
pub fn count(pid: u64) -> usize {
    TABLE.lock().handles.iter().filter(|h| h.pid == pid).count()
}

