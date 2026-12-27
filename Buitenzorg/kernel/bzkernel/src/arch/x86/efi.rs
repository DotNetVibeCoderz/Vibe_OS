//! UEFI runtime services on x86-64: `GetVariable` and `SetVariable`, called
//! at their physical addresses (see `efivars.rs`).
//!
//! The firmware's memory below 512 GiB that is marked for run time is mapped
//! one to one in a page table used only for these calls; everything from the
//! second top-level entry up is the kernel's own table, so the stack, the
//! heap and the buffers handed over stay where they are. A call runs with
//! interrupts off.

use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, Ordering};
use spin::Mutex;

const PRESENT: u64 = 1;
const WRITE: u64 = 2;
/// EFI_MEMORY_RUNTIME.
const RUNTIME: u64 = 1 << 63;

type GetVariable = extern "efiapi" fn(*const u16, *const [u8; 16], *mut u32, *mut usize, *mut u8) -> u64;
type SetVariable = extern "efiapi" fn(*const u16, *const [u8; 16], u32, usize, *const u8) -> u64;

/// (GetVariable, SetVariable), physical; 0 = none.
static SERVICES: Mutex<(u64, u64)> = Mutex::new((0, 0));
static CR3: AtomicU64 = AtomicU64::new(0);

fn table(phys: u64) -> &'static mut [u64; 512] {
    unsafe { &mut *(crate::memory::phys_to_virt(phys) as *mut [u64; 512]) }
}

fn new_table() -> Option<u64> {
    crate::memory::alloc_dma_frame().map(|(p, _)| p)
}

fn map(root: u64, at: u64) -> Option<()> {
    let mut t = root;
    for level in [39, 30, 21] {
        let e = &mut table(t)[(at >> level) as usize & 511];
        if *e & PRESENT == 0 {
            *e = new_table()? | PRESENT | WRITE;
        }
        t = *e & 0x000F_FFFF_FFFF_F000;
    }
    table(t)[(at >> 12) as usize & 511] = at | PRESENT | WRITE;
    Some(())
}

/// `system_table` is a virtual address (Limine's direct map); `map_at`,
/// `map_size` and `desc_size` describe the EFI memory map.
pub fn init(system_table: u64, map_at: u64, map_size: u64, desc_size: u64) {
    if system_table == 0 || map_at == 0 || desc_size < 40 {
        return;
    }
    let read = |a: u64| unsafe { core::ptr::read_unaligned(a as *const u64) };
    if read(system_table) != u64::from_le_bytes(*b"IBI SYST") {
        crate::println!("[efi] no system table at the address the loader gave");
        return;
    }
    let runtime = read(system_table + 88);
    let Some(root) = new_table() else { return };
    let mut pages = 0u64;
    let mut at = 0;
    while at + desc_size <= map_size {
        let d = map_at + at;
        at += desc_size;
        let (phys, count, attributes) = (read(d + 8), read(d + 24), read(d + 32));
        if attributes & RUNTIME == 0 || phys + count * 4096 > 512 << 30 || count > 1 << 16 {
            continue;
        }
        for i in 0..count {
            if map(root, phys + i * 4096).is_none() {
                return;
            }
        }
        pages += count;
    }
    // the table itself may be outside of what is marked for run time
    let rt = crate::memory::phys_to_virt(0) + runtime;
    if pages == 0 || read(rt) != u64::from_le_bytes(*b"RUNTSERV") {
        crate::println!("[efi] no runtime services");
        return;
    }
    *SERVICES.lock() = (read(rt + 72), read(rt + 88));
    CR3.store(root, Ordering::Release);
    crate::println!("[efi] runtime services ready ({} KiB of firmware memory)", pages * 4);
}

pub fn available() -> bool {
    CR3.load(Ordering::Acquire) != 0
}

/// Run `f` under the firmware's page table.
fn with_firmware<R>(f: impl FnOnce(u64, u64) -> R) -> Option<R> {
    let root = CR3.load(Ordering::Acquire);
    if root == 0 {
        return None;
    }
    let services = SERVICES.lock();
    Some(x86_64::instructions::interrupts::without_interrupts(|| {
        let (old, flags) = x86_64::registers::control::Cr3::read();
        let from = table(old.start_address().as_u64());
        // new kernel mappings may have come since the last call
        table(root)[1..].copy_from_slice(&from[1..]);
        let new = x86_64::structures::paging::PhysFrame::containing_address(x86_64::PhysAddr::new(root));
        unsafe { x86_64::registers::control::Cr3::write(new, flags) };
        let r = f(services.0, services.1);
        unsafe { x86_64::registers::control::Cr3::write(old, flags) };
        r
    }))
}

const TOO_SMALL: u64 = 1 << 63 | 5;

/// The value of a variable, or the EFI status (low bits).
pub fn get(name: &[u16], guid: &[u8; 16]) -> Result<Vec<u8>, u64> {
    let mut buf: Vec<u8> = alloc::vec![0; 1024];
    loop {
        let mut size = buf.len();
        let mut attributes = 0u32;
        let (n, g, b) = (name.as_ptr(), guid as *const [u8; 16], buf.as_mut_ptr());
        let status = with_firmware(|get, _| {
            let f: GetVariable = unsafe { core::mem::transmute(get) };
            f(n, g, &mut attributes, &mut size, b)
        })
        .ok_or(3u64)?;
        match status {
            0 => {
                buf.truncate(size);
                return Ok(buf);
            }
            TOO_SMALL if size > buf.len() && size < 1 << 20 => buf.resize(size, 0),
            s => return Err(s & 0xFFFF),
        }
    }
}

pub fn set(name: &[u16], guid: &[u8; 16], attributes: u32, data: &[u8]) -> Result<(), u64> {
    let (n, g) = (name.as_ptr(), guid as *const [u8; 16]);
    let status = with_firmware(|_, set| {
        let f: SetVariable = unsafe { core::mem::transmute(set) };
        f(n, g, attributes, data.len(), data.as_ptr())
    })
    .ok_or(3u64)?;
    if status == 0 { Ok(()) } else { Err(status & 0xFFFF) }
}
