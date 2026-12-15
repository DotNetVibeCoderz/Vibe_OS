//! ARM PL011 UART — the console of QEMU `virt` (and many ARM boards). Its
//! address comes from the DTB (`/chosen` `stdout-path`); until it is mapped,
//! output goes to the framebuffer console only.
//!
//! The same module drives the two debug UARTs of Qualcomm phones, transmit
//! only, polled, as U-Boot's `serial_msm` / `serial_msm_geni` do: the
//! UARTDM of the MSM8916 generation (`qcom,msm-uartdm-v1.4`) and the GENI
//! serial engine of SDM845 and later (`qcom,geni-debug-uart`). The phone's
//! bootloader leaves both clocked and configured; neither has been tried on
//! a phone yet (QEMU models neither). Every wait is bounded, so a dead or
//! unclocked UART costs time, never the boot.

use core::fmt;
use core::sync::atomic::{AtomicU64, Ordering};
use spin::Mutex;

const UARTDR: u64 = 0x00;
const UARTFR: u64 = 0x18;
const FR_TXFF: u32 = 1 << 5;
const UARTCR: u64 = 0x30;
const CR_UARTEN: u32 = 1 << 0;
const CR_TXE: u32 = 1 << 8;
const CR_RXE: u32 = 1 << 9;

static BASE: AtomicU64 = AtomicU64::new(0);
/// Which UART `BASE` is: 0 PL011, 1 Qualcomm UARTDM, 2 Qualcomm GENI.
static KIND: AtomicU64 = AtomicU64::new(0);
pub const KIND_PL011: u64 = 0;
pub const KIND_UARTDM: u64 = 1;
pub const KIND_GENI: u64 = 2;

/// The UART kind for a console node's `compatible` (None = not ours).
pub fn kind_of(compatible: &str) -> Option<u64> {
    match compatible {
        "arm,pl011" | "arm,primecell" => Some(KIND_PL011),
        c if c.starts_with("qcom,msm-uartdm") => Some(KIND_UARTDM),
        "qcom,geni-debug-uart" | "qcom,geni-uart" => Some(KIND_GENI),
        _ => None,
    }
}

/// Start using a Qualcomm debug UART (`KIND_UARTDM` / `KIND_GENI`) mapped at `va`.
pub fn set_qcom(va: u64, kind: u64) {
    KIND.store(kind, Ordering::SeqCst);
    BASE.store(va, Ordering::SeqCst);
}

// UARTDM (Linux msm_serial.c, U-Boot serial_msm.c)
const DM_SR: u64 = 0xA4;
const DM_SR_TXEMT: u32 = 1 << 3;
const DM_ISR: u64 = 0x14;
const DM_ISR_TXRDY: u32 = 1 << 7;
const DM_CR: u64 = 0xA8;
const DM_CR_RESET_TX_READY: u32 = 3 << 8;
const DM_NCF_TX: u64 = 0x40;
const DM_TF: u64 = 0x100;
// GENI serial engine (Linux qcom_geni_serial.c, U-Boot serial_msm_geni.c)
const GENI_TX_TRANS_LEN: u64 = 0x270;
const GENI_M_CMD0: u64 = 0x600;
const GENI_M_IRQ_STATUS: u64 = 0x610;
const GENI_M_IRQ_CLEAR: u64 = 0x618;
const GENI_TX_FIFO: u64 = 0x700;
const GENI_TX_WATERMARK: u64 = 0x80C;
const GENI_M_CMD_DONE: u32 = 1 << 0;
const GENI_M_TX_WATERMARK: u32 = 1 << 30;
const GENI_UART_START_TX: u32 = 1 << 27;

fn rd(a: u64) -> u32 {
    unsafe { (a as *const u32).read_volatile() }
}
fn wr(a: u64, v: u32) {
    unsafe { (a as *mut u32).write_volatile(v) }
}

fn put_uartdm(base: u64, b: u8) {
    for _ in 0..100_000 {
        if rd(base + DM_SR) & DM_SR_TXEMT != 0 || rd(base + DM_ISR) & DM_ISR_TXRDY != 0 {
            break;
        }
        core::hint::spin_loop();
    }
    wr(base + DM_CR, DM_CR_RESET_TX_READY);
    wr(base + DM_NCF_TX, 1);
    wr(base + DM_TF, b as u32);
}

fn put_geni(base: u64, b: u8) {
    let wait = |bit: u32| {
        for _ in 0..100_000 {
            if rd(base + GENI_M_IRQ_STATUS) & bit != 0 {
                return;
            }
            core::hint::spin_loop();
        }
    };
    wr(base + GENI_TX_WATERMARK, 2);
    wr(base + GENI_TX_TRANS_LEN, 1);
    wr(base + GENI_M_CMD0, GENI_UART_START_TX);
    wait(GENI_M_TX_WATERMARK);
    wr(base + GENI_TX_FIFO, b as u32);
    wr(base + GENI_M_IRQ_CLEAR, GENI_M_TX_WATERMARK);
    wait(GENI_M_CMD_DONE);
    wr(base + GENI_M_IRQ_CLEAR, GENI_M_CMD_DONE);
}
static LOCK: Mutex<()> = Mutex::new(());

const FR_RXFE: u32 = 1 << 4;

/// One received byte, if any (never blocks): typing on the serial console.
pub fn read_byte() -> Option<u8> {
    let base = BASE.load(Ordering::Relaxed);
    if base == 0 || KIND.load(Ordering::Relaxed) != KIND_PL011 {
        return None; // the Qualcomm UARTs are transmit-only here
    }
    unsafe {
        if ((base + UARTFR) as *const u32).read_volatile() & FR_RXFE != 0 {
            return None;
        }
        Some(((base + UARTDR) as *const u32).read_volatile() as u8)
    }
}

/// Nothing to do before the device is known (kept for the boot glue).
pub fn init() {}

/// Start using the UART mapped at virtual address `va`.
pub fn set_base(va: u64) {
    // Firmware normally leaves it running; QEMU `raspi4b` boots it disabled.
    unsafe {
        let cr = (va + UARTCR) as *mut u32;
        if cr.read_volatile() & CR_UARTEN == 0 {
            cr.write_volatile(cr.read_volatile() | CR_UARTEN | CR_TXE | CR_RXE);
        }
    }
    BASE.store(va, Ordering::SeqCst);
}

fn put(base: u64, b: u8) {
    match KIND.load(Ordering::Relaxed) {
        KIND_UARTDM => return put_uartdm(base, b),
        KIND_GENI => return put_geni(base, b),
        _ => {}
    }
    unsafe {
        while ((base + UARTFR) as *const u32).read_volatile() & FR_TXFF != 0 {
            core::hint::spin_loop();
        }
        ((base + UARTDR) as *mut u32).write_volatile(b as u32);
    }
}

struct Writer(u64);

impl fmt::Write for Writer {
    fn write_str(&mut self, s: &str) -> fmt::Result {
        for b in s.bytes() {
            if b == b'\n' {
                put(self.0, b'\r');
            }
            put(self.0, b);
        }
        Ok(())
    }
}

#[doc(hidden)]
pub fn _print(args: fmt::Arguments) {
    use fmt::Write;
    let base = BASE.load(Ordering::Relaxed);
    if base == 0 {
        return;
    }
    crate::arch::cpu::without_interrupts(|| {
        let _g = LOCK.lock();
        Writer(base).write_fmt(args).ok();
    });
}

// No second UART on this platform (bz-link over serial is PC COM2 only).
pub fn aux_available() -> bool {
    false
}
pub fn aux_read() -> Option<u8> {
    None
}
pub fn aux_write(_bytes: &[u8]) {}
