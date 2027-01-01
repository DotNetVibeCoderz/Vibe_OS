//! Characters a terminal draws itself, to the edge of the cell, so that lines
//! and blocks of neighbouring cells meet: box drawing (U+2500), blocks
//! (U+2580), Braille (U+2800), sextants (U+1FB00) and Powerline's arrows.
//!
//! Generic code without a `crate::` reference (`tools/vttest` draws with it).

use alloc::vec::Vec;

/// Arms of U+2500..U+257F, left up right down: 0 none, 1 light, 2 heavy, 3
/// double.
const ARMS: &[u8; 512] = b"\
1010202001010202101020200101020210102020010102020011002100120022\
1001200110022002011001200210022011002100120022000111012102110112\
0212022101220222110121011201110212022201210222021011201110212021\
1012201210222022111021101120212012102210122022201111211111212121\
1211111212122211122121121122222121222212122222221010202001010202\
3030030300310013003330011003300301300310033031001300330001310313\
0333310113033303303110133033313013103330313113133333000000000000\
0000000000000000100001000010000120000200002000021020010220100201";

fn arms(c: char) -> [u8; 4] {
    let i = (c as usize - 0x2500) * 4;
    core::array::from_fn(|k| ARMS[i + k] - b'0')
}

struct Cell {
    w: i32,
    h: i32,
    cov: Vec<u8>,
}

impl Cell {
    fn rect(&mut self, x0: i32, y0: i32, x1: i32, y1: i32, a: u8) {
        for y in y0.max(0)..y1.min(self.h) {
            for x in x0.max(0)..x1.min(self.w) {
                let p = &mut self.cov[(y * self.w + x) as usize];
                *p = (*p).max(a);
            }
        }
    }
    /// Coverage by a rule for points, looked at 4 x 4 times in a pixel. A
    /// point is in 1/8 pixels.
    fn by(&mut self, inside: impl Fn(i32, i32) -> bool) {
        for y in 0..self.h {
            for x in 0..self.w {
                let n = (0..16).filter(|i| inside(x * 8 + 1 + (i % 4) * 2, y * 8 + 1 + (i / 4) * 2)).count();
                let p = &mut self.cov[(y * self.w + x) as usize];
                *p = (*p).max((n * 255 / 16) as u8);
            }
        }
    }
}

/// A character that looks the same to a reader, for one no font here has.
pub fn like(c: char) -> Option<char> {
    Some(match c {
        '\u{2718}' => '\u{2717}', // ballot X
        '\u{2610}' => '\u{25A1}', // ballot box
        '\u{22C5}' => '\u{B7}',   // dot operator
        '\u{2B1D}' => '\u{25AA}', // small square
        '\u{2B25}' => '\u{25C6}', // diamond
        '\u{23F4}' => '\u{25C0}', // the triangles of a player
        '\u{23F5}' => '\u{25B6}',
        '\u{23F6}' => '\u{25B2}',
        '\u{23F7}' => '\u{25BC}',
        '\u{21B5}' => '\u{23CE}', // return
        '\u{2630}' => '\u{2261}', // menu
        _ => return None,
    })
}

/// U+25D0..U+25D3: a circle, filled on the left, right, below or above.
fn half_disc(cell: &mut Cell, side: u32) {
    let (mx, my, far) = (cell.w * 4, cell.h * 4, cell.w * 4 - 2);
    cell.by(|x, y| {
        let (dx, dy) = (x - mx, y - my);
        let filled = [dx < 0, dx > 0, dy > 0, dy < 0][side as usize];
        let d = dx * dx + dy * dy;
        d <= far * far && (filled || d >= (far - 7).pow(2))
    });
}

/// U+2612: a box with a cross in it.
fn crossed_box(cell: &mut Cell) {
    let (mx, my, far) = (cell.w * 4, cell.h * 4, cell.w * 4 - 2);
    cell.by(|x, y| {
        let (dx, dy) = ((x - mx).abs(), (y - my).abs());
        dx.max(dy) <= far && (dx.max(dy) >= far - 7 || (dx - dy).abs() <= 5)
    });
}

/// The stars and asterisks that programs turn to show they are busy
/// (U+2722..U+273D): arms around the middle of the cell, thick at the far end
/// (a flower), at the near one (a star) or even (a cross).
fn star(cell: &mut Cell, c: u32) {
    const FOUR: [(i32, i32); 4] = [(0, -256), (256, 0), (0, 256), (-256, 0)];
    const EIGHT: [(i32, i32); 8] = [(0, -256), (181, -181), (256, 0), (181, 181), (0, 256), (-181, 181), (-256, 0), (-181, -181)];
    const TWELVE: [(i32, i32); 12] =
        [(0, -256), (222, -128), (222, 128), (0, 256), (-222, 128), (-222, -128), (256, 0), (128, -222), (128, 222), (-256, 0), (-128, 222), (-128, -222)];
    let arms: &[(i32, i32)] = match c {
        0x2722..=0x2727 | 0x272B..=0x2730 => &FOUR,
        0x2731..=0x2735 | 0x2737 | 0x2738 | 0x273A => &EIGHT,
        0x2739 | 0x273C => &TWELVE,
        _ => &TWELVE[..6],
    };
    let (mx, my, far) = (cell.w * 4, cell.h * 4, cell.w * 4 - 2);
    let (near, end) = match c {
        0x2722..=0x2725 | 0x273A..=0x273D => (far / 12, far / 4),
        0x2726 | 0x2727 | 0x2734..=0x2739 => (far / 3, 1),
        _ => (far / 7, far / 7),
    };
    cell.by(|x, y| {
        let (dx, dy) = (x - mx, y - my);
        arms.iter().any(|&(ux, uy)| {
            let (along, across) = ((dx * ux + dy * uy) / 256, (dx * uy - dy * ux).abs() / 256);
            (0..=far).contains(&along) && across <= near + (end - near) * along / far
        })
    });
}

/// The coverage of character `c` in a cell of `w` x `h` pixels, if it is one
/// of these.
pub fn draw(c: char, w: usize, h: usize) -> Option<Vec<u8>> {
    let mut cell = Cell { w: w as i32, h: h as i32, cov: alloc::vec![0; w * h] };
    match c as u32 {
        0x2500..=0x257F => lines(&mut cell, c),
        // corners of text interfaces that no font here has
        0x23BE => lines(&mut cell, '\u{250C}'),
        0x23BF => lines(&mut cell, '\u{2514}'),
        0x23CB => lines(&mut cell, '\u{2510}'),
        0x23CC => lines(&mut cell, '\u{2518}'),
        0x23AF => lines(&mut cell, '\u{2500}'),
        0x23D0 => lines(&mut cell, '\u{2502}'),
        0x25D0..=0x25D3 => half_disc(&mut cell, c as u32 - 0x25D0),
        0x2612 => crossed_box(&mut cell),
        0x2722..=0x273D => star(&mut cell, c as u32),
        0x2580..=0x259F => blocks(&mut cell, c as u32),
        0x2800..=0x28FF => braille(&mut cell, c as u32 - 0x2800),
        0x1FB00..=0x1FB3B => {
            // sextants: the bits of 1..=62 without the two half blocks
            let n = c as u32 - 0x1FB00 + 1;
            let n = n + (n >= 21) as u32;
            let n = n + (n >= 42) as u32;
            for i in 0..6 {
                if n >> i & 1 != 0 {
                    let (x, y) = (i % 2, i as i32 / 2);
                    let (x0, x1) = if x == 0 { (0, cell.w / 2) } else { (cell.w / 2, cell.w) };
                    cell.rect(x0, y * cell.h / 3, x1, (y + 1) * cell.h / 3, 255);
                }
            }
        }
        0xE0B0..=0xE0B7 => arrows(&mut cell, c as u32),
        _ => return None,
    }
    Some(cell.cov)
}

/// How thick a light line is in a cell this wide.
pub fn stroke(w: usize) -> usize {
    ((w + 4) / 9).max(1)
}

fn lines(cell: &mut Cell, c: char) {
    let (w, h) = (cell.w, cell.h);
    let t = stroke(w as usize) as i32;
    let thick = |a: u8| match a {
        0 => 0,
        2 => 2 * t + (t == 1) as i32,
        _ => t,
    };
    let [l, u, r, d] = arms(c);
    match c as u32 {
        // dashed: three, four or two in a cell
        0x2504..=0x250B | 0x254C..=0x254F => {
            let n = match c as u32 {
                0x2504..=0x2507 => 3,
                0x2508..=0x250B => 4,
                _ => 2,
            };
            let gap = (w / (n * 3)).max(1);
            for i in 0..n {
                if l != 0 {
                    let y = (h - thick(l)) / 2;
                    cell.rect(i * w / n + gap / 2, y, (i + 1) * w / n - (gap + 1) / 2, y + thick(l), 255);
                } else {
                    let x = (w - thick(u)) / 2;
                    let gap = (h / (n * 4)).max(1);
                    cell.rect(x, i * h / n + gap / 2, x + thick(u), (i + 1) * h / n - (gap + 1) / 2, 255);
                }
            }
        }
        0x256D..=0x2570 => {
            // a quarter of a circle, and what is left of the way to the edges
            let (x0, y0) = ((w - t) / 2, (h - t) / 2);
            let rad = (w - x0).min(h - y0) - t / 2;
            let right = matches!(c, '╭' | '╰');
            let down = matches!(c, '╭' | '╮');
            // the middle of the circle, in 1/8 pixels
            let (mx, my) = (x0 * 8 + t * 4, y0 * 8 + t * 4);
            let ox = if right { mx + rad * 8 } else { mx - rad * 8 };
            let oy = if down { my + rad * 8 } else { my - rad * 8 };
            let (inner, outer) = (rad * 8 - t * 4, rad * 8 + t * 4);
            cell.by(|x, y| {
                let (dx, dy) = (x - ox, y - oy);
                if (dx < 0) != right || (dy < 0) != down {
                    return false;
                }
                let q = dx * dx + dy * dy;
                q >= inner * inner && q < outer * outer
            });
            if right {
                cell.rect(x0 + t / 2 + rad, y0, w, y0 + t, 255);
            } else {
                cell.rect(0, y0, x0 + t / 2 - rad + 1, y0 + t, 255);
            }
            if down {
                cell.rect(x0, y0 + t / 2 + rad, x0 + t, h, 255);
            } else {
                cell.rect(x0, 0, x0 + t, y0 + t / 2 - rad + 1, 255);
            }
        }
        0x2571..=0x2573 => {
            // the distance to the diagonal, by its length
            let (fw, fh) = (w * 8, h * 8);
            let len = root(fw * fw + fh * fh);
            let half = t * 5 * len / 8;
            let falls = |x: i32, y: i32| (x * fh - y * fw).abs() < half * 8;
            let rises = |x: i32, y: i32| ((fw - x) * fh - y * fw).abs() < half * 8;
            cell.by(|x, y| c != '╱' && falls(x, y) || c != '╲' && rises(x, y));
        }
        _ if [l, u, r, d].contains(&3) => double(cell, [l, u, r, d], t),
        _ => {
            let v = thick(u).max(thick(d)).max(t);
            let hz = thick(l).max(thick(r)).max(t);
            let (cx0, cx1) = ((w - v) / 2, (w - v) / 2 + v);
            let (cy0, cy1) = ((h - hz) / 2, (h - hz) / 2 + hz);
            let mid = |size: i32, k: i32| (size - k) / 2;
            if l != 0 {
                cell.rect(0, mid(h, thick(l)), cx1, mid(h, thick(l)) + thick(l), 255);
            }
            if r != 0 {
                cell.rect(cx0, mid(h, thick(r)), w, mid(h, thick(r)) + thick(r), 255);
            }
            if u != 0 {
                cell.rect(mid(w, thick(u)), 0, mid(w, thick(u)) + thick(u), cy1, 255);
            }
            if d != 0 {
                cell.rect(mid(w, thick(d)), cy0, mid(w, thick(d)) + thick(d), h, 255);
            }
        }
    }
}

/// Double lines: each of the two ends where it meets the lines across.
fn double(cell: &mut Cell, [l, u, r, d]: [u8; 4], t: i32) {
    let (w, h) = (cell.w, cell.h);
    // the middle lines and how far the two of a double one are from it
    let (cx, cy) = ((w - t) / 2, (h - t) / 2);
    let g = (t + 1).max(w / 6);
    // Where a line that comes along its arm ends, counted from the middle and
    // along the arm (positive = past the middle). `side` = the arm across on
    // the line's own side, `other` = the one opposite, `on` = the arm goes on.
    let end = |side: u8, other: u8, on: bool| -> i32 {
        match (side, other) {
            (3, _) => -g,
            (1, _) => 0,
            _ if on => 0,
            (_, 3) => g,
            _ => 0,
        }
    };
    let single = |a: u8, b: u8, on: bool| match (a, b) {
        (3, 3) if !on => -g,
        (3, 0) | (0, 3) if !on => g,
        _ => 0,
    };
    // horizontal arms: left ends at cx + e, right begins at cx - e
    for (arm, on, left) in [(l, r != 0, true), (r, l != 0, false)] {
        let mut line = |y: i32, e: i32| {
            if left { cell.rect(0, y, cx + e + t, y + t, 255) } else { cell.rect(cx - e, y, w, y + t, 255) }
        };
        match arm {
            3 => {
                line(cy - g, end(u, d, on));
                line(cy + g, end(d, u, on));
            }
            0 => {}
            _ => line(cy, single(u, d, on)),
        }
    }
    for (arm, on, up) in [(u, d != 0, true), (d, u != 0, false)] {
        let mut line = |x: i32, e: i32| {
            if up { cell.rect(x, 0, x + t, cy + e + t, 255) } else { cell.rect(x, cy - e, x + t, h, 255) }
        };
        match arm {
            3 => {
                line(cx - g, end(l, r, on));
                line(cx + g, end(r, l, on));
            }
            0 => {}
            _ => line(cx, single(l, r, on)),
        }
    }
}

fn blocks(cell: &mut Cell, c: u32) {
    let (w, h) = (cell.w, cell.h);
    let (hx, hy) = (w / 2, h / 2);
    let eighth = |size: i32, n: i32| ((size * n + 4) / 8).max(1);
    match c {
        0x2580 => cell.rect(0, 0, w, hy, 255),
        0x2581..=0x2588 => cell.rect(0, h - eighth(h, (c - 0x2580) as i32), w, h, 255),
        0x2589..=0x258F => cell.rect(0, 0, eighth(w, (0x2590 - c) as i32), h, 255),
        0x2590 => cell.rect(hx, 0, w, h, 255),
        0x2591..=0x2593 => cell.rect(0, 0, w, h, ((c - 0x2590) * 64) as u8),
        0x2594 => cell.rect(0, 0, w, eighth(h, 1), 255),
        0x2595 => cell.rect(w - eighth(w, 1), 0, w, h, 255),
        _ => {
            // quadrants: upper left, upper right, lower left, lower right
            const PARTS: [u8; 10] = [0b0100, 0b1000, 0b0001, 0b1101, 0b1001, 0b0111, 0b1011, 0b0010, 0b0110, 0b1110];
            let p = PARTS[(c - 0x2596) as usize];
            let at = [(0, 0, hx, hy), (hx, 0, w, hy), (0, hy, hx, h), (hx, hy, w, h)];
            for (i, (x0, y0, x1, y1)) in at.into_iter().enumerate() {
                if p >> i & 1 != 0 {
                    cell.rect(x0, y0, x1, y1, 255);
                }
            }
        }
    }
}

fn braille(cell: &mut Cell, bits: u32) {
    // dots 1 2 3 7 on the left, 4 5 6 8 on the right
    const AT: [(i32, i32); 8] = [(0, 0), (0, 1), (0, 2), (1, 0), (1, 1), (1, 2), (0, 3), (1, 3)];
    let size = (cell.w / 4).min(cell.h / 8).max(1);
    for (i, (x, y)) in AT.into_iter().enumerate() {
        if bits >> i & 1 != 0 {
            let cx = (2 * x + 1) * cell.w / 4 - size / 2;
            let cy = (2 * y + 1) * cell.h / 8 - size / 2;
            cell.rect(cx, cy, cx + size, cy + size, 255);
        }
    }
}

fn arrows(cell: &mut Cell, c: u32) {
    let (w, h) = (cell.w * 8, cell.h * 8);
    let t = stroke(cell.w as usize) as i32 * 8;
    // to the right; the others are its mirror image
    let left = matches!(c, 0xE0B2 | 0xE0B3 | 0xE0B6 | 0xE0B7);
    let flip = move |x: i32| if left { w - 1 - x } else { x };
    // how far the shape reaches at height y
    let arrow = move |y: i32| w - (2 * y - h).abs() * w / h;
    let round = move |y: i32| {
        let k = 2 * y - h;
        w * root((h * h - k * k).max(0)) / h
    };
    match c {
        0xE0B0 | 0xE0B2 => cell.by(|x, y| flip(x) < arrow(y)),
        0xE0B1 | 0xE0B3 => cell.by(|x, y| (arrow(y) - flip(x)).abs() < t),
        0xE0B4 | 0xE0B6 => cell.by(|x, y| flip(x) < round(y)),
        _ => cell.by(|x, y| flip(x) < round(y) && flip(x) >= round(y) - t),
    }
}

fn root(n: i32) -> i32 {
    if n <= 0 {
        return 0;
    }
    let mut x = 1i32 << (32 - n.leading_zeros()).div_ceil(2);
    loop {
        let y = (x + n / x) / 2;
        if y >= x {
            return x;
        }
        x = y;
    }
}
