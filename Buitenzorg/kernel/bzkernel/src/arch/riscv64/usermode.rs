//! U-mode (user mode) on RISC-V -- the counterpart of x86 `usermode.rs` and
//! the ARM64 EL0 code, with the same API for the scheduler (`task.rs`):
//!
//! - [`enter_user_thread`] pushes the kernel's callee-saved registers on the
//!   task's own kernel stack and records that stack pointer in the task's
//!   `kctx` (`task::current_kctx_ptr`); the 16 bytes just below it become the
//!   **trap stack top** (`sscratch`, holding the CPU index for `tp`), so traps
//!   from this program land right under the saved frame -- every task takes
//!   its syscalls and interrupts on its own kernel stack, which x86 must
//!   arrange through TSS rsp0 ([`set_syscall_kstack`] is a no-op here). Then
//!   `sepc` = entry, `sstatus.SPP` = U, `SPIE` = 1, a0 = the argument, every
//!   other register cleared, `sret`;
//! - [`exit_user`] (EXIT / THREAD_EXIT, or a fatal fault) jumps back to that
//!   saved stack, so `enter_user_thread` returns the exit code.
//!
//! Syscalls: `ECALL`, a7 = number, a0..a2 = arguments, result in a0 (the
//! Linux RISC-V convention, bz-abi numbers).

use core::arch::{asm, global_asm};

global_asm!(
    r#"
.section .text.bz_user, "ax"

// bz_enter_user(entry, user_sp, arg, kctx_ptr) -> exit code
.global bz_enter_user
bz_enter_user:
    csrci sstatus, 2             // no trap until sret: sscratch is armed below
    addi sp, sp, -112
    sd ra, 0(sp)
    sd s0, 8(sp)
    sd s1, 16(sp)
    sd s2, 24(sp)
    sd s3, 32(sp)
    sd s4, 40(sp)
    sd s5, 48(sp)
    sd s6, 56(sp)
    sd s7, 64(sp)
    sd s8, 72(sp)
    sd s9, 80(sp)
    sd s10, 88(sp)
    sd s11, 96(sp)
    sd sp, 0(a3)
    addi t0, sp, -16             // trap stack top; [t0] = CPU index
    sd tp, 0(t0)
    csrw sscratch, t0
    csrw sepc, a0
    li t1, 0x100                 // SPP = 0: return to U-mode
    csrc sstatus, t1
    li t1, 0x20                  // SPIE: SIE after sret (S-mode interrupts are
                                 // always taken while the hart is in U-mode)
    csrs sstatus, t1
    mv sp, a1
    mv a0, a2
    li ra, 0
    li gp, 0
    li tp, 0
    li t0, 0
    li t1, 0
    li t2, 0
    li s0, 0
    li s1, 0
    li a1, 0
    li a2, 0
    li a3, 0
    li a4, 0
    li a5, 0
    li a6, 0
    li a7, 0
    li s2, 0
    li s3, 0
    li s4, 0
    li s5, 0
    li s6, 0
    li s7, 0
    li s8, 0
    li s9, 0
    li s10, 0
    li s11, 0
    li t3, 0
    li t4, 0
    li t5, 0
    li t6, 0
    sret

// bz_return_to_kernel(code, kctx) -> ! : back onto the saved kernel stack.
.global bz_return_to_kernel
bz_return_to_kernel:
    mv sp, a1
    ld ra, 0(sp)
    ld s0, 8(sp)
    ld s1, 16(sp)
    ld s2, 24(sp)
    ld s3, 32(sp)
    ld s4, 40(sp)
    ld s5, 48(sp)
    ld s6, 56(sp)
    ld s7, 64(sp)
    ld s8, 72(sp)
    ld s9, 80(sp)
    ld s10, 88(sp)
    ld s11, 96(sp)
    addi sp, sp, 112
    ret

// ---- U-mode demo program 1: print, query the ABI, spin for a0 `time`
// ticks (timer interrupts arrive in U-mode; timed with `rdtime`, not an
// iteration count, so a fast host cannot finish before the ticks come),
// compute 1+..+100 (passed through the FP unit), exit with
// (abi << 16) + 5050. Position-independent: copied to a user page.
.option push
.option norelax
.option arch, +f, +d
.balign 16
.global bz_user_demo_start
bz_user_demo_start:
    mv s1, a0                    // spin length in `time` ticks
    lla a0, 1f
    lla a1, 2f
    sub a1, a1, a0
    li a7, 1                     // DEBUG_WRITE
    ecall
    li a7, 0                     // ABI_VERSION
    ecall
    mv s0, a0
    rdtime t1                    // busy-wait s1 ticks (U-mode may read
    add t2, t1, s1               // `time`: scounteren.TM, trap::init)
3:  rdtime t0
    bltu t0, t2, 3b
    li t1, 0
    li t2, 100
4:  add t1, t1, t2
    addi t2, t2, -1
    bnez t2, 4b
    fcvt.d.l ft0, t1             // through the FP unit and back
    fadd.d ft0, ft0, ft0
    fcvt.l.d t1, ft0
    srli t1, t1, 1
    slli a0, s0, 16
    add a0, a0, t1
    li a7, 2                     // EXIT
    ecall
5:  j 5b
1:  .ascii "Hello from U-mode (RISC-V user mode)!\n"
2:
.balign 16
.global bz_user_demo_end
bz_user_demo_end:

// ---- U-mode demo program 2: read a kernel address (must fault).
.global bz_user_fault_start
bz_user_fault_start:
    li a0, 0xffffd00000000000    // the kernel heap
    ld a1, 0(a0)
    li a0, 0                     // reached only if the read succeeded
    li a7, 2
    ecall
6:  j 6b
.balign 16
.global bz_user_fault_end
bz_user_fault_end:
.option pop
"#
);

extern "C" {
    fn bz_enter_user(entry: u64, user_sp: u64, arg: u64, kctx: *mut u64) -> u64;
    fn bz_return_to_kernel(code: u64, kctx: u64) -> !;
    static bz_user_demo_start: u8;
    static bz_user_demo_end: u8;
    static bz_user_fault_start: u8;
    static bz_user_fault_end: u8;
}

/// Nothing per CPU to program: `sscratch` already points at the task's
/// kernel stack while it runs U-mode.
pub fn set_syscall_kstack(_cpu: usize, _top: u64) {}

/// True while the current task's U-mode program is alive (routes EXIT).
pub fn user_active() -> bool {
    crate::task::user_active()
}

/// Run user code (the current task's program) until it exits; interrupts
/// are enabled again afterwards (the boot flow's direct use).
pub fn enter_user(entry: u64, user_stack_top: u64) -> u64 {
    let code = enter_user_thread(entry, user_stack_top, 0);
    super::cpu::enable_interrupts();
    code
}

/// Run a user thread at `entry(arg)` on `user_stack_top`; returns its exit
/// code. Inside the scheduler (which manages the interrupt mask).
pub fn enter_user_thread(entry: u64, user_stack_top: u64, arg: u64) -> u64 {
    crate::task::set_user_active(true);
    let kctx = crate::task::current_kctx_ptr();
    crate::task::kernel_exit(); // U-mode runs without the Big Kernel Lock
    let code = unsafe { bz_enter_user(entry, user_stack_top, arg, kctx) };
    crate::task::set_user_active(false);
    // EXIT longjmped out of dispatch_from_user before it could clear this:
    // later kernel-internal syscalls from this task must not be treated as ring 3
    crate::task::set_in_user_syscall(false);
    code
}

/// End the current U-mode program with `code` (EXIT / THREAD_EXIT / a fault):
/// resume the kernel where `enter_user_thread` was called.
pub fn exit_user(code: u64) -> ! {
    let kctx = unsafe { crate::task::current_kctx_ptr().read() };
    unsafe { bz_return_to_kernel(code, kctx) }
}

fn bytes(start: &u8, end: &u8) -> &'static [u8] {
    let (s, e) = (start as *const u8 as usize, end as *const u8 as usize);
    unsafe { core::slice::from_raw_parts(s as *const u8, e - s) }
}

/// Machine code of the self-test's U-mode programs: (demo, fault).
pub fn demo_programs() -> (&'static [u8], &'static [u8]) {
    unsafe {
        (
            bytes(&bz_user_demo_start, &bz_user_demo_end),
            bytes(&bz_user_fault_start, &bz_user_fault_end),
        )
    }
}

/// Make freshly written code visible to instruction fetch on this hart.
pub fn sync_icache() {
    unsafe { asm!("fence.i", options(nostack)) }
}
