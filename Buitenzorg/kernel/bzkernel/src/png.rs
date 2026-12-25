//! A small PNG reader for the icons installed packages bring (`icons.rs`):
//! 8 bits a channel (grey, RGB, palette, with or without alpha) and 1 / 2 / 4
//! bit palettes, not interlaced, at most [`MAX_SIDE`] pixels a side -- what
//! drawing programs write for an icon. Everything else is refused, and the
//! app gets a tile with its initial. The bytes come from a package someone
//! else made: every length is checked, and the pixels are inflated with a limit.

use alloc::vec::Vec;

pub const MAX_SIDE: usize = 1024;

/// A picture: width, height, 0xAARRGGBB pixels.
pub struct Picture {
    pub w: usize,
    pub h: usize,
    pub px: Vec<u32>,
}

fn be32(b: &[u8]) -> usize {
    u32::from_be_bytes([b[0], b[1], b[2], b[3]]) as usize
}

pub fn decode(b: &[u8]) -> Option<Picture> {
    if b.get(..8)? != b"\x89PNG\r\n\x1a\n" {
        return None;
    }
    let mut at = 8usize;
    let (mut w, mut h, mut depth, mut kind) = (0usize, 0usize, 0u8, 0u8);
    let mut packed: Vec<u8> = Vec::new();
    let mut palette: &[u8] = &[];
    let mut alpha: &[u8] = &[];
    loop {
        let head = b.get(at..at.checked_add(8)?)?;
        let len = be32(head);
        let data = b.get(at + 8..(at + 8).checked_add(len)?)?;
        match &head[4..8] {
            b"IHDR" => {
                if len != 13 || data[10] != 0 || data[11] != 0 || data[12] != 0 {
                    return None; // interlaced, or a method there is no such thing as
                }
                (w, h, depth, kind) = (be32(data), be32(&data[4..]), data[8], data[9]);
                if w == 0 || h == 0 || w > MAX_SIDE || h > MAX_SIDE {
                    return None;
                }
            }
            b"PLTE" => palette = data,
            b"tRNS" => alpha = data,
            b"IDAT" => packed.extend_from_slice(data),
            b"IEND" => break,
            _ => {}
        }
        at += len.checked_add(12)?;
    }
    let channels = match (kind, depth) {
        (0, 8) => 1,
        (2, 8) => 3,
        (3, 1 | 2 | 4 | 8) => 1,
        (4, 8) => 2,
        (6, 8) => 4,
        _ => return None,
    };
    if w == 0 {
        return None;
    }
    let row = (w * channels * depth as usize).div_ceil(8);
    let raw = miniz_oxide::inflate::decompress_to_vec_zlib_with_limit(&packed, (row + 1) * h).ok()?;
    if raw.len() != (row + 1) * h {
        return None;
    }
    // undo the filters, a row at a time over the one before it
    let mut lines = alloc::vec![0u8; row * h];
    for y in 0..h {
        let (filter, src) = (raw[y * (row + 1)], &raw[y * (row + 1) + 1..(y + 1) * (row + 1)]);
        let (before, rest) = lines.split_at_mut(y * row);
        let up: &[u8] = if y > 0 { &before[(y - 1) * row..] } else { &[] };
        let line = &mut rest[..row];
        for i in 0..row {
            let a = if i >= channels { line[i - channels] } else { 0 };
            let b = up.get(i).copied().unwrap_or(0);
            let c = if i >= channels { up.get(i - channels).copied().unwrap_or(0) } else { 0 };
            line[i] = src[i].wrapping_add(match filter {
                0 => 0,
                1 => a,
                2 => b,
                3 => ((a as u16 + b as u16) / 2) as u8,
                4 => {
                    let p = a as i32 + b as i32 - c as i32;
                    let (pa, pb, pc) = ((p - a as i32).abs(), (p - b as i32).abs(), (p - c as i32).abs());
                    if pa <= pb && pa <= pc { a } else if pb <= pc { b } else { c }
                }
                _ => return None,
            });
        }
    }
    let argb = |a: u8, r: u8, g: u8, b: u8| (a as u32) << 24 | (r as u32) << 16 | (g as u32) << 8 | b as u32;
    let mut px = Vec::with_capacity(w * h);
    for y in 0..h {
        let line = &lines[y * row..(y + 1) * row];
        for x in 0..w {
            px.push(match kind {
                0 => argb(255, line[x], line[x], line[x]),
                2 => argb(255, line[x * 3], line[x * 3 + 1], line[x * 3 + 2]),
                4 => argb(line[x * 2 + 1], line[x * 2], line[x * 2], line[x * 2]),
                6 => argb(line[x * 4 + 3], line[x * 4], line[x * 4 + 1], line[x * 4 + 2]),
                _ => {
                    let d = depth as usize;
                    let i = (line[x * d / 8] >> (8 - d - x * d % 8)) as usize & ((1 << d) - 1);
                    let c = palette.get(i * 3..i * 3 + 3)?;
                    argb(alpha.get(i).copied().unwrap_or(255), c[0], c[1], c[2])
                }
            });
        }
    }
    Some(Picture { w, h, px })
}

/// The picture as an icon of `n` x `n` pixels: fitted, averaged down, and cut
/// to the rounded square the built-in icons have.
pub fn icon(p: &Picture, n: usize) -> Vec<u32> {
    let side = p.w.max(p.h);
    let (ox, oy) = ((side - p.w) / 2, (side - p.h) / 2);
    // coverage of the rounded square at a pixel, 0..=255, over 4x4 points
    let r = (n * 23 / 100).max(2) as i32 * 8;
    let edge = n as i32 * 8;
    let cover = |x: usize, y: usize| {
        let mut inside = 0;
        for s in 0..16 {
            let (px, py) = (x as i32 * 8 + 1 + (s % 4) * 2, y as i32 * 8 + 1 + (s / 4) * 2);
            let dx = (r - px).max(px - (edge - r)).max(0);
            let dy = (r - py).max(py - (edge - r)).max(0);
            inside += (dx * dx + dy * dy <= r * r) as u32;
        }
        inside * 255 / 16
    };
    let mut out = Vec::with_capacity(n * n);
    for y in 0..n {
        for x in 0..n {
            let (x0, x1) = (x * side / n, ((x + 1) * side / n).max(x * side / n + 1));
            let (y0, y1) = (y * side / n, ((y + 1) * side / n).max(y * side / n + 1));
            let (mut a, mut r, mut g, mut b, mut count) = (0u64, 0u64, 0u64, 0u64, 0u64);
            for sy in y0..y1 {
                for sx in x0..x1 {
                    count += 1;
                    if sx < ox || sy < oy || sx - ox >= p.w || sy - oy >= p.h {
                        continue;
                    }
                    let c = p.px[(sy - oy) * p.w + sx - ox];
                    let ca = (c >> 24) as u64;
                    a += ca;
                    r += ca * (c >> 16 & 255) as u64;
                    g += ca * (c >> 8 & 255) as u64;
                    b += ca * (c & 255) as u64;
                }
            }
            if a == 0 {
                out.push(0);
                continue;
            }
            let alpha = a / count * cover(x, y) as u64 / 255;
            out.push((alpha as u32) << 24 | ((r / a) as u32) << 16 | ((g / a) as u32) << 8 | (b / a) as u32);
        }
    }
    out
}

/// A picture as a PNG of stored blocks (the self-test makes its icon here).
pub fn encode(w: usize, h: usize, px: &[u32]) -> Vec<u8> {
    let mut raw = Vec::with_capacity((w * 4 + 1) * h);
    for y in 0..h {
        raw.push(0);
        for c in &px[y * w..(y + 1) * w] {
            raw.extend_from_slice(&[(c >> 16) as u8, (c >> 8) as u8, *c as u8, (c >> 24) as u8]);
        }
    }
    let crc = |b: &[u8]| {
        !b.iter().fold(!0u32, |mut c, x| {
            c ^= *x as u32;
            for _ in 0..8 {
                c = c >> 1 ^ (0xEDB8_8320 & (c & 1).wrapping_neg());
            }
            c
        })
    };
    let mut out = Vec::from(&b"\x89PNG\r\n\x1a\n"[..]);
    let mut chunk = |kind: &[u8; 4], data: &[u8]| {
        out.extend_from_slice(&(data.len() as u32).to_be_bytes());
        let from = out.len();
        out.extend_from_slice(kind);
        out.extend_from_slice(data);
        let c = crc(&out[from..]);
        out.extend_from_slice(&c.to_be_bytes());
    };
    let mut head = Vec::new();
    head.extend_from_slice(&(w as u32).to_be_bytes());
    head.extend_from_slice(&(h as u32).to_be_bytes());
    head.extend_from_slice(&[8, 6, 0, 0, 0]);
    chunk(b"IHDR", &head);
    chunk(b"IDAT", &miniz_oxide::deflate::compress_to_vec_zlib(&raw, 6));
    chunk(b"IEND", &[]);
    out
}
