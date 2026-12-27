//! Glue for the **Limine boot protocol** (multi-arch M1, increment 2) — the
//! same requests on every architecture: on x86-64 the kernel ELF also boots
//! through the `bootloader` crate; the ARM64 port (M3) boots only through
//! Limine. Architecture-neutral (no asm, no CPU registers).
//!
//! The kernel image carries both hand-offs: `_start` for the `bootloader`
//! crate (`boot.rs`), and the Limine *requests* below, which Limine finds by
//! scanning the loaded image for their magic numbers (8-byte aligned; no
//! request delimiters are used, so the whole image is scanned). The entry-
//! point request makes Limine jump to [`limine_entry`] instead of `_start`.
//! Request layouts and IDs follow `limine.h` / PROTOCOL.md of the
//! limine-protocol repository (base revision 6).
//!
//! What Limine changes for the kernel, compared to the `bootloader` crate:
//! the executable runs in the higher half (>= 0xffff_ffff_8000_0000, slid —
//! the kernel is PIE); there is no identity map and PML4[0] is empty (see
//! `aspace::init`); the direct map (HHDM) covers only RAM-type regions + ACPI +
//! the framebuffer, so MMIO is mapped explicitly (`smp::map_mmio` already
//! does that); the RSDP comes back as an HHDM *virtual* address.

use core::ptr::{addr_of, read_volatile};

use crate::boot;

const MAGIC0: u64 = 0xc7b1dd30df4c8b88;
const MAGIC1: u64 = 0x0a82e883a194f07b;
const BASE_REVISION: u64 = 6;

#[repr(C)]
struct Request<R, X = ()> {
    id: [u64; 4],
    revision: u64,
    response: *const R,
    extra: X,
}

const fn req<R, X>(a: u64, b: u64, extra: X) -> Request<R, X> {
    Request { id: [MAGIC0, MAGIC1, a, b], revision: 0, response: core::ptr::null(), extra }
}

#[repr(C)]
struct HhdmResponse {
    revision: u64,
    offset: u64,
}

#[repr(C)]
struct MemmapEntry {
    base: u64,
    length: u64,
    kind: u64,
}

#[repr(C)]
struct MemmapResponse {
    revision: u64,
    count: u64,
    entries: *const *const MemmapEntry,
}

#[repr(C)]
struct LimineFramebuffer {
    address: u64,
    width: u64,
    height: u64,
    pitch: u64,
    bpp: u16,
    memory_model: u8,
    red_size: u8,
    red_shift: u8,
    green_size: u8,
    green_shift: u8,
    blue_size: u8,
    blue_shift: u8,
}

#[repr(C)]
struct FramebufferResponse {
    revision: u64,
    count: u64,
    framebuffers: *const *const LimineFramebuffer,
}

#[repr(C)]
struct AddrResponse {
    revision: u64,
    address: u64,
}

const MEMMAP_USABLE: u64 = 0;

// The requests. `static mut` + volatile reads: Limine writes the response
// pointers before the kernel runs, behind the compiler's back.
#[used]
static mut BASE_REVISION_TAG: [u64; 3] = [0xf9562b2d5c95a6c8, 0x6a7b384944536bdc, BASE_REVISION];
#[used]
static mut ENTRY: Request<u64, extern "C" fn() -> !> = req(0x13d86c035a1cd3e1, 0x2b0caa89d8f3026a, limine_entry);
#[used]
static mut STACK: Request<u64, u64> = req(0x224ef0460a8e8926, 0xe1cb0fc25f46ea3d, 512 * 1024);
#[used]
static mut HHDM: Request<HhdmResponse> = req(0x48dcf1cb8ad2b852, 0x63984e959a98244b, ());
#[used]
static mut MEMMAP: Request<MemmapResponse> = req(0x67cf3d9d378a806f, 0xe304acdfc50c3c62, ());
#[used]
static mut FRAMEBUFFER: Request<FramebufferResponse> = req(0x9d5827dcd881dd75, 0xa3148604f6fab11b, ());
#[used]
static mut RSDP: Request<AddrResponse> = req(0xc5e77b6b397e7b43, 0x27637845accdcf3c, ());
#[used]
static mut DTB: Request<AddrResponse> = req(0xb40ddb48fb54bac7, 0x545081493f81ffb7, ());
#[used]
static mut KERNEL_ADDRESS: Request<KernelAddressResponse> = req(0x71ba76863cc55f63, 0xb2644a48c516a487, ());

#[used]
static mut CMDLINE: Request<CmdlineResponse> = req(0x4b161536e598651e, 0xb390ad4a2f1f303a, ());
#[used]
static mut KERNEL_FILE: Request<KernelFileResponse> = req(0xad97e90e83f1ed67, 0x31eb5d1c5ff23b69, ());
#[used]
static mut EFI_TABLE: Request<AddrResponse> = req(0x5ceba5163eaaf6d6, 0x0a6981610cf65fcc, ());
#[used]
static mut EFI_MEMMAP: Request<EfiMemmapResponse> = req(0x7df62a431d6872d5, 0xa4fcdfb3e57306c8, ());

#[repr(C)]
struct CmdlineResponse {
    revision: u64,
    cmdline: *const u8,
}

#[repr(C)]
struct KernelFileResponse {
    revision: u64,
    file: *const LimineFile,
}

#[repr(C)]
struct EfiMemmapResponse {
    revision: u64,
    memmap: u64,
    memmap_size: u64,
    desc_size: u64,
    desc_version: u64,
}

#[repr(C)]
struct KernelAddressResponse {
    revision: u64,
    physical_base: u64,
    virtual_base: u64,
}

/// RISC-V: the hart id of the bootstrap hart (`limine_riscv_bsp_hartid_request`).
#[cfg(target_arch = "riscv64")]
#[used]
static mut BSP_HARTID: Request<AddrResponse> = req(0x1369359f025525f9, 0x2ff2a56178391bb6, ());

#[used]
static mut MODULES: Request<ModuleResponse> = req(0x3e7e279702be32af, 0xca1c4f3bd1280cee, ());

/// `struct limine_file` (the fields used here).
#[repr(C)]
struct LimineFile {
    revision: u64,
    address: u64,
    size: u64,
    path: *const u8,
    string: *const u8,
    media_type: u32,
    unused: u32,
    tftp_ipv4: [u8; 4],
    tftp_port: u32,
    partition_index: u32,
    mbr_disk_id: u32,
    gpt_disk_uuid: [u8; 16],
    gpt_part_uuid: [u8; 16],
    part_uuid: [u8; 16],
}

#[repr(C)]
struct ModuleResponse {
    revision: u64,
    count: u64,
    modules: *const *const LimineFile,
}

/// A NUL-terminated C string from the loader.
fn cstr(p: *const u8) -> &'static str {
    if p.is_null() {
        return "";
    }
    let mut n = 0;
    while n < 256 && unsafe { p.add(n).read() } != 0 {
        n += 1;
    }
    core::str::from_utf8(unsafe { core::slice::from_raw_parts(p, n) }).unwrap_or("")
}

fn response<R, X>(r: *const Request<R, X>) -> Option<&'static R> {
    let p = unsafe { read_volatile(addr_of!((*r).response)) };
    unsafe { p.as_ref() }
}

/// Limine jumps here (entry-point request), on its own 512 KiB stack, with
/// interrupts off and paging set up as described above.
extern "C" fn limine_entry() -> ! {
    // Serial first: any problem below should at least be reported.
    crate::serial::init();
    let tag = unsafe { read_volatile(addr_of!(BASE_REVISION_TAG)) };
    if tag[2] != 0 {
        panic!("limine: base revision {} not supported by this Limine", BASE_REVISION);
    }
    let hhdm = response(addr_of!(HHDM)).expect("limine: no HHDM response").offset;
    let mut info = boot::BootInfo::new("limine", hhdm);
    if let Some(mm) = response(addr_of!(MEMMAP)) {
        for i in 0..mm.count as usize {
            let e = unsafe { &**mm.entries.add(i) };
            info.add_region(e.base, e.base + e.length, e.kind == MEMMAP_USABLE);
        }
    }
    if let Some(fbr) = response(addr_of!(FRAMEBUFFER)) {
        if fbr.count > 0 {
            let f = unsafe { &**fbr.framebuffers };
            let bpp = (f.bpp as usize).div_ceil(8);
            let format = match (bpp, f.red_shift, f.green_shift, f.blue_shift) {
                (3 | 4, 16, 8, 0) => boot::PixelFormat::Bgr,
                (3 | 4, 0, 8, 16) => boot::PixelFormat::Rgb,
                _ => boot::PixelFormat::Unknown,
            };
            info.framebuffer = Some(boot::Framebuffer {
                addr: f.address,
                len: (f.pitch * f.height) as usize,
                width: f.width as usize,
                height: f.height as usize,
                stride: f.pitch as usize / bpp.max(1),
                bytes_per_pixel: bpp,
                format,
            });
        }
    }
    // Base revision >= 4: the RSDP is an HHDM virtual address.
    info.firmware.rsdp = response(addr_of!(RSDP)).map(|r| r.address - hhdm);
    info.firmware.dtb = response(addr_of!(DTB)).filter(|r| r.address != 0).map(|r| r.address - hhdm);
    #[cfg(target_arch = "riscv64")]
    {
        info.bsp_hartid = response(addr_of!(BSP_HARTID)).map(|r| r.address);
    }
    info.kernel_base = response(addr_of!(KERNEL_ADDRESS)).map(|r| (r.physical_base, r.virtual_base));
    // Modules (`module_path` in limine.conf), named by their `module_string`
    // or else by the file name.
    if let Some(mr) = response(addr_of!(MODULES)) {
        for i in 0..mr.count as usize {
            let f = unsafe { &**mr.modules.add(i) };
            let name = match cstr(f.string) {
                "" => cstr(f.path).rsplit('/').next().unwrap_or(""),
                s => s,
            };
            info.add_module(name, f.address, f.size);
        }
    }
    info.cmdline = response(addr_of!(CMDLINE)).map_or("", |r| cstr(r.cmdline));
    if let Some(f) = response(addr_of!(KERNEL_FILE)).and_then(|r| unsafe { r.file.as_ref() }) {
        info.boot_part = Some(f.gpt_part_uuid).filter(|g| *g != [0; 16]);
        info.boot_mbr = Some((f.mbr_disk_id, f.partition_index)).filter(|m| m.0 != 0 && m.1 != 0);
    }
    if let (Some(t), Some(m)) = (response(addr_of!(EFI_TABLE)), response(addr_of!(EFI_MEMMAP))) {
        info.efi = Some((t.address, m.memmap, m.memmap_size, m.desc_size));
    }
    crate::kernel_main(boot::install(info))
}
