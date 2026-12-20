//! RDP: a server with TLS security ([MS-RDPBCGR]: X.224 negotiation with
//! PROTOCOL_SSL, MCS + GCC connect, channel joins, the Client Info PDU
//! checked against the Buitenzorg accounts, a "valid client" licence answer,
//! capability exchange, the finalisation PDUs) that sends uncompressed
//! fast-path bitmap updates of the tiles that changed and takes fast-path and
//! slow-path keyboard, Unicode and mouse input. No NLA (CredSSP needs the
//! NT hash of the password, which the account store does not keep), no
//! bitmap compression, no virtual channels (clipboard, sound, drives).
//! And a small client, for the self-test.

use alloc::string::String;
use alloc::sync::Arc;
use alloc::vec::Vec;

use super::tls::Tls;
use super::{changed_tiles, Conn, Screen};

const IO_CHANNEL: u16 = 1003;
const USER_ID: u16 = 1007;
const SERVER_ID: u16 = 1002;
const SHARE_ID: u32 = 0x0001_03EA;
const TILE_W: usize = 64;
const TILE_H: usize = 32;

// --- encoding helpers -------------------------------------------------------------

fn tpkt(payload: &[u8]) -> Vec<u8> {
    let n = payload.len() + 4;
    let mut out = alloc::vec![3, 0, (n >> 8) as u8, n as u8];
    out.extend_from_slice(payload);
    out
}

fn x224_data(mcs: &[u8]) -> Vec<u8> {
    let mut p = alloc::vec![2, 0xF0, 0x80];
    p.extend_from_slice(mcs);
    tpkt(&p)
}

fn ber_len(out: &mut Vec<u8>, n: usize) {
    if n < 0x80 {
        out.push(n as u8);
    } else if n < 0x100 {
        out.extend_from_slice(&[0x81, n as u8]);
    } else {
        out.extend_from_slice(&[0x82, (n >> 8) as u8, n as u8]);
    }
}

fn ber(tag: &[u8], body: &[u8]) -> Vec<u8> {
    let mut out = Vec::from(tag);
    ber_len(&mut out, body.len());
    out.extend_from_slice(body);
    out
}

fn per_len(out: &mut Vec<u8>, n: usize) {
    if n < 0x80 {
        out.push(n as u8);
    } else {
        out.extend_from_slice(&[0x80 | (n >> 8) as u8, n as u8]);
    }
}

fn u16le(out: &mut Vec<u8>, v: u16) {
    out.extend_from_slice(&v.to_le_bytes());
}

fn u32le(out: &mut Vec<u8>, v: u32) {
    out.extend_from_slice(&v.to_le_bytes());
}

fn rd16(b: &[u8], at: usize) -> u16 {
    b.get(at..at + 2).map_or(0, |x| u16::from_le_bytes([x[0], x[1]]))
}

fn rd32(b: &[u8], at: usize) -> u32 {
    b.get(at..at + 4).map_or(0, |x| u32::from_le_bytes([x[0], x[1], x[2], x[3]]))
}

fn be16(b: &[u8], at: usize) -> u16 {
    b.get(at..at + 2).map_or(0, |x| u16::from_be_bytes([x[0], x[1]]))
}

/// MCS Send Data Indication (server -> client) on `channel`.
fn send_data_indication(channel: u16, data: &[u8]) -> Vec<u8> {
    let mut m = alloc::vec![0x68];
    m.extend_from_slice(&(USER_ID - 1001).to_be_bytes());
    m.extend_from_slice(&channel.to_be_bytes());
    m.push(0x70);
    let n = data.len();
    m.extend_from_slice(&[0x80 | (n >> 8) as u8, n as u8]);
    m.extend_from_slice(data);
    x224_data(&m)
}

/// MCS Send Data Request (client -> server).
fn send_data_request(channel: u16, data: &[u8]) -> Vec<u8> {
    let mut m = alloc::vec![0x64];
    m.extend_from_slice(&(USER_ID - 1001).to_be_bytes());
    m.extend_from_slice(&channel.to_be_bytes());
    m.push(0x70);
    let n = data.len();
    m.extend_from_slice(&[0x80 | (n >> 8) as u8, n as u8]);
    m.extend_from_slice(data);
    x224_data(&m)
}

fn share_control(pdu_type: u16, source: u16, body: &[u8]) -> Vec<u8> {
    let mut out = Vec::new();
    u16le(&mut out, (body.len() + 6) as u16);
    u16le(&mut out, pdu_type | 0x10);
    u16le(&mut out, source);
    out.extend_from_slice(body);
    out
}

fn share_data(pdu_type2: u8, source: u16, body: &[u8]) -> Vec<u8> {
    let mut d = Vec::new();
    u32le(&mut d, SHARE_ID);
    d.push(0);
    d.push(1); // STREAM_LOW
    u16le(&mut d, (body.len() + 4) as u16);
    d.push(pdu_type2);
    d.push(0);
    u16le(&mut d, 0);
    d.extend_from_slice(body);
    share_control(7, source, &d)
}

/// One complete PDU from the front of `buf`: TPKT (slow path) or fast path.
fn take_pdu(buf: &mut Vec<u8>) -> Option<Vec<u8>> {
    let first = *buf.first()?;
    let len = if first == 3 {
        if buf.len() < 4 {
            return None;
        }
        be16(buf, 2) as usize
    } else {
        if buf.len() < 2 {
            return None;
        }
        if buf[1] & 0x80 != 0 {
            if buf.len() < 3 {
                return None;
            }
            ((buf[1] as usize & 0x7F) << 8) | buf[2] as usize
        } else {
            buf[1] as usize
        }
    };
    if len < 2 || buf.len() < len {
        return None;
    }
    Some(buf.drain(..len).collect())
}

/// The user data of an MCS Send Data PDU inside a TPKT (`(type byte, channel, data)`).
fn mcs_data(pdu: &[u8]) -> Option<(u8, u16, &[u8])> {
    let m = pdu.get(7..)?; // TPKT 4 + X.224 data 3
    let kind = *m.first()?;
    if kind >> 2 != 25 && kind >> 2 != 26 {
        return Some((kind, 0, &[]));
    }
    let channel = be16(m, 3);
    let mut at = 6;
    let n = if m.get(at)? & 0x80 != 0 {
        let n = ((m[at] as usize & 0x7F) << 8) | *m.get(at + 1)? as usize;
        at += 2;
        n
    } else {
        let n = m[at] as usize;
        at += 1;
        n
    };
    Some((kind, channel, m.get(at..at + n)?))
}

fn utf16(b: &[u8]) -> String {
    let units: Vec<u16> = b.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).take_while(|&u| u != 0).collect();
    String::from_utf16_lossy(&units)
}

fn utf16z(s: &str) -> Vec<u8> {
    let mut out = Vec::new();
    for u in s.encode_utf16() {
        u16le(&mut out, u);
    }
    u16le(&mut out, 0);
    out
}

/// Pixels as bitmap data: bottom-up rows of `bpp` bits (24: rows padded to 4 bytes).
fn bitmap_bytes(screen: &Screen, x: usize, y: usize, w: usize, h: usize, bpp: u16, out: &mut Vec<u8>) {
    for r in (y..y + h).rev() {
        let row = &screen.px[r * screen.w + x..r * screen.w + x + w];
        match bpp {
            32 => {
                for &p in row {
                    out.extend_from_slice(&p.to_le_bytes());
                }
            }
            24 => {
                for &p in row {
                    out.extend_from_slice(&[p as u8, (p >> 8) as u8, (p >> 16) as u8]);
                }
                for _ in 0..(4 - (w * 3) % 4) % 4 {
                    out.push(0);
                }
            }
            _ => {
                for &p in row {
                    let v = ((p >> 8) & 0xF800) | ((p >> 5) & 0x07E0) | ((p >> 3) & 0x1F);
                    out.extend_from_slice(&(v as u16).to_le_bytes());
                }
                if w % 2 == 1 {
                    out.extend_from_slice(&[0, 0]);
                }
            }
        }
    }
}

// --- the server ---------------------------------------------------------------------

#[derive(PartialEq, Clone, Copy)]
enum St {
    Negotiate,
    Handshake,
    Connect,
    Mcs,
    Info,
    Capabilities,
    Finalise,
    Active,
}

pub struct Server {
    conn: Conn,
    wire: Vec<u8>,
    plain: Vec<u8>,
    tls: Option<Tls>,
    cfg: Arc<rustls::ServerConfig>,
    st: St,
    requested: u32,
    width: u16,
    height: u16,
    bpp: u16,
    channels: Vec<u16>,
    user: String,
    fastpath: bool,
    suppressed: bool,
    sent: Vec<u32>,
    buttons: u8,
    pointer_sent: bool,
}

impl Server {
    pub fn new(conn: Conn, cfg: Arc<rustls::ServerConfig>) -> Self {
        Server {
            conn,
            wire: Vec::new(),
            plain: Vec::new(),
            tls: None,
            cfg,
            st: St::Negotiate,
            requested: 0,
            width: 1280,
            height: 720,
            bpp: 32,
            channels: Vec::new(),
            user: String::new(),
            fastpath: false,
            suppressed: false,
            sent: Vec::new(),
            buttons: 0,
            pointer_sent: false,
        }
    }

    pub fn closed(&self) -> bool {
        self.conn.closed
    }

    pub fn watching(&self) -> bool {
        self.st == St::Active && !self.conn.closed && !self.suppressed
    }

    fn write(&mut self, data: &[u8]) {
        if let Some(t) = self.tls.as_mut() {
            t.write(data);
        }
    }

    fn io(&mut self, data: &[u8]) {
        let pdu = send_data_indication(IO_CHANNEL, data);
        self.write(&pdu);
    }

    fn drop_with(&mut self, why: &str) {
        crate::sys::print(&alloc::format!("[remote] RDP: {}\n", why));
        // MCS Disconnect Provider Ultimatum (user requested)
        let pdu = x224_data(&[0x21, 0x80]);
        self.write(&pdu);
        self.pump_tls();
        self.conn.close();
    }

    fn pump_tls(&mut self) {
        if let Some(t) = self.tls.as_mut() {
            let mut w = core::mem::take(&mut self.wire);
            t.pump(&mut w, &mut self.conn, &mut self.plain);
            if let Some(e) = t.failed() {
                crate::sys::print(&alloc::format!("[remote] RDP: TLS: {}\n", e));
                self.conn.close();
            }
        }
    }

    pub fn step(&mut self, screen: &Screen) {
        let mut w = core::mem::take(&mut self.wire);
        self.conn.recv(&mut w);
        self.wire = w;
        if self.st == St::Negotiate {
            self.negotiate();
            return;
        }
        self.pump_tls();
        if self.st == St::Handshake && self.tls.as_ref().is_some_and(|t| t.open()) {
            self.st = St::Connect;
        }
        let mut guard = 0;
        while let Some(pdu) = take_pdu(&mut self.plain) {
            self.handle(&pdu, screen);
            guard += 1;
            if guard > 256 || self.conn.closed {
                break;
            }
        }
        if self.st == St::Active && !self.suppressed && self.conn.idle() && !self.tls.as_ref().is_some_and(|t| t.pending()) && !screen.px.is_empty() {
            self.update(screen);
        }
        self.pump_tls();
    }

    /// X.224 Connection Request in the clear: answer PROTOCOL_SSL, then TLS.
    fn negotiate(&mut self) {
        let Some(pdu) = take_pdu(&mut self.wire) else { return };
        if pdu.len() < 11 || pdu[5] != 0xE0 {
            self.conn.close();
            return;
        }
        let neg = pdu.len() >= 19 && pdu[pdu.len() - 8] == 1;
        self.requested = if neg { rd32(&pdu, pdu.len() - 4) } else { 0 };
        if self.requested & 1 == 0 {
            // standard RDP security only: refuse (SSL_REQUIRED_BY_SERVER)
            let mut cc = alloc::vec![14, 0xD0, 0, 0, 0x12, 0x34, 0, 3, 0, 8, 0];
            u32le(&mut cc, 1);
            self.conn.send(&tpkt(&cc));
            self.conn.close();
            crate::sys::print("[remote] RDP: the client offers no TLS; refused\n");
            return;
        }
        let mut cc = alloc::vec![14, 0xD0, 0, 0, 0x12, 0x34, 0, 2, 0, 8, 0];
        u32le(&mut cc, 1); // PROTOCOL_SSL
        self.conn.send(&tpkt(&cc));
        self.tls = Tls::server(self.cfg.clone());
        if self.tls.is_none() {
            self.conn.close();
            return;
        }
        self.st = St::Handshake;
        let rest = core::mem::take(&mut self.wire);
        self.wire = rest;
        self.pump_tls();
    }

    fn handle(&mut self, pdu: &[u8], screen: &Screen) {
        if pdu[0] != 3 {
            self.fastpath_input(pdu);
            return;
        }
        match self.st {
            St::Connect => self.connect_initial(pdu, screen),
            St::Mcs => {
                let Some(&kind) = pdu.get(7) else { return };
                match kind >> 2 {
                    1 => {} // Erect Domain Request
                    10 => {
                        // Attach User Request -> Confirm
                        let m = [0x2E, 0, ((USER_ID - 1001) >> 8) as u8, (USER_ID - 1001) as u8];
                        self.write(&x224_data(&m));
                    }
                    14 => {
                        // Channel Join Request -> Confirm
                        let ch = be16(pdu, 10);
                        let mut m = alloc::vec![0x3E, 0];
                        m.extend_from_slice(&(USER_ID - 1001).to_be_bytes());
                        m.extend_from_slice(&ch.to_be_bytes());
                        m.extend_from_slice(&ch.to_be_bytes());
                        self.write(&x224_data(&m));
                    }
                    25 => {
                        self.st = St::Info;
                        self.handle(pdu, screen);
                    }
                    8 => self.conn.close(),
                    _ => {}
                }
            }
            St::Info => {
                let Some((kind, ch, data)) = mcs_data(pdu) else { return };
                if kind >> 2 != 25 || ch != IO_CHANNEL || data.len() < 4 || rd16(data, 0) & 0x40 == 0 {
                    return;
                }
                let info = &data[4..];
                let flags = rd32(info, 4);
                let unicode = flags & 0x10 != 0;
                let (cd, cu, cp) = (rd16(info, 8) as usize, rd16(info, 10) as usize, rd16(info, 12) as usize);
                let z = if unicode { 2 } else { 1 };
                let mut at = 18;
                let field = |at: &mut usize, n: usize| -> String {
                    let b = info.get(*at..*at + n).unwrap_or(&[]);
                    *at += n + z;
                    if unicode { utf16(b) } else { String::from_utf8_lossy(b).into_owned() }
                };
                let _domain = field(&mut at, cd);
                let user = field(&mut at, cu);
                let password = field(&mut at, cp);
                // the licence answer comes first either way ("valid client")
                let mut lic = Vec::new();
                u16le(&mut lic, 0x0080);
                u16le(&mut lic, 0);
                lic.extend_from_slice(&[0xFF, 0x03]);
                u16le(&mut lic, 16);
                u32le(&mut lic, 7);
                u32le(&mut lic, 2);
                u16le(&mut lic, 4);
                u16le(&mut lic, 0);
                self.io(&lic);
                if !super::verify_user(&user, &password) {
                    super::nap(500);
                    let why = if password.is_empty() { "tanpa sandi (simpan kredensial di klien)" } else { "nama atau sandi salah" };
                    self.drop_with(&alloc::format!("login refused for '{}': {}", user, why));
                    return;
                }
                crate::sys::print(&alloc::format!("[remote] RDP: '{}' logged in ({}x{}, {} bpp)\n", user, self.width, self.height, self.bpp));
                self.user = user;
                self.width = screen.w.max(1) as u16;
                self.height = screen.h.max(1) as u16;
                self.demand_active();
                self.st = St::Capabilities;
            }
            St::Capabilities | St::Finalise | St::Active => {
                let Some((kind, ch, data)) = mcs_data(pdu) else { return };
                if kind >> 2 == 8 {
                    self.conn.close(); // Disconnect Provider Ultimatum
                    return;
                }
                if kind >> 2 != 25 || ch != IO_CHANNEL || data.len() < 6 {
                    return;
                }
                let data = data.to_vec();
                self.share(&data);
            }
            _ => {}
        }
    }

    fn connect_initial(&mut self, pdu: &[u8], screen: &Screen) {
        // the GCC user data: after the "Duca" key, a PER length, then blocks
        let Some(at) = pdu.windows(4).position(|w| w == b"Duca") else {
            self.conn.close();
            return;
        };
        let mut i = at + 4;
        if pdu.get(i).is_some_and(|b| b & 0x80 != 0) {
            i += 2;
        } else {
            i += 1;
        }
        let mut core_flags = 0u16;
        let mut high = 16u16;
        let mut depths = 0u16;
        self.channels.clear();
        while i + 4 <= pdu.len() {
            let (t, n) = (rd16(pdu, i), rd16(pdu, i + 2) as usize);
            if n < 4 || i + n > pdu.len() {
                break;
            }
            let b = &pdu[i..i + n];
            match t {
                0xC001 => {
                    self.width = rd16(b, 8);
                    self.height = rd16(b, 10);
                    high = if b.len() >= 142 { rd16(b, 140) } else { 16 };
                    depths = if b.len() >= 144 { rd16(b, 142) } else { 0 };
                    core_flags = if b.len() >= 146 { rd16(b, 144) } else { 0 };
                }
                0xC003 => {
                    let count = rd32(b, 4) as usize;
                    for k in 0..count.min(30) {
                        let _ = k;
                        self.channels.push(IO_CHANNEL + 1 + self.channels.len() as u16);
                    }
                }
                _ => {}
            }
            i += n;
        }
        self.bpp = if core_flags & 0x0002 != 0 && depths & 0x0008 != 0 {
            32
        } else if high >= 24 {
            24
        } else {
            16
        };
        // our screen decides the size
        if screen.w > 0 {
            self.width = screen.w as u16;
            self.height = screen.h as u16;
        }
        // GCC Conference Create Response with the server data blocks
        let mut blocks = Vec::new();
        u16le(&mut blocks, 0x0C01);
        u16le(&mut blocks, 16);
        u32le(&mut blocks, 0x0008_0004);
        u32le(&mut blocks, self.requested);
        u32le(&mut blocks, 0);
        // core, network, security: the order Windows and FreeRDP send, which
        // some clients rely on (aardwolf's security parser reads to the end)
        let n = self.channels.len();
        u16le(&mut blocks, 0x0C03);
        u16le(&mut blocks, (8 + 2 * n + if n % 2 == 1 { 2 } else { 0 }) as u16);
        u16le(&mut blocks, IO_CHANNEL);
        u16le(&mut blocks, n as u16);
        for &c in &self.channels {
            u16le(&mut blocks, c);
        }
        if n % 2 == 1 {
            u16le(&mut blocks, 0);
        }
        u16le(&mut blocks, 0x0C02);
        u16le(&mut blocks, 12);
        u32le(&mut blocks, 0);
        u32le(&mut blocks, 0);
        let mut tail = alloc::vec![0x14, 0x76, 0x0A, 0x01, 0x01, 0x00, 0x01, 0xC0, 0x00, b'M', b'c', b'D', b'n'];
        per_len(&mut tail, blocks.len());
        tail.extend_from_slice(&blocks);
        let mut gcc = alloc::vec![0x00, 0x05, 0x00, 0x14, 0x7C, 0x00, 0x01];
        let tl = tail.len();
        gcc.extend_from_slice(&[0x80 | (tl >> 8) as u8, tl as u8]);
        gcc.extend_from_slice(&tail);
        let params = ber(&[0x30], &[2, 1, 34, 2, 1, 3, 2, 1, 0, 2, 1, 1, 2, 1, 0, 2, 1, 1, 2, 3, 0, 0xFF, 0xF8, 2, 1, 2]);
        let mut body = alloc::vec![0x0A, 1, 0, 0x02, 1, 0];
        body.extend_from_slice(&params);
        body.extend_from_slice(&ber(&[0x04], &gcc));
        let resp = ber(&[0x7F, 0x66], &body);
        self.write(&x224_data(&resp));
        self.st = St::Mcs;
    }

    fn demand_active(&mut self) {
        let mut caps: Vec<Vec<u8>> = Vec::new();
        let cap = |t: u16, body: &[u8]| -> Vec<u8> {
            let mut c = Vec::new();
            u16le(&mut c, t);
            u16le(&mut c, (body.len() + 4) as u16);
            c.extend_from_slice(body);
            c
        };
        // general: Windows-ish, fast-path output, long credentials, no bitmap compression header
        let mut g = Vec::new();
        for v in [1u16, 3, 0x0200, 0, 0, 0x0405, 0, 0, 0] {
            u16le(&mut g, v);
        }
        g.extend_from_slice(&[1, 1]);
        caps.push(cap(1, &g));
        let mut b = Vec::new();
        for v in [self.bpp, 1, 1, 1, self.width, self.height, 0, 1, 1] {
            u16le(&mut b, v);
        }
        b.extend_from_slice(&[0, 0]);
        u16le(&mut b, 1);
        u16le(&mut b, 0);
        caps.push(cap(2, &b));
        let mut o = alloc::vec![0u8; 16];
        u32le(&mut o, 0);
        for v in [1u16, 20, 0, 1, 0, 0x0022] {
            u16le(&mut o, v);
        }
        o.extend_from_slice(&[0u8; 32]);
        u16le(&mut o, 0);
        u16le(&mut o, 0);
        u32le(&mut o, 0);
        u32le(&mut o, 230400);
        for _ in 0..4 {
            u16le(&mut o, 0);
        }
        caps.push(cap(3, &o));
        let mut p = Vec::new();
        for v in [1u16, 25, 25] {
            u16le(&mut p, v);
        }
        caps.push(cap(8, &p));
        let mut inp = Vec::new();
        u16le(&mut inp, 0x0001 | 0x0004 | 0x0008 | 0x0010 | 0x0020);
        u16le(&mut inp, 0);
        u32le(&mut inp, 0x0409);
        u32le(&mut inp, 4);
        u32le(&mut inp, 0);
        u32le(&mut inp, 12);
        inp.extend_from_slice(&[0u8; 64]);
        caps.push(cap(13, &inp));
        let mut vc = Vec::new();
        u32le(&mut vc, 0);
        u32le(&mut vc, 1600);
        caps.push(cap(20, &vc));
        let mut sh = Vec::new();
        u16le(&mut sh, SERVER_ID);
        u16le(&mut sh, 0);
        caps.push(cap(9, &sh));
        let mut f = Vec::new();
        u16le(&mut f, 1);
        u16le(&mut f, 0);
        caps.push(cap(14, &f));
        let mut cc = Vec::new();
        u16le(&mut cc, 6);
        u16le(&mut cc, 0);
        caps.push(cap(10, &cc));
        let mut mf = Vec::new();
        u32le(&mut mf, 0x0010_0000);
        caps.push(cap(26, &mf));
        let all: Vec<u8> = caps.concat();
        let mut body = Vec::new();
        u32le(&mut body, SHARE_ID);
        u16le(&mut body, 4);
        u16le(&mut body, (all.len() + 4) as u16);
        body.extend_from_slice(b"RDP\0");
        u16le(&mut body, caps.len() as u16);
        u16le(&mut body, 0);
        body.extend_from_slice(&all);
        u32le(&mut body, 0);
        let pdu = share_control(1, SERVER_ID, &body);
        self.io(&pdu);
    }

    /// A Share Control PDU from the client (IO channel).
    fn share(&mut self, d: &[u8]) {
        let kind = rd16(d, 2) & 0x0F;
        match kind {
            3 => {
                // Confirm Active: does the client take fast-path output?
                let at = 6 + 4 + 2;
                let src_len = rd16(d, at) as usize;
                let mut i = at + 4 + src_len + 4;
                let end = d.len();
                while i + 4 <= end {
                    let (t, n) = (rd16(d, i), rd16(d, i + 2) as usize);
                    if n < 4 {
                        break;
                    }
                    if t == 1 {
                        self.fastpath = rd16(d, i + 14) & 0x0001 != 0;
                    }
                    i += n;
                }
                self.st = St::Finalise;
            }
            7 => {
                let t2 = d.get(14).copied().unwrap_or(0);
                let body = &d[18.min(d.len())..];
                match t2 {
                    31 => {
                        // Synchronize
                        let mut b = Vec::new();
                        u16le(&mut b, 1);
                        u16le(&mut b, SERVER_ID);
                        let pdu = share_data(31, SERVER_ID, &b);
                        self.io(&pdu);
                    }
                    20 => {
                        let action = rd16(body, 0);
                        let mut b = Vec::new();
                        if action == 4 {
                            u16le(&mut b, 4); // cooperate
                            u16le(&mut b, 0);
                            u32le(&mut b, 0);
                        } else if action == 1 {
                            u16le(&mut b, 2); // granted control
                            u16le(&mut b, USER_ID);
                            u32le(&mut b, SERVER_ID as u32);
                        } else {
                            return;
                        }
                        let pdu = share_data(20, SERVER_ID, &b);
                        self.io(&pdu);
                    }
                    39 => {
                        // Font List -> Font Map: activation is complete
                        let mut b = Vec::new();
                        for v in [0u16, 0, 3, 4] {
                            u16le(&mut b, v);
                        }
                        let pdu = share_data(40, SERVER_ID, &b);
                        self.io(&pdu);
                        // Save Session Info, "logon plain notify": the user is
                        // signed in (clients that sent credentials wait for it)
                        let mut info = Vec::new();
                        u32le(&mut info, 2);
                        info.resize(4 + 576, 0);
                        let pdu = share_data(38, SERVER_ID, &info);
                        self.io(&pdu);
                        self.st = St::Active;
                        self.sent.clear();
                    }
                    28 => self.slowpath_input(body),
                    33 => self.sent.clear(), // Refresh Rect: everything again
                    35 => {
                        self.suppressed = body.first() == Some(&0);
                        if !self.suppressed {
                            self.sent.clear();
                        }
                    }
                    36 => {
                        // Shutdown Request: let it go
                        self.drop_with("the client closed the session");
                    }
                    _ => {}
                }
            }
            _ => {}
        }
    }

    fn mouse(&mut self, flags: u16, x: u16, y: u16) {
        let bit = if flags & 0x1000 != 0 {
            1
        } else if flags & 0x2000 != 0 {
            2
        } else if flags & 0x4000 != 0 {
            4
        } else {
            0
        };
        if bit != 0 {
            if flags & 0x8000 != 0 {
                self.buttons |= bit;
            } else {
                self.buttons &= !bit;
            }
        }
        let wheel = if flags & 0x0200 != 0 {
            if flags & 0x0100 != 0 { -1 } else { 1 }
        } else {
            0
        };
        super::pointer(x, y, self.buttons, wheel);
    }

    fn slowpath_input(&mut self, b: &[u8]) {
        let n = rd16(b, 0) as usize;
        let mut at = 4;
        for _ in 0..n {
            let kind = rd16(b, at + 4);
            let e = at + 6;
            match kind {
                4 => {
                    let flags = rd16(b, e);
                    let code = rd16(b, e + 2) as u32 & 0x7F | if flags & 0x0100 != 0 { 0x100 } else { 0 };
                    super::key(code, flags & 0x8000 == 0);
                }
                5 => {
                    if rd16(b, e) & 0x8000 == 0 {
                        if let Some(c) = char::from_u32(rd16(b, e + 2) as u32) {
                            super::text(c);
                        }
                    }
                }
                0x8001 => self.mouse(rd16(b, e), rd16(b, e + 2), rd16(b, e + 4)),
                _ => {}
            }
            at += 12;
        }
    }

    fn fastpath_input(&mut self, pdu: &[u8]) {
        if self.st != St::Active {
            return;
        }
        let mut at = if pdu[1] & 0x80 != 0 { 3 } else { 2 };
        let mut n = ((pdu[0] >> 2) & 0x0F) as usize;
        if n == 0 {
            n = pdu.get(at).copied().unwrap_or(0) as usize;
            at += 1;
        }
        for _ in 0..n {
            let Some(&h) = pdu.get(at) else { return };
            at += 1;
            let (flags, code) = (h & 0x1F, h >> 5);
            match code {
                0 => {
                    let k = pdu.get(at).copied().unwrap_or(0) as u32 | if flags & 0x02 != 0 { 0x100 } else { 0 };
                    super::key(k, flags & 0x01 == 0);
                    at += 1;
                }
                1 => {
                    self.mouse(rd16(pdu, at), rd16(pdu, at + 2), rd16(pdu, at + 4));
                    at += 6;
                }
                2 => at += 6, // extra mouse buttons
                3 => {}       // toggle-key sync
                4 => {
                    if flags & 0x01 == 0 {
                        if let Some(c) = char::from_u32(rd16(pdu, at) as u32) {
                            super::text(c);
                        }
                    }
                    at += 2;
                }
                6 => at += 4, // QoE timestamp
                _ => return,
            }
        }
    }

    /// Changed tiles as bitmap updates (fast path when the client takes it).
    fn update(&mut self, screen: &Screen) {
        if !self.pointer_sent {
            self.pointer_sent = true;
            if self.fastpath {
                self.write(&[0x00, 0x05, 0x06, 0x00, 0x00]); // default pointer
            }
        }
        let tiles = changed_tiles(screen, &mut self.sent, TILE_W, TILE_H);
        for (x, y, w, h) in tiles {
            let mut rect = Vec::new();
            for v in [x, y, x + w - 1, y + h - 1, w, h] {
                u16le(&mut rect, v as u16);
            }
            u16le(&mut rect, self.bpp);
            u16le(&mut rect, 0);
            let mut px = Vec::new();
            bitmap_bytes(screen, x, y, w, h, self.bpp, &mut px);
            u16le(&mut rect, px.len() as u16);
            rect.extend_from_slice(&px);
            let mut upd = Vec::new();
            u16le(&mut upd, 1);
            u16le(&mut upd, 1);
            upd.extend_from_slice(&rect);
            if self.fastpath {
                let size = upd.len();
                let total = size + 3 + 3;
                let mut out = alloc::vec![0x00, 0x80 | (total >> 8) as u8, total as u8, 0x01];
                u16le(&mut out, size as u16);
                out.extend_from_slice(&upd);
                self.write(&out);
            } else {
                let pdu = share_data(2, SERVER_ID, &upd);
                self.io(&pdu);
            }
        }
    }
}

// --- the self-test's client ---------------------------------------------------------

pub struct Client {
    ip: [u8; 4],
    port: u16,
    user: String,
    password: String,
    conn: Option<Conn>,
    wire: Vec<u8>,
    plain: Vec<u8>,
    tls: Option<Tls>,
    stage: u8,
    /// 0 = the wrong-password attempt, 1 = the real one
    round: u8,
    pub size: (u16, u16),
    pub bpp: u16,
    pub area: usize,
    pub pointer: bool,
    /// the server's Save Session Info (logon notification) arrived
    pub logon: bool,
    refused: bool,
    error: Option<String>,
    started: u64,
}

impl Client {
    pub fn new(ip: [u8; 4], port: u16, user: &str, password: &str) -> Self {
        Client {
            ip,
            port,
            user: String::from(user),
            password: String::from(password),
            conn: None,
            wire: Vec::new(),
            plain: Vec::new(),
            tls: None,
            stage: 0,
            round: 0,
            size: (0, 0),
            bpp: 0,
            area: 0,
            pointer: false,
            logon: false,
            refused: false,
            error: None,
            started: super::now_ms(),
        }
    }

    pub fn done(&self) -> bool {
        self.stage >= 100 || self.error.is_some()
    }

    pub fn ok(&self) -> bool {
        self.stage >= 100 && self.error.is_none()
    }

    pub fn summary(&self) -> String {
        match &self.error {
            Some(e) => alloc::format!("gagal: {}", e),
            None => alloc::format!(
                "TLS, {}x{} {} bpp, {} piksel diterima, penunjuk {}, logon {}, sandi salah ditolak {}",
                self.size.0,
                self.size.1,
                self.bpp,
                self.area,
                if self.pointer { "ya" } else { "tidak" },
                if self.logon { "ya" } else { "tidak" },
                if self.refused { "ya" } else { "tidak" }
            ),
        }
    }

    fn fail(&mut self, why: &str) {
        self.error = Some(alloc::format!("{} (tahap {}, putaran {})", why, self.stage, self.round));
    }

    fn send_plain(&mut self, data: &[u8]) {
        if let Some(t) = self.tls.as_mut() {
            t.write(data);
        }
    }

    fn pump(&mut self) {
        if let (Some(t), Some(c)) = (self.tls.as_mut(), self.conn.as_mut()) {
            let mut w = core::mem::take(&mut self.wire);
            t.pump(&mut w, c, &mut self.plain);
            if let Some(e) = t.failed() {
                let e = String::from(e);
                if !(self.round == 0 && self.stage >= 5) {
                    self.fail(&alloc::format!("TLS: {}", e));
                }
            }
        }
    }

    pub fn step(&mut self) {
        if self.done() {
            return;
        }
        if super::now_ms() > self.started + 55_000 {
            self.fail("waktu habis");
            return;
        }
        if self.conn.is_none() {
            let Some(h) = super::connect(self.ip, self.port) else {
                self.fail("tidak bisa tersambung");
                return;
            };
            let mut c = Conn::new(h);
            // X.224 Connection Request with a cookie and RDP_NEG_REQ (SSL | HYBRID)
            let mut cr = alloc::vec![0u8, 0xE0, 0, 0, 0, 0, 0];
            cr.extend_from_slice(b"Cookie: mstshash=ujirdp\r\n");
            cr.extend_from_slice(&[1, 0, 8, 0]);
            u32le(&mut cr, 3);
            cr[0] = (cr.len() - 1) as u8;
            c.send(&tpkt(&cr));
            self.conn = Some(c);
            self.stage = 1;
            return;
        }
        let mut w = core::mem::take(&mut self.wire);
        if let Some(c) = self.conn.as_mut() {
            c.recv(&mut w);
        }
        self.wire = w;
        let closed = self.conn.as_ref().is_some_and(|c| c.closed);
        if self.stage == 1 {
            let Some(cc) = take_pdu(&mut self.wire) else { return };
            if cc.len() < 19 || cc[5] != 0xD0 || cc[11] != 2 || rd32(&cc, 15) != 1 {
                self.fail("server tidak memilih TLS");
                return;
            }
            self.tls = Tls::client();
            self.stage = 2;
        }
        self.pump();
        if self.stage == 2 && self.tls.as_ref().is_some_and(|t| t.open()) {
            self.send_plain(&connect_initial());
            self.stage = 3;
        }
        while let Some(pdu) = take_pdu(&mut self.plain) {
            self.handle(&pdu);
            if self.done() || self.conn.is_none() {
                return;
            }
        }
        if self.round == 0 && self.stage >= 5 && closed {
            // the wrong password: the server hung up before any picture
            self.refused = true;
            self.round = 1;
            self.conn = None;
            self.tls = None;
            self.wire.clear();
            self.plain.clear();
            self.stage = 0;
            return;
        }
        if closed && self.stage < 100 {
            self.fail("server menutup sambungan");
            return;
        }
        self.pump();
    }

    fn handle(&mut self, pdu: &[u8]) {
        if pdu[0] != 3 {
            self.fastpath_update(pdu);
            return;
        }
        match self.stage {
            3 => {
                // Connect Response: our user channel is joined next
                if !pdu.windows(4).any(|w| w == b"McDn") {
                    self.fail("bukan Connect Response");
                    return;
                }
                self.send_plain(&x224_data(&[0x04, 0x01, 0x00, 0x01, 0x00]));
                self.send_plain(&x224_data(&[0x28]));
                self.stage = 4;
            }
            4 => {
                let kind = pdu.get(7).copied().unwrap_or(0) >> 2;
                if kind == 11 {
                    for ch in [USER_ID, IO_CHANNEL] {
                        let mut m = alloc::vec![0x38];
                        m.extend_from_slice(&(USER_ID - 1001).to_be_bytes());
                        m.extend_from_slice(&ch.to_be_bytes());
                        self.send_plain(&x224_data(&m));
                    }
                } else if kind == 15 && be16(pdu, 13) == IO_CHANNEL {
                    let pw = if self.round == 0 { String::from("bukan-sandinya") } else { self.password.clone() };
                    let info = client_info(&self.user, &pw);
                    self.send_plain(&send_data_request(IO_CHANNEL, &info));
                    self.stage = 5;
                }
            }
            5 | 6 | 7 => {
                let Some((kind, _, data)) = mcs_data(pdu) else { return };
                if kind >> 2 == 8 {
                    return; // disconnect ultimatum: the close follows
                }
                if data.len() == 20 && rd16(data, 0) == 0x0080 && data[4] == 0xFF {
                    return; // licence: "valid client"
                }
                if data.len() < 6 {
                    return;
                }
                if self.round == 0 {
                    self.fail("sandi salah diterima");
                    return;
                }
                let kind = rd16(data, 2) & 0x0F;
                if kind == 1 && self.stage == 5 {
                    // Demand Active: read the bitmap capability, confirm, finalise
                    let data = data.to_vec();
                    self.demand_active(&data);
                    self.stage = 6;
                } else if kind == 7 && data.get(14) == Some(&38) {
                    self.logon = true;
                } else if kind == 7 && data.get(14) == Some(&40) {
                    self.stage = 7; // Font Map: activation done
                    // three fast-path events: the mouse to the middle, Shift down and up
                    let mut fp = alloc::vec![3 << 2, 0];
                    fp.push(1 << 5);
                    u16le(&mut fp, 0x0800);
                    u16le(&mut fp, self.size.0 / 2);
                    u16le(&mut fp, self.size.1 / 2);
                    fp.extend_from_slice(&[0x00, 0x2A, 0x01, 0x2A]);
                    fp[1] = fp.len() as u8;
                    self.send_plain(&fp);
                }
            }
            _ => {}
        }
    }

    fn demand_active(&mut self, d: &[u8]) {
        let src_len = rd16(d, 10) as usize;
        let mut i = 6 + 4 + 4 + src_len + 4;
        while i + 4 <= d.len() {
            let (t, n) = (rd16(d, i), rd16(d, i + 2) as usize);
            if n < 4 {
                break;
            }
            if t == 2 {
                self.bpp = rd16(d, i + 4);
                self.size = (rd16(d, i + 12), rd16(d, i + 14));
            }
            i += n;
        }
        // Confirm Active: general (fast-path output) + bitmap + input
        let mut g = Vec::new();
        for v in [1u16, 3, 0x0200, 0, 0, 0x0405, 0, 0, 0] {
            u16le(&mut g, v);
        }
        g.extend_from_slice(&[1, 1]);
        let mut caps = Vec::new();
        u16le(&mut caps, 1);
        u16le(&mut caps, 24);
        caps.extend_from_slice(&g);
        let mut b = Vec::new();
        for v in [self.bpp, 1, 1, 1, self.size.0, self.size.1, 0, 1, 1] {
            u16le(&mut b, v);
        }
        b.extend_from_slice(&[0, 0]);
        u16le(&mut b, 1);
        u16le(&mut b, 0);
        u16le(&mut caps, 2);
        u16le(&mut caps, 28);
        caps.extend_from_slice(&b);
        let mut body = Vec::new();
        u32le(&mut body, SHARE_ID);
        u16le(&mut body, SERVER_ID);
        u16le(&mut body, 6);
        u16le(&mut body, (caps.len() + 4) as u16);
        body.extend_from_slice(b"MSTSC\0");
        u16le(&mut body, 2);
        u16le(&mut body, 0);
        body.extend_from_slice(&caps);
        let confirm = share_control(3, USER_ID, &body);
        self.send_plain(&send_data_request(IO_CHANNEL, &confirm));
        let mut sync = Vec::new();
        u16le(&mut sync, 1);
        u16le(&mut sync, SERVER_ID);
        let mut coop = Vec::new();
        u16le(&mut coop, 4);
        u16le(&mut coop, 0);
        u32le(&mut coop, 0);
        let mut req = Vec::new();
        u16le(&mut req, 1);
        u16le(&mut req, 0);
        u32le(&mut req, 0);
        let mut fonts = Vec::new();
        for v in [0u16, 0, 3, 0x32] {
            u16le(&mut fonts, v);
        }
        for (t, b) in [(31u8, sync), (20, coop), (20, req), (39, fonts)] {
            let pdu = share_data(t, USER_ID, &b);
            self.send_plain(&send_data_request(IO_CHANNEL, &pdu));
        }
    }

    fn fastpath_update(&mut self, pdu: &[u8]) {
        let mut at = if pdu[1] & 0x80 != 0 { 3 } else { 2 };
        while at + 3 <= pdu.len() {
            let code = pdu[at] & 0x0F;
            let size = rd16(pdu, at + 1) as usize;
            let body = &pdu[at + 3..(at + 3 + size).min(pdu.len())];
            match code {
                1 => {
                    let n = rd16(body, 2) as usize;
                    let mut i = 4;
                    for _ in 0..n {
                        let (w, h) = (rd16(body, i + 8) as usize, rd16(body, i + 10) as usize);
                        let len = rd16(body, i + 16) as usize;
                        self.area += w * h;
                        i += 18 + len;
                    }
                }
                6 => self.pointer = true,
                _ => {}
            }
            at += 3 + size;
        }
        if self.stage == 7 && self.logon && self.area >= self.size.0 as usize * self.size.1 as usize && self.area > 0 {
            self.pump_close();
            self.stage = 100;
        }
    }

    fn pump_close(&mut self) {
        // MCS Disconnect Provider Ultimatum, then the socket
        self.send_plain(&x224_data(&[0x21, 0x80]));
        self.pump();
        if let Some(c) = self.conn.as_mut() {
            c.close();
        }
    }
}

/// MCS Connect Initial with a GCC Conference Create Request: core (1280x720,
/// 32 bpp wanted), security, no virtual channels.
fn connect_initial() -> Vec<u8> {
    let mut core = Vec::new();
    u16le(&mut core, 0xC001);
    u16le(&mut core, 216);
    u32le(&mut core, 0x0008_0004);
    u16le(&mut core, 1280);
    u16le(&mut core, 720);
    u16le(&mut core, 0xCA01);
    u16le(&mut core, 0xAA03);
    u32le(&mut core, 0x0409);
    u32le(&mut core, 2600);
    let mut name = utf16z("UJIRDP");
    name.resize(32, 0);
    core.extend_from_slice(&name);
    u32le(&mut core, 4);
    u32le(&mut core, 0);
    u32le(&mut core, 12);
    core.extend_from_slice(&[0u8; 64]);
    u16le(&mut core, 0xCA01);
    u16le(&mut core, 1);
    u32le(&mut core, 0);
    u16le(&mut core, 24);
    u16le(&mut core, 0x000F);
    u16le(&mut core, 0x0002);
    core.extend_from_slice(&[0u8; 64]);
    core.push(0);
    core.push(0);
    u32le(&mut core, 1);
    let mut sec = Vec::new();
    u16le(&mut sec, 0xC002);
    u16le(&mut sec, 12);
    u32le(&mut sec, 0);
    u32le(&mut sec, 0);
    let mut net = Vec::new();
    u16le(&mut net, 0xC003);
    u16le(&mut net, 8);
    u32le(&mut net, 0);
    let blocks = [core, sec, net].concat();
    let mut tail = alloc::vec![0x00, 0x08, 0x00, 0x10, 0x00, 0x01, 0xC0, 0x00, b'D', b'u', b'c', b'a'];
    per_len(&mut tail, blocks.len());
    tail.extend_from_slice(&blocks);
    let mut gcc = alloc::vec![0x00, 0x05, 0x00, 0x14, 0x7C, 0x00, 0x01];
    let tl = tail.len();
    gcc.extend_from_slice(&[0x80 | (tl >> 8) as u8, tl as u8]);
    gcc.extend_from_slice(&tail);
    let params = |a: u8, b: u8| ber(&[0x30], &[2, 1, a, 2, 1, b, 2, 1, 0, 2, 1, 1, 2, 1, 0, 2, 1, 1, 2, 2, 0xFF, 0xFF, 2, 1, 2]);
    let mut body = alloc::vec![0x04, 1, 1, 0x04, 1, 1, 0x01, 1, 0xFF];
    body.extend_from_slice(&params(34, 2));
    body.extend_from_slice(&params(1, 1));
    body.extend_from_slice(&params(0xFF, 0xFF));
    body.extend_from_slice(&ber(&[0x04], &gcc));
    x224_data(&ber(&[0x7F, 0x65], &body))
}

/// Client Info PDU (security header + TS_INFO_PACKET, Unicode, autologon).
fn client_info(user: &str, password: &str) -> Vec<u8> {
    let mut out = Vec::new();
    u16le(&mut out, 0x0040);
    u16le(&mut out, 0);
    u32le(&mut out, 0);
    u32le(&mut out, 0x0001 | 0x0002 | 0x0008 | 0x0010);
    let (d, u, p) = (utf16z(""), utf16z(user), utf16z(password));
    for s in [&d, &u, &p] {
        u16le(&mut out, (s.len() - 2) as u16);
    }
    u16le(&mut out, 0);
    u16le(&mut out, 0);
    out.extend_from_slice(&d);
    out.extend_from_slice(&u);
    out.extend_from_slice(&p);
    out.extend_from_slice(&[0, 0, 0, 0]);
    out
}
