//! Sound mixed ahead of playback, for a computer that cannot mix as fast as the song plays: the song from the
//! playhead to its end goes on a tape, and the tape starts to roll as soon as mixing will stay in front of it.

use soundcraft_mix::{Loudness, MixEngine};
use soundcraft_model::{Session, TrackId};

use crate::project::RATE;

/// What the meters show for one block of sound.
#[derive(Clone)]
pub struct Levels {
    pub tracks: Vec<(TrackId, [f32; 2])>,
    pub main: [f32; 2],
    pub loudness: Loudness,
}

impl Levels {
    pub fn of(engine: &MixEngine) -> Self {
        Self { tracks: engine.meters.iter().map(|(id, m)| (*id, m.peak)).collect(), main: engine.main_meter.peak, loudness: engine.main_loudness }
    }

    pub fn track(&self, id: TrackId) -> [f32; 2] {
        self.tracks.iter().find(|t| t.0 == id).map_or([0.0; 2], |t| t.1)
    }
}

pub fn pcm(v: f32) -> i16 {
    (v.clamp(-1.0, 1.0) * 32767.0) as i16
}

/// Mixing may get this much slower than measured before playing catches up with it.
const RESERVE: f64 = 1.5;

pub struct Tape {
    /// The part of the song, in samples, and the revision of the song that is on it.
    pub from: i64,
    pub to: i64,
    pub rev: u64,
    /// Left and right in turn, from `from` on.
    pub pcm: Vec<i16>,
    levels: Vec<Levels>,
    block: usize,
    /// It plays. Otherwise it waits for more sound.
    pub rolling: bool,
    /// Milliseconds spent so far, with what else the program did in between, and when they were last counted.
    spent: u64,
    last: u64,
}

impl Tape {
    pub fn new(from: i64, to: i64, rev: u64, block: usize, now: u64) -> Self {
        Self { from, to: to.max(from + 1), rev, pcm: Vec::new(), levels: Vec::new(), block, rolling: false, spent: 0, last: now }
    }

    /// The sample up to which there is sound.
    pub fn filled(&self) -> i64 {
        self.from + self.pcm.len() as i64 / 2
    }

    pub fn complete(&self) -> bool {
        self.filled() >= self.to
    }

    /// The tape can play from `pos` for the song of revision `rev` that ends at `end`.
    pub fn fits(&self, pos: i64, end: i64, rev: u64) -> bool {
        self.rev == rev && self.to == end && pos >= self.from && pos <= self.filled()
    }

    /// Mix the next block onto the tape.
    pub fn mix(&mut self, engine: &mut MixEngine, session: &Session, out: &mut [Vec<f32>]) {
        let at = self.filled();
        let n = (self.block as i64).min(self.to - at).max(0) as usize;
        if n == 0 {
            return;
        }
        out.iter_mut().for_each(|c| c.resize(self.block, 0.0));
        engine.render(session, at, n, out);
        self.pcm.extend(out[0][..n].iter().zip(&out[1][..n]).flat_map(|(l, r)| [pcm(*l), pcm(*r)]));
        self.levels.push(Levels::of(engine));
    }

    pub fn levels_at(&self, pos: i64) -> Option<&Levels> {
        self.levels.get(((pos - self.from).max(0) as usize / self.block).min(self.levels.len().saturating_sub(1)))
    }

    /// Count the time up to `now`. A long pause is not the computer being slow.
    pub fn count(&mut self, now: u64) {
        self.spent += now.saturating_sub(self.last).min(1000);
        self.last = now;
    }

    /// The share of the wait that is over, when the rest of the tape is mixed at the speed measured so far. From 1
    /// on, playing from `pos` will not catch up with the mixing.
    pub fn ready(&self, pos: i64) -> f32 {
        if self.complete() {
            return 1.0;
        }
        let made = (self.filled() - self.from) as f64;
        // under half a second says little about the speed
        if made < RATE as f64 / 2.0 {
            return 0.0;
        }
        let ms_per_sample = self.spent.max(1) as f64 / made;
        let slower = ms_per_sample * RATE as f64 / 1000.0 * RESERVE;
        let lead = (self.to - self.filled()) as f64 * slower - (self.to - self.filled()) as f64;
        if lead <= 0.0 { 1.0 } else { (((self.filled() - pos).max(0) as f64 / lead) as f32).min(1.0) }
    }
}
