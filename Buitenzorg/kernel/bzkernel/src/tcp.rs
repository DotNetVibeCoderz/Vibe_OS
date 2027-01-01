//! TCP (RFC 793/9293, the parts a small server and client need): passive
//! open (listen / accept) and active open (connect), sequence numbers and
//! acknowledgements, the receive window, MSS-sized segments, retransmission
//! of unacknowledged data with exponential back-off, FIN / RST close.
//! Deliberately simple: out-of-order segments are dropped and re-acked (the
//! peer retransmits), no SACK / window scaling / Nagle / congestion control,
//! no TIME_WAIT (a closed connection is freed at once).
//!
//! IPv4 and IPv6: a connection's addresses are an [`Addr`]; segments arrive
//! through `input` (IPv4) / `input6` (IPv6) and leave through `emit`, which
//! picks the family. A listener takes connections of both families.
//!
//! Locking: `TCP` is never taken while `net::STACK` or `ipv6::STATE` is
//! held. Input arrives with no lock held; segments to send are collected
//! under `TCP` and handed to the IP layer after it is released.

use alloc::collections::VecDeque;
use alloc::vec::Vec;
use spin::Mutex;

use crate::net::Ipv4Addr;

pub const IPPROTO_TCP: u8 = 6;
const MSS: usize = 1460;
/// 1500 - 40 (IPv6) - 20 (TCP).
const MSS6: usize = 1440;
/// Announced with window scaling; without it (an old peer) at most 64 KiB.
const RCV_WINDOW: usize = 192 * 1024;
/// Our window is announced in units of 8 bytes.
const RCV_SHIFT: u8 = 3;
const RTO_NS: u64 = 400_000_000;
const MAX_RETRIES: u32 = 8;
/// How long a connection we closed waits for the peer to close it too.
const HALF_CLOSED_NS: u64 = 60_000_000_000;
/// How often a peer without room is asked again.
const PROBE_NS: u64 = 1_000_000_000;

const FIN: u8 = 0x01;
const SYN: u8 = 0x02;
const RST: u8 = 0x04;
const PSH: u8 = 0x08;
const ACK: u8 = 0x10;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum State {
    SynSent,
    SynReceived,
    Established,
    /// We sent FIN, waiting for its ACK / the peer's FIN.
    FinWait,
    /// The peer sent FIN; we may still send.
    CloseWait,
    /// Both sides sent FIN, waiting for the ACK of ours.
    LastAck,
    Closed,
}

/// An IPv4 or IPv6 address.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Addr {
    V4(Ipv4Addr),
    V6([u8; 16]),
}

impl Addr {
    fn mss(&self) -> usize {
        match self {
            Addr::V4(_) => MSS,
            Addr::V6(_) => MSS6,
        }
    }
}

impl core::fmt::Display for Addr {
    fn fmt(&self, f: &mut core::fmt::Formatter<'_>) -> core::fmt::Result {
        match self {
            Addr::V4(a) => f.write_str(&crate::net::fmt_ip(*a)),
            Addr::V6(a) => write!(f, "[{}]", crate::ipv6::fmt(a)),
        }
    }
}

struct Conn {
    id: u64,
    local_ip: Addr,
    local_port: u16,
    remote_ip: Addr,
    remote_port: u16,
    state: State,
    /// Oldest unacknowledged sequence number / next one to send.
    snd_una: u32,
    snd_nxt: u32,
    /// Bytes sent but not acknowledged (starting at snd_una), then unsent.
    unacked: VecDeque<u8>,
    pending: VecDeque<u8>,
    peer_window: usize,
    rcv_nxt: u32,
    rx: VecDeque<u8>,
    /// Data that arrived before what is missing in front of it, by sequence
    /// number, and its length in all; with FIN's place when that came early.
    early: Vec<(u32, Vec<u8>)>,
    early_len: usize,
    early_fin: Option<u32>,
    /// Both sides scale their windows: the peer's shift.
    scaled: Option<u8>,
    /// We owe a FIN (close requested, sent after the pending data).
    fin_queued: bool,
    fin_sent: bool,
    peer_fin: bool,
    last_tx_ns: u64,
    retries: u32,
    /// From a listener and not yet returned by `accept`.
    listener: Option<u16>,
    accepted: bool,
    /// The application closed its handle: free once the connection is closed.
    released: bool,
}

struct Tcp {
    conns: Vec<Conn>,
    /// (port, from this machine only)
    listeners: Vec<(u16, bool)>,
    next_id: u64,
    iss: u32,
    ephemeral: u16,
}

static TCP: Mutex<Tcp> = Mutex::new(Tcp { conns: Vec::new(), listeners: Vec::new(), next_id: 1, iss: 0x1000_0000, ephemeral: 49152 });

/// A segment to send: (source, destination, TCP header + payload).
type Out = (Addr, Addr, Vec<u8>);

/// Hand segments to the IP layer (no TCP lock held). An IPv6 segment whose
/// next hop is not known yet is dropped after a neighbour solicitation:
/// this may run inside `net::poll`, which must not wait; TCP retransmits.
fn emit(out: Vec<Out>) {
    for (src, dst, s) in out {
        match (src, dst) {
            (_, Addr::V4(d)) => crate::net::send_ipv4(d, IPPROTO_TCP, &s),
            (Addr::V6(sa), Addr::V6(da)) => {
                crate::ipv6::send_l4_nowait(&sa, &da, IPPROTO_TCP, &s);
            }
            _ => {}
        }
    }
}

fn now() -> u64 {
    crate::arch::cpu::nanos()
}

fn seq_lt(a: u32, b: u32) -> bool {
    (a.wrapping_sub(b) as i32) < 0
}

fn seq_le(a: u32, b: u32) -> bool {
    a == b || seq_lt(a, b)
}

fn checksum(src: &Addr, dst: &Addr, seg: &[u8]) -> u16 {
    let mut sum: u32 = 0;
    let mut add = |b: &[u8]| {
        let mut i = 0;
        while i + 1 < b.len() {
            sum += u16::from_be_bytes([b[i], b[i + 1]]) as u32;
            i += 2;
        }
        if i < b.len() {
            sum += (b[i] as u32) << 8;
        }
    };
    match (src, dst) {
        (Addr::V6(a), Addr::V6(b)) => {
            add(a);
            add(b);
            add(&(seg.len() as u32).to_be_bytes());
            add(&[0, 0, 0, IPPROTO_TCP]);
        }
        (Addr::V4(a), Addr::V4(b)) => {
            add(a);
            add(b);
            add(&[0, IPPROTO_TCP]);
            add(&(seg.len() as u16).to_be_bytes());
        }
        _ => return 0xFFFF, // mixed families: never valid
    }
    add(seg);
    while sum > 0xFFFF {
        sum = (sum & 0xFFFF) + (sum >> 16);
    }
    !(sum as u16)
}

fn segment(c: &Conn, seq: u32, flags: u8, data: &[u8]) -> Out {
    let syn = flags & SYN != 0;
    // window scaling is offered with SYN, and taken up in the answer
    let scale = syn && (flags & ACK == 0 || c.scaled.is_some());
    let hlen = if scale { 28 } else if syn { 24 } else { 20 };
    let mut s = Vec::with_capacity(hlen + data.len());
    s.extend_from_slice(&c.local_port.to_be_bytes());
    s.extend_from_slice(&c.remote_port.to_be_bytes());
    s.extend_from_slice(&seq.to_be_bytes());
    s.extend_from_slice(&(if flags & ACK != 0 { c.rcv_nxt } else { 0 }).to_be_bytes());
    s.push(((hlen / 4) as u8) << 4);
    s.push(flags);
    let room = RCV_WINDOW.saturating_sub(c.rx.len());
    let window = if c.scaled.is_some() && !syn { room >> RCV_SHIFT } else { room }.min(0xFFFF) as u16;
    s.extend_from_slice(&window.to_be_bytes());
    s.extend_from_slice(&[0, 0, 0, 0]); // checksum, urgent pointer
    if syn {
        s.extend_from_slice(&[2, 4]); // MSS option
        s.extend_from_slice(&(c.local_ip.mss() as u16).to_be_bytes());
    }
    if scale {
        s.extend_from_slice(&[1, 3, 3, RCV_SHIFT]); // no-op, window scale
    }
    s.extend_from_slice(data);
    let cs = checksum(&c.local_ip, &c.remote_ip, &s);
    s[16..18].copy_from_slice(&cs.to_be_bytes());
    (c.local_ip, c.remote_ip, s)
}

fn rst_for(src: Addr, dst: Addr, seg: &[u8], len: usize) -> Option<Out> {
    let flags = seg[13];
    if flags & RST != 0 {
        return None;
    }
    let (sport, dport) = (u16::from_be_bytes([seg[0], seg[1]]), u16::from_be_bytes([seg[2], seg[3]]));
    let seq = u32::from_be_bytes([seg[4], seg[5], seg[6], seg[7]]);
    let ack = u32::from_be_bytes([seg[8], seg[9], seg[10], seg[11]]);
    let mut s = Vec::with_capacity(20);
    s.extend_from_slice(&dport.to_be_bytes());
    s.extend_from_slice(&sport.to_be_bytes());
    let (my_seq, my_ack, f) = if flags & ACK != 0 {
        (ack, 0u32, RST)
    } else {
        let l = len as u32 + (flags & SYN != 0) as u32 + (flags & FIN != 0) as u32;
        (0, seq.wrapping_add(l), RST | ACK)
    };
    s.extend_from_slice(&my_seq.to_be_bytes());
    s.extend_from_slice(&my_ack.to_be_bytes());
    s.push(5 << 4);
    s.push(f);
    s.extend_from_slice(&[0, 0, 0, 0, 0, 0]);
    let cs = checksum(&dst, &src, &s);
    s[16..18].copy_from_slice(&cs.to_be_bytes());
    Some((dst, src, s))
}

impl Tcp {
    fn conn(&mut self, id: u64) -> Option<&mut Conn> {
        self.conns.iter_mut().find(|c| c.id == id)
    }

    fn new_conn(&mut self, local_ip: Addr, local_port: u16, remote_ip: Addr, remote_port: u16, state: State) -> Conn {
        self.iss = self.iss.wrapping_add(0x0010_3f05 ^ (now() as u32 & 0xFFFF));
        let id = self.next_id;
        self.next_id += 1;
        Conn {
            id,
            local_ip,
            local_port,
            remote_ip,
            remote_port,
            state,
            snd_una: self.iss,
            snd_nxt: self.iss,
            unacked: VecDeque::new(),
            pending: VecDeque::new(),
            peer_window: local_ip.mss(),
            rcv_nxt: 0,
            rx: VecDeque::new(),
            early: Vec::new(),
            early_len: 0,
            early_fin: None,
            scaled: None,
            fin_queued: false,
            fin_sent: false,
            peer_fin: false,
            last_tx_ns: now(),
            retries: 0,
            listener: None,
            accepted: false,
            released: false,
        }
    }
}

/// The window scale option of a SYN segment with a header of `doff` bytes.
fn scale_of(seg: &[u8], doff: usize) -> Option<u8> {
    let mut at = 20;
    while at < doff {
        match seg[at] {
            0 => break,
            1 => at += 1,
            kind => {
                let len = *seg.get(at + 1)? as usize;
                if len < 2 || at + len > doff {
                    break;
                }
                if kind == 3 && len == 3 {
                    return Some(seg[at + 2].min(14));
                }
                at += len;
            }
        }
    }
    None
}

/// Take data that starts at `seq` (at or before the next byte we wait for),
/// as much as there is room for. Returns whether all of it was taken.
fn take(c: &mut Conn, seq: u32, data: &[u8]) -> bool {
    let old = c.rcv_nxt.wrapping_sub(seq) as usize;
    if old >= data.len() {
        return true;
    }
    let new = &data[old..];
    let n = new.len().min(RCV_WINDOW.saturating_sub(c.rx.len()));
    c.rx.extend(&new[..n]);
    c.rcv_nxt = c.rcv_nxt.wrapping_add(n as u32);
    n == new.len()
}

/// Keep data that came too early, so that only what is missing has to be
/// sent again.
fn keep(c: &mut Conn, seq: u32, data: &[u8]) {
    let ahead = seq.wrapping_sub(c.rcv_nxt) as usize;
    if data.is_empty() || ahead + data.len() > RCV_WINDOW || c.early_len + data.len() > RCV_WINDOW {
        return;
    }
    let base = c.rcv_nxt;
    let i = c.early.partition_point(|e| e.0.wrapping_sub(base) < ahead as u32);
    if let Some(e) = c.early.get_mut(i) {
        if e.0 == seq {
            if data.len() > e.1.len() {
                c.early_len += data.len() - e.1.len();
                e.1 = data.to_vec();
            }
            return;
        }
    }
    c.early.insert(i, (seq, data.to_vec()));
    c.early_len += data.len();
}

/// Send what the window allows: pending data, then a queued FIN.
fn push(c: &mut Conn, out: &mut Vec<Out>) {
    if !matches!(c.state, State::Established | State::CloseWait | State::FinWait | State::LastAck) {
        return;
    }
    loop {
        let in_flight = c.unacked.len();
        let room = c.peer_window.saturating_sub(in_flight);
        if c.pending.is_empty() || room == 0 {
            break;
        }
        let n = c.pending.len().min(c.local_ip.mss()).min(room);
        let data: Vec<u8> = c.pending.drain(..n).collect();
        out.push(segment(c, c.snd_nxt, ACK | PSH, &data));
        c.snd_nxt = c.snd_nxt.wrapping_add(n as u32);
        c.unacked.extend(data);
        c.last_tx_ns = now();
    }
    if c.fin_queued && !c.fin_sent && c.pending.is_empty() {
        out.push(segment(c, c.snd_nxt, ACK | FIN, &[]));
        c.snd_nxt = c.snd_nxt.wrapping_add(1);
        c.fin_sent = true;
        c.last_tx_ns = now();
        c.state = if c.peer_fin { State::LastAck } else { State::FinWait };
    }
}

/// A TCP segment arrived (`seg` = header + payload, `len` = payload length
/// from the IP header). Called by `net` with no lock held.
pub fn input(src: Ipv4Addr, dst: Ipv4Addr, seg: &[u8]) {
    if !crate::firewall::allow_tcp_segment(Some(src), seg) {
        return;
    }
    let out = {
        let mut t = TCP.lock();
        input_locked(&mut t, Addr::V4(src), Addr::V4(dst), seg)
    };
    crate::appnet::happened();
    emit(out);
}

/// A TCP segment arrived over IPv6 (`seg` = header + payload). Called by
/// `ipv6::input` with no lock held.
pub fn input6(src: &[u8; 16], dst: &[u8; 16], seg: &[u8]) {
    if !crate::firewall::allow_tcp_segment(None, seg) {
        return;
    }
    let out = {
        let mut t = TCP.lock();
        input_locked(&mut t, Addr::V6(*src), Addr::V6(*dst), seg)
    };
    crate::appnet::happened();
    emit(out);
}

fn input_locked(t: &mut Tcp, src: Addr, dst: Addr, seg: &[u8]) -> Vec<Out> {
    let mut out = Vec::new();
    if seg.len() < 20 {
        return out;
    }
    let doff = ((seg[12] >> 4) as usize) * 4;
    if doff < 20 || doff > seg.len() || checksum(&src, &dst, seg) != 0 {
        return out;
    }
    let (sport, dport) = (u16::from_be_bytes([seg[0], seg[1]]), u16::from_be_bytes([seg[2], seg[3]]));
    let seq = u32::from_be_bytes([seg[4], seg[5], seg[6], seg[7]]);
    let ack = u32::from_be_bytes([seg[8], seg[9], seg[10], seg[11]]);
    let flags = seg[13];
    let window = u16::from_be_bytes([seg[14], seg[15]]) as usize;
    let data = &seg[doff..];

    let idx = t.conns.iter().position(|c| c.local_port == dport && c.remote_port == sport && c.remote_ip == src && c.state != State::Closed);
    let Some(i) = idx else {
        // a new connection to a listening port
        if flags & SYN != 0 && flags & ACK == 0 && t.listeners.iter().any(|&(p, here)| p == dport && (!here || src == dst)) {
            let mut c = t.new_conn(dst, dport, src, sport, State::SynReceived);
            c.rcv_nxt = seq.wrapping_add(1);
            c.peer_window = window.max(1);
            c.scaled = scale_of(seg, doff);
            c.listener = Some(dport);
            let syn_ack = segment(&c, c.snd_nxt, SYN | ACK, &[]);
            c.snd_nxt = c.snd_nxt.wrapping_add(1);
            out.push(syn_ack);
            t.conns.push(c);
        } else if let Some(r) = rst_for(src, dst, seg, data.len()) {
            out.push(r);
        }
        return out;
    };
    let c = &mut t.conns[i];
    if flags & RST != 0 {
        // believed only where the next data would be (or as the answer to SYN)
        let ours = if c.state == State::SynSent { flags & ACK != 0 && ack == c.snd_nxt } else { (seq.wrapping_sub(c.rcv_nxt) as usize) < RCV_WINDOW };
        if ours {
            c.state = State::Closed;
        }
        return out;
    }
    c.peer_window = match c.scaled {
        Some(s) if flags & SYN == 0 => window << s,
        _ => window,
    };

    if c.state == State::SynSent {
        if flags & SYN != 0 && flags & ACK != 0 && ack == c.snd_nxt {
            c.scaled = scale_of(seg, doff);
        }
        if flags & SYN != 0 && flags & ACK != 0 && ack == c.snd_nxt {
            c.rcv_nxt = seq.wrapping_add(1);
            c.snd_una = ack;
            c.state = State::Established;
            c.retries = 0;
            out.push(segment(c, c.snd_nxt, ACK, &[]));
            push(c, &mut out);
        }
        return out;
    }

    // acknowledgement of what we sent
    if flags & ACK != 0 && seq_lt(c.snd_una, ack) && seq_le(ack, c.snd_nxt) {
        let mut acked = ack.wrapping_sub(c.snd_una) as usize;
        if c.state == State::SynReceived {
            acked = acked.saturating_sub(1); // our SYN
            c.state = State::Established;
        }
        let data_acked = acked.min(c.unacked.len());
        c.unacked.drain(..data_acked);
        c.snd_una = ack;
        c.retries = 0;
        c.last_tx_ns = now();
        if c.fin_sent && ack == c.snd_nxt {
            if c.state == State::LastAck || (c.state == State::FinWait && c.peer_fin) {
                c.state = State::Closed;
            }
        }
    }
    if c.state == State::SynReceived {
        return out; // still waiting for the handshake's ACK
    }

    // for a program that has closed it: the peer learns that nobody reads on
    if c.released && !data.is_empty() && seq_lt(c.rcv_nxt, seq.wrapping_add(data.len() as u32)) {
        reset(c, &mut out);
        return out;
    }

    // data: what continues the stream is taken, what came early is kept.
    // The number before the next one: are you there, have you room?
    let mut need_ack = data.is_empty() && flags & FIN == 0 && seq == c.rcv_nxt.wrapping_sub(1);
    if !data.is_empty() || flags & FIN != 0 {
        let end = seq.wrapping_add(data.len() as u32);
        if flags & FIN != 0 && !c.peer_fin {
            c.early_fin = Some(end);
        }
        if seq_le(seq, c.rcv_nxt) {
            let mut going = take(c, seq, data);
            while going && !c.early.is_empty() && seq_le(c.early[0].0, c.rcv_nxt) {
                let (at, d) = c.early.remove(0);
                c.early_len -= d.len();
                going = take(c, at, &d);
            }
            if c.early_fin == Some(c.rcv_nxt) {
                c.early_fin = None;
                c.peer_fin = true;
                c.rcv_nxt = c.rcv_nxt.wrapping_add(1);
                c.state = match c.state {
                    State::Established => State::CloseWait,
                    State::FinWait if c.fin_sent && c.snd_una == c.snd_nxt => State::Closed,
                    State::FinWait => State::FinWait,
                    s => s,
                };
            }
        } else {
            keep(c, seq, data);
        }
        need_ack = true; // for a gap the same number again: the peer resends what is missing
    }
    let before = out.len();
    push(c, &mut out);
    if need_ack && out.len() == before {
        out.push(segment(c, c.snd_nxt, ACK, &[]));
    }
    out
}

/// Retransmit unacknowledged data / SYN / FIN whose timer ran out; drop
/// connections that stopped answering; free closed, released ones. Called
/// from `net::poll`.
pub fn timers() {
    let out = {
        let Some(mut t) = TCP.try_lock() else { return };
        let mut out = Vec::new();
        let n = now();
        let mut ended = false;
        for c in t.conns.iter_mut() {
            // closed here and there not: it has a minute
            if c.released && c.fin_sent && c.snd_una == c.snd_nxt && n.saturating_sub(c.last_tx_ns) > HALF_CLOSED_NS {
                c.state = State::Closed;
            }
            // the peer had no room: the word that it has may be lost
            if !c.pending.is_empty() && c.unacked.is_empty() && c.peer_window == 0 && c.state != State::Closed && n.saturating_sub(c.last_tx_ns) > PROBE_NS {
                c.last_tx_ns = n;
                out.push(segment(c, c.snd_una.wrapping_sub(1), ACK, &[]));
            }
            let waiting = !c.unacked.is_empty()
                || (c.fin_sent && c.snd_una != c.snd_nxt)
                || matches!(c.state, State::SynSent | State::SynReceived);
            if !waiting || c.state == State::Closed {
                continue;
            }
            let rto = RTO_NS << c.retries.min(6);
            if n.saturating_sub(c.last_tx_ns) < rto {
                continue;
            }
            if c.retries >= MAX_RETRIES {
                c.state = State::Closed;
                ended = true;
                continue;
            }
            c.retries += 1;
            c.last_tx_ns = n;
            match c.state {
                State::SynSent => out.push(segment(c, c.snd_una, SYN, &[])),
                State::SynReceived => out.push(segment(c, c.snd_una, SYN | ACK, &[])),
                _ => {
                    if !c.unacked.is_empty() {
                        let len = c.unacked.len().min(c.local_ip.mss());
                        let data: Vec<u8> = c.unacked.iter().take(len).copied().collect();
                        out.push(segment(c, c.snd_una, ACK | PSH, &data));
                    } else if c.fin_sent {
                        out.push(segment(c, c.snd_nxt.wrapping_sub(1), ACK | FIN, &[]));
                    }
                }
            }
        }
        t.conns.retain(|c| !(c.state == State::Closed && (c.released || (c.listener.is_some() && !c.accepted))));
        drop(t);
        if ended {
            crate::appnet::happened();
        }
        out
    };
    emit(out);
}

// ---- the application side ---------------------------------------------------

/// Accept connections on `port`.
pub fn listen(port: u16) -> Result<(), &'static str> {
    listen_from(port, false)
}

/// Accept connections on `port`, with `here` only those this machine makes to
/// its own address. (A frame from outside that claims our address gets no
/// further: the answer to it stays in the box.)
pub fn listen_from(port: u16, here: bool) -> Result<(), &'static str> {
    let mut t = TCP.lock();
    if t.listeners.iter().any(|l| l.0 == port) {
        return Err("port already listening");
    }
    t.listeners.push((port, here));
    Ok(())
}

pub fn unlisten(port: u16) {
    let out = unlisten_in(&mut TCP.lock(), port);
    emit(out);
}

/// Connections nobody accepted end with their listener.
fn unlisten_in(t: &mut Tcp, port: u16) -> Vec<Out> {
    t.listeners.retain(|l| l.0 != port);
    let mut out = Vec::new();
    for c in t.conns.iter_mut().filter(|c| c.listener == Some(port) && !c.accepted && c.state != State::Closed) {
        reset(c, &mut out);
    }
    out
}

/// The next established connection on a listening `port`, if any.
pub fn accept(port: u16) -> Option<u64> {
    let mut t = TCP.lock();
    let c = t.conns.iter_mut().find(|c| c.listener == Some(port) && !c.accepted && matches!(c.state, State::Established | State::CloseWait))?;
    c.accepted = true;
    Some(c.id)
}

/// Open a connection to `ip:port` (returns at once; see [`state`]).
pub fn connect(ip: Ipv4Addr, port: u16) -> Result<u64, &'static str> {
    if !crate::firewall::allow_out(crate::firewall::Proto::Tcp, Some(ip), port) {
        return Err("blocked by the firewall");
    }
    let local_ip = crate::net::local_ip().ok_or("no network")?;
    connect_from(Addr::V4(local_ip), Addr::V4(ip), port)
}

/// Open a connection to `[ip]:port` over IPv6. Resolves the next hop first
/// (waits up to a second; not for use inside `net::poll`).
pub fn connect6(ip: &[u8; 16], port: u16) -> Result<u64, &'static str> {
    if !crate::firewall::allow_out(crate::firewall::Proto::Tcp, None, port) {
        return Err("blocked by the firewall");
    }
    let src = crate::ipv6::prepare_send(ip)?;
    connect_from(Addr::V6(src), Addr::V6(*ip), port)
}

fn connect_from(local_ip: Addr, ip: Addr, port: u16) -> Result<u64, &'static str> {
    let (id, out) = {
        let mut t = TCP.lock();
        t.ephemeral = if t.ephemeral >= 65000 { 49152 } else { t.ephemeral + 1 };
        let lp = t.ephemeral;
        let mut c = t.new_conn(local_ip, lp, ip, port, State::SynSent);
        c.accepted = true;
        let syn = segment(&c, c.snd_nxt, SYN, &[]);
        c.snd_nxt = c.snd_nxt.wrapping_add(1);
        let id = c.id;
        t.conns.push(c);
        (id, syn)
    };
    emit(alloc::vec![out]);
    Ok(id)
}

pub fn state(id: u64) -> State {
    TCP.lock().conn(id).map_or(State::Closed, |c| c.state)
}

/// (remote ip, remote port) of a connection.
pub fn peer(id: u64) -> Option<(Addr, u16)> {
    TCP.lock().conn(id).map(|c| (c.remote_ip, c.remote_port))
}

/// Queue `data` for sending. Returns the bytes queued (0 once closed).
pub fn send(id: u64, data: &[u8]) -> usize {
    let out = {
        let mut t = TCP.lock();
        let Some(c) = t.conn(id) else { return 0 };
        if !matches!(c.state, State::Established | State::CloseWait | State::SynSent | State::SynReceived) || c.fin_queued {
            return 0;
        }
        c.pending.extend(data);
        let mut out = Vec::new();
        push(c, &mut out);
        out
    };
    emit(out);
    data.len()
}

/// Bytes waiting to be acknowledged or sent.
pub fn unsent(id: u64) -> usize {
    TCP.lock().conn(id).map_or(0, |c| c.pending.len() + c.unacked.len())
}

/// Take up to `max` received bytes (empty: nothing yet, or the peer closed
/// -- see [`at_eof`]).
pub fn recv(id: u64, max: usize) -> Vec<u8> {
    let (data, out) = {
        let mut t = TCP.lock();
        let Some(c) = t.conn(id) else { return Vec::new() };
        // what the peer may believe the window to be: small enough to stop it
        let was_full = c.rx.len() >= RCV_WINDOW / 2 || (c.scaled.is_none() && c.rx.len() + 0xFFFF > RCV_WINDOW);
        let n = c.rx.len().min(max);
        let data: Vec<u8> = c.rx.drain(..n).collect();
        // a window that reopens is announced (the peer may be waiting on it)
        let out = if was_full && n > 0 { alloc::vec![segment(c, c.snd_nxt, ACK, &[])] } else { Vec::new() };
        (data, out)
    };
    emit(out);
    data
}

/// Received bytes not read yet.
pub fn recv_pending(id: u64) -> usize {
    TCP.lock().conn(id).map_or(0, |c| c.rx.len())
}

/// The peer closed its side and every byte was read.
pub fn at_eof(id: u64) -> bool {
    TCP.lock().conn(id).map_or(true, |c| (c.peer_fin || c.state == State::Closed) && c.rx.is_empty())
}

/// Close our side (after the queued data); the handle is released.
pub fn close(id: u64) {
    let out = {
        let mut t = TCP.lock();
        let Some(c) = t.conn(id) else { return };
        let mut out = Vec::new();
        release(c, &mut out);
        out
    };
    emit(out);
}

fn release(c: &mut Conn, out: &mut Vec<Out>) {
    c.released = true;
    match c.state {
        State::SynSent | State::Closed => c.state = State::Closed,
        // nobody will read what came: the peer must not wait for room
        _ if !c.rx.is_empty() => reset(c, out),
        _ => {
            c.fin_queued = true;
            push(c, out);
        }
    }
}

/// End a connection at once.
fn reset(c: &mut Conn, out: &mut Vec<Out>) {
    out.push(segment(c, c.snd_nxt, RST | ACK, &[]));
    c.state = State::Closed;
}

/// (local port, remote ip, remote port, state) of every connection, and the
/// listening ports with whether they take this machine's only (`netstat`).
pub fn snapshot() -> (Vec<(u16, Addr, u16, State)>, Vec<(u16, bool)>) {
    let t = TCP.lock();
    (t.conns.iter().map(|c| (c.local_port, c.remote_ip, c.remote_port, c.state)).collect(), t.listeners.clone())
}

/// Number of open connections (diagnostics).
#[allow(dead_code)]
pub fn connections() -> usize {
    TCP.lock().conns.iter().filter(|c| c.state != State::Closed).count()
}

/// Segments that arrive in the wrong order, twice, overlapping, or with a
/// window scale option, on a table of its own.
fn order_test() -> Result<(), &'static str> {
    let mut t = Tcp { conns: Vec::new(), listeners: Vec::new(), next_id: 1, iss: 1, ephemeral: 49152 };
    let (us, peer) = (Addr::V4([10, 0, 0, 1]), Addr::V4([10, 0, 0, 2]));
    // the other side, which writes the segments we receive
    let mut other = t.new_conn(peer, 80, us, 5000, State::Established);
    other.scaled = Some(RCV_SHIFT);
    let c = t.new_conn(us, 5000, peer, 80, State::SynSent);
    let (id, ours) = (c.id, c.snd_nxt);
    t.conns.push(c);
    t.conns[0].snd_nxt = ours.wrapping_add(1);
    other.rcv_nxt = ours.wrapping_add(1);
    let start = 0xFFFF_FC00u32; // the numbers wrap on the way
    let syn = segment(&other, start.wrapping_sub(1), SYN | ACK, &[]);
    input_locked(&mut t, peer, us, &syn.2);
    let data: Vec<u8> = (0..6000u32).map(|i| (i * 7 + i / 251) as u8).collect();
    let give = |t: &mut Tcp, from: usize, to: usize, flags: u8| -> Option<u32> {
        let s = segment(&other, start.wrapping_add(from as u32), ACK | flags, &data[from..to]);
        let out = input_locked(t, peer, us, &s.2);
        out.first().map(|o| u32::from_be_bytes([o.2[8], o.2[9], o.2[10], o.2[11]]).wrapping_sub(start))
    };
    if t.conns[0].state != State::Established || t.conns[0].scaled != Some(RCV_SHIFT) {
        return Err("window scale not taken up");
    }
    let acks = [
        give(&mut t, 0, 1000, 0),
        give(&mut t, 3000, 4000, 0),
        give(&mut t, 2000, 3000, 0),
        give(&mut t, 5000, 6000, FIN),
        give(&mut t, 3000, 4000, 0), // again
        give(&mut t, 500, 2000, 0),  // closes the first gap, overlapping
        give(&mut t, 4000, 5000, 0), // and the second one
    ];
    if acks != [Some(1000), Some(1000), Some(1000), Some(1000), Some(1000), Some(4000), Some(6001)] {
        return Err("wrong acknowledgements for segments out of order");
    }
    let c = t.conn(id).ok_or("lost")?;
    if c.rx.iter().ne(data.iter()) || c.early_len != 0 || !c.peer_fin || c.state != State::CloseWait {
        return Err("data out of order put together wrongly");
    }
    // a listener for this machine only: not for the neighbour, but for us
    t.listeners.push((8080, true));
    let outside = t.new_conn(peer, 4000, us, 8080, State::SynSent);
    let called = |t: &mut Tcp, from: &Conn, src: Addr| {
        let s = segment(from, 1, SYN, &[]);
        let before = t.conns.len();
        input_locked(t, src, us, &s.2);
        t.conns.len() > before
    };
    if called(&mut t, &outside, peer) {
        return Err("a listener for this machine took a neighbour's connection");
    }
    let inside = t.new_conn(us, 4000, us, 8080, State::SynSent);
    if !called(&mut t, &inside, us) {
        return Err("a listener for this machine did not take its own connection");
    }
    // what nobody accepted ends with its listener
    let out = unlisten_in(&mut t, 8080);
    if out.len() != 1 || out[0].2[13] & RST == 0 || t.conns.iter().any(|c| c.local_port == 8080 && c.state != State::Closed) {
        return Err("a connection outlived its listener");
    }
    // closed with something unread: the peer is told at once
    let mut out = Vec::new();
    release(t.conn(id).ok_or("lost")?, &mut out);
    if out.len() != 1 || out[0].2[13] & RST == 0 || t.conns[0].state != State::Closed {
        return Err("a connection closed with unread data goes on");
    }
    // closed with all read: an end, and a reset for what still comes; before
    // that, the number before the next one is a question
    let mut other = t.new_conn(peer, 81, us, 5001, State::Established);
    let mut c = t.new_conn(us, 5001, peer, 81, State::Established);
    (c.rcv_nxt, other.rcv_nxt) = (other.snd_nxt, c.snd_nxt);
    let (ask, late) = (segment(&other, other.snd_nxt.wrapping_sub(1), ACK, &[]), segment(&other, other.snd_nxt, ACK, b"x"));
    t.conns.push(c);
    let answer = input_locked(&mut t, peer, us, &ask.2);
    let (mut end, c) = (Vec::new(), t.conns.last_mut().ok_or("lost")?);
    release(c, &mut end);
    let after = input_locked(&mut t, peer, us, &late.2);
    let flags = |o: &[Out]| o.iter().map(|o| o.2[13]).collect::<Vec<_>>();
    if flags(&answer) != [ACK] || flags(&end) != [ACK | FIN] || flags(&after) != [ACK | RST] {
        return Err("a closed connection ends wrongly");
    }
    Ok(())
}

/// Loopback check (`TCP OK`): listen, connect to our own address, exchange
/// 64 KiB each way (many segments, the window), close both sides.
pub fn self_test() -> Result<alloc::string::String, &'static str> {
    order_test()?;
    let ip = crate::net::local_ip().ok_or("no network")?;
    loopback_test(7071, 65536, &|| connect(ip, 7071), &crate::net::fmt_ip(ip))
}

/// The same over IPv6 to our own link-local address (`TCP6 OK`): 1440-byte
/// segments, the IPv6 pseudo-header checksum, and the listener taking a
/// connection of the other family.
pub fn self_test6() -> Result<alloc::string::String, &'static str> {
    let ip = crate::ipv6::link_local().ok_or("no IPv6 address")?;
    loopback_test(7072, 32768, &|| connect6(&ip, 7072), &alloc::format!("[{}]", crate::ipv6::fmt(&ip)))
}

fn loopback_test(port: u16, size: u32, open: &dyn Fn() -> Result<u64, &'static str>, name: &str) -> Result<alloc::string::String, &'static str> {
    listen(port)?;
    let result = (|| {
        let client = open()?;
        let mut server = None;
        let spin = |cond: &mut dyn FnMut() -> bool| -> bool {
            let start = now();
            while now().saturating_sub(start) < 3_000_000_000 {
                crate::net::poll();
                if cond() {
                    return true;
                }
            }
            false
        };
        if !spin(&mut || {
            if server.is_none() {
                server = accept(port);
            }
            server.is_some() && state(client) == State::Established
        }) {
            return Err("handshake did not complete");
        }
        let server = server.unwrap();
        let msg: Vec<u8> = (0..size).map(|i| (i * 7 + 3) as u8).collect();
        let mut got = Vec::new();
        let mut echoed = Vec::new();
        let mut sent = 0;
        if !spin(&mut || {
            if sent < msg.len() && unsent(client) < 8192 {
                let n = (msg.len() - sent).min(4096);
                sent += send(client, &msg[sent..sent + n]);
            }
            let part = recv(server, 8192);
            if !part.is_empty() {
                send(server, &part); // echo
                got.extend(part);
            }
            echoed.extend(recv(client, 8192));
            echoed.len() >= msg.len()
        }) {
            return Err("data exchange stalled");
        }
        if got != msg || echoed != msg {
            return Err("data corrupted");
        }
        close(client);
        if !spin(&mut || at_eof(server)) {
            return Err("FIN not delivered");
        }
        close(server);
        if !spin(&mut || state(client) == State::Closed && state(server) == State::Closed) {
            return Err("close did not finish");
        }
        Ok(alloc::format!("loopback {}:{}: handshake, {} KiB echoed both ways, FIN close", name, port, size / 1024))
    })();
    unlisten(port);
    timers();
    result
}
