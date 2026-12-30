//! Lean pure-Rust `craft-image-codecs` backend for Buitenzorg OS Craft Suite ports.
//! Supports PNG, JPEG, GIF, BMP, and WebP via the `image` crate without pulling
//! OpenEXR, JPEG-2000, DDS, JPEG-XL, or multi-megabyte print-press CMYK ICC tables.

use std::fmt;
use std::io::Cursor;

use image::{ColorType, DynamicImage, ImageBuffer, ImageFormat, ImageReader, Limits as ImgLimits};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Format {
    Png,
    Jpeg,
    Gif,
    WebP,
    Bmp,
    Tiff,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ChannelLayout {
    Gray,
    GrayA,
    Rgb,
    Rgba,
    Cmyk,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum SampleType {
    U8,
    U16,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum RasterColorType {
    Gray,
    GrayAlpha,
    Rgb,
    Rgba,
    Cmyk,
    CmykAlpha,
}

#[derive(Clone, Debug)]
pub struct RasterInfo {
    pub width: u32,
    pub height: u32,
    pub channels: u8,
    pub bits_per_sample: u8,
    pub color_type: RasterColorType,
    pub transparent_index: Option<u8>,
}

#[derive(Clone, Debug)]
pub struct Limits {
    pub max_width: u32,
    pub max_height: u32,
    pub max_pixels: u64,
    pub max_alloc: u64,
}

impl Default for Limits {
    fn default() -> Self {
        Self {
            max_width: 16_384,
            max_height: 16_384,
            max_pixels: 64 * 1024 * 1024,
            max_alloc: 128 * 1024 * 1024,
        }
    }
}

#[derive(Clone, Debug, Default)]
pub struct DecodeOptions {
    pub limits: Limits,
    pub keep_orientation: bool,
}

#[derive(Clone, Debug)]
pub struct EncodeOptions {
    pub jpeg_quality: u8,
}

impl Default for EncodeOptions {
    fn default() -> Self {
        Self { jpeg_quality: 85 }
    }
}

#[derive(Debug)]
pub enum CodecError {
    LimitExceeded(String),
    Unsupported(String),
    Decode(String),
}

impl fmt::Display for CodecError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::LimitExceeded(s) => write!(f, "limit exceeded: {s}"),
            Self::Unsupported(s) => write!(f, "unsupported: {s}"),
            Self::Decode(s) => write!(f, "{s}"),
        }
    }
}

impl std::error::Error for CodecError {}

#[derive(Clone, Debug)]
pub struct Image {
    width: u32,
    height: u32,
    layout: ChannelLayout,
    sample_type: SampleType,
    data: Vec<u8>,
}

impl Image {
    pub fn from_u8(
        width: u32,
        height: u32,
        layout: ChannelLayout,
        data: Vec<u8>,
    ) -> Result<Self, CodecError> {
        Ok(Self { width, height, layout, sample_type: SampleType::U8, data })
    }

    pub fn from_u16(
        width: u32,
        height: u32,
        layout: ChannelLayout,
        samples: &[u16],
    ) -> Result<Self, CodecError> {
        let mut data = Vec::with_capacity(samples.len());
        for &v in samples {
            data.push((v >> 8) as u8);
        }
        Ok(Self { width, height, layout, sample_type: SampleType::U8, data })
    }

    pub fn width(&self) -> u32 {
        self.width
    }
    pub fn height(&self) -> u32 {
        self.height
    }
    pub fn layout(&self) -> ChannelLayout {
        self.layout
    }
    pub fn sample_type(&self) -> SampleType {
        self.sample_type
    }
    pub fn data(&self) -> &[u8] {
        &self.data
    }
    pub fn into_data(self) -> Vec<u8> {
        self.data
    }

    pub fn to_rgba8(&self) -> Vec<u8> {
        let n = (self.width as usize).saturating_mul(self.height as usize);
        let mut out = Vec::with_capacity(n * 4);
        match self.layout {
            ChannelLayout::Rgba => return self.data.clone(),
            ChannelLayout::Rgb => {
                for px in self.data.chunks_exact(3) {
                    out.extend_from_slice(&[px[0], px[1], px[2], 255]);
                }
            }
            ChannelLayout::Gray => {
                for &g in &self.data {
                    out.extend_from_slice(&[g, g, g, 255]);
                }
            }
            ChannelLayout::GrayA => {
                for px in self.data.chunks_exact(2) {
                    out.extend_from_slice(&[px[0], px[0], px[0], px[1]]);
                }
            }
            ChannelLayout::Cmyk => {
                for px in self.data.chunks_exact(4) {
                    let (c, m, y, k) = (px[0] as u32, px[1] as u32, px[2] as u32, px[3] as u32);
                    let r = ((255 - c) * (255 - k) / 255) as u8;
                    let g = ((255 - m) * (255 - k) / 255) as u8;
                    let b = ((255 - y) * (255 - k) / 255) as u8;
                    out.extend_from_slice(&[r, g, b, 255]);
                }
            }
        }
        out
    }
}

pub fn detect(bytes: &[u8]) -> Option<Format> {
    if bytes.starts_with(b"\x89PNG\r\n\x1a\n") {
        Some(Format::Png)
    } else if bytes.starts_with(&[0xFF, 0xD8, 0xFF]) {
        Some(Format::Jpeg)
    } else if bytes.starts_with(b"GIF87a") || bytes.starts_with(b"GIF89a") {
        Some(Format::Gif)
    } else if bytes.len() >= 12 && &bytes[0..4] == b"RIFF" && &bytes[8..12] == b"WEBP" {
        Some(Format::WebP)
    } else if bytes.starts_with(b"BM") {
        Some(Format::Bmp)
    } else if bytes.starts_with(b"II*\0") || bytes.starts_with(b"MM\0*") {
        Some(Format::Tiff)
    } else {
        None
    }
}

fn to_image_format(f: Format) -> Option<ImageFormat> {
    match f {
        Format::Png => Some(ImageFormat::Png),
        Format::Jpeg => Some(ImageFormat::Jpeg),
        Format::Gif => Some(ImageFormat::Gif),
        Format::WebP => Some(ImageFormat::WebP),
        Format::Bmp => Some(ImageFormat::Bmp),
        Format::Tiff => None,
    }
}

pub fn probe_size(bytes: &[u8]) -> Result<(u32, u32), CodecError> {
    let reader = ImageReader::new(Cursor::new(bytes))
        .with_guessed_format()
        .map_err(|e| CodecError::Decode(e.to_string()))?;
    reader
        .into_dimensions()
        .map_err(|e| CodecError::Decode(e.to_string()))
}

pub fn inspect_raster(bytes: &[u8]) -> Result<Option<RasterInfo>, CodecError> {
    let Ok((width, height)) = probe_size(bytes) else {
        return Ok(None);
    };
    let fmt = detect(bytes);
    let (channels, color_type) = match fmt {
        Some(Format::Png) | Some(Format::WebP) | Some(Format::Gif) => (4, RasterColorType::Rgba),
        _ => (3, RasterColorType::Rgb),
    };
    Ok(Some(RasterInfo {
        width,
        height,
        channels,
        bits_per_sample: 8,
        color_type,
        transparent_index: None,
    }))
}

pub fn decode_as_with(
    format: Format,
    bytes: &[u8],
    opts: &DecodeOptions,
) -> Result<Image, CodecError> {
    let img_fmt = to_image_format(format)
        .ok_or_else(|| CodecError::Unsupported(format!("{format:?} decoder omitted in lean build")))?;
    let mut reader = ImageReader::with_format(Cursor::new(bytes), img_fmt);
    let mut lim = ImgLimits::default();
    lim.max_image_width = Some(opts.limits.max_width);
    lim.max_image_height = Some(opts.limits.max_height);
    lim.max_alloc = Some(opts.limits.max_alloc);
    reader.limits(lim);
    let dyn_img = reader.decode().map_err(|e| {
        let msg = e.to_string();
        if msg.contains("limit") || msg.contains("exceed") {
            CodecError::LimitExceeded(msg)
        } else {
            CodecError::Decode(msg)
        }
    })?;
    let (w, h) = (dyn_img.width(), dyn_img.height());
    match dyn_img.color() {
        ColorType::L8 => Image::from_u8(w, h, ChannelLayout::Gray, dyn_img.to_luma8().into_raw()),
        ColorType::La8 => {
            Image::from_u8(w, h, ChannelLayout::GrayA, dyn_img.to_luma_alpha8().into_raw())
        }
        ColorType::Rgb8 => Image::from_u8(w, h, ChannelLayout::Rgb, dyn_img.to_rgb8().into_raw()),
        _ => Image::from_u8(w, h, ChannelLayout::Rgba, dyn_img.to_rgba8().into_raw()),
    }
}

pub fn encode(
    img: &Image,
    format: Format,
    opts: &EncodeOptions,
) -> Result<Vec<u8>, CodecError> {
    let dyn_img = match img.layout {
        ChannelLayout::Gray => ImageBuffer::from_raw(img.width, img.height, img.data.clone())
            .map(DynamicImage::ImageLuma8),
        ChannelLayout::GrayA => ImageBuffer::from_raw(img.width, img.height, img.data.clone())
            .map(DynamicImage::ImageLumaA8),
        ChannelLayout::Rgb => ImageBuffer::from_raw(img.width, img.height, img.data.clone())
            .map(DynamicImage::ImageRgb8),
        _ => ImageBuffer::from_raw(img.width, img.height, img.to_rgba8())
            .map(DynamicImage::ImageRgba8),
    }
    .ok_or_else(|| CodecError::Decode("invalid image buffer dimensions".into()))?;

    let mut out = Cursor::new(Vec::new());
    match format {
        Format::Png => dyn_img
            .write_to(&mut out, ImageFormat::Png)
            .map_err(|e| CodecError::Decode(e.to_string()))?,
        Format::Jpeg => {
            let rgb = dyn_img.to_rgb8();
            let mut enc = image::codecs::jpeg::JpegEncoder::new_with_quality(
                &mut out,
                opts.jpeg_quality.clamp(1, 100),
            );
            enc.encode_image(&rgb)
                .map_err(|e| CodecError::Decode(e.to_string()))?;
        }
        Format::Bmp => dyn_img
            .write_to(&mut out, ImageFormat::Bmp)
            .map_err(|e| CodecError::Decode(e.to_string()))?,
        Format::Gif => dyn_img
            .write_to(&mut out, ImageFormat::Gif)
            .map_err(|e| CodecError::Decode(e.to_string()))?,
        Format::WebP => dyn_img
            .write_to(&mut out, ImageFormat::WebP)
            .map_err(|e| CodecError::Decode(e.to_string()))?,
        other => {
            return Err(CodecError::Unsupported(format!(
                "encoding {other:?} omitted in lean build"
            )));
        }
    }
    Ok(out.into_inner())
}

pub fn jpeg_worst_case_coefficients(_bytes: &[u8]) -> u64 {
    0
}

pub fn convert_samples(
    src: &[u8],
    _w: u32,
    _h: u32,
    from: (ChannelLayout, SampleType),
    to: (ChannelLayout, SampleType),
) -> Result<Vec<u8>, CodecError> {
    if from.0 == ChannelLayout::Cmyk && to.0 == ChannelLayout::Rgba {
        let mut out = Vec::with_capacity(src.len());
        for px in src.chunks_exact(4) {
            let (c, m, y, k) = (px[0] as u32, px[1] as u32, px[2] as u32, px[3] as u32);
            let r = ((255 - c) * (255 - k) / 255) as u8;
            let g = ((255 - m) * (255 - k) / 255) as u8;
            let b = ((255 - y) * (255 - k) / 255) as u8;
            out.extend_from_slice(&[r, g, b, 255]);
        }
        return Ok(out);
    }
    Ok(src.to_vec())
}

pub mod png_probe {
    use super::CodecError;

    pub struct PngModel {
        pub width: u32,
        pub height: u32,
        color_type: u8,
        bit_depth: u8,
    }

    impl PngModel {
        pub fn bytes_per_pixel(&self) -> u8 {
            let ch = match self.color_type {
                0 => 1,
                2 => 3,
                3 => 1,
                4 => 2,
                6 => 4,
                _ => 4,
            };
            ch * (self.bit_depth.max(8) / 8)
        }

        pub fn has_alpha(&self) -> bool {
            matches!(self.color_type, 4 | 6)
        }
    }

    pub fn pixel_model(bytes: &[u8]) -> Result<PngModel, CodecError> {
        if bytes.len() < 29 || !bytes.starts_with(b"\x89PNG\r\n\x1a\n") || &bytes[12..16] != b"IHDR"
        {
            return Err(CodecError::Decode("invalid PNG header".into()));
        }
        let width = u32::from_be_bytes([bytes[16], bytes[17], bytes[18], bytes[19]]);
        let height = u32::from_be_bytes([bytes[20], bytes[21], bytes[22], bytes[23]]);
        let bit_depth = bytes[24];
        let color_type = bytes[25];
        Ok(PngModel { width, height, color_type, bit_depth })
    }
}

pub mod webp_probe {
    use super::CodecError;

    pub fn has_alpha(bytes: &[u8]) -> Result<bool, CodecError> {
        Ok(bytes.windows(4).any(|w| w == b"ALPH" || w == b"VP8L"))
    }
}

pub mod bmp_probe {
    use super::CodecError;

    pub fn dib_layout(dib: Vec<u8>) -> Vec<u8> {
        dib
    }

    pub fn dib_to_bmp(dib: &[u8]) -> Result<Vec<u8>, CodecError> {
        if dib.len() < 12 {
            return Err(CodecError::Decode("truncated DIB".into()));
        }
        let total = 14u32.saturating_add(dib.len() as u32);
        let hdr_sz = u32::from_le_bytes([dib[0], dib[1], dib[2], dib[3]]);
        let off = 14u32.saturating_add(hdr_sz);
        let mut out = Vec::with_capacity(14 + dib.len());
        out.extend_from_slice(b"BM");
        out.extend_from_slice(&total.to_le_bytes());
        out.extend_from_slice(&0u32.to_le_bytes());
        out.extend_from_slice(&off.to_le_bytes());
        out.extend_from_slice(dib);
        Ok(out)
    }

    pub fn dimensions(bmp: &[u8]) -> Option<(u32, u32)> {
        if bmp.len() < 26 || &bmp[0..2] != b"BM" {
            return None;
        }
        let bi_size = u32::from_le_bytes(bmp[14..18].try_into().ok()?);
        if bi_size == 12 {
            let w = u16::from_le_bytes(bmp[18..20].try_into().ok()?);
            let h = u16::from_le_bytes(bmp[20..22].try_into().ok()?);
            Some((u32::from(w), u32::from(h)))
        } else {
            let w = i32::from_le_bytes(bmp[18..22].try_into().ok()?);
            let h = i32::from_le_bytes(bmp[22..26].try_into().ok()?);
            Some((u32::try_from(w).ok()?, h.unsigned_abs()))
        }
    }
}
