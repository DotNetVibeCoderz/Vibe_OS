//! VNC: an RFB 3.8 server (3.3 and 3.7 viewers too) with VNC authentication,
//! raw rectangles in whatever true-colour pixel format the viewer asks for,
//! the DesktopSize and Cursor pseudo-encodings, keysyms mapped to set-1
//! scancodes. And a small client, for the self-test.

use alloc::string::String;
use alloc::vec::Vec;

use super::{changed_tiles, des, Conn, Screen};

const TILE: usize = 64;
const ENC_RAW: i32 = 0;
const ENC_CURSOR: i32 = -239;
const ENC_DESKTOP_SIZE: i32 = -223;

#[derive(Clone, Copy)]
struct PixelFormat {
    bpp: u8,
    depth: u8,
    big_endian: bool,
    true_colour: bool,
    max: [u16; 3],
    shift: [u8; 3],
}

impl PixelFormat {
    const NATIVE: PixelFormat = PixelFormat { bpp: 32, depth: 24, big_endian: false, true_colour: true, max: [255, 255, 255], shift: [16, 8, 0] };

    fn bytes(&self) -> [u8; 16] {
        let mut b = [0u8; 16];
        b[0] = self.bpp;
        b[1] = self.depth;
        b[2] = self.big_endian as u8;
        b[3] = self.true_colour as u8;
        b[4..6].copy_from_slice(&self.max[0].to_be_bytes());
        b[6..8].copy_from_slice(&self.max[1].to_be_bytes());
        b[8..10].copy_from_slice(&self.max[2].to_be_bytes());
        b[10] = self.shift[0];
        b[11] = self.shift[1];
        b[12] = self.shift[2];
        b
    }

    fn parse(b: &[u8]) -> PixelFormat {
        PixelFormat {
            bpp: b[0],
            depth: b[1],
            big_endian: b[2] != 0,
            true_colour: b[3] != 0,
            max: [u16::from_be_bytes([b[4], b[5]]), u16::from_be_bytes([b[6], b[7]]), u16::from_be_bytes([b[8], b[9]])],
            shift: [b[10], b[11], b[12]],
        }
    }

    /// Append one 0x00RRGGBB pixel in this format.
    fn put(&self, out: &mut Vec<u8>, p: u32) {
        let c = [(p >> 16) & 0xFF, (p >> 8) & 0xFF, p & 0xFF];
        let mut v = 0u32;
        for i in 0..3 {
            v |= (c[i] * self.max[i] as u32 / 255) << self.shift[i];
        }
        match (self.bpp, self.big_endian) {
            (8, _) => out.push(v as u8),
            (16, false) => out.extend_from_slice(&(v as u16).to_le_bytes()),
            (16, true) => out.extend_from_slice(&(v as u16).to_be_bytes()),
            (_, false) => out.extend_from_slice(&v.to_le_bytes()),
            (_, true) => out.extend_from_slice(&v.to_be_bytes()),
        }
    }
}

#[derive(PartialEq)]
enum St {
    Version,
    SecType,
    Auth,
    Init,
    Normal,
}

pub struct Server {
    conn: Conn,
    buf: Vec<u8>,
    st: St,
    minor: u8,
    challenge: [u8; 16],
    pf: PixelFormat,
    encodings: Vec<i32>,
    want: Option<bool>,
    sent: Vec<u32>,
    size: (usize, usize),
    cursor_sent: bool,
    mask: u8,
}

impl Server {
    pub fn new(mut conn: Conn) -> Self {
        conn.send(b"RFB 003.008\n");
        Server {
            conn,
            buf: Vec::new(),
            st: St::Version,
            minor: 8,
            challenge: [0; 16],
            pf: PixelFormat::NATIVE,
            encodings: alloc::vec![ENC_RAW],
            want: None,
            sent: Vec::new(),
            size: (0, 0),
            cursor_sent: false,
            mask: 0,
        }
    }

    pub fn closed(&self) -> bool {
        self.conn.closed
    }

    pub fn watching(&self) -> bool {
        self.st == St::Normal && !self.conn.closed
    }

    fn take(&mut self, n: usize) -> Option<Vec<u8>> {
        if self.buf.len() < n {
            return None;
        }
        Some(self.buf.drain(..n).collect())
    }

    fn send_challenge(&mut self) {
        super::random(&mut self.challenge);
        let c = self.challenge;
        self.conn.send(&c);
        self.st = St::Auth;
    }

    fn fail(&mut self, why: &str) {
        let mut out = Vec::from(1u32.to_be_bytes());
        if self.minor >= 8 {
            out.extend_from_slice(&(why.len() as u32).to_be_bytes());
            out.extend_from_slice(why.as_bytes());
        }
        self.conn.send(&out);
        self.conn.close();
    }

    pub fn step(&mut self, screen: &Screen) {
        let mut b = core::mem::take(&mut self.buf);
        self.conn.recv(&mut b);
        self.buf = b;
        loop {
            let before = self.buf.len();
            self.handle(screen);
            if self.buf.len() == before || self.conn.closed {
                break;
            }
        }
        if self.st == St::Normal && self.want.is_some() && self.conn.idle() && !screen.px.is_empty() {
            self.update(screen);
        }
        self.conn.flush();
    }

    fn handle(&mut self, screen: &Screen) {
        match self.st {
            St::Version => {
                let Some(v) = self.take(12) else { return };
                if &v[..8] != b"RFB 003." {
                    self.conn.close();
                    return;
                }
                self.minor = match &v[8..11] {
                    b"003" => 3,
                    b"007" => 7,
                    _ => 8,
                };
                if self.minor == 3 {
                    self.conn.send(&2u32.to_be_bytes());
                    self.send_challenge();
                } else {
                    self.conn.send(&[1, 2]);
                    self.st = St::SecType;
                }
            }
            St::SecType => {
                let Some(t) = self.take(1) else { return };
                if t[0] != 2 {
                    self.fail("hanya otentikasi VNC (sandi)");
                    return;
                }
                self.send_challenge();
            }
            St::Auth => {
                let Some(r) = self.take(16) else { return };
                let pw = super::secret("remote/vnc").unwrap_or_default();
                if pw.is_empty() || r[..] != des::response(&pw, &self.challenge)[..] {
                    super::nap(500); // a guesser waits
                    sys_note("[remote] VNC: wrong password\n");
                    self.fail("sandi salah");
                    return;
                }
                self.conn.send(&0u32.to_be_bytes());
                self.st = St::Init;
            }
            St::Init => {
                let Some(_shared) = self.take(1) else { return };
                let (w, h) = (screen_w(screen), screen_h(screen));
                let name = b"Buitenzorg OS";
                let mut out = Vec::new();
                out.extend_from_slice(&(w as u16).to_be_bytes());
                out.extend_from_slice(&(h as u16).to_be_bytes());
                out.extend_from_slice(&self.pf.bytes());
                out.extend_from_slice(&(name.len() as u32).to_be_bytes());
                out.extend_from_slice(name);
                self.conn.send(&out);
                self.size = (w, h);
                self.st = St::Normal;
            }
            St::Normal => self.message(),
        }
    }

    fn message(&mut self) {
        let Some(&t) = self.buf.first() else { return };
        match t {
            0 => {
                let Some(m) = self.take(20) else { return };
                let pf = PixelFormat::parse(&m[4..20]);
                if pf.true_colour && matches!(pf.bpp, 8 | 16 | 32) {
                    self.pf = pf;
                    self.sent.clear();
                }
            }
            2 => {
                if self.buf.len() < 4 {
                    return;
                }
                let n = u16::from_be_bytes([self.buf[2], self.buf[3]]) as usize;
                let Some(m) = self.take(4 + 4 * n) else { return };
                self.encodings = (0..n).map(|i| i32::from_be_bytes([m[4 + 4 * i], m[5 + 4 * i], m[6 + 4 * i], m[7 + 4 * i]])).collect();
            }
            3 => {
                let Some(m) = self.take(10) else { return };
                let incremental = m[1] != 0;
                if !incremental {
                    self.sent.clear();
                }
                self.want = Some(self.want.unwrap_or(true) && incremental);
            }
            4 => {
                let Some(m) = self.take(8) else { return };
                let down = m[1] != 0;
                let sym = u32::from_be_bytes([m[4], m[5], m[6], m[7]]);
                keysym(sym, down);
            }
            5 => {
                let Some(m) = self.take(6) else { return };
                let mask = m[1];
                let (x, y) = (u16::from_be_bytes([m[2], m[3]]), u16::from_be_bytes([m[4], m[5]]));
                let buttons = (mask & 1) | (mask & 4) >> 1 | (mask & 2) << 1;
                let pressed = mask & !self.mask;
                let wheel = if pressed & 8 != 0 { 1 } else if pressed & 16 != 0 { -1 } else { 0 };
                self.mask = mask;
                super::pointer(x, y, buttons, wheel);
            }
            6 => {
                if self.buf.len() < 8 {
                    return;
                }
                let n = u32::from_be_bytes([self.buf[4], self.buf[5], self.buf[6], self.buf[7]]) as usize;
                if n > 1 << 20 {
                    self.conn.close();
                    return;
                }
                let Some(_text) = self.take(8 + n) else { return };
            }
            _ => self.conn.close(), // unknown: the stream can no longer be followed
        }
    }

    fn update(&mut self, screen: &Screen) {
        let (w, h) = (screen.w, screen.h);
        let mut rects: Vec<u8> = Vec::new();
        let mut count = 0u16;
        if (w, h) != self.size {
            self.size = (w, h);
            self.sent.clear();
            if self.encodings.contains(&ENC_DESKTOP_SIZE) {
                rect_header(&mut rects, 0, 0, w, h, ENC_DESKTOP_SIZE);
                count += 1;
            }
        }
        if !self.cursor_sent && self.encodings.contains(&ENC_CURSOR) {
            self.cursor_sent = true;
            cursor(&mut rects, &self.pf);
            count += 1;
        }
        let incremental = self.want.unwrap_or(true);
        let tiles = changed_tiles(screen, &mut self.sent, TILE, TILE);
        if tiles.is_empty() && count == 0 && incremental {
            return; // nothing new: answer when something changes
        }
        for (x, y, tw, th) in tiles {
            rect_header(&mut rects, x, y, tw, th, ENC_RAW);
            for r in y..y + th {
                for &p in &screen.px[r * w + x..r * w + x + tw] {
                    self.pf.put(&mut rects, p);
                }
            }
            count += 1;
        }
        let mut out = alloc::vec![0u8, 0];
        out.extend_from_slice(&count.to_be_bytes());
        out.extend_from_slice(&rects);
        self.conn.send(&out);
        self.want = None;
    }
}

fn sys_note(s: &str) {
    crate::sys::print(s);
}

fn screen_w(s: &Screen) -> usize {
    if s.w > 0 { s.w } else { 1280 }
}

fn screen_h(s: &Screen) -> usize {
    if s.h > 0 { s.h } else { 720 }
}

fn rect_header(out: &mut Vec<u8>, x: usize, y: usize, w: usize, h: usize, enc: i32) {
    for v in [x, y, w, h] {
        out.extend_from_slice(&(v as u16).to_be_bytes());
    }
    out.extend_from_slice(&enc.to_be_bytes());
}

/// The arrow pointer, for viewers that draw it themselves (the captured
/// picture has none).
const ARROW: [&str; 16] = [
    "X           ",
    "XX          ",
    "X.X         ",
    "X..X        ",
    "X...X       ",
    "X....X      ",
    "X.....X     ",
    "X......X    ",
    "X.......X   ",
    "X........X  ",
    "X.....XXXXX ",
    "X..X..X     ",
    "X.X X..X    ",
    "XX  X..X    ",
    "X    X..X   ",
    "     XXXX   ",
];

fn cursor(out: &mut Vec<u8>, pf: &PixelFormat) {
    let (w, h) = (12usize, ARROW.len());
    rect_header(out, 0, 0, w, h, ENC_CURSOR);
    for row in ARROW {
        for c in row.bytes() {
            pf.put(out, if c == b'.' { 0xFF_FF_FF } else { 0x10_14_12 });
        }
    }
    for row in ARROW {
        let mut bits = [0u8; 2];
        for (i, c) in row.bytes().enumerate() {
            if c != b' ' {
                bits[i / 8] |= 0x80 >> (i % 8);
            }
        }
        out.extend_from_slice(&bits[..(w + 7) / 8]);
    }
}

/// An X keysym from the viewer.
fn keysym(sym: u32, down: bool) {
    let code = match sym {
        0xFF08 => Some(0x0E),
        0xFF09 => Some(0x0F),
        0xFF0D => Some(0x1C),
        0xFF1B => Some(0x01),
        0xFFFF => Some(0x153),
        0xFF50 => Some(0x147),
        0xFF51 => Some(0x14B),
        0xFF52 => Some(0x148),
        0xFF53 => Some(0x14D),
        0xFF54 => Some(0x150),
        0xFF55 => Some(0x149),
        0xFF56 => Some(0x151),
        0xFF57 => Some(0x14F),
        0xFF63 => Some(0x152),
        0xFF8D => Some(0x11C),
        0xFFBE..=0xFFC7 => Some(0x3B + (sym - 0xFFBE)),
        0xFFC8 => Some(0x57),
        0xFFC9 => Some(0x58),
        0xFFE1 => Some(0x2A),
        0xFFE2 => Some(0x36),
        0xFFE3 => Some(0x1D),
        0xFFE4 => Some(0x11D),
        0xFFE5 => Some(0x3A),
        0xFFE9 | 0xFFE7 => Some(0x38),
        0xFFEA | 0xFFE8 | 0xFE03 => Some(0x138),
        0xFFEB => Some(0x15B),
        0xFFEC => Some(0x15C),
        0x20..=0x7E => super::scancode_of(char::from(sym as u8)),
        _ => None,
    };
    match code {
        Some(c) => super::key(c, down),
        None => {
            // anything else with a character: typed as that character
            let u = if sym >= 0x0100_0000 { sym - 0x0100_0000 } else { sym };
            if down {
                if let Some(c) = char::from_u32(u).filter(|c| !c.is_control()) {
                    super::text(c);
                }
            }
        }
    }
}

// --- the self-test's viewer -----------------------------------------------------------

pub struct Client {
    conn: Option<Conn>,
    ip: [u8; 4],
    port: u16,
    password: String,
    buf: Vec<u8>,
    stage: u8,
    pub name: String,
    pub size: (usize, usize),
    pub area: usize,
    pub cursor: bool,
    bad_password_refused: bool,
    error: Option<String>,
    started: u64,
}

impl Client {
    pub fn new(ip: [u8; 4], port: u16, password: &str) -> Self {
        Client {
            conn: None,
            ip,
            port,
            password: String::from(password),
            buf: Vec::new(),
            stage: 0,
            name: String::new(),
            size: (0, 0),
            area: 0,
            cursor: false,
            bad_password_refused: false,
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
                "'{}' {}x{}, {} piksel diterima, kursor {}, sandi salah ditolak {}",
                self.name,
                self.size.0,
                self.size.1,
                self.area,
                if self.cursor { "ya" } else { "tidak" },
                if self.bad_password_refused { "ya" } else { "tidak" }
            ),
        }
    }


    pub fn step(&mut self) {
        if self.done() {
            return;
        }
        if super::now_ms() > self.started + 50_000 {
            self.error = Some(alloc::format!("waktu habis di tahap {}", self.stage));
            return;
        }
        // stage 0/1: first a viewer with the wrong password, then the real one
        if self.conn.is_none() {
            match super::connect(self.ip, self.port) {
                Some(h) => self.conn = Some(Conn::new(h)),
                None => {
                    self.error = Some(String::from("tidak bisa tersambung"));
                    return;
                }
            }
            self.buf.clear();
        }
        let mut b = core::mem::take(&mut self.buf);
        if let Some(c) = self.conn.as_mut() {
            c.recv(&mut b);
        }
        self.buf = b;
        let pw = if self.stage < 10 { String::from("salah123") } else { self.password.clone() };
        let Some(c) = self.conn.as_mut() else { return };
        match self.stage % 10 {
            0 => {
                if self.buf.len() >= 12 {
                    self.buf.drain(..12);
                    c.send(b"RFB 003.008\n");
                    self.stage += 1;
                }
            }
            1 => {
                if self.buf.len() >= 1 && self.buf.len() >= 1 + self.buf[0] as usize {
                    let n = self.buf[0] as usize;
                    let has_vnc = self.buf[1..1 + n].contains(&2);
                    self.buf.drain(..1 + n);
                    if !has_vnc {
                        self.error = Some(String::from("server tidak menawarkan otentikasi VNC"));
                        return;
                    }
                    c.send(&[2]);
                    self.stage += 1;
                }
            }
            2 => {
                if self.buf.len() >= 16 {
                    let mut ch = [0u8; 16];
                    ch.copy_from_slice(&self.buf[..16]);
                    self.buf.drain(..16);
                    c.send(&des::response(&pw, &ch));
                    self.stage += 1;
                }
            }
            3 => {
                if self.buf.len() >= 4 {
                    let r = u32::from_be_bytes([self.buf[0], self.buf[1], self.buf[2], self.buf[3]]);
                    if self.stage < 10 {
                        // the wrong password must be refused
                        self.bad_password_refused = r == 1;
                        if r != 1 {
                            self.error = Some(String::from("sandi salah diterima"));
                            return;
                        }
                        c.close();
                        self.stage = 10;
                        self.conn = None;
                        return;
                    }
                    if r != 0 {
                        self.error = Some(String::from("sandi benar ditolak"));
                        return;
                    }
                    self.buf.drain(..4);
                    c.send(&[1]);
                    self.stage += 1;
                }
            }
            4 => {
                if self.buf.len() >= 24 {
                    let n = u32::from_be_bytes([self.buf[20], self.buf[21], self.buf[22], self.buf[23]]) as usize;
                    if !(self.buf.len() >= 24 + n) {
                        return;
                    }
                    self.size = (u16::from_be_bytes([self.buf[0], self.buf[1]]) as usize, u16::from_be_bytes([self.buf[2], self.buf[3]]) as usize);
                    self.name = String::from_utf8_lossy(&self.buf[24..24 + n]).into_owned();
                    self.buf.drain(..24 + n);
                    // raw + cursor, ask for a 16-bit format (the conversion path), then the whole screen
                    let mut out = alloc::vec![2u8, 0, 0, 2];
                    out.extend_from_slice(&ENC_RAW.to_be_bytes());
                    out.extend_from_slice(&ENC_CURSOR.to_be_bytes());
                    let pf = PixelFormat { bpp: 16, depth: 16, big_endian: false, true_colour: true, max: [31, 63, 31], shift: [11, 5, 0] };
                    out.extend_from_slice(&[0, 0, 0, 0]);
                    out.extend_from_slice(&pf.bytes());
                    out.extend_from_slice(&[3, 0, 0, 0, 0, 0]);
                    out.extend_from_slice(&(self.size.0 as u16).to_be_bytes());
                    out.extend_from_slice(&(self.size.1 as u16).to_be_bytes());
                    c.send(&out);
                    self.stage += 1;
                }
            }
            5 => {
                // one FramebufferUpdate, 16-bit raw rectangles + the cursor
                if !(self.buf.len() >= 4) {
                    return;
                }
                let n = u16::from_be_bytes([self.buf[2], self.buf[3]]) as usize;
                let mut at = 4;
                let mut area = 0;
                let mut cursor = false;
                for _ in 0..n {
                    if self.buf.len() < at + 12 {
                        return;
                    }
                    let r = &self.buf[at..at + 12];
                    let (w, h) = (u16::from_be_bytes([r[4], r[5]]) as usize, u16::from_be_bytes([r[6], r[7]]) as usize);
                    let enc = i32::from_be_bytes([r[8], r[9], r[10], r[11]]);
                    at += 12;
                    let len = match enc {
                        ENC_RAW => {
                            area += w * h;
                            w * h * 2
                        }
                        ENC_CURSOR => {
                            cursor = true;
                            w * h * 2 + (w + 7) / 8 * h
                        }
                        _ => 0,
                    };
                    if self.buf.len() < at + len {
                        return;
                    }
                    at += len;
                }
                self.buf.drain(..at);
                self.area = area;
                self.cursor = cursor;
                if area != self.size.0 * self.size.1 {
                    self.error = Some(alloc::format!("{} piksel, seharusnya {}", area, self.size.0 * self.size.1));
                    return;
                }
                // input: move the pointer to the middle, press and release Shift
                let mut out = alloc::vec![5u8, 0];
                out.extend_from_slice(&((self.size.0 / 2) as u16).to_be_bytes());
                out.extend_from_slice(&((self.size.1 / 2) as u16).to_be_bytes());
                out.extend_from_slice(&[4, 1, 0, 0, 0, 0, 0xFF, 0xE1, 4, 0, 0, 0, 0, 0, 0xFF, 0xE1]);
                c.send(&out);
                self.stage += 1;
            }
            _ => {
                c.flush();
                if c.idle() {
                    c.close();
                    self.stage = 100;
                }
            }
        }
        if let Some(c) = self.conn.as_mut() {
            c.flush();
        }
    }
}
