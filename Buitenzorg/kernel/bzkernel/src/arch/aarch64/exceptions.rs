//! The EL1 exception vector table (VBAR_EL1): 16 entries of 0x80 bytes —
//! {synchronous, IRQ, FIQ, SError} × {current EL with SP_EL0, current EL with
//! SP_ELx, lower EL AArch64, lower EL AArch32}. Each entry reserves a 272-byte
//! frame, saves x0/x1, and jumps to a common path that saves x2..x30 plus
//! ELR_EL1, SPSR_EL1 and SP_EL0 and calls [`bz_exception`] with the entry
//! index; returning restores all of it and `eret`s.
//!
//! ELR/SPSR/SP_EL0 live in the frame (not just in the registers) because the
//! handler may run with interrupts enabled (syscalls) or switch tasks (timer
//! preemption): a nested exception overwrites ELR/SPSR, and another task's
//! return to EL0 needs *its* user stack pointer in SP_EL0.

use core::arch::{asm, global_asm};
use core::sync::atomic::{AtomicU64, Ordering};

global_asm!(
    r#"
.section .text.bz_vectors, "ax"
.macro BZ_VEC idx
    .balign 0x80
    sub sp, sp, #272
    stp x0, x1, [sp, #0]
    mov x0, #\idx
    b bz_exc_common
.endm

.balign 2048
.global bz_vectors
bz_vectors:
    BZ_VEC 0
    BZ_VEC 1
    BZ_VEC 2
    BZ_VEC 3
    BZ_VEC 4
    BZ_VEC 5
    BZ_VEC 6
    BZ_VEC 7
    BZ_VEC 8
    BZ_VEC 9
    BZ_VEC 10
    BZ_VEC 11
    BZ_VEC 12
    BZ_VEC 13
    BZ_VEC 14
    BZ_VEC 15

bz_exc_common:
    stp x2, x3, [sp, #16]
    stp x4, x5, [sp, #32]
    stp x6, x7, [sp, #48]
    stp x8, x9, [sp, #64]
    stp x10, x11, [sp, #80]
    stp x12, x13, [sp, #96]
    stp x14, x15, [sp, #112]
    stp x16, x17, [sp, #128]
    stp x18, x19, [sp, #144]
    stp x20, x21, [sp, #160]
    stp x22, x23, [sp, #176]
    stp x24, x25, [sp, #192]
    stp x26, x27, [sp, #208]
    stp x28, x29, [sp, #224]
    str x30, [sp, #240]
    mrs x9, elr_el1
    mrs x10, spsr_el1
    mrs x11, sp_el0
    str x9, [sp, #248]
    str x10, [sp, #256]
    str x11, [sp, #264]
    mov x1, sp
    bl bz_exception
    msr daifset, #2              // no interrupt between restoring ELR/SPSR and eret
    ldr x9, [sp, #248]
    ldr x10, [sp, #256]
    ldr x11, [sp, #264]
    msr elr_el1, x9
    msr spsr_el1, x10
    msr sp_el0, x11
    ldp x2, x3, [sp, #16]
    ldp x4, x5, [sp, #32]
    ldp x6, x7, [sp, #48]
    ldp x8, x9, [sp, #64]
    ldp x10, x11, [sp, #80]
    ldp x12, x13, [sp, #96]
    ldp x14, x15, [sp, #112]
    ldp x16, x17, [sp, #128]
    ldp x18, x19, [sp, #144]
    ldp x20, x21, [sp, #160]
    ldp x22, x23, [sp, #176]
    ldp x24, x25, [sp, #192]
    ldp x26, x27, [sp, #208]
    ldp x28, x29, [sp, #224]
    ldr x30, [sp, #240]
    ldp x0, x1, [sp, #0]
    add sp, sp, #272
    eret
"#
);

extern "C" {
    static bz_vectors: u8;
}

static IRQS: AtomicU64 = AtomicU64::new(0);
/// Interrupts taken per CPU.
static IRQS_ON: [AtomicU64; crate::arch::cpu::MAX_CPUS] = [const { AtomicU64::new(0) }; crate::arch::cpu::MAX_CPUS];

/// Most CPUs seen running user code at the same moment (sampled at every
/// interrupt on every CPU).
static MAX_PARALLEL_EL0: AtomicU64 = AtomicU64::new(0);

/// Reset / read the EL0 parallelism peak.
pub fn reset_parallel_peak() {
    MAX_PARALLEL_EL0.store(0, Ordering::SeqCst);
}
pub fn parallel_peak() -> u64 {
    MAX_PARALLEL_EL0.load(Ordering::SeqCst)
}

/// Interrupts CPU `cpu` has taken.
pub fn irqs_on(cpu: usize) -> u64 {
    IRQS_ON.get(cpu).map(|c| c.load(Ordering::Relaxed)).unwrap_or(0)
}
static IRQS_FROM_EL0: AtomicU64 = AtomicU64::new(0);
static SVCS: AtomicU64 = AtomicU64::new(0);

/// Install the vector table on this CPU.
///
/// Limine may enter the kernel in EL1t (running on SP_EL0). An exception
/// taken at EL1 always switches to SP_EL1, which would then be whatever the
/// loader left there — the first IRQ faulted writing its frame past the end
/// of the kernel image. So move onto SP_EL1 first, with the very same stack
/// pointer value (the running Rust frame stays valid).
pub fn init() {
    super::context::enable_fp();
    unsafe {
        asm!(
            "mrs {t}, spsel",
            "cbnz {t}, 1f",
            "mov {t}, sp",
            "msr spsel, #1",
            "mov sp, {t}",
            "1:",
            t = out(reg) _,
            options(nostack)
        );
        let base = &bz_vectors as *const u8 as u64;
        asm!("msr vbar_el1, {}", "isb", in(reg) base, options(nostack));
    }
}

/// Interrupts taken so far.
pub fn irq_count() -> u64 {
    IRQS.load(Ordering::Relaxed)
}

/// (interrupts taken while EL0 code ran, SVC calls served).
pub fn el0_stats() -> (u64, u64) {
    (IRQS_FROM_EL0.load(Ordering::Relaxed), SVCS.load(Ordering::Relaxed))
}

const EC_SVC64: u64 = 0x15;

/// Per-CPU "a device probe is in progress" flags: a data abort from EL1
/// while set is not fatal -- the faulting load is skipped and recorded.
static PROBING: [core::sync::atomic::AtomicBool; 16] = [const { core::sync::atomic::AtomicBool::new(false) }; 16];
static PROBE_FAULT: [core::sync::atomic::AtomicBool; 16] = [const { core::sync::atomic::AtomicBool::new(false) }; 16];

/// Read a 32-bit device register that may not exist (an emulator without
/// the block raises a synchronous external abort): None if the read faulted.
pub fn probe_read32(addr: u64) -> Option<u32> {
    let c = super::cpu::id() % 16;
    PROBE_FAULT[c].store(false, Ordering::SeqCst);
    PROBING[c].store(true, Ordering::SeqCst);
    let v: u64;
    unsafe { asm!("mov {v}, xzr", "ldr {v:w}, [{a}]", v = out(reg) v, a = in(reg) addr, options(nostack)) };
    PROBING[c].store(false, Ordering::SeqCst);
    if PROBE_FAULT[c].load(Ordering::SeqCst) { None } else { Some(v as u32) }
}

/// What an identification register shows a program (`mrs x, id_aa64isar0_el1`
/// and its neighbours), None when this is no such read. The CPU refuses it
/// at EL0; Linux answers it, and native libraries choose their code by it.
/// Shown is what a program may use as it is: neither pointer authentication
/// (no keys are set) nor SVE (its registers are not switched).
fn identification(instruction: u32) -> Option<u64> {
    if instruction & 0xFFFF_F000 != 0xD538_0000 {
        return None; // op0 3, op1 0, CRn 0
    }
    let (isar0, isar1, pfr0, midr): (u64, u64, u64, u64);
    unsafe {
        asm!("mrs {}, id_aa64isar0_el1", out(reg) isar0, options(nomem, nostack));
        asm!("mrs {}, id_aa64isar1_el1", out(reg) isar1, options(nomem, nostack));
        asm!("mrs {}, id_aa64pfr0_el1", out(reg) pfr0, options(nomem, nostack));
        asm!("mrs {}, midr_el1", out(reg) midr, options(nomem, nostack));
    }
    Some(match (instruction >> 8 & 15, instruction >> 5 & 7) {
        (0, 0) => midr,
        (4, 0) => pfr0 & 0x00FF_0000 | 0x11, // FP and AdvSIMD; EL0 and EL1 run AArch64
        (6, 0) => isar0 & !(0xF << 56),
        (6, 1) => isar1 & 0x00FF_F0FF_00FF_F00F,
        _ => 0,
    })
}

const KINDS: [&str; 4] = ["synchronous", "IRQ", "FIQ", "SError"];
const ORIGINS: [&str; 4] = ["EL1 (SP_EL0)", "EL1", "EL0 (AArch64)", "EL0 (AArch32)"];

/// `frame` holds x0..x30 of the interrupted code (x0 at index 0); the
/// syscall result is written back into x0.
#[no_mangle]
extern "C" fn bz_exception(index: u64, frame: *mut u64) {
    let kind = (index & 3) as usize;
    let from_el0 = index >= 8;
    if kind == 1 {
        IRQS.fetch_add(1, Ordering::Relaxed);
        IRQS_ON[super::cpu::id()].fetch_add(1, Ordering::Relaxed);
        if from_el0 {
            IRQS_FROM_EL0.fetch_add(1, Ordering::Relaxed);
            let n = (0..super::smp::cpus_online()).filter(|&c| crate::task::cpu_runs_user(c)).count() as u64;
            MAX_PARALLEL_EL0.fetch_max(n, Ordering::Relaxed);
        }
        // Acknowledged + EOI'd inside; a timer tick then may switch tasks
        // (ring-3 code is always preemptible, kernel code only in the demo).
        if super::gic::handle_irq() == Some(super::timer::INTID) {
            crate::appprof::sample(unsafe { frame.add(31).read() }, from_el0);
            // a debugged program asked to pause: one software step, then it traps
            if from_el0 && crate::debug::pause_due() {
                unsafe { frame.add(32).write(frame.add(32).read() | (1 << 21)) }; // SPSR.SS
                super::cpu::software_step(true);
            }
            if super::cpu::id() == 0 {
                crate::task::preempt(from_el0);
            } else {
                crate::task::ap_timer(from_el0);
            }
        }
        return;
    }
    let (esr, elr, far): (u64, u64, u64);
    unsafe {
        asm!("mrs {}, esr_el1", out(reg) esr, options(nomem, nostack));
        asm!("mrs {}, elr_el1", out(reg) elr, options(nomem, nostack));
        asm!("mrs {}, far_el1", out(reg) far, options(nomem, nostack));
    }
    if from_el0 && kind == 0 {
        if esr >> 26 == EC_SVC64 {
            SVCS.fetch_add(1, Ordering::Relaxed);
            let r = unsafe {
                let f = frame;
                crate::el0_syscall(f.add(8).read(), f.read(), f.add(1).read(), f.add(2).read())
            };
            unsafe { frame.write(r) };
            return;
        }
        // An instruction the CPU does not run at EL0 (EC 0), or a refused
        // system register (0x18).
        if esr >> 26 == 0 || esr >> 26 == 0x18 {
            let instruction = unsafe { core::ptr::read_volatile(elr as *const u32) };
            if let Some(value) = identification(instruction) {
                unsafe {
                    if instruction & 31 != 31 {
                        frame.add((instruction & 31) as usize).write(value);
                    }
                    frame.add(31).write(elr + 4);
                }
                return;
            }
        }
        // Memory it may use that has no frame yet (`mmap_prot::LAZY`): a data
        // abort for a missing translation. ISS.WnR: a write.
        if esr >> 26 == 0x24 && esr & 0x3C == 0x04 && crate::memory::touched(far, esr & (1 << 6) != 0) {
            return;
        }
        // BRK / a finished software step: the debugger
        if esr >> 26 == 0x3C || esr >> 26 == 0x32 {
            crate::el0_debug(frame, esr >> 26 == 0x32);
            return;
        }
        // Any other synchronous exception from user code (bad access,
        // undefined instruction, ...) ends that program, not the kernel.
        // A data abort on a null pointer (+ field offset) goes to the
        // program's NullReferenceException handler when it registered one
        // (FAULT_HANDLER): as if the faulting load had been `bl handler`
        // (x30 = fault address + 4, so `return - 1` lies in the faulting
        // method for an unwinder).
        if esr >> 26 == 0x24 && far < 0x10000 {
            let pid = crate::task::current_space().id;
            if pid != 0 {
                if let Some(h) = crate::process::fault_handler(pid, bz_abi::fault_kind::NULL_REFERENCE) {
                    unsafe {
                        frame.add(30).write(elr + 4);
                        frame.add(31).write(h);
                    }
                    return;
                }
            }
        }
        let (lr, sp) = unsafe { (frame.add(30).read(), frame.add(33).read()) };
        crate::el0_fault(esr, far, elr, sp, lr);
    }
    // A data abort inside `probe_read32`: skip the load (ELR is saved at
    // frame[31] and restored before eret) and report it.
    if !from_el0 && kind == 0 && esr >> 26 == 0x25 {
        let c = super::cpu::id() % 16;
        if PROBING[c].load(Ordering::SeqCst) {
            PROBE_FAULT[c].store(true, Ordering::SeqCst);
            unsafe { frame.add(31).write(elr + 4) };
            return;
        }
    }
    panic!(
        "{} exception from {}: ESR_EL1={:#x} (EC={:#x}) ELR_EL1={:#x} FAR_EL1={:#x}",
        KINDS[kind],
        ORIGINS[(index >> 2) as usize & 3],
        esr,
        esr >> 26,
        elr,
        far
    );
}
