//! RustCLR's socket hook (`Host::socket`, behind .NET's `System.Net.Sockets`)
//! over the kernel's TCP_OP / NET_* / DNS_RESOLVE syscalls.
//!
//! Those syscalls never block (the managed `Buitenzorg.Net` classes poll), so
//! the blocking .NET calls are built here: a connect polls TCP_OP STATE, a
//! receive polls RECV, each waiting for [`activity`] between tries. The kernel has no "bytes waiting"
//! query, so `Available` and `Poll` read ahead into a per-socket buffer that
//! the next receive drains first. UDP is IPv4 only (NET_SEND's header carries
//! a 4-byte address); TCP takes IPv6 through CONNECT6. Port 0 (any) is
//! resolved here from 49152 up, since the kernel wants a real port.

use alloc::collections::BTreeMap;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, AtomicU64, Ordering};

use rustclr_core::sockets::{error, SocketOp, SocketReply, FOREVER};
use rustclr_thread::sync::Mutex;

use crate::sys;
use crate::threads::now_ns;

const NET_SOCKET: u64 = 34;
const NET_BIND: u64 = 35;
const NET_SEND: u64 = 36;
const NET_RECV: u64 = 37;
const NET_CLOSE: u64 = 38;
const NET_INFO: u64 = 39;
const TCP_OP: u64 = 64;
const DNS_RESOLVE: u64 = 65;
const DNS_RESOLVE6: u64 = 77;
const CONNECT: u64 = 0;
const SEND: u64 = 1;
const RECV: u64 = 2;
const STATE: u64 = 3;
const CLOSE: u64 = 4;
const LISTEN: u64 = 5;
const ACCEPT: u64 = 6;
const CONNECT6: u64 = 7;
const PEER: u64 = 8;
const WAIT: u64 = 9;

enum Kind {
    Tcp { k: u64, peer: (Vec<u8>, u16), local_port: u16, ahead: Vec<u8> },
    Listener { k: u64, addr: Vec<u8>, port: u16 },
    Udp { k: u64, addr: Vec<u8>, port: u16, ahead: Option<(Vec<u8>, Vec<u8>, u16)> },
}

static SOCKS: Mutex<BTreeMap<u64, Kind>> = Mutex::new(BTreeMap::new());
static NEXT: AtomicU64 = AtomicU64::new(1);
static EPHEMERAL: AtomicU32 = AtomicU32::new(0);

fn tcp(op: u64, k: u64, a1: u64, a2: u64) -> u64 {
    sys::syscall(TCP_OP, op | k << 8, a1, a2)
}

fn now_ms() -> u64 {
    now_ns() / 1_000_000
}

/// The number of things that happened on sockets, once it is not `seen` any
/// more or after `ms`. Ask it before looking at a socket, wait for it after.
fn activity(seen: u64, ms: u64) -> u64 {
    tcp(WAIT, 0, seen, ms.saturating_mul(1_000_000))
}

/// Waits for something on a socket, until `until` ([`now_ms`]) at most.
fn rest(seen: &mut u64, until: u64) {
    *seen = activity(*seen, until.saturating_sub(now_ms()).clamp(1, 1000));
}

fn deadline(timeout_ms: u32) -> u64 {
    if timeout_ms == FOREVER { u64::MAX } else { now_ms() + timeout_ms as u64 }
}

fn add(kind: Kind) -> SocketReply {
    let h = NEXT.fetch_add(1, Ordering::Relaxed);
    SOCKS.lock().unwrap().insert(h, kind);
    SocketReply::Handle(h)
}

fn ephemeral() -> u16 {
    49152 + (EPHEMERAL.fetch_add(1, Ordering::Relaxed) % 16000) as u16
}

/// Our IPv4 address (NET_INFO), for endpoints.
fn local_ip() -> Vec<u8> {
    let mut info = [0u8; 48];
    if sys::is_err(sys::syscall(NET_INFO, info.as_mut_ptr() as u64, 0, 0)) {
        return alloc::vec![127, 0, 0, 1];
    }
    info[..4].to_vec()
}

/// A 4-byte address, unmapping `::ffff:a.b.c.d`. 127.x and 0.0.0.0 (and
/// `::1`) become our own address: the kernel has no separate loopback
/// interface, a packet to its own address stays in the box.
fn v4(addr: &[u8]) -> Option<[u8; 4]> {
    let a = match addr.len() {
        4 => [addr[0], addr[1], addr[2], addr[3]],
        16 if addr[..10].iter().all(|b| *b == 0) && addr[10] == 0xFF && addr[11] == 0xFF => {
            [addr[12], addr[13], addr[14], addr[15]]
        }
        16 if addr[..15].iter().all(|b| *b == 0) && addr[15] == 1 => [127, 0, 0, 1],
        _ => return None,
    };
    if a[0] == 127 || a == [0, 0, 0, 0] {
        let me = local_ip();
        return Some([me[0], me[1], me[2], me[3]]);
    }
    Some(a)
}

/// 127.x or `::1`, also as `::ffff:127.x`.
fn loopback(addr: &[u8]) -> bool {
    match addr.len() {
        4 => addr[0] == 127,
        16 => addr[..15].iter().all(|b| *b == 0) && addr[15] == 1 || addr[..12] == [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF] && addr[12] == 127,
        _ => false,
    }
}

/// The other end of a connection a listener took; this machine is 127.0.0.1.
fn peer(k: u64) -> (Vec<u8>, u16) {
    let mut who = [0u8; 18];
    if tcp(PEER, k, who.as_mut_ptr() as u64, 0) != 0 {
        return (alloc::vec![0, 0, 0, 0], 0);
    }
    let port = u16::from_be_bytes([who[16], who[17]]);
    let addr = if who[10..12] == [0xFF, 0xFF] && who[..10] == [0; 10] { who[12..16].to_vec() } else { who[..16].to_vec() };
    (if addr == local_ip() { alloc::vec![127, 0, 0, 1] } else { addr }, port)
}

fn cstr(s: &str) -> Vec<u8> {
    let mut v = Vec::from(s.as_bytes());
    v.push(0);
    v
}

/// Reads whatever a TCP socket has now into `ahead`; answers the state.
fn fill_tcp(k: u64, ahead: &mut Vec<u8>) -> u64 {
    let mut buf = [0u8; 16384];
    let n = tcp(RECV, k, buf.as_mut_ptr() as u64, buf.len() as u64);
    if !sys::is_err(n) && n > 0 {
        ahead.extend_from_slice(&buf[..n as usize]);
    }
    let st = tcp(STATE, k, 0, 0);
    if sys::is_err(st) { 3 } else { st }
}

/// The kernel's largest UDP payload (`net::UDP_MAX_PAYLOAD`): NET_RECV
/// refuses a larger buffer and NET_SEND a larger datagram.
const UDP_MAX: usize = 1024;

/// The next datagram, if one is queued (non-blocking). The whole datagram
/// is taken (at most [`UDP_MAX`]); the caller trims it to what was asked.
fn recv_udp(k: u64, _max: usize) -> Option<(Vec<u8>, Vec<u8>, u16)> {
    let mut buf = alloc::vec![0u8; 16 + UDP_MAX];
    let n = sys::syscall(NET_RECV, k, buf.as_mut_ptr() as u64, (buf.len() - 16) as u64);
    if sys::is_err(n) || n == 0 {
        return None;
    }
    let addr = buf[..4].to_vec();
    let port = u32::from_le_bytes([buf[4], buf[5], buf[6], buf[7]]) as u16;
    let data = buf[16..16 + n as usize].to_vec();
    Some((data, addr, port))
}

pub fn socket(op: SocketOp<'_>) -> SocketReply {
    use SocketReply::*;
    match op {
        SocketOp::Resolve(name) => {
            let c = cstr(name);
            let mut out = Vec::new();
            let r = sys::syscall(DNS_RESOLVE, c.as_ptr() as u64, 0, 0);
            if !sys::is_err(r) {
                out.push((r as u32).to_be_bytes().to_vec());
            }
            let mut v6 = [0u8; 16];
            if !sys::is_err(sys::syscall(DNS_RESOLVE6, c.as_ptr() as u64, v6.as_mut_ptr() as u64, 0)) {
                out.push(v6.to_vec());
            }
            if out.is_empty() { Error(error::HOST_NOT_FOUND) } else { Addresses(out) }
        }
        SocketOp::HostName => Name("buitenzorg".into()),
        SocketOp::Connect { addr, port, timeout_ms } => {
            let k = match v4(addr) {
                Some(a) => tcp(CONNECT, 0, u32::from_be_bytes(a) as u64, port as u64),
                None if addr.len() == 16 => tcp(CONNECT6, 0, addr.as_ptr() as u64, port as u64),
                None => return Error(error::ADDRESS_FAMILY_NOT_SUPPORTED),
            };
            if sys::is_err(k) || k == 0 {
                return Error(error::NETWORK_UNREACHABLE);
            }
            let until = deadline(if timeout_ms == FOREVER { 21_000 } else { timeout_ms });
            let mut seen = activity(0, 0);
            loop {
                match tcp(STATE, k, 0, 0) {
                    1 | 2 => break,
                    0 if now_ms() < until => rest(&mut seen, until),
                    0 => {
                        tcp(CLOSE, k, 0, 0);
                        return Error(error::TIMED_OUT);
                    }
                    _ => {
                        tcp(CLOSE, k, 0, 0);
                        return Error(error::CONNECTION_REFUSED);
                    }
                }
            }
            add(Kind::Tcp { k, peer: (addr.to_vec(), port), local_port: ephemeral(), ahead: Vec::new() })
        }
        SocketOp::Listen { addr, port, backlog: _ } => {
            for attempt in 0..64 {
                let p = if port != 0 { port } else { ephemeral() };
                let k = tcp(LISTEN, 0, loopback(addr) as u64 * if addr.len() == 16 && addr[10] == 0 { 2 } else { 1 }, p as u64);
                if !sys::is_err(k) && k != 0 {
                    return add(Kind::Listener { k, addr: addr.to_vec(), port: p });
                }
                if port != 0 || attempt == 63 {
                    break;
                }
            }
            Error(error::ADDRESS_ALREADY_IN_USE)
        }
        SocketOp::Accept { h, timeout_ms } => {
            let (k, port) = match SOCKS.lock().unwrap().get(&h) {
                Some(Kind::Listener { k, port, .. }) => (*k, *port),
                _ => return Error(error::INVALID_ARGUMENT),
            };
            let until = deadline(timeout_ms);
            let mut seen = activity(0, 0);
            loop {
                let c = tcp(ACCEPT, k, 0, 0);
                if !sys::is_err(c) && c != 0 {
                    return add(Kind::Tcp { k: c, peer: peer(c), local_port: port, ahead: Vec::new() });
                }
                if sys::is_err(c) {
                    return Error(error::INVALID_ARGUMENT);
                }
                if now_ms() >= until {
                    return TimedOut;
                }
                rest(&mut seen, until);
            }
        }
        SocketOp::UdpBind { addr, port } => {
            if !addr.iter().all(|b| *b == 0) && v4(addr).is_none() {
                return Error(error::ADDRESS_FAMILY_NOT_SUPPORTED);
            }
            let k = sys::syscall(NET_SOCKET, 0, 0, 0);
            if sys::is_err(k) || k == 0 {
                return Error(error::NETWORK_DOWN);
            }
            for attempt in 0..64 {
                let p = if port != 0 { port } else { ephemeral() };
                if !sys::is_err(sys::syscall(NET_BIND, k, p as u64, 0)) {
                    return add(Kind::Udp { k, addr: addr.to_vec(), port: p, ahead: None });
                }
                if port != 0 || attempt == 63 {
                    break;
                }
            }
            sys::syscall(NET_CLOSE, k, 0, 0);
            Error(error::ADDRESS_ALREADY_IN_USE)
        }
        SocketOp::Send { h, data } => {
            let k = match SOCKS.lock().unwrap().get(&h) {
                Some(Kind::Tcp { k, .. }) => *k,
                _ => return Error(error::NOT_CONNECTED),
            };
            let mut sent = 0;
            let mut seen = activity(0, 0);
            while sent < data.len() {
                let chunk = &data[sent..(sent + 65536).min(data.len())];
                let n = tcp(SEND, k, chunk.as_ptr() as u64, chunk.len() as u64);
                if sys::is_err(n) {
                    return if sent > 0 { Count(sent) } else { Error(error::CONNECTION_RESET) };
                }
                if n == 0 {
                    if tcp(STATE, k, 0, 0) >= 3 {
                        return if sent > 0 { Count(sent) } else { Error(error::CONNECTION_RESET) };
                    }
                    rest(&mut seen, u64::MAX);
                }
                sent += n as usize;
            }
            Count(sent)
        }
        SocketOp::Recv { h, max, timeout_ms } => {
            let until = deadline(timeout_ms);
            let mut seen = activity(0, 0);
            loop {
                let mut socks = SOCKS.lock().unwrap();
                match socks.get_mut(&h) {
                    Some(Kind::Tcp { k, ahead, .. }) => {
                        let state = if ahead.is_empty() { fill_tcp(*k, ahead) } else { 1 };
                        if !ahead.is_empty() {
                            let n = max.min(ahead.len());
                            let out: Vec<u8> = ahead.drain(..n).collect();
                            return Data(out);
                        }
                        if state >= 2 {
                            return Data(Vec::new());
                        }
                    }
                    Some(Kind::Udp { k, ahead, .. }) => {
                        if let Some((d, _, _)) = ahead.take().or_else(|| recv_udp(*k, max)) {
                            return Data(d.into_iter().take(max).collect());
                        }
                    }
                    _ => return Error(error::NOT_CONNECTED),
                }
                drop(socks);
                if now_ms() >= until {
                    return TimedOut;
                }
                rest(&mut seen, until);
            }
        }
        SocketOp::SendTo { h, addr, port, data } => {
            let k = match SOCKS.lock().unwrap().get(&h) {
                Some(Kind::Udp { k, .. }) => *k,
                _ => return Error(error::INVALID_ARGUMENT),
            };
            let Some(a) = v4(addr) else { return Error(error::ADDRESS_FAMILY_NOT_SUPPORTED) };
            let mut buf = Vec::with_capacity(16 + data.len());
            buf.extend_from_slice(&a);
            buf.extend_from_slice(&(port as u32).to_le_bytes());
            buf.extend_from_slice(&(data.len() as u64).to_le_bytes());
            buf.extend_from_slice(data);
            let n = sys::syscall(NET_SEND, k, buf.as_ptr() as u64, data.len() as u64);
            if sys::is_err(n) { Error(error::MESSAGE_SIZE) } else { Count(n as usize) }
        }
        SocketOp::RecvFrom { h, max, timeout_ms } => {
            let until = deadline(timeout_ms);
            let mut seen = activity(0, 0);
            loop {
                let mut socks = SOCKS.lock().unwrap();
                let Some(Kind::Udp { k, ahead, .. }) = socks.get_mut(&h) else { return Error(error::INVALID_ARGUMENT) };
                if let Some((d, a, p)) = ahead.take().or_else(|| recv_udp(*k, max)) {
                    return From(d.into_iter().take(max).collect(), a, p);
                }
                drop(socks);
                if now_ms() >= until {
                    return TimedOut;
                }
                rest(&mut seen, until);
            }
        }
        SocketOp::Available { h } => {
            let mut socks = SOCKS.lock().unwrap();
            match socks.get_mut(&h) {
                Some(Kind::Tcp { k, ahead, .. }) => {
                    fill_tcp(*k, ahead);
                    Count(ahead.len())
                }
                Some(Kind::Udp { k, ahead, .. }) => {
                    if ahead.is_none() {
                        *ahead = recv_udp(*k, 65536);
                    }
                    Count(ahead.as_ref().map_or(0, |(d, _, _)| d.len()))
                }
                _ => Count(0),
            }
        }
        SocketOp::Poll { h, write, timeout_ms } => {
            if write {
                return Bool(SOCKS.lock().unwrap().contains_key(&h));
            }
            let until = deadline(timeout_ms);
            let mut seen = activity(0, 0);
            loop {
                let ready = {
                    let mut socks = SOCKS.lock().unwrap();
                    match socks.get_mut(&h) {
                        Some(Kind::Tcp { k, ahead, .. }) => {
                            let st = fill_tcp(*k, ahead);
                            !ahead.is_empty() || st >= 2
                        }
                        Some(Kind::Udp { k, ahead, .. }) => {
                            if ahead.is_none() {
                                *ahead = recv_udp(*k, 65536);
                            }
                            ahead.is_some()
                        }
                        // A pending connection cannot be looked at without
                        // taking it; a listener reads as not ready.
                        Some(Kind::Listener { .. }) => false,
                        None => return Error(error::INVALID_ARGUMENT),
                    }
                };
                if ready {
                    return Bool(true);
                }
                if now_ms() >= until {
                    return Bool(false);
                }
                rest(&mut seen, until);
            }
        }
        SocketOp::Shutdown { .. } => Done,
        SocketOp::Close { h } => {
            match SOCKS.lock().unwrap().remove(&h) {
                Some(Kind::Tcp { k, .. }) | Some(Kind::Listener { k, .. }) => {
                    tcp(CLOSE, k, 0, 0);
                }
                Some(Kind::Udp { k, .. }) => {
                    sys::syscall(NET_CLOSE, k, 0, 0);
                }
                None => {}
            }
            Done
        }
        SocketOp::LocalEndPoint { h } => match SOCKS.lock().unwrap().get(&h) {
            Some(Kind::Tcp { local_port, peer, .. }) => EndPoint(if loopback(&peer.0) { alloc::vec![127, 0, 0, 1] } else { local_ip() }, *local_port),
            Some(Kind::Listener { addr, port, .. }) | Some(Kind::Udp { addr, port, .. }) => EndPoint(addr.clone(), *port),
            None => Error(error::INVALID_ARGUMENT),
        },
        SocketOp::RemoteEndPoint { h } => match SOCKS.lock().unwrap().get(&h) {
            Some(Kind::Tcp { peer, .. }) => EndPoint(peer.0.clone(), peer.1),
            _ => Error(error::NOT_CONNECTED),
        },
        SocketOp::NoDelay { .. } => Done,
        SocketOp::Activity { seen, timeout_ms } => Handle(activity(seen, timeout_ms as u64)),
    }
}
