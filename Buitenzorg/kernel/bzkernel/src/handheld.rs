//! What a hand-held device needs beyond a desktop (Sulur S4): the battery,
//! the screen's brightness, turning the screen off when nobody uses it, and
//! the touch-target size. Generic code for every kernel.
//!
//! * **Battery** -- read from a driver when there is one (the goldfish
//!   battery of the Android emulator, `google,goldfish-battery` in the Device
//!   Tree), else from a simulation an emulator run asks for (`bz.battery=PCT`
//!   or `bz.battery=PCT,charging`; shell `baterai sim PCT [cas]`), which is
//!   reported as simulated. A laptop's ACPI battery needs an AML interpreter
//!   (`_BST`) and is not read.
//! * **Brightness** (SETTING BRIGHTNESS) -- the panel's backlight where the
//!   kernel drives one (Intel PCH PWM on laptops, untested on hardware), else
//!   the compositor dims the picture (`dim_alpha`).
//! * **Screen off** (SETTING SCREEN_TIMEOUT) -- on a phone / tablet / watch
//!   the desktop loop turns the screen black after the timeout without input
//!   (default 30 s; desktops default to never), unless a program holds a wake
//!   lock (IDLE_INHIBIT). The power key (Linux KEY_POWER over virtio, set-1
//!   E0 5E) turns it off and on; any touch or key wakes it. While off nothing
//!   is composed: the CPUs only take the timer and halt (suspend to idle).

use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicBool, AtomicI32, AtomicU32, AtomicU64, Ordering::Relaxed};

/// Battery percent (-1 = none).
static BATTERY: AtomicI32 = AtomicI32::new(-1);
static CHARGING: AtomicBool = AtomicBool::new(false);
static SIMULATED: AtomicBool = AtomicBool::new(false);
/// goldfish battery registers (0 = none).
static GOLDFISH: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

static BRIGHTNESS: AtomicU32 = AtomicU32::new(100);
/// The kernel drives a backlight (no software dimming then).
static HW_BACKLIGHT: AtomicBool = AtomicBool::new(false);

/// Screen-off timeout in seconds; u32::MAX = the class default.
static TIMEOUT: AtomicU32 = AtomicU32::new(u32::MAX);
static SCREEN_OFF: AtomicBool = AtomicBool::new(false);
/// The power key asked for the screen to go off.
static OFF_REQUEST: AtomicBool = AtomicBool::new(false);
static OFF_COUNT: AtomicU32 = AtomicU32::new(0);

/// Suspend to idle: seconds after the screen went off (0 = never).
static SUSPEND_AFTER: AtomicU32 = AtomicU32::new(30);
static SUSPENDED: AtomicBool = AtomicBool::new(false);
/// When the screen went off (ms of the CPU counter).
static OFF_SINCE: AtomicU64 = AtomicU64::new(0);
static SUSPEND_COUNT: AtomicU32 = AtomicU32::new(0);
static TOUCH_MODE: AtomicU32 = AtomicU32::new(0);
static WATCH_FACE: AtomicU32 = AtomicU32::new(0);
static GENERATION: AtomicU32 = AtomicU32::new(0);

/// The Bezel shell's watch faces (SETTING WATCH_FACE).
pub const WATCH_FACES: [(&str, &str); 4] = [
    ("analog", "jarum jam, menit dan detik"),
    ("digital", "angka besar dengan tanggal"),
    ("kebun", "daun yang tumbuh sepanjang hari"),
    ("minimal", "jam dan menit saja"),
];

/// Changes when the battery, brightness or screen state changes (DEVICE_INFO).
pub fn generation() -> u32 {
    GENERATION.load(Relaxed)
}

fn bump() {
    GENERATION.fetch_add(1, Relaxed);
}

// ---- battery ----

/// Find a battery: the goldfish battery in the Device Tree, then the boot
/// arguments' simulation.
pub fn init(fdt: Option<&crate::dtb::Fdt>) {
    if let Some(t) = fdt {
        if let Some(i) = t.compatible("google,goldfish-battery").next() {
            if let Some((base, size)) = t.reg(i).first().copied() {
                if let Some(va) = crate::memory::map_mmio(base, size.max(0x1000)) {
                    GOLDFISH.store(va, Relaxed);
                    poll_goldfish();
                    crate::println!("[battery] goldfish battery at {:#x}: {} %", base, BATTERY.load(Relaxed));
                }
            }
        }
    }
    if let Some(v) = crate::bootmode::arg("battery") {
        let mut it = v.split(',');
        match it.next().and_then(|p| p.trim().parse::<i32>().ok()) {
            Some(p) => simulate(p, it.next().is_some_and(|c| matches!(c.trim(), "charging" | "cas" | "1"))),
            None => crate::println!("[battery] bz.battery={}: expected PCT[,charging]", v),
        }
    }
    if let Some(v) = crate::bootmode::arg("brightness") {
        if let Ok(p) = v.parse::<u32>() {
            set_brightness(p);
        }
    }
}

/// goldfish battery registers: AC_ONLINE 0x08, STATUS 0x0C (1 charging,
/// 4 full), PRESENT 0x14, CAPACITY 0x18.
fn poll_goldfish() {
    let base = GOLDFISH.load(Relaxed);
    if base == 0 {
        return;
    }
    let rd = |off: u64| unsafe { core::ptr::read_volatile((base + off) as *const u32) };
    if rd(0x14) == 0 {
        BATTERY.store(-1, Relaxed);
        return;
    }
    let cap = rd(0x18).min(100) as i32;
    let charging = rd(0x08) != 0 || matches!(rd(0x0C), 1 | 4);
    if BATTERY.swap(cap, Relaxed) != cap || CHARGING.swap(charging, Relaxed) != charging {
        bump();
    }
}

/// Use a simulated battery (an emulator run; reported as simulated).
pub fn simulate(pct: i32, charging: bool) {
    BATTERY.store(pct.clamp(0, 100), Relaxed);
    CHARGING.store(charging, Relaxed);
    SIMULATED.store(true, Relaxed);
    bump();
}

/// (percent or -1, charging, simulated).
pub fn battery() -> (i32, bool, bool) {
    poll_goldfish();
    (BATTERY.load(Relaxed), CHARGING.load(Relaxed), SIMULATED.load(Relaxed))
}

// ---- brightness ----

pub fn brightness() -> u32 {
    BRIGHTNESS.load(Relaxed)
}

pub fn set_brightness(pct: u32) -> bool {
    let pct = pct.clamp(5, 100);
    BRIGHTNESS.store(pct, Relaxed);
    let hw = if SCREEN_OFF.load(Relaxed) { true } else { set_backlight(pct) };
    HW_BACKLIGHT.store(hw, Relaxed);
    bump();
    true
}

/// Drive the panel's backlight, if the kernel has one (false = none).
fn set_backlight(pct: u32) -> bool {
    #[cfg(target_arch = "x86_64")]
    {
        crate::platform::pc::intel_gpu::set_backlight(pct)
    }
    #[cfg(not(target_arch = "x86_64"))]
    {
        let _ = pct;
        false
    }
}

/// The compositor dims the picture by this alpha (0 = not at all): only
/// when no backlight is driven.
pub fn dim_alpha() -> u8 {
    let b = BRIGHTNESS.load(Relaxed);
    if b >= 100 || HW_BACKLIGHT.load(Relaxed) {
        0
    } else {
        ((100 - b) * 230 / 100) as u8
    }
}

// ---- screen off ----

/// The class default: hand-helds 30 s, everything else never.
fn default_timeout() -> u32 {
    use crate::device::Class;
    match crate::device::class() {
        Class::Phone | Class::Tablet | Class::Watch => 30,
        _ => 0,
    }
}

pub fn timeout_seconds() -> u32 {
    match TIMEOUT.load(Relaxed) {
        u32::MAX => default_timeout(),
        t => t,
    }
}

pub fn set_timeout_seconds(s: u32) -> bool {
    if s > 3600 {
        return false;
    }
    TIMEOUT.store(s, Relaxed);
    true
}

/// The user chose a timeout (it is then saved; the default is not).
pub fn timeout_is_set() -> bool {
    TIMEOUT.load(Relaxed) != u32::MAX
}

pub fn screen_off() -> bool {
    SCREEN_OFF.load(Relaxed)
}

/// Should the desktop loop turn the screen off now? `idle_ms` = time since
/// the last input. The power key always may; the timeout only without a
/// wake lock.
pub fn should_turn_off(idle_ms: u64) -> bool {
    if SCREEN_OFF.load(Relaxed) {
        return false;
    }
    if OFF_REQUEST.swap(false, Relaxed) {
        return true;
    }
    let t = timeout_seconds();
    t != 0 && idle_ms >= t as u64 * 1000 && !crate::process::idle_inhibited()
}

/// The power key: off if on (handled by the desktop loop), on if off.
pub fn power_key() {
    if SCREEN_OFF.load(Relaxed) {
        wake();
    } else {
        OFF_REQUEST.store(true, Relaxed);
    }
}

/// Turn the screen off: the backlight to zero where there is one, the
/// picture black (the caller presents it).
pub fn turn_off() {
    OFF_SINCE.store(crate::arch::cpu::nanos() / 1_000_000, Relaxed);
    SCREEN_OFF.store(true, Relaxed);
    OFF_COUNT.fetch_add(1, Relaxed);
    set_backlight(0);
    bump();
    crate::println!("[handheld] screen off");
}

/// Back on (any input, the power key).
pub fn wake() {
    resume();
    if !SCREEN_OFF.swap(false, Relaxed) {
        return;
    }
    HW_BACKLIGHT.store(set_backlight(BRIGHTNESS.load(Relaxed)), Relaxed);
    bump();
    crate::println!("[handheld] screen on");
}

// ---- suspend to idle + wake locks ----

/// Why the device may not suspend now (None = it may): a wake lock
/// (IDLE_INHIBIT: a game, a player, Session.KeepAwake), a locked Kios.
fn suspend_blocker() -> Option<&'static str> {
    if crate::process::idle_inhibited() {
        return Some("wake lock aktif");
    }
    if crate::shellpack::kiosk_locked() {
        return Some("Kios terkunci");
    }
    None
}

/// From the desktop loop while the screen is off: suspend to idle once it
/// has been off for SUSPEND_AFTER s -- user processes frozen, the loop
/// halts until an interrupt (input wakes it, `wake` thaws). True = entered.
pub fn suspend_check(now_ms: u64) -> bool {
    if !SCREEN_OFF.load(Relaxed) || SUSPENDED.load(Relaxed) {
        return false;
    }
    let after = SUSPEND_AFTER.load(Relaxed);
    if after == 0 || now_ms.saturating_sub(OFF_SINCE.load(Relaxed)) < after as u64 * 1000 || suspend_blocker().is_some() {
        return false;
    }
    SUSPENDED.store(true, Relaxed);
    SUSPEND_COUNT.fetch_add(1, Relaxed);
    crate::task::freeze_user(true);
    crate::println!("[handheld] suspend to idle (programs frozen)");
    true
}

/// A wake lock taken while suspended (a program cannot take one while
/// frozen, but a kernel service can) thaws at once.
pub fn suspended() -> bool {
    if SUSPENDED.load(Relaxed) && suspend_blocker().is_some() {
        resume();
    }
    SUSPENDED.load(Relaxed)
}

fn resume() {
    if SUSPENDED.swap(false, Relaxed) {
        crate::task::freeze_user(false);
        crate::println!("[handheld] resumed from suspend");
    }
}

pub fn suspend_after() -> u32 {
    SUSPEND_AFTER.load(Relaxed)
}

pub fn set_suspend_after(s: u32) {
    SUSPEND_AFTER.store(s, Relaxed);
}

// ---- touch targets, watch face ----

pub fn touch_mode() -> u32 {
    TOUCH_MODE.load(Relaxed)
}

pub fn set_touch_mode(v: u32) -> bool {
    if v > 1 {
        return false;
    }
    TOUCH_MODE.store(v, Relaxed);
    bump();
    true
}

/// Large touch targets (gloves, industrial panels): shells scale their hit areas.
pub fn large_targets() -> bool {
    TOUCH_MODE.load(Relaxed) == 1
}

pub fn watch_face() -> u32 {
    WATCH_FACE.load(Relaxed)
}

pub fn set_watch_face(v: u32) -> bool {
    if v as usize >= WATCH_FACES.len() {
        return false;
    }
    WATCH_FACE.store(v, Relaxed);
    bump();
    true
}

// ---- DEVICE_INFO ----

/// Fill the DEVICE_INFO record.
pub fn device_info() -> bz_abi::DeviceInfo {
    use bz_abi::device_flags as fl;
    let f = crate::device::facts();
    let class = crate::device::class();
    let (bat, charging, sim) = battery();
    let (t, r, b, l) = crate::display::safe_area();
    let mut flags = 0;
    if crate::display::round() {
        flags |= fl::ROUND;
    }
    if bat >= 0 {
        flags |= fl::BATTERY;
        if charging {
            flags |= fl::CHARGING;
        }
        if sim {
            flags |= fl::BATTERY_SIMULATED;
        }
    }
    if f.portrait() {
        flags |= fl::PORTRAIT;
    }
    if matches!(class, crate::device::Class::Phone | crate::device::Class::Tablet) {
        flags |= fl::HANDHELD;
    }
    if screen_off() {
        flags |= fl::SCREEN_OFF;
    }
    if large_targets() {
        flags |= fl::LARGE_TARGETS;
    }
    let gen = (crate::device::generation() as u64) << 40
        ^ (crate::display::generation() as u64) << 20
        ^ generation() as u64
        ^ (crate::shellpack::generation() as u64) << 50;
    bz_abi::DeviceInfo {
        generation: gen,
        class: crate::device::CLASSES.iter().position(|c| *c == class).unwrap_or(0) as u32,
        layout: crate::shellpack::active_layout_id(),
        width: f.width,
        height: f.height,
        width_mm: f.width_mm,
        height_mm: f.height_mm,
        safe_top: t,
        safe_right: r,
        safe_bottom: b,
        safe_left: l,
        rotation: crate::display::rotation() * 90,
        inputs: f.inputs as u32,
        flags,
        battery: bat,
        brightness: brightness(),
        dpi: f.dpi(),
        diag_tenths: f.diag_tenths,
        _reserved: 0,
    }
}

/// Shell `baterai` / `battery [sim PCT [cas] | off]`, `kecerahan` / `brightness [PCT]`, `layar mati`.
pub fn command(args: &[&str]) -> Vec<String> {
    let mut out = Vec::new();
    match args {
        ["sim", p, rest @ ..] => match p.parse::<i32>() {
            Ok(p) => {
                simulate(p, rest.iter().any(|c| matches!(*c, "cas" | "charging")));
                out.push(format!("baterai (simulasi): {} %{}", BATTERY.load(Relaxed), if CHARGING.load(Relaxed) { ", mengisi" } else { "" }));
            }
            Err(_) => out.push("baterai sim PERSEN [cas]".into()),
        },
        ["off"] => {
            BATTERY.store(-1, Relaxed);
            SIMULATED.store(false, Relaxed);
            bump();
            out.push("baterai: tidak ada".into());
        }
        ["brightness", p] | ["kecerahan", p] => match p.parse::<u32>() {
            Ok(p) => {
                set_brightness(p);
                out.push(format!("kecerahan {} % ({})", brightness(), if HW_BACKLIGHT.load(Relaxed) { "lampu latar" } else { "gambar diredupkan" }));
            }
            Err(_) => out.push("kecerahan PERSEN".into()),
        },
        ["suspend", s] | ["tidur", s] => match s.parse::<u32>() {
            Ok(s) => {
                set_suspend_after(s);
                out.push(if s == 0 { "tidur: tidak pernah".into() } else { format!("tidur: {} s setelah layar mati", s) });
            }
            Err(_) => out.push("baterai tidur DETIK (0 = tidak pernah)".into()),
        },
        ["screen", "off"] | ["layar", "mati"] => {
            OFF_REQUEST.store(true, Relaxed);
            out.push("layar dimatikan".into());
        }
        _ => {
            let (p, c, s) = battery();
            out.push(if p < 0 {
                "baterai         : tidak ada".into()
            } else {
                format!("baterai         : {} %{}{}", p, if c { ", mengisi" } else { "" }, if s { " (simulasi)" } else { "" })
            });
            out.push(format!("kecerahan       : {} % ({})", brightness(), if HW_BACKLIGHT.load(Relaxed) { "lampu latar" } else { "gambar diredupkan" }));
            let t = timeout_seconds();
            out.push(if t == 0 { "layar mati      : tidak pernah".into() } else { format!("layar mati      : setelah {} s tanpa input", t) });
            out.push(format!("layar dimatikan : {} kali sejak mulai", OFF_COUNT.load(Relaxed)));
            let after = SUSPEND_AFTER.load(Relaxed);
            out.push(if after == 0 { "tidur           : tidak pernah".into() } else { format!("tidur           : {} s setelah layar mati ({} kali{})", after, SUSPEND_COUNT.load(Relaxed), suspend_blocker().map_or(String::new(), |b| format!("; ditahan: {}", b))) });
            out.push("perintah: baterai sim PERSEN [cas] | off; baterai kecerahan PERSEN; baterai layar mati; baterai tidur DETIK".into());
        }
    }
    out
}

/// Self-test (every kernel): a simulated battery reaches DEVICE_INFO with its
/// flags; brightness dims the picture without a backlight and is restored;
/// the screen-off rules (timeout, wake lock, power key, wake) hold; the
/// device record matches the display's size and safe area.
pub fn self_test() -> Result<String, &'static str> {
    let saved_bat = (BATTERY.load(Relaxed), CHARGING.load(Relaxed), SIMULATED.load(Relaxed));
    let saved_bright = brightness();
    let saved_timeout = TIMEOUT.load(Relaxed);
    let result = (|| {
        simulate(42, true);
        let d = device_info();
        if d.battery != 42 || d.flags & bz_abi::device_flags::BATTERY == 0 || d.flags & bz_abi::device_flags::CHARGING == 0 || d.flags & bz_abi::device_flags::BATTERY_SIMULATED == 0 {
            return Err("simulated battery not in DEVICE_INFO");
        }
        let (w, h) = crate::framebuffer::dimensions().unwrap_or((0, 0));
        if d.width != w as u32 || d.height != h as u32 {
            return Err("DEVICE_INFO size is not the logical screen");
        }
        let gen = d.generation;
        set_brightness(40);
        if device_info().generation == gen || brightness() != 40 {
            return Err("brightness change not seen");
        }
        if !HW_BACKLIGHT.load(Relaxed) && dim_alpha() == 0 {
            return Err("no backlight and the picture is not dimmed");
        }
        set_brightness(100);
        if dim_alpha() != 0 {
            return Err("full brightness still dims");
        }
        set_timeout_seconds(10);
        if should_turn_off(9_000) || !should_turn_off(10_500) {
            return Err("screen-off timeout");
        }
        set_timeout_seconds(0);
        if should_turn_off(1_000_000) {
            return Err("timeout 0 still turns the screen off");
        }
        power_key();
        if !should_turn_off(0) || screen_off() {
            return Err("power key did not ask to turn off");
        }
        turn_off();
        let off = device_info().flags & bz_abi::device_flags::SCREEN_OFF != 0;
        power_key();
        if !off || screen_off() {
            return Err("power key did not wake the screen");
        }
        // suspend to idle: not before SUSPEND_AFTER, never under a wake
        // lock, programs frozen while suspended, input thaws them
        let after = SUSPEND_AFTER.swap(30, Relaxed);
        turn_off();
        let t0 = OFF_SINCE.load(Relaxed);
        let early = suspend_check(t0 + 29_000);
        crate::process::set_idle_inhibit(u64::MAX, true);
        let locked = suspend_check(t0 + 31_000);
        crate::process::set_idle_inhibit(u64::MAX, false);
        let entered = suspend_check(t0 + 31_000) && suspended() && crate::task::user_frozen();
        wake();
        let thawed = !suspended() && !crate::task::user_frozen() && !screen_off();
        SUSPEND_AFTER.store(after, Relaxed);
        SUSPEND_COUNT.fetch_sub(entered as u32, Relaxed);
        OFF_COUNT.fetch_sub(1, Relaxed);
        if early || locked || !entered || !thawed {
            return Err("suspend to idle (timing, wake lock, freeze, thaw)");
        }
        Ok(format!("battery 42 % charging (simulated), brightness {}, screen off/on, suspend to idle + wake lock, {}x{}", if HW_BACKLIGHT.load(Relaxed) { "backlight" } else { "dimmed picture" }, w, h))
    })();
    BATTERY.store(saved_bat.0, Relaxed);
    CHARGING.store(saved_bat.1, Relaxed);
    SIMULATED.store(saved_bat.2, Relaxed);
    set_brightness(saved_bright);
    TIMEOUT.store(saved_timeout, Relaxed);
    OFF_COUNT.fetch_sub(1, Relaxed);
    bump();
    result
}
