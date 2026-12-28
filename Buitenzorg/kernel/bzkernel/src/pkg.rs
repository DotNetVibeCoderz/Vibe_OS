//! Package manager + registry (v0.10 "Buah"). A registry lists available
//! packages (name, version, description, backing ELF on /disk); install/remove
//! track which are installed, and only installed apps launch via `run`/`bz`.
//!
//! This is the "package manager (install/update/remove) + app registry" from
//! requirements.md §10.3/§16 in miniature. Sandboxing/dependencies are later
//! work; the payload already lives on /disk (embedded in the image).

use alloc::{string::String, vec::Vec};
use spin::Mutex;

pub struct Package {
    pub name: &'static str,
    pub version: &'static str,
    pub description: &'static str,
    pub elf: &'static str, // 8.3 file on /disk
    pub kind: &'static str, // desktop | console | web | widget
    pub category: &'static str, // user-facing category (App Store)
    /// installed out of the box (the preloaded managed apps): `run` works
    /// until someone removes it
    pub pre: bool,
}

/// The registry of available packages (the "app store" catalog).
pub const REGISTRY: &[Package] = &[
    Package { name: "calc", version: "1.0.0", description: "Kalkulator (Buitenzorg.UI)", elf: "CALC.ELF", kind: "desktop", category: "PRODUKTIVITAS", pre: false },
    Package { name: "2048", version: "1.0.0", description: "Game geser-ubin 2048", elf: "G2048.ELF", kind: "desktop", category: "GAME", pre: false },
    Package { name: "clock", version: "1.0.0", description: "Jam analog + digital", elf: "CLOCK.ELF", kind: "desktop", category: "UTILITAS", pre: false },
    Package { name: "piano", version: "1.0.0", description: "Piano (audio)", elf: "PIANO.ELF", kind: "desktop", category: "MULTIMEDIA", pre: false },
    Package { name: "store", version: "1.0.0", description: "App Store", elf: "STORE.ELF", kind: "desktop", category: "SISTEM", pre: false },
    Package { name: "paint", version: "0.9.0", description: "Buitenzorg.Drawing demo", elf: "PAINT.ELF", kind: "desktop", category: "GRAFIS", pre: false },
    Package { name: "taskmgr", version: "0.9.0", description: "Task Manager / monitor", elf: "TASKMGR.ELF", kind: "desktop", category: "UTILITAS", pre: false },
    Package { name: "xox", version: "0.8.0", description: "Tic-Tac-Toe game", elf: "XOX.ELF", kind: "desktop", category: "GAME", pre: false },
    Package { name: "widget", version: "0.9.0", description: "System monitor widget", elf: "WIDGET.ELF", kind: "widget", category: "UTILITAS", pre: false },
    Package { name: "webview", version: "0.9.0", description: "Mini web-app runtime", elf: "WEBVIEW.ELF", kind: "web", category: "INTERNET", pre: false },
    Package { name: "m2048", version: "1.0.0", description: "2048 (C#, bisa di-resize)", elf: "M2048.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mxox", version: "1.0.0", description: "Tic-Tac-Toe (C#)", elf: "MXOX.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mular", version: "1.0.0", description: "Ular -- game ular klasik", elf: "MULAR.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mranjau", version: "1.0.0", description: "Ranjau -- sapu ranjau", elf: "MRANJAU.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mbata", version: "1.0.0", description: "Bata -- pemecah bata", elf: "MBATA.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mbalok", version: "1.0.0", description: "Balok -- balok jatuh", elf: "MBALOK.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mkartu", version: "1.0.0", description: "Kartu -- solitaire", elf: "MKARTU.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mlompat", version: "1.0.0", description: "Lompat -- platformer", elf: "MLOMPAT.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mtaman", version: "1.0.0", description: "Taman Main -- mini games, animasi, peliharaan (SkiaSharp / System.Drawing)", elf: "MTAMAN.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mlabirin", version: "1.0.0", description: "Labirin 3D (raycast)", elf: "MLABIRIN.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mbuah", version: "1.0.0", description: "Panen Buah 3D", elf: "MBUAH.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mchip8", version: "1.0.0", description: "Emulator CHIP-8", elf: "MCHIP8.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mnes", version: "1.0.0", description: "Emulator NES + game homebrew orisinal", elf: "MNES.DLL", kind: "desktop", category: "GAME", pre: true },
    Package { name: "doom", version: "1.0.0", description: "DOOM (Freedoom)", elf: "DOOM.ELF", kind: "desktop", category: "GAME", pre: true },
    Package { name: "mmusik", version: "1.0.0", description: "Musik -- WAV/FLAC/MP3/Ogg/MIDI", elf: "MMUSIK.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mvideo", version: "1.0.0", description: "Video -- AVI/MKV/WebM/MP4 + subtitle", elf: "MVIDEO.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mimage", version: "1.0.0", description: "Gambar -- BMP/PNG/JPEG/GIF + EXIF", elf: "MIMAGE.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mradio", version: "1.0.0", description: "Radio internet + podcast", elf: "MRADIO.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mquran", version: "1.0.0", description: "Al-Qur'an: teks, terjemahan, murattal", elf: "MQURAN.DLL", kind: "desktop", category: "PRODUKTIVITAS", pre: true },
    Package { name: "mobrol", version: "1.0.0", description: "Obrolan -- klien chat IRC", elf: "MOBROL.DLL", kind: "desktop", category: "INTERNET", pre: true },
    Package { name: "mgenai", version: "1.0.0", description: "Galeri GenAI -- gambar, obrolan, suara: lokal dan API awan", elf: "MGENAI.DLL", kind: "desktop", category: "PRODUKTIVITAS", pre: true },
    Package { name: "mrekam", version: "1.0.0", description: "Perekam Suara", elf: "MREKAM.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mkamera", version: "1.0.0", description: "Kamera -- Webcam USB (UVC) + ambil foto", elf: "MKAMERA.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mpiano", version: "1.0.0", description: "Piano (C#)", elf: "MPIANO.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mpaint", version: "1.0.0", description: "Paint (C#)", elf: "MPAINT.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mgallery", version: "1.0.0", description: "Galeri", elf: "MGALLERY.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mbaca", version: "1.0.0", description: "Baca -- EPUB/TXT/CBZ", elf: "MBACA.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "mruang", version: "1.0.0", description: "Ruang 3D", elf: "MRUANG.DLL", kind: "desktop", category: "MULTIMEDIA", pre: true },
    Package { name: "hello", version: "0.4.0", description: "Hello from C# (console)", elf: "HELLO.ELF", kind: "console", category: "KONSOL", pre: false },
];

/// Fill `out` with registry entries (name + category + installed state) for the
/// PKG_LIST syscall. Returns the number written (capped to `out.len()`).
pub fn list(out: &mut [bz_abi::PkgInfo]) -> usize {
    fn put(dst: &mut [u8], src: &str) {
        let b = src.as_bytes();
        let n = b.len().min(dst.len() - 1);
        dst[..n].copy_from_slice(&b[..n]);
        dst[n] = 0;
    }
    let mut n = 0;
    for pkg in REGISTRY.iter() {
        if n >= out.len() {
            break;
        }
        // the App Store shows what fits this device (and whatever is installed)
        let (forms, inputs) = builtin_forms(pkg.name);
        if !is_installed(pkg.name) && !fits(forms, inputs) {
            continue;
        }
        let mut e = bz_abi::PkgInfo { name: [0; 24], category: [0; 16], installed: 0 };
        put(&mut e.name, pkg.name);
        put(&mut e.category, pkg.category);
        e.installed = if is_installed(pkg.name) { 1 } else { 0 };
        out[n] = e;
        n += 1;
    }
    // packages installed from .bzpkg files
    for p in crate::bzpkg::installed() {
        if n >= out.len() {
            break;
        }
        let mut e = bz_abi::PkgInfo { name: [0; 24], category: [0; 16], installed: 1 };
        put(&mut e.name, &p.name);
        put(&mut e.category, &p.category);
        out[n] = e;
        n += 1;
    }
    n
}

/// Names of packages installed at boot (the rest must be `bz install`-ed).
static INSTALLED: Mutex<Vec<String>> = Mutex::new(Vec::new());

/// Pre-install a base set at boot (so the desktop has apps out of the box).
pub fn seed(names: &[&str]) {
    let mut inst = INSTALLED.lock();
    for n in names {
        if !inst.iter().any(|x| x == n) {
            inst.push(String::from(*n));
        }
    }
}

pub fn find(name: &str) -> Option<&'static Package> {
    REGISTRY.iter().find(|p| p.name == name)
}

/// Preinstalled packages the user removed (this boot).
static REMOVED: Mutex<Vec<String>> = Mutex::new(Vec::new());

pub fn is_installed(name: &str) -> bool {
    if INSTALLED.lock().iter().any(|x| x == name) {
        return true;
    }
    find(name).is_some_and(|p| p.pre) && !REMOVED.lock().iter().any(|x| x == name)
}

/// Changes whenever a package is installed or removed: the Start menu,
/// drawer and search redraw (they leave out removed apps).
static GENERATION: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(1);

pub fn generation() -> u64 {
    GENERATION.load(core::sync::atomic::Ordering::Relaxed)
}

pub(crate) fn changed() {
    GENERATION.fetch_add(1, core::sync::atomic::Ordering::Relaxed);
}

/// System tools: never removed (`bz remove` and Pengaturan > Aplikasi refuse).
/// The registry's SISTEM category counts too.
pub const SYSTEM: &[&str] = &["store", "mpasar", "mpasang", "taskmgr", "msetting", "mfiles", "mkonsol", "mtasks", "mjaring", "mwaktu", "managed", "mstudio", "peramban"];

pub fn is_system(name: &str) -> bool {
    SYSTEM.contains(&name) || find(name).is_some_and(|p| p.category == "SISTEM")
}

/// Install a package from the registry. Returns Ok(version) or an error.
pub fn install(name: &str) -> Result<&'static str, &'static str> {
    let pkg = find(name).ok_or("package not in registry")?;
    // Verify the payload is actually available on /disk.
    let path = alloc::format!("/disk/{}", pkg.elf);
    crate::vfs::read(&path).map_err(|_| "package payload missing on /disk")?;
    if is_installed(name) {
        return Err("already installed");
    }
    if pkg.pre {
        REMOVED.lock().retain(|x| x != name);
    } else {
        INSTALLED.lock().push(String::from(pkg.name));
    }
    crate::bzpkg::note_registry(pkg.name, true);
    changed();
    Ok(pkg.version)
}

/// Remove an installed package.
pub fn remove(name: &str) -> Result<(), &'static str> {
    if is_system(name) {
        return Err("aplikasi sistem tidak bisa dihapus");
    }
    changed();
    if find(name).is_some_and(|p| p.pre) {
        if !is_installed(name) {
            return Err("not installed");
        }
        REMOVED.lock().push(String::from(name));
        crate::bzpkg::note_registry(name, false);
        return Ok(());
    }
    let mut inst = INSTALLED.lock();
    if let Some(pos) = inst.iter().position(|x| x == name) {
        inst.remove(pos);
        drop(inst);
        crate::bzpkg::note_registry(name, false);
        Ok(())
    } else {
        Err("not installed")
    }
}

// ---------------------------------------------------------------- uninstalling

/// What [`uninstall`] did.
pub struct Uninstalled {
    /// Processes of the app it stopped first.
    pub stopped: usize,
    /// Files removed (a package installed from a file; 0 for a built-in one,
    /// whose payload stays on /disk so the App Store can install it again).
    pub files: usize,
    /// Its data folder under /disk/APPDATA was deleted.
    pub data_deleted: bool,
}

/// Process names a built-in app runs under: its own, and the lower-case stem
/// of its file (`MTAMAN.DLL` -> `mtaman`).
fn process_names(name: &str) -> Vec<String> {
    let mut v = alloc::vec![name.to_ascii_lowercase()];
    if let Some(p) = find(name) {
        let stem = p.elf.split('.').next().unwrap_or(p.elf).to_ascii_lowercase();
        if !v.contains(&stem) {
            v.push(stem);
        }
    }
    v
}

/// Running programs of a package (pids).
pub fn running(name: &str) -> Vec<u64> {
    if crate::bzpkg::find(name).is_some() {
        return crate::process::of_package(name);
    }
    let names = process_names(name);
    let mut buf = alloc::vec![bz_abi::ProcInfo { pid: 0, state: 0, cpu_ticks: 0, kind: 0, name: [0; 32] }; 256];
    let n = crate::process::list(&mut buf);
    buf[..n]
        .iter()
        .filter(|p| p.kind == 1)
        .filter(|p| {
            let len = p.name.iter().position(|&b| b == 0).unwrap_or(p.name.len());
            let pn = core::str::from_utf8(&p.name[..len]).unwrap_or("").to_ascii_lowercase();
            names.contains(&pn)
        })
        .map(|p| p.pid)
        .collect()
}

/// The data folders a package may have written (/disk/APPDATA/<name> and
/// the old 8-letter one) that exist.
pub fn data_dirs(name: &str) -> Vec<String> {
    let mut v = alloc::vec![crate::perm::data_dir(name)];
    let legacy = crate::perm::legacy_data_dir(name);
    if !v[0].eq_ignore_ascii_case(&legacy) {
        v.push(legacy);
    }
    v.retain(|d| crate::vfs::stat(d).is_ok_and(|e| e.is_dir));
    v
}

/// Bytes below `path` (a file's size, or a folder's contents).
pub fn tree_size(path: &str) -> u64 {
    match crate::vfs::stat(path) {
        Ok(e) if e.is_dir => crate::vfs::tree_bytes(path),
        Ok(e) => e.size,
        Err(_) => 0,
    }
}

/// Remove an app the way Pengaturan > Aplikasi does: system apps refuse; its
/// running programs are stopped first; a preloaded app is only marked
/// removed (the App Store installs it again), a file package loses its
/// files; its data folder goes too when `delete_data`, else it stays.
pub fn uninstall(name: &str, delete_data: bool) -> Result<Uninstalled, String> {
    if is_system(name) {
        return Err(alloc::format!("{}: aplikasi sistem tidak bisa dihapus", name));
    }
    let file_pkg = crate::bzpkg::find(name).is_some();
    if !file_pkg && !(find(name).is_some() && is_installed(name)) {
        return Err(alloc::format!("{}: tidak terpasang", name));
    }
    let pids = running(name);
    for &pid in &pids {
        crate::process::kill(pid);
    }
    let files = if file_pkg {
        crate::bzpkg::remove(name)?
    } else {
        remove(name).map_err(|e| alloc::format!("{}: {}", name, e))?;
        0
    };
    changed();
    let mut data_deleted = false;
    if delete_data {
        for d in data_dirs(name) {
            if crate::vfs::remove_tree(&d).is_ok() {
                data_deleted = true;
            }
        }
    }
    Ok(Uninstalled { stopped: pids.len(), files, data_deleted })
}

/// `bz apps --raw`: one line per installed app for Pengaturan > Aplikasi,
/// tab-separated: `@app name title version category size permissions flags
/// data-size`, flags = s system, p preloaded, f from a file, r running.
pub fn apps_raw() -> Vec<String> {
    let mut out = Vec::new();
    // `more`: how it starts (console / desktop / ...), its icon's path, its author
    let line = |name: &str, title: &str, version: &str, category: &str, size: u64, perms: &str, mut flags: String, more: [&str; 3]| {
        if !running(name).is_empty() {
            flags.push('r');
        }
        let data: u64 = data_dirs(name).iter().map(|d| tree_size(d)).sum();
        let clean = |s: &str| s.replace(['\t', '\n'], " ");
        let flags = if flags.is_empty() { String::from("-") } else { flags };
        alloc::format!("@app\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}", name, clean(title), version, category, size, perms, flags, data, more[0], more[1], clean(more[2]))
    };
    for p in REGISTRY.iter().filter(|p| is_installed(p.name)) {
        let mut flags = String::new();
        if is_system(p.name) {
            flags.push('s');
        }
        if p.pre {
            flags.push('p');
        }
        let label = crate::wm::app_label(p.name);
        let title = if label.is_empty() { p.description } else { label };
        let size = crate::vfs::stat(&alloc::format!("/disk/{}", p.elf)).map_or(0, |e| e.size);
        out.push(line(p.name, title, p.version, p.category, size, "semua (bawaan)", flags, ["", "", ""]));
    }
    for p in crate::bzpkg::installed() {
        let size: u64 = p.files.iter().map(|f| tree_size(&alloc::format!("/disk/{}", f))).sum();
        let perms = crate::perm::names(p.perms);
        let title = if p.title.is_empty() { p.name.clone() } else { p.title.clone() };
        let flags = if is_system(&p.name) { String::from("sf") } else { String::from("f") };
        let kind = match crate::bzpkg::kind_of(&p.files) {
            "app" if crate::bzpkg::is_console(&p.name) => "console",
            "app" => p.kind.as_str(),
            look => look,
        };
        let icon = if p.icon.is_empty() { String::new() } else { alloc::format!("/disk/{}", p.icon) };
        out.push(line(&p.name, &title, &p.version, &p.category, size, &perms, flags, [kind, &icon, &p.author]));
    }
    out
}

// ---------------------------------------------------------------- form factors (Sulur S8)

/// Which devices a package is made for (manifest `formFactors=`) and which
/// inputs it works with (`input=`): the App Store (PKG_LIST) and `bz list`
/// leave out what does not fit this device, unless it is installed.
pub mod form {
    pub const DESKTOP: u8 = 1;
    pub const TABLET: u8 = 2;
    pub const PHONE: u8 = 4;
    pub const TV: u8 = 8;
    pub const WATCH: u8 = 16;
    pub const HMI: u8 = 32;
    pub const ALL: u8 = 63;
    pub const NAMES: [(&str, u8); 6] = [("desktop", DESKTOP), ("tablet", TABLET), ("phone", PHONE), ("tv", TV), ("watch", WATCH), ("hmi", HMI)];
    /// Input names (bits of `device::input`).
    pub const INPUTS: [(&str, u8); 6] = [("keyboard", 1), ("pointer", 2), ("touch", 4), ("remote", 8), ("gamepad", 16), ("pen", 32)];
}

fn parse_bits(s: &str, names: &[(&str, u8)], all: u8) -> Result<u8, &'static str> {
    let mut bits = 0u8;
    for w in s.split(|c: char| c == ',' || c == ' ' || c == ';').map(str::trim).filter(|w| !w.is_empty()) {
        let w = w.to_ascii_lowercase();
        if w == "all" || w == "semua" || w == "*" {
            bits |= all;
            continue;
        }
        // "handheld" = phone + tablet, "mouse" = pointer, "dpad" = remote
        let alias = match w.as_str() {
            "handheld" => Some(form::PHONE | form::TABLET),
            "mobile" => Some(form::PHONE),
            "mouse" if names.len() == 6 && names[1].0 == "pointer" => Some(2),
            "dpad" if names[3].0 == "remote" => Some(8),
            _ => None,
        };
        match alias.or_else(|| names.iter().find(|(n, _)| *n == w).map(|(_, b)| *b)) {
            Some(b) => bits |= b,
            None => return Err("nama tidak dikenal"),
        }
    }
    Ok(bits)
}

/// `formFactors=desktop, phone, tv` -> bits (0 = every device).
pub fn parse_forms(s: &str) -> Result<u8, &'static str> {
    parse_bits(s, &form::NAMES, form::ALL)
}

/// `input=touch, keyboard` -> bits (0 = any input).
pub fn parse_inputs(s: &str) -> Result<u8, &'static str> {
    parse_bits(s, &form::INPUTS, 63)
}

pub fn label(bits: u8, names: &[(&str, u8)]) -> String {
    if bits == 0 {
        return String::from("semua");
    }
    let v: Vec<&str> = names.iter().filter(|(_, b)| bits & b != 0).map(|(n, _)| *n).collect();
    v.join(",")
}

/// The device class as a form bit.
pub fn class_form(c: crate::device::Class) -> u8 {
    use crate::device::Class::*;
    match c {
        Desktop => form::DESKTOP,
        Tablet => form::TABLET,
        Phone => form::PHONE,
        Tv => form::TV,
        Watch => form::WATCH,
        Hmi => form::HMI,
    }
}

/// Inputs a class has even before any was used (a phone has a touch screen
/// before the first touch; a TV a remote).
fn class_inputs(c: crate::device::Class) -> u8 {
    use crate::device::{input::*, Class::*};
    match c {
        Desktop => KEYBOARD | POINTER,
        Tablet | Phone | Watch | Hmi => TOUCH,
        Tv => REMOTE | GAMEPAD,
    }
}

/// Does a package with these form factors / inputs fit a device of class
/// `c` that has seen `seen` inputs?
pub fn fits_with(forms: u8, inputs: u8, c: crate::device::Class, seen: u8) -> bool {
    let have = seen | class_inputs(c);
    (forms == 0 || forms & class_form(c) != 0) && (inputs == 0 || inputs & have != 0)
}

/// ... this device.
pub fn fits(forms: u8, inputs: u8) -> bool {
    fits_with(forms, inputs, crate::device::class(), crate::device::facts().inputs)
}

/// Form factors / inputs of a built-in registry package: everything but a
/// watch, unless the app is small enough for a wrist or needs more than a
/// remote gives.
pub fn builtin_forms(name: &str) -> (u8, u8) {
    use form::*;
    match name {
        "clock" | "mmusik" | "mradio" | "mquran" => (ALL, 0),
        "paint" | "mpaint" => (DESKTOP | TABLET | PHONE, 1 | 2 | 4 | 32),
        "taskmgr" | "widget" | "webview" => (DESKTOP | TABLET, 0),
        "mobrol" => (DESKTOP | TABLET | PHONE, 1 | 4),
        "doom" => (DESKTOP | TABLET | PHONE | TV, 0),
        _ => (ALL & !WATCH, 0),
    }
}

/// Self-test of the form-factor rules (part of `BZPKG OK`).
pub fn forms_self_test() -> Result<(), &'static str> {
    use crate::device::{input, Class};
    let ok = parse_forms("desktop, Phone;tv") == Ok(form::DESKTOP | form::PHONE | form::TV)
        && parse_forms("") == Ok(0)
        && parse_forms("handheld") == Ok(form::PHONE | form::TABLET)
        && parse_forms("toaster").is_err()
        && parse_inputs("touch,keyboard") == Ok(4 | 1)
        && parse_inputs("all") == Ok(63)
        && fits_with(0, 0, Class::Watch, 0)
        && fits_with(form::PHONE, input::TOUCH, Class::Phone, 0)
        && !fits_with(form::DESKTOP, 0, Class::Phone, input::TOUCH)
        && !fits_with(0, input::KEYBOARD, Class::Tv, 0)
        && fits_with(0, input::KEYBOARD, Class::Tv, input::KEYBOARD)
        && !fits_with(builtin_forms("mruang").0, 0, Class::Watch, 0)
        && fits_with(builtin_forms("clock").0, 0, Class::Watch, 0)
        && label(form::PHONE | form::TV, &form::NAMES) == "phone,tv";
    if ok {
        Ok(())
    } else {
        Err("form factors / inputs")
    }
}
