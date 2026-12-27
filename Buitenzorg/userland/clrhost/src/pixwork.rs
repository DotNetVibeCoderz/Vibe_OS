//! Work on whole pictures (`int[]` of 0xAARRGGBB) for `Buitenzorg.Media.Pixels`:
//! smooth scaling, a cross-fade, and the image viewer's filters. Pure integer
//! code without `crate::` references, so it runs in a test on a PC as well.

use alloc::vec;
use alloc::vec::Vec;

#[inline]
fn ch(p: i32) -> [i32; 3] {
    [p >> 16 & 255, p >> 8 & 255, p & 255]
}

#[inline]
fn rgb(old: i32, c: [i32; 3]) -> i32 {
    old & 0xFF00_0000u32 as i32 | c[0].clamp(0, 255) << 16 | c[1].clamp(0, 255) << 8 | c[2].clamp(0, 255)
}

/// For each output position the source positions it covers with 8-bit weights
/// (their sum is 256): the average when shrinking, linear when enlarging.
/// `from`/`len` are the source range in 1/256 pixels.
fn weights(from: i64, len: i64, size: i64, out: usize) -> Vec<(usize, Vec<i32>)> {
    let step = len / out.max(1) as i64;
    (0..out as i64)
        .map(|i| {
            let centre = from + len * (2 * i + 1) / (2 * out as i64);
            // a triangle, as wide as an output pixel but never less than a source one
            let half = step.max(256);
            let first = ((centre - half - 128).div_euclid(256) + 1).max(0);
            let last = ((centre + half - 128).div_euclid(256)).min(size - 1);
            let (first, last) = if first > last { (first.min(size - 1), first.min(size - 1)) } else { (first, last) };
            let raw: Vec<i64> = (first..=last).map(|s| (half - (s * 256 + 128 - centre).abs()).max(0)).collect();
            let sum = raw.iter().sum::<i64>().max(1);
            let mut w: Vec<i32> = raw.iter().map(|r| (r * 256 / sum) as i32).collect();
            let rest = 256 - w.iter().sum::<i32>();
            let big = (0..w.len()).max_by_key(|&k| w[k]).unwrap_or(0);
            w[big] += rest;
            (first as usize, w)
        })
        .collect()
}

/// The rectangle (sx, sy, srw, srh) of `src` (sw x sh), in whole pixels,
/// smoothly scaled to all of `dst` (dw x dh).
#[allow(clippy::too_many_arguments)]
pub fn scale(dst: &mut [i32], dw: usize, dh: usize, src: &[i32], sw: usize, sh: usize, sx: i64, sy: i64, srw: i64, srh: i64) -> bool {
    if dw == 0 || dh == 0 || sw == 0 || sh == 0 || srw <= 0 || srh <= 0 || dst.len() < dw * dh || src.len() < sw * sh {
        return false;
    }
    let columns = weights(sx * 256, srw * 256, sw as i64, dw);
    let rows = weights(sy * 256, srh * 256, sh as i64, dh);
    // rows first, one output row at a time: no picture-sized buffer between
    let mut line = vec![[0i32; 4]; sw];
    for (y, (top, wy)) in rows.iter().enumerate() {
        line.fill([0; 4]);
        for (k, &w) in wy.iter().enumerate() {
            let row = &src[(top + k) * sw..(top + k + 1) * sw];
            for (l, &p) in line.iter_mut().zip(row) {
                l[0] += (p >> 24 & 255) * w;
                l[1] += (p >> 16 & 255) * w;
                l[2] += (p >> 8 & 255) * w;
                l[3] += (p & 255) * w;
            }
        }
        for (d, (left, wx)) in dst[y * dw..(y + 1) * dw].iter_mut().zip(&columns) {
            let mut a = [32768i32; 4];
            for (l, &w) in line[*left..*left + wx.len()].iter().zip(wx) {
                for c in 0..4 {
                    a[c] += l[c] * w;
                }
            }
            *d = (a[0] >> 16) << 24 | (a[1] >> 16) << 16 | (a[2] >> 16) << 8 | a[3] >> 16;
        }
    }
    true
}

/// A picture and where in it the output begins.
pub struct From<'a> {
    pub px: &'a [i32],
    pub w: usize,
    pub x: usize,
    pub y: usize,
}

/// `dst` = `a` with `t`/256 of `b` over it.
pub fn mix(dst: &mut [i32], w: usize, h: usize, a: From, b: From, t: i32) -> bool {
    let fits = |p: &From| p.x + w <= p.w && (p.y + h) * p.w <= p.px.len();
    if dst.len() < w * h || !fits(&a) || !fits(&b) {
        return false;
    }
    let t = t.clamp(0, 256) as u32;
    for y in 0..h {
        let ra = &a.px[(a.y + y) * a.w + a.x..][..w];
        let rb = &b.px[(b.y + y) * b.w + b.x..][..w];
        let d = &mut dst[y * w..(y + 1) * w];
        match t {
            0 => d.copy_from_slice(ra),
            256 => d.copy_from_slice(rb),
            _ => {
                for ((d, &p), &q) in d.iter_mut().zip(ra).zip(rb) {
                    let (p, q) = (p as u32, q as u32);
                    let br = ((p & 0xFF00FF) * (256 - t) + (q & 0xFF00FF) * t) >> 8 & 0xFF00FF;
                    let g = ((p >> 8 & 0xFF) * (256 - t) + (q >> 8 & 0xFF) * t) & 0xFF00;
                    *d = (0xFF00_0000 | br | g) as i32;
                }
            }
        }
    }
    true
}

/// The filters, by the number `Pixels.Filter` uses.
pub mod kind {
    pub const GRAY: i64 = 1;
    pub const SEPIA: i64 = 2;
    pub const INVERT: i64 = 3;
    /// brightness, contrast, saturation, warmth: -100..=100 each
    pub const ADJUST: i64 = 4;
    /// radius
    pub const BLUR: i64 = 5;
    /// strength in percent
    pub const SHARPEN: i64 = 6;
    pub const EMBOSS: i64 = 7;
    /// levels per channel
    pub const POSTERIZE: i64 = 8;
    /// block size
    pub const PIXELATE: i64 = 9;
    /// radius: flat patches with sharp edges, as if painted
    pub const PAINT: i64 = 10;
    /// a pencil drawing
    pub const SKETCH: i64 = 11;
    /// strength in percent
    pub const VIGNETTE: i64 = 12;
    pub const VINTAGE: i64 = 13;
    /// dots of ink; cell size
    pub const HALFTONE: i64 = 14;
    /// flat colours with dark outlines
    pub const COMIC: i64 = 15;
    /// two inks: dark colour, light colour
    pub const DUOTONE: i64 = 16;
}

fn luma(p: i32) -> i32 {
    let c = ch(p);
    (c[0] * 77 + c[1] * 151 + c[2] * 28) >> 8
}

fn each(px: &mut [i32], f: impl Fn([i32; 3], i32) -> [i32; 3]) {
    for p in px {
        *p = rgb(*p, f(ch(*p), luma(*p)));
    }
}

/// One pass of a running average along rows (`stride` 1) or columns.
fn box_pass(px: &mut [i32], count: usize, len: usize, line: usize, stride: usize, r: usize, buf: &mut Vec<i32>) {
    let n = (2 * r + 1) as i32;
    for l in 0..count {
        let at = |i: usize| l * line + i * stride;
        buf.clear();
        buf.extend((0..len).map(|i| px[at(i)]));
        let get = |i: i64| ch(buf[i.clamp(0, len as i64 - 1) as usize]);
        let mut sum = [0i32; 3];
        for i in -(r as i64)..=r as i64 {
            let c = get(i);
            for k in 0..3 {
                sum[k] += c[k];
            }
        }
        for i in 0..len {
            px[at(i)] = rgb(buf[i], [(sum[0] + n / 2) / n, (sum[1] + n / 2) / n, (sum[2] + n / 2) / n]);
            let (gone, new) = (get(i as i64 - r as i64), get(i as i64 + r as i64 + 1));
            for k in 0..3 {
                sum[k] += new[k] - gone[k];
            }
        }
    }
}

/// Three running averages each way: close to a Gaussian, at any radius the
/// same price.
fn blur(px: &mut [i32], w: usize, h: usize, r: usize) {
    if r == 0 {
        return;
    }
    let mut buf = Vec::new();
    let each = r.div_ceil(2).max(1);
    for _ in 0..3 {
        box_pass(px, h, w, w, 1, each, &mut buf);
        box_pass(px, w, h, 1, w, each, &mut buf);
    }
}

/// How strongly the brightness changes at each pixel (Sobel), 0..=255.
fn edges(px: &[i32], w: usize, h: usize) -> Vec<u8> {
    let l: Vec<i32> = px.iter().map(|&p| luma(p)).collect();
    let at = |x: i64, y: i64| l[y.clamp(0, h as i64 - 1) as usize * w + x.clamp(0, w as i64 - 1) as usize];
    let mut out = Vec::with_capacity(px.len());
    for y in 0..h as i64 {
        for x in 0..w as i64 {
            let gx = at(x + 1, y - 1) + 2 * at(x + 1, y) + at(x + 1, y + 1) - at(x - 1, y - 1) - 2 * at(x - 1, y) - at(x - 1, y + 1);
            let gy = at(x - 1, y + 1) + 2 * at(x, y + 1) + at(x + 1, y + 1) - at(x - 1, y - 1) - 2 * at(x, y - 1) - at(x + 1, y - 1);
            out.push(((gx.abs() + gy.abs()) / 4).min(255) as u8);
        }
    }
    out
}

/// Kuwahara: of the four squares around a pixel, the average of the calmest.
/// Sums over rectangles come from integral pictures.
fn paint(px: &mut [i32], w: usize, h: usize, r: usize) {
    let r = r.clamp(1, 12);
    let line = w + 1;
    let mut sums = vec![[0i64; 5]; line * (h + 1)]; // r g b l l*l
    for y in 0..h {
        let mut row = [0i64; 5];
        for x in 0..w {
            let c = ch(px[y * w + x]);
            let l = luma(px[y * w + x]) as i64;
            for (s, v) in row.iter_mut().zip([c[0] as i64, c[1] as i64, c[2] as i64, l, l * l]) {
                *s += v;
            }
            for k in 0..5 {
                sums[(y + 1) * line + x + 1][k] = sums[y * line + x + 1][k] + row[k];
            }
        }
    }
    for y in 0..h {
        for x in 0..w {
            let mut best = (i64::MAX, [0i64; 5], 1i64);
            for (x0, y0) in [(x as i64 - r as i64, y as i64 - r as i64), (x as i64, y as i64 - r as i64), (x as i64 - r as i64, y as i64), (x as i64, y as i64)] {
                let (x1, y1) = (((x0 + r as i64 + 1).min(w as i64)) as usize, ((y0 + r as i64 + 1).min(h as i64)) as usize);
                let (x0, y0) = (x0.max(0) as usize, y0.max(0) as usize);
                let n = ((x1 - x0) * (y1 - y0)) as i64;
                let mut s = [0i64; 5];
                for k in 0..5 {
                    s[k] = sums[y1 * line + x1][k] - sums[y0 * line + x1][k] - sums[y1 * line + x0][k] + sums[y0 * line + x0][k];
                }
                let spread = (s[4] * n - s[3] * s[3]) * 64 / (n * n);
                if spread < best.0 {
                    best = (spread, s, n);
                }
            }
            let (_, s, n) = best;
            px[y * w + x] = rgb(px[y * w + x], [(s[0] / n) as i32, (s[1] / n) as i32, (s[2] / n) as i32]);
        }
    }
}

fn posterize(px: &mut [i32], levels: i32) {
    let n = levels.clamp(2, 32) - 1;
    each(px, |c, _| c.map(|v| (v * n + 127) / 255 * 255 / n));
}

fn vignette(px: &mut [i32], w: usize, h: usize, strength: i32) {
    let (cx, cy) = (w as i64 / 2, h as i64 / 2);
    let far = (cx * cx + cy * cy).max(1);
    for y in 0..h {
        for x in 0..w {
            let d = (x as i64 - cx).pow(2) + (y as i64 - cy).pow(2);
            // nothing until 30 % of the way (squared), then darker outwards
            let k = 256 - ((d * 256 / far - 77).max(0) * strength as i64 / 100) as i32;
            let p = &mut px[y * w + x];
            *p = rgb(*p, ch(*p).map(|v| v * k.max(0) >> 8));
        }
    }
}

/// Apply filter `kind` to `px` (w x h) in place; `p` are its settings.
pub fn filter(px: &mut [i32], w: usize, h: usize, kind: i64, p: [i32; 4]) -> bool {
    use self::kind::*;
    if w == 0 || h == 0 || px.len() < w * h {
        return false;
    }
    let px = &mut px[..w * h];
    match kind {
        GRAY => each(px, |_, l| [l; 3]),
        SEPIA => each(px, |c, _| {
            [(c[0] * 101 + c[1] * 197 + c[2] * 48) >> 8, (c[0] * 89 + c[1] * 176 + c[2] * 43) >> 8, (c[0] * 70 + c[1] * 137 + c[2] * 34) >> 8]
        }),
        INVERT => each(px, |c, _| c.map(|v| 255 - v)),
        ADJUST => {
            let [bright, contrast, sat, warm] = p.map(|v| v.clamp(-100, 100));
            // contrast -100 = one grey, +100 = 3 times as steep
            let k = if contrast < 0 { 256 + contrast * 256 / 100 } else { 256 + contrast * 512 / 100 };
            let s = if sat < 0 { 256 + sat * 256 / 100 } else { 256 + sat * 384 / 100 };
            each(px, |c, l| {
                let mut o = [0; 3];
                for i in 0..3 {
                    let v = l + ((c[i] - l) * s >> 8);
                    o[i] = 128 + ((v - 128) * k >> 8) + bright * 128 / 100;
                }
                o[0] += warm * 40 / 100;
                o[2] -= warm * 40 / 100;
                o
            });
        }
        BLUR => blur(px, w, h, p[0].clamp(0, 200) as usize),
        SHARPEN => {
            let mut soft = px.to_vec();
            blur(&mut soft, w, h, 2);
            let k = p[0].clamp(0, 400) * 256 / 100;
            for (o, s) in px.iter_mut().zip(&soft) {
                let (a, b) = (ch(*o), ch(*s));
                *o = rgb(*o, [0, 1, 2].map(|i| a[i] + ((a[i] - b[i]) * k >> 8)));
            }
        }
        EMBOSS => {
            let l: Vec<i32> = px.iter().map(|&p| luma(p)).collect();
            for y in 0..h {
                for x in 0..w {
                    let a = l[y.saturating_sub(1) * w + x.saturating_sub(1)];
                    let b = l[(y + 1).min(h - 1) * w + (x + 1).min(w - 1)];
                    px[y * w + x] = rgb(px[y * w + x], [128 + (a - b) * 2; 3]);
                }
            }
        }
        POSTERIZE => posterize(px, p[0]),
        PIXELATE => {
            let n = p[0].clamp(2, 256) as usize;
            for by in (0..h).step_by(n) {
                for bx in (0..w).step_by(n) {
                    let (ex, ey) = ((bx + n).min(w), (by + n).min(h));
                    let mut s = [0i64; 3];
                    for y in by..ey {
                        for &q in &px[y * w + bx..y * w + ex] {
                            let c = ch(q);
                            for i in 0..3 {
                                s[i] += c[i] as i64;
                            }
                        }
                    }
                    let m = ((ex - bx) * (ey - by)) as i64;
                    for y in by..ey {
                        for q in &mut px[y * w + bx..y * w + ex] {
                            *q = rgb(*q, s.map(|v| (v / m) as i32));
                        }
                    }
                }
            }
        }
        PAINT => paint(px, w, h, p[0] as usize),
        SKETCH => {
            // dodge: the grey picture over its own blurred negative
            let mut soft: Vec<i32> = px.iter().map(|&p| rgb(p, [255 - luma(p); 3])).collect();
            blur(&mut soft, w, h, p[0].clamp(2, 40) as usize);
            for (o, s) in px.iter_mut().zip(&soft) {
                let (l, m) = (luma(*o), *s & 255);
                *o = rgb(*o, [if m >= 255 { 255 } else { (l * 255 / (255 - m)).min(255) }; 3]);
            }
        }
        VIGNETTE => vignette(px, w, h, p[0].clamp(0, 150)),
        VINTAGE => {
            each(px, |c, l| {
                let v = |i: usize| l + ((c[i] - l) * 170 >> 8);
                [30 + (v(0) * 225 >> 8) + 12, 22 + (v(1) * 220 >> 8), 34 + (v(2) * 180 >> 8)]
            });
            vignette(px, w, h, 60);
        }
        HALFTONE => {
            let n = p[0].clamp(3, 64) as usize;
            let mut soft = px.to_vec();
            blur(&mut soft, w, h, n / 2);
            for y in 0..h {
                for x in 0..w {
                    // cells on a grid turned by 45 degrees
                    let (u, v) = ((x + y) as i64, (x as i64 - y as i64).rem_euclid(1 << 20));
                    let (n2, half) = (2 * n as i64, n as i64);
                    let (du, dv) = (u.rem_euclid(n2) - half, v.rem_euclid(n2) - half);
                    let ink = 255 - luma(soft[y * w + x]) as i64;
                    let dot = (du * du + dv * dv) * 255 < ink * (n2 * n2) * 10 / 31;
                    px[y * w + x] = rgb(px[y * w + x], if dot { [24, 28, 32] } else { [250, 246, 236] });
                }
            }
        }
        COMIC => {
            let lines = edges(px, w, h);
            paint(px, w, h, 3);
            posterize(px, 6);
            for (q, &e) in px.iter_mut().zip(&lines) {
                if e > 48 {
                    let k = 256 - ((e as i32 - 48) * 4).min(230);
                    *q = rgb(*q, ch(*q).map(|v| v * k >> 8));
                }
            }
        }
        DUOTONE => {
            let (a, b) = (ch(p[0]), ch(p[1]));
            each(px, |_, l| [0, 1, 2].map(|i| a[i] + (b[i] - a[i]) * l / 255));
        }
        _ => return false,
    }
    true
}

/// Checked on the device by the image viewer's own test and on a PC.
#[cfg(test)]
mod tests {
    use super::*;

    fn picture(w: usize, h: usize) -> Vec<i32> {
        (0..w * h).map(|i| (0xFF00_0000u32 | ((i % w * 255 / w) as u32) << 16 | ((i / w * 255 / h) as u32) << 8 | 90) as i32).collect()
    }

    #[test]
    fn scaling_keeps_flat_colours_and_averages() {
        let src = vec![0xFF336699u32 as i32; 50 * 40];
        for (w, h) in [(7, 5), (50, 40), (133, 97), (1, 1)] {
            let mut d = vec![0; w * h];
            assert!(scale(&mut d, w, h, &src, 50, 40, 0, 0, 50, 40));
            assert!(d.iter().all(|&p| p == 0xFF336699u32 as i32), "{w}x{h}: {:x}", d[0]);
        }
        let two = [0xFF000000u32 as i32, 0xFFFFFFFFu32 as i32];
        let mut one = [0];
        assert!(scale(&mut one, 1, 1, &two, 2, 1, 0, 0, 2, 1));
        assert!((luma(one[0]) - 128).abs() < 2);
        let mut same = vec![0; 60 * 40];
        let p = picture(60, 40);
        scale(&mut same, 60, 40, &p, 60, 40, 0, 0, 60, 40);
        assert_eq!(same, p);
    }

    #[test]
    fn mixing() {
        let (a, b) = (vec![0xFF000000u32 as i32; 100], vec![0xFFFFFFFFu32 as i32; 100]);
        let mut d = vec![0; 16];
        let from = |px| From { px, w: 10, x: 6, y: 6 };
        assert!(mix(&mut d, 4, 4, from(&a), from(&b), 128));
        assert!(d.iter().all(|&p| (luma(p) - 127).abs() < 2));
        assert!(!mix(&mut d, 5, 4, from(&a), from(&b), 128));
    }

    #[test]
    fn every_filter_runs_on_every_size() {
        for (w, h) in [(1, 1), (2, 3), (64, 48), (97, 31)] {
            for kind in 1..=16 {
                for p in [0, 1, 7, 100] {
                    let mut px = picture(w, h);
                    assert!(filter(&mut px, w, h, kind, [p, p, p, p]), "{kind}");
                    assert!(px.iter().all(|p| (*p as u32) >> 24 == 255), "{kind} lost the alpha");
                }
            }
        }
        let mut px = picture(64, 48);
        filter(&mut px, 64, 48, kind::GRAY, [0; 4]);
        assert!(px.iter().all(|&p| ch(p)[0] == ch(p)[2]));
        let mut px = vec![0xFF804020u32 as i32; 64 * 48];
        for k in [kind::BLUR, kind::PAINT, kind::PIXELATE, kind::SHARPEN] {
            filter(&mut px, 64, 48, k, [5; 4]);
            assert!(px.iter().all(|&p| p == 0xFF804020u32 as i32), "{k} changes a flat picture");
        }
        let q = picture(64, 48);
        let mut same = q.clone();
        filter(&mut same, 64, 48, kind::ADJUST, [0; 4]);
        assert_eq!(same, q);
    }
}
