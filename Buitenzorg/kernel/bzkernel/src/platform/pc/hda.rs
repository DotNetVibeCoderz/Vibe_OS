//! Intel High Definition Audio (the sound of nearly every PC since 2004):
//! the controller (PCI class 04/03) and its codec, polled: output, and
//! recording from a microphone (or line in) through the first input stream.
//!
//! Codec commands go through the Immediate Command registers (no CORB/RIRB
//! rings). The driver walks the codec's widget graph from every output pin the
//! BIOS marked as connected (speaker, headphone, line out) back to a DAC,
//! selects that path, unmutes it at 0 dB, powers it up, turns on the external
//! amplifier (EAPD) and routes every DAC to one output stream: 48 kHz,
//! 16-bit stereo. Volume scales the samples.
//!
//! The stream DMA is cyclic -- it never stops by itself -- so a sound fills
//! part of the buffer, the rest is silence, and `poll` (the desktop loop)
//! stops the stream once the sound is over.
//!
//! Recording: the driver walks back from an input converter (ADC) through
//! mixers / selectors to an input pin whose default configuration says
//! microphone (else line in), selects and unmutes that path, enables the pin
//! (microphone bias 80 %) and binds the ADC to stream tag 2 on the first input
//! stream descriptor (cyclic, `IN_PAGES` pages, 48 kHz 16-bit stereo).
//! `capture_pump` copies the pages the link position has passed into the
//! capture queue `audio.rs` shares with AC'97.
//!
//! Jacks: output pins with presence detect are sensed every 250 ms from
//! `poll`; while a headphone is plugged in, the speaker pins' output is
//! turned off (as every laptop does), and back on when it is pulled. The
//! microphone preferred is a built-in one (a fixed pin, e.g. the Latitude
//! 7290's Realtek ALC256 digital array mic), then a jack with something in
//! it, then any connected one. `dump` lists the codec for `audio test`.

use alloc::string::String;
use alloc::vec::Vec;
use core::ptr::{read_volatile, write_volatile};
use core::sync::atomic::{AtomicU64, Ordering};
use spin::Mutex;

use crate::pci::PciDevice;

const GCAP: usize = 0x00;
const GCTL: usize = 0x08;
const STATESTS: usize = 0x0E;
const ICOI: usize = 0x60;
const ICII: usize = 0x64;
const ICIS: usize = 0x68;
const SD_CTL: usize = 0x00;
const SD_LPIB: usize = 0x04;
const SD_STS: usize = 0x03;
const SD_CBL: usize = 0x08;
const SD_LVI: usize = 0x0C;
const SD_FMT: usize = 0x12;
const SD_BDPL: usize = 0x18;
const SD_BDPU: usize = 0x1C;

/// 48 kHz, 16 bits, 2 channels (stream format and converter format alike).
const FORMAT: u16 = 0x0011;
const STREAM_TAG: u32 = 1;
const PAGES: usize = 16;
pub const FRAME_BYTES: usize = 4096;
/// The output pages as one ring, and how far ahead of the DMA the mixer's
/// audio is written while streaming: 80 ms (the whole ring would be 341 ms of
/// delay between a key press and its sound).
const RING: usize = PAGES * FRAME_BYTES;
const LEAD: usize = 48_000 * 4 * 80 / 1000;
/// Never write closer than this behind the link position: the controller's
/// FIFO has already fetched those bytes.
const GUARD: usize = 1024;
/// Silence before the first audio of a stream that starts (or starts
/// again after an underrun).
const START_PAD: usize = 48_000 * 4 * 20 / 1000;

const W_OUTPUT: u32 = 0;
const W_INPUT: u32 = 1;
const IN_TAG: u32 = 2;
const IN_PAGES: usize = 16;
const W_MIXER: u32 = 2;
const W_SELECTOR: u32 = 3;
const W_PIN: u32 = 4;

struct Hda {
    regs: *mut u8,
    sd: usize,
    codec: u32,
    bdl: (u64, *mut u8),
    pages: Vec<(u64, *mut u8)>,
    volume: u32,
    muted: bool,
    outputs: usize,
    running: bool,
    /// The mixer streams through the cyclic pages, seen as one ring of
    /// `RING` bytes: `wpos` = where the next mixed audio goes (at most `LEAD`
    /// bytes ahead of the link position), `zpos` = how far played audio has
    /// been cleared (so an underrun plays silence, not an old sound),
    /// `idle_since` = when the mixer last had data.
    streaming: bool,
    wpos: usize,
    zpos: usize,
    idle_since: u64,
    /// recording: the input stream descriptor (0 = none), its pages and BDL,
    /// the next page to copy, and the ADC (0 = no input path)
    isd: usize,
    in_bdl: (u64, *mut u8),
    in_pages: Vec<(u64, *mut u8)>,
    rpage: usize,
    adc: u32,
    capturing: bool,
    /// the audio function group, the output pins (nid, device: 0 line out,
    /// 1 speaker, 2 headphone) and the microphone pin chosen
    afg: u32,
    outs: Vec<(u32, u32)>,
    mic: u32,
    mic_kind: &'static str,
    /// a headphone is plugged in (speakers off); next jack check
    hp_in: Option<bool>,
    /// the kind of output pin chosen (None: by the headphone jack)
    route: Option<u32>,
    next_sense: u64,
    jack_changes: u32,
}

// The registers and DMA pages belong to this driver instance.
unsafe impl Send for Hda {}

static DEVICE: Mutex<Option<Hda>> = Mutex::new(None);

/// When the ring has to have been filled again, as a timestamp (0 = not
/// playing): the DMA goes round it by itself, so whatever is in it would
/// sound again and again for as long as nobody comes to clear it.
static FILL_BY: AtomicU64 = AtomicU64::new(0);
/// Times the timer had to silence the card.
pub static STALLS: AtomicU64 = AtomicU64::new(0);

/// The timer tick: silence instead of a repeated sound when `stream_pump`
/// has not been called in time (the desktop loop is stuck in something else).
/// The next call starts the stream again.
pub fn watchdog() {
    let by = FILL_BY.load(Ordering::Relaxed);
    if by == 0 || crate::arch::cpu::timestamp() <= by {
        return;
    }
    let Some(mut g) = DEVICE.try_lock() else { return };
    if let Some(h) = g.as_mut().filter(|h| h.running) {
        h.stop();
        h.streaming = false;
        STALLS.fetch_add(1, Ordering::Relaxed);
    }
}

impl Hda {
    fn r8(&self, o: usize) -> u8 {
        unsafe { read_volatile(self.regs.add(o)) }
    }
    fn w8(&self, o: usize, v: u8) {
        unsafe { write_volatile(self.regs.add(o), v) }
    }
    fn r16(&self, o: usize) -> u16 {
        unsafe { read_volatile(self.regs.add(o) as *const u16) }
    }
    fn w16(&self, o: usize, v: u16) {
        unsafe { write_volatile(self.regs.add(o) as *mut u16, v) }
    }
    fn r32(&self, o: usize) -> u32 {
        unsafe { read_volatile(self.regs.add(o) as *const u32) }
    }
    fn w32(&self, o: usize, v: u32) {
        unsafe { write_volatile(self.regs.add(o) as *mut u32, v) }
    }

    /// One codec verb through the Immediate Command interface.
    fn cmd(&self, nid: u32, verb: u32) -> Option<u32> {
        let word = self.codec << 28 | (nid & 0x7F) << 20 | (verb & 0xF_FFFF);
        for _ in 0..1_000_000 {
            if self.r16(ICIS) & 1 == 0 {
                break;
            }
            core::hint::spin_loop();
        }
        self.w16(ICIS, 0b10); // clear "result valid"
        self.w32(ICOI, word);
        self.w16(ICIS, 0b01); // busy: send it
        for _ in 0..1_000_000 {
            let s = self.r16(ICIS);
            if s & 0b11 == 0b10 {
                return Some(self.r32(ICII));
            }
            core::hint::spin_loop();
        }
        None
    }

    /// GET_PARAMETER.
    fn param(&self, nid: u32, id: u32) -> u32 {
        self.cmd(nid, 0xF00 << 8 | id).unwrap_or(0)
    }

    /// The node ids a widget's input can be connected to (short or long form).
    fn connections(&self, nid: u32) -> Vec<u32> {
        let len = self.param(nid, 0x0E);
        let long = len & 0x80 != 0;
        let n = (len & 0x7F) as usize;
        let per = if long { 2 } else { 4 };
        let mut out = Vec::new();
        let mut i = 0;
        while i < n {
            let v = self.cmd(nid, 0xF02 << 8 | i as u32).unwrap_or(0);
            for k in 0..per {
                if i + k >= n {
                    break;
                }
                let e = if long { (v >> (16 * k)) & 0xFFFF } else { (v >> (8 * k)) & 0xFF };
                out.push(e & if long { 0x7FFF } else { 0x7F });
            }
            i += per;
        }
        out
    }

    fn widget_type(&self, nid: u32) -> u32 {
        (self.param(nid, 0x09) >> 20) & 0xF
    }

    /// Unmute an amplifier at 0 dB (its offset): `output` or input `index`.
    /// Only one the widget has: QEMU's codec takes the setting of any other
    /// widget as the DAC's, so that unmuting a microphone pin without an
    /// amplifier turned the sound off.
    fn unmute(&self, nid: u32, output: bool, index: u32) {
        if self.param(nid, 0x09) & if output { 1 << 2 } else { 1 << 1 } == 0 {
            return;
        }
        let caps = self.param(nid, if output { 0x12 } else { 0x0D });
        let gain = caps & 0x7F;
        let which = if output { 1 << 15 } else { 1 << 14 | index << 8 };
        let _ = self.cmd(nid, 0x3 << 16 | which | 3 << 12 | gain);
    }

    /// A path from `nid` back to a DAC, depth first (at most 5 hops).
    fn find_dac(&self, nid: u32, depth: u32, path: &mut Vec<(u32, usize)>) -> bool {
        if depth > 5 {
            return false;
        }
        for (i, c) in self.connections(nid).into_iter().enumerate() {
            match self.widget_type(c) {
                W_OUTPUT => {
                    path.push((nid, i));
                    path.push((c, 0));
                    return true;
                }
                W_MIXER | W_SELECTOR => {
                    path.push((nid, i));
                    if self.find_dac(c, depth + 1, path) {
                        return true;
                    }
                    path.pop();
                }
                _ => {}
            }
        }
        false
    }

    /// Presence detect of a pin: None when the pin cannot sense.
    fn sense(&self, nid: u32) -> Option<bool> {
        let caps = self.param(nid, 0x0C);
        if caps & (1 << 2) == 0 {
            return None;
        }
        if caps & (1 << 1) != 0 {
            let _ = self.cmd(nid, 0x709 << 8); // trigger the impedance sense
        }
        self.cmd(nid, 0xF09 << 8).map(|v| v & (1 << 31) != 0)
    }

    /// Speakers off while a headphone is plugged in. Returns true on a change.
    fn check_jacks(&mut self) -> bool {
        let mut any_hp = false;
        let mut plugged = false;
        for &(nid, device) in &self.outs {
            if device == 2 {
                if let Some(p) = self.sense(nid) {
                    any_hp = true;
                    plugged |= p;
                }
            }
        }
        if !any_hp || self.hp_in == Some(plugged) {
            return false;
        }
        let first = self.hp_in.is_none();
        self.hp_in = Some(plugged);
        self.apply_route();
        if !first {
            self.jack_changes += 1;
        }
        true
    }

    /// Switch the output pins on and off: those of the chosen kind play, or
    /// without a choice all of them, but no speaker next to a headphone.
    fn apply_route(&self) {
        let want = self.route.filter(|d| self.outs.iter().any(|o| o.1 == *d));
        for &(nid, device) in &self.outs {
            let on = match want {
                Some(d) => device == d,
                None => device != 1 || self.hp_in != Some(true),
            };
            let hp = if device == 2 { 0x80 } else { 0 };
            let _ = self.cmd(nid, 0x707 << 8 | if on { 0x40 | hp } else { 0 });
        }
    }

    /// Set up every connected output pin. Returns how many play.
    fn configure(&self, afg: u32, pins: &mut Vec<(u32, u32)>) -> usize {
        let _ = self.cmd(afg, 0x705 << 8); // D0
        let sub = self.param(afg, 0x04);
        let (start, count) = ((sub >> 16) & 0xFF, sub & 0xFF);
        let mut outputs = 0;
        let mut dacs: Vec<u32> = Vec::new();
        for nid in start..start + count {
            if self.widget_type(nid) != W_PIN || self.param(nid, 0x0C) & (1 << 4) == 0 {
                continue; // not an output-capable pin
            }
            let config = self.cmd(nid, 0xF1C << 8).unwrap_or(0);
            let device = (config >> 20) & 0xF;
            if config >> 30 == 1 || !matches!(device, 0 | 1 | 2) {
                continue; // no physical connection, or not line out/speaker/headphone
            }
            let mut path = Vec::new();
            if !self.find_dac(nid, 0, &mut path) {
                continue;
            }
            for &(node, input) in &path {
                let _ = self.cmd(node, 0x705 << 8); // D0
                let kind = self.widget_type(node);
                if kind == W_MIXER {
                    self.unmute(node, false, input as u32);
                } else if kind != W_OUTPUT && self.connections(node).len() > 1 {
                    let _ = self.cmd(node, 0x701 << 8 | input as u32); // connection select
                }
                self.unmute(node, true, 0);
            }
            let dac = path.last().map(|p| p.0).unwrap_or(0);
            if !dacs.contains(&dac) {
                dacs.push(dac);
            }
            let hp = if device == 2 { 0x80 } else { 0 };
            let _ = self.cmd(nid, 0x707 << 8 | 0x40 | hp); // pin: output enable (+ headphone amp)
            if self.param(nid, 0x0C) & (1 << 16) != 0 {
                let _ = self.cmd(nid, 0x70C << 8 | 0x02); // EAPD: external amplifier on
            }
            crate::println!(
                "[hda] output pin {:#04x} ({}) via {} widget(s) to DAC {:#04x}",
                nid,
                ["line out", "speaker", "headphone"][device as usize],
                path.len(),
                dac
            );
            pins.push((nid, device));
            outputs += 1;
        }
        for &dac in &dacs {
            let _ = self.cmd(dac, 0x706 << 8 | STREAM_TAG << 4); // stream tag, channel 0
            let _ = self.cmd(dac, 0x2 << 16 | FORMAT as u32);
        }
        outputs
    }

    /// A path from `nid` (an ADC, mixer or selector) back to an input pin
    /// of `want` device type (10 = mic in, 8 = line in), depth first.
    /// `pass` 0 = only built-in (fixed) pins, 1 = jacks with something
    /// plugged in, 2 = any connected pin, 3 = any jack.
    fn find_pin(&self, nid: u32, depth: u32, want: u32, pass: u32, path: &mut Vec<(u32, usize)>) -> bool {
        if depth > 5 {
            return false;
        }
        for (i, c) in self.connections(nid).into_iter().enumerate() {
            match self.widget_type(c) {
                W_PIN => {
                    let caps = self.param(c, 0x0C);
                    let config = self.cmd(c, 0xF1C << 8).unwrap_or(0);
                    let conn = config >> 30;
                    let fits = match pass {
                        0 => conn >= 2,
                        1 => conn == 0 && self.sense(c) == Some(true),
                        3 => conn == 0,
                        _ => conn != 1,
                    };
                    if caps & (1 << 5) != 0 && (config >> 20) & 0xF == want && fits {
                        path.push((nid, i));
                        path.push((c, 0));
                        return true;
                    }
                }
                W_MIXER | W_SELECTOR => {
                    path.push((nid, i));
                    if self.find_pin(c, depth + 1, want, pass, path) {
                        return true;
                    }
                    path.pop();
                }
                _ => {}
            }
        }
        false
    }

    /// Whether an ADC can hear a pin of this device type and kind (as `find_pin`).
    fn has_input(&self, want: u32, pass: u32) -> bool {
        let sub = self.param(self.afg, 0x04);
        let (start, count) = ((sub >> 16) & 0xFF, sub & 0xFF);
        (start..start + count).any(|adc| self.widget_type(adc) == W_INPUT && self.find_pin(adc, 0, want, pass, &mut Vec::new()))
    }

    /// Set up an ADC fed by the input chosen, or if there is none by a
    /// microphone, else line in: (ADC, pin, kind).
    fn configure_input(&self, afg: u32, choice: &str) -> (u32, u32, &'static str) {
        let sub = self.param(afg, 0x04);
        let (start, count) = ((sub >> 16) & 0xFF, sub & 0xFF);
        let first = match choice {
            "mic" => (0xA, 0),
            "micjack" => (0xA, 3),
            "line" => (0x8, 2),
            _ => (0xA, 0),
        };
        for (want, pass) in [first, (0xA, 0), (0xA, 1), (0xA, 2), (0x8, 2)] {
            for adc in start..start + count {
                if self.widget_type(adc) != W_INPUT {
                    continue;
                }
                let mut path = Vec::new();
                if !self.find_pin(adc, 0, want, pass, &mut path) {
                    continue;
                }
                for &(node, input) in &path {
                    let _ = self.cmd(node, 0x705 << 8); // D0
                    let kind = self.widget_type(node);
                    if kind == W_MIXER {
                        self.unmute(node, false, input as u32);
                    } else if kind != W_PIN {
                        if self.connections(node).len() > 1 {
                            let _ = self.cmd(node, 0x701 << 8 | input as u32); // connection select
                        }
                        self.unmute(node, false, if kind == W_INPUT { input as u32 } else { 0 });
                    }
                    if kind != W_INPUT && kind != W_PIN {
                        self.unmute(node, true, 0);
                    }
                }
                let pin = path.last().map(|p| p.0).unwrap_or(0);
                // pin: input enable, microphone bias 80 % when it has one
                let vref = if want == 0xA && (self.param(pin, 0x0C) >> 8) & (1 << 4) != 0 { 4 } else { 0 };
                let _ = self.cmd(pin, 0x707 << 8 | 0x20 | vref);
                self.unmute(pin, false, 0); // a pin's input amplifier (boost), if it has one
                let _ = self.cmd(adc, 0x706 << 8 | IN_TAG << 4);
                let _ = self.cmd(adc, 0x2 << 16 | FORMAT as u32);
                let kind = match (want, pass) {
                    (0xA, 0) => "built-in microphone",
                    (0xA, 1 | 3) => "microphone jack",
                    (0xA, _) => "microphone",
                    _ => "line in",
                };
                crate::println!("[hda] input: {} pin {:#04x} via {} widget(s) to ADC {:#04x}", kind, pin, path.len(), adc);
                return (adc, pin, kind);
            }
        }
        (0, 0, "none")
    }

    /// Every widget of the audio function group, for `audio test`.
    fn dump(&self) -> Vec<String> {
        let mut out = Vec::new();
        let vendor = self.param(0, 0x00);
        let subsys = self.cmd(self.afg, 0xF20 << 8).unwrap_or(0);
        out.push(alloc::format!(
            "codec {} {:04x}:{:04x} rev {:#x}, subsystem {:08x}, AFG {:#04x}",
            self.codec,
            vendor >> 16,
            vendor & 0xFFFF,
            self.param(0, 0x02),
            subsys,
            self.afg
        ));
        let sub = self.param(self.afg, 0x04);
        let (start, count) = ((sub >> 16) & 0xFF, sub & 0xFF);
        const KIND: [&str; 8] = ["DAC", "ADC", "mixer", "selector", "pin", "power", "volume", "beep"];
        for nid in start..start + count {
            let caps = self.param(nid, 0x09);
            let t = (caps >> 20) & 0xF;
            let mut line = alloc::format!(
                "  {:#04x} {:<8} caps {:08x}",
                nid,
                KIND.get(t as usize).copied().unwrap_or("other"),
                caps
            );
            if t == W_PIN {
                let config = self.cmd(nid, 0xF1C << 8).unwrap_or(0);
                let ctl = self.cmd(nid, 0xF07 << 8).unwrap_or(0);
                const DEV: [&str; 16] = [
                    "line out", "speaker", "headphone", "cd", "spdif out", "digital out", "modem line", "modem handset", "line in", "aux",
                    "mic in", "telephony", "spdif in", "digital in", "reserved", "other",
                ];
                const CONN: [&str; 4] = ["jack", "none", "fixed", "both"];
                line += &alloc::format!(
                    " pin {:08x} ({} {}) pincaps {:08x} ctl {:#04x}",
                    config,
                    CONN[(config >> 30) as usize],
                    DEV[((config >> 20) & 0xF) as usize],
                    self.param(nid, 0x0C),
                    ctl
                );
                if let Some(p) = self.sense(nid) {
                    line += if p { " PLUGGED" } else { " empty" };
                }
            }
            let conns = self.connections(nid);
            if !conns.is_empty() {
                line += " <-";
                for c in conns {
                    line += &alloc::format!(" {:#04x}", c);
                }
            }
            out.push(line);
        }
        out
    }

    fn reset_stream(&self, sd: usize) {
        self.w8(sd + SD_CTL, self.r8(sd + SD_CTL) | 1);
        for _ in 0..1_000_000 {
            if self.r8(sd + SD_CTL) & 1 != 0 {
                break;
            }
        }
        self.w8(sd + SD_CTL, self.r8(sd + SD_CTL) & !1);
        for _ in 0..1_000_000 {
            if self.r8(sd + SD_CTL) & 1 == 0 {
                break;
            }
        }
    }

    fn stop(&mut self) {
        let ctl = self.r8(self.sd + SD_CTL);
        self.w8(self.sd + SD_CTL, ctl & !0x02);
        self.running = false;
        FILL_BY.store(0, Ordering::Relaxed);
    }

    /// The ring is right for another quarter of a second: what was played has
    /// been cleared, and it comes round again after 341 ms.
    fn filled(&self, now: u64) {
        FILL_BY.store(now + crate::arch::cpu::counter_hz().max(1) / 4, Ordering::Relaxed);
    }

    /// Program the output stream descriptor (after a stream reset).
    fn program_out(&self) {
        let sd = self.sd;
        self.w32(sd + SD_BDPL, self.bdl.0 as u32);
        self.w32(sd + SD_BDPU, (self.bdl.0 >> 32) as u32);
        self.w32(sd + SD_CBL, (PAGES * FRAME_BYTES) as u32);
        self.w16(sd + SD_LVI, PAGES as u16 - 1);
        self.w16(sd + SD_FMT, FORMAT);
        // stream tag in CTL bits 23:20 (byte 2)
        self.w8(sd + SD_CTL + 2, (STREAM_TAG << 4) as u8);
    }

    /// Stop the output, clear the ring and return the byte offset the DMA
    /// resumes at: a stop keeps the link position, so a new sound goes there
    /// (it used to be written at page 0 while the DMA resumed mid-ring).
    /// A stream reset would put the position back to 0, but QEMU's
    /// intel-hda then played only silence.
    fn rewind(&mut self) -> usize {
        self.stop();
        for (_, va) in self.pages.iter() {
            unsafe { core::ptr::write_bytes(*va, 0, FRAME_BYTES) };
        }
        (self.r32(self.sd + SD_LPIB) as usize % RING) & !3
    }

    /// A sample slot of the ring.
    fn ring_at(&self, off: usize) -> *mut i16 {
        let off = off % RING;
        unsafe { self.pages[off / FRAME_BYTES].1.add(off % FRAME_BYTES) as *mut i16 }
    }

    /// Move as much mixer audio as there is into the ring, up to `LEAD`
    /// bytes ahead of `cur`. Returns whether anything was written.
    fn fill_lead(&mut self, cur: usize) -> bool {
        let mut ahead = (self.wpos + RING - cur) % RING;
        let mut wrote = false;
        while ahead < LEAD {
            let have = crate::mixer::queued_frames();
            if have == 0 {
                break;
            }
            let n = have.min((LEAD - ahead) / 4).min(1024);
            if n == 0 {
                break;
            }
            let mut tmp = alloc::vec![0i16; n * 2];
            crate::mixer::mix(&mut tmp);
            for (k, v) in tmp.iter().enumerate() {
                unsafe { write_volatile(self.ring_at(self.wpos + k * 2), self.scale(*v)) };
            }
            self.wpos = (self.wpos + n * 4) % RING;
            ahead += n * 4;
            wrote = true;
        }
        wrote
    }

    fn scale(&self, s: i16) -> i16 {
        if self.muted {
            0
        } else {
            (s as i32 * self.volume as i32 / 100) as i16
        }
    }
}

fn bring_up(dev: &PciDevice) -> Result<Hda, &'static str> {
    let bar = dev.mem_bar(0).ok_or("no memory BAR")?;
    dev.enable_mem_and_bus_master();
    // Intel: traffic class 0 for the stream DMA (TCSEL, PCI config 0x44)
    if dev.vendor_id == 0x8086 {
        let v = dev.read32(0x44);
        crate::pci::write_config_u32(dev.bus, dev.slot, dev.function, 0x44, v & !0x07);
    }
    let va = crate::memory::map_mmio(bar, 0x4000).ok_or("cannot map the registers")?;
    let mut h = Hda {
        regs: va as *mut u8,
        sd: 0,
        codec: 0,
        bdl: crate::memory::alloc_dma_frame().ok_or("out of memory")?,
        pages: Vec::new(),
        volume: 80,
        muted: false,
        outputs: 0,
        running: false,
        streaming: false,
        wpos: 0,
        zpos: 0,
        idle_since: 0,
        isd: 0,
        in_bdl: (0, core::ptr::null_mut()),
        in_pages: Vec::new(),
        rpage: 0,
        adc: 0,
        capturing: false,
        afg: 0,
        outs: Vec::new(),
        mic: 0,
        mic_kind: "none",
        hp_in: None,
        route: None,
        next_sense: 0,
        jack_changes: 0,
    };
    // controller reset: CRST low, then high
    h.w32(GCTL, h.r32(GCTL) & !1);
    let mut ok = false;
    for _ in 0..2_000_000 {
        if h.r32(GCTL) & 1 == 0 {
            ok = true;
            break;
        }
    }
    if !ok {
        return Err("controller did not enter reset");
    }
    h.w32(GCTL, h.r32(GCTL) | 1);
    ok = false;
    for _ in 0..2_000_000 {
        if h.r32(GCTL) & 1 != 0 {
            ok = true;
            break;
        }
    }
    if !ok {
        return Err("controller did not leave reset");
    }
    // codecs announce themselves within 521 us of the reset
    let t0 = crate::arch::cpu::timestamp();
    let hz = crate::arch::cpu::counter_hz().max(1_000_000_000);
    while crate::arch::cpu::timestamp().wrapping_sub(t0) < hz / 100 {
        core::hint::spin_loop();
    }
    let codecs = h.r16(STATESTS) & 0x7FFF;
    if codecs == 0 {
        return Err("no codec on the link");
    }
    let gcap = h.r16(GCAP);
    let iss = ((gcap >> 8) & 0xF) as usize;
    let oss = ((gcap >> 12) & 0xF) as usize;
    if oss == 0 {
        return Err("no output stream");
    }
    h.sd = 0x80 + iss * 0x20; // the first output stream descriptor

    // the first codec with an audio function group that has an output path
    for cad in 0..15u32 {
        if codecs & (1 << cad) == 0 {
            continue;
        }
        h.codec = cad;
        let vendor = h.param(0, 0x00);
        let sub = h.param(0, 0x04);
        for nid in ((sub >> 16) & 0xFF)..((sub >> 16) & 0xFF) + (sub & 0xFF) {
            if h.param(nid, 0x05) & 0xFF == 0x01 {
                crate::println!("[hda] codec {} ({:04x}:{:04x}): audio function group {:#04x}", cad, vendor >> 16, vendor & 0xFFFF, nid);
                let mut pins = Vec::new();
                h.outputs = h.configure(nid, &mut pins);
                if h.outputs > 0 {
                    h.afg = nid;
                    h.outs = pins;
                    if iss > 0 {
                        let (adc, pin, kind) = h.configure_input(nid, "auto");
                        h.adc = adc;
                        h.mic = pin;
                        h.mic_kind = kind;
                    }
                    if h.check_jacks() {
                        crate::println!("[hda] headphone {}", if h.hp_in == Some(true) { "plugged in: speakers off" } else { "jack empty: speakers on" });
                    }
                    break;
                }
            }
        }
        if h.outputs > 0 {
            break;
        }
    }
    if h.outputs == 0 {
        return Err("no codec output path (speaker, headphone or line out)");
    }

    // the stream: reset it, then a cyclic buffer of PAGES pages
    let sd = h.sd;
    h.reset_stream(sd);
    for _ in 0..PAGES {
        h.pages.push(crate::memory::alloc_dma_frame().ok_or("out of memory")?);
    }
    let bdl = h.bdl.1;
    for (i, (phys, _)) in h.pages.iter().enumerate() {
        unsafe {
            write_volatile(bdl.add(i * 16) as *mut u64, *phys);
            write_volatile(bdl.add(i * 16 + 8) as *mut u32, FRAME_BYTES as u32);
            write_volatile(bdl.add(i * 16 + 12) as *mut u32, 0);
        }
    }
    h.program_out();

    // recording: the first input stream descriptor, its own cyclic buffer
    if h.adc != 0 {
        let isd = 0x80;
        h.reset_stream(isd);
        h.in_bdl = crate::memory::alloc_dma_frame().ok_or("out of memory")?;
        for _ in 0..IN_PAGES {
            h.in_pages.push(crate::memory::alloc_dma_frame().ok_or("out of memory")?);
        }
        let bdl = h.in_bdl.1;
        for (i, (phys, _)) in h.in_pages.iter().enumerate() {
            unsafe {
                write_volatile(bdl.add(i * 16) as *mut u64, *phys);
                write_volatile(bdl.add(i * 16 + 8) as *mut u32, FRAME_BYTES as u32);
                write_volatile(bdl.add(i * 16 + 12) as *mut u32, 0);
            }
        }
        h.w32(isd + SD_BDPL, h.in_bdl.0 as u32);
        h.w32(isd + SD_BDPU, (h.in_bdl.0 >> 32) as u32);
        h.w32(isd + SD_CBL, (IN_PAGES * FRAME_BYTES) as u32);
        h.w16(isd + SD_LVI, IN_PAGES as u16 - 1);
        h.w16(isd + SD_FMT, FORMAT);
        h.w8(isd + SD_CTL + 2, (IN_TAG << 4) as u8);
        h.isd = isd;
    }
    Ok(h)
}

/// Find and start an HD Audio controller. Returns whether one plays.
pub fn init(devices: &[PciDevice]) -> bool {
    for dev in devices.iter().filter(|d| d.class == 0x04 && d.subclass == 0x03) {
        match bring_up(dev) {
            Ok(h) => {
                crate::println!(
                    "[hda] {:04x}:{:04x}: {} output(s), 48 kHz 16-bit stereo",
                    dev.vendor_id,
                    dev.device_id,
                    h.outputs
                );
                *DEVICE.lock() = Some(h);
                return true;
            }
            Err(e) => crate::println!("[hda] {:04x}:{:04x}: {}", dev.vendor_id, dev.device_id, e),
        }
    }
    false
}

pub fn present() -> bool {
    DEVICE.lock().is_some()
}

pub fn volume() -> u32 {
    DEVICE.lock().as_ref().map_or(0, |h| h.volume)
}

pub fn is_muted() -> bool {
    DEVICE.lock().as_ref().is_some_and(|h| h.muted)
}

pub fn set_volume(pct: u32) -> bool {
    let mut g = DEVICE.lock();
    let Some(h) = g.as_mut() else { return false };
    h.volume = pct.min(100);
    if h.volume > 0 {
        h.muted = false;
    }
    true
}

pub fn toggle_mute() -> bool {
    let mut g = DEVICE.lock();
    let Some(h) = g.as_mut() else { return false };
    h.muted = !h.muted;
    h.muted
}

pub fn is_streaming() -> bool {
    DEVICE.try_lock().is_some_and(|g| g.as_ref().is_some_and(|h| h.streaming))
}

/// Feed the ring from the mixer, `LEAD` bytes ahead of the DMA. Played
/// audio is cleared behind the link position, so when the pump falls behind
/// the card plays silence and the next audio starts again just ahead of it.
pub fn stream_pump() {
    let Some(mut g) = DEVICE.try_lock() else { return };
    let Some(h) = g.as_mut() else { return };
    let now = crate::arch::cpu::timestamp();
    if !h.streaming {
        if !crate::mixer::has_data() {
            return;
        }
        let base = h.rewind();
        h.zpos = base;
        // 20 ms of silence first: the program writes its sound in pieces,
        // and the stream starts with the first one
        h.wpos = (base + GUARD + START_PAD) % RING;
        h.fill_lead(base);
        h.w8(h.sd + SD_STS, 0x1C);
        h.w8(h.sd + SD_CTL, h.r8(h.sd + SD_CTL) | 0x02); // RUN
        h.running = true;
        h.streaming = true;
        h.idle_since = now;
        h.filled(now);
        super::audio::STREAM_FILLS.fetch_add(1, core::sync::atomic::Ordering::Relaxed);
        return;
    }
    let cur = (h.r32(h.sd + SD_LPIB) as usize % RING) & !3;
    // clear what has been played
    let played = (cur + RING - h.zpos) % RING;
    let mut k = 0;
    while k < played {
        unsafe { write_volatile(h.ring_at(h.zpos + k) as *mut u32, 0) };
        k += 4;
    }
    h.zpos = cur;
    h.filled(now);
    // the DMA reached or passed the write position: start again just ahead
    let ahead = (h.wpos + RING - cur) % RING;
    if ahead < GUARD / 2 || ahead > RING / 2 {
        h.wpos = (cur + GUARD + START_PAD) % RING;
        if crate::mixer::has_data() {
            // audio was waiting while the card ran dry
            super::audio::STREAM_UNDERRUNS.fetch_add(1, core::sync::atomic::Ordering::Relaxed);
        }
    }
    if h.fill_lead(cur) {
        h.idle_since = now;
        super::audio::STREAM_FILLS.fetch_add(1, core::sync::atomic::Ordering::Relaxed);
    }
    // stop once nothing was queued for half a second (everything written has
    // been played by then)
    let hz = crate::arch::cpu::counter_hz().max(1);
    if !crate::mixer::has_data() && now.saturating_sub(h.idle_since) > hz / 2 {
        h.stop();
        h.streaming = false;
    }
}

pub fn is_playing() -> bool {
    DEVICE.lock().as_ref().is_some_and(|h| h.running)
}

/// Watch the jacks (called by the desktop loop).
pub fn poll() {
    if let Some(mut g) = DEVICE.try_lock() {
        if let Some(h) = g.as_mut() {
            let now = crate::arch::cpu::timestamp();
            if now > h.next_sense {
                h.next_sense = now + crate::arch::cpu::counter_hz().max(1) / 4;
                if h.check_jacks() {
                    let plugged = h.hp_in == Some(true);
                    let chosen = h.route.is_some();
                    drop(g);
                    if chosen {
                        return; // the plug changes nothing
                    }
                    crate::println!("[hda] headphone {}", if plugged { "plugged in: speakers off" } else { "pulled out: speakers on" });
                    crate::notify::post(
                        "Suara",
                        if plugged { "Headphone terpasang" } else { "Headphone dilepas" },
                        if plugged { "Suara lewat headphone, speaker dimatikan." } else { "Suara kembali lewat speaker." },
                    );
                }
            }
        }
    }
}

/// Whether there are output pins for: line out, speaker, headphone.
pub fn output_kinds() -> [bool; 3] {
    let g = DEVICE.lock();
    core::array::from_fn(|d| g.as_ref().is_some_and(|h| h.outs.iter().any(|o| o.1 == d as u32)))
}

/// Whether something is plugged into the headphone jack, if it can tell.
pub fn headphone_in() -> Option<bool> {
    DEVICE.lock().as_ref()?.hp_in
}

/// Play through the pins of one kind (0 line out, 1 speaker, 2 headphone),
/// or as the headphone jack says.
pub fn set_route(kind: Option<u32>) {
    if let Some(h) = DEVICE.lock().as_mut() {
        h.route = kind;
        h.apply_route();
    }
}

/// Stop playing now.
pub fn halt() {
    if let Some(h) = DEVICE.lock().as_mut() {
        h.stop();
        h.streaming = false;
    }
}

/// The input in use, and whether there are: a built-in microphone, a jack for
/// one, a line in.
pub fn input_kinds() -> (&'static str, [bool; 3]) {
    match DEVICE.lock().as_ref() {
        Some(h) if h.isd != 0 => (h.mic_kind, [h.has_input(0xA, 0), h.has_input(0xA, 3), h.has_input(0x8, 2)]),
        _ => ("none", [false; 3]),
    }
}

/// Record from the input chosen (`audio::choose_input`).
pub fn set_input(choice: &str) {
    if let Some(h) = DEVICE.lock().as_mut() {
        if h.isd == 0 {
            return;
        }
        let _ = h.cmd(h.adc, 0x706 << 8); // no stream
        let _ = h.cmd(h.mic, 0x707 << 8); // pin off
        let (adc, pin, kind) = h.configure_input(h.afg, choice);
        (h.adc, h.mic, h.mic_kind) = (adc, pin, kind);
    }
}

/// The codec's widgets and the driver's choices, for `audio test`.
pub fn dump() -> Vec<String> {
    let g = DEVICE.lock();
    let Some(h) = g.as_ref() else { return Vec::new() };
    let mut out = Vec::new();
    out.push(alloc::format!(
        "HD Audio: {} output pin(s) {:?}, microphone: {} {:#04x} -> ADC {:#04x}, headphone: {}, jack changes {}, stream underruns {}",
        h.outs.len(),
        h.outs.iter().map(|(n, d)| alloc::format!("{:#04x}={}", n, ["line", "speaker", "headphone"][*d as usize])).collect::<Vec<_>>(),
        h.mic_kind,
        h.mic,
        h.adc,
        match h.hp_in {
            None => "no sense",
            Some(true) => "plugged",
            Some(false) => "empty",
        },
        h.jack_changes,
        super::audio::STREAM_UNDERRUNS.load(core::sync::atomic::Ordering::Relaxed)
    ));
    out.extend(h.dump());
    out
}

/// Link positions of the output and input streams (DMA moving?).
pub fn positions() -> (u32, u32) {
    let g = DEVICE.lock();
    let Some(h) = g.as_ref() else { return (0, 0) };
    (h.r32(h.sd + SD_LPIB), if h.isd != 0 { h.r32(h.isd + SD_LPIB) } else { 0 })
}

// ---- recording ------------------------------------------------------------------

/// An input path and an input stream exist.
pub fn can_capture() -> bool {
    DEVICE.lock().as_ref().is_some_and(|h| h.isd != 0)
}

pub fn capture_start() -> bool {
    let mut g = DEVICE.lock();
    let Some(h) = g.as_mut() else { return false };
    if h.isd == 0 {
        return false;
    }
    let isd = h.isd;
    h.w8(isd + SD_CTL, h.r8(isd + SD_CTL) & !0x02);
    for (_, va) in &h.in_pages {
        unsafe { core::ptr::write_bytes(*va, 0, FRAME_BYTES) };
    }
    h.w8(isd + SD_STS, 0x1C);
    h.w8(isd + SD_CTL, h.r8(isd + SD_CTL) | 0x02); // RUN
    h.rpage = (h.r32(isd + SD_LPIB) as usize / FRAME_BYTES) % IN_PAGES;
    h.capturing = true;
    true
}

pub fn capture_stop() {
    if let Some(h) = DEVICE.lock().as_mut() {
        if h.isd != 0 {
            h.w8(h.isd + SD_CTL, h.r8(h.isd + SD_CTL) & !0x02);
        }
        h.capturing = false;
    }
}

/// Copy the pages the input DMA has finished (behind the link position).
pub fn capture_pump(queue: &mut alloc::collections::VecDeque<i16>) -> u64 {
    let Some(mut g) = DEVICE.try_lock() else { return 0 };
    let Some(h) = g.as_mut() else { return 0 };
    if !h.capturing {
        return 0;
    }
    let cur = (h.r32(h.isd + SD_LPIB) as usize / FRAME_BYTES) % IN_PAGES;
    let mut pages = 0;
    while h.rpage != cur {
        let src = h.in_pages[h.rpage].1 as *const i16;
        for k in 0..FRAME_BYTES / 2 {
            queue.push_back(unsafe { src.add(k).read_volatile() });
        }
        h.rpage = (h.rpage + 1) % IN_PAGES;
        pages += 1;
    }
    pages
}
