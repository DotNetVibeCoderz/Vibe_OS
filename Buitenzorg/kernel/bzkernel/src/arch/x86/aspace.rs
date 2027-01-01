//! Per-process user address spaces (multi-process increment 1).
//!
//! Every ring-3 program links at the same addresses (image at 0x40_0000, mmap
//! arena at 0x2000_0000, stack at 0x7000_0000), so two programs can only be
//! resident at once if each gets its own mapping of the user half.
//!
//! The whole user half (`memory::USER_ADDR_MAX`) lies under PML4[0]. Rather
//! than giving each process a full page table hierarchy (and having to keep
//! kernel mappings in sync across copies), a process owns just the table that
//! entry points to, its PDPT, and what is below it; switching processes
//! rewrites PML4[0] of the one shared hierarchy and flushes the TLB. Kernel
//! mappings are shared by construction, so anything the kernel maps later is
//! visible to every process.
//!
//! Space id 0 is the kernel's own ("base") space, used by kernel tasks.
//! Process space ids double as process ids (see `process.rs`).
//!
//! When a space dies (`destroy`), every frame it owns goes back to the frame
//! allocator: user pages, and the page tables under its PDPT with that.
//!
//! SMP (increment 3): the bootstrap CPU keeps using the bootloader's
//! hierarchy (the *master*). Every application processor runs on its own root:
//! a private PML4 whose entry 0 is that of the space the AP is running
//! ([`install_on_ap`]); everything else is copied from the master on each
//! install, so the kernel mappings are the same pointers on every CPU and
//! anything the kernel maps later shows up on the APs at their next task
//! switch.

use core::sync::atomic::{AtomicU64, Ordering};

use crate::memory;

const PTE_PRESENT: u64 = 1 << 0;
const PTE_WRITABLE: u64 = 1 << 1;
const PTE_USER: u64 = 1 << 2;
const PTE_NX: u64 = 1 << 63;
const PTE_ADDR_MASK: u64 = 0x000F_FFFF_FFFF_F000;

/// A process's private table for the user half.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct Space {
    pub id: u64,
    pub pdpt: u64, // physical address
}

/// The kernel's own PML4[0], restored for space 0.
static BASE: AtomicU64 = AtomicU64::new(0);
/// Id of the space installed in the master PML4 (CPU 0).
static CURRENT: AtomicU64 = AtomicU64::new(0);

const MAX_CPUS: usize = crate::arch::cpu::MAX_CPUS;
/// Kernel virtual address of the master PML4 (the BSP's).
static MASTER_PML4: AtomicU64 = AtomicU64::new(0);
/// Per-AP root: its PML4, physical and in kernel virtual addresses.
static AP_ROOT_PHYS: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(0) }; MAX_CPUS];
static AP_PML4: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(0) }; MAX_CPUS];
/// Space installed on each AP (u64::MAX = none yet).
static AP_SPACE: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(u64::MAX) }; MAX_CPUS];

/// Build AP `cpu`'s private root (on the BSP, before the AP starts). Returns
/// the physical address to load into its CR3.
pub fn create_ap_root(cpu: usize) -> Option<u64> {
    if !ready() || cpu == 0 || cpu >= MAX_CPUS {
        return None;
    }
    let pml4_phys = alloc_zeroed_frame()?;
    AP_ROOT_PHYS[cpu].store(pml4_phys, Ordering::SeqCst);
    AP_PML4[cpu].store(memory::phys_to_virt(pml4_phys), Ordering::SeqCst);
    refresh_ap_root(cpu, kernel());
    AP_SPACE[cpu].store(0, Ordering::SeqCst);
    Some(pml4_phys)
}

/// AP `cpu`'s root: the master's kernel half (PML4 entries 1..512) and the
/// user half of `space`.
fn refresh_ap_root(cpu: usize, space: Space) {
    let master = MASTER_PML4.load(Ordering::Relaxed) as *const u64;
    let pml4 = AP_PML4[cpu].load(Ordering::Relaxed) as *mut u64;
    unsafe {
        for i in 1..512 {
            pml4.add(i).write_volatile(master.add(i).read_volatile());
        }
        pml4.write_volatile(entry(space));
    }
}

/// PML4[0] of `space`. The kernel space always gets its recorded entry back
/// (tasks created before `init` carry a placeholder copy of it).
fn entry(space: Space) -> u64 {
    match space.id {
        0 => BASE.load(Ordering::Relaxed),
        _ => space.pdpt | PTE_PRESENT | PTE_WRITABLE | PTE_USER,
    }
}

/// Install `space` on application processor `cpu` (called on that CPU, with
/// interrupts disabled): refresh the kernel half from the master, set the
/// user half, flush this CPU's TLB.
fn install_on_ap(cpu: usize, space: Space) {
    if AP_PML4[cpu].load(Ordering::Relaxed) == 0 {
        return;
    }
    refresh_ap_root(cpu, space);
    AP_SPACE[cpu].store(space.id, Ordering::SeqCst);
    crate::arch::cpu::flush_tlb();
}

/// AP `cpu`'s root page table (physical), for its CR3.
pub fn ap_root(cpu: usize) -> u64 {
    AP_ROOT_PHYS[cpu].load(Ordering::SeqCst)
}

/// True if some AP still has `space_id` installed.
fn installed_on_an_ap(space_id: u64) -> bool {
    AP_SPACE.iter().any(|s| s.load(Ordering::SeqCst) == space_id)
}

fn this_cpu() -> usize {
    crate::smp::cpu_index()
}

/// The kernel's base space.
pub fn kernel() -> Space {
    Space { id: 0, pdpt: BASE.load(Ordering::Relaxed) & PTE_ADDR_MASK }
}

/// Id of the space currently installed.
pub fn current_id() -> u64 {
    match this_cpu() {
        0 => CURRENT.load(Ordering::SeqCst),
        c => AP_SPACE[c].load(Ordering::SeqCst),
    }
}

fn ready() -> bool {
    BASE.load(Ordering::Relaxed) != 0
}

/// Record the kernel's own user half. Must run after `memory::install_ctx`.
/// Creates an empty table if the bootloader left none, so the base never
/// changes afterwards.
pub fn init() {
    use x86_64::registers::control::Cr3;
    let (l4, _) = Cr3::read();
    let l4_virt = memory::phys_to_virt(l4.start_address().as_u64()) as *mut u64;
    MASTER_PML4.store(l4_virt as u64, Ordering::SeqCst);
    let mut pml4e = unsafe { core::ptr::read_volatile(l4_virt) };
    if pml4e & PTE_PRESENT == 0 {
        // No identity map below the kernel (Limine, base revision >= 1): the
        // user half starts out empty. Give it a PDPT of its own.
        let phys = alloc_zeroed_frame().expect("aspace: out of frames");
        pml4e = phys | PTE_PRESENT | PTE_WRITABLE | PTE_USER;
        unsafe { core::ptr::write_volatile(l4_virt, pml4e) };
        crate::arch::cpu::flush_tlb();
    }
    assert!(pml4e & (1 << 7) == 0, "aspace: huge page at PML4[0]");
    // PML4[0] is the root of the whole user half: open it to ring 3 now. The
    // bootloader's entry has no USER bit (and may have NX); `make_user_path`
    // used to fix it at the first user mapping -- but only in the tables of
    // the CPU that mapped. When the first program since boot was loaded by a
    // kernel task on an AP, that CPU's private copy was fixed (and overwritten
    // from the master at its next install), and the program faulted on its
    // first instruction once it ran on CPU 0 (PROTECTION_VIOLATION |
    // INSTRUCTION_FETCH at 0x400000). The kernel-only parts of the user half
    // stay protected one level down (PDPT entries without USER).
    if pml4e & PTE_USER == 0 || pml4e & PTE_NX != 0 {
        pml4e = (pml4e | PTE_USER) & !PTE_NX;
        unsafe { core::ptr::write_volatile(l4_virt, pml4e) };
        crate::arch::cpu::flush_tlb();
    }
    BASE.store(pml4e, Ordering::SeqCst);
    // Report the loader's 2 MiB slots inside the user half: the kernel's own
    // space keeps them, a process does not have them (see `create`).
    let pdpt = memory::phys_to_virt(pml4e & PTE_ADDR_MASK) as *const u64;
    for slot in 0..(memory::USER_ADDR_MAX >> 30) as usize {
        let e = unsafe { core::ptr::read_volatile(pdpt.add(slot)) };
        if e & PTE_PRESENT == 0 {
            continue;
        }
        if e & (1 << 7) != 0 {
            crate::println!("[aspace] loader mapping in the user half at {:#x}, 1 GiB (kernel space only)", (slot as u64) << 30);
            continue;
        }
        let pd = memory::phys_to_virt(e & PTE_ADDR_MASK) as *const u64;
        for i in 0..512 {
            let pde = unsafe { core::ptr::read_volatile(pd.add(i)) };
            if pde & PTE_PRESENT != 0 && pde & PTE_USER == 0 {
                let va = (slot as u64) << 30 | (i as u64) << 21;
                crate::println!("[aspace] loader mapping in the user half at {:#x} (kernel space only)", va);
            }
        }
    }
    crate::println!("[aspace] per-process address spaces ready ({} GiB each)", memory::USER_ADDR_MAX >> 30);
}

fn alloc_zeroed_frame() -> Option<u64> {
    memory::with_ctx(|ctx| {
        let phys = ctx.frames.alloc()?;
        unsafe { core::ptr::write_bytes(memory::phys_to_virt(phys) as *mut u8, 0, 4096) };
        Some(phys)
    })
}

/// Create a fresh, empty user address space with id `id`.
///
/// Nothing of the kernel's user half is in it. The BIOS loader leaves two of
/// its own 2 MiB blocks there, for the moment it hands over (its context
/// switch, its GDT), and processes used to share them: a program large enough
/// to reach the second one (at 0x1400000 or so) was then mapped into the
/// *kernel's* page table, which went to the frame allocator with the program.
pub fn create(id: u64) -> Result<Space, &'static str> {
    if !ready() {
        return Err("address spaces not initialized");
    }
    let pdpt = alloc_zeroed_frame().ok_or("out of frames")?;
    memory::mmap_space_create(id);
    Ok(Space { id, pdpt })
}

/// A new space has nothing mapped, whatever the loader left in the kernel's.
pub fn self_test() -> bool {
    const PROBE: u64 = u64::MAX - 1; // no process has this id
    let Ok(space) = create(PROBE) else { return false };
    let pdpt = memory::phys_to_virt(space.pdpt) as *const u64;
    let empty = (0..512).all(|i| unsafe { pdpt.add(i).read_volatile() } == 0);
    destroy(space) == 1 && empty
}

/// Tear down a dead space: free every user page and every page table of its
/// user half, then drop its mmap arena. It must not be installed (callers
/// switch to another space first) and none of its tasks may ever run again.
/// Returns the number of frames freed.
pub fn destroy(space: Space) -> u64 {
    if space.id == 0 {
        return 0;
    }
    assert!(CURRENT.load(Ordering::SeqCst) != space.id, "aspace: destroying the installed space");
    assert!(!installed_on_an_ap(space.id), "aspace: destroying a space installed on an AP");
    /// `t` is a PDPT (level 3), a page directory (2) or a page table (1).
    fn free_table(t: u64, level: u32, freed: &mut u64) {
        let table = memory::phys_to_virt(t) as *const u64;
        for i in 0..512 {
            let e = unsafe { core::ptr::read_volatile(table.add(i)) };
            if e & PTE_PRESENT == 0 || e & PTE_USER == 0 {
                continue;
            }
            if level > 1 {
                if e & (1 << 7) == 0 {
                    free_table(e & PTE_ADDR_MASK, level - 1, freed);
                }
            } else if e & crate::arch::x86::paging::PTE_SHARED == 0 {
                memory::free_frame(e & PTE_ADDR_MASK);
                *freed += 1;
            }
        }
        memory::free_frame(t);
        *freed += 1;
    }
    let mut freed = 0;
    free_table(space.pdpt, 3, &mut freed);
    memory::mmap_space_destroy(space.id);
    freed
}

/// Install `space` into the shared hierarchy (no-op if already current) and flush
/// the TLB. Call with interrupts disabled.
pub fn install(space: Space) {
    let c = this_cpu();
    if c != 0 {
        // An application processor: its own root.
        if AP_SPACE[c].load(Ordering::SeqCst) != space.id {
            install_on_ap(c, space);
        }
        return;
    }
    if !ready() || CURRENT.load(Ordering::SeqCst) == space.id {
        return;
    }
    unsafe { core::ptr::write_volatile(MASTER_PML4.load(Ordering::Relaxed) as *mut u64, entry(space)) };
    CURRENT.store(space.id, Ordering::SeqCst);
    crate::arch::cpu::flush_tlb();
}
