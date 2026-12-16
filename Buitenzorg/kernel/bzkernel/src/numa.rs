//! NUMA topology: which memory and which CPUs belong to which node.
//!
//! On a machine with several memory controllers (two sockets, or a chiplet
//! CPU in NUMA mode) a CPU reaches its own node's memory faster than another
//! node's. The kernel learns the layout once, from the firmware -- ACPI SRAT on
//! PCs -- and the frame allocator (`memory.rs`) then hands each CPU frames from
//! its own node first, falling back to the nearest other node when that one is
//! full. Nothing else changes: a machine without an SRAT (or with one node) is
//! one node 0 covering everything, and the allocator behaves exactly as before.
//!
//! Generic code: the architecture parses its firmware table and calls
//! [`install`]. Lookups are lock-free (a `spin::Once`), because the allocator
//! asks them while holding the paging lock.

use core::sync::atomic::{AtomicU64, Ordering};

/// At most this many nodes are tracked; a larger proximity domain counts as
/// the last one.
pub const MAX_NODES: usize = 8;
/// Memory ranges kept (an SRAT lists one or a few per node).
const MAX_RANGES: usize = 32;
const MAX_CPUS: usize = crate::arch::cpu::MAX_CPUS;

/// The layout the firmware described.
pub struct Topology {
    pub nodes: usize,
    /// `(start, end, node)`, sorted by start, not overlapping.
    ranges: [(u64, u64, u8); MAX_RANGES],
    range_count: usize,
    /// Node of each CPU index (0 when unknown).
    cpu_node: [u8; MAX_CPUS],
    /// `distance[a][b]` (ACPI SLIT: 10 = local); 10 / 20 when there is none.
    distance: [[u8; MAX_NODES]; MAX_NODES],
}

static TOPOLOGY: spin::Once<Topology> = spin::Once::new();

/// Frames handed out per node since the topology was installed.
static ALLOCATED: [AtomicU64; MAX_NODES] = [const { AtomicU64::new(0) }; MAX_NODES];
/// Allocations that wanted one node and had to take another.
static FALLBACKS: AtomicU64 = AtomicU64::new(0);

/// What an architecture hands to [`install`].
pub struct Description<'a> {
    /// `(start, end, proximity domain)` of each enabled memory range.
    pub memory: &'a [(u64, u64, u32)],
    /// `(cpu index, proximity domain)` of each known CPU.
    pub cpus: &'a [(usize, u32)],
    /// SLIT entries, row-major over the domains in the order they were met
    /// (`None` = no SLIT).
    pub distances: Option<(&'a [u8], usize)>,
}

/// Install the topology (once; later calls are ignored). Proximity domains are
/// renumbered 0.. in the order they first appear, memory before CPUs, so the
/// node owning the lowest memory is node 0. Returns the node count.
pub fn install(d: &Description) -> usize {
    let mut domains: [u32; MAX_NODES] = [u32::MAX; MAX_NODES];
    let mut count = 0usize;
    let mut node_of = |dom: u32, count: &mut usize| -> u8 {
        if let Some(i) = domains[..*count].iter().position(|&x| x == dom) {
            return i as u8;
        }
        if *count < MAX_NODES {
            domains[*count] = dom;
            *count += 1;
            (*count - 1) as u8
        } else {
            (MAX_NODES - 1) as u8
        }
    };
    let mut mem: [(u64, u64, u32); MAX_RANGES] = [(0, 0, 0); MAX_RANGES];
    let mut n = 0;
    for &(s, e, dom) in d.memory.iter().filter(|r| r.1 > r.0).take(MAX_RANGES) {
        mem[n] = (s, e, dom);
        n += 1;
    }
    mem[..n].sort_unstable_by_key(|r| r.0);
    let mut ranges = [(0u64, 0u64, 0u8); MAX_RANGES];
    for (i, &(s, e, dom)) in mem[..n].iter().enumerate() {
        ranges[i] = (s, e, node_of(dom, &mut count));
    }
    let mut cpu_node = [0u8; MAX_CPUS];
    for &(cpu, dom) in d.cpus {
        if cpu < MAX_CPUS {
            cpu_node[cpu] = node_of(dom, &mut count);
        }
    }
    let nodes = count.max(1);
    let mut distance = [[20u8; MAX_NODES]; MAX_NODES];
    for (i, row) in distance.iter_mut().enumerate() {
        row[i] = 10;
    }
    if let Some((slit, localities)) = d.distances {
        for a in 0..nodes {
            for b in 0..nodes {
                let (da, db) = (domains[a] as usize, domains[b] as usize);
                if da < localities && db < localities {
                    if let Some(&v) = slit.get(da * localities + db) {
                        distance[a][b] = v;
                    }
                }
            }
        }
    }
    let t = TOPOLOGY.call_once(|| Topology { nodes, ranges, range_count: n, cpu_node, distance });
    t.nodes
}

/// Node count (1 before [`install`] or without firmware tables).
pub fn nodes() -> usize {
    TOPOLOGY.get().map_or(1, |t| t.nodes)
}

/// True once a layout with more than one node is known.
pub fn active() -> bool {
    nodes() > 1
}

/// Node of CPU `cpu`.
pub fn cpu_node(cpu: usize) -> usize {
    TOPOLOGY.get().map_or(0, |t| t.cpu_node.get(cpu).copied().unwrap_or(0) as usize)
}

/// Node of the CPU running this code.
pub fn current_node() -> usize {
    if !active() {
        return 0;
    }
    cpu_node(crate::arch::cpu::id())
}

/// `(node, end)` of the stretch of physical memory starting at `addr`: inside a
/// listed range, that range's node and end; outside every range, node 0 up to
/// the next range (memory the firmware did not describe counts as node 0).
pub fn span(addr: u64) -> (usize, u64) {
    let Some(t) = TOPOLOGY.get() else { return (0, u64::MAX) };
    for &(s, e, node) in &t.ranges[..t.range_count] {
        if addr < s {
            return (0, s);
        }
        if addr < e {
            return (node as usize, e);
        }
    }
    (0, u64::MAX)
}

/// Node owning the frame at `phys`.
pub fn node_of(phys: u64) -> usize {
    span(phys).0
}

/// The other nodes, nearest first (ACPI SLIT order; ties by node number).
pub fn fallback_order(from: usize, out: &mut [usize; MAX_NODES]) -> usize {
    let n = nodes();
    let mut k = 0;
    for node in 0..n {
        if node != from {
            out[k] = node;
            k += 1;
        }
    }
    if let Some(t) = TOPOLOGY.get() {
        let row = t.distance[from.min(MAX_NODES - 1)];
        out[..k].sort_by_key(|&b| (row[b], b));
    }
    k
}

/// The allocator counts each frame it hands out (`fallback`: not from the
/// node that asked).
pub fn note_alloc(node: usize, fallback: bool) {
    ALLOCATED[node.min(MAX_NODES - 1)].fetch_add(1, Ordering::Relaxed);
    if fallback {
        FALLBACKS.fetch_add(1, Ordering::Relaxed);
    }
}

/// One line per node for the shell's `numa` command.
pub fn describe() -> alloc::string::String {
    use core::fmt::Write;
    let mut s = alloc::string::String::new();
    let Some(t) = TOPOLOGY.get() else {
        return alloc::string::String::from("numa: one node (the firmware describes no NUMA layout)\n");
    };
    let _ = writeln!(s, "numa: {} node(s), {} fallback allocation(s)", t.nodes, FALLBACKS.load(Ordering::Relaxed));
    for node in 0..t.nodes {
        let mib: u64 = t.ranges[..t.range_count].iter().filter(|r| r.2 as usize == node).map(|r| (r.1 - r.0) >> 20).sum();
        let cpus: alloc::vec::Vec<alloc::string::String> = (0..crate::smp::cpus_online())
            .filter(|&c| t.cpu_node[c] as usize == node)
            .map(|c| alloc::format!("{}", c))
            .collect();
        let dist: alloc::vec::Vec<alloc::string::String> = (0..t.nodes).map(|b| alloc::format!("{}", t.distance[node][b])).collect();
        let _ = writeln!(
            s,
            "  node {}: {} MiB, CPU {}, frames handed out {}, distance {}",
            node,
            mib,
            if cpus.is_empty() { alloc::string::String::from("-") } else { cpus.join(",") },
            ALLOCATED[node].load(Ordering::Relaxed),
            dist.join("/")
        );
    }
    let (heaps, spills) = crate::allocator::node_heap_stats();
    for (k, (used, size, hits)) in heaps.iter().enumerate() {
        let _ = writeln!(s, "  node {} kernel heap: {} of {} KiB used, {} allocation(s) served", k, used / 1024, size / 1024, hits);
    }
    if !heaps.is_empty() {
        let _ = writeln!(s, "  boot heap took {} allocation(s) a node heap could not", spills);
    }
    let (local, remote) = crate::task::numa_picks();
    let _ = writeln!(s, "  scheduler: user tasks run on their home node {} time(s), elsewhere {}", local, remote);
    s
}

/// Self-test (self-test boot): every node hands out frames that really lie in
/// it, and frames returned to a node are handed out by that node again.
pub fn self_test() -> Result<alloc::string::String, &'static str> {
    let n = nodes();
    if n == 1 {
        // The single-node path is the allocator as it always was; make sure
        // a frame still goes round.
        let f = crate::memory::alloc_frame_on(0).ok_or("no frame")?;
        crate::memory::free_frame(f);
        return Ok(alloc::string::String::from("1 node (no SRAT): allocator unchanged"));
    }
    let mut checked = 0;
    for node in 0..n {
        let mut got = alloc::vec::Vec::new();
        for _ in 0..64 {
            let f = crate::memory::alloc_frame_on(node).ok_or("a node ran out of frames")?;
            if node_of(f) != node {
                crate::println!("[numa] node {} handed out {:#x}, which belongs to node {}", node, f, node_of(f));
                for g in got {
                    crate::memory::free_frame(g);
                }
                crate::memory::free_frame(f);
                return Err("a node handed out another node's memory");
            }
            got.push(f);
        }
        // freed frames go back to their own node's list and come back from it
        for &g in &got {
            crate::memory::free_frame(g);
        }
        let again = crate::memory::alloc_frame_on(node).ok_or("no frame after free")?;
        crate::memory::free_frame(again);
        if node_of(again) != node {
            return Err("a returned frame went to another node's list");
        }
        checked += 1;
    }
    // CPU affinity: every online CPU maps to a node that exists
    for c in 0..crate::smp::cpus_online() {
        if cpu_node(c) >= n {
            return Err("a CPU names a node that does not exist");
        }
    }
    // the kernel heap: an allocation made on this CPU comes from this node's
    // heap, whose pages are this node's frames
    let heap_note = node_heap_check()?;
    let per: alloc::vec::Vec<alloc::string::String> =
        (0..crate::smp::cpus_online()).map(|c| alloc::format!("CPU{}->{}", c, cpu_node(c))).collect();
    Ok(alloc::format!("{} nodes from the SRAT, {} checked (64 frames each, local free lists), {}, {}", n, checked, heap_note, per.join(" ")))
}

/// The running CPU's allocations come from its node's kernel heap, backed by
/// that node's frames.
fn node_heap_check() -> Result<alloc::string::String, &'static str> {
    if crate::allocator::node_heap_stats().0.is_empty() {
        return Err("no per-node kernel heaps");
    }
    let node = current_node();
    let v: alloc::vec::Vec<u8> = alloc::vec![7u8; 4096];
    let va = v.as_ptr() as u64;
    if crate::allocator::heap_node_of(va) != Some(node) {
        return Err("a kernel allocation did not come from the CPU's node heap");
    }
    #[cfg(target_arch = "x86_64")]
    {
        let phys = crate::memory::with_ctx(|ctx| crate::arch::x86::paging::translate(&ctx.mapper, va));
        if phys.map(node_of) != Some(node) {
            return Err("a node heap page is another node's memory");
        }
    }
    Ok(alloc::format!("kernel heap per node (node {} served this CPU)", node))
}
