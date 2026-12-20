//! ACPI S3 (suspend to RAM) on PCs.
//!
//! **Suspend** (`suspend`, on CPU 0 -- the firmware wakes the bootstrap
//! processor only):
//! 1. refuse when the machine has a device this kernel cannot bring back
//!    (`unsupported_devices`: virtio, USB, AHCI/NVMe, network cards, HD Audio,
//!    other GPUs -- they would need their own resume code);
//! 2. park the other CPUs: an IPI (`smp::SUSPEND_VECTOR`) makes each save its
//!    context (`capture` + `bz_s3_save`) inside the interrupt handler and spin;
//! 3. save what the platform loses: I/O APIC redirection table, PCI config
//!    headers, the Local APIC registers;
//! 4. copy the AP trampoline to 0x8000 with `s3_resume_entry(0)` as its entry
//!    and point the FACS firmware waking vector at it;
//! 5. save CPU 0's context, flush the caches and write SLP_TYP(S3) | SLP_EN to
//!    PM1a/b_CNT. The machine stops here.
//!
//! **Resume**: the firmware (SeaBIOS / OVMF) resets the machine, sees the S3
//! resume flag and jumps to the waking vector in real mode at CS 0x800 -- the
//! same start a STARTUP IPI gives an AP, so the trampoline takes the CPU to
//! long mode on temporary page tables and calls `s3_resume_entry(cpu)`. That
//! restores control registers, EFER/STAR/LSTAR/SFMASK/FS/GS/PAT, the GDT
//! (clearing the TSS busy bit first), segment registers, the IDT, XCR0 and the
//! FXSAVE area, writes the TSC back (time asleep is not counted by the
//! monotonic clock), and jumps into the saved context: `bz_s3_save` returns a
//! second time, with 1. CPU 0 then reprograms the 8259, the PIT, the I/O APIC,
//! the PCI headers, its Local APIC, the PS/2 controller and mouse, the IDE
//! disks' READ MULTIPLE block, the Bochs display mode and the AC'97 codec, and
//! restarts each AP into `s3_resume_entry(n)`, which returns into its parked
//! interrupt handler. QEMU resets every device on wake-up (a real machine
//! loses their state too), which is what the list above undoes.
//!
//! Tested on QEMU i440fx + SeaBIOS (smoke `[s3]`: `bz.test=s3`, monitor
//! `system_wakeup`); **untested on hardware**.

use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, AtomicU8, AtomicUsize, Ordering};

use crate::arch::cpu::MAX_CPUS;

/// Callee-saved registers + rsp, rip, rflags (`bz_s3_save` / `bz_s3_jump`).
#[repr(C)]
#[derive(Clone, Copy)]
struct Regs([u64; 9]);

#[repr(C)]
#[derive(Clone, Copy)]
struct Ctx {
    regs: Regs,
    cr0: u64,
    cr3: u64,
    cr4: u64,
    xcr0: u64,
    gdt: (u64, u16),
    idt: (u64, u16),
    tr: u16,
    cs: u16,
    ss: u16,
    ds: u16,
    es: u16,
    fs: u16,
    gs: u16,
    msrs: [u64; MSRS.len()],
    lapic: [u32; 8],
}

impl Ctx {
    const ZERO: Ctx = Ctx {
        regs: Regs([0; 9]),
        cr0: 0,
        cr3: 0,
        cr4: 0,
        xcr0: 0,
        gdt: (0, 0),
        idt: (0, 0),
        tr: 0,
        cs: 0,
        ss: 0,
        ds: 0,
        es: 0,
        fs: 0,
        gs: 0,
        msrs: [0; MSRS.len()],
        lapic: [0; 8],
    };
}

#[repr(C, align(16))]
struct Fx([u8; 512]);

/// EFER, STAR, LSTAR, SFMASK, FS base, GS base, kernel GS base, PAT, TSC
/// (restored in this order; the TSC last).
const MSRS: [u32; 9] = [0xC000_0080, 0xC000_0081, 0xC000_0082, 0xC000_0084, 0xC000_0100, 0xC000_0101, 0xC000_0102, 0x277, 0x10];
const TSC_SLOT: usize = 8;

static mut CTX: [Ctx; MAX_CPUS] = [Ctx::ZERO; MAX_CPUS];
static mut FX: [Fx; MAX_CPUS] = [const { Fx([0; 512]) }; MAX_CPUS];

const RESUME_STACK: usize = 16 * 1024;
#[repr(C, align(16))]
struct Stack([u8; RESUME_STACK]);
static mut STACKS: [Stack; MAX_CPUS] = [const { Stack([0; RESUME_STACK]) }; MAX_CPUS];

/// 0 idle, 1 parking (APs spin), 2 sleeping (APs halt), 3 aborted (APs return).
static PHASE: AtomicU8 = AtomicU8::new(0);
const IDLE: u8 = 0;
const PARKING: u8 = 1;
const SLEEPING: u8 = 2;
const ABORT: u8 = 3;
static PARKED: AtomicUsize = AtomicUsize::new(0);
static RESUMED: AtomicUsize = AtomicUsize::new(0);
/// The TSC an AP takes when it comes back (CPU 0's, just before the restart).
static TSC_SYNC: AtomicU64 = AtomicU64::new(0);
/// Suspends completed (tests, `power`).
pub static SUSPENDS: AtomicU64 = AtomicU64::new(0);

core::arch::global_asm!(
    ".global bz_s3_save",
    "bz_s3_save:",
    "    mov [rdi], rbx",
    "    mov [rdi + 8], rbp",
    "    mov [rdi + 16], r12",
    "    mov [rdi + 24], r13",
    "    mov [rdi + 32], r14",
    "    mov [rdi + 40], r15",
    "    lea rax, [rsp + 8]",
    "    mov [rdi + 48], rax",
    "    mov rax, [rsp]",
    "    mov [rdi + 56], rax",
    "    pushfq",
    "    pop rax",
    "    mov [rdi + 64], rax",
    "    xor eax, eax",
    "    ret",
    ".global bz_s3_jump",
    "bz_s3_jump:",
    "    mov rbx, [rdi]",
    "    mov rbp, [rdi + 8]",
    "    mov r12, [rdi + 16]",
    "    mov r13, [rdi + 24]",
    "    mov r14, [rdi + 32]",
    "    mov r15, [rdi + 40]",
    "    mov rsp, [rdi + 48]",
    "    push qword ptr [rdi + 64]",
    "    popfq",
    "    mov eax, 1",
    "    jmp qword ptr [rdi + 56]",
);

extern "C" {
    /// setjmp: 0 now, 1 when `bz_s3_jump` comes back to it.
    fn bz_s3_save(regs: *mut Regs) -> u64;
    fn bz_s3_jump(regs: *const Regs) -> !;
}

fn ctx(cpu: usize) -> *mut Ctx {
    unsafe { core::ptr::addr_of_mut!(CTX[cpu]) }
}

fn rdmsr(m: u32) -> u64 {
    unsafe { x86_64::registers::model_specific::Msr::new(m).read() }
}

fn wrmsr(m: u32, v: u64) {
    unsafe { x86_64::registers::model_specific::Msr::new(m).write(v) }
}

/// Everything but the general registers, for CPU `cpu` (interrupts off).
fn capture(cpu: usize) {
    let c = unsafe { &mut *ctx(cpu) };
    unsafe {
        core::arch::asm!("mov {}, cr0", out(reg) c.cr0);
        core::arch::asm!("mov {}, cr3", out(reg) c.cr3);
        core::arch::asm!("mov {}, cr4", out(reg) c.cr4);
        let mut d = [0u8; 10];
        core::arch::asm!("sgdt [{}]", in(reg) d.as_mut_ptr());
        c.gdt = (u64::from_le_bytes(d[2..10].try_into().unwrap()), u16::from_le_bytes([d[0], d[1]]));
        core::arch::asm!("sidt [{}]", in(reg) d.as_mut_ptr());
        c.idt = (u64::from_le_bytes(d[2..10].try_into().unwrap()), u16::from_le_bytes([d[0], d[1]]));
        core::arch::asm!("str {0:x}", out(reg) c.tr);
        core::arch::asm!("mov {0:x}, cs", out(reg) c.cs);
        core::arch::asm!("mov {0:x}, ss", out(reg) c.ss);
        core::arch::asm!("mov {0:x}, ds", out(reg) c.ds);
        core::arch::asm!("mov {0:x}, es", out(reg) c.es);
        core::arch::asm!("mov {0:x}, fs", out(reg) c.fs);
        core::arch::asm!("mov {0:x}, gs", out(reg) c.gs);
        if c.cr4 & (1 << 18) != 0 {
            let (lo, hi): (u32, u32);
            core::arch::asm!("xgetbv", in("ecx") 0, out("eax") lo, out("edx") hi);
            c.xcr0 = (hi as u64) << 32 | lo as u64;
        }
        core::arch::asm!("fxsave64 [{}]", in(reg) core::ptr::addr_of_mut!(FX[cpu]));
    }
    for (slot, &m) in c.msrs.iter_mut().zip(MSRS.iter()) {
        *slot = rdmsr(m);
    }
    c.lapic = crate::smp::lapic_save();
}

/// Where the trampoline lands after a wake-up (CPU 0) or a restart (APs):
/// temporary page tables, a stack of `STACKS`, interrupts off.
extern "C" fn s3_resume_entry(cpu: u64) -> ! {
    let cpu = cpu as usize;
    let c = unsafe { *ctx(cpu) };
    unsafe {
        wrmsr(MSRS[0], c.msrs[0]); // EFER (SCE, NXE)
        core::arch::asm!("mov cr4, {}", in(reg) c.cr4);
        // GDT: the TSS descriptor is still marked busy from the first `ltr`
        let mut d = [0u8; 10];
        d[0..2].copy_from_slice(&c.gdt.1.to_le_bytes());
        d[2..10].copy_from_slice(&c.gdt.0.to_le_bytes());
        core::arch::asm!("lgdt [{}]", in(reg) d.as_ptr());
        if c.tr != 0 {
            let typ = (c.gdt.0 + c.tr as u64 + 5) as *mut u8;
            typ.write_volatile(typ.read_volatile() & !0x02);
            core::arch::asm!("ltr {0:x}", in(reg) c.tr);
        }
        core::arch::asm!(
            "push {cs}",
            "lea {t}, [rip + 2f]",
            "push {t}",
            "retfq",
            "2:",
            cs = in(reg) c.cs as u64,
            t = out(reg) _,
        );
        core::arch::asm!("mov ss, {0:x}", in(reg) c.ss);
        core::arch::asm!("mov ds, {0:x}", in(reg) c.ds);
        core::arch::asm!("mov es, {0:x}", in(reg) c.es);
        core::arch::asm!("mov fs, {0:x}", in(reg) c.fs);
        core::arch::asm!("mov gs, {0:x}", in(reg) c.gs);
        d[0..2].copy_from_slice(&c.idt.1.to_le_bytes());
        d[2..10].copy_from_slice(&c.idt.0.to_le_bytes());
        core::arch::asm!("lidt [{}]", in(reg) d.as_ptr());
        core::arch::asm!("mov cr3, {}", in(reg) c.cr3);
        core::arch::asm!("mov cr0, {}", in(reg) c.cr0);
        for i in 1..TSC_SLOT {
            wrmsr(MSRS[i], c.msrs[i]);
        }
        // the monotonic clock goes on from where it stopped
        let tsc = if cpu == 0 { c.msrs[TSC_SLOT] } else { TSC_SYNC.load(Ordering::Acquire) };
        wrmsr(MSRS[TSC_SLOT], tsc);
        if c.cr4 & (1 << 18) != 0 {
            core::arch::asm!("xsetbv", in("ecx") 0, in("eax") c.xcr0 as u32, in("edx") (c.xcr0 >> 32) as u32);
        }
        core::arch::asm!("fxrstor64 [{}]", in(reg) core::ptr::addr_of!(FX[cpu]));
        bz_s3_jump(core::ptr::addr_of!((*ctx(cpu)).regs))
    }
}

fn stack_top(cpu: usize) -> u64 {
    (unsafe { core::ptr::addr_of!(STACKS[cpu]) } as u64 + RESUME_STACK as u64) & !0xF
}

/// An AP in the SUSPEND_VECTOR handler (interrupts off): save, then wait for
/// the sleep (halted -- the machine reset ends that) or an abort.
pub fn park_ap() {
    if PHASE.load(Ordering::Acquire) != PARKING {
        return;
    }
    let me = crate::smp::cpu_index();
    capture(me);
    if unsafe { bz_s3_save(core::ptr::addr_of_mut!((*ctx(me)).regs)) } == 0 {
        PARKED.fetch_add(1, Ordering::AcqRel);
        loop {
            match PHASE.load(Ordering::Acquire) {
                ABORT => {
                    PARKED.fetch_sub(1, Ordering::AcqRel);
                    return;
                }
                SLEEPING => unsafe {
                    core::arch::asm!("wbinvd");
                    loop {
                        core::arch::asm!("cli; hlt");
                    }
                },
                _ => core::hint::spin_loop(),
            }
        }
    }
    // restarted after the wake-up, back on the interrupted stack
    crate::smp::lapic_restore(unsafe { &(*ctx(me)).lapic });
    RESUMED.fetch_add(1, Ordering::AcqRel);
}

/// PCI devices this kernel can bring back after S3: host/ISA/PCI bridges and
/// other bridges, the IDE controller, the Bochs/QEMU display, AC'97, the
/// PIIX4 power-management function. Anything else -> refuse.
fn unsupported_devices() -> Vec<String> {
    crate::pci::scan()
        .into_iter()
        .filter(|d| {
            let ok = d.class == 0x06
                || (d.class == 0x01 && d.subclass == 0x01)
                || (d.class == 0x03 && ((d.vendor_id == 0x1234 && d.device_id == 0x1111) || (d.vendor_id == 0x80EE && d.device_id == 0xBEEF)))
                || (d.class == 0x04 && d.subclass == 0x01 && d.vendor_id != 0x1AF4)
                || (d.class == 0x0C && d.subclass == 0x05);
            !ok
        })
        .map(|d| alloc::format!("{:04x}:{:04x} ({})", d.vendor_id, d.device_id, d.class_name()))
        .collect()
}

/// PCI config headers (dwords 1..16: command, BARs, interrupt line) of every function.
fn pci_save() -> Vec<(u8, u8, u8, [u32; 16])> {
    crate::pci::scan()
        .into_iter()
        .map(|d| {
            let mut h = [0u32; 16];
            for (i, w) in h.iter_mut().enumerate() {
                *w = d.read32((i * 4) as u8);
            }
            (d.bus, d.slot, d.function, h)
        })
        .collect()
}

fn pci_restore(saved: &[(u8, u8, u8, [u32; 16])]) {
    for (bus, slot, func, h) in saved {
        // BARs and the rest first, the command register (decode enables) last
        for i in (3..16).rev() {
            crate::pci::write_config_u32(*bus, *slot, *func, (i * 4) as u8, h[i]);
        }
        crate::pci::write_config_u32(*bus, *slot, *func, 0x04, h[1] & 0xFFFF);
    }
}

/// ms of TSC.
fn tsc_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// Suspend to RAM; Ok(report) after the wake-up. Runs on CPU 0 with the BKL.
pub fn suspend() -> Result<String, String> {
    let info = crate::power::s3_info().ok_or_else(|| String::from("firmware tidak menawarkan S3 (tak ada \\_S3_, FACS atau PM1a)"))?;
    if crate::smp::cpu_index() != 0 {
        return Err(String::from("S3 harus dimulai dari CPU 0"));
    }
    let bad = unsupported_devices();
    if !bad.is_empty() {
        return Err(alloc::format!("perangkat tanpa dukungan resume: {}", bad.join(", ")));
    }
    let entry = s3_resume_entry as *const () as u64;
    let Some(vector) = crate::smp::prepare_trampoline(entry, stack_top(0), 0) else {
        return Err(String::from("halaman trampolin 0x8000 tidak tersedia"));
    };
    let wall0 = crate::rtc::read();
    crate::println!("[power] S3: suspending (wake with the power button, or QEMU `system_wakeup`)");
    let was_on = x86_64::instructions::interrupts::are_enabled();
    x86_64::instructions::interrupts::disable();

    // park the other CPUs
    let others = crate::smp::other_cpus();
    PARKED.store(0, Ordering::Release);
    RESUMED.store(0, Ordering::Release);
    PHASE.store(PARKING, Ordering::Release);
    crate::smp::broadcast_suspend();
    let t0 = tsc_ms();
    while PARKED.load(Ordering::Acquire) < others.len() && tsc_ms() - t0 < 2000 {
        core::hint::spin_loop();
    }
    if PARKED.load(Ordering::Acquire) < others.len() {
        PHASE.store(ABORT, Ordering::Release);
        while PARKED.load(Ordering::Acquire) > 0 && tsc_ms() - t0 < 4000 {
            core::hint::spin_loop();
        }
        PHASE.store(IDLE, Ordering::Release);
        if was_on {
            x86_64::instructions::interrupts::enable();
        }
        return Err(alloc::format!("{} dari {} CPU lain tidak berhenti", others.len() - PARKED.load(Ordering::Acquire), others.len()));
    }

    let ioapic = crate::ioapic::save();
    let pci = pci_save();
    let display = crate::bochs_vbe::save();
    let facs = |off| crate::power::facs_ptr(info.facs, off);
    let facs_len = unsafe { (facs(4) as *const u32).read_unaligned() };
    unsafe {
        (facs(12) as *mut u32).write_unaligned(vector as u32); // real-mode waking vector
        if facs_len >= 32 {
            (facs(24) as *mut u64).write_unaligned(0); // no 64-bit one: start in real mode
        }
    }
    clear_wake_status(&info);
    let mut failed = false;
    capture(0);
    if unsafe { bz_s3_save(core::ptr::addr_of_mut!((*ctx(0)).regs)) } == 0 {
        PHASE.store(SLEEPING, Ordering::Release);
        unsafe {
            core::arch::asm!("wbinvd");
            sleep_write(info.pm1a_cnt, info.slp_a);
            if info.pm1b_cnt != 0 {
                sleep_write(info.pm1b_cnt, info.slp_b);
            }
        }
        // QEMU stops at the write; still running after a second = refused.
        let t = unsafe { core::arch::x86_64::_rdtsc() };
        let hz = crate::smp::tsc_hz().max(1_000_000_000);
        while unsafe { core::arch::x86_64::_rdtsc() }.wrapping_sub(t) < hz {
            core::hint::spin_loop();
        }
        // The APs may already be halted: bring everyone back the same way.
        FAILED.store(1, Ordering::Release);
        unsafe { bz_s3_jump(core::ptr::addr_of!((*ctx(0)).regs)) }
    }
    if FAILED.swap(0, Ordering::AcqRel) == 1 {
        failed = true;
    }

    // ---- back (or the firmware refused) ----
    PHASE.store(IDLE, Ordering::Release);
    unsafe { (facs(12) as *mut u32).write_unaligned(0) };
    let mut done = Vec::new();
    crate::interrupts::resume_legacy(); // 8259 + PIT channel 0
    crate::smp::lapic_restore(unsafe { &(*ctx(0)).lapic });
    pci_restore(&pci);
    crate::ioapic::restore(&ioapic);
    clear_wake_status(&info);
    done.push("APIC");
    if crate::mouse::init() {
        done.push("PS/2");
    }
    ps2_keyboard_config();
    let disks = crate::ata::resume();
    if disks > 0 {
        done.push("IDE");
    }
    if display.as_ref().is_some_and(crate::bochs_vbe::restore) {
        done.push("layar");
    }
    if crate::audio::resume() {
        done.push("AC'97");
    }
    // the other CPUs: restart each into its parked interrupt handler
    let mut back = 0;
    for &cpu in &others {
        TSC_SYNC.store(unsafe { core::arch::x86_64::_rdtsc() }, Ordering::Release);
        let before = RESUMED.load(Ordering::Acquire);
        if crate::smp::prepare_trampoline(entry, stack_top(cpu), cpu as u64).is_some()
            && crate::smp::kick_cpu(cpu, || RESUMED.load(Ordering::Acquire) > before)
        {
            back += 1;
        }
    }
    crate::framebuffer::forget_screen();
    crate::wm::screen_overwritten();
    if was_on {
        x86_64::instructions::interrupts::enable();
    }
    if failed {
        return Err(alloc::format!(
            "firmware tidak tidur (SLP_TYP {} ditolak); keadaan dipulihkan, {}/{} CPU lain kembali",
            info.slp_a >> 10,
            back,
            others.len()
        ));
    }
    SUSPENDS.fetch_add(1, Ordering::Relaxed);
    let wall1 = crate::rtc::read();
    let slept = secs_of(&wall1).wrapping_sub(secs_of(&wall0)).rem_euclid(86_400);
    let report = alloc::format!(
        "bangun dari S3 setelah ~{} s; dipulihkan: {}; {}/{} CPU lain kembali",
        slept,
        done.join(", "),
        back,
        others.len()
    );
    crate::println!("[power] S3: {}", report);
    if back < others.len() {
        return Err(report);
    }
    Ok(report)
}

static FAILED: AtomicU8 = AtomicU8::new(0);

/// Seconds of the day of an RTC reading (year, month, day, hour, minute, second).
fn secs_of(t: &(u16, u8, u8, u8, u8, u8)) -> i64 {
    t.3 as i64 * 3600 + t.4 as i64 * 60 + t.5 as i64
}

unsafe fn sleep_write(port: u16, slp: u16) {
    use x86_64::instructions::port::Port;
    let mut p = Port::<u16>::new(port);
    let v = (p.read() & !(0x7 << 10 | 1 << 13)) | slp;
    p.write(v);
    p.write(v | 1 << 13); // SLP_EN
}

/// WAK_STS (bit 15 of PM1_STS) is cleared by writing 1.
fn clear_wake_status(info: &crate::power::S3Info) {
    use x86_64::instructions::port::Port;
    for port in [info.pm1a_evt, info.pm1b_evt] {
        if port != 0 {
            unsafe { Port::<u16>::new(port).write(1 << 15) };
        }
    }
}

/// The 8042 after a reset: keyboard + mouse interrupts on, translation to
/// scan code set 1 on, both clocks running.
fn ps2_keyboard_config() {
    use x86_64::instructions::port::Port;
    let wait_in = || {
        for _ in 0..100_000 {
            if unsafe { Port::<u8>::new(0x64).read() } & 0x02 == 0 {
                return true;
            }
        }
        false
    };
    let wait_out = || {
        for _ in 0..100_000 {
            if unsafe { Port::<u8>::new(0x64).read() } & 0x01 != 0 {
                return true;
            }
        }
        false
    };
    unsafe {
        if !wait_in() {
            return;
        }
        Port::<u8>::new(0x64).write(0x20);
        if !wait_out() {
            return;
        }
        let cfg = (Port::<u8>::new(0x60).read() | 0x43) & !0x30;
        if !wait_in() {
            return;
        }
        Port::<u8>::new(0x64).write(0x60);
        if !wait_in() {
            return;
        }
        Port::<u8>::new(0x60).write(cfg);
        if wait_in() {
            Port::<u8>::new(0x64).write(0xAE); // keyboard port on
        }
    }
}
