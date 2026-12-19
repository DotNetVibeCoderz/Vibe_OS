//! UI programs in JavaScript, TypeScript and Python: `CLRHOST.ELF <file.js|
//! .ts|.py> [args]` runs the script with the kernel's own interpreter
//! (`kernel/bzkernel/src/script.rs`, the same source) as a ring-3 process,
//! with no step budget and a window API in **immediate mode** -- every frame
//! draws everything again, and `button(...)` is true in the frame after it
//! was clicked:
//!
//! ```js
//! window("Penghitung", 320, 200);
//! let n = 0;
//! while (running()) {
//!   clear(0x14201A);
//!   text(20, 20, "Nilai: " + n, 0xFFFFFF, 2);
//!   if (button(20, 70, 140, 34, "Tambah")) { n = n + 1; }
//!   present();
//! }
//! ```
//!
//! Functions (colors are 0xRRGGBB, coordinates in the client area):
//! `window(title, w, h)`, `width()`, `height()`, `clear(c)`,
//! `rect(x, y, w, h, c [, radius])`, `frame(x, y, w, h, c [, radius])`,
//! `gradient(x, y, w, h, top, bottom)`, `line(x1, y1, x2, y2, c)`,
//! `circle(cx, cy, r, c)`, `ring(cx, cy, r, c)`, `text(x, y, s, c [, style
//! 0 body / 1 bold / 2 heading])`, `textwidth(s [, style])`, `lineheight([style])`,
//! `button(x, y, w, h, label)`, `present()`, `running()`, `quit()`,
//! `mousex()`, `mousey()`, `mousedown()`, `clicked()`, `clickx()`, `clicky()`,
//! `key()` (next key code, 0 = none; `chr(key)` = the character; 27 Esc, 10
//! Enter, 8 Backspace, 63232.. arrows), `ticks()` (ms), `wait(ms)`,
//! `random(n)`, `rgb(r, g, b)`, `arg(i)`, `argcount()`,
//! `input(x, y, w, id [, placeholder])` (a text field: click to focus, type,
//! Backspace; Enter / Tab / Esc leave it -- Enter is also handed on to
//! `key()`; returns the text), `setinput(id, text)`, `focus(id)`.
//!
//! During the headless self-test boot (`IS_INTERACTIVE` = 0) no window is
//! created (drawing is a no-op) and `running()` is true for three frames
//! only, so a UI program can never block the boot.

use alloc::collections::{BTreeMap, VecDeque};
use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;

use crate::script::{self, Host, Lang, Value};
use crate::sys;

const IS_INTERACTIVE: u64 = 31;
const WIN_CREATE: u64 = 6;
const WIN_CMD: u64 = 7;
const WIN_PRESENT: u64 = 8;
const KEY_READ: u64 = 9;
const FUTEX_WAIT_TIMEOUT: u64 = 43;
const CLOCK_NANOS: u64 = 44;
const WIN_EVENT: u64 = 45;
const TEXT_METRICS: u64 = 46;
const CLIENT_SIZE: u64 = 1 << 63;

// bz_abi::draw_op
const FILL_RECT: u64 = 0;
const DRAW_TEXT: u64 = 1;
const CLEAR: u64 = 2;
const LINE: u64 = 3;
const ELLIPSE: u64 = 4;
const FILL_ELLIPSE: u64 = 5;
const RECT: u64 = 6;
const FILL_ROUND_RECT: u64 = 8;
const ROUND_RECT: u64 = 9;
const GRADIENT_V: u64 = 10;
const FILL_ROUND_GRADIENT_V: u64 = 11;
const DRAW_TEXT_STYLED: u64 = 12;
const DRAW_TEXT_FONT: u64 = 14;
const FONT_OP: u64 = 71;
const AUDIO_TONE: u64 = 25;
const KEY_STATE: u64 = 60;
const NOTIFY: u64 = 73;
const WIN_CTL: u64 = 74;

// bz_abi::pointer_event kinds
const EV_MOVE: u64 = 1;
const EV_DOWN: u64 = 2;
const EV_UP: u64 = 3;

/// `bz_abi::DrawCmd`.
#[repr(C)]
struct DrawCmd {
    op: u64,
    x: i32,
    y: i32,
    w: i32,
    h: i32,
    color: u32,
    pad: u32,
    text_ptr: u64,
    text_len: u64,
}

struct Ui {
    /// The last archive call's error (`arcerror()`).
    arc_error: String,
    win: u64,
    w: i64,
    h: i64,
    interactive: bool,
    closed: bool,
    frames: u64,
    t0: u64,
    last_frame: u64,
    mx: i64,
    my: i64,
    down: bool,
    press: (i64, i64),
    click: Option<(i64, i64, i64, i64)>, // press x/y, release x/y (this frame)
    keys: VecDeque<i64>,
    rng: u64,
    args: Vec<String>,
    /// Text fields: their text by id, and the one that has the keyboard.
    fields: BTreeMap<String, String>,
    focus: Option<String>,
    /// run under the debugger (`--bzdebug`): printed lines are also recorded
    debug: bool,
    /// hot reload (`--watch`): the file, a hash of its text, when it was
    /// last looked at; `reload` = it changed, the program restarts
    watch: Option<(String, u64, u64)>,
    reload: bool,
    /// the language model of `ai*` (aiapi handle; 0 = none loaded yet)
    ai: i64,
}

/// FNV-1a of a file's bytes (`--watch` compares it once a second).
fn file_hash(path: &str) -> u64 {
    let mut h = 0xcbf2_9ce4_8422_2325u64;
    if let Some(b) = sys::read_file(path) {
        for x in b {
            h = (h ^ x as u64).wrapping_mul(0x100_0000_01b3);
        }
    }
    h
}

fn nanos() -> u64 {
    sys::syscall(CLOCK_NANOS, 0, 0, 0)
}

fn sleep_ms(ms: u64) {
    let word: u32 = 0;
    sys::syscall(FUTEX_WAIT_TIMEOUT, &word as *const u32 as u64, 0, ms.max(1) * 1_000_000);
}

/// Width of `s` in face `id` (or a UI alias 0xFFF0 + style) at `px`; None
/// when the kernel has no such face (the bitmap font is in use).
fn font_measure(id: u64, px: u64, s: &str) -> Option<i64> {
    if s.is_empty() {
        return Some(0);
    }
    let r = sys::syscall(FONT_OP, 4 | (id & 0xFFFF) << 8 | (px & 0xFF) << 24, s.as_ptr() as u64, s.len() as u64);
    (!sys::is_err(r)).then_some(r as i64)
}

/// A face by family name: `bold` picks the weight; 0 = not installed.
fn font_find(family: &str, bold: bool) -> i64 {
    let mut c: alloc::vec::Vec<u8> = family.bytes().filter(|&b| b != 0).collect();
    c.push(0);
    let r = sys::syscall(FONT_OP, 2, c.as_ptr() as u64, bold as u64);
    if sys::is_err(r) { 0 } else { r as i64 }
}

fn metrics(style: u64) -> (i64, i64) {
    let m = sys::syscall(TEXT_METRICS, style, 0, 0);
    let (w, h) = ((m >> 32) as i64, (m & 0xFFFF_FFFF) as i64);
    if w <= 0 { (8, 16) } else { (w, h) }
}

/// `keydown(name)`: a key name -> the set-1 scancode KEY_STATE takes
/// (`| 0x100` for the E0 keys), or a number as it is.
fn key_code(v: Option<&Value>) -> u64 {
    let name = match v {
        Some(Value::Int(n)) => return *n as u64,
        Some(Value::Str(s)) => s.to_ascii_lowercase(),
        _ => return 0,
    };
    const LETTERS: &[u8; 26] = &[
        0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32, 0x31, 0x18, 0x19, 0x10, 0x13, 0x1F, 0x14,
        0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C,
    ];
    match name.as_str() {
        "left" => 0x14B,
        "right" => 0x14D,
        "up" => 0x148,
        "down" => 0x150,
        "space" | " " => 0x39,
        "enter" | "return" => 0x1C,
        "escape" | "esc" => 0x01,
        "shift" => 0x2A,
        "ctrl" | "control" => 0x1D,
        "tab" => 0x0F,
        "backspace" => 0x0E,
        n if n.len() == 1 && n.as_bytes()[0].is_ascii_lowercase() => LETTERS[(n.as_bytes()[0] - b'a') as usize] as u64,
        n if n.len() == 1 && n.as_bytes()[0].is_ascii_digit() => match n.as_bytes()[0] {
            b'0' => 0x0B,
            d => (d - b'1') as u64 + 0x02,
        },
        _ => 0,
    }
}

fn int(a: &[Value], i: usize) -> i64 {
    a.get(i).map(|v| v.as_int()).unwrap_or(0)
}

fn text_of(a: &[Value], i: usize) -> String {
    a.get(i).map(|v| v.display()).unwrap_or_default()
}

impl Ui {
    fn draw(&self, op: u64, x: i64, y: i64, w: i64, h: i64, color: i64, pad: u64, text: &str, text_len: u64) {
        if self.win == 0 {
            return;
        }
        let cmd = DrawCmd {
            op,
            x: x as i32,
            y: y as i32,
            w: w as i32,
            h: h as i32,
            color: (color as u32) & 0x00FF_FFFF,
            pad: pad as u32,
            text_ptr: if text.is_empty() { 0 } else { text.as_ptr() as u64 },
            text_len: if text.is_empty() { text_len } else { text.len() as u64 },
        };
        sys::syscall(WIN_CMD, self.win, &cmd as *const DrawCmd as u64, 0);
    }

    fn inside(&self, x: i64, y: i64, bx: i64, by: i64, bw: i64, bh: i64) -> bool {
        x >= bx && x < bx + bw && y >= by && y < by + bh
    }

    /// Show the frame, keep ~30 frames a second, then collect input.
    fn present(&mut self) {
        if self.win != 0 {
            sys::syscall(WIN_PRESENT, self.win, 0, 0);
        }
        self.frames += 1;
        let now = nanos();
        let spent = now.saturating_sub(self.last_frame) / 1_000_000;
        if spent < 33 {
            sleep_ms(33 - spent);
        }
        self.last_frame = nanos();
        self.click = None;
        if let Some((path, hash, checked)) = &mut self.watch {
            if self.last_frame.saturating_sub(*checked) >= 1_000_000_000 {
                *checked = self.last_frame;
                if file_hash(path) != *hash {
                    self.reload = true;
                }
            }
        }
        if self.win == 0 {
            return;
        }
        loop {
            let ev = sys::syscall(WIN_EVENT, self.win, 0, 0);
            if ev == 0 || sys::is_err(ev) {
                break;
            }
            let kind = ev >> 56;
            let x = (ev & 0xFFFF) as u16 as i16 as i64;
            let y = ((ev >> 16) & 0xFFFF) as u16 as i16 as i64;
            match kind {
                EV_MOVE => {
                    self.mx = x;
                    self.my = y;
                }
                EV_DOWN => {
                    self.mx = x;
                    self.my = y;
                    self.down = true;
                    self.press = (x, y);
                }
                EV_UP => {
                    self.mx = x;
                    self.my = y;
                    if self.down {
                        self.click = Some((self.press.0, self.press.1, x, y));
                    }
                    self.down = false;
                }
                _ => {}
            }
        }
        for _ in 0..32 {
            let k = sys::syscall(KEY_READ, 0, 0, 0);
            if k == 0 || sys::is_err(k) {
                break;
            }
            let k = if k == 13 { 10 } else if k == 127 { 0xF706 } else { k as i64 as u64 };
            self.keys.push_back(k as i64);
            if self.keys.len() > 64 {
                self.keys.pop_front();
            }
        }
    }

    fn button(&mut self, x: i64, y: i64, w: i64, h: i64, label: &str) -> bool {
        let hover = self.inside(self.mx, self.my, x, y, w, h);
        let pressed = hover && self.down;
        let (top, bottom) = if pressed {
            (0x2E6B4C, 0x24573D)
        } else if hover {
            (0x5DAA80, 0x3F8A62)
        } else {
            (0x4E9A72, 0x357A55)
        };
        self.draw(FILL_ROUND_GRADIENT_V, x, y, w, h, top, bottom, "", 8);
        self.draw(ROUND_RECT, x, y, w, h, 0x7CC4A4, 8, "", 0);
        let (gw, lh) = metrics(1);
        let tw = label.chars().count() as i64 * gw;
        self.draw(DRAW_TEXT_STYLED, x + (w - tw) / 2, y + (h - lh) / 2, 0, 0, 0xFFFFFF, 1, label, 0);
        match self.click {
            Some((px, py, rx, ry)) => self.inside(px, py, x, y, w, h) && self.inside(rx, ry, x, y, w, h),
            None => false,
        }
    }
}

impl Ui {
    /// An immediate-mode text field.
    fn input(&mut self, x: i64, y: i64, w: i64, id: &str, placeholder: &str) -> String {
        let (gw, lh) = metrics(0);
        let h = lh + 12;
        if let Some((px, py, rx, ry)) = self.click {
            let inside = self.inside(px, py, x, y, w, h) && self.inside(rx, ry, x, y, w, h);
            if inside {
                self.focus = Some(String::from(id));
            } else if self.focus.as_deref() == Some(id) {
                self.focus = None;
            }
        }
        let focused = self.focus.as_deref() == Some(id);
        let mut text = self.fields.get(id).cloned().unwrap_or_default();
        if focused {
            let mut rest = VecDeque::new();
            while let Some(k) = self.keys.pop_front() {
                match k {
                    8 => {
                        text.pop();
                    }
                    10 | 9 | 27 => {
                        self.focus = None;
                        if k == 10 {
                            rest.push_back(k); // the program may submit on Enter
                        }
                        rest.extend(self.keys.drain(..));
                        break;
                    }
                    k if k >= 32 && k < 0xF700 && k != 127 => {
                        if text.chars().count() < 80 {
                            if let Some(c) = char::from_u32(k as u32) {
                                text.push(c);
                            }
                        }
                    }
                    _ => rest.push_back(k), // arrows etc. stay for key()
                }
            }
            self.keys = rest;
            self.fields.insert(String::from(id), text.clone());
        }
        let focused = self.focus.as_deref() == Some(id);
        self.draw(FILL_ROUND_RECT, x, y, w, h, 0x0B1610, 6, "", 0);
        self.draw(ROUND_RECT, x, y, w, h, if focused { 0x7CC4A4 } else { 0x3F6B52 }, 6, "", 0);
        let fit = ((w - 16) / gw).max(1) as usize;
        let n = text.chars().count();
        if n == 0 && !focused && !placeholder.is_empty() {
            let shown: String = placeholder.chars().take(fit).collect();
            self.draw(DRAW_TEXT, x + 8, y + 6, 0, 0, 0x6F8F7A, 0, &shown, 0);
        } else {
            // the end of a long text stays visible
            let shown: String = text.chars().skip(n.saturating_sub(fit)).collect();
            self.draw(DRAW_TEXT, x + 8, y + 6, 0, 0, 0xFFFFFF, 0, &shown, 0);
            if focused && (nanos() / 500_000_000) % 2 == 0 {
                let cx = x + 8 + shown.chars().count() as i64 * gw;
                self.draw(FILL_RECT, cx, y + 5, 2, lh, 0x7CC4A4, 0, "", 0);
            }
        }
        text
    }
}

impl Host for Ui {
    fn print(&mut self, line: &str) -> bool {
        sys::print(line);
        sys::print("\n");
        // under the debugger the interpreter also keeps the line: a stop
        // records how many lines were printed before it
        !self.debug
    }

    fn call(&mut self, name: &str, a: &[Value]) -> Option<Result<Value, String>> {
        let nil = Value::Nil;
        let r = match name {
            "window" => {
                // headless (boot self-test): no window -- every call still
                // runs, drawing is a no-op; windows of finished processes are
                // only cleaned up by the live desktop, so test runs would pile
                // their canvases up in the kernel heap
                if !self.interactive {
                    self.w = int(a, 1).clamp(80, 2000);
                    self.h = int(a, 2).clamp(60, 1400);
                    return Some(Ok(Value::Bool(true)));
                }
                if self.win == 0 {
                    let title = text_of(a, 0);
                    let (w, h) = (int(a, 1).clamp(80, 2000), int(a, 2).clamp(60, 1400));
                    let id = sys::syscall(WIN_CREATE, title.as_ptr() as u64, title.len() as u64, CLIENT_SIZE | (w as u64) << 32 | h as u64);
                    if !sys::is_err(id) && id != 0 {
                        self.win = id;
                        self.w = w;
                        self.h = h;
                    }
                }
                Value::Bool(self.win != 0)
            }
            "width" => Value::Int(self.w),
            "height" => Value::Int(self.h),
            "clear" => {
                self.draw(CLEAR, 0, 0, 0, 0, int(a, 0), 0, "", 0);
                nil
            }
            "rect" => {
                let r = int(a, 5);
                let op = if r > 0 { FILL_ROUND_RECT } else { FILL_RECT };
                self.draw(op, int(a, 0), int(a, 1), int(a, 2), int(a, 3), int(a, 4), r as u64, "", 0);
                nil
            }
            "frame" => {
                let r = int(a, 5);
                let op = if r > 0 { ROUND_RECT } else { RECT };
                self.draw(op, int(a, 0), int(a, 1), int(a, 2), int(a, 3), int(a, 4), r as u64, "", 0);
                nil
            }
            "gradient" => {
                self.draw(GRADIENT_V, int(a, 0), int(a, 1), int(a, 2), int(a, 3), int(a, 4), int(a, 5) as u32 as u64, "", 0);
                nil
            }
            "line" => {
                let (x1, y1) = (int(a, 0), int(a, 1));
                self.draw(LINE, x1, y1, int(a, 2) - x1, int(a, 3) - y1, int(a, 4), 0, "", 0);
                nil
            }
            "circle" | "ring" => {
                let (cx, cy, r) = (int(a, 0), int(a, 1), int(a, 2).max(1));
                let op = if name == "circle" { FILL_ELLIPSE } else { ELLIPSE };
                self.draw(op, cx - r, cy - r, 2 * r, 2 * r, int(a, 3), 0, "", 0);
                nil
            }
            "text" => {
                let s = text_of(a, 2);
                if a.len() > 4 {
                    self.draw(DRAW_TEXT_STYLED, int(a, 0), int(a, 1), 0, 0, int(a, 3), int(a, 4).clamp(0, 2) as u64, &s, 0);
                } else {
                    self.draw(DRAW_TEXT, int(a, 0), int(a, 1), 0, 0, int(a, 3), 0, &s, 0);
                }
                nil
            }
            "textwidth" => {
                let (s, style) = (text_of(a, 0), int(a, 1).clamp(0, 2) as u64);
                let px = if style == 2 { 21 } else { 14 };
                Value::Int(font_measure(0xFFF0 + style, px, &s).unwrap_or(s.chars().count() as i64 * metrics(style).0))
            }
            // fonts: font(family [, bold]) -> id (0 = not installed);
            // textfont(x, y, s, color, id, size); measure(s, id, size)
            "font" => Value::Int(font_find(&text_of(a, 0), a.get(1).is_some_and(|v| v.truthy()))),
            "textfont" => {
                let s = text_of(a, 2);
                let (id, px) = (int(a, 4) as u64 & 0xFFFF, int(a, 5).clamp(4, 200) as u64);
                self.draw(DRAW_TEXT_FONT, int(a, 0), int(a, 1), 0, 0, int(a, 3), id | px << 16, &s, 0);
                nil
            }
            "measure" => {
                let s = text_of(a, 0);
                let (id, px) = (int(a, 1) as u64, int(a, 2).clamp(4, 200) as u64);
                Value::Int(font_measure(id, px, &s).unwrap_or(s.chars().count() as i64 * px as i64 * 11 / 20))
            }
            "lineheight" => Value::Int(metrics(int(a, 0).clamp(0, 2) as u64).1),
            "button" => {
                let label = text_of(a, 4);
                Value::Bool(self.button(int(a, 0), int(a, 1), int(a, 2), int(a, 3), &label))
            }
            "present" => {
                self.present();
                nil
            }
            // headless: three frames -- or, watching, ~10 s so a change can arrive
            "running" => Value::Bool(
                !self.closed && !self.reload && (self.interactive || self.frames < if self.watch.is_some() { 300 } else { 3 }),
            ),
            "quit" => {
                self.closed = true;
                nil
            }
            "mousex" => Value::Int(self.mx),
            "mousey" => Value::Int(self.my),
            "mousedown" => Value::Bool(self.down),
            "clicked" => Value::Bool(self.click.is_some()),
            "clickx" => Value::Int(self.click.map(|c| c.2).unwrap_or(-1)),
            "clicky" => Value::Int(self.click.map(|c| c.3).unwrap_or(-1)),
            "key" => Value::Int(self.keys.pop_front().unwrap_or(0)),
            "ticks" => Value::Int((nanos().saturating_sub(self.t0) / 1_000_000) as i64),
            "wait" => {
                sleep_ms(int(a, 0).clamp(0, 60_000) as u64);
                nil
            }
            "random" => {
                // xorshift64*
                self.rng ^= self.rng >> 12;
                self.rng ^= self.rng << 25;
                self.rng ^= self.rng >> 27;
                let v = self.rng.wrapping_mul(0x2545_F491_4F6C_DD1D) >> 33;
                let n = int(a, 0).max(1) as u64;
                Value::Int((v % n) as i64)
            }
            "rgb" => Value::Int((int(a, 0).clamp(0, 255) << 16) | (int(a, 1).clamp(0, 255) << 8) | int(a, 2).clamp(0, 255)),
            "input" => {
                let (id, placeholder) = (text_of(a, 3), text_of(a, 4));
                Value::Str(self.input(int(a, 0), int(a, 1), int(a, 2).max(30), &id, &placeholder))
            }
            "setinput" => {
                self.fields.insert(text_of(a, 0), text_of(a, 1));
                nil
            }
            "focus" => {
                let id = text_of(a, 0);
                self.focus = if id.is_empty() { None } else { Some(id) };
                nil
            }
            // the OS's language model (aiapi.rs): `aiload([path])` -> handle or a
            // negative error; `aigenerate(prompt, steps[, temp/1000])` -> text;
            // `aistart(...)` + `ainext()` -> one piece per call, "" at the end
            // (one call per frame shows the text as it arrives)
            "aiload" => {
                let path = if a.is_empty() { String::from(crate::aiapi::DEFAULT_MODEL) } else { text_of(a, 0) };
                match crate::aiapi::load(&path, 0) {
                    Ok(h) => {
                        self.ai = h;
                        Value::Int(h)
                    }
                    Err((code, msg)) => {
                        sys::print(&format!("[ai] {}\n", msg));
                        Value::Int(code)
                    }
                }
            }
            "aigenerate" | "aistart" => {
                if self.ai == 0 {
                    self.ai = crate::aiapi::load(crate::aiapi::DEFAULT_MODEL, 0).unwrap_or(-1);
                }
                let (prompt, steps) = (text_of(a, 0), if a.len() > 1 { int(a, 1) } else { 48 });
                let temp = if a.len() > 2 { int(a, 2) } else { 0 };
                let seed = nanos() as i64;
                if name == "aistart" {
                    Value::Int(crate::aiapi::begin(self.ai, &prompt, steps, temp, seed).map_or(-1, |n| n as i64))
                } else {
                    Value::Str(crate::aiapi::generate(self.ai, &prompt, steps, temp, seed).unwrap_or_default())
                }
            }
            "ainext" => Value::Str(crate::aiapi::next(self.ai).unwrap_or_default()),
            "aiinfo" => Value::Int(crate::aiapi::info(self.ai, int(a, 0))),
            "aibackend" => Value::Str(crate::aiapi::text(self.ai, 1)),
            "aispeed" => {
                let (n, ms) = (crate::aiapi::info(self.ai, 8), crate::aiapi::info(self.ai, 9));
                Value::Int(if n > 0 { n * 1000 / ms.max(1) } else { 0 })
            }
            // ---- games: held keys, sound, collisions, sprites ----
            // keydown("left") / keydown("a") / keydown(0x39): is the key held now?
            "keydown" => {
                let code = key_code(a.first());
                Value::Bool(code != 0 && self.interactive && sys::syscall(KEY_STATE, code, 0, 0) == 1)
            }
            // sound(hz, ms): a tone (queued; the program goes on)
            "sound" | "beep" => {
                let (hz, ms) = (int(a, 0).clamp(20, 20_000) as u64, if a.len() > 1 { int(a, 1).clamp(1, 5000) as u64 } else { 120 });
                if self.interactive {
                    sys::syscall(AUDIO_TONE, hz, ms, 0);
                }
                nil
            }
            // hit(x1, y1, w1, h1, x2, y2, w2, h2): do two rectangles overlap?
            "hit" => {
                let (x1, y1, w1, h1) = (int(a, 0), int(a, 1), int(a, 2), int(a, 3));
                let (x2, y2, w2, h2) = (int(a, 4), int(a, 5), int(a, 6), int(a, 7));
                Value::Bool(x1 < x2 + w2 && x2 < x1 + w1 && y1 < y2 + h2 && y2 < y1 + h1)
            }
            // near(x1, y1, x2, y2, r): are two points within r of each other?
            "near" => {
                let (dx, dy, r) = (int(a, 0) - int(a, 2), int(a, 1) - int(a, 3), int(a, 4));
                Value::Bool(dx * dx + dy * dy <= r * r)
            }
            // sprite(x, y, rows, scale, color [, color2]): rows separated by
            // '|', '#' / 'X' = color, 'o' / '+' = color2, anything else
            // transparent; each run of a row is one rectangle
            "sprite" => {
                let (x0, y0) = (int(a, 0), int(a, 1));
                let rows = text_of(a, 2);
                let scale = if a.len() > 3 { int(a, 3).clamp(1, 32) } else { 4 };
                let (c1, c2) = (int(a, 4), if a.len() > 5 { int(a, 5) } else { int(a, 4) });
                for (ry, row) in rows.split('|').enumerate() {
                    let b = row.as_bytes();
                    let mut x = 0;
                    while x < b.len() {
                        let kind = match b[x] {
                            b'#' | b'X' => 1,
                            b'o' | b'+' => 2,
                            _ => 0,
                        };
                        let mut e = x + 1;
                        while e < b.len() && kind != 0 && matches!((kind, b[e]), (1, b'#' | b'X') | (2, b'o' | b'+')) {
                            e += 1;
                        }
                        if kind != 0 {
                            let col = if kind == 1 { c1 } else { c2 };
                            self.draw(FILL_RECT, x0 + x as i64 * scale, y0 + ry as i64 * scale, (e - x) as i64 * scale, scale, col, 0, "", 0);
                        }
                        x = e;
                    }
                }
                nil
            }
            // the OS: notify(title, body) -> id; vsync() waits for the next
            // vertical blank; fullscreen(on) -> the client width (0 = refused)
            "notify" => {
                let (t, b) = (format!("{}\0", text_of(a, 0)), format!("{}\0", text_of(a, 1)));
                // notify(title, body [, urgent])
                let r = sys::syscall(NOTIFY, t.as_ptr() as u64, b.as_ptr() as u64, (int(a, 2) != 0) as u64);
                Value::Int(if sys::is_err(r) { -1 } else { r as i64 })
            }
            "vsync" => Value::Int(sys::syscall(WIN_CTL, 3, 0, 0) as i64),
            "fullscreen" => {
                if self.win == 0 {
                    return Some(Ok(Value::Int(0)));
                }
                let on = a.first().is_none_or(|v| v.truthy());
                let r = sys::syscall(WIN_CTL, self.win << 8, on as u64, 0);
                if sys::is_err(r) {
                    Value::Int(0)
                } else {
                    self.w = (r & 0xFFFF) as i64;
                    self.h = (r >> 16 & 0xFFFF) as i64;
                    Value::Int(self.w)
                }
            }
            // archives (archcmd.rs, the same code as the shell's `arsip`):
            // arccreate(archive, source [, source...]) -> 1 / 0, the format
            // from the name; arcextract(archive [, dest [, overwrite]]) ->
            // files written or -1; arclist(archive) -> "name<TAB>size" lines;
            // arctest(archive) -> 1 / 0; arcerror() -> why the last one failed
            "arccreate" => {
                let arc = text_of(a, 0);
                let mut srcs: Vec<String> = Vec::new();
                for v in a.iter().skip(1) {
                    if matches!(v, Value::Int(_)) {
                        continue; // the level (below)
                    }
                    srcs.extend(v.display().lines().filter(|l| !l.trim().is_empty()).map(String::from));
                }
                let level = match a.last() {
                    Some(Value::Int(n)) if a.len() > 2 => (*n).clamp(0, 9) as u8,
                    _ => 6,
                };
                match crate::archcmd::create(&arc, &srcs, level, None) {
                    Ok(_) => {
                        self.arc_error.clear();
                        Value::Int(1)
                    }
                    Err(e) => {
                        self.arc_error = e;
                        Value::Int(0)
                    }
                }
            }
            "arcextract" => {
                let dest = text_of(a, 1);
                let over = a.get(2).is_some_and(|v| v.truthy());
                match crate::archcmd::extract(&text_of(a, 0), if dest.is_empty() { None } else { Some(dest.as_str()) }, over) {
                    Ok(r) => {
                        self.arc_error.clear();
                        Value::Int(r.files as i64)
                    }
                    Err(e) => {
                        self.arc_error = e;
                        Value::Int(-1)
                    }
                }
            }
            "arclist" => match crate::archcmd::list(&text_of(a, 0)) {
                Ok((_, entries)) => {
                    self.arc_error.clear();
                    let mut s = String::new();
                    for e in entries {
                        s.push_str(&format!("{}{}\t{}\n", e.name, if e.dir { "/" } else { "" }, e.size));
                    }
                    Value::Str(s)
                }
                Err(e) => {
                    self.arc_error = e;
                    Value::Str(String::new())
                }
            },
            "arctest" => match crate::archcmd::test(&text_of(a, 0)) {
                Ok(_) => {
                    self.arc_error.clear();
                    Value::Int(1)
                }
                Err(e) => {
                    self.arc_error = e;
                    Value::Int(0)
                }
            },
            "arcerror" => Value::Str(self.arc_error.clone()),
            "arg" => Value::Str(self.args.get(int(a, 0).max(0) as usize).cloned().unwrap_or_default()),
            "argcount" => Value::Int(self.args.len() as i64),
            _ => return None,
        };
        Some(Ok(r))
    }
}

/// Is `path` a script this host runs?
pub fn is_script(path: &str) -> bool {
    let p = path.to_ascii_lowercase();
    p.ends_with(".js") || p.ends_with(".ts") || p.ends_with(".py") || p.ends_with(".csx")
}

/// C# script (`.csx`, the bytecode engine `csx.rs`): `Ui.Window(...)`,
/// `Ui.Button(...)`, ... map to the same functions as the JS/TS/Python API
/// (`Ui.TextWidth` -> `textwidth`), `Console.Write(Line)` to the system log.
struct CsUi<'a>(&'a mut Ui);

fn to_script(v: &crate::csx::Value) -> Value {
    use crate::csx::Value as C;
    match v {
        C::Int(n) => Value::Int(*n),
        C::Double(d) => Value::Int(*d as i64),
        C::Bool(b) => Value::Bool(*b),
        C::Char(c) => Value::Int(*c as i64),
        C::Null => Value::Nil,
        other => Value::Str(other.display()),
    }
}

fn from_script(v: Value) -> crate::csx::Value {
    use crate::csx::Value as C;
    match v {
        Value::Int(n) => C::Int(n),
        Value::Bool(b) => C::Bool(b),
        Value::Str(s) => C::str(&s),
        Value::Nil => C::Null,
    }
}

impl crate::csx::Host for CsUi<'_> {
    fn call(&mut self, name: &str, args: &[crate::csx::Value]) -> Option<Result<crate::csx::Value, String>> {
        let short = if let Some(m) = name.strip_prefix("Ui.") {
            m.to_ascii_lowercase()
        } else if let Some(m) = name.strip_prefix("Ai.") {
            // `Ai.Generate(...)` -> `aigenerate`
            alloc::format!("ai{}", m.to_ascii_lowercase())
        } else if let Some(m) = name.strip_prefix("Archive.") {
            // `Archive.Create(...)` -> `arccreate`
            alloc::format!("arc{}", m.to_ascii_lowercase())
        } else if name == "Environment.TickCount" {
            String::from("ticks")
        } else {
            name.to_ascii_lowercase()
        };
        let sargs: Vec<Value> = args.iter().map(to_script).collect();
        self.0.call(&short, &sargs).map(|r| r.map(from_script))
    }
    fn print(&mut self, text: &str) -> bool {
        sys::print(text);
        !self.0.debug
    }
}

/// Run a script file as a UI program; exits the process.
pub fn run(path: &str, mut args: Vec<String>) -> ! {
    // `--bzdebug LINES|all REPORT` (from the shell's `script debug`): record
    // the debugger's stops while the program runs, write the report at the end
    let mut debug: Option<(Vec<u32>, bool, String)> = None;
    if args.first().map(String::as_str) == Some("--bzdebug") && args.len() >= 3 {
        let spec = args[1].clone();
        let report = args[2].clone();
        args.drain(..3);
        let breaks = spec.split(',').filter_map(|n| n.trim().parse().ok()).collect();
        debug = Some((breaks, spec == "all", report));
    }
    // `--watch` (hot reload): restart the program in the same window
    // whenever the file changes (Studio's Run, `bz deploy --watch`)
    let watch = match args.iter().position(|a| a == "--watch") {
        Some(i) => {
            args.remove(i);
            true
        }
        None => false,
    };
    let Some(bytes) = sys::read_file(path) else {
        sys::print(&format!("[script] {}: file not found\n", path));
        sys::exit(3);
    };
    let mut src = String::from_utf8_lossy(&bytes).into_owned();
    let p = path.to_ascii_lowercase();
    let lang = if p.ends_with(".py") { Lang::Python } else if p.ends_with(".ts") { Lang::Ts } else { Lang::Js };
    let t0 = nanos();
    let mut ui = Ui {
        win: 0,
        w: 0,
        h: 0,
        interactive: sys::syscall(IS_INTERACTIVE, 0, 0, 0) == 1,
        closed: false,
        frames: 0,
        t0,
        last_frame: t0,
        mx: -1,
        my: -1,
        down: false,
        press: (-1, -1),
        click: None,
        keys: VecDeque::new(),
        rng: t0 | 1,
        args,
        fields: BTreeMap::new(),
        ai: 0,
        arc_error: String::new(),
        focus: None,
        debug: debug.is_some(),
        watch: if watch { Some((String::from(path), file_hash(path), t0)) } else { None },
        reload: false,
    };
    if let Some((breaks, every, report)) = debug {
        const MAX_STOPS: usize = 400;
        let text = if p.ends_with(".csx") {
            let out = crate::csx::run_debug_with(&src, &ui.args.clone(), Some(&mut CsUi(&mut ui)), u64::MAX, breaks, every, MAX_STOPS);
            let snaps = out.snaps.iter().map(|s| (s.line, s.out_lines, &s.stack, &s.locals, &s.globals));
            script::debug_report("cs", &out.lines, &out.error, out.steps, out.snaps.len(), snaps)
        } else {
            let out = script::run_debug_with(lang, &src, Some(&mut ui), u64::MAX, breaks, every, MAX_STOPS);
            let snaps = out.snaps.iter().map(|s| (s.line, s.out_lines, &s.stack, &s.locals, &s.globals));
            script::debug_report(lang.name(), &out.lines, &out.error, out.steps, out.snaps.len(), snaps)
        };
        let ok = sys::write_file(&report, text.join("\n").as_bytes());
        sys::print(&format!("[script] {}: debugger: {} -> {} ({})\n", path, ui.frames, report, if ok { "ok" } else { "GAGAL" }));
        sys::exit(if ok { 0 } else { 1 });
    }
    let mut reloads = 0u32;
    let (lines, error, steps) = loop {
        let (lines, error, steps) = if p.ends_with(".csx") {
            let out = crate::csx::run_with(&src, &ui.args.clone(), Some(&mut CsUi(&mut ui)), u64::MAX);
            (out.lines, out.error, out.steps)
        } else {
            let out = script::run_with(lang, &src, Some(&mut ui), u64::MAX);
            (out.lines, out.error, out.steps)
        };
        if ui.watch.is_none() || ui.closed {
            break (lines, error, steps);
        }
        for l in &lines {
            sys::print(l);
            sys::print("\n");
        }
        // watching: a failed run shows its error in the window and waits for
        // the next version of the file; a finished one waits too
        if !ui.reload {
            if let Some(e) = &error {
                sys::print(&format!("[script] {}: error: {} (menunggu perubahan berkas)\n", path, e));
            }
            let msg = match &error {
                Some(e) => format!("Galat: {}", e),
                None => String::from("Program selesai -- menunggu perubahan berkas"),
            };
            let headless_until = ui.frames + 30; // headless (self-test): ~1 s
            while !ui.reload && !ui.closed && (ui.interactive || ui.frames < headless_until) {
                if ui.win != 0 {
                    ui.draw(CLEAR, 0, 0, 0, 0, 0x2A1A1A, 0, "", 0);
                    ui.draw(DRAW_TEXT_STYLED, 12, 12, 0, 0, 0xFFB4A8, 0, &msg, 0);
                    ui.draw(DRAW_TEXT_STYLED, 12, 40, 0, 0, 0xC8C8C8, 0, "Simpan berkasnya untuk memuat ulang.", 0);
                }
                ui.present();
            }
            if !ui.reload {
                break (Vec::new(), None, steps);
            }
        }
        // the new version
        ui.reload = false;
        reloads += 1;
        match sys::read_file(path) {
            Some(b) => src = String::from_utf8_lossy(&b).into_owned(),
            None => break (Vec::new(), Some(String::from("berkas hilang")), steps),
        }
        if let Some(w) = &mut ui.watch {
            w.1 = file_hash(path);
        }
        ui.fields.clear();
        ui.focus = None;
        ui.keys.clear();
        sys::print(&format!("[script] {}: dimuat ulang ({})\n", path, reloads));
    };
    for l in &lines {
        sys::print(l);
        sys::print("\n");
    }
    match error {
        Some(e) => {
            sys::print(&format!("[script] {}: error: {}\n", path, e));
            sys::exit(1)
        }
        None => {
            sys::print(&format!("[script] {}: selesai ({} frame, {} langkah)\n", path, ui.frames, steps));
            sys::exit(0)
        }
    }
}
