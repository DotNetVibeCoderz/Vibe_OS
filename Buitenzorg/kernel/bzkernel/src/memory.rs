//! Physical frame allocator + memory policy (v0.2 "Akar": memory manager).
//!
//! Architecture-neutral: page tables are reached through the `arch::paging`
//! HAL (map / unmap / protect with neutral [`Flags`], plus the ring-3 access
//! check), and physical frames are plain `u64` addresses.

use core::sync::atomic::{AtomicU64, Ordering};

use crate::boot::MemRegion;

use crate::arch::paging::{self, Flags, PageMap};

/// The bootloader's complete-physical-memory mapping offset, stored so other
/// modules (e.g. the ELF loader) can convert a physical frame to a writable
/// kernel virtual address.
static PHYS_OFFSET: AtomicU64 = AtomicU64::new(0);

/// Virtual address at which physical address `phys` is mapped by the kernel.
pub fn phys_to_virt(phys: u64) -> u64 {
    PHYS_OFFSET.load(Ordering::Relaxed) + phys
}

static TOTAL_USABLE_MIB: AtomicU64 = AtomicU64::new(0);

/// Record total usable physical memory (MiB) for SYS_STAT.
pub fn set_total_usable_mib(mib: u64) {
    TOTAL_USABLE_MIB.store(mib, Ordering::Relaxed);
}

/// Total usable physical memory in MiB.
pub fn total_usable_mib() -> u64 {
    TOTAL_USABLE_MIB.load(Ordering::Relaxed)
}

/// Upper bound of the ring-3 address space. Everything a user app can legally
/// touch lives below this: the app image at 0x40_0000, the mmap arena
/// (0x2000_0000..0x6000_0000 and from 0x1_0000_0000) and the user stack at
/// 0x7000_0000. Every kernel mapping — the heap at 0x4444_4444_0000, the
/// complete-physical-memory window and the kernel image itself — is above it.
/// Sv39 (RISC-V) ends the lower half at 256 GiB.
pub const USER_ADDR_MAX: u64 = 0x20_0000_0000; // 128 GiB

/// Check that `[ptr, ptr+len)` is memory the calling ring-3 app may legitimately
/// hand to the kernel: inside the user half, mapped, and marked
/// `USER_ACCESSIBLE` (plus writable when `need_write`).
///
/// **Why this exists (security hardening for v1.0):** syscalls copy through raw
/// pointers supplied by ring 3. Without this check an app could pass a *kernel*
/// address and have the kernel read it back out (`DEBUG_WRITE` — an information
/// leak) or, far worse, write into it (`FS_READ`, `PROC_LIST`, `PKG_LIST`,
/// `NET_RECV` all copy results to a user buffer) — an arbitrary kernel write,
/// i.e. full privilege escalation from an unprivileged app. An unmapped
/// address was equally fatal in a different way: the kernel would take a page
/// fault inside the syscall and die. Callers must reject the syscall when this
/// returns false.
pub fn validate_user_range(ptr: u64, len: u64, need_write: bool) -> bool {
    if len == 0 {
        return ptr != 0; // a zero-length buffer is fine, a null pointer is not
    }
    if ptr == 0 {
        return false;
    }
    // No wrap-around, and the whole range must stay in the user half.
    let end = match ptr.checked_add(len) {
        Some(e) => e,
        None => return false,
    };
    if end > USER_ADDR_MAX {
        return false;
    }
    // Every page in the range must be present and user-accessible.
    let first = ptr & !0xFFF;
    let last = (end - 1) & !0xFFF;
    let mut page = first;
    loop {
        match paging::user_access(page) {
            Some((user, writable)) => {
                if !user || (need_write && !writable) {
                    return false;
                }
            }
            None => {
                if !commit_touched(page, need_write) {
                    return false;
                }
            }
        }
        if page == last {
            break;
        }
        page += 4096;
    }
    true
}

/// Like [`validate_user_range`], but for a NUL-terminated string: checks that
/// the bytes up to the terminator (at most `max`) are readable user memory.
/// Returns the length found, or `None` if the string runs out of valid memory.
pub fn validate_user_cstr(ptr: u64, max: u64) -> Option<u64> {
    if ptr == 0 || ptr >= USER_ADDR_MAX {
        return None;
    }
    let mut n = 0u64;
    while n < max {
        // Re-validate on every page boundary (and for the first byte).
        if n == 0 || (ptr + n) & 0xFFF == 0 {
            if !validate_user_range(ptr + n, 1, false) {
                return None;
            }
        }
        let b = unsafe { core::ptr::read_volatile((ptr + n) as *const u8) };
        if b == 0 {
            return Some(n);
        }
        n += 1;
    }
    None // no terminator within `max`
}

/// Record the bootloader's physical-memory offset and wrap the active page
/// tables.
///
/// # Safety
/// The full physical memory must be mapped at `physical_memory_offset`, and
/// this may be called only once.
pub unsafe fn init(physical_memory_offset: u64) -> PageMap {
    PHYS_OFFSET.store(physical_memory_offset, Ordering::Relaxed);
    unsafe { paging::init(physical_memory_offset) }
}

/// Protection of a user data page (stack, heap): read/write, not executable.
const USER_DATA: Flags = Flags { write: true, user: true, exec: false };

/// Map `count` writable, user-accessible pages at `base`. Returns the top
/// address (for a user stack) and the list of mapped page addresses (for
/// teardown). Frames are zeroed.
pub fn map_user_region(
    base: u64,
    count: u64,
    ctx: &mut MemCtx,
) -> Result<(u64, alloc::vec::Vec<u64>), &'static str> {
    let pages = map_user_region_flags(base, count, USER_DATA, ctx)?;
    Ok((base + count * 4096, pages))
}

/// Give the program its own copy of the page at `va`, which it shares with
/// others (`elf::load`), with the same protection: before it is written to.
pub fn make_private(va: u64, ctx: &mut MemCtx) -> bool {
    let page = va & !0xFFF;
    let Some((_, write)) = paging::user_access(page) else { return false };
    let flags = Flags { write, user: true, exec: paging::user_exec(page) };
    let Some(own) = ctx.frames.alloc() else { return false };
    let Some(shared) = paging::unmap(&mut ctx.mapper, page) else {
        ctx.frames.free(own);
        return false;
    };
    unsafe { core::ptr::copy_nonoverlapping(phys_to_virt(shared) as *const u8, phys_to_virt(own) as *mut u8, 4096) };
    if flags.exec {
        crate::arch::cpu::sync_code(phys_to_virt(own), 4096);
    }
    paging::map(&mut ctx.mapper, &mut ctx.frames, page, own, flags).is_ok()
}

/// Unmap a set of user pages (this CPU's TLB is flushed); returns their
/// frames, which the caller hands to [`release_frames`] once it has let go of
/// the paging context.
pub fn unmap_user_pages(pages: &[u64], ctx: &mut MemCtx) -> alloc::vec::Vec<u64> {
    let mut frames = alloc::vec::Vec::new();
    for &addr in pages {
        if let Some(phys) = paging::unmap(&mut ctx.mapper, addr) {
            frames.push(phys);
        }
    }
    crate::arch::cpu::flush_tlb();
    frames
}

/// Free frames that were just unmapped: first make every other CPU drop stale
/// translations (TLB shootdown), then give the frames back — never the other
/// way round, or a CPU could still reach a frame that was handed out again.
/// Must be called with no lock held: the shootdown waits for other CPUs, and
/// one of them may be spinning on that lock with interrupts off.
pub fn release_frames(frames: alloc::vec::Vec<u64>) {
    if frames.is_empty() {
        return;
    }
    crate::arch::cpu::flush_tlb_everywhere();
    with_ctx(|ctx| {
        for f in frames {
            ctx.frames.free(f);
        }
    });
}

// --- User-space anonymous mmap arena (v0.15 "Matang" managed-runtime PAL) ----
//
// A per-process arena the ring-3 C# runtime uses for its managed heap and its
// threads' stacks (via the MMAP/MPROTECT/MUNMAP syscalls); addresses given back
// are handed out again. It sits above the program image
// (0x40_0000) and below the user stack (0x7000_0000); what does not fit there
// any more is above 4 GiB. Each address space
// (`aspace.rs`) has its own arena, keyed by space id, so concurrent processes
// hand out the same virtual ranges from their own page directories.

/// The arena's two parts, the lower one used first: (start, end).
const USER_MMAP: [(u64, u64); 2] = [(0x2000_0000, 0x6000_0000), (0x1_0000_0000, USER_ADDR_MAX)];

/// Whether `[at, end)` lies in one part of the arena.
fn in_arena(at: u64, end: u64) -> bool {
    USER_MMAP.iter().any(|&(from, to)| at >= from && end <= to)
}

/// Addresses to hand out: the next free one and the ranges below it given back.
struct Range {
    base: u64,
    limit: u64,
    next: u64,
    /// (address, bytes), sorted, no two touching each other or `next`.
    free: alloc::vec::Vec<(u64, u64)>,
}

/// Per-space arena: its addresses + how many pages are committed now + the
/// most ever committed at once (`peak`, for the language benchmark).
struct MmapArena {
    parts: [Range; 2],
    pages: u64,
    peak: u64,
    /// (first, end, protection), sorted, apart: a page in here that has no
    /// frame yet gets one when it is touched (`mmap_prot::LAZY`).
    lazy: alloc::vec::Vec<(u64, u64, u64)>,
}

impl Range {
    const fn new((base, limit): (u64, u64)) -> Range {
        Range { base, limit, next: base, free: alloc::vec::Vec::new() }
    }

    /// `size` bytes of addresses (whole pages): the smallest range given back
    /// that holds them, else new ones. `None` leaves everything as it was.
    fn take(&mut self, size: u64) -> Option<u64> {
        if let Some(i) = (0..self.free.len()).filter(|&i| self.free[i].1 >= size).min_by_key(|&i| self.free[i].1) {
            let (at, len) = self.free[i];
            if len == size {
                self.free.remove(i);
            } else {
                self.free[i] = (at + size, len - size);
            }
            return Some(at);
        }
        let base = self.next;
        let end = base.checked_add(size).filter(|&end| end <= self.limit)?;
        self.next = end;
        Some(base)
    }

    /// Whether every address of `[at, at + size)` is handed out now.
    fn holds(&self, at: u64, size: u64) -> bool {
        let Some(end) = at.checked_add(size) else { return false };
        at >= self.base && end <= self.next && self.free.iter().all(|&(a, n)| a + n <= at || end <= a)
    }

    /// The addresses `[at, at + size)` may be handed out again. Nothing may be
    /// mapped there any more; a part that was free already stays free once.
    fn give(&mut self, at: u64, size: u64) {
        let mut start = at.max(self.base);
        let mut end = at.saturating_add(size).min(self.next);
        if start >= end {
            return;
        }
        self.free.retain(|&(a, n)| {
            let apart = a + n < start || end < a;
            if !apart {
                start = start.min(a);
                end = end.max(a + n);
            }
            apart
        });
        if end == self.next {
            self.next = start;
        } else {
            let i = self.free.partition_point(|&(a, _)| a < start);
            self.free.insert(i, (start, end - start));
        }
    }
}

impl MmapArena {
    const fn new() -> MmapArena {
        MmapArena { parts: [Range::new(USER_MMAP[0]), Range::new(USER_MMAP[1])], pages: 0, peak: 0, lazy: alloc::vec::Vec::new() }
    }

    fn take(&mut self, size: u64) -> Option<u64> {
        self.parts.iter_mut().find_map(|p| p.take(size))
    }

    fn holds(&self, at: u64, size: u64) -> bool {
        self.parts.iter().any(|p| p.holds(at, size))
    }

    fn give(&mut self, at: u64, size: u64) {
        self.parts.iter_mut().for_each(|p| p.give(at, size));
    }

    fn committed(&mut self, pages: u64) {
        self.pages += pages;
        self.peak = self.peak.max(self.pages);
    }

    /// Pages of `[at, end)` get frames on touch no more.
    fn lazy_drop(&mut self, at: u64, end: u64) {
        let mut cut = 0;
        while cut < self.lazy.len() {
            let (a, e, prot) = self.lazy[cut];
            if e <= at || end <= a {
                cut += 1;
                continue;
            }
            self.lazy.remove(cut);
            if end < e {
                self.lazy.insert(cut, (end, e, prot));
            }
            if a < at {
                self.lazy.insert(cut, (a, at, prot));
                cut += 1;
            }
        }
    }

    /// Pages of `[at, end)` without a frame get one with `prot` on touch.
    fn lazy_set(&mut self, at: u64, end: u64, prot: u64) {
        self.lazy_drop(at, end);
        let (mut at, mut end) = (at, end);
        self.lazy.retain(|&(a, e, p)| {
            let joins = p == prot && (e == at || a == end);
            if joins {
                at = at.min(a);
                end = end.max(e);
            }
            !joins
        });
        let i = self.lazy.partition_point(|&(a, _, _)| a < at);
        self.lazy.insert(i, (at, end, prot));
    }

    fn lazy_at(&self, va: u64) -> Option<(u64, u64, u64)> {
        let i = self.lazy.partition_point(|&(a, _, _)| a <= va).checked_sub(1)?;
        Some(self.lazy[i]).filter(|&(_, end, _)| va < end)
    }

}

/// The arena's book-keeping on its own (`syscall::security_self_test`): what is
/// given back is handed out again, whole, once, and never past the limit.
pub fn arena_self_test() -> bool {
    const P: u64 = 4096;
    let mut a = Range::new(USER_MMAP[0]);
    let all: alloc::vec::Vec<u64> = (0..4).filter_map(|_| a.take(4 * P)).collect();
    let fresh = all.len() == 4 && all.windows(2).all(|w| w[1] == w[0] + 4 * P);
    // the middle two, one of them twice, make one hole
    a.give(all[1], 4 * P);
    a.give(all[2], 4 * P);
    a.give(all[1], 4 * P);
    let one = a.free == [(all[1], 8 * P)] && a.holds(all[0], 4 * P) && !a.holds(all[0], 5 * P);
    let split = a.take(6 * P) == Some(all[1]) && a.take(2 * P) == Some(all[1] + 6 * P) && a.free.is_empty();
    // too much is refused and costs nothing
    let next = a.next;
    let refused = a.take(USER_MMAP[0].1).is_none() && a.take(u64::MAX).is_none() && a.next == next;
    // addresses it never handed out stay where they are
    a.give(next + 64 * P, P);
    a.give(0x1000, P);
    let foreign = a.free.is_empty() && a.next == next;
    // the last range lowers the end again, with the hole below it
    a.give(all[2], 4 * P);
    a.give(all[3], 4 * P);
    let lowered = a.next == all[2] && a.free.is_empty();
    // more stacks than the addresses would hold if each were used once
    let many = (0..5000).all(|_| a.take(512 * P).map(|s| a.give(s, 512 * P)).is_some());
    // what the lower part cannot hold comes from above it, and goes back there
    let mut a = MmapArena::new();
    let big = 2 << 30;
    let upper = a.take(P).is_some_and(|at| at == USER_MMAP[0].0) && a.take(big) == Some(USER_MMAP[1].0) && a.holds(USER_MMAP[1].0, big) && {
        a.give(USER_MMAP[1].0, big);
        !a.holds(USER_MMAP[1].0, big) && a.holds(USER_MMAP[0].0, P)
    };
    // pages waiting for a touch: neighbours join, a hole splits, another
    // protection stays apart
    a.lazy_set(8 * P, 16 * P, 3);
    a.lazy_set(0, 8 * P, 3);
    a.lazy_set(16 * P, 20 * P, 1);
    let joined = a.lazy == [(0, 16 * P, 3), (16 * P, 20 * P, 1)];
    a.lazy_drop(4 * P, 5 * P);
    let hole = a.lazy_at(4 * P).is_none() && a.lazy_at(5 * P) == Some((5 * P, 16 * P, 3)) && a.lazy_at(4 * P - 1) == Some((0, 4 * P, 3));
    a.lazy_set(4 * P, 5 * P, 3);
    a.lazy_drop(15 * P, 100 * P);
    let lazy = joined && hole && a.lazy == [(0, 15 * P, 3)] && a.lazy_at(15 * P).is_none();
    fresh && one && split && refused && foreign && lowered && many && upper && lazy
}

/// Peak committed arena pages of spaces destroyed lately: (space id, pages),
/// newest last, at most 32 (`take_peak`).
static PEAKS: spin::Mutex<alloc::vec::Vec<(u64, u64)>> = spin::Mutex::new(alloc::vec::Vec::new());

static ARENAS: spin::Mutex<alloc::collections::BTreeMap<u64, MmapArena>> =
    spin::Mutex::new(alloc::collections::BTreeMap::new());

/// Give address space `id` a fresh, empty arena.
pub fn mmap_space_create(id: u64) {
    ARENAS.lock().insert(id, MmapArena::new());
}

/// Drop address space `id`'s arena (its pages die with the space).
pub fn mmap_space_destroy(id: u64) {
    let gone = ARENAS.lock().remove(&id);
    if let Some(a) = gone {
        let mut peaks = PEAKS.lock();
        if peaks.len() >= 32 {
            peaks.remove(0);
        }
        peaks.push((id, a.peak));
    }
}

/// The most arena pages space `id` ever had committed at once, once the space
/// is gone (taken: a second call returns `None`).
pub fn take_peak(id: u64) -> Option<u64> {
    let mut peaks = PEAKS.lock();
    let i = peaks.iter().position(|&(s, _)| s == id)?;
    Some(peaks.remove(i).1)
}

/// Pages committed in space `id`'s mmap arena (its heaps), for `ps --raw`.
pub fn arena_pages(id: u64) -> u64 {
    ARENAS.try_lock().and_then(|a| a.get(&id).map(|x| x.pages)).unwrap_or(0)
}

/// Like [`arena_pages`], waiting for the lock (a limit must not read 0).
pub fn arena_pages_wait(id: u64) -> u64 {
    ARENAS.lock().get(&id).map_or(0, |x| x.pages)
}

/// Run `f` on the arena of the address space currently installed.
fn with_arena<R>(f: impl FnOnce(&mut MmapArena) -> R) -> Option<R> {
    let id = crate::aspace::current_id();
    ARENAS.lock().get_mut(&id).map(f)
}

fn flags_from_prot(prot: u64) -> Flags {
    Flags {
        write: prot & bz_abi::mmap_prot::WRITE != 0,
        user: true,
        exec: prot & bz_abi::mmap_prot::EXEC != 0,
    }
}

/// Map `count` fresh zeroed user pages at `base` with protection `flags`.
fn map_user_region_flags(
    base: u64,
    count: u64,
    flags: Flags,
    ctx: &mut MemCtx,
) -> Result<alloc::vec::Vec<u64>, &'static str> {
    let mut pages = alloc::vec::Vec::new();
    for i in 0..count {
        let addr = base + i * 4096;
        let phys = ctx.frames.alloc().ok_or("out of frames")?;
        unsafe { core::ptr::write_bytes(phys_to_virt(phys) as *mut u8, 0, 4096) };
        paging::map(&mut ctx.mapper, &mut ctx.frames, addr, phys, flags)?;
        pages.push(addr);
    }
    crate::arch::cpu::flush_tlb();
    Ok(pages)
}

fn prot_has_access(prot: u64) -> bool {
    use bz_abi::mmap_prot::{EXEC, READ, WRITE};
    prot & (READ | WRITE | EXEC) != 0
}

/// Frames nobody has. A program is not promised more than that lazily, so it
/// hears "no" from MMAP / MPROTECT, where it can answer, in all but close races.
fn frames_left() -> u64 {
    (total_usable_mib() << 8).saturating_sub(frames_in_use())
}

/// Whether `count` pages may wait for a touch: `prot` asks for it, and neither
/// a container's limit nor the machine's memory stands in the way (a limit is
/// counted in committed pages, so a container commits at once). Not for code:
/// what was written has to be there to be made runnable.
fn may_wait(count: u64, prot: u64) -> bool {
    use bz_abi::mmap_prot::{EXEC, LAZY};
    prot & (LAZY | EXEC) == LAZY && crate::container::page_budget() == u64::MAX && count <= frames_left()
}

/// Pages committed around a touched one: 64 KiB, so a heap that fills up takes
/// one fault where it would take sixteen.
const TOUCH_PAGES: u64 = 16;

/// The page at `va` of the space in use has no frame: give it one if it was
/// committed with `LAZY` and its protection allows the access. For the page
/// fault handlers (the fault came from the program, so this CPU holds no lock
/// of the kernel) and for the checks of syscall pointers.
pub fn commit_touched(va: u64, write: bool) -> bool {
    let page = va & !0xFFF;
    if !in_arena(page, page + 4096) {
        return false;
    }
    let full = with_ctx(|ctx| {
        // under the paging lock: MUNMAP forgets the range under it too
        let Some((start, end, prot)) = with_arena(|a| a.lazy_at(page)).flatten() else { return None };
        if write && prot & bz_abi::mmap_prot::WRITE == 0 {
            return None;
        }
        let block = page & !(TOUCH_PAGES * 4096 - 1);
        let mut fresh = 0;
        for va in (block.max(start)..(block + TOUCH_PAGES * 4096).min(end)).step_by(4096) {
            // another thread of the program may have been here first
            if !paging::is_mapped(&mut ctx.mapper, va) {
                match map_user_region_flags(va, 1, flags_from_prot(prot), ctx) {
                    Ok(pages) => fresh += pages.len() as u64,
                    Err(_) => break,
                }
            }
        }
        with_arena(|a| a.committed(fresh));
        Some(!paging::is_mapped(&mut ctx.mapper, page))
    });
    if full == Some(true) {
        crate::println!("[kernel] out of memory: process {} touched {:#x}", crate::aspace::current_id(), va);
    }
    full == Some(false)
}

/// A ring-3 access to `va` faulted. True: it may be tried again.
pub fn touched(va: u64, write: bool) -> bool {
    match paging::user_access(va & !0xFFF) {
        // another CPU gave the page its frame meanwhile
        Some((user, writable)) => user && (writable || !write),
        None => commit_touched(va, write),
    }
}

/// SYS_MMAP handler. With an access protection, commits `ceil(size/4096)` pages
/// immediately. With `NONE`, only **reserves** the address range (no frames) —
/// the .NET GC reserves a large heap up front this way and commits sub-ranges
/// on demand via `mprotect`. Returns the base virtual address.
pub fn user_mmap(size: u64, prot: u64) -> u64 {
    if size == 0 {
        return bz_abi::syserr::INVAL;
    }
    let Some(count) = size.checked_add(4095).map(|s| s / 4096) else { return bz_abi::syserr::INVAL };
    if prot_has_access(prot) && count > crate::container::page_budget() {
        return bz_abi::syserr::INVAL; // its container's memory limit
    }
    // no arena: not a user process
    let Some(base) = with_arena(|a| a.take(count * 4096)).flatten() else { return bz_abi::syserr::INVAL };
    if !prot_has_access(prot) {
        // Reserve only: no frames are allocated (lazy reservation).
        return base;
    }
    if may_wait(count, prot) {
        with_arena(|a| a.lazy_set(base, base + count * 4096, prot));
        return base;
    }
    let flags = flags_from_prot(prot);
    match with_ctx(|ctx| map_user_region_flags(base, count, flags, ctx)) {
        Ok(pages) => {
            with_arena(|a| a.committed(pages.len() as u64));
            base
        }
        Err(_) => {
            unmap_and_give(base, count);
            bz_abi::syserr::INVAL
        }
    }
}

/// Unmap whatever is mapped in `count` pages at `base` and let the arena hand
/// the addresses out again -- last, when no other CPU can reach the old frames.
/// Returns how many pages had a frame.
fn unmap_and_give(base: u64, count: u64) -> u64 {
    const AT_ONCE: u64 = 4096;
    let mut freed = 0;
    for first in (0..count).step_by(AT_ONCE as usize) {
        let pages: alloc::vec::Vec<u64> = (first..count.min(first + AT_ONCE)).map(|i| base + i * 4096).collect();
        let frames = with_ctx(|ctx| {
            with_arena(|a| a.lazy_drop(pages[0], pages[0] + pages.len() as u64 * 4096));
            unmap_user_pages(&pages, ctx)
        });
        freed += frames.len() as u64;
        release_frames(frames);
    }
    with_arena(|a| a.give(base, count * 4096));
    freed
}

/// SYS_MPROTECT handler. Commits reserved pages on demand: for each page in
/// `[addr, addr+size)`, if it is already mapped its flags are updated; if it is
/// unmapped and `prot` grants access, a fresh zeroed frame is mapped (commit).
/// This makes the GC's reserve-then-commit heap growth work.
pub fn user_mprotect(addr: u64, size: u64, prot: u64) -> u64 {
    // Never beyond the user half: this sets the USER bit on what it finds.
    let below = addr.checked_add(size).is_some_and(|end| end <= USER_ADDR_MAX);
    if size == 0 || addr % 4096 != 0 || !below || overlaps_shared(addr, size) {
        return bz_abi::syserr::INVAL;
    }
    let count = (size + 4095) / 4096;
    // Fresh pages only where the program reserved them.
    let reserved = with_arena(|a| a.holds(addr, count * 4096)).unwrap_or(false);
    let flags = flags_from_prot(prot);
    let has_access = prot_has_access(prot);
    let wait = has_access && reserved && may_wait(count, prot);
    // pages its container may still commit
    let mut budget = if has_access { crate::container::page_budget() } else { 0 };
    let r = with_ctx(|ctx| {
        // what is not mapped below follows this call from now on
        with_arena(|a| {
            let end = addr + count * 4096;
            if wait {
                a.lazy_set(addr, end, prot);
            } else {
                a.lazy_drop(addr, end);
            }
        });
        for i in 0..count {
            let va = addr + i * 4096;
            if paging::is_mapped(&mut ctx.mapper, va) {
                // its own copy of a page of the program file it shares
                if paging::is_shared(va) && !make_private(va, ctx) {
                    return bz_abi::syserr::INVAL;
                }
                // Already committed: just re-flag.
                if !paging::protect(&mut ctx.mapper, va, flags) {
                    return bz_abi::syserr::INVAL;
                }
            } else if has_access && !wait {
                // Reserved but not committed: map a fresh zeroed frame.
                if budget == 0 || !reserved {
                    return bz_abi::syserr::INVAL;
                }
                budget -= 1;
                match map_user_region_flags(va, 1, flags, ctx) {
                    Ok(pages) => {
                        with_arena(|a| a.committed(pages.len() as u64));
                    }
                    Err(_) => return bz_abi::syserr::INVAL,
                }
            }
            // else: prot NONE on an uncommitted page, or one that waits for a
            // touch — nothing to do.
        }
        0
    });
    // Downgraded permissions must not survive in another CPU's TLB (shootdown
    // with the paging context released, see `release_frames`).
    crate::arch::cpu::flush_tlb_everywhere();
    // Code the program just wrote (a JIT's output) becomes executable: on
    // ARM64 / RISC-V the instruction side must not run stale bytes.
    if r == 0 && flags.exec {
        crate::arch::cpu::sync_code(addr, (count * 4096) as usize);
    }
    r
}

/// Ranges of user memory the kernel reads behind the program's back (window
/// surfaces): (space, address, bytes). MUNMAP / MPROTECT refuse them, so a
/// program cannot free frames the compositor is still reading.
static SHARED: spin::Mutex<alloc::vec::Vec<(u64, u64, u64)>> = spin::Mutex::new(alloc::vec::Vec::new());

fn overlaps_shared(addr: u64, size: u64) -> bool {
    let id = crate::aspace::current_id();
    SHARED.lock().iter().any(|&(sp, a, n)| sp == id && addr < a + n && a < addr + size)
}

/// Map `pages` fresh zeroed pages into the calling process (read/write, from
/// its mmap arena) and return their address and frames; the range is
/// pinned (see `SHARED`) until the space is destroyed.
pub fn user_map_shared(pages: u64) -> Option<(u64, alloc::vec::Vec<u64>)> {
    if pages == 0 || pages > crate::container::page_budget() {
        return None;
    }
    let base = with_arena(|a| a.take(pages * 4096))??;
    let flags = Flags { write: true, user: true, exec: false };
    let frames = with_ctx(|ctx| -> Result<alloc::vec::Vec<u64>, &'static str> {
        let mut v = alloc::vec::Vec::new();
        for i in 0..pages {
            let phys = ctx.frames.alloc().ok_or("out of frames")?;
            unsafe { core::ptr::write_bytes(phys_to_virt(phys) as *mut u8, 0, 4096) };
            paging::map(&mut ctx.mapper, &mut ctx.frames, base + i * 4096, phys, flags)?;
            v.push(phys);
        }
        crate::arch::cpu::flush_tlb();
        Ok(v)
    });
    let Ok(frames) = frames else {
        unmap_and_give(base, pages);
        return None;
    };
    with_arena(|a| a.committed(pages));
    SHARED.lock().push((crate::aspace::current_id(), base, pages * 4096));
    Some((base, frames))
}

/// Space `id` is being destroyed: forget its pinned ranges.
pub fn shared_release(id: u64) {
    SHARED.lock().retain(|&(sp, _, _)| sp != id);
}

/// SYS_MUNMAP handler: unmap pages in `[addr, addr+size)`.
pub fn user_munmap(addr: u64, size: u64) -> u64 {
    if size == 0 || addr % 4096 != 0 || overlaps_shared(addr, size) {
        return bz_abi::syserr::INVAL;
    }
    // only what the arena handed out: not the program's image or its stack
    let within = addr.checked_add(size).is_some_and(|end| in_arena(addr, end));
    if !within {
        return bz_abi::syserr::INVAL;
    }
    let freed = unmap_and_give(addr, (size + 4095) / 4096);
    with_arena(|a| a.pages = a.pages.saturating_sub(freed));
    0
}

/// Global paging context so subsystems (app launcher, shell) can map user
/// memory after boot without threading `&mut` references through every call.
pub struct MemCtx {
    pub mapper: PageMap,
    pub frames: BootInfoFrameAllocator,
}

static CTX: spin::Mutex<Option<MemCtx>> = spin::Mutex::new(None);

/// Store the boot-created mapper + frame allocator as the global context.
/// Needs no heap, so it runs right after `init` (the heap is mapped through it).
pub fn install_ctx(mapper: PageMap, frames: BootInfoFrameAllocator) {
    *CTX.lock() = Some(MemCtx { mapper, frames });
}

/// Run `f` with the global paging context. Panics if called before install.
pub fn with_ctx<R>(f: impl FnOnce(&mut MemCtx) -> R) -> R {
    let mut guard = CTX.lock();
    f(guard.as_mut().expect("memory context not installed"))
}

/// [`with_ctx`] for the kernel heap, which cannot wait: an allocation may come
/// from within the paging context itself. None when somebody has it.
pub fn try_with_ctx<R>(f: impl FnOnce(&mut MemCtx) -> R) -> Option<R> {
    let mut guard = CTX.try_lock()?;
    Some(f(guard.as_mut()?))
}

/// Kernel virtual window for device registers (MMIO BARs of PCI devices,
/// virtio-mmio slots, ...): above the user half and the heap, below the
/// higher half; handed out bottom-up and never reused.
const MMIO_WINDOW: u64 = crate::arch::paging::MMIO_BASE;
const MMIO_WINDOW_SIZE: u64 = 1 << 32;
static MMIO_NEXT: AtomicU64 = AtomicU64::new(MMIO_WINDOW);

/// Make sure the top-level page-table entry of the device window exists. x86
/// secondary CPUs copy the top level once, when they start: a window created
/// after that would be mapped on the boot CPU only, and the first device
/// register touched from another CPU would fault (the background start-up runs
/// on any CPU; on a PC with xHCI this was a panic at every normal boot). Lower
/// tables are shared, so later mappings reach every CPU.
pub fn prepare_mmio_window() {
    let scratch = MMIO_WINDOW + MMIO_WINDOW_SIZE - 4096;
    with_ctx(|ctx| {
        if crate::arch::paging::map_device(&mut ctx.mapper, &mut ctx.frames, scratch, 0).is_ok() {
            let _ = paging::unmap(&mut ctx.mapper, scratch);
        }
    })
}

/// Map `len` bytes of device memory at physical `phys` (uncached) and return
/// the kernel virtual address of `phys` itself. Mappings live forever.
pub fn map_mmio(phys: u64, len: u64) -> Option<u64> {
    let first = phys & !0xFFF;
    let pages = ((phys + len.max(1) + 0xFFF) & !0xFFF).saturating_sub(first) / 4096;
    let va = MMIO_NEXT.fetch_add(pages * 4096, Ordering::SeqCst);
    if va + pages * 4096 > MMIO_WINDOW + MMIO_WINDOW_SIZE {
        return None;
    }
    with_ctx(|ctx| {
        for i in 0..pages {
            crate::arch::paging::map_device(&mut ctx.mapper, &mut ctx.frames, va + i * 4096, first + i * 4096).ok()?;
        }
        Some(va + (phys - first))
    })
}

/// Map `len` bytes of physical memory at `phys` with ordinary (write-back)
/// page attributes in the device window -- for a linear framebuffer, which
/// the loader maps the same way (the firmware's MTRRs give VRAM its memory
/// type). Mappings live forever.
pub fn map_phys_normal(phys: u64, len: u64) -> Option<u64> {
    let first = phys & !0xFFF;
    let pages = ((phys + len.max(1) + 0xFFF) & !0xFFF).saturating_sub(first) / 4096;
    let va = MMIO_NEXT.fetch_add(pages * 4096, Ordering::SeqCst);
    if va + pages * 4096 > MMIO_WINDOW + MMIO_WINDOW_SIZE {
        return None;
    }
    let f = Flags { write: true, user: false, exec: false };
    with_ctx(|ctx| paging::map_phys_range(&mut ctx.mapper, &mut ctx.frames, va, first, pages, f).ok())?;
    Some(va + (phys - first))
}

/// Physically contiguous zeroed DMA frames (`pages` of them), for buffers a
/// device reads as one block. Taken from the allocator's fresh cursor, so they
/// are contiguous unless a region boundary intervenes (then None).
pub fn alloc_dma_contiguous(pages: usize) -> Option<(u64, *mut u8)> {
    with_ctx(|ctx| {
        let mut frames = alloc::vec::Vec::with_capacity(pages);
        for _ in 0..pages {
            frames.push(ctx.frames.alloc_fresh()?);
        }
        if frames.windows(2).any(|w| w[1] != w[0] + 4096) {
            for f in frames {
                ctx.frames.free(f);
            }
            return None;
        }
        let virt = phys_to_virt(frames[0]) as *mut u8;
        unsafe { core::ptr::write_bytes(virt, 0, pages * 4096) };
        Some((frames[0], virt))
    })
}

/// Allocate one zeroed 4 KiB physical frame for device DMA, returning
/// `(physical_address, kernel_virtual_pointer)`. The physical address is what a
/// bus-master device (e.g. the AC'97 sound card) programs into its descriptors;
/// the virtual pointer (via the bootloader's complete physical map) is how the
/// CPU fills the buffer. The frame is leaked (never freed) — intended for a few
/// long-lived driver buffers set up once at boot.
pub fn alloc_dma_frame() -> Option<(u64, *mut u8)> {
    with_ctx(|ctx| {
        let phys = ctx.frames.alloc()?;
        let virt = phys_to_virt(phys) as *mut u8;
        unsafe { core::ptr::write_bytes(virt, 0, 4096) };
        Some((phys, virt))
    })
}

/// Frame allocator over the bootloader-provided memory map. Hands out the
/// usable frames in map order, then recycles returned ones. It keeps a cursor
/// (region index + next address) — it used to re-walk the whole memory map
/// from the start for every frame (`usable_frames().nth(next)`), making each
/// allocation O(frames already handed out), which slowed every ELF load as
/// boot went on. The architecture's paging code adapts it to its own
/// allocator interface (`arch/x86/paging.rs`).
pub struct BootInfoFrameAllocator {
    regions: &'static [MemRegion],
    /// Fresh-frame cursor per NUMA node: (region index, next address). Before
    /// a NUMA layout is known only node 0's is used, exactly the old single
    /// cursor; `numa_split` then starts every node's cursor at that point.
    cursor: [(usize, u64); crate::numa::MAX_NODES],
    /// Intrusive free list of returned frames per node: each free frame stores
    /// the physical address of the next one in its first 8 bytes (FREE_END
    /// ends it). Costs no heap and is O(1) both ways.
    free_head: [u64; crate::numa::MAX_NODES],
    numa: bool,
    allocated: u64,
    freed: u64,
}

/// Physical memory below this is never allocated (see `alloc`).
const LOW_MEMORY_END: u64 = 0x10_0000;

/// End of the free list (phys 0 can be a usable frame, so it is no sentinel).
const FREE_END: u64 = u64::MAX;

impl BootInfoFrameAllocator {
    /// # Safety
    /// The memory map must be valid and its `Usable` regions really unused.
    pub unsafe fn init(regions: &'static [MemRegion]) -> Self {
        Self {
            regions,
            cursor: [(0, 0); crate::numa::MAX_NODES],
            free_head: [FREE_END; crate::numa::MAX_NODES],
            numa: false,
            allocated: 0,
            freed: 0,
        }
    }

    /// Number of usable 4 KiB frames reported by the bootloader.
    pub fn usable_frame_count(&self) -> usize {
        self.regions
            .iter()
            .filter(|r| r.usable)
            .map(|r| ((r.end - r.start) / 4096) as usize)
            .sum()
    }

    /// Frames handed out since boot.
    pub fn handed_out(&self) -> u64 {
        self.allocated
    }

    /// Frames that can still be handed out (about: some regions are odd).
    pub fn left(&self) -> u64 {
        let usable: u64 = self.regions.iter().filter(|r| r.usable).map(|r| r.end.saturating_sub(r.start.max(LOW_MEMORY_END)) / 4096).sum();
        usable.saturating_sub(self.allocated - self.freed)
    }

    /// Hand out one 4 KiB frame (its physical address). Not zeroed: callers
    /// zero what they need (the ELF loader, user mappings, page-table creation
    /// and aspace::create all do). Taken from the running CPU's NUMA node when
    /// there are several (`numa.rs`), else from the nearest node with room.
    pub fn alloc(&mut self) -> Option<u64> {
        // a user task's frames come from its home node wherever it runs
        let node = if self.numa { crate::task::cpu_home(crate::arch::cpu::id()).unwrap_or_else(crate::numa::current_node) } else { 0 };
        self.alloc_on(node, true)
    }

    /// A frame from node `want` (recycled first, then fresh); with `fallback`
    /// another node's when that one has none left.
    pub fn alloc_on(&mut self, want: usize, fallback: bool) -> Option<u64> {
        let want = if self.numa { want.min(crate::numa::nodes() - 1) } else { 0 };
        if let Some(f) = self.pop_free(want).or_else(|| self.fresh(want)) {
            self.note(want, false);
            return Some(f);
        }
        if !fallback || !self.numa {
            return None;
        }
        let mut order = [0usize; crate::numa::MAX_NODES];
        let k = crate::numa::fallback_order(want, &mut order);
        for &node in &order[..k] {
            if let Some(f) = self.pop_free(node).or_else(|| self.fresh(node)) {
                self.note(node, true);
                return Some(f);
            }
        }
        None
    }

    fn note(&mut self, node: usize, fallback: bool) {
        self.allocated += 1;
        if self.numa {
            crate::numa::note_alloc(node, fallback);
        }
    }

    fn pop_free(&mut self, node: usize) -> Option<u64> {
        let head = self.free_head[node];
        if head == FREE_END {
            return None;
        }
        self.free_head[node] = unsafe { core::ptr::read_volatile(phys_to_virt(head) as *const u64) };
        Some(head)
    }

    /// The next never-used frame of `node`, in memory-map order.
    fn fresh(&mut self, node: usize) -> Option<u64> {
        let (mut region, mut addr) = self.cursor[node];
        let found = loop {
            let Some(r) = self.regions.get(region) else { break None };
            if r.usable {
                // Never hand out memory below 1 MiB: it holds the SMP
                // trampoline (0x8000, smp.rs) and must stay free for it.
                let floor = r.start.max(LOW_MEMORY_END);
                if addr < floor {
                    addr = floor;
                }
                if addr < r.end {
                    if !self.numa {
                        let frame = addr;
                        addr += 4096;
                        break Some(frame);
                    }
                    // skip stretches that belong to another node
                    let (owner, end) = crate::numa::span(addr);
                    if owner == node {
                        let frame = addr;
                        addr += 4096;
                        break Some(frame);
                    }
                    addr = end.min(r.end).max(addr + 4096);
                    continue;
                }
            }
            region += 1;
            addr = 0;
        };
        self.cursor[node] = (region, addr);
        found
    }

    /// A frame from the memory-map cursor only (skips the recycled free
    /// list), so consecutive calls return ascending, usually adjacent frames.
    pub fn alloc_fresh(&mut self) -> Option<u64> {
        let node = if self.numa { crate::numa::current_node().min(crate::numa::nodes() - 1) } else { 0 };
        let f = self.fresh(node).or_else(|| if self.numa { (0..crate::numa::nodes()).find_map(|n| self.fresh(n)) } else { None })?;
        self.note(node, false);
        Some(f)
    }

    /// Return the frame at `phys` to its node's free list. The caller
    /// guarantees nothing maps or references it any more.
    pub fn free(&mut self, phys: u64) {
        let node = if self.numa { crate::numa::node_of(phys) } else { 0 };
        unsafe { core::ptr::write_volatile(phys_to_virt(phys) as *mut u64, self.free_head[node]) };
        self.free_head[node] = phys;
        self.freed += 1;
    }

    /// Switch to per-node allocation once `numa::install` described more than
    /// one node. Every node's cursor starts where the single one stopped
    /// (everything before it is handed out or on node 0's free list, which
    /// keeps working: its frames are just counted as node 0's).
    fn numa_split(&mut self) {
        if self.numa || !crate::numa::active() {
            return;
        }
        let start = self.cursor[0];
        for c in self.cursor.iter_mut() {
            *c = start;
        }
        self.numa = true;
        // frames returned before the layout was known all sit on node 0's
        // list: sort them onto their own nodes' lists
        let mut head = core::mem::replace(&mut self.free_head[0], FREE_END);
        while head != FREE_END {
            let next = unsafe { core::ptr::read_volatile(phys_to_virt(head) as *const u64) };
            let node = crate::numa::node_of(head);
            unsafe { core::ptr::write_volatile(phys_to_virt(head) as *mut u64, self.free_head[node]) };
            self.free_head[node] = head;
            head = next;
        }
    }
}

/// Called after `numa::install`: the allocator starts handing out node-local
/// frames.
pub fn numa_enable() {
    with_ctx(|ctx| ctx.frames.numa_split());
}

/// One frame from NUMA node `node` only (no fallback); for the NUMA self-test.
pub fn alloc_frame_on(node: usize) -> Option<u64> {
    with_ctx(|ctx| ctx.frames.alloc_on(node, false))
}

/// True if the 4 KiB page at `phys` lies inside a region the firmware reported
/// as usable RAM (so the kernel may write to it, e.g. the SMP trampoline).
pub fn is_usable_ram(phys: u64) -> bool {
    with_ctx(|ctx| {
        ctx.frames
            .regions
            .iter()
            .any(|r| r.usable && r.start <= phys && phys + 4096 <= r.end)
    })
}

/// Frames the kernel heap took when it grew. It keeps them and may do so at
/// any time, so they are no part of [`frame_stats`]: those are compared to
/// see whether a program left something behind.
pub static HEAP_FRAMES: AtomicU64 = AtomicU64::new(0);

/// (frames handed out, frames returned) since boot; in use = the difference.
pub fn frame_stats() -> (u64, u64) {
    with_ctx(|ctx| (ctx.frames.allocated - HEAP_FRAMES.load(Ordering::Relaxed), ctx.frames.freed))
}

/// Frames currently in use (handed out and not yet returned).
pub fn frames_in_use() -> u64 {
    let (a, f) = frame_stats();
    a - f
}

/// Return the physical frame at `phys` to the allocator.
pub fn free_frame(phys: u64) {
    with_ctx(|ctx| ctx.frames.free(phys));
}
