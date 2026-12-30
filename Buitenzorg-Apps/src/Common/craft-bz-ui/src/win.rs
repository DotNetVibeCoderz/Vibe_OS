//! The window of a Craft Suite app on Buitenzorg OS (ABI v1): opening, pixels, pointer and keys.
//!
//! One copy for every app. On the OS (`*-unknown-linux-musl`, linked with `libbz.a`) it calls the
//! kernel; on a PC there is no window, so [`NativeWindow::open`] returns `None` and the app runs headless.

/// Syscall numbers and event kinds, as in the OS's `kernel/abi/src/lib.rs`. The tests below compare them
/// with that file: a wrong number does not fail loudly, the call just reaches some other service.
pub mod abi {
    pub const WIN_PRESENT: u64 = 8;
    pub const SETTING: u64 = 53;
    pub const PROC_SPAWN: u64 = 40;
    pub const PROC_WAIT: u64 = 41;
    pub const AUDIO_WRITE: u64 = 62;
    pub const WIN_CTL: u64 = 74;

    pub const CTL_RESIZABLE: u64 = 6;
    pub const CTL_CLOSE_EVENTS: u64 = 8;
    pub const CTL_BUTTONS: u64 = 11;
    pub const CTL_CURSOR: u64 = 13;

    pub const EV_MOVE: u64 = 1;
    pub const EV_DOWN: u64 = 2;
    pub const EV_UP: u64 = 3;
    pub const EV_WHEEL: u64 = 5;
    pub const EV_RESIZE: u64 = 6;
    pub const EV_CLOSE: u64 = 8;
    pub const EV_BUTTON_DOWN: u64 = 14;

    pub const KEY_LANGUAGE: u64 = 7;
}

/// Bits of `mods` in [`WinEvent`].
pub const MOD_SHIFT: u8 = 1;
pub const MOD_ALT: u8 = 2;
pub const MOD_CTRL: u8 = 4;

/// Bits of `button` in [`WinEvent::Down`]: the left button (or a finger) is 0, as apps test for it.
pub const BUTTON_LEFT: i32 = 0;
pub const BUTTON_RIGHT: i32 = 1;
pub const BUTTON_MIDDLE: i32 = 2;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum WinEvent {
    /// A button went down. `button`: [`BUTTON_LEFT`], [`BUTTON_RIGHT`] or [`BUTTON_MIDDLE`].
    Down { x: i32, y: i32, button: i32, mods: u8 },
    /// The pointer moved with the left button held (only after [`NativeWindow::track_drag`]).
    Drag { x: i32, y: i32, mods: u8 },
    /// The left button went up, wherever that was (only after [`NativeWindow::track_drag`]).
    Up { x: i32, y: i32 },
    /// Notches; positive = away from the user (scroll up).
    Wheel { dy: i32 },
    Resize { w: i32, h: i32 },
    /// The close button, a shutdown, or the window is gone.
    Close,
    Key(u32),
}

pub const KEY_UP: u32 = 0xF700;
pub const KEY_DOWN: u32 = 0xF701;
pub const KEY_LEFT: u32 = 0xF702;
pub const KEY_RIGHT: u32 = 0xF703;
pub const KEY_HOME: u32 = 0xF705;
pub const KEY_END: u32 = 0xF706;
pub const KEY_PGUP: u32 = 0xF707;
pub const KEY_PGDN: u32 = 0xF708;

/// Syscall results from here up are error codes.
#[cfg_attr(not(all(target_os = "linux", target_env = "musl")), allow(dead_code))]
const ERRORS: u64 = u64::MAX - 4095;

/// What a WIN_EVENT result means to an app. `None`: an event it has no use for.
pub fn decode_event(v: u64, drag: bool) -> Option<WinEvent> {
    let x = v as u16 as i16 as i32;
    let y = (v >> 16) as u16 as i16 as i32;
    let buttons = (v >> 32) & 7;
    let mods = ((v >> 40) & 7) as u8;
    match v >> 56 {
        // only the left button (or a finger) sends DOWN, with bit 0 set
        abi::EV_DOWN => Some(WinEvent::Down { x, y, button: BUTTON_LEFT, mods }),
        abi::EV_BUTTON_DOWN => Some(WinEvent::Down { x, y, button: if buttons & 4 != 0 { BUTTON_MIDDLE } else { BUTTON_RIGHT }, mods }),
        abi::EV_MOVE if drag && buttons & 1 != 0 => Some(WinEvent::Drag { x, y, mods }),
        abi::EV_UP if drag => Some(WinEvent::Up { x, y }),
        abi::EV_WHEEL => Some(WinEvent::Wheel { dy: (v >> 40) as u16 as i16 as i32 }),
        abi::EV_RESIZE => Some(WinEvent::Resize { w: x, h: y }),
        abi::EV_CLOSE => Some(WinEvent::Close),
        _ => None,
    }
}

#[cfg(all(target_os = "linux", target_env = "musl"))]
mod native {
    use super::{ERRORS, WinEvent, abi, decode_event};

    unsafe extern "C" {
        fn bz_abi_syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64;
        fn bz_abi_win_open(title: *const u8, title_len: usize, w: u32, h: u32) -> u64;
        fn bz_abi_win_blit(id: u64, x: i32, y: i32, w: i32, h: i32, pixels: *const u32, pixel_count: usize) -> u64;
        fn bz_abi_win_event(id: u64) -> u64;
        fn bz_abi_key_read() -> u64;
        fn bz_abi_clock_nanos() -> u64;
        fn bz_abi_sleep_ms(ms: u64);
    }

    pub struct NativeWindow {
        id: u64,
        pub w: u32,
        pub h: u32,
        xrgb: Vec<u32>,
        drag: bool,
        /// Where the pointer went last without a button held.
        hover: std::cell::Cell<Option<(i32, i32)>>,
    }

    impl NativeWindow {
        pub fn open(title: &str, w: u32, h: u32) -> Option<Self> {
            let id = unsafe { bz_abi_win_open(title.as_ptr(), title.len(), w, h) };
            if id == 0 {
                return None;
            }
            let win = Self { id, w, h, xrgb: vec![0u32; (w as usize) * (h as usize)], drag: false, hover: std::cell::Cell::new(None) };
            for op in [abi::CTL_RESIZABLE, abi::CTL_CLOSE_EVENTS, abi::CTL_BUTTONS] {
                if win.ctl(op, 1) >= ERRORS {
                    eprintln!("[craft-bz-ui] WIN_CTL {op} was refused");
                }
            }
            Some(win)
        }

        fn ctl(&self, op: u64, a1: u64) -> u64 {
            unsafe { bz_abi_syscall(abi::WIN_CTL, op | (self.id << 8), a1, 0) }
        }

        /// Also report [`WinEvent::Drag`] and [`WinEvent::Up`]: for an app that lets things be dragged.
        pub fn track_drag(&mut self, on: bool) {
            self.drag = on;
        }

        /// The pointer's shape over the window: a `bz_abi::cursor` number (0 arrow, 7 move, 9 cross).
        pub fn set_cursor(&self, shape: u64) {
            self.ctl(abi::CTL_CURSOR, shape);
        }

        pub fn resize(&mut self, w: u32, h: u32) {
            if w > 0 && h > 0 {
                self.w = w;
                self.h = h;
                self.xrgb.resize((w as usize) * (h as usize), 0);
            }
        }

        /// Shows straight RGBA8 pixels of the window's size.
        pub fn present_rgba(&mut self, rgba: &[u8]) {
            let count = (self.w as usize) * (self.h as usize);
            self.xrgb.resize(count, 0);
            for (out, p) in self.xrgb.iter_mut().zip(rgba.chunks_exact(4)) {
                *out = (p[0] as u32) << 16 | (p[1] as u32) << 8 | p[2] as u32;
            }
            unsafe {
                bz_abi_win_blit(self.id, 0, 0, self.w as i32, self.h as i32, self.xrgb.as_ptr(), count);
                bz_abi_syscall(abi::WIN_PRESENT, self.id, 0, 0);
            }
        }

        /// Where the pointer moved to since the last call without a button held (only after
        /// [`NativeWindow::track_drag`]); the places in between are left out.
        pub fn take_hover(&self) -> Option<(i32, i32)> {
            self.hover.take()
        }

        /// The next event, or `None` when nothing waits. Events the app has no use for are skipped.
        pub fn poll_event(&self) -> Option<WinEvent> {
            loop {
                match unsafe { bz_abi_win_event(self.id) } {
                    0 => break,
                    // the window no longer exists: without this the program would run on unseen
                    v if v >= ERRORS => return Some(WinEvent::Close),
                    v => {
                        if v >> 56 == abi::EV_MOVE && (v >> 32) & 7 == 0 {
                            self.hover.set(Some((v as u16 as i16 as i32, (v >> 16) as u16 as i16 as i32)));
                        }
                        if let Some(ev) = decode_event(v, self.drag) {
                            return Some(ev);
                        }
                    }
                }
            }
            match unsafe { bz_abi_key_read() } {
                k if k != 0 && k < ERRORS => Some(WinEvent::Key(k as u32)),
                _ => None,
            }
        }
    }

    pub fn system_lang_is_en() -> bool {
        unsafe { bz_abi_syscall(abi::SETTING, 0, abi::KEY_LANGUAGE, 0) == 1 }
    }

    pub fn now_ms() -> u64 {
        unsafe { bz_abi_clock_nanos() / 1_000_000 }
    }

    pub fn sleep_ms(ms: u64) {
        unsafe { bz_abi_sleep_ms(ms) }
    }

    /// Queues 48 kHz stereo samples in the program's mixer stream. Returns how many were taken (fewer when
    /// about 2 s wait already: send the rest later), or `None` without a sound card.
    pub fn audio_write(pcm: &[i16]) -> Option<usize> {
        if pcm.is_empty() {
            return Some(0);
        }
        // the kernel takes at most 1 MiB per call
        let n = pcm.len().min(1 << 18);
        let took = unsafe { bz_abi_syscall(abi::AUDIO_WRITE, pcm.as_ptr() as u64, (n * 2) as u64, 0) };
        (took < ERRORS).then_some(took as usize / 2)
    }

    /// Runs an installed program (its package's name) with `args` and waits for it to end. Returns its exit
    /// code, or `None` when it could not start. For work that must not take this program down with it.
    pub fn run_program(name: &str, args: &str) -> Option<i32> {
        let (name, args) = (std::ffi::CString::new(name).ok()?, std::ffi::CString::new(args).ok()?);
        let pid = unsafe { bz_abi_syscall(abi::PROC_SPAWN, name.as_ptr() as u64, args.as_ptr() as u64, 0) };
        if pid == 0 || pid >= ERRORS {
            return None;
        }
        Some(unsafe { bz_abi_syscall(abi::PROC_WAIT, pid, 0, 0) } as i32)
    }

    /// Milliseconds of sound queued and not yet played, or `None` without a sound card.
    pub fn audio_queued_ms() -> Option<u64> {
        let ms = unsafe { bz_abi_syscall(abi::AUDIO_WRITE, 0, 0, 0) };
        (ms < ERRORS).then_some(ms)
    }
}

#[cfg(not(all(target_os = "linux", target_env = "musl")))]
mod native {
    use super::WinEvent;

    /// There is no window on a PC host; see [`NativeWindow::open`].
    pub struct NativeWindow {
        pub w: u32,
        pub h: u32,
    }

    impl NativeWindow {
        pub fn open(_title: &str, _w: u32, _h: u32) -> Option<Self> {
            None
        }
        pub fn track_drag(&mut self, _on: bool) {}
        pub fn set_cursor(&self, _shape: u64) {}
        pub fn resize(&mut self, w: u32, h: u32) {
            self.w = w;
            self.h = h;
        }
        pub fn present_rgba(&mut self, _rgba: &[u8]) {}
        pub fn take_hover(&self) -> Option<(i32, i32)> {
            None
        }

        pub fn poll_event(&self) -> Option<WinEvent> {
            None
        }
    }

    pub fn system_lang_is_en() -> bool {
        false
    }

    pub fn now_ms() -> u64 {
        use std::time::{SystemTime, UNIX_EPOCH};
        SystemTime::now().duration_since(UNIX_EPOCH).map_or(0, |d| d.as_millis() as u64)
    }

    pub fn sleep_ms(ms: u64) {
        std::thread::sleep(std::time::Duration::from_millis(ms));
    }

    pub fn audio_write(_pcm: &[i16]) -> Option<usize> {
        None
    }

    pub fn audio_queued_ms() -> Option<u64> {
        None
    }

    pub fn run_program(_name: &str, _args: &str) -> Option<i32> {
        None
    }
}

pub use native::{NativeWindow, audio_queued_ms, audio_write, now_ms, run_program, sleep_ms, system_lang_is_en};

#[cfg(test)]
mod tests {
    use super::*;

    /// `pub const NAME: u64 = N;` inside `pub mod module` of the OS's ABI source.
    fn os_const(src: &str, module: &str, name: &str) -> u64 {
        let body = src.split(&format!("pub mod {module} {{")).nth(1).unwrap_or_else(|| panic!("no module {module}"));
        let body = &body[..body.find("\n}").unwrap()];
        let decl = format!("pub const {name}: u64 = ");
        let v = body.split(&decl).nth(1).unwrap_or_else(|| panic!("no {module}::{name}")).split(';').next().unwrap();
        v.strip_prefix("0x").map_or_else(|| v.parse().unwrap(), |h| u64::from_str_radix(h, 16).unwrap())
    }

    #[test]
    fn numbers_match_the_os() {
        let path = concat!(env!("CARGO_MANIFEST_DIR"), "/../../../../Buitenzorg/kernel/abi/src/lib.rs");
        let src = std::fs::read_to_string(path).expect("the OS sources, next to this repository").replace("\r\n", "\n");
        for (module, name, ours) in [
            ("sysno", "WIN_PRESENT", abi::WIN_PRESENT),
            ("sysno", "PROC_SPAWN", abi::PROC_SPAWN),
            ("sysno", "PROC_WAIT", abi::PROC_WAIT),
            ("sysno", "SETTING", abi::SETTING),
            ("sysno", "AUDIO_WRITE", abi::AUDIO_WRITE),
            ("sysno", "WIN_CTL", abi::WIN_CTL),
            ("win_ctl", "RESIZABLE", abi::CTL_RESIZABLE),
            ("win_ctl", "CLOSE_EVENTS", abi::CTL_CLOSE_EVENTS),
            ("win_ctl", "BUTTONS", abi::CTL_BUTTONS),
            ("win_ctl", "CURSOR", abi::CTL_CURSOR),
            ("pointer_event", "MOVE", abi::EV_MOVE),
            ("pointer_event", "DOWN", abi::EV_DOWN),
            ("pointer_event", "UP", abi::EV_UP),
            ("pointer_event", "WHEEL", abi::EV_WHEEL),
            ("pointer_event", "RESIZE", abi::EV_RESIZE),
            ("pointer_event", "CLOSE", abi::EV_CLOSE),
            ("pointer_event", "BUTTON_DOWN", abi::EV_BUTTON_DOWN),
            ("setting_key", "LANGUAGE", abi::KEY_LANGUAGE),
        ] {
            assert_eq!(os_const(&src, module, name), ours, "{module}::{name}");
        }
    }

    /// Packed the way the kernel's `pack_event` does it.
    fn pack(kind: u64, x: i16, y: i16, buttons: u64, mods: u64) -> u64 {
        mods << 40 | kind << 56 | buttons << 32 | (y as u16 as u64) << 16 | x as u16 as u64
    }

    #[test]
    fn a_left_click_or_a_finger_is_button_0() {
        let want = Some(WinEvent::Down { x: 300, y: 40, button: BUTTON_LEFT, mods: 0 });
        assert_eq!(decode_event(pack(2, 300, 40, 1, 0), false), want);
        assert_eq!(decode_event(pack(2, 300, 40, 0x81, 0), false), want);
    }

    #[test]
    fn other_buttons_and_modifiers() {
        assert_eq!(decode_event(pack(14, 5, 6, 2, 0), false), Some(WinEvent::Down { x: 5, y: 6, button: BUTTON_RIGHT, mods: 0 }));
        assert_eq!(decode_event(pack(14, 5, 6, 4, 0), false), Some(WinEvent::Down { x: 5, y: 6, button: BUTTON_MIDDLE, mods: 0 }));
        assert_eq!(decode_event(pack(2, 5, 6, 1, 1), false), Some(WinEvent::Down { x: 5, y: 6, button: BUTTON_LEFT, mods: MOD_SHIFT }));
    }

    #[test]
    fn drags_only_when_asked_for() {
        assert_eq!(decode_event(pack(1, -3, 9, 1, 0), true), Some(WinEvent::Drag { x: -3, y: 9, mods: 0 }));
        assert_eq!(decode_event(pack(3, -3, 9, 0, 0), true), Some(WinEvent::Up { x: -3, y: 9 }));
        assert_eq!(decode_event(pack(1, 3, 9, 0, 0), true), None, "no button held");
        assert_eq!(decode_event(pack(1, 3, 9, 1, 0), false), None);
        assert_eq!(decode_event(pack(3, 3, 9, 0, 0), false), None);
    }

    #[test]
    fn wheel_resize_close() {
        let notches = |n: i16| 5u64 << 56 | (n as u16 as u64) << 40;
        assert_eq!(decode_event(notches(2), false), Some(WinEvent::Wheel { dy: 2 }));
        assert_eq!(decode_event(notches(-1), false), Some(WinEvent::Wheel { dy: -1 }));
        assert_eq!(decode_event(pack(6, 1276, 660, 0, 0), false), Some(WinEvent::Resize { w: 1276, h: 660 }));
        assert_eq!(decode_event(pack(8, 0, 0, 0, 0), false), Some(WinEvent::Close));
    }
}
