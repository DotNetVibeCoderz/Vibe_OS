//! Minimal static ELF64 loader for ring-3 user programs (v0.4 "Tunas").
//! Maps PT_LOAD segments as user-accessible pages into the current address
//! space and returns the entry point. Only what the bflat/zerolib output
//! needs: ET_EXEC, x86-64, PT_LOAD segments, no relocations, no interpreter.

use alloc::vec::Vec;

use crate::arch::paging::{self, Flags};
use crate::memory::MemCtx;

const PT_LOAD: u32 = 1;
const PF_X: u32 = 1;
const PF_W: u32 = 2;

fn read_u16(b: &[u8], o: usize) -> u16 {
    u16::from_le_bytes([b[o], b[o + 1]])
}
fn read_u32(b: &[u8], o: usize) -> u32 {
    u32::from_le_bytes([b[o], b[o + 1], b[o + 2], b[o + 3]])
}
fn read_u64(b: &[u8], o: usize) -> u64 {
    u64::from_le_bytes([
        b[o], b[o + 1], b[o + 2], b[o + 3], b[o + 4], b[o + 5], b[o + 6], b[o + 7],
    ])
}

pub struct LoadedProgram {
    pub entry: u64,
    /// Virtual addresses of every page mapped for this program, so it can be
    /// unmapped on exit (see [`crate::memory::unmap_user_pages`]).
    pub pages: Vec<u64>,
}

/// A program file in frames of its own that stay for good, so that everyone
/// who runs it can share them: its read-only parts are mapped, not copied.
pub struct Resident(&'static [u8]);

impl Resident {
    /// `len` bytes, page by page aligned, filled by `fill`.
    pub fn new(len: usize, fill: impl FnOnce(&mut [u8]) -> Result<(), &'static str>) -> Result<Resident, &'static str> {
        let layout = core::alloc::Layout::from_size_align(len.next_multiple_of(4096), 4096).map_err(|_| "bad program size")?;
        if len == 0 {
            return Err("not an ELF file");
        }
        let at = unsafe { alloc::alloc::alloc_zeroed(layout) };
        if at.is_null() {
            return Err("out of memory");
        }
        if let Err(e) = fill(unsafe { core::slice::from_raw_parts_mut(at, len) }) {
            unsafe { alloc::alloc::dealloc(at, layout) };
            return Err(e);
        }
        crate::arch::cpu::sync_code(at as u64, layout.size());
        Ok(Resident(unsafe { core::slice::from_raw_parts(at, len) }))
    }

    pub fn bytes(&self) -> &'static [u8] {
        self.0
    }
}

/// Load `image` into the currently installed address space, allocating frames
/// from the paging context. Returns the entry point virtual address.
/// `resident`: `image` is a [`Resident`]'s, whose frames may be shared.
pub fn load(image: &[u8], resident: bool, ctx: &mut MemCtx) -> Result<LoadedProgram, &'static str> {
    if image.len() < 64 || &image[0..4] != b"\x7FELF" {
        return Err("not an ELF file");
    }
    if image[4] != 2 {
        return Err("not ELF64");
    }
    if read_u16(image, 16) != 2 {
        return Err("not ET_EXEC");
    }
    if read_u16(image, 18) != paging::ELF_MACHINE {
        return Err("built for another CPU architecture");
    }

    let entry = read_u64(image, 24);
    let phoff = read_u64(image, 32) as usize;
    let phentsize = read_u16(image, 54) as usize;
    let phnum = read_u16(image, 56) as usize;

    let mut pages = Vec::new();
    for i in 0..phnum {
        let ph = phoff + i * phentsize;
        if read_u32(image, ph) != PT_LOAD {
            continue;
        }
        let flags = read_u32(image, ph + 4);
        let offset = read_u64(image, ph + 8) as usize;
        let vaddr = read_u64(image, ph + 16);
        let filesz = read_u64(image, ph + 32) as usize;
        let memsz = read_u64(image, ph + 40) as usize;
        let file = image.get(offset..offset.saturating_add(filesz)).ok_or("segment file range out of bounds")?;
        if resident && flags & PF_W == 0 && filesz == memsz && (file.as_ptr() as u64 ^ vaddr) & 0xFFF == 0 {
            share_segment(file, vaddr, flags & PF_X != 0, ctx)?;
            continue;
        }
        map_segment(
            image, offset, vaddr, filesz, memsz, flags, ctx, &mut pages,
        )?;
    }

    Ok(LoadedProgram { entry, pages })
}

/// Map a read-only segment onto the frames its file is in. The rest of the
/// first and the last page shows what is beside it in the file, which is no
/// secret from a program that may read the file.
fn share_segment(file: &[u8], vaddr: u64, exec: bool, ctx: &mut MemCtx) -> Result<(), &'static str> {
    let at = file.as_ptr() as u64;
    let flags = Flags { write: false, user: true, exec };
    for page in (vaddr & !0xFFF..vaddr + file.len() as u64).step_by(4096) {
        let phys = paging::translate(&ctx.mapper, (at & !0xFFF) + (page - (vaddr & !0xFFF))).ok_or("program file not in memory")?;
        paging::map_shared(&mut ctx.mapper, &mut ctx.frames, page, phys, flags)?;
    }
    Ok(())
}

/// Map one PT_LOAD segment: allocate frames page by page, copy file bytes,
/// zero the rest (bss), and map user-accessible. Parent table entries are
/// marked user-accessible too, or ring 3 would fault walking them.
#[allow(clippy::too_many_arguments)]
fn map_segment(
    image: &[u8],
    offset: usize,
    vaddr: u64,
    filesz: usize,
    memsz: usize,
    flags: u32,
    ctx: &mut MemCtx,
    pages: &mut Vec<u64>,
) -> Result<(), &'static str> {
    let page_flags = Flags { write: flags & PF_W != 0, user: true, exec: flags & PF_X != 0 };

    let start = vaddr & !0xFFF;
    let end = vaddr + memsz as u64;
    let mut page_addr = start;
    while page_addr < end {
        let phys = ctx.frames.alloc().ok_or("out of frames loading ELF")?;

        // Zero the frame, then copy the slice of the segment that lands in it.
        // Access it through the kernel's identity/offset mapping via a
        // temporary writable kernel mapping is avoided by writing before the
        // user mapping is installed: we use the physical-memory offset map.
        let dst = crate::memory::phys_to_virt(phys) as *mut u8;
        unsafe { core::ptr::write_bytes(dst, 0, 4096) };

        // Bytes of this page that fall within [vaddr, vaddr+filesz).
        let page_end = page_addr + 4096;
        let copy_lo = core::cmp::max(page_addr, vaddr);
        let copy_hi = core::cmp::min(page_end, vaddr + filesz as u64);
        if copy_lo < copy_hi {
            let file_off = offset + (copy_lo - vaddr) as usize;
            let len = (copy_hi - copy_lo) as usize;
            let dst_off = (copy_lo - page_addr) as usize;
            if file_off + len > image.len() {
                return Err("segment file range out of bounds");
            }
            unsafe {
                core::ptr::copy_nonoverlapping(
                    image[file_off..].as_ptr(),
                    dst.add(dst_off),
                    len,
                );
            }
        }
        if page_flags.exec {
            crate::arch::cpu::sync_code(dst as u64, 4096);
        }

        paging::map(&mut ctx.mapper, &mut ctx.frames, page_addr, phys, page_flags)?;
        pages.push(page_addr);
        page_addr += 4096;
    }
    crate::arch::cpu::flush_tlb();
    Ok(())
}
