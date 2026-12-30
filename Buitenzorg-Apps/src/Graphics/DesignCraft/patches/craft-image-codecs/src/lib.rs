//! Lean pure-Rust `craft-image-codecs` backend for Buitenzorg OS DesignCraft.
//! Supports PNG, JPEG, GIF, BMP, and WebP via the `image` crate without pulling
//! OpenEXR, JPEG-2000, DDS, JPEG-XL, or heavy TIFF/DICOM/FITS stacks.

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
    CmykA,
    Lab,
    LabA,
}

impl ChannelLayout {
    pub fn channels(self) -> usize {
        match self {
            Self::Gray => 1,
            Self::GrayA => 2,
            Self::Rgb | Self::Lab => 3,
            Self::Rgba | Self::Cmyk | Self::LabA => 4,
            Self::CmykA => 5,
        }
    }

    pub fn is_cmyk(self) -> bool {
        matches!(self, Self::Cmyk | Self::CmykA)
    }

    pub fn is_gray(self) -> bool {
        matches!(self, Self::Gray | Self::GrayA)
    }

    pub fn has_alpha(self) -> bool {
        matches!(self, Self::GrayA | Self::Rgba | Self::CmykA | Self::LabA)
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum SampleType {
    U8,
    U16,
    F32,
}

impl SampleType {
    pub fn bytes(self) -> usize {
        match self {
            Self::U8 => 1,
            Self::U16 => 2,
            Self::F32 => 4,
        }
    }

    pub fn is_float(self) -> bool {
        matches!(self, Self::F32)
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum RasterColorType {
    Bitmap,
    Gray,
    GrayAlpha,
    Rgb,
    Indexed,
    Rgba,
    Cmyk,
    CmykAlpha,
    Lab,
    Other,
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

impl Limits {
    pub fn new(max_width: u32, max_height: u32, max_pixels: u64, max_alloc: u64) -> Self {
        Self { max_width, max_height, max_pixels, max_alloc }
    }

    pub fn banded() -> Self {
        Self::default()
    }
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
    InvalidImage(String),
    Decode(String),
}

impl fmt::Display for CodecError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::LimitExceeded(s) => write!(f, "limit exceeded: {s}"),
            Self::Unsupported(s) => write!(f, "unsupported: {s}"),
            Self::InvalidImage(s) => write!(f, "invalid image: {s}"),
            Self::Decode(s) => write!(f, "{s}"),
        }
    }
}

impl std::error::Error for CodecError {}

#[derive(Clone, Debug, Default)]
pub struct ImageMeta {
    pub dpi: Option<(f32, f32)>,
}

#[derive(Clone, Debug)]
pub struct Image {
    width: u32,
    height: u32,
    layout: ChannelLayout,
    sample_type: SampleType,
    data: Vec<u8>,
    pub icc: Option<Vec<u8>>,
    pub meta: ImageMeta,
}

impl Image {
    pub fn from_raw(
        width: u32,
        height: u32,
        layout: ChannelLayout,
        sample_type: SampleType,
        data: Vec<u8>,
    ) -> Result<Self, CodecError> {
        Ok(Self {
            width,
            height,
            layout,
            sample_type,
            data,
            icc: None,
            meta: ImageMeta::default(),
        })
    }

    pub fn from_u8(
        width: u32,
        height: u32,
        layout: ChannelLayout,
        data: Vec<u8>,
    ) -> Result<Self, CodecError> {
        Self::from_raw(width, height, layout, SampleType::U8, data)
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
        Self::from_raw(width, height, layout, SampleType::U8, data)
    }

    pub fn width(&self) -> u32 {
        self.width
    }
    pub fn height(&self) -> u32 {
        self.height
    }
    pub fn dimensions(&self) -> (u32, u32) {
        (self.width, self.height)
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
    pub fn as_u8(&self) -> Option<&[u8]> {
        if self.sample_type == SampleType::U8 {
            Some(&self.data)
        } else {
            None
        }
    }
    pub fn into_data(self) -> Vec<u8> {
        self.data
    }

    pub fn with_icc(mut self, icc: impl Into<Option<Vec<u8>>>) -> Self {
        self.icc = icc.into();
        self
    }

    pub fn convert(&self, layout: ChannelLayout, _sample: SampleType) -> Self {
        let n = (self.width as usize).saturating_mul(self.height as usize);
        let data = match (self.layout, layout) {
            (a, b) if a == b => self.data.clone(),
            (ChannelLayout::Cmyk, ChannelLayout::CmykA) => {
                let mut out = Vec::with_capacity(n * 5);
                for px in self.data.chunks_exact(4) {
                    out.extend_from_slice(&[px[0], px[1], px[2], px[3], 255]);
                }
                out
            }
            (_, ChannelLayout::Rgba) => self.to_rgba8(),
            (_, ChannelLayout::CmykA) => {
                let rgba = self.to_rgba8();
                let mut out = Vec::with_capacity(n * 5);
                for px in rgba.chunks_exact(4) {
                    let (r, g, b, a) = (px[0], px[1], px[2], px[3]);
                    let k = 255 - r.max(g).max(b);
                    let denom = (255 - k) as u32;
                    let (c, m, y) = if denom == 0 {
                        (0, 0, 0)
                    } else {
                        (
                            (((255 - r - k) as u32) * 255 / denom) as u8,
                            (((255 - g - k) as u32) * 255 / denom) as u8,
                            (((255 - b - k) as u32) * 255 / denom) as u8,
                        )
                    };
                    out.extend_from_slice(&[c, m, y, k, a]);
                }
                out
            }
            _ => self.to_rgba8(),
        };
        Self {
            width: self.width,
            height: self.height,
            layout,
            sample_type: SampleType::U8,
            data,
            icc: self.icc.clone(),
            meta: self.meta.clone(),
        }
    }

    pub fn converted(&self, layout: ChannelLayout, sample: SampleType) -> Self {
        self.convert(layout, sample)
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
            ChannelLayout::CmykA => {
                for px in self.data.chunks_exact(5) {
                    let (c, m, y, k, a) =
                        (px[0] as u32, px[1] as u32, px[2] as u32, px[3] as u32, px[4]);
                    let r = ((255 - c) * (255 - k) / 255) as u8;
                    let g = ((255 - m) * (255 - k) / 255) as u8;
                    let b = ((255 - y) * (255 - k) / 255) as u8;
                    out.extend_from_slice(&[r, g, b, a]);
                }
            }
            ChannelLayout::Lab | ChannelLayout::LabA => {
                out.resize(n * 4, 255);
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

pub fn probe_allocation_size(bytes: &[u8]) -> Result<(u32, u32), CodecError> {
    probe_size(bytes)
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

pub fn decode(bytes: &[u8]) -> Result<Image, CodecError> {
    decode_with(bytes, &DecodeOptions::default())
}

pub fn decode_with(bytes: &[u8], opts: &DecodeOptions) -> Result<Image, CodecError> {
    let fmt = detect(bytes).ok_or_else(|| CodecError::Unsupported("unknown image format".into()))?;
    decode_as_with(fmt, bytes, opts)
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

pub fn validate_jpeg_rgba8(bytes: &[u8], max_pixels: u64) -> Result<(), CodecError> {
    let (w, h) = probe_size(bytes)?;
    let px = u64::from(w).saturating_mul(u64::from(h));
    if px > max_pixels {
        return Err(CodecError::LimitExceeded("JPEG exceeds pixel limit".into()));
    }
    let opts = DecodeOptions {
        limits: Limits::new(w, h, max_pixels, max_pixels.saturating_mul(8)),
        keep_orientation: true,
    };
    let _ = decode_as_with(Format::Jpeg, bytes, &opts)?;
    Ok(())
}

pub fn embedded_icc(_bytes: &[u8]) -> Result<Option<Vec<u8>>, CodecError> {
    Ok(None)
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

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum InkSet {
    Cmyk,
    Other(u16),
}

#[derive(Clone, Debug)]
pub struct TiffPage {
    pub width: u32,
    pub height: u32,
    pub photometric: Option<u16>,
    pub samples_per_pixel: u16,
    pub sample_format: u16,
    pub ink_set: Option<InkSet>,
    pub ifd_offset: u64,
}

#[derive(Clone, Debug)]
pub struct TiffInfo {
    pub little_endian: bool,
    pub big_tiff: bool,
    pub pages: Vec<TiffPage>,
}

impl TiffInfo {
    pub fn default_page(&self) -> Option<usize> {
        if self.pages.is_empty() { None } else { Some(0) }
    }
}

pub fn tiff_info(_bytes: &[u8]) -> Result<TiffInfo, CodecError> {
    Err(CodecError::Unsupported("TIFF omitted in lean build".into()))
}

pub struct TiffBands<'a> {
    _marker: std::marker::PhantomData<&'a [u8]>,
    pub icc: Option<Vec<u8>>,
}

impl<'a> TiffBands<'a> {
    pub fn open(
        _bytes: &'a [u8],
        _page: Option<usize>,
        _limits: &Limits,
    ) -> Result<Self, CodecError> {
        Err(CodecError::Unsupported("TIFF streaming omitted in lean build".into()))
    }
    pub fn upright(self) -> Self {
        self
    }
    pub fn dimensions(&self) -> (u32, u32) {
        (0, 0)
    }
    pub fn layout(&self) -> ChannelLayout {
        ChannelLayout::Rgba
    }
    pub fn sample_type(&self) -> SampleType {
        SampleType::U8
    }
    pub fn orientation(&self) -> u16 {
        1
    }
    pub fn group_bytes(&self) -> Result<usize, CodecError> {
        Ok(0)
    }
    pub fn decode_scratch_bytes(&self) -> u64 {
        0
    }
    pub fn decode<E>(
        &mut self,
        _f: impl FnMut(u32, u32, Image) -> Result<(), E>,
    ) -> Result<(), CodecError> {
        Err(CodecError::Unsupported("TIFF streaming omitted in lean build".into()))
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ToneClass {
    Bitmap,
    Gray,
}

pub fn classify_tone(_bytes: &[u8]) -> Option<ToneClass> {
    None
}

pub fn tiff_orientation(_bytes: &[u8]) -> u16 {
    1
}

pub fn jpeg_photoshop_resources(_bytes: &[u8]) -> Result<Option<Vec<u8>>, CodecError> {
    Ok(None)
}

pub fn tiff_photoshop_tags(_bytes: &[u8]) -> (Option<&[u8]>, Option<&[u8]>) {
    (None, None)
}

pub mod resolution_probe {
    pub fn file_resolution(_bytes: &[u8]) -> Option<(f32, f32)> {
        None
    }
}

pub mod jpeg_probe {
    use super::CodecError;

    #[derive(Clone, Debug)]
    pub struct JpegProbe {
        pub components: u8,
        pub invert_cmyk: bool,
    }

    pub fn strict_exif_orientation(_bytes: &[u8]) -> u16 {
        1
    }

    pub fn probe_jpeg(_bytes: &[u8]) -> Result<JpegProbe, CodecError> {
        Ok(JpegProbe { components: 3, invert_cmyk: false })
    }
}

pub mod jpeg_inks {
    pub fn jpeg_icc_profile(_bytes: &[u8]) -> Option<Vec<u8>> {
        None
    }
}

pub mod web {
    use super::{ChannelLayout, CodecError, EncodeOptions, Format, Image, encode};

    #[allow(clippy::too_many_arguments)]
    pub fn encode_jpeg_rgb8(
        w: u32,
        h: u32,
        rgb: &[u8],
        quality: u8,
        _progressive: bool,
        _optimize: bool,
        _dpi: Option<(f32, f32)>,
        _icc: Option<&[u8]>,
        _exif: Option<&[u8]>,
        _xmp: Option<&[u8]>,
    ) -> Result<Vec<u8>, CodecError> {
        let img = Image::from_u8(w, h, ChannelLayout::Rgb, rgb.to_vec())?;
        encode(&img, Format::Jpeg, &EncodeOptions { jpeg_quality: quality })
    }
}

pub mod png_probe {
    pub fn header(_bytes: &[u8]) -> Option<(u32, u32, u16)> {
        None
    }

    pub fn pixels_per_meter(_bytes: &[u8]) -> Option<(u32, u32)> {
        None
    }
}

pub mod webp_probe {
    pub fn header(_bytes: &[u8]) -> Option<(u32, u32, u16)> {
        None
    }
}

pub mod bmp_probe {
    pub fn pixels_per_meter(_bytes: &[u8]) -> Option<(u32, u32)> {
        None
    }
}
