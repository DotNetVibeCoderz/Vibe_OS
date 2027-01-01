//! What every thread has of its own for native code: `errno`, the thread
//! variables of the libraries, the values of its pthread keys.
//!
//! A library built to read its variables straight off the thread register
//! (x86-64's FS, AArch64's TPIDR_EL0) cannot run; those that ask
//! `__tls_get_addr`, as a library that may be loaded late does, can. The
//! register leads to a small block of the thread's own ([`Block`]).

use alloc::alloc::{alloc_zeroed, dealloc};
use alloc::boxed::Box;
use alloc::vec::Vec;
use core::alloc::Layout;
use core::arch::global_asm;
use core::cell::Cell;

use super::elf;
use crate::{sys, threads};

#[derive(Default)]
pub struct Own {
    errno: Cell<i32>,
    /// By the library's number: its variables' first byte, and how they were
    /// allocated.
    blocks: Vec<(usize, Option<Layout>)>,
    /// By the key's number.
    pub values: Vec<usize>,
    /// What functions like `localtime` and `strerror` return a pointer to.
    pub scratch: [u64; 32],
}

/// What the thread register leads to, of each thread's own: at 0 its own
/// address, at 0x28 the guard of `-fstack-protector` (x86-64 code reads both
/// wherever it runs), then the thread's number, which every `lock` of managed
/// code asks for, and what is above.
#[repr(C)]
pub struct Block {
    me: usize,
    _unused: [usize; 4],
    guard: usize,
    id: u64,
    own: *mut Own,
}

impl Block {
    pub const fn new() -> Self {
        Block { me: 0, _unused: [0; 4], guard: super::libc::GUARD_VALUE, id: 0, own: core::ptr::null_mut() }
    }
}

/// RISC-V has no register for it that a program may set: by thread number.
#[cfg(target_arch = "riscv64")]
struct At(*mut Block);
#[cfg(target_arch = "riscv64")]
// SAFETY: only its own thread looks into it.
unsafe impl Send for At {}
#[cfg(target_arch = "riscv64")]
static BLOCKS: rustclr_thread::sync::Mutex<alloc::collections::BTreeMap<u64, At>> = rustclr_thread::sync::Mutex::new(alloc::collections::BTreeMap::new());

fn block() -> *mut Block {
    let at: usize;
    #[cfg(target_arch = "x86_64")]
    unsafe { core::arch::asm!("mov {}, fs:[0]", out(reg) at, options(nostack, readonly, preserves_flags)) };
    #[cfg(target_arch = "aarch64")]
    unsafe { core::arch::asm!("mrs {}, tpidr_el0", out(reg) at, options(nomem, nostack, preserves_flags)) };
    #[cfg(target_arch = "riscv64")]
    { at = BLOCKS.lock().unwrap().get(&id()).map_or(0, |b| b.0 as usize) };
    at as *mut Block
}

/// A thread of the program begins.
///
/// # Safety
/// `block` stays where it is until the thread ends.
pub unsafe fn enter(block: *mut Block) {
    (*block).me = block as usize;
    (*block).id = sys::syscall(threads::THREAD_SELF, 0, 0, 0);
    #[cfg(not(target_arch = "riscv64"))]
    sys::syscall(threads::THREAD_TLS, block as u64, 0, 0);
    #[cfg(target_arch = "riscv64")]
    BLOCKS.lock().unwrap().insert((*block).id, At(block));
}

/// The program's first thread.
pub fn begin() {
    struct First(core::cell::UnsafeCell<Block>);
    // SAFETY: the first thread's alone.
    unsafe impl Sync for First {}
    static FIRST: First = First(core::cell::UnsafeCell::new(Block::new()));
    // SAFETY: a static stays where it is.
    unsafe { enter(FIRST.0.get()) };
}

pub fn id() -> u64 {
    #[cfg(target_arch = "riscv64")]
    return sys::syscall(threads::THREAD_SELF, 0, 0, 0);
    // SAFETY: every thread came through `enter`.
    #[cfg(not(target_arch = "riscv64"))]
    return unsafe { (*block()).id };
}

/// This thread's things. Not to be kept beyond the call it was asked for in.
pub fn own() -> &'static mut Own {
    // SAFETY: it lives until the thread leaves, and is this thread's alone.
    unsafe {
        let block = &mut *block();
        if block.own.is_null() {
            block.own = Box::into_raw(Box::default());
        }
        &mut *block.own
    }
}

pub fn errno() -> &'static Cell<i32> {
    &own().errno
}

/// The thread ends: its keys' destructors run, and its memory goes back.
pub fn leave() {
    // SAFETY: this thread's block.
    let used = unsafe { !(*block()).own.is_null() };
    if used {
        give_back();
    }
    #[cfg(target_arch = "riscv64")]
    BLOCKS.lock().unwrap().remove(&id());
}

fn give_back() {
    // A destructor may set another value; POSIX lets us stop after 4 rounds.
    for _ in 0..4 {
        let values = core::mem::take(&mut own().values);
        let mut ran = false;
        for (key, value) in values.into_iter().enumerate().filter(|(_, v)| *v != 0) {
            if let Some(f) = super::thread::destructor(key) {
                f(value);
                ran = true;
            }
        }
        if !ran {
            break;
        }
    }
    // SAFETY: nobody else has it.
    let own = unsafe { Box::from_raw(core::mem::replace(&mut (*block()).own, core::ptr::null_mut())) };
    for (block, layout) in own.blocks {
        if let Some(layout) = layout {
            // SAFETY: `variable` allocated it so.
            unsafe { dealloc(block as *mut u8, layout) };
        }
    }
}

/// Where this thread's copy of a library's variable is.
extern "C" fn variable(library: usize, offset: usize) -> usize {
    let own = own();
    if own.blocks.len() <= library {
        own.blocks.resize(library + 1, (0, None));
    }
    if own.blocks[library].0 == 0 {
        let Some((first, in_file, size, align)) = elf::module(library).and_then(|l| l.tls) else { return 0 };
        let Ok(layout) = Layout::from_size_align(size.max(1), align.max(16)) else { return 0 };
        // SAFETY: the size is not 0; the image has `in_file` bytes there.
        own.blocks[library] = unsafe {
            let block = alloc_zeroed(layout);
            if block.is_null() {
                sys::print("[native] no memory for a thread's variables\n");
                sys::exit(134);
            }
            core::ptr::copy_nonoverlapping(first as *const u8, block, in_file.min(size));
            (block as usize, Some(layout))
        };
    }
    own.blocks[library].0.wrapping_add(offset)
}

#[no_mangle]
unsafe extern "C" fn bz_native_variable(at: *const [usize; 2]) -> usize {
    let [library, offset] = *at;
    variable(library, offset.wrapping_add(elf::TLS_BIAS))
}

/// The argument word of a descriptor: library and offset in one.
#[cfg(target_arch = "aarch64")]
#[no_mangle]
extern "C" fn bz_native_described(word: usize) -> usize {
    variable(word >> 32, word & 0xFFFF_FFFF)
}

// Some compilers call it with a stack that is 8 bytes off.
#[cfg(target_arch = "x86_64")]
global_asm!(
    ".global bz_native_tls_get_addr",
    "bz_native_tls_get_addr:",
    "push rbp",
    "mov rbp, rsp",
    "and rsp, -16",
    "call bz_native_variable",
    "mov rsp, rbp",
    "pop rbp",
    "ret"
);
#[cfg(target_arch = "aarch64")]
global_asm!(".global bz_native_tls_get_addr", "bz_native_tls_get_addr:", "b bz_native_variable");
#[cfg(target_arch = "riscv64")]
global_asm!(".global bz_native_tls_get_addr", "bz_native_tls_get_addr:", "tail bz_native_variable");

// A descriptor's function gives the distance from TPIDR_EL0, which the caller
// adds, and may change no register but x0.
#[cfg(target_arch = "aarch64")]
global_asm!(
    ".global bz_native_descriptor",
    "bz_native_descriptor:",
    "sub sp, sp, #672",
    "stp x1, x2, [sp]",
    "stp x3, x4, [sp, #16]",
    "stp x5, x6, [sp, #32]",
    "stp x7, x8, [sp, #48]",
    "stp x9, x10, [sp, #64]",
    "stp x11, x12, [sp, #80]",
    "stp x13, x14, [sp, #96]",
    "stp x15, x16, [sp, #112]",
    "stp x17, x18, [sp, #128]",
    "str x30, [sp, #144]",
    "stp q0, q1, [sp, #160]",
    "stp q2, q3, [sp, #192]",
    "stp q4, q5, [sp, #224]",
    "stp q6, q7, [sp, #256]",
    "stp q8, q9, [sp, #288]",
    "stp q10, q11, [sp, #320]",
    "stp q12, q13, [sp, #352]",
    "stp q14, q15, [sp, #384]",
    "stp q16, q17, [sp, #416]",
    "stp q18, q19, [sp, #448]",
    "stp q20, q21, [sp, #480]",
    "stp q22, q23, [sp, #512]",
    "stp q24, q25, [sp, #544]",
    "stp q26, q27, [sp, #576]",
    "stp q28, q29, [sp, #608]",
    "stp q30, q31, [sp, #640]",
    "ldr x0, [x0, #8]",
    "bl bz_native_described",
    "mrs x1, tpidr_el0",
    "sub x0, x0, x1",
    "ldp x1, x2, [sp]",
    "ldp x3, x4, [sp, #16]",
    "ldp x5, x6, [sp, #32]",
    "ldp x7, x8, [sp, #48]",
    "ldp x9, x10, [sp, #64]",
    "ldp x11, x12, [sp, #80]",
    "ldp x13, x14, [sp, #96]",
    "ldp x15, x16, [sp, #112]",
    "ldp x17, x18, [sp, #128]",
    "ldr x30, [sp, #144]",
    "ldp q0, q1, [sp, #160]",
    "ldp q2, q3, [sp, #192]",
    "ldp q4, q5, [sp, #224]",
    "ldp q6, q7, [sp, #256]",
    "ldp q8, q9, [sp, #288]",
    "ldp q10, q11, [sp, #320]",
    "ldp q12, q13, [sp, #352]",
    "ldp q14, q15, [sp, #384]",
    "ldp q16, q17, [sp, #416]",
    "ldp q18, q19, [sp, #448]",
    "ldp q20, q21, [sp, #480]",
    "ldp q22, q23, [sp, #512]",
    "ldp q24, q25, [sp, #544]",
    "ldp q26, q27, [sp, #576]",
    "ldp q28, q29, [sp, #608]",
    "ldp q30, q31, [sp, #640]",
    "add sp, sp, #672",
    "ret"
);

extern "C" {
    pub fn bz_native_tls_get_addr();
    #[cfg(target_arch = "aarch64")]
    fn bz_native_descriptor();
}

/// AArch64's way of asking; the others have no such relocation.
pub fn descriptor() -> usize {
    #[cfg(target_arch = "aarch64")]
    return bz_native_descriptor as *const () as usize;
    #[cfg(not(target_arch = "aarch64"))]
    0
}
