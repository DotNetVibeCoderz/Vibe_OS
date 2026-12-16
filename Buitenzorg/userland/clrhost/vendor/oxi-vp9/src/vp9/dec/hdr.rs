//! VP9 compressed-header parsing — exact port of `read_compressed_header`
//! (libvpx `vp9/decoder/vp9_decodeframe.c:2866-2914`, v1.15.2) and
//! `vp9/decoder/vp9_dsubexp.c`.
//!
//! For keyframes / intra-only frames the compressed header carries only the
//! transform mode (+ tx-size probability updates), coefficient probability
//! updates, and skip probability updates; all inter-related sections are
//! absent (`!frame_is_intra_only`). An inter frame continues with eight more
//! sections in a strict order — inter modes, switchable-filter probabilities
//! (only when the frame-level filter is `SWITCHABLE`), intra/inter flag
//! probabilities, the frame reference mode and its per-mode reference
//! probabilities, Y intra-mode probabilities, partition probabilities, and
//! the motion-vector probabilities.
//!
//! # The two update mechanisms
//!
//! Every section except the last uses the *subexponential* update of
//! `vp9_diff_update_prob` (a flag at [`DIFF_UPDATE_PROB`], then a remapped
//! delta). The motion-vector section does **not**: `update_mv_probs`
//! (`vp9_decodeframe.c:135-139`) reads a flag at [`MV_UPDATE_PROB`] and then
//! a *raw 7-bit literal*, storing `(literal << 1) | 1`. Collapsing the two
//! into one loop, or fusing `read_mv_probs`' three sequential passes over
//! the components into one, decodes plausible-looking garbage rather than
//! failing loudly — see [`read_mv_probs`].

#[allow(unused_imports)]
use crate::prelude::*;

use super::booldec::BoolReader;
use super::counts::{BLOCK_SIZE_GROUPS, INTRA_MODES, PARTITION_CONTEXTS, PARTITION_TYPES};
use super::refs::is_compound_reference_allowed;
use super::tables;
use super::tables_inter::{
    NmvContext, COMP_INTER_CONTEXTS, DEFAULT_COMP_INTER_PROBS, DEFAULT_COMP_REF_PROBS,
    DEFAULT_INTER_MODE_PROBS, DEFAULT_INTRA_INTER_PROBS, DEFAULT_NMV_CONTEXT,
    DEFAULT_PARTITION_PROBS, DEFAULT_SINGLE_REF_PROBS, DEFAULT_SWITCHABLE_INTERP_PROBS,
    DEFAULT_UV_MODE_PROBS, DEFAULT_Y_MODE_PROBS, INTER_MODES, INTER_MODE_CONTEXTS,
    INTRA_INTER_CONTEXTS, REF_CONTEXTS, SWITCHABLE_FILTERS, SWITCHABLE_FILTER_CONTEXTS,
};
use crate::error::{CodecError, CodecResult};
use crate::vp9::uncompressed::UncompressedHeader;

/// VP9 `TX_MODE`.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum TxMode {
    /// Only 4x4 transforms.
    Only4x4 = 0,
    /// Up to 8x8.
    Allow8x8 = 1,
    /// Up to 16x16.
    Allow16x16 = 2,
    /// Up to 32x32.
    Allow32x32 = 3,
    /// Per-block selection.
    Select = 4,
}

impl TxMode {
    /// `tx_mode_to_biggest_tx_size` (vp9_common_data.c).
    #[must_use]
    pub fn biggest_tx_size(self) -> usize {
        match self {
            TxMode::Only4x4 => 0,
            TxMode::Allow8x8 => 1,
            TxMode::Allow16x16 => 2,
            TxMode::Allow32x32 | TxMode::Select => 3,
        }
    }
}

/// Coefficient probabilities: `[tx_size][plane_type][ref][band][ctx][node]`.
pub type CoefProbs = [[[[[[u8; 3]; 6]; 6]; 2]; 2]; 4];

/// Entropy state used by the intra-frame decode (defaults + header updates).
///
/// `PartialEq` is derived so the cross-frame context save/load round trip in
/// [`super::state::Vp9DecState`] can be verified byte for byte; `Debug` is
/// deliberately *not*, since a single instance is ~1.7 KB of probabilities.
/// Field names mirror [`super::counts::FrameCounts`] so a backward-adaptation
/// call site pairs `probs.<name>` with `counts.<name>`.
///
/// [`FrameProbs::uv_mode`] is the one field the compressed header never
/// touches: libvpx's `read_compressed_header` has no `uv_mode` section at
/// all, and the probabilities move only through backward adaptation
/// ([`super::adapt::adapt_mode_probs`]). It lives here anyway because it is
/// part of the saved `FRAME_CONTEXT` a later frame loads, and because the
/// non-key-frame intra block path ([`super::modeinfo`]) reads it — feeding
/// that path the static defaults instead would decode the second and later
/// inter frames of any adapting sequence against the wrong probabilities.
#[derive(Clone, PartialEq, Eq)]
pub struct FrameProbs {
    /// Coefficient probabilities.
    pub coef: CoefProbs,
    /// Skip flag probabilities per context.
    pub skip: [u8; 3],
    /// tx_probs.p8x8[ctx][node].
    pub tx8: [[u8; 1]; 2],
    /// tx_probs.p16x16[ctx][node].
    pub tx16: [[u8; 2]; 2],
    /// tx_probs.p32x32[ctx][node].
    pub tx32: [[u8; 3]; 2],
    /// `fc->inter_mode_probs[ctx][node]`.
    pub inter_mode: [[u8; INTER_MODES - 1]; INTER_MODE_CONTEXTS],
    /// `fc->switchable_interp_prob[ctx][node]`.
    pub switchable_interp: [[u8; SWITCHABLE_FILTERS - 1]; SWITCHABLE_FILTER_CONTEXTS],
    /// `fc->intra_inter_prob[ctx]`.
    pub intra_inter: [u8; INTRA_INTER_CONTEXTS],
    /// `fc->comp_inter_prob[ctx]`.
    pub comp_inter: [u8; COMP_INTER_CONTEXTS],
    /// `fc->single_ref_prob[ctx][bit]`.
    pub single_ref: [[u8; 2]; REF_CONTEXTS],
    /// `fc->comp_ref_prob[ctx]`.
    pub comp_ref: [u8; REF_CONTEXTS],
    /// `fc->y_mode_prob[block_size_group][node]` (the non-keyframe table).
    pub y_mode: [[u8; INTRA_MODES - 1]; BLOCK_SIZE_GROUPS],
    /// `fc->uv_mode_prob[y_mode][node]` (the non-keyframe table).
    ///
    /// Never forward-updated — see the struct doc comment.
    pub uv_mode: [[u8; INTRA_MODES - 1]; INTRA_MODES],
    /// `fc->partition_prob[ctx][node]`.
    pub partition: [[u8; PARTITION_TYPES - 1]; PARTITION_CONTEXTS],
    /// `fc->nmvc`, the motion-vector probabilities.
    pub mv: NmvContext,
}

impl FrameProbs {
    /// Default probabilities (`vp9_default_coef_probs` et al). Keyframes
    /// always reset every frame context to these defaults
    /// (`vp9_setup_past_independence`).
    #[must_use]
    pub fn defaults() -> Self {
        Self {
            coef: [
                tables::DEFAULT_COEF_PROBS_4X4,
                tables::DEFAULT_COEF_PROBS_8X8,
                tables::DEFAULT_COEF_PROBS_16X16,
                tables::DEFAULT_COEF_PROBS_32X32,
            ],
            skip: tables::DEFAULT_SKIP_PROBS,
            tx8: tables::DEFAULT_TX_8X8_PROBS,
            tx16: tables::DEFAULT_TX_16X16_PROBS,
            tx32: tables::DEFAULT_TX_32X32_PROBS,
            inter_mode: DEFAULT_INTER_MODE_PROBS,
            switchable_interp: DEFAULT_SWITCHABLE_INTERP_PROBS,
            intra_inter: DEFAULT_INTRA_INTER_PROBS,
            comp_inter: DEFAULT_COMP_INTER_PROBS,
            single_ref: DEFAULT_SINGLE_REF_PROBS,
            comp_ref: DEFAULT_COMP_REF_PROBS,
            y_mode: DEFAULT_Y_MODE_PROBS,
            uv_mode: DEFAULT_UV_MODE_PROBS,
            partition: DEFAULT_PARTITION_PROBS,
            mv: DEFAULT_NMV_CONTEXT,
        }
    }
}

/// libvpx `DIFF_UPDATE_PROB`.
const DIFF_UPDATE_PROB: u8 = 252;

/// libvpx `inv_map_table` (vp9_dsubexp.c) for subexp prob updates.
#[rustfmt::skip]
const INV_MAP_TABLE: [u8; 255] = [7, 20, 33, 46, 59, 72, 85, 98, 111, 124, 137, 150, 163, 176, 189, 202, 215, 228, 241, 254, 1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83, 84, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 112, 113, 114, 115, 116, 117, 118, 119, 120, 121, 122, 123, 125, 126, 127, 128, 129, 130, 131, 132, 133, 134, 135, 136, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 151, 152, 153, 154, 155, 156, 157, 158, 159, 160, 161, 162, 164, 165, 166, 167, 168, 169, 170, 171, 172, 173, 174, 175, 177, 178, 179, 180, 181, 182, 183, 184, 185, 186, 187, 188, 190, 191, 192, 193, 194, 195, 196, 197, 198, 199, 200, 201, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212, 213, 214, 216, 217, 218, 219, 220, 221, 222, 223, 224, 225, 226, 227, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 240, 242, 243, 244, 245, 246, 247, 248, 249, 250, 251, 252, 253, 253];

/// `inv_recenter_nonneg` (vp9_dsubexp.c:17-21).
pub(super) fn inv_recenter_nonneg(v: i32, m: i32) -> i32 {
    if v > 2 * m {
        return v;
    }
    if v & 1 != 0 {
        m - ((v + 1) >> 1)
    } else {
        m + (v >> 1)
    }
}

/// `decode_uniform` (vp9_dsubexp.c:23-28).
pub(super) fn decode_uniform(r: &mut BoolReader<'_>) -> i32 {
    let m = (1 << 8) - 191; // 65
    let v = r.read_literal(7) as i32;
    if v < m {
        v
    } else {
        (v << 1) - m + i32::from(r.read_bit())
    }
}

/// `inv_remap_prob` (vp9_dsubexp.c:30-58). `MAX_PROB` = 255.
pub(super) fn inv_remap_prob(v: i32, m0: u8) -> u8 {
    let v = i32::from(INV_MAP_TABLE[v as usize]);
    let m = i32::from(m0) - 1;
    if (m << 1) <= 255 {
        (1 + inv_recenter_nonneg(v, m)) as u8
    } else {
        (255 - inv_recenter_nonneg(v, 255 - 1 - m)) as u8
    }
}

/// `decode_term_subexp` (vp9_dsubexp.c:60-65).
pub(super) fn decode_term_subexp(r: &mut BoolReader<'_>) -> i32 {
    if !r.read_bit() {
        return r.read_literal(4) as i32;
    }
    if !r.read_bit() {
        return r.read_literal(4) as i32 + 16;
    }
    if !r.read_bit() {
        return r.read_literal(5) as i32 + 32;
    }
    decode_uniform(r) + 64
}

/// `vp9_diff_update_prob` (vp9_dsubexp.c:67-72).
pub(super) fn diff_update_prob(r: &mut BoolReader<'_>, p: &mut u8) {
    if r.read_bool(DIFF_UPDATE_PROB) {
        let delp = decode_term_subexp(r);
        *p = inv_remap_prob(delp, *p);
    }
}

/// `BAND_COEFF_CONTEXTS(band)`: band 0 has 3 contexts, others 6.
fn band_coeff_contexts(band: usize) -> usize {
    if band == 0 {
        3
    } else {
        6
    }
}

/// libvpx `MV_UPDATE_PROB` (`vp9/common/vp9_entropymv.h:35`).
///
/// Deliberately a *different* constant from [`DIFF_UPDATE_PROB`] even though
/// both happen to be 252: they gate two different update encodings, and
/// merging them would hide that.
const MV_UPDATE_PROB: u8 = 252;

/// libvpx `SWITCHABLE` (`vp9/common/vp9_filter.h:32`), the sentinel the
/// frame-level `interp_filter` takes when each block codes its own filter.
///
/// [`UncompressedHeader::interp_filter`] stores this raw value: `4` for
/// switchable, otherwise the *raw 2-bit literal* `0..=3` straight off the
/// bitstream (`uncompressed.rs`'s `parse_interp_filter`), **not** yet mapped
/// through `LITERAL_TO_FILTER`. Compare against this constant before any
/// such mapping.
pub const SWITCHABLE: u8 = 4;

/// libvpx `REFERENCE_MODE` (`vp9/common/vp9_onyxc_int.h:53-58`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ReferenceMode {
    /// `SINGLE_REFERENCE`: every block predicts from one reference.
    Single = 0,
    /// `COMPOUND_REFERENCE`: every block predicts from two.
    Compound = 1,
    /// `REFERENCE_MODE_SELECT`: coded per block.
    Select = 2,
}

/// The frame-level inputs `read_compressed_header` reads out of
/// `VP9_COMMON` / `MACROBLOCKD` rather than out of the compressed partition.
///
/// Grouping them keeps the parse signature small and, more importantly,
/// makes the `frame_is_intra_only` trap explicit: it is "key frame **or**
/// intra-only frame" (`frame_is_intra_only`, `vp9_onyxc_int.h`), not the
/// `intra_only` bit alone. Feeding the raw bit here makes a key frame read
/// the inter sections and desynchronise the whole partition.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct HeaderCfg {
    /// `xd->lossless` — forces `ONLY_4X4` instead of reading a tx mode.
    pub lossless: bool,
    /// `frame_is_intra_only(cm)` — [`UncompressedHeader::is_intra_only`].
    pub frame_is_intra_only: bool,
    /// `cm->interp_filter`, raw (see [`SWITCHABLE`]).
    pub interp_filter: u8,
    /// `cm->allow_high_precision_mv`.
    pub allow_high_precision_mv: bool,
    /// `cm->ref_frame_sign_bias`, indexed by reference frame.
    pub ref_frame_sign_bias: [bool; 4],
}

impl HeaderCfg {
    /// Reads every field off a parsed uncompressed header.
    #[must_use]
    pub fn from_header(hdr: &UncompressedHeader) -> Self {
        Self {
            lossless: hdr.quant.lossless(),
            frame_is_intra_only: hdr.is_intra_only(),
            interp_filter: hdr.interp_filter,
            allow_high_precision_mv: hdr.allow_high_precision_mv,
            ref_frame_sign_bias: hdr.ref_frame_sign_bias,
        }
    }

    /// The configuration of a key / intra-only frame, where every field
    /// except `lossless` is unread.
    #[must_use]
    pub fn intra(lossless: bool) -> Self {
        Self {
            lossless,
            frame_is_intra_only: true,
            interp_filter: 0,
            allow_high_precision_mv: false,
            ref_frame_sign_bias: [false; 4],
        }
    }
}

/// What a compressed header decides, beyond the probability updates it
/// writes into [`FrameProbs`].
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct CompressedHeader {
    /// `cm->tx_mode`.
    pub tx_mode: TxMode,
    /// `cm->reference_mode`. Always [`ReferenceMode::Single`] on an intra
    /// frame, which codes no reference mode at all.
    pub reference_mode: ReferenceMode,
}

/// `read_tx_mode` (`vp9_decodeframe.c:68-73`).
fn read_tx_mode(r: &mut BoolReader<'_>) -> TxMode {
    let mut v = r.read_literal(2);
    if v == 3 {
        v += u32::from(r.read_bit());
    }
    match v {
        0 => TxMode::Only4x4,
        1 => TxMode::Allow8x8,
        2 => TxMode::Allow16x16,
        3 => TxMode::Allow32x32,
        _ => TxMode::Select,
    }
}

/// `read_tx_mode_probs` (`vp9_decodeframe.c:75-89`).
fn read_tx_mode_probs(r: &mut BoolReader<'_>, probs: &mut FrameProbs) {
    for row in &mut probs.tx8 {
        for p in row {
            diff_update_prob(r, p);
        }
    }
    for row in &mut probs.tx16 {
        for p in row {
            diff_update_prob(r, p);
        }
    }
    for row in &mut probs.tx32 {
        for p in row {
            diff_update_prob(r, p);
        }
    }
}

/// `read_coef_probs` (`vp9_decodeframe.c:1314-1333`): one optional update
/// pass per coded transform size.
fn read_coef_probs(r: &mut BoolReader<'_>, probs: &mut FrameProbs, tx_mode: TxMode) {
    for tx_size in 0..=tx_mode.biggest_tx_size() {
        if r.read_bit() {
            for plane in 0..2 {
                for is_inter in 0..2 {
                    for band in 0..6 {
                        for ctx in 0..band_coeff_contexts(band) {
                            for node in 0..3 {
                                diff_update_prob(
                                    r,
                                    &mut probs.coef[tx_size][plane][is_inter][band][ctx][node],
                                );
                            }
                        }
                    }
                }
            }
        }
    }
}

/// `read_inter_mode_probs` (`vp9_decodeframe.c:98-103`).
fn read_inter_mode_probs(r: &mut BoolReader<'_>, probs: &mut FrameProbs) {
    for ctx in &mut probs.inter_mode {
        for p in ctx {
            diff_update_prob(r, p);
        }
    }
}

/// `read_switchable_interp_probs` (`vp9_decodeframe.c:91-96`).
fn read_switchable_interp_probs(r: &mut BoolReader<'_>, probs: &mut FrameProbs) {
    for ctx in &mut probs.switchable_interp {
        for p in ctx {
            diff_update_prob(r, p);
        }
    }
}

/// `read_frame_reference_mode` (`vp9_decodeframe.c:105-114`), verbatim:
///
/// ```c
/// if (vp9_compound_reference_allowed(cm)) {
///   return vpx_read_bit(r)
///              ? (vpx_read_bit(r) ? REFERENCE_MODE_SELECT : COMPOUND_REFERENCE)
///              : SINGLE_REFERENCE;
/// } else {
///   return SINGLE_REFERENCE;
/// }
/// ```
///
/// The `else` branch reads **no bits at all**, so a frame whose reference
/// sign biases all agree has two fewer symbols in its header than one whose
/// do not.
fn read_frame_reference_mode(r: &mut BoolReader<'_>, sign_bias: &[bool; 4]) -> ReferenceMode {
    if is_compound_reference_allowed(sign_bias) {
        if r.read_bit() {
            if r.read_bit() {
                ReferenceMode::Select
            } else {
                ReferenceMode::Compound
            }
        } else {
            ReferenceMode::Single
        }
    } else {
        ReferenceMode::Single
    }
}

/// `read_frame_reference_mode_probs` (`vp9_decodeframe.c:116-133`).
///
/// Note the asymmetry: `comp_inter` only for `SELECT`, `single_ref` for
/// anything that is not `COMPOUND` (so `SELECT` reads it too), `comp_ref`
/// for anything that is not `SINGLE`. `SELECT` therefore reads all three.
fn read_frame_reference_mode_probs(
    r: &mut BoolReader<'_>,
    probs: &mut FrameProbs,
    reference_mode: ReferenceMode,
) {
    if reference_mode == ReferenceMode::Select {
        for p in &mut probs.comp_inter {
            diff_update_prob(r, p);
        }
    }
    if reference_mode != ReferenceMode::Compound {
        for ctx in &mut probs.single_ref {
            diff_update_prob(r, &mut ctx[0]);
            diff_update_prob(r, &mut ctx[1]);
        }
    }
    if reference_mode != ReferenceMode::Single {
        for p in &mut probs.comp_ref {
            diff_update_prob(r, p);
        }
    }
}

/// `update_mv_probs` (`vp9_decodeframe.c:135-139`):
///
/// ```c
/// for (i = 0; i < n; ++i)
///   if (vpx_read(r, MV_UPDATE_PROB)) p[i] = (vpx_read_literal(r, 7) << 1) | 1;
/// ```
///
/// **Not** a subexponential update: a raw 7-bit literal, forced odd. Values
/// written by this path are always odd and never zero.
fn update_mv_probs(r: &mut BoolReader<'_>, probs: &mut [u8]) {
    for p in probs {
        if r.read_bool(MV_UPDATE_PROB) {
            *p = ((r.read_literal(7) << 1) | 1) as u8;
        }
    }
}

/// `read_mv_probs` (`vp9_decodeframe.c:141-168`).
///
/// Three **sequential** passes, in this order:
///
/// 1. `joints`, then for each component `sign`, `classes`, `class0`, `bits`;
/// 2. for each component `class0_fp[0..CLASS0_SIZE]`, then `fp`;
/// 3. only when `allow_hp`, for each component `class0_hp` then `hp`.
///
/// Fusing passes 1 and 2 into a single per-component loop — the obvious
/// "simplification" — reorders the bitstream and silently mis-decodes every
/// motion vector in the frame.
fn read_mv_probs(r: &mut BoolReader<'_>, mv: &mut NmvContext, allow_hp: bool) {
    update_mv_probs(r, &mut mv.joints);

    for comp in &mut mv.comps {
        update_mv_probs(r, core::slice::from_mut(&mut comp.sign));
        update_mv_probs(r, &mut comp.classes);
        update_mv_probs(r, &mut comp.class0);
        update_mv_probs(r, &mut comp.bits);
    }

    for comp in &mut mv.comps {
        for fp in &mut comp.class0_fp {
            update_mv_probs(r, fp);
        }
        update_mv_probs(r, &mut comp.fp);
    }

    if allow_hp {
        for comp in &mut mv.comps {
            update_mv_probs(r, core::slice::from_mut(&mut comp.class0_hp));
            update_mv_probs(r, core::slice::from_mut(&mut comp.hp));
        }
    }
}

/// Parses a compressed header out of an already-initialised bool reader,
/// updating `probs` in place — the body of `read_compressed_header`
/// (`vp9_decodeframe.c:2879-2911`) without its reader setup or its
/// `vpx_reader_has_error` return.
///
/// Split out from [`parse_compressed_header`] so a caller (today: this
/// module's tests) can keep reading from the same reader afterwards and
/// check that the parse consumed exactly the symbols it should have.
pub(super) fn parse_compressed_header_into(
    r: &mut BoolReader<'_>,
    cfg: &HeaderCfg,
    probs: &mut FrameProbs,
) -> CompressedHeader {
    let tx_mode = if cfg.lossless {
        TxMode::Only4x4
    } else {
        read_tx_mode(r)
    };
    if tx_mode == TxMode::Select {
        read_tx_mode_probs(r, probs);
    }
    read_coef_probs(r, probs, tx_mode);

    for p in &mut probs.skip {
        diff_update_prob(r, p);
    }

    let mut reference_mode = ReferenceMode::Single;
    if !cfg.frame_is_intra_only {
        read_inter_mode_probs(r, probs);

        if cfg.interp_filter == SWITCHABLE {
            read_switchable_interp_probs(r, probs);
        }

        for p in &mut probs.intra_inter {
            diff_update_prob(r, p);
        }

        reference_mode = read_frame_reference_mode(r, &cfg.ref_frame_sign_bias);
        // `vp9_setup_compound_reference_mode(cm)` runs here for a non-single
        // mode; it reads no bits, and this decoder derives the same
        // comp_fixed_ref / comp_var_ref on demand from the sign biases via
        // `refs::setup_compound_reference_mode`, so the returned
        // `reference_mode` is all the caller needs.
        read_frame_reference_mode_probs(r, probs, reference_mode);

        for group in &mut probs.y_mode {
            for p in group {
                diff_update_prob(r, p);
            }
        }

        for ctx in &mut probs.partition {
            for p in ctx {
                diff_update_prob(r, p);
            }
        }

        read_mv_probs(r, &mut probs.mv, cfg.allow_high_precision_mv);
    }

    CompressedHeader {
        tx_mode,
        reference_mode,
    }
}

/// Parses a compressed header of either frame type, updating `probs` in
/// place — `read_compressed_header` (`vp9_decodeframe.c:2866-2914`).
///
/// # Errors
///
/// Returns [`CodecError::InvalidBitstream`] on a bad marker bit or when the
/// bool decoder consumed more data than the partition holds (libvpx's
/// `vpx_reader_has_error` return value, which the caller turns into
/// `corrupted`).
pub fn parse_compressed_header(
    data: &[u8],
    cfg: &HeaderCfg,
    probs: &mut FrameProbs,
) -> CodecResult<CompressedHeader> {
    let mut r = BoolReader::new(data).ok_or_else(|| {
        CodecError::InvalidBitstream("VP9 compressed header: invalid marker bit".into())
    })?;
    let header = parse_compressed_header_into(&mut r, cfg, probs);
    if r.has_error() {
        return Err(CodecError::InvalidBitstream(
            "VP9 compressed header overran its partition".into(),
        ));
    }
    Ok(header)
}

/// Parses the compressed header of a key / intra-only frame, where every
/// inter section is absent. Returns the parsed `TxMode`.
///
/// A thin wrapper over [`parse_compressed_header`] with
/// [`HeaderCfg::intra`]; kept as its own entry point because that is the
/// only shape the intra reconstruction path needs.
///
/// # Errors
///
/// Returns [`CodecError::InvalidBitstream`] on a bad marker bit or when the
/// bool decoder consumed more data than the partition holds.
pub fn parse_compressed_header_intra(
    data: &[u8],
    lossless: bool,
    probs: &mut FrameProbs,
) -> CodecResult<TxMode> {
    parse_compressed_header(data, &HeaderCfg::intra(lossless), probs).map(|h| h.tx_mode)
}

