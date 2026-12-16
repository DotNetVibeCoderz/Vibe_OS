//! VP9 decoding (profile 0: 8-bit 4:2:0) without `std`.
//!
//! `vp9/dec`, `uncompressed`, `superframe` and `mv` are oximedia-codec 0.2.1
//! (Apache-2.0), a port of libvpx's decoder, copied by
//! `scripts/vendor-vp9.py`; this file, `error.rs`, `bits.rs` and `vp9/mod.rs`
//! are Buitenzorg's. See NOTICE.md.

#![no_std]
#![allow(clippy::all, unused_imports)]

extern crate alloc;

pub(crate) mod prelude {
    pub use alloc::borrow::ToOwned;
    pub use alloc::boxed::Box;
    pub use alloc::string::{String, ToString};
    pub use alloc::vec::Vec;
    pub use alloc::{format, vec};
}

mod bits;
pub mod error;
pub mod vp9;

use prelude::*;
pub use error::{CodecError, CodecResult};
use vp9::dec::{self, Vp9DecState, Vp9RefSlot};
use vp9::superframe::Superframe;
use vp9::uncompressed::UncompressedHeader;

/// One shown frame: the three planes of a 4:2:0 picture, each tightly packed
/// (`width * height`, then two of `ceil(width/2) * ceil(height/2)`).
pub struct Picture {
    pub width: usize,
    pub height: usize,
    pub y: Vec<u8>,
    pub u: Vec<u8>,
    pub v: Vec<u8>,
}

/// A VP9 stream decoder: packets in, shown pictures out.
pub struct Decoder {
    state: Vp9DecState,
    out: Vec<Picture>,
}

impl Default for Decoder {
    fn default() -> Self {
        Self::new()
    }
}

impl Decoder {
    pub fn new() -> Self {
        Self { state: Vp9DecState::new(), out: Vec::new() }
    }

    /// Decodes one packet (a frame, or a superframe of several -- an ALTREF
    /// is usually hidden inside one). Shown frames queue for [`Self::take`].
    pub fn decode(&mut self, packet: &[u8]) -> CodecResult<()> {
        let superframe = Superframe::parse(packet)?;
        for frame in &superframe.frames {
            self.decode_frame(frame)?;
        }
        Ok(())
    }

    /// The next shown picture, in display order.
    pub fn take(&mut self) -> Option<Picture> {
        if self.out.is_empty() {
            None
        } else {
            Some(self.out.remove(0))
        }
    }

    fn decode_frame(&mut self, data: &[u8]) -> CodecResult<()> {
        let mut header = UncompressedHeader::parse_with_ref_sizes(data, &self.state.ref_sizes())?;
        if header.show_existing_frame {
            let idx = header.frame_to_show as usize;
            let slot = self.state.dpb.get(idx).and_then(Option::as_ref).ok_or_else(|| {
                CodecError::InvalidBitstream(format!("VP9 show_existing_frame: reference slot {idx} holds no decoded frame"))
            })?;
            self.out.push(picture(slot));
            return Ok(());
        }
        self.state.begin_frame(&mut header)?;
        let decoded = if header.is_intra_only() {
            dec::decode_intra_frame_with_state(&mut self.state, &header, data)?
        } else {
            dec::decode_inter_frame_with_state(&mut self.state, &header, data)?
        };
        let slot = Vp9RefSlot::from_decoded_frame(decoded, header.intra_only, header.show_frame)?;
        let shown = if header.show_frame { Some(picture(&slot)) } else { None };
        self.state.finish_frame(&header, slot)?;
        if let Some(p) = shown {
            self.out.push(p);
        }
        Ok(())
    }
}

/// A reference slot's MI-aligned planes cropped to the display size.
fn picture(slot: &Vp9RefSlot) -> Picture {
    let (w, h) = (slot.width, slot.height);
    let (cw, ch) = (w.div_ceil(2), h.div_ceil(2));
    let crop = |i: usize, pw: usize, ph: usize| {
        let plane = &slot.planes[i];
        let mut data = Vec::with_capacity(pw * ph);
        for row in 0..ph {
            let start = row * plane.stride;
            data.extend_from_slice(&plane.data[start..start + pw]);
        }
        data
    };
    Picture { width: w, height: h, y: crop(0, w, h), u: crop(1, cw, ch), v: crop(2, cw, ch) }
}
