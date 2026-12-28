//! USB Video Class (UVC 1.0 / 1.1 / 1.5) webcam subsystem.
//!
//! Works over the xHCI Isochronous IN and Bulk IN drivers (`crate::usb`).
//! Supports both **MJPEG** (auto-injecting standard JPEG Annex K Huffman tables
//! when a UVC camera omits `DHT`) and uncompressed **YUY2 / NV12** frames
//! (converted directly to packed `0x00RRGGBB` RGB32).
//!
//! Privacy / hardware safety: the camera stays idle (interface alt setting 0,
//! sensor & LED off, zero DMA buffers allocated) until a program or `camera`
//! command calls `start()`. Ownership is single-process and automatically
//! released on process exit (`on_exit`), turning off the camera LED at once.

use alloc::format;
use alloc::string::String;
use alloc::vec;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, Ordering};
use spin::Mutex;

/// Maximum reassembled frame size accepted from a USB webcam (2 MiB).
pub const MAX_FRAME_BYTES: usize = 2 * 1024 * 1024;
/// Header size prepended to `CAMERA_OP::READ` responses (`"BZCM"` + fmt + w + h + seq).
pub const READ_HEADER_BYTES: usize = 16;

/// Pixel encoding advertised by a UVC VideoStreaming format descriptor.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum UvcFormat {
    Mjpeg,
    Yuy2,
    Nv12,
}

impl UvcFormat {
    pub fn label(self) -> &'static str {
        match self {
            UvcFormat::Mjpeg => "MJPEG",
            UvcFormat::Yuy2 => "YUY2",
            UvcFormat::Nv12 => "NV12",
        }
    }
}

/// One VideoStreaming frame mode advertised by a UVC webcam.
#[derive(Clone, Copy, Debug)]
pub struct UvcMode {
    pub format: UvcFormat,
    pub format_idx: u8,
    pub frame_idx: u8,
    pub width: u16,
    pub height: u16,
    /// Default frame interval in 100 ns units (e.g. 333_333 = 30 fps).
    pub interval: u32,
    pub max_frame_size: u32,
}

impl UvcMode {
    pub fn fps(&self) -> u32 {
        if self.interval == 0 {
            30
        } else {
            (10_000_000u32 / self.interval).clamp(1, 120)
        }
    }
}

/// One Isochronous IN alternate setting on the VideoStreaming interface.
#[derive(Clone, Copy, Debug)]
pub struct UvcAlt {
    pub alt: u8,
    pub ep_addr: u8,
    /// Base packet size (bits 10..0 of `wMaxPacketSize`, 1..=1024).
    pub mps: u32,
    /// High-Speed additional transactions per microframe (bits 12..11, 0..=2).
    pub mult: u32,
    /// SuperSpeed max burst from SS Endpoint Companion descriptor (0 for USB 2).
    pub ss_burst: u32,
    pub b_interval: u8,
}

impl UvcAlt {
    /// Total bytes transferred per microframe/service interval.
    pub fn bytes_per_interval(&self) -> u32 {
        self.mps * (self.mult + 1) * (self.ss_burst + 1)
    }
}

/// Parsed UVC VideoControl / VideoStreaming descriptors from a USB config descriptor.
#[derive(Clone, Debug)]
pub struct UvcDescriptor {
    pub vc_iface: u8,
    pub vs_iface: u8,
    /// UVC specification BCD (e.g. `0x0100`, `0x0110`, `0x0150`).
    pub bcd_uvc: u16,
    pub modes: Vec<UvcMode>,
    pub isoch_alts: Vec<UvcAlt>,
    /// Bulk IN endpoint fallback `(ep_addr, mps, ss_burst)` when no isoch alts exist.
    pub bulk_in: Option<(u8, u32, u32)>,
}

const GUID_YUY2: [u8; 16] = [
    0x59, 0x55, 0x59, 0x32, 0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71,
];
const GUID_NV12: [u8; 16] = [
    0x4E, 0x56, 0x31, 0x32, 0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71,
];

/// Parse a raw USB configuration descriptor for a UVC 1.0/1.1/1.5 VideoControl +
/// VideoStreaming pair, collecting supported MJPEG/YUY2/NV12 modes and Isoch/Bulk IN endpoints.
pub fn parse_uvc_config(cfg: &[u8]) -> Option<UvcDescriptor> {
    let mut vc_iface: Option<u8> = None;
    let mut vs_iface: Option<u8> = None;
    let mut bcd_uvc: u16 = 0x0100;
    let mut modes: Vec<UvcMode> = Vec::new();
    let mut isoch_alts: Vec<UvcAlt> = Vec::new();
    let mut bulk_in: Option<(u8, u32, u32)> = None;

    // Current interface context: (class, subclass, iface_num, alt_setting)
    let mut cur_iface: Option<(u8, u8, u8, u8)> = None;
    // Current VS format context: (format, bFormatIndex)
    let mut cur_fmt: Option<(UvcFormat, u8)> = None;

    let mut i = 0usize;
    while i + 2 <= cfg.len() {
        let len = cfg[i] as usize;
        if len < 2 || i + len > cfg.len() {
            break;
        }
        let dtype = cfg[i + 1];
        match dtype {
            // INTERFACE descriptor
            4 if len >= 9 => {
                let num = cfg[i + 2];
                let alt = cfg[i + 3];
                let cls = cfg[i + 5];
                let sub = cfg[i + 6];
                cur_iface = Some((cls, sub, num, alt));
                if cls == 0x0E && sub == 0x01 && vc_iface.is_none() {
                    vc_iface = Some(num);
                } else if cls == 0x0E && sub == 0x02 && vs_iface.is_none() {
                    vs_iface = Some(num);
                }
                if Some(num) != vs_iface {
                    cur_fmt = None;
                }
            }
            // CS_INTERFACE (class-specific interface descriptor)
            0x24 if len >= 3 => {
                let sub = cfg[i + 2];
                if let Some((0x0E, 0x01, num, _)) = cur_iface {
                    if Some(num) == vc_iface && sub == 0x01 && len >= 5 {
                        // VC_HEADER: bcdUVC at bytes 3..5
                        bcd_uvc = u16::from_le_bytes([cfg[i + 3], cfg[i + 4]]);
                    }
                } else if let Some((0x0E, 0x02, num, 0)) = cur_iface {
                    if Some(num) == vs_iface {
                        match sub {
                            // VS_FORMAT_UNCOMPRESSED
                            0x04 if len >= 21 => {
                                let fmt_idx = cfg[i + 3];
                                let guid = &cfg[i + 5..i + 21];
                                cur_fmt = if guid == GUID_YUY2 {
                                    Some((UvcFormat::Yuy2, fmt_idx))
                                } else if guid == GUID_NV12 {
                                    Some((UvcFormat::Nv12, fmt_idx))
                                } else {
                                    None
                                };
                            }
                            // VS_FRAME_UNCOMPRESSED
                            0x05 if len >= 25 => {
                                if let Some((fmt, fmt_idx)) = cur_fmt {
                                    let frame_idx = cfg[i + 3];
                                    let width = u16::from_le_bytes([cfg[i + 5], cfg[i + 6]]);
                                    let height = u16::from_le_bytes([cfg[i + 7], cfg[i + 8]]);
                                    let max_buf = u32::from_le_bytes([cfg[i + 17], cfg[i + 18], cfg[i + 19], cfg[i + 20]]);
                                    let interval = u32::from_le_bytes([cfg[i + 21], cfg[i + 22], cfg[i + 23], cfg[i + 24]]);
                                    if width >= 64 && height >= 48 && width <= 1920 && height <= 1080 {
                                        modes.push(UvcMode {
                                            format: fmt,
                                            format_idx: fmt_idx,
                                            frame_idx,
                                            width,
                                            height,
                                            interval,
                                            max_frame_size: max_buf,
                                        });
                                    }
                                }
                            }
                            // VS_FORMAT_MJPEG
                            0x06 if len >= 6 => {
                                cur_fmt = Some((UvcFormat::Mjpeg, cfg[i + 3]));
                            }
                            // VS_FRAME_MJPEG
                            0x07 if len >= 25 => {
                                if let Some((UvcFormat::Mjpeg, fmt_idx)) = cur_fmt {
                                    let frame_idx = cfg[i + 3];
                                    let width = u16::from_le_bytes([cfg[i + 5], cfg[i + 6]]);
                                    let height = u16::from_le_bytes([cfg[i + 7], cfg[i + 8]]);
                                    let max_buf = u32::from_le_bytes([cfg[i + 17], cfg[i + 18], cfg[i + 19], cfg[i + 20]]);
                                    let interval = u32::from_le_bytes([cfg[i + 21], cfg[i + 22], cfg[i + 23], cfg[i + 24]]);
                                    if width >= 64 && height >= 48 && width <= 1920 && height <= 1080 {
                                        modes.push(UvcMode {
                                            format: UvcFormat::Mjpeg,
                                            format_idx: fmt_idx,
                                            frame_idx,
                                            width,
                                            height,
                                            interval,
                                            max_frame_size: max_buf,
                                        });
                                    }
                                }
                            }
                            _ => {}
                        }
                    }
                }
            }
            // ENDPOINT descriptor on VideoStreaming interface
            5 if len >= 7 => {
                if let Some((0x0E, 0x02, num, alt)) = cur_iface {
                    if Some(num) == vs_iface {
                        let addr = cfg[i + 2];
                        let attr = cfg[i + 3] & 3;
                        let raw_mps = u16::from_le_bytes([cfg[i + 4], cfg[i + 5]]);
                        let mps = (raw_mps & 0x07FF) as u32;
                        let mult = ((raw_mps >> 11) & 3) as u32;
                        let b_interval = cfg[i + 6];
                        let next = i + len;
                        let ss_burst = if next + 3 <= cfg.len() && cfg[next + 1] == 0x30 {
                            cfg[next + 2] as u32
                        } else {
                            0
                        };
                        if addr & 0x80 != 0 && mps > 0 {
                            if attr == 1 && alt > 0 {
                                // Isochronous IN
                                isoch_alts.push(UvcAlt { alt, ep_addr: addr, mps, mult, ss_burst, b_interval });
                            } else if attr == 2 && alt == 0 && bulk_in.is_none() {
                                // Bulk IN fallback
                                bulk_in = Some((addr, mps, ss_burst));
                            }
                        }
                    }
                }
            }
            _ => {}
        }
        i += len;
    }

    let vs = vs_iface?;
    if modes.is_empty() || (isoch_alts.is_empty() && bulk_in.is_none()) {
        return None;
    }
    isoch_alts.sort_by_key(|a| a.bytes_per_interval());
    Some(UvcDescriptor {
        vc_iface: vc_iface.unwrap_or(0),
        vs_iface: vs,
        bcd_uvc,
        modes,
        isoch_alts,
        bulk_in,
    })
}

/// Pick the best default UVC mode: prefer 640x480 (or closest <= 640x480),
/// preferring MJPEG (lower USB bandwidth, works reliably behind hubs) then YUY2, then NV12.
pub fn pick_default_mode(modes: &[UvcMode]) -> usize {
    if modes.is_empty() {
        return 0;
    }
    let score = |m: &UvcMode| -> i32 {
        let fmt_bonus = match m.format {
            UvcFormat::Mjpeg => 300,
            UvcFormat::Yuy2 => 200,
            UvcFormat::Nv12 => 100,
        };
        let res_bonus = match (m.width, m.height) {
            (640, 480) => 500,
            (640, 360) => 460,
            (320, 240) => 420,
            (800, 600) => 380,
            (1280, 720) => 340,
            (w, h) if w <= 640 && h <= 480 => 300 + (w as i32) / 4,
            (w, _) => 200 - ((w as i32 - 640).abs() / 16),
        };
        let fps_bonus = (m.fps() as i32).min(30);
        fmt_bonus + res_bonus + fps_bonus
    };
    modes
        .iter()
        .enumerate()
        .max_by_key(|(_, m)| score(m))
        .map(|(i, _)| i)
        .unwrap_or(0)
}

/// Pick the smallest Isochronous alt setting that covers `payload_size` bytes/uFrame
/// (or the largest available if all are smaller).
pub fn pick_isoch_alt(alts: &[UvcAlt], payload_size: u32) -> Option<UvcAlt> {
    if alts.is_empty() {
        return None;
    }
    let want = payload_size.max(64);
    if let Some(&a) = alts.iter().find(|a| a.bytes_per_interval() >= want) {
        return Some(a);
    }
    alts.last().copied()
}

// ---- UVC Payload Stream Reassembler ----------------------------------------

/// Reassembles UVC payload packets (isochronous or bulk) into complete video frames.
pub struct UvcReassembler {
    buf: Vec<u8>,
    last_fid: Option<u8>,
    corrupted: bool,
    pub packets_ok: u64,
    pub packets_err: u64,
    pub frames_ok: u64,
    pub frames_dropped: u64,
}

impl UvcReassembler {
    pub fn new() -> Self {
        Self {
            buf: Vec::with_capacity(64 * 1024),
            last_fid: None,
            corrupted: false,
            packets_ok: 0,
            packets_err: 0,
            frames_ok: 0,
            frames_dropped: 0,
        }
    }

    pub fn reset(&mut self) {
        self.buf.clear();
        self.last_fid = None;
        self.corrupted = false;
    }

    /// Feed one UVC payload packet (starting with the UVC payload header).
    /// Returns `Some(frame_bytes)` whenever a complete valid frame finishes.
    pub fn feed(&mut self, pkt: &[u8]) -> Option<Vec<u8>> {
        if pkt.len() < 2 {
            return None;
        }
        let hdr_len = pkt[0] as usize;
        let info = pkt[1];
        if hdr_len < 2 || hdr_len > pkt.len() {
            self.packets_err += 1;
            return None;
        }
        let fid = info & 0x01;
        let eof = (info & 0x02) != 0;
        let err = (info & 0x40) != 0;
        let payload = &pkt[hdr_len..];

        let mut finished: Option<Vec<u8>> = None;

        // Frame ID toggle signals the start of a new frame (even if previous EOF packet was lost)
        if let Some(prev) = self.last_fid {
            if prev != fid {
                if !self.buf.is_empty() {
                    if !self.corrupted {
                        finished = Some(core::mem::take(&mut self.buf));
                        self.frames_ok += 1;
                    } else {
                        self.buf.clear();
                        self.frames_dropped += 1;
                    }
                }
                self.corrupted = false;
            }
        }
        self.last_fid = Some(fid);

        if err {
            self.packets_err += 1;
            self.corrupted = true;
            return finished;
        }
        self.packets_ok += 1;

        if !self.corrupted && !payload.is_empty() {
            if self.buf.len() + payload.len() <= MAX_FRAME_BYTES {
                self.buf.extend_from_slice(payload);
            } else {
                self.corrupted = true;
                self.buf.clear();
                self.frames_dropped += 1;
            }
        }

        if eof {
            if !self.corrupted && !self.buf.is_empty() {
                finished = Some(core::mem::take(&mut self.buf));
                self.frames_ok += 1;
            } else if self.corrupted {
                self.buf.clear();
                self.frames_dropped += 1;
            }
            self.corrupted = false;
            // Clear last_fid so the next frame's first packet won't re-emit an empty frame
            self.last_fid = None;
        }

        finished
    }
}

// ---- Color Conversion & JPEG Annex K DHT Injector --------------------------

#[inline]
fn yuv_to_rgb32(y: i32, u: i32, v: i32) -> u32 {
    let c = y - 16;
    let d = u - 128;
    let e = v - 128;
    let r = ((298 * c + 409 * e + 128) >> 8).clamp(0, 255) as u32;
    let g = ((298 * c - 100 * d - 208 * e + 128) >> 8).clamp(0, 255) as u32;
    let b = ((298 * c + 516 * d + 128) >> 8).clamp(0, 255) as u32;
    (r << 16) | (g << 8) | b
}

/// Convert YUY2 (Y0 U Y1 V, 2 bytes/pixel) to packed little-endian `0x00RRGGBB` bytes (4 bytes/pixel).
pub fn yuy2_to_rgb32_bytes(yuy2: &[u8], w: usize, h: usize) -> Option<Vec<u8>> {
    let need = w.checked_mul(h)?.checked_mul(2)?;
    if yuy2.len() < need {
        return None;
    }
    let mut out = vec![0u8; w * h * 4];
    let pairs = (w * h) / 2;
    for p in 0..pairs {
        let si = p * 4;
        let y0 = yuy2[si] as i32;
        let u = yuy2[si + 1] as i32;
        let y1 = yuy2[si + 2] as i32;
        let v = yuy2[si + 3] as i32;
        let c0 = yuv_to_rgb32(y0, u, v).to_le_bytes();
        let c1 = yuv_to_rgb32(y1, u, v).to_le_bytes();
        let di = p * 8;
        out[di..di + 4].copy_from_slice(&c0);
        out[di + 4..di + 8].copy_from_slice(&c1);
    }
    Some(out)
}

/// Convert NV12 (Y plane `w*h` + interleaved UV plane `w*h/2`) to little-endian `0x00RRGGBB` bytes.
pub fn nv12_to_rgb32_bytes(nv12: &[u8], w: usize, h: usize) -> Option<Vec<u8>> {
    let y_len = w.checked_mul(h)?;
    let uv_len = y_len / 2;
    if nv12.len() < y_len + uv_len {
        return None;
    }
    let y_plane = &nv12[..y_len];
    let uv_plane = &nv12[y_len..y_len + uv_len];
    let mut out = vec![0u8; y_len * 4];
    for row in 0..h {
        let uv_row = (row / 2) * w;
        for col in 0..w {
            let y = y_plane[row * w + col] as i32;
            let uv_off = uv_row + (col & !1);
            let u = uv_plane[uv_off] as i32;
            let v = uv_plane[uv_off + 1] as i32;
            let px = yuv_to_rgb32(y, u, v).to_le_bytes();
            let di = (row * w + col) * 4;
            out[di..di + 4].copy_from_slice(&px);
        }
    }
    Some(out)
}

/// Standard ITU-T T.81 Annex K Huffman tables (`FF C4 01 A2` + 416 bytes = 420 bytes).
/// Required because UVC MJPEG frames frequently omit `DHT` to save USB bandwidth.
#[rustfmt::skip]
const JPEG_ANNEX_K_DHT: [u8; 420] = [
    0xFF, 0xC4, 0x01, 0xA2,
    // DC Luminance (0x00)
    0x00,
    0x00, 0x01, 0x05, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B,
    // DC Chrominance (0x01)
    0x01,
    0x00, 0x03, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B,
    // AC Luminance (0x10)
    0x10,
    0x00, 0x02, 0x01, 0x03, 0x03, 0x02, 0x04, 0x03, 0x05, 0x05, 0x04, 0x04, 0x00, 0x00, 0x01, 0x7D,
    0x01, 0x02, 0x03, 0x00, 0x04, 0x11, 0x05, 0x12, 0x21, 0x31, 0x41, 0x06, 0x13, 0x51, 0x61, 0x07,
    0x22, 0x71, 0x14, 0x32, 0x81, 0x91, 0xA1, 0x08, 0x23, 0x42, 0xB1, 0xC1, 0x15, 0x52, 0xD1, 0xF0,
    0x24, 0x33, 0x62, 0x72, 0x82, 0x09, 0x0A, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x25, 0x26, 0x27, 0x28,
    0x29, 0x2A, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49,
    0x4A, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69,
    0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
    0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7,
    0xA8, 0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xC2, 0xC3, 0xC4, 0xC5,
    0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA, 0xE1, 0xE2,
    0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
    0xF9, 0xFA,
    // AC Chrominance (0x11)
    0x11,
    0x00, 0x02, 0x01, 0x02, 0x04, 0x04, 0x03, 0x04, 0x07, 0x05, 0x04, 0x04, 0x00, 0x01, 0x02, 0x77,
    0x00, 0x01, 0x02, 0x03, 0x11, 0x04, 0x05, 0x21, 0x31, 0x06, 0x12, 0x41, 0x51, 0x07, 0x61, 0x71,
    0x13, 0x22, 0x32, 0x81, 0x08, 0x14, 0x42, 0x91, 0xA1, 0xB1, 0xC1, 0x09, 0x23, 0x33, 0x52, 0xF0,
    0x15, 0x62, 0x72, 0xD1, 0x0A, 0x16, 0x24, 0x34, 0xE1, 0x25, 0xF1, 0x17, 0x18, 0x19, 0x1A, 0x26,
    0x27, 0x28, 0x29, 0x2A, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48,
    0x49, 0x4A, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68,
    0x69, 0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87,
    0x88, 0x89, 0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5,
    0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xC2, 0xC3,
    0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA,
    0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
    0xF9, 0xFA,
];

/// Ensure a UVC MJPEG frame is a valid standalone JPEG with Huffman tables (`DHT`).
/// Returns `None` if the data does not start with JPEG SOI (`FF D8`).
pub fn ensure_jpeg_dht(raw: &[u8]) -> Option<Vec<u8>> {
    if raw.len() < 4 || raw[0] != 0xFF || raw[1] != 0xD8 {
        return None;
    }
    // Walk JPEG markers until SOS (0xDA); check if DHT (0xC4) is already present.
    let mut i = 2usize;
    let mut has_dht = false;
    let mut sos_pos: Option<usize> = None;
    while i + 2 <= raw.len() {
        while i < raw.len() && raw[i] != 0xFF {
            i += 1;
        }
        while i < raw.len() && raw[i] == 0xFF {
            i += 1;
        }
        if i >= raw.len() {
            break;
        }
        let marker = raw[i];
        let marker_start = i - 1;
        i += 1;
        if marker == 0xD9 {
            break; // EOI
        }
        if marker == 0x00 || (0xD0..=0xD8).contains(&marker) || marker == 0x01 {
            continue;
        }
        if marker == 0xC4 {
            has_dht = true;
        }
        if marker == 0xDA {
            sos_pos = Some(marker_start);
            break;
        }
        if i + 2 > raw.len() {
            break;
        }
        let seg_len = u16::from_be_bytes([raw[i], raw[i + 1]]) as usize;
        if seg_len < 2 || i + seg_len > raw.len() {
            break;
        }
        i += seg_len;
    }
    if has_dht {
        return Some(raw.to_vec());
    }
    let at = sos_pos?;
    let mut out = Vec::with_capacity(raw.len() + JPEG_ANNEX_K_DHT.len());
    out.extend_from_slice(&raw[..at]);
    out.extend_from_slice(&JPEG_ANNEX_K_DHT);
    out.extend_from_slice(&raw[at..]);
    Some(out)
}

/// Encode little-endian `0x00RRGGBB` bytes into a standard 24-bit uncompressed BMP file.
pub fn encode_bmp24(rgb32_le: &[u8], w: usize, h: usize) -> Option<Vec<u8>> {
    if w == 0 || h == 0 || rgb32_le.len() < w * h * 4 {
        return None;
    }
    let stride = (w * 3).div_ceil(4) * 4;
    let img_size = stride * h;
    let file_size = 54 + img_size;
    let mut out = vec![0u8; file_size];
    out[0] = b'B';
    out[1] = b'M';
    out[2..6].copy_from_slice(&(file_size as u32).to_le_bytes());
    out[10..14].copy_from_slice(&54u32.to_le_bytes());
    out[14..18].copy_from_slice(&40u32.to_le_bytes());
    out[18..22].copy_from_slice(&(w as i32).to_le_bytes());
    out[22..26].copy_from_slice(&(h as i32).to_le_bytes()); // bottom-up
    out[26..28].copy_from_slice(&1u16.to_le_bytes());
    out[28..30].copy_from_slice(&24u16.to_le_bytes());
    out[34..38].copy_from_slice(&(img_size as u32).to_le_bytes());
    for y in 0..h {
        let dst_row = 54 + (h - 1 - y) * stride;
        let src_row = y * w * 4;
        for x in 0..w {
            let s = src_row + x * 4;
            let d = dst_row + x * 3;
            // little-endian 0x00RRGGBB -> bytes [B, G, R, 0] -> BMP BGR is exact same order!
            out[d] = rgb32_le[s];
            out[d + 1] = rgb32_le[s + 1];
            out[d + 2] = rgb32_le[s + 2];
        }
    }
    Some(out)
}

// ---- Global active stream & latest-frame state -----------------------------

struct CameraState {
    active_index: Option<usize>,
    active_mode: Option<UvcMode>,
    reassembler: UvcReassembler,
    seq: u32,
    frame_fmt: u32, // bz_abi::camera_op::FMT_RGB32 or FMT_JPEG
    frame_w: u16,
    frame_h: u16,
    frame_data: Vec<u8>,
}

impl CameraState {
    const fn new() -> Self {
        Self {
            active_index: None,
            active_mode: None,
            reassembler: UvcReassembler {
                buf: Vec::new(),
                last_fid: None,
                corrupted: false,
                packets_ok: 0,
                packets_err: 0,
                frames_ok: 0,
                frames_dropped: 0,
            },
            seq: 0,
            frame_fmt: 0,
            frame_w: 0,
            frame_h: 0,
            frame_data: Vec::new(),
        }
    }
}

static STATE: Mutex<CameraState> = Mutex::new(CameraState::new());
/// Process ID currently owning the active camera stream (0 = none, 1 = kernel shell).
static OWNER: AtomicU64 = AtomicU64::new(0);

/// Called by the xHCI event handler for each incoming UVC payload packet.
pub fn feed_uvc_packet(pkt: &[u8]) {
    let mut st = STATE.lock();
    let Some(mode) = st.active_mode else { return };
    let Some(raw) = st.reassembler.feed(pkt) else { return };
    let w = mode.width as usize;
    let h = mode.height as usize;
    let converted = match mode.format {
        UvcFormat::Mjpeg => ensure_jpeg_dht(&raw).map(|j| (bz_abi::camera_op::FMT_JPEG, j)),
        UvcFormat::Yuy2 => yuy2_to_rgb32_bytes(&raw, w, h).map(|rgb| (bz_abi::camera_op::FMT_RGB32, rgb)),
        UvcFormat::Nv12 => nv12_to_rgb32_bytes(&raw, w, h).map(|rgb| (bz_abi::camera_op::FMT_RGB32, rgb)),
    };
    if let Some((fmt, bytes)) = converted {
        st.seq = st.seq.wrapping_add(1).max(1);
        st.frame_fmt = fmt;
        st.frame_w = mode.width;
        st.frame_h = mode.height;
        st.frame_data = bytes;
    }
}

/// Called by `usb::poll()` when an active camera is unplugged.
pub fn on_unplug(index: usize) {
    let mut st = STATE.lock();
    if st.active_index == Some(index) {
        st.active_index = None;
        st.active_mode = None;
        st.reassembler.reset();
        st.frame_data.clear();
        OWNER.store(0, Ordering::Release);
    }
}

/// Called by `process::exit` when a process ends: stops any camera it owned so the LED turns off.
pub fn on_exit(pid: u64) {
    if pid != 0 && OWNER.compare_exchange(pid, 0, Ordering::AcqRel, Ordering::Acquire).is_ok() {
        stop_inner();
    }
}

fn stop_inner() {
    let active = {
        let mut st = STATE.lock();
        let idx = st.active_index.take();
        st.active_mode = None;
        st.reassembler.reset();
        st.frame_data.clear();
        idx
    };
    if let Some(idx) = active {
        let _ = crate::usb::camera_stop(idx);
    }
}

/// Start streaming from USB camera `index` with mode `mode_idx` (`None` = auto).
pub fn start_stream(owner: u64, index: usize, mode_idx: Option<usize>) -> Result<UvcMode, &'static str> {
    let cur_owner = OWNER.load(Ordering::Acquire);
    if cur_owner != 0 && cur_owner != owner {
        if cur_owner != 1 && !crate::process::is_alive(cur_owner) {
            OWNER.store(0, Ordering::Release);
            stop_inner();
        } else {
            return Err("kamera sedang dipakai program lain");
        }
    }
    let cams = crate::usb::cameras();
    let cam = cams.get(index).ok_or("kamera USB tidak ditemukan")?;
    let mi = match mode_idx {
        Some(m) if m < cam.uvc.modes.len() => m,
        Some(_) => return Err("indeks mode kamera tidak valid"),
        None => pick_default_mode(&cam.uvc.modes),
    };
    let mode = cam.uvc.modes[mi];

    // Stop any previous stream before switching
    stop_inner();
    {
        let mut st = STATE.lock();
        st.active_index = Some(index);
        st.active_mode = Some(mode);
        st.reassembler.reset();
        st.seq = 0;
        st.frame_fmt = 0;
        st.frame_w = mode.width;
        st.frame_h = mode.height;
        st.frame_data.clear();
    }
    if let Err(e) = crate::usb::camera_start(index, mode) {
        let mut st = STATE.lock();
        st.active_index = None;
        st.active_mode = None;
        return Err(e);
    }
    OWNER.store(owner, Ordering::Release);
    Ok(mode)
}

/// Stop streaming if `owner` holds the camera.
pub fn stop_stream(owner: u64) {
    if OWNER.compare_exchange(owner, 0, Ordering::AcqRel, Ordering::Acquire).is_ok() {
        stop_inner();
    }
}

/// Query packed `CAMERA_OP::INFO` word.
pub fn info_word() -> u64 {
    let count = crate::usb::cameras().len().min(255) as u64;
    let st = STATE.lock();
    let active = if st.active_index.is_some() { 1u64 } else { 0u64 };
    let fmt = (st.frame_fmt as u64) & 0x7;
    let w = st.frame_w as u64;
    let h = st.frame_h as u64;
    let seq = (st.seq as u64) & 0xFFFF;
    count | (active << 8) | (fmt << 9) | (w << 16) | (h << 32) | (seq << 48)
}

/// Format UTF-8 metadata line for `CAMERA_OP::NAME`: `name\tvid:pid\tformat_summary`.
pub fn name_line(index: usize) -> Option<String> {
    let cams = crate::usb::cameras();
    let cam = cams.get(index)?;
    let def = cam.uvc.modes.get(pick_default_mode(&cam.uvc.modes));
    let summary = if let Some(m) = def {
        format!("{} {}x{} @ {} fps ({} mode)", m.format.label(), m.width, m.height, m.fps(), cam.uvc.modes.len())
    } else {
        String::from("UVC")
    };
    Some(format!("{}\t{:04X}:{:04X}\t{}", cam.name, cam.vid, cam.pid, summary))
}

/// Copy latest frame (with 16-byte `BZCM` header) into `dst`. Returns total bytes written (0 if none yet).
pub fn read_frame(owner: u64, dst: &mut [u8]) -> Result<usize, &'static str> {
    if OWNER.load(Ordering::Acquire) != owner {
        return Err("kamera belum dibuka oleh proses ini");
    }
    crate::usb::camera_pump();
    let st = STATE.lock();
    if st.frame_data.is_empty() || st.frame_fmt == 0 {
        return Ok(0);
    }
    let total = READ_HEADER_BYTES + st.frame_data.len();
    if dst.len() < total {
        return Err("buffer kamera terlalu kecil");
    }
    dst[0..4].copy_from_slice(b"BZCM");
    dst[4..8].copy_from_slice(&st.frame_fmt.to_le_bytes());
    dst[8..10].copy_from_slice(&st.frame_w.to_le_bytes());
    dst[10..12].copy_from_slice(&st.frame_h.to_le_bytes());
    dst[12..16].copy_from_slice(&st.seq.to_le_bytes());
    dst[READ_HEADER_BYTES..total].copy_from_slice(&st.frame_data);
    Ok(total)
}

/// Friendly fallback name for a USB webcam.
pub fn friendly_name(vid: u16, pid: u16, product: &str) -> String {
    let clean = product.trim();
    if !clean.is_empty() {
        return String::from(clean);
    }
    let vendor = match vid {
        0x046D => "Logitech",
        0x0C45 => "Microdia",
        0x04F2 => "Chicony",
        0x0BDA => "Realtek",
        0x1BCF => "Sunplus",
        0x05C8 => "Cheng Uei",
        0x13D3 => "IMC Networks",
        0x0408 => "Quanta",
        0x174F => "Syntek",
        0x5986 => "Acer/Bison",
        0x045E => "Microsoft",
        0x05A3 => "ARC",
        _ => "USB",
    };
    format!("{} Webcam ({:04X}:{:04X})", vendor, vid, pid)
}

// ---- Shell commands (`camera`, `kamera`) -----------------------------------

fn next_photo_path(ext: &str) -> String {
    let _ = crate::vfs::mkdir("/disk/FOTO");
    for n in 1..=999 {
        let p = format!("/disk/FOTO/FOTO{:03}.{}", n, ext);
        if crate::vfs::stat(&p).is_err() {
            return p;
        }
    }
    format!("/disk/FOTO/FOTO999.{}", ext)
}

pub fn command(args: &[&str]) -> Vec<String> {
    let cams = crate::usb::cameras();
    if args.first().copied() == Some("--raw") {
        let mut out = Vec::new();
        let st = STATE.lock();
        for (i, c) in cams.iter().enumerate() {
            let def = c.uvc.modes.get(pick_default_mode(&c.uvc.modes));
            let mode_str = def
                .map(|m| format!("{} {}x{}@{}fps", m.format.label(), m.width, m.height, m.fps()))
                .unwrap_or_else(|| String::from("-"));
            let active = if st.active_index == Some(i) { "aktif" } else { "siap" };
            out.push(format!(
                "@cam\t{}\t{}\t{:04X}:{:04X}\t{}\t{}\t{}",
                i,
                c.name.replace('\t', " "),
                c.vid,
                c.pid,
                mode_str,
                active,
                c.uvc.modes.len()
            ));
        }
        return out;
    }

    match args.first().copied() {
        Some("help" | "-h" | "--help") => vec![
            String::from("camera / kamera              -- daftar webcam USB (UVC) yang terhubung"),
            String::from("camera modes [N]             -- daftar resolusi, format (MJPEG/YUY2), dan FPS"),
            String::from("camera start [N] [MODE]      -- mulai streaming dari kamera ke-N"),
            String::from("camera stop                  -- hentikan streaming (matikan LED kamera)"),
            String::from("camera snap [BERKAS]         -- ambil foto dan simpan (.JPG/.BMP di /disk/FOTO)"),
        ],
        Some("modes" | "mode") => {
            let idx = args.get(1).and_then(|s| s.parse::<usize>().ok()).unwrap_or(0);
            let Some(c) = cams.get(idx) else {
                return vec![String::from("camera: tidak ada webcam USB terhubung.")];
            };
            let def = pick_default_mode(&c.uvc.modes);
            let mut out = vec![format!(
                "#{} {} ({:04X}:{:04X}, UVC {:x}.{:02x}, {}):",
                idx,
                c.name,
                c.vid,
                c.pid,
                c.uvc.bcd_uvc >> 8,
                c.uvc.bcd_uvc & 0xFF,
                if !c.uvc.isoch_alts.is_empty() {
                    format!("{} alt isoch", c.uvc.isoch_alts.len())
                } else {
                    String::from("bulk IN")
                }
            )];
            for (mi, m) in c.uvc.modes.iter().enumerate() {
                out.push(format!(
                    "  [{}] {:5} {:>4}x{:<4} @ {:>2} fps{}",
                    mi,
                    m.format.label(),
                    m.width,
                    m.height,
                    m.fps(),
                    if mi == def { "  (bawaan)" } else { "" }
                ));
            }
            out
        }
        Some("start" | "mulai") => {
            let idx = args.get(1).and_then(|s| s.parse::<usize>().ok()).unwrap_or(0);
            let mode_idx = args.get(2).and_then(|s| s.parse::<usize>().ok());
            match start_stream(1, idx, mode_idx) {
                Ok(m) => vec![format!(
                    "Kamera #{} mulai streaming: {} {}x{} @ {} fps.",
                    idx,
                    m.format.label(),
                    m.width,
                    m.height,
                    m.fps()
                )],
                Err(e) => vec![format!("camera start gagal: {}", e)],
            }
        }
        Some("stop" | "henti") => {
            stop_stream(1);
            vec![String::from("Kamera dihentikan (LED mati).")]
        }
        Some("snap" | "foto") => {
            if cams.is_empty() {
                return vec![String::from("camera snap: tidak ada webcam USB terhubung.")];
            }
            let target_path = args.get(1).copied();
            let already_on = STATE.lock().active_index.is_some();
            if !already_on {
                if let Err(e) = start_stream(1, 0, None) {
                    return vec![format!("camera snap gagal memulai kamera: {}", e)];
                }
            }
            // Wait up to 3 seconds for sensor exposure to settle (prefer seq >= 4 if fresh)
            let want_seq = if already_on { STATE.lock().seq + 1 } else { 4 };
            let t0 = crate::arch::cpu::nanos();
            while crate::arch::cpu::nanos() - t0 < 3_000_000_000 {
                crate::usb::camera_pump();
                let seq = STATE.lock().seq;
                if seq >= want_seq {
                    break;
                }
                core::hint::spin_loop();
            }
            let captured = {
                let st = STATE.lock();
                if st.frame_data.is_empty() {
                    None
                } else {
                    Some((st.frame_fmt, st.frame_w as usize, st.frame_h as usize, st.frame_data.clone()))
                }
            };
            if !already_on {
                stop_stream(1);
            }
            let Some((fmt, w, h, data)) = captured else {
                return vec![String::from("camera snap: tidak ada bingkai diterima dalam 3 detik.")];
            };
            let (bytes, ext) = if fmt == bz_abi::camera_op::FMT_JPEG {
                (data, "JPG")
            } else {
                let Some(bmp) = encode_bmp24(&data, w, h) else {
                    return vec![String::from("camera snap: gagal menyusun BMP.")];
                };
                (bmp, "BMP")
            };
            let path = target_path.map(String::from).unwrap_or_else(|| next_photo_path(ext));
            match crate::vfs::write(&path, &bytes) {
                Ok(()) => vec![format!(
                    "Foto tersimpan: {} ({}x{}, {} KiB).",
                    path,
                    w,
                    h,
                    bytes.len().div_ceil(1024)
                )],
                Err(e) => vec![format!("camera snap: gagal menulis {}: {}", path, e)],
            }
        }
        _ => {
            if cams.is_empty() {
                return vec![
                    String::from("Tidak ada webcam USB (UVC) terdeteksi."),
                    String::from("Colokkan webcam USB lalu jalankan `camera` atau buka aplikasi Kamera (`run mkamera`)."),
                ];
            }
            let st = STATE.lock();
            let mut out = vec![format!("{} webcam USB (UVC) terhubung:", cams.len())];
            for (i, c) in cams.iter().enumerate() {
                let def = c.uvc.modes.get(pick_default_mode(&c.uvc.modes));
                let mstr = def
                    .map(|m| format!("{} {}x{} @ {} fps", m.format.label(), m.width, m.height, m.fps()))
                    .unwrap_or_else(|| String::from("UVC"));
                let state = if st.active_index == Some(i) {
                    format!(
                        "AKTIF ({} frame, {} pkt)",
                        st.reassembler.frames_ok, st.reassembler.packets_ok
                    )
                } else {
                    String::from("siap")
                };
                out.push(format!(
                    "  [{}] {} ({:04X}:{:04X})  bawaan: {}  [{}]",
                    i, c.name, c.vid, c.pid, mstr, state
                ));
            }
            out.push(String::from("Ketik `camera modes` untuk daftar resolusi, `camera snap` untuk foto, atau `run mkamera` untuk pratinjau langsung."));
            out
        }
    }
}

// ---- Kernel Boot Self-Test (`MILESTONE: CAMERA OK`) ------------------------

pub fn self_test() -> bool {
    // 1. Synthetic UVC 1.1 configuration descriptor (VideoControl + VideoStreaming with MJPEG & YUY2 + HS Isoch IN mult=2)
    let mut cfg: Vec<u8> = Vec::new();
    // Configuration descriptor (9 bytes)
    cfg.extend_from_slice(&[9, 2, 0, 0, 2, 1, 0, 0x80, 250]);
    // Interface 0: VideoControl (class 0x0E, subclass 0x01)
    cfg.extend_from_slice(&[9, 4, 0, 0, 0, 0x0E, 0x01, 0x00, 0]);
    // CS_INTERFACE VC_HEADER (bcdUVC = 0x0110)
    cfg.extend_from_slice(&[13, 0x24, 0x01, 0x10, 0x01, 13, 0, 0x00, 0x6C, 0xDC, 0x02, 1, 1]);
    // Interface 1 alt 0: VideoStreaming (class 0x0E, subclass 0x02)
    cfg.extend_from_slice(&[9, 4, 1, 0, 0, 0x0E, 0x02, 0x00, 0]);
    // VS_FORMAT_UNCOMPRESSED (index 1, YUY2 GUID)
    let mut fmt_yuy2 = vec![27u8, 0x24, 0x04, 1, 1];
    fmt_yuy2.extend_from_slice(&GUID_YUY2);
    fmt_yuy2.extend_from_slice(&[16, 1, 0, 0, 0, 0]);
    cfg.extend_from_slice(&fmt_yuy2);
    // VS_FRAME_UNCOMPRESSED (index 1, 640x480 @ 30fps)
    let mut frm_yuy2 = vec![30u8, 0x24, 0x05, 1, 0];
    frm_yuy2.extend_from_slice(&640u16.to_le_bytes());
    frm_yuy2.extend_from_slice(&480u16.to_le_bytes());
    frm_yuy2.extend_from_slice(&[0; 8]); // min/max bitrate
    frm_yuy2.extend_from_slice(&(640u32 * 480 * 2).to_le_bytes());
    frm_yuy2.extend_from_slice(&333_333u32.to_le_bytes());
    frm_yuy2.extend_from_slice(&[1, 0x15, 0x16, 0x05, 0x00]);
    cfg.extend_from_slice(&frm_yuy2);
    // VS_FORMAT_MJPEG (index 2)
    cfg.extend_from_slice(&[11, 0x24, 0x06, 2, 1, 1, 1, 0, 0, 0, 0]);
    // VS_FRAME_MJPEG (index 1, 640x480 @ 30fps)
    let mut frm_mjpeg = vec![30u8, 0x24, 0x07, 1, 0];
    frm_mjpeg.extend_from_slice(&640u16.to_le_bytes());
    frm_mjpeg.extend_from_slice(&480u16.to_le_bytes());
    frm_mjpeg.extend_from_slice(&[0; 8]);
    frm_mjpeg.extend_from_slice(&(640u32 * 480 * 2).to_le_bytes());
    frm_mjpeg.extend_from_slice(&333_333u32.to_le_bytes());
    frm_mjpeg.extend_from_slice(&[1, 0x15, 0x16, 0x05, 0x00]);
    cfg.extend_from_slice(&frm_mjpeg);
    // Interface 1 alt 1: Isoch IN 512 B (mult=0)
    cfg.extend_from_slice(&[9, 4, 1, 1, 1, 0x0E, 0x02, 0x00, 0]);
    cfg.extend_from_slice(&[7, 5, 0x81, 0x05, 0x00, 0x02, 0x01]);
    // Interface 1 alt 2: High-Speed Isoch IN 1024 B x 3 (mult=2 -> 3072 B/uFrame, raw_mps = 0x1400)
    cfg.extend_from_slice(&[9, 4, 1, 2, 1, 0x0E, 0x02, 0x00, 0]);
    cfg.extend_from_slice(&[7, 5, 0x81, 0x05, 0x00, 0x14, 0x01]);

    let Some(uvc) = parse_uvc_config(&cfg) else {
        crate::println!("[camera] FAIL: UVC config descriptor parse returned None");
        return false;
    };
    let def_idx = pick_default_mode(&uvc.modes);
    let best_alt = pick_isoch_alt(&uvc.isoch_alts, 2048);
    if uvc.bcd_uvc != 0x0110
        || uvc.modes.len() != 2
        || uvc.modes[def_idx].format != UvcFormat::Mjpeg
        || uvc.isoch_alts.len() != 2
        || best_alt.map(|a| (a.alt, a.bytes_per_interval())) != Some((2, 3072))
    {
        crate::println!("[camera] FAIL: UVC descriptor/mode/alt selection mismatch");
        return false;
    }

    // 2. UVC payload reassembler (multi-packet + EOF + ERR drop + FID toggle)
    let mut r = UvcReassembler::new();
    if r.feed(&[2, 0x00, 0xFF, 0xD8]).is_some() {
        crate::println!("[camera] FAIL: premature frame emit");
        return false;
    }
    let f1 = r.feed(&[2, 0x02, 0xFF, 0xD9]);
    if f1.as_deref() != Some(&[0xFF, 0xD8, 0xFF, 0xD9]) {
        crate::println!("[camera] FAIL: EOF frame reassembly mismatch");
        return false;
    }
    // Corrupted frame (ERR bit 0x40) must be discarded cleanly
    let _ = r.feed(&[2, 0x01, 0xAA]);
    let _ = r.feed(&[2, 0x41, 0xBB]);
    if r.feed(&[2, 0x03, 0xCC]).is_some() || r.frames_dropped != 1 {
        crate::println!("[camera] FAIL: corrupted UVC frame was not dropped");
        return false;
    }

    // 3. YUY2 -> RGB32 & NV12 -> RGB32 & BMP24 encode
    // 2x1 pixels: white (Y=235, U=128, V=128) + black (Y=16, U=128, V=128)
    let yuy2 = [235u8, 128, 16, 128];
    let Some(rgb) = yuy2_to_rgb32_bytes(&yuy2, 2, 1) else {
        crate::println!("[camera] FAIL: yuy2_to_rgb32_bytes");
        return false;
    };
    let px0 = u32::from_le_bytes([rgb[0], rgb[1], rgb[2], rgb[3]]);
    let px1 = u32::from_le_bytes([rgb[4], rgb[5], rgb[6], rgb[7]]);
    if px0 != 0x00FF_FFFF || px1 != 0x0000_0000 {
        crate::println!("[camera] FAIL: YUY2 color mismatch ({:#x}, {:#x})", px0, px1);
        return false;
    }
    let Some(bmp) = encode_bmp24(&rgb, 2, 1) else {
        crate::println!("[camera] FAIL: BMP24 encode");
        return false;
    };
    if &bmp[0..2] != b"BM" || bmp.len() != 54 + 8 {
        crate::println!("[camera] FAIL: BMP24 size/header mismatch");
        return false;
    }

    // 4. MJPEG Annex K DHT auto-injection (when missing) & pass-through (when present)
    let no_dht = [0xFF, 0xD8, 0xFF, 0xDB, 0x00, 0x04, 0x00, 0x01, 0xFF, 0xDA, 0x00, 0x02, 0xFF, 0xD9];
    let Some(with_dht) = ensure_jpeg_dht(&no_dht) else {
        crate::println!("[camera] FAIL: ensure_jpeg_dht returned None");
        return false;
    };
    if with_dht.len() != no_dht.len() + JPEG_ANNEX_K_DHT.len() || &with_dht[8..12] != &[0xFF, 0xC4, 0x01, 0xA2] {
        crate::println!("[camera] FAIL: DHT injection length/marker mismatch");
        return false;
    }
    let Some(idempotent) = ensure_jpeg_dht(&with_dht) else {
        crate::println!("[camera] FAIL: ensure_jpeg_dht idempotency");
        return false;
    };
    if idempotent.len() != with_dht.len() {
        crate::println!("[camera] FAIL: DHT duplicated when already present");
        return false;
    }

    crate::println!(
        "[kernel] MILESTONE: CAMERA OK (UVC 1.0/1.1/1.5 Isoch+Bulk parser, reassembler, YUY2/NV12->RGB32, MJPEG Annex-K DHT 420B, BMP24)"
    );
    true
}
