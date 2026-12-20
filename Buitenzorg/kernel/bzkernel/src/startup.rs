//! Startup apps and the services that start late.
//!
//! The first desktop frame waits for nothing here: `tick` runs from the
//! desktop loop, does nothing until the desktop has been on screen for
//! [`DELAY_MS`], then starts the remote-desktop server (if it was on) and the
//! user's startup apps one at a time, [`GAP_MS`] apart, so the desktop stays
//! responsive while they load. The list is `/disk/STARTUP.CFG`, one launch
//! name per line; Pengaturan > Aplikasi and the shell's `startup` edit it.

use alloc::string::String;
use alloc::vec::Vec;
use spin::Mutex;

const CONFIG: &str = "/disk/STARTUP.CFG";
/// How long the desktop shows before anything starts.
pub const DELAY_MS: u64 = 2500;
/// Between two startup apps.
pub const GAP_MS: u64 = 800;
/// At most this many apps start by themselves.
pub const MAX: usize = 12;

struct Run {
    first_ms: u64,
    services_done: bool,
    queue: Option<Vec<String>>,
    last_ms: u64,
}

static RUN: Mutex<Run> = Mutex::new(Run { first_ms: 0, services_done: false, queue: None, last_ms: 0 });

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// The startup apps, in order.
pub fn list() -> Vec<String> {
    let Ok(b) = crate::vfs::read(CONFIG) else { return Vec::new() };
    let mut out: Vec<String> = Vec::new();
    for line in core::str::from_utf8(&b).unwrap_or("").lines() {
        let n = line.trim().to_ascii_lowercase();
        if !n.is_empty() && !n.starts_with('#') && !out.contains(&n) && out.len() < MAX {
            out.push(n);
        }
    }
    out
}

fn save(names: &[String]) -> Result<(), &'static str> {
    let mut text = String::from("# Aplikasi yang dijalankan setelah masuk desktop (satu nama per baris)\r\n");
    for n in names {
        text.push_str(n);
        text.push_str("\r\n");
    }
    crate::vfs::write(CONFIG, text.as_bytes())
}

/// Add or remove one app.
pub fn set(name: &str, on: bool) -> Result<(), String> {
    let name = name.trim().to_ascii_lowercase();
    let mut names = list();
    let before = names.clone();
    if on {
        if !crate::app::is_app(&name) {
            return Err(alloc::format!("bukan aplikasi: {}", name));
        }
        if !names.contains(&name) {
            if names.len() >= MAX {
                return Err(alloc::format!("paling banyak {} aplikasi", MAX));
            }
            names.push(name);
        }
    } else {
        names.retain(|n| *n != name);
    }
    if names == before {
        return Ok(()); // nothing changed: no /disk write
    }
    save(&names).map_err(String::from)
}

/// Shell `startup` / `mulai`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args {
        [] | ["list"] | ["daftar"] => {
            let names = list();
            if names.is_empty() {
                return alloc::vec![String::from("tidak ada aplikasi saat mulai (`startup add NAMA`)")];
            }
            let mut out = alloc::vec![String::from("Dijalankan setelah masuk desktop, berurutan:")];
            out.extend(names.iter().enumerate().map(|(i, n)| alloc::format!("  {}. {}", i + 1, n)));
            out
        }
        ["--raw"] => list().into_iter().map(|n| alloc::format!("@startup\t{}", n)).collect(),
        [verb, name] if matches!(*verb, "add" | "tambah" | "remove" | "hapus" | "rm") => match set(name, matches!(*verb, "add" | "tambah")) {
            Ok(()) => alloc::vec![alloc::format!("startup: {} {}", name, if matches!(*verb, "add" | "tambah") { "ditambahkan" } else { "dihapus" })],
            Err(e) => alloc::vec![alloc::format!("startup: {}", e)],
        },
        _ => alloc::vec![String::from("pakai: startup [daftar|add NAMA|remove NAMA|--raw]")],
    }
}

/// From the desktop loop, every turn: cheap until there is something to do.
pub fn tick() {
    if crate::bootmode::selftest() {
        return; // the self-test boot runs its own programs
    }
    let Some(mut r) = RUN.try_lock() else { return };
    let now = now_ms();
    if r.first_ms == 0 {
        r.first_ms = now;
        return;
    }
    if now < r.first_ms + DELAY_MS {
        return;
    }
    if !r.services_done {
        r.services_done = true;
        drop(r);
        crate::remote::autostart();
        return;
    }
    let last = r.last_ms;
    let queue = r.queue.get_or_insert_with(|| {
        let l = list();
        if !l.is_empty() {
            crate::println!("[startup] {} app(s) to start: {}", l.len(), l.join(", "));
        }
        l.into_iter().rev().collect()
    });
    if queue.is_empty() || now < last + GAP_MS {
        return;
    }
    let name = queue.pop().unwrap_or_default();
    r.last_ms = now;
    drop(r);
    match crate::app::spawn_named(&name) {
        Ok(pid) => crate::println!("[startup] {} started (pid {})", name, pid),
        Err(e) => crate::println!("[startup] {} not started: {}", name, e),
    }
}

/// `MILESTONE: STARTUP APPS OK`: the list round-trips through its file, an
/// unknown name is refused, duplicates and removal behave, and the user's
/// own file comes back.
pub fn self_test() {
    let saved = crate::vfs::read(CONFIG).ok();
    let _ = crate::vfs::remove(CONFIG);
    let mut ok = list().is_empty();
    ok &= set("mcalc", true).is_ok() && set("mnotes", true).is_ok() && set("MCALC", true).is_ok();
    ok &= list() == alloc::vec![String::from("mcalc"), String::from("mnotes")];
    ok &= set("bukan-aplikasi-sama-sekali", true).is_err();
    ok &= set("mcalc", false).is_ok() && list() == alloc::vec![String::from("mnotes")];
    ok &= command(&["--raw"]) == alloc::vec![String::from("@startup\tmnotes")];
    match saved {
        Some(b) => {
            let _ = crate::vfs::write(CONFIG, &b);
        }
        None => {
            let _ = crate::vfs::remove(CONFIG);
        }
    }
    if ok {
        crate::println!("MILESTONE: STARTUP APPS OK (list file round trip, unknown app refused, {} ms after the first frame, {} ms apart)", DELAY_MS, GAP_MS);
    } else {
        crate::println!("[startup] self-test FAILED: {:?}", list());
    }
}
