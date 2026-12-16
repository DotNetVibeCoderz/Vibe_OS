# oxi-vp9 (vendored)

The VP9 decoder of [oximedia-codec](https://crates.io/crates/oximedia-codec)
0.2.1 — "Copyright 2024-2026 COOLJAPAN OU (Team Kitasan)", Apache-2.0 (see
`LICENSE`). It is a pure-Rust port of libvpx's VP9 decode path, profile 0
(8-bit 4:2:0).

`scripts/vendor-vp9.py` copies it here for `CLRHOST.ELF`, which has no
`std`. The copy keeps `src/vp9/dec/*` (minus the tests and the test-only bool
encoder), `uncompressed.rs`, `superframe.rs` and `mv.rs`, with these changes:

- every `#[cfg(test)]` item is dropped;
- `std::` items, which are all in `core`, become `core::`;
- each file gets an `alloc` prelude;
- `oximedia_io::BitReader` becomes `src/bits.rs`, an MSB-first reader with
  the same three calls;
- `CodecError` is rewritten without `thiserror` and `std::io`
  (`src/error.rs`).

`src/lib.rs` (the `Decoder` / `Picture` wrapper, after the crate's
`Vp9Decoder::decode_frame`) and `src/vp9/mod.rs` are Buitenzorg's.

**Checked bit-exact against ffmpeg's libvpx decode**: every byte of every
frame of five libvpx-vp9 streams matched. The streams are:

- 320x180 at 300 kb/s;
- a Mandelbrot zoom with ALTREF superframes;
- 203x117 error-resilient with 2 tile columns;
- 640x360 at 25 fps, 150 frames, 4 tile columns, ALTREF;
- 1280x720 realtime.

This copy matched as well as the crate it was taken from. On the PC it
decodes 720p at about 95 frames per second.

What the crate refuses, so this copy refuses it too:

- profiles 1-3 (4:2:2 / 4:4:4, 10/12-bit);
- segmentation in inter frames;
- reference scaling.
