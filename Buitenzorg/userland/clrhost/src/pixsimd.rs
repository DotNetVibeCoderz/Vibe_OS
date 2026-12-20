//! The pixel loops of `pix.rs`, four 32-bit pixels per step where that is
//! faster: hand-written SSE2 on x86-64 for alpha keying and blending
//! (clrhost is built for `x86_64-bz-user`, SSE2 hard-float; the kernel saves
//! the FXSAVE area per task). Everything else -- the RGBA conversion on
//! x86-64, every loop on ARM64 and RISC-V -- is the plain loop, which the
//! compiler vectorises itself (NEON on ARM64): measured under QEMU, a
//! hand-written NEON version was 0.3-0.4x as fast as LLVM's, and hand SSE2
//! for the RGBA conversion 0.7x. The self-test times each row operation
//! against the scalar loop, so the choice can be re-checked on a board. Pure
//! code (alloc only): a host crate can include it with `#[path]`.
//!
//! Pixels are 0xAARRGGBB in `i32`s (the `int[]` of `Buitenzorg.Game`'s
//! canvas). Blending treats all four channels alike:
//! `c = (s * a + d * (256 - a)) >> 8` with `a = sa + (sa >> 7)`, so source
//! alpha 255 copies the source and 0 keeps the destination exactly.

use alloc::vec::Vec;

/// Copy `src` over `dst` where the source pixel's alpha is not 0.
pub fn row_key_scalar(dst: &mut [i32], src: &[i32]) {
    for (d, &s) in dst.iter_mut().zip(src) {
        if (s as u32) >> 24 != 0 {
            *d = s;
        }
    }
}

#[inline]
fn blend1(d: u32, s: u32) -> u32 {
    let sa = s >> 24;
    let a = sa + (sa >> 7);
    let na = 256 - a;
    let rb = ((s & 0x00FF_00FF) * a + (d & 0x00FF_00FF) * na) >> 8;
    let ag = (((s >> 8) & 0x00FF_00FF) * a + ((d >> 8) & 0x00FF_00FF) * na) >> 8;
    (rb & 0x00FF_00FF) | ((ag & 0x00FF_00FF) << 8)
}

/// RGBA (R in the low byte, as Skia / System.Drawing pictures) to the
/// window's 0x00RRGGBB, appended to `out`.
pub fn rgba_to_rgb_scalar(out: &mut Vec<u32>, src: &[i32]) {
    out.extend(src.iter().map(|&p| {
        let p = p as u32;
        (p & 0xFF) << 16 | (p & 0xFF00) | (p >> 16) & 0xFF
    }));
}

/// `src` over `dst` by the source pixels' alpha.
pub fn row_blend_scalar(dst: &mut [i32], src: &[i32]) {
    for (d, &s) in dst.iter_mut().zip(src) {
        *d = blend1(*d as u32, s as u32) as i32;
    }
}

#[cfg(all(target_arch = "x86_64", target_feature = "sse2"))]
mod simd {
    use core::arch::x86_64::*;

    pub const NAME: &str = "SSE2 blend + key, compiler-vectorised RGBA";

    pub fn row_key(dst: &mut [i32], src: &[i32]) {
        let n = dst.len().min(src.len());
        let mut i = 0;
        unsafe {
            let zero = _mm_setzero_si128();
            while i + 4 <= n {
                let s = _mm_loadu_si128(src.as_ptr().add(i) as *const __m128i);
                let d = _mm_loadu_si128(dst.as_ptr().add(i) as *const __m128i);
                let clear = _mm_cmpeq_epi32(_mm_srli_epi32(s, 24), zero);
                let out = _mm_or_si128(_mm_and_si128(clear, d), _mm_andnot_si128(clear, s));
                _mm_storeu_si128(dst.as_mut_ptr().add(i) as *mut __m128i, out);
                i += 4;
            }
        }
        super::row_key_scalar(&mut dst[i..n], &src[i..n]);
    }

    /// Measured on the device: the compiler's own vectorisation of the scalar
    /// loop beats a hand-written SSE2 one here (0.7x), so it is used.
    pub fn rgba_to_rgb(out: &mut alloc::vec::Vec<u32>, src: &[i32]) {
        super::rgba_to_rgb_scalar(out, src)
    }

    pub fn row_blend(dst: &mut [i32], src: &[i32]) {
        let n = dst.len().min(src.len());
        let mut i = 0;
        unsafe {
            let zero = _mm_setzero_si128();
            let k256 = _mm_set1_epi16(256);
            while i + 4 <= n {
                let s = _mm_loadu_si128(src.as_ptr().add(i) as *const __m128i);
                let d = _mm_loadu_si128(dst.as_ptr().add(i) as *const __m128i);
                // per pixel a = sa + (sa >> 7) (0..=256), spread over its 4 channels
                let sa = _mm_srli_epi32(s, 24);
                let a32 = _mm_add_epi32(sa, _mm_srli_epi32(sa, 7));
                let a16 = _mm_packs_epi32(a32, a32); // a0 a1 a2 a3 a0 a1 a2 a3
                let t = _mm_unpacklo_epi16(a16, a16); // a0 a0 a1 a1 a2 a2 a3 a3
                let a_lo = _mm_unpacklo_epi32(t, t); // a0 x4, a1 x4
                let a_hi = _mm_unpackhi_epi32(t, t); // a2 x4, a3 x4
                let s_lo = _mm_unpacklo_epi8(s, zero);
                let s_hi = _mm_unpackhi_epi8(s, zero);
                let d_lo = _mm_unpacklo_epi8(d, zero);
                let d_hi = _mm_unpackhi_epi8(d, zero);
                let lo = _mm_srli_epi16(
                    _mm_add_epi16(_mm_mullo_epi16(s_lo, a_lo), _mm_mullo_epi16(d_lo, _mm_sub_epi16(k256, a_lo))),
                    8,
                );
                let hi = _mm_srli_epi16(
                    _mm_add_epi16(_mm_mullo_epi16(s_hi, a_hi), _mm_mullo_epi16(d_hi, _mm_sub_epi16(k256, a_hi))),
                    8,
                );
                _mm_storeu_si128(dst.as_mut_ptr().add(i) as *mut __m128i, _mm_packus_epi16(lo, hi));
                i += 4;
            }
        }
        super::row_blend_scalar(&mut dst[i..n], &src[i..n]);
    }
}

#[cfg(not(all(target_arch = "x86_64", target_feature = "sse2")))]
mod simd {
    pub const NAME: &str = "scalar loops, vectorised by the compiler (NEON on ARM64)";
    pub fn row_key(dst: &mut [i32], src: &[i32]) {
        super::row_key_scalar(dst, src)
    }
    pub fn row_blend(dst: &mut [i32], src: &[i32]) {
        super::row_blend_scalar(dst, src)
    }
    pub fn rgba_to_rgb(out: &mut alloc::vec::Vec<u32>, src: &[i32]) {
        super::rgba_to_rgb_scalar(out, src)
    }
}

/// What the row loops run on: "SSE2", "NEON" or "scalar".
pub fn engine() -> &'static str {
    simd::NAME
}

pub fn row_key(dst: &mut [i32], src: &[i32]) {
    simd::row_key(dst, src)
}

pub fn row_blend(dst: &mut [i32], src: &[i32]) {
    simd::row_blend(dst, src)
}

pub fn rgba_to_rgb(out: &mut alloc::vec::Vec<u32>, src: &[i32]) {
    simd::rgba_to_rgb(out, src)
}

/// Fill a rectangle (clipped).
pub fn fill(d: &mut [i32], w: i64, h: i64, x: i64, y: i64, rw: i64, rh: i64, c: i32) {
    if w <= 0 || h <= 0 || (d.len() as i64) < w * h {
        return;
    }
    let (x0, y0) = (x.max(0), y.max(0));
    let (x1, y1) = ((x + rw).min(w), (y + rh).min(h));
    if x1 <= x0 {
        return;
    }
    for yy in y0..y1.max(y0) {
        let row = (yy * w) as usize;
        d[row + x0 as usize..row + x1 as usize].fill(c);
    }
}

/// Source rectangle (sx, sy, srw, srh) scaled (nearest) onto destination
/// rectangle (dx, dy, drw, drh), clipped to both images. Flags: 1 mirror
/// horizontally, 2 skip source pixels whose alpha is 0, 4 blend by source
/// alpha (takes precedence over 2).
#[allow(clippy::too_many_arguments)]
pub fn blit(d: &mut [i32], dw: i64, dh: i64, s: &[i32], sw: i64, sh: i64, sx: i64, sy: i64, srw: i64, srh: i64, dx: i64, dy: i64, drw: i64, drh: i64, flags: i64) {
    if srw <= 0 || srh <= 0 || drw <= 0 || drh <= 0 || (s.len() as i64) < sw * sh || (d.len() as i64) < dw * dh {
        return;
    }
    let flip = flags & 1 != 0;
    let mode = if flags & 4 != 0 { 2 } else if flags & 2 != 0 { 1 } else { 0 };
    // the visible destination columns and, for each, its source column (one
    // division per column, not per pixel); columns outside the source end a run
    let (x0, x1) = (dx.max(0), (dx + drw).min(dw));
    if x1 <= x0 {
        return;
    }
    let cols: Vec<i64> = (x0..x1)
        .map(|x| {
            let mut u = (x - dx) * srw / drw;
            if flip {
                u = srw - 1 - u;
            }
            sx + u
        })
        .collect();
    let unscaled = !flip && srw == drw;
    let mut row: Vec<i32> = Vec::new();
    for y in dy.max(0)..(dy + drh).min(dh) {
        let v = sy + (y - dy) * srh / drh;
        if v < 0 || v >= sh {
            continue;
        }
        let srow = (v * sw) as usize;
        let drow = (y * dw) as usize;
        // runs of columns whose source lies inside the image
        let mut k = 0;
        while k < cols.len() {
            while k < cols.len() && (cols[k] < 0 || cols[k] >= sw) {
                k += 1;
            }
            let start = k;
            while k < cols.len() && cols[k] >= 0 && cols[k] < sw {
                k += 1;
            }
            if start == k {
                continue;
            }
            let dst = &mut d[drow + (x0 as usize + start)..drow + (x0 as usize + k)];
            let src: &[i32] = if unscaled {
                let u0 = (srow as i64 + cols[start]) as usize;
                &s[u0..u0 + (k - start)]
            } else {
                row.clear();
                row.extend(cols[start..k].iter().map(|&u| s[srow + u as usize]));
                &row
            };
            match mode {
                0 => dst.copy_from_slice(src),
                1 => row_key(dst, src),
                _ => row_blend(dst, src),
            }
        }
    }
}

/// The original per-pixel blit (division per pixel), kept as the reference.
#[allow(clippy::too_many_arguments)]
pub fn blit_reference(d: &mut [i32], dw: i64, dh: i64, s: &[i32], sw: i64, sh: i64, sx: i64, sy: i64, srw: i64, srh: i64, dx: i64, dy: i64, drw: i64, drh: i64, flags: i64) {
    if srw <= 0 || srh <= 0 || drw <= 0 || drh <= 0 || (s.len() as i64) < sw * sh || (d.len() as i64) < dw * dh {
        return;
    }
    let flip = flags & 1 != 0;
    for y in dy.max(0)..(dy + drh).min(dh) {
        let v = sy + (y - dy) * srh / drh;
        if v < 0 || v >= sh {
            continue;
        }
        for x in dx.max(0)..(dx + drw).min(dw) {
            let mut u = (x - dx) * srw / drw;
            if flip {
                u = srw - 1 - u;
            }
            let u = sx + u;
            if u < 0 || u >= sw {
                continue;
            }
            let p = s[(v * sw + u) as usize];
            let at = (y * dw + x) as usize;
            if flags & 4 != 0 {
                d[at] = blend1(d[at] as u32, p as u32) as i32;
            } else if flags & 2 != 0 && (p as u32) >> 24 == 0 {
                continue;
            } else {
                d[at] = p;
            }
        }
    }
}

struct Lcg(u64);
impl Lcg {
    fn next(&mut self) -> u32 {
        self.0 = self.0.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        (self.0 >> 32) as u32
    }
}

/// SIMD rows against the scalar ones (every length 0..40 at every offset
/// 0..3, random pixels with alpha 0 / 255 / anything), blits against the
/// reference (unscaled, scaled up and down, mirrored, clipped, every mode),
/// and the speed of a 320x240 blend both ways. `clock` = nanoseconds.
pub fn self_test(clock: fn() -> u64) -> Result<alloc::string::String, alloc::string::String> {
    let mut r = Lcg(0x5EED_B17);
    let px = |r: &mut Lcg| -> i32 {
        let v = r.next();
        let a = match v & 3 {
            0 => 0,
            1 => 255,
            _ => (v >> 24) & 0xFF,
        };
        ((a << 24) | (r.next() & 0x00FF_FFFF)) as i32
    };
    let src: Vec<i32> = (0..64).map(|_| px(&mut r)).collect();
    let base: Vec<i32> = (0..64).map(|_| px(&mut r)).collect();
    let mut rows = 0;
    for len in 0..40 {
        for off in 0..4 {
            for blend in [false, true] {
                let (mut a, mut b) = (base.clone(), base.clone());
                let s = &src[off..off + len];
                if blend {
                    row_blend(&mut a[3 - off..3 - off + len], s);
                    row_blend_scalar(&mut b[3 - off..3 - off + len], s);
                } else {
                    row_key(&mut a[3 - off..3 - off + len], s);
                    row_key_scalar(&mut b[3 - off..3 - off + len], s);
                }
                if a != b {
                    return Err(alloc::format!("{} {} row of {} at offset {} differs from the scalar loop", engine(), if blend { "blend" } else { "key" }, len, off));
                }
                rows += 1;
            }
        }
    }
    for len in 0..40 {
        let (mut a, mut b) = (Vec::new(), Vec::new());
        a.push(7);
        b.push(7);
        rgba_to_rgb(&mut a, &src[len % 4..len % 4 + len]);
        rgba_to_rgb_scalar(&mut b, &src[len % 4..len % 4 + len]);
        if a != b {
            return Err(alloc::format!("{} RGBA conversion of {} pixels differs", engine(), len));
        }
        rows += 1;
    }
    // alpha 255 copies exactly, alpha 0 keeps exactly
    let mut one = [0x0012_3456i32];
    row_blend(&mut one, &[0xFFAB_CDEFu32 as i32]);
    let mut keep = [0x0012_3456i32];
    row_blend(&mut keep, &[0x00AB_CDEF]);
    if one[0] as u32 != 0xFFAB_CDEF || keep[0] != 0x0012_3456 {
        return Err(alloc::string::String::from("blend at alpha 255 / 0 is not exact"));
    }
    // blits: (sx, sy, srw, srh, dx, dy, drw, drh, flags)
    let (sw, sh, dw, dh) = (37i64, 29i64, 61i64, 47i64);
    let sprite: Vec<i32> = (0..sw * sh).map(|_| px(&mut r)).collect();
    let canvas: Vec<i32> = (0..dw * dh).map(|_| px(&mut r)).collect();
    let cases: [(i64, i64, i64, i64, i64, i64, i64, i64); 7] = [
        (0, 0, 37, 29, 5, 3, 37, 29),
        (4, 2, 20, 15, -6, -4, 20, 15),
        (0, 0, 37, 29, 40, 30, 37, 29),
        (3, 3, 16, 16, 2, 2, 48, 40),
        (0, 0, 37, 29, 10, 10, 11, 9),
        (-3, -2, 30, 20, 0, 0, 30, 20),
        (0, 0, 37, 29, -20, 7, 90, 13),
    ];
    let mut blits = 0;
    for c in cases {
        for flags in [0, 1, 2, 3, 4, 5] {
            let (mut a, mut b) = (canvas.clone(), canvas.clone());
            blit(&mut a, dw, dh, &sprite, sw, sh, c.0, c.1, c.2, c.3, c.4, c.5, c.6, c.7, flags);
            blit_reference(&mut b, dw, dh, &sprite, sw, sh, c.0, c.1, c.2, c.3, c.4, c.5, c.6, c.7, flags);
            if a != b {
                return Err(alloc::format!("blit {:?} flags {} differs from the reference", c, flags));
            }
            blits += 1;
        }
    }
    // speed: 320x240, 30 times each way, for each row operation
    let (w, h) = (320usize, 240usize);
    let layer: Vec<i32> = (0..w * h).map(|_| px(&mut r)).collect();
    let mut frame: Vec<i32> = (0..w * h).map(|_| px(&mut r)).collect();
    let mut out: Vec<u32> = Vec::with_capacity(w * h);
    let mut time = |f: &mut dyn FnMut()| {
        let t = clock();
        for _ in 0..30 {
            f();
        }
        (clock() - t).max(1)
    };
    let mut line = alloc::string::String::new();
    for (name, simd_ns, scalar_ns) in [
        ("blend", time(&mut || row_blend(&mut frame, &layer)), time(&mut || row_blend_scalar(&mut frame, &layer))),
        ("key", time(&mut || row_key(&mut frame, &layer)), time(&mut || row_key_scalar(&mut frame, &layer))),
        ("rgba", time(&mut || { out.clear(); rgba_to_rgb(&mut out, &layer) }), time(&mut || { out.clear(); rgba_to_rgb_scalar(&mut out, &layer) })),
    ] {
        line.push_str(&alloc::format!(
            "; {} {} us vs scalar {} us ({}.{}x)",
            name,
            simd_ns / 30_000,
            scalar_ns / 30_000,
            scalar_ns / simd_ns,
            scalar_ns * 10 / simd_ns % 10
        ));
    }
    Ok(alloc::format!("{}: {} row checks + {} blits match the scalar reference{}", engine(), rows, blits, line))
}
