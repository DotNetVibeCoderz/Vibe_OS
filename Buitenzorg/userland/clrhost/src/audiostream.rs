//! Compressed audio decoded as it plays (Musik, `Buitenzorg.Media.MediaPlayer`).
//! `audiodec.rs` decodes a whole file before the first sample can be played
//! (a 20 s Opus song took ~2 s under TCG); a stream decodes frame by frame,
//! only as far as the player has asked for, and keeps what it decoded so a
//! seek backwards costs nothing.
//!
//! Natives: `AudioStreamOpen(byte[] file)` -> handle (> 0), 0 = not a format
//! we decode; `AudioStreamInfo(h)` -> `rate | channels << 20 | 16 << 24 |
//! frames << 32` (frames as the file states them; the stream may end a little
//! earlier); `AudioStreamRead(h, long offset, byte[] dst, int count)` -> bytes
//! of 16-bit PCM copied from `offset` (0 = the end); `AudioStreamFree(h)`.
//! FLAC, MP3, Ogg Vorbis / Opus and MIDI (the synthesizer, `midi::Synth`).

use alloc::boxed::Box;
use alloc::vec;
use alloc::vec::Vec;

use rustclr_core::{ArrayStorage, ClrArray, ExecResult, Interpreter, Value};

use crate::flac::Info;

enum Dec {
    Flac { p: usize, si: Info, bufs: [Vec<i64>; 8], max: usize },
    Mp3(nanomp3::SliceReader<'static, i16>),
    Vorbis { v: rustb_vorbis::Vorbis<'static>, ch: usize, buf: Vec<i16> },
    Opus { pk: Vec<Vec<u8>>, next: usize, dec: opus_pure::OpusDecoder, buf: Vec<f32>, ch: usize, skip: usize, left: usize },
    /// MIDI: trailing silence is held back (`zeros` samples) and dropped
    /// at the end, as `midi::render` trims it.
    Midi { synth: Box<crate::midi::Synth>, zeros: usize, buf: Vec<u8> },
    Done,
}

pub(crate) struct Stream {
    /// The file, leaked so the decoders can borrow it; freed in Drop after them.
    data: &'static [u8],
    dec: Dec,
    pub(crate) pcm: Vec<u8>,
    pub(crate) info: Info,
}

impl Drop for Stream {
    fn drop(&mut self) {
        self.dec = Dec::Done;
        // SAFETY: `data` came from Box::leak in `open`, and nothing borrows it
        // any more: its only borrower, the decoder, was just dropped.
        unsafe { drop(Box::from_raw(self.data as *const [u8] as *mut [u8])) };
    }
}

fn push16(pcm: &mut Vec<u8>, s: i16) {
    pcm.extend_from_slice(&s.to_le_bytes());
}

impl Stream {
    /// Decode one more frame into `pcm`; false at the end.
    pub(crate) fn step(&mut self) -> bool {
        let d = self.data;
        let more = match &mut self.dec {
            Dec::Done => false,
            Dec::Flac { p, si, bufs, max } => {
                let mut ok = false;
                while *p + 2 < d.len() && self.pcm.len() < *max {
                    match crate::flac::frame(d, *p, si, &mut self.pcm, bufs) {
                        Some(next) if next > *p => {
                            *p = next;
                            ok = true;
                            break;
                        }
                        _ => {
                            // resynchronise on the next frame header (0xFFF8 / 0xFFF9)
                            *p += 1;
                            while *p + 1 < d.len() && !(d[*p] == 0xFF && (d[*p + 1] & 0xFE) == 0xF8) {
                                *p += 1;
                            }
                        }
                    }
                }
                if self.pcm.len() > *max {
                    self.pcm.truncate(*max);
                }
                ok && self.pcm.len() < *max
            }
            Dec::Mp3(r) => match r.read_frame() {
                Ok(Some(s)) if !s.is_empty() => {
                    for x in s {
                        push16(&mut self.pcm, *x);
                    }
                    true
                }
                _ => false,
            },
            Dec::Vorbis { v, ch, buf } => {
                let n = v.get_frame_short_interleaved(*ch, buf);
                for f in buf[..n * *ch].chunks(*ch) {
                    push16(&mut self.pcm, f[0]);
                    if *ch > 1 {
                        push16(&mut self.pcm, f[1]);
                    }
                }
                n > 0
            }
            Dec::Midi { synth, zeros, buf } => {
                buf.clear();
                let more = synth.fill(buf, 2048);
                for s in buf.chunks(2) {
                    if s[0] == 0 && s[1] == 0 {
                        *zeros += 1;
                    } else {
                        for _ in 0..*zeros {
                            self.pcm.extend_from_slice(&[0, 0]);
                        }
                        *zeros = 0;
                        self.pcm.extend_from_slice(s);
                    }
                }
                more
            }
            Dec::Opus { pk, next, dec, buf, ch, skip, left } => {
                let mut ok = false;
                while *next < pk.len() && *left > 0 {
                    let p = &pk[*next];
                    *next += 1;
                    if p.is_empty() {
                        continue;
                    }
                    let Ok(n) = dec.decode(p, 5760, buf) else { break };
                    for f in buf[..n * *ch].chunks(*ch) {
                        if *skip > 0 {
                            *skip -= 1; // pre-skip
                            continue;
                        }
                        if *left == 0 {
                            break;
                        }
                        *left -= 1;
                        for x in f {
                            push16(&mut self.pcm, libm::rintf(x * 32768.0).clamp(-32768.0, 32767.0) as i16);
                        }
                    }
                    ok = true;
                    break;
                }
                ok && *left > 0
            }
        };
        if !more {
            self.dec = Dec::Done;
        }
        more
    }

    pub(crate) fn done(&self) -> bool {
        matches!(self.dec, Dec::Done)
    }
}

pub(crate) fn open(file: Vec<u8>) -> Option<Box<Stream>> {
    let data: &'static [u8] = Box::leak(file.into_boxed_slice());
    // the Stream exists at once, so its Drop frees `data` on every early return
    let mut s = Box::new(Stream { data, dec: Dec::Done, pcm: Vec::new(), info: Info { rate: 0, channels: 0, bits: 16, frames: 0 } });
    if let Some((si, p)) = crate::flac::info(data) {
        let ch = si.channels.min(2);
        let max = si.frames as usize * ch as usize * 2;
        s.info = Info { rate: si.rate, channels: ch, bits: 16, frames: si.frames };
        s.dec = Dec::Flac { p, si, bufs: Default::default(), max: if max == 0 { usize::MAX } else { max } };
    } else if nanomp3::detect(data) {
        let r = nanomp3::SliceReader::<i16>::new(data);
        let ch = match r.channels()? {
            nanomp3::Channels::Mono => 1,
            _ => 2,
        };
        let rate = r.sample_rate();
        match r.total_samples() {
            Some(frames) if rate > 0 => {
                s.info = Info { rate, channels: ch, bits: 16, frames };
                s.dec = Dec::Mp3(r);
            }
            _ => {
                // no length known: decode it whole
                drop(r);
                let (info, pcm) = crate::audiodec::mp3(data)?;
                s.info = info;
                s.pcm = pcm;
            }
        }
    } else if let Some(kind) = crate::ogg::kind(data) {
        if kind == "vorbis" {
            let mut v = rustb_vorbis::Vorbis::open(data).ok()?;
            let vi = v.info();
            if vi.channels == 0 || vi.sample_rate == 0 {
                return None;
            }
            let frames = v.stream_length_in_samples() as u64;
            v.seek_start().ok()?;
            s.info = Info { rate: vi.sample_rate, channels: vi.channels.min(2) as u32, bits: 16, frames };
            s.dec = Dec::Vorbis { v, ch: vi.channels, buf: vec![0; vi.channels * (vi.max_frame_size as usize).max(4096)] };
        } else {
            let (pk, end) = crate::ogg::packets_and_end(data);
            let head = pk.first()?;
            if head.len() < 19 || &head[..8] != b"OpusHead" || head[9] > 2 {
                return None;
            }
            let ch = head[9].clamp(1, 2) as usize;
            let pre_skip = u16::from_le_bytes([head[10], head[11]]) as usize;
            let total = if end > 0 { (end as usize).saturating_sub(pre_skip) } else { 48_000 * 60 * 20 };
            let dec = opus_pure::OpusDecoder::new(48_000, ch).ok()?;
            s.info = Info { rate: 48_000, channels: ch as u32, bits: 16, frames: total as u64 };
            // packet 0 = OpusHead, packet 1 = OpusTags, then audio
            s.dec = Dec::Opus { pk, next: 2, dec, buf: vec![0f32; 5760 * ch], ch, skip: pre_skip, left: total };
        }
    } else if data.get(..4) == Some(b"MThd".as_slice()) {
        let synth = crate::midi::Synth::new(data)?;
        // the length with the whole release tail: the stream ends a little earlier
        s.info = Info { rate: crate::midi::RATE, channels: 1, bits: 16, frames: synth.max_samples() };
        s.dec = Dec::Midi { synth: Box::new(synth), zeros: 0, buf: Vec::with_capacity(4096) };
    } else {
        return None;
    }
    if s.info.rate == 0 || s.info.channels == 0 {
        return None;
    }
    Some(s)
}

/// A stream behind the table's lock: the Vorbis decoder holds a `dyn
/// Stream` (in-memory here) that is not marked Send, but a stream is only
/// ever touched with the lock held.
struct Held(Box<Stream>);
// SAFETY: see above -- every access goes through STREAMS' lock.
unsafe impl Send for Held {}

static STREAMS: crate::netapi::Lock<Vec<Option<Held>>> = crate::netapi::Lock::new(Vec::new());

fn int(a: &[Value], i: usize) -> i64 {
    match a.get(i) {
        Some(Value::I32(v)) => *v as i64,
        Some(Value::I64(v)) => *v,
        _ => -1,
    }
}

fn stream_open(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let Some(Value::Obj(h)) = a.first() else { return Ok(Some(Value::I32(0))) };
    let file = i
        .heap
        .with::<ClrArray, _>(*h, |arr| match &arr.storage {
            ArrayStorage::U8(v) => v.clone(),
            _ => Vec::new(),
        })
        .unwrap_or_default();
    let Some(s) = i.blocking(|_| open(file)) else { return Ok(Some(Value::I32(0))) };
    let mut t = STREAMS.lock();
    let slot = match t.iter().position(|x| x.is_none()) {
        Some(n) => n,
        None => {
            t.push(None);
            t.len() - 1
        }
    };
    t[slot] = Some(Held(s));
    Ok(Some(Value::I32(slot as i32 + 1)))
}

fn stream_info(_: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let t = STREAMS.lock();
    let word = match t.get((int(a, 0) - 1) as usize).and_then(|s| s.as_ref()) {
        Some(Held(s)) => s.info.rate as u64 | (s.info.channels as u64) << 20 | 16u64 << 24 | s.info.frames << 32,
        None => 0,
    };
    Ok(Some(Value::I64(word as i64)))
}

fn stream_read(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let (h, off, count) = (int(a, 0), int(a, 1), int(a, 3));
    if h <= 0 || off < 0 || count <= 0 {
        return Ok(Some(Value::I32(-1)));
    }
    let (off, count) = (off as usize, count as usize);
    let chunk = i.blocking(|_| {
        let mut t = STREAMS.lock();
        let s = &mut t.get_mut(h as usize - 1)?.as_mut()?.0;
        while s.pcm.len() < off + count && !s.done() {
            s.step();
        }
        let end = s.pcm.len().min(off + count);
        Some(if off < end { s.pcm[off..end].to_vec() } else { Vec::new() })
    });
    let Some(chunk) = chunk else { return Ok(Some(Value::I32(-1))) };
    crate::bzapi::store_bytes(i, a, 2, &chunk);
    Ok(Some(Value::I32(chunk.len() as i32)))
}

fn stream_free(_: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let h = int(a, 0);
    let old = {
        let mut t = STREAMS.lock();
        if h > 0 {
            t.get_mut(h as usize - 1).and_then(|s| s.take())
        } else {
            None
        }
    };
    drop(old); // outside the lock
    Ok(None)
}

pub fn register(interp: &mut Interpreter) {
    let natives: [(&str, rustclr_core::interp::NativeFn); 4] =
        [("AudioStreamOpen", stream_open), ("AudioStreamInfo", stream_info), ("AudioStreamRead", stream_read), ("AudioStreamFree", stream_free)];
    for (name, f) in natives {
        interp.register_native(alloc::format!("pinvoke:buitenzorg!{}", name), f);
    }
}
