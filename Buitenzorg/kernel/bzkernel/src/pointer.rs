//! The pointer's shapes: small vector drawings (polygons and strokes with
//! round ends) turned into anti-aliased pictures, each with its hot spot.
//! Generic code without state; `wm.rs` keeps the pictures it made and picks
//! the shape (`bz_abi::cursor`), `tools/vttest` draws them all on a sheet.

use alloc::vec;
use alloc::vec::Vec;
use crate::shape::isqrt;

/// Coordinates are hundredths of a pixel at scale 1; the hot spot is (0, 0).
enum Part {
    Poly(&'static [(i32, i32)]),
    /// From, to, radius.
    Stroke((i32, i32), (i32, i32), i32),
    /// Centre, radius, half the width of the line.
    Ring((i32, i32), i32, i32),
}
use Part::*;

/// Width of the contrasting line around a shape.
const LINE: i32 = 115;

const ARROW: &[Part] = &[Poly(&[(60, 60), (60, 1610), (460, 1240), (740, 1880), (1010, 1760), (735, 1130), (1270, 1130)])];
const HAND: &[Part] = &[
    Stroke((0, 100), (0, 1100), 150),
    Stroke((320, 640), (320, 1100), 150),
    Stroke((630, 710), (630, 1150), 150),
    Stroke((930, 830), (930, 1250), 140),
    Stroke((-390, 1010), (0, 1500), 150),
    Poly(&[(-150, 900), (1070, 900), (1070, 1350), (860, 1900), (100, 1900), (-150, 1500)]),
];
const TEXT: &[Part] = &[
    Stroke((50, -650), (50, 650), 50),
    Stroke((-10, -700), (-250, -750), 50),
    Stroke((110, -700), (350, -750), 50),
    Stroke((-10, 700), (-250, 750), 50),
    Stroke((110, 700), (350, 750), 50),
];
const WE: &[Part] = &[
    Stroke((-500, 0), (500, 0), 100),
    Poly(&[(-1000, 0), (-480, -480), (-480, 480)]),
    Poly(&[(1000, 0), (480, -480), (480, 480)]),
];
const NS: &[Part] = &[
    Stroke((0, -500), (0, 500), 100),
    Poly(&[(0, -1000), (-480, -480), (480, -480)]),
    Poly(&[(0, 1000), (-480, 480), (480, 480)]),
];
const NWSE: &[Part] = &[
    Stroke((-330, -330), (330, 330), 85),
    Poly(&[(-720, -720), (-30, -640), (-640, -30)]),
    Poly(&[(720, 720), (30, 640), (640, 30)]),
];
const NESW: &[Part] = &[
    Stroke((330, -330), (-330, 330), 85),
    Poly(&[(720, -720), (30, -640), (640, -30)]),
    Poly(&[(-720, 720), (-30, 640), (-640, 30)]),
];
const MOVE: &[Part] = &[
    Stroke((-600, 0), (600, 0), 100),
    Stroke((0, -600), (0, 600), 100),
    Poly(&[(-1000, 0), (-640, -330), (-640, 330)]),
    Poly(&[(1000, 0), (640, -330), (640, 330)]),
    Poly(&[(0, -1000), (-330, -640), (330, -640)]),
    Poly(&[(0, 1000), (-330, 640), (330, 640)]),
];
/// An hourglass; the sand is the gap in the middle.
const WAIT: &[Part] = &[
    Stroke((-520, -860), (520, -860), 85),
    Stroke((-520, 860), (520, 860), 85),
    Poly(&[(-420, -780), (420, -780), (420, -480), (60, 0), (420, 480), (420, 780), (-420, 780), (-420, 480), (-60, 0), (-420, -480)]),
];
const CROSS: &[Part] = &[Stroke((-850, 50), (950, 50), 50), Stroke((50, -850), (50, 950), 50)];
const NO: &[Part] = &[Ring((0, 0), 720, 110), Stroke((-500, -500), (500, 500), 110)];

fn parts(shape: u8) -> &'static [Part] {
    use bz_abi::cursor as c;
    match shape as u64 {
        c::HAND => HAND,
        c::TEXT => TEXT,
        c::SIZE_WE => WE,
        c::SIZE_NS => NS,
        c::SIZE_NWSE => NWSE,
        c::SIZE_NESW => NESW,
        c::MOVE => MOVE,
        c::WAIT => WAIT,
        c::CROSS => CROSS,
        c::NO => NO,
        c::NONE => &[],
        _ => ARROW,
    }
}

/// How far a point is from the segment a..b.
fn from_segment(p: (i32, i32), a: (i32, i32), b: (i32, i32)) -> i32 {
    let (px, py) = ((p.0 - a.0) as i64, (p.1 - a.1) as i64);
    let (dx, dy) = ((b.0 - a.0) as i64, (b.1 - a.1) as i64);
    let len = dx * dx + dy * dy;
    let t = if len == 0 { 0 } else { ((px * dx + py * dy) * 1024 / len).clamp(0, 1024) };
    let (ex, ey) = (px - dx * t / 1024, py - dy * t / 1024);
    isqrt((ex * ex + ey * ey) as u64) as i32
}

impl Part {
    /// Distance from the drawing; 0 or less = inside.
    fn distance(&self, p: (i32, i32)) -> i32 {
        match *self {
            Stroke(a, b, r) => from_segment(p, a, b) - r,
            Ring(c, r, half) => {
                let (dx, dy) = ((p.0 - c.0) as i64, (p.1 - c.1) as i64);
                (isqrt((dx * dx + dy * dy) as u64) as i32 - r).abs() - half
            }
            Poly(points) => {
                let mut inside = false;
                let mut near = i32::MAX;
                let mut a = points[points.len() - 1];
                for &b in points {
                    if (a.1 > p.1) != (b.1 > p.1) {
                        let x = a.0 as i64 + (p.1 - a.1) as i64 * (b.0 - a.0) as i64 / (b.1 - a.1) as i64;
                        inside ^= (p.0 as i64) < x;
                    }
                    near = near.min(from_segment(p, a, b));
                    a = b;
                }
                if inside { 0 } else { near }
            }
        }
    }

    fn bounds(&self) -> (i32, i32, i32, i32) {
        match *self {
            Stroke(a, b, r) => (a.0.min(b.0) - r, a.1.min(b.1) - r, a.0.max(b.0) + r, a.1.max(b.1) + r),
            Ring(c, r, h) => (c.0 - r - h, c.1 - r - h, c.0 + r + h, c.1 + r + h),
            Poly(p) => p.iter().fold((i32::MAX, i32::MAX, i32::MIN, i32::MIN), |b, q| (b.0.min(q.0), b.1.min(q.1), b.2.max(q.0), b.3.max(q.1))),
        }
    }
}

/// Where the picture of a shape lies around the hot spot: x, y, w, h.
pub fn rect(shape: u8, scale: i32) -> (i32, i32, i32, i32) {
    let p = parts(shape);
    if p.is_empty() {
        return (0, 0, 0, 0);
    }
    let b = p.iter().fold((i32::MAX, i32::MAX, i32::MIN, i32::MIN), |a, q| {
        let q = q.bounds();
        (a.0.min(q.0), a.1.min(q.1), a.2.max(q.2), a.3.max(q.3))
    });
    let (x0, y0) = (((b.0 - LINE) * scale).div_euclid(100), ((b.1 - LINE) * scale).div_euclid(100));
    let (x1, y1) = (-(-(b.2 + LINE) * scale).div_euclid(100), -(-(b.3 + LINE) * scale).div_euclid(100));
    (x0, y0, x1 - x0, y1 - y0)
}

/// A drawn shape: per pixel how much of it is covered (0..=255) and how much
/// of that is the shape itself rather than the line around it (0..=255).
pub struct Picture {
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
    pub px: Vec<(u8, u8)>,
}

pub fn picture(shape: u8, scale: i32) -> Picture {
    let (x, y, w, h) = rect(shape, scale);
    let mut px = vec![(0u8, 0u8); (w * h) as usize];
    let p = parts(shape);
    for row in 0..h {
        for col in 0..w {
            let (mut fill, mut line) = (0u32, 0u32);
            for i in 0..16 {
                // 4 x 4 samples a pixel
                let at = |v: i32, n: i32| (v * 800 + n * 200 + 100) / (8 * scale);
                let q = (at(x + col, i % 4), at(y + row, i / 4));
                let d = p.iter().map(|k| k.distance(q)).min().unwrap_or(i32::MAX);
                if d <= 0 {
                    fill += 1;
                } else if d <= LINE {
                    line += 1;
                }
            }
            let all = fill + line;
            if all != 0 {
                px[(row * w + col) as usize] = ((all * 255 / 16) as u8, (fill * 255 / all) as u8);
            }
        }
    }
    Picture { x, y, w, h, px }
}

/// The line's colour for a pointer of colour `fill`: dark around a light one.
pub fn line_color(fill: u32) -> u32 {
    let (r, g, b) = (fill >> 16 & 0xFF, fill >> 8 & 0xFF, fill & 0xFF);
    if r * 3 + g * 6 + b > 1300 { 0x0E1713 } else { 0xF7FAF8 }
}

/// Every shape at every scale has a picture with a solid middle and soft
/// edges, and the arrow's hot spot is its tip.
pub fn self_test() -> bool {
    (0..bz_abi::cursor::COUNT as u8).filter(|&s| s as u64 != bz_abi::cursor::NONE).all(|s| {
        (1..=3).all(|scale| {
            let p = picture(s, scale);
            let solid = p.px.iter().filter(|a| a.0 == 255 && a.1 == 255).count();
            let soft = p.px.iter().filter(|a| a.0 > 0 && a.0 < 255).count();
            let tip = -p.x >= 0 && -p.x < p.w && -p.y >= 0 && -p.y < p.h;
            soft > 0 && tip && solid > 0
        })
    })
}
