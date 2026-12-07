//! Intel integrated graphics, step 1 of GPU support: identify the GPU and
//! read how the firmware set it up -- stolen memory, the global GTT, the
//! display plane that scans out the boot framebuffer -- without writing a
//! single register (the firmware's display is what is on the screen). The
//! check that matters for the next steps (the blitter, then 3D): the plane's
//! surface address, looked up in the GGTT, must land on the framebuffer the
//! loader handed over. Shell `gpu` prints the result.

use alloc::{format, string::String, vec::Vec};
use core::ptr::read_volatile;
use spin::Mutex;

use crate::pci::PciDevice;

static INFO: Mutex<Vec<String>> = Mutex::new(Vec::new());
/// The display registers once mapped (0 = none): the vsync counter reads them.
static PIPE_REGS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// The laptop panel's backlight (Sulur S4, untested on hardware): the PCH's
/// PWM, as Linux `lpt_set_backlight` -- BLC_PWM_PCH_CTL2 (0xC8254) holds the
/// period in bits 31:16 and the duty cycle in 15:0. False when the display
/// registers are not mapped or the firmware left no period.
pub fn set_backlight(pct: u32) -> bool {
    let regs = PIPE_REGS.load(core::sync::atomic::Ordering::Relaxed);
    if regs == 0 {
        return false;
    }
    let reg = (regs + 0xC8254) as *mut u32;
    let ctl2 = unsafe { read_volatile(reg) };
    let max = ctl2 >> 16;
    if max == 0 {
        return false;
    }
    let duty = (max * pct.min(100) / 100).max(if pct == 0 { 0 } else { 1 });
    unsafe { core::ptr::write_volatile(reg, (ctl2 & 0xFFFF_0000) | duty) };
    true
}

/// Pipe A's frame counter (untested on hardware: the Latitude 7290 run
/// predates it; QEMU has no Intel display model).
fn pipe_a_frame_counter() -> Option<u32> {
    let regs = PIPE_REGS.load(core::sync::atomic::Ordering::Relaxed);
    (regs != 0).then(|| unsafe { read_volatile((regs + 0x70040) as *const u32) })
}

/// Watch pipe A's frame counter for ~100 ms: (vblanks seen, measured rate
/// in millihertz). Runs once, from `boot_background` (the CPU counter is
/// calibrated by then).
fn frame_counter_rate(rd: &dyn Fn(u64) -> u32) -> (u32, u32) {
    let first = rd(0x70040);
    // start at a vblank edge so the measurement covers whole frames
    let t_limit = crate::arch::cpu::nanos() + 50_000_000;
    let mut start = first;
    while start == first && crate::arch::cpu::nanos() < t_limit {
        core::hint::spin_loop();
        start = rd(0x70040);
    }
    if start == first {
        return (0, 0);
    }
    let t0 = crate::arch::cpu::nanos();
    let deadline = t0 + 100_000_000;
    let (mut last, mut t_last) = (start, t0);
    while crate::arch::cpu::nanos() < deadline {
        let v = rd(0x70040);
        if v != last {
            last = v;
            t_last = crate::arch::cpu::nanos();
        }
        core::hint::spin_loop();
    }
    let frames = last.wrapping_sub(start);
    let span = t_last.saturating_sub(t0);
    if frames == 0 || span == 0 {
        return (frames, 0);
    }
    (frames, (frames as u64 * 1_000_000_000_000 / span) as u32)
}

/// Snap a measured refresh rate to the usual panel rates when it is close.
fn nearest_refresh(mhz: u32) -> u32 {
    const RATES: [u32; 10] = [48_000, 50_000, 59_940, 60_000, 75_000, 90_000, 120_000, 144_000, 165_000, 240_000];
    let best = RATES.iter().copied().min_by_key(|r| r.abs_diff(mhz)).unwrap_or(mhz);
    if best.abs_diff(mhz) * 50 <= best { best } else { mhz }
}

/// (generation, family, name) from the PCI device id.
fn identify(id: u16) -> (&'static str, &'static str, &'static str) {
    match id {
        0x5917 => ("9.5", "Kaby Lake-R GT2", "UHD Graphics 620"),
        0x5916 => ("9.5", "Kaby Lake GT2", "HD Graphics 620"),
        0x5912 => ("9.5", "Kaby Lake GT2", "HD Graphics 630"),
        0x591B => ("9.5", "Kaby Lake GT2", "HD Graphics 630"),
        0x3EA0 => ("9.5", "Whiskey Lake GT2", "UHD Graphics 620"),
        0x3E92 | 0x3E91 | 0x3E98 => ("9.5", "Coffee Lake GT2", "UHD Graphics 630"),
        0x9B41 | 0x9BC4 | 0x9BC5 | 0x9BC8 => ("9.5", "Comet Lake GT2", "UHD Graphics"),
        0x1916 => ("9", "Skylake GT2", "HD Graphics 520"),
        0x1912 => ("9", "Skylake GT2", "HD Graphics 530"),
        0x8A52 | 0x8A56 | 0x8A5A => ("11", "Ice Lake", "Iris Plus / UHD"),
        0x9A49 | 0x9A40 | 0x9A78 => ("12", "Tiger Lake", "Iris Xe / UHD"),
        0x4680 | 0x4692 | 0x46A6 | 0x46A8 => ("12", "Alder Lake", "UHD / Iris Xe"),
        _ => match id >> 8 {
            0x19 => ("9", "Skylake", "HD Graphics"),
            0x59 | 0x3E | 0x9B | 0x87 => ("9.5", "Kaby/Coffee Lake", "UHD Graphics"),
            0x8A => ("11", "Ice Lake", "Graphics"),
            0x9A | 0x46 | 0x4C | 0xA7 => ("12", "Xe", "Graphics"),
            _ => ("?", "unknown generation", "Intel graphics"),
        },
    }
}

fn probe(dev: &PciDevice) -> Vec<String> {
    let (gen, family, name) = identify(dev.device_id);
    let mut out = Vec::new();
    out.push(format!("{} -- 8086:{:04x}, {} (Gen{})", name, dev.device_id, family, gen));
    let gen9 = gen.starts_with('9');
    // GMCH control (PCI 0x50): stolen memory and GTT size; base of stolen memory (0x5C)
    let gmch = dev.read16(0x50) as u32;
    let gms = (gmch >> 8) & 0xFF;
    let stolen_mib = if gms <= 0x10 { gms * 32 } else if gms >= 0xF0 { (gms - 0xF0 + 1) * 4 } else { gms * 32 };
    let gtt_mib = match (gmch >> 6) & 3 {
        0 => 0,
        g => 1 << g,
    };
    let bsm = dev.read32(0x5C) & !0xFFFFF;
    out.push(format!("  stolen memory {} MiB at {:#x}, global GTT {} MiB", stolen_mib, bsm, gtt_mib));
    let (Some(mmio), Some(aperture)) = (dev.mem_bar(0), dev.mem_bar(2)) else {
        out.push(String::from("  no memory BARs"));
        return out;
    };
    out.push(format!("  registers + GTT at {:#x}, aperture at {:#x}", mmio, aperture));
    if !gen9 {
        out.push(String::from("  display registers not read: only Gen9 (Skylake to Comet Lake) is mapped out so far"));
        return out;
    }
    // registers: the first 2 MiB; the GGTT: the upper half of the 16 MiB BAR
    let Some(regs) = crate::memory::map_mmio(mmio, 2 << 20) else { return out };
    let Some(gtt) = crate::memory::map_mmio(mmio + (8 << 20), 8 << 20) else { return out };
    let rd = |o: u64| unsafe { read_volatile((regs + o) as *const u32) };
    // pipe A's hardware frame counter (PIPE_FRMCOUNT_G4X, +1 per vblank) is
    // the vsync source while the pipe runs. Its transcoder is transcoder A
    // (PIPEACONF 0x70008) for external outputs but transcoder EDP
    // (0x7F008) for a laptop panel -- the Latitude 7290's case, where only
    // checking 0x70008 left the virtual clock in place. Whichever it is, the
    // counter must be seen moving before it is trusted.
    let (conf_a, conf_edp) = (rd(0x70008), rd(0x7F008));
    let running = conf_a & (1 << 31) != 0 || conf_edp & (1 << 31) != 0;
    let (moved, hz_mhz) = if running { frame_counter_rate(&rd) } else { (0, 0) };
    if moved > 0 {
        PIPE_REGS.store(regs, core::sync::atomic::Ordering::Relaxed);
        let mhz = if (40_000..=250_000).contains(&hz_mhz) { nearest_refresh(hz_mhz) } else { 60_000 };
        crate::vsync::install(pipe_a_frame_counter, mhz, "Intel pipe A frame counter");
        out.push(format!("  vsync: pipe A frame counter, {} vblanks in 100 ms (~{}.{:03} Hz)", moved, hz_mhz / 1000, hz_mhz % 1000));
    } else {
        out.push(format!(
            "  vsync: pipe A frame counter not used (transcoder A conf {:#010x}, EDP conf {:#010x}, {})",
            conf_a,
            conf_edp,
            if running { "counter did not move" } else { "no transcoder running" }
        ));
    }
    // pipe A source size, plane 1A control/stride/surface (display engine, powered by the firmware)
    let pipesrc = rd(0x6001C);
    let (w, h) = ((pipesrc >> 16) + 1, (pipesrc & 0xFFFF) + 1);
    let plane_ctl = rd(0x70180);
    let stride = rd(0x70188) & 0x3FF;
    let surf = rd(0x7019C) & !0xFFF;
    out.push(format!(
        "  pipe A {}x{}, plane 1A {} (control {:#010x}), stride {} x 64 bytes, surface at GGTT {:#x}",
        w,
        h,
        if plane_ctl & (1 << 31) != 0 { "on" } else { "off" },
        plane_ctl,
        stride,
        surf
    ));
    // the plane's first page in the GGTT (64-bit entries, bit 0 = present)
    let pte_at = gtt + (surf as u64 >> 12) * 8;
    let pte = unsafe { read_volatile(pte_at as *const u32) as u64 | (read_volatile((pte_at + 4) as *const u32) as u64) << 32 };
    let page = pte & 0x7F_FFFF_F000;
    let fb_phys = crate::framebuffer::physical_hint();
    // the firmware's framebuffer is either the backing page itself or, as GOP
    // usually does, the aperture window at the plane's GGTT offset (the
    // aperture is the GGTT seen through BAR2)
    let verdict = match fb_phys {
        Some(p) if p & !0xFFF == page => "GGTT OK: = the boot framebuffer",
        Some(p) if p >= aperture && p - aperture == surf as u64 => "GGTT OK: = boot framebuffer via aperture",
        Some(_) => "GGTT ?: not the boot framebuffer",
        None => "",
    };
    out.push(format!(
        "  GGTT entry {:#018x}: page {:#x} {} {}",
        pte,
        page,
        if pte & 1 != 0 { "present" } else { "NOT present" },
        verdict
    ));
    if let Some(p) = fb_phys {
        out.push(format!("  boot framebuffer at {:#x} (aperture {:#x} + {:#x})", p, aperture, p.wrapping_sub(aperture)));
    }
    // linear (tiling bits 12:10 = 0) XRGB8888 (format 4 in bits 27:24): the blitter can draw on it
    if plane_ctl & (1 << 31) != 0 && plane_ctl >> 24 & 0xF == 4 && plane_ctl >> 10 & 7 == 0 && pte & 1 != 0 {
        super::intel_blt::configure(regs, gtt, surf, stride * 64, w, h);
        out.push(String::from("  blitter: ready for 'gpu blit' (step 2 self-test)"));
    }
    out
}

/// Look for an Intel display controller and record what it is.
pub fn init(devices: &[PciDevice]) {
    let Some(dev) = devices.iter().find(|d| d.vendor_id == 0x8086 && d.class == 0x03) else { return };
    let lines = probe(dev);
    for l in &lines {
        crate::println!("[gpu] {}", l.trim_start());
    }
    *INFO.lock() = lines;
    if crate::framebuffer::virtual_base().is_some() && super::intel_blt::status().len() > 0 {
        crate::println!("[gpu] {}", super::intel_blt::enable_present());
        // GPU step 3d: 3D (gfx3d) on the render engine, if its self-test passes
        crate::println!("{}", super::intel_render::install_gfx3d());
    } else {
        crate::println!("[gpu] drawing goes through the CPU");
    }
}

/// The lines `init` found, for the shell's `gpu`.
pub fn info() -> Vec<String> {
    let mut v = INFO.lock().clone();
    if v.is_empty() {
        alloc::vec![String::from("gpu: no Intel graphics found")]
    } else {
        v.extend(super::intel_blt::status());
        v
    }
}
