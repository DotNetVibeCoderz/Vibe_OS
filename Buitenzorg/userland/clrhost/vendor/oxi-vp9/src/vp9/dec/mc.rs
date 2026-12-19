//! VP9 motion-compensation interpolation — an exact port of libvpx
//! `vpx_dsp/vpx_convolve.c` (8-bit build): the ten `vpx_convolve*_c`
//! functions unscaled VP9 inter prediction actually reaches, unified behind
//! a single entry point, [`convolve`].
//!
//! # Provenance
//!
//! Transcribed verbatim from the libvpx reference implementation, tag
//! **v1.15.2** (commit `d168454`) — the same tag [`super::tables_inter`]
//! cites:
//!
//! * `vpx_dsp/vpx_convolve.c` — the static `convolve_horiz`/`convolve_vert`/
//!   `convolve_avg_horiz`/`convolve_avg_vert` cores and the ten
//!   `vpx_convolve{,8,8_avg,8_horiz,8_avg_horiz,8_vert,8_avg_vert,_copy,_avg}_c`
//!   entry points ([`convolve_copy`], [`convolve_avg`], [`convolve_horiz`],
//!   [`convolve_avg_horiz`], [`convolve_vert`], [`convolve_avg_vert`],
//!   [`convolve_2d`], [`convolve_2d_avg`] below).
//! * `vpx_dsp/vpx_filter.h` — `FILTER_BITS 7`, `SUBPEL_TAPS 8` ([`FILTER_BITS`],
//!   [`SUBPEL_TAPS`]; `SUBPEL_BITS`/`SUBPEL_MASK`/`SUBPEL_SHIFTS` are not
//!   needed here, see "API shape" below).
//! * `vpx_dsp/vpx_dsp_common.h` — `clip_pixel` ([`clip_pixel`]).
//! * `vpx_ports/mem.h` — `ROUND_POWER_OF_TWO(value, n)` ([`round_pow2`]).
//! * `vp9/common/vp9_scale.c:74-84` and `vp9/common/vp9_reconinter.h`'s
//!   `inter_predictor` — the `predict[subpel_x != 0][subpel_y != 0][ref]`
//!   dispatch table this module's [`convolve`] reproduces (see "Why a
//!   4-way dispatch" below).
//! * `vp9/common/vp9_reconinter.c`'s `vp9_build_inter_predictor` —
//!   `subpel_x = mv.col & SUBPEL_MASK`, confirming a subpel fraction of
//!   zero is what selects the copy/vert-only/horiz-only legs.
//!
//! # API shape vs. libvpx
//!
//! libvpx's `vpx_convolve8_c(..., const InterpKernel *filter, int x0_q4,
//! int x_step_q4, int y0_q4, int y_step_q4, ...)` threads a whole 16-phase
//! kernel family plus a phase/step pair through every call, because a
//! *scaled* reference frame can select a different phase for every output
//! column/row (`x_q4 = x0_q4 + x * x_step_q4`, phase `x_q4 & SUBPEL_MASK`).
//! VP9 inter prediction from an **unscaled** reference — `x_step_q4 ==
//! y_step_q4 == 16`, the only case this module implements; scaled
//! prediction is libvpx's separate `vpx_scaled_2d` family (package P15's
//! job, not this one's) — always resolves to exactly *one* phase per axis:
//! since `16 * x` is a multiple of `SUBPEL_SHIFTS` (16) for every `x`,
//! `(x0_q4 + 16 * x) & 15 == x0_q4 & 15` regardless of `x`, so the whole
//! block is filtered with a single 8-tap row per axis. [`convolve`]
//! therefore takes that already-selected row directly
//! (`Option<&[i16; SUBPEL_TAPS]>`) instead of a 16-row family plus a phase
//! index — the phase-stepping arithmetic (`x_q4 >> SUBPEL_BITS`, `& SUBPEL_MASK`)
//! collapses away entirely, which is why `SUBPEL_BITS`/`SUBPEL_MASK`/
//! `SUBPEL_SHIFTS` do not appear in this file. Callers (from package P10
//! onward) select the row with `FILTER_KERNELS[filter][subpel]` from
//! [`super::tables_inter`] and pass it in; `None` stands in for a subpel
//! fraction of zero.
//!
//! # Why a 4-way dispatch, not "always run the 2-D path"
//!
//! `None` for an axis is not merely "kernel row 0 for that axis" — even
//! though row 0 of every real filter family *is* the identity
//! `[0, 0, 0, 128, 0, 0, 0, 0]`, and running it through the general 2-D
//! machinery would be numerically a no-op (`clip_pixel(ROUND_POWER_OF_TWO(128
//! * v, 7)) == v` exactly, for every `v` in `0..=255`; see
//! `separable_consistency_*` in the tests). libvpx dispatches on
//! `(subpel_x != 0, subpel_y != 0, ref)` to one of four *different*
//! functions (`vp9_scale.c:74-84`, unscaled block) —
//!
//! | `subpel_x != 0` | `subpel_y != 0` | function |
//! |---|---|---|
//! | false | false | [`convolve_copy`] / [`convolve_avg`] |
//! | false | true  | [`convolve_vert`] / [`convolve_avg_vert`] |
//! | true  | false | [`convolve_horiz`] / [`convolve_avg_horiz`] |
//! | true  | true  | [`convolve_2d`] / [`convolve_2d_avg`] |
//!
//! — because the *cost* differs: a horizontal-only prediction reads exactly
//! `h` rows (no vertical tap reach at all), a vertical-only one reads
//! exactly `w` columns, and only the full 2-D path needs both extensions
//! plus the intermediate buffer. Collapsing to "always 2-D" would demand a
//! taller/wider source rectangle than the block actually needs — border
//! rows/columns a horizontal- or vertical-only prediction has no reason to
//! touch, and in `#![deny(unsafe_code)]` Rust with plain slice indexing
//! that is the difference between an in-bounds read and a panic near a
//! frame edge, not just wasted work. [`convolve`] therefore mirrors
//! libvpx's four-way split exactly, keyed on `(x_kernel.is_some(),
//! y_kernel.is_some())`.
//!
//! # The 8-bit intermediate is load-bearing
//!
//! [`convolve_2d`]'s horizontal pass writes into a `u8` temp buffer
//! (`vpx_convolve8_c`'s `uint8_t temp[64 * 135]`) — **clipped to `0..=255`
//! before the vertical pass ever sees it.** This is VP9 (`vpx_dsp`), not
//! AV1 (`aom_dsp`), which carries a wider intermediate; skipping the clip
//! here changes the output whenever the horizontal sum overshoots 255 or
//! undershoots 0, which happens routinely with real (non-`EIGHTTAP`-only)
//! content — see `intermediate_clip_is_observable_on_overshoot`/
//! `..._on_undershoot`.
//!
//! # Layout
//!
//! Arithmetic primitives ([`round_pow2`], [`clip_pixel`], [`avg_pixel`],
//! [`tap_sum`]), then one private function per libvpx entry point listed
//! above, then [`convolve`] itself, which only dispatches.

#[allow(unused_imports)]
use crate::prelude::*;
use super::recon::Px;

/// Number of taps in an interpolation kernel.
///
/// libvpx `vpx_dsp/vpx_filter.h:27`: `SUBPEL_TAPS 8`. Every kernel
/// [`convolve`] accepts has exactly this many entries.
const SUBPEL_TAPS: usize = 8;

/// Fixed-point precision of interpolation kernels.
///
/// libvpx `vpx_dsp/vpx_filter.h:22`: `FILTER_BITS 7`. A valid kernel row
/// sums to `1 << FILTER_BITS == 128`; [`round_pow2`] is always called with
/// this shift for a filtered sample.
const FILTER_BITS: u32 = 7;

/// libvpx's constant tap-center offset, `SUBPEL_TAPS / 2 - 1 == 3`
/// (`vpx_dsp/vpx_convolve.c`'s `convolve_horiz`/`convolve_vert`: `src -=
/// SUBPEL_TAPS / 2 - 1;` / `src -= src_stride * (SUBPEL_TAPS / 2 - 1);`).
/// An output sample at position `p` reads taps `p - TAP_OFFSET ..= p +
/// (SUBPEL_TAPS - 1 - TAP_OFFSET)`, i.e. `p - 3 ..= p + 4`.
const TAP_OFFSET: usize = SUBPEL_TAPS / 2 - 1;

/// Row length of [`convolve_2d`]'s intermediate buffer.
///
/// libvpx fixes this at 64 (`vpx_convolve8_c`'s `uint8_t temp[64 * 135]`,
/// passed as the horizontal pass's `dst_stride` and the vertical pass's
/// `src_stride`) — tied to VP9's maximum block edge (64, one superblock),
/// not to the block's actual width `w`. This module allocates only
/// `TEMP_STRIDE * rows_needed` bytes rather than libvpx's oversized fixed
/// array (whose extra headroom budgets for the *scaled* prediction path
/// that also funnels through `vpx_convolve8_c`, per its own comment —
/// irrelevant here, this module is unscaled-only); every byte the vertical
/// pass reads was written by the horizontal pass first, so the smaller
/// buffer is behaviorally identical.
const TEMP_STRIDE: usize = 64;

/// libvpx `ROUND_POWER_OF_TWO(value, n)` (`vpx_ports/mem.h`):
/// `(value + (1 << (n - 1))) >> n`. Rust's `>>` on `i32` is an arithmetic
/// (sign-extending) shift, matching C's near-universal behavior for the
/// signed right shifts this port relies on (negative filtered sums are
/// routine with real kernels).
#[inline]
fn round_pow2(value: i32, n: u32) -> i32 {
    (value + (1 << (n - 1))) >> n
}

/// libvpx `clip_pixel` (`vpx_dsp/vpx_dsp_common.h`): clamp to the 8-bit
/// pixel range.
#[inline]
fn clip_pixel<const BD: u32>(value: i32) -> Px {
    value.clamp(0, (1 << BD) - 1) as Px
}

/// libvpx's shared compound-averaging step,
/// `ROUND_POWER_OF_TWO(dst[x] + src[x], 1)` (`vpx_convolve_avg_c`) —
/// also the tail of every `convolve_avg_*` function, where `src[x]` is
/// already a `clip_pixel`'d filtered sample. Both operands are 8-bit, so
/// the rounded average is always in `0..=255`; libvpx relies on the same
/// fact when it assigns the `ROUND_POWER_OF_TWO(...)` result straight into
/// a `uint8_t` with no explicit clamp.
#[inline]
fn avg_pixel(a: Px, b: Px) -> Px {
    round_pow2(i32::from(a) + i32::from(b), 1) as Px
}

/// The 8-tap dot product shared by every filtered pass: `Σ src[base + k *
/// step] * kernel[k]`. `step == 1` reproduces `convolve_horiz`/
/// `convolve_avg_horiz`'s contiguous `src_x[k]`; `step == src_stride`
/// reproduces `convolve_vert`/`convolve_avg_vert`'s strided `src_y[k *
/// src_stride]`. Not present as a named function in libvpx — the C source
/// repeats this loop four times verbatim — but the arithmetic is identical
/// in every occurrence, so factoring it out cannot introduce a divergence.
#[inline]
fn tap_sum(src: &[Px], base: usize, step: usize, kernel: &[i16; SUBPEL_TAPS]) -> i32 {
    let mut sum = 0i32;
    for (k, &tap) in kernel.iter().enumerate() {
        sum += i32::from(src[base + k * step]) * i32::from(tap);
    }
    sum
}

/// libvpx `vpx_convolve_copy_c`: row-wise copy, no filtering
/// (`subpel_x == 0 && subpel_y == 0`, `ref == 0`).
fn convolve_copy<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    w: usize,
    h: usize,
) {
    for row in 0..h {
        let s = src_origin + row * src_stride;
        let d = dst_origin + row * dst_stride;
        dst[d..d + w].copy_from_slice(&src[s..s + w]);
    }
}

/// libvpx `vpx_convolve_avg_c`: `dst[x] = ROUND_POWER_OF_TWO(dst[x] +
/// src[x], 1)`, no filtering (`subpel_x == 0 && subpel_y == 0`, `ref ==
/// 1`). Also the second half of [`convolve_2d_avg`] (`vpx_convolve8_avg_c`
/// averages its own fully-filtered temp buffer against `dst` with exactly
/// this function).
fn convolve_avg<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    w: usize,
    h: usize,
) {
    for row in 0..h {
        let s = src_origin + row * src_stride;
        let d = dst_origin + row * dst_stride;
        for col in 0..w {
            dst[d + col] = avg_pixel(dst[d + col], src[s + col]);
        }
    }
}

/// libvpx `convolve_horiz` (the shared static core of
/// `vpx_convolve8_horiz_c` and the horizontal pass of `vpx_convolve8_c`):
/// filters `rows` output rows of `w` pixels, taps landing on `col -
/// TAP_OFFSET ..= col + TAP_OFFSET + 1` (`col - 3 ..= col + 4`) of each row.
///
/// `rows` is independent of the block height a caller ultimately wants:
/// [`convolve_2d`] calls this with `h + SUBPEL_TAPS - 1` rows and a
/// `src_origin` already shifted up [`TAP_OFFSET`] rows, to build the
/// vertical pass's intermediate buffer; the direct horizontal-only dispatch
/// (`vpx_convolve8_horiz_c`, whose `(void)y0_q4; (void)y_step_q4;`
/// discards the vertical phase/step this crate's simplified API does not
/// even carry) calls it with exactly `h` rows and the unshifted block
/// origin.
fn convolve_horiz<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    kernel: &[i16; SUBPEL_TAPS],
    w: usize,
    rows: usize,
) {
    for row in 0..rows {
        let row_start = src_origin + row * src_stride;
        let d_row = dst_origin + row * dst_stride;
        for col in 0..w {
            let base = row_start + col - TAP_OFFSET;
            let sum = tap_sum(src, base, 1, kernel);
            dst[d_row + col] = clip_pixel::<BD>(round_pow2(sum, FILTER_BITS));
        }
    }
}

/// libvpx `convolve_avg_horiz` (shared static core of
/// `vpx_convolve8_avg_horiz_c`): as [`convolve_horiz`], but the filtered
/// sample is averaged into `dst`'s existing contents
/// (via [`avg_pixel`]) instead of overwriting it.
///
/// Unlike [`convolve_horiz`], this is **never** composed into the 2-D
/// path: `vpx_convolve8_avg_c` runs the non-avg [`convolve_2d`] into a temp
/// buffer and averages *that* with [`convolve_avg`] (see [`convolve_2d_avg`]),
/// so this function is only ever reached directly — always with exactly
/// `h` rows, never the padded `intermediate_height` [`convolve_horiz`] can
/// take.
fn convolve_avg_horiz<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    kernel: &[i16; SUBPEL_TAPS],
    w: usize,
    h: usize,
) {
    for row in 0..h {
        let row_start = src_origin + row * src_stride;
        let d_row = dst_origin + row * dst_stride;
        for col in 0..w {
            let base = row_start + col - TAP_OFFSET;
            let sum = tap_sum(src, base, 1, kernel);
            let filtered = clip_pixel::<BD>(round_pow2(sum, FILTER_BITS));
            dst[d_row + col] = avg_pixel(dst[d_row + col], filtered);
        }
    }
}

/// libvpx `convolve_vert` (shared static core of `vpx_convolve8_vert_c` and
/// the vertical pass of `vpx_convolve8_c`): filters `h` output rows of `w`
/// pixels, taps landing on `row - TAP_OFFSET ..= row + TAP_OFFSET + 1`
/// (`row - 3 ..= row + 4`) of each column.
///
/// Unlike [`convolve_horiz`], the row count is always exactly `h` — the
/// vertical pass is always the *last* stage, so nothing downstream ever
/// needs it to produce extra rows. [`convolve_2d`] and the direct
/// vertical-only dispatch both call this with `h`; what differs between
/// them is `src_origin`/`src_stride` (the intermediate buffer's
/// [`TEMP_STRIDE`] vs. the real plane geometry).
fn convolve_vert<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    kernel: &[i16; SUBPEL_TAPS],
    w: usize,
    h: usize,
) {
    for col in 0..w {
        let col_start = src_origin + col;
        let d_col = dst_origin + col;
        for row in 0..h {
            let base = col_start + row * src_stride - TAP_OFFSET * src_stride;
            let sum = tap_sum(src, base, src_stride, kernel);
            dst[d_col + row * dst_stride] = clip_pixel::<BD>(round_pow2(sum, FILTER_BITS));
        }
    }
}

/// libvpx `convolve_avg_vert` (shared static core of
/// `vpx_convolve8_avg_vert_c`): as [`convolve_vert`], but averaged into
/// `dst` via [`avg_pixel`] instead of overwriting it. As with
/// [`convolve_avg_horiz`], never composed into the 2-D path — see
/// [`convolve_avg_horiz`]'s doc for why.
fn convolve_avg_vert<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    kernel: &[i16; SUBPEL_TAPS],
    w: usize,
    h: usize,
) {
    for col in 0..w {
        let col_start = src_origin + col;
        let d_col = dst_origin + col;
        for row in 0..h {
            let base = col_start + row * src_stride - TAP_OFFSET * src_stride;
            let sum = tap_sum(src, base, src_stride, kernel);
            let filtered = clip_pixel::<BD>(round_pow2(sum, FILTER_BITS));
            dst[d_col + row * dst_stride] = avg_pixel(dst[d_col + row * dst_stride], filtered);
        }
    }
}

/// libvpx `vpx_convolve8_c`: full 2-D interpolation through an 8-bit
/// intermediate buffer (`subpel_x != 0 && subpel_y != 0`, `ref == 0`).
///
/// Two-pass, exactly mirroring the reference: the horizontal pass reads
/// from `src_origin` shifted up [`TAP_OFFSET`] rows and produces `h +
/// SUBPEL_TAPS - 1` rows into `temp` (stride [`TEMP_STRIDE`]); the vertical
/// pass reads `temp` starting [`TAP_OFFSET`] rows down. libvpx passes
/// `temp + 64 * (SUBPEL_TAPS / 2 - 1)` as `convolve_vert`'s `src` and lets
/// that function's own unconditional `-TAP_OFFSET` row shift net back to
/// `temp` row 0 — a shift-then-unshift that looks redundant written out,
/// but is exactly what the reference does, so it is kept rather than
/// "simplified" to a direct `convolve_vert::<BD>(&temp, ..., 0, ...)` call: the
/// two are numerically identical, but the point of a verified port is that
/// there is nothing left to verify they agree.
///
/// # Panics
///
/// In debug builds, if `w > 64` or `h > 64` — mirroring libvpx's own
/// `assert(w <= 64); assert(h <= 64);` in `vpx_convolve8_c`, themselves
/// tied to [`TEMP_STRIDE`]. Release builds (`debug_assertions` off, like
/// libvpx's own `NDEBUG` builds) skip the check and silently corrupt
/// adjacent `temp` rows instead of panicking — callers must uphold this
/// precondition themselves, exactly as libvpx's callers do.
fn convolve_2d<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    x_kernel: &[i16; SUBPEL_TAPS],
    y_kernel: &[i16; SUBPEL_TAPS],
    w: usize,
    h: usize,
) {
    debug_assert!(
        w <= 64 && h <= 64,
        "libvpx vpx_convolve8_c: assert(w <= 64); assert(h <= 64); (got {w}x{h})"
    );
    let intermediate_height = h + SUBPEL_TAPS - 1;
    let mut temp = vec![0 as Px; TEMP_STRIDE * intermediate_height];
    let horiz_origin = src_origin - TAP_OFFSET * src_stride;
    convolve_horiz::<BD>(
        src,
        src_stride,
        horiz_origin,
        &mut temp,
        TEMP_STRIDE,
        0,
        x_kernel,
        w,
        intermediate_height,
    );
    let vert_origin = TAP_OFFSET * TEMP_STRIDE;
    convolve_vert::<BD>(
        &temp,
        TEMP_STRIDE,
        vert_origin,
        dst,
        dst_stride,
        dst_origin,
        y_kernel,
        w,
        h,
    );
}

/// libvpx `vpx_convolve8_avg_c`: full 2-D interpolation, then averaged into
/// `dst` (`subpel_x != 0 && subpel_y != 0`, `ref == 1`).
///
/// Composed exactly as the reference is: the *non-avg* [`convolve_2d`]
/// fills a `TEMP_STRIDE`-wide `h`-row temp buffer, then [`convolve_avg`]
/// averages it into `dst`. There is no `convolve_avg_2d` that fuses the two
/// kernels with the averaging step in one pass — libvpx does not have one
/// either.
///
/// # Panics
///
/// Same precondition as [`convolve_2d`] (`w <= 64 && h <= 64` in debug
/// builds), mirroring `vpx_convolve8_avg_c`'s own `assert`s.
fn convolve_2d_avg<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    x_kernel: &[i16; SUBPEL_TAPS],
    y_kernel: &[i16; SUBPEL_TAPS],
    w: usize,
    h: usize,
) {
    debug_assert!(
        w <= 64 && h <= 64,
        "libvpx vpx_convolve8_avg_c: assert(w <= 64); assert(h <= 64); (got {w}x{h})"
    );
    let mut temp = vec![0 as Px; TEMP_STRIDE * h];
    convolve_2d::<BD>(
        src,
        src_stride,
        src_origin,
        &mut temp,
        TEMP_STRIDE,
        0,
        x_kernel,
        y_kernel,
        w,
        h,
    );
    convolve_avg::<BD>(&temp, TEMP_STRIDE, 0, dst, dst_stride, dst_origin, w, h);
}

/// Unified VP9 motion-compensation convolution — dispatches to one of the
/// eight functions above exactly as libvpx's `predict[subpel_x !=
/// 0][subpel_y != 0][ref]` table does (`vp9/common/vp9_scale.c:74-84`,
/// unscaled block; see the module docs, "Why a 4-way dispatch").
///
/// * `src`/`src_stride`/`src_origin`: the reference plane, and the flat
///   index of the block's top-left pixel within it (`src[src_origin + row *
///   src_stride + col]` is source pixel `(col, row)`). Whichever axes are
///   filtered (`x_kernel`/`y_kernel` is `Some`) need border margin around
///   that origin: [`TAP_OFFSET`] (3) pixels before and `SUBPEL_TAPS -
///   1 - TAP_OFFSET` (4) after, along that axis. Unfiltered axes need none.
/// * `dst`/`dst_stride`/`dst_origin`: the destination plane and the flat
///   index of the block's top-left output pixel, laid out the same way.
/// * `x_kernel`/`y_kernel`: the single already-phase-selected 8-tap row for
///   that axis (see the module docs, "API shape vs. libvpx"), or `None` for
///   a zero subpel fraction on that axis.
/// * `w`/`h`: block dimensions in pixels. `w <= 64 && h <= 64` in debug
///   builds when both kernels are `Some` (the two-pass path) — see
///   [`convolve_2d`]'s panic docs.
/// * `avg`: `true` selects libvpx's compound (`ref == 1`) leg — the
///   filtered sample is averaged into `dst`'s existing contents instead of
///   overwriting it; `false` selects `ref == 0` (overwrite).
#[allow(clippy::too_many_arguments)]
fn convolve_bd<const BD: u32>(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    x_kernel: Option<&[i16; SUBPEL_TAPS]>,
    y_kernel: Option<&[i16; SUBPEL_TAPS]>,
    w: usize,
    h: usize,
    avg: bool,
) {
    match (x_kernel, y_kernel) {
        (None, None) => {
            if avg {
                convolve_avg::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, w, h,
                );
            } else {
                convolve_copy::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, w, h,
                );
            }
        }
        (None, Some(yk)) => {
            if avg {
                convolve_avg_vert::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, yk, w, h,
                );
            } else {
                convolve_vert::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, yk, w, h,
                );
            }
        }
        (Some(xk), None) => {
            if avg {
                convolve_avg_horiz::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, xk, w, h,
                );
            } else {
                convolve_horiz::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, xk, w, h,
                );
            }
        }
        (Some(xk), Some(yk)) => {
            if avg {
                convolve_2d_avg::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, xk, yk, w, h,
                );
            } else {
                convolve_2d::<BD>(
                    src, src_stride, src_origin, dst, dst_stride, dst_origin, xk, yk, w, h,
                );
            }
        }
    }
}

/// [`convolve_bd`] at the frame's bit depth (8, 10 or 12): the clip in every
/// filtered pass, the intermediate included, is to `(1 << bd) - 1`
/// (`vpx_highbd_convolve8_c`).
#[allow(clippy::too_many_arguments)]
pub(crate) fn convolve(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    x_kernel: Option<&[i16; SUBPEL_TAPS]>,
    y_kernel: Option<&[i16; SUBPEL_TAPS]>,
    w: usize,
    h: usize,
    avg: bool,
    bd: u32,
) {
    match bd {
        8 => convolve_bd::<8>(src, src_stride, src_origin, dst, dst_stride, dst_origin, x_kernel, y_kernel, w, h, avg),
        10 => convolve_bd::<10>(src, src_stride, src_origin, dst, dst_stride, dst_origin, x_kernel, y_kernel, w, h, avg),
        _ => convolve_bd::<12>(src, src_stride, src_origin, dst, dst_stride, dst_origin, x_kernel, y_kernel, w, h, avg),
    }
}

/// libvpx `vpx_convolve8_c` / `vpx_highbd_convolve8_c` with steps (the
/// `vpx_scaled_*` family and every predictor of a scaled reference): a
/// horizontal 8-tap pass at phase `x0_q4 + c * x_step_q4` into an
/// intermediate block clipped to the bit depth, then a vertical pass at
/// `y0_q4 + r * y_step_q4`; `avg` rounds into what `dst` holds
/// (`vpx_convolve_avg`). An axis that is not scaled and has phase 0 runs the
/// identity kernel, so this one routine also stands for libvpx's
/// horizontal-only and vertical-only scaled variants. Taps that fall
/// outside `src` read 0: they only ever meet a zero coefficient (an
/// unpadded axis, which libvpx reads from its frame border).
#[allow(clippy::too_many_arguments)]
pub(crate) fn convolve_scaled(
    src: &[Px],
    src_stride: usize,
    src_origin: usize,
    dst: &mut [Px],
    dst_stride: usize,
    dst_origin: usize,
    kernels: &[[i16; SUBPEL_TAPS]; 16],
    x0_q4: i32,
    x_step_q4: i32,
    y0_q4: i32,
    y_step_q4: i32,
    w: usize,
    h: usize,
    avg: bool,
    bd: u32,
) {
    let max = (1i32 << bd) - 1;
    let ih = ((((h as i32 - 1) * y_step_q4 + y0_q4) >> 4) + SUBPEL_TAPS as i32) as usize;
    let mut temp = vec![0i32; w * ih];
    let at = |i: isize| -> i32 { if i < 0 { 0 } else { src.get(i as usize).map_or(0, |&p| i32::from(p)) } };
    for r in 0..ih {
        let row = src_origin as isize + (r as isize - 3) * src_stride as isize;
        let mut xq = x0_q4;
        for c in 0..w {
            let base = row + (xq >> 4) as isize - 3;
            let f = &kernels[(xq & 15) as usize];
            let mut sum = 0i32;
            for k in 0..SUBPEL_TAPS {
                sum += at(base + k as isize) * i32::from(f[k]);
            }
            temp[r * w + c] = ((sum + 64) >> 7).clamp(0, max);
            xq += x_step_q4;
        }
    }
    for c in 0..w {
        let mut yq = y0_q4;
        for r in 0..h {
            let base = (yq >> 4) as usize;
            let f = &kernels[(yq & 15) as usize];
            let mut sum = 0i32;
            for k in 0..SUBPEL_TAPS {
                sum += temp[(base + k) * w + c] * i32::from(f[k]);
            }
            let v = ((sum + 64) >> 7).clamp(0, max);
            let d = &mut dst[dst_origin + r * dst_stride + c];
            *d = if avg { ((i32::from(*d) + v + 1) >> 1) as Px } else { v as Px };
            yq += y_step_q4;
        }
    }
}
