//! USB Printer Subsystem & Raster Drivers (Canon PIXMA E410 + PCL3 + Raw Text).
//!
//! Clean-room kernel print pipeline over the USB Printer Class (`0x07/0x01`)
//! xHCI Bulk OUT/IN driver (`crate::usb`). Designed to stream 300 DPI A4 pages
//! in tiny 8-row bands (~76 KiB working buffer instead of a 30+ MiB full-page
//! framebuffer) so printing works reliably on any RAM footprint.
//!
//! Supported printer languages:
//! - **Canon PIXMA IVEC / BJRaster3** (`VID 0x04A9`, e.g. PIXMA E410 `04A9:181E`):
//!   IVEC XML job framing (`StartJob` / `ModeShift` / `EndJob`), 300x300 DPI A4
//!   1-bpp CMYK (color) or K-only (mono) 8-line multi-raster (`ESC ( F`) blocks
//!   with TIFF PackBits compression and Floyd-Steinberg dithering.
//! - **PCL 3** (HP / Brother / generic PCL printers): 300 DPI monochrome raster
//!   or plain text fallback.
//! - **Raw Text** (thermal / line / generic USB printers): CRLF text + Form Feed.

use alloc::format;
use alloc::string::String;
use alloc::vec;
use alloc::vec::Vec;

use noto_sans_mono_bitmap::{get_raster, FontWeight, RasterHeight};

use crate::gfx::{rgb, Canvas, Color};

// ---- Canon PIXMA E410 300 DPI A4 page geometry -----------------------------

/// Printable width at 300 DPI for A4 (575 pt * 300 / 72 = 2395.83 -> 2396 px).
pub const PAGE_W: usize = 2396;
/// Printable height at 300 DPI for A4 (multiple of 8 inside 3275 px = 786 pt).
pub const PAGE_H: usize = 3272;
/// 1-bpp packed bytes per raster row (`ceil(2396 / 8) = 300`).
const ROW_BYTES: usize = PAGE_W.div_ceil(8);
/// Canon multi-raster block height (`ESC ( J = 8`).
const BAND_H: usize = 8;

/// IVEC StartJob + ModeShift XML job preamble for Canon PIXMA E410/iP2700+ series.
const CANON_IVEC_START: &[u8] = concat!(
    "<?xml version=\"1.0\" encoding=\"utf-8\" ?>",
    "<cmd xmlns:ivec=\"http://www.canon.com/ns/cmd/2008/07/common/\">",
    "<ivec:contents><ivec:operation>StartJob</ivec:operation>",
    "<ivec:param_set servicetype=\"print\">",
    "<ivec:jobID>00000001</ivec:jobID><ivec:bidi>0</ivec:bidi>",
    "</ivec:param_set></ivec:contents></cmd>",
    "<?xml version=\"1.0\" encoding=\"utf-8\" ?>",
    "<cmd xmlns:ivec=\"http://www.canon.com/ns/cmd/2008/07/common/\" ",
    "xmlns:vcn=\"http://www.canon.com/ns/cmd/2008/07/canon/\">",
    "<ivec:contents><ivec:operation>VendorCmd</ivec:operation>",
    "<ivec:param_set servicetype=\"print\">",
    "<vcn:ijoperation>ModeShift</vcn:ijoperation><vcn:ijmode>1</vcn:ijmode>",
    "<ivec:jobID>00000001</ivec:jobID>",
    "</ivec:param_set></ivec:contents></cmd>"
)
.as_bytes();

/// IVEC EndJob XML job epilogue.
const CANON_IVEC_END: &[u8] = concat!(
    "<?xml version=\"1.0\" encoding=\"utf-8\" ?>",
    "<cmd xmlns:ivec=\"http://www.canon.com/ns/cmd/2008/07/common/\">",
    "<ivec:contents><ivec:operation>EndJob</ivec:operation>",
    "<ivec:param_set servicetype=\"print\">",
    "<ivec:jobID>00000001</ivec:jobID>",
    "</ivec:param_set></ivec:contents></cmd>"
)
.as_bytes();

// ---- Device identification & driver selection ------------------------------

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum DriverKind {
    CanonPixma,
    Pcl3,
    RawText,
}

impl DriverKind {
    pub fn label(self) -> &'static str {
        match self {
            DriverKind::CanonPixma => "Canon PIXMA (IVEC/BJRaster3)",
            DriverKind::Pcl3 => "PCL3 Raster",
            DriverKind::RawText => "Teks Mentah (USB)",
        }
    }

    pub fn code(self) -> &'static str {
        match self {
            DriverKind::CanonPixma => "canon-pixma",
            DriverKind::Pcl3 => "pcl3",
            DriverKind::RawText => "raw",
        }
    }
}

#[derive(Default, Debug, Clone)]
pub struct DeviceIdInfo {
    pub mfg: String,
    pub model: String,
    pub cmd: String,
    pub cls: String,
}

/// Parse an IEEE 1284 Device ID string (`MFG:...;MDL:...;CMD:...;CLS:...;`).
pub fn parse_device_id(raw: &str) -> DeviceIdInfo {
    let mut info = DeviceIdInfo::default();
    for field in raw.split(';') {
        let Some((k, v)) = field.split_once(':') else { continue };
        let key = k.trim();
        let val = v.trim();
        if key.eq_ignore_ascii_case("MFG") || key.eq_ignore_ascii_case("MANUFACTURER") {
            info.mfg = String::from(val);
        } else if key.eq_ignore_ascii_case("MDL") || key.eq_ignore_ascii_case("MODEL") {
            info.model = String::from(val);
        } else if key.eq_ignore_ascii_case("CMD") || key.eq_ignore_ascii_case("COMMAND SET") {
            info.cmd = String::from(val);
        } else if key.eq_ignore_ascii_case("CLS") || key.eq_ignore_ascii_case("CLASS") {
            info.cls = String::from(val);
        }
    }
    info
}

fn contains_ci(haystack: &str, needle: &str) -> bool {
    let h = haystack.as_bytes();
    let n = needle.as_bytes();
    if n.is_empty() || n.len() > h.len() {
        return false;
    }
    h.windows(n.len()).any(|w| w.iter().zip(n.iter()).all(|(a, b)| a.eq_ignore_ascii_case(b)))
}

/// Choose the printer language driver from USB VID:PID and IEEE 1284 Device ID.
pub fn detect_driver(vid: u16, _pid: u16, device_id: &str) -> DriverKind {
    let info = parse_device_id(device_id);
    if vid == 0x04A9
        || contains_ci(&info.cmd, "BJRaster")
        || contains_ci(&info.cmd, "IVEC")
        || contains_ci(&info.cmd, "BJL")
        || contains_ci(&info.mfg, "Canon")
    {
        return DriverKind::CanonPixma;
    }
    if contains_ci(&info.cmd, "PCL") || vid == 0x03F0 || vid == 0x04F9 {
        return DriverKind::Pcl3;
    }
    DriverKind::RawText
}

/// Human-friendly printer name from known USB IDs or IEEE 1284 MFG/MDL.
pub fn friendly_name(vid: u16, pid: u16, device_id: &str) -> String {
    let known = match (vid, pid) {
        (0x04A9, 0x181E) => Some("Canon PIXMA E410"),
        (0x04A9, 0x177A) => Some("Canon PIXMA E400"),
        (0x04A9, 0x1780) => Some("Canon PIXMA E460"),
        (0x04A9, 0x181F) => Some("Canon PIXMA E470"),
        (0x04A9, 0x1820) => Some("Canon PIXMA E480"),
        (0x04A9, 0x1746) => Some("Canon PIXMA iP2700"),
        (0x04A9, 0x176C) => Some("Canon PIXMA MG2500"),
        (0x04A9, 0x1825) => Some("Canon PIXMA G1010"),
        (0x04A9, 0x183B) => Some("Canon PIXMA G2010"),
        _ => None,
    };
    if let Some(name) = known {
        return String::from(name);
    }
    let info = parse_device_id(device_id);
    if !info.mfg.is_empty() && !info.model.is_empty() {
        if contains_ci(&info.model, &info.mfg) {
            return info.model;
        }
        return format!("{} {}", info.mfg, info.model);
    }
    if !info.model.is_empty() {
        return info.model;
    }
    format!("Printer USB {:04X}:{:04X}", vid, pid)
}

/// Decode USB Printer Class `GET_PORT_STATUS` byte into Indonesian label + flags.
/// Returns `(code, label, selected, paper_empty, has_error)`.
pub fn decode_port_status(st: u8) -> (&'static str, &'static str, bool, bool, bool) {
    let paper_empty = (st & 0x20) != 0;
    let selected = (st & 0x10) != 0;
    let has_error = (st & 0x08) == 0;
    if paper_empty {
        ("paper_empty", "Kertas habis", selected, true, has_error)
    } else if has_error {
        ("error", "Galat printer", selected, false, true)
    } else if !selected {
        ("offline", "Luring (offline)", false, false, false)
    } else {
        ("ready", "Siap mencetak", true, false, false)
    }
}

// ---- Byte sink abstraction (USB Bulk OUT or in-memory / file dump) ---------

pub trait PrintSink {
    fn write_all(&mut self, data: &[u8]) -> Result<(), &'static str>;
    fn flush(&mut self) -> Result<(), &'static str> {
        Ok(())
    }
}

/// Buffered Bulk OUT sink: coalesces small command packets into 32 KiB USB transfers.
struct UsbSink {
    index: usize,
    buf: Vec<u8>,
    written: usize,
}

impl UsbSink {
    fn new(index: usize) -> Self {
        Self { index, buf: Vec::with_capacity(32 * 1024), written: 0 }
    }
}

impl PrintSink for UsbSink {
    fn write_all(&mut self, data: &[u8]) -> Result<(), &'static str> {
        const FLUSH_AT: usize = 32 * 1024;
        let mut rem = data;
        while !rem.is_empty() {
            let space = FLUSH_AT.saturating_sub(self.buf.len());
            let take = rem.len().min(space);
            self.buf.extend_from_slice(&rem[..take]);
            rem = &rem[take..];
            if self.buf.len() >= FLUSH_AT {
                self.flush()?;
            }
        }
        Ok(())
    }

    fn flush(&mut self) -> Result<(), &'static str> {
        if !self.buf.is_empty() {
            crate::usb::printer_write(self.index, &self.buf)?;
            self.written += self.buf.len();
            self.buf.clear();
        }
        Ok(())
    }
}

/// In-memory sink for self-tests and `--dump FILE`.
pub struct VecSink {
    pub bytes: Vec<u8>,
}

impl VecSink {
    pub fn new() -> Self {
        Self { bytes: Vec::new() }
    }
}

impl PrintSink for VecSink {
    fn write_all(&mut self, data: &[u8]) -> Result<(), &'static str> {
        self.bytes.extend_from_slice(data);
        Ok(())
    }
}

// ---- TIFF PackBits compression (used by Canon BJRaster3) -------------------

/// Compress one raster row using TIFF PackBits.
/// An all-zero row emits 0 bytes (caller appends Canon's `0x80` line terminator).
/// Never emits `0x80` in the payload because runs are capped at 128 (`0x81`).
pub fn packbits_encode(src: &[u8], out: &mut Vec<u8>) {
    if src.iter().all(|&b| b == 0) {
        return;
    }
    let mut i = 0usize;
    let n = src.len();
    while i < n {
        // Count identical run length (up to 128 bytes)
        let mut run = 1usize;
        while i + run < n && run < 128 && src[i + run] == src[i] {
            run += 1;
        }
        if run >= 2 {
            out.push((257usize - run) as u8);
            out.push(src[i]);
            i += run;
        } else {
            let start = i;
            i += 1;
            while i < n && (i - start) < 128 {
                if i + 2 < n && src[i] == src[i + 1] && src[i] == src[i + 2] {
                    break;
                }
                i += 1;
            }
            let lit_len = i - start;
            out.push((lit_len - 1) as u8);
            out.extend_from_slice(&src[start..i]);
        }
    }
}

/// Decode PackBits bytes (for `self_test` round-trip verification).
#[allow(dead_code)]
fn packbits_decode(src: &[u8]) -> Vec<u8> {
    let mut out = Vec::new();
    let mut i = 0usize;
    while i < src.len() {
        let hdr = src[i] as i8;
        i += 1;
        if hdr == -128 {
            break; // 0x80 terminator / NOP
        } else if hdr >= 0 {
            let count = hdr as usize + 1;
            let end = (i + count).min(src.len());
            out.extend_from_slice(&src[i..end]);
            i = end;
        } else {
            let count = (1 - hdr as i32) as usize;
            if i < src.len() {
                let val = src[i];
                i += 1;
                for _ in 0..count {
                    out.push(val);
                }
            }
        }
    }
    out
}

// ---- Floyd-Steinberg CMYK / Mono 1-bpp streaming band ditherer -------------

struct CmykDither {
    w: usize,
    mono: bool,
    /// Two error rows per channel (`cur` and `next`), scaled 0..=255.
    err_cur: [Vec<i16>; 4],
    err_nxt: [Vec<i16>; 4],
}

impl CmykDither {
    fn new(w: usize, mono: bool) -> Self {
        let make = |alloc: bool| if alloc { vec![0i16; w + 2] } else { Vec::new() };
        Self {
            w,
            mono,
            err_cur: [make(!mono), make(!mono), make(!mono), make(true)],
            err_nxt: [make(!mono), make(!mono), make(!mono), make(true)],
        }
    }

    /// Convert an 8-row `0x00RRGGBB` band into 1-bpp bitplanes (`[C, M, Y, K]`,
    /// each `BAND_H * ROW_BYTES` bytes; in mono mode only plane 3 `K` is filled).
    fn dither_band(&mut self, band_rgb: &[Color], planes: &mut [Vec<u8>; 4]) {
        let row_bytes = self.w.div_ceil(8);
        for ch in 0..4 {
            if self.mono && ch != 3 {
                continue;
            }
            planes[ch].clear();
            planes[ch].resize(BAND_H * row_bytes, 0);
        }
        for ry in 0..BAND_H {
            let src_row = &band_rgb[ry * self.w..(ry + 1) * self.w];
            let dst_off = ry * row_bytes;
            for ch in 0..4 {
                if !self.mono || ch == 3 {
                    self.err_nxt[ch].fill(0);
                }
            }
            // Serpentine scan: alternate left->right and right->left to prevent worm artifacts.
            let rev = (ry & 1) != 0;
            for step in 0..self.w {
                let x = if rev { self.w - 1 - step } else { step };
                let px = src_row[x];
                let r = ((px >> 16) & 0xFF) as i16;
                let g = ((px >> 8) & 0xFF) as i16;
                let b = (px & 0xFF) as i16;

                let (c, m, y, k) = if self.mono {
                    // ITU-R BT.601 luma inverted to ink darkness (0 = white, 255 = black)
                    let luma = (77 * r + 150 * g + 29 * b) >> 8;
                    (0i16, 0i16, 0i16, 255 - luma)
                } else {
                    let max_c = r.max(g).max(b);
                    let min_c = r.min(g).min(b);
                    if max_c - min_c <= 10 {
                        // Neutral gray / black text -> pure pigment K (crisp text, saves color ink!)
                        let luma = (77 * r + 150 * g + 29 * b) >> 8;
                        (0, 0, 0, 255 - luma)
                    } else {
                        let c0 = 255 - r;
                        let m0 = 255 - g;
                        let y0 = 255 - b;
                        // Full UCR (Under Color Removal) keeps dark tones crisp and avoids soaking paper
                        let k0 = c0.min(m0).min(y0);
                        (c0 - k0, m0 - k0, y0 - k0, k0)
                    }
                };
                let vals = [c, m, y, k];
                let byte_idx = dst_off + (x >> 3);
                let bit_mask = 0x80u8 >> (x & 7);
                let ex = x + 1;

                for ch in 0..4 {
                    if self.mono && ch != 3 {
                        continue;
                    }
                    let want = (vals[ch] + self.err_cur[ch][ex]).clamp(0, 255);
                    let err = if want >= 128 {
                        planes[ch][byte_idx] |= bit_mask;
                        want - 255
                    } else {
                        want
                    };
                    if err != 0 {
                        let e7 = (err * 7) / 16;
                        let e3 = (err * 3) / 16;
                        let e5 = (err * 5) / 16;
                        let e1 = err - e7 - e3 - e5;
                        if !rev {
                            self.err_cur[ch][ex + 1] = self.err_cur[ch][ex + 1].saturating_add(e7);
                            self.err_nxt[ch][ex - 1] = self.err_nxt[ch][ex - 1].saturating_add(e3);
                            self.err_nxt[ch][ex] = self.err_nxt[ch][ex].saturating_add(e5);
                            self.err_nxt[ch][ex + 1] = self.err_nxt[ch][ex + 1].saturating_add(e1);
                        } else {
                            self.err_cur[ch][ex - 1] = self.err_cur[ch][ex - 1].saturating_add(e7);
                            self.err_nxt[ch][ex + 1] = self.err_nxt[ch][ex + 1].saturating_add(e3);
                            self.err_nxt[ch][ex] = self.err_nxt[ch][ex].saturating_add(e5);
                            self.err_nxt[ch][ex - 1] = self.err_nxt[ch][ex - 1].saturating_add(e1);
                        }
                    }
                }
            }
            for ch in 0..4 {
                if !self.mono || ch == 3 {
                    core::mem::swap(&mut self.err_cur[ch], &mut self.err_nxt[ch]);
                }
            }
        }
    }
}

// ---- Canon PIXMA E410 IVEC / BJRaster3 wire encoder ------------------------

fn canon_esc_paren(sink: &mut dyn PrintSink, cmd: u8, payload: &[u8]) -> Result<(), &'static str> {
    let len = (payload.len() as u16).to_le_bytes();
    sink.write_all(&[0x1B, 0x28, cmd, len[0], len[1]])?;
    if !payload.is_empty() {
        sink.write_all(payload)?;
    }
    Ok(())
}

fn canon_start_job(sink: &mut dyn PrintSink) -> Result<(), &'static str> {
    sink.write_all(CANON_IVEC_START)
}

fn canon_start_page(sink: &mut dyn PrintSink, first_page: bool, mono: bool) -> Result<(), &'static str> {
    if first_page {
        // ESC [ K : printer reset
        sink.write_all(&[0x1B, 0x5B, 0x4B, 0x02, 0x00, 0x00, 0x0F])?;
    }
    // ESC ( b : PackBits compression ON
    canon_esc_paren(sink, b'b', &[0x01])?;
    // ESC ( q : page ID = 1
    canon_esc_paren(sink, b'q', &[0x01])?;
    // ESC ( d : 300 x 300 DPI (ydpi BE, xdpi BE)
    canon_esc_paren(sink, b'd', &[0x01, 0x2C, 0x01, 0x2C])?;

    // ESC ( t : extended 13-slot ink format (42 bytes = 3 header + 13 * 3)
    // Header: 0x80, 0x00, 0x01 (IP8500 / P200 300x300 flag)
    let mut esc_t = [0u8; 42];
    esc_t[0] = 0x80;
    esc_t[1] = 0x00;
    esc_t[2] = 0x01;
    if mono {
        // Slot 3 = K (1 bpp, 2 levels)
        esc_t[3 + 3 * 3] = 0x01;
        esc_t[3 + 3 * 3 + 2] = 0x02;
    } else {
        // Slots 0..3 = C, M, Y, K (1 bpp, 2 levels)
        for slot in 0..4 {
            esc_t[3 + slot * 3] = 0x01;
            esc_t[3 + slot * 3 + 2] = 0x02;
        }
    }
    canon_esc_paren(sink, b't', &esc_t)?;

    // ESC ( c : color mode (model_id=3 << 4 | mono_bit), plain paper (0x00), normal 300dpi quality (0x01)
    let color_byte = if mono { 0x31 } else { 0x30 };
    canon_esc_paren(sink, b'c', &[color_byte, 0x00, 0x01])?;

    // ESC ( p : extended A4 page margins (46 bytes, 1/600" coordinates matching Canon Windows driver)
    let mut esc_p = [0u8; 46];
    let put16 = |buf: &mut [u8], off: usize, v: u16| {
        let b = v.to_be_bytes();
        buf[off] = b[0];
        buf[off + 1] = b[1];
    };
    let put32 = |buf: &mut [u8], off: usize, v: u32| {
        let b = v.to_be_bytes();
        buf[off..off + 4].copy_from_slice(&b);
    };
    put16(&mut esc_p, 0, 655); // printable_length = (786 + 1) * 5 / 6
    put16(&mut esc_p, 4, 480); // printable_width  = (575 + 1) * 5 / 6
    put16(&mut esc_p, 12, 600); // unit = 600 (1/600 inch)
    put32(&mut esc_p, 14, 83); // area_right = 10 pt
    put32(&mut esc_p, 18, 75); // area_top   = 9 pt
    put32(&mut esc_p, 22, 4791); // area_width  = 575 pt
    put32(&mut esc_p, 26, 6550); // area_length = 786 pt
    put32(&mut esc_p, 30, 0); // paper_right
    put32(&mut esc_p, 34, 0); // paper_top
    put32(&mut esc_p, 38, 4961); // A4 exact paper_width  (210 mm @ 600 dpi)
    put32(&mut esc_p, 42, 7016); // A4 exact paper_length (297 mm @ 600 dpi)
    canon_esc_paren(sink, b'p', &esc_p)?;

    // ESC ( P : A4 (0x03), plain paper (0x00), portrait (01 00), bordered (01), rear tray (00)
    canon_esc_paren(sink, b'P', &[0x00, 0x03, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00])?;

    // ESC ( T : cartridge select (03 04 04 = both PG-47 & CL-57; 03 02 02 = PG-47 black only)
    let cart = if mono { [0x03, 0x02, 0x02] } else { [0x03, 0x04, 0x04] };
    canon_esc_paren(sink, b'T', &cart)?;

    // ESC ( l : rear tray (model_id=3 << 4 | 4 = 0x34), plain paper (0x00), normal gap (0x00)
    canon_esc_paren(sink, b'l', &[0x34, 0x00, 0x00])?;

    // ESC ( v : portrait orientation (0x00)
    canon_esc_paren(sink, b'v', &[0x00])?;

    // ESC ( I / J / L : multi-line raster (8 lines per block, channel order CMYK or K)
    canon_esc_paren(sink, b'I', &[0x01])?;
    canon_esc_paren(sink, b'J', &[BAND_H as u8])?;
    if mono {
        canon_esc_paren(sink, b'L', b"K")?;
    } else {
        canon_esc_paren(sink, b'L', b"CMYK")?;
    }
    Ok(())
}

fn canon_emit_band(sink: &mut dyn PrintSink, mono: bool, planes: &[Vec<u8>; 4], comp: &mut Vec<u8>) -> Result<(), &'static str> {
    let channels: &[usize] = if mono { &[3] } else { &[0, 1, 2, 3] };
    for &ch in channels {
        comp.clear();
        let plane = &planes[ch];
        for ry in 0..BAND_H {
            let row = &plane[ry * ROW_BYTES..(ry + 1) * ROW_BYTES];
            packbits_encode(row, comp);
            comp.push(0x80); // Mandatory end-of-line marker in ESC ( F multi-raster
        }
        canon_esc_paren(sink, b'F', comp)?;
    }
    Ok(())
}

fn canon_end_page(sink: &mut dyn PrintSink) -> Result<(), &'static str> {
    sink.write_all(&[0x0C])?; // Form Feed (eject page)
    canon_esc_paren(sink, b'b', &[0x00]) // Compression OFF
}

fn canon_end_job(sink: &mut dyn PrintSink) -> Result<(), &'static str> {
    sink.write_all(&[0x1B, 0x40])?; // ESC @
    sink.write_all(CANON_IVEC_END)?;
    sink.flush()
}

// ---- PCL 3 fallback encoder (300 DPI monochrome raster) --------------------

fn pcl_start_page(sink: &mut dyn PrintSink, first_page: bool) -> Result<(), &'static str> {
    if first_page {
        sink.write_all(b"\x1BE\x1B&l26A\x1B&l0O")?; // Reset, A4, Portrait
    }
    sink.write_all(b"\x1B*t300R\x1B*r1A") // 300 DPI, Start raster at left margin
}

fn pcl_emit_band(sink: &mut dyn PrintSink, k_plane: &[u8]) -> Result<(), &'static str> {
    for ry in 0..BAND_H {
        let row = &k_plane[ry * ROW_BYTES..(ry + 1) * ROW_BYTES];
        // Trim trailing zero bytes for compact PCL transfers
        let mut end = row.len();
        while end > 0 && row[end - 1] == 0 {
            end -= 1;
        }
        let hdr = format!("\x1B*b{}W", end);
        sink.write_all(hdr.as_bytes())?;
        if end > 0 {
            sink.write_all(&row[..end])?;
        }
    }
    Ok(())
}

fn pcl_end_page(sink: &mut dyn PrintSink) -> Result<(), &'static str> {
    sink.write_all(b"\x1B*rB\x0C")
}

fn pcl_end_job(sink: &mut dyn PrintSink) -> Result<(), &'static str> {
    sink.write_all(b"\x1BE")?;
    sink.flush()
}

// ---- 300 DPI banded text drawing helper ------------------------------------

/// Draw crisp high-DPI text into a banded `Canvas`.
/// Uses the kernel's loaded TrueType UI/mono font when available (up to 180 px),
/// falling back to clean integer-scaled Noto Sans Mono bitmap glyphs when no
/// TrueType font is loaded (e.g. early boot or minimal disk image).
fn draw_hires_text(c: &mut Canvas<'_>, x: i32, y: i32, px: u32, bold: bool, mono_face: bool, text: &str, color: Color) {
    let est_h = (px as i32 * 3 / 2).max(24);
    if !c.rows_visible(y - 4, est_h + 8) {
        return;
    }
    let face = if mono_face {
        crate::font::mono().map(|(id, _)| id).or_else(|| crate::font::for_style(bold, false).map(|(id, _)| id))
    } else {
        crate::font::for_style(bold, false).map(|(id, _)| id)
    };
    if let Some(id) = face {
        let px_clamped = px.clamp(12, crate::font::MAX_PX);
        let (placed, _) = crate::font::layout(id, px_clamped, text, 0);
        let base = y + crate::font::ascent(id, px_clamped);
        for (gx, glyph) in placed {
            let x0 = x + gx + glyph.left as i32;
            let y0 = base - glyph.top as i32;
            let gw = glyph.w as usize;
            let gh = glyph.h as usize;
            if !c.rows_visible(y0, gh as i32) {
                continue;
            }
            for row in 0..gh {
                let py = y0 + row as i32;
                if py < c.y0 as i32 || py >= c.y1 as i32 {
                    continue;
                }
                for col in 0..gw {
                    let cov = glyph.cov[row * gw + col];
                    if cov > 0 {
                        let px_x = x0 + col as i32;
                        if px_x >= 0 && (px_x as usize) < c.width {
                            c.blend(px_x as usize, py as usize, color, cov);
                        }
                    }
                }
            }
        }
        return;
    }
    // Fallback: integer-scaled Noto Sans Mono Size24 bitmap font
    let scale = (px / 22).max(1) as i32;
    let weight = if bold { FontWeight::Bold } else { FontWeight::Regular };
    let mut cx = x;
    for ch in text.chars() {
        if let Some(r) = get_raster(ch, weight, RasterHeight::Size24).or_else(|| get_raster('?', weight, RasterHeight::Size24)) {
            let rw = r.width();
            let rh = r.height();
            for (gy, row) in r.raster().iter().enumerate() {
                let sy0 = y + gy as i32 * scale;
                if !c.rows_visible(sy0, scale) {
                    continue;
                }
                for (gx, &alpha) in row.iter().enumerate() {
                    if alpha > 24 {
                        for dy in 0..scale {
                            let py = sy0 + dy;
                            if py < c.y0 as i32 || py >= c.y1 as i32 {
                                continue;
                            }
                            for dx in 0..scale {
                                let px_x = cx + gx as i32 * scale + dx;
                                if px_x >= 0 && (px_x as usize) < c.width {
                                    c.blend(px_x as usize, py as usize, color, alpha);
                                }
                            }
                        }
                    }
                }
            }
            cx += rw as i32 * scale;
            let _ = rh;
        } else {
            cx += 16 * scale;
        }
    }
}

// ---- Generic streaming page driver -----------------------------------------

fn stream_pages<F>(
    sink: &mut dyn PrintSink,
    driver: DriverKind,
    mono: bool,
    page_count: usize,
    mut render_band: F,
) -> Result<(), &'static str>
where
    F: FnMut(usize, &mut Canvas<'_>),
{
    let use_mono = mono || driver == DriverKind::Pcl3;
    match driver {
        DriverKind::CanonPixma => canon_start_job(sink)?,
        DriverKind::Pcl3 => {}
        DriverKind::RawText => return Err("driver teks mentah tidak mendukung raster; cetak berkas teks"),
    }

    let mut band_rgb = vec![0x00FF_FFFFu32; PAGE_W * BAND_H];
    let mut planes = [Vec::new(), Vec::new(), Vec::new(), Vec::new()];
    let mut comp = Vec::with_capacity(ROW_BYTES * BAND_H * 2);

    for page in 0..page_count {
        match driver {
            DriverKind::CanonPixma => canon_start_page(sink, page == 0, use_mono)?,
            DriverKind::Pcl3 => pcl_start_page(sink, page == 0)?,
            DriverKind::RawText => unreachable!(),
        }
        let mut dither = CmykDither::new(PAGE_W, use_mono);
        let mut y = 0usize;
        while y < PAGE_H {
            band_rgb.fill(0x00FF_FFFF);
            {
                let mut canvas = Canvas::band(&mut band_rgb, PAGE_W, PAGE_H, y, y + BAND_H);
                render_band(page, &mut canvas);
            }
            dither.dither_band(&band_rgb, &mut planes);
            match driver {
                DriverKind::CanonPixma => canon_emit_band(sink, use_mono, &planes, &mut comp)?,
                DriverKind::Pcl3 => pcl_emit_band(sink, &planes[3])?,
                DriverKind::RawText => unreachable!(),
            }
            y += BAND_H;
        }
        match driver {
            DriverKind::CanonPixma => canon_end_page(sink)?,
            DriverKind::Pcl3 => pcl_end_page(sink)?,
            DriverKind::RawText => unreachable!(),
        }
    }

    match driver {
        DriverKind::CanonPixma => canon_end_job(sink),
        DriverKind::Pcl3 => pcl_end_job(sink),
        DriverKind::RawText => unreachable!(),
    }
}

// ---- Test Page Renderer (300 DPI A4) ---------------------------------------

pub fn print_test_page_to_sink(
    sink: &mut dyn PrintSink,
    driver: DriverKind,
    mono: bool,
    printer_name: &str,
    vid_pid: &str,
    device_id: &str,
) -> Result<(), &'static str> {
    if driver == DriverKind::RawText {
        let txt = format!(
            "========================================\r\n\
             Buitenzorg OS {} - Halaman Uji Printer\r\n\
             Printer : {}\r\n\
             USB ID  : {}\r\n\
             Driver  : {}\r\n\
             IEEE1284: {}\r\n\
             ========================================\r\n\
             ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789\r\n\
             abcdefghijklmnopqrstuvwxyz !@#$%^&*()\r\n\
             Kebun Raya Bogor - Ujicoba cetak berhasil.\r\n\x0C",
            crate::shell::VERSION,
            printer_name,
            vid_pid,
            driver.label(),
            if device_id.is_empty() { "-" } else { device_id }
        );
        sink.write_all(txt.as_bytes())?;
        return sink.flush();
    }

    let mode_label = if mono || driver == DriverKind::Pcl3 {
        "Hitam-putih (Mono K)"
    } else {
        "Warna penuh (CMYK 300 DPI)"
    };
    let title = format!("Buitenzorg OS {}", crate::shell::VERSION);
    let info_lines = [
        format!("Printer   : {}", printer_name),
        format!("USB ID    : {}", vid_pid),
        format!("Driver    : {}", driver.label()),
        format!("Mode      : {}  |  Kertas: A4 (210 x 297 mm)", mode_label),
        format!("IEEE 1284 : {}", if device_id.is_empty() { "(tidak dilaporkan)" } else { device_id }),
    ];

    stream_pages(sink, driver, mono, 1, |_page, c| {
        let kebun = rgb(0x2B, 0x6F, 0x52);
        let dark = rgb(0x11, 0x11, 0x11);
        let muted = rgb(0x4A, 0x4A, 0x4A);
        let border = rgb(0xB8, 0xC6, 0xBE);
        let light_bg = rgb(0xF3, 0xF7, 0xF4);

        // Outer alignment frame & corner crop marks (verifies A4 margins on real paper)
        c.rect_outline(40, 40, PAGE_W as i32 - 80, PAGE_H as i32 - 80, 3, border);
        for &(cx, cy) in &[(72, 72), (PAGE_W as i32 - 72, 72), (72, PAGE_H as i32 - 72), (PAGE_W as i32 - 72, PAGE_H as i32 - 72)] {
            c.fill_rect(cx - 24, cy - 2, 48, 4, dark);
            c.fill_rect(cx - 2, cy - 24, 4, 48, dark);
        }

        // Top banner
        c.fill_rect(100, 110, PAGE_W as i32 - 200, 210, kebun);
        draw_hires_text(c, 150, 148, 86, true, false, &title, rgb(0xFF, 0xFF, 0xFF));
        draw_hires_text(c, 150, 245, 42, false, false, "Halaman Uji Cetak USB  --  300 x 300 DPI", rgb(0xE2, 0xF2, 0xEA));

        // Printer metadata card
        c.fill_rect(100, 370, PAGE_W as i32 - 200, 340, light_bg);
        c.rect_outline(100, 370, PAGE_W as i32 - 200, 340, 3, border);
        draw_hires_text(c, 140, 398, 44, true, false, "Informasi Perangkat", kebun);
        for (i, line) in info_lines.iter().enumerate() {
            draw_hires_text(c, 140, 464 + i as i32 * 44, 34, false, true, line, dark);
        }

        // Typography & sharpness section
        draw_hires_text(c, 100, 780, 46, true, false, "Uji Ketajaman Teks & Tipografi", dark);
        c.fill_rect(100, 842, PAGE_W as i32 - 200, 3, kebun);
        draw_hires_text(c, 100, 875, 52, true, false, "Kebun Raya Bogor, 1817 -- Buitenzorg OS", dark);
        draw_hires_text(c, 100, 955, 38, false, false, "Rusa tutul melompati pagar kebun di pagi hari yang cerah.", dark);
        draw_hires_text(c, 100, 1015, 38, false, false, "The quick brown fox jumps over the lazy dog. 0123456789", dark);
        draw_hires_text(c, 100, 1080, 34, false, true, "fn main() { cetak!(\"Canon PIXMA E410 via USB xHCI OK\"); }", muted);
        draw_hires_text(c, 100, 1135, 28, false, true, "Teks kecil 7 pt: ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz !@#$%^&*()_+-=[]{}", dark);

        // CMYK + RGB nozzle & color test bars
        draw_hires_text(c, 100, 1260, 46, true, false, "Uji Warna CMYK & Nozzle Printhead", dark);
        c.fill_rect(100, 1322, PAGE_W as i32 - 200, 3, kebun);

        let swatches: [(&str, Color); 7] = [
            ("CYAN", rgb(0x00, 0xAE, 0xEF)),
            ("MAGENTA", rgb(0xEC, 0x00, 0x8C)),
            ("YELLOW", rgb(0xFF, 0xF2, 0x00)),
            ("BLACK", rgb(0x00, 0x00, 0x00)),
            ("RED", rgb(0xE0, 0x20, 0x20)),
            ("GREEN", rgb(0x1E, 0x9E, 0x48)),
            ("BLUE", rgb(0x1A, 0x56, 0xD6)),
        ];
        let sw_w = 285;
        let sw_gap = 33;
        for (i, &(label, col)) in swatches.iter().enumerate() {
            let sx = 100 + i as i32 * (sw_w + sw_gap);
            c.fill_rect(sx, 1365, sw_w, 260, col);
            c.rect_outline(sx, 1365, sw_w, 260, 3, dark);
            draw_hires_text(c, sx + 12, 1645, 30, true, true, label, dark);
        }

        // 8-step grayscale & dithering ramp
        draw_hires_text(c, 100, 1745, 42, true, false, "Uji Gradasi Abu-abu & Floyd-Steinberg Dithering", dark);
        let step_w = (PAGE_W as i32 - 200) / 8;
        for s in 0..8 {
            let g = (255 - s * 36).max(0) as u8;
            let sx = 100 + s * step_w;
            c.fill_rect(sx, 1810, step_w, 160, rgb(g, g, g));
            c.rect_outline(sx, 1810, step_w, 160, 2, dark);
            let pct = format!("{}%", (s * 100) / 7);
            draw_hires_text(c, sx + 24, 1985, 28, false, true, &pct, dark);
        }

        // Fine grid & geometric line alignment test (detects horizontal/vertical banding)
        draw_hires_text(c, 100, 2090, 42, true, false, "Uji Presisi Garis & Kalibrasi", dark);
        c.rect_outline(100, 2155, PAGE_W as i32 - 200, 480, 3, dark);
        for gx in (100..=PAGE_W as i32 - 100).step_by(110) {
            c.fill_rect(gx, 2155, 2, 480, rgb(0x80, 0x80, 0x80));
        }
        for gy in (2155..=2635).step_by(80) {
            c.fill_rect(100, gy, PAGE_W as i32 - 200, 2, rgb(0x80, 0x80, 0x80));
        }
        c.ellipse(PAGE_W as i32 / 2 - 180, 2215, 360, 360, kebun, false);
        c.ellipse(PAGE_W as i32 / 2 - 110, 2285, 220, 220, dark, false);
        c.fill_rect(PAGE_W as i32 / 2 - 40, 2393, 80, 4, dark);
        c.fill_rect(PAGE_W as i32 / 2 - 2, 2355, 4, 80, dark);

        // Footer
        c.fill_rect(100, PAGE_H as i32 - 220, PAGE_W as i32 - 200, 3, border);
        draw_hires_text(
            c,
            100,
            PAGE_H as i32 - 190,
            32,
            false,
            false,
            "Dicetak langsung oleh kernel Buitenzorg OS melalui USB Printer Class (xHCI Bulk OUT).",
            muted,
        );
        draw_hires_text(
            c,
            100,
            PAGE_H as i32 - 140,
            28,
            false,
            true,
            "Perintah: printer | print test [--mono] | print <berkas.txt|.png|.bmp>",
            muted,
        );
    })
}

// ---- Text Document Renderer (word-wrapped multi-page A4) -------------------

fn wrap_text_lines(text: &str, max_cols: usize) -> Vec<String> {
    let mut out = Vec::new();
    for raw_line in text.split('\n') {
        let line = raw_line.trim_end_matches('\r');
        // Expand tabs to 4 spaces
        let mut expanded = String::with_capacity(line.len());
        for ch in line.chars() {
            if ch == '\t' {
                let pad = 4 - (expanded.chars().count() % 4);
                for _ in 0..pad {
                    expanded.push(' ');
                }
            } else if ch >= ' ' {
                expanded.push(ch);
            }
        }
        if expanded.is_empty() {
            out.push(String::new());
            continue;
        }
        let chars: Vec<char> = expanded.chars().collect();
        let mut start = 0usize;
        while start < chars.len() {
            let end = (start + max_cols).min(chars.len());
            if end == chars.len() {
                out.push(chars[start..end].iter().collect());
                break;
            }
            // Prefer breaking on whitespace
            let mut split = end;
            for j in (start + 1..end).rev() {
                if chars[j] == ' ' {
                    split = j;
                    break;
                }
            }
            if split == start {
                split = end;
            }
            out.push(chars[start..split].iter().collect());
            start = split;
            while start < chars.len() && chars[start] == ' ' {
                start += 1;
            }
        }
    }
    if out.is_empty() {
        out.push(String::new());
    }
    out
}

pub fn print_text_to_sink(
    sink: &mut dyn PrintSink,
    driver: DriverKind,
    mono: bool,
    title: &str,
    text: &str,
) -> Result<usize, &'static str> {
    if driver == DriverKind::RawText {
        for line in text.split('\n') {
            sink.write_all(line.trim_end_matches('\r').as_bytes())?;
            sink.write_all(b"\r\n")?;
        }
        sink.write_all(&[0x0C])?;
        sink.flush()?;
        return Ok(1);
    }

    let lines = wrap_text_lines(text, 82);
    const LINES_PER_PAGE: usize = 56;
    let pages = lines.len().div_ceil(LINES_PER_PAGE).max(1);
    let title_owned = String::from(title);

    stream_pages(sink, driver, mono, pages, |page, c| {
        let dark = rgb(0x11, 0x11, 0x11);
        let muted = rgb(0x55, 0x55, 0x55);
        let rule = rgb(0xCC, 0xCC, 0xCC);
        // Header
        let page_lbl = format!("Hal. {}/{}", page + 1, pages);
        draw_hires_text(c, 120, 80, 32, true, false, &title_owned, muted);
        draw_hires_text(c, PAGE_W as i32 - 300, 80, 32, false, true, &page_lbl, muted);
        c.fill_rect(120, 130, PAGE_W as i32 - 240, 2, rule);

        let first = page * LINES_PER_PAGE;
        let last = (first + LINES_PER_PAGE).min(lines.len());
        for (i, line) in lines[first..last].iter().enumerate() {
            let y = 165 + i as i32 * 52;
            if !line.is_empty() {
                draw_hires_text(c, 120, y, 38, false, true, line, dark);
            }
        }
    })?;
    Ok(pages)
}

// ---- Image Decoding (PNG + 24/32-bit BMP) & 300 DPI Scaled Printing --------

struct DecodedImage {
    w: usize,
    h: usize,
    px: Vec<u32>, // 0xAARRGGBB
}

fn decode_bmp(data: &[u8]) -> Option<DecodedImage> {
    if data.len() < 54 || &data[0..2] != b"BM" {
        return None;
    }
    let off = u32::from_le_bytes([data[10], data[11], data[12], data[13]]) as usize;
    let w_i = i32::from_le_bytes([data[18], data[19], data[20], data[21]]);
    let h_i = i32::from_le_bytes([data[22], data[23], data[24], data[25]]);
    let bpp = u16::from_le_bytes([data[28], data[29]]);
    let comp = u32::from_le_bytes([data[30], data[31], data[32], data[33]]);
    if comp != 0 || (bpp != 24 && bpp != 32) || w_i <= 0 || h_i == 0 {
        return None;
    }
    let w = w_i as usize;
    let h = h_i.unsigned_abs() as usize;
    if w > 2048 || h > 2048 {
        return None;
    }
    let top_down = h_i < 0;
    let bpp_bytes = (bpp / 8) as usize;
    let stride = (w * bpp_bytes).div_ceil(4) * 4;
    if off.checked_add(stride.checked_mul(h)?)? > data.len() {
        return None;
    }
    let mut px = vec![0xFFFF_FFFFu32; w * h];
    for y in 0..h {
        let src_y = if top_down { y } else { h - 1 - y };
        let row = &data[off + src_y * stride..off + (src_y + 1) * stride];
        for x in 0..w {
            let p = x * bpp_bytes;
            let b = row[p] as u32;
            let g = row[p + 1] as u32;
            let r = row[p + 2] as u32;
            let a = if bpp_bytes == 4 { row[p + 3] as u32 } else { 0xFF };
            px[y * w + x] = (a << 24) | (r << 16) | (g << 8) | b;
        }
    }
    Some(DecodedImage { w, h, px })
}

fn decode_image(data: &[u8]) -> Option<DecodedImage> {
    if data.starts_with(b"\x89PNG\r\n\x1a\n") {
        let p = crate::png::decode(data)?;
        return Some(DecodedImage { w: p.w, h: p.h, px: p.px });
    }
    if data.starts_with(b"BM") {
        return decode_bmp(data);
    }
    None
}

fn print_image_to_sink(
    sink: &mut dyn PrintSink,
    driver: DriverKind,
    mono: bool,
    img: &DecodedImage,
) -> Result<(), &'static str> {
    let margin = 120usize;
    let max_w = PAGE_W - margin * 2;
    let max_h = PAGE_H - margin * 2;
    // Fit aspect-ratio cleanly into A4 printable area
    let (dst_w, dst_h) = if img.w * max_h >= img.h * max_w {
        let dw = max_w;
        let dh = (img.h * max_w / img.w).max(1);
        (dw, dh)
    } else {
        let dh = max_h;
        let dw = (img.w * max_h / img.h).max(1);
        (dw, dh)
    };
    let ox = (PAGE_W - dst_w) / 2;
    let oy = (PAGE_H - dst_h) / 2;

    stream_pages(sink, driver, mono, 1, |_page, c| {
        for py in c.y0..c.y1 {
            if py < oy || py >= oy + dst_h {
                continue;
            }
            let dy = py - oy;
            let sy = (dy * img.h) / dst_h;
            let row_off = sy * img.w;
            for dx in 0..dst_w {
                let sx = (dx * img.w) / dst_w;
                let argb = img.px[row_off + sx];
                let a = (argb >> 24) & 0xFF;
                let col = if a == 255 {
                    argb & 0x00FF_FFFF
                } else {
                    // Composite transparent pixels over white paper
                    let r = (((argb >> 16) & 0xFF) * a + 255 * (255 - a)) / 255;
                    let g = (((argb >> 8) & 0xFF) * a + 255 * (255 - a)) / 255;
                    let b = ((argb & 0xFF) * a + 255 * (255 - a)) / 255;
                    (r << 16) | (g << 8) | b
                };
                c.put(ox + dx, py, col);
            }
        }
    })
}

// ---- High-level shell commands (`printer`, `print`, `cetak`) ---------------

/// `printer` command: list printers, status, reset, or `--raw` for Pengaturan UI.
pub fn printer_command(args: &[&str]) -> Vec<String> {
    let list = crate::usb::printers();
    if args.first().copied() == Some("--raw") {
        let mut out = Vec::new();
        for (i, p) in list.iter().enumerate() {
            let name = friendly_name(p.vid, p.pid, &p.device_id);
            let drv = detect_driver(p.vid, p.pid, &p.device_id);
            let (st_code, st_text) = match crate::usb::printer_status(i) {
                Ok(b) => {
                    let (c, t, _, _, _) = decode_port_status(b);
                    (c, t)
                }
                Err(_) => ("unknown", "Status tidak terbaca"),
            };
            let id_clean = p.device_id.replace('\t', " ").replace('\n', " ");
            out.push(format!(
                "@p\t{}\t{}\t{:04X}:{:04X}\t{}\t{}\t{}\t{}",
                i,
                name,
                p.vid,
                p.pid,
                drv.label(),
                st_code,
                st_text,
                if id_clean.is_empty() { "-" } else { &id_clean }
            ));
        }
        return out;
    }

    match args.first().copied() {
        Some("help" | "-h" | "--help") => vec![
            String::from("printer              -- daftar printer USB yang terhubung + status"),
            String::from("printer status [N]   -- baca status kertas/galat printer ke-N"),
            String::from("printer reset [N]    -- kirim USB SOFT_RESET ke printer ke-N"),
            String::from("print test [--mono]  -- cetak halaman uji 300 DPI (warna / hitam-putih)"),
            String::from("print <BERKAS> [--mono] -- cetak berkas teks (.txt/.md) atau gambar (.png/.bmp)"),
            String::from("print --text \"...\"   -- cetak teks langsung"),
            String::from("print --raw <BERKAS> -- kirim data mentah ke Bulk OUT printer"),
        ],
        Some("reset") => {
            let idx = args.get(1).and_then(|s| s.parse::<usize>().ok()).unwrap_or(0);
            if idx >= list.len() {
                return vec![String::from("printer: tidak ada printer USB yang terhubung.")];
            }
            match crate::usb::printer_reset(idx) {
                Ok(()) => vec![format!("printer #{}: USB SOFT_RESET terkirim.", idx)],
                Err(e) => vec![format!("printer #{}: reset gagal ({}).", idx, e)],
            }
        }
        Some("status") => {
            let idx = args.get(1).and_then(|s| s.parse::<usize>().ok()).unwrap_or(0);
            let Some(p) = list.get(idx) else {
                return vec![String::from("printer: tidak ada printer USB yang terhubung.")];
            };
            let name = friendly_name(p.vid, p.pid, &p.device_id);
            match crate::usb::printer_status(idx) {
                Ok(b) => {
                    let (_, label, sel, empty, err) = decode_port_status(b);
                    let proto = match p.protocol {
                        2 => "bidi",
                        3 => "1284.4",
                        _ => "unidir",
                    };
                    vec![format!(
                        "#{} {} ({:04X}:{:04X}, {}): {} [byte={:#04x}, online={}, kertas_habis={}, galat={}]",
                        idx, name, p.vid, p.pid, proto, label, b, sel, empty, err
                    )]
                }
                Err(e) => vec![format!("#{} {}: tidak bisa membaca status ({})", idx, name, e)],
            }
        }
        _ => {
            if list.is_empty() {
                return vec![
                    String::from("Tidak ada printer USB terdeteksi."),
                    String::from("Colokkan printer (mis. Canon PIXMA E410) lewat USB lalu jalankan `printer` atau `lsusb`."),
                ];
            }
            let mut out = vec![format!("{} printer USB terhubung:", list.len())];
            for (i, p) in list.iter().enumerate() {
                let name = friendly_name(p.vid, p.pid, &p.device_id);
                let drv = detect_driver(p.vid, p.pid, &p.device_id);
                let st = match crate::usb::printer_status(i) {
                    Ok(b) => decode_port_status(b).1,
                    Err(_) => "terhubung",
                };
                out.push(format!("  [{}] {}  ({:04X}:{:04X})  driver: {}  status: {}", i, name, p.vid, p.pid, drv.label(), st));
                if !p.device_id.is_empty() {
                    out.push(format!("      IEEE 1284: {}", p.device_id));
                }
            }
            out
        }
    }
}

/// `print` / `cetak` command.
pub fn print_command(args: &[&str]) -> Vec<String> {
    if args.is_empty() || matches!(args[0], "help" | "-h" | "--help") {
        return printer_command(&["help"]);
    }

    let mut mono = false;
    let mut prn_idx = 0usize;
    let mut dump_path: Option<&str> = None;
    let mut raw_mode = false;
    let mut inline_text: Option<String> = None;
    let mut positional: Vec<&str> = Vec::new();

    let mut i = 0;
    while i < args.len() {
        match args[i] {
            "--mono" | "-m" | "--bw" => mono = true,
            "--color" | "--warna" => mono = false,
            "--raw" => raw_mode = true,
            "--printer" | "-p" if i + 1 < args.len() => {
                if let Ok(n) = args[i + 1].parse::<usize>() {
                    prn_idx = n;
                }
                i += 1;
            }
            "--dump" if i + 1 < args.len() => {
                dump_path = Some(args[i + 1]);
                i += 1;
            }
            "--text" | "-t" if i + 1 < args.len() => {
                inline_text = Some(args[i + 1..].join(" "));
                break;
            }
            other => positional.push(other),
        }
        i += 1;
    }

    let list = crate::usb::printers();
    let (driver, name, vid_pid, dev_id) = if let Some(p) = list.get(prn_idx) {
        (
            detect_driver(p.vid, p.pid, &p.device_id),
            friendly_name(p.vid, p.pid, &p.device_id),
            format!("{:04X}:{:04X}", p.vid, p.pid),
            p.device_id.clone(),
        )
    } else if dump_path.is_some() {
        // Offline simulation dump targets Canon PIXMA E410 format
        (
            DriverKind::CanonPixma,
            String::from("Canon PIXMA E410 (dump)"),
            String::from("04A9:181E"),
            String::from("MFG:Canon;CMD:BJL,BJRaster3,BSCCe,IVEC;MDL:E410 series;CLS:PRINTER;"),
        )
    } else {
        return vec![
            String::from("print: tidak ada printer USB terhubung."),
            String::from("Hubungkan printer via USB (atau gunakan `--dump /disk/UJI.PRN` untuk menguji output)."),
        ];
    };

    // Raw binary passthrough (`print --raw FILE`)
    if raw_mode {
        let Some(&path) = positional.first() else {
            return vec![String::from("print --raw: sebutkan berkas yang akan dikirim.")];
        };
        let Ok(bytes) = crate::vfs::read(path) else {
            return vec![format!("print: berkas '{}' tidak ditemukan.", path)];
        };
        if let Some(dp) = dump_path {
            return match crate::vfs::write(dp, &bytes) {
                Ok(()) => vec![format!("Tersimpan {} byte mentah ke {}.", bytes.len(), dp)],
                Err(e) => vec![format!("Gagal menyimpan {}: {}", dp, e)],
            };
        }
        return match crate::usb::printer_write(prn_idx, &bytes) {
            Ok(n) => vec![format!("Terkirim {} byte mentah ke {} ({}).", n, name, vid_pid)],
            Err(e) => vec![format!("Gagal mengirim ke {}: {}", name, e)],
        };
    }

    // Inline text (`print --text "Halo dunia"`)
    if let Some(txt) = inline_text {
        return run_sink(dump_path, prn_idx, &name, |sink| {
            let pages = print_text_to_sink(sink, driver, mono, "Catatan Cepat", &txt)?;
            Ok(format!("Mencetak teks ({} halaman, {}) ke {}.", pages, if mono { "mono" } else { "warna" }, name))
        });
    }

    let Some(&target) = positional.first() else {
        return printer_command(&["help"]);
    };

    if matches!(target, "test" | "uji" | "testpage") {
        return run_sink(dump_path, prn_idx, &name, |sink| {
            print_test_page_to_sink(sink, driver, mono, &name, &vid_pid, &dev_id)?;
            Ok(format!(
                "Halaman uji terkirim ke {} ({}, {}).",
                name,
                driver.label(),
                if mono { "hitam-putih" } else { "warna CMYK" }
            ))
        });
    }

    // Print file (auto-detect PNG/BMP image vs plain text)
    let Ok(bytes) = crate::vfs::read(target) else {
        return vec![format!("print: berkas '{}' tidak dapat dibaca.", target)];
    };
    if let Some(img) = decode_image(&bytes) {
        if driver == DriverKind::RawText {
            return vec![format!("print: printer {} hanya mendukung teks mentah, bukan gambar.", name)];
        }
        return run_sink(dump_path, prn_idx, &name, |sink| {
            print_image_to_sink(sink, driver, mono, &img)?;
            Ok(format!(
                "Gambar {} ({}x{} px, {}) terkirim ke {}.",
                target,
                img.w,
                img.h,
                if mono { "mono" } else { "warna" },
                name
            ))
        });
    }
    let text = String::from_utf8_lossy(&bytes).into_owned();
    run_sink(dump_path, prn_idx, &name, |sink| {
        let pages = print_text_to_sink(sink, driver, mono, target, &text)?;
        Ok(format!(
            "Dokumen {} ({} halaman, {}) terkirim ke {}.",
            target,
            pages,
            if mono { "mono" } else { "warna" },
            name
        ))
    })
}

fn run_sink<F>(dump_path: Option<&str>, prn_idx: usize, name: &str, job: F) -> Vec<String>
where
    F: FnOnce(&mut dyn PrintSink) -> Result<String, &'static str>,
{
    if let Some(dp) = dump_path {
        let mut sink = VecSink::new();
        return match job(&mut sink) {
            Ok(msg) => match crate::vfs::write(dp, &sink.bytes) {
                Ok(()) => vec![format!("{} ({} KiB disimpan ke {})", msg, sink.bytes.len().div_ceil(1024), dp)],
                Err(e) => vec![format!("Gagal menulis {}: {}", dp, e)],
            },
            Err(e) => vec![format!("Gagal merender halaman cetak: {}", e)],
        };
    }
    let mut sink = UsbSink::new(prn_idx);
    match job(&mut sink) {
        Ok(msg) => vec![format!("{} ({} KiB terkirim via USB)", msg, sink.written.div_ceil(1024))],
        Err(e) => vec![format!("Gagal mencetak ke {}: {}", name, e)],
    }
}

// ---- Kernel boot self-test (`MILESTONE: PRINTER OK`) -----------------------

fn bytes_contains(hay: &[u8], needle: &[u8]) -> bool {
    !needle.is_empty() && hay.windows(needle.len()).any(|w| w == needle)
}

pub fn self_test() -> bool {
    // 1. IEEE 1284 Device ID parsing & Canon PIXMA E410 recognition
    let e410_id = "MFG:Canon;CMD:BJL,BJRaster3,BSCCe,IVEC,IVECPLI;SOJ:TXT01;MDL:E410 series;CLS:PRINTER;DES:Canon E410 series;";
    let info = parse_device_id(e410_id);
    if info.mfg != "Canon" || info.model != "E410 series" || !info.cmd.contains("BJRaster3") {
        crate::println!("[printer] FAIL: IEEE 1284 parser mismatch");
        return false;
    }
    if detect_driver(0x04A9, 0x181E, e410_id) != DriverKind::CanonPixma {
        crate::println!("[printer] FAIL: Canon PIXMA E410 driver detection");
        return false;
    }
    if friendly_name(0x04A9, 0x181E, e410_id) != "Canon PIXMA E410" {
        crate::println!("[printer] FAIL: Canon PIXMA E410 friendly name");
        return false;
    }
    if detect_driver(0x03F0, 0x1234, "MFG:HP;CMD:PCL3GUI;MDL:DeskJet;") != DriverKind::Pcl3 {
        crate::println!("[printer] FAIL: PCL3 detection");
        return false;
    }
    if detect_driver(0x1234, 0x5678, "MFG:Generic;MDL:Thermal;") != DriverKind::RawText {
        crate::println!("[printer] FAIL: RawText fallback detection");
        return false;
    }

    // 2. USB Port status decoding
    if decode_port_status(0x18).0 != "ready" || decode_port_status(0x38).0 != "paper_empty" || decode_port_status(0x10).0 != "error" {
        crate::println!("[printer] FAIL: port status decode");
        return false;
    }

    // 3. TIFF PackBits compression & round-trip (including literal 0x80 pixel byte!)
    let mut sample = vec![0u8; ROW_BYTES];
    sample[0] = 0xAA;
    sample[1] = 0x55;
    sample[2] = 0x80; // MSB-only pixel byte must round-trip cleanly without premature EOL
    for b in &mut sample[10..45] {
        *b = 0xFF;
    }
    sample[299] = 0x01;
    let mut enc = Vec::new();
    packbits_encode(&sample, &mut enc);
    enc.push(0x80); // Canon EOL marker
    if packbits_decode(&enc) != sample {
        crate::println!("[printer] FAIL: PackBits round-trip mismatch");
        return false;
    }
    let zeros = vec![0u8; ROW_BYTES];
    let mut zenc = Vec::new();
    packbits_encode(&zeros, &mut zenc);
    if !zenc.is_empty() {
        crate::println!("[printer] FAIL: all-zero PackBits row should be empty");
        return false;
    }

    // 4. Canon PIXMA E410 wire format check (Color CMYK + Mono K)
    let mut color_sink = VecSink::new();
    if canon_start_job(&mut color_sink).is_err()
        || canon_start_page(&mut color_sink, true, false).is_err()
    {
        crate::println!("[printer] FAIL: canon color header");
        return false;
    }
    let mut dither = CmykDither::new(PAGE_W, false);
    let mut band = vec![0x00FF_FFFFu32; PAGE_W * BAND_H];
    // Paint a pure cyan pixel, magenta pixel, yellow pixel, black pixel
    band[0] = rgb(0x00, 0xFF, 0xFF);
    band[1] = rgb(0xFF, 0x00, 0xFF);
    band[2] = rgb(0xFF, 0xFF, 0x00);
    band[3] = rgb(0x00, 0x00, 0x00);
    let mut planes = [Vec::new(), Vec::new(), Vec::new(), Vec::new()];
    dither.dither_band(&band, &mut planes);
    let mut comp = Vec::new();
    if canon_emit_band(&mut color_sink, false, &planes, &mut comp).is_err()
        || canon_end_page(&mut color_sink).is_err()
        || canon_end_job(&mut color_sink).is_err()
    {
        crate::println!("[printer] FAIL: canon band/footer");
        return false;
    }
    let b = &color_sink.bytes;
    let has_ivec_start = bytes_contains(b, b"<ivec:operation>StartJob</ivec:operation>")
        && bytes_contains(b, b"<vcn:ijoperation>ModeShift</vcn:ijoperation>");
    let has_reset = bytes_contains(b, &[0x1B, 0x5B, 0x4B, 0x02, 0x00, 0x00, 0x0F]);
    let has_res = bytes_contains(b, &[0x1B, 0x28, b'd', 0x04, 0x00, 0x01, 0x2C, 0x01, 0x2C]);
    let has_esc_t = bytes_contains(b, &[0x1B, 0x28, b't', 0x2A, 0x00, 0x80, 0x00, 0x01, 0x01, 0x00, 0x02]);
    let has_esc_p = bytes_contains(b, &[0x1B, 0x28, b'p', 0x2E, 0x00, 0x02, 0x8F]);
    let has_esc_big_p = bytes_contains(b, &[0x1B, 0x28, b'P', 0x09, 0x00, 0x00, 0x03, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
    let has_cmyk = bytes_contains(b, &[0x1B, 0x28, b'L', 0x04, 0x00, b'C', b'M', b'Y', b'K']);
    let has_esc_f = bytes_contains(b, &[0x1B, 0x28, b'F']);
    let has_end = bytes_contains(b, &[0x0C, 0x1B, 0x28, b'b', 0x01, 0x00, 0x00, 0x1B, 0x40])
        && bytes_contains(b, b"<ivec:operation>EndJob</ivec:operation>");
    // Check CMYK separation: px 0 -> C bit7, px 1 -> M bit6, px 2 -> Y bit5, px 3 -> K bit4
    let sep_ok = (planes[0][0] & 0x80) != 0
        && (planes[1][0] & 0x40) != 0
        && (planes[2][0] & 0x20) != 0
        && (planes[3][0] & 0x10) != 0
        && (planes[0][0] & 0x10) == 0;
    if !(has_ivec_start && has_reset && has_res && has_esc_t && has_esc_p && has_esc_big_p && has_cmyk && has_esc_f && has_end && sep_ok) {
        crate::println!("[printer] FAIL: Canon PIXMA E410 wire sequence check");
        return false;
    }

    // 5. Mono K-only header check + RawText sink check
    let mut mono_sink = VecSink::new();
    let mono_ok = canon_start_page(&mut mono_sink, true, true).is_ok()
        && bytes_contains(&mono_sink.bytes, &[0x1B, 0x28, b'c', 0x03, 0x00, 0x31, 0x00, 0x01])
        && bytes_contains(&mono_sink.bytes, &[0x1B, 0x28, b'L', 0x01, 0x00, b'K']);
    let mut raw_sink = VecSink::new();
    let raw_ok = print_text_to_sink(&mut raw_sink, DriverKind::RawText, true, "uji", "Halo printer\nBaris 2").is_ok()
        && raw_sink.bytes.ends_with(b"\r\n\x0C");
    if !mono_ok || !raw_ok {
        crate::println!("[printer] FAIL: mono/raw stream check");
        return false;
    }

    crate::println!(
        "[kernel] MILESTONE: PRINTER OK (USB Printer Class 0x07/0x01 + Canon PIXMA E410 IVEC/BJRaster3 300 DPI CMYK/Mono + PCL3 + RawText; {} B color frame)",
        b.len()
    );
    true
}
