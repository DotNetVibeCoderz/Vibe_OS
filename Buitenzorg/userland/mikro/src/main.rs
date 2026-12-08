//! Buitenzorg **Mikro** -- the MCU profile (Sulur S6).
//!
//! A watch built on a microcontroller has no MMU, no kernel and a few MB of
//! RAM at most, so it cannot run Buitenzorg; it runs **RustCLR** directly, the
//! same runtime clrhost embeds, without `std` or threads, and the same .NET
//! assembly format: `app/` is a plain `dotnet build` program.
//!
//! Board: QEMU `mps2-an386` (Cortex-M4F, 25 MHz). Console = CMSDK UART0 at
//! 0x40004000; clock = SysTick at 1 kHz; the run ends with a semihosting exit
//! carrying the program's exit code (QEMU `-semihosting`).
//!
//! ```text
//! qemu-system-arm -M mps2-an386 -nographic -semihosting -kernel target/thumbv7em-none-eabihf/release/bzmikro
//! ```

#![no_std]
#![no_main]

extern crate alloc;

use alloc::boxed::Box;
use alloc::format;
use alloc::string::String;
use core::mem::MaybeUninit;
use core::ptr::addr_of_mut;
use core::sync::atomic::{AtomicU32, Ordering};

use cortex_m::peripheral::syst::SystClkSource;
use cortex_m_rt::{entry, exception};
use embedded_alloc::LlffHeap;
use rustclr_core::host::Host;
use rustclr_core::Interpreter;
use rustclr_metadata::Image;

static APP: &[u8] = include_bytes!(env!("MIKRO_APP_PATH"));

const HEAP_BYTES: usize = 2 * 1024 * 1024;
const CPU_HZ: u32 = 25_000_000;
const UART0: usize = 0x4000_4000;

#[global_allocator]
static ALLOCATOR: LlffHeap = LlffHeap::empty();
static mut HEAP_MEMORY: MaybeUninit<[u8; HEAP_BYTES]> = MaybeUninit::uninit();

/// Milliseconds since reset (SysTick).
static MILLIS: AtomicU32 = AtomicU32::new(0);

#[exception]
fn SysTick() {
    MILLIS.fetch_add(1, Ordering::Relaxed);
}

fn uart_init() {
    unsafe {
        ((UART0 + 0x10) as *mut u32).write_volatile(16); // BAUDDIV (QEMU ignores the rate)
        ((UART0 + 0x08) as *mut u32).write_volatile(1); // CTRL: TX enable
    }
}

fn uart_write(text: &str) {
    for b in text.bytes() {
        if b == b'\n' {
            put(b'\r');
        }
        put(b);
    }
}

fn put(b: u8) {
    unsafe {
        while ((UART0 + 0x04) as *const u32).read_volatile() & 1 != 0 {} // STATE: TX full
        (UART0 as *mut u32).write_volatile(b as u32);
    }
}

struct MikroHost {
    args: alloc::vec::Vec<String>,
}

impl Host for MikroHost {
    fn write_out(&mut self, text: &str) {
        uart_write(text);
    }
    fn write_err(&mut self, text: &str) {
        uart_write(text);
    }
    fn read_line(&mut self) -> Option<String> {
        None
    }
    fn monotonic_millis(&mut self) -> u64 {
        MILLIS.load(Ordering::Relaxed) as u64
    }
    fn wall_clock_millis(&mut self) -> i64 {
        // no RTC on this board: the time since reset
        MILLIS.load(Ordering::Relaxed) as i64
    }
    fn args(&self) -> &[String] {
        &self.args
    }
}

fn exit(code: u32) -> ! {
    use cortex_m_semihosting::debug;
    debug::exit(if code == 0 { debug::EXIT_SUCCESS } else { debug::EXIT_FAILURE });
    loop {
        cortex_m::asm::wfi();
    }
}

#[entry]
fn main() -> ! {
    unsafe { ALLOCATOR.init(addr_of_mut!(HEAP_MEMORY) as usize, HEAP_BYTES) };
    uart_init();
    let mut cp = cortex_m::Peripherals::take().unwrap();
    cp.SYST.set_clock_source(SystClkSource::Core);
    cp.SYST.set_reload(CPU_HZ / 1000 - 1);
    cp.SYST.clear_current();
    cp.SYST.enable_counter();
    cp.SYST.enable_interrupt();

    uart_write("[mikro] Buitenzorg Mikro on mps2-an386 (Cortex-M4F, no MMU): RustCLR, 2 MB heap\n");
    let image = match Image::from_bytes(APP.to_vec()) {
        Ok(i) => i,
        Err(e) => {
            uart_write(&format!("[mikro] not a .NET assembly: {}\n", e));
            exit(4)
        }
    };
    let mut interp = Interpreter::with_host(Box::new(MikroHost { args: alloc::vec![String::from("Cortex-M4F")] }));
    rustclr_bcl::install(&mut interp);
    let id = match interp.loader.load_image(image) {
        Ok(id) => id,
        Err(e) => {
            uart_write(&format!("[mikro] load failed: {}\n", e));
            exit(5)
        }
    };
    let t0 = MILLIS.load(Ordering::Relaxed);
    let outcome = interp.run_entry_point(id);
    let ms = MILLIS.load(Ordering::Relaxed) - t0;
    let gc = interp.heap.stats();
    let code = match &outcome {
        Ok(c) => *c as u32,
        Err(e) => {
            uart_write(&format!("[mikro] unhandled: {}\n", e));
            0xE0
        }
    };
    uart_write(&format!("[mikro] app exited with {} after {} ms ({} collections)\n", code, ms, gc.collections));
    if code == 0 {
        uart_write("[mikro] MILESTONE: MIKRO OK (a .NET watch app run by RustCLR on a Cortex-M: no MMU, no OS)\n");
    }
    exit(code)
}

#[panic_handler]
fn panic(info: &core::panic::PanicInfo) -> ! {
    uart_write(&format!("[mikro] panic: {}\n", info));
    exit(0xDEAD)
}
