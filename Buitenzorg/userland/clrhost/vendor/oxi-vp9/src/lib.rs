//! VP9 decoding (profiles 0-3: 8/10/12-bit, 4:2:0 / 4:2:2 / 4:4:0 / 4:4:4)
//! without `std`.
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

/// One shown frame: the three planes, each tightly packed (`width * height`,
/// then two chroma planes of `((width + ss_x) >> ss_x) * ((height + ss_y) >> ss_y)`).
/// `y`/`u`/`v` are 8-bit samples (a 10/12-bit frame rounded down to 8 bits for
/// display); `high` holds the full-depth samples when `bit_depth` > 8.
pub struct Picture {
    pub width: usize,
    pub height: usize,
    /// Chroma subsampling: 1 = halved in that direction (4:2:0 has both).
    pub ss_x: usize,
    pub ss_y: usize,
    pub bit_depth: u8,
    pub y: Vec<u8>,
    pub u: Vec<u8>,
    pub v: Vec<u8>,
    pub high: Option<[Vec<u16>; 3]>,
}

/// A VP9 stream decoder: packets in, shown pictures out.
pub struct Decoder {
    state: Vp9DecState,
    out: Vec<Picture>,
    bit_depth: u8,
}

impl Default for Decoder {
    fn default() -> Self {
        Self::new()
    }
}

impl Decoder {
    pub fn new() -> Self {
        Self { state: Vp9DecState::new(), out: Vec::new(), bit_depth: 8 }
    }

    /// Decodes one packet (a frame, or a superframe of several -- an ALTREF
    /// is usually hidden inside one). Shown frames queue for [`Self::take`].
    pub fn decode(&mut self, packet: &[u8]) -> CodecResult<()> {
        let superframe = Superframe::parse(packet)?;
        let before = self.out.len();
        for frame in &superframe.frames {
            self.decode_frame(frame)?;
        }
        // Like libvpx (`decoder_decode` keeps only the last shown frame of a
        // packet): a spatial-SVC superframe shows every layer, of which only
        // the top one is the picture.
        if self.out.len() > before + 1 {
            let last = self.out.pop().expect("non-empty");
            self.out.truncate(before);
            self.out.push(last);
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
            self.out.push(picture(slot, self.bit_depth));
            return Ok(());
        }
        self.state.begin_frame(&mut header)?;
        self.bit_depth = header.bit_depth;
        let decoded = if header.is_intra_only() {
            dec::decode_intra_frame_with_state(&mut self.state, &header, data)?
        } else {
            dec::decode_inter_frame_with_state(&mut self.state, &header, data)?
        };
        let slot = Vp9RefSlot::from_decoded_frame(decoded, header.intra_only, header.show_frame)?;
        let shown = if header.show_frame { Some(picture(&slot, header.bit_depth)) } else { None };
        self.state.finish_frame(&header, slot)?;
        if let Some(p) = shown {
            self.out.push(p);
        }
        Ok(())
    }
}

/// A reference slot's MI-aligned planes cropped to the display size.
fn picture(slot: &Vp9RefSlot, bit_depth: u8) -> Picture {
    let (w, h) = (slot.width, slot.height);
    let ss_x = usize::from(slot.planes[1].width < slot.planes[0].width);
    let ss_y = usize::from(slot.planes[1].height < slot.planes[0].height);
    let (cw, ch) = ((w + ss_x) >> ss_x, (h + ss_y) >> ss_y);
    let crop = |i: usize, pw: usize, ph: usize| {
        let plane = &slot.planes[i];
        let mut data = Vec::with_capacity(pw * ph);
        for row in 0..ph {
            let start = row * plane.stride;
            data.extend_from_slice(&plane.data[start..start + pw]);
        }
        data
    };
    let full = [crop(0, w, h), crop(1, cw, ch), crop(2, cw, ch)];
    if bit_depth == 8 {
        let [y, u, v] = full.map(|p| p.into_iter().map(|s| s as u8).collect::<Vec<u8>>());
        return Picture { width: w, height: h, ss_x, ss_y, bit_depth, y, u, v, high: None };
    }
    let shift = u32::from(bit_depth - 8);
    let narrow = |p: &Vec<u16>| p.iter().map(|&s| ((u32::from(s) + (1 << (shift - 1))) >> shift).min(255) as u8).collect::<Vec<u8>>();
    let (y, u, v) = (narrow(&full[0]), narrow(&full[1]), narrow(&full[2]));
    Picture { width: w, height: h, ss_x, ss_y, bit_depth, y, u, v, high: Some(full) }
}
