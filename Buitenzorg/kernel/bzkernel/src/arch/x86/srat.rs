//! ACPI SRAT (System Resource Affinity Table) and SLIT (System Locality
//! Distance Information Table): the PC's NUMA layout, handed to `numa.rs`.
//!
//! Runs after `smp::init` (CPU indices are matched by Local APIC id) and before
//! anything allocates much. Without an SRAT nothing happens: one node.

use crate::memory::phys_to_virt;
use alloc::vec::Vec;

fn rd8(base: u64, off: u64) -> u8 {
    unsafe { core::ptr::read_volatile(phys_to_virt(base + off) as *const u8) }
}
fn rd32(base: u64, off: u64) -> u32 {
    unsafe { core::ptr::read_unaligned(phys_to_virt(base + off) as *const u32) }
}
fn rd64(base: u64, off: u64) -> u64 {
    unsafe { core::ptr::read_unaligned(phys_to_virt(base + off) as *const u64) }
}

/// Read SRAT (+ SLIT) and install the topology. Returns the node count, or
/// None when the firmware has no SRAT.
pub fn init() -> Option<usize> {
    let srat = crate::power::find_table(b"SRAT")?;
    let len = rd32(srat, 4) as u64;
    let mut memory: Vec<(u64, u64, u32)> = Vec::new();
    let mut apics: Vec<(u32, u32)> = Vec::new(); // (apic id, domain)
    let mut off = 48;
    while off + 2 <= len {
        let (kind, elen) = (rd8(srat, off), rd8(srat, off + 1) as u64);
        if elen < 2 || off + elen > len {
            break;
        }
        match kind {
            // Processor Local APIC affinity: domain bits 7..0 at +2, 31..8 at +9
            0 if elen >= 16 => {
                if rd32(srat, off + 4) & 1 != 0 {
                    let dom = rd8(srat, off + 2) as u32
                        | (rd8(srat, off + 9) as u32) << 8
                        | (rd8(srat, off + 10) as u32) << 16
                        | (rd8(srat, off + 11) as u32) << 24;
                    apics.push((rd8(srat, off + 3) as u32, dom));
                }
            }
            // Memory affinity
            1 if elen >= 40 => {
                if rd32(srat, off + 28) & 1 != 0 {
                    let base = rd64(srat, off + 8);
                    let size = rd64(srat, off + 16);
                    if size > 0 {
                        memory.push((base, base.saturating_add(size), rd32(srat, off + 2)));
                    }
                }
            }
            // Processor Local x2APIC affinity
            2 if elen >= 24 => {
                if rd32(srat, off + 12) & 1 != 0 {
                    apics.push((rd32(srat, off + 8), rd32(srat, off + 4)));
                }
            }
            _ => {}
        }
        off += elen;
    }
    let mut cpus: Vec<(usize, u32)> = Vec::new();
    for cpu in 0..crate::arch::cpu::MAX_CPUS {
        if let Some(id) = crate::smp::lapic_id_of(cpu) {
            if let Some(&(_, dom)) = apics.iter().find(|a| a.0 == id) {
                cpus.push((cpu, dom));
            }
        }
    }
    // SLIT: u64 locality count at +36, then count x count bytes
    let slit_bytes: Option<(Vec<u8>, usize)> = crate::power::find_table(b"SLIT").and_then(|slit| {
        let n = rd64(slit, 36);
        let total = rd32(slit, 4) as u64;
        if n == 0 || n > 64 || 44 + n * n > total {
            return None;
        }
        Some(((0..n * n).map(|i| rd8(slit, 44 + i)).collect(), n as usize))
    });
    let distances = slit_bytes.as_ref().map(|(v, n)| (v.as_slice(), *n));
    let nodes = crate::numa::install(&crate::numa::Description { memory: &memory, cpus: &cpus, distances });
    crate::println!(
        "[numa] SRAT: {} memory range(s), {} CPU affinity entr(ies), SLIT {} -> {} node(s)",
        memory.len(),
        apics.len(),
        if distances.is_some() { "yes" } else { "no" },
        nodes
    );
    crate::memory::numa_enable();
    if nodes > 1 {
        let per = crate::allocator::heap_size() / 2 / nodes as u64;
        let made = crate::allocator::init_node_heaps(per);
        crate::println!("[numa] kernel heap: {} node heap(s) of {} MiB, from each node's own frames", made, per >> 20);
    }
    Some(nodes)
}
