//! RustCLR's JIT tier on Buitenzorg: methods called often enough are compiled
//! to machine code by `rustclr-jit` and run natively; everything the code
//! generator declines stays in the interpreter, so turning this on can change
//! how fast a program runs, never what it prints.
//!
//! Executable memory comes from the kernel: MMAP read-write, the code copied
//! in, then MPROTECT read + execute (never writable and executable at once;
//! the kernel syncs the instruction cache on that call), MUNMAP when dropped.
//!
//! On x86-64 RustCLR's full tier (`JitTier`: objects, arrays, calls, floats,
//! safe points). On AArch64 and RISC-V its `LeafTier`: the baseline backends
//! of those machines compile integer methods (integer arguments, locals and
//! result, no objects; calls to themselves or other such methods) and the
//! rest stays interpreted. `--nojit` turns either off.
//!
//! Compiled recursion runs on the machine stack: the main interpreter stack
//! is 16 MiB and a worker thread's 2 MiB, so the x86-64 tier gets a 1 MiB
//! budget per entry (`set_stack_budget`; RustCLR's default of 16 MiB would
//! run off a worker's stack -- or the main one, below the interpreter's own
//! frames -- before raising StackOverflowException). `LeafTier` keeps its own
//! 256 KiB limit.

use crate::sys;

const MUNMAP: u64 = 15;
const PROT_RX: u64 = 1 | 4;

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

/// Installs the tier when the platform and the arguments allow it. Returns
/// whether it is on.
pub fn install(interp: &mut rustclr_core::Interpreter, forced: Option<bool>) -> bool {
    if forced == Some(false) {
        return false;
    }
    rustclr_jit::codepage::set_hooks(rustclr_jit::codepage::Hooks { allocate, make_executable, release });
    if cfg!(target_arch = "x86_64") {
        rustclr_jit::set_stack_budget(1 << 20);
        interp.native_tier = Some(alloc::boxed::Box::new(rustclr_jit::JitTier::new()));
        return true;
    }
    match rustclr_jit::LeafTier::for_this_machine(32) {
        Some(t) => {
            interp.native_tier = Some(alloc::boxed::Box::new(t));
            true
        }
        None => false,
    }
}
