//! RustCLR's JIT tier on Buitenzorg: methods called often enough are compiled
//! to machine code by `rustclr-jit` and run natively; everything the code
//! generator declines stays in the interpreter, so turning this on can change
//! how fast a program runs, never what it prints.
//!
//! Executable memory comes from the kernel: MMAP read-write, the code copied
//! in, then MPROTECT read + execute (never writable and executable at once;
//! the kernel syncs the instruction cache on that call), MUNMAP when dropped.
//!
//! The same tier on all three machines: one code generator with x86-64, AArch64
//! and RISC-V encodings. An instruction it has no code for is run by the
//! interpreter in the middle of the compiled method. `--nojit` turns it off.
//!
//! Compiled recursion runs on the machine stack, and calls into the interpreter
//! and back share one budget. The program's own thread has a 16 MiB stack, of
//! which compiled code may use half; a thread the program starts has 2 MiB, and
//! RustCLR gives it 1 MiB. Past the budget it is StackOverflowException.

use crate::sys;

const MUNMAP: u64 = 15;
const PROT_RX: u64 = 1 | 4;
const PROF_ZONE: u64 = 78;

fn round(len: usize) -> u64 {
    ((len as u64) + 4095) & !4095
}

fn allocate(len: usize) -> *mut u8 {
    let base = sys::syscall(sys::MMAP, round(len), sys::PROT_RW, 0);
    if base == 0 || base >= u64::MAX - 64 { core::ptr::null_mut() } else { base as *mut u8 }
}

fn make_executable(ptr: *mut u8, len: usize) -> bool {
    sys::syscall(sys::MPROTECT, ptr as u64, round(len), PROT_RX) == 0
}

fn release(ptr: *mut u8, len: usize) {
    sys::syscall(MUNMAP, ptr as u64, round(len), 0);
}

/// Machine stack compiled code may use on the program's own thread.
const MAIN_BUDGET: usize = 8 << 20;
/// The same for any other, should one not say.
const THREAD_BUDGET: usize = 1 << 20;

/// Tells the kernel the name of every method that is compiled from now on
/// (PROF_ZONE with a length): `prof` and crash reports show it.
pub fn name_code() {
    rustclr_jit::set_code_listener(|start, bytes, name| {
        let mut end = name.len().min(250);
        while !name.is_char_boundary(end) {
            end -= 1;
        }
        let text: alloc::vec::Vec<u8> = name.as_bytes()[..end].iter().copied().chain([0]).collect();
        sys::syscall(PROF_ZONE, text.as_ptr() as u64, start as u64, bytes as u64);
    });
}

/// Installs the tier unless the arguments forbid it. Returns whether it is on.
pub fn install(interp: &mut rustclr_core::Interpreter, forced: Option<bool>) -> bool {
    if forced == Some(false) {
        return false;
    }
    rustclr_jit::codepage::set_hooks(rustclr_jit::codepage::Hooks { allocate, make_executable, release });
    rustclr_jit::set_stack_budget(THREAD_BUDGET);
    interp.native_stack = Some(MAIN_BUDGET);
    interp.native_tier = Some(alloc::boxed::Box::new(rustclr_jit::JitTier::new()));
    true
}
