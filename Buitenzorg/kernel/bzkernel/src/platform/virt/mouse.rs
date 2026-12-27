//! Pointer state on Device-Tree boards: there is no PS/2 port, so positions
//! come only from virtio input (mouse / tablet) through `inject_*`. Same API
//! as the PC's `mouse.rs` (state, bounds, injection).

use core::sync::atomic::{AtomicI64, AtomicU64, AtomicU8, Ordering};

static PACKETS: AtomicU64 = AtomicU64::new(0);
static X: AtomicI64 = AtomicI64::new(0);
static Y: AtomicI64 = AtomicI64::new(0);
static BUTTONS: AtomicU8 = AtomicU8::new(0);
static MAX_X: AtomicI64 = AtomicI64::new(0);
static MAX_Y: AtomicI64 = AtomicI64::new(0);

/// No PS/2 controller here.
#[allow(dead_code)]
pub fn init() -> bool {
    false
}

/// Largest x / y a *relative* pointer may reach: the main screen, or every
/// display side by side when the desktop is extended (`displays.rs`). An
/// absolute device (tablet, touch) keeps addressing the main screen.
static SPAN_X: AtomicI64 = AtomicI64::new(0);
static SPAN_Y: AtomicI64 = AtomicI64::new(0);

/// Let relative motion roam a `w` x `h` area (all displays); the position is kept.
pub fn set_span(w: usize, h: usize) {
    SPAN_X.store(w.saturating_sub(1) as i64, Ordering::Relaxed);
    SPAN_Y.store(h.saturating_sub(1) as i64, Ordering::Relaxed);
}

pub fn set_bounds(w: usize, h: usize) {
    MAX_X.store(w.saturating_sub(1) as i64, Ordering::Relaxed);
    MAX_Y.store(h.saturating_sub(1) as i64, Ordering::Relaxed);
    SPAN_X.store(w.saturating_sub(1) as i64, Ordering::Relaxed);
    SPAN_Y.store(h.saturating_sub(1) as i64, Ordering::Relaxed);
    X.store(w as i64 / 2, Ordering::Relaxed);
    Y.store(h as i64 / 2, Ordering::Relaxed);
}

fn move_axis(axis: &AtomicI64, d: i64, max: &AtomicI64) {
    let max = max.load(Ordering::Relaxed);
    let mut v = axis.load(Ordering::Relaxed) + d;
    if max > 0 {
        v = v.clamp(0, max);
    }
    axis.store(v, Ordering::Relaxed);
}

pub fn inject_relative(dx: i64, dy: i64, buttons: u8) {
    crate::device::note_input(crate::device::input::POINTER);
    let (raw_dx, raw_dy) = crate::display::map_rel(dx, dy);
    let (sx, sy) = crate::touchpad::mouse_apply_motion(raw_dx, raw_dy);
    note_raw(raw_dx, raw_dy);
    move_axis(&X, sx, &SPAN_X);
    move_axis(&Y, sy, &SPAN_Y);
    set_buttons(crate::touchpad::mouse_map_buttons(buttons));
    PACKETS.fetch_add(1, Ordering::Relaxed);
}

pub fn inject_direct(dx: i64, dy: i64, buttons: u8) {
    crate::device::note_input(crate::device::input::POINTER);
    let (dx, dy) = crate::display::map_rel(dx, dy);
    note_raw(dx, dy);
    move_axis(&X, dx, &SPAN_X);
    move_axis(&Y, dy, &SPAN_Y);
    set_buttons(buttons);
    PACKETS.fetch_add(1, Ordering::Relaxed);
}

pub fn inject_absolute(x: i64, y: i64, max_x: i64, max_y: i64, buttons: u8) {
    crate::device::note_input(crate::device::input::POINTER);
    let (x, y, max_x, max_y) = crate::display::map_abs(x, y, max_x, max_y);
    let sx = MAX_X.load(Ordering::Relaxed);
    let sy = MAX_Y.load(Ordering::Relaxed);
    if max_x > 0 && sx > 0 {
        X.store((x.clamp(0, max_x) * sx) / max_x, Ordering::Relaxed);
    }
    if max_y > 0 && sy > 0 {
        Y.store((y.clamp(0, max_y) * sy) / max_y, Ordering::Relaxed);
    }
    set_buttons(buttons);
    PACKETS.fetch_add(1, Ordering::Relaxed);
}

/// Motion of relative devices not yet taken (a window in pointer-lock mode).
static RAW_DX: AtomicI64 = AtomicI64::new(0);
static RAW_DY: AtomicI64 = AtomicI64::new(0);

fn note_raw(dx: i64, dy: i64) {
    RAW_DX.fetch_add(dx, Ordering::Relaxed);
    RAW_DY.fetch_add(dy, Ordering::Relaxed);
}

/// The relative motion since the last call (screen directions: y grows down).
pub fn take_raw() -> (i64, i64) {
    (RAW_DX.swap(0, Ordering::Relaxed), RAW_DY.swap(0, Ordering::Relaxed))
}

/// Put the pointer at (x, y) (pointer lock holds it at a window's centre).
pub fn warp(x: i64, y: i64) {
    X.store(x, Ordering::Relaxed);
    Y.store(y, Ordering::Relaxed);
}

/// Wheel notches not yet taken by the desktop (positive = away from the user,
/// i.e. scroll up -- the Linux REL_WHEEL convention).
static WHEEL: AtomicI64 = AtomicI64::new(0);

/// Wheel notches from any pointing device (PS/2 IntelliMouse, virtio, USB).
pub fn inject_wheel(notches: i64) {
    let notches = crate::touchpad::mouse_map_wheel(notches);
    if notches != 0 {
        WHEEL.fetch_add(notches, Ordering::Relaxed);
        PACKETS.fetch_add(1, Ordering::Relaxed);
    }
}

/// Take the wheel notches accumulated since the last call.
pub fn take_wheel() -> i64 {
    WHEEL.swap(0, Ordering::Relaxed)
}

/// Left-button presses seen (0 -> 1 transitions), so the desktop loop can
/// replay a click that went down and up between two of its samples -- a busy
/// app (a managed one redrawing a blinking caret) can delay the loop past a
/// short click.
static PRESSES: AtomicU64 = AtomicU64::new(0);

/// Right-button presses, counted like `PRESSES` (the desktop's context menu).
static RIGHT_PRESSES: AtomicU64 = AtomicU64::new(0);

fn set_buttons(buttons: u8) {
    let old = BUTTONS.swap(buttons & 0x07, Ordering::Relaxed);
    if old & 1 == 0 && buttons & 1 != 0 {
        PRESSES.fetch_add(1, Ordering::Relaxed);
    }
    if old & 2 == 0 && buttons & 2 != 0 {
        RIGHT_PRESSES.fetch_add(1, Ordering::Relaxed);
    }
}

/// Number of left-button presses so far.
pub fn presses() -> u64 {
    PRESSES.load(Ordering::Relaxed)
}

/// Number of right-button presses so far (a press and release between two
/// samples of the desktop loop still counts).
pub fn right_presses() -> u64 {
    RIGHT_PRESSES.load(Ordering::Relaxed)
}

/// (x, y, buttons, packet count).
pub fn state() -> (i64, i64, u8, u64) {
    (X.load(Ordering::Relaxed), Y.load(Ordering::Relaxed), BUTTONS.load(Ordering::Relaxed), PACKETS.load(Ordering::Relaxed))
}
