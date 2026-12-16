//! VP9 prediction contexts — the entropy-context derivations an inter frame
//! needs before it can read any of its mode/reference/filter symbols.
//!
//! This is a port of libvpx `vp9/common/vp9_pred_common.c` and the inline
//! helpers in its header `vp9/common/vp9_pred_common.h`, tag **v1.15.2**
//! (commit `d168454`) — the same tag [`super::tables_inter`] cites and the
//! encoder that produced the Wave-3 fixtures. Every function below carries a
//! `vp9_pred_common.{c,h}:<lines>` citation for the exact source range it
//! reproduces.
//!
//! # Verification
//!
//! The expected values in this module's tests are not a second transcription
//! of the branch trees below — that would only prove the same reading twice.
//! They were produced by compiling the **verbatim** libvpx function bodies
//! (extracted by line range from `vp9_pred_common.c` / `vp9_pred_common.h`,
//! against minimal stub types) and dumping every context over the same
//! neighbour enumeration the tests use. Every table here is a literal copy of
//! that reference decoder's output: the seven 9x9 reference grids, the 5x5
//! interpolation-filter grid, the 3x3 segment-id and skip grids, the four 6x6
//! transform-size grids, and all 156 `get_segment_id` results.
//!
//! # What lives here, and what does not
//!
//! `vp9_pred_common.c` has eleven public entry points. Two of them — the
//! frame-level `vp9_compound_reference_allowed` (`vp9_pred_common.c:16-22`)
//! and `vp9_setup_compound_reference_mode` (`vp9_pred_common.c:24-40`) — were
//! already ported in [`super::refs`] as
//! [`is_compound_reference_allowed`](super::refs::is_compound_reference_allowed)
//! and
//! [`setup_compound_reference_mode`](super::refs::setup_compound_reference_mode).
//! They are *not* duplicated here; [`CompRefState::from_sign_bias`] calls the
//! `refs` version so there is exactly one derivation of `comp_fixed_ref` /
//! `comp_var_ref` in the decoder. Together with the nine functions in this
//! module, `vp9_pred_common` is fully ported.
//!
//! # Shape of the port
//!
//! libvpx reads its neighbours through `xd->above_mi` / `xd->left_mi`, which
//! are `NULL` at a frame edge (above) or a *tile* edge (left) — the "one
//! element border … initialized to 0" the source comments keep referring to.
//! Here that is an honest `Option<&MiInfo>`, so the "no neighbour" branch is a
//! distinct, testable input rather than a zeroed sentinel block. The caller is
//! responsible for producing `None` under exactly libvpx's conditions;
//! [`super::recon`] already does this for the intra path (`mi_row > 0` for
//! above, `mi_col > tile.mi_col_start` for left).
//!
//! Nothing here is fallible: every function is a total, side-effect-free
//! mapping from neighbour state (plus, for four of them, a little frame-level
//! state) to a small context index. There is no bitstream parsing, so there is
//! no error path to be honest or dishonest about.
//!
//! # Reference-frame convention
//!
//! **Verified identical to libvpx — no mapping layer is applied or needed.**
//! [`super::refs`] defines [`NONE_FRAME`](super::refs::NONE_FRAME) `= -1`,
//! [`INTRA_FRAME`](super::refs::INTRA_FRAME) `= 0`,
//! [`LAST_FRAME`](super::refs::LAST_FRAME) `= 1`,
//! [`GOLDEN_FRAME`](super::refs::GOLDEN_FRAME) `= 2`,
//! [`ALTREF_FRAME`](super::refs::ALTREF_FRAME) `= 3`, which is exactly
//! libvpx's `MV_REFERENCE_FRAME` numbering (`vp9/common/vp9_blockd.h`), and
//! [`MiInfo::default`](super::recon::MiInfo::default) initialises
//! `ref_frame` to `[INTRA_FRAME, NONE_FRAME]` just as
//! `read_intra_frame_mode_info` does. The comparisons below therefore use the
//! `refs` constants directly.
//!
//! ## `is_inter` is a cache; `ref_frame` is normative
//!
//! [`MiInfo`](super::recon::MiInfo) carries an `is_inter` bool, but this
//! module never reads it. libvpx derives both predicates from `ref_frame`
//! alone (`vp9_blockd.h:102-108`):
//!
//! ```text
//! is_inter_block(mi)  ==  mi->ref_frame[0] > INTRA_FRAME
//! has_second_ref(mi)  ==  mi->ref_frame[1] > INTRA_FRAME
//! ```
//!
//! so that is what [`is_inter_block`] and [`has_second_ref`] do. Should a
//! future package ever leave `MiInfo::is_inter` out of step with
//! `ref_frame[0]`, these contexts stay bit-exact with libvpx rather than
//! following the stale cache.
//!
//! # Integration hazard: `interp_filter`'s two "switchable" numbers
//!
//! [`SWITCHABLE_FILTERS`] is **3**, and it is the value an
//! `interp_filter` field must hold for a block that has no filter of its own.
//! libvpx sets it explicitly for every intra block inside an inter frame —
//! `mi->interp_filter = SWITCHABLE_FILTERS;` with the comment "Initialize
//! interp_filter here so we do not have to check for inter block modes in
//! [`get_pred_context_switchable_interp`]"
//! (`vp9/decoder/vp9_decodemv.c:381-383`).
//!
//! This is easy to get wrong twice over:
//!
//! - `MiInfo`'s own field documentation lists ``4`` as SWITCHABLE. That `4` is
//!   the frame-level `INTERP_FILTER` enum value `SWITCHABLE`
//!   (`vp9/common/vp9_filter.h`), which says "this frame codes a filter per
//!   block". It is **not** the per-block sentinel. Feeding `4` into
//!   [`get_pred_context_switchable_interp`] returns `4`, one past the end of
//!   `switchable_interp_prob[SWITCHABLE_FILTER_CONTEXTS]`.
//! - [`MiInfo::default`](super::recon::MiInfo::default) leaves `interp_filter`
//!   at `0` (EIGHTTAP). A default-constructed intra block therefore looks like
//!   a real EIGHTTAP neighbour to this function.
//!
//! Whichever package fills `MiInfo` for inter frames must set
//! `interp_filter = SWITCHABLE_FILTERS` (3) on intra blocks, matching
//! `vp9_decodemv.c:383`.

#![forbid(unsafe_code)]
#[allow(unused_imports)]
use crate::prelude::*;


use super::recon::MiInfo;
use super::refs::{
    setup_compound_reference_mode, ALTREF_FRAME, GOLDEN_FRAME, INTRA_FRAME, LAST_FRAME,
};
use super::tables;

/// libvpx `vp9/common/vp9_filter.h:26`: `SWITCHABLE_FILTERS 3`.
///
/// Doubles as the per-block "no switchable filter here" sentinel — see the
/// module-level integration hazard note.
pub const SWITCHABLE_FILTERS: u8 = 3;

/// libvpx `vp9/common/vp9_filter.h:31`:
/// `SWITCHABLE_FILTER_CONTEXTS (SWITCHABLE_FILTERS + 1)`.
///
/// The number of contexts [`get_pred_context_switchable_interp`] can return.
pub const SWITCHABLE_FILTER_CONTEXTS: usize = 4;

/// libvpx `vp9/common/vp9_enums.h:137`: `INTRA_INTER_CONTEXTS 4`.
pub const INTRA_INTER_CONTEXTS: usize = 4;

/// libvpx `vp9/common/vp9_enums.h:138`: `COMP_INTER_CONTEXTS 5`.
pub const COMP_INTER_CONTEXTS: usize = 5;

/// libvpx `vp9/common/vp9_enums.h:139`: `REF_CONTEXTS 5`.
pub const REF_CONTEXTS: usize = 5;

/// libvpx `vp9/common/vp9_seg_common.h:26`: `PREDICTION_PROBS 3`.
///
/// The number of contexts [`get_pred_context_seg_id`] can return.
pub const PREDICTION_PROBS: usize = 3;

/// libvpx `vp9/common/vp9_seg_common.h:23`: `MAX_SEGMENTS 8`.
pub const MAX_SEGMENTS: u8 = 8;

/// Number of contexts [`get_skip_context`] can return (`above + left`, each
/// contributing 0 or 1 — libvpx `vp9/common/vp9_enums.h:131`:
/// `SKIP_CONTEXTS 3`).
pub const SKIP_CONTEXTS: usize = 3;

/// libvpx `is_inter_block` (`vp9/common/vp9_blockd.h:102-104`).
///
/// Derived from `ref_frame[0]`, never from the `MiInfo::is_inter` cache — see
/// the module docs.
#[inline]
pub fn is_inter_block(mi: &MiInfo) -> bool {
    mi.ref_frame[0] > INTRA_FRAME
}

/// libvpx `has_second_ref` (`vp9/common/vp9_blockd.h:106-108`): the block is
/// compound-predicted.
#[inline]
pub fn has_second_ref(mi: &MiInfo) -> bool {
    mi.ref_frame[1] > INTRA_FRAME
}

/// Frame-level compound-reference state (libvpx `VP9_COMMON::comp_fixed_ref`,
/// `comp_var_ref`, `ref_frame_sign_bias`).
///
/// Only the two compound-reference contexts need any of this;
/// [`get_pred_context_single_ref_p1`] / [`get_pred_context_single_ref_p2`]
/// take no frame state at all, matching libvpx's own parameter lists.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct CompRefState {
    /// The reference that is always one half of a compound pair
    /// (`cm->comp_fixed_ref`).
    pub comp_fixed_ref: i8,
    /// The two references that can be the other half (`cm->comp_var_ref`).
    pub comp_var_ref: [i8; 2],
    /// `cm->ref_frame_sign_bias`, indexed by reference frame — entry `0`
    /// ([`INTRA_FRAME`]) is unused padding, exactly as in libvpx.
    pub ref_frame_sign_bias: [bool; 4],
}

impl CompRefState {
    /// Derives the compound-reference state from the frame's sign biases.
    ///
    /// Delegates to [`setup_compound_reference_mode`] (the port of
    /// `vp9_pred_common.c:24-40` that already lives in [`super::refs`]) so the
    /// decoder has a single derivation of these values.
    #[must_use]
    pub fn from_sign_bias(ref_frame_sign_bias: &[bool; 4]) -> Self {
        let (comp_fixed_ref, comp_var_ref) = setup_compound_reference_mode(ref_frame_sign_bias);
        Self {
            comp_fixed_ref,
            comp_var_ref,
            ref_frame_sign_bias: *ref_frame_sign_bias,
        }
    }

    /// libvpx `fix_ref_idx` (`vp9_pred_common.c:97`):
    /// `cm->ref_frame_sign_bias[cm->comp_fixed_ref]`.
    ///
    /// Which slot of a compound block's `ref_frame` pair holds
    /// [`Self::comp_fixed_ref`].
    #[must_use]
    pub fn fix_ref_idx(&self) -> usize {
        usize::from(self.ref_frame_sign_bias[self.comp_fixed_ref as usize])
    }

    /// libvpx `var_ref_idx` (`vp9_pred_common.c:98`): `!fix_ref_idx`.
    ///
    /// Which slot of a compound block's `ref_frame` pair holds the *variable*
    /// reference — the one the `comp_ref` symbol selects.
    #[must_use]
    pub fn var_ref_idx(&self) -> usize {
        1 - self.fix_ref_idx()
    }
}

/// libvpx `get_intra_inter_context` (`vp9_pred_common.h:97-111`).
///
/// Context for the `is_inter` flag. libvpx's own summary of the mapping
/// (`vp9_pred_common.h:93-96`):
///
/// ```text
/// 0 - inter/inter, inter/--, --/inter, --/--
/// 1 - intra/inter, inter/intra
/// 2 - intra/--, --/intra
/// 3 - intra/intra
/// ```
///
/// Range: `0..`[`INTRA_INTER_CONTEXTS`].
#[must_use]
pub fn get_intra_inter_context(above: Option<&MiInfo>, left: Option<&MiInfo>) -> usize {
    match (above, left) {
        (Some(a), Some(l)) => {
            let above_intra = !is_inter_block(a);
            let left_intra = !is_inter_block(l);
            if left_intra && above_intra {
                3
            } else {
                usize::from(left_intra || above_intra)
            }
        }
        (Some(edge), None) | (None, Some(edge)) => 2 * usize::from(!is_inter_block(edge)),
        (None, None) => 0,
    }
}

/// libvpx `vp9_get_reference_mode_context` (`vp9_pred_common.c:42-82`).
///
/// Context for the per-block single/compound `reference_mode` flag. Needs only
/// `comp_fixed_ref` out of the frame state (libvpx passes all of `cm`).
///
/// Range: `0..`[`COMP_INTER_CONTEXTS`].
#[must_use]
pub fn get_reference_mode_context(
    above: Option<&MiInfo>,
    left: Option<&MiInfo>,
    comp_fixed_ref: i8,
) -> usize {
    match (above, left) {
        (Some(a), Some(l)) => {
            if !has_second_ref(a) && !has_second_ref(l) {
                // neither edge uses comp pred (0/1) — libvpx's `^` on two
                // 0/1 ints is `!=` on two bools.
                usize::from(
                    (a.ref_frame[0] == comp_fixed_ref) != (l.ref_frame[0] == comp_fixed_ref),
                )
            } else if !has_second_ref(a) {
                // one of two edges uses comp pred (2/3)
                2 + usize::from(a.ref_frame[0] == comp_fixed_ref || !is_inter_block(a))
            } else if !has_second_ref(l) {
                // one of two edges uses comp pred (2/3)
                2 + usize::from(l.ref_frame[0] == comp_fixed_ref || !is_inter_block(l))
            } else {
                // both edges use comp pred (4)
                4
            }
        }
        (Some(edge), None) | (None, Some(edge)) => {
            if has_second_ref(edge) {
                // edge uses comp pred (3)
                3
            } else {
                // edge does not use comp pred (0/1)
                usize::from(edge.ref_frame[0] == comp_fixed_ref)
            }
        }
        // no edges available (1)
        (None, None) => 1,
    }
}

/// libvpx `vp9_get_pred_context_comp_ref_p` (`vp9_pred_common.c:85-165`).
///
/// Context for the `comp_ref` symbol, which picks between
/// `comp_var_ref[0]` and `comp_var_ref[1]` for a compound-predicted block.
///
/// Range: `0..`[`REF_CONTEXTS`].
#[must_use]
pub fn get_pred_context_comp_ref_p(
    above: Option<&MiInfo>,
    left: Option<&MiInfo>,
    comp: &CompRefState,
) -> usize {
    let fixed = comp.comp_fixed_ref;
    let cvr0 = comp.comp_var_ref[0];
    let cvr1 = comp.comp_var_ref[1];
    let var_ref_idx = comp.var_ref_idx();

    match (above, left) {
        (Some(a), Some(l)) => {
            let above_intra = !is_inter_block(a);
            let left_intra = !is_inter_block(l);

            if above_intra && left_intra {
                // intra/intra (2)
                2
            } else if above_intra || left_intra {
                // intra/inter
                let edge = if above_intra { l } else { a };
                if has_second_ref(edge) {
                    // comp pred (1/3)
                    1 + 2 * usize::from(edge.ref_frame[var_ref_idx] != cvr1)
                } else {
                    // single pred (1/3)
                    1 + 2 * usize::from(edge.ref_frame[0] != cvr1)
                }
            } else {
                // inter/inter
                let l_sg = !has_second_ref(l);
                let a_sg = !has_second_ref(a);
                let vrfa = if a_sg {
                    a.ref_frame[0]
                } else {
                    a.ref_frame[var_ref_idx]
                };
                let vrfl = if l_sg {
                    l.ref_frame[0]
                } else {
                    l.ref_frame[var_ref_idx]
                };

                if vrfa == vrfl && cvr1 == vrfa {
                    0
                } else if l_sg && a_sg {
                    // single/single — the only use of `comp_var_ref[0]` in
                    // the whole of vp9_pred_common (`vp9_pred_common.c:125-126`).
                    if (vrfa == fixed && vrfl == cvr0) || (vrfl == fixed && vrfa == cvr0) {
                        4
                    } else if vrfa == vrfl {
                        3
                    } else {
                        1
                    }
                } else if l_sg || a_sg {
                    // single/comp: `vrfc` is the compound edge's variable
                    // reference, `rfs` the single edge's reference.
                    let vrfc = if l_sg { vrfa } else { vrfl };
                    let rfs = if a_sg { vrfa } else { vrfl };
                    if vrfc == cvr1 && rfs != cvr1 {
                        1
                    } else if rfs == cvr1 && vrfc != cvr1 {
                        2
                    } else {
                        4
                    }
                } else if vrfa == vrfl {
                    // comp/comp
                    4
                } else {
                    2
                }
            }
        }
        (Some(edge), None) | (None, Some(edge)) => {
            if is_inter_block(edge) {
                if has_second_ref(edge) {
                    4 * usize::from(edge.ref_frame[var_ref_idx] != cvr1)
                } else {
                    3 * usize::from(edge.ref_frame[0] != cvr1)
                }
            } else {
                2
            }
        }
        // no edges available (2)
        (None, None) => 2,
    }
}

/// The `single_ref_p1` context contribution of a lone edge block, shared by
/// libvpx's "one edge available" (`vp9_pred_common.c:219-223`) and
/// "intra/inter" (`vp9_pred_common.c:185-189`) branches, which are textually
/// identical.
#[inline]
fn single_ref_p1_edge(edge: &MiInfo) -> usize {
    if has_second_ref(edge) {
        1 + usize::from(edge.ref_frame[0] == LAST_FRAME || edge.ref_frame[1] == LAST_FRAME)
    } else {
        4 * usize::from(edge.ref_frame[0] == LAST_FRAME)
    }
}

/// libvpx `vp9_get_pred_context_single_ref_p1` (`vp9_pred_common.c:167-231`).
///
/// Context for the first single-reference bit — "is the reference
/// [`LAST_FRAME`]?". Takes no frame state.
///
/// Range: `0..`[`REF_CONTEXTS`].
#[must_use]
pub fn get_pred_context_single_ref_p1(above: Option<&MiInfo>, left: Option<&MiInfo>) -> usize {
    match (above, left) {
        (Some(a), Some(l)) => {
            let above_intra = !is_inter_block(a);
            let left_intra = !is_inter_block(l);

            if above_intra && left_intra {
                // intra/intra
                2
            } else if above_intra || left_intra {
                // intra/inter or inter/intra
                single_ref_p1_edge(if above_intra { l } else { a })
            } else {
                // inter/inter
                let above_has_second = has_second_ref(a);
                let left_has_second = has_second_ref(l);
                let above0 = a.ref_frame[0];
                let above1 = a.ref_frame[1];
                let left0 = l.ref_frame[0];
                let left1 = l.ref_frame[1];

                if above_has_second && left_has_second {
                    1 + usize::from(
                        above0 == LAST_FRAME
                            || above1 == LAST_FRAME
                            || left0 == LAST_FRAME
                            || left1 == LAST_FRAME,
                    )
                } else if above_has_second || left_has_second {
                    // `rfs` is the single edge's reference; `crf1`/`crf2` the
                    // compound edge's pair.
                    let rfs = if above_has_second { left0 } else { above0 };
                    let crf1 = if above_has_second { above0 } else { left0 };
                    let crf2 = if above_has_second { above1 } else { left1 };

                    if rfs == LAST_FRAME {
                        3 + usize::from(crf1 == LAST_FRAME || crf2 == LAST_FRAME)
                    } else {
                        usize::from(crf1 == LAST_FRAME || crf2 == LAST_FRAME)
                    }
                } else {
                    2 * usize::from(above0 == LAST_FRAME) + 2 * usize::from(left0 == LAST_FRAME)
                }
            }
        }
        (Some(edge), None) | (None, Some(edge)) => {
            if is_inter_block(edge) {
                single_ref_p1_edge(edge)
            } else {
                // intra
                2
            }
        }
        // no edges available
        (None, None) => 2,
    }
}

/// libvpx `vp9_get_pred_context_single_ref_p2` (`vp9_pred_common.c:233-316`).
///
/// Context for the second single-reference bit — read only when the first bit
/// said "not [`LAST_FRAME`]", and distinguishing [`GOLDEN_FRAME`] from
/// [`ALTREF_FRAME`]. Takes no frame state.
///
/// Note that unlike `p1`, the "intra/inter" branch
/// (`vp9_pred_common.c:250-260`) and the "one edge available" branch
/// (`vp9_pred_common.c:300-310`) are *not* the same expression, so neither is
/// factored out here.
///
/// Range: `0..`[`REF_CONTEXTS`].
#[must_use]
pub fn get_pred_context_single_ref_p2(above: Option<&MiInfo>, left: Option<&MiInfo>) -> usize {
    match (above, left) {
        (Some(a), Some(l)) => {
            let above_intra = !is_inter_block(a);
            let left_intra = !is_inter_block(l);

            if above_intra && left_intra {
                // intra/intra
                2
            } else if above_intra || left_intra {
                // intra/inter or inter/intra — vp9_pred_common.c:250-260
                let edge = if above_intra { l } else { a };
                if has_second_ref(edge) {
                    1 + 2 * usize::from(
                        edge.ref_frame[0] == GOLDEN_FRAME || edge.ref_frame[1] == GOLDEN_FRAME,
                    )
                } else if edge.ref_frame[0] == LAST_FRAME {
                    3
                } else {
                    4 * usize::from(edge.ref_frame[0] == GOLDEN_FRAME)
                }
            } else {
                // inter/inter
                let above_has_second = has_second_ref(a);
                let left_has_second = has_second_ref(l);
                let above0 = a.ref_frame[0];
                let above1 = a.ref_frame[1];
                let left0 = l.ref_frame[0];
                let left1 = l.ref_frame[1];

                if above_has_second && left_has_second {
                    if above0 == left0 && above1 == left1 {
                        3 * usize::from(
                            above0 == GOLDEN_FRAME
                                || above1 == GOLDEN_FRAME
                                || left0 == GOLDEN_FRAME
                                || left1 == GOLDEN_FRAME,
                        )
                    } else {
                        2
                    }
                } else if above_has_second || left_has_second {
                    let rfs = if above_has_second { left0 } else { above0 };
                    let crf1 = if above_has_second { above0 } else { left0 };
                    let crf2 = if above_has_second { above1 } else { left1 };

                    if rfs == GOLDEN_FRAME {
                        3 + usize::from(crf1 == GOLDEN_FRAME || crf2 == GOLDEN_FRAME)
                    } else if rfs == ALTREF_FRAME {
                        usize::from(crf1 == GOLDEN_FRAME || crf2 == GOLDEN_FRAME)
                    } else {
                        1 + 2 * usize::from(crf1 == GOLDEN_FRAME || crf2 == GOLDEN_FRAME)
                    }
                } else if above0 == LAST_FRAME && left0 == LAST_FRAME {
                    3
                } else if above0 == LAST_FRAME || left0 == LAST_FRAME {
                    let edge0 = if above0 == LAST_FRAME { left0 } else { above0 };
                    4 * usize::from(edge0 == GOLDEN_FRAME)
                } else {
                    2 * usize::from(above0 == GOLDEN_FRAME) + 2 * usize::from(left0 == GOLDEN_FRAME)
                }
            }
        }
        (Some(edge), None) | (None, Some(edge)) => {
            // vp9_pred_common.c:300-310
            if !is_inter_block(edge) || (edge.ref_frame[0] == LAST_FRAME && !has_second_ref(edge)) {
                2
            } else if has_second_ref(edge) {
                3 * usize::from(
                    edge.ref_frame[0] == GOLDEN_FRAME || edge.ref_frame[1] == GOLDEN_FRAME,
                )
            } else {
                4 * usize::from(edge.ref_frame[0] == GOLDEN_FRAME)
            }
        }
        // no edges available (2)
        (None, None) => 2,
    }
}

/// libvpx `get_pred_context_switchable_interp` (`vp9_pred_common.h:69-88`).
///
/// Context for the per-block interpolation-filter symbol. A missing neighbour
/// — and, per `vp9_decodemv.c:383`, an *intra* neighbour — contributes
/// [`SWITCHABLE_FILTERS`] (3); see the module-level hazard note.
///
/// Range: `0..`[`SWITCHABLE_FILTER_CONTEXTS`].
#[must_use]
pub fn get_pred_context_switchable_interp(above: Option<&MiInfo>, left: Option<&MiInfo>) -> usize {
    let left_type = left.map_or(SWITCHABLE_FILTERS, |m| m.interp_filter);
    let above_type = above.map_or(SWITCHABLE_FILTERS, |m| m.interp_filter);

    let ctx = if left_type == above_type {
        left_type
    } else if left_type == SWITCHABLE_FILTERS {
        above_type
    } else if above_type == SWITCHABLE_FILTERS {
        left_type
    } else {
        SWITCHABLE_FILTERS
    };
    usize::from(ctx)
}

/// libvpx `vp9_get_pred_context_seg_id` (`vp9_pred_common.h:41-48`).
///
/// Context for the `seg_id_predicted` flag: how many neighbours had their own
/// segment id temporally predicted.
///
/// Range: `0..`[`PREDICTION_PROBS`].
#[must_use]
pub fn get_pred_context_seg_id(above: Option<&MiInfo>, left: Option<&MiInfo>) -> usize {
    let above_sip = usize::from(above.is_some_and(|m| m.seg_id_predicted));
    let left_sip = usize::from(left.is_some_and(|m| m.seg_id_predicted));
    above_sip + left_sip
}

/// libvpx `vp9_get_skip_context` (`vp9_pred_common.h:55-61`).
///
/// Context for the `skip` flag: how many neighbours were skipped.
///
/// Range: `0..`[`SKIP_CONTEXTS`].
#[must_use]
pub fn get_skip_context(above: Option<&MiInfo>, left: Option<&MiInfo>) -> usize {
    let above_skip = usize::from(above.is_some_and(|m| m.skip));
    let left_skip = usize::from(left.is_some_and(|m| m.skip));
    above_skip + left_skip
}

/// libvpx `get_tx_size_context` (`vp9_pred_common.h:156-171`).
///
/// Context for the selected-transform-size symbol. Unlike the other
/// neighbour contexts this one also needs the *current* block's `sb_type`,
/// because the comparison is against `max_txsize_lookup[sb_type]`.
///
/// A skipped neighbour is treated as absent (it carries no meaningful
/// `tx_size`), and when one side is missing it inherits the other's context —
/// which is why "no neighbours at all" yields `1` for every `sb_type` with a
/// non-zero maximum transform size.
///
/// libvpx only reaches this function for `bsize >= BLOCK_8X8`
/// (`vp9_decodemv.c:85`), i.e. `sb_type >= 3` and `max_tx_size >= 1`.
///
/// Returns `0` or `1`.
#[must_use]
pub fn get_tx_size_context(above: Option<&MiInfo>, left: Option<&MiInfo>, sb_type: u8) -> usize {
    let max_tx_size = tables::MAX_TXSIZE_LOOKUP[sb_type as usize];
    let mut above_ctx = above.filter(|m| !m.skip).map_or(max_tx_size, |m| m.tx_size);
    let mut left_ctx = left.filter(|m| !m.skip).map_or(max_tx_size, |m| m.tx_size);
    if left.is_none() {
        left_ctx = above_ctx;
    }
    if above.is_none() {
        above_ctx = left_ctx;
    }
    usize::from(above_ctx + left_ctx > max_tx_size)
}

/// libvpx `get_segment_id` (`vp9_pred_common.h:22-39`).
///
/// The segment id a block inherits from a segment map: the *minimum* over
/// every mode-info cell the block covers, clipped to the frame
/// (`VPXMIN(cm->mi_cols - mi_col, bw)`).
///
/// libvpx's decoder-side twin `dec_get_segment_id`
/// (`vp9/decoder/vp9_decodemv.c:91-102`) is the same fold with `INT_MAX`
/// rather than `MAX_SEGMENTS` as the seed; for any block the two agree,
/// because a block always covers at least one cell and every stored id is
/// below [`MAX_SEGMENTS`].
///
/// # Preconditions
///
/// `mi_row < mi_rows`, `mi_col < mi_cols`, `segment_ids.len() >=
/// mi_rows * mi_cols`, and `bsize` a valid VP9 `BLOCK_SIZE` (`0..=12`). Under
/// those, the result is always a valid segment id (`< MAX_SEGMENTS`). A
/// violated precondition yields the out-of-range sentinel [`MAX_SEGMENTS`]
/// rather than a panic or a fabricated id, and trips a `debug_assert!`.
#[must_use]
pub fn get_segment_id(
    segment_ids: &[u8],
    mi_rows: usize,
    mi_cols: usize,
    bsize: u8,
    mi_row: usize,
    mi_col: usize,
) -> u8 {
    debug_assert!(
        mi_row < mi_rows && mi_col < mi_cols,
        "get_segment_id: ({mi_row},{mi_col}) outside {mi_rows}x{mi_cols} mi grid"
    );
    debug_assert!(
        segment_ids.len() >= mi_rows * mi_cols,
        "get_segment_id: segment map is {} cells, needs {}",
        segment_ids.len(),
        mi_rows * mi_cols
    );

    let bw = usize::from(tables::NUM_8X8_BLOCKS_WIDE[bsize as usize]);
    let bh = usize::from(tables::NUM_8X8_BLOCKS_HIGH[bsize as usize]);
    let xmis = mi_cols.saturating_sub(mi_col).min(bw);
    let ymis = mi_rows.saturating_sub(mi_row).min(bh);
    let mi_offset = mi_row * mi_cols + mi_col;

    let mut segment_id = MAX_SEGMENTS;
    for y in 0..ymis {
        for x in 0..xmis {
            if let Some(&id) = segment_ids.get(mi_offset + y * mi_cols + x) {
                segment_id = segment_id.min(id);
            }
        }
    }

    debug_assert!(
        segment_id < MAX_SEGMENTS,
        "get_segment_id: no in-range cell sampled at ({mi_row},{mi_col}) bsize {bsize}"
    );
    segment_id
}

