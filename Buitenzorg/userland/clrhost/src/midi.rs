//! A small MIDI synthesizer (no_std): Standard MIDI Files, format 0 and 1,
//! rendered to 16-bit mono PCM at 22 050 Hz.
//!
//! Parsing: every track's events merged by absolute tick, running status,
//! tempo changes (meta 0x51), note on / off, program change, controller 7
//! (volume) and 10 (pan, ignored in mono), sysex and other meta events
//! skipped. Synthesis: up to 48 voices of 2-operator FM (a modulator sine
//! bending a carrier's phase, as in the DX7 / OPL chips): one patch per
//! General MIDI family -- frequency ratios, a modulation index that moves
//! from its attack to its hold value (bright piano and pluck attacks that
//! mellow, a brass index that swells), optional modulator feedback (reed /
//! brass buzz) and the carrier's attack / decay / sustain / release; channel
//! 10 is percussion (kick, snare, hi-hat and toms from noise and pitched sine
//! drops). Everything is integer arithmetic over a sine table, so it runs the
//! same on the soft-float targets.

use alloc::vec;
use alloc::vec::Vec;

pub const RATE: u32 = 22_050;
/// Longest piece rendered (seconds).
const MAX_SECONDS: u64 = 600;
const VOICES: usize = 48;

#[derive(Clone, Copy)]
struct Event {
    tick: u64,
    order: u32,
    kind: u8, // 0x80 off, 0x90 on, 0xC0 program, 0xB0 controller, 0xFF tempo
    ch: u8,
    a: u32,
    b: u8,
}

fn vlq(d: &[u8], p: &mut usize) -> Option<u32> {
    let mut v = 0u32;
    for _ in 0..4 {
        let b = *d.get(*p)?;
        *p += 1;
        v = v << 7 | (b & 0x7F) as u32;
        if b & 0x80 == 0 {
            return Some(v);
        }
    }
    None
}

fn be32(d: &[u8], p: usize) -> Option<u32> {
    Some(u32::from_be_bytes(d.get(p..p + 4)?.try_into().ok()?))
}

/// (ticks per quarter note, events sorted by tick)
fn parse(d: &[u8]) -> Option<(u32, Vec<Event>)> {
    if d.get(..4)? != b"MThd" {
        return None;
    }
    let hlen = be32(d, 4)? as usize;
    let ntracks = u16::from_be_bytes([*d.get(10)?, *d.get(11)?]) as usize;
    let division = u16::from_be_bytes([*d.get(12)?, *d.get(13)?]) as u32;
    if division & 0x8000 != 0 || division == 0 {
        return None; // SMPTE time is not supported
    }
    let mut p = 8 + hlen;
    let mut events = Vec::new();
    let mut order = 0u32;
    for _ in 0..ntracks {
        if d.get(p..p + 4)? != b"MTrk" {
            return None;
        }
        let len = be32(d, p + 4)? as usize;
        let end = (p + 8 + len).min(d.len());
        let mut q = p + 8;
        let mut tick = 0u64;
        let mut status = 0u8;
        while q < end {
            tick += vlq(d, &mut q)? as u64;
            let mut b = *d.get(q)?;
            if b & 0x80 != 0 {
                status = b;
                q += 1;
            } else if status == 0 {
                return None;
            } else {
                b = status;
            }
            let _ = b;
            match status {
                0xFF => {
                    let ty = *d.get(q)?;
                    q += 1;
                    let l = vlq(d, &mut q)? as usize;
                    if ty == 0x51 && l == 3 {
                        let t = (*d.get(q)? as u32) << 16 | (*d.get(q + 1)? as u32) << 8 | *d.get(q + 2)? as u32;
                        events.push(Event { tick, order, kind: 0xFF, ch: 0, a: t, b: 0 });
                        order += 1;
                    }
                    q += l;
                    if ty == 0x2F {
                        break;
                    }
                }
                0xF0 | 0xF7 => {
                    let l = vlq(d, &mut q)? as usize;
                    q += l;
                }
                _ => {
                    let kind = status & 0xF0;
                    let ch = status & 0x0F;
                    let a = *d.get(q)? as u32;
                    let two = !matches!(kind, 0xC0 | 0xD0);
                    let bv = if two { *d.get(q + 1)? } else { 0 };
                    q += if two { 2 } else { 1 };
                    let kind = if kind == 0x90 && bv == 0 { 0x80 } else { kind };
                    if matches!(kind, 0x80 | 0x90 | 0xC0 | 0xB0) {
                        events.push(Event { tick, order, kind, ch, a, b: bv });
                        order += 1;
                    }
                }
            }
        }
        p = p + 8 + len;
        if p >= d.len() {
            break;
        }
    }
    events.sort_by(|x, y| x.tick.cmp(&y.tick).then(x.order.cmp(&y.order)));
    Some((division, events))
}

/// sin(2*pi*i/1024) * 32767
fn sine_table() -> Vec<i32> {
    // a quarter wave from a Taylor series in fixed point (no floats)
    let mut t = vec![0i32; 1024];
    for i in 0..1024 {
        // x in [-pi, pi) as Q16
        let x = ((i as i64 * 411_775) >> 10) - 205_887; // 2*pi*Q16 = 411775, pi = 205887
        let x2 = (x * x) >> 16;
        // sin(x) ~ x - x^3/6 + x^5/120 - x^7/5040 + x^9/362880
        let mut term = x;
        let mut sum = x;
        for k in [6i64, 20, 42, 72] {
            term = -(term * x2 >> 16) / k;
            sum += term;
        }
        // shift by half a period: table index i is the angle 2*pi*i/1024
        t[(i + 512) % 1024] = ((sum * 32767) >> 16).clamp(-32767, 32767) as i32;
    }
    t
}

/// A 2-operator FM voice (one modulator into one carrier, the DX/OPL way):
/// frequency ratios in quarters, the modulation index (radians x 256) moving
/// from `index` towards `index_hold` over `index_ms`, and the carrier's ADSR.
#[derive(Clone, Copy, PartialEq)]
struct Patch {
    carrier: u32,
    modulator: u32,
    index: i64,
    index_hold: i64,
    index_ms: u32,
    /// attack ms, decay ms, sustain 0..256, release ms
    env: (u32, u32, u32, u32),
    /// modulator feedback on itself (0..3): brass / reed buzz
    feedback: u32,
}

/// One patch per General MIDI family (program / 8).
const PATCHES: [Patch; 16] = [
    // 0 piano: bright attack mellowing out
    Patch { carrier: 4, modulator: 4, index: 900, index_hold: 180, index_ms: 700, env: (3, 1100, 30, 260), feedback: 0 },
    // 1 chromatic percussion (bells, celesta, marimba): inharmonic 1 : 3.5
    Patch { carrier: 4, modulator: 14, index: 1300, index_hold: 100, index_ms: 900, env: (2, 1400, 0, 400), feedback: 0 },
    // 2 organ: steady, a little growl
    Patch { carrier: 4, modulator: 8, index: 380, index_hold: 380, index_ms: 1, env: (8, 10, 256, 70), feedback: 1 },
    // 3 guitar: plucked, index falling fast
    Patch { carrier: 4, modulator: 12, index: 1100, index_hold: 120, index_ms: 260, env: (2, 700, 10, 160), feedback: 0 },
    // 4 bass
    Patch { carrier: 4, modulator: 4, index: 700, index_hold: 260, index_ms: 200, env: (4, 450, 110, 100), feedback: 0 },
    // 5 strings: slow bow, saw-like
    Patch { carrier: 4, modulator: 4, index: 300, index_hold: 520, index_ms: 400, env: (90, 250, 200, 320), feedback: 1 },
    // 6 ensemble / choir
    Patch { carrier: 4, modulator: 8, index: 200, index_hold: 300, index_ms: 500, env: (120, 300, 210, 400), feedback: 0 },
    // 7 brass: index swells with the attack
    Patch { carrier: 4, modulator: 4, index: 250, index_hold: 900, index_ms: 90, env: (35, 180, 190, 150), feedback: 2 },
    // 8 reed (sax, clarinet: odd harmonics from 1 : 2)
    Patch { carrier: 4, modulator: 8, index: 500, index_hold: 650, index_ms: 120, env: (25, 150, 200, 120), feedback: 1 },
    // 9 pipe / flute: almost a sine
    Patch { carrier: 4, modulator: 4, index: 160, index_hold: 90, index_ms: 150, env: (45, 100, 215, 130), feedback: 0 },
    // 10 synth lead
    Patch { carrier: 4, modulator: 4, index: 800, index_hold: 800, index_ms: 1, env: (5, 200, 170, 120), feedback: 3 },
    // 11 synth pad
    Patch { carrier: 4, modulator: 2, index: 400, index_hold: 220, index_ms: 900, env: (250, 400, 210, 600), feedback: 0 },
    // 12 synth effects
    Patch { carrier: 4, modulator: 7, index: 600, index_hold: 300, index_ms: 600, env: (60, 500, 160, 400), feedback: 1 },
    // 13 ethnic (sitar, koto: plucked, 1 : 2)
    Patch { carrier: 4, modulator: 8, index: 1000, index_hold: 300, index_ms: 400, env: (3, 900, 30, 200), feedback: 1 },
    // 14 percussive (steel drums, woodblock)
    Patch { carrier: 4, modulator: 11, index: 900, index_hold: 0, index_ms: 150, env: (1, 300, 0, 100), feedback: 0 },
    // 15 sound effects
    Patch { carrier: 4, modulator: 5, index: 1500, index_hold: 400, index_ms: 300, env: (10, 400, 100, 300), feedback: 3 },
];

#[derive(Clone, Copy, PartialEq)]
enum Timbre {
    Fm(u8),
    Drum(u8),
}

fn timbre(program: u8) -> Timbre {
    Timbre::Fm((program / 8).min(15))
}

#[derive(Clone, Copy)]
struct Voice {
    on: bool,
    ch: u8,
    note: u8,
    timbre: Timbre,
    phase: u32, // 10.22 fixed point index into the sine table
    step: u32,
    mphase: u32, // the modulator's
    mstep: u32,
    last_mod: i32, // for feedback
    amp: i32,    // 0..32767 from velocity and channel volume
    age: u32,    // samples since note on
    rel: u32,    // samples since note off (0 = held)
    noise: u32,
}

/// (attack, decay, sustain level 0..256, release) in samples
fn envelope(t: Timbre) -> (u32, u32, u32, u32) {
    let ms = |m: u32| m * RATE / 1000;
    match t {
        Timbre::Fm(p) => {
            let e = PATCHES[p as usize].env;
            (ms(e.0), ms(e.1), e.2, ms(e.3))
        }
        Timbre::Drum(_) => (ms(1), ms(150), 0, ms(50)),
    }
}

fn level(v: &Voice) -> i32 {
    let (a, d, s, r) = envelope(v.timbre);
    let mut l = if v.age < a {
        256 * v.age / a.max(1)
    } else if v.age < a + d {
        256 - (256 - s) * (v.age - a) / d.max(1)
    } else {
        s
    } as i32;
    if v.rel > 0 {
        l = l * (r.saturating_sub(v.rel)) as i32 / r.max(1) as i32;
    }
    l.max(0)
}

/// Note -> phase step (10.22 fixed point per sample): 440 Hz * 2^((n-69)/12).
fn step_for(note: u8, semitone: &[u32; 12]) -> u32 {
    // semitone[k] = step of note 60 + k (middle C octave); shift per octave
    let n = note as i32;
    let oct = (n - 60).div_euclid(12);
    let k = (n - 60).rem_euclid(12) as usize;
    let base = semitone[k];
    if oct >= 0 { base << oct.min(6) } else { base >> (-oct).min(10) }
}

fn sample(v: &mut Voice, sine: &[i32]) -> i32 {
    let idx = |ph: u32| (ph >> 22) as usize & 1023;
    let s = |ph: u32| sine[idx(ph)];
    let ph = v.phase;
    let out = match v.timbre {
        Timbre::Fm(p) => {
            let pt = &PATCHES[p as usize];
            // the index slides linearly from its attack value to its hold value
            let t = pt.index_ms * RATE / 1000;
            let idx = if v.age >= t { pt.index_hold } else { pt.index + (pt.index_hold - pt.index) * v.age as i64 / t.max(1) as i64 };
            // phase offset = sin(mod) * index rad, in 2^32 per turn: 2^32 / 2pi = 683565276
            let fb = if pt.feedback > 0 { (v.last_mod as i64 * 683_565_276 >> (17 - pt.feedback)) as u32 } else { 0 };
            let m = s(v.mphase.wrapping_add(fb));
            v.last_mod = m;
            let off = (m as i64 * idx * 683_565_276) >> 23;
            v.mphase = v.mphase.wrapping_add(v.mstep);
            s(ph.wrapping_add(off as u32))
        }
        Timbre::Drum(n) => {
            v.noise = v.noise.wrapping_mul(1_103_515_245).wrapping_add(12_345);
            let noise = ((v.noise >> 16) as i32 & 0x7FFF) - 0x4000;
            match n {
                35 | 36 => {
                    // kick: a sine falling from ~150 Hz
                    s(ph) * 2
                }
                38 | 40 => noise + s(ph) / 2, // snare
                42 | 44 | 46 => noise / 2,    // hi-hats
                41 | 43 | 45 | 47 | 48 | 50 => s(ph), // toms
                _ => noise / 2 + s(ph) / 2,
            }
        }
    };
    v.phase = v.phase.wrapping_add(v.step);
    if let Timbre::Drum(n) = v.timbre {
        if matches!(n, 35 | 36 | 41 | 43 | 45 | 47 | 48 | 50) {
            // pitch drop
            v.step = v.step - v.step / 2000;
        }
    }
    out
}

/// Render a Standard MIDI File: 16-bit mono PCM at [`RATE`] Hz, trailing
/// silence trimmed.
pub fn render(d: &[u8]) -> Option<Vec<u8>> {
    let mut synth = Synth::new(d)?;
    let mut out: Vec<u8> = Vec::new();
    while synth.fill(&mut out, 1 << 16) {}
    // trim trailing silence
    while out.len() >= 2 && out[out.len() - 2] == 0 && out[out.len() - 1] == 0 {
        out.truncate(out.len() - 2);
    }
    if out.is_empty() {
        return None;
    }
    Some(out)
}

enum Stage {
    Events,
    Tail,
    Done,
}

/// The synthesizer as a state machine, so a player can take a piece a
/// little at a time (`audiostream.rs`); `render` runs it to the end. Trailing
/// silence is the caller's to trim.
pub struct Synth {
    division: u32,
    events: Vec<Event>,
    next: usize,
    sine: Vec<i32>,
    semitone: [u32; 12],
    voices: [Voice; VOICES],
    program: [u8; 16],
    volume: [u32; 16],
    tempo: u64, // microseconds per quarter note
    tick: u64,
    written: u64,
    frac: u64,    // sub-sample remainder, in microseconds * RATE
    pending: u64, // samples to render before the next event / the end of the tail
    stage: Stage,
}

impl Synth {
    pub fn new(d: &[u8]) -> Option<Synth> {
        let (division, events) = parse(d)?;
        // phase step of C4..B4: f * 2^32 / RATE, f = 261.63 * 2^(k/12)
        const C4_MILLIHZ: [u64; 12] = [261_626, 277_183, 293_665, 311_127, 329_628, 349_228, 369_994, 391_995, 415_305, 440_000, 466_164, 493_883];
        let mut semitone = [0u32; 12];
        for (k, f) in C4_MILLIHZ.iter().enumerate() {
            semitone[k] = ((f << 32) / (RATE as u64 * 1000)) as u32;
        }
        let voice = Voice { on: false, ch: 0, note: 0, timbre: Timbre::Fm(0), phase: 0, step: 0, mphase: 0, mstep: 0, last_mod: 0, amp: 0, age: 0, rel: 0, noise: 1 };
        Some(Synth {
            division,
            events,
            next: 0,
            sine: sine_table(),
            semitone,
            voices: [voice; VOICES],
            program: [0; 16],
            volume: [100; 16],
            tempo: 500_000,
            tick: 0,
            written: 0,
            frac: 0,
            pending: 0,
            stage: Stage::Events,
        })
    }

    /// The length if the last notes rang out the whole tail: an upper bound
    /// (the trimmed piece ends earlier), in samples.
    pub fn max_samples(&self) -> u64 {
        let (mut tick, mut tempo, mut frac, mut n) = (0u64, 500_000u64, 0u64, 0u64);
        let den = self.division as u64 * 1_000_000;
        for e in &self.events {
            if e.tick > tick {
                let num = (e.tick - tick) * tempo * RATE as u64 + frac;
                n += num / den;
                frac = num % den;
                tick = e.tick;
            }
            if e.kind == 0xFF {
                tempo = (e.a as u64).max(1);
            }
        }
        (n + 3 * RATE as u64).min(MAX_SECONDS * RATE as u64)
    }

    /// Append up to `budget` samples (16-bit LE) to `out`; false once the
    /// piece is over (nothing more will come).
    pub fn fill(&mut self, out: &mut Vec<u8>, mut budget: u64) -> bool {
        let max_samples = MAX_SECONDS * RATE as u64;
        while budget > 0 {
            if self.pending > 0 {
                let n = self.pending.min(budget);
                self.render(n, out);
                self.pending -= n;
                budget -= n;
                continue;
            }
            match self.stage {
                Stage::Done => return false,
                Stage::Tail => {
                    self.stage = Stage::Done;
                    return false;
                }
                Stage::Events => {}
            }
            if self.written >= max_samples || self.next >= self.events.len() {
                // let the last notes ring out (at most 3 s)
                for v in self.voices.iter_mut().filter(|v| v.on && v.rel == 0) {
                    v.rel = 1;
                }
                self.pending = if self.written >= max_samples { 0 } else { (3 * RATE) as u64 };
                self.stage = Stage::Tail;
                continue;
            }
            let e = self.events[self.next];
            if e.tick > self.tick {
                // ticks -> samples at the current tempo (carry the remainder)
                let us = (e.tick - self.tick) * self.tempo;
                let num = us * RATE as u64 + self.frac;
                let den = self.division as u64 * 1_000_000;
                self.pending = num / den;
                self.frac = num % den;
                self.tick = e.tick;
                continue;
            }
            self.next += 1;
            self.apply(&e);
        }
        !matches!(self.stage, Stage::Done)
    }

    fn render(&mut self, samples: u64, out: &mut Vec<u8>) {
        let max_samples = MAX_SECONDS * RATE as u64;
        for _ in 0..samples {
            if self.written >= max_samples {
                return;
            }
            let mut mix: i32 = 0;
            for v in self.voices.iter_mut().filter(|v| v.on) {
                let l = level(v);
                if v.rel > 0 && l == 0 || v.age > RATE * 20 && v.rel == 0 && matches!(v.timbre, Timbre::Drum(_)) {
                    v.on = false;
                    continue;
                }
                let s = sample(v, &self.sine);
                mix += (s * l >> 8) * v.amp >> 15;
                v.age += 1;
                if v.rel > 0 {
                    v.rel += 1;
                }
            }
            let s = (mix / 3).clamp(-32767, 32767) as i16;
            out.extend_from_slice(&s.to_le_bytes());
            self.written += 1;
        }
    }

    fn apply(&mut self, e: &Event) {
        let ch = e.ch as usize;
        match e.kind {
            0xFF => self.tempo = (e.a as u64).max(1),
            0xC0 => self.program[ch] = e.a as u8,
            0xB0 if e.a == 7 => self.volume[ch] = e.b as u32,
            0x90 => {
                let semitone = &self.semitone;
                let voices = &mut self.voices;
                let drum = ch == 9;
                let t = if drum { Timbre::Drum(e.a as u8) } else { timbre(self.program[ch]) };
                let note = e.a as u8;
                let step = if drum {
                    match e.a {
                        35 | 36 => step_for(31, semitone), // ~49 Hz falling
                        38 | 40 => step_for(55, semitone),
                        n => step_for((n as u8).saturating_add(10).min(90), semitone),
                    }
                } else {
                    step_for(note, semitone)
                };
                // a free voice, else the oldest released one, else the oldest
                let slot = voices
                    .iter()
                    .position(|v| !v.on)
                    .or_else(|| (0..VOICES).filter(|&i| voices[i].rel > 0).max_by_key(|&i| voices[i].rel))
                    .unwrap_or_else(|| (0..VOICES).max_by_key(|&i| voices[i].age).unwrap_or(0));
                let amp = (e.b as i32 * 258) * self.volume[ch] as i32 / 127;
                let (step, mstep) = match t {
                    Timbre::Fm(p) => {
                        let pt = &PATCHES[p as usize];
                        ((step as u64 * pt.carrier as u64 / 4) as u32, (step as u64 * pt.modulator as u64 / 4) as u32)
                    }
                    Timbre::Drum(_) => (step, 0),
                };
                voices[slot] = Voice { on: true, ch: e.ch, note, timbre: t, phase: 0, step, mphase: 0, mstep, last_mod: 0, amp, age: 0, rel: 0, noise: 0x1234_5678 ^ e.tick as u32 };
            }
            0x80 => {
                for v in self.voices.iter_mut() {
                    if v.on && v.rel == 0 && v.ch == e.ch && v.note == e.a as u8 && !matches!(v.timbre, Timbre::Drum(_)) {
                        v.rel = 1;
                    }
                }
            }
            _ => {}
        }
    }
}
