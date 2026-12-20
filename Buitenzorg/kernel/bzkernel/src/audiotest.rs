//! `audio test` (shell): checks a real sound card end to end and writes the
//! result to `/disk/AUDIOLOG.TXT`, because a laptop has no serial cable.
//!
//! 1. the card and the codec: every HD Audio widget, the pins the driver
//!    chose, headphone jack state;
//! 2. a 440 Hz tone (heard from the speaker or headphone);
//! 3. a two-second chord through the mixer stream (what Musik, Piano and
//!    games use): the queue must drain and the DMA position must move;
//! 4. after a short beep, three seconds from the microphone: sample count,
//!    peak, RMS and DC offset, then the recording is played back.
//!
//! It blocks the caller for ~10 s (it runs as a shell command on the
//! desktop task) and keeps the streams pumped itself.

use alloc::{format, string::String, vec::Vec};

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// Wait `ms`, pumping the output and input streams every ~2 ms.
fn wait_pumping(ms: u64) {
    let end = now_ms() + ms;
    while now_ms() < end {
        crate::audio::stream_pump();
        crate::audio::capture_pump();
        let t = crate::arch::cpu::nanos() + 2_000_000;
        while crate::arch::cpu::nanos() < t {
            core::hint::spin_loop();
        }
    }
}

/// 16-bit stereo 48 kHz bytes of a decaying C-major chord.
fn chord(ms: u32) -> Vec<u8> {
    let frames = 48 * ms as usize;
    let mut out = Vec::with_capacity(frames * 4);
    // fixed-point oscillators: phase step = f * 65536 / 48000
    let steps = [262u32, 330, 392].map(|f| f * 65536 / 48_000);
    let mut ph = [0u32; 3];
    for i in 0..frames {
        let mut v: i32 = 0;
        for k in 0..3 {
            ph[k] = ph[k].wrapping_add(steps[k]);
            // triangle from the phase, softer than a square
            let p = (ph[k] & 0xFFFF) as i32;
            let tri = if p < 32768 { p - 16384 } else { 49152 - p };
            v += tri / 4;
        }
        let env = (frames - i) as i32 * 256 / frames as i32;
        let s = (v * env / 256) as i16;
        out.extend_from_slice(&s.to_le_bytes());
        out.extend_from_slice(&s.to_le_bytes());
    }
    out
}

pub fn run() -> Vec<String> {
    let mut log: Vec<String> = Vec::new();
    let mut t = Tally { ok: 0, failed: 0 };
    log.push(format!("audio test -- {}", crate::shell::VERSION));
    let card = crate::audio::has_card();
    t.check(&mut log, card, format!("kartu suara ada (volume {}%{})", crate::audio::volume(), if crate::audio::is_muted() { ", BISU" } else { "" }));
    if !card {
        return finish(log, t.ok, t.failed);
    }
    log.extend(crate::audio::report());

    // 2. a tone
    let tone = crate::audio::play_tone(440, 800);
    t.check(&mut log, tone, String::from("nada 440 Hz 0,8 detik dikirim (dengarkan)"));
    wait_pumping(1000);

    // 3. the mixer stream
    if crate::audio::can_stream() {
        let pcm = chord(2000);
        let (p0, _) = crate::audio::positions();
        let taken = crate::mixer::write(0, &pcm, 0);
        let q0 = crate::mixer::queued_ms(0);
        wait_pumping(300);
        let (p1, _) = crate::audio::positions();
        let q1 = crate::mixer::queued_ms(0);
        wait_pumping(2200);
        let q2 = crate::mixer::queued_ms(0);
        t.check(&mut log, taken > 0 && q0 > 1000, format!("akor 2 detik masuk mixer ({} byte, antrean {} ms)", taken, q0));
        t.check(&mut log, q1 < q0 && q2 == 0, format!("antrean mixer habis dimainkan ({} -> {} -> {} ms)", q0, q1, q2));
        if p0 != 0 || p1 != 0 {
            t.check(&mut log, p0 != p1, format!("posisi DMA keluaran bergerak ({:#x} -> {:#x})", p0, p1));
        }
    } else {
        log.push(String::from("-    kartu ini tidak streaming (mixer tidak dipakai)"));
    }

    // 4. the microphone
    if crate::audio::can_capture() {
        let _ = crate::audio::play_tone(880, 150);
        wait_pumping(400);
        let started = crate::audio::capture_start();
        t.check(&mut log, started, String::from("rekaman mikrofon dimulai (setelah bip, bicara 3 detik)"));
        let mut rec: Vec<i16> = Vec::new();
        let mut buf = alloc::vec![0i16; 8192];
        let (_, i0) = crate::audio::positions();
        let end = now_ms() + 3000;
        while now_ms() < end {
            wait_pumping(20);
            let n = crate::audio::capture_read(&mut buf);
            rec.extend_from_slice(&buf[..n]);
        }
        let (_, i1) = crate::audio::positions();
        crate::audio::capture_stop();
        let n = rec.len();
        let expect = 48_000 * 2 * 3;
        t.check(&mut log, n * 10 >= expect * 8, format!("{} sampel terekam (perlu ~{})", n, expect));
        if i0 != 0 || i1 != 0 {
            t.check(&mut log, i0 != i1, format!("posisi DMA masukan bergerak ({:#x} -> {:#x})", i0, i1));
        }
        if n > 0 {
            let peak = rec.iter().map(|s| (*s as i32).abs()).max().unwrap_or(0);
            let sum: i64 = rec.iter().map(|s| *s as i64).sum();
            let dc = sum / n as i64;
            let sq: i64 = rec.iter().map(|s| { let d = *s as i64 - dc; d * d }).sum();
            let rms = isqrt((sq / n as i64) as u64);
            let zeros = rec.iter().filter(|s| **s == 0).count();
            log.push(format!("     puncak {}, RMS {}, DC {}, nol {} dari {}", peak, rms, dc, zeros, n));
            t.check(&mut log, zeros < n, String::from("mikrofon mengirim data (bukan nol semua)"));
            t.check(
                &mut log,
                rms >= 30,
                format!("level suara cukup (RMS {}{})", rms, if rms < 30 { ": sangat pelan atau mic tidak tersambung" } else { "" }),
            );
            // play it back
            let bytes: Vec<u8> = rec.iter().flat_map(|s| s.to_le_bytes()).collect();
            if crate::audio::can_stream() {
                crate::mixer::write(0, &bytes, 0);
                wait_pumping(3300);
                log.push(String::from("     rekaman diputar ulang (dengarkan suara Anda)"));
            }
            let _ = crate::vfs::write("/disk/AUDIOREC.WAV", &wav(&bytes));
        }
    } else {
        log.push(String::from("-    tidak ada jalur mikrofon"));
    }
    finish(log, t.ok, t.failed)
}

struct Tally {
    ok: u32,
    failed: u32,
}

impl Tally {
    fn check(&mut self, log: &mut Vec<String>, pass: bool, what: String) {
        log.push(format!("{} {}", if pass { "OK   " } else { "GAGAL" }, what));
        if pass {
            self.ok += 1
        } else {
            self.failed += 1
        }
    }
}

fn isqrt(v: u64) -> u64 {
    let mut x = v;
    let mut y = (x + 1) / 2;
    while y < x {
        x = y;
        y = (x + v / x) / 2;
    }
    x
}

fn wav(data: &[u8]) -> Vec<u8> {
    let mut w = Vec::with_capacity(44 + data.len());
    w.extend_from_slice(b"RIFF");
    w.extend_from_slice(&(36 + data.len() as u32).to_le_bytes());
    w.extend_from_slice(b"WAVEfmt ");
    w.extend_from_slice(&16u32.to_le_bytes());
    w.extend_from_slice(&1u16.to_le_bytes());
    w.extend_from_slice(&2u16.to_le_bytes());
    w.extend_from_slice(&48_000u32.to_le_bytes());
    w.extend_from_slice(&(48_000u32 * 4).to_le_bytes());
    w.extend_from_slice(&4u16.to_le_bytes());
    w.extend_from_slice(&16u16.to_le_bytes());
    w.extend_from_slice(b"data");
    w.extend_from_slice(&(data.len() as u32).to_le_bytes());
    w.extend_from_slice(data);
    w
}

fn finish(mut log: Vec<String>, ok: u32, failed: u32) -> Vec<String> {
    log.push(format!("audio test: {} lulus, {} gagal", ok, failed));
    let mut text = String::new();
    for l in &log {
        text += l;
        text += "\r\n";
    }
    let saved = crate::vfs::write("/disk/AUDIOLOG.TXT", text.as_bytes()).is_ok();
    log.push(String::from(if saved { "disimpan: /disk/AUDIOLOG.TXT (+ AUDIOREC.WAV)" } else { "AUDIOLOG.TXT tidak bisa disimpan" }));
    // the terminal shows the summary; the codec table is in the file
    log.retain(|l| !l.starts_with("  0x"));
    log
}
