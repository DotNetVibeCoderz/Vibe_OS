//! Kernel heap (linked-list allocator) so `alloc` types work in ring 0.

use core::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use linked_list_allocator::LockedHeap;

use crate::arch::paging::{self, Flags};
use crate::memory;

/// Per architecture (`arch::paging::KERNEL_HEAP_BASE`): on ARM64 the lower
/// half belongs to processes, so the heap lives in the upper half.
pub const HEAP_START: u64 = paging::KERNEL_HEAP_BASE;
// 32 MiB kernel heap. 16 MiB was exhausted once the desktop is up: the RAM
// disks, ~20 open app-window canvases from the boot demos, the desktop back
// buffer and the persistent full-screen compose buffer (wm::PRESENT_BUF) all
// live here and together crossed 16 MiB. 48 MiB since the self-test boot
// starts ~70 managed/script processes: the cached CLRHOST.ELF image (2.4 MB,
// clr::host_image) plus the fragmentation of that many launches left no
// contiguous 3.6 MB block for a full-screen buffer on x86 (and, before the
// cache, no 2.4 MB block for the host image on the Pi). 64 MiB since
// CLRHOST.ELF carries System.Drawing + SkiaSharp (7.9 MB on x86): a UEFI
// self-test boot found no contiguous block for it late in the boot.
// 14 MB since it has .NET's whole surface (2026-12-24): 64 -> 72 MiB.
const BASE_HEAP: u64 = 72 * 1024 * 1024;
/// The base heap was sized on screens up to this (bytes of 1280x800x4).
const BASE_SCREEN: u64 = 1280 * 800 * 4;
/// Full-screen buffers the desktop keeps per screen: back buffer, compose
/// buffer, the wallpaper at screen size, ... -- on a 2560x1440 monitor the
/// base heap ran out right after the first frame.
const SCREEN_BUFFERS: u64 = 6;

/// Bytes of kernel heap: the base, more on a larger screen, at most half of RAM
/// (and never less than the base: the kernel does not run on less).
pub fn heap_size() -> u64 {
    let screen = crate::boot::info().framebuffer.map_or(0, |f| (f.width * f.height * 4) as u64);
    let wanted = wanted_for(screen);
    let half_ram = memory::total_usable_mib() * 1024 * 1024 / 2;
    wanted.min(half_ram).max(BASE_HEAP) & !0xFFF
}

fn wanted_for(screen: u64) -> u64 {
    BASE_HEAP + SCREEN_BUFFERS * screen.saturating_sub(BASE_SCREEN)
}

/// Grow the heap for a `w` x `h` screen, at most to half of RAM: `init` only
/// knew the loader's mode (1280x720 on a BIOS boot), and the RESOLUTION
/// setting is read from /disk later. Call it before secondary CPUs copy the
/// top page-table level (`fast_boot` applies the setting before `smp::init`).
pub fn grow_for_screen(w: usize, h: usize) -> Result<(), &'static str> {
    let need = (wanted_for((w * h * 4) as u64) + 0xFFF) & !0xFFF;
    if need > memory::total_usable_mib() * 1024 * 1024 / 2 && stats().1 < need as usize {
        return Err("not enough RAM for that screen size");
    }
    loop {
        let have = stats().1 as u64;
        if have >= need {
            return Ok(());
        }
        if !grow(need - have, true) {
            return Err("out of frames for the bigger screen's heap");
        }
    }
}

/// What the heap gets at least when it grows by itself.
const GROW_STEP: u64 = 16 * 1024 * 1024;
/// With less than this free it grows ahead of need, where nothing waits for
/// it: an allocation from within the paging context finds that locked.
const HEAP_LOW: usize = 12 * 1024 * 1024;
/// The heap may become half of RAM, and must end before the nodes' heaps.
fn heap_limit() -> u64 {
    (memory::total_usable_mib() * 1024 * 1024 / 2).min(NODE_HEAP_BASE - HEAP_START)
}
/// One CPU at a time makes it bigger.
static GROWING: AtomicBool = AtomicBool::new(false);
/// How often it grew, and how many more allocations pass before it is tried
/// ahead of need again after there was no memory for it.
static GROWN: AtomicU64 = AtomicU64::new(0);
static NOT_NOW: AtomicU64 = AtomicU64::new(0);

/// Make the heap bigger by `need` bytes, or by [`GROW_STEP`] when there is
/// room for it. The heap has always had a fixed size, and when the windows of
/// eight maximised programs filled it, the next one ended the whole system.
/// `patient`: wait for a lock (not forever: this CPU itself may have it).
/// True when it is bigger now, whoever did it.
fn grow(need: u64, patient: bool) -> bool {
    const KERNEL_DATA: Flags = Flags { write: true, user: false, exec: false };
    let before = stats().1;
    if before == 0 {
        return false; // not there yet
    }
    let mut tries = if patient { 4_000_000u32 } else { 1 };
    while GROWING.compare_exchange(false, true, Ordering::Acquire, Ordering::Relaxed).is_err() {
        tries -= 1;
        if tries == 0 {
            return false;
        }
        core::hint::spin_loop();
    }
    let done = loop {
        let have = stats().1 as u64;
        if have > before as u64 {
            break true; // another CPU did it meanwhile
        }
        let mapped = memory::try_with_ctx(|ctx| {
            let least = (need + 4096 + 0xFFF) & !0xFFF;
            // (some frames stay for page tables and for what runs)
            let room = (ctx.frames.left().saturating_sub(256) * 4096).min(heap_limit().saturating_sub(have));
            let by = if least.max(GROW_STEP) <= room { least.max(GROW_STEP) } else { least };
            if by > room {
                return None;
            }
            let used = ctx.frames.handed_out();
            let done = paging::map_fresh_range(&mut ctx.mapper, &mut ctx.frames, HEAP_START + have, by / 4096, KERNEL_DATA);
            memory::HEAP_FRAMES.fetch_add(ctx.frames.handed_out() - used, Ordering::Relaxed);
            done.ok().map(|_| by)
        });
        match mapped {
            Some(Some(by)) => {
                // SAFETY: the range right after the heap's end was just mapped for it.
                unsafe { ALLOCATOR.lock().extend(by as usize) };
                GROWN.fetch_add(1, Ordering::Relaxed);
                break true;
            }
            Some(None) => break false,
            None => {
                tries -= 1;
                if tries == 0 {
                    break false;
                }
                core::hint::spin_loop();
            }
        }
    };
    GROWING.store(false, Ordering::Release);
    done
}

/// From the boot heap, which grows when it is full.
fn alloc_growing(layout: core::alloc::Layout) -> *mut u8 {
    for _ in 0..8 {
        let (got, low) = {
            let mut heap = ALLOCATOR.lock();
            (heap.allocate_first_fit(layout), heap.size() - heap.used() < HEAP_LOW)
        };
        if let Ok(p) = got {
            if low && NOT_NOW.fetch_update(Ordering::Relaxed, Ordering::Relaxed, |n| n.checked_sub(1)).is_err() && !grow(0, false) {
                NOT_NOW.store(2000, Ordering::Relaxed);
            }
            return p.as_ptr();
        }
        if !grow((layout.size() + layout.align()) as u64, true) {
            break;
        }
    }
    core::ptr::null_mut()
}

/// Self-test: fill the heap beyond its size with blocks as big as a maximised
/// window, look at what is in them and give them back. Returns (MiB before,
/// MiB after); nothing when there is not enough RAM to grow.
pub fn growth_test() -> Result<Option<(usize, usize)>, &'static str> {
    const BLOCK: usize = 3_358_432;
    let (used, before) = stats();
    let blocks = (before - used) / BLOCK + 3;
    if memory::with_ctx(|ctx| ctx.frames.left()) * 4096 < (blocks * BLOCK) as u64 + 64 * 1024 * 1024 || heap_limit() < (before + 4 * BLOCK) as u64 {
        return Ok(None);
    }
    let mut all: alloc::vec::Vec<alloc::vec::Vec<u8>> = alloc::vec::Vec::new();
    for k in 0..blocks {
        let mut b = alloc::vec::Vec::new();
        b.try_reserve_exact(BLOCK).map_err(|_| "a block did not fit although there is RAM")?;
        b.resize(BLOCK, k as u8);
        all.push(b);
    }
    if all.iter().enumerate().any(|(k, b)| b.iter().any(|&v| v != k as u8)) {
        return Err("a block changed by itself");
    }
    drop(all);
    let (after_use, after) = stats();
    if after <= before {
        return Err("the heap did not grow");
    }
    if after_use > used + 1024 * 1024 {
        return Err("the blocks did not come back");
    }
    Ok(Some((before >> 20, after >> 20)))
}

#[global_allocator]
static GLOBAL: NodeAware = NodeAware;

/// The boot heap: every allocation until the NUMA layout is known, and the
/// fallback when a node's own heap is full.
static ALLOCATOR: LockedHeap = LockedHeap::empty();

/// Per-node heaps (NUMA): node `k`'s heap is backed by frames of node `k`
/// and lives at `NODE_HEAP_BASE + k * NODE_HEAP_STRIDE`, inside the same
/// top-level page-table entry as the boot heap (so CPUs whose top level was
/// copied before these existed still see them).
const MAX_NODE_HEAPS: usize = crate::numa::MAX_NODES;
const NODE_HEAP_BASE: u64 = HEAP_START + (64 << 30);
const NODE_HEAP_STRIDE: u64 = 8 << 30;
static NODE_HEAPS: [LockedHeap; MAX_NODE_HEAPS] = [const { LockedHeap::empty() }; MAX_NODE_HEAPS];
static NODE_HEAP_SIZE: [AtomicU64; MAX_NODE_HEAPS] = [const { AtomicU64::new(0) }; MAX_NODE_HEAPS];
static NODE_HEAP_COUNT: AtomicUsize = AtomicUsize::new(0);
static NODE_HITS: [AtomicU64; MAX_NODE_HEAPS] = [const { AtomicU64::new(0) }; MAX_NODE_HEAPS];
static NODE_SPILLS: AtomicU64 = AtomicU64::new(0);

struct NodeAware;

fn node_heap_of(addr: u64) -> Option<usize> {
    let n = NODE_HEAP_COUNT.load(Ordering::Acquire);
    if addr < NODE_HEAP_BASE || n == 0 {
        return None;
    }
    let k = ((addr - NODE_HEAP_BASE) / NODE_HEAP_STRIDE) as usize;
    (k < n && addr - (NODE_HEAP_BASE + k as u64 * NODE_HEAP_STRIDE) < NODE_HEAP_SIZE[k].load(Ordering::Relaxed)).then_some(k)
}

unsafe impl core::alloc::GlobalAlloc for NodeAware {
    unsafe fn alloc(&self, layout: core::alloc::Layout) -> *mut u8 {
        let n = NODE_HEAP_COUNT.load(Ordering::Acquire);
        if n > 0 {
            let node = crate::numa::current_node();
            if node < n {
                if let Ok(p) = NODE_HEAPS[node].lock().allocate_first_fit(layout) {
                    NODE_HITS[node].fetch_add(1, Ordering::Relaxed);
                    return p.as_ptr();
                }
                NODE_SPILLS.fetch_add(1, Ordering::Relaxed);
            }
        }
        alloc_growing(layout)
    }

    unsafe fn dealloc(&self, ptr: *mut u8, layout: core::alloc::Layout) {
        match node_heap_of(ptr as u64) {
            Some(k) => unsafe { NODE_HEAPS[k].lock().deallocate(core::ptr::NonNull::new_unchecked(ptr), layout) },
            None => unsafe { core::alloc::GlobalAlloc::dealloc(&ALLOCATOR, ptr, layout) },
        }
    }
}

/// Give every NUMA node its own heap (called once, after `numa::install`
/// found more than one node): `per_node` bytes each, backed by that node's
/// frames. Allocations then come from the running CPU's node; a full node
/// heap spills into the boot heap. Returns the number of node heaps.
pub fn init_node_heaps(per_node: u64) -> usize {
    let nodes = crate::numa::nodes();
    if nodes < 2 || NODE_HEAP_COUNT.load(Ordering::Acquire) != 0 {
        return 0;
    }
    const KERNEL_DATA: Flags = Flags { write: true, user: false, exec: false };
    let pages = (per_node.min(NODE_HEAP_STRIDE) / 4096).max(16);
    let mut made = 0;
    for k in 0..nodes.min(MAX_NODE_HEAPS) {
        let base = NODE_HEAP_BASE + k as u64 * NODE_HEAP_STRIDE;
        let ok = memory::with_ctx(|ctx| {
            for p in 0..pages {
                let Some(frame) = ctx.frames.alloc_on(k, false) else { return false };
                if paging::map(&mut ctx.mapper, &mut ctx.frames, base + p * 4096, frame, KERNEL_DATA).is_err() {
                    return false;
                }
            }
            true
        });
        if !ok {
            break;
        }
        unsafe { NODE_HEAPS[k].lock().init(base as *mut u8, (pages * 4096) as usize) };
        NODE_HEAP_SIZE[k].store(pages * 4096, Ordering::Relaxed);
        made += 1;
    }
    // only with a heap on every node: a CPU must find its own at index node
    if made == nodes {
        NODE_HEAP_COUNT.store(made, Ordering::Release);
    }
    made
}

/// Per node heap: (used, size, allocations served); and the spill count.
pub fn node_heap_stats() -> (alloc::vec::Vec<(usize, usize, u64)>, u64) {
    let n = NODE_HEAP_COUNT.load(Ordering::Acquire);
    let v = (0..n)
        .map(|k| {
            let h = NODE_HEAPS[k].lock();
            (h.used(), h.size(), NODE_HITS[k].load(Ordering::Relaxed))
        })
        .collect();
    (v, NODE_SPILLS.load(Ordering::Relaxed))
}

/// The node heap an address lies in (self-test).
pub fn heap_node_of(addr: u64) -> Option<usize> {
    node_heap_of(addr)
}

/// Map the heap's pages (kernel-only, read/write, not executable) through the
/// paging context and hand the range to the allocator.
pub fn init() -> Result<(), &'static str> {
    const KERNEL_DATA: Flags = Flags { write: true, user: false, exec: false };
    let size = heap_size();
    memory::with_ctx(|ctx| {
        paging::map_fresh_range(&mut ctx.mapper, &mut ctx.frames, HEAP_START, size / 4096, KERNEL_DATA)
            .map_err(|_| "out of frames for the kernel heap")
    })?;

    unsafe {
        ALLOCATOR
            .lock()
            .init(HEAP_START as *mut u8, size as usize);
    }
    Ok(())
}

/// (bytes used, bytes total) of the kernel heap, for SYS_STAT / Task Manager.
pub fn stats() -> (usize, usize) {
    let heap = ALLOCATOR.lock();
    (heap.used(), heap.size())
}
