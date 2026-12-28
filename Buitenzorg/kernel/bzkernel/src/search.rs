//! Global search (generic): what the Start menu's search box and the shell's
//! `cari` command look through -- every app of the Start menu and the
//! desktop, the settings pages, and the files and folders on the mounted
//! volumes (the root and one folder level of each mount, indexed when a
//! search starts and kept for ~10 s).
//!
//! A hit carries the action the desktop performs: an app's launch name, a
//! system action (`@theme`), or `open:PATH`, which opens Berkas at that file
//! (a package file: the installer).

use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use spin::Mutex;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Kind {
    App,
    Setting,
    Folder,
    File,
}

impl Kind {
    pub fn label(self) -> &'static str {
        match self {
            Kind::App => "Aplikasi",
            Kind::Setting => "Pengaturan",
            Kind::Folder => "Folder",
            Kind::File => "Berkas",
        }
    }
}

#[derive(Clone)]
pub struct Hit {
    pub label: String,
    /// Second line: the path of a file, the kind of anything else.
    pub detail: String,
    pub kind: Kind,
    /// What the desktop runs: a launch name, `@action` or `open:PATH`.
    pub action: String,
    /// Launch name whose icon the result shows ("" = none).
    pub icon: String,
}

/// Settings pages and actions: (label, extra words, action).
const SETTINGS: [(&str, &str, &str); 11] = [
    ("Tema", "theme warna gelap terang dark light", "@theme"),
    ("Wallpaper berikutnya", "latar background gambar desktop", "@wallpaper"),
    ("Rapikan jendela", "tile susun window", "@tile"),
    ("Pengaturan tampilan", "display layar resolusi skala scaling ukuran", "msetting"),
    ("Pengaturan suara", "audio volume suara speaker", "msetting"),
    ("Mouse & Touchpad", "mouse tetikus touchpad kursor pointer gulir scroll kidal", "msetting"),
    ("Printer", "printer cetak print usb canon e410 pixma kertas", "msetting"),
    ("Screensaver", "layar tidur saver", "msetting"),
    ("Pengguna", "user akun password kata sandi", "msetting"),
    ("Tanggal & Waktu", "jam zona waktu date time clock bahasa region", "mwaktu"),
    ("Notifikasi", "pusat notifikasi pemberitahuan action center", "@notifications"),
];

/// Other words people type for an app (English names, what it does), so a
/// search does not need the app's Indonesian label: (launch name, words).
const KEYWORDS: [(&str, &str); 50] = [
    ("mpasang", "install installer setup pasang paket package bzpkg uninstall hapus copot aplikasi"),
    ("mpasar", "store toko pasar marketplace app aplikasi install pasang tema theme wallpaper model game unduh"),
    ("mcalc", "calculator kalkulator hitung math"),
    ("mnotes", "notes notepad editor teks text tulis"),
    ("mfiles", "files file explorer folder dokumen document manager"),
    ("peramban", "browser web internet http situs website"),
    ("mstudio", "ide code kode editor program develop"),
    ("mtasks", "task manager proses process monitor kill"),
    ("managed", "apps aplikasi all semua"),
    ("msetting", "settings setting preferences control panel konfigurasi"),
    ("mwaktu", "date time clock calendar kalender zona"),
    ("mclock", "clock jam time alarm"),
    ("hellogui", "clock jam"),
    ("mkonsol", "terminal console shell cmd command prompt"),
    ("mjaring", "network wifi wi-fi internet ethernet lan ip"),
    ("munduh", "downloads download unduh"),
    ("mmusik", "music musik audio player lagu song mp3"),
    ("mradio", "radio podcast stream"),
    ("mquran", "quran koran alquran mushaf surah ayat juz tafsir terjemahan murattal qari islam"),
    ("mvideo", "video movie film player"),
    ("mimage", "image picture photo foto gambar viewer"),
    ("mpaint", "paint draw gambar lukis"),
    ("mpiano", "piano music musik keyboard"),
    ("mrekam", "recorder record voice rekam mikrofon microphone"),
    ("mkamera", "camera kamera webcam foto photo capture uvc video"),
    ("mgallery", "gallery controls widgets ui"),
    ("mbaca", "reader book buku ebook epub komik comic"),
    ("masisten", "assistant ai chat llm tanya"),
    ("mgenai", "genai generative gambar image suara voice musik music tts llm cloud api gallery galeri"),
    ("mobrol", "chat irc obrolan pesan message"),
    ("mhwlab", "hardware gpio i2c spi device perangkat"),
    ("mruang", "3d room scene"),
    ("mbuah", "3d game fruit buah"),
    ("m2048", "game puzzle angka"),
    ("mxox", "tic tac toe game xo"),
    ("mular", "snake game ular"),
    ("mranjau", "minesweeper mines game"),
    ("mbata", "breakout bricks game"),
    ("mbalok", "tetris blocks puzzle game"),
    ("mkartu", "cards solitaire game kartu"),
    ("mlabirin", "maze labyrinth game"),
    ("mlompat", "platformer jump frog game"),
    ("mtaman", "games board reversi pet tamagotchi animation gallery skia skiasharp drawing playground"),
    ("mchip8", "emulator chip8 retro game"),
    ("mnes", "nes emulator nintendo retro game"),
    ("doom", "fps shooter game"),
    ("@theme", "theme dark light gelap terang warna"),
    ("@wallpaper", "wallpaper background latar"),
    ("@tile", "tile arrange windows jendela susun"),
    ("@notifications", "notifications notifikasi"),
];

fn keywords(name: &str) -> &'static str {
    KEYWORDS.iter().find(|(n, _)| *n == name).map(|(_, w)| *w).unwrap_or("")
}

/// (tick built, paths): the file index.
static INDEX: Mutex<Option<(u64, Vec<(String, bool)>)>> = Mutex::new(None);
/// Rebuild the index when it is older than this (ticks): ~10 s.
const INDEX_TTL: u64 = 182;

/// Paths of the files and folders on every mount (root + one level), with
/// a folder flag. At most 4000.
fn build_index() -> Vec<(String, bool)> {
    let mut out = Vec::new();
    for mount in crate::vfs::mounts() {
        let Ok(top) = crate::vfs::list_entries(&mount) else { continue };
        for e in top {
            if out.len() >= 4000 {
                return out;
            }
            let path = format!("{}/{}", mount, e.name);
            if e.is_dir {
                if let Ok(sub) = crate::vfs::list_entries(&path) {
                    for s in sub.into_iter().filter(|s| s.name != "." && s.name != "..") {
                        if out.len() < 4000 {
                            out.push((format!("{}/{}", path, s.name), s.is_dir));
                        }
                    }
                }
            }
            out.push((path, e.is_dir));
        }
    }
    out
}

/// Drop the file index (a file was saved, a disk plugged in).
pub fn invalidate() {
    *INDEX.lock() = None;
}

fn files() -> Vec<(String, bool)> {
    let now = crate::interrupts::ticks();
    if let Some((t, v)) = INDEX.lock().as_ref() {
        if now.saturating_sub(*t) < INDEX_TTL {
            return v.clone();
        }
    }
    let v = build_index();
    *INDEX.lock() = Some((now, v.clone()));
    v
}

fn lower(s: &str) -> String {
    s.chars().flat_map(|c| c.to_lowercase()).collect()
}

/// 0 = a word of the label starts with the query, 1 = the label contains
/// it, 2 = the extra words do; None = no match.
fn score(label: &str, extra: &str, q: &str) -> Option<u8> {
    let l = lower(label);
    if l.starts_with(q) || l.split(|c: char| c == ' ' || c == '-' || c == '_' || c == '.').any(|w| w.starts_with(q)) {
        Some(0)
    } else if l.contains(q) {
        Some(1)
    } else if lower(extra).contains(q) {
        Some(2)
    } else {
        None
    }
}

/// Results for `query` (case-insensitive), best first: apps, settings, then
/// folders and files. At most `max`.
/// A package file by its name (`.bzpkg`, or `.BZP` where names are short).
pub fn is_package(name: &str) -> bool {
    let n = name.to_ascii_lowercase();
    n.ends_with(".bzpkg") || n.ends_with(".bzp")
}

pub fn query(query: &str, max: usize) -> Vec<Hit> {
    let q = lower(query.trim());
    if q.is_empty() {
        return Vec::new();
    }
    let mut ranked: Vec<(u8, u8, Hit)> = Vec::new();
    let mut seen: Vec<&str> = Vec::new();
    for (name, label) in crate::wm::app_catalog() {
        if seen.contains(&name) {
            continue;
        }
        seen.push(name);
        let extra = format!("{} {}", name, keywords(name));
        if let Some(s) = score(label, &extra, &q) {
            let kind = if name.starts_with('@') { Kind::Setting } else { Kind::App };
            ranked.push((0, s, Hit { label: String::from(label), detail: String::from(kind.label()), kind, action: String::from(name), icon: String::from(if name.starts_with('@') { "" } else { name }) }));
        }
    }
    for (label, extra, action) in SETTINGS {
        if let Some(s) = score(label, extra, &q) {
            if ranked.iter().any(|(_, _, h)| h.label == label) {
                continue;
            }
            ranked.push((1, s, Hit { label: String::from(label), detail: String::from("Pengaturan"), kind: Kind::Setting, action: String::from(action), icon: String::from(if action.starts_with('@') { "" } else { action }) }));
        }
    }
    if q.chars().count() >= 2 {
        for (path, dir) in files() {
            let name = path.rsplit('/').next().unwrap_or(&path);
            if let Some(s) = score(name, "", &q) {
                let kind = if dir { Kind::Folder } else { Kind::File };
                let icon = String::from(if !dir && is_package(name) { "mpasang" } else { "mfiles" });
                ranked.push((2 + !dir as u8, s, Hit { label: String::from(name), detail: path.clone(), kind, action: format!("open:{}", path), icon }));
            }
        }
    }
    ranked.sort_by(|a, b| (a.0, a.1).cmp(&(b.0, b.1)));
    ranked.into_iter().take(max).map(|(_, _, h)| h).collect()
}

/// Shell `cari QUERY`.
pub fn command(args: &[&str]) -> Vec<String> {
    if args.is_empty() {
        return alloc::vec![String::from("pakai: cari KATA  (aplikasi, pengaturan, berkas)")];
    }
    let hits = query(&args.join(" "), 30);
    if hits.is_empty() {
        return alloc::vec![format!("cari: tidak ada yang cocok dengan '{}'", args.join(" "))];
    }
    hits.iter().map(|h| format!("{:<10} {:<28} {}", h.kind.label(), h.label, if h.kind == Kind::File || h.kind == Kind::Folder { h.detail.as_str() } else { h.action.as_str() })).collect()
}

/// Self-test boot: an app by a word of its label, a setting by an extra
/// word, a file on /disk by part of its name, and no hit for nonsense.
pub fn self_test() -> bool {
    invalidate();
    let app = query("kalku", 5).first().is_some_and(|h| h.kind == Kind::App && h.action == "mcalc");
    let setting = query("resolusi", 5).iter().any(|h| h.kind == Kind::Setting && h.action == "msetting");
    let file = query("batang", 10).iter().any(|h| h.kind == Kind::File && h.action == "open:/disk/BATANG.TXT");
    let has_disk = crate::vfs::mounts().iter().any(|m| m == "/disk");
    let none = query("zzqxw", 5).is_empty();
    // English words find the Indonesian-named apps
    let alias = query("settings", 5).first().is_some_and(|h| h.action == "msetting")
        && query("terminal", 5).iter().any(|h| h.action == "mkonsol")
        && query("music", 5).iter().any(|h| h.action == "mmusik");
    let cmd = command(&["kalku"]).first().is_some_and(|l| l.contains("Kalkulator"));
    let ok = app && setting && (file || !has_disk) && none && cmd && alias;
    if ok {
        crate::println!(
            "[kernel] MILESTONE: SEARCH OK (apps, settings, English aliases{}, {} indexed path(s))",
            if has_disk { ", files on /disk" } else { "" },
            files().len()
        );
    } else {
        crate::println!("[search] self-test: app {} setting {} file {} (disk {}) none {} cmd {} alias {}", app, setting, file, has_disk, none, cmd, alias);
    }
    ok
}
