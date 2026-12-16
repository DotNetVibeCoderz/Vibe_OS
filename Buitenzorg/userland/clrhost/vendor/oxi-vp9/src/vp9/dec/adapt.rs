//! VP9 backward probability adaptation — ports of libvpx v1.15.2
//! `vp9_adapt_coef_probs` (`vp9/common/vp9_entropy.c:1055-1100`),
//! `vp9_adapt_mode_probs` (`vp9/common/vp9_entropymode.c:340-410`),
//! `vp9_adapt_mv_probs` (`vp9/common/vp9_entropymv.c:154-188`) and the
//! `vpx_dsp` probability-merge primitives they are built from
//! (`vpx_dsp/prob.h:48-95`, `vpx_dsp/prob.c:26-47`).
//!
//! # What backward adaptation is
//!
//! A VP9 frame that is neither error-resilient nor frame-parallel ends by
//! folding the symbol counts it observed ([`FrameCounts`]) into its working
//! probability context, so the *next* frame that names the same
//! `frame_context_idx` starts from probabilities tuned to what actually
//! happened. libvpx runs it at the end of `vp9_decode_frame`
//! (`vp9_decodeframe.c:3049-3057`):
//!
//! ```c
//! if (!cm->error_resilient_mode && !cm->frame_parallel_decoding_mode) {
//!   vp9_adapt_coef_probs(cm);
//!   if (!frame_is_intra_only(cm)) {
//!     vp9_adapt_mode_probs(cm);
//!     vp9_adapt_mv_probs(cm, cm->allow_high_precision_mv);
//!   }
//! }
//! ```
//!
//! Two properties of that snippet drive this module:
//!
//! * **Coefficient adaptation runs for every adapting frame, including key
//!   and intra-only frames.** [`adapt_coef_probs`] is therefore live code:
//!   [`super::state::Vp9DecState::finish_frame`] calls it, and an intra-only
//!   frame that loads an adapted context decodes against its result.
//! * **Mode and MV adaptation run only for inter frames.**
//!   [`super::state::Vp9DecState::adapt_probabilities`] keeps that gate, and
//!   it is not cosmetic: a key frame populates the `partition`, `y_mode` and
//!   `skip` counters exactly as an inter frame does, so dropping it would
//!   move probabilities libvpx leaves alone and desynchronise every later
//!   frame that loads the context.
//!
//! # `pre_fc` is the *saved* context, not the working one
//!
//! Every adaptation function merges into `cm->fc` from
//! `cm->frame_contexts[cm->frame_context_idx]` — the context as it was
//! *loaded*, before the compressed header's `diff_update_prob` passes
//! modified the working copy, and before the post-adaptation save writes it
//! back. Passing the post-header working context as `pre` would be a
//! different (wrong) computation whenever the frame updated a probability,
//! so every entry point here takes `pre` explicitly rather than deriving it.
//!
//! # Coverage of `vp9_adapt_mode_probs`
//!
//! [`adapt_mode_probs`] is the **complete** eleven-group statement list of
//! `vp9_adapt_mode_probs` (`vp9_entropymode.c:340-410`), in libvpx's order:
//! `intra_inter`, `comp_inter`, `comp_ref`, `single_ref`, `inter_mode`,
//! `y_mode`, `uv_mode`, `partition`, `switchable_interp` (gated on
//! `cm->interp_filter == SWITCHABLE`), the transform sizes (gated on
//! `cm->tx_mode == TX_MODE_SELECT`, [`adapt_tx_probs`]) and `skip`
//! ([`adapt_skip_probs`]). The last two keep their own entry points because
//! they are separately testable and because [`adapt_tx_probs`]'s gate is a
//! different condition from the function's own.
//!
//! Every group has a [`FrameProbs`] field to land in — including
//! [`FrameProbs::uv_mode`], the one the compressed header never
//! forward-updates, which exists precisely so that this function has
//! somewhere to write. An earlier revision of this module deliberately
//! refused to define a function called `adapt_mode_probs` while only two of
//! the eleven groups had a home; the fields exist now, so the name is
//! honest.

#![forbid(unsafe_code)]
// Every probability here is a `u8` by construction: the merge arithmetic is
// carried in wider integers and clamped to `[1, 255]` (`get_prob`) or bounded
// by `255 * 256` before the `>> 8` (`weighted_prob`) before any narrowing.
#![allow(clippy::cast_possible_truncation)]
#[allow(unused_imports)]
use crate::prelude::*;


use super::counts::{
    FrameCounts, NmvCounts, COEFF_CONTEXTS, COEF_BANDS, EOB_MODEL_TOKEN, ONE_TOKEN, PLANE_TYPES,
    REF_TYPES, SKIP_CONTEXTS, TWO_TOKEN, TX_SIZES, TX_SIZE_CONTEXTS, UNCONSTRAINED_NODES,
    ZERO_TOKEN,
};
use super::hdr::{FrameProbs, TxMode};
use super::tables;
use super::tables_inter::{
    NmvContext, CLASS0_SIZE, INTER_MODE_TREE, MV_CLASS0_TREE, MV_CLASS_TREE, MV_FP_TREE,
    MV_JOINT_TREE, MV_OFFSET_BITS, SWITCHABLE_INTERP_TREE,
};
use crate::vp9::uncompressed::Vp9FrameType;

/// libvpx `COEF_COUNT_SAT` / `COEF_COUNT_SAT_KEY` / `COEF_COUNT_SAT_AFTER_KEY`
/// (`vp9_entropy.c:1048-1053`) — all three are 24, so the count saturation is
/// the same whichever branch `vp9_adapt_coef_probs` takes.
pub const COEF_COUNT_SAT: u32 = 24;
/// libvpx `COEF_MAX_UPDATE_FACTOR_KEY` (`vp9_entropy.c:1051`), used when
/// `frame_is_intra_only(cm)`.
pub const COEF_MAX_UPDATE_FACTOR_KEY: u32 = 112;
/// libvpx `COEF_MAX_UPDATE_FACTOR_AFTER_KEY` (`vp9_entropy.c:1053`), used by
/// an inter frame whose predecessor was a key frame — "adapt quickly".
pub const COEF_MAX_UPDATE_FACTOR_AFTER_KEY: u32 = 128;
/// libvpx `COEF_MAX_UPDATE_FACTOR` (`vp9_entropy.c:1049`), the steady-state
/// inter-frame factor.
pub const COEF_MAX_UPDATE_FACTOR: u32 = 112;

/// libvpx `MODE_MV_COUNT_SAT` (`vpx_dsp/prob.h:37`).
pub const MODE_MV_COUNT_SAT: u32 = 20;

/// libvpx `count_to_update_factor` (`vpx_dsp/prob.h:79-82`), i.e.
/// `MODE_MV_MAX_UPDATE_FACTOR (128) * count / MODE_MV_COUNT_SAT (20)` in
/// integer arithmetic, tabulated for `count` in `0..=20`.
const COUNT_TO_UPDATE_FACTOR: [u32; MODE_MV_COUNT_SAT as usize + 1] = [
    0, 6, 12, 19, 25, 32, 38, 44, 51, 57, 64, 70, 76, 83, 89, 96, 102, 108, 115, 121, 128,
];

/// `BAND_COEFF_CONTEXTS(band)` (`vp9_entropy.h:108`): band 0 carries 3
/// contexts, every other band 6. The remaining band-0 slots are neither
/// coded nor adapted.
const fn band_coeff_contexts(band: usize) -> usize {
    if band == 0 {
        3
    } else {
        COEFF_CONTEXTS
    }
}

/// libvpx `get_prob` (`vpx_dsp/prob.h:48-56`):
///
/// ```c
/// const int p = (int)(((uint64_t)num * 256 + (den >> 1)) / den);
/// const int clipped_prob = p | ((255 - p) >> 23) | (p == 0);
/// ```
///
/// The bit-twiddling clamp is exactly "saturate to `[1, 255]`": `p == 0`
/// forces the low bit, and `p > 255` makes `255 - p` negative so its
/// arithmetic shift fills with ones.
///
/// libvpx `assert(den != 0)`s instead of handling zero; every caller in this
/// module guards (`get_binary_prob` returns 128, `mode_mv_merge_prob`
/// returns the unmodified prior), so the zero branch below is unreachable
/// and exists only to keep this function total rather than panicking.
#[must_use]
pub fn get_prob(num: u32, den: u32) -> u8 {
    if den == 0 {
        return 128;
    }
    let p = (u64::from(num) * 256 + u64::from(den >> 1)) / u64::from(den);
    p.clamp(1, 255) as u8
}

/// libvpx `get_binary_prob` (`vpx_dsp/prob.h:58-62`): the probability of the
/// zero branch, or 128 when nothing was observed.
#[must_use]
pub fn get_binary_prob(n0: u32, n1: u32) -> u8 {
    let den = u64::from(n0) + u64::from(n1);
    if den == 0 {
        return 128;
    }
    let p = (u64::from(n0) * 256 + den / 2) / den;
    p.clamp(1, 255) as u8
}

/// libvpx `weighted_prob` (`vpx_dsp/prob.h:65-67`):
/// `ROUND_POWER_OF_TWO(prob1 * (256 - factor) + prob2 * factor, 8)`.
#[must_use]
pub fn weighted_prob(prob1: u8, prob2: u8, factor: u32) -> u8 {
    let f = factor.min(256);
    let acc = u32::from(prob1) * (256 - f) + u32::from(prob2) * f;
    ((acc + 128) >> 8) as u8
}

/// libvpx `merge_probs` (`vpx_dsp/prob.h:69-76`) — the coefficient-side
/// merge, parameterised by saturation and maximum update factor.
#[must_use]
pub fn merge_prob(pre_prob: u8, ct: [u32; 2], count_sat: u32, max_update_factor: u32) -> u8 {
    let prob = get_binary_prob(ct[0], ct[1]);
    if count_sat == 0 {
        // libvpx never calls with a zero saturation (COEF_COUNT_SAT is 24);
        // keeping the prior is the only defined answer without dividing by
        // zero.
        return pre_prob;
    }
    let total = u64::from(ct[0]) + u64::from(ct[1]);
    let count = total.min(u64::from(count_sat)) as u32;
    let factor = max_update_factor * count / count_sat;
    weighted_prob(pre_prob, prob, factor)
}

/// libvpx `mode_mv_merge_probs` (`vpx_dsp/prob.h:84-95`) — the mode/MV-side
/// merge, with `MODE_MV_COUNT_SAT` / `MODE_MV_MAX_UPDATE_FACTOR` baked in
/// via [`COUNT_TO_UPDATE_FACTOR`].
///
/// Note this is **not** [`merge_prob`] with those two constants substituted:
/// an all-zero count vector returns the prior untouched here, where
/// `merge_probs` would compute `get_binary_prob(0, 0) == 128` and then apply
/// it with factor 0. The two agree numerically in that case, but only
/// because factor 0 discards the 128; the code paths are distinct and both
/// are ported.
#[must_use]
pub fn mode_mv_merge_prob(pre_prob: u8, ct: [u32; 2]) -> u8 {
    let den = u64::from(ct[0]) + u64::from(ct[1]);
    if den == 0 {
        return pre_prob;
    }
    let count = den.min(u64::from(MODE_MV_COUNT_SAT)) as usize;
    let factor = COUNT_TO_UPDATE_FACTOR[count];
    let prob = get_prob_u64(u64::from(ct[0]), den);
    weighted_prob(pre_prob, prob, factor)
}

/// [`get_prob`] over `u64` operands, for the mode/MV path whose denominator
/// is a sum of two `u32` counters.
fn get_prob_u64(num: u64, den: u64) -> u8 {
    if den == 0 {
        return 128;
    }
    let p = (num.saturating_mul(256).saturating_add(den >> 1)) / den;
    p.clamp(1, 255) as u8
}

/// libvpx `vpx_tree_merge_probs` / `tree_merge_probs_impl`
/// (`vpx_dsp/prob.c:26-47`): walks a VP9 token tree bottom-up, merging each
/// internal node against the summed leaf counts below its two branches.
///
/// `tree` is the flat `vpx_tree_index` array (`<= 0` is a leaf naming
/// `counts[-value]`, `> 0` is the index of the child node pair), `pre_probs`
/// / `probs` are indexed by `node >> 1`.
pub fn tree_merge_probs(tree: &[i8], pre_probs: &[u8], counts: &[u32], probs: &mut [u8]) {
    tree_merge_probs_impl(0, tree, pre_probs, counts, probs);
}

fn tree_merge_probs_impl(
    i: usize,
    tree: &[i8],
    pre_probs: &[u8],
    counts: &[u32],
    probs: &mut [u8],
) -> u32 {
    let l = tree[i];
    let left_count = if l <= 0 {
        counts[usize::from(l.unsigned_abs())]
    } else {
        tree_merge_probs_impl(l as usize, tree, pre_probs, counts, probs)
    };
    let r = tree[i + 1];
    let right_count = if r <= 0 {
        counts[usize::from(r.unsigned_abs())]
    } else {
        tree_merge_probs_impl(r as usize, tree, pre_probs, counts, probs)
    };
    probs[i >> 1] = mode_mv_merge_prob(pre_probs[i >> 1], [left_count, right_count]);
    left_count.saturating_add(right_count)
}

/// The `(count_sat, update_factor)` pair `vp9_adapt_coef_probs` selects
/// (`vp9_entropy.c:1084-1098`).
///
/// `frame_is_intra_only` is "key frame or intra-only frame";
/// `last_frame_type` is the *previous* decoded frame's type, which is why
/// [`super::state::Vp9DecState::finish_frame`] must adapt before it advances
/// `last_frame_type`.
#[must_use]
pub fn coef_adaptation_params(
    frame_is_intra_only: bool,
    last_frame_type: Vp9FrameType,
) -> (u32, u32) {
    if frame_is_intra_only {
        (COEF_COUNT_SAT, COEF_MAX_UPDATE_FACTOR_KEY)
    } else if last_frame_type == Vp9FrameType::Key {
        (COEF_COUNT_SAT, COEF_MAX_UPDATE_FACTOR_AFTER_KEY)
    } else {
        (COEF_COUNT_SAT, COEF_MAX_UPDATE_FACTOR)
    }
}

/// libvpx `vp9_adapt_coef_probs` + its `adapt_coef_probs` helper
/// (`vp9_entropy.c:1055-1100`).
///
/// `fc` is the working context to update in place, `pre` the saved context
/// the frame loaded (`cm->frame_contexts[cm->frame_context_idx]`).
///
/// The three branch counts per (band, ctx) reconstruct the binary decisions
/// the model tree actually coded:
///
/// ```c
/// { neob, eob_counts - neob }, { n0, n1 + n2 }, { n1, n2 }
/// ```
///
/// where `neob` is how often the EOB branch *terminated* the block and
/// `eob_counts` how often it was read at all — which is precisely why
/// [`FrameCounts::eob_branch`] has to be incremented before the EOB read
/// rather than derived from the token counts afterwards.
pub fn adapt_coef_probs(
    fc: &mut FrameProbs,
    pre: &FrameProbs,
    counts: &FrameCounts,
    frame_is_intra_only: bool,
    last_frame_type: Vp9FrameType,
) {
    let (count_sat, update_factor) = coef_adaptation_params(frame_is_intra_only, last_frame_type);
    for tx in 0..TX_SIZES {
        for i in 0..PLANE_TYPES {
            for j in 0..REF_TYPES {
                for k in 0..COEF_BANDS {
                    for l in 0..band_coeff_contexts(k) {
                        let slot = &counts.coef[tx][i][j][k][l];
                        let n0 = slot[ZERO_TOKEN];
                        let n1 = slot[ONE_TOKEN];
                        let n2 = slot[TWO_TOKEN];
                        let neob = slot[EOB_MODEL_TOKEN];
                        let eob = counts.eob_branch[tx][i][j][k][l];
                        let branch_ct = [
                            [neob, eob.saturating_sub(neob)],
                            [n0, n1.saturating_add(n2)],
                            [n1, n2],
                        ];
                        for (m, ct) in branch_ct.iter().enumerate().take(UNCONSTRAINED_NODES) {
                            fc.coef[tx][i][j][k][l][m] = merge_prob(
                                pre.coef[tx][i][j][k][l][m],
                                *ct,
                                count_sat,
                                update_factor,
                            );
                        }
                    }
                }
            }
        }
    }
}

/// libvpx `tx_counts_to_branch_counts_32x32` (`vp9_entropymode.c:288-297`).
#[must_use]
pub fn tx_counts_to_branch_counts_32x32(p: &[u32; TX_SIZES]) -> [[u32; 2]; TX_SIZES - 1] {
    [
        [p[0], p[1].saturating_add(p[2]).saturating_add(p[3])],
        [p[1], p[2].saturating_add(p[3])],
        [p[2], p[3]],
    ]
}

/// libvpx `tx_counts_to_branch_counts_16x16` (`vp9_entropymode.c:299-305`).
#[must_use]
pub fn tx_counts_to_branch_counts_16x16(p: &[u32; TX_SIZES - 1]) -> [[u32; 2]; TX_SIZES - 2] {
    [[p[0], p[1].saturating_add(p[2])], [p[1], p[2]]]
}

/// libvpx `tx_counts_to_branch_counts_8x8` (`vp9_entropymode.c:307-311`).
#[must_use]
pub fn tx_counts_to_branch_counts_8x8(p: &[u32; TX_SIZES - 2]) -> [[u32; 2]; TX_SIZES - 3] {
    [[p[0], p[1]]]
}

/// The `if (cm->tx_mode == TX_MODE_SELECT)` block of `vp9_adapt_mode_probs`
/// (`vp9_entropymode.c:379-404`).
///
/// A no-op unless the frame coded `TX_MODE_SELECT`, exactly as in libvpx:
/// when the transform size is not per-block-selected, no tx symbol was read,
/// so no tx probability may move.
pub fn adapt_tx_probs(
    fc: &mut FrameProbs,
    pre: &FrameProbs,
    counts: &FrameCounts,
    tx_mode: TxMode,
) {
    if tx_mode != TxMode::Select {
        return;
    }
    for i in 0..TX_SIZE_CONTEXTS {
        let ct8 = tx_counts_to_branch_counts_8x8(&counts.tx.p8x8[i]);
        for (j, ct) in ct8.iter().enumerate() {
            fc.tx8[i][j] = mode_mv_merge_prob(pre.tx8[i][j], *ct);
        }
        let ct16 = tx_counts_to_branch_counts_16x16(&counts.tx.p16x16[i]);
        for (j, ct) in ct16.iter().enumerate() {
            fc.tx16[i][j] = mode_mv_merge_prob(pre.tx16[i][j], *ct);
        }
        let ct32 = tx_counts_to_branch_counts_32x32(&counts.tx.p32x32[i]);
        for (j, ct) in ct32.iter().enumerate() {
            fc.tx32[i][j] = mode_mv_merge_prob(pre.tx32[i][j], *ct);
        }
    }
}

/// The final loop of `vp9_adapt_mode_probs` (`vp9_entropymode.c:406-408`).
pub fn adapt_skip_probs(fc: &mut FrameProbs, pre: &FrameProbs, counts: &FrameCounts) {
    for i in 0..SKIP_CONTEXTS {
        fc.skip[i] = mode_mv_merge_prob(pre.skip[i], counts.skip[i]);
    }
}

/// libvpx `vp9_adapt_mode_probs` (`vp9_entropymode.c:340-410`), complete —
/// all eleven probability groups, in libvpx's order:
///
/// ```c
/// for (i = 0; i < INTRA_INTER_CONTEXTS; i++)
///   fc->intra_inter_prob[i] = mode_mv_merge_probs(pre_fc->intra_inter_prob[i],
///                                                 counts->intra_inter[i]);
/// for (i = 0; i < COMP_INTER_CONTEXTS; i++)
///   fc->comp_inter_prob[i] = mode_mv_merge_probs(pre_fc->comp_inter_prob[i],
///                                                counts->comp_inter[i]);
/// for (i = 0; i < REF_CONTEXTS; i++)
///   fc->comp_ref_prob[i] = mode_mv_merge_probs(pre_fc->comp_ref_prob[i],
///                                              counts->comp_ref[i]);
/// for (i = 0; i < REF_CONTEXTS; i++)
///   for (j = 0; j < 2; j++)
///     fc->single_ref_prob[i][j] = mode_mv_merge_probs(
///         pre_fc->single_ref_prob[i][j], counts->single_ref[i][j]);
/// for (i = 0; i < INTER_MODE_CONTEXTS; i++)
///   vpx_tree_merge_probs(vp9_inter_mode_tree, pre_fc->inter_mode_probs[i],
///                        counts->inter_mode[i], fc->inter_mode_probs[i]);
/// for (i = 0; i < BLOCK_SIZE_GROUPS; i++)
///   vpx_tree_merge_probs(vp9_intra_mode_tree, pre_fc->y_mode_prob[i],
///                        counts->y_mode[i], fc->y_mode_prob[i]);
/// for (i = 0; i < INTRA_MODES; ++i)
///   vpx_tree_merge_probs(vp9_intra_mode_tree, pre_fc->uv_mode_prob[i],
///                        counts->uv_mode[i], fc->uv_mode_prob[i]);
/// for (i = 0; i < PARTITION_CONTEXTS; i++)
///   vpx_tree_merge_probs(vp9_partition_tree, pre_fc->partition_prob[i],
///                        counts->partition[i], fc->partition_prob[i]);
/// if (cm->interp_filter == SWITCHABLE) { ... switchable_interp ... }
/// if (cm->tx_mode == TX_MODE_SELECT)  { ... tx probs ... }
/// for (i = 0; i < SKIP_CONTEXTS; ++i)
///   fc->skip_probs[i] = mode_mv_merge_probs(pre_fc->skip_probs[i],
///                                           counts->skip[i]);
/// ```
///
/// Two gates are load-bearing and both are the *frame-level* value, not a
/// per-block one:
///
/// * `switchable_interp` moves only when the frame coded
///   `interp_filter == SWITCHABLE`, i.e. when any block actually read a
///   filter symbol. `interp_filter_is_switchable` is
///   [`super::hdr::SWITCHABLE`] compared against the **raw** header value
///   (the `LITERAL_TO_FILTER` permutation maps `4` to itself, so either form
///   answers this question identically).
/// * the transform probabilities move only under `TX_MODE_SELECT`
///   ([`adapt_tx_probs`], which re-checks it itself).
///
/// libvpx calls this only for a non-intra frame
/// (`if (!frame_is_intra_only(cm))`, `vp9_decodeframe.c:3052`); the caller
/// ([`super::state::Vp9DecState::adapt_probabilities`]) keeps that gate,
/// because an intra frame's `y_mode` / `partition` / `skip` counters *are*
/// populated (a key frame codes partitions and skips) and adapting from them
/// would move probabilities libvpx leaves alone.
pub fn adapt_mode_probs(
    fc: &mut FrameProbs,
    pre: &FrameProbs,
    counts: &FrameCounts,
    interp_filter_is_switchable: bool,
    tx_mode: TxMode,
) {
    for ((p, pre_p), ct) in fc
        .intra_inter
        .iter_mut()
        .zip(pre.intra_inter.iter())
        .zip(counts.intra_inter.iter())
    {
        *p = mode_mv_merge_prob(*pre_p, *ct);
    }
    for ((p, pre_p), ct) in fc
        .comp_inter
        .iter_mut()
        .zip(pre.comp_inter.iter())
        .zip(counts.comp_inter.iter())
    {
        *p = mode_mv_merge_prob(*pre_p, *ct);
    }
    for ((p, pre_p), ct) in fc
        .comp_ref
        .iter_mut()
        .zip(pre.comp_ref.iter())
        .zip(counts.comp_ref.iter())
    {
        *p = mode_mv_merge_prob(*pre_p, *ct);
    }
    for ((row, pre_row), ct_row) in fc
        .single_ref
        .iter_mut()
        .zip(pre.single_ref.iter())
        .zip(counts.single_ref.iter())
    {
        for ((p, pre_p), ct) in row.iter_mut().zip(pre_row.iter()).zip(ct_row.iter()) {
            *p = mode_mv_merge_prob(*pre_p, *ct);
        }
    }

    for ((row, pre_row), ct_row) in fc
        .inter_mode
        .iter_mut()
        .zip(pre.inter_mode.iter())
        .zip(counts.inter_mode.iter())
    {
        tree_merge_probs(&INTER_MODE_TREE, pre_row, ct_row, row);
    }
    for ((row, pre_row), ct_row) in fc
        .y_mode
        .iter_mut()
        .zip(pre.y_mode.iter())
        .zip(counts.y_mode.iter())
    {
        tree_merge_probs(&tables::INTRA_MODE_TREE, pre_row, ct_row, row);
    }
    for ((row, pre_row), ct_row) in fc
        .uv_mode
        .iter_mut()
        .zip(pre.uv_mode.iter())
        .zip(counts.uv_mode.iter())
    {
        tree_merge_probs(&tables::INTRA_MODE_TREE, pre_row, ct_row, row);
    }
    for ((row, pre_row), ct_row) in fc
        .partition
        .iter_mut()
        .zip(pre.partition.iter())
        .zip(counts.partition.iter())
    {
        tree_merge_probs(&tables::PARTITION_TREE, pre_row, ct_row, row);
    }

    if interp_filter_is_switchable {
        for ((row, pre_row), ct_row) in fc
            .switchable_interp
            .iter_mut()
            .zip(pre.switchable_interp.iter())
            .zip(counts.switchable_interp.iter())
        {
            tree_merge_probs(&SWITCHABLE_INTERP_TREE, pre_row, ct_row, row);
        }
    }

    adapt_tx_probs(fc, pre, counts, tx_mode);
    adapt_skip_probs(fc, pre, counts);
}

/// libvpx `vp9_adapt_mv_probs` (`vp9_entropymv.c:154-188`), complete.
///
/// `allow_hp` is the frame's `allow_high_precision_mv`: the two
/// high-precision probabilities are adapted only when the frame could code
/// them, otherwise their counters are all zero *and* libvpx skips the merge
/// entirely.
pub fn adapt_mv_probs(fc: &mut NmvContext, pre: &NmvContext, counts: &NmvCounts, allow_hp: bool) {
    tree_merge_probs(&MV_JOINT_TREE, &pre.joints, &counts.joints, &mut fc.joints);

    for i in 0..2 {
        let pre_comp = &pre.comps[i];
        let c = &counts.comps[i];
        let comp = &mut fc.comps[i];

        comp.sign = mode_mv_merge_prob(pre_comp.sign, c.sign);
        tree_merge_probs(
            &MV_CLASS_TREE,
            &pre_comp.classes,
            &c.classes,
            &mut comp.classes,
        );
        tree_merge_probs(
            &MV_CLASS0_TREE,
            &pre_comp.class0,
            &c.class0,
            &mut comp.class0,
        );

        for j in 0..MV_OFFSET_BITS {
            comp.bits[j] = mode_mv_merge_prob(pre_comp.bits[j], c.bits[j]);
        }

        for j in 0..CLASS0_SIZE {
            tree_merge_probs(
                &MV_FP_TREE,
                &pre_comp.class0_fp[j],
                &c.class0_fp[j],
                &mut comp.class0_fp[j],
            );
        }

        tree_merge_probs(&MV_FP_TREE, &pre_comp.fp, &c.fp, &mut comp.fp);

        if allow_hp {
            comp.class0_hp = mode_mv_merge_prob(pre_comp.class0_hp, c.class0_hp);
            comp.hp = mode_mv_merge_prob(pre_comp.hp, c.hp);
        }
    }
}

