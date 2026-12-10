//! On-screen keyboard (Sulur S2): the model -- layouts, layers, shift / caps,
//! the key under a point, the TV focus -- plus the policy of when it shows and
//! the queue of remote/d-pad keys it takes while it has the focus. Drawing,
//! pointer routing and the self-test live in `wm.rs`, which owns the screen.
//!
//! A program asks for text input with `WIN_CTL TEXT_INPUT` (mode text /
//! number / email / password / URL, 0 = none); the keyboard shows while the
//! focused window asks and the policy says so (automatic: not on a desktop
//! that has never been touched). What it types goes into the ordinary
//! keyboard queue, so KEY_READ programs and the terminal need nothing new.

use alloc::collections::VecDeque;
use alloc::vec::Vec;
use bz_abi::text_input as ti;
use core::sync::atomic::{AtomicBool, AtomicU8, Ordering};
use spin::Mutex;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Act {
    Char(char),
    Shift,
    /// Switch to a layer (0 letters, 1 symbols, 2 more symbols).
    Layer(u8),
    Back,
    Enter,
    Space,
    Hide,
}

/// One key: what it does and its width in half key units (2 = a letter key;
/// every row of a layer is 20 half units wide or centred in them).
#[derive(Clone, Copy)]
pub struct Key {
    pub act: Act,
    pub w: u8,
}

const fn c(ch: char) -> Key {
    Key { act: Act::Char(ch), w: 2 }
}
const fn k(act: Act, w: u8) -> Key {
    Key { act, w }
}

const BOTTOM_TO_SYM: [Key; 6] = [k(Act::Layer(1), 3), c(','), k(Act::Space, 8), c('.'), k(Act::Enter, 3), k(Act::Hide, 2)];
const BOTTOM_TO_ABC: [Key; 6] = [k(Act::Layer(0), 3), c(','), k(Act::Space, 8), c('.'), k(Act::Enter, 3), k(Act::Hide, 2)];

const LETTERS: [&[Key]; 4] = [
    &[c('q'), c('w'), c('e'), c('r'), c('t'), c('y'), c('u'), c('i'), c('o'), c('p')],
    &[c('a'), c('s'), c('d'), c('f'), c('g'), c('h'), c('j'), c('k'), c('l')],
    &[k(Act::Shift, 3), c('z'), c('x'), c('c'), c('v'), c('b'), c('n'), c('m'), k(Act::Back, 3)],
    &BOTTOM_TO_SYM,
];
const SYMBOLS: [&[Key]; 4] = [
    &[c('1'), c('2'), c('3'), c('4'), c('5'), c('6'), c('7'), c('8'), c('9'), c('0')],
    &[c('@'), c('#'), c('$'), c('_'), c('&'), c('-'), c('+'), c('('), c(')'), c('/')],
    &[k(Act::Layer(2), 3), c('*'), c('"'), c('\''), c(':'), c(';'), c('!'), c('?'), k(Act::Back, 3)],
    &BOTTOM_TO_ABC,
];
const SYMBOLS2: [&[Key]; 4] = [
    &[c('~'), c('`'), c('|'), c('\\'), c('^'), c('%'), c('{'), c('}'), c('['), c(']')],
    &[c('<'), c('>'), c('='), c('@'), c('#'), c('$'), c('_'), c('&'), c('-'), c('+')],
    &[k(Act::Layer(1), 3), c('*'), c('"'), c('\''), c(':'), c(';'), c('!'), c('?'), k(Act::Back, 3)],
    &BOTTOM_TO_ABC,
];
/// The number pad (mode NUMBER): four wide columns.
const NUMPAD: [&[Key]; 4] = [
    &[k(Act::Char('1'), 5), k(Act::Char('2'), 5), k(Act::Char('3'), 5), k(Act::Back, 5)],
    &[k(Act::Char('4'), 5), k(Act::Char('5'), 5), k(Act::Char('6'), 5), k(Act::Enter, 5)],
    &[k(Act::Char('7'), 5), k(Act::Char('8'), 5), k(Act::Char('9'), 5), k(Act::Hide, 5)],
    &[k(Act::Char('-'), 5), k(Act::Char('0'), 5), k(Act::Char('.'), 5), k(Act::Char(','), 5)],
];
pub const NUMPAD_LAYER: u8 = 3;

/// What a press produced.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Out {
    Type(char),
    Hide,
}

/// Rectangle (x, y, w, h).
pub type Rect = (i32, i32, i32, i32);

#[derive(Clone)]
pub struct Osk {
    pub mode: u64,
    pub layer: u8,
    /// 0 off, 1 the next letter only, 2 caps lock.
    pub shift: u8,
    /// Remote / d-pad mode: a focused key moved with the arrows.
    pub tv: bool,
    pub sel: (usize, usize),
    /// The key just pressed and when (frame), for the pop-up preview.
    pub pressed: Option<((usize, usize), u64)>,
    /// A letter key held down since (tick): after `HOLD_TICKS` its accents show.
    pub hold: Option<((usize, usize), u64)>,
    /// The accent bar of this key is open (upper case when the letter typed was).
    pub accent: Option<((usize, usize), bool)>,
}

/// How long a letter is held before its accents show (PIT ticks, ~0.5 s).
pub const HOLD_TICKS: u64 = 9;

/// The accented letters a held key offers (Indonesian loan words and the
/// common European ones). Empty = the key has none.
pub fn accents(base: char) -> &'static [char] {
    match base {
        'a' => &['\u{e0}', '\u{e1}', '\u{e2}', '\u{e4}', '\u{e3}', '\u{e5}', '\u{e6}'],
        'e' => &['\u{e8}', '\u{e9}', '\u{ea}', '\u{eb}'],
        'i' => &['\u{ec}', '\u{ed}', '\u{ee}', '\u{ef}'],
        'o' => &['\u{f2}', '\u{f3}', '\u{f4}', '\u{f6}', '\u{f5}', '\u{f8}', '\u{153}'],
        'u' => &['\u{f9}', '\u{fa}', '\u{fb}', '\u{fc}'],
        'c' => &['\u{e7}'],
        'n' => &['\u{f1}'],
        's' => &['\u{df}'],
        'y' => &['\u{fd}', '\u{ff}'],
        _ => &[],
    }
}

impl Osk {
    pub fn new(mode: u64, tv: bool) -> Osk {
        let mut o = Osk { mode: ti::NONE, layer: 0, shift: 0, tv, sel: (0, 0), pressed: None, hold: None, accent: None };
        o.set_mode(mode);
        o
    }

    /// A new request: number mode opens the number pad, the rest the letters.
    pub fn set_mode(&mut self, mode: u64) {
        if mode != self.mode {
            self.mode = mode;
            self.layer = if mode == ti::NUMBER { NUMPAD_LAYER } else { 0 };
            self.shift = 0;
            self.sel = (0, 0);
        }
    }

    pub fn rows(&self) -> &'static [&'static [Key]; 4] {
        match self.layer {
            1 => &SYMBOLS,
            2 => &SYMBOLS2,
            NUMPAD_LAYER => &NUMPAD,
            _ => &LETTERS,
        }
    }

    /// The character a Char key types now (shift, and the ',' key is '@' for
    /// e-mail and '/' for a URL on the letter layer).
    pub fn char_of(&self, ch: char) -> char {
        if self.layer == 0 && ch == ',' {
            match self.mode {
                ti::EMAIL => return '@',
                ti::URL => return '/',
                _ => {}
            }
        }
        if self.shift > 0 && ch.is_ascii_lowercase() {
            ch.to_ascii_uppercase()
        } else {
            ch
        }
    }

    pub fn press(&mut self, (row, col): (usize, usize), frame: u64) -> Option<Out> {
        let key = *self.rows().get(row)?.get(col)?;
        self.pressed = Some(((row, col), frame));
        if self.tv {
            self.sel = (row, col);
        }
        self.accent = None;
        self.hold = None;
        Some(match key.act {
            Act::Char(ch) => {
                let t = self.char_of(ch);
                if !accents(ch).is_empty() && !self.tv && self.mode != ti::PASSWORD {
                    self.hold = Some(((row, col), frame));
                }
                if self.shift == 1 && ch.is_ascii_alphabetic() {
                    self.shift = 0;
                }
                Out::Type(t)
            }
            Act::Shift => {
                self.shift = (self.shift + 1) % 3;
                return None;
            }
            Act::Layer(l) => {
                self.layer = l;
                self.shift = 0;
                self.sel = (self.sel.0.min(3), 0);
                self.clamp_sel();
                return None;
            }
            Act::Back => Out::Type('\u{8}'),
            Act::Enter => Out::Type('\n'),
            Act::Space => Out::Type(' '),
            Act::Hide => Out::Hide,
        })
    }

    fn clamp_sel(&mut self) {
        let rows = self.rows();
        self.sel.0 = self.sel.0.min(rows.len() - 1);
        self.sel.1 = self.sel.1.min(rows[self.sel.0].len() - 1);
    }

    /// Move the TV focus: 0 up, 1 down, 2 left, 3 right (wrapping in a row;
    /// up / down go to the key nearest the current one's centre).
    pub fn nav(&mut self, dir: u8, sw: i32, sh: i32) {
        self.clamp_sel();
        let rows = self.rows();
        let (r, col) = self.sel;
        match dir {
            2 => self.sel.1 = if col == 0 { rows[r].len() - 1 } else { col - 1 },
            3 => self.sel.1 = (col + 1) % rows[r].len(),
            0 | 1 => {
                let nr = if dir == 0 { if r == 0 { rows.len() - 1 } else { r - 1 } } else { (r + 1) % rows.len() };
                let keys = self.keys(sw, sh);
                let cx = keys.iter().find(|(_, p)| *p == (r, col)).map_or(0, |(k, _)| k.0 + k.2 / 2);
                let best = keys
                    .iter()
                    .filter(|(_, p)| p.0 == nr)
                    .min_by_key(|(k, _)| (k.0 + k.2 / 2 - cx).abs())
                    .map_or(0, |(_, p)| p.1);
                self.sel = (nr, best);
            }
            _ => {}
        }
    }

    /// The panel on a screen of `sw` x `sh`: full width up to 960 px, at the
    /// bottom; key height ~9 % of the screen height (36..64 px). One-handed
    /// (`hand()` 1 left / 2 right, screens under 960 px wide): 3/4 of the
    /// width against that side, the rest is the `side` strip.
    pub fn panel(sw: i32, sh: i32) -> Rect {
        let key_h = (sh * 9 / 100).clamp(36, 64);
        let h = 4 * key_h + 5 * GAP + TOP;
        match hand() {
            1 if sw < 960 => (0, sh - h, sw * 3 / 4, h),
            2 if sw < 960 => (sw - sw * 3 / 4, sh - h, sw * 3 / 4, h),
            _ => {
                let w = sw.min(960);
                ((sw - w) / 2, sh - h, w, h)
            }
        }
    }

    /// One-handed: the strip beside the keyboard (its upper half moves the
    /// keyboard to the other side, the lower half makes it full width).
    pub fn side(sw: i32, sh: i32) -> Option<Rect> {
        let (px, py, pw, ph) = Self::panel(sw, sh);
        match hand() {
            1 if sw < 960 => Some((px + pw, py, sw - pw, ph)),
            2 if sw < 960 => Some((0, py, px, ph)),
            _ => None,
        }
    }

    /// The open accent bar: one cell per accent in a row above the held key,
    /// kept on screen. Each with the character it types.
    pub fn accent_keys(&self, sw: i32, sh: i32) -> Vec<(Rect, char)> {
        let Some((pos, upper)) = self.accent else { return Vec::new() };
        let Some(&((kx, ky, kw, kh), _)) = self.keys(sw, sh).iter().find(|(_, p)| *p == pos) else { return Vec::new() };
        let Act::Char(base) = self.rows()[pos.0][pos.1].act else { return Vec::new() };
        let list = accents(base);
        let cw = kw.max(36);
        let total = list.len() as i32 * cw;
        let x0 = (kx + kw / 2 - total / 2).clamp(0, (sw - total).max(0));
        let y = (ky - kh - GAP).max(0);
        list.iter()
            .enumerate()
            .map(|(i, &c)| {
                let c = if upper { c.to_uppercase().next().unwrap_or(c) } else { c };
                ((x0 + i as i32 * cw, y, cw, kh), c)
            })
            .collect()
    }

    /// The held key turned into its accent bar (the desktop loop calls this
    /// while the pointer is still down on it). True = it opened.
    pub fn hold_check(&mut self, now: u64, still_on: bool) -> bool {
        let Some((pos, t)) = self.hold else { return false };
        if !still_on {
            self.hold = None;
            return false;
        }
        if now < t + HOLD_TICKS {
            return false;
        }
        self.hold = None;
        let Act::Char(base) = self.rows()[pos.0][pos.1].act else { return false };
        let upper = self.char_of(base).is_uppercase() || self.shift == 2;
        self.accent = Some((pos, upper));
        true
    }

    /// Every key's rectangle with its (row, column).
    pub fn keys(&self, sw: i32, sh: i32) -> Vec<(Rect, (usize, usize))> {
        let (px, py, pw, ph) = Self::panel(sw, sh);
        let key_h = (ph - TOP - 5 * GAP) / 4;
        let inner = pw - 2 * GAP;
        let mut out = Vec::new();
        for (r, row) in self.rows().iter().enumerate() {
            let total: i32 = row.iter().map(|k| k.w as i32).sum();
            let mut x = px + GAP + (20 - total) * inner / 40;
            let y = py + TOP + GAP + r as i32 * (key_h + GAP);
            for (col, key) in row.iter().enumerate() {
                let w = key.w as i32 * inner / 20;
                out.push(((x + GAP / 2, y, w - GAP, key_h), (r, col)));
                x += w;
            }
        }
        out
    }

    pub fn hit(&self, sw: i32, sh: i32, x: i32, y: i32) -> Option<(usize, usize)> {
        self.keys(sw, sh).into_iter().find(|((kx, ky, kw, kh), _)| x >= *kx && x < kx + kw && y >= *ky && y < ky + kh).map(|(_, p)| p)
    }

    /// Where a Char key typing `ch` is on the current layer (self-tests).
    pub fn find(&self, act: Act) -> Option<(usize, usize)> {
        for (r, row) in self.rows().iter().enumerate() {
            if let Some(col) = row.iter().position(|k| k.act == act) {
                return Some((r, col));
            }
        }
        None
    }
}

/// Gap between keys and the strip above the first row (the grab handle).
pub const GAP: i32 = 6;
pub const TOP: i32 = 20;

// ---- policy: 0 automatic, 1 always, 2 never (setting OSK)

static POLICY: AtomicU8 = AtomicU8::new(0);

/// One-handed keyboard: 0 off, 1 left, 2 right (setting OSK_HAND).
static HAND: AtomicU8 = AtomicU8::new(0);

pub fn hand() -> u8 {
    HAND.load(Ordering::Relaxed)
}

pub fn set_hand(h: u8) -> bool {
    if h > 2 {
        return false;
    }
    HAND.store(h, Ordering::Relaxed);
    true
}

pub fn policy() -> u8 {
    POLICY.load(Ordering::Relaxed)
}

pub fn set_policy(p: u8) -> bool {
    if p > 2 {
        return false;
    }
    POLICY.store(p, Ordering::Relaxed);
    true
}

/// Show for a text request? Automatic = any device that is not a desktop, or
/// a desktop that has seen a touch screen.
pub fn wanted() -> bool {
    match policy() {
        1 => true,
        2 => false,
        _ => crate::device::class() != crate::device::Class::Desktop || crate::device::has_touch(),
    }
}

/// TV / remote layout: a focus moved with the arrows (a TV, or a device with
/// neither a pointer nor touch).
pub fn tv_mode() -> bool {
    TV_FORCE.load(Ordering::Relaxed) || crate::device::class() == crate::device::Class::Tv
}

static TV_FORCE: AtomicBool = AtomicBool::new(false);

/// Self-tests: the TV layout on any device.
pub fn force_tv(on: bool) {
    TV_FORCE.store(on, Ordering::Relaxed);
}

/// Boot self-test (wm::osk_self_test) -> `MILESTONE: OSK OK`.
pub fn self_test() {
    match crate::wm::osk_self_test() {
        Ok(s) => crate::println!("[kernel] MILESTONE: OSK OK (on-screen keyboard: letters, shift, symbols, e-mail and number layouts, held-letter accents, one-handed, the window lifted above it or shortened, hide, TV remote; {})", s),
        Err(e) => crate::println!("[osk] self-test FAILED: {}", e),
    }
}

// ---- remote keys taken while a TV keyboard is up: arrows, OK, Back

static CAPTURE: AtomicBool = AtomicBool::new(false);
static NAV: Mutex<VecDeque<char>> = Mutex::new(VecDeque::new());

/// The window manager says whether a TV-mode keyboard is showing.
pub fn set_capture(on: bool) {
    CAPTURE.store(on, Ordering::Relaxed);
    if !on {
        crate::arch::cpu::without_interrupts(|| NAV.lock().clear());
    }
}

/// From `keyboard::push` (IRQ context too): keep a remote key for the
/// keyboard instead of the focused program. True = taken.
pub fn capture(c: char) -> bool {
    if !CAPTURE.load(Ordering::Relaxed) {
        return false;
    }
    let taken = matches!(c, '\u{F700}'..='\u{F703}' | '\n' | '\u{1b}');
    if taken {
        let mut q = NAV.lock();
        if q.len() < 32 {
            q.push_back(c);
        }
    }
    taken
}

/// Next remote key for the keyboard (desktop loop).
pub fn take_nav() -> Option<char> {
    crate::arch::cpu::without_interrupts(|| NAV.lock().pop_front())
}

pub fn mode_name(m: u64) -> &'static str {
    match m {
        ti::TEXT => "teks",
        ti::NUMBER => "angka",
        ti::EMAIL => "email",
        ti::PASSWORD => "sandi",
        ti::URL => "url",
        _ => "-",
    }
}

/// Shell `osk [auto|on|off]`: the policy, and what shows now.
pub fn command(args: &[&str]) -> Vec<alloc::string::String> {
    use alloc::format;
    let names = ["otomatis", "selalu", "tidak pernah"];
    let hands = ["mati", "kiri", "kanan"];
    if args.first() == Some(&"hand") || args.first() == Some(&"tangan") {
        let h = match args.get(1).copied() {
            Some("left" | "kiri") => 1,
            Some("right" | "kanan") => 2,
            Some("off" | "mati") => 0,
            _ => return alloc::vec![format!("osk: satu tangan {} (pakai osk hand left|right|off)", hands[hand() as usize])],
        };
        set_hand(h);
        crate::wm::present_now();
        return alloc::vec![format!("osk: satu tangan {}", hands[h as usize])];
    }
    if let Some(a) = args.first() {
        let p = match *a {
            "auto" | "otomatis" => 0,
            "on" | "selalu" => 1,
            "off" | "tidak" => 2,
            _ => return alloc::vec![format!("osk: pakai osk [auto|on|off] | osk hand left|right|off")],
        };
        set_policy(p);
    }
    let now = match crate::wm::osk_state() {
        Some((m, tv)) => format!("tampil, mode {}{}", mode_name(m), if tv { ", tata letak TV" } else { "" }),
        None => alloc::string::String::from("tersembunyi"),
    };
    alloc::vec![format!("keyboard layar: {} ({}); kebijakan {}", now, if wanted() { "diinginkan" } else { "tidak diinginkan di perangkat ini" }, names[policy() as usize])]
}
