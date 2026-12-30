//! A photo: its pixels in linear light, its settings, and how it is rendered and exported.

use std::sync::Arc;

use craft_bz_app::History;
use lightcraft_codecs as codecs;
use lightcraft_develop::{DevelopSettings, Mask, MaskShape, WbMode};
use lightcraft_geom::{Orientation, Point};
use lightcraft_pipeline::{self as pipeline, Downscale, OutputDepth, Overlay, PixelWindow, Quality, RenderRequest, Rendered, SourceInfo, StageCache};
use lightcraft_raster::resample::{Filter, resize};
use lightcraft_raster::{Rgb32f, par_rows};

/// The long edge of the copy that the screen is rendered from, and of the one used while a slider moves.
const PREVIEW: usize = 1100;
const DRAFT: usize = 420;
/// Larger pictures are reduced when they are opened (a 24 MP photo needs 290 MB as linear floats).
const LARGEST: usize = 6000;

pub struct Thumb {
    of: DevelopSettings,
    pub w: usize,
    pub h: usize,
    pub rgba: Vec<u8>,
}

pub struct Photo {
    pub name: String,
    pub src: Arc<Rgb32f>,
    pub info: SourceInfo,
    pub s: DevelopSettings,
    /// The settings right after opening.
    pub start: DevelopSettings,
    pub stars: u8,
    pub history: History<DevelopSettings>,
    pub thumb: Option<Thumb>,
    small: Vec<Arc<Rgb32f>>,
    cache: StageCache,
}

fn flat(px: &[[u8; 4]]) -> Vec<u8> {
    px.as_flattened().to_vec()
}

impl Photo {
    pub fn from_linear(name: &str, src: Rgb32f, info: SourceInfo) -> Self {
        let (w, h) = (src.width, src.height);
        let start = if info.raw { DevelopSettings::for_raw(info.as_shot_temp, info.as_shot_tint) } else { DevelopSettings::default() };
        let src = Arc::new(src);
        let small = [PREVIEW, DRAFT]
            .map(|edge| {
                let k = edge as f64 / w.max(h) as f64;
                if k >= 1.0 { src.clone() } else { Arc::new(resize(&src, (w as f64 * k).round() as usize, (h as f64 * k).round() as usize, Filter::Mitchell)) }
            })
            .to_vec();
        Self { name: name.into(), src, info, s: start.clone(), start, stars: 0, history: History::new(60), thumb: None, small, cache: StageCache::default() }
    }

    /// JPEG, PNG, TIFF, WebP, GIF, BMP, PSD, or a camera raw file.
    pub fn open(name: &str, bytes: &[u8]) -> Result<Self, String> {
        if lightcraft_raw::probe(bytes).is_some_and(lightcraft_raw::is_supported) {
            let (img, info) = develop_raw(bytes)?;
            return Ok(Self::from_linear(name, img, info));
        }
        let opts = codecs::DecodeOptions::fit(LARGEST as u32, LARGEST as u32);
        let d = codecs::decode(bytes, opts).map_err(|e| e.to_string())?;
        let turn = Orientation::from_exif(d.orientation);
        let img = d.into_working().into_oriented(turn);
        Ok(Self::from_linear(name, img, SourceInfo::default()))
    }

    pub fn size(&self) -> (usize, usize) {
        (self.src.width, self.src.height)
    }

    /// The size of the picture after crop and rotation, in pixels of the original.
    pub fn page(&self, cropped: bool) -> (f64, f64) {
        let (w, h) = self.size();
        if cropped {
            return pipeline::native_output_size(w, h, &self.s);
        }
        let turned = self.s.orientation.swaps_axes();
        if turned { (h as f64, w as f64) } else { (w as f64, h as f64) }
    }

    fn info_for(&self, copy: &Rgb32f) -> SourceInfo {
        let mut info = self.info.clone();
        if copy.width != self.src.width {
            (info.native_long, info.native_size) = (Some(self.src.width.max(self.src.height)), Some(self.size()));
        }
        info
    }

    /// Render for the screen: `w` x `h` is the size of the whole picture there, `window` the part that is seen.
    pub fn preview(&self, s: &DevelopSettings, w: usize, h: usize, window: Option<PixelWindow>, draft: bool, cropped: bool, overlay: Overlay) -> Rendered {
        let copy = if draft {
            &self.small[1]
        } else if w.max(h) <= self.small[0].width.max(self.small[0].height) {
            &self.small[0]
        } else {
            &self.src
        };
        let edge = if draft { DRAFT } else { usize::MAX };
        let req = RenderRequest {
            quality: if draft { Quality::Draft } else { Quality::Full },
            apply_crop: cropped,
            overlay,
            window: if draft { None } else { window },
            ..RenderRequest::fit(w.min(edge), h.min(edge))
        };
        pipeline::render_cached(copy, &self.info_for(copy), s, &req, &self.cache)
    }

    pub fn render_thumb(&mut self, edge: usize) {
        if self.thumb.as_ref().is_some_and(|t| t.of == self.s) {
            return;
        }
        let r = pipeline::render(&self.small[1], &self.info_for(&self.small[1]), &self.s, &RenderRequest::fit(edge, edge));
        self.thumb = Some(Thumb { of: self.s.clone(), w: r.image.width, h: r.image.height, rgba: flat(&r.image.data) });
    }

    /// The finished picture at full size.
    pub fn full(&self, depth: OutputDepth) -> Rendered {
        let (w, h) = self.page(true);
        let req = RenderRequest::exact(w.round().max(1.0) as usize, h.round().max(1.0) as usize);
        pipeline::render(&self.src, &self.info, &self.s, &RenderRequest { depth, downscale: Downscale::Sharp, ..req })
    }

    pub fn export(&self, ext: &str) -> Result<Vec<u8>, String> {
        let meta = codecs::EncodeMeta { icc: None, exif: None, xmp: None, ppi: Some(300) };
        match ext {
            "jpg" | "jpeg" | "png" => {
                let r = self.full(OutputDepth::U8).image;
                let (width, height) = (r.width as u32, r.height as u32);
                let rgb: Vec<u8> = r.data.iter().flat_map(|p| [p[0], p[1], p[2]]).collect();
                let img = codecs::EncodeImage { width, height, channels: 3, samples: codecs::Samples::U8(&rgb) };
                if ext == "png" { codecs::encode_png(&img, &meta) } else { codecs::encode_jpeg(&img, 92, codecs::ChromaSubsampling::S444, &meta) }.map_err(|e| e.to_string())
            }
            "tif" | "tiff" => {
                let deep = self.full(OutputDepth::U16).deep.ok_or("no 16-bit picture")?;
                let pipeline::DeepSamples::U16(px) = &deep.samples else { return Err("no 16-bit samples".into()) };
                let img = codecs::EncodeImage { width: deep.width as u32, height: deep.height as u32, channels: 3, samples: codecs::Samples::U16(px) };
                codecs::encode_tiff(&img, codecs::TiffCompression::Deflate, &meta).map_err(|e| e.to_string())
            }
            "json" => serde_json::to_vec_pretty(&self.s.to_json()).map_err(|e| e.to_string()),
            _ => Err(format!("unknown format .{ext}")),
        }
    }

    // ---- edits -----------------------------------------------------------------------------------

    /// Keep an undo step, then change the settings.
    pub fn edit(&mut self, f: impl FnOnce(&mut DevelopSettings)) {
        self.history.keep(self.s.clone());
        f(&mut self.s);
    }

    pub fn auto(&mut self) {
        let d = pipeline::auto::auto_fix(&self.small[1], &self.info_for(&self.small[1]), &self.s);
        self.edit(|s| *s = d);
    }

    pub fn auto_white(&mut self) {
        let (t, tint) = pipeline::auto::auto_wb(&self.small[1], &self.info);
        self.edit(|s| (s.wb.mode, s.wb.temp, s.wb.tint) = (WbMode::Auto, t.clamp(2000.0, 50000.0), tint.clamp(-150.0, 150.0)));
    }

    /// Black and white, with every color as bright as suits the photo.
    pub fn auto_gray(&mut self) {
        let m = pipeline::auto::auto_bw_mix(&self.small[1], &self.info_for(&self.small[1]), &self.s);
        self.edit(|s| {
            s.treatment = lightcraft_develop::Treatment::Bw;
            for (band, v) in BANDS.iter().zip(m) {
                lightcraft_develop::controls::set(s, &format!("bw.{band}"), v);
            }
        });
    }

    pub fn turn(&mut self, by: Orientation) {
        self.edit(|s| {
            s.orientation = s.orientation.then(by);
            s.crop.geometry.rect = by.map_norm_rect(s.crop.geometry.rect);
            let quarter = by.swaps_axes();
            if let (true, Some((w, h))) = (quarter, s.crop.aspect) {
                s.crop.aspect = Some((h, w));
            }
            let map = |p: &mut Point| (p.x, p.y) = by.map(p.x, p.y, 1.0, 1.0);
            for m in &mut s.masks {
                for c in &mut m.components {
                    match &mut c.shape {
                        MaskShape::Linear { start, end } => {
                            map(start);
                            map(end);
                        }
                        MaskShape::Radial { center, angle, .. } => {
                            map(center);
                            *angle += if quarter { 90.0 } else { 0.0 };
                        }
                        MaskShape::Brush { strokes } => strokes.iter_mut().flat_map(|k| &mut k.points).for_each(map),
                        _ => {}
                    }
                }
            }
            s.spots.iter_mut().flat_map(|k| &mut k.points).for_each(map);
        });
    }

    pub fn add_mask(&mut self, name: &str, shape: MaskShape) -> u32 {
        let id = self.s.masks.iter().map(|m| m.id).max().unwrap_or(0) + 1;
        let part = lightcraft_develop::MaskComponent { name: None, op: Default::default(), invert: false, shape };
        let mut m = Mask { id, name: format!("{name} {id}"), visible: true, on_photo: true, components: vec![part], ..Default::default() };
        m.adjust.exposure = 0.6;
        self.edit(|s| s.masks.push(m));
        id
    }

    pub fn mask(&mut self, id: u32) -> Option<&mut Mask> {
        self.s.masks.iter_mut().find(|m| m.id == id)
    }
}

pub const BANDS: [&str; 8] = ["red", "orange", "yellow", "green", "aqua", "blue", "purple", "magenta"];

/// From the samples of the sensor to linear light, in the way of LightCraft's own loader: white balance and
/// demosaic, highlights within the sensor's range, then the color matrices of the file.
fn develop_raw(bytes: &[u8]) -> Result<(Rgb32f, SourceInfo), String> {
    let mut raw = lightcraft_raw::decode(bytes).map_err(|e| e.to_string())?;
    let white = lightcraft_raw::color::as_shot_white_xy(&raw);
    let t = lightcraft_raw::color::camera_transform(&raw, white);
    let (mut img, _) = raw.take_develop_balanced_masked(lightcraft_raw::Method::Ahd, t.wb, 0.99).map_err(|e| e.to_string())?;
    let m = t.matrix.to_f32();
    let gain = 2f32.powf(t.baseline_exposure as f32);
    // a channel that is clipped at the sensor stays white after the balance
    let top = t.wb.iter().copied().fold(f32::MAX, f32::min);
    let w = img.width.max(1);
    par_rows(&mut img.data, w, |_, row| {
        for p in row {
            let c: [f32; 3] = std::array::from_fn(|i| (p[i] * t.wb[i]).min(top.max(1.0)));
            *p = std::array::from_fn(|i| ((m[i][0] * c[0] + m[i][1] * c[1] + m[i][2] * c[2]) * gain).max(0.0));
        }
    });
    let img = if w.max(img.height) > LARGEST {
        let k = LARGEST as f64 / w.max(img.height) as f64;
        resize(&img, (w as f64 * k) as usize, (img.height as f64 * k) as usize, Filter::Mitchell)
    } else {
        img
    };
    let (temp, tint) = lightcraft_color::cct::xy_to_temp_tint(white);
    let own = !t.matrix_is_fallback;
    let tags = lightcraft_raw::ColorData { profile: Default::default(), ..raw.color.clone() };
    let info = SourceInfo {
        raw: true,
        as_shot_temp: if own { temp.round() } else { 6500.0 },
        as_shot_tint: if own { tint.round() } else { 0.0 },
        relative_wb: !own,
        camera_color: own.then(|| Arc::new(pipeline::CameraColor { tags, developed_for: white })),
        ..Default::default()
    };
    Ok((img.into_oriented(raw.orientation), info))
}

/// A DNG of what a camera would have recorded of this photo; the self-test opens it again.
pub fn as_dng(photo: &Photo) -> Result<Vec<u8>, String> {
    use lightcraft_raw::{BlackLevel, Cfa, ColorData, RawData, RawFormat, RawImage, Rect, dngwrite};
    let img = &photo.small[1];
    let (w, h) = (img.width & !1, img.height & !1);
    let to_srgb = lightcraft_color::REC2020.to_space(&lightcraft_color::SRGB).to_f32();
    let mut data = vec![0u16; w * h];
    for (i, v) in data.iter_mut().enumerate() {
        let (x, y) = (i % w, i / w);
        let p = img.get(x, y);
        let c = (x % 2) + (y % 2);
        let light = to_srgb[c].iter().zip(p).map(|(k, v)| k * v).sum::<f32>() * [0.5, 1.0, 0.7][c];
        *v = (64.0 + light.clamp(0.0, 1.0) * 4031.0) as u16;
    }
    let color = ColorData {
        illuminant: [21, 0],
        // XYZ to a camera that sees like sRGB through its own white balance
        color_matrix: [Some(lightcraft_color::Mat3([[1.62, -0.77, -0.25], [-0.97, 1.88, 0.04], [0.04, -0.14, 0.74]])), None],
        as_shot_neutral: Some([0.5, 1.0, 0.7]),
        ..Default::default()
    };
    let raw = RawImage {
        format: RawFormat::Dng,
        width: w,
        height: h,
        cpp: 1,
        data: RawData::U16(data),
        cfa: Some(Cfa::bayer("RGGB").ok_or("no Bayer pattern")?),
        bits: 12,
        black: BlackLevel::uniform(64.0),
        white: vec![4095.0],
        active_area: Rect::new(0, 0, w, h),
        crop: Rect::new(0, 0, w, h),
        orientation: Orientation::Normal,
        color,
        wb_multipliers: None,
        linearized: false,
        opcodes: Default::default(),
        metadata: Default::default(),
        lens_metadata: Default::default(),
        pixel_aspect: 1.0,
    };
    dngwrite::write_dng(&raw, &Default::default()).map_err(|e| e.to_string())
}

pub fn pixels(r: &Rendered) -> Vec<u8> {
    flat(&r.image.data)
}
