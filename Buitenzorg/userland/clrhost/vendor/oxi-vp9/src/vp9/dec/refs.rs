//! VP9 reference-frame slots and the decoded-picture buffer (VP9 bitstream
//! spec §6.2 `refresh_frame_flags`, §8.10; libvpx `vp9/common/vp9_onyxc_int.h`
//! `RefCntBuffer` / `cm->ref_frame_map`, `vp9/common/vp9_pred_common.c`).
//!
//! A VP9 stream carries eight reference slots. Every decoded frame is written
//! into the slots selected by its `refresh_frame_flags` bitmask, and an inter
//! frame predicts from up to three of them (LAST / GOLDEN / ALTREF, chosen by
//! `ref_frame_idx[0..3]`).
//!
//! # What a slot has to keep
//!
//! * **Pixels** ([`Vp9RefSlot::planes`]) — MI-aligned, *not* cropped to the
//!   display size. VP9 reconstructs whole 8x8 mode-info units, and motion
//!   compensation legitimately reads the alignment padding, so cropping on
//!   the way into the DPB would corrupt prediction near the right/bottom
//!   edges. The crop happens only on the way *out*, to the displayed
//!   `VideoFrame`.
//! * **Motion vectors** ([`Vp9RefSlot::mvs`]) — one [`MvRefRow`] per mode-info
//!   unit, libvpx's `MV_REF` array (`cm->cur_frame->mvs`, written by
//!   `vp9_read_mode_info` for inter frames). The *next* frame reads these as
//!   temporal motion-vector candidates when
//!   [`super::state::Vp9DecState::use_prev_frame_mvs`] holds.
//! * **Geometry and frame flags** — the dimensions a later
//!   `frame_size_with_refs` copies from (`y_crop_width` / `y_crop_height` in
//!   libvpx `setup_frame_size_with_refs`), plus the MI grid size the MV array
//!   is indexed with.
//!
//! # Compound reference derivation
//!
//! [`is_compound_reference_allowed`] and [`setup_compound_reference_mode`] are
//! straight ports of `vp9_compound_reference_allowed` and
//! `vp9_setup_compound_reference_mode` (libvpx `vp9_pred_common.c:16-40`):
//! whether a frame may use two references at once, and which reference is the
//! fixed one, follow purely from the three per-frame sign-bias bits.

#![forbid(unsafe_code)]
#[allow(unused_imports)]
use crate::prelude::*;


use super::recon::{DecodedFrame, PlaneBuf};
use crate::error::{CodecError, CodecResult};
use crate::vp9::mv::MotionVector;

/// Number of decoded-picture-buffer slots (libvpx `REF_FRAMES`).
pub const REF_FRAMES: usize = 8;

/// Number of references a single inter frame may name (libvpx
/// `REFS_PER_FRAME`): LAST, GOLDEN, ALTREF.
pub const REFS_PER_FRAME: usize = 3;

/// libvpx `MV_REFERENCE_FRAME` value `NONE`: no reference (second reference
/// of a single-reference block).
pub const NONE_FRAME: i8 = -1;
/// libvpx `INTRA_FRAME`: the block is intra-coded.
pub const INTRA_FRAME: i8 = 0;
/// libvpx `LAST_FRAME`.
pub const LAST_FRAME: i8 = 1;
/// libvpx `GOLDEN_FRAME`.
pub const GOLDEN_FRAME: i8 = 2;
/// libvpx `ALTREF_FRAME`.
pub const ALTREF_FRAME: i8 = 3;

/// One mode-info unit's stored reference frames and motion vectors — libvpx's
/// `MV_REF` (`typedef struct { MV_REFERENCE_FRAME ref_frame[2]; int_mv
/// mv[2]; } MV_REF;`).
///
/// Despite the name this is a single 8x8 MI *entry*, not a row: a frame's
/// array is indexed `mvs[mi_row * mi_cols + mi_col]`, matching libvpx's
/// `cm->cur_frame->mvs + mi_row * cm->mi_cols + mi_col`.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct MvRefRow {
    /// Reference frames of the block that covered this MI
    /// ([`NONE_FRAME`], [`INTRA_FRAME`], [`LAST_FRAME`], [`GOLDEN_FRAME`],
    /// [`ALTREF_FRAME`]).
    pub ref_frame: [i8; 2],
    /// The matching motion vectors, 1/8-pel units.
    pub mv: [MotionVector; 2],
}

impl Default for MvRefRow {
    /// `[INTRA_FRAME, NONE_FRAME]` with zero motion — what an intra-coded MI
    /// carries (libvpx `read_intra_frame_mode_info`: `mi->ref_frame[0] =
    /// INTRA_FRAME; mi->ref_frame[1] = NONE;`).
    ///
    /// libvpx's own freshly-allocated MV array is `vpx_calloc`'d, i.e.
    /// `[INTRA_FRAME, INTRA_FRAME]`. The difference is inert: temporal
    /// candidate matching only ever compares against LAST/GOLDEN/ALTREF
    /// (`prev_frame_mvs->ref_frame[0] == ref_frame`, and `ref_frame[1] >
    /// INTRA_FRAME` for the second slot, `vp9_mvref_common.c`), and both `0`
    /// and `-1` fail every one of those tests.
    fn default() -> Self {
        Self {
            ref_frame: [INTRA_FRAME, NONE_FRAME],
            mv: [MotionVector::zero(); 2],
        }
    }
}

/// One decoded-picture-buffer slot: a decoded frame kept for later
/// prediction.
pub struct Vp9RefSlot {
    /// Y, U, V reconstruction planes, **MI-aligned** (not cropped to
    /// `width`/`height`).
    pub planes: [PlaneBuf; 3],
    /// Per-MI reference frames and motion vectors, `mi_rows * mi_cols`
    /// entries, row-major (libvpx `RefCntBuffer::mvs`).
    pub mvs: Vec<MvRefRow>,
    /// MI grid height (`(height + 7) >> 3`), libvpx `RefCntBuffer::mi_rows`.
    pub mi_rows: usize,
    /// MI grid width (`(width + 7) >> 3`), libvpx `RefCntBuffer::mi_cols`.
    pub mi_cols: usize,
    /// Display width in pixels (libvpx `y_crop_width`) — the value a later
    /// frame's `frame_size_with_refs` copies.
    pub width: usize,
    /// Display height in pixels (libvpx `y_crop_height`).
    pub height: usize,
    /// The `intra_only` header bit of the frame stored here (`false` for key
    /// frames, matching libvpx's `cm->intra_only`, which the key-frame branch
    /// of `read_uncompressed_header` never assigns).
    pub intra_only: bool,
    /// The `show_frame` header bit of the frame stored here.
    pub show_frame: bool,
}

impl Vp9RefSlot {
    /// Builds a slot from a decoded frame of either type.
    ///
    /// The motion-vector array comes straight from the decode
    /// ([`DecodedFrame::mvs`]): an inter frame's `vp9_read_mode_info` fills
    /// it per mode-info cell, and an intra frame leaves every entry at
    /// [`MvRefRow::default`] because libvpx's `vp9_read_mode_info` writes
    /// `cm->cur_frame->mvs` on the inter path only. Either way the array is
    /// the frame's real MI size, so a following frame that legitimately reads
    /// temporal candidates finds correctly-sized data rather than a length
    /// mismatch.
    ///
    /// The `mi_rows`/`mi_cols` recorded here are re-derived from the display
    /// dimensions rather than taken from the decode, and
    /// [`MvRefRow`]-indexing (`mv_at`) uses them — a mismatch with the array
    /// the decoder filled would silently mis-address the temporal candidates,
    /// so the length is checked against them.
    ///
    /// # Errors
    ///
    /// [`CodecError::InvalidBitstream`] when the decoded frame's
    /// motion-vector array does not have `mi_rows * mi_cols` entries, which
    /// no output of [`super::recon::decode_frame`] ever does.
    pub fn from_decoded_frame(
        decoded: DecodedFrame,
        intra_only: bool,
        show_frame: bool,
    ) -> CodecResult<Self> {
        let mi_cols = decoded.width.div_ceil(8);
        let mi_rows = decoded.height.div_ceil(8);
        if decoded.mvs.len() != mi_rows * mi_cols {
            return Err(CodecError::InvalidBitstream(format!(
                "VP9: decoded frame carries {} motion-vector records for a \
                 {mi_rows}x{mi_cols} mode-info grid",
                decoded.mvs.len()
            )));
        }
        Ok(Self {
            planes: decoded.planes,
            mvs: decoded.mvs,
            mi_rows,
            mi_cols,
            width: decoded.width,
            height: decoded.height,
            intra_only,
            show_frame,
        })
    }

    /// Stored motion-vector record for one MI position.
    ///
    /// Out-of-range coordinates yield [`MvRefRow::default`] (an intra,
    /// zero-motion record) rather than panicking: a candidate scan that walks
    /// off the grid must contribute no candidate, which is exactly what an
    /// intra record does.
    #[must_use]
    pub fn mv_at(&self, mi_row: usize, mi_col: usize) -> MvRefRow {
        if mi_row >= self.mi_rows || mi_col >= self.mi_cols {
            return MvRefRow::default();
        }
        self.mvs
            .get(mi_row * self.mi_cols + mi_col)
            .copied()
            .unwrap_or_default()
    }

    /// Display dimensions, as `frame_size_with_refs` consumes them.
    #[must_use]
    pub fn dimensions(&self) -> (u32, u32) {
        (self.width as u32, self.height as u32)
    }
}

impl Clone for Vp9RefSlot {
    fn clone(&self) -> Self {
        Self {
            planes: [
                self.planes[0].clone(),
                self.planes[1].clone(),
                self.planes[2].clone(),
            ],
            mvs: self.mvs.clone(),
            mi_rows: self.mi_rows,
            mi_cols: self.mi_cols,
            width: self.width,
            height: self.height,
            intra_only: self.intra_only,
            show_frame: self.show_frame,
        }
    }
}

impl core::fmt::Debug for Vp9RefSlot {
    /// Summarises geometry instead of dumping the pixel and MV buffers.
    fn fmt(&self, f: &mut core::fmt::Formatter<'_>) -> core::fmt::Result {
        f.debug_struct("Vp9RefSlot")
            .field("width", &self.width)
            .field("height", &self.height)
            .field("mi_rows", &self.mi_rows)
            .field("mi_cols", &self.mi_cols)
            .field("intra_only", &self.intra_only)
            .field("show_frame", &self.show_frame)
            .field("mvs_len", &self.mvs.len())
            .field(
                "plane_bytes",
                &[
                    self.planes[0].data.len(),
                    self.planes[1].data.len(),
                    self.planes[2].data.len(),
                ],
            )
            .finish()
    }
}

/// Writes `frame` into every decoded-picture-buffer slot selected by
/// `refresh_frame_flags` (VP9 spec §8.10 `reference frame update process`;
/// libvpx `read_uncompressed_header`'s `next_ref_frame_map` loop followed by
/// `swap_frame_buffers`).
///
/// Bit `i` of the mask refreshes slot `i`; a key frame's mask is `0xFF`, so
/// every slot ends up holding it. Slots whose bit is clear keep whatever they
/// held.
///
/// libvpx reference-counts one buffer into several slots; this stores an
/// independent copy per slot, matching what the pre-existing `VideoFrame`
/// decoded-picture buffer in `vp9/decoder.rs` already did. Switching the
/// slots to a shared handle is a pure optimisation and changes no output.
pub fn refresh_dpb(dpb: &mut [Option<Vp9RefSlot>; REF_FRAMES], flags: u8, frame: &Vp9RefSlot) {
    for (i, slot) in dpb.iter_mut().enumerate() {
        if flags & (1 << i) != 0 {
            *slot = Some(frame.clone());
        }
    }
}

/// Whether the frame may code compound (two-reference) prediction — verbatim
/// `vp9_compound_reference_allowed` (libvpx `vp9_pred_common.c:16-22`):
///
/// ```c
/// int vp9_compound_reference_allowed(const VP9_COMMON *cm) {
///   int i;
///   for (i = 1; i < REFS_PER_FRAME; ++i)
///     if (cm->ref_frame_sign_bias[i + 1] != cm->ref_frame_sign_bias[1]) return 1;
///   return 0;
/// }
/// ```
///
/// i.e. compound prediction is available exactly when the three references do
/// not all share one sign bias — one of them must point the other way in time
/// for a forward/backward pair to exist.
///
/// `sign_bias` is indexed by reference frame, so entry `0` ([`INTRA_FRAME`])
/// is unused and entries `1..=3` are LAST / GOLDEN / ALTREF.
#[must_use]
pub fn is_compound_reference_allowed(sign_bias: &[bool; 4]) -> bool {
    let last = sign_bias[LAST_FRAME as usize];
    (2..=REFS_PER_FRAME).any(|i| sign_bias[i] != last)
}

/// Derives the compound reference pairing — verbatim
/// `vp9_setup_compound_reference_mode` (libvpx `vp9_pred_common.c:24-40`).
///
/// Returns `(comp_fixed_ref, comp_var_ref)`: the reference that is always one
/// half of a compound pair, and the two that the per-block
/// `comp_ref` bit selects between.
///
/// The odd reference out — the one whose sign bias differs — becomes the
/// fixed reference; when all three agree the `else` branch is taken, which is
/// why callers must gate on [`is_compound_reference_allowed`] first (libvpx
/// only calls this from `read_compressed_header` when the frame actually
/// codes a non-single reference mode).
#[must_use]
pub fn setup_compound_reference_mode(sign_bias: &[bool; 4]) -> (i8, [i8; 2]) {
    if sign_bias[LAST_FRAME as usize] == sign_bias[GOLDEN_FRAME as usize] {
        (ALTREF_FRAME, [LAST_FRAME, GOLDEN_FRAME])
    } else if sign_bias[LAST_FRAME as usize] == sign_bias[ALTREF_FRAME as usize] {
        (GOLDEN_FRAME, [LAST_FRAME, ALTREF_FRAME])
    } else {
        (LAST_FRAME, [GOLDEN_FRAME, ALTREF_FRAME])
    }
}

