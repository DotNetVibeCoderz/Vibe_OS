//! Precision touch pads: what Windows calls a pad that reports every finger
//! instead of pretending to be a mouse.
//!
//! * **HID over I2C** ([`Pad::attach`]): the descriptor, the report
//!   descriptor, "input mode = touch pad", and the reports, over any [`Bus`]
//!   (`platform/pc/dw_i2c.rs` is Intel's controller);
//! * **reports** ([`Layout`]): where each finger's place, tip and confidence
//!   are, from the pad's own descriptor; a frame may take several reports;
//! * **gestures** ([`Gestures`]): one finger moves the pointer, a tap clicks,
//!   a tap and a finger that stays drags, two fingers scroll by the pixel
//!   (and coast) or pinch, two fingers tap for the right button, three swipe
//!   to another workspace or open the Start menu.
//!
//! Lengths are 1/100 mm, so pads of every resolution feel the same; no
//! floating point. The choices live in `/disk/TOUCHPAD.CFG` (shell
//! `touchpad`).

use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicBool, AtomicU32, AtomicU64, Ordering};
use spin::Mutex;

/// One message on a bus: writes `out`, then reads `into` (either may be empty).
pub trait Bus {
    fn transfer(&mut self, out: &[u8], into: &mut [u8]) -> Result<(), &'static str>;
}

// --- the pad's description of its reports ---------------------------------------------

#[derive(Clone, Copy, Default, Debug, PartialEq)]
struct Field {
    bit: u32,
    size: u32,
}

#[derive(Clone, Copy, Default, Debug)]
struct Finger {
    tip: Option<Field>,
    confidence: Option<Field>,
    id: Option<Field>,
    x: Option<Field>,
    y: Option<Field>,
}

/// A feature the host sets: report number, field, and the report's length.
#[derive(Clone, Copy, Debug, PartialEq)]
struct Feature {
    report: u8,
    field: Field,
}

/// Where the fingers are in the pad's input report.
#[derive(Default, Debug)]
pub struct Layout {
    report: u8,
    fingers: Vec<Finger>,
    count: Option<Field>,
    button: Option<Field>,
    /// The largest coordinates, and what they are in 1/100 mm.
    max: (i32, i32),
    size: (i32, i32),
    mode: Option<Feature>,
    surface: Option<Feature>,
    buttons: Option<Feature>,
    /// Bits of each feature report (by number).
    feature_bits: Vec<(u8, u32)>,
}

const DIGITIZER: u32 = 0x0D;

impl Layout {
    /// Reads a HID report descriptor; `None` when no touch pad is in it.
    pub fn parse(d: &[u8]) -> Option<Layout> {
        #[derive(Clone, Copy, Default)]
        struct Global {
            page: u32,
            min: i32,
            max: i32,
            pmin: i32,
            pmax: i32,
            unit: u32,
            exponent: i32,
            size: u32,
            count: u32,
            report: u8,
        }
        let mut g = Global::default();
        let mut stack = Vec::new();
        let mut usages: Vec<u32> = Vec::new();
        let mut range: Option<u32> = None;
        // collections: (kind, usage)
        let mut inside: Vec<(u8, u32)> = Vec::new();
        let mut bits: Vec<(u8, u8, u32)> = Vec::new(); // (what, report, bits)
        let mut out = Layout::default();
        let mut found = false;
        let mut at = 0;
        while at < d.len() {
            let head = d[at];
            if head == 0xFE {
                at += 3 + *d.get(at + 1)? as usize;
                continue;
            }
            let n = [0, 1, 2, 4][(head & 3) as usize];
            let data = d.get(at + 1..at + 1 + n)?;
            at += 1 + n;
            let raw = data.iter().rev().fold(0u32, |v, &b| v << 8 | b as u32);
            let signed = match n {
                1 => raw as u8 as i8 as i32,
                2 => raw as u16 as i16 as i32,
                _ => raw as i32,
            };
            let pad = inside.iter().any(|c| c.1 == DIGITIZER << 16 | 0x05);
            let setup = inside.iter().any(|c| c.1 == DIGITIZER << 16 | 0x0E);
            match head & 0xFC {
                // globals
                0x04 => g.page = raw,
                0x14 => g.min = signed,
                0x24 => g.max = if g.min >= 0 { raw as i32 } else { signed },
                0x34 => g.pmin = signed,
                0x44 => g.pmax = if g.pmin >= 0 { raw as i32 } else { signed },
                0x54 => g.exponent = if raw & 0xF > 7 { (raw & 0xF) as i32 - 16 } else { (raw & 0xF) as i32 },
                0x64 => g.unit = raw,
                0x74 => g.size = raw.min(32),
                0x84 => g.report = raw as u8,
                0x94 => g.count = raw.min(1024),
                0xA4 => stack.push(g),
                0xB4 => g = stack.pop()?,
                // locals
                0x08 => usages.push(if n == 4 { raw } else { g.page << 16 | raw }),
                0x18 => range = Some(if n == 4 { raw } else { g.page << 16 | raw }),
                0x28 => {
                    let last = if n == 4 { raw } else { g.page << 16 | raw };
                    if let Some(first) = range.take() {
                        usages.extend((first..=last).take(256));
                    }
                }
                // collections
                0xA0 => {
                    let u = usages.first().copied().unwrap_or(0);
                    if u == DIGITIZER << 16 | 0x22 && pad {
                        out.fingers.push(Finger::default());
                    }
                    found |= u == DIGITIZER << 16 | 0x05;
                    inside.push((raw as u8, u));
                    usages.clear();
                }
                0xC0 => {
                    inside.pop();
                    usages.clear();
                }
                // input (0x80), output (0x90), feature (0xB0)
                kind @ (0x80 | 0x90 | 0xB0) => {
                    let i = match bits.iter().position(|b| b.0 == kind && b.1 == g.report) {
                        Some(i) => i,
                        None => {
                            bits.push((kind, g.report, 0));
                            bits.len() - 1
                        }
                    };
                    let from = bits[i].2;
                    bits[i].2 += g.size * g.count;
                    let constant = raw & 1 != 0;
                    for k in 0..if constant { 0 } else { g.count } {
                        let Some(&u) = usages.get(k as usize).or(usages.last()) else { break };
                        let f = Field { bit: from + k * g.size, size: g.size };
                        let finger = inside.iter().any(|c| c.1 == DIGITIZER << 16 | 0x22);
                        match (kind, u >> 16, u & 0xFFFF) {
                            (0x80, page, usage) if pad => {
                                out.report = g.report;
                                match (page, usage) {
                                    (1, 0x30 | 0x31) if finger => {
                                        let x = usage == 0x30;
                                        let one = out.fingers.last_mut()?;
                                        *if x { &mut one.x } else { &mut one.y } = Some(f);
                                        let unit = match g.unit & 0xF {
                                            1 => 1000, // cm
                                            3 => 2540, // inch
                                            _ => 0,
                                        };
                                        let mut size = (g.pmax - g.pmin) as i64 * unit;
                                        for _ in 0..g.exponent.unsigned_abs().min(6) {
                                            size = if g.exponent < 0 { size / 10 } else { size * 10 };
                                        }
                                        // a pad that does not say: 10 x 6 cm
                                        let size = if (1000..40000).contains(&size) { size as i32 } else if x { 10000 } else { 6000 };
                                        if x {
                                            (out.max.0, out.size.0) = (g.max.max(1), size);
                                        } else {
                                            (out.max.1, out.size.1) = (g.max.max(1), size);
                                        }
                                    }
                                    (DIGITIZER, 0x42) if finger => out.fingers.last_mut()?.tip = Some(f),
                                    (DIGITIZER, 0x47) if finger => out.fingers.last_mut()?.confidence = Some(f),
                                    (DIGITIZER, 0x51) if finger => out.fingers.last_mut()?.id = Some(f),
                                    (DIGITIZER, 0x54) => out.count = Some(f),
                                    (9, 1) => out.button = Some(f),
                                    _ => {}
                                }
                            }
                            (0xB0, DIGITIZER, usage) if setup => {
                                let it = Some(Feature { report: g.report, field: f });
                                match usage {
                                    0x52 => out.mode = it,
                                    0x57 => out.surface = it,
                                    0x58 => out.buttons = it,
                                    _ => {}
                                }
                            }
                            _ => {}
                        }
                    }
                    usages.clear();
                    range = None;
                }
                _ => {}
            }
        }
        out.fingers.retain(|f| f.x.is_some() && f.y.is_some() && f.tip.is_some());
        out.feature_bits = bits.iter().filter(|b| b.0 == 0xB0).map(|b| (b.1, b.2)).collect();
        (found && !out.fingers.is_empty()).then_some(out)
    }

    /// The feature report that turns on what we want of `f` and of the others
    /// in the same report: its number and its bytes. `mode` is 3 for a touch
    /// pad, 0 for a mouse.
    fn feature(&self, number: u8, mode: u32) -> Vec<u8> {
        let bits = self.feature_bits.iter().find(|b| b.0 == number).map_or(0, |b| b.1);
        let mut r = alloc::vec![0u8; bits.div_ceil(8) as usize];
        for (f, value) in [(self.mode, mode), (self.surface, 1), (self.buttons, 1)] {
            let Some(f) = f.filter(|f| f.report == number) else { continue };
            for k in 0..f.field.size.min(32) {
                let b = f.field.bit + k;
                if value >> k & 1 != 0 {
                    r[(b / 8) as usize] |= 1 << (b % 8);
                }
            }
        }
        r
    }
}

fn bits_of(r: &[u8], f: Field) -> u32 {
    (0..f.size.min(32)).fold(0, |v, k| {
        let b = f.bit + k;
        v | (r.get((b / 8) as usize).map_or(0, |x| x >> (b % 8) & 1) as u32) << k
    })
}

// --- HID over I2C ---------------------------------------------------------------------

/// A finger in a frame: number, place in 1/100 mm.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Contact {
    pub id: u32,
    pub x: i32,
    pub y: i32,
    /// False = the pad takes it for a palm.
    pub sure: bool,
}

/// All fingers at one moment.
#[derive(Clone, Default, Debug, PartialEq)]
pub struct Frame {
    pub fingers: Vec<Contact>,
    pub button: bool,
}

/// A touch pad on an I2C bus.
pub struct Pad<B: Bus> {
    bus: B,
    layout: Layout,
    max_input: usize,
    /// Registers: commands, data.
    command: u16,
    data: u16,
    pub vendor: u16,
    pub product: u16,
    // a frame that takes several reports
    part: Frame,
    missing: u32,
}

impl<B: Bus> Pad<B> {
    /// The pad whose HID descriptor is at register `at`: checked, reset and
    /// told to report fingers. `wait` lets so many milliseconds go by.
    pub fn attach(mut bus: B, at: u16, wait: &dyn Fn(u64)) -> Result<Pad<B>, (B, String)> {
        let mut h = [0u8; 30];
        if let Err(e) = bus.transfer(&at.to_le_bytes(), &mut h) {
            return Err((bus, String::from(e)));
        }
        let word = |i: usize| u16::from_le_bytes([h[i], h[i + 1]]);
        if word(0) != 30 || word(2) != 0x0100 || !(16..=4096).contains(&word(4)) {
            return Err((bus, String::from("no HID descriptor")));
        }
        let (command, data) = (word(16), word(18));
        let c = command.to_le_bytes();
        // SET_POWER on, then RESET; the pad answers with an empty report
        let _ = bus.transfer(&[c[0], c[1], 0, 0x08], &mut []);
        wait(20);
        if let Err(e) = bus.transfer(&[c[0], c[1], 0, 0x01], &mut []) {
            return Err((bus, format!("reset: {}", e)));
        }
        wait(120);
        let mut two = [0u8; 2];
        let _ = bus.transfer(&[], &mut two);
        let mut report = alloc::vec![0u8; word(4) as usize];
        if let Err(e) = bus.transfer(&word(6).to_le_bytes(), &mut report) {
            return Err((bus, format!("report descriptor: {}", e)));
        }
        let Some(layout) = Layout::parse(&report) else {
            return Err((bus, format!("{:04x}:{:04x} is not a touch pad", word(20), word(22))));
        };
        let mut pad = Pad {
            bus,
            max_input: (word(10) as usize).clamp(4, 256),
            command,
            data,
            vendor: word(20),
            product: word(22),
            layout,
            part: Frame::default(),
            missing: 0,
        };
        if let Err(e) = pad.set_mode(3) {
            // it stays the mouse it was
            let _ = pad.set_mode(0);
            return Err((pad.bus, format!("input mode: {}", e)));
        }
        Ok(pad)
    }

    /// A touch pad (3) or a mouse (0).
    fn set_mode(&mut self, mode: u32) -> Result<(), &'static str> {
        let mut told = Vec::new();
        for f in [self.layout.mode, self.layout.surface, self.layout.buttons].into_iter().flatten() {
            if !told.contains(&f.report) {
                told.push(f.report);
                let bytes = self.layout.feature(f.report, mode);
                self.set_feature(f.report, &bytes)?;
            }
        }
        Ok(())
    }

    fn set_feature(&mut self, number: u8, bytes: &[u8]) -> Result<(), &'static str> {
        let mut m = Vec::from(self.command.to_le_bytes());
        m.push(0x30 | number.min(15));
        m.push(0x03);
        if number >= 15 {
            m.push(number);
        }
        m.extend_from_slice(&self.data.to_le_bytes());
        m.extend_from_slice(&(3 + bytes.len() as u16).to_le_bytes());
        m.push(number);
        m.extend_from_slice(bytes);
        self.bus.transfer(&m, &mut [])
    }

    /// The next report; `Ok(None)` = nothing new (or half of a frame, `more`).
    pub fn poll(&mut self, more: &mut bool) -> Result<Option<Frame>, &'static str> {
        let mut buf = [0u8; 256];
        let r = &mut buf[..self.max_input];
        *more = false;
        self.bus.transfer(&[], r)?;
        let n = u16::from_le_bytes([r[0], r[1]]) as usize;
        if n < 3 || n > r.len() {
            return Ok(None);
        }
        *more = true;
        let r = &buf[2..n];
        let body = if self.layout.report != 0 {
            if r[0] != self.layout.report {
                return Ok(None); // the mouse it can also be, or the maker's own
            }
            &r[1..]
        } else {
            r
        };
        Ok(self.report(body))
    }

    fn report(&mut self, r: &[u8]) -> Option<Frame> {
        let l = &self.layout;
        let count = l.count.map_or(l.fingers.len() as u32, |f| bits_of(r, f));
        if count > 0 || self.missing == 0 {
            // a new frame; the next reports of it say 0
            self.part = Frame::default();
            self.missing = count.min(10);
        }
        self.part.button |= l.button.is_some_and(|f| bits_of(r, f) != 0);
        for f in l.fingers.iter().take(self.missing as usize) {
            let get = |f: Option<Field>| f.map(|f| bits_of(r, f));
            self.missing -= 1;
            if get(f.tip) != Some(1) {
                continue;
            }
            let (x, y) = (get(f.x).unwrap_or(0) as i64, get(f.y).unwrap_or(0) as i64);
            self.part.fingers.push(Contact {
                id: get(f.id).unwrap_or(0),
                x: (x * l.size.0 as i64 / l.max.0 as i64) as i32,
                y: (y * l.size.1 as i64 / l.max.1 as i64) as i32,
                sure: get(f.confidence).unwrap_or(1) != 0,
            });
        }
        (self.missing == 0).then(|| self.part.clone())
    }

    pub fn summary(&self) -> String {
        format!(
            "{:04x}:{:04x}, {}.{} x {}.{} cm, {} finger(s) a report",
            self.vendor,
            self.product,
            self.layout.size.0 / 1000,
            self.layout.size.0 / 100 % 10,
            self.layout.size.1 / 1000,
            self.layout.size.1 / 100 % 10,
            self.layout.fingers.len()
        )
    }
}

// --- gestures -------------------------------------------------------------------------

/// What the fingers mean.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Act {
    /// The pointer, in pixels.
    Move(i32, i32),
    /// Buttons held now: 1 left, 2 right, 4 middle.
    Buttons(u8),
    /// The content under the pointer, in pixels: right, down.
    Scroll(i32, i32),
    /// Phase (0 begin, 1 update, 2 end) and the fingers' distance in per mille of
    /// the one at the start.
    Pinch(u64, i32),
    /// Three fingers: -1 left, 1 right, 2 up, -2 down.
    Swipe(i32),
}

/// The user's choices.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Choices {
    /// A tap clicks.
    pub tap: bool,
    /// The content follows the fingers (else the scroll bar does).
    pub natural: bool,
    /// How fast the pointer goes, 1..=10.
    pub speed: u32,
}

impl Choices {
    pub const DEFAULT: Choices = Choices { tap: true, natural: true, speed: 5 };
}

#[derive(Clone, Copy, PartialEq, Debug)]
enum Two {
    Undecided,
    Scroll,
    Pinch,
}

#[derive(Clone, Copy)]
struct Down {
    id: u32,
    /// Where it came down, and where it was last.
    from: (i32, i32),
    at: (i32, i32),
    /// A palm, or put down while typing.
    palm: bool,
    moved: bool,
}

/// Follows the fingers and says what they do.
pub struct Gestures {
    size: (i32, i32),
    down: Vec<Down>,
    /// The touch (from the first finger down until the last is up): when it
    /// began, its most fingers, whether any moved, and whether it did something
    /// already.
    began: u64,
    peak: usize,
    moved: bool,
    used: bool,
    last: u64,
    // the pointer's fractions of a pixel
    rest: (i32, i32),
    scroll_rest: (i32, i32),
    // buttons: what is held, and until when a tap's click is
    held: u8,
    physical: u8,
    release_at: u64,
    tapped_at: u64,
    drag: bool,
    drag_armed: bool,
    two: Two,
    apart: i64,
    centre: (i32, i32),
    swiped: bool,
    /// Scrolling speed in pixels a second (x 16), and coasting after the fingers left.
    velocity: (i32, i32),
    coasting: bool,
}

/// A tap is shorter than this (ms) and moves less than that (1/100 mm).
const TAP_MS: u64 = 220;
const TAP_WAY: i32 = 150;
/// A finger must go this far before the pointer follows: resting is not moving.
const START: i32 = 40;
/// Pixels a millimetre of two fingers scrolls.
const SCROLL_PX: i32 = 11;

fn length(a: (i32, i32), b: (i32, i32)) -> i64 {
    let (x, y) = ((a.0 - b.0) as i64, (a.1 - b.1) as i64);
    let v = (x * x + y * y) as u64;
    if v < 2 {
        return v as i64;
    }
    // Newton, from above
    let mut r = 1u64 << (64 - v.leading_zeros()).div_ceil(2);
    loop {
        let next = (r + v / r) / 2;
        if next >= r {
            return r as i64;
        }
        r = next;
    }
}

impl Gestures {
    pub const fn new(size: (i32, i32)) -> Gestures {
        Gestures {
            size,
            down: Vec::new(),
            began: 0,
            peak: 0,
            moved: false,
            used: false,
            last: 0,
            rest: (0, 0),
            scroll_rest: (0, 0),
            held: 0,
            physical: 0,
            release_at: 0,
            tapped_at: 0,
            drag: false,
            drag_armed: false,
            two: Two::Undecided,
            apart: 0,
            centre: (0, 0),
            swiped: false,
            velocity: (0, 0),
            coasting: false,
        }
    }

    fn buttons(&mut self, now: u8, out: &mut Vec<Act>) {
        if self.held != now {
            self.held = now;
            out.push(Act::Buttons(now));
        }
    }

    /// Whether fingers are on the pad or something is still going on.
    pub fn is_busy(&self) -> bool {
        !self.down.is_empty() || self.coasting || self.release_at != 0
    }

    /// Time goes by: a tap's button comes up, a flick coasts.
    pub fn tick(&mut self, now: u64, out: &mut Vec<Act>) {
        if self.release_at != 0 && now >= self.release_at {
            self.release_at = 0;
            let b = if self.drag { 1 } else { 0 } | self.physical;
            self.buttons(b, out);
        }
        if self.coasting {
            let dt = now.saturating_sub(self.last).min(100) as i32;
            if dt > 0 {
                self.last = now;
                let v = self.velocity;
                self.scroll_by(v.0 * dt, v.1 * dt, out);
                // down to 1/e in about a third of a second
                let slow = |v: i32| v - v * dt / (330 + dt) - v.signum();
                self.velocity = (slow(v.0), slow(v.1));
                if self.velocity.0.abs().max(self.velocity.1.abs()) < 40 * 16 {
                    self.coasting = false;
                }
            }
        }
    }

    /// `x`, `y` in pixels x 16000.
    fn scroll_by(&mut self, x: i32, y: i32, out: &mut Vec<Act>) {
        let (x, y) = (self.scroll_rest.0 + x, self.scroll_rest.1 + y);
        let (px, py) = (x / 16000, y / 16000);
        self.scroll_rest = (x - px * 16000, y - py * 16000);
        if px != 0 || py != 0 {
            out.push(Act::Scroll(px, py));
        }
    }

    /// The fingers of one moment. `typing`: keys were pressed just now.
    pub fn frame(&mut self, now: u64, f: &Frame, typing: bool, c: Choices, out: &mut Vec<Act>) {
        self.tick(now, out);
        let dt = now.saturating_sub(self.last).clamp(4, 50) as i32;
        self.last = now;
        let before = self.down.iter().filter(|d| !d.palm).count();
        // who left, who came, who went where
        self.down.retain(|d| f.fingers.iter().any(|c| c.id == d.id));
        let mut step = Vec::new();
        for p in &f.fingers {
            match self.down.iter_mut().find(|d| d.id == p.id) {
                Some(d) => {
                    d.palm |= !p.sure;
                    let by = (p.x - d.at.0, p.y - d.at.1);
                    d.at = (p.x, p.y);
                    if !d.palm {
                        if length(d.from, d.at) > TAP_WAY as i64 {
                            self.moved = true;
                        }
                        let started = d.moved;
                        d.moved |= length(d.from, d.at) > START as i64;
                        // the way to the threshold is not made up for
                        step.push(if started { by } else { (0, 0) });
                    }
                }
                None => {
                    if self.down.is_empty() {
                        self.began = now;
                        self.peak = 0;
                        (self.moved, self.used, self.swiped) = (false, false, false);
                        self.coasting = false;
                        self.drag_armed = self.tapped_at != 0 && now.saturating_sub(self.tapped_at) < 250;
                    }
                    let palm = !p.sure || typing;
                    self.down.push(Down { id: p.id, from: (p.x, p.y), at: (p.x, p.y), palm, moved: false });
                    if !palm {
                        step.push((0, 0));
                    }
                }
            }
        }
        let n = step.len();
        if n != before {
            // another number of fingers begins something else
            if self.two == Two::Pinch && n != 2 {
                out.push(Act::Pinch(2, self.pinched()));
            }
            if before == 2 && n < 2 && self.two == Two::Scroll {
                self.coasting = self.velocity.0.abs().max(self.velocity.1.abs()) > 250 * 16;
            }
            self.two = Two::Undecided;
            for d in self.down.iter_mut() {
                (d.from, d.moved) = if n > before || before > 2 { (d.at, d.moved && n == 1) } else { (d.from, d.moved) };
            }
            let live: Vec<(i32, i32)> = self.down.iter().filter(|d| !d.palm).map(|d| d.at).collect();
            if n == 2 {
                self.apart = length(live[0], live[1]).max(1);
                self.centre = ((live[0].0 + live[1].0) / 2, (live[0].1 + live[1].1) / 2);
                self.velocity = (0, 0);
                self.scroll_rest = (0, 0);
            }
            if n >= 3 {
                self.centre = (live.iter().map(|p| p.0).sum::<i32>() / n as i32, live.iter().map(|p| p.1).sum::<i32>() / n as i32);
            }
        }
        self.peak = self.peak.max(n);

        // the pad itself pressed down: two fingers, or the corner = the right button
        let pressed = if !f.button {
            0
        } else if self.physical != 0 {
            self.physical
        } else {
            let corner = self.down.iter().any(|d| !d.palm && d.at.0 > self.size.0 / 2 && d.at.1 > self.size.1 * 84 / 100);
            if n >= 2 || corner { 2 } else { 1 }
        };
        if pressed != self.physical {
            self.physical = pressed;
            self.used = true;
            self.release_at = 0;
            self.buttons(pressed | self.drag as u8, out);
        }

        match n {
            0 => {
                if before > 0 || !self.used && self.peak > 0 {
                    self.lifted(now, c, out);
                }
                if self.down.is_empty() {
                    self.peak = 0;
                }
            }
            1 => self.point(step.iter().copied().next().unwrap_or((0, 0)), dt, c, out),
            // a button held down: whichever finger moves, drags
            _ if self.physical != 0 || self.drag => {
                let by = step.iter().copied().max_by_key(|s| s.0.abs() + s.1.abs()).unwrap_or((0, 0));
                self.point(by, dt, c, out);
            }
            2 => self.pair(dt, c, out),
            _ => self.three(n as i32, out),
        }
    }

    /// The last finger left.
    fn lifted(&mut self, now: u64, c: Choices, out: &mut Vec<Act>) {
        if self.drag {
            self.drag = false;
            self.buttons(self.physical, out);
        } else if c.tap && !self.used && !self.moved && now.saturating_sub(self.began) < TAP_MS {
            let b = match self.peak {
                1 => 1,
                2 => 2,
                3 => 4,
                _ => 0,
            };
            if b != 0 {
                if self.held != 0 {
                    // the click before is still down: a second one
                    self.buttons(0, out);
                }
                self.buttons(b, out);
                self.release_at = now + 30;
                self.tapped_at = if b == 1 { now } else { 0 };
                self.used = true;
                return;
            }
        }
        self.used = true;
        self.tapped_at = 0;
    }

    fn point(&mut self, by: (i32, i32), dt: i32, c: Choices, out: &mut Vec<Act>) {
        if by == (0, 0) {
            return;
        }
        if self.drag_armed && !self.drag && self.physical == 0 {
            // tapped, and down again: it takes what is under the pointer along
            self.drag = true;
            self.release_at = 0;
            self.buttons(1, out);
        }
        self.used = true;
        // the faster, the farther: px a millimetre (x 100)
        let mm_s = (length((0, 0), by) as i32 * 10 / dt).min(600);
        let gain = (500 + (mm_s - 25).max(0) * 5).min(2600) * (c.speed.clamp(1, 10) as i32 + 3) / 8;
        let (x, y) = (self.rest.0 + by.0 * gain, self.rest.1 + by.1 * gain);
        let (px, py) = (x / 10000, y / 10000);
        self.rest = (x - px * 10000, y - py * 10000);
        if px != 0 || py != 0 {
            out.push(Act::Move(px, py));
        }
    }

    fn pinched(&self) -> i32 {
        let live: Vec<(i32, i32)> = self.down.iter().filter(|d| !d.palm).map(|d| d.at).collect();
        match live[..] {
            [a, b] => (length(a, b) * 1000 / self.apart).clamp(50, 20000) as i32,
            _ => self.velocity.0.max(50),
        }
    }

    fn pair(&mut self, dt: i32, c: Choices, out: &mut Vec<Act>) {
        let live: Vec<Down> = self.down.iter().filter(|d| !d.palm).copied().collect();
        let [a, b] = live[..] else { return };
        let centre = ((a.at.0 + b.at.0) / 2, (a.at.1 + b.at.1) / 2);
        if self.two == Two::Undecided {
            let apart = (length(a.at, b.at) - self.apart).abs();
            let way = length(centre, self.centre);
            // apart or together, while the middle stays: a pinch
            if apart > 350 && apart > way * 3 / 2 {
                self.two = Two::Pinch;
                self.used = true;
                self.velocity = (1000, 0);
                out.push(Act::Pinch(0, 1000));
            } else if way > 100 && way * 3 / 2 >= apart {
                self.two = Two::Scroll;
                self.used = true;
                self.centre = centre;
            }
            return;
        }
        if self.two == Two::Pinch {
            let now = self.pinched();
            if now != self.velocity.0 {
                // remembered for the end, when one finger is gone
                self.velocity.0 = now;
                out.push(Act::Pinch(1, now));
            }
            return;
        }
        let (mut x, mut y) = (centre.0 - self.centre.0, centre.1 - self.centre.1);
        self.centre = centre;
        // mostly down is only down
        if x.abs() * 2 < y.abs() {
            x = 0;
        } else if y.abs() * 2 < x.abs() {
            y = 0;
        }
        if !c.natural {
            (x, y) = (-x, -y);
        }
        // 1/100 mm -> pixels x 16000
        let (x, y) = (x * SCROLL_PX * 160, y * SCROLL_PX * 160);
        let v = |old: i32, by: i32| (old * 2 + by / dt * 3) / 5;
        self.velocity = (v(self.velocity.0, x), v(self.velocity.1, y));
        self.scroll_by(x, y, out);
    }

    fn three(&mut self, n: i32, out: &mut Vec<Act>) {
        if self.swiped {
            return;
        }
        let sum = self.down.iter().filter(|d| !d.palm).fold((0, 0), |s, d| (s.0 + d.at.0, s.1 + d.at.1));
        let by = (sum.0 / n - self.centre.0, sum.1 / n - self.centre.1);
        if by.0.abs().max(by.1.abs()) > 1200 {
            (self.swiped, self.used) = (true, true);
            out.push(Act::Swipe(if by.0.abs() > by.1.abs() { by.0.signum() } else { -2 * by.1.signum() }));
        }
    }
}

// --- the pad of this machine ----------------------------------------------------------

static CHOICES: AtomicU32 = AtomicU32::new(pack(Choices::DEFAULT));
const CONFIG: &str = "/disk/TOUCHPAD.CFG";
/// What was found, for the shell.
static STATUS: Mutex<String> = Mutex::new(String::new());
static PRESENT: AtomicBool = AtomicBool::new(false);
/// Reports read, frames understood, errors on the bus.
pub static REPORTS: AtomicU64 = AtomicU64::new(0);
pub static FRAMES: AtomicU64 = AtomicU64::new(0);
pub static ERRORS: AtomicU64 = AtomicU64::new(0);
/// Until when (ms) the pad's other voice, a PS/2 mouse, is not listened to.
static MINE_UNTIL: AtomicU64 = AtomicU64::new(0);

const fn pack(c: Choices) -> u32 {
    c.tap as u32 | (c.natural as u32) << 1 | c.speed << 8
}

pub fn choices() -> Choices {
    let v = CHOICES.load(Ordering::Relaxed);
    Choices { tap: v & 1 != 0, natural: v & 2 != 0, speed: (v >> 8).clamp(1, 10) }
}

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

pub fn set_status(s: String) {
    crate::println!("[touchpad] {}", s);
    *STATUS.lock() = s;
}

pub fn set_present() {
    PRESENT.store(true, Ordering::Relaxed);
}

/// The same pad may also speak as a PS/2 mouse: not while its fingers are read
/// here.
pub fn owns_pointer() -> bool {
    PRESENT.load(Ordering::Relaxed) && now_ms() < MINE_UNTIL.load(Ordering::Relaxed)
}

/// The user wants the plain mouse instead (`touchpad off`): the way out when
/// the pad does not behave.
static OFF: AtomicBool = AtomicBool::new(false);

pub fn is_off() -> bool {
    OFF.load(Ordering::Relaxed)
}

/// Read `/disk/TOUCHPAD.CFG`.
pub fn load() {
    let Ok(data) = crate::vfs::read(CONFIG) else { return };
    let mut c = Choices::DEFAULT;
    for l in String::from_utf8_lossy(&data).lines() {
        match l.trim().split_once('=') {
            Some(("pad", v)) => OFF.store(v == "off", Ordering::Relaxed),
            Some(("tap", v)) => c.tap = v == "on",
            Some(("natural", v)) => c.natural = v == "on",
            Some(("speed", v)) => c.speed = v.parse().unwrap_or(5).clamp(1, 10),
            _ => {}
        }
    }
    CHOICES.store(pack(c), Ordering::Relaxed);
}

/// Do what the fingers said.
pub fn apply(acts: &[Act], held: &mut u8) {
    for a in acts {
        match *a {
            Act::Move(x, y) => crate::mouse::inject_relative(x as i64, y as i64, *held),
            Act::Buttons(b) => {
                *held = b;
                crate::mouse::inject_relative(0, 0, b);
            }
            Act::Scroll(x, y) => {
                crate::wm::scroll(x, y);
            }
            Act::Pinch(phase, by) => {
                crate::wm::pinch(phase, by);
            }
            Act::Swipe(2) => crate::keyboard::push_hotkey(crate::keyboard::Hotkey::Start),
            Act::Swipe(d) if d.abs() == 1 => {
                // the fingers push the desktop away: left = the next one
                let now = crate::wm::current_workspace() as i32;
                crate::wm::switch_workspace((now - d).clamp(0, 3) as u8);
            }
            Act::Swipe(_) => {}
        }
    }
    if !acts.is_empty() {
        // the desktop loop may be halted until the next tick
        crate::smp::wake_others();
    }
}

/// Reads the pad until the machine is switched off: a kernel task's body.
pub fn run<B: Bus>(mut pad: Pad<B>, wait: &dyn Fn(u64)) -> ! {
    let mut g = Gestures::new(pad.layout.size);
    let mut acts = Vec::new();
    let (mut held, mut failed, mut quiet) = (0u8, 0u32, 0u32);
    let (mut keys, mut key_at) = (crate::keyboard::pushed(), 0);
    set_status(format!("{} -- {}", "precision touch pad", pad.summary()));
    set_present();
    let mut resting = false;
    loop {
        let now = now_ms();
        // switched off, or it stopped answering: a mouse again
        if is_off() || failed > 25 {
            if !resting {
                resting = true;
                apply(&[Act::Buttons(0)], &mut held);
                MINE_UNTIL.store(0, Ordering::Relaxed);
                let _ = pad.set_mode(0);
                set_status(String::from(if is_off() { "off" } else { "does not answer any more, a mouse again" }));
                crate::println!("[touchpad] {}", STATUS.lock());
            }
            wait(500);
            if failed <= 25 && !is_off() && pad.set_mode(3).is_ok() {
                resting = false;
                g = Gestures::new(pad.layout.size);
                set_status(format!("{} -- {}", "precision touch pad", pad.summary()));
            }
            continue;
        }
        let k = crate::keyboard::pushed();
        if k != keys {
            (keys, key_at) = (k, now);
        }
        let typing = key_at != 0 && now - key_at < 350;
        // everything the pad has to say
        for _ in 0..12 {
            let mut more = false;
            match pad.poll(&mut more) {
                Ok(Some(f)) => {
                    failed = 0;
                    REPORTS.fetch_add(1, Ordering::Relaxed);
                    FRAMES.fetch_add(1, Ordering::Relaxed);
                    MINE_UNTIL.store(now + 300, Ordering::Relaxed);
                    g.frame(now_ms(), &f, typing, choices(), &mut acts);
                    quiet = 0;
                }
                Ok(None) => {
                    failed = 0;
                    if more {
                        REPORTS.fetch_add(1, Ordering::Relaxed);
                    }
                }
                Err(_) => {
                    ERRORS.fetch_add(1, Ordering::Relaxed);
                    failed += 1;
                    more = false;
                }
            }
            if !more {
                break;
            }
        }
        g.tick(now_ms(), &mut acts);
        apply(&acts, &mut held);
        acts.clear();
        quiet = quiet.saturating_add(1);
        // nobody touches it: look less often, and hardly when it does not answer
        wait(if failed > 20 {
            1000
        } else if g.is_busy() || quiet < 200 {
            8
        } else {
            30
        });
    }
}

/// Shell `touchpad`.
pub fn command(args: &[&str]) -> Vec<String> {
    let mut c = choices();
    let on = |s: &str| match s {
        "on" | "nyala" => Some(true),
        "off" | "mati" => Some(false),
        _ => None,
    };
    if args == ["--raw"] {
        // for Pengaturan
        let b = |b: bool| if b { "on" } else { "off" };
        return alloc::vec![format!("pad={}", STATUS.lock()), format!("tap={}", b(c.tap)), format!("natural={}", b(c.natural)), format!("speed={}", c.speed)];
    }
    let was_off = is_off();
    let changed = match args {
        [v] if on(v).is_some() => on(v).map(|v| OFF.store(!v, Ordering::Relaxed)),
        ["tap" | "ketuk", v] => on(v).map(|v| c.tap = v),
        ["natural" | "alami", v] => on(v).map(|v| c.natural = v),
        ["speed" | "laju", v] => v.parse::<u32>().ok().filter(|v| (1..=10).contains(v)).map(|v| c.speed = v),
        [] | ["status"] => None,
        _ => return alloc::vec![String::from("touchpad: touchpad [on|off] [tap on|off] [natural on|off] [speed 1-10]")],
    };
    if changed.is_some() {
        CHOICES.store(pack(c), Ordering::Relaxed);
        let yes = |b: bool| if b { "on" } else { "off" };
        let text = format!("pad={}\ntap={}\nnatural={}\nspeed={}\n", yes(!is_off()), yes(c.tap), yes(c.natural), c.speed);
        let _ = crate::vfs::write(CONFIG, text.as_bytes());
        if is_off() && !was_off {
            return alloc::vec![String::from("touchpad: dimatikan, kembali sebagai mouse biasa. Kalau penunjuk belum bergerak, mulai ulang komputernya (restart).")];
        }
        if was_off && !is_off() && !PRESENT.load(Ordering::Relaxed) {
            return alloc::vec![String::from("touchpad: nyala setelah komputer dimulai ulang")];
        }
    } else if args.len() > 1 {
        return alloc::vec![String::from("touchpad: on, off, atau angka 1-10")];
    }
    let s = STATUS.lock().clone();
    alloc::vec![
        format!("touchpad: {}", if s.is_empty() { "tidak ada touchpad presisi (yang lama tetap jalan sebagai mouse)" } else { &s }),
        format!("  ketuk = klik {}, gulir mengikuti jari {}, laju {}", if c.tap { "on" } else { "off" }, if c.natural { "on" } else { "off" }, c.speed),
        format!("  laporan {}, bingkai {}, galat {}", REPORTS.load(Ordering::Relaxed), FRAMES.load(Ordering::Relaxed), ERRORS.load(Ordering::Relaxed)),
    ]
}

// --- self-test ------------------------------------------------------------------------

/// A pad in memory: the registers of HID over I2C, a descriptor with two
/// fingers a report, and reports to hand out.
#[derive(Default)]
struct Fake {
    log: Vec<Vec<u8>>,
    reports: Vec<Vec<u8>>,
}

/// 100.00 x 60.00 mm, coordinates 0..4000 x 0..2400, two fingers a report:
/// confidence + tip + id (8 bits), x and y (16 bits each); then the count, the
/// button. Feature 3: input mode; feature 5: surface and button switch.
const FAKE_FINGER: [u8; 59] = [
    0x05, 0x0D, 0x09, 0x22, 0xA1, 0x02, 0x15, 0x00, 0x25, 0x01, 0x09, 0x47, 0x09, 0x42, 0x95, 0x02, 0x75, 0x01, 0x81, 0x02, 0x95, 0x01, 0x75, 0x06,
    0x25, 0x05, 0x09, 0x51, 0x81, 0x02, 0x05, 0x01, 0x26, 0xA0, 0x0F, 0x75, 0x10, 0x55, 0x0E, 0x65, 0x11, 0x09, 0x30, 0x46, 0xE8, 0x03, 0x81, 0x02,
    0x46, 0x58, 0x02, 0x26, 0x60, 0x09, 0x09, 0x31, 0x81, 0x02, 0xC0,
];

fn fake_descriptor() -> Vec<u8> {
    // a mouse first, as such pads have one
    let mut d = alloc::vec![
        0x05, 0x01, 0x09, 0x02, 0xA1, 0x01, 0x85, 0x02, 0x09, 0x01, 0xA1, 0x00, 0x05, 0x09, 0x19, 0x01, 0x29, 0x02, 0x15, 0x00, 0x25, 0x01, 0x75, 0x01,
        0x95, 0x08, 0x81, 0x02, 0x05, 0x01, 0x09, 0x30, 0x09, 0x31, 0x15, 0x81, 0x25, 0x7F, 0x75, 0x08, 0x95, 0x02, 0x81, 0x06, 0xC0, 0xC0,
        0x05, 0x0D, 0x09, 0x05, 0xA1, 0x01, 0x85, 0x04,
    ];
    d.extend_from_slice(&FAKE_FINGER);
    d.extend_from_slice(&FAKE_FINGER);
    d.extend_from_slice(&[
        0x05, 0x0D, 0x09, 0x54, 0x25, 0x05, 0x95, 0x01, 0x75, 0x08, 0x81, 0x02, // contact count
        0x05, 0x09, 0x09, 0x01, 0x25, 0x01, 0x75, 0x01, 0x95, 0x01, 0x81, 0x02, 0x95, 0x07, 0x81, 0x03, // the button
        0xC0, // the touch pad
        0x05, 0x0D, 0x09, 0x0E, 0xA1, 0x01, 0x85, 0x03, 0x09, 0x22, 0xA1, 0x02, 0x09, 0x52, 0x15, 0x00, 0x25, 0x0A, 0x75, 0x08, 0x95, 0x01, 0xB1, 0x02, 0xC0,
        0x09, 0x22, 0xA1, 0x00, 0x85, 0x05, 0x09, 0x57, 0x09, 0x58, 0x75, 0x01, 0x95, 0x02, 0x25, 0x01, 0xB1, 0x02, 0x95, 0x06, 0xB1, 0x03, 0xC0, 0xC0,
    ]);
    d
}

impl Bus for &mut Fake {
    fn transfer(&mut self, out: &[u8], into: &mut [u8]) -> Result<(), &'static str> {
        into.fill(0);
        let mut give = |from: &[u8]| {
            let n = from.len().min(into.len());
            into[..n].copy_from_slice(&from[..n]);
        };
        match out {
            [] => {
                if !self.reports.is_empty() {
                    give(&self.reports.remove(0));
                }
            }
            [0x20, 0] => {
                let n = fake_descriptor().len() as u16;
                let mut h = Vec::new();
                for w in [30u16, 0x0100, n, 0x21, 0x24, 15, 0x25, 0, 0x22, 0x23, 0x044E, 0x1212, 1, 0, 0] {
                    h.extend_from_slice(&w.to_le_bytes());
                }
                give(&h);
            }
            [0x21, 0] => give(&fake_descriptor()),
            [0x22, 0, ..] => self.log.push(Vec::from(out)),
            _ => return Err("no such register"),
        }
        Ok(())
    }
}

/// A report: fingers (id, x, y) in the pad's units, the frame's count, the button.
fn fake_report(fingers: &[(u8, u16, u16)], count: u8, button: bool, sure: bool) -> Vec<u8> {
    let mut r = alloc::vec![0u8, 0, 4];
    for i in 0..2 {
        let f = fingers.get(i);
        r.push(f.map_or(0, |f| f.0 << 2 | 2 | sure as u8));
        r.extend_from_slice(&f.map_or(0, |f| f.1).to_le_bytes());
        r.extend_from_slice(&f.map_or(0, |f| f.2).to_le_bytes());
    }
    r.push(count);
    r.push(button as u8);
    r[0] = r.len() as u8;
    r
}

/// Every kernel: the protocol, the descriptor and the gestures on a pad in
/// memory -> `MILESTONE: TOUCHPAD OK`.
pub fn self_test() -> bool {
    match check() {
        Ok(n) => {
            crate::println!("MILESTONE: TOUCHPAD OK ({} checks: HID over I2C, taps, drag, two-finger scroll and pinch, three-finger swipe, palms)", n);
            true
        }
        Err(e) => {
            crate::println!("[touchpad] self-test FAILED: {}", e);
            false
        }
    }
}

fn check() -> Result<u32, String> {
    let mut checks = 0;
    let mut ok = |c: bool, what: &str| {
        checks += 1;
        if c { Ok(()) } else { Err(String::from(what)) }
    };
    let mut fake = Fake::default();
    let mut pad = Pad::attach(&mut fake, 0x20, &|_| {}).map_err(|e| e.1)?;
    ok(pad.layout.fingers.len() == 2 && pad.layout.report == 4 && pad.layout.size == (10000, 6000) && pad.layout.max == (4000, 2400), "report layout")?;
    let told = pad.bus.log.clone();
    ok(
        told[..2] == [alloc::vec![0x22, 0, 0, 8], alloc::vec![0x22, 0, 0, 1]]
            && told[2..] == [alloc::vec![0x22, 0, 0x33, 3, 0x23, 0, 4, 0, 3, 3], alloc::vec![0x22, 0, 0x35, 3, 0x23, 0, 4, 0, 5, 3]],
        "power, reset, input mode",
    )?;
    // three fingers take two reports; the mouse's own report is none of ours
    pad.bus.reports = alloc::vec![
        alloc::vec![6, 0, 2, 0, 1, 1],
        fake_report(&[(0, 400, 240), (1, 800, 240)], 3, false, true),
        fake_report(&[(2, 1200, 240)], 0, false, true),
    ];
    let mut more = false;
    let first = pad.poll(&mut more)?;
    let second = pad.poll(&mut more)?;
    let third = pad.poll(&mut more)?;
    ok(first.is_none() && second.is_none() && third.as_ref().is_some_and(|f| f.fingers.len() == 3 && f.fingers[2].x == 3000 && f.fingers[2].y == 600), "a frame in two reports")?;
    ok(pad.poll(&mut more)?.is_none() && !more, "nothing more to say")?;
    pad.set_mode(0)?;
    ok(pad.bus.log[4..] == [alloc::vec![0x22, 0, 0x33, 3, 0x23, 0, 4, 0, 3, 0], alloc::vec![0x22, 0, 0x35, 3, 0x23, 0, 4, 0, 5, 3]], "a mouse again")?;

    // --- gestures: every step is 10 ms
    let c = Choices::DEFAULT;
    struct Run {
        g: Gestures,
        t: u64,
    }
    impl Run {
        fn new() -> Run {
            Run { g: Gestures::new((10000, 6000)), t: 1000 }
        }
        fn step(&mut self, fingers: &[(i32, i32)], button: bool, sure: bool, typing: bool, c: Choices) -> Vec<Act> {
            self.t += 10;
            let mut out = Vec::new();
            let fingers = fingers.iter().enumerate().map(|(i, p)| Contact { id: i as u32, x: p.0, y: p.1, sure }).collect();
            self.g.frame(self.t, &Frame { fingers, button }, typing, c, &mut out);
            out
        }
        fn rest(&mut self, ms: u64) -> Vec<Act> {
            let mut out = Vec::new();
            for _ in 0..ms / 10 {
                self.t += 10;
                self.g.tick(self.t, &mut out);
            }
            out
        }
    }
    let moved = |a: &[Act]| a.iter().fold((0, 0), |s, a| if let Act::Move(x, y) = a { (s.0 + x, s.1 + y) } else { s });
    let scrolled = |a: &[Act]| a.iter().fold((0, 0), |s, a| if let Act::Scroll(x, y) = a { (s.0 + x, s.1 + y) } else { s });

    // one finger, 20 mm to the right in 200 ms, then the same way in 2 s
    let way = |steps: i32| {
        let mut r = Run::new();
        let mut a = Vec::new();
        for i in 0..=steps {
            a.extend(r.step(&[(2000 + 2000 * i / steps, 3000)], false, true, false, c));
        }
        a.extend(r.step(&[], false, true, false, c));
        a.extend(r.rest(100));
        (moved(&a), a.iter().any(|a| matches!(a, Act::Buttons(_))))
    };
    let (quick, slow) = (way(20), way(200));
    ok(quick.0 .0 > 150 && quick.0 .1 == 0 && !quick.1, "one finger moves the pointer")?;
    ok(slow.0 .0 > 60 && slow.0 .0 < quick.0 .0, "slowly = exactly")?;

    // taps: one finger left, two right, three in the middle
    for (n, b) in [(1usize, 1u8), (2, 2), (3, 4)] {
        let mut r = Run::new();
        let at: Vec<(i32, i32)> = (0..n as i32).map(|i| (3000 + 1500 * i, 3000)).collect();
        let mut a = Vec::new();
        for _ in 0..5 {
            a.extend(r.step(&at, false, true, false, c));
        }
        a.extend(r.step(&[], false, true, false, c));
        a.extend(r.rest(60));
        ok(a == [Act::Buttons(b), Act::Buttons(0)], "a tap")?;
        // the choice is respected
        let mut r = Run::new();
        let mut a = r.step(&at, false, true, false, Choices { tap: false, ..c });
        a.extend(r.step(&[], false, true, false, Choices { tap: false, ..c }));
        ok(a.is_empty(), "taps switched off")?;
    }
    // a tap, and the finger back at once: it drags until it leaves
    let mut r = Run::new();
    let mut a = r.step(&[(5000, 3000)], false, true, false, c);
    a.extend(r.step(&[], false, true, false, c));
    a.extend(r.rest(80));
    for i in 0..10 {
        a.extend(r.step(&[(5000 + 100 * i, 3000)], false, true, false, c));
    }
    let holding = r.g.held == 1;
    a.extend(r.step(&[], false, true, false, c));
    let b: Vec<Act> = a.iter().copied().filter(|a| matches!(a, Act::Buttons(_))).collect();
    ok(holding && b == [Act::Buttons(1), Act::Buttons(0), Act::Buttons(1), Act::Buttons(0)] && moved(&a).0 > 20, "tap and drag")?;

    // two fingers down 20 mm: the content follows, and coasts
    let run_two = |c: Choices| {
        let mut r = Run::new();
        let mut a = Vec::new();
        for i in 0..=20 {
            a.extend(r.step(&[(4000, 1000 + 100 * i), (6000, 1000 + 100 * i)], false, true, false, c));
        }
        let while_down = scrolled(&a);
        a.clear();
        a.extend(r.step(&[], false, true, false, c));
        a.extend(r.rest(3000));
        (while_down, scrolled(&a), r.g.is_busy(), a.iter().any(|a| matches!(a, Act::Buttons(_) | Act::Move(..))))
    };
    let (by, after, busy, other) = run_two(c);
    ok(by.0 == 0 && (180..=225).contains(&by.1), "two fingers scroll")?;
    ok(after.1 > 60 && !busy && !other, "a flick coasts and ends")?;
    let turned = run_two(Choices { natural: false, ..c });
    ok(turned.0 .1 == -by.1, "the other direction")?;

    // apart from 20 to 40 mm
    let mut r = Run::new();
    let mut a = Vec::new();
    for i in 0..=20 {
        a.extend(r.step(&[(4000 - 50 * i, 3000), (6000 + 50 * i, 3000)], false, true, false, c));
    }
    a.extend(r.step(&[(3000, 3000)], false, true, false, c));
    a.extend(r.step(&[], false, true, false, c));
    ok(
        a.first() == Some(&Act::Pinch(0, 1000)) && a.last() == Some(&Act::Pinch(2, 2000)) && a.iter().all(|a| matches!(a, Act::Pinch(..))),
        "a pinch",
    )?;

    // three to the left: the next workspace, once
    let mut r = Run::new();
    let mut a = Vec::new();
    for i in 0..=20 {
        let x = -100 * i;
        a.extend(r.step(&[(4000 + x, 3000), (5500 + x, 3000), (7000 + x, 3000)], false, true, false, c));
    }
    a.extend(r.step(&[], false, true, false, c));
    ok(a == [Act::Swipe(-1)], "three fingers swipe")?;

    // the pad pressed: left, two fingers right, the corner right
    for (at, b) in [(&[(3000, 3000)][..], 1u8), (&[(3000, 3000), (5000, 3000)][..], 2), (&[(8000, 5600)][..], 2)] {
        let mut r = Run::new();
        let mut a = r.step(at, false, true, false, c);
        a.extend(r.step(at, true, true, false, c));
        a.extend(r.step(at, true, true, false, c));
        a.extend(r.step(at, false, true, false, c));
        a.extend(r.step(&[], false, true, false, c));
        ok(a == [Act::Buttons(b), Act::Buttons(0)], "the button")?;
    }
    // a palm, and a hand that brushes the pad while typing
    for (sure, typing) in [(false, false), (true, true)] {
        let mut r = Run::new();
        let mut a = Vec::new();
        for i in 0..10 {
            a.extend(r.step(&[(3000 + 100 * i, 3000)], false, sure, typing, c));
        }
        a.extend(r.step(&[], false, sure, false, c));
        ok(a.is_empty(), "palms do nothing")?;
    }
    Ok(checks)
}
