//! Screen rotation and the safe area (Sulur S4), generic code for every kernel.
//!
//! The **panel** is the framebuffer as the hardware scans it out. The desktop
//! is composed on a **logical** screen that is the panel turned by a quarter
//! turn count (`rotation()`, clockwise): with 1 or 3 the logical width is the
//! panel height. `framebuffer::dimensions()` reports the logical size, and
//! the present paths turn the frame onto the panel (`rotate_bands`). Input
//! drivers hand their panel coordinates to `map_abs` / `map_rel`, so touch,
//! tablets and mice follow the picture.
//!
//! The rotation comes from the ORIENTATION setting (automatic = the panel's
//! own shape, landscape, portrait) or `display rotate N` in the shell, and is
//! applied by the desktop loop (`poll`): the window manager gets the new size
//! (`wm::resize_screen`), fitted windows are re-fitted and receive RESIZE.
//!
//! The **safe area** is the part of the logical screen every pixel of which
//! the user can see: a notch, rounded corners, a round watch face or a TV's
//! overscan take the rest. It is configured in panel terms (`bz.safe=T,R,B,L`
//! in the boot arguments, `safe=` in `/disk/DEVICE.CFG`) and turned with the
//! picture; TV overscan (the OVERSCAN setting) adds a percentage on every side.

use alloc::vec::Vec;
use core::sync::atomic::{AtomicBool, AtomicU32, Ordering::Relaxed};
use spin::Mutex;

/// Quarter turns clockwise from the panel to the logical screen (0..=3).
static ROTATION: AtomicU32 = AtomicU32::new(0);
/// A rotation asked for but not yet applied by the desktop loop (u32::MAX = none).
static WANTED: AtomicU32 = AtomicU32::new(u32::MAX);
/// Panel insets (top, right, bottom, left) in panel pixels.
static PANEL_SAFE: Mutex<(u32, u32, u32, u32)> = Mutex::new((0, 0, 0, 0));
/// TV overscan, percent of each side (0..=10).
static OVERSCAN: AtomicU32 = AtomicU32::new(0);
static GENERATION: AtomicU32 = AtomicU32::new(0);
/// The panel is round (a watch face): set from the Device Tree or `bz.round`.
static ROUND: AtomicBool = AtomicBool::new(false);

/// Bumped on every rotation / safe-area change (frame caches, shells).
pub fn generation() -> u32 {
    GENERATION.load(Relaxed)
}

pub fn rotation() -> u32 {
    ROTATION.load(Relaxed)
}

/// The logical screen is the panel turned by a quarter (width and height swap).
pub fn swaps() -> bool {
    rotation() & 1 == 1
}

/// Logical size of a panel of `w` x `h`.
pub fn logical(w: usize, h: usize) -> (usize, usize) {
    if swaps() {
        (h, w)
    } else {
        (w, h)
    }
}

/// A panel position (`x` in 0..=max_x, `y` in 0..=max_y) as a logical one,
/// with the logical maxima: (x, y, max_x, max_y).
pub fn map_abs(x: i64, y: i64, max_x: i64, max_y: i64) -> (i64, i64, i64, i64) {
    map_abs_q(rotation(), x, y, max_x, max_y)
}

fn map_abs_q(q: u32, x: i64, y: i64, max_x: i64, max_y: i64) -> (i64, i64, i64, i64) {
    let (x, y) = (x.clamp(0, max_x), y.clamp(0, max_y));
    match q {
        1 => (y, max_x - x, max_y, max_x),
        2 => (max_x - x, max_y - y, max_x, max_y),
        3 => (max_y - y, x, max_y, max_x),
        _ => (x, y, max_x, max_y),
    }
}

/// A relative movement on the panel as a logical one.
pub fn map_rel(dx: i64, dy: i64) -> (i64, i64) {
    match rotation() {
        1 => (dy, -dx),
        2 => (-dx, -dy),
        3 => (-dy, dx),
        _ => (dx, dy),
    }
}

/// Turn rows `y0..y1` of the logical frame `src` (`lw` x `lh`) onto the panel
/// frame `dst` (panel size; resized as needed).
pub fn rotate_bands(src: &[u32], lw: usize, lh: usize, bands: &[(usize, usize)], dst: &mut Vec<u32>) {
    rotate_bands_q(rotation(), src, lw, lh, bands, dst)
}

fn rotate_bands_q(q: u32, src: &[u32], lw: usize, lh: usize, bands: &[(usize, usize)], dst: &mut Vec<u32>) {
    let (pw, ph) = if q & 1 == 1 { (lh, lw) } else { (lw, lh) };
    if dst.len() != pw * ph {
        dst.clear();
        dst.resize(pw * ph, 0);
    }
    if src.len() < lw * lh {
        return;
    }
    for &(y0, y1) in bands {
        for ly in y0..y1.min(lh) {
            let row = &src[ly * lw..(ly + 1) * lw];
            match q {
                1 => {
                    // logical (lx, ly) -> panel (pw - 1 - ly, lx)
                    let px = pw - 1 - ly;
                    for (lx, &p) in row.iter().enumerate() {
                        dst[lx * pw + px] = p;
                    }
                }
                2 => {
                    let py = ph - 1 - ly;
                    let out = &mut dst[py * pw..(py + 1) * pw];
                    for (lx, &p) in row.iter().enumerate() {
                        out[pw - 1 - lx] = p;
                    }
                }
                3 => {
                    // logical (lx, ly) -> panel (ly, ph - 1 - lx)
                    for (lx, &p) in row.iter().enumerate() {
                        dst[(ph - 1 - lx) * pw + ly] = p;
                    }
                }
                _ => dst[ly * pw..(ly + 1) * pw].copy_from_slice(row),
            }
        }
    }
}

/// Ask for a rotation (0..=3 quarter turns); the desktop loop applies it.
pub fn request_rotation(q: u32) {
    WANTED.store(q & 3, Relaxed);
}

/// The rotation the ORIENTATION setting asks for on this panel: automatic =
/// none, landscape / portrait = a quarter turn when the panel has the other shape.
pub fn rotation_for_setting(setting: u64) -> u32 {
    let Some((pw, ph)) = crate::framebuffer::panel_dimensions() else { return 0 };
    let panel_portrait = ph > pw;
    match setting {
        1 if panel_portrait => 1,
        2 if !panel_portrait => 1,
        _ => 0,
    }
}

/// Apply a pending rotation (desktop loop). Returns true when the screen changed.
pub fn poll() -> bool {
    let q = WANTED.swap(u32::MAX, Relaxed);
    if q == u32::MAX || q == rotation() {
        return false;
    }
    apply(q);
    true
}

/// Turn the logical screen now: the window manager, pointer bounds, touch
/// scaling and the device facts follow.
pub fn apply(q: u32) {
    ROTATION.store(q & 3, Relaxed);
    GENERATION.fetch_add(1, Relaxed);
    crate::framebuffer::forget_screen();
    if let Some((w, h)) = crate::framebuffer::dimensions() {
        crate::mouse::set_bounds(w, h);
        crate::touch::set_screen(w, h);
        crate::device::screen_changed(w as u32, h as u32);
        crate::wm::resize_screen(w, h);
        crate::println!("[display] rotation {} deg: logical screen {}x{}", q * 90, w, h);
    }
}

/// Panel insets from the boot arguments / DEVICE.CFG ("T,R,B,L" or one value).
pub fn set_panel_safe(text: &str) -> bool {
    let v: Vec<u32> = text.split(',').filter_map(|s| s.trim().parse::<u32>().ok()).collect();
    let s = match v.len() {
        1 => (v[0], v[0], v[0], v[0]),
        4 => (v[0], v[1], v[2], v[3]),
        _ => return false,
    };
    *PANEL_SAFE.lock() = s;
    GENERATION.fetch_add(1, Relaxed);
    true
}

pub fn panel_safe() -> (u32, u32, u32, u32) {
    *PANEL_SAFE.lock()
}

pub fn set_overscan(pct: u32) {
    OVERSCAN.store(pct.min(10), Relaxed);
    GENERATION.fetch_add(1, Relaxed);
}

pub fn overscan() -> u32 {
    OVERSCAN.load(Relaxed)
}

pub fn set_round(on: bool) {
    ROUND.store(on, Relaxed);
    GENERATION.fetch_add(1, Relaxed);
}

pub fn round() -> bool {
    ROUND.load(Relaxed)
}

/// The safe area of the logical screen as insets (top, right, bottom, left).
pub fn safe_area() -> (u32, u32, u32, u32) {
    let (t, r, b, l) = panel_safe();
    let (t, r, b, l) = match rotation() {
        1 => (r, b, l, t),
        2 => (b, l, t, r),
        3 => (l, t, r, b),
        _ => (t, r, b, l),
    };
    let (w, h) = crate::framebuffer::dimensions().map_or((0, 0), |(w, h)| (w as u32, h as u32));
    let o = overscan();
    let (ox, oy) = (w * o / 100, h * o / 100);
    // a round face: the square inside the circle
    let (rx, ry) = if round() {
        let d = w.min(h);
        (d * 146 / 1000 + (w - d) / 2, d * 146 / 1000 + (h - d) / 2)
    } else {
        (0, 0)
    };
    (t.max(oy).max(ry), r.max(ox).max(rx), b.max(oy).max(ry), l.max(ox).max(rx))
}

/// Read `bz.safe=`, `bz.round=` and `bz.rotate=` (boot arguments / fw_cfg).
pub fn init_from_boot() {
    if let Some(v) = crate::bootmode::arg("safe") {
        if !set_panel_safe(&v) {
            crate::println!("[display] bz.safe={}: expected T,R,B,L pixels", v);
        }
    }
    if let Some(v) = crate::bootmode::arg("round") {
        set_round(matches!(v.as_str(), "1" | "yes" | "on" | "true"));
    }
    if let Some(v) = crate::bootmode::arg("rotate") {
        if let Ok(d) = v.parse::<u32>() {
            request_rotation(d / 90);
        }
    }
}

/// Self-test (every kernel, self-test boot): for every quarter turn, a
/// logical frame turned onto the panel puts each pixel where `map_abs` says a
/// touch on that panel spot lands (the picture and the input agree); turning
/// in two bands equals turning at once; and a live quarter turn swaps the
/// window manager's screen and back.
pub fn self_test() -> Result<alloc::string::String, &'static str> {
    let (lw, lh) = (7usize, 5usize);
    let src: Vec<u32> = (0..(lw * lh) as u32).collect();
    for q in 0..4u32 {
        let mut dst = Vec::new();
        rotate_bands_q(q, &src, lw, lh, &[(0, lh)], &mut dst);
        let (pw, ph) = if q & 1 == 1 { (lh, lw) } else { (lw, lh) };
        if dst.len() != pw * ph {
            return Err("rotated frame has the wrong size");
        }
        for py in 0..ph {
            for px in 0..pw {
                let (lx, ly, mx, my) = map_abs_q(q, px as i64, py as i64, pw as i64 - 1, ph as i64 - 1);
                if mx != lw as i64 - 1 || my != lh as i64 - 1 {
                    return Err("map_abs reports the wrong logical size");
                }
                if dst[py * pw + px] != src[ly as usize * lw + lx as usize] {
                    return Err("picture and touch disagree after a rotation");
                }
            }
        }
        let mut two = Vec::new();
        rotate_bands_q(q, &src, lw, lh, &[(0, 2), (2, lh)], &mut two);
        if two != dst {
            return Err("turning in bands differs from turning at once");
        }
    }
    // live: a quarter turn and back
    let before = crate::framebuffer::dimensions();
    let q0 = rotation();
    let mut live = "no screen";
    if let Some((w, h)) = before {
        apply((q0 + 1) & 3);
        let turned = crate::framebuffer::dimensions();
        let wm_turned = crate::wm::screen_size();
        apply(q0);
        if turned != Some((h, w)) || wm_turned.is_some_and(|s| s != (h as i32, w as i32)) {
            return Err("a live rotation did not swap the screen");
        }
        if crate::framebuffer::dimensions() != before {
            return Err("rotating back did not restore the screen");
        }
        live = "live quarter turn and back";
    }
    Ok(alloc::format!("4 rotations: picture = touch mapping, bands = whole; {}", live))
}

/// Shell `display [rotate 0|90|180|270 | safe T,R,B,L | round on|off]`.
pub fn command(args: &[&str]) -> Vec<alloc::string::String> {
    use alloc::format;
    let mut out = Vec::new();
    match args {
        ["rotate", d] | ["rotasi", d] => match d.parse::<u32>() {
            Ok(d) if d % 90 == 0 => {
                request_rotation(d / 90 % 4);
                out.push(format!("display: rotasi {} derajat diminta", d % 360));
            }
            _ => out.push("display: rotasi harus 0, 90, 180 atau 270".into()),
        },
        ["safe", v] => {
            if set_panel_safe(v) {
                crate::wm::resize_screen_same();
                out.push(format!("display: area aman panel {}", v));
            } else {
                out.push("display: safe T,R,B,L (piksel panel)".into());
            }
        }
        ["round", v] => {
            set_round(matches!(*v, "on" | "1" | "yes" | "ya"));
            crate::wm::resize_screen_same();
            out.push(format!("display: layar bundar {}", if round() { "ya" } else { "tidak" }));
        }
        _ => {
            let (pw, ph) = crate::framebuffer::panel_dimensions().unwrap_or((0, 0));
            let (w, h) = crate::framebuffer::dimensions().unwrap_or((0, 0));
            let (t, r, b, l) = safe_area();
            out.push(format!("panel           : {}x{}", pw, ph));
            out.push(format!("layar logis     : {}x{} (rotasi {} derajat)", w, h, rotation() * 90));
            out.push(format!("area aman       : atas {} kanan {} bawah {} kiri {}", t, r, b, l));
            out.push(format!("overscan        : {} %", overscan()));
            out.push(format!("bundar          : {}", if round() { "ya" } else { "tidak" }));
            out.push("perintah: display rotate 0|90|180|270 | safe T,R,B,L | round on|off".into());
        }
    }
    out
}

/// The self-test boot's checks of this phase: rotation and the hand-held
/// layer -> `MILESTONE: ROTATION OK`, `MILESTONE: HANDHELD OK`.
pub fn boot_check() {
    match self_test() {
        Ok(s) => crate::println!("[kernel] MILESTONE: ROTATION OK ({})", s),
        Err(e) => crate::println!("[kernel] rotation self-test FAILED: {}", e),
    }
    match crate::handheld::self_test() {
        Ok(s) => crate::println!("[kernel] MILESTONE: HANDHELD OK ({})", s),
        Err(e) => crate::println!("[kernel] hand-held self-test FAILED: {}", e),
    }
    // Kios: the watchdog's measure + assigned access (open while not locked)
    let kiosk = crate::wm::watchdog_self_test().and_then(|_| {
        if crate::shellpack::launch_allowed("mcalc") && crate::shellpack::launch_name("/disk/MNOTES.DLL") == "mnotes" {
            Ok(())
        } else {
            Err("assigned access refused a launch outside a Kios")
        }
    });
    match kiosk {
        Ok(()) => crate::println!("[kernel] MILESTONE: KIOSK OK (watchdog sees 25 s of unread input, reading resets it; assigned access open outside a locked Kios)"),
        Err(e) => crate::println!("[kernel] Kios self-test FAILED: {}", e),
    }
}
