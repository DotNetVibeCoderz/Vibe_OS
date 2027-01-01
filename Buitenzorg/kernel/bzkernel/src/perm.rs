//! Permission broker: what an installed package's programs may do.
//!
//! A package lists the permissions it needs in its manifest
//! (`permissions=network,audio`, the SDK manifest's ids); installing it grants
//! them, `bz perm NAME +x / -x` changes the grant later. Every process carries
//! a grant: the system's own programs (built-in apps, the desktop, the shell)
//! get everything; a package's entry gets the package's grant, and anything a
//! process starts gets at most its parent's grant (no escape through
//! PROC_SPAWN or SHELL_RUN, which itself needs `system`).
//!
//! Enforced at the syscall boundary for ring-3 callers ([`check`]):
//!
//! | permission | syscalls |
//! |---|---|
//! | `network` | NET_SOCKET/BIND/SEND/RECV/CLOSE, TCP_OP, DNS_RESOLVE(6) |
//! | `audio` | AUDIO_SET_VOLUME, AUDIO_TONE, AUDIO_PLAY, AUDIO_WRITE |
//! | `microphone` | AUDIO_READ (recording) |
//! | `devices` | HW_GPIO, HW_I2C, HW_SPI, HW_UART, HW_LED |
//! | `system` | SHELL_RUN, USER_OP, PKG_SET, SETTING (set), PROC_KILL of another process |
//! | `filesystem.write` | FS_WRITE / FS_APPEND / FS_WRITE_AT / FS_OP outside `/ram` and the package's own `/disk/APPDATA/<name>` |
//! | `filesystem.read` | FS_READ / FS_READ_AT / FS_LIST(_LONG) of user files (other folders, other disks) |
//! | `gallery` | reading pictures, music and video anywhere on the disks |
//! | `ai.*` | reading model files (`.GGU`, `.GGUF`) |
//!
//! **The file sandbox (2026-12-20).** A package's program reads, without any
//! permission: `/ram`, its own data folder, its own package files, and the
//! runtime every program needs (`.DLL` `.PDB` `.ELF` `.TTF` `.OTF`, the
//! folders FONTS / ROSLYN / DOTNET / AVALONIA / ICONS / THEMES / SHELLS, ASMMAP.TXT,
//! ICONS.BIN). It never reads or writes -- whatever it was granted -- the
//! system's secrets ([`SECRETS`]: accounts, the SSH host key, Wi-Fi keys,
//! trust store, RNG seed, deploy code, shell PIN, histories and logs, the
//! journal, crash reports) or another package's data folder; and it never
//! writes runtime files (a `filesystem.write` package must not replace a
//! system DLL). Paths are normalised (`.`, `..`, `//`, trailing dots and
//! spaces) before the rules, and a component with `~` under APPDATA (a FAT
//! short-name alias) is refused.
//!
//! A refused call returns `syserr::DENIED` and the first refusal per process
//! and permission is logged with the command that grants it. Drawing, input,
//! clocks and the rest stay open; `camera` guards `CAMERA_OP` streaming
//! (`START` / `READ` / `STOP`). Shell scripts (`.SH` entries) run in the kernel's
//! shell with the user's rights, like commands typed in the Terminal.

use alloc::{format, string::String, vec::Vec};
use spin::Mutex;

pub const NETWORK: u32 = 1 << 0;
pub const FILES_WRITE: u32 = 1 << 1;
pub const AUDIO: u32 = 1 << 2;
pub const DEVICES: u32 = 1 << 3;
pub const SYSTEM: u32 = 1 << 4;
pub const MICROPHONE: u32 = 1 << 5;
pub const CAMERA: u32 = 1 << 6;
pub const AI: u32 = 1 << 7;
pub const FILES_READ: u32 = 1 << 8;
pub const GALLERY: u32 = 1 << 9;
/// Use the API keys of cloud AI providers kept in the secret vault.
pub const CLOUD_AI: u32 = 1 << 10;
/// The system's own programs.
pub const ALL: u32 = u32::MAX;

/// Manifest ids and their bits (the `ai.*` ids share one bit).
pub const NAMES: [(&str, u32); 13] = [
    ("network", NETWORK),
    ("filesystem.write", FILES_WRITE),
    ("filesystem.read", FILES_READ),
    ("audio", AUDIO),
    ("devices", DEVICES),
    ("system", SYSTEM),
    ("microphone", MICROPHONE),
    ("camera", CAMERA),
    ("gallery", GALLERY),
    ("ai.llm", AI),
    ("ai.vision", AI),
    ("ai.genai", AI),
    ("ai.cloud", CLOUD_AI),
];

/// `network, audio` (or a comma list) -> bits; an unknown id is an error.
pub fn parse(list: &str) -> Result<u32, String> {
    let mut bits = 0;
    for p in list.split(|c: char| c == ',' || c.is_whitespace()).filter(|p| !p.is_empty()) {
        match NAMES.iter().find(|(n, _)| *n == p) {
            Some((_, b)) => bits |= b,
            None => return Err(format!("izin tidak dikenal: '{}'", p)),
        }
    }
    Ok(bits)
}

/// The ids of `bits`, comma separated (`ai` for the ai.* bit).
pub fn names(bits: u32) -> String {
    if bits == ALL {
        return String::from("semua (program sistem)");
    }
    let mut out: Vec<&str> = Vec::new();
    let mut seen = 0u32;
    for (n, b) in NAMES {
        if bits & b != 0 && seen & b == 0 {
            seen |= b;
            out.push(if b == AI { "ai" } else { n });
        }
    }
    if out.is_empty() {
        String::from("(tidak ada)")
    } else {
        out.join(", ")
    }
}

/// A process's grant: permission bits and the package it belongs to ("" =
/// a system program, or a restricted program's child that inherited).
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Grant {
    pub bits: u32,
    pub pkg: String,
    /// The container it runs in (`container.rs`); what it starts does too.
    pub cage: Option<alloc::sync::Arc<crate::container::Container>>,
}

impl Grant {
    pub fn system() -> Self {
        Grant { bits: ALL, pkg: String::new(), cage: None }
    }

    /// No file rules of its own: a system program, or one whose files are its
    /// container's anyway.
    fn any_file(&self) -> bool {
        self.pkg.is_empty() && (self.bits == ALL || self.cage.is_some())
    }

    /// Who, for a log line.
    fn who(&self) -> String {
        match (&self.cage, self.pkg.is_empty()) {
            (Some(c), _) => format!("wadah '{}'", c.name),
            (None, true) => String::from("program"),
            (None, false) => format!("paket '{}'", self.pkg),
        }
    }
}

/// What a program started now from `parent` gets: the package's grant (when
/// it is a package's program) narrowed to the parent's.
pub fn combine(parent: &Grant, pkg: Option<(&str, u32)>) -> Grant {
    match pkg {
        Some((name, bits)) => Grant { bits: parent.bits & bits, pkg: String::from(name), cage: parent.cage.clone() },
        None => parent.clone(),
    }
}

/// The grant of the process running now (the kernel and its tasks: all).
pub fn current() -> Grant {
    match crate::task::current_space().id {
        0 => Grant::system(),
        pid => crate::process::grant(pid),
    }
}

/// [`combine`] with the caller as the parent: used by every launch path.
pub fn for_launch(pkg: Option<(&str, u32)>) -> Grant {
    combine(&current(), pkg)
}

/// The folder a package's programs may always write: `/disk/APPDATA/<name>`,
/// the package name itself (a-z 0-9 -, up to 23 -- a long name, since FAT has
/// them).
pub fn data_dir(pkg: &str) -> String {
    format!("/disk/APPDATA/{}", if pkg.is_empty() { "app" } else { pkg })
}

/// The folder packages had before long names: letters and digits of the
/// name, upper case, at most 8 (`uji-izin` -> `UJIIZIN`). Still writable, so
/// data a package saved there stays its own.
pub fn legacy_data_dir(pkg: &str) -> String {
    let stem: String = pkg.chars().filter(|c| c.is_ascii_alphanumeric()).take(8).collect::<String>().to_uppercase();
    format!("/disk/APPDATA/{}", if stem.is_empty() { "APP" } else { stem.as_str() })
}

/// Whether `path` is `dir` or inside it, without regard to case (FAT
/// resolves either spelling to the same folder).
fn within(path: &str, dir: &str) -> bool {
    let (p, d) = (path.as_bytes(), dir.as_bytes());
    p.len() >= d.len() && p[..d.len()].eq_ignore_ascii_case(d) && (p.len() == d.len() || p[d.len()] == b'/')
}

/// The permission syscall `nr` needs from ring-3 process `me` (0 = none).
/// File writes are decided per path by [`may_write`].
pub fn needed(nr: u64, a0: u64, me: u64) -> u32 {
    use bz_abi::sysno::*;
    match nr {
        NET_SOCKET | NET_BIND | NET_SEND | NET_RECV | NET_CLOSE | TCP_OP | DNS_RESOLVE | DNS_RESOLVE6 => NETWORK,
        AUDIO_SET_VOLUME | AUDIO_TONE | AUDIO_PLAY | AUDIO_WRITE => AUDIO,
        // the output's level is no secret; the input's only its recorder gets
        AUDIO_READ if a0 == bz_abi::audio_read_op::LEVELS => 0,
        AUDIO_READ => MICROPHONE,
        CAMERA_OP if matches!(a0 & 0xFF, bz_abi::camera_op::INFO | bz_abi::camera_op::NAME) => 0,
        CAMERA_OP => CAMERA,
        HW_GPIO | HW_I2C | HW_SPI | HW_UART | HW_LED => DEVICES,
        SHELL_RUN | USER_OP | PKG_SET => SYSTEM,
        SETTING if a0 == bz_abi::setting_op::SET => SYSTEM,
        FONT_OP if matches!(a0 & 0xFF, bz_abi::font_op::INSTALL | bz_abi::font_op::REMOVE) => SYSTEM,
        SECRET_OP if matches!(a0 & 0xFF, bz_abi::secret_op::SET | bz_abi::secret_op::DELETE) => SYSTEM,
        SECRET_OP if a0 & 0xFF == bz_abi::secret_op::GET => CLOUD_AI,
        SCREEN_OP => SYSTEM,
        TTY_OP if a0 & 0xFF >= bz_abi::tty_op::OPEN => SYSTEM,
        PROC_KILL if a0 != me => SYSTEM,
        _ => 0,
    }
}

/// Whether the syscalls that need a permission are among `nr` (cheap: no
/// lookup for the rest).
fn gated(nr: u64) -> bool {
    use bz_abi::sysno::*;
    matches!(
        nr,
        NET_SOCKET | NET_BIND | NET_SEND | NET_RECV | NET_CLOSE | TCP_OP | DNS_RESOLVE | DNS_RESOLVE6 | AUDIO_SET_VOLUME | AUDIO_TONE | AUDIO_PLAY
            | AUDIO_WRITE | AUDIO_READ | CAMERA_OP | HW_GPIO | HW_I2C | HW_SPI | HW_UART | HW_LED | SHELL_RUN | USER_OP | PKG_SET | SETTING | PROC_KILL | FONT_OP | SECRET_OP | SCREEN_OP | TTY_OP
    )
}

/// The ring-3 syscall gate: false = refuse with `syserr::DENIED`.
pub fn check(nr: u64, a0: u64) -> bool {
    if !gated(nr) {
        return true;
    }
    let me = crate::task::current_space().id;
    if me == 0 {
        return true;
    }
    check_for(me, &crate::process::grant(me), nr, a0)
}

fn check_for(me: u64, g: &Grant, nr: u64, a0: u64) -> bool {
    let need = needed(nr, a0, me);
    if need == 0 || g.bits & need == need {
        return true;
    }
    // a container's programs may end each other
    if nr == bz_abi::sysno::PROC_KILL && g.cage.is_some() && crate::process::cage(a0) == g.cage {
        return true;
    }
    deny(me, g, need);
    false
}

/// Files at the root of `/disk` no package may read or change.
pub const SECRETS: [&str; 15] = [
    "USERS.CFG", "SSHHOST.KEY", "WIFI.CFG", "TRUST.CFG", "RANDOM.SEE", "DEPLOY.CFG", "DEPLOY.LOG", "SHELL.CFG", "HISTORY.TXT", "WIFILOG.TXT",
    "BOOTLOG.TXT", "JOURNAL.SYS", "SSHD.CFG", "VAULT.KEY", "VAULT.BIN",
];
/// Folders of `/disk` that are never a package's: crash reports, containers.
const SECRET_DIRS: [&str; 2] = ["CRASH", "WADAH"];
/// Runtime folders every program may read (and no package may change).
const RUNTIME_DIRS: [&str; 8] = ["FONTS", "ROSLYN", "DOTNET", "AVALONIA", "ICONS", "THEMES", "SHELLS", "PERAMBAN"];
const RUNTIME_EXT: [&str; 5] = ["DLL", "PDB", "ELF", "TTF", "OTF"];
const RUNTIME_FILES: [&str; 4] = ["ASMMAP.TXT", "ICONS.BIN", "BZDISK.ID", "AIPROV.CFG"];
/// Pictures, music, video: `gallery`.
const MEDIA_EXT: [&str; 22] = [
    "BMP", "JPG", "JPEG", "PNG", "GIF", "WEBP", "WAV", "MP3", "FLA", "FLAC", "OGG", "OGA", "OPU", "OPUS", "MID", "MIDI", "AVI", "WEB", "WEBM", "MP4",
    "MKV", "MOV",
];
const MODEL_EXT: [&str; 2] = ["GGU", "GGUF"];

/// `path` as the file system resolves it: absolute, `.` / `..` / empty parts
/// gone, trailing dots and spaces of each part dropped (FAT ignores them),
/// `/tmp` by its own name, `/ram`.
pub fn normalize(path: &str) -> String {
    let mut out: Vec<&str> = Vec::new();
    for p in path.split('/') {
        // ".." -- and "..." / ".. " (a resolver that trims trailing dots and
        // spaces sees the parent too): always the parent here
        if p.starts_with("..") && p.chars().all(|c| c == '.' || c == ' ') {
            out.pop();
            continue;
        }
        // "." and "", and FAT's trailing dots / spaces ("A.TXT." = "A.TXT")
        let t = p.trim_end_matches(|c| c == '.' || c == ' ');
        if !t.is_empty() {
            out.push(t);
        }
    }
    if out.first() == Some(&"tmp") {
        out[0] = "ram";
    }
    let mut s = String::new();
    for p in out {
        s.push('/');
        s.push_str(p);
    }
    if s.is_empty() {
        s.push('/');
    }
    s
}

fn ext_in(name: &str, list: &[&str]) -> bool {
    name.rsplit_once('.').is_some_and(|(_, e)| list.iter().any(|x| x.eq_ignore_ascii_case(e)))
}

/// What a path is to package `g`.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Class {
    /// Always readable (and writable when it is the package's own place).
    Own,
    /// Runtime: readable, never writable.
    Runtime,
    /// Never: secrets, another package's data.
    Never,
    /// User data: readable with these bits (any of them), writable with `filesystem.write`.
    User(u32),
}

fn classify(g: &Grant, path: &str) -> Class {
    let p = normalize(path);
    let parts: Vec<&str> = p.split('/').filter(|s| !s.is_empty()).collect();
    if parts.first().is_some_and(|m| m.eq_ignore_ascii_case("ram")) {
        return Class::Own;
    }
    let on_disk = parts.first().is_some_and(|m| m.eq_ignore_ascii_case("disk"));
    if on_disk {
        let rest = &parts[1..];
        if rest.len() == 1 && SECRETS.iter().any(|s| s.eq_ignore_ascii_case(rest[0])) {
            return Class::Never;
        }
        if let Some(top) = rest.first() {
            if SECRET_DIRS.iter().any(|d| d.eq_ignore_ascii_case(top)) {
                return Class::Never;
            }
            if top.eq_ignore_ascii_case("APPDATA") {
                let Some(app) = rest.get(1) else { return Class::Own }; // the folder itself (names only)
                let own = |d: String| d.rsplit('/').next().is_some_and(|n| n.eq_ignore_ascii_case(app));
                if !g.pkg.is_empty() && !app.contains('~') && (own(data_dir(&g.pkg)) || own(legacy_data_dir(&g.pkg))) {
                    return Class::Own;
                }
                return Class::Never;
            }
            if RUNTIME_DIRS.iter().any(|d| d.eq_ignore_ascii_case(top)) {
                return Class::Runtime;
            }
        }
        if rest.len() == 1 && RUNTIME_FILES.iter().any(|f| f.eq_ignore_ascii_case(rest[0])) {
            return Class::Runtime;
        }
    }
    let name = parts.last().copied().unwrap_or("");
    if ext_in(name, &RUNTIME_EXT) {
        return Class::Runtime;
    }
    if on_disk && !g.pkg.is_empty() {
        let rel = &p["/disk/".len().min(p.len())..];
        if crate::bzpkg::package_of(&format!("/disk/{}", rel)).is_some_and(|(n, _)| n == g.pkg) {
            return Class::Own;
        }
    }
    if ext_in(name, &MEDIA_EXT) {
        return Class::User(FILES_READ | GALLERY);
    }
    if ext_in(name, &MODEL_EXT) {
        return Class::User(FILES_READ | AI);
    }
    Class::User(FILES_READ)
}

/// Whether a container sees the system's own `path`: the runtime and the
/// programs, with `files` the user's files too, never secrets or app data.
pub fn host_visible(path: &str, files: bool) -> bool {
    let none = Grant { bits: 0, pkg: String::new(), cage: None };
    match classify(&none, path) {
        Class::Own | Class::Runtime => true,
        Class::Never => false,
        Class::User(_) => files || path.eq_ignore_ascii_case("/disk") || DATA_DIRS.iter().any(|d| within(path, d)),
    }
}

/// Data that came with the system and belongs to its apps.
const DATA_DIRS: [&str; 1] = ["/disk/QURAN"];

/// Whether the ring-3 caller may read `path` (FS_READ, FS_READ_AT).
pub fn may_read(path: &str) -> bool {
    let me = crate::task::current_space().id;
    if me == 0 {
        return true;
    }
    may_read_for(me, &crate::process::grant(me), path)
}

fn may_read_for(me: u64, g: &Grant, path: &str) -> bool {
    if g.any_file() {
        return true; // a system program
    }
    match classify(g, path) {
        Class::Own | Class::Runtime => true,
        Class::User(any) if g.bits & any != 0 => true,
        Class::User(any) => {
            deny(me, g, if any & GALLERY != 0 { GALLERY } else if any & AI != 0 { AI } else { FILES_READ });
            false
        }
        Class::Never => {
            deny_never(me, g, path);
            false
        }
    }
}

/// Whether the ring-3 caller may list folder `path` (FS_LIST, FS_LIST_LONG):
/// names of the mounts, `/disk` itself, `/ram`, its own folder and the
/// runtime folders always; other folders with `filesystem.read` or `gallery`.
pub fn may_list(path: &str) -> bool {
    let me = crate::task::current_space().id;
    if me == 0 {
        return true;
    }
    may_list_for(me, &crate::process::grant(me), path)
}

fn may_list_for(me: u64, g: &Grant, path: &str) -> bool {
    if g.any_file() || path.is_empty() {
        return true;
    }
    let p = normalize(path);
    if p == "/" || p.eq_ignore_ascii_case("/disk") {
        return true;
    }
    match classify(g, &p) {
        Class::Own | Class::Runtime => true,
        Class::Never => {
            deny_never(me, g, path);
            false
        }
        Class::User(_) if g.bits & (FILES_READ | GALLERY) != 0 => true,
        Class::User(_) => {
            deny(me, g, FILES_READ);
            false
        }
    }
}

fn deny_never(me: u64, g: &Grant, path: &str) {
    let mut r = REPORTED.lock();
    if r.iter().any(|&(p, b)| p == me && b == 0) {
        return;
    }
    if r.len() >= 64 {
        r.remove(0);
    }
    r.push((me, 0));
    drop(r);
    let who = g.who();
    crate::println!("[perm] {} (pid {}) ditolak: {} -- data sistem / app lain, tidak bisa diizinkan", who, me, path);
}

/// Whether the ring-3 caller may change `path` (write, append, mkdir,
/// remove, rename).
pub fn may_write(path: &str) -> bool {
    let me = crate::task::current_space().id;
    if me == 0 {
        return true;
    }
    may_write_for(me, &crate::process::grant(me), path)
}

fn may_write_for(me: u64, g: &Grant, path: &str) -> bool {
    if g.any_file() {
        return true; // a system program
    }
    let path = &normalize(path);
    match classify(g, path) {
        Class::Never | Class::Runtime if !g.pkg.is_empty() => {
            deny_never(me, g, path);
            return false;
        }
        _ => {}
    }
    if g.bits & FILES_WRITE != 0 || path.starts_with("/ram/") {
        return true;
    }
    if !g.pkg.is_empty() {
        if within(path, &data_dir(&g.pkg)) || within(path, &legacy_data_dir(&g.pkg)) || path.eq_ignore_ascii_case("/disk/APPDATA") {
            return true;
        }
    }
    deny(me, g, FILES_WRITE);
    false
}

/// (pid, permission) pairs already reported.
static REPORTED: Mutex<Vec<(u64, u32)>> = Mutex::new(Vec::new());

fn deny(me: u64, g: &Grant, need: u32) {
    let mut r = REPORTED.lock();
    if r.iter().any(|&(p, b)| p == me && b == need) {
        return;
    }
    if r.len() >= 64 {
        r.remove(0);
    }
    r.push((me, need));
    drop(r);
    let who = g.who();
    let fix = match &g.cage {
        Some(_) if need == SYSTEM => String::new(),
        Some(c) if need == NETWORK => format!(" -- izinkan: wadah atur {} --net", c.name),
        Some(c) => format!(" -- izinkan: wadah atur {} --izin={}", c.name, names(need)),
        None if g.pkg.is_empty() => String::new(),
        None => format!(" -- izinkan: bz perm {} +{}", g.pkg, names(need)),
    };
    crate::println!("[perm] {} (pid {}) ditolak: butuh izin {}{}", who, me, names(need), fix);
}

/// Self-test boot: the policy on a registered test process -- a grant of
/// `audio` only: audio allowed, network / devices / system refused, its own
/// process killable but not another, file writes only in `/ram` and its data
/// folder; children never gain; names round-trip (`PERMISSIONS OK`).
pub fn self_test() -> Result<String, String> {
    use bz_abi::sysno;
    let pid = crate::process::app_start("uji-izin");
    let g = Grant { bits: AUDIO, pkg: String::from("uji-izin"), cage: None };
    crate::process::set_grant(pid, g.clone());
    let got = crate::process::grant(pid);
    let audio = check_for(pid, &got, sysno::AUDIO_TONE, 440);
    let net = !check_for(pid, &got, sysno::TCP_OP, 0) && !check_for(pid, &got, sysno::DNS_RESOLVE, 0);
    let hw = !check_for(pid, &got, sysno::HW_GPIO, 0) && !check_for(pid, &got, sysno::AUDIO_READ, 0);
    let sys = !check_for(pid, &got, sysno::SHELL_RUN, 0) && !check_for(pid, &got, sysno::SETTING, bz_abi::setting_op::SET);
    let read_ok = check_for(pid, &got, sysno::SETTING, bz_abi::setting_op::GET) && check_for(pid, &got, sysno::FS_READ, 0);
    let kill = check_for(pid, &got, sysno::PROC_KILL, pid) && !check_for(pid, &got, sysno::PROC_KILL, 1);
    let files = may_write_for(pid, &got, "/ram/X.TXT")
        && may_write_for(pid, &got, "/disk/APPDATA/UJIIZIN/SKOR.TXT")
        && !may_write_for(pid, &got, "/disk/PROFILE.SH")
        && !may_write_for(pid, &got, "/disk/APPDATA/LAIN/X.TXT")
        // the long-named folder, any case; not a folder that only starts alike
        && may_write_for(pid, &got, "/disk/APPDATA/uji-izin/Skor Harian.txt")
        && may_write_for(pid, &got, "/disk/APPDATA/UJI-IZIN/x")
        && !may_write_for(pid, &got, "/disk/APPDATA/uji-izin-lain/x")
        && !may_write_for(pid, &got, "/disk/APPDATA/UJIIZINX/x");
    // the read sandbox
    let r = |p: &str| may_read_for(pid, &got, p);
    let gal = Grant { bits: AUDIO | GALLERY, pkg: String::from("uji-izin"), cage: None };
    let all_read = Grant { bits: FILES_READ | FILES_WRITE, pkg: String::from("uji-izin"), cage: None };
    let reads = r("/ram/X.TXT")
        && r("/disk/APPDATA/uji-izin/SKOR.TXT")
        && r("/disk/BZAPP.DLL")
        && r("/disk/FONTS/PJSANS-R.TTF")
        && r("/disk/ASMMAP.TXT")
        && !r("/disk/APPDATA/LAIN/X.TXT")
        && !r("/disk/APPDATA/UJI-IZ~1/X.TXT")
        && !r("/disk/USERS.CFG")
        && !r("/disk//./users.cfg")
        && !r("/disk/APPDATA/uji-izin/../LAIN/X.TXT")
        && !r("/disk/APPDATA/uji-izin/../../disk/SSHHOST.KEY")
        && !r("/disk/WIFI.CFG.")
        && !r("/disk/CRASH/1.TXT")
        && !r("/disk/PHOTO.BMP")
        && !r("/disk/DOKUMEN/SURAT.TXT")
        && !r("/disk/STORIES.GGU")
        && may_read_for(pid, &gal, "/disk/PHOTO.BMP")
        && may_read_for(pid, &gal, "/usb0/FOTO/A.JPG")
        && !may_read_for(pid, &gal, "/disk/DOKUMEN/SURAT.TXT")
        && may_read_for(pid, &all_read, "/disk/DOKUMEN/SURAT.TXT")
        && !may_read_for(pid, &all_read, "/disk/USERS.CFG")
        && !may_read_for(pid, &all_read, "/disk/APPDATA/LAIN/X.TXT");
    let lists = may_list_for(pid, &got, "")
        && may_list_for(pid, &got, "/disk")
        && may_list_for(pid, &got, "/disk/APPDATA")
        && may_list_for(pid, &got, "/disk/APPDATA/UJIIZIN")
        && may_list_for(pid, &got, "/disk/FONTS")
        && !may_list_for(pid, &got, "/disk/APPDATA/LAIN")
        && !may_list_for(pid, &got, "/disk/DOKUMEN")
        && may_list_for(pid, &gal, "/disk/DOKUMEN");
    // filesystem.write never reaches secrets, runtime files or other apps' data
    let w = |p: &str| may_write_for(pid, &all_read, p);
    let writes = w("/disk/DOKUMEN/SURAT.TXT") && !w("/disk/USERS.CFG") && !w("/disk/BZAPP.DLL") && !w("/disk/FONTS/X.TTF") && !w("/disk/APPDATA/LAIN/X")
        && !w("/disk/x/../TRUST.CFG");
    let system = may_read_for(1, &Grant::system(), "/disk/USERS.CFG") && may_write_for(1, &Grant::system(), "/disk/BZAPP.DLL");
    let norm = normalize("/disk//a/./b/../c.txt. ") == "/disk/a/c.txt" && normalize("") == "/" && normalize("/../..") == "/" && normalize("/tmp/a") == "/ram/a";
    let child = combine(&got, Some(("lain", NETWORK | AUDIO)));
    let narrowed = child.bits == AUDIO && combine(&Grant::system(), Some(("lain", NETWORK))).bits == NETWORK;
    let names_ok = parse("network, audio,ai.llm").ok() == Some(NETWORK | AUDIO | AI)
        && names(NETWORK | AUDIO) == "network, audio"
        && names(AI | AUDIO) == "audio, ai"
        && parse("terbang").is_err();
    crate::process::app_exit(pid, 0);
    let unknown_is_system = crate::process::grant(pid) == Grant::system();
    let all = [audio, net, hw, sys, read_ok, kill, files, narrowed, names_ok, unknown_is_system, reads, lists, writes, system, norm];
    if all.iter().all(|&b| b) {
        Ok(String::from(
            "audio granted; network / devices / system refused; own kill only; writes only in /ram + its APPDATA; children never gain; \
             file sandbox: own data + runtime readable, media with gallery, models with ai, user files with filesystem.read, \
             secrets / other apps' data / runtime writes never (paths normalised)",
        ))
    } else {
        Err(format!("checks {:?}", all))
    }
}
