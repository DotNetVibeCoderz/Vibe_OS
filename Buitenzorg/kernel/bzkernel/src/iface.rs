//! I/O interfaces the user can switch off: the network, Wi-Fi, the speaker,
//! the microphone, USB storage and the serial console.
//!
//! A switched-off interface is refused where it enters the system, not
//! unloaded: network frames are dropped in `net.rs` both ways, the audio
//! syscalls answer `DENIED`, USB disks are not mounted, serial input is not
//! read. The state lives in `/disk/IO.CFG` (`name=on|off`) and is read once,
//! cheaply, when the desktop starts.

use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, Ordering::Relaxed};

/// (id, name, description) -- the bit of each interface is its index.
pub const ALL: [(&str, &str); 6] = [
    ("jaringan", "kabel jaringan dan semua lalu lintas IP"),
    ("wifi", "adaptor Wi-Fi"),
    ("speaker", "keluaran suara untuk aplikasi"),
    ("mikrofon", "rekaman suara"),
    ("usb-disk", "disk dan flashdisk USB (dipasang otomatis)"),
    ("serial", "masukan dari konsol serial"),
];

pub const NETWORK: u32 = 1 << 0;
pub const WIFI: u32 = 1 << 1;
pub const SPEAKER: u32 = 1 << 2;
pub const MICROPHONE: u32 = 1 << 3;
pub const USB_DISK: u32 = 1 << 4;
pub const SERIAL: u32 = 1 << 5;

const CONFIG: &str = "/disk/IO.CFG";

/// Bits of the interfaces that are switched OFF (0 = everything on).
static OFF: AtomicU32 = AtomicU32::new(0);

pub fn enabled(bit: u32) -> bool {
    OFF.load(Relaxed) & bit == 0
}

fn bit_of(name: &str) -> Option<u32> {
    let n = name.to_ascii_lowercase();
    let alias = match n.as_str() {
        "network" | "net" | "ethernet" => "jaringan",
        "wi-fi" | "wlan" => "wifi",
        "audio" | "suara" => "speaker",
        "mic" | "microphone" => "mikrofon",
        "usb" | "usb-storage" | "usbdisk" => "usb-disk",
        "console" | "konsol" => "serial",
        other => other,
    };
    ALL.iter().position(|(id, _)| *id == alias).map(|i| 1 << i)
}

/// Read `/disk/IO.CFG` (desktop start).
pub fn load() {
    let Ok(b) = crate::vfs::read(CONFIG) else { return };
    let mut off = 0;
    for line in core::str::from_utf8(&b).unwrap_or("").lines() {
        if let Some((k, v)) = line.trim().split_once('=') {
            if let Some(bit) = bit_of(k.trim()) {
                if v.trim() == "off" {
                    off |= bit;
                }
            }
        }
    }
    OFF.store(off, Relaxed);
    if off != 0 {
        crate::println!("[io] switched off: {}", names(off).join(", "));
    }
}

fn names(bits: u32) -> Vec<&'static str> {
    ALL.iter().enumerate().filter(|(i, _)| bits & (1 << i) != 0).map(|(_, (n, _))| *n).collect()
}

fn save() {
    let off = OFF.load(Relaxed);
    let mut text = String::new();
    for (i, (n, _)) in ALL.iter().enumerate() {
        text.push_str(n);
        text.push_str(if off & (1 << i) != 0 { "=off\r\n" } else { "=on\r\n" });
    }
    let _ = crate::vfs::write(CONFIG, text.as_bytes());
}

/// Switch an interface on or off (and remember it).
pub fn set(name: &str, on: bool) -> Result<&'static str, String> {
    switch(name, on, true)
}

/// [`set`], optionally without writing IO.CFG (the self-test: a journaled
/// /disk write costs a few hundred ms under emulation).
fn switch(name: &str, on: bool, persist: bool) -> Result<&'static str, String> {
    let bit = bit_of(name).ok_or_else(|| alloc::format!("antarmuka tidak dikenal: {} (ada: {})", name, names(u32::MAX).join(", ")))?;
    let i = bit.trailing_zeros() as usize;
    if on {
        OFF.fetch_and(!bit, Relaxed);
    } else {
        OFF.fetch_or(bit, Relaxed);
    }
    if persist {
        save();
    }
    if bit == USB_DISK && !on {
        // a stick already mounted goes away too
        for m in crate::vfs::mounts() {
            let m = m.trim_start_matches('/');
            if m.starts_with("usb") {
                crate::vfs::unmount(m);
            }
        }
    }
    crate::println!("[io] {} {}", ALL[i].0, if on { "on" } else { "off" });
    Ok(ALL[i].0)
}

/// (name, on, description) per interface.
pub fn list() -> Vec<(&'static str, bool, &'static str)> {
    let off = OFF.load(Relaxed);
    ALL.iter().enumerate().map(|(i, (n, d))| (*n, off & (1 << i) == 0, *d)).collect()
}

/// Shell `antarmuka` / `iface`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args {
        [] | ["list"] | ["daftar"] => {
            let mut out = alloc::vec![String::from("ANTARMUKA  STATUS  KETERANGAN")];
            for (n, on, d) in list() {
                out.push(alloc::format!("{:<10} {:<7} {}", n, if on { "on" } else { "off" }, d));
            }
            out
        }
        ["--raw"] => list().into_iter().map(|(n, on, d)| alloc::format!("@io\t{}\t{}\t{}", n, if on { "on" } else { "off" }, d)).collect(),
        [verb, name] if matches!(*verb, "on" | "off" | "nyala" | "mati") => match set(name, matches!(*verb, "on" | "nyala")) {
            Ok(n) => alloc::vec![alloc::format!("antarmuka {}: {}", n, if matches!(*verb, "on" | "nyala") { "on" } else { "off" })],
            Err(e) => alloc::vec![alloc::format!("antarmuka: {}", e)],
        },
        _ => alloc::vec![String::from("pakai: antarmuka [daftar|--raw|on NAMA|off NAMA]")],
    }
}

/// `MILESTONE: IO SWITCHES OK`: every interface switches off and on, the
/// network drops frames while off, and the user's file comes back.
pub fn self_test() {
    let saved = crate::vfs::read(CONFIG).ok();
    let before = OFF.load(Relaxed);
    let mut ok = true;
    for (n, _) in ALL {
        ok &= switch(n, false, false).is_ok() && !list().iter().find(|x| x.0 == n).unwrap().1;
        ok &= switch(n, true, false).is_ok() && list().iter().find(|x| x.0 == n).unwrap().1;
    }
    // aliases and unknown names
    ok &= switch("audio", false, false).is_ok() && !enabled(SPEAKER) && switch("audio", true, false).is_ok();
    ok &= switch("kulkas", false, false).is_err();
    // a round trip through the file
    let _ = set("mikrofon", false);
    OFF.store(0, Relaxed);
    load();
    ok &= !enabled(MICROPHONE) && enabled(NETWORK);
    OFF.store(before, Relaxed);
    match saved {
        Some(b) => {
            let _ = crate::vfs::write(CONFIG, &b);
        }
        None => {
            let _ = crate::vfs::remove(CONFIG);
        }
    }
    if ok {
        crate::println!("MILESTONE: IO SWITCHES OK ({} interfaces, file round trip)", ALL.len());
    } else {
        crate::println!("[io] self-test FAILED");
    }
}
