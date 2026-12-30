//! Playing on a slow computer: how detailed the preview may be, and when there is enough sound to start.

/// The preview is up to this many times halved while playing.
pub const COARSEST: u32 = 3;

/// The detail of the preview while the film plays: 0 is full, and each step halves its width and height.
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Preview {
    pub level: u32,
    /// Pictures in a row that left time for more detail.
    spare: u32,
}

impl Preview {
    /// A picture took `total` ms, `film` ms of it for the film itself and the rest for the window.
    pub fn shown(&mut self, total: u64, film: u64) {
        if total > 70 && self.level < COARSEST && film * 4 > total {
            self.level += 1;
            self.spare = 0;
        } else if self.level > 0 && film * 4 + total.saturating_sub(film) < 50 {
            // a step finer has four times the pixels
            self.spare += 1;
            if self.spare >= 12 {
                self.level -= 1;
                self.spare = 0;
            }
        } else {
            self.spare = 0;
        }
    }
}

/// How fast sound is mixed.
#[derive(Clone, Copy, Debug, Default)]
pub struct SoundSpeed {
    ms: f64,
    of_ms: f64,
}

impl SoundSpeed {
    /// Mixing `of_ms` milliseconds of sound took `ms`.
    pub fn add(&mut self, ms: f64, of_ms: f64) {
        self.ms += ms;
        self.of_ms += of_ms;
        // what is long past counts less
        if self.of_ms > 20_000.0 {
            self.ms /= 2.0;
            self.of_ms /= 2.0;
        }
    }

    /// The share of the playing time that mixing takes; `None` until enough is mixed to tell.
    pub fn load(&self) -> Option<f64> {
        (self.of_ms >= 300.0).then(|| self.ms / self.of_ms)
    }

    /// The share of the wait that is over when `have` ms of sound are ready and `left` ms are not mixed yet. From 1 on,
    /// playing will not catch up with the mixing, even when half of the time goes to the pictures.
    pub fn ready(&self, have: f64, left: f64) -> f64 {
        if left <= 0.0 {
            return 1.0;
        }
        let Some(load) = self.load() else { return 0.0 };
        let short = left * (load * 2.2 - 1.0);
        if short <= 0.0 { 1.0 } else { (have / short).min(1.0) }
    }
}
