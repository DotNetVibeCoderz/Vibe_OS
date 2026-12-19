//! Displays beyond the main screen, each with a shell of its own.
//!
//! A virtio GPU may have several scanouts (QEMU `-device
//! virtio-gpu-pci,max_outputs=2`). Scanout 0 mirrors the main screen as
//! before; every further scanout becomes a display here:
//!
//! * **extended** (the default): it sits to the right of the main screen in
//!   the window manager's coordinate space -- a relative pointer roams onto
//!   it and windows are dragged across (`wm_displays.rs` draws it);
//! * **mirrored**: it shows the main screen scaled to its size.
//!
//! Each extended display gets its *own* shell, picked the way the main
//! screen's is (`shellpack::auto_pick` over the device class `device::classify`
//! gives for the display's size -- a 4K screen of unknown size is guessed at
//! ~46" and gets the TV shell, a 1080p one the Kebun desktop) unless the user
//! chose one: `layar shell N NAME|auto`. A desktop layout shows its windows
//! with frames and a bar; every other layout shows the top window on it alone,
//! edge to edge (a presentation / TV / kiosk screen).
//!
//! State: `/disk/DISPLAYS.CFG` (`mode=extend|mirror`, `N.shell=NAME`,
//! `N.size=WxH`). Shell command `monitor` / `displays`. Only virtio-gpu
//! scanouts are driven: the Intel and V3D drivers show one pipe.

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use spin::Mutex;

use crate::device::{Class, Facts};
use crate::wm::ExtraDisplay;

pub const CONFIG_FILE: &str = "/disk/DISPLAYS.CFG";
/// Size of a scanout whose host has no preferred mode.
const DEFAULT_SIZE: (u32, u32) = (1280, 720);

/// One display beyond the main screen.
#[derive(Clone)]
pub struct Output {
    /// virtio-gpu scanout number (1, 2, ...).
    pub id: u32,
    pub w: u32,
    pub h: u32,
    pub class: Class,
    /// The shell it runs (index into `shellpack::packs()`), and why.
    pub pack: usize,
    pub why: String,
    /// Frames shown on it.
    pub presents: u64,
}

#[derive(Default, Clone)]
struct Config {
    mirror: bool,
    /// (scanout, shell name) the user chose.
    shells: Vec<(u32, String)>,
    /// (scanout, w, h) the user asked for.
    sizes: Vec<(u32, u32, u32)>,
}

impl Config {
    fn parse(text: &str) -> Config {
        let mut c = Config::default();
        for line in text.lines() {
            let line = line.split('#').next().unwrap_or("").trim();
            let Some((k, v)) = line.split_once('=') else { continue };
            let (k, v) = (k.trim(), v.trim());
            if k == "mode" {
                c.mirror = v == "mirror" || v == "cermin";
                continue;
            }
            let Some((n, what)) = k.split_once('.') else { continue };
            let Ok(n) = n.parse::<u32>() else { continue };
            match what {
                "shell" if v != "auto" && !v.is_empty() => c.shells.push((n, v.to_string())),
                "size" => {
                    if let Some((w, h)) = v.split_once('x').and_then(|(w, h)| Some((w.parse().ok()?, h.parse().ok()?))) {
                        c.sizes.push((n, w, h));
                    }
                }
                _ => {}
            }
        }
        c
    }

    fn text(&self) -> String {
        let mut t = String::from("# Buitenzorg: layar tambahan (perintah `monitor`)\n");
        t.push_str(if self.mirror { "mode=mirror\n" } else { "mode=extend\n" });
        for (n, s) in &self.shells {
            t.push_str(&format!("{}.shell={}\n", n, s));
        }
        for (n, w, h) in &self.sizes {
            t.push_str(&format!("{}.size={}x{}\n", n, w, h));
        }
        t
    }

    fn shell_of(&self, n: u32) -> Option<&str> {
        self.shells.iter().find(|(i, _)| *i == n).map(|(_, s)| s.as_str())
    }
}

struct State {
    outputs: Vec<Output>,
    cfg: Config,
    /// Per output: its frame and the key it was drawn for.
    frames: Vec<(Vec<u32>, u64)>,
    /// When a mirrored display was last refreshed (ms).
    last_mirror: u64,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

/// The facts of a display of `w` x `h` pixels whose physical size is unknown;
/// it shares the machine's inputs, but a touch screen is the main one's.
pub fn facts_for(w: u32, h: u32) -> Facts {
    let mut f = Facts {
        width: w,
        height: h,
        width_mm: 0,
        height_mm: 0,
        diag_tenths: 0,
        size_guessed: true,
        round: false,
        inputs: crate::device::facts().inputs & !crate::device::input::TOUCH,
        touch_contacts: 0,
        battery: false,
    };
    crate::device::estimate(&mut f, &crate::device::rules());
    f
}

/// The shell a display of facts `f` runs: the user's choice when it can run
/// there, else the automatic pick for its class. (pack index, class, reason)
pub fn pick(f: &Facts, choice: Option<&str>) -> (usize, Class, String) {
    let packs = crate::shellpack::packs();
    let (class, why_class) = crate::device::classify(f, &crate::device::rules());
    if let Some(name) = choice {
        if let Some(i) = packs.iter().position(|p| p.name == name) {
            // a Kios is never picked automatically, but a second screen is
            // exactly where one is asked for (signage, a customer display)
            if crate::shellpack::score(&packs[i], class, f).is_some() || packs[i].locked {
                return (i, class, format!("pilihan pengguna ({} {})", CONFIG_FILE, name));
            }
        }
    }
    let (i, why) = crate::shellpack::auto_pick(&packs, class, f, None);
    (i, class, format!("{}; {}", why_class, why))
}

/// Bring up every extra scanout of the virtio GPU (after the GPU, /disk and
/// the shell packages are up). Returns how many there are.
pub fn init() -> usize {
    if let Some(st) = STATE.lock().as_ref() {
        return st.outputs.len();
    }
    let cfg = crate::vfs::read(CONFIG_FILE).ok().and_then(|b| String::from_utf8(b).ok()).map(|t| Config::parse(&t)).unwrap_or_default();
    let mut outputs = Vec::new();
    for (n, _on, hw, hh) in crate::virtio::gpu::extra_scanouts() {
        let (w, h) = match cfg.sizes.iter().find(|(i, _, _)| *i == n) {
            Some(&(_, w, h)) => (w, h),
            None if hw >= 320 && hh >= 200 => (hw, hh),
            None => DEFAULT_SIZE,
        };
        let w = w & !3; // whole 16-byte rows
        if let Err(e) = crate::virtio::gpu::add_scanout(n, w, h) {
            crate::println!("[layar] scanout {}: {}", n, e);
            continue;
        }
        let f = facts_for(w, h);
        let (pack, class, why) = pick(&f, cfg.shell_of(n));
        outputs.push(Output { id: n, w, h, class, pack, why, presents: 0 });
    }
    let count = outputs.len();
    let frames = outputs.iter().map(|_| (Vec::new(), 0)).collect();
    *STATE.lock() = Some(State { outputs, cfg, frames, last_mirror: 0 });
    apply();
    if count > 0 {
        for line in describe() {
            crate::println!("[layar] {}", line);
        }
    }
    count
}

/// Tell the window manager and the pointer what the displays are now (again:
/// after the main screen rotated or changed size).
pub fn reapply() {
    apply();
}

fn apply() {
    let list = {
        let guard = STATE.lock();
        let Some(st) = guard.as_ref() else { return };
        let packs = crate::shellpack::packs();
        let main_w = crate::framebuffer::dimensions().map_or(0, |(w, _)| w as i32);
        let mut x = main_w;
        let mut list = Vec::new();
        for o in &st.outputs {
            let p = packs.get(o.pack);
            list.push(ExtraDisplay {
                id: o.id,
                x,
                w: o.w as i32,
                h: o.h as i32,
                layout: p.map_or(crate::shellpack::Layout::Desktop, |p| p.layout),
                shell: p.map_or_else(|| "?".to_string(), |p| p.title.clone()),
                mirror: st.cfg.mirror,
            });
            if !st.cfg.mirror {
                x += o.w as i32;
            }
        }
        list
    };
    let (w, h) = crate::wm::set_extras(list);
    if w > 0 {
        crate::mouse::set_span(w as usize, h as usize);
    }
    if let Some(st) = STATE.lock().as_mut() {
        st.frames.iter_mut().for_each(|f| f.1 = 0);
    }
}

/// Whether any display beyond the main one is up.
pub fn any() -> bool {
    STATE.lock().as_ref().is_some_and(|s| !s.outputs.is_empty())
}

/// Desktop loop: draw what changed on the other displays. `main` is the
/// main screen's last frame (for mirroring). Returns whether one was shown.
pub fn tick(main: &[u32], main_w: usize, main_h: usize, now_ms: u64) -> bool {
    let (mirror, n) = match STATE.lock().as_ref() {
        Some(st) if !st.outputs.is_empty() => (st.cfg.mirror, st.outputs.len()),
        _ => return false,
    };
    let _ = crate::wm::extras_tick();
    let mut shown = false;
    for i in 0..n {
        let mut guard = STATE.lock();
        let Some(st) = guard.as_mut() else { return shown };
        let (id, w, h) = (st.outputs[i].id, st.outputs[i].w as usize, st.outputs[i].h as usize);
        let mut frame = core::mem::take(&mut st.frames[i].0);
        if mirror {
            if now_ms.saturating_sub(st.last_mirror) < 250 && st.frames[i].1 != 0 {
                st.frames[i].0 = frame;
                continue;
            }
            st.last_mirror = now_ms;
            st.frames[i].1 = 1;
            drop(guard);
            scale_into(main, main_w, main_h, &mut frame, w, h);
        } else {
            let Some(key) = crate::wm::extra_key(i) else {
                st.frames[i].0 = frame;
                continue;
            };
            if key == st.frames[i].1 && frame.len() == w * h {
                st.frames[i].0 = frame;
                continue;
            }
            st.frames[i].1 = key;
            drop(guard);
            crate::wm::compose_extra_frame(i, &mut frame);
        }
        let ok = crate::virtio::gpu::present_scanout(id, &frame);
        if let Some(st) = STATE.lock().as_mut() {
            if ok {
                st.outputs[i].presents += 1;
            }
            st.frames[i].0 = frame;
        }
        shown |= ok;
    }
    shown
}

/// Nearest-neighbour scale of the main screen onto a display.
fn scale_into(src: &[u32], sw: usize, sh: usize, dst: &mut Vec<u32>, dw: usize, dh: usize) {
    dst.resize(dw * dh, 0);
    if sw == 0 || sh == 0 || src.len() < sw * sh {
        return;
    }
    for y in 0..dh {
        let sy = y * sh / dh;
        let row = &src[sy * sw..sy * sw + sw];
        let out = &mut dst[y * dw..y * dw + dw];
        for (x, p) in out.iter_mut().enumerate() {
            *p = row[x * sw / dw];
        }
    }
}

/// One line per display.
pub fn describe() -> Vec<String> {
    let guard = STATE.lock();
    let Some(st) = guard.as_ref() else { return alloc::vec!["tidak ada layar tambahan".to_string()] };
    if st.outputs.is_empty() {
        return alloc::vec!["tidak ada layar tambahan (virtio-gpu dengan max_outputs >= 2)".to_string()];
    }
    let packs = crate::shellpack::packs();
    let (mw, mh) = crate::framebuffer::dimensions().unwrap_or((0, 0));
    let mut v = alloc::vec![format!(
        "layar 1: {}x{} (utama), shell {}; mode {}",
        mw,
        mh,
        crate::shellpack::active().name,
        if st.cfg.mirror { "cermin" } else { "perluas" }
    )];
    for o in &st.outputs {
        let name = packs.get(o.pack).map_or("?", |p| p.name.as_str());
        v.push(format!("layar {}: {}x{} (scanout {}), kelas {}, shell {} -- {}; {} bingkai", o.id + 1, o.w, o.h, o.id, o.class.name(), name, o.why, o.presents));
    }
    v
}

fn save(cfg: &Config) {
    if let Err(e) = crate::vfs::write(CONFIG_FILE, cfg.text().as_bytes()) {
        crate::println!("[layar] {} tidak tersimpan: {}", CONFIG_FILE, e);
    }
}

/// Re-decide every display's shell (the user's choice changed, packages
/// reloaded) and tell the window manager.
fn redecide() {
    {
        let mut guard = STATE.lock();
        let Some(st) = guard.as_mut() else { return };
        for o in st.outputs.iter_mut() {
            let (pack, class, why) = pick(&facts_for(o.w, o.h), st.cfg.shell_of(o.id));
            (o.pack, o.class, o.why) = (pack, class, why);
        }
    }
    apply();
}

/// Display number as the user writes it (2 = the first extra display) -> scanout.
fn scanout_of(arg: &str) -> Option<u32> {
    let n: u32 = arg.parse().ok()?;
    let id = n.checked_sub(1)?;
    STATE.lock().as_ref()?.outputs.iter().any(|o| o.id == id).then_some(id)
}

/// Shell command `monitor` / `displays`.
pub fn command(args: &[&str]) -> Vec<String> {
    let usage = "monitor [daftar | mode perluas|cermin | shell N NAMA|auto | pindah ID N | jendela]";
    match args {
        [] | ["daftar"] | ["list"] => describe(),
        ["mode", m] => {
            let mirror = match *m {
                "cermin" | "mirror" => true,
                "perluas" | "extend" => false,
                _ => return alloc::vec![usage.to_string()],
            };
            let cfg = {
                let mut guard = STATE.lock();
                let Some(st) = guard.as_mut() else { return alloc::vec!["layar: tidak ada layar tambahan".to_string()] };
                st.cfg.mirror = mirror;
                st.cfg.clone()
            };
            save(&cfg);
            apply();
            alloc::vec![format!("layar: mode {}", if mirror { "cermin" } else { "perluas" })]
        }
        ["shell", n, name] => {
            let Some(id) = scanout_of(n) else { return alloc::vec![format!("layar: tidak ada layar {}", n)] };
            if *name != "auto" && !crate::shellpack::packs().iter().any(|p| p.name == *name) {
                return alloc::vec![format!("layar: shell '{}' tidak ada (shell list)", name)];
            }
            let cfg = {
                let mut guard = STATE.lock();
                let Some(st) = guard.as_mut() else { return Vec::new() };
                st.cfg.shells.retain(|(i, _)| *i != id);
                if *name != "auto" {
                    st.cfg.shells.push((id, name.to_string()));
                }
                st.cfg.clone()
            };
            save(&cfg);
            redecide();
            let mut v = alloc::vec![format!("layar {}: shell {}", n, name)];
            v.extend(describe().into_iter().skip(1));
            v
        }
        ["pindah", id, n] | ["move", id, n] => {
            let (Ok(id), Ok(n)) = (id.parse::<u32>(), n.parse::<u32>()) else { return alloc::vec![usage.to_string()] };
            let target = if n <= 1 { Some(0) } else { scanout_of(&format!("{}", n)) };
            match target {
                Some(t) if crate::wm::move_window_to_display(id, t) => alloc::vec![format!("jendela {} ke layar {}", id, n.max(1))],
                Some(_) => alloc::vec![format!("layar: jendela {} tidak ada (monitor jendela)", id)],
                None => alloc::vec![format!("layar: tidak ada layar {}", n)],
            }
        }
        ["jendela"] | ["windows"] => crate::wm::window_displays().into_iter().map(|(id, t, d)| format!("{:>4}  layar {}  {}", id, if d == 0 { 1 } else { d + 1 }, t)).collect(),
        _ => alloc::vec![usage.to_string()],
    }
}

/// `MILESTONE: DISPLAY SHELLS OK`: every display size gets the shell its
/// class should (a pure check on made-up displays), a user choice wins only
/// where the shell can run, the config round-trips -- and with a real second
/// display, a window moved there is drawn on it, a desktop bar shows, and it
/// comes back.
pub fn self_test() {
    init();
    let mut fails: Vec<String> = Vec::new();
    let packs = crate::shellpack::packs();
    let name = |i: usize| packs.get(i).map_or(String::new(), |p| p.name.clone());
    // the class of a display follows its size like the main screen's
    let cases: [(u32, u32, Class, &str); 3] = [(1920, 1080, Class::Desktop, "kebun"), (3840, 2160, Class::Tv, ""), (1280, 720, Class::Desktop, "kebun")];
    for (w, h, class, want) in cases {
        let f = facts_for(w, h);
        let (i, c, why) = pick(&f, None);
        if c != class || (!want.is_empty() && name(i) != want) {
            fails.push(format!("{}x{}: kelas {} shell {} ({})", w, h, c.name(), name(i), why));
        }
        if class == Class::Tv && packs.get(i).is_some_and(|p| p.layout == crate::shellpack::Layout::Desktop) {
            fails.push(format!("{}x{}: TV mendapat shell desktop {}", w, h, name(i)));
        }
    }
    // a user choice wins where it can run, and is ignored where it cannot
    let f = facts_for(1920, 1080);
    let tv = packs.iter().position(|p| crate::shellpack::score(p, Class::Desktop, &f).is_some() && p.layout != crate::shellpack::Layout::Desktop && !p.locked);
    if let Some(t) = tv {
        let (i, _, why) = pick(&f, Some(&packs[t].name));
        if i != t || !why.contains("pilihan pengguna") {
            fails.push(format!("pilihan {} diabaikan: {} ({})", packs[t].name, name(i), why));
        }
    }
    if let Some(k) = packs.iter().position(|p| p.locked) {
        let (i, _, _) = pick(&f, Some(&packs[k].name));
        if i != k {
            fails.push(format!("Kios di layar kedua ditolak: {}", name(i)));
        }
    }
    let (i, _, _) = pick(&f, Some("tidak-ada"));
    if name(i) != "kebun" {
        fails.push(format!("shell tak dikenal tidak jatuh ke otomatis: {}", name(i)));
    }
    let c = Config::parse("mode=mirror\n1.shell=kios\n1.size=1920x1080\n");
    let back = Config::parse(&c.text());
    if !back.mirror || back.shell_of(1) != Some("kios") || back.sizes != [(1, 1920, 1080)] {
        fails.push("DISPLAYS.CFG tidak bolak-balik".to_string());
    }
    // the real thing, when the machine has a second display
    let mut live = String::from("tanpa layar kedua");
    let first = STATE.lock().as_ref().and_then(|s| s.outputs.first().cloned());
    if let Some(o) = first {
        match live_check(&o) {
            Ok(s) => live = s,
            Err(e) => fails.push(e),
        }
    }
    if fails.is_empty() {
        crate::println!("[kernel] MILESTONE: DISPLAY SHELLS OK (1080p -> kebun, 4K -> TV, pilihan pengguna, config; {})", live);
    } else {
        for f in &fails {
            crate::println!("[layar] self-test: {}", f);
        }
        crate::println!("[layar] self-test FAILED ({} masalah)", fails.len());
    }
}

/// Move a window to display `o`, draw that display, check the window and the
/// shell's chrome are on it, then bring the window back.
fn live_check(o: &Output) -> Result<String, String> {
    let (main_w, _) = crate::framebuffer::dimensions().ok_or("tidak ada layar utama")?;
    let windows = crate::wm::window_displays();
    let (id, title, _) = windows.into_iter().find(|(_, t, d)| *d == 0 && !t.starts_with("widget:")).ok_or("tidak ada jendela untuk dipindah")?;
    let saved = crate::wm::extras();
    // a desktop shell on it, extended, for the test
    let desk = ExtraDisplay { id: o.id, x: main_w as i32, w: o.w as i32, h: o.h as i32, layout: crate::shellpack::Layout::Desktop, shell: "Kebun".to_string(), mirror: false };
    crate::wm::set_extras(alloc::vec![desk]);
    let result = (|| {
        if !crate::wm::move_window_to_display(id, o.id) {
            return Err(format!("jendela {} tidak pindah", id));
        }
        let on = crate::wm::window_displays().into_iter().any(|(i, _, d)| i == id && d == o.id);
        if !on {
            return Err("jendela tidak tercatat di layar kedua".to_string());
        }
        let mut frame = Vec::new();
        if !crate::wm::compose_extra_frame(0, &mut frame) {
            return Err("layar kedua tidak tergambar".to_string());
        }
        let (w, h) = (o.w as usize, o.h as usize);
        // the bar's accent line, and a window frame near the centre
        let th = crate::theme::current();
        let bar = frame[(h - crate::wm::EXTRA_BAR_H as usize) * w + w / 2] == th.accent;
        let centre = frame[(h / 2) * w + w / 2];
        let empty = {
            let mut f2 = Vec::new();
            crate::wm::move_window_to_display(id, 0);
            crate::wm::compose_extra_frame(0, &mut f2);
            f2[(h / 2) * w + w / 2]
        };
        if !bar {
            return Err("bilah layar kedua tidak tergambar".to_string());
        }
        if centre == empty {
            return Err("jendela tidak tergambar di layar kedua".to_string());
        }
        let shown = crate::virtio::gpu::present_scanout(o.id, &frame);
        Ok(format!("jendela '{}' dipindah ke layar {} ({}x{}) dan kembali, bilah + jendela tergambar{}", title, o.id + 1, w, h, if shown { ", ditampilkan" } else { "" }))
    })();
    crate::wm::move_window_to_display(id, 0);
    crate::wm::set_extras(saved);
    apply();
    result
}
