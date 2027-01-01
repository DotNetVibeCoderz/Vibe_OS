//! Keyboard input queue (v0.7 "Kanopi"). The PS/2 IRQ handler decodes
//! scancodes and pushes Unicode characters here; the desktop loop drains them
//! and routes them to the focused terminal. Before a terminal is attached,
//! characters are echoed to the console (early boot behavior).

use pc_keyboard::{layouts, DecodedKey, HandleControl, Keyboard, ScancodeSet1};
use spin::Mutex;

/// A queue the interrupt handler may add to: it holds N at most and never asks
/// for memory. (A growing one did, in the interrupt of a program that was just
/// freeing some: the handler then waited for a lock that the code below it held,
/// and the whole system stood still.)
pub struct Ring<T, const N: usize> {
    items: [Option<T>; N],
    at: usize,
    len: usize,
}

impl<T: Copy, const N: usize> Ring<T, N> {
    pub const fn new() -> Self {
        Ring { items: [None; N], at: 0, len: 0 }
    }
    /// False when it is full.
    pub fn push_back(&mut self, x: T) -> bool {
        if self.len == N {
            return false;
        }
        self.items[(self.at + self.len) % N] = Some(x);
        self.len += 1;
        true
    }
    pub fn pop_front(&mut self) -> Option<T> {
        if self.len == 0 {
            return None;
        }
        let x = self.items[self.at].take();
        self.at = (self.at + 1) % N;
        self.len -= 1;
        x
    }
    pub fn clear(&mut self) {
        while self.pop_front().is_some() {}
    }
}

static QUEUE: Mutex<Ring<char, 256>> = Mutex::new(Ring::new());
/// Characters ever queued. The desktop compares it with what it last saw to
/// notice typing even when the keys stay queued for an app's KEY_READ.
static PUSHED: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// Characters queued since boot (see [`PUSHED`]).
pub fn pushed() -> u64 {
    PUSHED.load(core::sync::atomic::Ordering::Relaxed)
}

static DECODER: Mutex<Option<Keyboard<layouts::Us104Key, ScancodeSet1>>> = Mutex::new(None);

// ---- raw key events (KEY_EVENT / KEY_STATE, for games) -----------------------

/// The last byte was the 0xE0 prefix.
static E0: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
/// Which keys are down: bit `code` (set-1 make code, | 0x100 for E0 keys).
/// Key state: set-1 codes (0x000..0x1FF) and gamepad buttons (0x200.., `PAD_*`).
static DOWN: [core::sync::atomic::AtomicU64; 10] = [const { core::sync::atomic::AtomicU64::new(0) }; 10];

/// Gamepad buttons as raw key codes (USB HID gamepads, `usb::hid::Pad`):
/// A B X Y L R Select Start, then the d-pad Up Down Left Right.
pub const PAD_A: u32 = 0x200;
pub const PAD_UP: u32 = 0x210;
/// Press / release events: `code | pressed << 16`.
static EVENTS: Mutex<Ring<u32, 128>> = Mutex::new(Ring::new());

/// Keys the desktop itself acts on, whoever has the focus.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Hotkey {
    /// Print Screen: save the screen as a picture.
    Screenshot,
    VolumeUp,
    VolumeDown,
    Mute,
    /// The Windows / Super key pressed and released on its own: open or
    /// close the Start menu (Super + another key is a combination, not this).
    Start,
    /// Ctrl+Alt+Backspace: the shell recovery key (Kebun for this session,
    /// or the PIN dialog of a locked Kios).
    ShellRecovery,
    /// The power key (set-1 E0 5E, Linux KEY_POWER): a hand-held turns its
    /// screen off / on.
    Power,
    /// A gamepad button was pressed: 0..7 = A B X Y L R Select Start,
    /// 16..19 = Up Down Left Right (the desktop's pad launcher; programs get
    /// the raw events too).
    Pad(u8),
    /// Super + a key: arrange tiled windows (see [`TileKey`]).
    Tile(TileKey),
}

/// The tiling shortcuts, Super held: T on/off for this workspace, Enter =
/// the focused window becomes the master, H / L = master narrower / wider,
/// J / K = focus the next / previous tile, Shift+J / Shift+K = move the
/// focused window down / up the order, Space = the next layout.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum TileKey {
    Toggle,
    Master,
    Narrower,
    Wider,
    FocusNext,
    FocusPrev,
    MoveNext,
    MovePrev,
    /// Super+Space: the next layout (master-stack, grid, monocle).
    NextLayout,
}

/// Super + `code`: the tiling shortcut it stands for (`shift` held or not).
fn tile_key(code: u32, shift: bool) -> Option<TileKey> {
    Some(match (code, shift) {
        (0x14, _) => TileKey::Toggle,
        (0x1C | 0x11C, _) => TileKey::Master,
        (0x23, _) => TileKey::Narrower,
        (0x26, _) => TileKey::Wider,
        (0x24, false) => TileKey::FocusNext,
        (0x25, false) => TileKey::FocusPrev,
        (0x24, true) => TileKey::MoveNext,
        (0x25, true) => TileKey::MovePrev,
        (0x39, _) => TileKey::NextLayout,
        _ => return None,
    })
}

/// Either Super key held (characters typed meanwhile are a shortcut, not text).
fn super_held() -> bool {
    is_down(0x15B) || is_down(0x15C)
}

static HOTKEYS: Mutex<Ring<Hotkey, 16>> = Mutex::new(Ring::new());

/// The Super key went down and nothing else was pressed since.
static SUPER_ALONE: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);

/// Left / right Super (Windows) key: E0 5B / E0 5C.
fn is_super(code: u32) -> bool {
    code == 0x15B || code == 0x15C
}

/// The hotkey a set-1 code (`| 0x100` for E0 keys) stands for: Print Screen
/// (E0 37) and the multimedia keys a laptop's Fn row sends (E0 30 / 2E / 20).
fn hotkey_of(code: u32) -> Option<Hotkey> {
    match code {
        0x137 => Some(Hotkey::Screenshot),
        0x130 => Some(Hotkey::VolumeUp),
        0x12E => Some(Hotkey::VolumeDown),
        0x120 => Some(Hotkey::Mute),
        0x15E => Some(Hotkey::Power),
        c if (PAD_A..PAD_A + 8).contains(&c) => Some(Hotkey::Pad((c - PAD_A) as u8)),
        c if (PAD_UP..PAD_UP + 4).contains(&c) => Some(Hotkey::Pad((c - PAD_UP + 16) as u8)),
        _ => None,
    }
}

/// The next hotkey press, for the desktop loop.
pub fn take_hotkey() -> Option<Hotkey> {
    crate::arch::cpu::without_interrupts(|| HOTKEYS.lock().pop_front())
}

/// A key of the desktop's that was not pressed: a gesture means it.
pub fn push_hotkey(h: Hotkey) {
    crate::arch::cpu::without_interrupts(|| {
        HOTKEYS.lock().push_back(h);
    })
}

/// Track one raw scancode byte (interrupts off): key state + an event per
/// change (typematic repeats of a held key are not events).
fn raw_scancode(byte: u8) {
    use core::sync::atomic::Ordering::Relaxed;
    match byte {
        0xE0 => {
            E0.store(true, Relaxed);
            return;
        }
        0xE1 | 0xFA | 0xFE | 0x00 | 0xFF => return, // pause prefix, acks, errors
        _ => {}
    }
    let ext = E0.swap(false, Relaxed);
    let code = (byte & 0x7F) as u32 | if ext { 0x100 } else { 0 };
    if ext && (code == 0x12A || code == 0x136) {
        return; // the fake shifts around E0 keys
    }
    let pressed = byte & 0x80 == 0;
    key_change(code, pressed);
}

/// A key or gamepad button went down / up: state bitmap, hotkeys, one event
/// per change. Callable with interrupts on (the queues are shared with the
/// PS/2 interrupt handler, so they are taken with interrupts off).
pub fn key_change(code: u32, pressed: bool) {
    crate::arch::cpu::without_interrupts(|| key_change_locked(code, pressed));
}

fn key_change_locked(code: u32, pressed: bool) {
    use core::sync::atomic::Ordering::Relaxed;
    if code >= 640 {
        return;
    }
    let (w, bit) = ((code / 64) as usize, 1u64 << (code % 64));
    let was = DOWN[w].load(Relaxed) & bit != 0;
    if pressed {
        DOWN[w].fetch_or(bit, Relaxed);
    } else {
        DOWN[w].fetch_and(!bit, Relaxed);
    }
    let mut hot = if pressed && !was { hotkey_of(code) } else { None };
    if pressed && !was && code == 0x0E {
        let held = |a: u32, b: u32| DOWN[(a / 64) as usize].load(Relaxed) & (1 << (a % 64)) != 0 || DOWN[(b / 64) as usize].load(Relaxed) & (1 << (b % 64)) != 0;
        if held(0x1D, 0x11D) && held(0x38, 0x138) {
            hot = Some(Hotkey::ShellRecovery);
        }
    }
    if is_super(code) {
        if pressed && !was {
            SUPER_ALONE.store(true, Relaxed);
        } else if !pressed && was && SUPER_ALONE.swap(false, Relaxed) {
            hot = Some(Hotkey::Start);
        }
    } else if pressed {
        SUPER_ALONE.store(false, Relaxed);
        if !was && super_held() {
            if let Some(t) = tile_key(code, is_down(0x2A) || is_down(0x36)) {
                hot = Some(Hotkey::Tile(t));
            }
        }
    }
    if let Some(h) = hot {
        HOTKEYS.lock().push_back(h);
    }
    if was != pressed {
        let mut q = EVENTS.lock();
        if q.len == 128 {
            q.pop_front();
        }
        q.push_back(code | (pressed as u32) << 16);
    }
}

/// The next raw key event (`code | pressed << 16`).
pub fn pop_event() -> Option<u32> {
    crate::arch::cpu::without_interrupts(|| EVENTS.lock().pop_front())
}

/// Forget queued events (they were typed for someone else).
pub fn clear_events() {
    crate::arch::cpu::without_interrupts(|| EVENTS.lock().clear());
}

/// Forget queued characters (a program reading events does not want them).
pub fn clear_chars() {
    crate::arch::cpu::without_interrupts(|| QUEUE.lock().clear());
}

/// Whether key `code` is held down.
pub fn is_down(code: u32) -> bool {
    code < 640 && DOWN[(code / 64) as usize].load(core::sync::atomic::Ordering::Relaxed) & (1u64 << (code % 64)) != 0
}

/// Which modifiers are held: 1 Shift | 2 Alt | 4 Ctrl (as `vt.rs` has them).
/// AltGr types characters, so only the left Alt counts.
pub fn mods() -> u8 {
    let any = |a: u32, b: u32| is_down(a) || is_down(b);
    any(0x2A, 0x36) as u8 | (is_down(0x38) as u8) << 1 | (any(0x1D, 0x11D) as u8) << 2
}

/// Feed one PC scancode (set 1, `0xE0` prefixes included) from any keyboard:
/// the PS/2 IRQ handler, or the virtio-input driver translating Linux key
/// codes. Decoded characters go to the queue once the desktop is up, and are
/// echoed to the console before that (early boot).
pub fn feed_scancode(byte: u8) {
    crate::device::note_input(crate::device::input::KEYBOARD);
    crate::arch::cpu::without_interrupts(|| {
        let mut guard = DECODER.lock();
        let kb = guard.get_or_insert_with(|| {
            Keyboard::new(ScancodeSet1::new(), layouts::Us104Key, HandleControl::MapLettersToUnicode)
        });
        raw_scancode(byte);
        // pc-keyboard 0.7 decodes the backslash key (set 1: 0x2B) as Oem7,
        // which its Us104Key layout has no character for ('\' and '|' sit on
        // Oem5 = 0x56 there), so the key produced nothing -- no pipes in the
        // shell. Feed it as 0x56 (make and break).
        let byte = match byte {
            0x2B => 0x56,
            0xAB => 0xD6,
            b => b,
        };
        if let Ok(Some(event)) = kb.add_byte(byte) {
            let decoded = kb.process_keyevent(event);
            // Super + a key is a shortcut (tiling, Start): no character
            if super_held() {
                return;
            }
            match decoded {
                Some(DecodedKey::Unicode(c)) => {
                    // Ctrl+Space (code completion in editors) has no
                    // character of its own: U+F715, after the F keys
                    let c = if c == ' ' && (is_down(0x1D) || is_down(0x11D)) { CTRL_SPACE } else { c };
                    if crate::terminal::is_active() {
                        push(c);
                    } else {
                        crate::print!("{}", c);
                    }
                }
                // Keys with no character reach apps as private-use code
                // points (U+F700..), so KEY_READ can deliver navigation.
                Some(DecodedKey::RawKey(code)) => {
                    if let Some(c) = nav_char(code) {
                        // with Shift held the arrows / Home / End / PgUp / PgDn /
                        // Delete arrive 0x20 higher (U+F720..F728): text selection
                        let n = c as u32 - NAV_FIRST as u32;
                        let shift = is_down(0x2A) || is_down(0x36);
                        let c = if shift && n <= 8 { char::from_u32(c as u32 + SHIFT_OFFSET).unwrap_or(c) } else { c };
                        if crate::terminal::is_active() {
                            push(c);
                        }
                    }
                }
                None => {}
            }
        }
    })
}

/// Navigation keys as private-use characters (KEY_READ): U+F700 up, F701
/// down, F702 left, F703 right, F704 home, F705 end, F706 delete, F707 page
/// up, F708 page down.
pub const NAV_FIRST: char = '\u{F700}';
/// Ctrl+Space as KEY_READ delivers it (Buitenzorg.UI `Keys.CtrlSpace`).
pub const CTRL_SPACE: char = '\u{F715}';
/// Shift + a navigation key (up .. page down, delete): the same code + 0x20
/// (U+F720..U+F728), for selecting text.
pub const SHIFT_OFFSET: u32 = 0x20;

fn nav_char(code: pc_keyboard::KeyCode) -> Option<char> {
    use pc_keyboard::KeyCode as K;
    let n = match code {
        K::ArrowUp => 0,
        K::ArrowDown => 1,
        K::ArrowLeft => 2,
        K::ArrowRight => 3,
        K::Home => 4,
        K::End => 5,
        K::Delete => 6,
        K::PageUp => 7,
        K::PageDown => 8,
        // F1..F12 -> F709..F714 (F2 rename, F5 refresh in the managed apps)
        K::F1 => 9,
        K::F2 => 10,
        K::F3 => 11,
        K::F4 => 12,
        K::F5 => 13,
        K::F6 => 14,
        K::F7 => 15,
        K::F8 => 16,
        K::F9 => 17,
        K::F10 => 18,
        K::F11 => 19,
        K::F12 => 20,
        // the menu key: U+F716 (U+F715 is Ctrl+Space)
        K::Apps => 22,
        K::Insert => 23,
        _ => return None,
    };
    char::from_u32(NAV_FIRST as u32 + n)
}

/// Where `feed_serial` is inside an escape sequence: 0 none, 1 after ESC,
/// 2 after "ESC [", 3.. after "ESC [ <digit>" (digit + 3).
static SERIAL_STATE: core::sync::atomic::AtomicU8 = core::sync::atomic::AtomicU8::new(0);

/// A byte typed on the serial console, as a terminal program sends it:
/// Enter is CR, Backspace is DEL, arrows and Home/End/Delete/PageUp/PageDown
/// are VT100 escape sequences. Lets a board without a keyboard driver (the
/// Raspberry Pi before USB) be used from a PC.
/// Set once anything was typed on the serial port: the terminal then echoes
/// each command's output there too, so a serial session sees the answers.
pub static SERIAL_TYPED: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);

pub fn feed_serial(byte: u8) {
    use core::sync::atomic::Ordering::Relaxed;
    SERIAL_TYPED.store(true, Relaxed);
    let nav = |n: u32| char::from_u32(NAV_FIRST as u32 + n);
    match SERIAL_STATE.load(Relaxed) {
        1 => {
            SERIAL_STATE.store(if byte == b'[' { 2 } else { 0 }, Relaxed);
            if byte != b'[' {
                push('\u{1b}');
            }
            return;
        }
        2 => {
            SERIAL_STATE.store(0, Relaxed);
            let key = match byte {
                b'A' => nav(0),
                b'B' => nav(1),
                b'D' => nav(2),
                b'C' => nav(3),
                b'H' => nav(4),
                b'F' => nav(5),
                b'0'..=b'9' => {
                    SERIAL_STATE.store(byte - b'0' + 3, Relaxed);
                    None
                }
                _ => None,
            };
            if let Some(c) = key {
                push(c);
            }
            return;
        }
        s @ 3.. => {
            SERIAL_STATE.store(0, Relaxed);
            if byte == b'~' {
                let key = match s - 3 {
                    1 => nav(4),
                    3 => nav(6),
                    4 => nav(5),
                    5 => nav(7),
                    6 => nav(8),
                    _ => None,
                };
                if let Some(c) = key {
                    push(c);
                }
            }
            return;
        }
        _ => {}
    }
    match byte {
        0x1b => SERIAL_STATE.store(1, Relaxed),
        b'\r' => push('\n'),
        b'\n' => {} // CR LF from some terminals: the CR already was Enter
        0x7f | 0x08 => push('\u{8}'),
        0x01..=0x7e => push(byte as char),
        _ => {}
    }
}

/// Called from the keyboard IRQ handler with a decoded character. While a
/// TV-mode on-screen keyboard shows it takes the arrows, OK and Back.
pub fn push(c: char) {
    if crate::osk::capture(c) {
        return;
    }
    push_typed(c);
}

/// Queue a character for the focused program (what the on-screen keyboard types).
pub fn push_typed(c: char) {
    if crate::arch::cpu::without_interrupts(|| QUEUE.lock().push_back(c)) {
        PUSHED.fetch_add(1, core::sync::atomic::Ordering::Relaxed);
    }
}

/// Drain one queued character. Interrupts are held off while the lock is
/// taken: the keyboard IRQ pushes under the same spin lock, so an IRQ landing
/// while the desktop loop holds it would deadlock.
pub fn pop() -> Option<char> {
    crate::arch::cpu::without_interrupts(|| QUEUE.lock().pop_front())
}

/// Boot self-test of the raw key path (KEY_EVENT / KEY_STATE): press and
/// release 'A' (0x1E), an E0 arrow (0xE0 0x48 = 0x148), a typematic repeat
/// that must not become a second event. Fed below the character decoder, so
/// nothing reaches the terminal.
pub fn self_test() -> bool {
    clear_events();
    let feed = |b: &[u8]| crate::arch::cpu::without_interrupts(|| b.iter().for_each(|&x| raw_scancode(x)));
    feed(&[0x1E]);
    let a_down = is_down(0x1E);
    feed(&[0x1E]); // repeat
    feed(&[0xE0, 0x48]);
    let up_down = is_down(0x148);
    feed(&[0x9E, 0xE0, 0xC8]);
    let released = !is_down(0x1E) && !is_down(0x148);
    let mut got = alloc::vec::Vec::new();
    while let Some(e) = pop_event() {
        got.push(e);
    }
    let want = [0x1E | 1 << 16, 0x148 | 1 << 16, 0x1E, 0x148];
    // 200 events in a row: the newest 128 are kept, in order
    (0..100).for_each(|_| feed(&[0x1E, 0x9E]));
    let kept = (0..).map_while(|_| pop_event()).enumerate().filter(|&(i, e)| e == 0x1E | ((i as u32 + 1) % 2) << 16).count() == 128;
    // media keys and Print Screen become hotkeys (once per press)
    while take_hotkey().is_some() {}
    feed(&[0xE0, 0x30, 0xE0, 0x30, 0xE0, 0xB0, 0xE0, 0x2A, 0xE0, 0x37, 0xE0, 0xB7, 0xE0, 0xAA, 0xE0, 0x20, 0xE0, 0xA0]);
    // Super alone opens the Start menu; Super + R is a combination
    feed(&[0xE0, 0x5B, 0xE0, 0x5B, 0xE0, 0xDB, 0xE0, 0x5B, 0x13, 0x93, 0xE0, 0xDB]);
    // Super + T / Shift+J / Enter = tiling shortcuts (and not "Super alone")
    feed(&[0xE0, 0x5B, 0x14, 0x94, 0x2A, 0x24, 0xA4, 0xAA, 0x1C, 0x9C, 0xE0, 0xDB]);
    // Ctrl+Alt+Backspace = the shell recovery key; Backspace alone is not
    feed(&[0x0E, 0x8E, 0x1D, 0x38, 0x0E, 0x8E, 0xB8, 0x9D]);
    let mut hot = alloc::vec::Vec::new();
    while let Some(h) = take_hotkey() {
        hot.push(h);
    }
    let hot_ok = hot
        == [
            Hotkey::VolumeUp,
            Hotkey::Screenshot,
            Hotkey::Mute,
            Hotkey::Start,
            Hotkey::Tile(TileKey::Toggle),
            Hotkey::Tile(TileKey::MoveNext),
            Hotkey::Tile(TileKey::Master),
            Hotkey::ShellRecovery,
        ];
    clear_events();
    let ok = a_down && up_down && released && got == want && kept && hot_ok;
    if !hot_ok {
        crate::println!("[keyboard] hotkeys: {:?}", hot);
    }
    if ok {
        crate::println!("[kernel] MILESTONE: KEY EVENTS OK (press/release + state for A and E0 up-arrow, repeat ignored; volume/mute/Print Screen/Super/Super+tiling/Ctrl+Alt+Backspace hotkeys)");
    } else {
        crate::println!("[keyboard] self-test failed: down {} {} released {} events {:x?}", a_down, up_down, released, got);
    }
    ok
}
