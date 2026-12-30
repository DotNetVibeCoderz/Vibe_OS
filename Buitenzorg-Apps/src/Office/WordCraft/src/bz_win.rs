//! Native Buitenzorg OS POSIX/ABI v1 windowing & framebuffer blit bridge for WordCraft.
//! On Buitenzorg OS (x86_64/aarch64-unknown-linux-musl linked with libbz.a),
//! directly drives BZ_WIN_CREATE, BZ_WIN_CTL, BZ_DRAW_BLIT, BZ_WIN_PRESENT,
//! BZ_WIN_EVENT and BZ_KEY_READ. On PC hosts, runs in headless verification mode.

#[allow(dead_code)]
#[derive(Clone, Copy, Debug)]
pub enum WinEvent {
    Down { x: i32, y: i32, button: i32 },
    Wheel { dy: i32 },
    Resize { w: i32, h: i32 },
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

#[cfg(all(target_os = "linux", target_env = "musl"))]
mod native {
    use super::WinEvent;

    const BZ_WIN_CTL: u64 = 38;
    const BZ_WIN_PRESENT: u64 = 8;
    const WC_RESIZABLE: u64 = 6;
    const WC_CLOSE_EVENTS: u64 = 8;
    const WC_BUTTONS: u64 = 11;
    const WC_EVENTS: u64 = 12;
    const BZN_SETTING: u64 = 53;

    const EV_DOWN: i32 = 2;
    const EV_WHEEL: i32 = 5;
    const EV_RESIZE: i32 = 6;
    const EV_CLOSE: i32 = 8;

    unsafe extern "C" {
        fn bz_abi_syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64;
        fn bz_abi_win_open(title: *const u8, title_len: usize, w: u32, h: u32) -> u64;
        fn bz_abi_win_blit(
            id: u64,
            x: i32,
            y: i32,
            w: i32,
            h: i32,
            pixels: *const u32,
            pixel_count: usize,
        ) -> u64;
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
    }

    impl NativeWindow {
        pub fn open(title: &str, w: u32, h: u32) -> Option<Self> {
            let id = unsafe { bz_abi_win_open(title.as_ptr(), title.len(), w, h) };
            if id == 0 {
                return None;
            }
            unsafe {
                bz_abi_syscall(BZ_WIN_CTL, WC_RESIZABLE | (id << 8), 1, 0);
                bz_abi_syscall(BZ_WIN_CTL, WC_CLOSE_EVENTS | (id << 8), 1, 0);
                bz_abi_syscall(BZ_WIN_CTL, WC_BUTTONS | (id << 8), 1, 0);
                bz_abi_syscall(BZ_WIN_CTL, WC_EVENTS | (id << 8), 3, 0);
            }
            Some(Self {
                id,
                w,
                h,
                xrgb: vec![0u32; (w as usize) * (h as usize)],
            })
        }

        pub fn resize(&mut self, w: u32, h: u32) {
            if w > 0 && h > 0 {
                self.w = w;
                self.h = h;
                self.xrgb.resize((w as usize) * (h as usize), 0);
            }
        }

        /// Converts straight RGBA8 into Buitenzorg 0x00RRGGBB and blits + presents.
        pub fn present_rgba(&mut self, rgba: &[u8]) {
            let count = (self.w as usize) * (self.h as usize);
            if self.xrgb.len() != count {
                self.xrgb.resize(count, 0);
            }
            let n = count.min(rgba.len() / 4);
            for i in 0..n {
                let p = i * 4;
                let r = rgba[p] as u32;
                let g = rgba[p + 1] as u32;
                let b = rgba[p + 2] as u32;
                self.xrgb[i] = (r << 16) | (g << 8) | b;
            }
            unsafe {
                bz_abi_win_blit(
                    self.id,
                    0,
                    0,
                    self.w as i32,
                    self.h as i32,
                    self.xrgb.as_ptr(),
                    count,
                );
                bz_abi_syscall(BZ_WIN_PRESENT, self.id, 0, 0);
            }
        }

        pub fn poll_event(&self) -> Option<WinEvent> {
            let v = unsafe { bz_abi_win_event(self.id) };
            if v != 0 && v < u64::MAX - 4095 {
                let kind = (v >> 56) as i32;
                let x = (v as u16) as i16 as i32;
                let y = ((v >> 16) as u16) as i16 as i32;
                let button = ((v >> 32) & 7) as i32;
                return match kind {
                    EV_DOWN => Some(WinEvent::Down { x, y, button }),
                    EV_WHEEL => {
                        let dy = ((v >> 40) as u16) as i16 as i32;
                        Some(WinEvent::Wheel { dy })
                    }
                    EV_RESIZE => Some(WinEvent::Resize { w: x, h: y }),
                    EV_CLOSE => Some(WinEvent::Close),
                    _ => None,
                };
            }
            let k = unsafe { bz_abi_key_read() };
            if k != 0 && k < u64::MAX - 4095 {
                return Some(WinEvent::Key(k as u32));
            }
            None
        }
    }

    pub fn system_lang_is_en() -> bool {
        let v = unsafe { bz_abi_syscall(BZN_SETTING, 0, 7, 0) };
        v == 1
    }

    #[allow(dead_code)]
    pub fn now_ms() -> u64 {
        unsafe { bz_abi_clock_nanos() / 1_000_000 }
    }

    pub fn sleep_ms(ms: u64) {
        unsafe { bz_abi_sleep_ms(ms) }
    }
}

#[cfg(not(all(target_os = "linux", target_env = "musl")))]
mod native {
    use super::WinEvent;

    pub struct NativeWindow {
        #[allow(dead_code)]
        pub w: u32,
        #[allow(dead_code)]
        pub h: u32,
    }

    impl NativeWindow {
        pub fn open(_title: &str, _w: u32, _h: u32) -> Option<Self> {
            None
        }
        pub fn resize(&mut self, w: u32, h: u32) {
            self.w = w;
            self.h = h;
        }
        pub fn present_rgba(&mut self, _rgba: &[u8]) {}
        pub fn poll_event(&self) -> Option<WinEvent> {
            None
        }
    }

    pub fn system_lang_is_en() -> bool {
        false
    }

    #[allow(dead_code)]
    pub fn now_ms() -> u64 {
        0
    }

    pub fn sleep_ms(ms: u64) {
        std::thread::sleep(std::time::Duration::from_millis(ms));
    }
}

pub use native::*;
