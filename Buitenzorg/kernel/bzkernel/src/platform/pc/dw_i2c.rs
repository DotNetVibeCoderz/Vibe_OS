//! The I2C controllers of Intel's chipsets (Synopsys DesignWare, "Serial IO"),
//! for the touch pad of a laptop. After Linux's `intel-lpss` and
//! `i2c-designware`; master mode, 400 kHz, polled, one message at a time.
//!
//! Where the pad is comes from the firmware's tables: every
//! `I2cSerialBusV2` resource in the DSDT / SSDTs names a controller (`I2C1`)
//! and an address. No AML is run: the resource is a fixed run of bytes. Each
//! address is then asked for a HID descriptor at the registers pads use, which
//! no other kind of device answers with a valid one.
//!
//! No emulator has this controller together with a pad: **checked only on
//! hardware** (Dell Latitude 7290: `8086:9d61`, address 0x2c, register 0x20);
//! the protocol above it is tested everywhere (`touchpad::self_test`).

use super::pci::{self, PciDevice};
use crate::arch::cpu;
use crate::touchpad::{self, Bus, Pad};
use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use spin::Mutex;

// registers
const CON: u64 = 0x00;
const TAR: u64 = 0x04;
const DATA_CMD: u64 = 0x10;
const FS_HCNT: u64 = 0x1C;
const FS_LCNT: u64 = 0x20;
const INTR_MASK: u64 = 0x30;
const RAW_INTR: u64 = 0x34;
const CLR_INTR: u64 = 0x40;
const CLR_ABORT: u64 = 0x54;
const ENABLE: u64 = 0x6C;
const STATUS: u64 = 0x70;
const TXFLR: u64 = 0x74;
const RXFLR: u64 = 0x78;
const SDA_HOLD: u64 = 0x7C;
const ABORT_SOURCE: u64 = 0x80;
const ENABLE_STATUS: u64 = 0x9C;
const PARAM: u64 = 0xF4;
const TYPE: u64 = 0xFC;
/// Intel's own registers behind the controller's.
const LPSS_RESETS: u64 = 0x204;
const LPSS_REMAP: u64 = 0x240;

/// PCI device ids by controller number (I2C0..), and their clock in MHz.
const KNOWN: &[(&[u16], u32)] = &[
    // Skylake / Kaby Lake, low power and desktop
    (&[0x9D60, 0x9D61, 0x9D62, 0x9D63, 0x9D64, 0x9D65], 120),
    (&[0xA160, 0xA161, 0xA162, 0xA163], 120),
    // Cannon / Comet / Whiskey Lake
    (&[0x9DE8, 0x9DE9, 0x9DEA, 0x9DEB, 0x9DC5, 0x9DC6], 216),
    (&[0xA368, 0xA369, 0xA36A, 0xA36B], 216),
    (&[0x02E8, 0x02E9, 0x02EA, 0x02EB, 0x02C5, 0x02C6], 216),
    // Ice, Tiger, Alder Lake
    (&[0x34E8, 0x34E9, 0x34EA, 0x34EB, 0x34C5, 0x34C6], 133),
    (&[0xA0E8, 0xA0E9, 0xA0EA, 0xA0EB, 0xA0C5, 0xA0C6], 133),
    (&[0x51E8, 0x51E9, 0x51EA, 0x51EB, 0x51C5, 0x51C6], 133),
];

/// Registers a HID descriptor is found at: most pads, then Elan's.
const DESCRIPTORS: [u16; 2] = [0x20, 0x01];

struct Controller {
    regs: u64,
    tx: u32,
    rx: u32,
}

/// One device on a controller.
pub struct Device {
    c: Controller,
}

impl Controller {
    fn r(&self, at: u64) -> u32 {
        unsafe { core::ptr::read_volatile((self.regs + at) as *const u32) }
    }
    fn w(&self, at: u64, v: u32) {
        unsafe { core::ptr::write_volatile((self.regs + at) as *mut u32, v) }
    }

    fn enable(&self, on: bool) -> bool {
        self.w(ENABLE, on as u32);
        until(20_000, || self.r(ENABLE_STATUS) & 1 == on as u32)
    }

    fn open(dev: &PciDevice, mhz: u32) -> Result<Controller, String> {
        // out of D3, where the firmware may have left it
        if let Some((_, cap)) = dev.capabilities().into_iter().find(|c| c.0 == 0x01) {
            let csr = dev.read32(cap + 4);
            if csr & 3 != 0 {
                pci::write_config_u32(dev.bus, dev.slot, dev.function, cap + 4, csr & !3);
                pause(12_000);
            }
        }
        let base = dev.mem_bar(0).filter(|&b| b != 0).ok_or("the firmware gave it no memory")?;
        dev.enable_mem_and_bus_master();
        let regs = crate::memory::map_mmio(base, 0x1000).ok_or("cannot map its registers")?;
        let mut c = Controller { regs, tx: 0, rx: 0 };
        c.w(LPSS_RESETS, 0);
        pause(20);
        c.w(LPSS_RESETS, 7);
        pause(20);
        c.w(LPSS_REMAP, base as u32);
        c.w(LPSS_REMAP + 4, (base >> 32) as u32);
        let kind = c.r(TYPE);
        if kind != 0x4457_0140 {
            return Err(format!("not a DesignWare controller ({:08x})", kind));
        }
        let p = c.r(PARAM);
        (c.tx, c.rx) = ((p >> 16 & 0xFF) + 1, (p >> 8 & 0xFF) + 1);
        if !c.enable(false) {
            return Err(String::from("does not stop"));
        }
        // 400 kHz: high 0.6 us and low 1.3 us, and 0.3 us for each edge
        c.w(FS_HCNT, (mhz * 900).div_ceil(1000) - 3);
        c.w(FS_LCNT, (mhz * 1600).div_ceil(1000) - 1);
        c.w(SDA_HOLD, (mhz * 230 / 1000).max(1));
        c.w(INTR_MASK, 0);
        // master, fast, may start again without a stop, no slave
        c.w(CON, 1 | 2 << 1 | 1 << 5 | 1 << 6);
        Ok(c)
    }
}

/// Microseconds go by.
fn pause(us: u64) {
    let end = cpu::nanos() + us * 1000;
    while cpu::nanos() < end {
        core::hint::spin_loop();
    }
}

fn until(us: u64, mut done: impl FnMut() -> bool) -> bool {
    let end = cpu::nanos() + us * 1000;
    loop {
        if done() {
            return true;
        }
        if cpu::nanos() > end {
            return done();
        }
        core::hint::spin_loop();
    }
}

impl Device {
    /// Talk to `address` from now on.
    fn select(&mut self, address: u16) -> bool {
        until(20_000, || self.c.r(STATUS) & 0x20 == 0);
        let ok = self.c.enable(false);
        self.c.w(TAR, address as u32 & 0x3FF);
        self.c.enable(true) && ok
    }

    fn give_up(&mut self) {
        // an unfinished message: stopping the controller ends it
        self.c.enable(false);
        self.c.enable(true);
    }
}

impl Bus for Device {
    fn transfer(&mut self, out: &[u8], into: &mut [u8]) -> Result<(), &'static str> {
        let c = &self.c;
        let total = out.len() + into.len();
        if total == 0 {
            return Ok(());
        }
        c.r(CLR_INTR);
        let (mut sent, mut got) = (0, 0);
        // 25 us a byte, and what a slow device holds the clock for
        let end = cpu::nanos() + (total as u64 * 30 + 25_000) * 1000;
        while sent < total || got < into.len() {
            while sent < total && c.r(TXFLR) < c.tx {
                let reading = sent.saturating_sub(out.len());
                if sent >= out.len() && reading - got >= c.rx as usize {
                    break; // no room for more answers
                }
                let mut v = match out.get(sent) {
                    Some(&b) => b as u32,
                    None => 1 << 8,
                };
                if sent == out.len() && !out.is_empty() {
                    v |= 1 << 10; // start again, now reading
                }
                if sent + 1 == total {
                    v |= 1 << 9; // stop
                }
                c.w(DATA_CMD, v);
                sent += 1;
            }
            while got < into.len() && c.r(RXFLR) > 0 {
                into[got] = c.r(DATA_CMD) as u8;
                got += 1;
            }
            if c.r(RAW_INTR) & 1 << 6 != 0 {
                let why = c.r(ABORT_SOURCE);
                c.r(CLR_ABORT);
                return Err(if why & 0x1F != 0 { "nobody answers" } else { "the transfer was broken off" });
            }
            if cpu::nanos() > end {
                self.give_up();
                return Err("no answer in time");
            }
            core::hint::spin_loop();
        }
        // the last byte leaves the queue before it is on the wire
        if !until(5_000, || c.r(STATUS) & 0x20 == 0) {
            self.give_up();
            return Err("the bus stays busy");
        }
        if c.r(RAW_INTR) & 1 << 6 != 0 {
            c.r(CLR_ABORT);
            return Err("nobody answers");
        }
        Ok(())
    }
}

/// `(controller number, address)` of every I2C device the firmware names.
fn named_devices(table: &[u8], found: &mut Vec<(usize, u16)>) {
    // 8E len16 revision 00 01(I2C) flags flags16 rev len16 speed32 address16 "\_SB.PCI0.I2C1"
    for i in 0..table.len().saturating_sub(24) {
        let t = &table[i..];
        if t[0] != 0x8E || t[5] != 1 || !(1..=2).contains(&t[3]) {
            continue;
        }
        let n = u16::from_le_bytes([t[1], t[2]]) as usize + 3;
        if !(20..256).contains(&n) || t.len() < n {
            continue;
        }
        let address = u16::from_le_bytes([t[16], t[17]]);
        let path = t[18..n].split(|&b| b == 0).next().unwrap_or(&[]);
        let [.., b'I', b'2', b'C', number @ b'0'..=b'9'] = path else { continue };
        let one = ((number - b'0') as usize, address);
        if (8..0x78).contains(&address) && !found.contains(&one) {
            found.push(one);
        }
    }
}

fn firmware_devices() -> Vec<(usize, u16)> {
    let mut found = Vec::new();
    let mut tables = Vec::new();
    if let Some(d) = super::power::dsdt() {
        tables.push(d);
    }
    tables.extend(super::power::tables(b"SSDT"));
    for t in tables {
        let len = super::power::table_u32(t, 4) as usize;
        if (36..4 << 20).contains(&len) {
            // firmware memory, mapped like RAM and never changed
            let bytes: Vec<u8> = (0..len as u64).map(|i| unsafe { core::ptr::read_volatile(crate::memory::phys_to_virt(t + i) as *const u8) }).collect();
            named_devices(&bytes, &mut found);
        }
    }
    found
}

fn wait(ms: u64) {
    static NOBODY: core::sync::atomic::AtomicU32 = core::sync::atomic::AtomicU32::new(0);
    crate::task::futex_wait_timeout_if(NOBODY.as_ptr() as u64, 0, cpu::nanos() + ms * 1_000_000);
}

static FOUND: Mutex<Option<Pad<Device>>> = Mutex::new(None);

/// Look for a touch pad and give it a task of its own. Nothing happens on a
/// machine without such a controller.
pub fn init() {
    let devices = pci::scan();
    let controller = |d: &PciDevice| {
        KNOWN.iter().filter(|_| d.vendor_id == 0x8086).find_map(|(ids, mhz)| ids.iter().position(|&i| i == d.device_id).map(|n| (n, *mhz)))
    };
    let here: Vec<(&PciDevice, usize, u32)> = devices.iter().filter_map(|d| controller(d).map(|(n, mhz)| (d, n, mhz))).collect();
    if here.is_empty() {
        return;
    }
    if touchpad::is_off() {
        touchpad::set_status(String::from("off"));
        return;
    }
    let named = firmware_devices();
    crate::println!("[i2c] {} controller(s), the firmware names {:x?} (controller, address)", here.len(), named);
    let mut why = String::from("no touch pad on them");
    for (dev, number, mhz) in here {
        let addresses: Vec<u16> = named.iter().filter(|n| n.0 == number).map(|n| n.1).collect();
        if addresses.is_empty() {
            continue;
        }
        let mut it = match Controller::open(dev, mhz) {
            Ok(c) => Device { c },
            Err(e) => {
                why = format!("I2C{}: {}", number, e);
                crate::println!("[i2c] {}", why);
                continue;
            }
        };
        for a in addresses {
            for register in DESCRIPTORS {
                if !it.select(a) {
                    why = format!("I2C{}: does not start", number);
                    break;
                }
                match Pad::attach(it, register, &wait) {
                    Ok(pad) => {
                        crate::println!("[i2c] touch pad at I2C{} address {:#x} register {:#x}", number, a, register);
                        *FOUND.lock() = Some(pad);
                        crate::task::spawn_unlocked("touchpad", body);
                        return;
                    }
                    Err((back, e)) => {
                        crate::println!("[i2c] I2C{} {:#x}/{:#x}: {}", number, a, register, e);
                        why = format!("I2C{} {:#x}: {}", number, a, e);
                        let silent = e == "nobody answers";
                        it = back;
                        if silent {
                            break;
                        }
                    }
                }
            }
        }
    }
    touchpad::set_status(why);
}

fn body() {
    let Some(pad) = FOUND.lock().take() else { return };
    touchpad::run(pad, &wait)
}

/// The search in the firmware's tables, on bytes like a Latitude's.
pub fn self_test() -> bool {
    let mut t = alloc::vec![0x11u8, 0x26, 0x0A, 0x23];
    t.extend_from_slice(&[0x8E, 0x1E, 0, 1, 0, 1, 2, 0, 0, 1, 6, 0, 0x80, 0x1A, 6, 0, 0x2C, 0]);
    t.extend_from_slice(b"\\_SB.PCI0.I2C1\0\x79\0");
    t.extend_from_slice(&[0x8E, 0x1E, 0, 1, 0, 2, 2, 0, 0, 1, 6, 0, 0x80, 0x1A, 6, 0, 0x30, 0]);
    t.extend_from_slice(b"\\_SB.PCI0.SPI1\0\x79\0");
    let mut found = Vec::new();
    named_devices(&t, &mut found);
    let ok = found == [(1, 0x2C)];
    if !ok {
        crate::println!("[i2c] self-test FAILED: {:x?}", found);
    }
    ok
}
