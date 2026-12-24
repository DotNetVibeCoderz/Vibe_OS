//! The AUDIO_* syscalls' device on Device-Tree boards. A PC has an AC'97
//! card (`platform/pc/audio.rs`); a Raspberry Pi 4 has its 3.5 mm headphone
//! jack, driven by PWM (`rpi_io`); QEMU `virt` (and any board with a virtio
//! sound device) streams the mixer through virtio-snd (`virtio::snd`), and
//! records from its input stream. Without either the syscalls report an
//! absent device.

pub const SAMPLE_RATE: u32 = 48_000;

#[cfg(target_arch = "aarch64")]
use super::rpi_io as jack;

use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, Ordering};
use spin::Mutex;

use crate::virtio::snd;

/// The virtio sound card's master volume (percent); it has no mixer of its own.
static VIRTIO_VOLUME: AtomicU32 = AtomicU32::new(80);

fn has_jack() -> bool {
    #[cfg(target_arch = "aarch64")]
    return jack::audio_present();
    #[cfg(not(target_arch = "aarch64"))]
    false
}

/// The Pi's jack / HDMI streamed by DMA (`pi_stream`), when that works.
fn pi_stream() -> bool {
    #[cfg(target_arch = "aarch64")]
    return super::pi_stream::available();
    #[cfg(not(target_arch = "aarch64"))]
    false
}

// ---- which output and input --------------------------------------------------

/// The output asked for; "auto" is everything the board has of its own.
static OUT: Mutex<&'static str> = Mutex::new("auto");
const OUTPUTS: [(&str, &str); 5] = [("auto", "Otomatis"), ("jack", "Colokan 3,5 mm"), ("hdmi", "HDMI"), ("card", "Kartu suara"), ("usb", "Audio USB")];

pub fn wants_usb() -> bool {
    *OUT.lock() == "usb"
}

/// USB audio plays the mixer: it was chosen and is there.
fn usb_out() -> bool {
    wants_usb() && crate::usb::audio_is_sink()
}

pub fn output_choice() -> &'static str {
    *OUT.lock()
}

/// The outputs there are, and the chosen one if it is missing now.
pub fn outputs() -> Vec<crate::mixer::Port> {
    let chosen = output_choice();
    #[cfg(target_arch = "aarch64")]
    let pi = super::pi_stream::kinds();
    #[cfg(not(target_arch = "aarch64"))]
    let pi = [false; 2];
    let list = OUTPUTS.iter().filter_map(|&(id, name)| {
        let there = match id {
            "jack" => pi[0],
            "hdmi" => pi[1],
            "card" => !has_jack() && snd::available(),
            "usb" => crate::usb::audio_present(),
            _ => true,
        };
        let detail = match id {
            "auto" if pi == [true, true] => "colokan 3,5 mm dan HDMI bersamaan",
            "auto" if is_present() => "sekarang lewat perangkat papan ini",
            "auto" => "tidak ada perangkat suara",
            _ if there => "terpasang",
            _ => "tidak terpasang sekarang",
        };
        (there || id == chosen).then_some(crate::mixer::Port { id, name, detail })
    });
    list.collect()
}

/// Send the sound to `id` from now on. False when there is no such thing.
pub fn choose_output(id: &str) -> bool {
    let Some(&(id, _)) = OUTPUTS.iter().find(|o| o.0 == id) else { return false };
    *OUT.lock() = id;
    crate::usb::AUDIO_SINK.store(id == "usb", Ordering::Relaxed);
    #[cfg(target_arch = "aarch64")]
    super::pi_stream::set_only(match id {
        "jack" => 1,
        "hdmi" => 2,
        _ => 0,
    });
    true
}

/// The board's one microphone, if it has any.
pub fn inputs() -> Vec<crate::mixer::Port> {
    alloc::vec![crate::mixer::Port { id: "auto", name: "Otomatis", detail: if can_capture() { "mikrofon kartu suara" } else { "tidak ada masukan suara" } }]
}
pub fn input_choice() -> &'static str {
    "auto"
}
pub fn choose_input(id: &str) -> bool {
    id == "auto"
}

/// The mixer's stream (AUDIO_WRITE): virtio-snd, or the Pi's jack + HDMI by
/// DMA. Without `pi_stream` the Pi plays only whole sounds fed by the CPU.
pub fn can_stream() -> bool {
    usb_out() || pi_stream() || (!has_jack() && snd::available())
}

pub fn is_streaming() -> bool {
    if usb_out() {
        return true; // the isochronous stream always runs
    }
    #[cfg(target_arch = "aarch64")]
    if pi_stream() {
        return super::pi_stream::is_streaming();
    }
    snd::is_streaming()
}

pub fn stream_pump() {
    if usb_out() {
        return crate::usb::audio_pump();
    }
    #[cfg(target_arch = "aarch64")]
    if pi_stream() {
        super::pi_stream::kick();
        return;
    }
    if !has_jack() {
        snd::pump();
    }
}

/// Recording: virtio-snd's input stream (the Pi has no microphone input).
pub fn can_capture() -> bool {
    snd::can_capture()
}
pub fn capture_start() -> bool {
    snd::capture_start()
}
pub fn capture_stop() {
    snd::capture_stop()
}
pub fn capture_pump() {
    snd::pump()
}
pub fn capture_read(out: &mut [i16]) -> usize {
    snd::capture_read(out)
}
pub fn capture_queued_ms() -> u64 {
    snd::capture_queued_ms()
}

/// A sound device of the platform's own (USB audio then only plays its test tone).
pub fn has_card() -> bool {
    true
}

pub fn is_present() -> bool {
    has_jack() || snd::available() || usb_out()
}

pub fn volume() -> u32 {
    if usb_out() {
        return crate::usb::AUDIO_VOLUME.load(Ordering::Relaxed);
    }
    #[cfg(target_arch = "aarch64")]
    if jack::audio_present() {
        return jack::audio_volume();
    }
    if snd::available() {
        return VIRTIO_VOLUME.load(Ordering::Relaxed);
    }
    0
}

pub fn is_muted() -> bool {
    is_present() && volume() == 0
}

pub fn set_volume(pct: u32) -> bool {
    if usb_out() {
        crate::usb::AUDIO_VOLUME.store(pct.min(100), Ordering::Relaxed);
        crate::usb::AUDIO_MUTED.store(false, Ordering::Relaxed);
        return true;
    }
    #[cfg(target_arch = "aarch64")]
    if jack::audio_present() {
        return jack::audio_set_volume(pct);
    }
    if snd::available() {
        VIRTIO_VOLUME.store(pct.min(100), Ordering::Relaxed);
        return true;
    }
    false
}

/// A tone into the mixer (as program 0), streamed through virtio-snd.
fn mixer_tone(freq: u32, ms: u32) -> bool {
    let frames = (48_000u64 * ms.min(5000) as u64 / 1000) as usize;
    let mut bytes = alloc::vec::Vec::with_capacity(frames * 4);
    let step = ((freq as u64) << 16) / 48_000;
    let mut phase: u32 = 0;
    for f in 0..frames {
        let p = (phase >> 6) & 0x3FF;
        let tri = (if p < 512 { p as i32 - 256 } else { 767 - p as i32 }) * 32;
        // short fade in / out: no clicks
        let edge = (f.min(frames - f) as i32).min(480);
        let s = (tri * edge / 480) as i16;
        bytes.extend_from_slice(&s.to_le_bytes());
        bytes.extend_from_slice(&s.to_le_bytes());
        phase = phase.wrapping_add(step as u32);
    }
    let took = crate::mixer::write(0, &bytes, 0);
    stream_pump();
    took > 0
}

pub fn play_tone(freq: u32, ms: u32) -> bool {
    if usb_out() || pi_stream() {
        return mixer_tone(freq, ms);
    }
    #[cfg(target_arch = "aarch64")]
    if jack::audio_present() {
        return jack::audio_tone(freq, ms);
    }
    snd::available() && mixer_tone(freq, ms)
}

/// PCM from a caller buffer (validated by the syscall layer): copied with
/// volatile reads (never a slice over user memory), at most 4 MiB (~22 s).
pub fn play_pcm(src: u64, len: u64) -> bool {
    if usb_out() || pi_stream() || (!has_jack() && snd::available()) {
        let n = len.min(4 << 20) as usize & !3;
        let mut pcm = alloc::vec::Vec::with_capacity(n);
        let p = src as *const u8;
        for i in 0..n {
            pcm.push(unsafe { p.add(i).read_volatile() });
        }
        let took = crate::mixer::write(0, &pcm, 0);
        stream_pump();
        return took > 0;
    }
    #[cfg(target_arch = "aarch64")]
    {
        if !jack::audio_present() {
            return false;
        }
        let n = len.min(4 << 20) as usize & !3;
        let mut pcm = alloc::vec::Vec::with_capacity(n);
        let p = src as *const u8;
        for i in 0..n {
            pcm.push(unsafe { p.add(i).read_volatile() });
        }
        return jack::audio_play(&pcm);
    }
    #[cfg(not(target_arch = "aarch64"))]
    {
        let _ = (src, len);
        false
    }
}

/// What `audio test` reports about the output (no codec dump here).
pub fn report() -> alloc::vec::Vec<alloc::string::String> {
    alloc::vec![alloc::string::String::from(if can_stream() { "board audio (virtio-snd or the Pi's jack/HDMI)" } else { "no streaming audio device" })]
}

/// DMA positions (only HD Audio reports them).
pub fn positions() -> (u32, u32) {
    (0, 0)
}
