//! How terminals look: the colour scheme, the font size, the cursor and the
//! rest a user may choose (`/disk/TERMINAL.CFG`, shell `terminal`), for the
//! Terminal window and the Konsol app alike.
//!
//! Schemes are the built-in ones (`termscheme.rs`) and files in
//! `/disk/THEMES`: `NAME.SKM` (`key=value`) or a Windows Terminal scheme as
//! `.JSON`. `otomatis` follows the desktop's theme: Kebun on a dark one,
//! Kebun Siang on a light one.

use alloc::format;
use alloc::string::String;
use alloc::sync::Arc;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, Ordering};
use spin::Mutex;

use crate::termdraw::{luma, Glyph, Glyphs, Look, Scheme};
use crate::termscheme;
use crate::vt::Shape;

const FILE: &str = "/disk/TERMINAL.CFG";
const DIR: &str = "/disk/THEMES";
/// The scheme that `terminal warna` changes.
const OWN: &str = "Racikan";
const AUTO: &str = "otomatis";

#[derive(Clone)]
struct Config {
    scheme: String,
    px: u32,
    line: u32,
    pad: u32,
    opacity: u32,
    shape: Shape,
    blink: bool,
    bright: bool,
}

const fn first() -> Config {
    Config { scheme: String::new(), px: 14, line: 100, pad: 8, opacity: 100, shape: Shape::Bar, blink: true, bright: false }
}

struct State {
    config: Config,
    loaded: bool,
    /// Schemes from files.
    files: Vec<Scheme>,
    look: Option<(u32, Arc<Look>)>,
}

static STATE: Mutex<State> = Mutex::new(State { config: first(), loaded: false, files: Vec::new(), look: None });
static GENERATION: AtomicU64 = AtomicU64::new(1);

/// Changes with every change of the look.
pub fn generation() -> u64 {
    GENERATION.load(Ordering::Relaxed)
}

fn read_files() -> Vec<Scheme> {
    let known = termscheme::built_in();
    let mut out: Vec<Scheme> = Vec::new();
    for e in crate::vfs::list_entries(DIR).unwrap_or_default() {
        let upper = e.name.to_ascii_uppercase();
        let Some(stem) = upper.strip_suffix(".SKM").or(upper.strip_suffix(".JSON")).filter(|_| !e.is_dir && e.size < 512 * 1024) else { continue };
        let Some(text) = crate::vfs::read(&format!("{}/{}", DIR, e.name)).ok().and_then(|b| String::from_utf8(b).ok()) else { continue };
        for s in termscheme::read(&text, &known, &e.name[..stem.len()]) {
            out.retain(|o| !o.name.eq_ignore_ascii_case(&s.name));
            out.push(s);
        }
    }
    out
}

fn yes(v: &str) -> Option<bool> {
    match v {
        "ya" | "on" | "yes" | "1" | "true" => Some(true),
        "tidak" | "off" | "no" | "0" | "false" => Some(false),
        _ => None,
    }
}

fn shape(v: &str) -> Option<Shape> {
    match v {
        "batang" | "bar" => Some(Shape::Bar),
        "blok" | "block" | "kotak" => Some(Shape::Block),
        "garis" | "underline" | "bawah" => Some(Shape::Underline),
        _ => None,
    }
}

fn shape_name(s: Shape) -> &'static str {
    match s {
        Shape::Bar => "batang",
        Shape::Block => "blok",
        Shape::Underline => "garis",
    }
}

/// One setting, as in the file and on the command line. An error says what
/// is allowed.
fn set(c: &mut Config, key: &str, v: &str) -> Result<(), &'static str> {
    let number = |from: u32, to: u32| v.trim_end_matches(['%', 'p', 'x']).parse::<u32>().ok().filter(|n| (from..=to).contains(n));
    match key {
        "huruf" | "font" | "ukuran" | "size" => c.px = number(8, 40).ok_or("ukuran huruf 8 sampai 40")?,
        "baris" | "line" => c.line = number(80, 200).ok_or("tinggi baris 80 sampai 200 persen")?,
        "jarak" | "padding" => c.pad = number(0, 40).ok_or("jarak tepi 0 sampai 40 piksel")?,
        "pekat" | "opacity" | "kepekatan" => c.opacity = number(30, 100).ok_or("kepekatan 30 sampai 100 persen")?,
        "transparan" | "transparency" => c.opacity = 100 - number(0, 70).ok_or("transparansi 0 sampai 70 persen")?,
        "kursor" | "cursor" => match shape(v) {
            Some(s) => c.shape = s,
            None => c.blink = match v {
                "kedip" | "blink" => true,
                "diam" | "steady" => false,
                _ => return Err("kursor batang, blok, garis, kedip atau diam"),
            },
        },
        "kedip" | "blink" => c.blink = yes(v).ok_or("ya atau tidak")?,
        "terang" | "bright" => c.bright = yes(v).ok_or("ya atau tidak")?,
        "tema" | "skema" | "theme" | "scheme" => c.scheme = String::from(if v == AUTO || v == "auto" { "" } else { v }),
        _ => return Err("tidak dikenal"),
    }
    Ok(())
}

fn text_of(c: &Config) -> String {
    format!(
        "tema={}\nhuruf={}\nbaris={}\njarak={}\npekat={}\nkursor={}\nkedip={}\nterang={}\n",
        if c.scheme.is_empty() { AUTO } else { &c.scheme },
        c.px,
        c.line,
        c.pad,
        c.opacity,
        shape_name(c.shape),
        if c.blink { "ya" } else { "tidak" },
        if c.bright { "ya" } else { "tidak" }
    )
}

/// Read the file again (once `/disk` is there, and after a change to it).
pub fn load() {
    let text = crate::vfs::read(FILE).ok().and_then(|b| String::from_utf8(b).ok()).unwrap_or_default();
    let mut c = first();
    for (k, v) in text.lines().filter_map(|l| l.split_once('=')) {
        let _ = set(&mut c, k.trim(), v.trim());
    }
    let files = read_files();
    let mut s = STATE.lock();
    s.config = c;
    s.files = files;
    s.loaded = true;
    s.look = None;
    GENERATION.fetch_add(1, Ordering::Relaxed);
}

fn change(f: impl FnOnce(&mut Config) -> Result<(), &'static str>) -> Result<(), &'static str> {
    let text = {
        let mut s = STATE.lock();
        let mut c = s.config.clone();
        f(&mut c)?;
        s.config = c;
        s.look = None;
        text_of(&s.config)
    };
    GENERATION.fetch_add(1, Ordering::Relaxed);
    let _ = crate::vfs::write(FILE, text.as_bytes()); // no /disk: until the next start
    Ok(())
}

fn schemes(files: &[Scheme]) -> Vec<Scheme> {
    let mut all = termscheme::built_in();
    all.extend(files.iter().filter(|f| !all.iter().any(|b| b.name.eq_ignore_ascii_case(&f.name))).cloned().collect::<Vec<_>>());
    all
}

/// The look terminals have now.
pub fn look() -> Arc<Look> {
    let body = crate::theme::current().win_body;
    let mut s = STATE.lock();
    if let Some((b, l)) = &s.look {
        if *b == body {
            return l.clone();
        }
    }
    let c = s.config.clone();
    let all = schemes(&s.files);
    let auto = if luma(body) < 128 { "Kebun" } else { "Kebun Siang" };
    let find = |n: &str| all.iter().find(|x| x.name.eq_ignore_ascii_case(n)).cloned();
    let scheme = find(&c.scheme).or_else(|| find(auto)).unwrap_or_else(|| all[0].clone());
    let l = Arc::new(Look { scheme, px: c.px, line: c.line, pad: c.pad, opacity: c.opacity, shape: c.shape, blink: c.blink, bright: c.bright });
    s.look = Some((body, l.clone()));
    l
}

/// Go on to the next (or, -1, the previous) scheme; its name.
pub fn next(step: isize) -> String {
    let all = schemes(&STATE.lock().files);
    let now = look().scheme.name.clone();
    let i = all.iter().position(|s| s.name == now).unwrap_or(0) as isize;
    let name = all[(i + step).rem_euclid(all.len() as isize) as usize].name.clone();
    let _ = change(|c| set(c, "tema", &name));
    name
}

/// Six colours of a scheme as a strip, for a list.
fn sample(s: &Scheme) -> String {
    let mut t = String::new();
    let part = |c: u32| (c >> 16 & 255, c >> 8 & 255, c & 255);
    let (r, g, b) = part(s.back);
    t.push_str(&format!("\u{1b}[48;2;{};{};{}m ", r, g, b));
    for c in [s.front, s.colors[1], s.colors[3], s.colors[2], s.colors[6], s.colors[4], s.colors[5]] {
        let (r, g, b) = part(c);
        t.push_str(&format!("\u{1b}[38;2;{};{};{}m\u{25CF} ", r, g, b));
    }
    t.push_str("\u{1b}[0m");
    t
}

fn hex(c: u32) -> String {
    format!("#{:06X}", c)
}

/// Shell `terminal`: what there is, and changing it.
pub fn command(args: &[&str]) -> Vec<String> {
    let one = |s: &str| alloc::vec![String::from(s)];
    let raw = args.contains(&"--raw");
    let args: Vec<&str> = args.iter().copied().filter(|a| *a != "--raw").collect();
    let l = look();
    if raw {
        // For the Konsol app: what is set, then every scheme with its colours
        let (text, all) = {
            let s = STATE.lock();
            (text_of(&s.config), schemes(&s.files))
        };
        let mut out: Vec<String> = text.lines().map(String::from).collect();
        for s in all {
            let colors: Vec<String> = s.colors.iter().map(|c| hex(*c)).collect();
            out.push(format!("@skema\t{}\t{}\t{}\t{}\t{}\t{}", s.name, hex(s.front), hex(s.back), hex(s.cursor), hex(s.selection), colors.join(" ")));
        }
        return out;
    }
    let done = |r: Result<(), &'static str>, what: String| match r {
        Ok(()) => alloc::vec![what],
        Err(e) => alloc::vec![format!("terminal: {}", e)],
    };
    match args.as_slice() {
        [] => {
            let c = STATE.lock().config.clone();
            let mut out = alloc::vec![format!("Skema {}  {}", l.scheme.name, sample(&l.scheme))];
            if c.scheme.is_empty() {
                out[0].push_str("  (mengikuti tema desktop)");
            }
            out.push(format!("Huruf {} piksel, tinggi baris {}%, jarak tepi {} piksel", c.px, c.line, c.pad));
            out.push(format!("Kursor {}{}, kepekatan latar {}%", shape_name(c.shape), if c.blink { " berkedip" } else { "" }, c.opacity));
            out.push(String::new());
            out.extend(
                [
                    "terminal tema               daftar skema warna",
                    "terminal tema NAMA          pakai skema itu ('otomatis' = ikut tema desktop)",
                    "terminal warna latar #0B1020   ubah satu warna; hasilnya skema Racikan",
                    "terminal huruf 16           ukuran huruf (di jendela: Ctrl + dan Ctrl -)",
                    "terminal kursor blok        batang, blok, garis, kedip, diam",
                    "terminal transparan 15      latar tembus pandang, 0 sampai 70 persen",
                    "terminal jarak 12           jarak tepi; 'baris 115' = tinggi baris",
                    "terminal impor FILE         skema .SKM atau JSON Windows Terminal",
                    "terminal warna              contoh semua warna",
                    "terminal awal               kembali ke pengaturan awal",
                ]
                .map(String::from),
            );
            out
        }
        ["tema" | "skema" | "theme"] | ["tema" | "skema" | "theme", "daftar" | "list"] => {
            let all = schemes(&STATE.lock().files);
            let wide = all.iter().map(|s| s.name.chars().count()).max().unwrap_or(0);
            all.iter().map(|s| format!("{} {:<w$} {}", if s.name == l.scheme.name { "*" } else { " " }, s.name, sample(s), w = wide)).collect()
        }
        ["tema" | "skema" | "theme", name @ ..] => {
            let name = name.join(" ");
            if name.eq_ignore_ascii_case(AUTO) || name.eq_ignore_ascii_case("auto") {
                return done(change(|c| set(c, "tema", AUTO)), String::from("Skema mengikuti tema desktop"));
            }
            let all = schemes(&STATE.lock().files);
            // the whole name, else a part only one has
            let plain = |s: &str| s.chars().filter(|c| c.is_alphanumeric()).collect::<String>().to_lowercase();
            let some: Vec<&Scheme> = all.iter().filter(|s| plain(&s.name).contains(&plain(&name))).collect();
            match all.iter().find(|s| plain(&s.name) == plain(&name)).or(some.first().copied()) {
                Some(s) => {
                    let n = s.name.clone();
                    done(change(|c| set(c, "tema", &n)), format!("Skema {}  {}", s.name, sample(s)))
                }
                None => alloc::vec![format!("terminal: tidak ada skema '{}' ('terminal tema' mendaftar semuanya)", name)],
            }
        }
        ["warna" | "color" | "colors"] => palette_sample(),
        ["warna" | "color", key @ .., value] if !key.is_empty() => {
            let Some(v) = termscheme::color(value) else { return one("terminal: tulis warnanya seperti #1A2B3C") };
            let mut s = l.scheme.clone();
            if !termscheme::set(&mut s, &key.concat(), v) {
                return one("terminal: warna apa? latar, teks, kursor, pilihan, hitam, merah, hijau, kuning, biru, ungu, sian, putih, atau 'merah terang'");
            }
            s.name = String::from(OWN);
            let _ = crate::vfs::mkdir(DIR);
            if let Err(e) = crate::vfs::write(&format!("{}/{}.SKM", DIR, OWN), termscheme::write(&s).as_bytes()) {
                return alloc::vec![format!("terminal: {}", e)];
            }
            let line = format!("Skema {}  {}", s.name, sample(&s));
            let files = read_files();
            STATE.lock().files = files;
            done(change(|c| set(c, "tema", OWN)), line)
        }
        ["impor" | "import", path] => {
            let path = crate::shell::resolve(Some(path));
            let Some(text) = crate::vfs::read(&path).ok().and_then(|b| String::from_utf8(b).ok()) else {
                return alloc::vec![format!("terminal: {} tidak bisa dibaca", path)];
            };
            let stem = path.rsplit('/').next().unwrap_or("skema");
            let got = termscheme::read(&text, &termscheme::built_in(), stem.rsplit_once('.').map_or(stem, |s| s.0));
            if got.is_empty() {
                return alloc::vec![format!("terminal: tidak ada skema warna di {}", path)];
            }
            let _ = crate::vfs::mkdir(DIR);
            let mut out = Vec::new();
            for s in &got {
                let file: String = s.name.chars().map(|c| if c.is_alphanumeric() || c == ' ' || c == '-' { c } else { '_' }).collect();
                match crate::vfs::write(&format!("{}/{}.SKM", DIR, file.trim()), termscheme::write(s).as_bytes()) {
                    Ok(_) => out.push(format!("Skema {}  {}", s.name, sample(s))),
                    Err(e) => return alloc::vec![format!("terminal: {}", e)],
                }
            }
            let files = read_files();
            STATE.lock().files = files;
            if let [s] = got.as_slice() {
                let _ = change(|c| set(c, "tema", &s.name));
            }
            out
        }
        ["awal" | "reset"] => done(
            change(|c| {
                *c = first();
                Ok(())
            }),
            String::from("Terminal kembali ke pengaturan awal"),
        ),
        ["muat" | "reload"] => {
            load();
            one("Skema dan pengaturan dibaca ulang")
        }
        [key, value] => done(change(|c| set(c, key, value)), format!("{} {}", key, value)),
        [word, ..] => alloc::vec![format!("terminal: '{}' tidak dikenal ('terminal' saja menjelaskan)", word)],
    }
}

/// Every colour, to see how a scheme looks.
fn palette_sample() -> Vec<String> {
    let mut out = Vec::new();
    for from in [0, 8] {
        let mut t = String::new();
        for i in from..from + 8 {
            let n = termscheme::NAMES[i % 8];
            t.push_str(&format!("\u{1b}[48;5;{}m\u{1b}[38;5;{}m {:<7}\u{1b}[0m", i, if matches!(i, 0 | 4 | 5 | 8) { 15 } else { 0 }, n));
        }
        out.push(t);
    }
    let mut t = String::new();
    for i in 16..=255u32 {
        t.push_str(&format!("\u{1b}[48;5;{}m  ", i));
        if i > 16 && (i - 15) % 36 == 0 || i == 255 {
            t.push_str("\u{1b}[0m");
            out.push(core::mem::take(&mut t));
        }
    }
    let mut t = String::new();
    for x in 0..72u32 {
        let h = x * 6 * 256 / 72;
        let (k, f) = (h / 256, h % 256);
        let (r, g, b) = match k {
            0 => (255, f, 0),
            1 => (255 - f, 255, 0),
            2 => (0, 255, f),
            3 => (0, 255 - f, 255),
            4 => (f, 0, 255),
            _ => (255, 0, 255 - f),
        };
        t.push_str(&format!("\u{1b}[48;2;{};{};{}m ", r, g, b));
    }
    t.push_str("\u{1b}[0m");
    out.push(t);
    out.push(String::from("\u{1b}[1mtebal\u{1b}[0m \u{1b}[2mredup\u{1b}[0m \u{1b}[3mmiring\u{1b}[0m \u{1b}[4mgaris bawah\u{1b}[0m \u{1b}[9mdicoret\u{1b}[0m \u{1b}[7mterbalik\u{1b}[0m  \u{250C}\u{2500}\u{252C}\u{2500}\u{2510} \u{2554}\u{2550}\u{2566}\u{2550}\u{2557} \u{256D}\u{2500}\u{2500}\u{2500}\u{256E} \u{2581}\u{2582}\u{2583}\u{2584}\u{2585}\u{2586}\u{2587}\u{2588}"));
    out
}

/// The kernel's fonts, for the drawing.
pub struct KernelFonts;

impl Glyphs for KernelFonts {
    fn cell(&mut self, px: u32, line: u32) -> (usize, usize, i32) {
        crate::font::mono_cell(px, line)
    }
    fn get(&mut self, c: char, px: u32, bold: bool, cells: usize) -> Option<Arc<Glyph>> {
        crate::font::cell_glyph(c, px, bold, cells)
    }
}
