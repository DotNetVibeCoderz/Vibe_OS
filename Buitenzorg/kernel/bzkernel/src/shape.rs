//! Rounded rectangles and ellipses, filled or as an outline, with smooth
//! edges: which pixels of a row they cover, and how much of each.
//!
//! Every row is looked at along four lines, each edge known to 1/64 of a
//! pixel. Shapes are symmetric, so only the left half is worked out. Integer
//! only. Generic code without a `crate::` reference (`tools/vttest` checks it).

const ONE: i32 = 64;
const LINES: i32 = 4;

pub fn isqrt(n: u64) -> u64 {
    if n < 2 {
        return n;
    }
    // a first guess that is never too small
    let mut x = 1u64 << (64 - n.leading_zeros()).div_ceil(2);
    loop {
        let y = (x + n / x) / 2;
        if y >= x {
            return x;
        }
        x = y;
    }
}

/// A box of `w` x `h` pixels whose corners are quarters of an ellipse.
#[derive(Clone, Copy)]
pub struct Shape {
    w: i32,
    h: i32,
    // 1/64 pixel
    rx: i32,
    ry: i32,
}

impl Shape {
    pub fn round_rect(w: i32, h: i32, radius: i32) -> Shape {
        let r = (radius.max(0) * ONE).min(w.min(h).max(0) * ONE / 2);
        Shape { w, h, rx: r, ry: r }
    }

    pub fn ellipse(w: i32, h: i32) -> Shape {
        Shape { w, h, rx: w.max(0) * ONE / 2, ry: h.max(0) * ONE / 2 }
    }

    /// The left edge on the line `y` (1/64 pixel from the top); None = the
    /// line misses the shape.
    fn left(&self, y: i32) -> Option<i32> {
        let h = self.h * ONE;
        if y < 0 || y >= h || self.w <= 0 {
            return None;
        }
        let from_middle = if y < self.ry {
            self.ry - y
        } else if y > h - self.ry {
            y - (h - self.ry)
        } else {
            return Some(0);
        };
        let (rx, ry, d) = (self.rx as u64, self.ry as u64, from_middle as u64);
        let s = isqrt((ry * ry - d * d) << 8);
        Some((rx - rx * s / (ry << 4)) as i32)
    }

    /// The rows `from..to` of the shape, or with `thickness` > 0 of its
    /// outline: `emit(row, first column, end, cover 1..=255)`.
    pub fn rows(&self, thickness: i32, from: i32, to: i32, mut emit: impl FnMut(i32, i32, i32, u8)) {
        let (w, h) = (self.w, self.h);
        if w <= 0 || h <= 0 {
            return;
        }
        let t = thickness.max(0);
        // the hole of an outline
        let hole = (t > 0 && 2 * t < w && 2 * t < h).then(|| Shape { w: w - 2 * t, h: h - 2 * t, rx: (self.rx - t * ONE).max(0), ry: (self.ry - t * ONE).max(0) });
        let middle = w * ONE / 2;
        let half = (w + 1) / 2; // the columns worked out
        for row in from.max(0)..to.min(h) {
            let top = row * ONE;
            if top >= self.ry && top + ONE <= h * ONE - self.ry {
                match &hole {
                    Some(_) if row >= t && row < h - t => {
                        emit(row, 0, t, 255);
                        emit(row, w - t, w, 255);
                    }
                    _ => emit(row, 0, w, 255),
                }
                continue;
            }
            let mut spans = [(0i32, 0i32); LINES as usize];
            for (k, s) in spans.iter_mut().enumerate() {
                let y = top + ONE / LINES / 2 + k as i32 * ONE / LINES;
                let l = self.left(y).unwrap_or(middle);
                let r = hole.as_ref().and_then(|i| i.left(y - t * ONE)).map_or(middle, |l| l + t * ONE);
                *s = (l, r.max(l));
            }
            let first = spans.iter().map(|s| s.0).min().unwrap_or(0) / ONE;
            let last_edge = spans.iter().map(|s| s.0).max().unwrap_or(0);
            let end_edge = spans.iter().map(|s| s.1).min().unwrap_or(0);
            // whole columns: all four lines cover them
            let (a, b) = ((last_edge + ONE - 1) / ONE, end_edge / ONE);
            let through = end_edge >= middle;
            if through && a < w - a {
                emit(row, a, w - a, 255);
            } else if !through && a < b {
                emit(row, a, b, 255);
                emit(row, w - b, w - a, 255);
            }
            let end = if through { a.min(half) } else { ((spans.iter().map(|s| s.1).max().unwrap_or(0) + ONE - 1) / ONE).min(half) };
            let mut px = first;
            while px < end {
                if !through && px == a && a < b {
                    px = b;
                    continue;
                }
                let (l, r) = (px * ONE, (px + 1) * ONE);
                let mut cover: i32 = spans.iter().map(|s| (s.1.min(r) - s.0.max(l)).max(0)).sum();
                let twin = w - 1 - px;
                if twin == px {
                    cover *= 2; // the other half of the middle column
                }
                let cover = (cover * 255 / (ONE * LINES)).min(255) as u8;
                if cover > 0 {
                    emit(row, px, px + 1, cover);
                    if twin != px {
                        emit(row, twin, twin + 1, cover);
                    }
                }
                px += 1;
            }
        }
    }
}
