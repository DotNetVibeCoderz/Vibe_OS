//! `wifi` on every kernel. The Raspberry Pi 4's CYW43455 has a driver
//! (`platform/virt/cyw43.rs`); on PCs the Intel 8260/8265 scans and joins
//! WPA2/WPA3-Personal networks (`platform/pc/iwlmvm.rs` over `iwlwifi.rs`).
//! Shared here: the power-save and HT/VHT preferences (`wifi hemat|ht`,
//! `/disk/WIFIOPT.CFG`) and the roaming choice (`Roamer`). `wifi pci`
//! lists the PCI network controllers it sees (vendor:device) -- the
//! information a driver for another laptop needs.

use alloc::string::String;
use alloc::vec::Vec;

/// The Wi-Fi adapter this machine has and how far its driver goes:
/// (description, can scan + join).
pub fn adapter() -> Option<(String, bool)> {
    #[cfg(target_arch = "aarch64")]
    {
        crate::platform::virt::cyw43::present().then(|| (String::from("Broadcom CYW43455 (Raspberry Pi)"), true))
    }
    #[cfg(target_arch = "x86_64")]
    {
        let d = crate::pci::scan().into_iter().find(|d| d.class == 0x02 && d.subclass == 0x80)?;
        Some(if crate::iwlwifi::supported(&d) {
            (String::from("Intel Wireless 8265"), true)
        } else {
            (alloc::format!("{:04x}:{:04x} (belum ada driver)", d.vendor_id, d.device_id), false)
        })
    }
    #[cfg(not(any(target_arch = "aarch64", target_arch = "x86_64")))]
    {
        None
    }
}

/// The saved Wi-Fi network ("" = none).
pub fn saved_ssid() -> String {
    #[cfg(target_arch = "aarch64")]
    {
        crate::platform::virt::cyw43::saved_ssid()
    }
    #[cfg(target_arch = "x86_64")]
    {
        crate::iwlmvm::saved_ssid()
    }
    #[cfg(not(any(target_arch = "aarch64", target_arch = "x86_64")))]
    {
        String::new()
    }
}

pub fn command(args: &[&str]) -> Vec<String> {
    #[cfg(target_arch = "aarch64")]
    {
        crate::platform::virt::cyw43::command(args)
    }
    #[cfg(target_arch = "x86_64")]
    {
        if args.first() != Some(&"pci") && crate::iwlmvm::present() {
            return crate::iwlmvm::command(args);
        }
        let mut out = Vec::new();
        let found: Vec<_> = crate::pci::scan().into_iter().filter(|d| d.class == 0x02 && d.subclass == 0x80).collect();
        if found.is_empty() {
            out.push(String::from("wifi: no wireless network controller (PCI class 02/80) found"));
        }
        for d in found {
            let who = match (d.vendor_id, d.device_id) {
                (0x8086, 0x24fd) => "Intel Wireless 8265 (driver: scan + WPA2 join)",
                (0x8086, 0x24f3) => "Intel Wireless 8260",
                (0x8086, 0x095a) | (0x8086, 0x095b) => "Intel Wireless 7265",
                (0x8086, 0x2526) => "Intel Wireless-AC 9260",
                (0x8086, 0x2723) => "Intel Wi-Fi 6 AX200",
                (0x168c, 0x003e) => "Qualcomm Atheros QCA6174",
                (0x10ec, _) => "Realtek wireless",
                (0x14e4, _) => "Broadcom wireless",
                _ => "wireless controller",
            };
            out.push(alloc::format!(
                "wifi: {:02x}:{:02x}.{} {:04x}:{:04x} {}",
                d.bus, d.slot, d.function, d.vendor_id, d.device_id, who
            ));
        }
        out
    }
    #[cfg(not(any(target_arch = "aarch64", target_arch = "x86_64")))]
    {
        let _ = args;
        alloc::vec![String::from("wifi: no Wi-Fi driver on this platform")]
    }
}

// ---------------------------------------------------------------------------
// Settings both drivers share (power save, HT/VHT) and roaming.

use core::sync::atomic::{AtomicBool, Ordering};

static POWER_SAVE: AtomicBool = AtomicBool::new(false);
static HIGH_THROUGHPUT: AtomicBool = AtomicBool::new(false);
static OPTIONS_LOADED: AtomicBool = AtomicBool::new(false);
const OPTIONS: &str = "/disk/WIFIOPT.CFG";

fn load_options() {
    if OPTIONS_LOADED.swap(true, Ordering::Relaxed) {
        return;
    }
    if let Ok(b) = crate::vfs::read(OPTIONS) {
        let t = String::from_utf8_lossy(&b).into_owned();
        POWER_SAVE.store(t.lines().any(|l| l.trim() == "hemat=1"), Ordering::Relaxed);
        HIGH_THROUGHPUT.store(t.lines().any(|l| l.trim() == "ht=1"), Ordering::Relaxed);
    }
}

fn save_options() -> Result<(), String> {
    let t = alloc::format!(
        "hemat={}\nht={}\n",
        POWER_SAVE.load(Ordering::Relaxed) as u8,
        HIGH_THROUGHPUT.load(Ordering::Relaxed) as u8
    );
    crate::vfs::write(OPTIONS, t.as_bytes()).map_err(|e| alloc::format!("{:?}", e))
}

/// Power save while associated (`wifi hemat on`): off by default, the
/// verified configuration is "always awake".
pub fn power_save() -> bool {
    load_options();
    POWER_SAVE.load(Ordering::Relaxed)
}

/// 802.11n/ac rates (`wifi ht on`): off by default, so the join that was
/// verified on hardware (legacy rates) stays what everyone gets.
pub fn high_throughput() -> bool {
    load_options();
    HIGH_THROUGHPUT.load(Ordering::Relaxed)
}

/// `wifi hemat|ht on|off`: Some(lines) when the word is one of these.
pub fn option_command(args: &[&str]) -> Option<Vec<String>> {
    let (flag, what) = match args.first().copied()? {
        "hemat" | "powersave" => (&POWER_SAVE, "power save"),
        "ht" => (&HIGH_THROUGHPUT, "802.11n/ac (HT/VHT) rates"),
        _ => return None,
    };
    load_options();
    let mut out = Vec::new();
    match args.get(1).copied() {
        Some("on") | Some("off") => {
            flag.store(args[1] == "on", Ordering::Relaxed);
            out.push(alloc::format!("wifi: {} {} (applies at the next join)", what, args[1]));
            if let Err(e) = save_options() {
                out.push(alloc::format!("not saved: {}", e));
            }
        }
        _ => out.push(alloc::format!("wifi: {} is {}", what, if flag.load(Ordering::Relaxed) { "on" } else { "off" })),
    }
    Some(out)
}

/// One access point of the network being joined, as a scan saw it.
#[derive(Clone, Copy, Debug)]
pub struct Candidate {
    pub bssid: [u8; 6],
    pub rssi: i32,
    pub channel: u8,
}

/// Below this signal the connection looks for a better access point.
pub const ROAM_TRIGGER_DBM: i32 = -70;
/// A better access point must be this much stronger (hysteresis: no
/// ping-pong between two of similar strength).
pub const ROAM_MARGIN_DB: i32 = 8;
/// At most one roam this often.
pub const ROAM_COOLDOWN_MS: u64 = 30_000;
/// An access point that refused a join is left out this long.
pub const AVOID_MS: u64 = 60_000;

/// Choosing between the access points of one network (same SSID): the
/// strongest to start with; while connected only a clearly stronger one,
/// and only when the current one is weak; never one that just failed.
#[derive(Default)]
pub struct Roamer {
    avoid: Vec<([u8; 6], u64)>,
    last_roam: Option<u64>,
}

impl Roamer {
    pub const fn new() -> Self {
        Roamer { avoid: Vec::new(), last_roam: None }
    }

    /// Remember that `bssid` refused (or dropped) us at `now` ms.
    pub fn failed(&mut self, bssid: [u8; 6], now: u64) {
        self.avoid.retain(|(b, _)| *b != bssid);
        self.avoid.push((bssid, now));
    }

    fn avoided(&self, bssid: &[u8; 6], now: u64) -> bool {
        self.avoid.iter().any(|(b, t)| b == bssid && now.saturating_sub(*t) < AVOID_MS)
    }

    /// The access point to join: the strongest one not avoided.
    pub fn first(&self, cands: &[Candidate], now: u64) -> Option<Candidate> {
        cands.iter().filter(|c| !self.avoided(&c.bssid, now)).max_by_key(|c| c.rssi).copied()
    }

    /// While connected to `current` (signal `rssi`): another access point to
    /// move to, or None. Records the roam (cooldown) when it answers one.
    pub fn better(&mut self, current: [u8; 6], rssi: i32, cands: &[Candidate], now: u64) -> Option<Candidate> {
        if rssi > ROAM_TRIGGER_DBM {
            return None;
        }
        if self.last_roam.is_some_and(|t| now.saturating_sub(t) < ROAM_COOLDOWN_MS) {
            return None;
        }
        let best = cands
            .iter()
            .filter(|c| c.bssid != current && !self.avoided(&c.bssid, now) && c.rssi >= rssi + ROAM_MARGIN_DB)
            .max_by_key(|c| c.rssi)
            .copied()?;
        self.last_roam = Some(now);
        Some(best)
    }
}

/// Roaming decisions without a radio: first pick, weak-signal trigger,
/// hysteresis, cooldown, a refused access point left out and taken back
/// after `AVOID_MS`.
pub fn roam_self_test() -> bool {
    let ap = |n: u8, rssi: i32| Candidate { bssid: [2, 0, 0, 0, 0, n], rssi, channel: 1 + n };
    let cands = [ap(1, -60), ap(2, -75), ap(3, -50)];
    let mut r = Roamer::new();
    let mut ok = r.first(&cands, 0).map(|c| c.bssid[5]) == Some(3);
    r.failed(ap(3, 0).bssid, 1_000);
    ok &= r.first(&cands, 2_000).map(|c| c.bssid[5]) == Some(1); // the refused one is left out
    ok &= r.first(&cands, 1_000 + AVOID_MS).map(|c| c.bssid[5]) == Some(3); // and comes back
    // connected to 2 at -65: strong enough, stay
    ok &= r.better(ap(2, 0).bssid, -65, &cands, 100_000).is_none();
    // at -75: 3 (-50) is 25 dB better -> roam
    ok &= r.better(ap(2, 0).bssid, -75, &cands, 100_000).map(|c| c.bssid[5]) == Some(3);
    // cooldown: no second roam within 30 s
    ok &= r.better(ap(3, 0).bssid, -90, &cands, 110_000).is_none();
    // hysteresis: -72 vs a -68 neighbour (4 dB) is not enough
    let near = [ap(5, -68), ap(6, -72)];
    ok &= r.better(ap(6, 0).bssid, -72, &near, 200_000).is_none();
    ok &= r.better(ap(6, 0).bssid, -80, &near, 200_000).map(|c| c.bssid[5]) == Some(5);
    if ok {
        crate::println!(
            "[kernel] MILESTONE: WIFI ROAM OK (strongest first, trigger {} dBm, {} dB hysteresis, {} s cooldown, refused AP avoided {} s)",
            ROAM_TRIGGER_DBM,
            ROAM_MARGIN_DB,
            ROAM_COOLDOWN_MS / 1000,
            AVOID_MS / 1000
        );
    } else {
        crate::println!("[wifi] roaming self-test FAILED");
    }
    ok
}

/// A WPA3 password for WIFI.CFG (`sae=`): SAE needs the password itself at
/// every join (unlike WPA2, where the derived key is enough), kept hex-encoded.
pub fn sae_hex(pass: &str) -> String {
    pass.bytes().map(|b| alloc::format!("{:02x}", b)).collect()
}

pub fn sae_unhex(s: &str) -> String {
    let s = s.trim();
    let mut out = Vec::with_capacity(s.len() / 2);
    for i in (0..s.len() / 2 * 2).step_by(2) {
        if let Ok(b) = u8::from_str_radix(&s[i..i + 2], 16) {
            out.push(b);
        }
    }
    String::from_utf8_lossy(&out).into_owned()
}
