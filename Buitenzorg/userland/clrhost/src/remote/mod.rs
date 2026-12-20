//! Remote desktop servers: VNC (RFB 3.8) and RDP (TLS security), started by
//! the kernel as `CLRHOST.ELF --remote [vnc=PORT] [rdp=PORT]` (process
//! `remote`), or `--remote selftest` on the self-test boot.
//!
//! Everything is polled from one loop: the kernel's TCP calls never block,
//! the screen comes from `SCREEN_OP CAPTURE` (the composed desktop, no
//! pointer) at most [`FRAME_MS`] apart and only while a viewer wants
//! pictures, and input goes back through `SCREEN_OP KEY / POINTER / TEXT`
//! into the same queues as a local keyboard and mouse. Each session keeps
//! the last picture it sent and sends only the tiles that changed.

use alloc::string::String;
use alloc::vec::Vec;

use crate::sys;

mod des;
mod rdp;
mod tls;
mod vnc;

pub const SCREEN_OP: u64 = 83;
const TCP_OP: u64 = 64;
const SECRET_OP: u64 = 82;
const USER_OP: u64 = 55;
const NET_INFO: u64 = 39;

/// Least time between two captures.
pub const FRAME_MS: u64 = 66;

pub fn now_ms() -> u64 {
    sys::syscall(crate::threads::CLOCK_NANOS, 0, 0, 0) / 1_000_000
}

/// About a millisecond without spinning.
pub fn nap(ms: u64) {
    let word = 0u32;
    sys::syscall(crate::threads::FUTEX_WAIT_TIMEOUT, &word as *const u32 as u64, 0, ms * 1_000_000);
}

pub fn random(out: &mut [u8]) {
    let _ = getrandom::getrandom(out);
}

// --- the screen --------------------------------------------------------------

pub struct Screen {
    pub w: usize,
    pub h: usize,
    pub px: Vec<u32>,
    pub frame: u64,
    taken_ms: u64,
}

impl Screen {
    pub fn new() -> Self {
        Screen { w: 0, h: 0, px: Vec::new(), frame: 0, taken_ms: 0 }
    }

    /// Take a new picture if the last one is older than [`FRAME_MS`] (or `force`).
    pub fn refresh(&mut self, force: bool) {
        let now = now_ms();
        if !force && now < self.taken_ms + FRAME_MS && !self.px.is_empty() {
            return;
        }
        let info = sys::syscall(SCREEN_OP, 0, 0, 0);
        if sys::is_err(info) {
            return;
        }
        let (w, h) = ((info & 0xFFFF) as usize, ((info >> 16) & 0xFFFF) as usize);
        if w == 0 || h == 0 {
            return;
        }
        if self.px.len() != w * h {
            self.px = alloc::vec![0; w * h];
        }
        let r = sys::syscall(SCREEN_OP, 1, self.px.as_mut_ptr() as u64, self.px.len() as u64);
        if sys::is_err(r) {
            return;
        }
        self.w = (r & 0xFFFF) as usize;
        self.h = ((r >> 16) & 0xFFFF) as usize;
        self.frame = r >> 32;
        self.taken_ms = now;
    }
}

/// Tiles of `tw` x `th` that differ between `now` and `sent` (all when `sent`
/// does not match the size); `sent` is updated to `now` for those tiles.
pub fn changed_tiles(now: &Screen, sent: &mut Vec<u32>, tw: usize, th: usize) -> Vec<(usize, usize, usize, usize)> {
    let (w, h) = (now.w, now.h);
    let mut out = Vec::new();
    let all = sent.len() != w * h;
    if all {
        *sent = alloc::vec![0; w * h];
    }
    let mut y = 0;
    while y < h {
        let hh = th.min(h - y);
        let mut x = 0;
        while x < w {
            let ww = tw.min(w - x);
            let differs = all || (y..y + hh).any(|r| now.px[r * w + x..r * w + x + ww] != sent[r * w + x..r * w + x + ww]);
            if differs {
                for r in y..y + hh {
                    sent[r * w + x..r * w + x + ww].copy_from_slice(&now.px[r * w + x..r * w + x + ww]);
                }
                out.push((x, y, ww, hh));
            }
            x += tw;
        }
        y += th;
    }
    out
}

// --- input ---------------------------------------------------------------------

pub fn key(code: u32, pressed: bool) {
    sys::syscall(SCREEN_OP, 2, code as u64, pressed as u64);
}

pub fn pointer(x: u16, y: u16, buttons: u8, wheel: i8) {
    sys::syscall(SCREEN_OP, 3, x as u64 | (y as u64) << 16, buttons as u64 | ((wheel as u8) as u64) << 8);
}

pub fn text(c: char) {
    sys::syscall(SCREEN_OP, 4, c as u64, 0);
}

pub fn report_viewers(n: usize) {
    sys::syscall(SCREEN_OP, 5, n as u64, 0);
}

/// Set-1 scancode of a US-layout key that types `c` (shifted characters give
/// the key they are on: the viewer sends Shift itself).
pub fn scancode_of(c: char) -> Option<u32> {
    const ROWS: [(&str, &str, u32); 4] = [
        ("1234567890-=", "!@#$%^&*()_+", 0x02),
        ("qwertyuiop[]", "QWERTYUIOP{}", 0x10),
        ("asdfghjkl;'`", "ASDFGHJKL:\"~", 0x1E),
        ("zxcvbnm,./", "ZXCVBNM<>?", 0x2C),
    ];
    for (lo, hi, base) in ROWS {
        if let Some(i) = lo.chars().position(|x| x == c).or_else(|| hi.chars().position(|x| x == c)) {
            return Some(base + i as u32);
        }
    }
    match c {
        '\\' | '|' => Some(0x2B),
        ' ' => Some(0x39),
        _ => None,
    }
}

// --- the kernel's TCP ----------------------------------------------------------

pub struct Conn {
    pub h: u64,
    pub out: Vec<u8>,
    pub closed: bool,
}

impl Conn {
    pub fn new(h: u64) -> Self {
        Conn { h, out: Vec::new(), closed: false }
    }

    /// What arrived now.
    pub fn recv(&mut self, into: &mut Vec<u8>) {
        if self.closed {
            return;
        }
        let mut buf = alloc::vec![0u8; 32 * 1024];
        loop {
            let n = sys::syscall(TCP_OP, 2 | self.h << 8, buf.as_mut_ptr() as u64, buf.len() as u64);
            if sys::is_err(n) {
                self.closed = true;
                return;
            }
            if n == 0 {
                break;
            }
            into.extend_from_slice(&buf[..n as usize]);
        }
        let st = sys::syscall(TCP_OP, 3 | self.h << 8, 0, 0);
        if sys::is_err(st) || st >= 2 {
            self.closed = true;
        }
    }

    pub fn send(&mut self, data: &[u8]) {
        self.out.extend_from_slice(data);
        self.flush();
    }

    /// Hand the kernel what it takes now.
    pub fn flush(&mut self) {
        while !self.out.is_empty() && !self.closed {
            let n = sys::syscall(TCP_OP, 1 | self.h << 8, self.out.as_ptr() as u64, self.out.len().min(60 * 1024) as u64);
            if sys::is_err(n) {
                self.closed = true;
                return;
            }
            if n == 0 {
                return;
            }
            self.out.drain(..n as usize);
        }
    }

    /// Nothing waits to be sent (a server may take a new picture).
    pub fn idle(&self) -> bool {
        self.out.is_empty()
    }

    pub fn close(&mut self) {
        sys::syscall(TCP_OP, 4 | self.h << 8, 0, 0);
        self.closed = true;
    }
}

pub fn listen(port: u16) -> Option<u64> {
    let h = sys::syscall(TCP_OP, 5, 0, port as u64);
    if sys::is_err(h) { None } else { Some(h) }
}

pub fn accept(listener: u64) -> Option<u64> {
    let h = sys::syscall(TCP_OP, 6 | listener << 8, 0, 0);
    if sys::is_err(h) || h == 0 { None } else { Some(h) }
}

/// Our IPv4 address (a test client connects to it: the kernel has no
/// separate loopback interface).
pub fn local_ip() -> [u8; 4] {
    let mut info = [0u8; 48];
    if sys::is_err(sys::syscall(NET_INFO, info.as_mut_ptr() as u64, 0, 0)) {
        return [127, 0, 0, 1];
    }
    [info[0], info[1], info[2], info[3]]
}

pub fn connect(ip: [u8; 4], port: u16) -> Option<u64> {
    let h = sys::syscall(TCP_OP, 0, u32::from_be_bytes(ip) as u64, port as u64);
    if sys::is_err(h) { None } else { Some(h) }
}

// --- secrets and accounts --------------------------------------------------------

pub fn secret(name: &str) -> Option<String> {
    let mut n = Vec::from(name.as_bytes());
    n.push(0);
    let mut buf = alloc::vec![0u8; 4096];
    let r = sys::syscall(SECRET_OP, (buf.len() as u64) << 8, n.as_ptr() as u64, buf.as_mut_ptr() as u64);
    if sys::is_err(r) || r as usize > buf.len() {
        return None;
    }
    String::from_utf8(buf[..r as usize].to_vec()).ok()
}

pub fn set_secret(name: &str, value: &str) -> bool {
    let mut n = Vec::from(name.as_bytes());
    n.push(0);
    let mut v = Vec::from(value.as_bytes());
    v.push(0);
    !sys::is_err(sys::syscall(SECRET_OP, 1, n.as_ptr() as u64, v.as_ptr() as u64))
}

/// A Buitenzorg account and its password.
pub fn verify_user(name: &str, password: &str) -> bool {
    if name.is_empty() || name.contains('\n') || password.contains('\n') {
        return false;
    }
    let mut req = Vec::from(alloc::format!("{}\n{}", name, password).as_bytes());
    req.push(0);
    sys::syscall(USER_OP, 1, req.as_ptr() as u64, 0) == 0
}

// --- the service ---------------------------------------------------------------------

enum Session {
    Vnc(vnc::Server),
    Rdp(rdp::Server),
}

impl Session {
    fn closed(&self) -> bool {
        match self {
            Session::Vnc(s) => s.closed(),
            Session::Rdp(s) => s.closed(),
        }
    }
    fn watching(&self) -> bool {
        match self {
            Session::Vnc(s) => s.watching(),
            Session::Rdp(s) => s.watching(),
        }
    }
    fn step(&mut self, screen: &Screen) {
        match self {
            Session::Vnc(s) => s.step(screen),
            Session::Rdp(s) => s.step(screen),
        }
    }
}

/// `--remote ...` (never returns).
pub fn main(args: &str) -> ! {
    let words: Vec<&str> = args.split_whitespace().collect();
    if words.first() == Some(&"selftest") {
        let code = selftest(words.get(1).copied().unwrap_or(""), words.get(2).copied().unwrap_or(""));
        sys::exit(code);
    }
    let mut vnc_port = None;
    let mut rdp_port = None;
    for w in &words {
        if let Some(p) = w.strip_prefix("vnc=") {
            vnc_port = p.parse::<u16>().ok();
        }
        if let Some(p) = w.strip_prefix("rdp=") {
            rdp_port = p.parse::<u16>().ok();
        }
    }
    serve(vnc_port, rdp_port, u64::MAX, None);
    sys::exit(0)
}

/// The server loop until `until_ms`; `test` is stepped every round (the self-test's clients).
fn serve(vnc_port: Option<u16>, rdp_port: Option<u16>, until_ms: u64, mut test: Option<&mut dyn FnMut(&Screen) -> bool>) -> bool {
    let vnc_l = vnc_port.and_then(|p| {
        let l = listen(p);
        if l.is_none() {
            sys::print(&alloc::format!("[remote] VNC: port {} is taken\n", p));
        }
        l
    });
    let rdp_l = rdp_port.and_then(|p| {
        let l = listen(p);
        if l.is_none() {
            sys::print(&alloc::format!("[remote] RDP: port {} is taken\n", p));
        }
        l
    });
    let tls = if rdp_l.is_some() { tls::server_config() } else { None };
    if rdp_l.is_some() && tls.is_none() {
        sys::print("[remote] RDP: no TLS certificate\n");
    } else if tls.is_some() {
        sys::print(&alloc::format!("[remote] RDP certificate SHA-256 starts {}\n", tls::fingerprint()));
    }
    let ip = local_ip();
    sys::print(&alloc::format!(
        "[remote] listening on {}.{}.{}.{}:{}{}\n",
        ip[0],
        ip[1],
        ip[2],
        ip[3],
        vnc_l.map(|_| alloc::format!(" VNC {}", vnc_port.unwrap_or(0))).unwrap_or_default(),
        rdp_l.map(|_| alloc::format!(" RDP {}", rdp_port.unwrap_or(0))).unwrap_or_default()
    ));
    let mut sessions: Vec<Session> = Vec::new();
    let mut screen = Screen::new();
    let mut viewers = 0;
    loop {
        if let Some(l) = vnc_l {
            while let Some(h) = accept(l) {
                sys::print("[remote] VNC viewer connected\n");
                sessions.push(Session::Vnc(vnc::Server::new(Conn::new(h))));
            }
        }
        if let (Some(l), Some(cfg)) = (rdp_l, tls.as_ref()) {
            while let Some(h) = accept(l) {
                sys::print("[remote] RDP client connected\n");
                sessions.push(Session::Rdp(rdp::Server::new(Conn::new(h), cfg.clone())));
            }
        }
        // a new session needs the real size for its handshake (ServerInit,
        // the RDP desktop size) before it is watching
        if sessions.iter().any(|s| s.watching()) || (!sessions.is_empty() && screen.w == 0) {
            screen.refresh(false);
        }
        for s in sessions.iter_mut() {
            s.step(&screen);
        }
        let before = sessions.len();
        sessions.retain(|s| !s.closed());
        if sessions.len() != before {
            sys::print("[remote] a viewer disconnected\n");
        }
        let n = sessions.iter().filter(|s| s.watching()).count();
        if n != viewers {
            viewers = n;
            report_viewers(n);
        }
        if let Some(t) = test.as_mut() {
            if !t(&screen) {
                return true;
            }
        }
        if now_ms() > until_ms {
            return false;
        }
        nap(if sessions.is_empty() { 20 } else { 2 });
    }
}

/// Self-test boot: both servers on test ports, each driven by this
/// program's own client to its first picture and an input event.
fn selftest(user: &str, password: &str) -> u64 {
    let t0 = now_ms();
    if !des::self_test() {
        sys::print("[remote] DES test vector FAILED\n");
        return 1;
    }
    // a throwaway VNC password for the test (the user's own one is restored)
    let saved = secret("remote/vnc");
    set_secret("remote/vnc", "uji-vnc1");
    let ip = local_ip();
    let mut vc = vnc::Client::new(ip, 15900, "uji-vnc1");
    let mut rc = rdp::Client::new(ip, 13389, user, password);
    let mut step = |s: &Screen| -> bool {
        let _ = s;
        vc.step();
        rc.step();
        !(vc.done() && rc.done())
    };
    let finished = serve(Some(15900), Some(13389), t0 + 60_000, Some(&mut step));
    match saved {
        Some(p) => {
            set_secret("remote/vnc", &p);
        }
        None => {
            let mut n = Vec::from(&b"remote/vnc"[..]);
            n.push(0);
            sys::syscall(SECRET_OP, 2, n.as_ptr() as u64, 0);
        }
    }
    let ok = finished && vc.ok() && rc.ok();
    if ok {
        sys::print(&alloc::format!(
            "MILESTONE: REMOTE DESKTOP OK (VNC: {}; RDP: {}; {} ms)\n",
            vc.summary(),
            rc.summary(),
            now_ms() - t0
        ));
        0
    } else {
        sys::print(&alloc::format!("[remote] self-test FAILED: VNC {} / RDP {}\n", vc.summary(), rc.summary()));
        1
    }
}
