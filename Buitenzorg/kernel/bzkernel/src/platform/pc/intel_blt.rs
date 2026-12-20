//! Intel graphics, step 2 of GPU support: the blitter engine (BCS) of a
//! Gen9 GPU (Skylake .. Comet Lake), driven through a legacy ring buffer
//! (no execlists; Gen9 hardware still accepts that mode).
//!
//! Step 2a is a self-test only (shell `gpu blit`): nothing here runs at boot,
//! the engine is woken the first time the test runs. It reports every step,
//! because none of this can run under QEMU:
//! 1. forcewake (render, media, blitter domains) and the ring registers;
//! 2. an empty submission -- does the command streamer run at all?
//! 3. a timed fill, GPU against CPU;
//! 4. XY_COLOR_BLT squares into the firmware's framebuffer (GGTT offset of
//!    display plane 1A, linear XRGB8888), read back by the CPU;
//! 5. XY_SRC_COPY_BLT of a CPU-drawn pattern living in system memory pages
//!    mapped into the GGTT -- what presenting the desktop would need.
//! The squares stay on screen for 4 s, then the desktop is redrawn.
//!
//! Tear-free presents (untested on hardware): before a present's copies are
//! queued, the CPU reads pipe A's scan line (PIPEDSL 0x70000) and, if the
//! beam is inside the rows about to change, waits until it has passed them
//! (at most one frame). The copy runs top to bottom ~10x faster than the
//! beam, so once it starts ahead of or behind the beam it stays there: no
//! torn frame, and on average half a band's scan-out time of waiting
//! instead of a whole frame (as waiting for vblank would cost). Shell `gpu
//! tearfree on|off`, `gpu tear` (a moving bar, without then with the wait).
//!
//! Memory: our pages are mapped into the GGTT at `BASE` (256 MiB, beyond the
//! framebuffer and the CPU aperture); the CPU flushes its caches (`clflush`)
//! over everything the GPU reads and before reading what the GPU wrote.

use alloc::{format, string::String, vec::Vec};
use core::ptr::{read_volatile, write_volatile};
use spin::Mutex;

const BCS: u64 = 0x22000;
const RING_TAIL: u64 = 0x30;
const RING_HEAD: u64 = 0x34;
const RING_START: u64 = 0x38;
const RING_CTL: u64 = 0x3C;
const RING_IPEHR: u64 = 0x68;
const RING_INSTDONE: u64 = 0x6C;
const RING_ACTHD: u64 = 0x74;
const RING_MI_MODE: u64 = 0x9C;
const RING_GFX_MODE: u64 = 0x29C;
const GFX_FLSH_CNTL: u64 = 0x101008;
/// (forcewake request, ack, domain) on Gen9.
const FORCEWAKE: [(u64, u64, &str); 3] = [(0xA278, 0x0D84, "render"), (0xA270, 0x0D88, "media"), (0xA188, 0x130044, "blitter")];

/// Our part of the GGTT.
const BASE: u32 = 0x1000_0000;
const RING_GGTT: u32 = BASE;
const STATUS_GGTT: u32 = BASE + 0x1000;
const PATTERN_GGTT: u32 = BASE + 0x10000;
/// The present staging surface (screen-sized, screen stride).
const STAGING_GGTT: u32 = BASE + 0x10_0000;
/// Rectangles per submission (10 dwords each; the ring is 4 KiB).
const RECTS_PER_SUBMIT: usize = 64;
const RING_SIZE: u32 = 4096;
/// Pattern: 64 x 64 pixels, pitch 256 bytes = 16 rows per page.
const PAT: u32 = 64;

const MI_NOOP: u32 = 0;
const XY_COLOR_BLT: u32 = 2 << 29 | 0x50 << 22 | 3 << 20 | 5;
const XY_SRC_COPY_BLT: u32 = 2 << 29 | 0x53 << 22 | 3 << 20 | 8;
const BPP32: u32 = 3 << 24;

struct Blitter {
    regs: u64,
    gtt: u64,
    fb_ggtt: u32,
    pitch: u32,
    w: u32,
    h: u32,
    up: bool,
    ring: (u64, *mut u8),
    status: (u64, *mut u8),
    pattern: Vec<(u64, *mut u8)>,
    tail: u32,
    seqno: u32,
    /// Present staging surface (virtual address), once step 2b is on.
    staging: Option<usize>,
    presents: u64,
    rects: u64,
    present_us: u64,
    failure: Option<String>,
    /// scan-line sync: total lines per frame (0 = the counter does not move)
    vtotal: u32,
    tearfree: bool,
    sync_waits: u64,
    sync_us: u64,
    sync_max_us: u64,
    present_max_us: u64,
}

// MMIO and DMA pages owned by this driver; used under BLT's lock only.
unsafe impl Send for Blitter {}

static BLT: Mutex<Option<Blitter>> = Mutex::new(None);

/// Called by `intel_gpu` when a Gen9 GPU scans out a linear XRGB8888 plane.
pub fn configure(regs: u64, gtt: u64, fb_ggtt: u32, pitch: u32, w: u32, h: u32) {
    *BLT.lock() = Some(Blitter {
        regs,
        gtt,
        fb_ggtt,
        pitch,
        w,
        h,
        up: false,
        ring: (0, core::ptr::null_mut()),
        status: (0, core::ptr::null_mut()),
        pattern: Vec::new(),
        tail: 0,
        seqno: 0,
        staging: None,
        presents: 0,
        rects: 0,
        present_us: 0,
        failure: None,
        vtotal: 0,
        tearfree: false,
        sync_waits: 0,
        sync_us: 0,
        sync_max_us: 0,
        present_max_us: 0,
    });
}

/// (registers, GGTT, framebuffer GGTT offset, pitch, width, height) of the
/// configured Gen9 GPU, for the render engine (`intel_render`).
pub fn gt() -> Option<(u64, u64, u32, u32, u32, u32)> {
    BLT.lock().as_ref().map(|b| (b.regs, b.gtt, b.fb_ggtt, b.pitch, b.w, b.h))
}

/// XY_COLOR_BLT into any GGTT surface (32 bpp, linear), waiting for it:
/// the render engine's diagnostics use the blitter as a known-good writer.
pub fn fill_rect(ggtt: u32, pitch: u32, x: u32, y: u32, w: u32, h: u32, color: u32) -> Result<u64, String> {
    let mut guard = BLT.lock();
    let b = guard.as_mut().ok_or("no blitter")?;
    if !b.up {
        let mut lines = Vec::new();
        if !b.bring_up(&mut lines) {
            return Err(String::from("blitter did not come up"));
        }
    }
    let cmd = [XY_COLOR_BLT, BPP32 | 0xF0 << 16 | pitch, y << 16 | x, (y + h) << 16 | (x + w), ggtt, 0, color];
    b.submit(&cmd)
}

/// `framebuffer::Accel::flush`: make CPU writes visible to the GPU.
fn flush_cpu(va: usize, len: usize) {
    let mut p = va & !63;
    let end = va + len;
    while p < end {
        unsafe { core::arch::asm!("clflush [{}]", in(reg) p, options(nostack, preserves_flags)) };
        p += 64;
    }
}

/// `framebuffer::Accel::blit`: copy rectangles staging -> screen and wait.
/// Lines above a rectangle the beam must not be in when its copy starts
/// (~0.35 ms at 768 lines, 60 Hz).
const BEAM_MARGIN: u32 = 16;

/// Runs inside a present (console lock held, interrupts off): no printing.
fn present_blit(rects: &[(u32, u32, u32, u32)]) -> bool {
    unsafe { core::arch::asm!("mfence", options(nostack, preserves_flags)) };
    let mut guard = BLT.lock();
    let Some(b) = guard.as_mut() else { return false };
    let t0 = now();
    // tear-free: wait while the beam is inside (or just above) a rectangle,
    // then copy the rectangles in the order the beam will reach them -- the
    // ones below it first, the ones it has passed last
    let mut sorted = [(0u32, 0u32, 0u32, 0u32); 64];
    let mut rects = rects;
    if b.tearfree && !rects.is_empty() {
        let s = b.wait_beam(rects);
        if rects.len() <= sorted.len() && b.vtotal > 0 {
            let vt = b.vtotal;
            let n = rects.len();
            sorted[..n].copy_from_slice(rects);
            sorted[..n].sort_unstable_by_key(|r| (r.1 % vt + vt - s % vt) % vt);
            rects = &sorted[..n];
        }
    }
    for chunk in rects.chunks(RECTS_PER_SUBMIT) {
        let mut cmds = [0u32; RECTS_PER_SUBMIT * 10];
        for (i, &(x, y, w, h)) in chunk.iter().enumerate() {
            let x1 = (x + w).min(b.w);
            let y1 = (y + h).min(b.h);
            cmds[i * 10..i * 10 + 10].copy_from_slice(&[
                XY_SRC_COPY_BLT,
                BPP32 | 0xCC << 16 | b.pitch,
                y << 16 | x,
                y1 << 16 | x1,
                b.fb_ggtt,
                0,
                y << 16 | x,
                b.pitch,
                STAGING_GGTT,
                0,
            ]);
        }
        if let Err(e) = b.submit(&cmds[..chunk.len() * 10]) {
            b.failure = Some(e);
            b.staging = None;
            return false;
        }
    }
    b.presents += 1;
    b.rects += rects.len() as u64;
    let us = us_since(t0);
    b.present_us += us;
    b.present_max_us = b.present_max_us.max(us);
    true
}

/// Step 2b: present the desktop through the blitter. Brings the engine up,
/// maps a screen-sized staging surface into the GGTT and installs it as the
/// framebuffer's copy engine. Returns a line for the log.
pub fn enable_present() -> String {
    let mut lines = Vec::new();
    let accel = {
        let mut guard = BLT.lock();
        let Some(b) = guard.as_mut() else { return String::from("no Gen9 blitter") };
        if !b.up && !b.bring_up(&mut lines) {
            return format!("blitter did not come up ({})", lines.join(";"));
        }
        if b.staging.is_none() {
            let bytes = b.pitch as usize * b.h as usize;
            let pages = bytes.div_ceil(4096);
            let Some((phys, va)) = crate::memory::alloc_dma_contiguous(pages) else {
                return format!("no {} contiguous pages for the staging surface", pages);
            };
            for i in 0..pages as u32 {
                b.map(STAGING_GGTT + i * 4096, phys + i as u64 * 4096);
            }
            b.flush_ggtt();
            flush_cpu(va as usize, pages * 4096);
            b.staging = Some(va as usize);
        }
        b.failure = None;
        if b.vtotal == 0 {
            b.probe_beam();
        }
        crate::framebuffer::Accel {
            staging: b.staging.unwrap(),
            stride: b.pitch as usize / 4,
            flush: flush_cpu,
            blit: present_blit,
        }
    };
    crate::framebuffer::set_accel(Some(accel));
    crate::wm::screen_overwritten();
    String::from("the desktop is presented through the blitter (GPU step 2b)")
}

static SOFT: Mutex<Option<(usize, usize, usize)>> = Mutex::new(None); // staging, screen, stride (pixels)
static SOFT_RECTS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

fn soft_blit(rects: &[(u32, u32, u32, u32)]) -> bool {
    let Some((st, fb, stride)) = *SOFT.lock() else { return false };
    for &(x, y, w, h) in rects {
        for yy in y..y + h {
            let o = yy as usize * stride + x as usize;
            unsafe { core::ptr::copy_nonoverlapping((st as *const u32).add(o), (fb as *mut u32).add(o), w as usize) };
        }
    }
    SOFT_RECTS.fetch_add(rects.len() as u64, core::sync::atomic::Ordering::Relaxed);
    true
}

/// Shell `gpu soft`: the step-2b present path with a CPU stand-in for the
/// blitter (staging surface -> screen by memcpy), so the framebuffer side
/// can be checked under QEMU, where there is no Intel GPU.
pub fn soft_present() -> String {
    let Some(fb) = crate::framebuffer::virtual_base() else { return String::from("no framebuffer") };
    let Some((stride, height, bpp)) = crate::framebuffer::geometry() else { return String::from("no framebuffer") };
    if bpp != 4 {
        return format!("needs a 32-bit framebuffer ({} bytes per pixel)", bpp);
    }
    let staging = alloc::vec![0u32; stride * height].leak().as_mut_ptr() as usize;
    *SOFT.lock() = Some((staging, fb as usize, stride));
    crate::framebuffer::set_accel(Some(crate::framebuffer::Accel { staging, stride, flush: |_, _| {}, blit: soft_blit }));
    crate::wm::screen_overwritten();
    String::from("present path with a CPU stand-in for the blitter ('gpu cpu' to stop)")
}

/// Rectangles the CPU stand-in copied (`gpu soft`).
pub fn soft_rects() -> u64 {
    SOFT_RECTS.load(core::sync::atomic::Ordering::Relaxed)
}

/// Shell `gpu cpu`: present by CPU stores again.
pub fn disable_present() {
    crate::framebuffer::set_accel(None);
    crate::wm::screen_overwritten();
}

/// Lines for the shell's `gpu`.
pub fn status() -> Vec<String> {
    let active = crate::framebuffer::accel_active();
    let guard = BLT.lock();
    let Some(b) = guard.as_ref() else { return Vec::new() };
    let mut out = Vec::new();
    out.push(format!(
        "  present: {}{}",
        if active { "through the blitter" } else { "by CPU" },
        if b.presents > 0 {
            format!(
                ", {} frames, {} rectangles, {} us per frame on the GPU",
                b.presents,
                b.rects,
                b.present_us / b.presents.max(1)
            )
        } else {
            String::new()
        }
    ));
    out.push(if b.vtotal == 0 {
        String::from("  tear-free: off (pipe A scan line not moving)")
    } else {
        format!(
            "  tear-free: {} ({} lines per frame), {} waits, {} us average, {} us longest; longest present {} us",
            if b.tearfree { "on" } else { "off" },
            b.vtotal,
            b.sync_waits,
            b.sync_us / b.sync_waits.max(1),
            b.sync_max_us,
            b.present_max_us
        )
    });
    if let Some(f) = &b.failure {
        out.push(format!("  blitter failed: {}", f));
    }
    out
}

/// Shell `gpu tearfree on|off`.
pub fn set_tearfree(on: bool) -> String {
    let mut guard = BLT.lock();
    let Some(b) = guard.as_mut() else { return String::from("no Gen9 blitter") };
    if b.vtotal == 0 {
        b.probe_beam();
    }
    if b.vtotal == 0 {
        return String::from("tear-free needs pipe A's scan line, which does not move");
    }
    b.tearfree = on;
    format!("tear-free presents {}", if on { "on" } else { "off" })
}

/// Shell `gpu tear`: a white bar moving across the screen, presented through
/// the blitter once per vblank -- 3 s without the scan-line wait, 3 s with
/// it. A torn frame shows the bar broken into two offset pieces.
pub fn tear_test() -> Vec<String> {
    let (staging, w, h, stride, regs, had) = {
        let guard = BLT.lock();
        let Some(b) = guard.as_ref() else { return alloc::vec![String::from("gpu tear: no Gen9 blitter")] };
        let Some(st) = b.staging else { return alloc::vec![String::from("gpu tear: the blitter is not presenting ('gpu on' first)")] };
        if b.vtotal == 0 {
            return alloc::vec![String::from("gpu tear: pipe A's scan line does not move")];
        }
        (st, b.w, b.h, b.pitch / 4, b.regs, b.tearfree)
    };
    crate::screensaver::set_showing(true); // keeps the compositor off the screen
    let frame = || unsafe { read_volatile((regs + 0x70040) as *const u32) };
    let mut out = Vec::new();
    for (phase, sync) in [(0, false), (1, true)] {
        if let Some(b) = BLT.lock().as_mut() {
            b.tearfree = sync;
            b.sync_waits = 0;
            b.sync_us = 0;
            b.sync_max_us = 0;
        }
        let t0 = now();
        let mut frames = 0u32;
        let mut missed = 0u32;
        let mut last = frame();
        while us_since(t0) < 3_000_000 {
            let bar = (frames * 24) % w;
            let px = staging as *mut u32;
            for y in 0..h as usize {
                let row = unsafe { px.add(y * stride as usize) };
                let bg = if phase == 0 { 0x0020_1018 } else { 0x0010_2018 };
                for x in 0..w as usize {
                    let on = x as u32 >= bar && (x as u32) < bar + 48;
                    unsafe { write_volatile(row.add(x), if on { 0x00F0_FFE0 } else { bg }) };
                }
            }
            flush_cpu(staging, stride as usize * 4 * h as usize);
            if !present_blit(&[(0, 0, w, h)]) {
                out.push(String::from("gpu tear: the blitter failed"));
                break;
            }
            frames += 1;
            // once per vblank
            let f = frame();
            if f.wrapping_sub(last) > 1 {
                missed += f.wrapping_sub(last) - 1;
            }
            // phase 1 paces itself by the frame counter; in phase 2 the next
            // present's beam wait does it (waiting for the counter too made
            // every frame miss a vblank: 30 fps)
            if !sync {
                let t1 = now();
                while frame() == f && us_since(t1) < 40_000 {}
            }
            last = frame();
        }
        let secs_ms = us_since(t0) / 1000;
        let guard = BLT.lock();
        let (waits, avg, max) = guard.as_ref().map_or((0, 0, 0), |b| (b.sync_waits, b.sync_us / b.sync_waits.max(1), b.sync_max_us));
        out.push(format!(
            "gpu tear {}: {} frames in {} ms ({} fps), {} vblank(s) skipped, scan-line waits {} (avg {} us, max {} us)",
            if sync { "with scan-line wait" } else { "without wait" },
            frames,
            secs_ms,
            frames as u64 * 1000 / secs_ms.max(1),
            missed,
            waits,
            avg,
            max
        ));
    }
    if let Some(b) = BLT.lock().as_mut() {
        b.tearfree = had;
    }
    crate::screensaver::set_showing(false);
    crate::framebuffer::forget_screen();
    crate::wm::screen_overwritten();
    crate::wm::present_now();
    out.push(String::from("gpu tear: phase 1 may show the bar broken; phase 2 should not"));
    out
}

fn clflush(va: *const u8, len: usize) {
    let mut p = va as usize & !63;
    let end = va as usize + len;
    while p < end {
        unsafe { core::arch::asm!("clflush [{}]", in(reg) p, options(nostack, preserves_flags)) };
        p += 64;
    }
    unsafe { core::arch::asm!("mfence", options(nostack, preserves_flags)) };
}

fn now() -> u64 {
    crate::arch::cpu::timestamp()
}

fn us_since(t0: u64) -> u64 {
    now().wrapping_sub(t0) * 1_000_000 / crate::arch::cpu::counter_hz().max(1)
}

impl Blitter {
    fn rd(&self, o: u64) -> u32 {
        unsafe { read_volatile((self.regs + o) as *const u32) }
    }
    fn wr(&self, o: u64, v: u32) {
        unsafe { write_volatile((self.regs + o) as *mut u32, v) }
    }

    fn scanline(&self) -> u32 {
        self.rd(0x70000) & 0x1FFF
    }

    /// Does pipe A's scan line move? Records the frame's total lines and
    /// turns tear-free presents on.
    fn probe_beam(&mut self) {
        // the panel's transcoder is EDP on a laptop, else transcoder A
        let vt_reg = if self.rd(0x7F008) & (1 << 31) != 0 { 0x6F00C } else { 0x6000C };
        let vtotal = ((self.rd(vt_reg) >> 16) & 0x1FFF) + 1;
        let first = self.scanline();
        let t0 = now();
        let mut moved = false;
        while us_since(t0) < 2_000 {
            if self.scanline() != first {
                moved = true;
                break;
            }
        }
        if moved && vtotal > self.h {
            self.vtotal = vtotal;
            self.tearfree = true;
        }
    }

    /// Wait while the beam is inside rows `y0..y1` (with a few lines of
    /// lead for the submission), at most ~one frame.
    /// Wait until the scan line is in no rectangle and not within
    /// `BEAM_MARGIN` lines above one (the copy must start before the beam
    /// gets there); returns the scan line then.
    fn wait_beam(&mut self, rects: &[(u32, u32, u32, u32)]) -> u32 {
        let vt = self.vtotal.max(1);
        let t0 = now();
        let mut waited = false;
        let mut s;
        loop {
            s = self.scanline();
            let hit = rects.iter().any(|r| {
                let (y0, y1) = (r.1, (r.1 + r.3).min(self.h));
                (s >= y0 && s < y1) || (y0 % vt + vt - s % vt) % vt < BEAM_MARGIN
            });
            if !hit || us_since(t0) > 20_000 {
                break;
            }
            waited = true;
            core::hint::spin_loop();
        }
        if waited {
            let us = us_since(t0);
            self.sync_waits += 1;
            self.sync_us += us;
            self.sync_max_us = self.sync_max_us.max(us);
        }
        s
    }

    fn map(&self, ggtt: u32, phys: u64) {
        unsafe { write_volatile((self.gtt + (ggtt as u64 >> 12) * 8) as *mut u64, phys | 1) };
    }
    fn flush_ggtt(&self) {
        self.wr(GFX_FLSH_CNTL, 1);
        let _ = self.rd(GFX_FLSH_CNTL);
    }

    /// Wake the GT, map our pages, start the ring. Lines describe each step.
    fn bring_up(&mut self, out: &mut Vec<String>) -> bool {
        let mut acks = String::new();
        for (req, ack, name) in FORCEWAKE {
            self.wr(req, 0x0001_0001);
            let t0 = now();
            while self.rd(ack) & 1 == 0 && us_since(t0) < 50_000 {}
            acks += &format!(" {} {}", name, if self.rd(ack) & 1 != 0 { "ok" } else { "NO ACK" });
        }
        out.push(format!("  forcewake:{}", acks));

        let page = || crate::memory::alloc_dma_frame();
        let (Some(ring), Some(status)) = (page(), page()) else {
            out.push(String::from("  out of memory"));
            return false;
        };
        unsafe {
            core::ptr::write_bytes(ring.1, 0, 4096);
            core::ptr::write_bytes(status.1, 0, 4096);
        }
        clflush(ring.1, 4096);
        clflush(status.1, 4096);
        let old = unsafe { read_volatile((self.gtt + (BASE as u64 >> 12) * 8) as *const u64) };
        self.map(RING_GGTT, ring.0);
        self.map(STATUS_GGTT, status.0);
        for i in 0..4 {
            let Some(p) = page() else { return false };
            self.map(PATTERN_GGTT + i * 4096, p.0);
            self.pattern.push(p);
        }
        self.flush_ggtt();
        self.ring = ring;
        self.status = status;
        out.push(format!("  GGTT {:#x}: entry was {:#x}, now our pages (ring {:#x})", BASE, old, ring.0));

        let e = |r: u64| BCS + r;
        self.wr(e(RING_CTL), 0);
        self.wr(e(RING_HEAD), 0);
        self.wr(e(RING_TAIL), 0);
        self.wr(e(RING_GFX_MODE), (1 << 15) << 16); // execlists off (masked write)
        self.wr(e(RING_MI_MODE), (1 << 8) << 16); // STOP_RING off (masked write)
        self.wr(e(RING_START), RING_GGTT);
        self.wr(e(RING_CTL), (RING_SIZE - 4096) | 1);
        let t0 = now();
        while self.rd(e(RING_CTL)) & 1 == 0 && us_since(t0) < 10_000 {}
        out.push(format!(
            "  BCS ring: CTL {:#x} START {:#x} HEAD {:#x} TAIL {:#x} GFX_MODE {:#x} MI_MODE {:#x}",
            self.rd(e(RING_CTL)),
            self.rd(e(RING_START)),
            self.rd(e(RING_HEAD)),
            self.rd(e(RING_TAIL)),
            self.rd(e(RING_GFX_MODE)),
            self.rd(e(RING_MI_MODE))
        ));
        self.tail = 0;
        self.up = self.rd(e(RING_START)) == RING_GGTT && self.rd(e(RING_CTL)) & 1 != 0;
        self.up
    }

    fn emit(&mut self, dw: u32) {
        unsafe { write_volatile(self.ring.1.add(self.tail as usize) as *mut u32, dw) };
        self.tail = (self.tail + 4) % RING_SIZE;
    }

    /// Queue `cmds` + a flush that writes the next seqno, and wait for it.
    /// Ok(microseconds) or Err(register dump).
    fn submit(&mut self, cmds: &[u32]) -> Result<u64, String> {
        let need = (cmds.len() as u32 + 6) * 4;
        if self.tail + need > RING_SIZE {
            let start = self.tail;
            while self.tail != 0 {
                self.emit(MI_NOOP);
            }
            clflush(unsafe { self.ring.1.add(start as usize) }, (RING_SIZE - start) as usize);
        }
        let start = self.tail;
        for &c in cmds {
            self.emit(c);
        }
        self.seqno = self.seqno.wrapping_add(1);
        // MI_FLUSH_DW with a post-sync dword write into the status page
        self.emit(0x26 << 23 | 1 << 14 | 2);
        self.emit(STATUS_GGTT | 1 << 2);
        self.emit(0);
        self.emit(self.seqno);
        if self.tail % 8 != 0 {
            self.emit(MI_NOOP);
        }
        let end = if self.tail == 0 { RING_SIZE } else { self.tail };
        clflush(unsafe { self.ring.1.add(start as usize) }, (end - start) as usize);
        let t0 = now();
        self.wr(BCS + RING_TAIL, self.tail);
        loop {
            clflush(self.status.1, 64);
            if unsafe { read_volatile(self.status.1 as *const u32) } == self.seqno {
                return Ok(us_since(t0));
            }
            if us_since(t0) > 200_000 {
                return Err(format!(
                    "GPU did not finish: HEAD {:#x} TAIL {:#x} ACTHD {:#x} CTL {:#x} IPEHR {:#x} INSTDONE {:#x}",
                    self.rd(BCS + RING_HEAD),
                    self.rd(BCS + RING_TAIL),
                    self.rd(BCS + RING_ACTHD),
                    self.rd(BCS + RING_CTL),
                    self.rd(BCS + RING_IPEHR),
                    self.rd(BCS + RING_INSTDONE)
                ));
            }
        }
    }

    fn color_blt(&self, x: u32, y: u32, w: u32, h: u32, color: u32) -> [u32; 7] {
        [XY_COLOR_BLT, BPP32 | 0xF0 << 16 | self.pitch, y << 16 | x, (y + h) << 16 | (x + w), self.fb_ggtt, 0, color]
    }

    fn copy_blt(&self, x: u32, y: u32) -> [u32; 10] {
        [
            XY_SRC_COPY_BLT,
            BPP32 | 0xCC << 16 | self.pitch,
            y << 16 | x,
            (y + PAT) << 16 | (x + PAT),
            self.fb_ggtt,
            0,
            0,
            PAT * 4,
            PATTERN_GGTT,
            0,
        ]
    }
}

/// Shell `gpu blit`.
pub fn self_test() -> Vec<String> {
    // the framebuffer address first: a present takes the console lock, then
    // BLT, so BLT must never be held while taking the console lock
    let Some(fb) = crate::framebuffer::virtual_base() else { return Vec::new() };
    let mut guard = BLT.lock();
    let Some(b) = guard.as_mut() else {
        return alloc::vec![String::from("gpu blit: needs a Gen9 Intel GPU showing a linear 32-bit plane (see 'gpu')")];
    };
    let mut out = alloc::vec![format!("blitter self-test: framebuffer at GGTT {:#x}, {}x{}, pitch {}", b.fb_ggtt, b.w, b.h, b.pitch)];
    if !b.up && !b.bring_up(&mut out) {
        out.push(String::from("  blitter did not come up; nothing drawn"));
        return out;
    }
    let pitch = b.pitch;
    let px = |x: u32, y: u32| unsafe { read_volatile((fb + (y * pitch + x * 4) as u64) as *const u32) } & 0xFF_FFFF;

    // 1. does the command streamer run?
    match b.submit(&[MI_NOOP, MI_NOOP]) {
        Ok(us) => out.push(format!("  1 empty submission: done in {} us (command streamer runs)", us)),
        Err(e) => {
            out.push(format!("  1 empty submission: {}", e));
            return out;
        }
    }

    // 2. timed fill, GPU vs CPU, same area (the squares come after it)
    let (tw, th) = (b.w.min(1024), b.h.min(512));
    let fill = b.color_blt(0, 0, tw, th, 0xFF20_4030);
    match b.submit(&fill) {
        Ok(us) => {
            let gpu_ok = px(tw / 2, th / 2) == 0x20_4030;
            let t0 = now();
            for y in 0..th {
                for x in 0..tw {
                    unsafe { write_volatile((fb + (y * pitch + x * 4) as u64) as *mut u32, 0x0030_2040) };
                }
            }
            let cpu = us_since(t0).max(1);
            out.push(format!(
                "  2 fill {}x{}: GPU {} us (read back {}), CPU {} us",
                tw,
                th,
                us,
                if gpu_ok { "ok" } else { "WRONG" },
                cpu
            ));
        }
        Err(e) => {
            out.push(format!("  2 fill: {}", e));
            return out;
        }
    }

    // 3. four colored squares, top right, read back
    let colors = [0x00E0_4040u32, 0x0040_C060, 0x0040_70E0, 0x00F0_C030];
    let x0 = b.w.saturating_sub(4 * 90 + 20);
    let mut cmds = Vec::new();
    for (i, c) in colors.iter().enumerate() {
        cmds.extend_from_slice(&b.color_blt(x0 + i as u32 * 90, 40, 80, 80, 0xFF00_0000 | c));
    }
    match b.submit(&cmds) {
        Ok(us) => {
            let ok = colors.iter().enumerate().filter(|(i, c)| px(x0 + *i as u32 * 90 + 40, 80) == **c).count();
            out.push(format!("  3 color blit, 4 squares: {} us, read back {}/4 correct", us, ok));
        }
        Err(e) => {
            out.push(format!("  3 color blit: {}", e));
            return out;
        }
    }

    // 4. a CPU-drawn gradient in system memory, copied four times
    for y in 0..PAT {
        let (_, va) = b.pattern[(y / 16) as usize];
        for x in 0..PAT {
            let v = (x * 4) << 16 | (y * 4) << 8 | 0x80;
            unsafe { write_volatile(va.add(((y % 16) * PAT * 4 + x * 4) as usize) as *mut u32, v) };
        }
    }
    for &(_, va) in &b.pattern {
        clflush(va, 4096);
    }
    let mut cmds = Vec::new();
    for i in 0..4 {
        cmds.extend_from_slice(&b.copy_blt(x0 + i * 90 + 8, 140));
    }
    match b.submit(&cmds) {
        Ok(us) => {
            let want = |x: u32, y: u32| (x * 4) << 16 | (y * 4) << 8 | 0x80;
            let probes = [(0u32, 0u32), (63, 0), (0, 63), (40, 20)];
            let ok = probes.iter().filter(|(x, y)| px(x0 + 8 + x, 140 + y) == want(*x, *y)).count();
            out.push(format!("  4 copy from system memory, 4 x 64x64: {} us, read back {}/4 correct", us, ok));
        }
        Err(e) => out.push(format!("  4 copy: {}", e)),
    }
    out.push(String::from("  (squares + gradients were on screen for 4 s, top right)"));
    drop(guard);
    let t0 = now();
    while us_since(t0) < 4_000_000 {
        core::hint::spin_loop();
    }
    crate::framebuffer::forget_screen();
    crate::wm::screen_overwritten();
    crate::wm::present_now();
    out
}
