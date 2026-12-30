//! PhotoCraft document builder, filter presets, Photoshop-grade brush strokes,
//! and genuine multi-layer Adobe Photoshop `.PSD` export via `craft-psd`.

use std::io::Cursor;

use craft_psd::file::{GlobalLayerMask, LayerInfoPlacement};
use craft_psd::layer::{BlendingRanges, ChannelData, LayerFlags, LayerInfo, MaskData};
use craft_psd::{
    BlendMode as PsdBlend, ColorMode as PsdMode, Compression, Header, ImageData, LayerRecord,
    PsdFile, Rect as PsdRect, Version,
};
use image::{ImageFormat, RgbaImage};
use photocraft_algo::{FilterParams, apply as apply_filter};
use photocraft_color::{BlendMode, Color, ColorMode, PixelFormat, SampleType};
use photocraft_compose::{Buffer, render as compose_render};
use photocraft_doc::{Adjustment, Document, Fill, GradientStyle, Layer, LayerContent};
use photocraft_geom::{Rect, Size};
use photocraft_paint::{BrushSettings, StrokePoint, render_stroke};
use photocraft_raster::Surface;

use crate::i18n::Lang;

pub const SALAK_PHOTO_JPG: &[u8] = include_bytes!("../assets/salak_sunrise.jpg");

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ColorPreset {
    Natural,
    GoldenHour,
    CyberTeal,
    NoirBw,
    RetroSepia,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum FilterKind {
    GaussianBlur,
    UnsharpMask,
    Mosaic,
    Emboss,
    FindEdges,
    Solarize,
}

pub const CYCLE_BLENDS: &[BlendMode] = &[
    BlendMode::Normal,
    BlendMode::SoftLight,
    BlendMode::Overlay,
    BlendMode::Multiply,
    BlendMode::Screen,
    BlendMode::ColorDodge,
];

/// Decode the embedded Mount Salak / Kebun Raya Bogor golden-hour JPEG into a tiled `Surface`.
pub fn decode_base_surface() -> (Surface, Size) {
    let dyn_img = image::load_from_memory_with_format(SALAK_PHOTO_JPG, ImageFormat::Jpeg)
        .expect("embedded salak_sunrise.jpg must decode");
    let rgba = dyn_img.to_rgba8();
    let (w, h) = rgba.dimensions();
    let rect = Rect::from_xywh(0, 0, w, h);
    let mut floats = Vec::with_capacity((w as usize) * (h as usize) * 4);
    for px in rgba.as_raw().chunks_exact(4) {
        floats.push(px[0] as f32 / 255.0);
        floats.push(px[1] as f32 / 255.0);
        floats.push(px[2] as f32 / 255.0);
        floats.push(px[3] as f32 / 255.0);
    }
    let mut surf = Surface::new(PixelFormat::RGBA8);
    surf.write_region(rect, &floats);
    (surf, Size::new(w, h))
}

/// Build the default 5-layer PhotoCraft project (bottom-to-top, Photoshop order).
pub fn build_default_project(lang: Lang) -> (Document, Surface) {
    let (base_surf, size) = decode_base_surface();
    let title = if lang.is_en() {
        "Mount_Salak_Sunrise.psd"
    } else {
        "Fajar_Gunung_Salak.psd"
    };
    let mut doc = Document::new(title, size, ColorMode::Rgb, SampleType::U8);

    // Layer 0 (bottom): Base Photograph
    let base_layer = Layer::new(
        if lang.is_en() { "Background Photo" } else { "Foto Utama (Salak)" },
        LayerContent::Raster(base_surf.clone()),
    );

    // Layer 1: Atmospheric Gradient Glow (SoftLight 32%)
    let grad = Fill::gradient(
        vec![
            (0.0, Color::rgba(1.0, 0.72, 0.25, 0.85)),
            (0.55, Color::rgba(0.18, 0.78, 0.88, 0.15)),
            (1.0, Color::rgba(0.06, 0.12, 0.32, 0.75)),
        ],
        125.0,
        1.0,
        GradientStyle::Linear,
        false,
    );
    let mut glow_layer = Layer::new(
        if lang.is_en() { "Golden Sky Grade" } else { "Gradasi Fajar Emas" },
        LayerContent::Fill(grad),
    );
    glow_layer.blend = BlendMode::SoftLight;
    glow_layer.opacity = 0.32;

    // Layer 2: Non-Destructive Brightness & Contrast Adjustment (Photoshop CS3+ smooth tone LUT)
    let light_layer = Layer::new(
        if lang.is_en() { "Light & Contrast" } else { "Cahaya & Kontras" },
        LayerContent::Adjustment(Adjustment::BrightnessContrast {
            brightness: 10.0,
            contrast: 16.0,
            legacy: false,
        }),
    );

    // Layer 3: Non-Destructive Vibrance & White Balance
    let vib_layer = Layer::new(
        if lang.is_en() { "Vibrance & Warmth" } else { "Vibrance & Suhu" },
        LayerContent::Adjustment(Adjustment::Vibrance {
            vibrance: 18.0,
            saturation: 4.0,
            temperature: 8.0,
            tint: 2.0,
            use_legacy: false,
        }),
    );

    // Layer 4: Optional Stylistic Look Layer (initially off until preset chosen)
    let mut look_layer = Layer::new(
        if lang.is_en() { "Creative Look" } else { "Gaya Warna" },
        LayerContent::Adjustment(Adjustment::PhotoFilter {
            color: [0.92, 0.65, 0.32],
            density: 0.45,
            preserve_luminosity: true,
        }),
    );
    look_layer.visible = false;

    // Layer 5 (top): Brush Paint Overlay (Raster)
    let paint_layer = Layer::raster(
        if lang.is_en() { "Brush Retouch" } else { "Sapuan Kuas" },
        PixelFormat::RGBA8,
    );

    *doc.layers = vec![
        base_layer,
        glow_layer,
        light_layer,
        vib_layer,
        look_layer,
        paint_layer,
    ];
    (doc, base_surf)
}

/// Apply a genuine `photocraft-algo` CPU filter to the bottom raster layer.
pub fn apply_cpu_filter(doc: &mut Document, kind: FilterKind) -> &'static str {
    let rect = Rect::from_xywh(0, 0, doc.size.width, doc.size.height);
    let (params, label) = match kind {
        FilterKind::GaussianBlur => (FilterParams::GaussianBlur { radius: 4.0 }, "Gaussian Blur (r=4.0)"),
        FilterKind::UnsharpMask => (
            FilterParams::UnsharpMask {
                amount: 160.0,
                radius: 2.0,
                threshold: 2.0,
            },
            "Unsharp Mask (160%)",
        ),
        FilterKind::Mosaic => (FilterParams::Mosaic { cell_size: 14.0 }, "Mosaic (14px)"),
        FilterKind::Emboss => (
            FilterParams::Emboss {
                angle: 135.0,
                height: 3.0,
                amount: 130.0,
            },
            "Emboss Relief",
        ),
        FilterKind::FindEdges => (FilterParams::FindEdges, "Find Edges"),
        FilterKind::Solarize => (FilterParams::Solarize, "Solarize"),
    };
    if let Some(layer) = doc.layers.first_mut() {
        if let LayerContent::Raster(surf) = &mut layer.content {
            let filtered = apply_filter(surf, &params, rect, rect, None);
            *surf = filtered;
        }
    }
    label
}

/// Paint a soft glowing brush stroke onto the top raster layer using `photocraft-paint`.
pub fn paint_demo_stroke(doc: &mut Document, color: [f32; 4], radius: f32, x0: f64, y0: f64, x1: f64, y1: f64) {
    let Some(paint_layer) = doc.layers.iter_mut().rev().find(|l| matches!(l.content, LayerContent::Raster(_))) else {
        return;
    };
    if let LayerContent::Raster(surf) = &mut paint_layer.content {
        let mut brush = BrushSettings::default();
        brush.size = radius.clamp(6.0, 120.0);
        brush.hardness = 0.35;
        brush.opacity = 0.85;
        brush.flow = 0.75;
        brush.spacing = 0.15;
        brush.color = color;
        let pts = [
            StrokePoint::new(x0, y0, 0.75),
            StrokePoint::new((x0 + x1) * 0.5, (y0 + y1) * 0.5 - 12.0, 1.0),
            StrokePoint::new(x1, y1, 0.70),
        ];
        render_stroke(surf, &brush, &pts, None, false, 1.0);
    }
}

/// Apply one of 5 non-destructive photographic color presets to the document's adjustment layers.
pub fn apply_color_preset(doc: &mut Document, preset: ColorPreset) {
    // Indices: 1 = glow, 2 = light, 3 = vibrance, 4 = creative look
    match preset {
        ColorPreset::Natural => {
            if let Some(l) = doc.layers.get_mut(1) {
                l.visible = true;
                l.opacity = 0.18;
            }
            if let Some(l) = doc.layers.get_mut(2) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BrightnessContrast {
                    brightness: 2.0,
                    contrast: 6.0,
                    legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(3) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::Vibrance {
                    vibrance: 8.0,
                    saturation: 0.0,
                    temperature: 0.0,
                    tint: 0.0,
                    use_legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(4) {
                l.visible = false;
            }
        }
        ColorPreset::GoldenHour => {
            if let Some(l) = doc.layers.get_mut(1) {
                l.visible = true;
                l.opacity = 0.42;
                l.blend = BlendMode::SoftLight;
            }
            if let Some(l) = doc.layers.get_mut(2) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BrightnessContrast {
                    brightness: 14.0,
                    contrast: 22.0,
                    legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(3) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::Vibrance {
                    vibrance: 32.0,
                    saturation: 10.0,
                    temperature: 26.0,
                    tint: 6.0,
                    use_legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(4) {
                l.visible = false;
            }
        }
        ColorPreset::CyberTeal => {
            if let Some(l) = doc.layers.get_mut(1) {
                l.visible = true;
                l.opacity = 0.35;
                l.blend = BlendMode::Overlay;
            }
            if let Some(l) = doc.layers.get_mut(2) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BrightnessContrast {
                    brightness: 6.0,
                    contrast: 28.0,
                    legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(3) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::Vibrance {
                    vibrance: 28.0,
                    saturation: 14.0,
                    temperature: -38.0,
                    tint: 14.0,
                    use_legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(4) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::PhotoFilter {
                    color: [0.08, 0.78, 0.96],
                    density: 0.35,
                    preserve_luminosity: true,
                });
            }
        }
        ColorPreset::NoirBw => {
            if let Some(l) = doc.layers.get_mut(1) {
                l.visible = false;
            }
            if let Some(l) = doc.layers.get_mut(2) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BrightnessContrast {
                    brightness: 8.0,
                    contrast: 42.0,
                    legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(4) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BlackWhite {
                    weights: [0.45, 0.65, 0.35, 0.55, 0.25, 0.75],
                    tint: None,
                });
            }
        }
        ColorPreset::RetroSepia => {
            if let Some(l) = doc.layers.get_mut(1) {
                l.visible = true;
                l.opacity = 0.25;
            }
            if let Some(l) = doc.layers.get_mut(2) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BrightnessContrast {
                    brightness: 4.0,
                    contrast: 18.0,
                    legacy: false,
                });
            }
            if let Some(l) = doc.layers.get_mut(4) {
                l.visible = true;
                l.content = LayerContent::Adjustment(Adjustment::BlackWhite {
                    weights: [0.42, 0.60, 0.40, 0.50, 0.28, 0.62],
                    tint: Some([0.78, 0.58, 0.34]),
                });
            }
        }
    }
}

/// Encode the composited image as PNG bytes.
pub fn encode_png(buf: &Buffer) -> Result<Vec<u8>, String> {
    let rgba8 = buf.to_rgba8();
    let img = RgbaImage::from_raw(rgba8.width, rgba8.height, rgba8.pixels)
        .ok_or_else(|| "invalid RGBA buffer dimensions".to_string())?;
    let mut out = Cursor::new(Vec::new());
    img.write_to(&mut out, ImageFormat::Png).map_err(|e| e.to_string())?;
    Ok(out.into_inner())
}

/// Encode the composited image as JPEG bytes.
pub fn encode_jpeg(buf: &Buffer) -> Result<Vec<u8>, String> {
    let flat = buf.over_background([1.0, 1.0, 1.0]);
    let rgba8 = flat.to_rgba8();
    let img = RgbaImage::from_raw(rgba8.width, rgba8.height, rgba8.pixels)
        .ok_or_else(|| "invalid RGBA buffer dimensions".to_string())?;
    let rgb = image::DynamicImage::ImageRgba8(img).to_rgb8();
    let mut out = Cursor::new(Vec::new());
    rgb.write_to(&mut out, ImageFormat::Jpeg).map_err(|e| e.to_string())?;
    Ok(out.into_inner())
}

/// Export the current PhotoCraft multi-layer document as an authentic Adobe Photoshop `.PSD` file
/// using `craft-psd` (Header + per-layer raster records + RLE-compressed merged composite)!
pub fn export_psd_bytes(doc: &Document) -> Result<Vec<u8>, String> {
    let w = doc.size.width;
    let h = doc.size.height;
    let rect = Rect::from_xywh(0, 0, w, h);
    let merged = compose_render(doc, rect).over_background([1.0, 1.0, 1.0]).to_rgba8();
    let n = (w as usize) * (h as usize);

    // Split merged RGBA8 into 3 planar RGB channels concatenated (R, then G, then B) for PSD ImageData.
    let mut planar = vec![0u8; n * 3];
    for i in 0..n {
        planar[i] = merged.pixels[i * 4];
        planar[n + i] = merged.pixels[i * 4 + 1];
        planar[2 * n + i] = merged.pixels[i * 4 + 2];
    }

    let header = Header::new(Version::Psd, w, h, 3, 8, PsdMode::Rgb);
    let image_data = ImageData::encode(Compression::Rle, &planar, &header)
        .or_else(|_| ImageData::encode(Compression::Raw, &planar, &header))
        .map_err(|e| e.to_string())?;

    // Build genuine PSD layer records for each raster layer in bottom-to-top order.
    let mut records = Vec::new();
    for layer in &*doc.layers {
        let LayerContent::Raster(surf) = &layer.content else {
            continue;
        };
        let raw = surf.read_region(rect);
        let mut ch_a = vec![0u8; n];
        let mut ch_r = vec![0u8; n];
        let mut ch_g = vec![0u8; n];
        let mut ch_b = vec![0u8; n];
        for (i, px) in raw.chunks_exact(4).enumerate().take(n) {
            ch_r[i] = (px[0].clamp(0.0, 1.0) * 255.0 + 0.5) as u8;
            ch_g[i] = (px[1].clamp(0.0, 1.0) * 255.0 + 0.5) as u8;
            ch_b[i] = (px[2].clamp(0.0, 1.0) * 255.0 + 0.5) as u8;
            ch_a[i] = (px[3].clamp(0.0, 1.0) * 255.0 + 0.5) as u8;
        }
        let channels = vec![
            ChannelData::encode(-1, Compression::Rle, &ch_a, w as usize, h as usize, 8, Version::Psd)
                .unwrap_or_else(|_| ChannelData::new(-1, Some(Compression::Raw), ch_a)),
            ChannelData::encode(0, Compression::Rle, &ch_r, w as usize, h as usize, 8, Version::Psd)
                .unwrap_or_else(|_| ChannelData::new(0, Some(Compression::Raw), ch_r)),
            ChannelData::encode(1, Compression::Rle, &ch_g, w as usize, h as usize, 8, Version::Psd)
                .unwrap_or_else(|_| ChannelData::new(1, Some(Compression::Raw), ch_g)),
            ChannelData::encode(2, Compression::Rle, &ch_b, w as usize, h as usize, 8, Version::Psd)
                .unwrap_or_else(|_| ChannelData::new(2, Some(Compression::Raw), ch_b)),
        ];
        let mut flags = LayerFlags(0);
        if !layer.visible {
            flags.0 |= LayerFlags::HIDDEN;
        }
        records.push(LayerRecord {
            rect: PsdRect {
                top: 0,
                left: 0,
                bottom: h as i32,
                right: w as i32,
            },
            channels,
            blend_mode: PsdBlend::Normal,
            opacity: (layer.opacity.clamp(0.0, 1.0) * 255.0).round() as u8,
            clipping: 0,
            flags,
            filler: 0,
            mask: MaskData::None,
            blending_ranges: BlendingRanges::full(3),
            name: layer.name.as_bytes().to_vec(),
            blocks: Vec::new(),
            extra_trailing: Vec::new(),
        });
    }

    let mut layer_info = LayerInfo {
        merged_alpha: false,
        layers: records,
        padding: None,
    };
    let _ = layer_info.pad_to(Version::Psd, 4);

    let file = PsdFile {
        header,
        color_mode_data: Vec::new(),
        resources: Vec::new(),
        layer_info: Some(layer_info),
        layer_info_placement: LayerInfoPlacement::Section,
        global_layer_mask: Some(GlobalLayerMask::default()),
        global_blocks: Vec::new(),
        layer_mask_trailing: Vec::new(),
        image_data,
        write_as_psb: false,
    };
    file.to_bytes().map_err(|e| e.to_string())
}
