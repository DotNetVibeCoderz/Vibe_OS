//! Persistent cross-frame VP9 decoder state (VP9 bitstream spec §6.2, §7.2,
//! §8.4; libvpx `vp9/common/vp9_onyxc_int.h` `VP9_COMMON`,
//! `vp9/common/vp9_entropymode.c` `vp9_setup_past_independence`,
//! `vp9/decoder/vp9_decodeframe.c` `read_uncompressed_header` /
//! `vp9_decode_frame`).
//!
//! A VP9 key frame is self-contained: it resets every adaptive table to the
//! specification defaults and transmits everything else it needs. An inter
//! frame — and, for the entropy tables, an intra-only frame — is not: it may
//! name a probability context a *previous* frame adapted, inherit loop-filter
//! deltas and segmentation feature data it does not retransmit, and predict
//! from reference pixels and motion vectors decoded frames ago.
//! [`Vp9DecState`] is the home for all of that.
//!
//! # What persists, and why
//!
//! - **Four probability contexts** ([`Vp9DecState::frame_contexts`]) plus the
//!   working copy ([`Vp9DecState::fc`]). VP9 has `FRAME_CONTEXTS == 4`
//!   (`frame_context_idx` is `f(2)`, see
//!   [`crate::vp9::uncompressed::UncompressedHeader::frame_context_idx`]) —
//!   not to be confused with the eight *reference* slots. Each frame loads
//!   `frame_contexts[frame_context_idx]` into `fc` before decoding
//!   (`vp9_decodeframe.c:2996`) and, when `refresh_frame_context` is set,
//!   stores `fc` back into the same slot afterwards
//!   (`vp9_decodeframe.c:3068`).
//! - **Initialisation flags** ([`Vp9DecState::contexts_initialized`]) —
//!   libvpx's `fc->initialized`, checked immediately after the load
//!   (`vp9_decodeframe.c:2997-2999`: *"Uninitialized entropy context."*). A
//!   stream whose first frame names a context no reset ever wrote is corrupt,
//!   and must fail rather than decode against zeroed probabilities.
//! - **The decoded-picture buffer** ([`Vp9DecState::dpb`], eight slots) and
//!   [`Vp9DecState::prev_frame`], the last frame in *decode* order, which is
//!   where temporal motion-vector candidates come from.
//! - **Previous-frame geometry and flags** (`last_width`, `last_height`,
//!   `last_show_frame`, `last_intra_only`, `last_frame_type`) — the inputs to
//!   [`Vp9DecState::use_prev_frame_mvs`].
//! - **Loop-filter deltas** (`lf_ref_deltas`, `lf_mode_deltas`) and
//!   **segmentation feature data** (`seg_*`): both are transmitted only when
//!   their update flag is set and otherwise keep the value the last frame
//!   that wrote them left behind (libvpx `setup_loopfilter` /
//!   `setup_segmentation`), and both are reset by
//!   [`Vp9DecState::setup_past_independence`].
//!
//! # Frame order of operations
//!
//! [`Vp9DecState::begin_frame`] performs, in libvpx's order:
//!
//! 1. `vp9_setup_past_independence` when
//!    [`Vp9DecState::needs_past_independence`] — i.e. `frame_is_intra_only ||
//!    error_resilient_mode` (`vp9_decodeframe.c:2822`). Note this entry
//!    condition is *not* the same as the `KEY || error_resilient ||
//!    reset_frame_context == 3` test inside it, which only selects how much of
//!    `frame_contexts[]` is overwritten.
//! 2. the loop-filter delta and segmentation merges — correct in that
//!    position because `setup_loopfilter`/`setup_segmentation` are read
//!    *after* the reset in the bitstream (`vp9_decodeframe.c:2825-2827`), so
//!    a frame's own updates always win over the reset.
//! 3. the frame-context load. This is what makes `reset_frame_context` 0 or 1
//!    observable: the defaults written into `fc` by step 1 are immediately
//!    replaced by `frame_contexts[0]`, which is whatever a previous frame
//!    adapted.
//!
//! [`Vp9DecState::finish_frame`] closes the frame: reference-slot refresh,
//! the conditional context save, and the `last_*` advance.

#![forbid(unsafe_code)]
#[allow(unused_imports)]
use crate::prelude::*;


use super::adapt::{adapt_coef_probs, adapt_mode_probs, adapt_mv_probs};
use super::counts::FrameCounts;
use super::hdr::{FrameProbs, TxMode, SWITCHABLE};
use super::refs::{refresh_dpb, Vp9RefSlot, REF_FRAMES};
use crate::error::{CodecError, CodecResult};
use crate::vp9::uncompressed::{ColorSpace, UncompressedHeader, Vp9FrameType};

/// Number of probability contexts a stream may cycle between (libvpx
/// `FRAME_CONTEXTS`, `FRAME_CONTEXTS_LOG2 == 2`).
pub const FRAME_CONTEXTS: usize = 4;

/// `set_default_lf_deltas` reference deltas, indexed INTRA / LAST / GOLDEN /
/// ALTREF (libvpx `vp9_entropymode.c`).
pub const DEFAULT_LF_REF_DELTAS: [i8; 4] = [1, 0, -1, -1];

/// `set_default_lf_deltas` mode deltas (libvpx `vp9_entropymode.c`).
pub const DEFAULT_LF_MODE_DELTAS: [i8; 2] = [0, 0];

/// All VP9 decoder state that outlives a single frame.
pub struct Vp9DecState {
    /// The four saved probability contexts (libvpx `cm->frame_contexts`).
    pub frame_contexts: [FrameProbs; FRAME_CONTEXTS],
    /// Whether each context has ever been written (libvpx `fc->initialized`).
    pub contexts_initialized: [bool; FRAME_CONTEXTS],
    /// Working probability context for the frame being decoded (libvpx
    /// `cm->fc`).
    pub fc: FrameProbs,
    /// Symbol counts for backward adaptation (libvpx `cm->counts`).
    pub counts: FrameCounts,
    /// Transform mode of the frame currently being decoded (libvpx
    /// `cm->tx_mode`), as its compressed header decided it.
    ///
    /// It lives here rather than staying local to the reconstruction driver
    /// because backward adaptation needs it *after* the tiles are decoded:
    /// `vp9_adapt_mode_probs` moves the transform-size probabilities only
    /// under `TX_MODE_SELECT`. The decode entry points assign it before they
    /// return; [`Vp9DecState::adapt_probabilities`] is the only reader.
    pub tx_mode: TxMode,
    /// The eight reference slots (libvpx `cm->ref_frame_map`).
    pub dpb: [Option<Vp9RefSlot>; REF_FRAMES],
    /// The most recently decoded frame, in decode order (libvpx
    /// `cm->prev_frame`) — the source of temporal MV candidates. Unchanged by
    /// a `show_existing_frame` packet.
    pub prev_frame: Option<Vp9RefSlot>,
    /// Frame type of the previous frame (libvpx `cm->last_frame_type`).
    pub last_frame_type: Vp9FrameType,
    /// Width of the previous frame (libvpx `cm->last_width`).
    pub last_width: u32,
    /// Height of the previous frame (libvpx `cm->last_height`).
    pub last_height: u32,
    /// `show_frame` of the previous frame (libvpx `cm->last_show_frame`).
    pub last_show_frame: bool,
    /// `intra_only` of the previous frame (libvpx `cm->last_intra_only`).
    pub last_intra_only: bool,
    /// Sequence-level bit depth (libvpx `cm->bit_depth`).
    ///
    /// VP9 codes `color_config` on a key frame, and on an intra-only frame of
    /// profile > 0; a profile-0 intra-only frame asserts the normative 8-bit
    /// 4:2:0 default, and an **inter frame codes none of it at all**
    /// (`read_uncompressed_header`, `vp9_decodeframe.c:2700-2760`). libvpx
    /// simply leaves `cm->bit_depth` / `cm->subsampling_*` / `cm->color_space`
    /// holding what the last frame that coded them left; this decoder records
    /// them here and [`Vp9DecState::begin_frame`] writes them back into an
    /// inter frame's header.
    ///
    /// Without that, an inter frame would reconstruct against
    /// `subsampling_x == subsampling_y == false` and allocate full-resolution
    /// chroma planes — not a subtle error, but one that only shows up on
    /// inter frames.
    pub bit_depth: u8,
    /// Sequence-level colour space (libvpx `cm->color_space`) — see
    /// [`Vp9DecState::bit_depth`].
    pub color_space: ColorSpace,
    /// Sequence-level horizontal chroma subsampling (libvpx
    /// `cm->subsampling_x`) — see [`Vp9DecState::bit_depth`].
    pub subsampling_x: bool,
    /// Sequence-level vertical chroma subsampling (libvpx
    /// `cm->subsampling_y`) — see [`Vp9DecState::bit_depth`].
    pub subsampling_y: bool,
    /// Previous frame's per-MI segment ids (libvpx `cm->last_frame_seg_map`),
    /// read by temporally-predicted segment ids. Sized by
    /// [`Vp9DecState::ensure_seg_map_size`]; the decode pass that writes it
    /// arrives with inter mode info.
    pub last_frame_seg_map: Vec<u8>,
    /// The frame size `last_frame_seg_map` belongs to: libvpx zeroes the map
    /// whenever the size changes (`resize_context_buffers` ->
    /// `vp9_init_context_buffers`).
    pub seg_map_dims: (u32, u32),
    /// Persistent per-reference loop-filter deltas (libvpx `lf->ref_deltas`).
    pub lf_ref_deltas: [i8; 4],
    /// Persistent per-mode loop-filter deltas (libvpx `lf->mode_deltas`).
    pub lf_mode_deltas: [i8; 2],
    /// Persistent segmentation `abs_delta` (libvpx `seg->abs_delta`).
    pub seg_abs_delta: bool,
    /// Persistent per-segment feature enable flags (libvpx
    /// `seg->feature_mask`).
    pub seg_feature_enabled: [[bool; 4]; 8],
    /// Persistent per-segment feature data (libvpx `seg->feature_data`).
    pub seg_feature_data: [[i16; 4]; 8],
}

impl Vp9DecState {
    /// Fresh decoder state: default probabilities in the working context, no
    /// saved context marked initialised (so a stream that opens with a frame
    /// naming an unwritten context fails honestly), empty reference slots.
    #[must_use]
    pub fn new() -> Self {
        let defaults = FrameProbs::defaults();
        Self {
            frame_contexts: [
                defaults.clone(),
                defaults.clone(),
                defaults.clone(),
                defaults.clone(),
            ],
            contexts_initialized: [false; FRAME_CONTEXTS],
            fc: defaults,
            counts: FrameCounts::new(),
            tx_mode: TxMode::Only4x4,
            dpb: Default::default(),
            prev_frame: None,
            last_frame_type: Vp9FrameType::Key,
            last_width: 0,
            last_height: 0,
            last_show_frame: false,
            last_intra_only: false,
            // The normative profile-0 default. Every real stream opens with a
            // key frame, which codes `color_config` and overwrites all four
            // before any frame inherits them; seeding them with the default
            // rather than a sentinel keeps a malformed stream's first error
            // about its missing references, which is the real problem.
            bit_depth: 8,
            color_space: ColorSpace::Unknown,
            subsampling_x: true,
            subsampling_y: true,
            last_frame_seg_map: Vec::new(),
            seg_map_dims: (0, 0),
            lf_ref_deltas: DEFAULT_LF_REF_DELTAS,
            lf_mode_deltas: DEFAULT_LF_MODE_DELTAS,
            seg_abs_delta: false,
            seg_feature_enabled: [[false; 4]; 8],
            seg_feature_data: [[0; 4]; 8],
        }
    }

    /// Display dimensions currently held by each reference slot, in the shape
    /// [`UncompressedHeader::parse_with_ref_sizes`] consumes (libvpx reads
    /// `y_crop_width` / `y_crop_height` off `cm->frame_refs[i].buf`).
    #[must_use]
    pub fn ref_sizes(&self) -> [Option<(u32, u32)>; REF_FRAMES] {
        let mut sizes = [None; REF_FRAMES];
        for (out, slot) in sizes.iter_mut().zip(self.dpb.iter()) {
            *out = slot.as_ref().map(Vp9RefSlot::dimensions);
        }
        sizes
    }

    /// Whether this frame must reset its inherited state — libvpx
    /// `vp9_decodeframe.c:2822`:
    ///
    /// ```c
    /// if (frame_is_intra_only(cm) || cm->error_resilient_mode)
    ///   vp9_setup_past_independence(cm);
    /// ```
    ///
    /// `frame_is_intra_only` is "key frame **or** intra-only frame", i.e.
    /// [`UncompressedHeader::is_intra_only`].
    #[must_use]
    pub fn needs_past_independence(hdr: &UncompressedHeader) -> bool {
        hdr.is_intra_only() || hdr.error_resilient
    }

    /// `vp9_setup_past_independence` (libvpx `vp9_entropymode.c`), verbatim in
    /// effect:
    ///
    /// * clear every segmentation feature and return to delta (not absolute)
    ///   feature data;
    /// * zero the previous-frame segment map;
    /// * restore the default loop-filter deltas;
    /// * reset the working probability context to the specification defaults;
    /// * overwrite **all four** saved contexts when `frame_type == KEY ||
    ///   error_resilient || reset_frame_context == 3`, **only**
    ///   `frame_contexts[frame_context_idx]` when `reset_frame_context == 2`,
    ///   and none of them for `0` or `1`;
    /// * zero the reference sign biases and force `frame_context_idx` to 0.
    ///
    /// The last two land in `hdr`, which is why this takes it mutably: libvpx
    /// keeps both in `VP9_COMMON` alongside everything else, and the reset
    /// happens *after* the bits were read, so an error-resilient inter frame
    /// really does lose the sign biases it just transmitted.
    ///
    /// Callers gate on [`Vp9DecState::needs_past_independence`]; the
    /// `reset_frame_context` branch inside is a different, narrower test.
    pub fn setup_past_independence(&mut self, hdr: &mut UncompressedHeader) {
        self.seg_abs_delta = false;
        self.seg_feature_enabled = [[false; 4]; 8];
        self.seg_feature_data = [[0; 4]; 8];
        self.last_frame_seg_map.fill(0);

        self.lf_ref_deltas = DEFAULT_LF_REF_DELTAS;
        self.lf_mode_deltas = DEFAULT_LF_MODE_DELTAS;

        self.fc = FrameProbs::defaults();

        if hdr.frame_type == Vp9FrameType::Key
            || hdr.error_resilient
            || hdr.reset_frame_context == 3
        {
            for (ctx, initialized) in self
                .frame_contexts
                .iter_mut()
                .zip(self.contexts_initialized.iter_mut())
            {
                *ctx = self.fc.clone();
                *initialized = true;
            }
        } else if hdr.reset_frame_context == 2 {
            // Read before `frame_context_idx` is forced to 0 below, matching
            // libvpx's statement order.
            let idx = usize::from(hdr.frame_context_idx).min(FRAME_CONTEXTS - 1);
            self.frame_contexts[idx] = self.fc.clone();
            self.contexts_initialized[idx] = true;
        }

        hdr.ref_frame_sign_bias = [false; 4];
        hdr.frame_context_idx = 0;
    }

    /// Loads `frame_contexts[idx]` into the working context (libvpx
    /// `vp9_decodeframe.c:2996`: `*cm->fc = cm->frame_contexts[...]`).
    ///
    /// # Errors
    ///
    /// [`CodecError::InvalidBitstream`] when `idx` is out of range, or when
    /// the named context was never written — libvpx's *"Uninitialized entropy
    /// context"* error (`vp9_decodeframe.c:2997-2999`). Decoding against an
    /// unwritten context would silently produce garbage, so this fails
    /// instead.
    pub fn load_frame_context(&mut self, idx: u8) -> CodecResult<()> {
        let i = usize::from(idx);
        if i >= FRAME_CONTEXTS {
            return Err(CodecError::InvalidBitstream(format!(
                "VP9: frame_context_idx {i} out of range (FRAME_CONTEXTS = {FRAME_CONTEXTS})"
            )));
        }
        if !self.contexts_initialized[i] {
            return Err(CodecError::InvalidBitstream(format!(
                "VP9: uninitialized entropy context {i} — no preceding frame \
                 reset or refreshed it"
            )));
        }
        self.fc = self.frame_contexts[i].clone();
        Ok(())
    }

    /// Saves the working context into `frame_contexts[idx]` (libvpx
    /// `vp9_decodeframe.c:3068`, run when `refresh_frame_context` is set).
    ///
    /// # Errors
    ///
    /// [`CodecError::InvalidBitstream`] when `idx` is out of range.
    pub fn save_frame_context(&mut self, idx: u8) -> CodecResult<()> {
        let i = usize::from(idx);
        if i >= FRAME_CONTEXTS {
            return Err(CodecError::InvalidBitstream(format!(
                "VP9: frame_context_idx {i} out of range (FRAME_CONTEXTS = {FRAME_CONTEXTS})"
            )));
        }
        self.frame_contexts[i] = self.fc.clone();
        self.contexts_initialized[i] = true;
        Ok(())
    }

    /// Whether the frame may use the previous frame's motion vectors as
    /// temporal candidates — libvpx `vp9_decodeframe.c:2989-2992`:
    ///
    /// ```c
    /// cm->use_prev_frame_mvs =
    ///     !cm->error_resilient_mode && cm->width == cm->last_width &&
    ///     cm->height == cm->last_height && !cm->last_intra_only &&
    ///     cm->last_show_frame && (cm->last_frame_type != KEY_FRAME);
    /// ```
    ///
    /// The `last_frame_type != KEY_FRAME` term is load-bearing and is *not*
    /// implied by `!last_intra_only`: libvpx only assigns `cm->intra_only` on
    /// the non-key branch of `read_uncompressed_header`
    /// (`vp9_decodeframe.c:2706`), so after a key frame `last_intra_only`
    /// holds a stale value. This decoder records `last_intra_only = false` for
    /// key frames, which is cleaner but makes the explicit frame-type test the
    /// only thing excluding them.
    ///
    /// The final `prev_frame.is_some()` term has no libvpx counterpart
    /// because libvpx dereferences `cm->prev_frame` unconditionally once the
    /// flag is set; here it keeps the candidate scan total.
    #[must_use]
    pub fn use_prev_frame_mvs(&self, hdr: &UncompressedHeader) -> bool {
        !hdr.error_resilient
            && hdr.width == self.last_width
            && hdr.height == self.last_height
            && !self.last_intra_only
            && self.last_show_frame
            && self.last_frame_type != Vp9FrameType::Key
            && self.prev_frame.is_some()
    }

    /// Whether this frame accumulates symbol counters and runs backward
    /// probability adaptation.
    ///
    /// libvpx expresses the same condition three times and they must not
    /// drift, so this is the single source for all three:
    ///
    /// * the counter zeroing, `if (!cm->frame_parallel_decoding_mode)
    ///   vp9_zero(cm->counts);` on the `!error_resilient_mode` branch of
    ///   `read_uncompressed_header` (`vp9_decodeframe.c:2783-2787`);
    /// * the counter pointer, `xd->counts = cm->frame_parallel_decoding_mode
    ///   ? 0 : &counts` (`vp9_decodeframe.c:1979-1980`), which every
    ///   `if (counts)` guard in `vp9_detokenize.c` / `vp9_decodemv.c` keys
    ///   off;
    /// * the adaptation itself, `if (!cm->error_resilient_mode &&
    ///   !cm->frame_parallel_decoding_mode)` (`vp9_decodeframe.c:3050`).
    ///
    /// The first and third mention `error_resilient_mode` and the second does
    /// not, but they agree: an error-resilient frame codes no
    /// `frame_parallel_decoding_mode` bit and libvpx forces the flag to 1 for
    /// it (`vp9_decodeframe.c:2789-2790`), which
    /// [`UncompressedHeader::parse_with_ref_sizes`] mirrors. Both terms are
    /// kept here so the predicate stays correct even for a header built by
    /// hand in a test.
    #[must_use]
    pub fn counts_enabled(hdr: &UncompressedHeader) -> bool {
        !hdr.error_resilient && !hdr.frame_parallel_decoding
    }

    /// Applies everything that happens between parsing a frame header and
    /// decoding its tiles: the past-independence reset, the loop-filter and
    /// segmentation merges, the probability-context load and the counter
    /// reset.
    ///
    /// `hdr` is updated in place so the rest of the decode reads merged,
    /// post-reset values: inherited loop-filter deltas and segmentation
    /// feature data, `frame_context_idx == 0` and zeroed sign biases after a
    /// reset.
    ///
    /// # Errors
    ///
    /// Propagates [`Vp9DecState::load_frame_context`].
    pub fn begin_frame(&mut self, hdr: &mut UncompressedHeader) -> CodecResult<()> {
        self.apply_color_config(hdr);
        if Self::needs_past_independence(hdr) {
            self.setup_past_independence(hdr);
        }
        self.apply_loop_filter_deltas(hdr);
        self.apply_segmentation_data(hdr);
        self.load_frame_context(hdr.frame_context_idx)?;
        if Self::counts_enabled(hdr) {
            self.counts.reset();
        }
        Ok(())
    }

    /// Records or replays the sequence-level colour configuration
    /// (`read_bitdepth_colorspace_sampling` and the profile-0 intra-only
    /// default, `vp9_decodeframe.c:2699-2760`).
    ///
    /// A key or intra-only frame *codes* (or, for profile-0 intra-only,
    /// asserts) the configuration, so it is the writer and the state records
    /// what its header holds. An inter frame codes none of it, so the state
    /// is the writer and the header is filled in — see
    /// [`Vp9DecState::bit_depth`] for why leaving it unfilled is not an
    /// option.
    pub fn apply_color_config(&mut self, hdr: &mut UncompressedHeader) {
        if hdr.is_intra_only() {
            self.bit_depth = hdr.bit_depth;
            self.color_space = hdr.color_space;
            self.subsampling_x = hdr.subsampling_x;
            self.subsampling_y = hdr.subsampling_y;
        } else {
            hdr.bit_depth = self.bit_depth;
            hdr.color_space = self.color_space;
            hdr.subsampling_x = self.subsampling_x;
            hdr.subsampling_y = self.subsampling_y;
        }
    }

    /// Merges this frame's loop-filter delta updates into the persistent
    /// deltas, then writes the merged values back into `hdr`.
    ///
    /// libvpx `setup_loopfilter` only assigns the individually-flagged
    /// entries, and only when `mode_ref_delta_enabled && mode_ref_delta_update`
    /// — every other entry keeps the value the last frame that wrote it left
    /// behind, which is why the parser records *which* entries the frame
    /// actually transmitted rather than seeding defaults.
    pub fn apply_loop_filter_deltas(&mut self, hdr: &mut UncompressedHeader) {
        let lf = &mut hdr.loop_filter;
        if lf.delta_enabled && lf.delta_update {
            for (i, updated) in lf.ref_delta_updated.iter().enumerate() {
                if *updated {
                    self.lf_ref_deltas[i] = lf.ref_deltas[i];
                }
            }
            for (i, updated) in lf.mode_delta_updated.iter().enumerate() {
                if *updated {
                    self.lf_mode_deltas[i] = lf.mode_deltas[i];
                }
            }
        }
        lf.ref_deltas = self.lf_ref_deltas;
        lf.mode_deltas = self.lf_mode_deltas;
    }

    /// Merges this frame's segmentation feature data into the persistent set,
    /// then writes it back into `hdr`.
    ///
    /// libvpx `setup_segmentation` clears and re-reads the whole feature set
    /// when `update_data` is signalled, and leaves it entirely alone
    /// otherwise (including when segmentation is disabled, where it returns
    /// before reaching the update flag) — so an inter frame that enables
    /// segmentation without retransmitting the data decodes against the
    /// features an earlier frame installed.
    pub fn apply_segmentation_data(&mut self, hdr: &mut UncompressedHeader) {
        let seg = &mut hdr.seg;
        if seg.enabled && seg.update_data {
            self.seg_abs_delta = seg.abs_delta;
            self.seg_feature_enabled = seg.feature_enabled;
            self.seg_feature_data = seg.feature_data;
        }
        seg.abs_delta = self.seg_abs_delta;
        seg.feature_enabled = self.seg_feature_enabled;
        seg.feature_data = self.seg_feature_data;
    }

    /// Backward probability adaptation (libvpx `vp9_decodeframe.c:3049-3057`).
    ///
    /// A no-op unless [`Vp9DecState::counts_enabled`]; otherwise it folds the
    /// counters this frame accumulated into the working context, merging from
    /// `frame_contexts[frame_context_idx]` — the context as it was *loaded*,
    /// before the compressed header's `diff_update_prob` passes touched the
    /// working copy and before the conditional save writes it back.
    ///
    /// Two orderings inside [`Vp9DecState::finish_frame`] are load-bearing
    /// and this method depends on both: it must run **before** the save (or
    /// `pre_fc` would be this frame's own output) and **before**
    /// `last_frame_type` advances (or the "adapt quickly after a key frame"
    /// update factor would read this frame's type instead of its
    /// predecessor's).
    ///
    /// Coefficient probabilities adapt for every adapting frame; the mode and
    /// motion-vector groups adapt only for an inter frame, exactly as libvpx
    /// gates them (`vp9_decodeframe.c:3050-3056`):
    ///
    /// ```c
    /// if (!cm->error_resilient_mode && !cm->frame_parallel_decoding_mode) {
    ///   vp9_adapt_coef_probs(cm);
    ///   if (!frame_is_intra_only(cm)) {
    ///     vp9_adapt_mode_probs(cm);
    ///     vp9_adapt_mv_probs(cm, cm->allow_high_precision_mv);
    ///   }
    /// }
    /// ```
    ///
    /// The `frame_is_intra_only` gate is not cosmetic: a key frame *does*
    /// populate the `partition`, `y_mode` and `skip` counters, so dropping
    /// the gate would move probabilities libvpx leaves untouched and
    /// desynchronise every following frame that loads the context.
    ///
    /// [`Vp9DecState::tx_mode`] must describe the frame being closed —
    /// `vp9_adapt_mode_probs`'s transform-size block is gated on it.
    pub fn adapt_probabilities(&mut self, hdr: &UncompressedHeader) {
        if !Self::counts_enabled(hdr) {
            return;
        }
        let idx = usize::from(hdr.frame_context_idx).min(FRAME_CONTEXTS - 1);
        let pre = self.frame_contexts[idx].clone();
        adapt_coef_probs(
            &mut self.fc,
            &pre,
            &self.counts,
            hdr.is_intra_only(),
            self.last_frame_type,
        );
        if !hdr.is_intra_only() {
            adapt_mode_probs(
                &mut self.fc,
                &pre,
                &self.counts,
                hdr.interp_filter == SWITCHABLE,
                self.tx_mode,
            );
            adapt_mv_probs(
                &mut self.fc.mv,
                &pre.mv,
                &self.counts.mv,
                hdr.allow_high_precision_mv,
            );
        }
    }

    /// Closes a decoded frame: runs backward adaptation, saves the
    /// probability context if the header asked for it, refreshes the
    /// reference slots it flags, and advances the `last_*` / `prev_frame`
    /// state — in libvpx's order (`vp9_decode_frame`'s tail, then
    /// `swap_frame_buffers`).
    ///
    /// # `show_existing_frame` may not call this
    ///
    /// A `show_existing_frame` packet decodes no frame, and the
    /// specification gates *every* end-of-frame update on
    /// `show_existing_frame == 0` — the reference refresh, the frame-context
    /// save, and (spec §8.10 step 2) the previous-motion-vector /
    /// `PrevRefFrames` save that [`Vp9DecState::prev_frame`] stands for. That
    /// last gate is **separate from `refresh_frame_flags`**: a normal frame
    /// with `refresh_frame_flags == 0` still becomes the next frame's
    /// temporal-MV source, while a `show_existing_frame` packet never does,
    /// whatever its (uncoded, zero) refresh mask says. libvpx implements it
    /// by returning before `swap_frame_buffers`' `cm->prev_frame` /
    /// `cm->last_show_frame` assignments (`vp9_decoder.c:483-486`).
    ///
    /// Rather than leave that invariant to each caller's early return, this
    /// function refuses the header outright: a caller that forgets gets a
    /// loud error instead of a silently corrupted temporal-MV predictor two
    /// frames later.
    ///
    /// # Errors
    ///
    /// [`CodecError::InvalidParameter`] when `hdr.show_existing_frame` is
    /// set; propagates [`Vp9DecState::save_frame_context`] otherwise.
    pub fn finish_frame(&mut self, hdr: &UncompressedHeader, frame: Vp9RefSlot) -> CodecResult<()> {
        if hdr.show_existing_frame {
            return Err(CodecError::InvalidParameter(
                "VP9: finish_frame called for a show_existing_frame packet — \
                 it decodes no frame, so the reference refresh, the frame \
                 context save and the previous-MV save (spec 8.10 step 2, \
                 gated on show_existing_frame == 0) must all be skipped"
                    .into(),
            ));
        }
        self.adapt_probabilities(hdr);
        if hdr.refresh_frame_context {
            self.save_frame_context(hdr.frame_context_idx)?;
        }
        refresh_dpb(&mut self.dpb, hdr.refresh_frame_flags, &frame);
        self.last_frame_type = hdr.frame_type;
        self.last_intra_only = hdr.intra_only;
        self.last_show_frame = hdr.show_frame;
        self.last_width = hdr.width;
        self.last_height = hdr.height;
        self.prev_frame = Some(frame);
        Ok(())
    }

    /// Ensures the previous-frame segment map holds exactly `mi_count`
    /// entries, discarding it (zero-filled) on a genuine size change.
    ///
    /// A no-op when the size already matches, which is the point: the map
    /// persists across frames so temporally-predicted segment ids have
    /// something to predict from.
    /// Zeroes the previous-frame segment map when the frame size changed
    /// (and sizes it for the frame).
    pub fn prepare_seg_map(&mut self, width: u32, height: u32) {
        let mi = (((width as usize) + 7) >> 3) * (((height as usize) + 7) >> 3);
        if self.seg_map_dims != (width, height) || self.last_frame_seg_map.len() != mi {
            self.last_frame_seg_map = vec![0u8; mi];
            self.seg_map_dims = (width, height);
        }
    }

    pub fn ensure_seg_map_size(&mut self, mi_count: usize) {
        if self.last_frame_seg_map.len() != mi_count {
            self.last_frame_seg_map = vec![0u8; mi_count];
        }
    }
}


impl Default for Vp9DecState {
    fn default() -> Self {
        Self::new()
    }
}

impl core::fmt::Debug for Vp9DecState {
    /// Summarises rather than dumping ~9 KB of probability tables and every
    /// reference plane.
    fn fmt(&self, f: &mut core::fmt::Formatter<'_>) -> core::fmt::Result {
        let filled = self.dpb.iter().filter(|s| s.is_some()).count();
        f.debug_struct("Vp9DecState")
            .field("contexts_initialized", &self.contexts_initialized)
            .field("dpb_slots_filled", &filled)
            .field("prev_frame", &self.prev_frame)
            .field("last_frame_type", &self.last_frame_type)
            .field("last_width", &self.last_width)
            .field("last_height", &self.last_height)
            .field("last_show_frame", &self.last_show_frame)
            .field("last_intra_only", &self.last_intra_only)
            .field("bit_depth", &self.bit_depth)
            .field("subsampling", &(self.subsampling_x, self.subsampling_y))
            .field("tx_mode", &self.tx_mode)
            .field("lf_ref_deltas", &self.lf_ref_deltas)
            .field("lf_mode_deltas", &self.lf_mode_deltas)
            .field("seg_abs_delta", &self.seg_abs_delta)
            .finish_non_exhaustive()
    }
}

