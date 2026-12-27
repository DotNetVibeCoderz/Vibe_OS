//! The desktop's Terminal window: tabs, each a terminal (`tty.rs`) with a
//! shell session (`session.rs`), and the bar above them.
//!
//! **Bar**: a click shows a tab, its x (or the middle button) closes it, `+`
//! opens one, the half-filled disc goes on to the next colour scheme.
//!
//! **Keys**: Ctrl+Shift+T a new tab, Ctrl+Shift+W closes, Ctrl+Tab and
//! Ctrl+Shift+Tab go through them; at the prompt also Ctrl+T, Ctrl+N and
//! Ctrl+P. Everything else is the terminal's: Ctrl+Shift+C / V copy and
//! paste, Shift+PageUp scrolls, Ctrl and + - 0 change the size of the letters.
//! `tab [new|N|close]` does the same from the command line.

use alloc::string::String;
use alloc::sync::Arc;
use alloc::vec::Vec;
use alloc::{format, vec};
use core::sync::atomic::{AtomicBool, Ordering};
use spin::Mutex;

use crate::gfx::{self, Canvas, TextStyle};
use crate::termdraw::{luma, Pointer};
use crate::termstyle;
use crate::tty::Tty;
use crate::vt::{CTRL, SHIFT};
use crate::{session, wm};

const MAX_TABS: usize = 8;
const BAR: i32 = 30;

#[derive(Clone, Copy, PartialEq, Eq)]
enum Spot {
    Tab(usize),
    Close(usize),
    New,
    Scheme,
}

struct Front {
    window: u32,
    tabs: Vec<Arc<Tty>>,
    cur: usize,
    /// Client area.
    size: (i32, i32),
    /// What the window shows: terminal, its generation, the bar.
    drawn: (u32, u64),
    bar: u64,
    hover: Option<Spot>,
    /// The pointer has the shape for text (it is over the terminal, not the bar).
    over_text: bool,
    /// Whether a press went into the terminal (its release belongs there too).
    inside: bool,
    /// A finger scrolls: where it was, and the part of a row left over.
    finger: Option<i32>,
    /// Two fingers on a touch pad: pixels left over, distance at the last step.
    scroll: i32,
    pinched: i32,
}

static FRONT: Mutex<Option<Front>> = Mutex::new(None);
static CHANGED: AtomicBool = AtomicBool::new(false);
static ACTIVE: AtomicBool = AtomicBool::new(false);
static REQUEST: Mutex<Option<Request>> = Mutex::new(None);

/// `tab` commands act after the line they are in.
#[derive(Clone, Copy)]
enum Request {
    New,
    Close(u32),
    Go(usize),
}

impl Front {
    fn body(&self) -> (usize, usize) {
        (self.size.0.max(40) as usize, (self.size.1 - BAR).max(20) as usize)
    }
    fn open(&mut self) {
        if self.tabs.len() >= MAX_TABS {
            return;
        }
        let (w, h) = self.body();
        let t = Tty::new(0, w, h, 0);
        session::start(&t);
        self.tabs.push(t);
        self.show(self.tabs.len() - 1);
    }
    fn show(&mut self, i: usize) {
        if let Some(old) = self.tabs.get(self.cur) {
            old.unshown();
            old.focus(false);
        }
        self.cur = i.min(self.tabs.len().saturating_sub(1));
        self.drawn = (0, 0);
        let (w, h) = self.body();
        if let Some(t) = self.tabs.get(self.cur) {
            t.resize(w, h);
        }
    }
    fn close(&mut self, i: usize) {
        if i >= self.tabs.len() {
            return;
        }
        let t = self.tabs.remove(i);
        t.close();
        let to = if i < self.cur { self.cur - 1 } else { self.cur };
        self.cur = usize::MAX;
        self.show(to);
    }
    fn tab_width(&self) -> i32 {
        ((self.size.0 - 84) / self.tabs.len().max(1) as i32).clamp(40, 200)
    }
    fn spot(&self, x: i32, y: i32) -> Option<Spot> {
        if !(0..BAR).contains(&y) {
            return None;
        }
        if x >= self.size.0 - 34 {
            return Some(Spot::Scheme);
        }
        let w = self.tab_width();
        let i = (x - 6) / w;
        if x >= 6 && (i as usize) < self.tabs.len() {
            let i = i as usize;
            let in_tab = (x - 6) % w;
            return Some(if in_tab >= w - 26 && w >= 70 { Spot::Close(i) } else { Spot::Tab(i) });
        }
        let end = 6 + w * self.tabs.len() as i32;
        (x >= end && x < end + 32).then_some(Spot::New)
    }

    /// Draw the bar when something in it changed.
    fn draw_bar(&mut self) -> bool {
        let look = termstyle::look();
        let s = &look.scheme;
        let mut key = gfx::mix(termstyle::generation(), self.size.0 as u64);
        key = gfx::mix(gfx::mix(key, self.cur as u64), crate::font::generation());
        key = gfx::mix(key, s.back as u64 | (s.front as u64) << 32);
        key = gfx::mix(key, match self.hover {
            None => 0,
            Some(Spot::Tab(i)) => 16 + i as u64,
            Some(Spot::Close(i)) => 32 + i as u64,
            Some(Spot::New) => 1,
            Some(Spot::Scheme) => 2,
        });
        let titles: Vec<(String, bool)> = self.tabs.iter().map(|t| (t.title(), t.is_busy())).collect();
        for (t, busy) in &titles {
            key = gfx::mix_bytes(gfx::mix(key, *busy as u64), t.as_bytes());
        }
        if core::mem::replace(&mut self.bar, key) == key {
            return false;
        }
        let w = self.size.0.max(1);
        let mut px = vec![0u32; (w * BAR) as usize];
        let mut c = Canvas::new(&mut px, w as usize, BAR as usize);
        let dark = luma(s.back) < 128;
        let mix = |a: u32, b: u32, t: u32| {
            let one = |sh: u32| (((a >> sh & 255) * (256 - t) + (b >> sh & 255) * t) >> 8) << sh;
            one(16) | one(8) | one(0)
        };
        let bar = if dark { mix(s.back, 0, 90) } else { mix(s.back, 0, 24) };
        let quiet = mix(s.back, s.front, 150);
        c.fill_rect(0, 0, w, BAR, bar);
        let tw = self.tab_width();
        for (i, (title, busy)) in titles.iter().enumerate() {
            let x = 6 + tw * i as i32;
            let (here, over) = (i == self.cur, matches!(self.hover, Some(Spot::Tab(k) | Spot::Close(k)) if k == i));
            if here {
                // the tab in front is one piece with the terminal below
                wm::fill_rounded(&mut c, x, 5, tw - 2, BAR + 6, 7, s.back);
            } else if over {
                wm::fill_rounded(&mut c, x, 5, tw - 2, BAR - 9, 6, mix(bar, s.front, 26));
            }
            let mut tx = x + 11;
            if *busy {
                c.ellipse(tx - 1, 14, 7, 7, s.colors[2], true);
                tx += 13;
            }
            let closing = tw >= 70 && (here || over);
            let room = x + tw - if closing { 28 } else { 10 } - tx;
            let shown = gfx::ellipsize(title, TextStyle::Body, room);
            c.draw_text_styled(tx, 10, &shown, if here { s.front } else { quiet }, x + tw - 8, TextStyle::Body);
            if closing {
                let (cx, cy) = (x + tw - 16, 18);
                let hot = self.hover == Some(Spot::Close(i));
                if hot {
                    wm::fill_rounded(&mut c, cx - 8, cy - 8, 17, 17, 4, mix(s.back, s.front, 50));
                }
                let col = if hot { s.front } else { quiet };
                c.draw_line(cx - 3, cy - 3, cx + 3, cy + 3, col);
                c.draw_line(cx + 3, cy - 3, cx - 3, cy + 3, col);
            }
        }
        if self.tabs.len() < MAX_TABS {
            let x = 6 + tw * titles.len() as i32 + 4;
            if self.hover == Some(Spot::New) {
                wm::fill_rounded(&mut c, x, 6, 24, 20, 5, mix(bar, s.front, 40));
            }
            c.fill_rect(x + 7, 16, 11, 1, quiet);
            c.fill_rect(x + 12, 11, 1, 11, quiet);
        }
        // a disc, half filled: the colour scheme
        let x = w - 28;
        if self.hover == Some(Spot::Scheme) {
            wm::fill_rounded(&mut c, x - 3, 5, 24, 22, 5, mix(bar, s.front, 40));
        }
        for y in 0..13i32 {
            let d = y - 6;
            let half = (0..=6).rev().find(|h| h * h <= 42 - d * d).unwrap_or(0);
            c.fill_rect(x + 9 - half, 9 + y, half, 1, s.cursor);
        }
        c.ellipse(x + 2, 9, 13, 13, quiet, false);
        wm::draw_pixels(self.window, 0, 0, w as usize, BAR as usize, &px, false);
        true
    }

    /// Draw what changed. True when something did.
    fn draw(&mut self) -> bool {
        let Some(t) = self.tabs.get(self.cur).cloned() else { return false };
        let mut any = false;
        if wm::is_focused(self.window) {
            t.focus(true);
            t.blink();
        } else {
            t.focus(false);
        }
        // the look may have changed without the terminal noticing yet
        let now = (t.id, t.generation() ^ termstyle::generation() << 32 ^ crate::font::generation() << 48);
        if self.drawn != now {
            let window = self.window;
            t.paint(&mut |px, w, h, clear| {
                wm::draw_pixels(window, 0, BAR, w, h, px, clear);
            });
            self.drawn = (t.id, t.generation() ^ termstyle::generation() << 32 ^ crate::font::generation() << 48);
            any = true;
        }
        any | self.draw_bar()
    }

    /// One event of the window.
    fn event(&mut self, ev: u64, after: &mut Vec<After>) {
        use bz_abi::pointer_event as e;
        let kind = ev >> 56;
        let (x, y) = (ev as u16 as i16 as i32, (ev >> 16) as u16 as i16 as i32);
        let buttons = ev >> 32 & 0xFF;
        let mods = crate::keyboard::mods();
        let Some(t) = self.tabs.get(self.cur).cloned() else { return };
        let ty = y - BAR;
        match kind {
            e::RESIZE => {
                self.size = (x, y);
                let (w, h) = self.body();
                t.resize(w, h);
                self.bar = 0;
            }
            e::MOVE | e::LEAVE => {
                self.hover = if kind == e::LEAVE || self.inside { None } else { self.spot(x, y) };
                let text = kind == e::MOVE && (self.inside || ty >= 0);
                if text != self.over_text {
                    self.over_text = text;
                    let shape = if text { bz_abi::cursor::TEXT } else { bz_abi::cursor::ARROW };
                    wm::win_ctl(bz_abi::win_ctl::CURSOR | (self.window as u64) << 8, shape);
                }
                if let Some(from) = self.finger {
                    let rows = (ty - from) / 18;
                    if rows != 0 {
                        self.finger = Some(from + rows * 18);
                        after.push(After::Rows(rows, x, ty));
                    }
                } else if self.inside || ty >= 0 {
                    after.push(After::Pointer(Pointer::Move, 0, x, ty));
                }
            }
            e::DOWN | e::BUTTON_DOWN => {
                let button = if kind == e::DOWN { 0 } else if buttons & e::BUTTON_MIDDLE != 0 { 1 } else { 2 };
                if ty >= 0 {
                    // a finger scrolls; without moving it is a click (UP)
                    if buttons & e::FROM_TOUCH != 0 && button == 0 {
                        self.finger = Some(ty);
                    } else {
                        self.inside = true;
                        after.push(After::Pointer(Pointer::Down, button, x, ty));
                    }
                    return;
                }
                match (self.spot(x, y), button) {
                    (Some(Spot::Close(i)), 0) | (Some(Spot::Tab(i) | Spot::Close(i)), 1) => after.push(After::Close(i)),
                    (Some(Spot::Tab(i)), 0) => self.show(i),
                    (Some(Spot::New), 0) => self.open(),
                    (Some(Spot::Scheme), _) => after.push(After::Scheme(if button == 2 || mods & SHIFT != 0 { -1 } else { 1 })),
                    _ => {}
                }
            }
            e::UP | e::BUTTON_UP => {
                self.finger = None;
                if core::mem::take(&mut self.inside) {
                    let button = if kind == e::UP { 0 } else if buttons & e::BUTTON_MIDDLE != 0 { 1 } else { 2 };
                    after.push(After::Pointer(Pointer::Up, button, x, ty));
                }
            }
            e::WHEEL => {
                let n = (ev >> 40) as u16 as i16 as i32;
                after.push(After::Wheel(n, x, ty));
            }
            e::SCROLL => {
                self.scroll += ((ev >> 44 & 0xFFF) as i32) << 20 >> 20;
                let rows = self.scroll / 18;
                self.scroll -= rows * 18;
                if rows != 0 {
                    after.push(After::Rows(rows, x, ty));
                }
            }
            e::GESTURE if ev >> 32 & 15 == bz_abi::gesture::PINCH => {
                // a step of the font size for every eighth
                let now = (ev >> 40) as u16 as i32;
                if ev >> 36 & 3 == bz_abi::gesture::BEGIN {
                    self.pinched = 1000;
                }
                let step = if now * 8 > self.pinched * 9 { 1 } else if now * 9 < self.pinched * 8 { -1 } else { 0 };
                if step != 0 {
                    self.pinched = now;
                    after.push(After::Zoom(step));
                }
            }
            _ => {}
        }
    }
}

/// What an event asks for that is done without the window's lock: a program
/// may be ended, a scheme written to the disk.
enum After {
    Pointer(Pointer, u8, i32, i32),
    Wheel(i32, i32, i32),
    /// Rows, not notches (a finger, two fingers on a touch pad).
    Rows(i32, i32, i32),
    Zoom(i32),
    Close(usize),
    Scheme(isize),
}

/// The Terminal window, made when there is none; its first tab starts.
pub fn open_window() -> u32 {
    if let Some(f) = FRONT.lock().as_ref() {
        return f.window;
    }
    let id = wm::create_canvas_window("Terminal", 90, 90, 720, 460);
    if id == 0 {
        return 0;
    }
    let size = wm::client_size(id).unwrap_or((716, 432));
    let mut f = Front { window: id, tabs: Vec::new(), cur: 0, size, drawn: (0, 0), bar: 0, hover: None, over_text: false, inside: false, finger: None, scroll: 0, pinched: 1000 };
    f.open();
    *FRONT.lock() = Some(f);
    ACTIVE.store(true, Ordering::Relaxed);
    id
}

/// Begin the interactive session: one fresh tab, the history and the look
/// read from the disk (which was not there yet when the window was made).
pub fn start_session() {
    termstyle::load();
    session::load_history();
    let mut old = Vec::new();
    if let Some(f) = FRONT.lock().as_mut() {
        old = core::mem::take(&mut f.tabs);
        f.cur = 0;
        f.open();
    }
    for t in old {
        t.close();
    }
}

fn current() -> Option<Arc<Tty>> {
    FRONT.lock().as_ref().and_then(|f| f.tabs.get(f.cur).cloned())
}

/// A key for the Terminal (no program has the keyboard).
pub fn key(c: char, mods: u8) {
    let Some(t) = current() else { return };
    let (ctrl, shift) = (mods & CTRL != 0, mods & SHIFT != 0);
    let at_prompt = !t.is_busy();
    let act = |f: &mut dyn FnMut(&mut Front)| {
        if let Some(front) = FRONT.lock().as_mut() {
            f(front);
        }
    };
    match c {
        '\u{14}' if shift || at_prompt => act(&mut |f| f.open()),
        '\t' if ctrl => act(&mut |f| {
            let n = f.tabs.len();
            f.show(if shift { (f.cur + n - 1) % n } else { (f.cur + 1) % n });
        }),
        '\u{e}' | '\u{10}' if at_prompt && FRONT.lock().as_ref().is_some_and(|f| f.tabs.len() > 1) => act(&mut |f| {
            let n = f.tabs.len();
            f.show(if c == '\u{e}' { (f.cur + 1) % n } else { (f.cur + n - 1) % n });
        }),
        '\u{17}' if shift => {
            let cur = FRONT.lock().as_ref().map_or(0, |f| f.cur);
            close_tab(cur);
        }
        _ => t.key(c, mods),
    }
}

/// Close tab `i`; with the last one the window goes too.
fn close_tab(i: usize) {
    let window = {
        let mut g = FRONT.lock();
        let Some(f) = g.as_mut() else { return };
        if f.tabs.len() > 1 {
            f.close(i);
            return;
        }
        f.window
    };
    wm::close(window);
    gone();
}

/// The window was closed: end its sessions.
fn gone() {
    let Some(f) = FRONT.lock().take() else { return };
    for t in f.tabs {
        t.close();
    }
}

/// A program in the front tab has written something a moment ago: somebody may
/// be watching it, so no screensaver yet.
pub fn is_watched() -> bool {
    let Some(window) = FRONT.lock().as_ref().map(|f| f.window) else { return false };
    wm::is_focused(window) && current().is_some_and(|t| t.is_writing())
}

/// Desktop loop: the window's events, tabs whose shell ended, and drawing.
/// True = the window changed: the desktop must be drawn (this is not input).
pub fn poll() -> bool {
    let Some(window) = FRONT.lock().as_ref().map(|f| f.window) else { return false };
    let mut after = Vec::new();
    loop {
        match wm::take_event(window, 0) {
            None => {
                gone();
                return true;
            }
            Some(0) => break,
            Some(ev) => {
                if let Some(f) = FRONT.lock().as_mut() {
                    f.event(ev, &mut after);
                }
            }
        }
    }
    let mods = crate::keyboard::mods();
    for a in after {
        match a {
            After::Pointer(what, button, x, y) => {
                let Some(t) = current() else { continue };
                if t.pointer(what, button, x, y, mods) & bz_abi::tty_op::asked::OPEN != 0 {
                    let _ = crate::app::spawn_with_args("peramban", &crate::clr::quote(&t.link()));
                }
            }
            After::Wheel(n, x, y) => {
                if let Some(t) = current() {
                    t.wheel(n, x, y, mods);
                }
            }
            After::Rows(n, x, y) => {
                if let Some(t) = current() {
                    t.scroll_rows(n, x, y);
                }
            }
            After::Zoom(step) => {
                if let Some(t) = current() {
                    t.zoom(step);
                }
            }
            After::Close(i) => close_tab(i),
            After::Scheme(step) => {
                let name = termstyle::next(step);
                wm::show_osd(&format!("Skema warna: {}", name), -1);
            }
        }
    }
    let ended = FRONT.lock().as_ref().and_then(|f| f.tabs.iter().position(|t| t.has_ended()));
    if let Some(i) = ended {
        close_tab(i);
    }
    if let Some(r) = REQUEST.lock().take() {
        match r {
            Request::New => {
                if let Some(f) = FRONT.lock().as_mut() {
                    f.open();
                }
            }
            Request::Close(id) => {
                let i = FRONT.lock().as_ref().and_then(|f| f.tabs.iter().position(|t| t.id == id));
                if let Some(i) = i {
                    close_tab(i);
                }
            }
            Request::Go(n) => {
                if let Some(f) = FRONT.lock().as_mut().filter(|f| n < f.tabs.len()) {
                    f.show(n);
                }
            }
        }
    }
    let changed = CHANGED.swap(false, Ordering::Relaxed);
    FRONT.lock().as_mut().is_some_and(|f| f.draw()) | changed
}

/// A command changed something the desktop shows (theme, workspace).
pub fn changed() {
    CHANGED.store(true, Ordering::Relaxed);
}

/// `tab`, `tab new`, `tab N`, `tab close`.
pub fn tab_cmd(arg: Option<&str>) -> Vec<String> {
    let mine = session::tty().map(|t| t.id);
    let guard = FRONT.lock();
    let Some(f) = guard.as_ref().filter(|f| f.tabs.iter().any(|t| Some(t.id) == mine)) else {
        return vec![String::from("tab: hanya di jendela Terminal (Konsol: Ctrl+Shift+T)")];
    };
    let req = match arg {
        None => {
            return f
                .tabs
                .iter()
                .enumerate()
                .map(|(i, t)| format!("{} tab {}  {}", if i == f.cur { "*" } else { " " }, i + 1, t.title()))
                .collect();
        }
        Some("new" | "baru") if f.tabs.len() >= MAX_TABS => return vec![format!("tab: paling banyak {} tab", MAX_TABS)],
        Some("new" | "baru") => Request::New,
        Some("close" | "tutup") => Request::Close(mine.unwrap_or(0)),
        Some(n) => match n.parse::<usize>() {
            Ok(n) if n >= 1 && n <= f.tabs.len() => Request::Go(n - 1),
            _ => return vec![String::from("tab [new | close | N]")],
        },
    };
    *REQUEST.lock() = Some(req);
    Vec::new()
}

/// True if there is a Terminal (keystrokes should be queued for it). Asked by
/// the keyboard's interrupt, so no lock.
pub fn is_active() -> bool {
    ACTIVE.load(Ordering::Relaxed)
}

// --- the boot demos and the self-test ------------------------------------------------

/// Let the sessions work until `done()`, at most `ms`.
fn wait_until(ms: u64, done: impl Fn() -> bool) -> bool {
    let t0 = crate::arch::cpu::nanos();
    while crate::arch::cpu::nanos() - t0 < ms * 1_000_000 {
        poll();
        if done() {
            return true;
        }
        crate::task::yield_now();
    }
    false
}

/// Type a command into the Terminal and wait until it is done.
pub fn type_command(line: &str) -> bool {
    let idle = || current().is_some_and(|t| t.is_idle());
    if !wait_until(10_000, idle) {
        return false;
    }
    let Some(t) = current() else { return false };
    for c in line.chars() {
        t.key(c, 0);
    }
    t.key('\n', 0);
    wait_until(120_000, idle)
}

/// Self-test boot, through the keys and clicks of a user: tabs with their
/// own variables; programs in front and in the background, their exit codes,
/// `&&`, pipes and `$(...)`; Ctrl+C; another size lays the text out again.
/// `program` prints `expect`.
pub fn self_test(program: &str, expect: &str) -> bool {
    if !is_active() {
        return false;
    }
    let failed = core::cell::Cell::new(0u32);
    let tabs = || FRONT.lock().as_ref().map_or(0, |f| f.tabs.len());
    let text = |i: usize| FRONT.lock().as_ref().and_then(|f| f.tabs.get(i).cloned()).map(|t| t.text()).unwrap_or_default();
    let check = |what: &str, ok: bool| {
        crate::println!("[terminal] self-test: {} {}", if ok { "ok  " } else { "FAIL" }, what);
        if !ok {
            failed.set(failed.get() + 1);
            for i in 0..tabs() {
                for l in text(i).trim_end().lines().rev().take(8).collect::<Vec<_>>().iter().rev() {
                    crate::println!("[terminal] {} | {}", i + 1, l);
                }
            }
        }
    };
    let has = |i: usize, line: &str| text(i).lines().any(|l| l.trim_end() == line);
    // clicks that earlier tests of the desktop left behind (one on the first
    // tab would take us back to it)
    poll();
    let one_tab = tabs() == 1;
    key('\u{14}', CTRL); // Ctrl+T
    check("Ctrl+T opened tab 2", one_tab && tabs() == 2);
    type_command("X=dua");
    key('\u{10}', CTRL); // Ctrl+P: back to tab 1
    type_command("echo [$X]");
    key('\t', CTRL); // Ctrl+Tab: tab 2
    type_command("echo [$X]");
    check("variables are per tab", has(0, "[]") && has(1, "[dua]"));

    type_command(&format!("run {} &", program));
    let started = text(1).lines().any(|l| l.starts_with("[1] "));
    let ended = wait_until(120_000, || text(1).contains("[1]  Selesai (kode 0)"));
    check("background: started, its output in the tab, reported done", started && ended && text(1).contains(expect));

    // in front: the next command waits for it, and sees how it ended
    type_command("clear");
    type_command(&format!("{} && echo selesai-$?", program));
    let t = text(1);
    let in_order = t.find(expect).zip(t.find("selesai-0")).is_some_and(|(a, b)| a < b);
    check("in front: && waits for the program", in_order);
    type_command(&format!("{} | wc -l", program));
    type_command(&format!("Y=$({} | head -n 1); echo \"<$Y>\"", program));
    let t = text(1);
    check("a pipe and $(...) take its output", t.lines().any(|l| l.trim().parse::<u32>().is_ok_and(|n| n > 1)) && t.contains("<") && !has(1, "<>"));

    // Ctrl+C ends what is in front, and the loop around it
    let front = current();
    if let Some(t) = &front {
        t.enter(&format!("while true; do {}; done", program));
    }
    let runs = wait_until(60_000, || front.as_ref().is_some_and(|t| t.is_busy()));
    wait_until(300, || false);
    key('\u{3}', CTRL);
    let stopped = wait_until(20_000, || front.as_ref().is_some_and(|t| t.is_idle()));
    check("Ctrl+C ends a program and the loop it is in", runs && stopped);

    // ... also when it is pressed before the command has begun, or while its
    // program is being loaded
    let mut in_time = true;
    if let Some(t) = &front {
        type_command("clear");
        for (i, cmd) in ["sleep 30", "sleep 30", "sleep 30", program, program].iter().enumerate() {
            t.enter(&format!("{} && echo terlambat", cmd));
            if i > 0 {
                in_time &= wait_until(10_000, || t.is_busy());
            }
            wait_until(if i == 2 { 20 } else { 0 }, || false);
            key('\u{3}', CTRL);
            in_time &= wait_until(10_000, || t.is_idle());
        }
    }
    check("Ctrl+C is not lost when it comes early", in_time && front.is_some() && !has(1, "terlambat"));

    // another size: the same text, laid out again
    type_command("clear");
    let long: String = (0..60).map(|i| format!("{:02} ", i)).collect();
    type_command(&format!("echo {}", long));
    let size = |t: &Arc<Tty>| (t.cols(), t.rows());
    let mut laid_out = false;
    if let (Some(t), Some((w, h))) = (&front, FRONT.lock().as_ref().map(|f| f.body())) {
        let before = size(t);
        t.resize(w / 2, h);
        let narrow = size(t);
        t.resize(w, h);
        laid_out = narrow.0 < before.0 && size(t) == before && t.text().contains(long.trim_end());
    }
    check("another size lays the text out again", laid_out);

    type_command("jobs");
    key('\u{4}', CTRL); // Ctrl+D on an empty line
    check("Ctrl+D closed the tab", wait_until(5_000, || tabs() == 1));
    if failed.get() == 0 {
        crate::println!("[kernel] MILESTONE: TERMINAL TABS OK (sessions with their own variables, programs in front and behind, exit codes, pipes, Ctrl+C, reflow)");
    }
    failed.get() == 0
}
