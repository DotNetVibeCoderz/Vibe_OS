//! Real managed threads: RustCLR's `threads` feature without `std` runs on the
//! hooks of `rustclr-thread`, which this module implements with Buitenzorg
//! syscalls -- THREAD_CREATE / THREAD_JOIN / THREAD_EXIT for threads (each on
//! its own committed mmap stack), FUTEX_WAIT_TIMEOUT / FUTEX_WAKE for the
//! locks, condition variables and sleeps, CLOCK_NANOS for the clock. Threads
//! of one process run in parallel on several CPUs (the kernel's
//! `PARALLEL_THREADS`).

use alloc::boxed::Box;
use alloc::vec::Vec;
use core::arch::global_asm;
use core::sync::atomic::{AtomicU32, AtomicU64, Ordering};

use rustclr_thread::sync::Mutex;
use rustclr_thread::Hooks;

use crate::sys;

pub const YIELD: u64 = 3;
pub const MUNMAP: u64 = 15;
pub const THREAD_CREATE: u64 = 16;
pub const THREAD_JOIN: u64 = 17;
pub const THREAD_EXIT: u64 = 18;
pub const FUTEX_WAKE: u64 = 20;
pub const THREAD_SELF: u64 = 21;
#[cfg(not(target_arch = "riscv64"))]
pub const THREAD_TLS: u64 = 87;
pub const FUTEX_WAIT_TIMEOUT: u64 = 43;
pub const CLOCK_NANOS: u64 = 44;
const CLOCK_RATE: u64 = 0x7A48;

/// What a new thread runs.
struct Start {
    entry: extern "C" fn(usize),
    arg: usize,
    stack: (u64, u64),
}

/// The threads whose work is done, with their stacks (base, length): whoever
/// joins one, or starts the next, takes the stack over once the kernel says the
/// thread is off it. A program that never joins its threads loses nothing.
static DONE: Mutex<Vec<(u64, (u64, u64))>> = Mutex::new(Vec::new());

/// Stacks for the next threads, with the pages the last ones used.
static SPARE: Mutex<Vec<(u64, u64)>> = Mutex::new(Vec::new());
const SPARES: usize = 2;

fn retire(tid: u64, stack: (u64, u64)) {
    sys::syscall(THREAD_JOIN, tid, 0, 0);
    let mut spare = SPARE.lock().unwrap();
    if spare.len() < SPARES {
        spare.push(stack);
        return;
    }
    drop(spare);
    sys::syscall(MUNMAP, stack.0, stack.1, 0);
}

// The kernel enters a thread at its entry with the argument in the first
// argument register and the stack we gave it; align it and call Rust.
#[cfg(target_arch = "x86_64")]
global_asm!(".global bz_clr_thread", "bz_clr_thread:", "and rsp, -16", "call bz_clr_thread_main", "ud2");
#[cfg(target_arch = "aarch64")]
global_asm!(".global bz_clr_thread", "bz_clr_thread:", "bl bz_clr_thread_main", "brk #0");
#[cfg(target_arch = "riscv64")]
global_asm!(".global bz_clr_thread", "bz_clr_thread:", "call bz_clr_thread_main", "unimp");

extern "C" {
    fn bz_clr_thread();
}

#[no_mangle]
extern "C" fn bz_clr_thread_main(start: usize) -> ! {
    let start = unsafe { Box::from_raw(start as *mut Start) };
    let mut block = crate::native::tls::Block::new();
    // SAFETY: it lies on the thread's stack for as long as the thread runs.
    unsafe { crate::native::tls::enter(&mut block) };
    (start.entry)(start.arg);
    crate::native::tls::leave();
    DONE.lock().unwrap().push((current_id(), start.stack));
    drop(start);
    sys::syscall(THREAD_EXIT, 0, 0, 0);
    loop {}
}

pub fn spawn(entry: extern "C" fn(usize), arg: usize, stack_size: usize) -> u64 {
    // The size asked for -- RustCLR asks for std's 2 MiB default -- with a
    // 1 MiB floor; its pages come as the thread grows into them.
    let len = (stack_size as u64).max(1 << 20).next_multiple_of(4096);
    loop {
        let Some((tid, stack)) = DONE.lock().unwrap().pop() else { break };
        retire(tid, stack);
    }
    let kept = {
        let mut spare = SPARE.lock().unwrap();
        spare.iter().position(|s| s.1 == len).map(|i| spare.swap_remove(i).0)
    };
    let base = kept.unwrap_or_else(|| sys::syscall(sys::MMAP, len, sys::PROT_RW | sys::PROT_LAZY, 0));
    if sys::is_err(base) || base == 0 {
        return 0;
    }
    let start = Box::into_raw(Box::new(Start { entry, arg, stack: (base, len) })) as u64;
    let tid = sys::syscall(THREAD_CREATE, bz_clr_thread as *const () as u64, start, (base + len) & !0xF);
    if sys::is_err(tid) || tid == 0 {
        drop(unsafe { Box::from_raw(start as *mut Start) });
        sys::syscall(MUNMAP, base, len, 0);
        return 0;
    }
    tid
}

pub fn join(token: u64) {
    sys::syscall(THREAD_JOIN, token, 0, 0);
    let mine = {
        let mut done = DONE.lock().unwrap();
        done.iter().position(|d| d.0 == token).map(|i| done.swap_remove(i).1)
    };
    if let Some(stack) = mine {
        retire(token, stack);
    }
}

fn wait(word: &AtomicU32, expected: u32, timeout_ns: Option<u64>) {
    let t = match timeout_ns {
        Some(0) => return,
        Some(ns) => ns,
        None => 0,
    };
    sys::syscall(FUTEX_WAIT_TIMEOUT, word.as_ptr() as u64, expected as u64, t);
}

fn wake(word: &AtomicU32, count: u32) {
    let woken = sys::syscall(FUTEX_WAKE, word.as_ptr() as u64, count as u64, 0);
    // Hand the processor over: a woken thread otherwise waits for this CPU's
    // next timer tick (55 ms on the x86 boot CPU, whose clock is the PIT),
    // which turns every Monitor.Pulse / lock hand-off into a tick of latency.
    if woken > 0 && !sys::is_err(woken) {
        yield_now();
    }
}

/// The processor's own counter, which the kernel's clock is made from.
fn ticks() -> u64 {
    #[cfg(target_arch = "x86_64")]
    return unsafe { core::arch::x86_64::_rdtsc() };
    #[cfg(not(target_arch = "x86_64"))]
    {
        let t: u64;
        #[cfg(target_arch = "aarch64")]
        unsafe { core::arch::asm!("isb", "mrs {}, cntvct_el0", out(reg) t, options(nomem, nostack)) };
        #[cfg(target_arch = "riscv64")]
        unsafe { core::arch::asm!("rdtime {}", out(reg) t, options(nomem, nostack)) };
        t
    }
}

/// Nanoseconds per tick * 2^32; 0 as long as the kernel has not said.
static TICK: AtomicU64 = AtomicU64::new(0);

/// What CLOCK_NANOS answers, without asking: a runtime looks at the clock
/// thousands of times a second.
pub fn now_ns() -> u64 {
    match TICK.load(Ordering::Relaxed) {
        0 => sys::syscall(CLOCK_NANOS, 0, 0, 0),
        tick => (ticks() as u128 * tick as u128 >> 32) as u64,
    }
}

pub fn current_id() -> u64 {
    crate::native::tls::id()
}

fn yield_now() {
    sys::syscall(YIELD, 0, 0, 0);
}

/// The processors the kernel runs on (CPU_COUNT): what
/// `Environment.ProcessorCount` and the size RustCLR's task pool starts
/// at read. An older kernel without the syscall answers NOSYS -> 2.
fn parallelism() -> usize {
    let n = sys::syscall(CPU_COUNT, 0, 0, 0);
    if sys::is_err(n) || n == 0 { 2 } else { n.min(64) as usize }
}

pub const CPU_COUNT: u64 = 80;

static HOOKS: Hooks = Hooks { spawn, join, wait, wake, now_ns, current_id, yield_now, parallelism };

/// Give RustCLR its threads. Before anything starts a thread.
pub fn install() {
    let rate = sys::syscall(CLOCK_NANOS, CLOCK_RATE, 0, 0);
    if rate != 0 && !sys::is_err(rate) {
        TICK.store((1_000_000_000u128 << 32).div_ceil(rate as u128) as u64, Ordering::Relaxed);
    }
    crate::native::tls::begin();
    rustclr_thread::install(&HOOKS);
}
