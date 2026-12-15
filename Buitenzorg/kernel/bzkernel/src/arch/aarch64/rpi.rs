//! Direct boot on a Raspberry Pi 4 (roadmap R1): the Pi firmware's own
//! protocol, `kernel8.img`, without UEFI or Limine. The firmware (and QEMU
//! `-M raspi4b -kernel`) loads the flat image at physical 0x80000 and enters
//! its first instruction at EL2 with the MMU off and x0 = the Device Tree.
//!
//! This is the path that can be tested without a board: QEMU cannot get the
//! Pi's UEFI firmware as far as Limine (it stops at an unmodelled RNG
//! register, and `raspi4b` has no SD or PCIe for UEFI to read a disk from).
//!
//! The kernel is linked at 0xffffffff80000000 and expects what Limine leaves:
//! EL1, the MMU on, itself in the higher half, all RAM at an offset (HHDM),
//! Normal write-back in MAIR index 0. The head below recreates exactly that:
//! 1. secondary cores park; a missing DTB stops here, with a letter on the UART;
//! 2. the image moves to 2 MiB, so 2 MiB blocks can map it;
//! 3. .bss is cleared, EL2 drops to EL1 (the timers and FP handed down);
//! 4. page tables go up, the MMU comes on, and Rust runs in the higher half.
//!
//! Progress goes straight to the PL011 before the MMU is on, because a board
//! has no debugger attached: `B` entered, `R` relocated, `E` at EL1, `M` MMU
//! about to go on. `D` means no Device Tree, `3` entered at EL3.
//!
//! The screen (roadmap R2): before `kernel_main`, the VideoCore firmware is
//! asked for a framebuffer through its mailbox (property channel 8). It is
//! mapped Normal non-cacheable in its own window, so the GPU sees every write
//! without cache maintenance, and handed over in `BootInfo` exactly as Limine
//! hands over a UEFI framebuffer: console, window system and desktop need no
//! Pi-specific code.
//!
//! Limits, for now: the kernel image is mapped RWX (blocks, one attribute
//! set), and RAM above 0xFC00_0000 is ignored (the peripherals start there).
//! RAM holes inside the first 4 GiB (a 1 GiB board) are mapped Normal, which
//! is harmless: only device memory has read side effects.

use core::arch::global_asm;

use crate::boot;

/// Physical address the image runs at (the 2 MiB boundary the head chose:
/// 0x200000 on a Pi, RAM base + 2 MiB on QEMU virt).
static KPHYS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0x20_0000);
const KERNEL_VIRT: u64 = 0xffff_ffff_8000_0000;
/// The direct map of physical memory (what Limine calls the HHDM).
const PHYS_OFFSET: u64 = 0xffff_8000_0000_0000;
/// Peripherals (and the top of what the tables map as RAM).
const RAM_TOP: u64 = 0xFC00_0000;

const TABLES: usize = 10;
/// Where the framebuffer is mapped Normal non-cacheable (TTBR1 root entry 257).
const FB_WINDOW: u64 = 0xffff_8080_0000_0000;
/// Physical address of the mailbox framebuffer (0 = none): the V3D copies frames into it.
static FB_PHYS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// Physical address of the framebuffer the firmware gave us (0 = none).
pub fn framebuffer_phys() -> u64 {
    FB_PHYS.load(core::sync::atomic::Ordering::Relaxed)
}
/// The VideoCore mailbox (BCM2711), seen through the device mapping the head
/// puts over the peripherals.
const MAILBOX: u64 = PHYS_OFFSET + 0xfe00_b880;

#[repr(C, align(4096))]
pub struct Tables([[u64; 512]; TABLES]);
#[repr(C, align(16))]
pub struct Stack([u8; 512 * 1024]);

// Both live in .bss, cleared by the head before use. `#[no_mangle]` + `#[used]`:
// only the assembly below refers to them.
#[no_mangle]
#[used]
static mut bz_rpi_tables: Tables = Tables([[0; 512]; TABLES]);
#[no_mangle]
#[used]
static mut bz_rpi_stack: Stack = Stack([0; 512 * 1024]);

extern "C" {
    static __bz_kernel_end: u8;
}

global_asm!(
    r#"
    .section .text.rpi_head, "ax"
    .global bz_rpi_head
bz_rpi_head:
    // The Linux arm64 Image header (Documentation/arch/arm64/booting.rst):
    // QEMU `-kernel` on any machine, the Android emulator and crosvm/Cuttlefish
    // load an Image at a 2 MiB-aligned base + text_offset and enter offset 0
    // with the MMU off and x0 = the Device Tree -- the same contract as the
    // Pi firmware, so one head serves both.
    b       10f                         // code0
    .word   0                           // code1
    .quad   0x80000                     // text_offset
    .quad   __bz_kernel_end - {virt}    // image_size (with .bss)
    .quad   0xa                         // flags: LE, 4 KiB pages, anywhere in RAM
    .quad   0, 0, 0
    .ascii  "ARMd"                  // magic
    .word   0
10: mrs     x9, mpidr_el1
    tst     x9, #0xff
    b.ne    9f                          // only core 0 boots here
    mov     x19, x0                     // the Device Tree, in a register that survives
    // The early UART: the Pi's PL011 when we run in the low 1 GiB (a Pi 4's
    // RAM starts at 0); elsewhere (QEMU virt, crosvm) stay silent until Rust
    // has read the console from the Device Tree.
    adr     x9, bz_rpi_head
    mov     x27, #0
    lsr     x10, x9, #30
    cbnz    x10, 11f
    ldr     x27, =0xfe201000
11:
    mov     w0, #'B'
    bl      2f
    ldr     w9, [x19]
    ldr     w10, =0xedfe0dd0            // FDT magic, read little-endian
    cmp     x19, #0
    ccmp    w9, w10, #0, ne
    b.eq    1f
    mov     w0, #'D'
    bl      2f
    b       9f

    // Move the image to KERNEL_PHYS, from the top down (the copy may overlap).
    // Run from the next 2 MiB boundary at or above the load address (the Pi
    // loads at 0x80000 -> 0x200000; QEMU virt at 0x40080000 -> 0x40200000).
1:  adr     x1, bz_rpi_head
    ldr     x20, =0x1fffff
    add     x20, x1, x20
    and     x20, x20, #~0x1fffff
    ldr     x3, =(__bz_data_end - {virt})
    add     x3, x3, #7
    bic     x3, x3, #7
    cmp     x1, x20
    b.eq    4f
3:  subs    x3, x3, #8
    ldr     x4, [x1, x3]
    str     x4, [x20, x3]
    b.ne    3b
    dsb     sy
    ic      iallu
    dsb     sy
    isb
    adr     x4, 4f
    sub     x4, x4, x1
    add     x4, x4, x20
    br      x4

4:  mov     w0, #'R'
    bl      2f
    // Clear .bss (the tables and the stack are in it).
    ldr     x1, =(__bz_data_end - {virt})
    ldr     x2, =(__bz_kernel_end - {virt})
    add     x1, x1, x20
    add     x2, x2, x20
    add     x1, x1, #7
    bic     x1, x1, #7
5:  cmp     x1, x2
    b.hs    6f
    str     xzr, [x1], #8
    b       5b

    // Down to EL1.
6:  mrs     x0, currentel
    lsr     x0, x0, #2
    cmp     x0, #2
    b.lo    7f
    b.eq    61f
    mov     w0, #'3'
    bl      2f
    b       9f
61: mov     x0, #(1 << 31)              // HCR_EL2.RW: EL1 is AArch64
    msr     hcr_el2, x0
    mov     x0, #3                      // EL1 reaches the physical counter + timer
    msr     cnthctl_el2, x0
    msr     cntvoff_el2, xzr
    mov     x0, #0x33ff                 // no FP / SIMD traps to EL2
    msr     cptr_el2, x0
    msr     hstr_el2, xzr
    ldr     x0, =0x30d00800             // SCTLR_EL1 RES1 bits, MMU off
    msr     sctlr_el1, x0
    mov     x0, #0x3c5                  // EL1h, DAIF masked
    msr     spsr_el2, x0
    adr     x0, 7f
    msr     elr_el2, x0
    eret

7:  msr     spsel, #1
    mov     w0, #'E'
    bl      2f

    // Page tables (each 4 KiB, cleared above):
    //  0 root TTBR1   [256] -> 2 (all RAM at PHYS_OFFSET)   [511] -> 4 (the kernel)
    //  1 root TTBR0   [0]   -> 2 (identity, for the jump to the higher half)
    //  2 RAM L1       [0..2] 1 GiB blocks, [3] -> 3
    //  3 RAM L2       2 MiB blocks from 3 GiB up to the peripherals, then the
    //                 peripherals themselves as Device-nGnRnE (the mailbox)
    //  4 kernel L1    [510] -> 5
    //  5 kernel L2    2 MiB blocks over the image
    ldr     x21, =(bz_rpi_tables - {virt})
    add     x21, x21, x20
    mov     x1, #0x1000
    add     x22, x21, x1                // 1
    add     x23, x22, x1                // 2
    add     x24, x23, x1                // 3
    add     x25, x24, x1                // 4
    add     x26, x25, x1                // 5
    orr     x0, x23, #3                 // table descriptor
    str     x0, [x21, #256 * 8]
    str     x0, [x22]
    orr     x0, x25, #3
    str     x0, [x21, #511 * 8]
    orr     x0, x26, #3
    str     x0, [x25, #510 * 8]
    orr     x0, x24, #3
    str     x0, [x23, #3 * 8]
    mov     x2, #0x701                  // block: AF, inner shareable, Normal (attr 0)
    mov     x0, x2
    mov     x5, #0x40000000
    str     x0, [x23]
    cbnz    x27, 83f                    // not a Pi: the first 1 GiB is devices
    ldr     x6, =(0x409 | (3 << 53))
    str     x6, [x23]
83:
    add     x0, x0, x5
    str     x0, [x23, #8]
    add     x0, x0, x5
    str     x0, [x23, #16]
    add     x0, x0, x5                  // now 3 GiB + attributes
    mov     x3, #480                    // 0xC000_0000 .. 0xFC00_0000
    mov     x4, x24
8:  str     x0, [x4], #8
    add     x0, x0, #0x200000
    subs    x3, x3, #1
    b.ne    8b
    // 0xFC00_0000 .. 4 GiB: device blocks (attr 2), never executable.
    ldr     x0, =(0xfc000000 | 0x409 | (3 << 53))
    mov     x3, #32
82: str     x0, [x4], #8
    add     x0, x0, #0x200000
    subs    x3, x3, #1
    b.ne    82b
    ldr     x3, =(__bz_kernel_end - {virt} + 0x1fffff)
    lsr     x3, x3, #21
    orr     x0, x20, x2
    mov     x4, x26
81: str     x0, [x4], #8
    add     x0, x0, #0x200000
    subs    x3, x3, #1
    b.ne    81b

    mov     w0, #'M'
    bl      2f
    dsb     sy
    ldr     x0, =0x44ff                 // attr 0 Normal WB, attr 1 Normal NC
    msr     mair_el1, x0
    // T0SZ = T1SZ = 16, 4 KiB granules, WB inner-shareable walks, 40-bit PA.
    ldr     x0, =((16) | (1 << 8) | (1 << 10) | (3 << 12) | (16 << 16) | (1 << 24) | (1 << 26) | (3 << 28) | (2 << 30) | (2 << 32))
    msr     tcr_el1, x0
    msr     ttbr0_el1, x22
    msr     ttbr1_el1, x21
    isb
    tlbi    vmalle1
    dsb     nsh
    isb
    ldr     x0, =(0x30d00800 | 1 | (1 << 2) | (1 << 12)) // M, C, I
    msr     sctlr_el1, x0
    isb
    ldr     x1, =bz_rpi_main
    ldr     x2, =bz_rpi_stack
    mov     x3, #(512 * 1024)
    add     x2, x2, x3
    mov     sp, x2
    mov     x0, x19
    mov     x2, x1
    mov     x1, x20
    br      x2

    // One character on the PL011 the firmware left running; never hangs
    // on a dead UART. x0 = the character; clobbers x9-x11.
2:  cbz     x27, 23f
    mov     x9, x27
    mov     x10, #0x10000
21: ldr     w11, [x9, #0x18]
    tbz     w11, #5, 22f
    subs    x10, x10, #1
    b.ne    21b
22: str     w0, [x9]
23: ret

9:  wfe
    b       9b
    .ltorg
    .text
    "#,
    virt = const KERNEL_VIRT,
);

/// First Rust code of the direct boot, in the higher half with the MMU on:
/// describe the machine the way a loader would, then the normal `kernel_main`.
/// `phys` = where the head moved the image (a 2 MiB boundary).
#[no_mangle]
extern "C" fn bz_rpi_main(dtb: u64, phys: u64) -> ! {
    KPHYS.store(phys, core::sync::atomic::Ordering::Relaxed);
    let blob = (PHYS_OFFSET + dtb) as *const u8;
    // The firmware's tree tells a Raspberry Pi (VideoCore mailbox, EMMC2) from
    // every other machine that boots an arm64 Image (QEMU virt, crosvm).
    let mut pi = false;
    let mut fw_cfg = 0u64;
    let mut args = [0u8; 256];
    let mut args_len = 0usize;
    unsafe {
        crate::dtb::walk(blob, &mut |depth, node, prop, value| {
            let has = |hay: &[u8], needle: &[u8]| hay.windows(needle.len()).any(|w| w == needle);
            if depth == 1 && prop == b"compatible" && (has(value, b"brcm,bcm2711") || has(value, b"raspberrypi")) {
                pi = true;
            }
            if depth == 2 && node == b"chosen" && prop == b"bootargs" {
                args_len = value.len().min(args.len());
                args[..args_len].copy_from_slice(&value[..args_len]);
            }
            if depth == 2 && prop == b"compatible" && has(value, b"qemu,fw-cfg-mmio") {
                if let Some(at) = node.iter().position(|&c| c == b'@') {
                    fw_cfg = node[at + 1..].iter().fold(0u64, |a, &c| (a << 4) | (c as char).to_digit(16).unwrap_or(0) as u64);
                }
            }
        })
    };
    crate::serial::init();
    let mut info = boot::BootInfo::new(if pi { "rpi-direct" } else { "image" }, PHYS_OFFSET);
    let image_end = core::ptr::addr_of!(__bz_kernel_end) as u64 - KERNEL_VIRT + phys;
    let mut image_end = (image_end + 0xFFF) & !0xFFF;
    let total = unsafe { crate::dtb::total_size(blob) } as u64;
    let (dtb_lo, dtb_hi) = (dtb & !0xFFF, (dtb + total + 0xFFF) & !0xFFF);

    // A phone's bootloader (lk2nd, ABL) or U-Boot may leave the display
    // running and say so with a `simple-framebuffer` node; its memory, the
    // initial ramdisk (a boot.img's /disk) and `/reserved-memory` are kept
    // out of the frame allocator.
    let extras = if pi { None } else { Some(unsafe { crate::dtb::scan_boot_extras(blob) }) };
    let mut simplefb = None;
    if let Some(x) = &extras {
        if let Some(f) = x.framebuffer {
            simplefb = map_framebuffer_bpp(f.base, f.size, f.width, f.height, f.stride, f.bpp, if f.rgb { 1 } else { 0 });
            if simplefb.is_some() {
                SIMPLEFB.store(f.base, core::sync::atomic::Ordering::Relaxed);
                info.framebuffer = simplefb;
            }
        }
        if let Some((s, e)) = x.initrd {
            INITRD_START.store(s, core::sync::atomic::Ordering::Relaxed);
            INITRD_END.store(e, core::sync::atomic::Ordering::Relaxed);
        }
        unmap_nomap(x.reserved(), phys, image_end, dtb_lo, dtb_hi);
    }

    // QEMU's ramfb (an Image boot has no firmware framebuffer): a buffer right
    // after the image, of the size `bz.screen=WxH` asks for.
    if !pi && fw_cfg != 0 && simplefb.is_none() {
        let (w, h) = screen_arg(&args[..args_len]).unwrap_or((1280, 720));
        let fb = (image_end + 0x1F_FFFF) & !0x1F_FFFF;
        let len = w as u64 * h as u64 * 4;
        let clear_of_dtb = fb + len <= dtb_lo || fb >= dtb_hi;
        if clear_of_dtb && ramfb_setup(fw_cfg, fb, w, h) {
            info.framebuffer = map_framebuffer(fb, len, w, h, w * 4, 0);
            image_end = (fb + len + 0xFFF) & !0xFFF;
        }
    }

    // RAM from the Device Tree, minus the firmware's low memory + the image,
    // minus the tree itself. Regions go in ascending order, as add_region merges.
    let mut ram = [(0u64, 0u64); 8];
    let mut n = 0;
    unsafe {
        crate::dtb::scan_memory(blob, &mut |base, size| {
            if n < ram.len() {
                ram[n] = (base, base + size);
                n += 1;
            }
        })
    };
    info.add_region(0, image_end, false);
    // Holes in RAM, sorted: the tree, then (off a Pi) every reservation, the
    // ramdisk and the framebuffer. A no-map region loses its whole 2 MiB
    // blocks (the direct map dropped them, see `unmap_nomap`).
    let mut holes = [(0u64, 0u64); 40];
    let mut nh = 0;
    let mut hole = |a: u64, b: u64| {
        if b > a && nh < holes.len() {
            holes[nh] = (a & !0xFFF, (b + 0xFFF) & !0xFFF);
            nh += 1;
        }
    };
    hole(dtb_lo, dtb_hi);
    if let Some(x) = &extras {
        for &(a, b, nomap) in x.reserved() {
            if nomap {
                hole(a & !0x1F_FFFF, (b + 0x1F_FFFF) & !0x1F_FFFF);
            } else {
                hole(a, b);
            }
        }
        if let Some((a, b)) = x.initrd {
            hole(a, b);
        }
        if let (Some(f), true) = (x.framebuffer, simplefb.is_some()) {
            hole(f.base, f.base + f.size);
        }
    }
    holes[..nh].sort_unstable_by_key(|h| h.0);
    for &(start, end) in &ram[..n] {
        let (mut start, end) = (start.max(image_end), end.min(RAM_TOP));
        for &(a, b) in &holes[..nh] {
            if b <= start || a >= end {
                continue;
            }
            info.add_region(start, a.max(start), true);
            info.add_region(a.max(start), b.min(end), false);
            start = b.min(end).max(start);
        }
        if end > start {
            info.add_region(start, end, true);
        }
    }
    info.firmware.dtb = Some(dtb);
    info.kernel_base = Some((phys, KERNEL_VIRT));
    if pi {
        info.framebuffer = videocore_framebuffer(1280, 720);
        EMMC2_CLOCK_HZ.store(videocore_clock_rate(12) as u64, core::sync::atomic::Ordering::SeqCst);
    }
    crate::kernel_main(boot::install(info))
}

/// The initial ramdisk a boot.img (or QEMU `-initrd`) handed over, physical
/// start .. end; (0, 0) = none.
static INITRD_START: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
static INITRD_END: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
/// Physical base of the bootloader's `simple-framebuffer` in use (0 = none).
static SIMPLEFB: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// The initial ramdisk, if the loader passed one: (physical start, end).
pub fn initrd() -> Option<(u64, u64)> {
    let s = INITRD_START.load(core::sync::atomic::Ordering::Relaxed);
    let e = INITRD_END.load(core::sync::atomic::Ordering::Relaxed);
    (e > s).then_some((s, e))
}

/// Physical base of the bootloader framebuffer the screen uses, if any.
pub fn simple_framebuffer() -> Option<u64> {
    Some(SIMPLEFB.load(core::sync::atomic::Ordering::Relaxed)).filter(|&b| b != 0)
}

/// Take `no-map` reservations out of the direct map. The head maps RAM as
/// Normal cacheable 1 GiB / 2 MiB blocks; on a Qualcomm phone some of that is
/// the modem's or TrustZone's, and a speculative fetch from it is an access
/// violation that resets the phone. Every 2 MiB block that overlaps such a
/// region (and holds neither the kernel nor the tree) is made invalid: the
/// 1 GiB blocks of 1-3 GiB are split into 2 MiB ones first (tables 8, 9).
fn unmap_nomap(reserved: &[(u64, u64, bool)], kphys: u64, image_end: u64, dtb_lo: u64, dtb_hi: u64) {
    let tables = unsafe { core::ptr::addr_of_mut!(bz_rpi_tables.0) };
    let mut changed = false;
    for &(a, b, nomap) in reserved {
        if !nomap {
            continue;
        }
        let mut blk = a & !0x1F_FFFF;
        while blk < b && blk < RAM_TOP {
            let keep = (blk < image_end && blk + 0x20_0000 > kphys) || (blk < dtb_hi && blk + 0x20_0000 > dtb_lo);
            let gib = (blk >> 30) as usize;
            if !keep && (1..=3).contains(&gib) {
                let l1 = unsafe { &mut (*tables)[2] };
                let l2_index = if gib == 3 { 3 } else { 7 + gib }; // 1 -> 8, 2 -> 9
                let l2 = unsafe { &mut (*tables)[l2_index] };
                if gib != 3 && l1[gib] & 3 == 1 {
                    // a 1 GiB block: becomes a table of 2 MiB blocks with the same attributes
                    let attrs = l1[gib] & (0xFFF | (0xFFF << 52)); // block attributes, low and high
                    for (i, e) in l2.iter_mut().enumerate() {
                        *e = ((gib as u64) << 30) + ((i as u64) << 21) | attrs;
                    }
                    l1[gib] = kernel_phys(l2.as_ptr() as u64) | 3;
                }
                // (table 3 starts at 3 GiB: the same index)
                l2[((blk >> 21) & 511) as usize] = 0;
                changed = true;
            }
            blk += 0x20_0000;
        }
    }
    if changed {
        unsafe { core::arch::asm!("dsb ishst", "tlbi vmalle1", "dsb ish", "isb", options(nostack)) };
    }
}

/// `bz.screen=WxH` among the boot arguments (bounded to sane sizes).
fn screen_arg(args: &[u8]) -> Option<(u32, u32)> {
    let s = core::str::from_utf8(args).ok()?;
    let v = s.trim_end_matches('\0').split_whitespace().find_map(|a| a.strip_prefix("bz.screen="))?;
    let (w, h) = v.split_once('x')?;
    let (w, h) = (w.parse::<u32>().ok()?, h.parse::<u32>().ok()?);
    ((160..=3840).contains(&w) && (160..=3840).contains(&h)).then_some((w & !3, h)) // ramfb rows must be 16-byte multiples (QEMU): 454 -> 452
}

/// The fw_cfg DMA request block followed by the ramfb configuration (big-endian).
#[repr(C, align(64))]
struct FwCfgDma([u8; 16 + 28]);
static mut FW_DMA: FwCfgDma = FwCfgDma([0; 44]);

/// Program QEMU's ramfb (`-device ramfb`) to scan out `fb`: find the fw_cfg
/// file `etc/ramfb`, then write its 28-byte configuration by fw_cfg DMA (the
/// only way to write fw_cfg). The registers sit in the first 1 GiB, which the
/// head maps as device memory on machines that are not a Pi.
fn ramfb_setup(base_phys: u64, fb: u64, w: u32, h: u32) -> bool {
    let base = PHYS_OFFSET + base_phys;
    let select = |key: u16| unsafe { ((base + 8) as *mut u16).write_volatile(key.to_be()) };
    let byte = || unsafe { (base as *const u8).read_volatile() };
    let be32 = || u32::from_be_bytes([byte(), byte(), byte(), byte()]);
    select(0);
    if [byte(), byte(), byte(), byte()] != *b"QEMU" {
        return false;
    }
    select(0x19);
    let count = be32().min(1024);
    let mut key = None;
    for _ in 0..count {
        let _size = be32();
        let k = u16::from_be_bytes([byte(), byte()]);
        let _ = [byte(), byte()];
        let mut name = [0u8; 56];
        for b in name.iter_mut() {
            *b = byte();
        }
        if name.starts_with(b"etc/ramfb\0") {
            key = Some(k);
        }
    }
    let Some(key) = key else { return false };
    let block = unsafe { &mut *core::ptr::addr_of_mut!(FW_DMA.0) };
    let req = kernel_phys(block.as_ptr() as u64);
    block[0..4].copy_from_slice(&(((key as u32) << 16) | 0x08 | 0x10).to_be_bytes()); // select + write
    block[4..8].copy_from_slice(&28u32.to_be_bytes());
    block[8..16].copy_from_slice(&(req + 16).to_be_bytes());
    block[16..24].copy_from_slice(&fb.to_be_bytes());
    block[24..28].copy_from_slice(&0x3432_5258u32.to_be_bytes()); // XR24 = XRGB8888
    block[28..32].copy_from_slice(&0u32.to_be_bytes());
    block[32..36].copy_from_slice(&w.to_be_bytes());
    block[36..40].copy_from_slice(&h.to_be_bytes());
    block[40..44].copy_from_slice(&(w * 4).to_be_bytes());
    flush(block.as_ptr() as u64, 44);
    unsafe { ((base + 16) as *mut u64).write_volatile(req.to_be()) };
    for _ in 0..1_000_000 {
        flush(block.as_ptr() as u64, 4);
        let control = unsafe { core::ptr::read_volatile(block.as_ptr() as *const [u8; 4]) };
        let control = u32::from_be_bytes(control);
        if control & !1 == 0 {
            return control & 1 == 0;
        }
        core::hint::spin_loop();
    }
    false
}

/// The EMMC2 (SD card) base clock the firmware set up, in Hz (0 = unknown).
pub static EMMC2_CLOCK_HZ: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// A firmware clock's rate (mailbox tag 0x00030002); 0 if it would not say.
fn videocore_clock_rate(id: u32) -> u32 {
    let m = unsafe { core::ptr::addr_of_mut!(MAILBOX_MSG.0) as *mut u32 };
    let words: [u32; 8] = [8 * 4, 0, 0x0003_0002, 8, 8, id, 0, 0];
    for (i, w) in words.iter().enumerate() {
        unsafe { m.add(i).write_volatile(*w) };
    }
    if !mailbox_call(m, 8 * 4) {
        return 0;
    }
    unsafe { m.add(6).read_volatile() }
}

/// Serializes runtime mailbox calls (the HW_* syscalls run on any CPU; the
/// boot-time helpers above run before anything else can).
static MBOX_LOCK: spin::Mutex<()> = spin::Mutex::new(());

/// The last `firmware_property` answer: buffer response code << 32 | tag
/// response code (u64::MAX = the mailbox itself did not answer).
static LAST_PROPERTY: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// `LAST_PROPERTY` for diagnostics.
pub fn last_property_status() -> u64 {
    LAST_PROPERTY.load(core::sync::atomic::Ordering::Relaxed)
}

/// One VideoCore firmware property: `tag` with request words `values` (at
/// most 8); the answer's words replace them. False if the firmware did not
/// answer or rejected the tag.
pub fn firmware_property(tag: u32, values: &mut [u32]) -> bool {
    let n = values.len().min(40);
    let _guard = MBOX_LOCK.lock();
    let m = unsafe { core::ptr::addr_of_mut!(MAILBOX_MSG.0) as *mut u32 };
    let total = 6 + n; // size, code, tag, buffer bytes, request code, values..., end
    unsafe {
        m.write_volatile((total * 4) as u32);
        m.add(1).write_volatile(0);
        m.add(2).write_volatile(tag);
        m.add(3).write_volatile((n * 4) as u32);
        m.add(4).write_volatile(0);
        for (i, v) in values.iter().take(n).enumerate() {
            m.add(5 + i).write_volatile(*v);
        }
        m.add(5 + n).write_volatile(0);
    }
    if !mailbox_call(m, (total * 4) as u64) {
        LAST_PROPERTY.store(u64::MAX, core::sync::atomic::Ordering::Relaxed);
        return false;
    }
    let (code, tag_code) = unsafe { (m.add(1).read_volatile(), m.add(4).read_volatile()) };
    LAST_PROPERTY.store((code as u64) << 32 | tag_code as u64, core::sync::atomic::Ordering::Relaxed);
    // bit 31 of the tag's response code = "answered"
    if tag_code & 0x8000_0000 == 0 {
        return false;
    }
    for (i, v) in values.iter_mut().take(n).enumerate() {
        *v = unsafe { m.add(5 + i).read_volatile() };
    }
    true
}

/// The board's Ethernet MAC address from the firmware (mailbox tag 0x00010003).
pub fn board_mac() -> Option<[u8; 6]> {
    let m = unsafe { core::ptr::addr_of_mut!(MAILBOX_MSG.0) as *mut u32 };
    let words: [u32; 8] = [8 * 4, 0, 0x0001_0003, 8, 0, 0, 0, 0];
    for (i, w) in words.iter().enumerate() {
        unsafe { m.add(i).write_volatile(*w) };
    }
    if !mailbox_call(m, 8 * 4) {
        return None;
    }
    let b = unsafe { core::slice::from_raw_parts(m.add(5) as *const u8, 6) };
    let mac = [b[0], b[1], b[2], b[3], b[4], b[5]];
    if mac == [0; 6] { None } else { Some(mac) }
}

/// Tell the VideoCore the VL805 USB controller at PCI address `dev_addr`
/// (bus << 20 | device << 15 | function << 12) was reset, so it loads the
/// VL805's firmware (mailbox tag 0x00030058, NOTIFY_XHCI_RESET).
pub fn notify_xhci_reset(dev_addr: u32) -> bool {
    let m = unsafe { core::ptr::addr_of_mut!(MAILBOX_MSG.0) as *mut u32 };
    let words: [u32; 7] = [7 * 4, 0, 0x0003_0058, 4, 4, dev_addr, 0];
    for (i, w) in words.iter().enumerate() {
        unsafe { m.add(i).write_volatile(*w) };
    }
    mailbox_call(m, 7 * 4)
}

#[repr(C, align(16))]
struct Message([u32; 48]);
static mut MAILBOX_MSG: Message = Message([0; 48]);

fn kernel_phys(va: u64) -> u64 {
    va - KERNEL_VIRT + KPHYS.load(core::sync::atomic::Ordering::Relaxed)
}

/// Clean + invalidate `[va, va+len)` to the point of coherency (the VideoCore
/// reads and writes the message in memory, not in our cache).
fn flush(va: u64, len: u64) {
    let mut a = va & !63;
    while a < va + len {
        unsafe { core::arch::asm!("dc civac, {}", in(reg) a, options(nostack)) };
        a += 64;
    }
    unsafe { core::arch::asm!("dsb sy", options(nostack)) };
}

/// One mailbox property call on channel 8; false if the firmware did not answer.
fn mailbox_call(msg: *mut u32, len: u64) -> bool {
    let reg = |off: u64| (MAILBOX + off) as *mut u32;
    let addr = kernel_phys(msg as u64) as u32;
    flush(msg as u64, len);
    unsafe {
        let mut n = 0u32;
        while reg(0x18).read_volatile() & (1 << 31) != 0 {
            n += 1;
            if n > 10_000_000 {
                return false;
            }
        }
        reg(0x20).write_volatile(addr | 8);
        loop {
            let mut n = 0u32;
            while reg(0x18).read_volatile() & (1 << 30) != 0 {
                n += 1;
                if n > 50_000_000 {
                    return false;
                }
            }
            if reg(0x00).read_volatile() == addr | 8 {
                break;
            }
        }
    }
    flush(msg as u64, len);
    unsafe { msg.add(1).read_volatile() == 0x8000_0000 }
}

/// Ask the VideoCore for a `width` x `height`, 32-bit framebuffer and map it.
fn videocore_framebuffer(width: u32, height: u32) -> Option<boot::Framebuffer> {
    let m = unsafe { core::ptr::addr_of_mut!(MAILBOX_MSG.0) as *mut u32 };
    let words: [u32; 35] = [
        35 * 4, 0,
        0x0004_8003, 8, 8, width, height,      // physical size
        0x0004_8004, 8, 8, width, height,      // virtual size
        0x0004_8009, 8, 8, 0, 0,               // virtual offset
        0x0004_8005, 4, 4, 32,                 // depth
        0x0004_8006, 4, 4, 0,                  // pixel order: BGR in memory (0x00RRGGBB words)
        0x0004_0001, 8, 8, 4096, 0,            // allocate buffer -> base, size
        0x0004_0008, 4, 4, 0,                  // pitch
        0,
    ];
    for (i, w) in words.iter().enumerate() {
        unsafe { m.add(i).write_volatile(*w) };
    }
    if !mailbox_call(m, 35 * 4) {
        return None;
    }
    let at = |i: usize| unsafe { m.add(i).read_volatile() };
    let (w, h, order, bus, size, pitch) = (at(5), at(6), at(24), at(28), at(29), at(33));
    if bus == 0 || size == 0 || pitch < w * 4 || w == 0 || h == 0 {
        return None;
    }
    let phys = (bus & 0x3FFF_FFFF) as u64;
    let len = (pitch as u64) * h as u64;
    FB_PHYS.store(phys, core::sync::atomic::Ordering::Relaxed);
    map_framebuffer(phys, len, w, h, pitch, order)
}

/// Map a framebuffer in its own window: Normal non-cacheable (MAIR index 1),
/// 2 MiB blocks, so the scan-out engine sees every write without cache
/// maintenance. `order` 1 = RGB in memory, else BGR (0x00RRGGBB words).
fn map_framebuffer(phys: u64, len: u64, w: u32, h: u32, pitch: u32, order: u32) -> Option<boot::Framebuffer> {
    map_framebuffer_bpp(phys, len, w, h, pitch, 4, order)
}

/// [`map_framebuffer`] for 4 or 3 bytes per pixel (`pitch` in bytes).
fn map_framebuffer_bpp(phys: u64, len: u64, w: u32, h: u32, pitch: u32, bpp: u32, order: u32) -> Option<boot::Framebuffer> {
    let tables = unsafe { core::ptr::addr_of_mut!(bz_rpi_tables.0) };
    let (l0, l1, l2) = unsafe { (&mut (*tables)[0], &mut (*tables)[6], &mut (*tables)[7]) };
    let base = phys & !0x1F_FFFF;
    let blocks = ((phys + len - base) + 0x1F_FFFF) >> 21;
    if blocks > 512 {
        return None;
    }
    for i in 0..blocks as usize {
        l2[i] = (base + ((i as u64) << 21)) | 0x400 | 0x300 | (1 << 2) | 1 | (3 << 53);
    }
    l1[0] = kernel_phys(l2.as_ptr() as u64) | 3;
    l0[((FB_WINDOW >> 39) & 511) as usize] = kernel_phys(l1.as_ptr() as u64) | 3;
    unsafe { core::arch::asm!("dsb ishst", "tlbi vmalle1", "dsb ish", "isb", options(nostack)) };

    Some(boot::Framebuffer {
        addr: FB_WINDOW + (phys - base),
        len: len as usize,
        width: w as usize,
        height: h as usize,
        stride: (pitch / bpp) as usize,
        bytes_per_pixel: bpp as usize,
        format: if order == 1 { boot::PixelFormat::Rgb } else { boot::PixelFormat::Bgr },
    })
}
