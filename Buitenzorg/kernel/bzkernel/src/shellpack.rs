//! Shell packages and shell selection (Sulur S3).
//!
//! The window manager draws one of a few **layouts** (`wm.rs` = the shared
//! engine: windows, notifications, the on-screen keyboard; `wm_kebun.rs` = the
//! Kebun desktop chrome; `wm_mobile.rs` = Kebun tablet mode, Kebun Saku, Taman
//! and Kios). A **shell package** names a layout plus the tokens and the fit
//! rules that make it a shell: the built-ins below, and `/disk/SHELLS/*.SHL`
//! (`key=value`, `#` comments, `base=` a built-in to start from).
//!
//! Which shell runs is decided here, in this order:
//!
//! 1. the **recovery key** (Ctrl+Alt+Backspace) -- Kebun for this session; a
//!    Kios with a PIN asks for it first;
//! 2. a boot override `bz.shell=NAME` (bootargs / fw_cfg `opt/buitenzorg/shell`);
//! 3. an active, locked **Kios** -- nothing automatic or manual replaces it
//!    until `shell unlock PIN`;
//! 4. **manual** mode: the pack the user chose (`shell set`, SETTING
//!    `SHELL_PACK`, Pengaturan);
//! 5. **automatic** mode: the user's choice for this device class when it
//!    still fits, else the best score -- `suits` the class +100, `needs` met
//!    (else -60), `prefers` the orientation +/-10, width and round limits as
//!    hard limits, plus the pack's `weight`; a tie keeps the earlier pack.
//!
//! Automatic changes at run time (a keyboard plugged into a tablet, the first
//! touch) wait until the new choice was stable for 2 s, then switch and post
//! a notification. Everything is kept in `/disk/SHELL.CFG`.

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use spin::Mutex;

use crate::device::{self, input, Class, Facts, CLASSES};

pub const DIR: &str = "/disk/SHELLS";
pub const CONFIG_FILE: &str = "/disk/SHELL.CFG";
/// How long a new automatic choice must hold before the shell switches.
pub const SETTLE_MS: u64 = 2000;

/// What the window manager draws.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Layout {
    /// Kebun: desktop, taskbar, Start menu, desktop icons.
    Desktop,
    /// Kebun tablet mode: a tall taskbar, a full-screen launcher, maximized windows.
    Tablet,
    /// Kebun Saku (the Android pattern): status bar, home with a dock,
    /// an app drawer, three navigation buttons, recent apps.
    Saku,
    /// Taman (the iOS pattern): status bar, paged icon grid, a glass dock,
    /// a home indicator, the app switcher.
    Taman,
    /// Kios: one program full screen, no shell; a PIN brings the service menu.
    Kiosk,
    /// Ubin (the tiled-phone pattern): live tiles on a scrolling start
    /// screen, an A-Z list beside it, back / start / search buttons.
    Ubin,
    /// Saku (the PDA pattern): a top bar with the Start menu and the clock,
    /// a Today screen, two soft keys at the bottom.
    Pda,
    /// Kotak Masuk (the keyboard-phone pattern): one hub for every message,
    /// active frames of the running apps, type-to-search shortcuts.
    Hub,
    /// Kartu Layanan (the service-card pattern): cards with live data on the
    /// home screen, a card per app, a control centre.
    Cards,
    /// Layar Lebar (the TV pattern): rows of cards moved through with a remote.
    Tv,
    /// Bezel (the watch pattern): a watch face, a ring of apps, crown turns.
    Watch,
}

impl Layout {
    pub fn name(self) -> &'static str {
        match self {
            Layout::Desktop => "desktop",
            Layout::Tablet => "tablet",
            Layout::Saku => "saku",
            Layout::Taman => "taman",
            Layout::Kiosk => "kios",
            Layout::Ubin => "ubin",
            Layout::Pda => "pda",
            Layout::Hub => "hub",
            Layout::Cards => "kartu",
            Layout::Tv => "tv",
            Layout::Watch => "jam",
        }
    }
    pub const ALL: [Layout; 11] = [Layout::Desktop, Layout::Tablet, Layout::Saku, Layout::Taman, Layout::Kiosk, Layout::Ubin, Layout::Pda, Layout::Hub, Layout::Cards, Layout::Tv, Layout::Watch];
    fn parse(s: &str) -> Option<Layout> {
        Self::ALL.into_iter().find(|l| l.name() == s)
    }
    /// The `bz_abi::shell_layout` value.
    pub fn id(self) -> u32 {
        use bz_abi::shell_layout as l;
        match self {
            Layout::Desktop => l::DESKTOP,
            Layout::Tablet => l::TABLET,
            Layout::Saku => l::SAKU,
            Layout::Taman => l::TAMAN,
            Layout::Kiosk => l::KIOSK,
            Layout::Ubin => l::UBIN,
            Layout::Pda => l::PDA,
            Layout::Hub => l::HUB,
            Layout::Cards => l::CARDS,
            Layout::Tv => l::TV,
            Layout::Watch => l::WATCH,
        }
    }
    /// Windows fill the space between the bars (no free-floating windows).
    pub fn maximizes(self) -> bool {
        self != Layout::Desktop
    }
}

/// Navigation style of the phone shells.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Nav {
    Buttons,
    Gestures,
}

/// One shell package.
#[derive(Clone, Debug, PartialEq)]
pub struct Pack {
    pub name: String,
    pub title: String,
    pub layout: Layout,
    /// Device classes it is made for (bit = 1 << index in `device::CLASSES`).
    pub suits: u8,
    /// Inputs it needs (`device::input` bits; REMOTE = any d-pad).
    pub needs: u8,
    /// 0 any, 1 landscape, 2 portrait.
    pub prefers: u8,
    pub min_width: u32,
    pub max_width: u32,
    /// 0 any, 1 round screens only, 2 square screens only.
    pub round: u8,
    pub weight: i32,
    /// Launcher columns (0 = the layout's default).
    pub columns: u8,
    pub dock: bool,
    pub nav: Nav,
    /// Accent color 0xRRGGBB (0 = the theme's).
    pub accent: u32,
    /// A Kios: once active, only a PIN (or the boot override) changes the shell.
    pub locked: bool,
    /// Where it came from (`None` = built in).
    pub file: Option<String>,
}

fn class_bit(c: Class) -> u8 {
    1 << CLASSES.iter().position(|x| *x == c).unwrap_or(0)
}

fn builtin(name: &str, title: &str, layout: Layout, suits: &[Class], needs: u8, prefers: u8, weight: i32) -> Pack {
    Pack {
        name: name.into(),
        title: title.into(),
        layout,
        suits: suits.iter().fold(0, |m, c| m | class_bit(*c)),
        needs,
        prefers,
        min_width: 0,
        max_width: 0,
        round: 0,
        weight,
        columns: 0,
        dock: matches!(layout, Layout::Tablet | Layout::Saku | Layout::Taman | Layout::Cards),
        nav: if matches!(layout, Layout::Taman | Layout::Hub | Layout::Cards) { Nav::Gestures } else { Nav::Buttons },
        accent: 0,
        locked: layout == Layout::Kiosk,
        file: None,
    }
}

/// The built-in shells, in tie-break order.
pub fn builtins() -> Vec<Pack> {
    use Class::*;
    alloc::vec![
        builtin("kebun", "Kebun", Layout::Desktop, &[Desktop], 0, 0, 50),
        builtin("kebun-tablet", "Kebun (mode tablet)", Layout::Tablet, &[Tablet], input::TOUCH, 1, 65),
        builtin("kebun-saku", "Kebun Saku", Layout::Saku, &[Phone, Tablet, Watch], input::TOUCH, 2, 40),
        builtin("taman", "Taman", Layout::Taman, &[Phone, Tablet], input::TOUCH, 2, 30),
        builtin("kios", "Kios", Layout::Kiosk, &[Hmi], 0, 0, 100),
        builtin("ubin", "Ubin", Layout::Ubin, &[Phone, Tablet], input::TOUCH, 2, 25),
        builtin("saku", "Saku", Layout::Pda, &[Phone], 0, 2, 15),
        builtin("kotak-masuk", "Kotak Masuk", Layout::Hub, &[Phone], input::KEYBOARD, 2, 45),
        builtin("kartu", "Kartu Layanan", Layout::Cards, &[Phone, Tablet], input::TOUCH, 2, 20),
        builtin("layar-lebar", "Layar Lebar", Layout::Tv, &[Tv], 0, 1, 60),
        builtin("bezel", "Bezel", Layout::Watch, &[Watch], 0, 0, 60),
    ]
}

/// Parse a `.SHL` text. `base=` picks the built-in it starts from (default
/// kebun-saku); unknown keys and bad values are reported, not fatal.
pub fn parse(text: &str, packs: &[Pack]) -> Result<(Pack, Vec<String>), String> {
    let mut kv: Vec<(String, String)> = Vec::new();
    for line in text.lines() {
        let line = strip_comment(line);
        if line.is_empty() {
            continue;
        }
        match line.split_once('=') {
            Some((k, v)) => kv.push((k.trim().to_ascii_lowercase(), v.trim().to_string())),
            None => return Err(format!("baris tanpa '=': {}", line)),
        }
    }
    let get = |k: &str| kv.iter().find(|(a, _)| a == k).map(|(_, v)| v.as_str());
    let base_name = get("base").unwrap_or("kebun-saku");
    let mut p = packs.iter().find(|p| p.name == base_name && p.file.is_none()).cloned().ok_or_else(|| format!("base '{}' bukan shell bawaan", base_name))?;
    let name = get("name").ok_or("tidak ada name=")?.to_ascii_lowercase();
    if name.is_empty() || name.len() > 24 || !name.chars().all(|c| c.is_ascii_alphanumeric() || c == '-') {
        return Err(format!("nama '{}' tidak sah (huruf, angka, '-', <= 24)", name));
    }
    p.name = name.clone();
    p.title = name;
    let mut problems = Vec::new();
    let flag = |v: &str| matches!(v, "yes" | "ya" | "on" | "1" | "true");
    for (k, v) in kv.iter() {
        let v = v.as_str();
        match k.as_str() {
            "base" | "name" => {}
            "title" => p.title = v.chars().take(40).collect(),
            "layout" => match Layout::parse(v) {
                Some(l) => p.layout = l,
                None => problems.push(format!("layout '{}' tidak dikenal", v)),
            },
            "suits" => {
                let mut m = 0;
                for c in v.split(',').map(str::trim).filter(|s| !s.is_empty()) {
                    match Class::parse(c) {
                        Some(c) => m |= class_bit(c),
                        None => problems.push(format!("suits: kelas '{}' tidak dikenal", c)),
                    }
                }
                p.suits = m;
            }
            "needs" => {
                let mut m = 0;
                for c in v.split(',').map(str::trim).filter(|s| !s.is_empty()) {
                    m |= match c {
                        "touch" | "sentuh" => input::TOUCH,
                        "pointer" | "mouse" => input::POINTER,
                        "keyboard" => input::KEYBOARD,
                        "dpad" | "remote" => input::REMOTE,
                        "none" => 0,
                        _ => {
                            problems.push(format!("needs: '{}' tidak dikenal", c));
                            0
                        }
                    };
                }
                p.needs = m;
            }
            "prefers" => match v {
                "any" => p.prefers = 0,
                "landscape" | "lanskap" => p.prefers = 1,
                "portrait" | "potret" => p.prefers = 2,
                _ => problems.push(format!("prefers '{}' tidak dikenal", v)),
            },
            "round" => match v {
                "any" => p.round = 0,
                "yes" | "ya" => p.round = 1,
                "no" | "tidak" => p.round = 2,
                _ => problems.push(format!("round '{}' tidak dikenal", v)),
            },
            "min_width" | "max_width" | "weight" | "columns" => match v.parse::<i32>() {
                Ok(n) if n >= 0 && n <= 100_000 => match k.as_str() {
                    "min_width" => p.min_width = n as u32,
                    "max_width" => p.max_width = n as u32,
                    "weight" => p.weight = n.min(1000),
                    _ if (2..=8).contains(&n) => p.columns = n as u8,
                    _ => problems.push(format!("columns {} di luar 2..8", n)),
                },
                _ => problems.push(format!("{}: '{}' bukan angka", k, v)),
            },
            "dock" => p.dock = flag(v),
            "nav" => match v {
                "buttons" | "tombol" => p.nav = Nav::Buttons,
                "gestures" | "gestur" => p.nav = Nav::Gestures,
                _ => problems.push(format!("nav '{}' tidak dikenal", v)),
            },
            "accent" => match u32::from_str_radix(v.trim_start_matches('#'), 16) {
                Ok(c) if c <= 0xFF_FFFF => p.accent = c,
                _ => problems.push(format!("accent '{}' bukan warna #RRGGBB", v)),
            },
            "locked" => p.locked = flag(v),
            _ => problems.push(format!("kunci '{}' tidak dikenal", k)),
        }
    }
    Ok((p, problems))
}

/// A line without its comment: '#' starts one at the start of the line or
/// after a space, so `accent=#7CC4A4` keeps its value.
fn strip_comment(line: &str) -> &str {
    let b = line.as_bytes();
    let cut = (0..b.len()).find(|&i| b[i] == b'#' && (i == 0 || b[i - 1] == b' ' || b[i - 1] == b'\t')).unwrap_or(b.len());
    line[..cut].trim()
}

/// Score of `p` for a device of class `c` with facts `f`; None = it cannot run there.
pub fn score(p: &Pack, c: Class, f: &Facts) -> Option<i32> {
    if p.min_width > 0 && f.width < p.min_width || p.max_width > 0 && f.width > p.max_width {
        return None;
    }
    if p.round == 1 && !f.round || p.round == 2 && f.round {
        return None;
    }
    let suits = p.suits & class_bit(c) != 0;
    if p.locked && !suits {
        return None; // a Kios is never an automatic fallback
    }
    let mut s = p.weight + if suits { 100 } else { 0 };
    let have = f.inputs | if f.inputs & (input::GAMEPAD | input::REMOTE) != 0 { input::REMOTE } else { 0 };
    if p.needs & have != p.needs {
        s -= 60;
    }
    match (p.prefers, f.portrait()) {
        (1, false) | (2, true) => s += 10,
        (1, true) | (2, false) => s -= 10,
        _ => {}
    }
    Some(s)
}

/// The automatic choice: the user's pick for this class if it can run, else
/// the best score. Returns (index, reason).
pub fn auto_pick(packs: &[Pack], c: Class, f: &Facts, class_choice: Option<&str>) -> (usize, String) {
    if let Some(n) = class_choice {
        if let Some(i) = packs.iter().position(|p| p.name == n) {
            if score(&packs[i], c, f).is_some() {
                return (i, format!("pilihan pengguna untuk kelas {} ({} class.{}={})", c.name(), CONFIG_FILE, c.name(), n));
            }
        }
    }
    let mut best: Option<(usize, i32)> = None;
    for (i, p) in packs.iter().enumerate() {
        if let Some(s) = score(p, c, f) {
            if best.map_or(true, |(_, b)| s > b) {
                best = Some((i, s));
            }
        }
    }
    match best {
        Some((i, s)) => {
            let p = &packs[i];
            let fit = if p.suits & class_bit(c) != 0 { format!("cocok untuk {}", c.name()) } else { format!("tidak ada shell khusus {}; yang paling dekat", c.name()) };
            (i, format!("skor {} tertinggi ({}, bobot {})", s, fit, p.weight))
        }
        None => (0, "tidak ada shell yang muat; Kebun".into()),
    }
}

/// `/disk/SHELL.CFG`.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Config {
    pub manual: bool,
    /// The manual pack.
    pub pack: String,
    /// Automatic mode: the user's pick per device class.
    pub per_class: Vec<(String, String)>,
    pub kiosk_app: String,
    /// "salt:sha256" hex, empty = no PIN.
    pub kiosk_pin: String,
    /// Assigned access: other programs the Kios program may start
    /// (`kiosk.allow=a,b`); everything else is refused while it is locked.
    pub kiosk_allow: Vec<String>,
    /// Watchdog: seconds an unanswered window may wait before the Kios
    /// program is restarted (`kiosk.watchdog=`; None = 20, 0 = off).
    pub kiosk_watchdog: Option<u32>,
    /// A better shell after a run-time change (rotation, a keyboard or touch
    /// screen plugged in): 0 ask (a dialog offers it), 1 switch at once,
    /// 2 never (`switch=ask|always|never`).
    pub switch: u8,
}

impl Config {
    pub fn parse(text: &str) -> Config {
        let mut c = Config::default();
        for line in text.lines() {
            let line = strip_comment(line);
            let Some((k, v)) = line.split_once('=') else { continue };
            let (k, v) = (k.trim(), v.trim());
            match k {
                "mode" => c.manual = v == "manual",
                "pack" => c.pack = v.into(),
                "kiosk.app" => c.kiosk_app = v.into(),
                "kiosk.pin" => c.kiosk_pin = v.into(),
                "kiosk.allow" => c.kiosk_allow = v.split(',').map(|a| a.trim().to_ascii_lowercase()).filter(|a| !a.is_empty()).collect(),
                "kiosk.watchdog" => c.kiosk_watchdog = v.parse().ok(),
                "switch" => {
                    c.switch = match v {
                        "always" => 1,
                        "never" => 2,
                        _ => 0,
                    }
                }
                _ => {
                    if let Some(cls) = k.strip_prefix("class.") {
                        c.per_class.push((cls.into(), v.into()));
                    }
                }
            }
        }
        c
    }
    pub fn text(&self) -> String {
        let mut s = String::from("# Buitenzorg shell (Pengaturan > Tampilan > Shell, `shell set|auto`)\n");
        s += &format!("mode={}\n", if self.manual { "manual" } else { "auto" });
        if !self.pack.is_empty() {
            s += &format!("pack={}\n", self.pack);
        }
        for (c, p) in self.per_class.iter() {
            s += &format!("class.{}={}\n", c, p);
        }
        if !self.kiosk_app.is_empty() {
            s += &format!("kiosk.app={}\n", self.kiosk_app);
        }
        if !self.kiosk_pin.is_empty() {
            s += &format!("kiosk.pin={}\n", self.kiosk_pin);
        }
        if !self.kiosk_allow.is_empty() {
            s += &format!("kiosk.allow={}\n", self.kiosk_allow.join(","));
        }
        if let Some(w) = self.kiosk_watchdog {
            s += &format!("kiosk.watchdog={}\n", w);
        }
        if self.switch != 0 {
            s += &format!("switch={}\n", if self.switch == 1 { "always" } else { "never" });
        }
        s
    }
    fn class_choice(&self, c: Class) -> Option<&str> {
        self.per_class.iter().find(|(k, _)| k == c.name()).map(|(_, v)| v.as_str())
    }
}

/// Inputs to one decision (all of it, so the self-test can fake every part).
pub struct Situation<'a> {
    pub packs: &'a [Pack],
    pub class: Class,
    pub facts: &'a Facts,
    pub config: &'a Config,
    pub boot: Option<&'a str>,
    /// The active pack's name (a locked Kios stays).
    pub active: Option<&'a str>,
    pub recovery: bool,
}

/// Where a decision came from.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Source {
    Recovery,
    Boot,
    KioskLock,
    Manual,
    Auto,
}

impl Source {
    pub fn label(self) -> &'static str {
        match self {
            Source::Recovery => "tombol pemulihan",
            Source::Boot => "override boot",
            Source::KioskLock => "Kios terkunci",
            Source::Manual => "manual",
            Source::Auto => "otomatis",
        }
    }
}

/// Decide the shell: (index into `packs`, source, reason).
pub fn decide_in(s: &Situation) -> (usize, Source, String) {
    let find = |n: &str| s.packs.iter().position(|p| p.name == n);
    if s.recovery {
        return (find("kebun").unwrap_or(0), Source::Recovery, "Ctrl+Alt+Backspace: Kebun sampai restart atau `shell auto`".into());
    }
    if let Some(b) = s.boot {
        match find(b) {
            Some(i) => return (i, Source::Boot, format!("dipaksa saat boot: bz.shell={}", b)),
            None => {} // reported once by init()
        }
    }
    if let Some(i) = s.active.and_then(find) {
        if s.packs[i].locked {
            return (i, Source::KioskLock, format!("{} terkunci; `shell unlock PIN` untuk keluar", s.packs[i].title));
        }
    }
    if s.config.manual {
        if let Some(i) = find(&s.config.pack) {
            return (i, Source::Manual, format!("dipilih pengguna ({} pack={})", CONFIG_FILE, s.config.pack));
        }
    }
    let (i, why) = auto_pick(s.packs, s.class, s.facts, s.config.class_choice(s.class));
    (i, Source::Auto, why)
}

// ---------------------------------------------------------------- state

struct State {
    packs: Vec<Pack>,
    config: Config,
    boot: Option<String>,
    active: usize,
    source: Source,
    why: String,
    recovery: bool,
    /// An automatic change waiting to settle: (index, since ms).
    pending: Option<(usize, u64)>,
    /// device::generation() / config changes seen by `tick`.
    seen_gen: u32,
    started: bool,
    /// A better shell offered to the user (switch = ask): (index, why).
    offer: Option<(usize, String)>,
    /// An offer the user turned down, for the device state it was made in:
    /// (index, device generation) -- not offered again until something changes.
    declined: Option<(usize, u32)>,
    /// (class, portrait) when the shell was last decided: only a change of
    /// these (rotation, dock, a profile change) is offered; an input seen
    /// for the first time (a phone's first touch) just completes the facts.
    basis: Option<(Class, bool)>,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);
/// Bumped whenever the active shell changed (the WM polls it).
static GENERATION: AtomicU32 = AtomicU32::new(0);
/// Self-tests drive `tick` without logging or notifications.
static QUIET: AtomicBool = AtomicBool::new(false);

pub fn generation() -> u32 {
    GENERATION.load(Ordering::Relaxed)
}

fn with<R>(f: impl FnOnce(&mut State) -> R) -> R {
    let mut g = STATE.lock();
    let st = g.get_or_insert_with(|| State {
        packs: builtins(),
        config: Config::default(),
        boot: None,
        active: 0,
        source: Source::Auto,
        why: "Kebun (belum diputuskan)".into(),
        recovery: false,
        pending: None,
        seen_gen: u32::MAX,
        started: false,
        offer: None,
        declined: None,
        basis: None,
    });
    f(st)
}

fn decide_state(st: &State) -> (usize, Source, String) {
    let (class, _, _) = device::decide();
    let facts = device::facts();
    let active = st.started.then(|| st.packs[st.active].name.as_str());
    decide_in(&Situation { packs: &st.packs, class, facts: &facts, config: &st.config, boot: st.boot.as_deref(), active, recovery: st.recovery })
}

/// What a shell offer depends on: the device class and orientation now.
fn basis_now() -> (Class, bool) {
    (device::decide().0, device::facts().portrait())
}

fn apply(st: &mut State, pick: (usize, Source, String)) -> bool {
    st.basis = Some(basis_now());
    let changed = !st.started || pick.0 != st.active;
    st.active = pick.0;
    st.source = pick.1;
    st.why = pick.2;
    st.pending = None;
    st.started = true;
    if changed {
        GENERATION.fetch_add(1, Ordering::Relaxed);
    }
    changed
}

/// The active shell.
pub fn active() -> Pack {
    with(|st| st.packs[st.active].clone())
}

/// The active shell's layout as a `bz_abi::shell_layout` value (DEVICE_INFO).
pub fn active_layout_id() -> u32 {
    with(|st| st.packs[st.active].layout.id())
}

/// Every known shell (built-ins, then packages).
pub fn packs() -> Vec<Pack> {
    with(|st| st.packs.clone())
}

/// Load `/disk/SHELLS/*.SHL`, `/disk/SHELL.CFG` and the boot override, then
/// decide (no settling delay). Call after /disk is mounted and the device
/// profile is known; again any time (`shell reload`).
pub fn init() {
    let n = load_packages();
    let cfg = crate::vfs::read(CONFIG_FILE).ok().and_then(|b| String::from_utf8(b).ok()).map(|t| Config::parse(&t)).unwrap_or_default();
    let boot = crate::bootmode::arg("shell").map(|s| s.trim().to_ascii_lowercase());
    let (name, why, src) = with(|st| {
        st.config = cfg;
        if let Some(b) = &boot {
            if !st.packs.iter().any(|p| &p.name == b) {
                crate::println!("[shell] bz.shell={}: shell tidak dikenal (shell list)", b);
            }
        }
        st.boot = boot;
        st.seen_gen = device::generation();
        let pick = decide_state(st);
        apply(st, pick);
        (st.packs[st.active].name.clone(), st.why.clone(), st.source)
    });
    crate::println!("[shell] active: {} ({}: {}){}", name, src.label(), why, if n > 0 { format!("; {} package(s) from {}", n, DIR) } else { String::new() });
}

fn load_packages() -> usize {
    let entries = crate::vfs::list_entries(DIR).unwrap_or_default();
    let mut found: Vec<Pack> = Vec::new();
    let base = builtins();
    for e in entries.iter().filter(|e| !e.is_dir && e.name.to_ascii_uppercase().ends_with(".SHL")) {
        let path = format!("{}/{}", DIR, e.name);
        let Some(text) = crate::vfs::read(&path).ok().and_then(|b| String::from_utf8(b).ok()) else { continue };
        match parse(&text, &base) {
            Ok((mut p, problems)) => {
                for pr in problems {
                    crate::println!("[shell] {}: {}", path, pr);
                }
                if base.iter().any(|b| b.name == p.name) || found.iter().any(|f| f.name == p.name) {
                    crate::println!("[shell] {}: nama '{}' sudah dipakai", path, p.name);
                    continue;
                }
                p.file = Some(path);
                found.push(p);
            }
            Err(e) => crate::println!("[shell] {}: bukan paket shell: {}", path, e),
        }
    }
    let n = found.len();
    with(|st| {
        let keep = st.packs.get(st.active).map(|p| p.name.clone());
        st.packs = base;
        st.packs.extend(found);
        st.active = keep.and_then(|k| st.packs.iter().position(|p| p.name == k)).unwrap_or(0);
    });
    n
}

fn save_config(cfg: &Config) {
    if let Err(e) = crate::vfs::write(CONFIG_FILE, cfg.text().as_bytes()) {
        crate::println!("[shell] {} not saved: {}", CONFIG_FILE, e);
    }
}

/// Desktop loop: re-decide when the device changed; an automatic change
/// takes effect once it held for `SETTLE_MS`. Returns true when the active
/// shell changed (the caller tells the WM and posts a notification).
pub fn tick(now_ms: u64) -> bool {
    let changed = {
        let mut g = STATE.lock();
        let Some(st) = g.as_mut() else { return false };
        if !st.started {
            return false;
        }
        let gen = device::generation();
        if gen == st.seen_gen && st.pending.is_none() {
            return false;
        }
        st.seen_gen = gen;
        let pick = decide_state(st);
        if pick.0 == st.active {
            st.pending = None;
            if st.offer.take().is_some() {
                OFFERS.fetch_add(1, Ordering::Relaxed); // the device went back
            }
            st.source = pick.1;
            st.why = pick.2;
            return false;
        }
        if pick.1 != Source::Auto {
            if st.offer.take().is_some() {
                OFFERS.fetch_add(1, Ordering::Relaxed);
            }
            apply(st, pick)
        } else {
            match st.pending {
                Some((i, since)) if i == pick.0 => {
                    if now_ms.saturating_sub(since) < SETTLE_MS {
                        return false;
                    }
                    let same_basis = st.basis == Some(basis_now());
                    match st.config.switch {
                        1 => apply(st, pick),
                        // same class and orientation: new facts (an input
                        // seen for the first time), not a change to ask about
                        0 if same_basis => apply(st, pick),
                        2 => {
                            st.pending = None;
                            return false;
                        }
                        _ => {
                            // ask: offer it once per device state; the WM shows
                            // the dialog, `answer` acts on the reply
                            st.pending = None;
                            if st.declined != Some((pick.0, gen)) && st.offer.as_ref().map(|o| o.0) != Some(pick.0) {
                                st.offer = Some((pick.0, pick.2));
                                OFFERS.fetch_add(1, Ordering::Relaxed);
                            }
                            return false;
                        }
                    }
                }
                _ => {
                    st.pending = Some((pick.0, now_ms));
                    return false;
                }
            }
        }
    };
    if changed && !QUIET.load(Ordering::Relaxed) {
        let p = active();
        let why = with(|st| st.why.clone());
        crate::println!("[shell] active: {} (otomatis: {})", p.name, why);
        crate::notify::post("shell", &format!("Shell: {}", p.title), &format!("{} -- `shell set NAMA` untuk memilih sendiri", why));
    }
    changed
}

/// Bumped whenever an offer appears or goes (the WM polls it).
static OFFERS: AtomicU32 = AtomicU32::new(0);

pub fn offers() -> u32 {
    OFFERS.load(Ordering::Relaxed)
}

/// The shell offered after a run-time change: (name, title, why).
pub fn offer() -> Option<(String, String, String)> {
    with(|st| st.offer.as_ref().map(|(i, why)| (st.packs[*i].name.clone(), st.packs[*i].title.clone(), why.clone())))
}

/// The user's reply to the offer: 0 not now, 1 yes, 2 always (switch from
/// now on without asking), 3 never ask again. True = the shell changed.
pub fn answer(reply: u8) -> bool {
    let (changed, cfg) = with(|st| {
        let Some((i, why)) = st.offer.take() else { return (false, None) };
        OFFERS.fetch_add(1, Ordering::Relaxed);
        let mut cfg = None;
        match reply {
            2 => {
                st.config.switch = 1;
                cfg = Some(st.config.clone());
            }
            3 => {
                st.config.switch = 2;
                cfg = Some(st.config.clone());
            }
            _ => {}
        }
        if reply == 1 || reply == 2 {
            (apply(st, (i, Source::Auto, why)), cfg)
        } else {
            st.declined = Some((i, device::generation()));
            (false, cfg)
        }
    });
    if let Some(c) = cfg {
        save_config(&c);
    }
    if changed && !QUIET.load(Ordering::Relaxed) {
        let p = active();
        crate::println!("[shell] active: {} (diterima dari tawaran)", p.name);
    }
    changed
}

/// Re-decide now (after a manual change), without settling.
fn redecide() -> bool {
    with(|st| {
        if st.offer.take().is_some() {
            OFFERS.fetch_add(1, Ordering::Relaxed); // a choice made by hand ends an offer
        }
        let pick = decide_state(st);
        apply(st, pick)
    })
}

/// The recovery key: Kebun for this session -- unless a Kios with a PIN is
/// active, then the WM asks for the PIN (returns false).
pub fn recovery_key() -> bool {
    let needs_pin = with(|st| st.packs[st.active].locked && !st.config.kiosk_pin.is_empty() && !st.recovery);
    if needs_pin {
        return false;
    }
    with(|st| st.recovery = true);
    redecide();
    crate::println!("[shell] recovery key: Kebun until restart (`shell auto` returns)");
    true
}

fn pin_hash(salt: &[u8], pin: &str) -> String {
    use sha2::{Digest, Sha256};
    let mut h = Sha256::new();
    h.update(salt);
    h.update(pin.as_bytes());
    let d: [u8; 32] = h.finalize().into();
    hex(&d)
}

fn hex(b: &[u8]) -> String {
    b.iter().map(|x| format!("{:02x}", x)).collect()
}

fn unhex(s: &str) -> Option<Vec<u8>> {
    if s.len() % 2 != 0 {
        return None;
    }
    (0..s.len()).step_by(2).map(|i| u8::from_str_radix(s.get(i..i + 2)?, 16).ok()).collect()
}

fn pin_ok(stored: &str, pin: &str) -> bool {
    let Some((salt, want)) = stored.split_once(':') else { return false };
    let Some(salt) = unhex(salt) else { return false };
    // constant-time compare of equal-length hex strings
    let got = pin_hash(&salt, pin);
    got.len() == want.len() && got.bytes().zip(want.bytes()).fold(0u8, |a, (x, y)| a | (x ^ y)) == 0
}

/// `shell unlock PIN` / the PIN dialog: leave a locked Kios for Kebun.
pub fn unlock(pin: &str) -> bool {
    let ok = with(|st| st.config.kiosk_pin.is_empty() || pin_ok(&st.config.kiosk_pin, pin));
    if ok {
        with(|st| st.recovery = true);
        redecide();
        crate::println!("[shell] Kios unlocked: Kebun until restart");
    } else {
        crate::println!("[shell] Kios: wrong PIN");
    }
    ok
}

/// The Kios program to keep running (empty = none), when the Kios is active.
pub fn kiosk_app() -> Option<String> {
    with(|st| (st.packs[st.active].layout == Layout::Kiosk && !st.config.kiosk_app.is_empty()).then(|| st.config.kiosk_app.clone()))
}

/// Kios watchdog: how long (ms) a window of the Kios program may leave its
/// pointer events unread before the program counts as hung (0 = off).
pub fn kiosk_watchdog_ms() -> u64 {
    with(|st| st.config.kiosk_watchdog.unwrap_or(20) as u64 * 1000)
}

/// Assigned access: may `target` start now? While a locked Kios runs, only
/// its program and the ones `kiosk.allow=` names (a program the Kios program
/// starts, a helper); everything else is refused -- a Start menu does not
/// exist there, but PROC_SPAWN, deep links and the shell do.
pub fn launch_allowed(target: &str) -> bool {
    if !locked_now() {
        return true;
    }
    let name = launch_name(target);
    with(|st| name == launch_name(&st.config.kiosk_app) || st.config.kiosk_allow.iter().any(|a| *a == name))
}

/// `/disk/MCALC.DLL`, `mcalc`, `MCALC.DLL` -> "mcalc".
pub fn launch_name(target: &str) -> String {
    let file = target.rsplit('/').next().unwrap_or(target);
    file.split('.').next().unwrap_or(file).to_ascii_lowercase()
}

/// SETTING `SHELL_MODE`: 0 automatic, 1 manual.
pub fn mode_setting() -> u64 {
    with(|st| st.config.manual as u64)
}

pub fn set_mode_setting(v: u64) -> bool {
    if v > 1 || locked_now() {
        return false;
    }
    let cfg = with(|st| {
        st.config.manual = v == 1;
        st.recovery = false;
        if st.config.manual && st.config.pack.is_empty() {
            st.config.pack = st.packs[st.active].name.clone();
        }
        st.config.clone()
    });
    save_config(&cfg);
    redecide();
    true
}

/// SETTING `SHELL_PACK`: the active pack's index; SET = manual mode with that pack.
pub fn pack_setting() -> u64 {
    with(|st| st.active as u64)
}

pub fn set_pack_setting(v: u64) -> bool {
    let Some(name) = with(|st| st.packs.get(v as usize).map(|p| p.name.clone())) else { return false };
    set_manual(&name).is_ok()
}

/// A Kios is active and not unlocked (a boot override is the boot's business).
/// A locked Kios holds the device only once it has a program to show: a
/// fresh HMI box with no Kios app yet must let its installer run
/// `shell kiosk APP PIN` (before, it refused with "unlock first" -- with no
/// PIN ever set).
/// A locked Kios is in force (the device must not sleep under it).
pub fn kiosk_locked() -> bool {
    locked_now()
}

fn locked_now() -> bool {
    with(|st| st.started && st.packs[st.active].locked && !st.config.kiosk_app.is_empty() && !st.recovery && st.source != Source::Boot)
}

fn set_manual(name: &str) -> Result<(), String> {
    if locked_now() && name != "kios" {
        return Err("Kios terkunci: `shell unlock PIN` dulu".into());
    }
    let cfg = with(|st| {
        if !st.packs.iter().any(|p| p.name == name) {
            return Err(format!("shell '{}' tidak dikenal (shell list)", name));
        }
        st.config.manual = true;
        st.config.pack = name.into();
        st.recovery = false;
        Ok(st.config.clone())
    })?;
    save_config(&cfg);
    redecide();
    Ok(())
}

/// Number of packs and the name / title of pack `i` (SETTING NAME / DESCRIPTION).
pub fn count() -> usize {
    with(|st| st.packs.len())
}

pub fn name_of(i: usize) -> Option<(String, String)> {
    with(|st| st.packs.get(i).map(|p| (p.name.clone(), p.title.clone())))
}

/// `shell [status|why|list|auto|set NAME [--class C]|preview NAME|reload|rules ...|kiosk APP [PIN]|unlock PIN]`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args {
        [] | ["status"] | ["why"] => why_lines(),
        ["list"] => with(|st| {
            st.packs
                .iter()
                .enumerate()
                .map(|(i, p)| {
                    let suits: Vec<&str> = CLASSES.iter().filter(|c| p.suits & class_bit(**c) != 0).map(|c| c.name()).collect();
                    format!("{} {:14} {:22} {:7} cocok: {}{}", if i == st.active { '*' } else { ' ' }, p.name, p.title, p.layout.name(), suits.join(","), p.file.as_ref().map_or(String::new(), |f| format!("  ({})", f)))
                })
                .collect()
        }),
        ["auto"] => {
            if locked_now() {
                return alloc::vec!["shell: Kios terkunci: `shell unlock PIN` dulu".into()];
            }
            let cfg = with(|st| {
                st.config.manual = false;
                st.recovery = false;
                st.config.clone()
            });
            save_config(&cfg);
            redecide();
            let mut v = alloc::vec!["shell: mode otomatis".to_string()];
            v.extend(why_lines());
            v
        }
        ["set", name] => match set_manual(&name.to_ascii_lowercase()) {
            Ok(()) => {
                let mut v = alloc::vec![format!("shell: {} (manual, disimpan di {})", name, CONFIG_FILE)];
                if with(|st| st.boot.is_some()) {
                    v.push("shell: catatan -- override boot (bz.shell=) tetap menang sampai restart".into());
                }
                v
            }
            Err(e) => alloc::vec![format!("shell: {}", e)],
        },
        ["set", name, "--class", cls] | ["set", name, "--kelas", cls] => {
            let Some(c) = Class::parse(cls) else { return alloc::vec![format!("shell: kelas '{}' tidak dikenal", cls)] };
            let name = name.to_ascii_lowercase();
            let r = with(|st| {
                if !st.packs.iter().any(|p| p.name == name) {
                    return Err(format!("shell '{}' tidak dikenal", name));
                }
                st.config.per_class.retain(|(k, _)| k != c.name());
                st.config.per_class.push((c.name().into(), name.clone()));
                Ok(st.config.clone())
            });
            match r {
                Ok(cfg) => {
                    save_config(&cfg);
                    redecide();
                    alloc::vec![format!("shell: kelas {} memakai {} dalam mode otomatis", c.name(), name)]
                }
                Err(e) => alloc::vec![format!("shell: {}", e)],
            }
        }
        ["preview", name] => match with(|st| st.packs.iter().find(|p| p.name == *name).cloned()) {
            Some(p) => {
                let (class, _, _) = device::decide();
                let f = device::facts();
                alloc::vec![
                    format!("{} -- {} (layout {}, kolom {}, dock {}, navigasi {})", p.name, p.title, p.layout.name(), if p.columns == 0 { "bawaan".to_string() } else { p.columns.to_string() }, if p.dock { "ya" } else { "tidak" }, if p.nav == Nav::Buttons { "tombol" } else { "gestur" }),
                    match score(&p, class, &f) {
                        Some(s) => format!("skor di perangkat ini ({}): {}", class.name(), s),
                        None => format!("tidak bisa jalan di perangkat ini ({})", class.name()),
                    },
                    format!("terapkan: shell set {}", p.name),
                ]
            }
            None => alloc::vec![format!("shell: '{}' tidak dikenal", name)],
        },
        ["reload"] => {
            init();
            let mut v = alloc::vec![format!("shell: paket dimuat ulang dari {}", DIR)];
            v.extend(why_lines());
            v
        }
        ["rules", ..] => device::command(args),
        ["device", ..] => device::command(&args[1..]),
        ["kiosk", app] | ["kios", app] => kiosk_command(app, ""),
        ["kiosk", app, pin] | ["kios", app, pin] => kiosk_command(app, pin),
        ["switch"] | ["ganti"] => {
            let s = with(|st| st.config.switch);
            alloc::vec![format!("shell: setelah perangkat berubah: {}", ["tanya dulu (ask)", "langsung ganti (always)", "tidak pernah (never)"][s as usize % 3])]
        }
        ["switch", how] | ["ganti", how] => {
            let v = match *how {
                "ask" | "tanya" => 0,
                "always" | "selalu" => 1,
                "never" | "tidak" => 2,
                _ => return alloc::vec!["pakai: shell switch ask|always|never".into()],
            };
            let cfg = with(|st| {
                st.config.switch = v;
                st.config.clone()
            });
            save_config(&cfg);
            alloc::vec![format!("shell: setelah perangkat berubah: {} (disimpan di {})", how, CONFIG_FILE)]
        }
        ["unlock", pin] | ["buka", pin] => {
            if unlock(pin) {
                alloc::vec!["shell: Kios dibuka; Kebun sampai restart (`shell set kios` mengunci lagi)".into()]
            } else {
                alloc::vec!["shell: PIN salah".into()]
            }
        }
        _ => alloc::vec!["pakai: shell [why | list | auto | set NAMA [--class KELAS] | preview NAMA | reload | rules [reload] | switch ask|always|never | kiosk APP [PIN] | unlock PIN]".into()],
    }
}

fn kiosk_command(app: &str, pin: &str) -> Vec<String> {
    if locked_now() {
        return alloc::vec!["shell: Kios terkunci: `shell unlock PIN` dulu".into()];
    }
    if !pin.is_empty() && (pin.len() < 4 || pin.len() > 12 || !pin.chars().all(|c| c.is_ascii_digit())) {
        return alloc::vec!["shell: PIN = 4-12 angka".into()];
    }
    let stored = if pin.is_empty() {
        String::new()
    } else {
        let salt = crate::rng::bytes::<8>();
        format!("{}:{}", hex(&salt), pin_hash(&salt, pin))
    };
    with(|st| {
        st.config.kiosk_app = app.into();
        st.config.kiosk_pin = stored;
    });
    match set_manual("kios") {
        Ok(()) => alloc::vec![format!("shell: Kios menjalankan {}{} (Ctrl+Alt+Backspace untuk PIN servis)", app, if pin.is_empty() { "; tanpa PIN" } else { "" })],
        Err(e) => alloc::vec![format!("shell: {}", e)],
    }
}

fn why_lines() -> Vec<String> {
    let (class, csrc, cwhy) = device::decide();
    with(|st| {
        let p = &st.packs[st.active];
        let mut v = alloc::vec![
            format!("shell aktif     : {} -- {} (layout {})", p.name, p.title, p.layout.name()),
            format!("mode            : {}{}", if st.config.manual { "manual" } else { "otomatis" }, if st.recovery { " (pemulihan aktif)" } else { "" }),
            format!("sumber          : {}", st.source.label()),
            format!("alasan          : {}", st.why),
            format!("kelas perangkat : {} ({}: {})", class.name(), match csrc {
                device::Source::Boot => "override boot",
                device::Source::Config => "pilihan pengguna",
                device::Source::Rules => "otomatis",
            }, cwhy),
            format!("fakta           : {}", device::facts_line(&device::facts())),
        ];
        if let Some((i, _)) = st.pending {
            v.push(format!("menunggu        : {} (stabil {} ms dulu)", st.packs[i].name, SETTLE_MS));
        }
        v
    })
}

// ---------------------------------------------------------------- self-tests

/// A `.SHL` parsed over its base, problems reported, a package on /disk
/// loaded / replaced / removed -> `MILESTONE: SHELL PACKAGES OK`.
pub fn packages_self_test() -> bool {
    let base = builtins();
    let text = "# uji\nname=Uji-Rimbun\ntitle=Uji Rimbun\nbase=taman\ncolumns=5\naccent=#3a7d44 # hijau\nsuits=phone, tablet, toaster\nnav=gestur\nprefers=landscape\nbogus=1\nweight=abc\n";
    let parsed = match parse(text, &base) {
        Ok((p, problems)) => p.name == "uji-rimbun" && p.title == "Uji Rimbun" && p.layout == Layout::Taman && p.columns == 5 && p.accent == 0x3a7d44 && p.suits == class_bit(Class::Phone) | class_bit(Class::Tablet) && p.prefers == 1 && p.dock && problems.len() == 3,
        Err(_) => false,
    };
    let rejected = parse("title=x\n", &base).is_err() && parse("name=a\nbase=uji-rimbun\n", &base).is_err() && parse("name=bad name\n", &base).is_err() && parse("garbage\n", &base).is_err();
    let ok_parse = parsed && rejected;
    // a real package on /disk: load, change, remove
    let path = format!("{}/UJISHL.SHL", DIR);
    let had_dir = crate::vfs::list(DIR).is_ok();
    let disk = if had_dir || crate::vfs::mkdir(DIR).is_ok() {
        let w1 = crate::vfs::write(&path, b"name=uji-shl\nbase=kebun-saku\ncolumns=3\n").is_ok();
        load_packages();
        let added = packs().iter().any(|p| p.name == "uji-shl" && p.columns == 3 && p.file.is_some());
        let w2 = crate::vfs::write(&path, b"name=uji-shl\nbase=kebun-saku\ncolumns=6\n").is_ok();
        load_packages();
        let changed = packs().iter().any(|p| p.name == "uji-shl" && p.columns == 6);
        let _ = crate::vfs::remove(&path);
        if !had_dir {
            let _ = crate::vfs::remove(DIR);
        }
        load_packages();
        let removed = !packs().iter().any(|p| p.name == "uji-shl");
        Some(w1 && w2 && added && changed && removed)
    } else {
        None
    };
    let all = ok_parse && disk != Some(false);
    if all {
        crate::println!(
            "[kernel] MILESTONE: SHELL PACKAGES OK ({} built-in shells, .SHL over base= parsed with 3 problems reported, bad packages refused, {})",
            base.len(),
            match disk {
                Some(_) => "a package on /disk loaded, changed and removed",
                None => "no writable /disk on this boot",
            }
        );
    } else {
        crate::println!("[shell] packages self-test: parse {} rejected {} disk {:?}", parsed, rejected, disk);
    }
    all
}

/// Fake devices choose the right shell; manual, per-class, boot, Kios lock,
/// recovery and PIN behave; an automatic change waits to settle ->
/// `MILESTONE: SHELL SELECT OK`.
pub fn select_self_test() -> bool {
    use input::*;
    let packs = builtins();
    let fact = |w: u32, h: u32, inputs: u8, round: bool| Facts { width: w, height: h, width_mm: 0, height_mm: 0, diag_tenths: 0, size_guessed: true, round, inputs, touch_contacts: 0, battery: false };
    let auto = Config::default();
    let pick = |c: Class, f: &Facts, cfg: &Config, boot: Option<&str>, active: Option<&str>, recovery: bool| {
        let (i, src, _) = decide_in(&Situation { packs: &packs, class: c, facts: f, config: cfg, boot, active, recovery });
        (packs[i].name.clone(), src)
    };
    let phone = fact(720, 1280, TOUCH, false);
    let cases: [(&str, Class, Facts, &str); 9] = [
        ("ponsel", Class::Phone, phone.clone(), "kebun-saku"),
        ("tablet lanskap", Class::Tablet, fact(2360, 1640, TOUCH, false), "kebun-tablet"),
        ("tablet potret", Class::Tablet, fact(1640, 2360, TOUCH, false), "kebun-tablet"),
        ("TV (remote)", Class::Tv, fact(1920, 1080, REMOTE, false), "layar-lebar"),
        ("jam bundar", Class::Watch, fact(454, 454, TOUCH, true), "bezel"),
        ("desktop", Class::Desktop, fact(1920, 1080, KEYBOARD | POINTER, false), "kebun"),
        ("ponsel berkeyboard", Class::Phone, fact(720, 1280, KEYBOARD | TOUCH, false), "kotak-masuk"),
        ("panel HMI", Class::Hmi, fact(1024, 600, TOUCH, false), "kios"),
        ("ponsel stilus", Class::Phone, fact(480, 640, PEN | POINTER, false), "saku"),
    ];
    let mut cases_ok = true;
    for (name, c, f, want) in cases.iter() {
        let (got, src) = pick(*c, f, &auto, None, None, false);
        if got != *want || src != Source::Auto {
            crate::println!("[shell] select self-test: {} -> {} ({:?}), want {}", name, got, src, want);
            cases_ok = false;
        }
    }
    let desk = fact(1920, 1080, KEYBOARD | POINTER, false);
    // manual beats automatic; per-class choice in automatic mode
    let manual = Config { manual: true, pack: "taman".into(), ..Config::default() };
    let manual_ok = pick(Class::Desktop, &desk, &manual, None, None, false) == ("taman".into(), Source::Manual);
    let per_class = Config { per_class: alloc::vec![("phone".into(), "taman".into())], ..Config::default() };
    let class_ok = pick(Class::Phone, &phone, &per_class, None, None, false).0 == "taman" && pick(Class::Desktop, &desk, &per_class, None, None, false).0 == "kebun";
    // boot beats manual; recovery beats boot
    let boot_ok = pick(Class::Desktop, &desk, &manual, Some("kebun-saku"), None, false) == ("kebun-saku".into(), Source::Boot);
    let rec_ok = pick(Class::Phone, &phone, &manual, Some("taman"), None, true) == ("kebun".into(), Source::Recovery);
    // a locked Kios is not replaced by automatic or manual choices
    let kiosk_ok = pick(Class::Desktop, &desk, &auto, None, Some("kios"), false) == ("kios".into(), Source::KioskLock)
        && pick(Class::Desktop, &desk, &manual, None, Some("kios"), false).1 == Source::KioskLock
        && pick(Class::Desktop, &desk, &auto, None, Some("kios"), true).0 == "kebun";
    // a Kios is never an automatic fallback for other classes
    let no_fallback = !matches!(pick(Class::Tv, &fact(1920, 1080, REMOTE, false), &auto, None, None, false).0.as_str(), "kios");
    // PIN: salted hash, right / wrong
    let salt = [1u8, 2, 3, 4, 5, 6, 7, 8];
    let stored = format!("{}:{}", hex(&salt), pin_hash(&salt, "2468"));
    let pin_ok_ = pin_ok(&stored, "2468") && !pin_ok(&stored, "2469") && !pin_ok("zz", "2468") && !stored.contains("2468");
    // config round trip
    let full = Config { manual: true, pack: "taman".into(), per_class: alloc::vec![("tablet".into(), "kebun-saku".into())], kiosk_app: "mcalc".into(), kiosk_pin: stored.clone(), kiosk_allow: alloc::vec!["mfiles".into()], kiosk_watchdog: Some(30), switch: 2 };
    let cfg_ok = Config::parse(&full.text()) == full
        && Config::parse("kiosk.allow= MFiles , peramban").kiosk_allow == alloc::vec![String::from("mfiles"), String::from("peramban")]
        && Config::parse("").kiosk_watchdog.is_none()
        && launch_name("/disk/MCALC.DLL") == "mcalc"
        && launch_name("mcalc") == "mcalc";
    // settling: the live state machine with a fake automatic change
    let settle_ok = settle_self_test();
    let all = cases_ok && manual_ok && class_ok && boot_ok && rec_ok && kiosk_ok && no_fallback && pin_ok_ && cfg_ok && settle_ok;
    if all {
        crate::println!(
            "[kernel] MILESTONE: SHELL SELECT OK ({} fake devices -> the right shell, manual > automatic, per-class choice, boot > manual, recovery key > all, locked Kios kept, PIN hashed, {} ms settling, offered switch (no / yes); this device: {})",
            cases.len(),
            SETTLE_MS,
            active().name
        );
    } else {
        crate::println!("[shell] select self-test: cases {} manual {} class {} boot {} recovery {} kiosk {} fallback {} pin {} cfg {} settle {}", cases_ok, manual_ok, class_ok, boot_ok, rec_ok, kiosk_ok, no_fallback, pin_ok_, cfg_ok, settle_ok);
    }
    all
}

/// `tick` holds a new automatic choice for SETTLE_MS before switching. The
/// device class is forced through device's boot override (restored after).
fn settle_self_test() -> bool {
    let saved = STATE.lock().take();
    let gen0 = generation();
    with(|st| {
        st.started = true;
        st.active = 0; // kebun
        st.seen_gen = u32::MAX;
        st.config.switch = 1; // always: this part checks the settling itself
    });
    QUIET.store(true, Ordering::Relaxed);
    let restore_class = device::force_class_for_test(Some(Class::Phone));
    // the phone shell this device's facts lead to (a keyboard-only phone gets Kotak Masuk)
    let want = with(|st| st.packs[auto_pick(&st.packs, Class::Phone, &device::facts(), None).0].name.clone());
    let t0 = 1_000_000;
    let first = tick(t0); // starts waiting
    let early = tick(t0 + SETTLE_MS / 2); // still waiting
    let waiting = with(|st| st.pending.map(|(i, _)| st.packs[i].name.clone()));
    let late = tick(t0 + SETTLE_MS + 1); // switches
    let now = active().name;
    // switch = ask: after settling the shell is offered, not switched; "not
    // now" is not asked again for the same device state, "yes" switches
    with(|st| {
        st.active = 0;
        st.seen_gen = u32::MAX;
        st.config.switch = 0;
        st.offer = None;
        st.declined = None;
        st.basis = None; // as if the device had just rotated / docked
    });
    let _ = tick(t0 * 2);
    let asked = !tick(t0 * 2 + SETTLE_MS + 1) && active().name == "kebun" && offer().is_some_and(|o| o.0 == want);
    let declined = !answer(0) && offer().is_none();
    with(|st| st.seen_gen = u32::MAX);
    let _ = tick(t0 * 3);
    let quiet_after_no = !tick(t0 * 3 + SETTLE_MS + 1) && offer().is_none();
    with(|st| {
        st.declined = None;
        st.seen_gen = u32::MAX;
    });
    // the same class and orientation (an input first seen) switches without asking
    let quiet_switch = {
        with(|st| {
            st.active = 0;
            st.seen_gen = u32::MAX;
            st.basis = Some(basis_now());
        });
        let _ = tick(t0 * 5);
        tick(t0 * 5 + SETTLE_MS + 1) && offer().is_none() && active().name == want
    };
    with(|st| {
        st.active = 0;
        st.seen_gen = u32::MAX;
        st.basis = None;
    });
    let _ = tick(t0 * 6);
    let _ = tick(t0 * 6 + SETTLE_MS + 1);
    let yes = answer(1) && active().name == want;
    device::force_class_for_test(restore_class);
    QUIET.store(false, Ordering::Relaxed);
    *STATE.lock() = saved;
    GENERATION.store(gen0, Ordering::Relaxed);
    let ok = !first && !early && waiting.as_deref() == Some(want.as_str()) && late && now == want && want != "kebun";
    if !(asked && declined && quiet_after_no && yes && quiet_switch) {
        crate::println!("[shell] offer self-test: asked {} declined {} quiet {} yes {} new-input {}", asked, declined, quiet_after_no, yes, quiet_switch);
    }
    ok && asked && declined && quiet_after_no && yes && quiet_switch
}

/// Every shell self-test (self-test boot, after the device profile and the
/// on-screen keyboard): packages, selection, then the layouts on the live
/// window manager -> `MILESTONE: SHELL LAYOUTS OK`.
pub fn self_test() {
    packages_self_test();
    select_self_test();
    match crate::wm::shell_layout_self_test() {
        Ok(n) => crate::println!(
            "[kernel] MILESTONE: SHELL LAYOUTS OK (Kebun Saku: fitted between the bars, home, favourite, drawer, shade, recent apps, edge swipe; Taman: indicator home + switcher, pages; tablet launcher; Kios PIN dialog; Ubin tiles + search + A-Z; Saku Start menu + soft keys; Kotak Masuk frames + hub + type-to-search; Kartu Layanan cell + long-press card; Layar Lebar d-pad focus + OK + Start; Bezel face, ring, crown; desktop geometry restored; {} checks)",
            n
        ),
        Err("no window system") => crate::println!("[shell] layouts: no window system, skipped"),
        Err(e) => crate::println!("[shell] FAIL: layouts: {}", e),
    }
}
