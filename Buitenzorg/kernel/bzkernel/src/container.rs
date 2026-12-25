//! Containers ("wadah"): programs that run in a copy of the system of their
//! own.
//!
//! A container is a folder `/disk/WADAH/<NAME>` with a configuration
//! (`WADAH.CFG`), a **layer** (`DISK/`, `RAM/`) and the list of system files
//! deleted in it (`HILANG.TXT`). A process that belongs to one sees `/disk` as
//! the layer on top of the system's programs, libraries, fonts and themes, like
//! an overlay file system: reading falls through to the system, writing goes to
//! the layer (a file is copied up first when it is appended to), deleting a
//! system file only hides it. The user's own files, secrets, app data and other
//! disks do not exist in there, unless the container was given them
//! (`berkas=ya`, `lihat=` read-only, `bagi=` read-write).
//!
//! On top of the file view: its own process list, its own clipboard, network
//! off / on / only to named hosts, permissions (`perm.rs` bits, never `system`),
//! and limits -- memory (committed pages of all its processes), CPU (percent of
//! one CPU, a token bucket in the scheduler, `task::cage_*`), number of
//! processes, bytes in the layer. Everything a process of the container starts
//! belongs to it too (`perm::Grant::cage` is inherited like the grant).
//!
//! What it is not: another kernel (that is a VM, `vmm.rs`) or a Docker image.
//! The kernel, the screen, sound and the settings are shared; a hole in the
//! kernel is a hole in every container.

use alloc::collections::BTreeSet;
use alloc::string::{String, ToString};
use alloc::sync::Arc;
use alloc::vec::Vec;
use alloc::{format, vec};
use core::sync::atomic::{AtomicBool, AtomicU32, AtomicU64, Ordering};
use spin::Mutex;

use crate::fat::DirEntry;
use crate::perm;
use bz_abi::syserr;

const ROOT: &str = "/disk/WADAH";
const CFG: &str = "WADAH.CFG";
const GONE: &str = "HILANG.TXT";
/// Largest file copied into a layer because a program appended to it.
const COPY_UP_MAX: u64 = 64 << 20;
/// What a container's programs may be given at all.
const GRANTABLE: u32 = perm::AUDIO | perm::MICROPHONE | perm::CAMERA | perm::DEVICES | perm::AI | perm::CLOUD_AI;
/// Its layer is its own: files need no permission.
const ALWAYS: u32 = perm::FILES_READ | perm::FILES_WRITE | perm::GALLERY;

#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Net {
    Off,
    On,
    /// Only to these hosts (and their subdomains), found through the resolver.
    Only(Vec<String>),
}

#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Conf {
    pub net: Net,
    /// MiB for all its processes together (0: no limit).
    pub mem: u32,
    /// Percent of one CPU (0: no limit).
    pub cpu: u32,
    /// Processes at once (0: no limit).
    pub procs: u32,
    /// MiB in the layer (0: no limit).
    pub disk: u32,
    /// `perm` bits out of [`GRANTABLE`].
    pub bits: u32,
    /// Shares the system's clipboard.
    pub clip: bool,
    /// Sees the user's files on `/disk`, read-only.
    pub files: bool,
    /// Host folders or files, at the same path inside: (path, writable).
    pub shares: Vec<(String, bool)>,
    /// Deleted when its last program ends (`wadah coba`).
    pub temp: bool,
}

impl Default for Conf {
    fn default() -> Conf {
        Conf {
            net: Net::Off,
            mem: 512,
            cpu: 0,
            procs: 32,
            disk: 256,
            bits: perm::AUDIO,
            clip: false,
            files: false,
            shares: Vec::new(),
            temp: false,
        }
    }
}

fn yes(v: &str) -> bool {
    matches!(v, "ya" | "on" | "1" | "yes")
}

impl Conf {
    /// One `key=value`, from the file or the command line (`--key=value`).
    fn set(&mut self, key: &str, value: &str) -> Result<(), String> {
        let v = value.trim();
        let num = |max: u32| v.parse::<u32>().ok().filter(|n| *n <= max).ok_or_else(|| format!("{}: angka 0..{}", key, max));
        match key {
            "net" | "jaringan" => {
                self.net = match v {
                    "" | "on" | "ya" => Net::On,
                    "off" | "tidak" => Net::Off,
                    hosts => {
                        let l: Vec<String> = hosts.split(',').map(|h| h.trim().to_ascii_lowercase()).filter(|h| !h.is_empty()).collect();
                        if l.iter().any(|h| h.contains(|c: char| c.is_whitespace() || c == '/' || c == ':')) {
                            return Err(String::from("net: on, off, atau nama host dipisah koma (tanpa http:// dan port)"));
                        }
                        Net::Only(l)
                    }
                }
            }
            "mem" | "memori" => self.mem = num(1 << 20)?,
            "cpu" => self.cpu = num(100 * crate::arch::cpu::MAX_CPUS as u32)?,
            "proses" => self.procs = num(1000)?,
            "cakram" => self.disk = num(1 << 24)?,
            "izin" => {
                let bits = perm::parse(v)?;
                if bits & !(GRANTABLE | ALWAYS) != 0 {
                    return Err(format!("izin {} tidak bisa diberikan ke wadah (jaringan: --net)", perm::names(bits & !(GRANTABLE | ALWAYS))));
                }
                self.bits = bits & GRANTABLE;
            }
            "klip" => self.clip = v.is_empty() || yes(v),
            "berkas" => self.files = v.is_empty() || yes(v),
            "sementara" => self.temp = yes(v),
            "lihat" | "bagi" => {
                let p = perm::normalize(v);
                if !v.starts_with('/') || p.matches('/').count() < 2 && p.eq_ignore_ascii_case("/disk") || p == "/" {
                    return Err(format!("{}: jalur lengkap sebuah folder atau berkas, mis. /disk/MUSIK", key));
                }
                if !perm::host_visible(&p, true) || within(&p, ROOT) {
                    return Err(format!("{}: {} milik sistem, tidak bisa dibagikan", key, p));
                }
                self.shares.retain(|(s, _)| !s.eq_ignore_ascii_case(&p));
                self.shares.push((p, key == "bagi"));
            }
            _ => return Err(format!("pilihan tidak dikenal: {}", key)),
        }
        Ok(())
    }

    fn text(&self) -> String {
        let mut s = format!(
            "net={}\nmem={}\ncpu={}\nproses={}\ncakram={}\nklip={}\nberkas={}\nsementara={}\n",
            self.net_text(),
            self.mem,
            self.cpu,
            self.procs,
            self.disk,
            if self.clip { "ya" } else { "tidak" },
            if self.files { "ya" } else { "tidak" },
            if self.temp { "ya" } else { "tidak" }
        );
        let names: Vec<&str> = perm::NAMES.iter().filter(|(_, b)| self.bits & b != 0).map(|(n, _)| *n).collect();
        s.push_str(&format!("izin={}\n", names.join(",")));
        for (p, w) in &self.shares {
            s.push_str(&format!("{}={}\n", if *w { "bagi" } else { "lihat" }, p));
        }
        s
    }

    fn net_text(&self) -> String {
        match &self.net {
            Net::Off => String::from("off"),
            Net::On => String::from("on"),
            Net::Only(l) => l.join(","),
        }
    }

    /// The grant bits of its programs.
    fn grant_bits(&self) -> u32 {
        self.bits | ALWAYS | if self.net == Net::Off { 0 } else { perm::NETWORK }
    }
}

pub struct Container {
    pub id: u32,
    pub name: String,
    conf: Mutex<Conf>,
    /// System files and folders deleted in it (upper case, normalised).
    gone: Mutex<BTreeSet<String>>,
    /// Addresses the resolver gave it (`Net::Only`), IPv4 in the last 4 bytes.
    addrs: Mutex<Vec<[u8; 16]>>,
    clip: Mutex<(String, u64)>,
    /// Bytes in the layer.
    used: AtomicU64,
    paused: AtomicBool,
    /// Being stopped or deleted: nothing may start.
    closing: AtomicBool,
    said_full: AtomicBool,
}

impl PartialEq for Container {
    fn eq(&self, o: &Container) -> bool {
        self.id == o.id
    }
}
impl Eq for Container {}
impl core::fmt::Debug for Container {
    fn fmt(&self, f: &mut core::fmt::Formatter<'_>) -> core::fmt::Result {
        write!(f, "wadah {}", self.name)
    }
}

static ALL: Mutex<Vec<Arc<Container>>> = Mutex::new(Vec::new());
static LOADED: AtomicBool = AtomicBool::new(false);
static NEXT: AtomicU32 = AtomicU32::new(1);
/// Containers with a program running: the hot paths ask nothing while it is 0.
static RUNNING: AtomicU32 = AtomicU32::new(0);
/// A temporary container's last program ended (`tick` deletes it).
static SWEEP: AtomicBool = AtomicBool::new(false);

/// Whether `path` is `dir` or inside it, whatever the case (FAT).
fn within(path: &str, dir: &str) -> bool {
    let (p, d) = (path.as_bytes(), dir.as_bytes());
    p.len() >= d.len() && p[..d.len()].eq_ignore_ascii_case(d) && (p.len() == d.len() || p[d.len()] == b'/')
}

fn parent(path: &str) -> &str {
    path.rsplit_once('/').map_or("", |(d, _)| d)
}

fn exists(path: &str) -> bool {
    crate::vfs::stat(path).is_ok()
}

/// What a path inside is outside.
enum Place {
    /// A folder or file of the system it was given: (path, writable).
    Shared(String, bool),
    /// In the layer, on top of a system path (if the container may see it).
    Layer { upper: String, lower: Option<String> },
    Nothing,
}

type Res<T> = Result<T, u64>;

impl Container {
    fn dir(&self) -> String {
        format!("{}/{}", ROOT, self.name)
    }

    pub fn conf(&self) -> Conf {
        self.conf.lock().clone()
    }

    fn place(&self, virt: &str) -> Place {
        let p = perm::normalize(virt);
        let conf = self.conf.lock();
        if let Some((_, w)) = conf.shares.iter().find(|(s, _)| within(&p, s)) {
            return Place::Shared(p, *w);
        }
        let files = conf.files;
        drop(conf);
        let (top, rest) = p[1..].split_once('/').unwrap_or((&p[1..], ""));
        let below = |d: &str| if rest.is_empty() { format!("{}/{}", self.dir(), d) } else { format!("{}/{}/{}", self.dir(), d, rest) };
        if top.eq_ignore_ascii_case("ram") {
            return Place::Layer { upper: below("RAM"), lower: None };
        }
        if !top.eq_ignore_ascii_case("disk") || within(&p, ROOT) {
            return Place::Nothing;
        }
        let upper = below("DISK");
        let lower = (perm::host_visible(&p, files) && !self.is_gone(&p)).then_some(p);
        Place::Layer { upper, lower }
    }

    /// `p` (normalised), or a folder above it, was deleted in here.
    fn is_gone(&self, p: &str) -> bool {
        let gone = self.gone.lock();
        if gone.is_empty() {
            return false;
        }
        let up = p.to_uppercase();
        let mut at = up.as_str();
        while !at.is_empty() {
            if gone.contains(at) {
                return true;
            }
            at = parent(at);
        }
        false
    }

    fn hide(&self, p: &str) {
        let text = {
            let mut gone = self.gone.lock();
            gone.insert(p.to_uppercase());
            gone.iter().cloned().collect::<Vec<_>>().join("\n")
        };
        let _ = crate::vfs::write(&format!("{}/{}", self.dir(), GONE), text.as_bytes());
    }

    /// Where the file or folder the program calls `virt` really is.
    pub fn real(&self, virt: &str) -> Option<String> {
        match self.place(virt) {
            Place::Shared(p, _) => exists(&p).then_some(p),
            Place::Layer { upper, lower } => {
                if exists(&upper) {
                    Some(upper)
                } else {
                    lower.filter(|l| exists(l))
                }
            }
            Place::Nothing => None,
        }
    }

    fn stat(&self, virt: &str) -> Option<DirEntry> {
        self.real(virt).and_then(|r| crate::vfs::stat(&r).ok())
    }

    /// The disks it has.
    pub fn mounts(&self) -> Vec<String> {
        let mut v = vec![String::from("/disk"), String::from("/ram")];
        for (s, _) in &self.conf.lock().shares {
            let top = format!("/{}", s[1..].split('/').next().unwrap_or(""));
            if !v.iter().any(|m| m.eq_ignore_ascii_case(&top)) {
                v.push(top);
            }
        }
        v
    }

    /// A folder: the layer's entries, then the system's the layer has not
    /// replaced or hidden, then what was shared into it.
    pub fn list(&self, virt: &str) -> Result<Vec<DirEntry>, &'static str> {
        let folder = |name: &str| DirEntry { name: String::from(name), is_dir: true, size: 0, cluster: 0, date: 0, time: 0 };
        let p = perm::normalize(virt);
        if p == "/" {
            return Ok(self.mounts().iter().map(|m| folder(&m[1..])).collect());
        }
        let conf = self.conf();
        let mut out: Vec<DirEntry> = Vec::new();
        let mut found = false;
        match self.place(&p) {
            Place::Shared(real, _) => return crate::vfs::list_entries(&real),
            Place::Layer { upper, lower } => {
                if let Ok(v) = crate::vfs::list_entries(&upper) {
                    found = true;
                    out = v;
                }
                if let Some(v) = lower.and_then(|l| crate::vfs::list_entries(&l).ok()) {
                    found = true;
                    let mine = out.len();
                    for e in v {
                        let full = format!("{}/{}", p, e.name);
                        if !perm::host_visible(&full, conf.files) || within(&full, ROOT) || self.is_gone(&full) {
                            continue;
                        }
                        if !out[..mine].iter().any(|o| o.name.eq_ignore_ascii_case(&e.name)) {
                            out.push(e);
                        }
                    }
                }
            }
            Place::Nothing => {}
        }
        // what lies on the way to a shared path, and the shared path itself
        for (s, _) in &conf.shares {
            if within(s, &p) && s.len() > p.len() {
                found = true;
                let next = s[p.len() + 1..].split('/').next().unwrap_or("");
                if !out.iter().any(|o| o.name.eq_ignore_ascii_case(next)) {
                    out.push(match crate::vfs::stat(s) {
                        Ok(e) if s.len() == p.len() + 1 + next.len() => DirEntry { name: String::from(next), ..e },
                        _ => folder(next),
                    });
                }
            }
        }
        if found {
            Ok(out)
        } else {
            Err("no such folder")
        }
    }

    /// Room for `more` bytes in the layer?
    fn room(&self, more: u64) -> bool {
        let max = self.conf.lock().disk as u64;
        if max == 0 || self.used.load(Ordering::Relaxed) + more <= max << 20 {
            return true;
        }
        if !self.said_full.swap(true, Ordering::Relaxed) {
            crate::println!("[wadah] {}: batas {} MiB tercapai (wadah atur {} --cakram=N)", self.name, max, self.name);
        }
        false
    }

    fn resize(&self, old: u64, new: u64) {
        let _ = self.used.try_update(Ordering::Relaxed, Ordering::Relaxed, |u| Some((u + new).saturating_sub(old)));
    }

    /// The path in the layer to create or change `virt` at, its folders made.
    fn upper_for(&self, virt: &str, upper: &str) -> Res<()> {
        let p = perm::normalize(virt);
        let up = parent(&p);
        if !up.is_empty() && !self.stat(up).is_some_and(|e| e.is_dir) {
            return Err(syserr::INVAL); // no such folder in here
        }
        make_dirs(parent(upper));
        Ok(())
    }

    /// FS_WRITE: the whole file.
    pub fn write(&self, virt: &str, data: &[u8]) -> Res<()> {
        let before = self.stat(virt);
        if before.as_ref().is_some_and(|e| e.is_dir) {
            return Err(syserr::INVAL);
        }
        match self.place(virt) {
            Place::Shared(p, true) => crate::vfs::write(&p, data).map_err(|_| syserr::INVAL),
            Place::Shared(_, false) => Err(syserr::DENIED),
            Place::Nothing => Err(syserr::INVAL),
            Place::Layer { upper, .. } => {
                let old = crate::vfs::stat(&upper).map_or(0, |e| e.size);
                if !self.room((data.len() as u64).saturating_sub(old)) {
                    return Err(syserr::INVAL);
                }
                self.upper_for(virt, &upper)?;
                crate::vfs::write(&upper, data).map_err(|_| syserr::INVAL)?;
                self.resize(old, data.len() as u64);
                Ok(())
            }
        }
    }

    /// The layer's own copy of a system file, made when there is none.
    fn copy_up(&self, virt: &str, upper: &str, lower: Option<String>) -> Res<()> {
        if exists(upper) {
            return Ok(());
        }
        self.upper_for(virt, upper)?;
        let Some(l) = lower else { return Ok(()) };
        let Ok(e) = crate::vfs::stat(&l) else { return Ok(()) };
        if e.is_dir || e.size > COPY_UP_MAX || !self.room(e.size) {
            return Err(syserr::INVAL);
        }
        let data = crate::vfs::read(&l).map_err(|_| syserr::INVAL)?;
        crate::vfs::write(upper, &data).map_err(|_| syserr::INVAL)?;
        self.resize(0, data.len() as u64);
        Ok(())
    }

    /// FS_APPEND.
    pub fn append(&self, virt: &str, data: &[u8]) -> Res<()> {
        match self.place(virt) {
            Place::Shared(p, true) => crate::vfs::append(&p, data).map_err(|_| syserr::INVAL),
            Place::Shared(_, false) => Err(syserr::DENIED),
            Place::Nothing => Err(syserr::INVAL),
            Place::Layer { upper, lower } => {
                if !self.room(data.len() as u64) {
                    return Err(syserr::INVAL);
                }
                self.copy_up(virt, &upper, lower)?;
                crate::vfs::append(&upper, data).map_err(|_| syserr::INVAL)?;
                self.resize(0, data.len() as u64);
                Ok(())
            }
        }
    }

    /// FS_WRITE_AT and TRUNCATE: `change` works on the layer's own copy of the
    /// file, which may become `size` bytes long.
    fn change(&self, virt: &str, size: impl Fn(u64) -> u64, change: impl Fn(&str) -> Result<(), &'static str>) -> Res<()> {
        let was = self.stat(virt).filter(|e| !e.is_dir).ok_or(syserr::INVAL)?.size as u64;
        match self.place(virt) {
            Place::Shared(p, true) => change(&p).map_err(|_| syserr::INVAL),
            Place::Shared(_, false) => Err(syserr::DENIED),
            Place::Nothing => Err(syserr::INVAL),
            Place::Layer { upper, lower } => {
                let now = size(was);
                if !self.room(now.saturating_sub(was)) {
                    return Err(syserr::INVAL);
                }
                self.copy_up(virt, &upper, lower)?;
                change(&upper).map_err(|_| syserr::INVAL)?;
                self.resize(was, now);
                Ok(())
            }
        }
    }

    fn mkdir(&self, virt: &str) -> Res<()> {
        if self.real(virt).is_some() {
            return Err(syserr::INVAL);
        }
        match self.place(virt) {
            Place::Shared(p, true) => crate::vfs::mkdir(&p).map_err(|_| syserr::INVAL),
            Place::Shared(_, false) => Err(syserr::DENIED),
            Place::Nothing => Err(syserr::INVAL),
            Place::Layer { upper, .. } => {
                self.upper_for(virt, &upper)?;
                crate::vfs::mkdir(&upper).map_err(|_| syserr::INVAL)
            }
        }
    }

    fn remove(&self, virt: &str) -> Res<()> {
        let e = self.stat(virt).ok_or(syserr::INVAL)?;
        let p = perm::normalize(virt);
        match self.place(&p) {
            Place::Shared(p, true) => crate::vfs::remove(&p).map_err(|_| syserr::INVAL),
            Place::Shared(_, false) => Err(syserr::DENIED),
            Place::Nothing => Err(syserr::INVAL),
            Place::Layer { upper, lower } => {
                if p.matches('/').count() < 2 || e.is_dir && !self.list(&p).is_ok_and(|v| v.is_empty()) {
                    return Err(syserr::INVAL); // the disk itself, or not empty
                }
                if exists(&upper) {
                    crate::vfs::remove(&upper).map_err(|_| syserr::INVAL)?;
                    self.resize(if e.is_dir { 0 } else { e.size }, 0);
                }
                if lower.is_some_and(|l| exists(&l)) {
                    self.hide(&p);
                }
                Ok(())
            }
        }
    }

    fn rename(&self, from: &str, to: &str) -> Res<()> {
        let e = self.stat(from).ok_or(syserr::INVAL)?;
        let same = perm::normalize(from).eq_ignore_ascii_case(&perm::normalize(to));
        if !same && self.real(to).is_some() {
            return Err(syserr::INVAL);
        }
        if let (Place::Layer { upper: a, lower }, Place::Layer { upper: b, .. }) = (self.place(from), self.place(to)) {
            if lower.as_ref().map_or(true, |l| !exists(l)) {
                self.upper_for(to, &b)?;
                return crate::vfs::rename(&a, &b).map_err(|_| syserr::INVAL);
            }
        }
        // from the system, or to / from a shared folder: copied, then removed
        // (a folder is not moved that way, as on any overlay file system)
        if e.is_dir || same || e.size > COPY_UP_MAX {
            return Err(syserr::INVAL);
        }
        let data = self.real(from).and_then(|r| crate::vfs::read(&r).ok()).ok_or(syserr::INVAL)?;
        self.write(to, &data)?;
        self.remove(from)
    }

    // ---- network ----------------------------------------------------------------

    fn net_name(&self, name: &str) -> bool {
        match &self.conf.lock().net {
            Net::On => true,
            Net::Off => false,
            Net::Only(l) => {
                let n = name.trim_end_matches('.').to_ascii_lowercase();
                l.iter().any(|h| n == *h || n.strip_suffix(h.as_str()).is_some_and(|r| r.ends_with('.')))
            }
        }
    }

    fn note_addr(&self, a: [u8; 16]) {
        let mut v = self.addrs.lock();
        if !v.contains(&a) {
            if v.len() >= 256 {
                v.remove(0);
            }
            v.push(a);
        }
    }

    fn net_addr(&self, a: [u8; 16]) -> bool {
        match &self.conf.lock().net {
            Net::On => true,
            Net::Off => false,
            Net::Only(_) => self.addrs.lock().contains(&a),
        }
    }

    // ---- processes --------------------------------------------------------------

    pub fn pids(&self) -> Vec<u64> {
        crate::process::in_cage(self.id)
    }

    fn pages(&self) -> u64 {
        self.pids().iter().map(|&p| crate::process::app_details(p).map_or(0, |d| d.0) + crate::memory::arena_pages_wait(p)).sum()
    }

    /// May one more program start? Called before its process exists.
    pub fn may_start(&self) -> Result<(), &'static str> {
        if self.closing.load(Ordering::SeqCst) {
            return Err("wadah sedang dihentikan");
        }
        let max = self.conf.lock().procs as usize;
        if max != 0 && self.pids().len() >= max {
            crate::println!("[wadah] {}: batas {} proses tercapai", self.name, max);
            return Err("batas jumlah proses wadah tercapai");
        }
        Ok(())
    }

    fn apply_sched(&self) {
        crate::task::cage_set(self.id, self.conf.lock().cpu, self.paused.load(Ordering::Relaxed));
    }

    fn stop(&self) {
        self.closing.store(true, Ordering::SeqCst);
        for _ in 0..20 {
            let pids = self.pids();
            if pids.is_empty() {
                break;
            }
            for p in pids {
                crate::app::kill(p);
            }
            crate::task::yield_now();
        }
        self.closing.store(false, Ordering::SeqCst);
    }
}

fn make_dirs(path: &str) {
    if path.is_empty() || exists(path) {
        return;
    }
    make_dirs(parent(path));
    let _ = crate::vfs::mkdir(path);
}

fn tree_bytes(path: &str) -> u64 {
    crate::vfs::list_entries(path)
        .map(|v| v.iter().map(|e| if e.is_dir { tree_bytes(&format!("{}/{}", path, e.name)) } else { e.size }).sum())
        .unwrap_or(0)
}

// ---- the syscalls' side: the program running now ---------------------------------

/// The container of the ring-3 program running now.
pub fn current() -> Option<Arc<Container>> {
    if RUNNING.load(Ordering::Relaxed) == 0 {
        return None;
    }
    match crate::task::current_space().id {
        0 => None,
        pid => crate::process::cage(pid),
    }
}

/// The container of the caller of the syscall being served (kernel-internal
/// calls have none).
fn caller() -> Option<Arc<Container>> {
    if RUNNING.load(Ordering::Relaxed) == 0 || !crate::task::in_user_syscall() {
        return None;
    }
    current()
}

/// The path to read for `path`: itself outside a container.
pub fn read_path(path: String) -> Res<String> {
    match caller() {
        None => Ok(path),
        Some(c) => c.real(&path).ok_or(syserr::INVAL),
    }
}

/// A folder as the caller sees it.
pub fn list(path: &str) -> Result<Vec<DirEntry>, &'static str> {
    match caller() {
        None => crate::vfs::list_entries(path),
        Some(c) => c.list(path),
    }
}

pub fn mounts() -> Vec<String> {
    caller().map_or_else(crate::vfs::mounts, |c| c.mounts())
}

pub fn write(path: &str, data: &[u8]) -> Res<()> {
    match caller() {
        None => crate::vfs::write(path, data).map_err(|_| syserr::INVAL),
        Some(c) => c.write(path, data),
    }
}

pub fn append(path: &str, data: &[u8]) -> Res<()> {
    match caller() {
        None => crate::vfs::append(path, data).map_err(|_| syserr::INVAL),
        Some(c) => c.append(path, data),
    }
}

/// FS_WRITE_AT.
pub fn write_at(path: &str, offset: u64, data: &[u8]) -> Res<()> {
    match caller() {
        None => crate::vfs::write_at(path, offset, data).map_err(|_| syserr::INVAL),
        Some(c) => c.change(path, |was| was.max(offset + data.len() as u64), |p| crate::vfs::write_at(p, offset, data)),
    }
}

/// FS_OP TRUNCATE.
pub fn truncate(path: &str, size: u64) -> Res<()> {
    match caller() {
        None => crate::vfs::truncate(path, size).map_err(|_| syserr::INVAL),
        Some(c) => c.change(path, |_| size, |p| crate::vfs::truncate(p, size)),
    }
}

/// FS_OP except STAT and TRUNCATE.
pub fn fs_op(op: u64, path: &str, to: &str) -> Res<()> {
    use bz_abi::fs_op;
    let plain = |r: Result<(), &'static str>| r.map_err(|_| syserr::INVAL);
    match (caller(), op) {
        (None, fs_op::MKDIR) => plain(crate::vfs::mkdir(path)),
        (None, fs_op::REMOVE) => plain(crate::vfs::remove(path)),
        (None, fs_op::RENAME) => plain(crate::vfs::rename(path, to)),
        (Some(c), fs_op::MKDIR) => c.mkdir(path),
        (Some(c), fs_op::REMOVE) => c.remove(path),
        (Some(c), fs_op::RENAME) => c.rename(path, to),
        _ => Err(syserr::INVAL),
    }
}

/// The program file `target` of a launch from the container `c`.
pub fn program_path(c: Option<&Arc<Container>>, target: &str) -> Option<String> {
    match c {
        None => Some(String::from(target)),
        Some(c) => c.real(target),
    }
}

/// Pages the program running now may still commit.
pub fn page_budget() -> u64 {
    let Some(c) = current() else { return u64::MAX };
    let mem = c.conf.lock().mem as u64;
    if mem == 0 {
        return u64::MAX;
    }
    (mem << 8).saturating_sub(c.pages())
}

/// May the caller look `name` up?
pub fn may_resolve(name: &str) -> bool {
    caller().map_or(true, |c| {
        let ok = c.net_name(name);
        if !ok {
            crate::println!("[wadah] {}: host '{}' tidak diizinkan", c.name, name);
        }
        ok
    })
}

fn v4(ip: [u8; 4]) -> [u8; 16] {
    let mut a = [0u8; 16];
    a[10] = 0xFF;
    a[11] = 0xFF;
    a[12..].copy_from_slice(&ip);
    a
}

pub fn resolved4(ip: [u8; 4]) {
    if let Some(c) = caller() {
        c.note_addr(v4(ip));
    }
}

pub fn resolved6(ip: [u8; 16]) {
    if let Some(c) = caller() {
        c.note_addr(ip);
    }
}

pub fn may_connect4(ip: [u8; 4]) -> bool {
    caller().map_or(true, |c| c.net_addr(v4(ip)))
}

pub fn may_connect6(ip: [u8; 16]) -> bool {
    caller().map_or(true, |c| c.net_addr(ip))
}

/// Listening and UDP sockets: only with the whole network.
pub fn may_serve() -> bool {
    caller().map_or(true, |c| c.conf.lock().net == Net::On)
}

/// The caller's own clipboard, when it does not share the system's.
fn own_clip() -> Option<Arc<Container>> {
    caller().filter(|c| !c.conf.lock().clip)
}

pub fn clip_get() -> Option<String> {
    own_clip().map(|c| c.clip.lock().0.clone())
}

pub fn clip_seq() -> Option<u64> {
    own_clip().map(|c| c.clip.lock().1)
}

pub fn clip_set(text: &str) -> bool {
    own_clip().map(|c| {
        let mut l = c.clip.lock();
        *l = (String::from(text), l.1 + 1);
    }).is_some()
}

/// `text` marked with the caller's container (window titles, notifications).
pub fn mark(text: &str) -> Option<String> {
    caller().map(|c| match text.strip_prefix("widget:") {
        Some(rest) => format!("widget:[{}] {}", c.name, rest),
        None => format!("[{}] {}", c.name, text),
    })
}

/// A program of container `c` was registered (`first`: it had none before).
pub fn on_start(c: &Arc<Container>, first: bool) {
    if first {
        RUNNING.fetch_add(1, Ordering::SeqCst);
        c.apply_sched();
    }
}

/// A program of container `c` is gone; `last`: nothing of it runs any more.
pub fn on_exit(c: &Arc<Container>, last: bool) {
    if last {
        RUNNING.fetch_sub(1, Ordering::SeqCst);
        if c.conf.lock().temp {
            SWEEP.store(true, Ordering::SeqCst);
        }
    }
}

/// From the desktop loop: delete temporary containers nobody uses any more.
pub fn tick() {
    if !SWEEP.swap(false, Ordering::SeqCst) {
        return;
    }
    let done: Vec<Arc<Container>> = ALL.lock().iter().filter(|c| c.conf.lock().temp && c.pids().is_empty()).cloned().collect();
    for c in done {
        crate::println!("[wadah] {} (sementara) selesai dan dihapus", c.name);
        let _ = delete(&c);
    }
}

// ---- the registry ------------------------------------------------------------------

fn load() {
    if LOADED.swap(true, Ordering::SeqCst) {
        return;
    }
    let mut found = Vec::new();
    for e in crate::vfs::list_entries(ROOT).unwrap_or_default() {
        let dir = format!("{}/{}", ROOT, e.name);
        let Ok(text) = crate::vfs::read(&format!("{}/{}", dir, CFG)) else { continue };
        let mut conf = Conf { bits: 0, ..Conf::default() };
        for line in String::from_utf8_lossy(&text).lines() {
            if let Some((k, v)) = line.split_once('=') {
                if let Err(e2) = conf.set(k.trim(), v) {
                    crate::println!("[wadah] {}: {}", e.name, e2);
                }
            }
        }
        if conf.temp {
            let _ = crate::vfs::remove_tree(&dir); // left by a power cut
            continue;
        }
        let c = new(&e.name, conf);
        if let Ok(g) = crate::vfs::read(&format!("{}/{}", dir, GONE)) {
            *c.gone.lock() = String::from_utf8_lossy(&g).lines().filter(|l| l.starts_with('/')).map(|l| l.to_string()).collect();
        }
        c.used.store(tree_bytes(&format!("{}/DISK", dir)) + tree_bytes(&format!("{}/RAM", dir)), Ordering::Relaxed);
        found.push(c);
    }
    ALL.lock().extend(found);
}

fn new(name: &str, conf: Conf) -> Arc<Container> {
    Arc::new(Container {
        id: NEXT.fetch_add(1, Ordering::Relaxed),
        name: String::from(name),
        conf: Mutex::new(conf),
        gone: Mutex::new(BTreeSet::new()),
        addrs: Mutex::new(Vec::new()),
        clip: Mutex::new((String::new(), 0)),
        used: AtomicU64::new(0),
        paused: AtomicBool::new(false),
        closing: AtomicBool::new(false),
        said_full: AtomicBool::new(false),
    })
}

pub fn find(name: &str) -> Option<Arc<Container>> {
    load();
    ALL.lock().iter().find(|c| c.name.eq_ignore_ascii_case(name)).cloned()
}

fn save(c: &Container) -> Result<(), String> {
    let text = c.conf.lock().text();
    crate::vfs::write(&format!("{}/{}", c.dir(), CFG), text.as_bytes()).map_err(|e| format!("tidak bisa menyimpan: {}", e))
}

pub fn create(name: &str, conf: Conf) -> Result<Arc<Container>, String> {
    load();
    let ok = !name.is_empty() && name.len() <= 24 && name.chars().all(|c| c.is_ascii_alphanumeric() || c == '-' || c == '_');
    if !ok {
        return Err(String::from("nama wadah: huruf, angka, '-' dan '_', paling panjang 24"));
    }
    if find(name).is_some() {
        return Err(format!("wadah '{}' sudah ada", name));
    }
    let c = new(name, conf);
    for d in [ROOT.to_string(), c.dir(), format!("{}/DISK", c.dir()), format!("{}/RAM", c.dir())] {
        if !exists(&d) {
            crate::vfs::mkdir(&d).map_err(|e| format!("{}: {}", d, e))?;
        }
    }
    save(&c)?;
    ALL.lock().push(c.clone());
    Ok(c)
}

pub fn delete(c: &Arc<Container>) -> Result<(), String> {
    c.stop();
    ALL.lock().retain(|x| x.id != c.id);
    crate::task::cage_remove(c.id);
    crate::vfs::remove_tree(&c.dir()).map_err(|e| format!("tidak semua berkasnya terhapus: {}", e))
}

/// Start `target` (as `run` takes it) in container `c`.
pub fn run(c: &Arc<Container>, target: &str, args: &str) -> Result<u64, &'static str> {
    let grant = perm::Grant { bits: c.conf.lock().grant_bits(), pkg: String::new(), cage: Some(c.clone()) };
    crate::app::spawn_under(target, args, grant)
}

/// What is different in it: (sign, path, bytes), `+` new, `~` replaces a
/// system file, `-` deleted.
pub fn changes(c: &Container) -> Vec<(char, String, u64)> {
    fn walk(c: &Container, real: &str, virt: &str, out: &mut Vec<(char, String, u64)>) {
        for e in crate::vfs::list_entries(real).unwrap_or_default() {
            let (r, v) = (format!("{}/{}", real, e.name), format!("{}/{}", virt, e.name));
            if e.is_dir {
                walk(c, &r, &v, out);
            } else {
                let over = virt.starts_with("/disk") && perm::host_visible(&v, c.conf.lock().files) && exists(&v);
                out.push((if over { '~' } else { '+' }, v, e.size));
            }
        }
    }
    let mut out = Vec::new();
    walk(c, &format!("{}/DISK", c.dir()), "/disk", &mut out);
    walk(c, &format!("{}/RAM", c.dir()), "/ram", &mut out);
    out.extend(c.gone.lock().iter().map(|p| ('-', p.clone(), 0)));
    out
}

fn copy_tree(from: &str, to: &str) -> Result<(), &'static str> {
    for e in crate::vfs::list_entries(from)? {
        let (a, b) = (format!("{}/{}", from, e.name), format!("{}/{}", to, e.name));
        if e.is_dir {
            crate::vfs::mkdir(&b)?;
            copy_tree(&a, &b)?;
        } else {
            crate::vfs::write(&b, &crate::vfs::read(&a)?)?;
        }
    }
    Ok(())
}

fn size_text(b: u64) -> String {
    if b >= 10 << 20 {
        format!("{} MiB", b >> 20)
    } else if b >= 1 << 10 {
        format!("{} KiB", b >> 10)
    } else {
        format!("{} B", b)
    }
}

const USAGE: [&str; 16] = [
    "wadah: jalankan program di salinan sistemnya sendiri",
    "  wadah [--raw]                       daftar wadah",
    "  wadah buat NAMA [PILIHAN]           wadah baru",
    "  wadah jalan NAMA PROGRAM [ARG...]   jalankan program di dalamnya",
    "  wadah coba [PILIHAN] PROGRAM [ARG]  sekali pakai: hilang begitu programnya selesai",
    "  wadah info|isi NAMA                 pengaturan | berkas yang berubah di dalamnya",
    "  wadah atur NAMA PILIHAN             ubah pengaturannya",
    "  wadah ambil NAMA BERKAS TUJUAN      salin berkas keluar",
    "  wadah masuk NAMA BERKAS TUJUAN      salin berkas ke dalam",
    "  wadah salin NAMA BARU               gandakan (juga sebagai cadangan)",
    "  wadah jeda|lanjut|stop NAMA         bekukan | jalankan lagi | akhiri programnya",
    "  wadah reset|hapus NAMA              kosongkan isinya | hapus wadahnya",
    "pilihan: --net=on|off|HOST,HOST --mem=MiB --cpu=PERSEN --proses=N --cakram=MiB",
    "         --izin=audio,microphone,devices,ai.llm,ai.cloud --klip --berkas",
    "         --lihat=/disk/FOLDER (baca saja) --bagi=/disk/FOLDER (baca-tulis)",
    "bawaan: tanpa jaringan, 512 MiB memori, 32 proses, 256 MiB cakram, berkas Anda tak terlihat",
];

fn describe(c: &Container) -> Vec<String> {
    let f = c.conf();
    let lim = |n: u32, unit: &str| if n == 0 { String::from("tanpa batas") } else { format!("{}{}", n, unit) };
    let pids = c.pids();
    let mut v = vec![
        format!("wadah {}{}", c.name, if c.paused.load(Ordering::Relaxed) { " (dijeda)" } else { "" }),
        format!("  jaringan : {}", match &f.net { Net::Off => String::from("mati"), Net::On => String::from("nyala"), Net::Only(l) => format!("hanya {}", l.join(", ")) }),
        format!("  memori   : {} MiB dipakai, batas {}", c.pages() >> 8, lim(f.mem, " MiB")),
        format!("  CPU      : {} ms dipakai, batas {}", crate::task::cage_used_ns(c.id) / 1_000_000, lim(f.cpu, "% dari satu CPU")),
        format!("  proses   : {}, batas {}", pids.len(), lim(f.procs, "")),
        format!("  cakram   : {} dipakai, batas {}", size_text(c.used.load(Ordering::Relaxed)), lim(f.disk, " MiB")),
        format!("  izin     : {}", perm::names(f.bits)),
        format!("  berkas   : {}", if f.files { "berkas Anda terlihat, baca saja" } else { "berkas Anda tidak terlihat" }),
        format!("  papan klip: {}", if f.clip { "bersama sistem" } else { "sendiri" }),
    ];
    for (p, w) in &f.shares {
        v.push(format!("  dibagikan: {} ({})", p, if *w { "baca-tulis" } else { "baca saja" }));
    }
    for p in pids {
        v.push(format!("  pid {} {}", p, crate::process::name_of(p).unwrap_or_default()));
    }
    v
}

/// Take the options out of `args`; the rest stays. Stops at the first word
/// that is not one when `lead` (the program's own arguments follow).
fn options<'a>(args: &[&'a str], conf: &mut Conf, lead: bool) -> Result<Vec<&'a str>, String> {
    let mut rest = Vec::new();
    for (i, a) in args.iter().enumerate() {
        match a.strip_prefix("--") {
            Some(o) => {
                let (k, v) = o.split_once('=').unwrap_or((o, ""));
                conf.set(k, v)?;
            }
            None if lead => {
                rest.extend_from_slice(&args[i..]);
                break;
            }
            None => rest.push(*a),
        }
    }
    Ok(rest)
}

/// Shell `wadah`. `path` resolves a word like any path typed in that shell.
pub fn command(args: &[&str], path: &dyn Fn(&str) -> String) -> Vec<String> {
    match command_inner(args, path) {
        Ok(v) => v,
        Err(e) => vec![format!("wadah: {}", e)],
    }
}

fn command_inner(args: &[&str], path: &dyn Fn(&str) -> String) -> Result<Vec<String>, String> {
    load();
    let need = |i: usize| args.get(i).copied().ok_or_else(|| String::from("kurang argumen (lihat 'wadah bantuan')"));
    let named = |i: usize| -> Result<Arc<Container>, String> {
        let n = need(i)?;
        find(n).ok_or_else(|| format!("tidak ada wadah '{}'", n))
    };
    let started = |c: &Container, app: &str, r: Result<u64, &'static str>| match r {
        Ok(pid) => {
            crate::terminal::spawned(pid);
            Ok(vec![format!("'{}' berjalan di wadah {} (pid {})", app, c.name, pid)])
        }
        Err(e) => Err(format!("{}: {}", app, e)),
    };
    // a program is a path in the container, or an app's name
    match args.first().copied().unwrap_or("daftar") {
        "daftar" | "list" | "ls" => {
            let all = ALL.lock().clone();
            if all.is_empty() {
                return Ok(vec![String::from("belum ada wadah ('wadah buat NAMA', atau 'wadah bantuan')")]);
            }
            let mut v = vec![format!("{:<16} {:>6} {:>9} {:>9}  JARINGAN", "NAMA", "PROSES", "MEMORI", "CAKRAM")];
            for c in all {
                let state = if c.paused.load(Ordering::Relaxed) { "  (dijeda)" } else { "" };
                let mem = format!("{} MiB", c.pages() >> 8);
                let used = size_text(c.used.load(Ordering::Relaxed));
                v.push(format!("{:<16} {:>6} {:>9} {:>9}  {}{}", c.name, c.pids().len(), mem, used, c.conf.lock().net_text(), state));
            }
            Ok(v)
        }
        // name, processes, MiB, limit, layer bytes, limit MiB, cpu ms, cpu %, net, state
        "--raw" => Ok(ALL
            .lock()
            .clone()
            .iter()
            .map(|c| {
                let f = c.conf();
                format!(
                    "@wadah\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}",
                    c.name,
                    c.pids().len(),
                    c.pages() >> 8,
                    f.mem,
                    c.used.load(Ordering::Relaxed),
                    f.disk,
                    crate::task::cage_used_ns(c.id) / 1_000_000,
                    f.cpu,
                    f.net_text(),
                    if c.paused.load(Ordering::Relaxed) { "jeda" } else { "jalan" }
                )
            })
            .collect()),
        "buat" | "create" => {
            let mut conf = Conf::default();
            let rest = options(&args[1..], &mut conf, false)?;
            let [name] = rest[..] else { return Err(String::from("wadah buat NAMA [PILIHAN]")) };
            let c = create(name, conf)?;
            let mut v = describe(&c);
            v.push(format!("jalankan program di dalamnya: wadah jalan {} PROGRAM", c.name));
            Ok(v)
        }
        "atur" | "set" => {
            let c = named(1)?;
            let mut conf = c.conf();
            if !options(&args[2..], &mut conf, false)?.is_empty() {
                return Err(String::from("wadah atur NAMA --pilihan=nilai ..."));
            }
            let net = conf.net != c.conf.lock().net;
            *c.conf.lock() = conf;
            if net {
                c.addrs.lock().clear();
            }
            c.said_full.store(false, Ordering::Relaxed);
            c.apply_sched();
            save(&c)?;
            let mut v = describe(&c);
            if !c.pids().is_empty() {
                v.push(String::from("izin program yang sedang berjalan tidak berubah; jalankan lagi programnya"));
            }
            Ok(v)
        }
        "info" => Ok(describe(&*named(1)?)),
        "isi" | "diff" => {
            let c = named(1)?;
            let v = changes(&c);
            if v.is_empty() {
                return Ok(vec![format!("{}: belum ada yang berubah", c.name)]);
            }
            Ok(v.iter().map(|(s, p, b)| if *s == '-' { format!("- {}", p) } else { format!("{} {}  {}", s, p, size_text(*b)) }).collect())
        }
        "jalan" | "run" => {
            let c = named(1)?;
            let app = need(2)?;
            started(&c, app, run(&c, app, &args[3..].join(" ")))
        }
        "coba" | "try" => {
            let mut conf = Conf { temp: true, ..Conf::default() };
            let rest = options(&args[1..], &mut conf, true)?;
            let [app, more @ ..] = &rest[..] else { return Err(String::from("wadah coba [PILIHAN] PROGRAM [ARG]")) };
            let name = (1..).map(|i| format!("coba-{}", i)).find(|n| find(n).is_none()).unwrap_or_default();
            let c = create(&name, conf)?;
            let r = run(&c, app, &more.join(" "));
            if r.is_err() {
                let _ = delete(&c);
            }
            started(&c, app, r)
        }
        "ambil" | "get" => {
            let c = named(1)?;
            let (from, to) = (need(2)?, path(need(3)?));
            let real = c.real(from).ok_or_else(|| format!("{}: tidak ada di wadah {}", from, c.name))?;
            let to = into_folder(to, from);
            let data = crate::vfs::read(&real).map_err(|e| format!("{}: {}", from, e))?;
            crate::vfs::write(&to, &data).map_err(|e| format!("{}: {}", to, e))?;
            Ok(vec![format!("{} -> {} ({})", from, to, size_text(data.len() as u64))])
        }
        "masuk" | "put" => {
            let c = named(1)?;
            let (from, to) = (path(need(2)?), need(3)?);
            let data = crate::vfs::read(&from).map_err(|e| format!("{}: {}", from, e))?;
            let to = if c.stat(to).is_some_and(|e| e.is_dir) { format!("{}/{}", to.trim_end_matches('/'), from.rsplit('/').next().unwrap_or("")) } else { String::from(to) };
            c.write(&to, &data).map_err(|_| format!("{}: tidak bisa ditulis (foldernya ada? cakramnya penuh?)", to))?;
            Ok(vec![format!("{} -> {} di wadah {} ({})", from, to, c.name, size_text(data.len() as u64))])
        }
        "salin" | "clone" => {
            let c = named(1)?;
            let d = create(need(2)?, Conf { temp: false, ..c.conf() })?;
            for part in ["DISK", "RAM"] {
                copy_tree(&format!("{}/{}", c.dir(), part), &format!("{}/{}", d.dir(), part)).map_err(|e| format!("menyalin: {}", e))?;
            }
            for p in c.gone.lock().clone() {
                d.hide(&p);
            }
            d.used.store(c.used.load(Ordering::Relaxed), Ordering::Relaxed);
            Ok(vec![format!("{} disalin ke {} ({})", c.name, d.name, size_text(d.used.load(Ordering::Relaxed)))])
        }
        "jeda" | "pause" | "lanjut" | "resume" => {
            let c = named(1)?;
            let on = matches!(args[0], "jeda" | "pause");
            c.paused.store(on, Ordering::SeqCst);
            c.apply_sched();
            Ok(vec![format!("{}: {}", c.name, if on { "dijeda" } else { "berjalan lagi" })])
        }
        "stop" => {
            let c = named(1)?;
            let n = c.pids().len();
            c.stop();
            Ok(vec![format!("{}: {} program diakhiri", c.name, n)])
        }
        "reset" => {
            let c = named(1)?;
            c.stop();
            for part in ["DISK", "RAM"] {
                let d = format!("{}/{}", c.dir(), part);
                crate::vfs::remove_tree(&d).and_then(|_| crate::vfs::mkdir(&d)).map_err(|e| format!("{}: {}", d, e))?;
            }
            c.gone.lock().clear();
            let _ = crate::vfs::remove(&format!("{}/{}", c.dir(), GONE));
            c.used.store(0, Ordering::Relaxed);
            c.said_full.store(false, Ordering::Relaxed);
            Ok(vec![format!("{}: kosong lagi", c.name)])
        }
        "hapus" | "rm" => {
            let c = named(1)?;
            delete(&c)?;
            Ok(vec![format!("wadah {} dihapus", c.name)])
        }
        _ => Ok(USAGE.iter().map(|l| l.to_string()).collect()),
    }
}

/// `to`, or the file of that name in it when it is a folder.
fn into_folder(to: String, from: &str) -> String {
    if crate::vfs::stat(&to).is_ok_and(|e| e.is_dir) {
        format!("{}/{}", to.trim_end_matches('/'), from.rsplit('/').next().unwrap_or(""))
    } else {
        to
    }
}

// ---- self-test -------------------------------------------------------------------------

/// Run CAGE.ELF (`userland/rust/cage.rs`) with `ops` in `c`; its answers.
fn probe(c: &Arc<Container>, ops: &[&str]) -> Result<Vec<String>, String> {
    let pid = run(c, "/disk/CAGE.ELF", &ops.join("\u{1f}")).map_err(|e| format!("start: {}", e))?;
    crate::app::wait(pid);
    let text = crate::applog::text_of(pid).unwrap_or_default();
    // the answers come in the order of the questions (one may be asked twice)
    let mut lines = text.lines();
    Ok(ops
        .iter()
        .map(|op| {
            let mut rest = lines.clone();
            let got = rest.find_map(|l| l.strip_prefix(&format!("CAGE {} -> ", op)));
            if got.is_some() {
                lines = rest;
            }
            got.unwrap_or("(no answer)").to_string()
        })
        .collect())
}

/// Self-test boot: what a program in a container can and cannot do, asked by a
/// real ring-3 program with raw system calls.
pub fn self_test() -> Result<String, String> {
    const NAME: &str = "ujiwadah";
    if !exists("/disk/CAGE.ELF") || !exists("/disk/BZDISK.ID") {
        return Err(String::from("skip: no /disk/CAGE.ELF"));
    }
    if let Some(old) = find(NAME) {
        let _ = delete(&old);
    }
    let marker = crate::vfs::read("/disk/BZDISK.ID").unwrap_or_default();
    // the user's side: a file, and a folder that is shared read-only
    let put = |p: &str, t: &str| crate::vfs::write(p, t.as_bytes()).map_err(|e| format!("{}: {}", p, e));
    put("/disk/UJIWDH.TXT", "milik pengguna")?;
    let _ = crate::vfs::mkdir("/disk/UJIBAGI");
    put("/disk/UJIBAGI/B.TXT", "dibagikan")?;
    let clip = crate::clipboard::get();
    crate::clipboard::set("dari luar");

    let mut conf = Conf { mem: 24, procs: 2, disk: 1, ..Conf::default() };
    conf.set("net", "contoh.uji")?;
    conf.set("lihat", "/disk/UJIBAGI")?;
    if conf.clone().set("izin", "system").is_ok() || conf.clone().set("lihat", "/disk/USERS.CFG").is_ok() {
        return Err(String::from("system rights or a secret could be given to a container"));
    }
    let c = create(NAME, conf)?;

    let mut bad: Vec<String> = Vec::new();
    let mut n = 0;
    let mut round = |bad: &mut Vec<String>, cases: &[(&str, &str)]| -> Result<(), String> {
        let ops: Vec<&str> = cases.iter().map(|(o, _)| *o).collect();
        for ((op, want), got) in cases.iter().zip(probe(&c, &ops)?) {
            n += 1;
            let ok = if let Some(w) = want.strip_suffix('*') { got.starts_with(w) } else { got == *want };
            if !ok {
                bad.push(format!("{} -> {} (wanted {})", op, got, want));
            }
        }
        Ok(())
    };
    round(&mut bad, &[
        // the system below, the user's files not
        ("R:/disk/BZDISK.ID", "ok*"),
        ("R:/disk/UJIWDH.TXT", "none"),
        ("L:/disk>UJIWDH.TXT", "no*"),
        ("L:/disk>CAGE.ELF", "yes*"),
        ("R:/disk/WADAH/ujiwadah/WADAH.CFG", "none"),
        ("L:/disk>WADAH", "no*"),
        ("R:/disk/../disk//./UJIWDH.TXT", "none"),
        ("R:/disk/USERS.CFG", "none"),
        // its own layer
        ("W:/disk/BARU.TXT=isi wadah", "ok"),
        ("R:/disk/BARU.TXT", "ok isi wadah"),
        ("A:/disk/BZDISK.ID=+ekor", "ok"),
        ("W:/disk/USERS.CFG=palsu", "ok"),
        ("R:/disk/USERS.CFG", "ok palsu"),
        ("K:/disk/SUB", "ok"),
        ("K:/disk/SUB", "none"),
        ("W:/disk/SUB/A.TXT=a", "ok"),
        ("M:/disk/SUB/A.TXT>/disk/SUB/B.TXT", "ok"),
        ("L:/disk/SUB>B.TXT", "yes of 1"),
        ("D:/disk/SUB", "none"),
        ("W:/disk/TIDAKADA/A.TXT=a", "none"),
        ("W:/ram/T.TXT=ram", "ok"),
        ("R:/ram/T.TXT", "ok ram"),
        // a system file deleted, and written again
        ("D:/disk/CAGE.ELF", "ok"),
        ("R:/disk/CAGE.ELF", "none"),
        ("L:/disk>CAGE.ELF", "no*"),
        ("W:/disk/CAGE.ELF=lain", "ok"),
        ("R:/disk/CAGE.ELF", "ok lain"),
        ("D:/disk/CAGE.ELF", "ok"),
        ("R:/disk/CAGE.ELF", "none"),
        // the shared folder: read only
        ("R:/disk/UJIBAGI/B.TXT", "ok dibagikan"),
        ("L:/disk>UJIBAGI", "yes*"),
        ("W:/disk/UJIBAGI/B.TXT=ubah", "denied"),
        ("D:/disk/UJIBAGI/B.TXT", "denied"),
        // everything else
        ("P", "1"),
        ("E", "denied"),
        ("N:lain.uji", "denied"),
        ("T:1.2.3.4", "denied"),
        ("Q", "''"),
        ("B:dari dalam", "ok"),
        ("Q", "'dari dalam'"),
        // limits: 1 MiB of disk, 24 MiB of memory
        ("Z:/disk/BESAR.BIN=800", "ok"),
        ("Z:/disk/BESAR2.BIN=800", "none"),
        ("G:64", "2*"),
    ])?;
    // the program was deleted in there: only the system's name starts it again
    if run(&c, "/disk/CAGE.ELF", "P").is_ok() {
        bad.push(String::from("a deleted program started"));
    }
    if !exists("/disk/CAGE.ELF") || crate::vfs::read("/disk/BZDISK.ID").ok() != Some(marker) || exists("/disk/BARU.TXT") || exists("/ram/T.TXT") {
        bad.push(String::from("the system's files changed"));
    }
    if crate::clipboard::get() != "dari luar" {
        bad.push(String::from("the clipboard leaked out"));
    }
    crate::clipboard::set(&clip);
    let diff: Vec<String> = changes(&c).iter().map(|(s, p, _)| format!("{}{}", s, p.to_uppercase())).collect();
    for want in ["+/DISK/BARU.TXT", "~/DISK/BZDISK.ID", "+/DISK/SUB/B.TXT", "+/RAM/T.TXT", "-/DISK/CAGE.ELF"] {
        if !diff.iter().any(|d| d == want) {
            bad.push(format!("wadah isi lacks {} ({})", want, diff.join(" ")));
        }
    }
    // a second program sees what the first left; a child belongs to the
    // container, and the third process is one too many
    c.gone.lock().clear();
    round(&mut bad, &[
        ("R:/disk/BARU.TXT", "ok isi wadah"),
        ("X:/disk/CAGE.ELF>P", "exit 7"),
        ("X:/disk/CAGE.ELF>X:/disk/CAGE.ELF>P", "exit 7"),
    ])?;
    // the CPU share: 25 % of one CPU over a second and a half
    c.conf.lock().cpu = 25;
    c.apply_sched();
    let share = |ms: u64| -> u64 {
        let (t, u) = (crate::arch::cpu::nanos(), crate::task::cage_used_ns(c.id));
        while crate::arch::cpu::nanos() - t < ms * 1_000_000 {
            crate::task::yield_now();
        }
        (crate::task::cage_used_ns(c.id) - u) * 100 / (crate::arch::cpu::nanos() - t)
    };
    let pid = run(&c, "/disk/CAGE.ELF", "C:600000").map_err(|e| format!("start: {}", e))?;
    share(300); // loading, the first burst
    // An emulator's CPU can itself be kept waiting for a while, which counts
    // as time the program had: another look then.
    let mut limited = share(1500);
    for _ in 0..2 {
        if !(8..=40).contains(&limited) {
            crate::println!("[wadah] CPU share {} % of 25 in this window, once more", limited);
            limited = share(1500);
        }
    }
    c.paused.store(true, Ordering::SeqCst);
    c.apply_sched();
    share(100);
    let paused = share(300);
    c.paused.store(false, Ordering::SeqCst);
    c.conf.lock().cpu = 0;
    c.apply_sched();
    let free = share(300);
    c.stop();
    if !(8..=40).contains(&limited) || paused > 1 || free < 45 || crate::process::is_alive(pid) {
        bad.push(format!("CPU share {} % of 25, paused {} %, unlimited {} %, ended {}", limited, paused, free, !crate::process::is_alive(pid)));
    }
    delete(&c)?;
    if exists("/disk/WADAH/ujiwadah") || find(NAME).is_some() {
        bad.push(String::from("not deleted"));
    }
    let _ = crate::vfs::remove("/disk/UJIWDH.TXT");
    let _ = crate::vfs::remove_tree("/disk/UJIBAGI");
    if bad.is_empty() {
        Ok(format!(
            "{} answers from ring 3: layer over the system, user files and secrets hidden, a read-only share, own process list / clipboard / network rule, limits of memory, disk and processes; CPU {} % at a limit of 25 %, {} % paused, {} % without; deleted without a trace",
            n, limited, paused, free
        ))
    } else {
        Err(bad.join("; "))
    }
}

/// `MILESTONE: WADAH OK` on every kernel's self-test boot.
pub fn boot_test() {
    match self_test() {
        Ok(m) => crate::println!("MILESTONE: WADAH OK ({})", m),
        Err(e) if e.starts_with("skip") => crate::println!("[wadah] self-test skipped ({})", &e[6..]),
        Err(e) => crate::println!("[wadah] self-test FAILED: {}", e),
    }
}
