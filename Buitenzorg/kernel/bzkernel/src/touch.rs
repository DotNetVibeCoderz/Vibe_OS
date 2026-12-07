//! Touch screens (Sulur S1): contacts from the drivers, gesture recognition,
//! and the first contact as a mouse.
//!
//! A driver reports the contacts that are down after every frame
//! ([`frame`], coordinates normalised to 0..=65535); this module turns the
//! difference into DOWN / MOVE / UP events. The desktop loop drains them with
//! [`pump`]: each event goes to the window manager ([`crate::wm::touch_event`],
//! TOUCH_* events for windows that asked with `WIN_CTL TOUCH`), the
//! [`Recognizer`] turns them into gestures (tap, double tap, long press,
//! swipe, pinch, rotate, two-finger pan, edge swipe), and the [`Emulator`]
//! drives the mouse with the first contact, so every program and the shell
//! work with a finger. A contact that starts at a screen edge does not press
//! the mouse at once: if it turns into an edge swipe the shell takes it (the
//! bottom edge opens the Start menu, the top edge the action center), else
//! the press is replayed where it began.
//!
//! The recognizer and the emulator are pure (time comes in with the events),
//! so `self_test` drives them with made-up strokes.

use alloc::{collections::VecDeque, vec::Vec};
use bz_abi::gesture as g;
use core::sync::atomic::{AtomicBool, AtomicI32, AtomicU64, Ordering::Relaxed};
use spin::Mutex;

/// Contacts tracked at once (ids 0..MAX).
pub const MAX: usize = 10;
/// Movement (px) below which a touch still counts as "not moved".
const SLOP: i32 = 12;
/// Distance (px) from a screen edge where an edge swipe may start.
const EDGE: i32 = 16;
/// How far inwards (px) an edge stroke must go before the shell takes it.
const EDGE_TRAVEL: i32 = 40;
const TAP_MS: u64 = 400;
const DOUBLE_MS: u64 = 350;
const DOUBLE_PX: i32 = 30;
const LONG_MS: u64 = 600;
const SWIPE_MS: u64 = 600;
const SWIPE_PX: i32 = 48;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Kind {
    Down,
    Move,
    Up,
}

/// One contact change, in screen pixels.
#[derive(Clone, Copy, Debug)]
pub struct Ev {
    pub kind: Kind,
    pub id: u8,
    pub x: i32,
    pub y: i32,
    /// Contacts down after this event.
    pub count: u8,
    pub ms: u64,
}

/// A recognised gesture, in screen pixels (see `bz_abi::gesture`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Gesture {
    pub kind: u64,
    pub phase: u64,
    pub param: i32,
    pub x: i32,
    pub y: i32,
}

struct Raw {
    down: [Option<(i32, i32)>; MAX],
    queue: VecDeque<Ev>,
}

static RAW: Mutex<Raw> = Mutex::new(Raw { down: [None; MAX], queue: VecDeque::new() });
static SCREEN_W: AtomicI32 = AtomicI32::new(0);
static SCREEN_H: AtomicI32 = AtomicI32::new(0);
/// The mouse is being driven by the emulator (so `device` does not count a pointer).
static INJECTING: AtomicBool = AtomicBool::new(false);
/// Contacts down / time of the last contact change (ms), for `from_touch`.
static DOWN_NOW: AtomicU64 = AtomicU64::new(0);
static LAST_MS: AtomicU64 = AtomicU64::new(0);
/// Totals, for the shell and the log.
static EVENTS: AtomicU64 = AtomicU64::new(0);
static GESTURES: AtomicU64 = AtomicU64::new(0);
static REPORTED: AtomicBool = AtomicBool::new(false);

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// The screen the contacts are scaled to (the desktop calls it at start).
pub fn set_screen(w: usize, h: usize) {
    SCREEN_W.store(w as i32, Relaxed);
    SCREEN_H.store(h as i32, Relaxed);
}

fn screen() -> (i32, i32) {
    let (w, h) = (SCREEN_W.load(Relaxed), SCREEN_H.load(Relaxed));
    if w > 0 {
        return (w, h);
    }
    crate::framebuffer::dimensions().map(|(w, h)| (w as i32, h as i32)).unwrap_or((1280, 720))
}

/// The mouse movement being injected now comes from a finger.
pub fn injecting() -> bool {
    INJECTING.load(Relaxed)
}

/// The pointer is being driven by a finger (a contact is down, or was lifted
/// a moment ago): DOWN / MOVE / UP carry `pointer_event::FROM_TOUCH`.
pub fn from_touch() -> bool {
    DOWN_NOW.load(Relaxed) > 0 || now_ms().saturating_sub(LAST_MS.load(Relaxed)) < 300
}

/// A driver's frame: every contact down now as (id, x, y), x / y in
/// 0..=65535 of the panel. Contacts missing from the list were lifted.
pub fn frame(contacts: &[(u8, u32, u32)]) {
    let (w, h) = screen();
    let ms = now_ms();
    let mut raw = RAW.lock();
    let mut now: [Option<(i32, i32)>; MAX] = [None; MAX];
    for &(id, nx, ny) in contacts {
        let (nx, ny, _, _) = crate::display::map_abs(nx.min(65535) as i64, ny.min(65535) as i64, 65535, 65535);
        let (nx, ny) = (nx as u32, ny as u32);
        if (id as usize) < MAX {
            let x = ((nx.min(65535) as i64 * (w - 1) as i64) / 65535) as i32;
            let y = ((ny.min(65535) as i64 * (h - 1) as i64) / 65535) as i32;
            now[id as usize] = Some((x, y));
        }
    }
    let mut count = raw.down.iter().filter(|c| c.is_some()).count() as u8;
    // lifts first, then moves, then new contacts: a counted "contacts down"
    // never includes a finger that has gone
    for id in 0..MAX {
        if let (Some((x, y)), None) = (raw.down[id], now[id]) {
            count -= 1;
            raw.queue.push_back(Ev { kind: Kind::Up, id: id as u8, x, y, count, ms });
        }
    }
    for id in 0..MAX {
        if let (Some(old), Some(new)) = (raw.down[id], now[id]) {
            if old != new {
                raw.queue.push_back(Ev { kind: Kind::Move, id: id as u8, x: new.0, y: new.1, count, ms });
            }
        }
    }
    for id in 0..MAX {
        if let (None, Some((x, y))) = (raw.down[id], now[id]) {
            count += 1;
            raw.queue.push_back(Ev { kind: Kind::Down, id: id as u8, x, y, count, ms });
        }
    }
    raw.down = now;
    while raw.queue.len() > 256 {
        raw.queue.pop_front();
    }
    DOWN_NOW.store(count as u64, Relaxed);
    LAST_MS.store(ms, Relaxed);
}

/// Gesture recognition over a stream of contact events.
pub struct Recognizer {
    screen: (i32, i32),
    tracks: [Option<Track>; MAX],
    /// Most contacts down at once in this touch (1 = one-finger gestures).
    most: u8,
    primary: Option<u8>,
    moved: bool,
    long_sent: bool,
    /// An edge swipe was reported: the touch belongs to the shell now.
    pub claimed: bool,
    last_tap: Option<(u64, i32, i32)>,
    two: Option<Two>,
}

#[derive(Clone, Copy)]
struct Track {
    sx: i32,
    sy: i32,
    x: i32,
    y: i32,
    t0: u64,
}

#[derive(Clone, Copy)]
struct Two {
    a: u8,
    b: u8,
    d0: i32,
    a0: i32,
    scale: i32,
    angle: i32,
    c: (i32, i32),
}

impl Recognizer {
    pub const fn new(w: i32, h: i32) -> Recognizer {
        Recognizer { screen: (w, h), tracks: [None; MAX], most: 0, primary: None, moved: false, long_sent: false, claimed: false, last_tap: None, two: None }
    }

    fn down_count(&self) -> usize {
        self.tracks.iter().filter(|t| t.is_some()).count()
    }

    /// The edge a point is on (the direction an edge swipe from it moves).
    fn edge_of(&self, x: i32, y: i32) -> Option<u64> {
        let (w, h) = self.screen;
        if y >= h - EDGE {
            Some(g::direction::UP)
        } else if y < EDGE {
            Some(g::direction::DOWN)
        } else if x < EDGE {
            Some(g::direction::RIGHT)
        } else if x >= w - EDGE {
            Some(g::direction::LEFT)
        } else {
            None
        }
    }

    fn pair(&self, two: &Two) -> Option<(Track, Track)> {
        Some((self.tracks[two.a as usize]?, self.tracks[two.b as usize]?))
    }

    pub fn feed(&mut self, e: &Ev, out: &mut Vec<Gesture>) {
        let id = e.id as usize;
        if id >= MAX {
            return;
        }
        match e.kind {
            Kind::Down => {
                if self.down_count() == 0 {
                    self.most = 0;
                    self.primary = Some(e.id);
                    self.moved = false;
                    self.long_sent = false;
                    self.claimed = false;
                    self.two = None;
                }
                self.tracks[id] = Some(Track { sx: e.x, sy: e.y, x: e.x, y: e.y, t0: e.ms });
                self.most = self.most.max(self.down_count() as u8);
                if self.two.is_none() && self.down_count() == 2 && !self.claimed {
                    let other = (0..MAX).find(|&i| i != id && self.tracks[i].is_some()).unwrap() as u8;
                    let (p, q) = (self.tracks[other as usize].unwrap(), self.tracks[id].unwrap());
                    let (dx, dy) = (q.x - p.x, q.y - p.y);
                    let two = Two { a: other, b: e.id, d0: isqrt(dx * dx + dy * dy).max(1), a0: atan2_deg(dy, dx), scale: 1000, angle: 0, c: ((p.x + q.x) / 2, (p.y + q.y) / 2) };
                    for kind in [g::PINCH, g::ROTATE, g::PAN] {
                        let param = if kind == g::PINCH { 1000 } else { 0 };
                        out.push(Gesture { kind, phase: g::BEGIN, param, x: two.c.0, y: two.c.1 });
                    }
                    self.two = Some(two);
                }
            }
            Kind::Move => {
                let Some(t) = self.tracks[id].as_mut() else { return };
                t.x = e.x;
                t.y = e.y;
                let t = *t;
                if self.most == 1 && Some(e.id) == self.primary && !self.claimed {
                    let (dx, dy) = (t.x - t.sx, t.y - t.sy);
                    if dx.abs() > SLOP || dy.abs() > SLOP {
                        self.moved = true;
                    }
                    if let Some(dir) = self.edge_of(t.sx, t.sy) {
                        let inward = match dir {
                            g::direction::UP => -dy,
                            g::direction::DOWN => dy,
                            g::direction::RIGHT => dx,
                            _ => -dx,
                        };
                        if inward >= EDGE_TRAVEL {
                            self.claimed = true;
                            out.push(Gesture { kind: g::EDGE_SWIPE, phase: g::END, param: dir as i32, x: t.sx, y: t.sy });
                        }
                    }
                }
                if let Some(mut two) = self.two {
                    if let Some((p, q)) = self.pair(&two) {
                        let (dx, dy) = (q.x - p.x, q.y - p.y);
                        let scale = (isqrt(dx * dx + dy * dy) * 1000 / two.d0).min(32767);
                        let mut angle = atan2_deg(dy, dx) - two.a0;
                        if angle > 180 {
                            angle -= 360;
                        } else if angle < -180 {
                            angle += 360;
                        }
                        let c = ((p.x + q.x) / 2, (p.y + q.y) / 2);
                        if (scale - two.scale).abs() >= 10 {
                            two.scale = scale;
                            out.push(Gesture { kind: g::PINCH, phase: g::UPDATE, param: scale, x: c.0, y: c.1 });
                        }
                        if (angle - two.angle).abs() >= 2 {
                            two.angle = angle;
                            out.push(Gesture { kind: g::ROTATE, phase: g::UPDATE, param: angle, x: c.0, y: c.1 });
                        }
                        if (c.0 - two.c.0).abs() + (c.1 - two.c.1).abs() >= 3 {
                            two.c = c;
                            out.push(Gesture { kind: g::PAN, phase: g::UPDATE, param: 0, x: c.0, y: c.1 });
                        }
                        self.two = Some(two);
                    }
                }
            }
            Kind::Up => {
                let Some(t) = self.tracks[id].take() else { return };
                if let Some(two) = self.two {
                    if two.a == e.id || two.b == e.id {
                        out.push(Gesture { kind: g::PINCH, phase: g::END, param: two.scale, x: two.c.0, y: two.c.1 });
                        out.push(Gesture { kind: g::ROTATE, phase: g::END, param: two.angle, x: two.c.0, y: two.c.1 });
                        out.push(Gesture { kind: g::PAN, phase: g::END, param: 0, x: two.c.0, y: two.c.1 });
                        self.two = None;
                    }
                }
                if self.down_count() > 0 || self.most != 1 || Some(e.id) != self.primary || self.claimed {
                    return;
                }
                let dur = e.ms.saturating_sub(t.t0);
                let (dx, dy) = (e.x - t.sx, e.y - t.sy);
                if !self.moved && !self.long_sent && dur < TAP_MS {
                    let double = self.last_tap.is_some_and(|(ms, x, y)| e.ms.saturating_sub(ms) <= DOUBLE_MS && (x - e.x).abs() < DOUBLE_PX && (y - e.y).abs() < DOUBLE_PX);
                    if double {
                        self.last_tap = None;
                        out.push(Gesture { kind: g::DOUBLE_TAP, phase: g::END, param: 0, x: e.x, y: e.y });
                    } else {
                        self.last_tap = Some((e.ms, e.x, e.y));
                        out.push(Gesture { kind: g::TAP, phase: g::END, param: 0, x: e.x, y: e.y });
                    }
                } else if self.moved && dur <= SWIPE_MS && (dx.abs() >= SWIPE_PX || dy.abs() >= SWIPE_PX) {
                    let dir = if dx.abs() >= dy.abs() {
                        if dx > 0 { g::direction::RIGHT } else { g::direction::LEFT }
                    } else if dy > 0 {
                        g::direction::DOWN
                    } else {
                        g::direction::UP
                    };
                    let dist = isqrt(dx * dx + dy * dy);
                    let speed = (dist * 10 / dur.max(1) as i32).min(2047);
                    out.push(Gesture { kind: g::SWIPE, phase: g::END, param: dir as i32 | speed << 4, x: e.x, y: e.y });
                }
            }
        }
    }

    /// Time-based gestures (long press): call regularly.
    pub fn tick(&mut self, now: u64, out: &mut Vec<Gesture>) {
        if self.most != 1 || self.moved || self.long_sent || self.claimed {
            return;
        }
        let Some(t) = self.primary.and_then(|p| self.tracks[p as usize]) else { return };
        let held = now.saturating_sub(t.t0);
        if held >= LONG_MS {
            self.long_sent = true;
            out.push(Gesture { kind: g::LONG_PRESS, phase: g::END, param: held.min(32767) as i32, x: t.x, y: t.y });
        }
    }
}

/// The first contact as a mouse: (x, y, left button down) steps to inject.
pub struct Emulator {
    primary: Option<u8>,
    /// The contact began at an edge: its press waits for the edge-swipe decision.
    deferred: Option<(i32, i32)>,
    pub edge: i32,
    screen: (i32, i32),
}

impl Emulator {
    pub const fn new(w: i32, h: i32) -> Emulator {
        Emulator { primary: None, deferred: None, edge: EDGE, screen: (w, h) }
    }

    fn at_edge(&self, x: i32, y: i32) -> bool {
        x < self.edge || y < self.edge || x >= self.screen.0 - self.edge || y >= self.screen.1 - self.edge
    }

    /// `claimed` = the recognizer gave this touch to the shell.
    pub fn feed(&mut self, e: &Ev, claimed: bool, out: &mut Vec<(i32, i32, bool)>) {
        match e.kind {
            Kind::Down if e.count == 1 => {
                self.primary = Some(e.id);
                if self.at_edge(e.x, e.y) {
                    self.deferred = Some((e.x, e.y));
                } else {
                    self.deferred = None;
                    out.push((e.x, e.y, true));
                }
            }
            _ if Some(e.id) != self.primary => {}
            Kind::Move => {
                if claimed {
                    self.primary = None; // the shell has it: no press at all
                } else if let Some((sx, sy)) = self.deferred {
                    if (e.x - sx).abs() + (e.y - sy).abs() > EDGE_TRAVEL + SLOP {
                        // moved along the edge, not into the screen: a drag after all
                        self.deferred = None;
                        out.push((sx, sy, true));
                        out.push((e.x, e.y, true));
                    }
                } else {
                    out.push((e.x, e.y, true));
                }
            }
            Kind::Up => {
                if !claimed {
                    if let Some((sx, sy)) = self.deferred.take() {
                        out.push((sx, sy, true));
                    }
                    out.push((e.x, e.y, false));
                }
                self.primary = None;
            }
            Kind::Down => {}
        }
    }
}

struct Live {
    rec: Recognizer,
    emu: Emulator,
}

static LIVE: Mutex<Option<Live>> = Mutex::new(None);

/// Drain the contact events (desktop loop): window events, gestures, the
/// mouse. Returns true when anything happened (input for the screensaver).
pub fn pump() -> bool {
    let events: Vec<Ev> = RAW.lock().queue.drain(..).collect();
    let (w, h) = screen();
    let mut live = LIVE.lock();
    let l = live.get_or_insert_with(|| Live { rec: Recognizer::new(w, h), emu: Emulator::new(w, h) });
    l.rec.screen = (w, h);
    l.emu.screen = (w, h);
    let mut gestures = Vec::new();
    let mut mouse = Vec::new();
    for e in &events {
        crate::wm::touch_event(e);
        l.rec.feed(e, &mut gestures);
        for gs in gestures.drain(..) {
            if crate::wm::touch_gesture(&gs) && !l.rec.claimed {
                l.rec.claimed = true;
            }
            GESTURES.fetch_add(1, Relaxed);
        }
        l.emu.feed(e, l.rec.claimed, &mut mouse);
    }
    l.rec.tick(now_ms(), &mut gestures);
    for gs in gestures.drain(..) {
        crate::wm::touch_gesture(&gs);
        GESTURES.fetch_add(1, Relaxed);
    }
    drop(live);
    for (x, y, down) in &mouse {
        INJECTING.store(true, Relaxed);
        crate::mouse::inject_absolute(*x as i64, *y as i64, (w - 1) as i64, (h - 1) as i64, *down as u8);
        INJECTING.store(false, Relaxed);
    }
    EVENTS.fetch_add(events.len() as u64, Relaxed);
    if !events.is_empty() && !REPORTED.swap(true, Relaxed) {
        crate::println!("[touch] first contacts from the touch screen ({} event(s))", events.len());
    }
    !events.is_empty()
}

/// Shell `touch`: totals.
pub fn status() -> alloc::string::String {
    alloc::format!(
        "sentuh: {} kontak (maks {}), {} event, {} gestur",
        DOWN_NOW.load(Relaxed),
        crate::device::facts().touch_contacts,
        EVENTS.load(Relaxed),
        GESTURES.load(Relaxed)
    )
}

/// Integer square root.
pub fn isqrt(v: i32) -> i32 {
    if v <= 0 {
        return 0;
    }
    let mut x = v;
    let mut y = (x + 1) / 2;
    while y < x {
        x = y;
        y = (x + v / x) / 2;
    }
    x
}

/// atan2 in whole degrees (-180..=180, y down = clockwise positive), without
/// floating point: octant reduction + atan(z) ~ 45z + 15.64 z(1-z) (< 0.3 deg).
pub fn atan2_deg(y: i32, x: i32) -> i32 {
    if x == 0 && y == 0 {
        return 0;
    }
    let (ax, ay) = (x.abs() as i64, y.abs() as i64);
    let (num, den, swap) = if ay <= ax { (ay, ax, false) } else { (ax, ay, true) };
    let z = num * 1024 / den; // 0..=1024
    let a16 = (720 * z + 250 * z * (1024 - z) / 1024) / 1024; // degrees * 16, 0..=720
    let mut a = if swap { 90 * 16 - a16 } else { a16 };
    if x < 0 {
        a = 180 * 16 - a;
    }
    if y < 0 {
        a = -a;
    }
    ((a + if a >= 0 { 8 } else { -8 }) / 16) as i32
}

fn ev(kind: Kind, id: u8, x: i32, y: i32, count: u8, ms: u64) -> Ev {
    Ev { kind, id, x, y, count, ms }
}

fn has(out: &[Gesture], kind: u64) -> Option<Gesture> {
    out.iter().rev().find(|x| x.kind == kind).copied()
}

/// Recognizer + emulator on made-up strokes, then a real window receiving
/// TOUCH_* and GESTURE events through the window manager -> `TOUCH OK`.
pub fn self_test() {
    let fail = |what: &str| crate::println!("[touch] self-test: {} FAILED", what);
    let (w, h) = (800, 600);
    let mut r = Recognizer::new(w, h);
    let mut out = Vec::new();
    let mut ok = 0;

    // tap, then a second tap = double tap
    r.feed(&ev(Kind::Down, 0, 300, 300, 1, 1000), &mut out);
    r.feed(&ev(Kind::Up, 0, 302, 301, 0, 1080), &mut out);
    r.feed(&ev(Kind::Down, 0, 305, 300, 1, 1250), &mut out);
    r.feed(&ev(Kind::Up, 0, 305, 300, 0, 1320), &mut out);
    if out.len() == 2 && out[0].kind == g::TAP && out[1].kind == g::DOUBLE_TAP {
        ok += 1;
    } else {
        fail("tap / double tap");
    }
    // long press (time passes with the finger still)
    out.clear();
    r.feed(&ev(Kind::Down, 0, 400, 300, 1, 5000), &mut out);
    r.tick(5300, &mut out);
    let early = out.is_empty();
    r.tick(5650, &mut out);
    r.feed(&ev(Kind::Up, 0, 400, 300, 0, 5700), &mut out);
    if early && out.len() == 1 && out[0].kind == g::LONG_PRESS && out[0].param >= 600 {
        ok += 1;
    } else {
        fail("long press");
    }
    // swipe left, fast
    out.clear();
    r.feed(&ev(Kind::Down, 0, 500, 300, 1, 8000), &mut out);
    r.feed(&ev(Kind::Move, 0, 420, 305, 1, 8050), &mut out);
    r.feed(&ev(Kind::Move, 0, 300, 310, 1, 8100), &mut out);
    r.feed(&ev(Kind::Up, 0, 300, 310, 0, 8120), &mut out);
    let swipe = has(&out, g::SWIPE);
    if out.len() == 1 && swipe.is_some_and(|s| s.param & 15 == g::direction::LEFT as i32 && s.param >> 4 >= 10) {
        ok += 1;
    } else {
        fail("swipe");
    }
    // a slow drag is no swipe and no tap
    out.clear();
    r.feed(&ev(Kind::Down, 0, 500, 300, 1, 9000), &mut out);
    r.feed(&ev(Kind::Move, 0, 400, 300, 1, 9500), &mut out);
    r.feed(&ev(Kind::Up, 0, 400, 300, 0, 9900), &mut out);
    if out.is_empty() {
        ok += 1;
    } else {
        fail("slow drag");
    }
    // pinch out: 100 px apart -> 200 px; rotate a quarter turn clockwise
    out.clear();
    r.feed(&ev(Kind::Down, 0, 350, 300, 1, 11000), &mut out);
    r.feed(&ev(Kind::Down, 1, 450, 300, 2, 11010), &mut out);
    r.feed(&ev(Kind::Move, 0, 300, 300, 2, 11050), &mut out);
    r.feed(&ev(Kind::Move, 1, 500, 300, 2, 11050), &mut out);
    let pinch = has(&out, g::PINCH);
    r.feed(&ev(Kind::Move, 0, 400, 200, 2, 11100), &mut out);
    r.feed(&ev(Kind::Move, 1, 400, 400, 2, 11100), &mut out);
    let rot = has(&out, g::ROTATE);
    r.feed(&ev(Kind::Up, 1, 400, 400, 1, 11200), &mut out);
    r.feed(&ev(Kind::Up, 0, 400, 200, 0, 11210), &mut out);
    let begins = out.iter().filter(|x| x.phase == g::BEGIN).count();
    let ends = out.iter().filter(|x| x.phase == g::END).count();
    let pinch_ok = pinch.is_some_and(|p| (1990..=2010).contains(&p.param));
    let rot_ok = rot.is_some_and(|p| (88..=92).contains(&p.param));
    let no_tap = !out.iter().any(|x| x.kind == g::TAP || x.kind == g::SWIPE);
    if pinch_ok && rot_ok && begins == 3 && ends == 3 && no_tap {
        ok += 1;
    } else {
        fail("pinch / rotate");
        crate::println!("[touch]   pinch {:?} rotate {:?} begins {} ends {}", pinch, rot, begins, ends);
    }
    // edge swipe from the bottom; the emulator never presses the mouse
    out.clear();
    let mut e = Emulator::new(w, h);
    let mut m = Vec::new();
    let strokes = [ev(Kind::Down, 0, 400, 595, 1, 20000), ev(Kind::Move, 0, 400, 570, 1, 20030), ev(Kind::Move, 0, 400, 540, 1, 20060), ev(Kind::Up, 0, 400, 500, 0, 20100)];
    for s in &strokes {
        r.feed(s, &mut out);
        e.feed(s, r.claimed, &mut m);
    }
    if out.len() == 1 && out[0].kind == g::EDGE_SWIPE && out[0].param == g::direction::UP as i32 && m.is_empty() {
        ok += 1;
    } else {
        fail("edge swipe");
    }
    // a tap at the edge: the deferred press comes on the lift
    out.clear();
    m.clear();
    for s in [ev(Kind::Down, 0, 5, 300, 1, 30000), ev(Kind::Up, 0, 5, 300, 0, 30050)] {
        r.feed(&s, &mut out);
        e.feed(&s, r.claimed, &mut m);
    }
    let tap_edge = m.len() == 2 && m[0] == (5, 300, true) && m[1] == (5, 300, false);
    // a drag in the middle presses at once and follows the finger
    m.clear();
    for s in [ev(Kind::Down, 0, 200, 200, 1, 31000), ev(Kind::Move, 0, 250, 220, 1, 31050), ev(Kind::Up, 0, 250, 220, 0, 31100)] {
        r.feed(&s, &mut out);
        e.feed(&s, r.claimed, &mut m);
    }
    let drag = m == [(200, 200, true), (250, 220, true), (250, 220, false)];
    if tap_edge && drag {
        ok += 1;
    } else {
        fail("mouse emulation");
    }
    // geometry helpers
    if atan2_deg(0, 1) == 0 && atan2_deg(1, 0) == 90 && atan2_deg(0, -1) == 180 && atan2_deg(-1, 0) == -90 && atan2_deg(100, 100) == 45 && isqrt(40000) == 200 {
        ok += 1;
    } else {
        fail("atan2 / sqrt");
    }
    // a real window: events with client coordinates, contact ids, cancel
    match crate::wm::touch_self_test() {
        Ok(()) => ok += 1,
        Err(why) => fail(why),
    }
    if ok == 9 {
        crate::println!(
            "[kernel] MILESTONE: TOUCH OK (tap, double tap, long press, swipe, pinch x2.0, rotate 90 deg, edge swipe, mouse emulation, window TOUCH_* + GESTURE events; max contacts here: {})",
            crate::device::facts().touch_contacts
        );
    }
}
