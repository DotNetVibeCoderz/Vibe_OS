//! Device profile (Sulur S0): what kind of device this is -- desktop, tablet,
//! phone, TV, watch or HMI panel -- so the shell, the on-screen keyboard and
//! adaptive apps can follow it.
//!
//! The class is derived from **facts** (screen size in pixels and inches,
//! round or not, which inputs exist) by a **rule table** whose thresholds are
//! parameters: built-in defaults, overridable in `/disk/SHELLRULES.CFG`
//! (`key=value`, `#` comments). It can also be forced:
//!
//! 1. at boot: `bz.profile=phone` in the boot arguments or the fw_cfg file
//!    `opt/buitenzorg/profile` (emulators, CI) -- wins over everything;
//! 2. by the user: `/disk/DEVICE.CFG` (`profile=...`, `orientation=...`),
//!    written by the SETTING keys `DEVICE_PROFILE` / `ORIENTATION` and the
//!    shell's `device set`;
//! 3. otherwise the rules decide.
//!
//! Facts change at run time (a keyboard is plugged in, the first touch
//! arrives): [`note_input`] records an input kind, [`class`] re-evaluates.
//! `device why` / `shell why` print the facts and the rule that won.

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, AtomicU8, Ordering};
use spin::Mutex;

/// Device classes, in the order of the `DEVICE_PROFILE` setting (0 = automatic).
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Class {
    Desktop,
    Tablet,
    Phone,
    Tv,
    Watch,
    Hmi,
}

pub const CLASSES: [Class; 6] = [Class::Desktop, Class::Tablet, Class::Phone, Class::Tv, Class::Watch, Class::Hmi];

impl Class {
    pub fn name(self) -> &'static str {
        match self {
            Class::Desktop => "desktop",
            Class::Tablet => "tablet",
            Class::Phone => "phone",
            Class::Tv => "tv",
            Class::Watch => "watch",
            Class::Hmi => "hmi",
        }
    }
    /// The Indonesian label (Pengaturan).
    pub fn label(self) -> &'static str {
        match self {
            Class::Desktop => "Desktop / laptop",
            Class::Tablet => "Tablet",
            Class::Phone => "Ponsel",
            Class::Tv => "TV",
            Class::Watch => "Jam tangan",
            Class::Hmi => "Panel HMI / kios",
        }
    }
    pub fn parse(s: &str) -> Option<Class> {
        let s = s.trim().to_ascii_lowercase();
        CLASSES.iter().copied().find(|c| c.name() == s).or(match s.as_str() {
            "pc" | "laptop" => Some(Class::Desktop),
            "ponsel" | "hp" | "handphone" => Some(Class::Phone),
            "jam" | "smartwatch" => Some(Class::Watch),
            "kios" | "kiosk" | "iot" => Some(Class::Hmi),
            _ => None,
        })
    }
}

/// Input kinds ([`note_input`]), a bit mask in the facts.
pub mod input {
    pub const KEYBOARD: u8 = 1;
    pub const POINTER: u8 = 2;
    pub const TOUCH: u8 = 4;
    pub const REMOTE: u8 = 8;
    pub const GAMEPAD: u8 = 16;
    pub const PEN: u8 = 32;
}

/// What the rules look at.
#[derive(Clone, Debug, PartialEq)]
pub struct Facts {
    pub width: u32,
    pub height: u32,
    /// Physical size in millimetres (0 = unknown).
    pub width_mm: u32,
    pub height_mm: u32,
    /// Diagonal in tenths of an inch (measured, else guessed: `size_guessed`).
    pub diag_tenths: u32,
    pub size_guessed: bool,
    pub round: bool,
    pub inputs: u8,
    /// Most touch contacts a touch device reports (0 = no touch screen).
    pub touch_contacts: u8,
    pub battery: bool,
}

impl Facts {
    pub fn portrait(&self) -> bool {
        self.height > self.width
    }
    pub fn has(&self, kind: u8) -> bool {
        self.inputs & kind != 0
    }
    pub fn dpi(&self) -> u32 {
        let px = isqrt(self.width as u64 * self.width as u64 + self.height as u64 * self.height as u64);
        if self.diag_tenths == 0 {
            0
        } else {
            (px * 10 / self.diag_tenths as u64) as u32
        }
    }
}

/// The thresholds of the class rules (inches in tenths).
#[derive(Clone, Debug, PartialEq)]
pub struct Rules {
    pub watch_max: u32,
    pub phone_min: u32,
    pub phone_max: u32,
    pub tablet_max: u32,
    pub tv_min: u32,
    /// DPI assumed for a landscape screen of unknown size (a monitor).
    pub guess_dpi: u32,
    /// Width assumed for a portrait screen of unknown size (a hand-held).
    pub guess_portrait_width: u32,
    /// Whether a phone / tablet needs a touch screen.
    pub touch_required: bool,
}

impl Rules {
    pub const fn defaults() -> Rules {
        Rules { watch_max: 20, phone_min: 40, phone_max: 70, tablet_max: 130, tv_min: 320, guess_dpi: 96, guess_portrait_width: 28, touch_required: true }
    }

    /// Apply `key=value` lines over the defaults; unknown keys are reported.
    pub fn parse(text: &str) -> (Rules, Vec<String>) {
        let mut r = Rules::defaults();
        let mut problems = Vec::new();
        for (n, raw) in text.lines().enumerate() {
            let line = raw.split('#').next().unwrap_or("").trim();
            if line.is_empty() {
                continue;
            }
            let Some((k, v)) = line.split_once('=') else {
                problems.push(format!("baris {}: '{}' bukan key=value", n + 1, line));
                continue;
            };
            let (k, v) = (k.trim(), v.trim());
            let tenths = parse_tenths(v);
            let slot = match k {
                "watch_max_in" => Some(&mut r.watch_max),
                "phone_min_in" => Some(&mut r.phone_min),
                "phone_max_in" => Some(&mut r.phone_max),
                "tablet_max_in" => Some(&mut r.tablet_max),
                "tv_min_in" => Some(&mut r.tv_min),
                "guess_portrait_width_in" => Some(&mut r.guess_portrait_width),
                _ => None,
            };
            match (k, slot, tenths) {
                (_, Some(s), Some(t)) => *s = t,
                ("guess_dpi", _, _) => match v.parse::<u32>() {
                    Ok(d) if (30..=1000).contains(&d) => r.guess_dpi = d,
                    _ => problems.push(format!("baris {}: guess_dpi '{}'", n + 1, v)),
                },
                ("touch_required", _, _) => r.touch_required = matches!(v, "yes" | "ya" | "1" | "true"),
                (_, Some(_), None) => problems.push(format!("baris {}: angka inci '{}'", n + 1, v)),
                _ => problems.push(format!("baris {}: kunci tidak dikenal '{}'", n + 1, k)),
            }
        }
        (r, problems)
    }

    pub fn text(&self) -> String {
        format!(
            "watch_max_in={}\nphone_min_in={}\nphone_max_in={}\ntablet_max_in={}\ntv_min_in={}\nguess_dpi={}\nguess_portrait_width_in={}\ntouch_required={}\n",
            inch(self.watch_max),
            inch(self.phone_min),
            inch(self.phone_max),
            inch(self.tablet_max),
            inch(self.tv_min),
            self.guess_dpi,
            inch(self.guess_portrait_width),
            if self.touch_required { "yes" } else { "no" }
        )
    }
}

/// Where a decision came from.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Source {
    Boot,
    Config,
    Rules,
}

/// The class the rules give for `f`, with the rule that decided it.
pub fn classify(f: &Facts, r: &Rules) -> (Class, String) {
    let d = f.diag_tenths;
    if f.round {
        return (Class::Watch, "layar bundar -> watch".into());
    }
    if d > 0 && d < r.watch_max {
        return (Class::Watch, format!("diagonal {}\" < watch_max_in {}\" -> watch", inch(d), inch(r.watch_max)));
    }
    if d >= r.tv_min {
        return (Class::Tv, format!("diagonal {}\" >= tv_min_in {}\" -> tv", inch(d), inch(r.tv_min)));
    }
    if f.has(input::REMOTE) && !f.has(input::POINTER) && !f.has(input::TOUCH) {
        return (Class::Tv, "remote tanpa mouse / sentuh -> tv".into());
    }
    let touch_ok = f.has(input::TOUCH) || !r.touch_required;
    let touch_note = if f.has(input::TOUCH) { "sentuh" } else { "touch_required=no" };
    if touch_ok && d >= r.phone_min && d < r.phone_max {
        return (Class::Phone, format!("{} + diagonal {}\" dalam [{}\", {}\") -> phone", touch_note, inch(d), inch(r.phone_min), inch(r.phone_max)));
    }
    if touch_ok && d >= r.phone_max && d < r.tablet_max && !f.has(input::KEYBOARD) {
        return (Class::Tablet, format!("{} tanpa keyboard + diagonal {}\" < tablet_max_in {}\" -> tablet", touch_note, inch(d), inch(r.tablet_max)));
    }
    (Class::Desktop, "tidak ada aturan lain yang cocok -> desktop".into())
}

/// Fill the diagonal from the pixel size when the physical size is unknown.
pub fn estimate(f: &mut Facts, r: &Rules) {
    if f.width_mm > 0 && f.height_mm > 0 {
        let mm = isqrt(f.width_mm as u64 * f.width_mm as u64 + f.height_mm as u64 * f.height_mm as u64);
        f.diag_tenths = ((mm * 100 + 127) / 254) as u32;
        f.size_guessed = false;
        return;
    }
    if f.width == 0 || f.height == 0 {
        f.diag_tenths = 0;
        f.size_guessed = true;
        return;
    }
    let px = isqrt(f.width as u64 * f.width as u64 + f.height as u64 * f.height as u64);
    f.diag_tenths = if f.portrait() {
        // a hand-held: the short side is about guess_portrait_width inches
        (px * r.guess_portrait_width as u64 / f.width as u64) as u32
    } else {
        (px * 10 / r.guess_dpi.max(1) as u64) as u32
    };
    f.size_guessed = true;
}

// --- live state ----------------------------------------------------------

/// Bootstrapped facts (screen + panel size); inputs live in `INPUTS`.
static FACTS: Mutex<Option<Facts>> = Mutex::new(None);
static RULES: Mutex<Option<Rules>> = Mutex::new(None);
static INPUTS: AtomicU8 = AtomicU8::new(0);
static TOUCH_CONTACTS: AtomicU8 = AtomicU8::new(0);
/// Forced class: 0 none, else 1 + index into CLASSES; per source.
static BOOT_CLASS: AtomicU8 = AtomicU8::new(0);
static USER_CLASS: AtomicU8 = AtomicU8::new(0);
/// ORIENTATION setting: 0 automatic, 1 landscape, 2 portrait.
static ORIENTATION: AtomicU8 = AtomicU8::new(0);
/// Bumped whenever the class may have changed (shells / apps poll it).
static GENERATION: AtomicU32 = AtomicU32::new(0);

pub const RULES_FILE: &str = "/disk/SHELLRULES.CFG";
pub const CONFIG_FILE: &str = "/disk/DEVICE.CFG";
pub const ORIENTATIONS: [&str; 3] = ["auto", "landscape", "portrait"];

/// Record an input kind (a driver attached one, or its first event arrived).
pub fn note_input(kind: u8) {
    if kind == input::POINTER && crate::touch::injecting() {
        return; // a finger driving the mouse is not a mouse
    }
    let old = INPUTS.fetch_or(kind, Ordering::Relaxed);
    if old & kind != kind {
        GENERATION.fetch_add(1, Ordering::Relaxed);
    }
}

/// A touch screen was found (any contacts).
pub fn has_touch() -> bool {
    TOUCH_CONTACTS.load(Ordering::Relaxed) > 0
}

/// A touch device reports up to `contacts` simultaneous contacts.
pub fn note_touch(contacts: u8) {
    TOUCH_CONTACTS.fetch_max(contacts, Ordering::Relaxed);
    note_input(input::TOUCH);
}

pub fn generation() -> u32 {
    GENERATION.load(Ordering::Relaxed)
}

/// Gather the facts and the overrides (after the framebuffer exists and
/// /disk is mounted). `fdt` = the Device Tree, for a panel's physical size.
pub fn init(fdt: Option<&crate::dtb::Fdt>) {
    let (w, h) = crate::framebuffer::dimensions().unwrap_or((0, 0));
    let mut f = Facts { width: w as u32, height: h as u32, width_mm: 0, height_mm: 0, diag_tenths: 0, size_guessed: true, round: false, inputs: 0, touch_contacts: 0, battery: false };
    if let Some(t) = fdt {
        // a display panel node names its active area (simple-panel, panel-dsi, ...)
        for n in t.nodes.iter() {
            if let (Some(wm), Some(hm)) = (n.u32_prop("width-mm"), n.u32_prop("height-mm")) {
                if wm > 0 && hm > 0 {
                    f.width_mm = wm;
                    f.height_mm = hm;
                    break;
                }
            }
        }
        f.round = t.nodes.iter().any(|n| n.prop("round-display").is_some());
    }
    *FACTS.lock() = Some(f);
    load_rules();
    load_config();
    if let Some(v) = crate::bootmode::arg("profile") {
        match Class::parse(&v) {
            Some(c) => BOOT_CLASS.store(1 + index_of(c) as u8, Ordering::Relaxed),
            None => crate::println!("[device] bz.profile={}: kelas tidak dikenal (desktop/tablet/phone/tv/watch/hmi)", v),
        }
    }
    let (c, src, why) = decide();
    crate::println!("[device] class {} ({}; {}) -- {}", c.name(), source_name(src), facts_line(&facts()), why);
}

/// The facts now (inputs included).
pub fn facts() -> Facts {
    let mut f = FACTS.lock().clone().unwrap_or(Facts { width: 0, height: 0, width_mm: 0, height_mm: 0, diag_tenths: 0, size_guessed: true, round: false, inputs: 0, touch_contacts: 0, battery: false });
    f.inputs = INPUTS.load(Ordering::Relaxed);
    f.touch_contacts = TOUCH_CONTACTS.load(Ordering::Relaxed);
    if f.width == 0 {
        if let Some((w, h)) = crate::framebuffer::dimensions() {
            f.width = w as u32;
            f.height = h as u32;
        }
    }
    estimate(&mut f, &rules());
    f
}

pub fn rules() -> Rules {
    RULES.lock().clone().unwrap_or(Rules::defaults())
}

/// The class in force.
pub fn class() -> Class {
    decide().0
}

/// The class, where it came from and the reason.
pub fn decide() -> (Class, Source, String) {
    let pick = |v: u8| CLASSES.get(v as usize - 1).copied();
    let b = BOOT_CLASS.load(Ordering::Relaxed);
    if b != 0 {
        if let Some(c) = pick(b) {
            return (c, Source::Boot, format!("dipaksa saat boot: bz.profile={}", c.name()));
        }
    }
    let u = USER_CLASS.load(Ordering::Relaxed);
    if u != 0 {
        if let Some(c) = pick(u) {
            return (c, Source::Config, format!("dipilih pengguna: {} profile={}", CONFIG_FILE, c.name()));
        }
    }
    let (c, why) = classify(&facts(), &rules());
    (c, Source::Rules, why)
}

/// Self-tests (shellpack): force the class like a boot override; returns the
/// previous override so it can be put back.
pub fn force_class_for_test(c: Option<Class>) -> Option<Class> {
    let old = BOOT_CLASS.swap(c.map_or(0, |c| 1 + index_of(c) as u8), Ordering::Relaxed);
    GENERATION.fetch_add(1, Ordering::Relaxed);
    CLASSES.get((old as usize).wrapping_sub(1)).copied()
}

fn index_of(c: Class) -> usize {
    CLASSES.iter().position(|x| *x == c).unwrap_or(0)
}

fn source_name(s: Source) -> &'static str {
    match s {
        Source::Boot => "override boot",
        Source::Config => "pilihan pengguna",
        Source::Rules => "otomatis",
    }
}

pub fn facts_line(f: &Facts) -> String {
    let mut inputs = Vec::new();
    for (bit, name) in [(input::KEYBOARD, "keyboard"), (input::POINTER, "mouse"), (input::TOUCH, "sentuh"), (input::REMOTE, "remote"), (input::GAMEPAD, "gamepad"), (input::PEN, "pena")] {
        if f.has(bit) {
            inputs.push(name);
        }
    }
    format!(
        "{}x{} {}, {}\"{} ({} dpi){}, input: {}",
        f.width,
        f.height,
        if f.portrait() { "potret" } else { "lanskap" },
        inch(f.diag_tenths),
        if f.size_guessed { " ditebak" } else { "" },
        f.dpi(),
        if f.round { ", bundar" } else { "" },
        if inputs.is_empty() { "-".to_string() } else { inputs.join("+") }
    )
}

fn load_rules() {
    let text = crate::vfs::read(RULES_FILE).ok().and_then(|b| String::from_utf8(b).ok());
    let rules = match text {
        Some(t) => {
            let (r, problems) = Rules::parse(&t);
            for p in problems {
                crate::println!("[device] {}: {}", RULES_FILE, p);
            }
            r
        }
        None => Rules::defaults(),
    };
    *RULES.lock() = Some(rules);
    GENERATION.fetch_add(1, Ordering::Relaxed);
}

/// DEVICE.CFG lines this module does not own (kept as they are when saving).
static OTHER_LINES: Mutex<Vec<String>> = Mutex::new(Vec::new());

fn load_config() {
    let Some(text) = crate::vfs::read(CONFIG_FILE).ok().and_then(|b| String::from_utf8(b).ok()) else { return };
    let mut other = Vec::new();
    for line in text.lines() {
        match line.split_once('=').map(|(k, v)| (k.trim(), v.trim())) {
            Some(("profile", v)) => USER_CLASS.store(Class::parse(v).map_or(0, |c| 1 + index_of(c) as u8), Ordering::Relaxed),
            Some(("orientation", v)) => {
                ORIENTATION.store(ORIENTATIONS.iter().position(|o| *o == v).unwrap_or(0) as u8, Ordering::Relaxed);
            }
            // the panel's safe area and shape (Sulur S4 / S6)
            Some(("safe", v)) => {
                crate::display::set_panel_safe(v);
                other.push(String::from(line));
            }
            Some(("round", v)) => {
                crate::display::set_round(matches!(v, "yes" | "ya" | "on" | "1" | "true"));
                other.push(String::from(line));
            }
            _ if line.trim_start().starts_with('#') || line.trim().is_empty() => {}
            _ => other.push(String::from(line)),
        }
    }
    *OTHER_LINES.lock() = other;
}

fn save_config() {
    let u = USER_CLASS.load(Ordering::Relaxed);
    let profile = if u == 0 { "auto" } else { CLASSES[u as usize - 1].name() };
    let mut text = format!("# Buitenzorg device profile (Pengaturan > Tampilan, `device set`)\nprofile={}\norientation={}\n", profile, ORIENTATIONS[ORIENTATION.load(Ordering::Relaxed) as usize]);
    for l in OTHER_LINES.lock().iter() {
        text.push_str(l);
        text.push('\n');
    }
    if let Err(e) = crate::vfs::write(CONFIG_FILE, text.as_bytes()) {
        crate::println!("[device] {} not saved: {}", CONFIG_FILE, e);
    }
}

/// SETTING `DEVICE_PROFILE`: 0 = automatic, 1.. = a class (CLASSES order).
pub fn profile_setting() -> u64 {
    USER_CLASS.load(Ordering::Relaxed) as u64
}

pub fn set_profile_setting(v: u64) -> bool {
    if v as usize > CLASSES.len() {
        return false;
    }
    USER_CLASS.store(v as u8, Ordering::Relaxed);
    GENERATION.fetch_add(1, Ordering::Relaxed);
    save_config();
    true
}

/// SETTING `ORIENTATION`: 0 automatic, 1 landscape, 2 portrait (the
/// compositor turns the picture: `display::rotation_for_setting`).
pub fn orientation_setting() -> u64 {
    ORIENTATION.load(Ordering::Relaxed) as u64
}

pub fn set_orientation_setting(v: u64) -> bool {
    if v as usize >= ORIENTATIONS.len() {
        return false;
    }
    ORIENTATION.store(v as u8, Ordering::Relaxed);
    GENERATION.fetch_add(1, Ordering::Relaxed);
    crate::display::request_rotation(crate::display::rotation_for_setting(v));
    save_config();
    true
}

/// The logical screen turned (`display::apply`): the facts follow (sizes swap).
pub fn screen_changed(w: u32, h: u32) {
    if let Some(f) = FACTS.lock().as_mut() {
        if (f.width > f.height) != (w > h) && f.width != f.height {
            core::mem::swap(&mut f.width_mm, &mut f.height_mm);
        }
        f.width = w;
        f.height = h;
    }
    GENERATION.fetch_add(1, Ordering::Relaxed);
}

/// `device [why|set CLASS|auto|rules [reload]]`, also `shell why`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args {
        [] | ["why"] | ["status"] => why_lines(),
        ["set", "auto"] | ["auto"] => {
            set_profile_setting(0);
            let mut v = alloc::vec!["device: kembali otomatis".to_string()];
            v.extend(why_lines());
            v
        }
        ["set", c] => match Class::parse(c) {
            Some(c) => {
                set_profile_setting(1 + index_of(c) as u64);
                let mut v = alloc::vec![format!("device: profil {} disimpan di {}", c.name(), CONFIG_FILE)];
                if BOOT_CLASS.load(Ordering::Relaxed) != 0 {
                    v.push("device: catatan -- override boot (bz.profile=) tetap menang sampai restart".into());
                }
                v
            }
            None => alloc::vec![format!("device: kelas '{}' tidak dikenal (desktop tablet phone tv watch hmi)", c)],
        },
        ["rules"] => rules().text().lines().map(String::from).collect(),
        ["rules", "reload"] => {
            load_rules();
            let mut v = alloc::vec![format!("device: aturan dimuat ulang dari {}", RULES_FILE)];
            v.extend(why_lines());
            v
        }
        ["list"] => CLASSES.iter().map(|c| format!("{:8} {}", c.name(), c.label())).collect(),
        _ => alloc::vec!["pakai: device [why | list | set KELAS | auto | rules [reload]]".into()],
    }
}

fn why_lines() -> Vec<String> {
    let (c, src, why) = decide();
    let f = facts();
    let mut v = alloc::vec![
        format!("kelas perangkat : {} ({})", c.name(), c.label()),
        format!("sumber          : {}", source_name(src)),
        format!("alasan          : {}", why),
        format!("fakta           : {}", facts_line(&f)),
    ];
    if f.touch_contacts > 0 {
        v.push(format!("sentuh          : {} kontak", f.touch_contacts));
    }
    v.push(format!("orientasi       : {}", ORIENTATIONS[ORIENTATION.load(Ordering::Relaxed) as usize]));
    if src != Source::Rules {
        let (auto, why) = classify(&f, &rules());
        v.push(format!("otomatis akan   : {} ({})", auto.name(), why));
    }
    v
}

/// Fake facts through the rule table, a changed threshold from a rules
/// file, and the override order -> `MILESTONE: DEVICE PROFILE OK`.
pub fn self_test() -> bool {
    let r = Rules::defaults();
    let fact = |w: u32, h: u32, wmm: u32, hmm: u32, inputs: u8, round: bool| {
        let mut f = Facts { width: w, height: h, width_mm: wmm, height_mm: hmm, diag_tenths: 0, size_guessed: true, round, inputs, touch_contacts: 0, battery: false };
        estimate(&mut f, &r);
        f
    };
    use input::*;
    let cases: [(&str, Facts, Class); 9] = [
        ("ponsel 6.1\" sentuh", fact(1080, 2340, 64, 139, TOUCH, false), Class::Phone),
        ("tablet 10.5\" sentuh", fact(1640, 2360, 160, 227, TOUCH, false), Class::Tablet),
        ("tablet + keyboard", fact(1640, 2360, 160, 227, TOUCH | KEYBOARD | POINTER, false), Class::Desktop),
        ("TV 55\"", fact(3840, 2160, 1210, 680, REMOTE, false), Class::Tv),
        ("box TV kecil, hanya remote", fact(1920, 1080, 0, 0, REMOTE, false), Class::Tv),
        ("jam bundar", fact(454, 454, 0, 0, TOUCH, true), Class::Watch),
        ("jam 1.6\"", fact(320, 360, 29, 33, TOUCH, false), Class::Watch),
        ("monitor 24\"", fact(1920, 1080, 531, 299, KEYBOARD | POINTER, false), Class::Desktop),
        ("QEMU potret tanpa sentuh", fact(720, 1280, 0, 0, KEYBOARD | POINTER, false), Class::Desktop),
    ];
    let mut ok = true;
    for (name, f, want) in cases.iter() {
        let (got, why) = classify(f, &r);
        if got != *want {
            crate::println!("[device] self-test: {} -> {} ({}), want {}", name, got.name(), why, want.name());
            ok = false;
        }
    }
    // a rules file: touch not required -> the portrait QEMU screen is a phone;
    // a lower TV threshold turns a 24" monitor into a TV
    let (r2, problems) = Rules::parse("# test\ntouch_required = no\ntv_min_in=20\nbogus=1\nphone_max_in = abc\n");
    let qemu = fact(720, 1280, 0, 0, KEYBOARD | POINTER, false);
    let rules_ok = classify(&qemu, &r2).0 == Class::Phone
        && classify(&fact(1920, 1080, 531, 299, KEYBOARD | POINTER, false), &r2).0 == Class::Tv
        && problems.len() == 2
        && r2.phone_max == 70
        && Rules::parse(&r2.text()).0 == r2;
    // guessed sizes: 720x1280 portrait = a 5.7" hand-held, 1280x720 = 15.2" at 96 dpi
    let guess_ok = (qemu.diag_tenths, fact(1280, 720, 0, 0, 0, false).diag_tenths) == (57, 152);
    // override order: boot > user > rules (restored afterwards)
    let (b0, u0) = (BOOT_CLASS.load(Ordering::Relaxed), USER_CLASS.load(Ordering::Relaxed));
    BOOT_CLASS.store(0, Ordering::Relaxed);
    USER_CLASS.store(1 + index_of(Class::Tv) as u8, Ordering::Relaxed);
    let user_wins = decide().0 == Class::Tv && decide().1 == Source::Config;
    BOOT_CLASS.store(1 + index_of(Class::Watch) as u8, Ordering::Relaxed);
    let boot_wins = decide().0 == Class::Watch && decide().1 == Source::Boot;
    BOOT_CLASS.store(b0, Ordering::Relaxed);
    USER_CLASS.store(u0, Ordering::Relaxed);
    let parse_ok = Class::parse("Ponsel") == Some(Class::Phone) && Class::parse("kiosk") == Some(Class::Hmi) && Class::parse("toaster").is_none();
    let all = ok && rules_ok && guess_ok && user_wins && boot_wins && parse_ok;
    if all {
        crate::println!(
            "[kernel] MILESTONE: DEVICE PROFILE OK ({} fake devices classified, rules file parsed, override order boot > user > rules; this device: {})",
            cases.len(),
            class().name()
        );
    } else {
        crate::println!("[device] self-test: cases {} rules {} guess {} ({}) user {} boot {} parse {}", ok, rules_ok, guess_ok, qemu.diag_tenths, user_wins, boot_wins, parse_ok);
    }
    all
}

fn parse_tenths(v: &str) -> Option<u32> {
    let (i, f) = v.split_once('.').unwrap_or((v, "0"));
    let i: u32 = i.trim().parse().ok()?;
    let f: u32 = f.trim().chars().next().map_or(Some(0), |c| c.to_digit(10))?;
    (i < 1000).then_some(i * 10 + f)
}

fn inch(t: u32) -> String {
    format!("{}.{}", t / 10, t % 10)
}

fn isqrt(n: u64) -> u64 {
    if n < 2 {
        return n;
    }
    let mut x = n;
    let mut y = (x + 1) / 2;
    while y < x {
        x = y;
        y = (x + n / x) / 2;
    }
    x
}
