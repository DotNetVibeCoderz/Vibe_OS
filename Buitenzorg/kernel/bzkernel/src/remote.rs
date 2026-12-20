//! The kernel side of remote desktop (VNC, RDP): `SCREEN_OP`.
//!
//! The servers themselves run in ring 3 (`CLRHOST.ELF --remote`, which has
//! TLS); the kernel only hands them the composed desktop and takes their
//! input into the same queues a local keyboard and mouse use. A copy of each
//! presented frame is kept only while a server asked for one in the last few
//! seconds, so a desktop nobody watches pays nothing.

use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, Ordering::Relaxed};
use spin::Mutex;

struct Frame {
    px: Vec<u32>,
    w: usize,
    h: usize,
}

static FRAME: Mutex<Option<Frame>> = Mutex::new(None);
/// Frames copied so far (the `frame << 32` part of CAPTURE / INFO).
static SEQ: AtomicU64 = AtomicU64::new(0);
/// When a server last asked for the screen (ms since boot); copies stop 5 s later.
static WANTED_MS: AtomicU64 = AtomicU64::new(0);
/// Connected viewers (reported by the server, shown in the tray).
static VIEWERS: AtomicU64 = AtomicU64::new(0);
/// Pointer buttons last reported by a viewer.
static BUTTONS: AtomicU64 = AtomicU64::new(0);

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// Called by the compositor with every full frame it presents.
pub fn offer_frame(back: &[u32], w: usize, h: usize) {
    let wanted = WANTED_MS.load(Relaxed);
    if wanted == 0 || now_ms() > wanted + 5000 || back.len() < w * h {
        return;
    }
    let Some(mut g) = FRAME.try_lock() else { return };
    let f = g.get_or_insert_with(|| Frame { px: Vec::new(), w: 0, h: 0 });
    if f.px.len() != w * h {
        f.px.clear();
        f.px.resize(w * h, 0);
    }
    f.px.copy_from_slice(&back[..w * h]);
    f.w = w;
    f.h = h;
    SEQ.fetch_add(1, Relaxed);
}

/// Connected viewers (tray indicator, `layanan`).
pub fn viewers() -> u64 {
    VIEWERS.load(Relaxed)
}

/// `width | height << 16 | frame << 32`.
fn info() -> u64 {
    let (w, h) = crate::framebuffer::dimensions().unwrap_or((0, 0));
    (w as u64 & 0xFFFF) | (h as u64 & 0xFFFF) << 16 | (SEQ.load(Relaxed) & 0xFFFF_FFFF) << 32
}

/// Copy the desktop into `out` (at most `cap` pixels): `Err` when it does not fit.
pub fn capture(out: *mut u32, cap: usize) -> Result<u64, ()> {
    let first = WANTED_MS.swap(now_ms().max(1), Relaxed) == 0;
    let mut g = FRAME.lock();
    if g.is_none() || first {
        drop(g);
        // nothing presented yet since a server asked: compose one now
        let (px, w, h) = crate::wm::snapshot().ok_or(())?;
        let mut f = FRAME.lock();
        *f = Some(Frame { px, w, h });
        SEQ.fetch_add(1, Relaxed);
        g = f;
    }
    let f = g.as_ref().ok_or(())?;
    if f.w * f.h > cap {
        return Err(());
    }
    for (i, p) in f.px.iter().enumerate() {
        unsafe { out.add(i).write_volatile(*p) };
    }
    Ok((f.w as u64 & 0xFFFF) | (f.h as u64 & 0xFFFF) << 16 | (SEQ.load(Relaxed) & 0xFFFF_FFFF) << 32)
}

/// A key from a viewer: set-1 make code (`| 0x100` after E0).
pub fn key(code: u64, pressed: bool) {
    let mut bytes = [0u8; 2];
    let mut n = 0;
    if code & 0x100 != 0 {
        bytes[0] = 0xE0;
        n = 1;
    }
    bytes[n] = (code & 0x7F) as u8 | if pressed { 0 } else { 0x80 };
    for &b in &bytes[..=n] {
        crate::keyboard::feed_scancode(b);
    }
}

/// The pointer from a viewer, in screen pixels.
pub fn pointer(x: u64, y: u64, buttons: u8, wheel: i8) {
    let (w, h) = crate::framebuffer::dimensions().unwrap_or((1, 1));
    crate::mouse::inject_absolute(x as i64, y as i64, (w.max(2) - 1) as i64, (h.max(2) - 1) as i64, buttons);
    if wheel != 0 {
        crate::mouse::inject_wheel(wheel as i64);
    }
    BUTTONS.store(buttons as u64, Relaxed);
}

/// SCREEN_OP (the permission gate already asked for `system`).
pub fn syscall(op: u64, a1: u64, a2: u64, user_ok: impl Fn(u64, u64) -> bool) -> u64 {
    use bz_abi::screen_op as o;
    use bz_abi::syserr;
    match op {
        o::INFO => info(),
        o::CAPTURE => {
            let cap = a2 as usize;
            if cap == 0 || cap > 16 * 1024 * 1024 || !user_ok(a1, a2 * 4) {
                return syserr::INVAL;
            }
            capture(a1 as *mut u32, cap).unwrap_or(syserr::INVAL)
        }
        o::KEY => {
            key(a1 & 0x1FF, a2 != 0);
            0
        }
        o::POINTER => {
            pointer(a1 & 0xFFFF, (a1 >> 16) & 0xFFFF, (a2 & 7) as u8, ((a2 >> 8) & 0xFF) as u8 as i8);
            0
        }
        o::TEXT => match char::from_u32(a1 as u32) {
            Some(c) => {
                crate::keyboard::push_typed(c);
                0
            }
            None => syserr::INVAL,
        },
        o::VIEWERS => {
            let before = VIEWERS.swap(a1, Relaxed);
            if a1 > before {
                crate::notify::post("remote", "Remote desktop", "Seseorang tersambung ke layar ini.");
            }
            0
        }
        _ => syserr::INVAL,
    }
}

// ---------------------------------------------------------------------------
// The service: which servers run, on which ports, and the process serving them.

const CONFIG: &str = "/disk/REMOTE.CFG";
/// The VNC password lives in the secret vault under this name (VNC
/// authentication uses at most 8 characters of it).
pub const VNC_SECRET: &str = "remote/vnc";

#[derive(Clone, Copy, PartialEq)]
pub struct Config {
    pub vnc: bool,
    pub rdp: bool,
    pub vnc_port: u16,
    pub rdp_port: u16,
}

impl Config {
    const DEFAULT: Config = Config { vnc: false, rdp: false, vnc_port: 5900, rdp_port: 3389 };
}

/// The `remote` process (0 = none).
static PID: AtomicU64 = AtomicU64::new(0);

pub fn config() -> Config {
    let mut c = Config::DEFAULT;
    let Ok(b) = crate::vfs::read(CONFIG) else { return c };
    for line in core::str::from_utf8(&b).unwrap_or("").lines() {
        let Some((k, v)) = line.trim().split_once('=') else { continue };
        let (k, v) = (k.trim(), v.trim());
        match k {
            "vnc" => c.vnc = v == "on",
            "rdp" => c.rdp = v == "on",
            "vncport" => c.vnc_port = v.parse().unwrap_or(5900),
            "rdpport" => c.rdp_port = v.parse().unwrap_or(3389),
            _ => {}
        }
    }
    c
}

fn save(c: Config) {
    let text = alloc::format!(
        "vnc={}\r\nrdp={}\r\nvncport={}\r\nrdpport={}\r\n",
        if c.vnc { "on" } else { "off" },
        if c.rdp { "on" } else { "off" },
        c.vnc_port,
        c.rdp_port
    );
    let _ = crate::vfs::write(CONFIG, text.as_bytes());
}

/// The server process is alive.
pub fn running() -> bool {
    let pid = PID.load(Relaxed);
    pid != 0 && crate::process::is_alive(pid)
}

/// (Re)start the server process for `c` (or stop it when nothing is on).
fn apply(c: Config) -> Result<(), &'static str> {
    let pid = PID.swap(0, Relaxed);
    if pid != 0 && crate::process::is_alive(pid) {
        crate::app::kill(pid);
    }
    VIEWERS.store(0, Relaxed);
    if !c.vnc && !c.rdp {
        WANTED_MS.store(0, Relaxed);
        *FRAME.lock() = None;
        return Ok(());
    }
    let mut line = alloc::string::String::from("--remote");
    if c.vnc {
        line.push_str(&alloc::format!(" vnc={}", c.vnc_port));
    }
    if c.rdp {
        line.push_str(&alloc::format!(" rdp={}", c.rdp_port));
    }
    let pid = crate::clr::spawn_host("remote", &line)?;
    PID.store(pid, Relaxed);
    crate::println!("[remote] server started (pid {}):{}{}", pid, if c.vnc { " VNC" } else { "" }, if c.rdp { " RDP" } else { "" });
    Ok(())
}

/// Start what was on at the last session (from the desktop loop, a few
/// seconds after the first frame: never on the way to it).
pub fn autostart() {
    let c = config();
    if (c.vnc || c.rdp) && !running() {
        if let Err(e) = apply(c) {
            crate::println!("[remote] not started: {}", e);
        }
    }
}

/// Switch VNC or RDP on or off (and remember it).
pub fn switch(which: &str, on: bool) -> Result<(), alloc::string::String> {
    let mut c = config();
    match which {
        "vnc" => {
            if on && crate::vault::get(VNC_SECRET).map_or(true, |p| p.is_empty()) {
                return Err(alloc::string::String::from("VNC belum berkata sandi: `vnc password SANDI` dulu (atau Pengaturan > Layanan)"));
            }
            c.vnc = on
        }
        "rdp" => c.rdp = on,
        _ => return Err(alloc::format!("bukan layanan remote: {}", which)),
    }
    save(c);
    apply(c).map_err(alloc::string::String::from)
}

/// (vnc on, rdp on, process alive, viewers).
pub fn status() -> (Config, bool, u64) {
    (config(), running(), viewers())
}

/// Shell `vnc` / `rdp` / `remote`.
pub fn command(cmd: &str, args: &[&str]) -> alloc::vec::Vec<alloc::string::String> {
    use alloc::string::String;
    let (c, alive, n) = status();
    let line = |c: &Config| {
        alloc::vec![
            alloc::format!("VNC  {:<3} port {}{}", if c.vnc { "on" } else { "off" }, c.vnc_port, if crate::vault::get(VNC_SECRET).is_some() { ", sandi tersimpan" } else { ", belum ada sandi" }),
            alloc::format!("RDP  {:<3} port {} (TLS, login akun Buitenzorg)", if c.rdp { "on" } else { "off" }, c.rdp_port),
            alloc::format!("server {}; {} penonton tersambung", if alive { "berjalan" } else { "berhenti" }, n),
        ]
    };
    let which = if cmd == "remote" { args.first().copied().unwrap_or("status") } else { cmd };
    let rest: &[&str] = if cmd == "remote" && !args.is_empty() { &args[1..] } else { args };
    match (which, rest) {
        ("--raw", _) => alloc::vec![
            alloc::format!("@remote\tvnc\t{}\t{}\t{}", if c.vnc { "on" } else { "off" }, c.vnc_port, crate::vault::get(VNC_SECRET).is_some() as u8),
            alloc::format!("@remote\trdp\t{}\t{}\t1", if c.rdp { "on" } else { "off" }, c.rdp_port),
            alloc::format!("@remote\tserver\t{}\t{}\t0", if alive { "on" } else { "off" }, n),
        ],
        ("status", _) | ("vnc" | "rdp", []) | ("vnc" | "rdp", ["status"]) => line(&c),
        ("vnc" | "rdp", [v]) if matches!(*v, "on" | "off" | "nyala" | "mati") => match switch(which, matches!(*v, "on" | "nyala")) {
            Ok(()) => line(&config()),
            Err(e) => alloc::vec![alloc::format!("{}: {}", which, e)],
        },
        ("vnc", ["password" | "sandi", pw]) => {
            if pw.len() < 4 {
                return alloc::vec![String::from("vnc: sandi minimal 4 karakter (VNC memakai 8 karakter pertama)")];
            }
            match crate::vault::set(VNC_SECRET, pw) {
                Ok(()) => alloc::vec![String::from("vnc: sandi disimpan di brankas")],
                Err(e) => alloc::vec![alloc::format!("vnc: {}", e)],
            }
        }
        ("vnc" | "rdp", ["port", p]) => match p.parse::<u16>() {
            Ok(port) if port > 0 => {
                let mut c = config();
                if which == "vnc" { c.vnc_port = port } else { c.rdp_port = port }
                save(c);
                if running() {
                    let _ = apply(c);
                }
                line(&c)
            }
            _ => alloc::vec![alloc::format!("{}: port tidak sah: {}", which, p)],
        },
        _ => alloc::vec![String::from("pakai: vnc [on|off|password SANDI|port N]  rdp [on|off|port N]  remote [status]")],
    }
}

/// Self-test boot: the kernel side (a capture matches the screen, a pointer
/// from a viewer moves the pointer), then clrhost's servers against its own
/// VNC and RDP clients (`CLRHOST.ELF --remote selftest`, which prints
/// `MILESTONE: REMOTE DESKTOP OK`).
pub fn self_test() {
    let Some((w, h)) = crate::framebuffer::dimensions() else {
        crate::println!("[remote] no screen: test skipped");
        return;
    };
    // the self-test boot has not reached the desktop yet: give the pointer its screen
    crate::mouse::set_bounds(w, h);
    let mut buf = alloc::vec![0u32; w * h];
    // the handler itself (its own buffer is trusted kernel memory here)
    let r = syscall(bz_abi::screen_op::CAPTURE, buf.as_mut_ptr() as u64, buf.len() as u64, |_, _| true);
    let small = syscall(bz_abi::screen_op::CAPTURE, buf.as_mut_ptr() as u64, 16, |_, _| true);
    let lit = buf.iter().filter(|&&p| p != 0).count();
    let before = crate::mouse::state();
    pointer(w as u64 / 3, h as u64 / 3, 0, 0);
    let after = crate::mouse::state();
    pointer(before.0.max(0) as u64, before.1.max(0) as u64, 0, 0);
    let ok = r & 0xFFFF == w as u64 && (r >> 16) & 0xFFFF == h as u64 && small == bz_abi::syserr::INVAL && lit > w * h / 4 && (after.0 - (w as i64 / 3)).abs() <= 1 && (after.1 - (h as i64 / 3)).abs() <= 1;
    WANTED_MS.store(0, Relaxed);
    *FRAME.lock() = None;
    if !ok {
        let snap = crate::wm::snapshot().map(|(_, sw, sh)| (sw, sh));
        crate::println!("[remote] kernel side FAILED: capture {:#x}, small {:#x}, lit {}, pointer {:?}, screen {}x{}, compositor {:?}", r, small, lit, (after.0, after.1), w, h, snap);
        return;
    }
    crate::println!("[remote] kernel side ok: {}x{} captured ({} lit pixels), pointer moved by a viewer", w, h, lit);
    if crate::vfs::stat(crate::clr::HOST).is_err() {
        crate::println!("[remote] {} not on this image: protocol test skipped", crate::clr::HOST);
        return;
    }
    // an in-memory account for the RDP login, gone again afterwards
    let pw: alloc::string::String = crate::rng::bytes::<6>().iter().map(|b| alloc::format!("{:02x}", b)).collect();
    crate::users::test_account("ujirdp", &pw, true);
    let run = crate::app::spawn_with_args(crate::clr::HOST, &alloc::format!("--remote selftest ujirdp {}", pw));
    match run {
        Ok(pid) => {
            let code = crate::app::wait(pid);
            crate::users::test_account("ujirdp", "", false);
            if code != 0 {
                crate::println!("[remote] protocol self-test FAILED (exit {})", code);
            }
        }
        Err(e) => {
            crate::users::test_account("ujirdp", "", false);
            crate::println!("[remote] protocol self-test could not start: {}", e)
        }
    }
}
