//! The touch screen of the official Raspberry Pi 7" display (DSI, FT5406
//! controller), after Linux `rpi-ft5406`.
//!
//! The FT5406 hangs off an I2C bus the VideoCore owns: the firmware reads it
//! and writes the contacts into a memory buffer we hand it (mailbox tag
//! SET_TOUCHBUF 0x0004801f; older firmware lends its own: GET_TOUCHBUF
//! 0x0004000f). The buffer:
//!
//! ```text
//! 0 device_mode  1 gesture_id  2 num_points (99 = nothing new)
//! 3 + 6 * i: xh xl yh yl res res   for each contact i < 10
//!   x = (xh & 0xf) << 8 | xl, event = xh >> 6 (0 down, 1 up, 2 contact)
//!   y = (yh & 0xf) << 8 | yl, id = yh >> 4
//! ```
//!
//! After reading we write 99 back. The panel is 800x480. Polled from the
//! desktop loop at most every ~17 ms (the firmware updates at 60 Hz).
//!
//! **Untested on hardware**: QEMU has no DSI display, and the boards used so
//! far have none. Without the display the firmware refuses both tags and
//! `init` reports "no touch screen".

use core::sync::atomic::{AtomicU64, Ordering};

const SET_TOUCHBUF: u32 = 0x0004_801f;
const GET_TOUCHBUF: u32 = 0x0004_000f;
const NO_NEWS: u8 = 99;
const MAX_POINTS: usize = 10;
/// The official display's panel size.
const PANEL_W: u32 = 800;
const PANEL_H: u32 = 480;

/// Virtual address of the touch buffer (0 = no touch screen).
static BUF: AtomicU64 = AtomicU64::new(0);
static LAST_POLL_MS: AtomicU64 = AtomicU64::new(0);
static FRAMES: AtomicU64 = AtomicU64::new(0);

/// Contacts of one buffer: (id, x, y) in panel pixels, released ones left out.
/// None = nothing new.
pub fn parse(b: &[u8]) -> Option<([(u8, u32, u32); MAX_POINTS], usize)> {
    let n = *b.get(2)?;
    if n == NO_NEWS {
        return None;
    }
    let mut out = [(0u8, 0u32, 0u32); MAX_POINTS];
    let mut k = 0;
    for i in 0..(n as usize).min(MAX_POINTS) {
        let p = 3 + 6 * i;
        let Some(&[xh, xl, yh, yl]) = b.get(p..p + 4).and_then(|s| <&[u8; 4]>::try_from(s).ok()) else { break };
        if xh >> 6 == 1 {
            continue; // lifted
        }
        let x = ((xh as u32 & 0xF) << 8 | xl as u32).min(PANEL_W - 1);
        let y = ((yh as u32 & 0xF) << 8 | yl as u32).min(PANEL_H - 1);
        out[k] = (yh >> 4, x, y);
        k += 1;
    }
    Some((out, k))
}

/// Find the official display's touch buffer. Pi 4 / 400 / CM4 only.
pub fn init() -> bool {
    if !super::cyw43::present() && !is_cm4() {
        return false;
    }
    // our page (the bus sees RAM below 1 GiB at phys | 0xC000_0000)
    let mut virt = 0u64;
    if let Some((phys, ptr)) = crate::memory::alloc_dma_frame() {
        if phys < 0x4000_0000 {
            unsafe { ptr.add(2).write_volatile(NO_NEWS) };
            crate::arch::cpu::dma_sync(ptr as u64, 64);
            let mut v = [phys as u32 | 0xC000_0000];
            if crate::arch::aarch64::rpi::firmware_property(SET_TOUCHBUF, &mut v) && v[0] == 0 {
                virt = ptr as u64;
            }
        }
    }
    if virt == 0 {
        // older firmware: its own buffer
        let mut v = [0u32];
        if crate::arch::aarch64::rpi::firmware_property(GET_TOUCHBUF, &mut v) && v[0] != 0 {
            virt = crate::memory::phys_to_virt((v[0] & 0x3FFF_FFFF) as u64);
        }
    }
    if virt == 0 {
        crate::println!("[touch] ft5406: no touch screen (no official DSI display)");
        return false;
    }
    BUF.store(virt, Ordering::Release);
    crate::println!("[touch] ft5406: official display touch screen, {}x{}, buffer at {:#x}", PANEL_W, PANEL_H, virt);
    true
}

fn is_cm4() -> bool {
    let Some(phys) = crate::boot::info().firmware.dtb else { return false };
    let Ok(f) = (unsafe { crate::dtb::Fdt::from_phys(phys) }) else { return false };
    f.nodes[0].strings("compatible").any(|c| c == "raspberrypi,4-compute-module")
}

/// The desktop loop: hand new contacts to the touch layer.
pub fn poll() {
    let base = BUF.load(Ordering::Acquire);
    if base == 0 {
        return;
    }
    let now = crate::arch::cpu::nanos() / 1_000_000;
    if now.saturating_sub(LAST_POLL_MS.load(Ordering::Relaxed)) < 17 {
        return;
    }
    LAST_POLL_MS.store(now, Ordering::Relaxed);
    crate::arch::cpu::dma_sync(base, 64);
    let mut b = [0u8; 3 + 6 * MAX_POINTS];
    for (i, v) in b.iter_mut().enumerate() {
        *v = unsafe { ((base as *const u8).add(i)).read_volatile() };
    }
    let Some((pts, n)) = parse(&b) else { return };
    unsafe { (base as *mut u8).add(2).write_volatile(NO_NEWS) };
    crate::arch::cpu::dma_sync(base, 64);
    let mut contacts = [(0u8, 0u32, 0u32); MAX_POINTS];
    for (i, &(id, x, y)) in pts[..n].iter().enumerate() {
        contacts[i] = (id, x * 65535 / (PANEL_W - 1), y * 65535 / (PANEL_H - 1));
    }
    crate::touch::frame(&contacts[..n]);
    FRAMES.fetch_add(1, Ordering::Relaxed);
}

/// The buffer decoder against hand-made buffers (self-test boot).
pub fn self_test() -> Result<(), &'static str> {
    let mut b = [0u8; 3 + 6 * MAX_POINTS];
    b[2] = NO_NEWS;
    if parse(&b).is_some() {
        return Err("99 = nothing new");
    }
    // two contacts: id 0 at (700, 400) touching, id 1 lifted
    b[2] = 2;
    b[3..7].copy_from_slice(&[0x80 | 0x02, 0xBC, 0x01, 0x90]);
    b[9..13].copy_from_slice(&[0x40, 10, 0x10, 10]);
    match parse(&b) {
        Some((p, 1)) if p[0] == (0, 700, 400) => Ok(()),
        _ => Err("contact decoding"),
    }
}
