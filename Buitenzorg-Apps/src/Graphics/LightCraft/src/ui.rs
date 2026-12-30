//! The work area, the panel and the commands of LightCraft.

use craft_bz_app::{
    CraftPalette, Craft, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, View, Cmd, big, bz_win, group, save_document, stack,
};
use lightcraft_color::spline::MonotoneCurve;
use lightcraft_develop::{self as develop, BrushStroke, DevelopSettings, LocalAdjustments, MaskShape, Spot, Treatment, WbMode, controls};
use lightcraft_geom::{Affine, Orientation, Point, crop_fit_angle};
use lightcraft_pipeline::{self as pipeline, MaskView, Overlay, PixelWindow};
use lightcraft_raster::Histogram;

use crate::photo::{BANDS, Photo, pixels};
use crate::presets;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Light,
    Color,
    Curve,
    Mixer,
    Grading,
    Effects,
    Detail,
    Geometry,
    Masks,
    Presets,
}

pub const SECTIONS: [(Section, &str, &str); 10] = [
    (Section::Light, "Cahaya", "Light"),
    (Section::Color, "Warna", "Color"),
    (Section::Curve, "Kurva", "Curve"),
    (Section::Mixer, "HSL", "HSL"),
    (Section::Grading, "Grading", "Grading"),
    (Section::Effects, "Efek", "Effects"),
    (Section::Detail, "Detail", "Detail"),
    (Section::Geometry, "Bingkai", "Frame"),
    (Section::Masks, "Masker", "Masks"),
    (Section::Presets, "Preset", "Presets"),
];

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tool {
    Hand,
    Crop,
    Linear,
    Radial,
    Brush,
    ColorRange,
    Heal,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Compare {
    Off,
    Before,
    Split,
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Act {
    Photo(usize),
    Section(Section),
    Tool(Tool),
    Auto,
    Reset,
    Gray,
    White(WbMode),
    Copy,
    Paste,
    Preset(usize),
    PresetGroup(usize),
    Export(&'static str),
    Compare(Compare),
    Clipping,
    Strip,
    Zoom(f64),
    Fit,
    Turn(bool),
    Flip(bool),
    Aspect(Option<(u32, u32)>),
    Band(usize),
    Range(usize),
    Channel(usize),
    DropPoint,
    Mask(u32),
    MaskSeen(u32),
    MaskInvert,
    DropMask,
    Luminance,
    DropSpots,
    Overlay,
    Stars(usize, u8),
}

/// What the picture on the screen was made from.
#[derive(Clone, PartialEq)]
struct Key {
    photo: usize,
    s: DevelopSettings,
    full: (usize, usize),
    window: Option<PixelWindow>,
    draft: bool,
    cropped: bool,
    overlay: Overlay,
}

struct Shown {
    key: Key,
    w: usize,
    h: usize,
    rgba: Vec<u8>,
}

#[derive(Clone, Copy)]
enum Grab {
    Pan(i32, i32),
    CropMove(Point, lightcraft_geom::Rect),
    /// Which sides follow the pointer.
    CropEdge(i8, i8),
    Linear(u32),
    Radial(u32, Point),
    Stroke(u32),
    Split,
}

pub struct LightCraft {
    pub photos: Vec<Photo>,
    pub cur: usize,
    pub section: Section,
    pub tool: Tool,
    pub mask: Option<u32>,
    pub compare: Compare,
    pub view: View,
    band: usize,
    range: usize,
    channel: usize,
    point: Option<usize>,
    preset_group: usize,
    /// The preset in use, its strength in percent, and the settings it was put on.
    preset: Option<(usize, f64, DevelopSettings)>,
    clipboard: Option<DevelopSettings>,
    clipping: bool,
    overlay: bool,
    strip: bool,
    split: f64,
    brush: (f64, f64, bool),
    shown: Vec<Shown>,
    histogram: Option<Histogram>,
    /// A slider or pad is moving since then: render drafts.
    live: Option<u64>,
    grab: Option<Grab>,
    render_ms: u64,
    news: Option<String>,
}

fn label(id: &str, lang: Lang) -> String {
    let en = controls::find(id).map_or(id, |c| c.label);
    if lang.is_en() {
        return en.into();
    }
    let last = id.rsplit('.').next().unwrap_or(id);
    match last {
        "exposure" => "Pajanan",
        "contrast" => "Kontras",
        "highlights" => "Sorotan",
        "shadows" => "Bayangan",
        "whites" => "Putih",
        "blacks" => "Hitam",
        "lights" => "Terang",
        "darks" => "Gelap",
        "temp" => "Suhu warna",
        "tint" => "Hijau - ungu",
        "vibrance" => "Vibransi",
        "saturation" => "Saturasi",
        "texture" => "Tekstur",
        "clarity" => "Kejernihan",
        "dehaze" => "Hapus kabut",
        "amount" if id.starts_with("vig") => "Vinyet",
        "amount" => "Bintik film",
        "midpoint" => "Titik tengah vinyet",
        "size" => "Ukuran bintik",
        "sharpenAmount" => "Penajaman",
        "sharpenRadius" => "Radius",
        "sharpenDetail" => "Detail halus",
        "sharpenMasking" => "Hanya di tepi",
        "nrLuminance" => "Reduksi derau",
        "nrColor" => "Reduksi derau warna",
        "defringeAmount" => "Hapus tepi ungu",
        "blending" => "Perpaduan",
        "balance" => "Keseimbangan",
        "lum" => "Kecerahan",
        "hue" => "Rona",
        "sat" => "Saturasi",
        "vertical" => "Perspektif tegak",
        "horizontal" => "Perspektif datar",
        "scale" => "Skala",
        "distortion" => "Distorsi lensa",
        "refineSaturation" => "Jaga saturasi",
        _ => en,
    }
    .into()
}

/// The sliders of a mask: id, names, range, and where the value is.
type Local = (&'static str, &'static str, &'static str, f64, fn(&mut LocalAdjustments) -> &mut f64);
const LOCALS: [Local; 11] = [
    ("mask.exposure", "Pajanan", "Exposure", 4.0, |a| &mut a.exposure),
    ("mask.contrast", "Kontras", "Contrast", 100.0, |a| &mut a.contrast),
    ("mask.highlights", "Sorotan", "Highlights", 100.0, |a| &mut a.highlights),
    ("mask.shadows", "Bayangan", "Shadows", 100.0, |a| &mut a.shadows),
    ("mask.temp", "Suhu warna", "Temp", 100.0, |a| &mut a.temp),
    ("mask.saturation", "Saturasi", "Saturation", 100.0, |a| &mut a.saturation),
    ("mask.clarity", "Kejernihan", "Clarity", 100.0, |a| &mut a.clarity),
    ("mask.dehaze", "Hapus kabut", "Dehaze", 100.0, |a| &mut a.dehaze),
    ("mask.texture", "Tekstur", "Texture", 100.0, |a| &mut a.texture),
    ("mask.sharpness", "Ketajaman", "Sharpness", 100.0, |a| &mut a.sharpness),
    ("mask.tint", "Hijau - ungu", "Tint", 100.0, |a| &mut a.tint),
];

const RANGES: [(&str, &str, &str); 4] = [("shadows", "Bayangan", "Shadows"), ("midtones", "Tengah", "Midtones"), ("highlights", "Sorotan", "Highlights"), ("global", "Semua", "Global")];
const CHANNELS: [(&str, [u8; 3]); 4] = [("master", [150, 156, 168]), ("red", [239, 68, 68]), ("green", [34, 197, 94]), ("blue", [59, 130, 246])];
const BAND_COLORS: [[u8; 3]; 8] = [[228, 62, 62], [240, 140, 50], [232, 204, 50], [80, 180, 70], [60, 190, 190], [66, 110, 224], [140, 84, 210], [214, 70, 160]];
pub const ASPECTS: [(&str, Option<(u32, u32)>); 5] = [("Bebas", None), ("1:1", Some((1, 1))), ("4:5", Some((4, 5))), ("3:2", Some((3, 2))), ("16:9", Some((16, 9)))];

fn curve_of(s: &mut DevelopSettings, ch: usize) -> &mut Vec<Point> {
    match ch {
        1 => &mut s.curve.red,
        2 => &mut s.curve.green,
        3 => &mut s.curve.blue,
        _ => &mut s.curve.master,
    }
}

impl LightCraft {
    pub fn photo(&self) -> &Photo {
        &self.photos[self.cur]
    }

    pub fn photo_mut(&mut self) -> &mut Photo {
        &mut self.photos[self.cur]
    }

    fn cropped(&self) -> bool {
        self.tool != Tool::Crop
    }

    fn overlay_now(&self) -> Overlay {
        match self.mask {
            Some(id) if self.overlay && self.section == Section::Masks => Overlay::Mask { id: id as u16, view: MaskView::Color, color: [230, 40, 60], opacity: 45 },
            _ if self.clipping => Overlay::ClipWarnings { shadows: true, highlights: true },
            _ => Overlay::None,
        }
    }

    fn fit(&mut self) {
        self.view.page = self.photo().page(self.cropped());
        self.view.fit();
    }

    /// The picture for these settings, from the cache when it is there.
    fn picture(&mut self, before: bool) -> usize {
        let page = self.view.page_rect();
        let area = self.view.area;
        let full = (page.w.max(1) as usize, page.h.max(1) as usize);
        let draft = self.live.is_some();
        // zoomed in: only what can be seen
        let window = (page.w > area.w || page.h > area.h).then(|| {
            let (x0, y0) = ((area.x - page.x).max(0), (area.y - page.y).max(0));
            let (x1, y1) = ((area.x + area.w - page.x).min(page.w), (area.y + area.h - page.y).min(page.h));
            PixelWindow { x: x0 as usize, y: y0 as usize, w: (x1 - x0).max(1) as usize, h: (y1 - y0).max(1) as usize }
        });
        let window = if draft { None } else { window };
        let s = if before { pipeline::before_settings(&self.photo().s) } else { self.photo().s.clone() };
        let overlay = if before { Overlay::None } else { self.overlay_now() };
        let key = Key { photo: self.cur, s, full, window, draft: draft && !before, cropped: self.cropped(), overlay };
        if let Some(i) = self.shown.iter().position(|x| x.key == key) {
            return i;
        }
        let t0 = bz_win::now_ms();
        let r = self.photo().preview(&key.s, full.0, full.1, window, key.draft, key.cropped, overlay);
        self.render_ms = bz_win::now_ms() - t0;
        if !before {
            self.histogram = Some(r.histogram.clone());
        }
        if !key.draft {
            self.news = Some(format!("RENDERED {}x{} in {} ms", r.image.width, r.image.height, self.render_ms));
        }
        if self.shown.len() > 3 {
            self.shown.remove(0);
        }
        self.shown.push(Shown { w: r.image.width, h: r.image.height, rgba: pixels(&r), key });
        self.shown.len() - 1
    }

    fn draw_picture(&mut self, ui: &mut Ui<'_, Act>, before: bool, clip: Rect) {
        let i = self.picture(before);
        let page = self.view.page_rect();
        let p = &self.shown[i];
        let r = match p.key.window {
            Some(w) => Rect::new(page.x + w.x as i32, page.y + w.y as i32, p.w as i32, p.h as i32),
            None => page,
        };
        ui.image(r, p.w, p.h, &p.rgba, clip);
    }

    /// The frame of the crop on the screen: a transform from its own upright space (0 to 1) to the screen.
    fn crop_map(&self) -> impl Fn(Point) -> (f64, f64) + use<> {
        let v = self.view;
        let turn = Affine::rotate_about(self.photo().s.crop.geometry.angle.to_radians(), Point::new(v.page.0 / 2.0, v.page.1 / 2.0));
        move |p| {
            let q = turn.apply(Point::new(p.x * v.page.0, p.y * v.page.1));
            v.to_screen(q.x, q.y)
        }
    }

    fn crop_at(&self, x: i32, y: i32) -> Point {
        let v = self.view;
        let (px, py) = v.to_page(x, y);
        let q = Affine::rotate_about(-self.photo().s.crop.geometry.angle.to_radians(), Point::new(v.page.0 / 2.0, v.page.1 / 2.0)).apply(Point::new(px, py));
        Point::new(q.x / v.page.0, q.y / v.page.1)
    }

    /// The place on the photo that masks are drawn in.
    fn mask_at(&self, x: i32, y: i32) -> Point {
        let (px, py) = self.view.to_page(x, y);
        let p = self.photo();
        let f = pipeline::frame_for(&p.src, &p.info, &p.s, self.cropped());
        let n = f.out_to_norm(1000, 1000).apply(Point::new(px / self.view.page.0 * 1000.0, py / self.view.page.1 * 1000.0));
        f.for_mask(true).norm_to_mask(n)
    }

    fn mask_screen(&self) -> impl Fn(Point) -> Option<(f64, f64)> + use<> {
        let p = self.photo();
        let f = pipeline::frame_for(&p.src, &p.info, &p.s, self.cropped());
        let to = f.for_mask(true).mask_to_out(1000, 1000);
        let v = self.view;
        move |q| to(q).map(|o| v.to_screen(o.x / 1000.0 * v.page.0, o.y / 1000.0 * v.page.1))
    }

    fn draw_crop(&self, ui: &mut Ui<'_, Act>, clip: Rect) {
        let r = self.photo().s.crop.geometry.rect;
        let to = self.crop_map();
        let at = |fx: f64, fy: f64| to(Point::new(r.x0 + fx * r.width(), r.y0 + fy * r.height()));
        let light = [255, 255, 255];
        // what is cut off is dimmed
        let page = self.view.page_rect();
        for y in page.y.max(clip.y)..(page.y + page.h).min(clip.y + clip.h) {
            for x in page.x.max(clip.x)..(page.x + page.w).min(clip.x + clip.w) {
                let p = self.crop_at(x, y);
                if p.x < r.x0 || p.x > r.x1 || p.y < r.y0 || p.y > r.y1 {
                    ui.fb.fill_rect_alpha(x, y, 1, 1, [8, 10, 14], 150);
                }
            }
        }
        for i in 1..3 {
            let t = i as f64 / 3.0;
            ui.line(at(t, 0.0), at(t, 1.0), 0.6, [210, 214, 220], clip);
            ui.line(at(0.0, t), at(1.0, t), 0.6, [210, 214, 220], clip);
        }
        let c = [at(0.0, 0.0), at(1.0, 0.0), at(1.0, 1.0), at(0.0, 1.0)];
        for i in 0..4 {
            ui.line(c[i], c[(i + 1) % 4], 2.0, light, clip);
            let mid = ((c[i].0 + c[(i + 1) % 4].0) / 2.0, (c[i].1 + c[(i + 1) % 4].1) / 2.0);
            ui.handle(c[i].0, c[i].1, ui.pal.accent, clip);
            ui.handle(mid.0, mid.1, ui.pal.accent, clip);
        }
    }

    fn draw_mask(&self, ui: &mut Ui<'_, Act>, clip: Rect) {
        let Some(m) = self.mask.and_then(|id| self.photo().s.masks.iter().find(|m| m.id == id)) else { return };
        let to = self.mask_screen();
        let col = ui.pal.accent;
        for c in &m.components {
            match &c.shape {
                MaskShape::Linear { start, end } => {
                    if let (Some(a), Some(b)) = (to(*start), to(*end)) {
                        ui.line(a, b, 1.4, col, clip);
                        let (dx, dy) = (b.0 - a.0, b.1 - a.1);
                        let k = 60.0 / (dx * dx + dy * dy).sqrt().max(1.0);
                        for p in [a, b] {
                            ui.line((p.0 - dy * k, p.1 + dx * k), (p.0 + dy * k, p.1 - dx * k), 1.4, [255, 255, 255], clip);
                            ui.handle(p.0, p.1, col, clip);
                        }
                    }
                }
                MaskShape::Radial { center, rx, ry, angle, .. } => {
                    let (w, h) = self.photo().size();
                    let (w, h) = if self.photo().s.orientation.swaps_axes() { (h, w) } else { (w, h) };
                    let long = w.max(h) as f64;
                    let ring: Vec<(f64, f64)> = (0..=48)
                        .filter_map(|i| {
                            let a = i as f64 / 48.0 * std::f64::consts::TAU;
                            let (sin, cos) = angle.to_radians().sin_cos();
                            let (x, y) = (rx * a.cos(), ry * a.sin());
                            to(Point::new(center.x + (x * cos - y * sin) * long / w as f64, center.y + (x * sin + y * cos) * long / h as f64))
                        })
                        .collect();
                    ui.polyline(&ring, 1.6, [255, 255, 255], clip);
                    if let Some(c) = to(*center) {
                        ui.handle(c.0, c.1, col, clip);
                    }
                }
                _ => {}
            }
        }
    }

    fn draw_strip(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        let pal = ui.pal;
        ui.fb.fill_rect(r.x, r.y, r.w, r.h, pal.bar);
        ui.fb.fill_rect(r.x, r.y, r.w, 1, pal.border);
        let (h, gap) = (r.h - 12, 8);
        let w = h * 3 / 2;
        let mut x = r.x + gap;
        for i in 0..self.photos.len() {
            if x + w > r.x + r.w {
                break;
            }
            if self.live.is_none() || self.photos[i].thumb.is_none() {
                self.photos[i].render_thumb(150);
            }
            let cell = Rect::new(x, r.y + 6, w, h);
            let on = i == self.cur;
            ui.fb.fill_round_rect(cell.x - 2, cell.y - 2, cell.w + 4, cell.h + 4, 5, if on { pal.accent } else { pal.border }, None);
            ui.fb.fill_rect(cell.x, cell.y, cell.w, cell.h, pal.desk);
            if let Some(t) = &self.photos[i].thumb {
                let k = (cell.w as f64 / t.w as f64).min(cell.h as f64 / t.h as f64);
                let (tw, th) = ((t.w as f64 * k) as i32, (t.h as f64 * k) as i32);
                ui.image(Rect::new(cell.x + (cell.w - tw) / 2, cell.y + (cell.h - th) / 2, tw, th), t.w, t.h, &t.rgba, cell);
            }
            ui.hit(cell, Act::Photo(i));
            // stars, along the bottom of the picture
            let step = ui.px(9.0).min(w / 6);
            ui.fb.fill_rect_alpha(cell.x, cell.y + cell.h - step - 2, step * 5 + 4, step + 2, [0, 0, 0], 120);
            for k in 0..5u8 {
                let c = Rect::new(cell.x + 2 + k as i32 * step, cell.y + cell.h - step - 1, step, step);
                let on = k < self.photos[i].stars;
                star(ui, c, if on { [250, 204, 21] } else { [130, 136, 148] });
                ui.hit(c, Act::Stars(i, if self.photos[i].stars == k + 1 { k } else { k + 1 }));
            }
            x += w + gap;
        }
    }

    // ---- panel -----------------------------------------------------------------------------------

    fn control(&self, p: &mut Panel<'_, '_, Act>, id: &str) {
        let Some(c) = controls::find(id) else { return };
        let value = match id {
            "wb.temp" | "wb.tint" => {
                let (t, tint) = pipeline::auto::current_wb(&self.photo().info, &self.photo().s);
                if id == "wb.temp" { t } else { tint }
            }
            _ => controls::get(&self.photo().s, id).unwrap_or(c.default),
        };
        let (range, default) = match id {
            // the whole range of a raw file is too coarse for a small slider
            "wb.temp" => ((2500.0, 12000.0), self.photo().info.as_shot_temp),
            "wb.tint" => ((-100.0, 100.0), self.photo().info.as_shot_tint),
            _ => ((c.min, c.max), controls::get(&self.photo().start, id).unwrap_or(c.default)),
        };
        p.slider(Slider { id, label: &label(id, p.ui.lang), value, range, default, digits: c.decimals as usize });
    }

    fn draw_histogram(&self, p: &mut Panel<'_, '_, Act>) {
        let Some(r) = p.room(if p.area.h > 460 { 62.0 } else { 44.0 }) else { return };
        let Some(h) = &self.histogram else { return };
        let bins = h.r.len();
        if bins == 0 {
            return;
        }
        // the ends hold everything that is clipped, and would flatten the rest
        let top = [&h.r, &h.g, &h.b].iter().flat_map(|c| &c[1..bins - 1]).copied().max().unwrap_or(1).max(1) as f32;
        let (w, bh) = (r.w - 8, r.h - 8);
        for x in 0..w {
            let i = x as usize * bins / w as usize;
            let v = [h.r[i], h.g[i], h.b[i]].map(|c| ((c as f32 / top).min(1.0).powf(0.7) * bh as f32) as i32);
            for y in 0..bh {
                let on = v.map(|v| bh - y <= v);
                if on.contains(&true) {
                    let c = std::array::from_fn(|k| if on[k] { 236 } else { if p.ui.dark { 44 } else { 120 } });
                    p.ui.fb.put_px(r.x + 4 + x, r.y + 4 + y, c);
                }
            }
        }
    }

    fn draw_curve(&self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let chips: Vec<_> = CHANNELS.iter().enumerate().map(|(i, _)| (["RGB", l.t("M", "R"), l.t("H", "G"), "B"][i].to_string(), self.channel == i, Cmd::App(Act::Channel(i)))).chain([(l.t("Hapus titik", "Drop point").to_string(), false, Cmd::App(Act::DropPoint))]).collect();
        p.chips(&chips);
        let Some(r) = p.pad("curve", if p.area.h > 460 { 150.0 } else { 110.0 }) else { return };
        let grid = p.ui.pal.border;
        for i in 1..4 {
            p.ui.fb.fill_rect(r.x + r.w * i / 4, r.y, 1, r.h, grid);
            p.ui.fb.fill_rect(r.x, r.y + r.h * i / 4, r.w, 1, grid);
        }
        let mut s = self.photo().s.clone();
        for (i, c) in CHANNELS.iter().enumerate().rev() {
            let pts: Vec<(f64, f64)> = curve_of(&mut s, i).iter().map(|q| (q.x, q.y)).collect();
            if i != self.channel && pts.is_empty() {
                continue;
            }
            let f = MonotoneCurve::new(if pts.is_empty() { &[(0.0, 0.0), (1.0, 1.0)] } else { &pts });
            let at = |x: f64, y: f64| (r.x as f64 + x * (r.w - 1) as f64, r.y as f64 + (1.0 - y) * (r.h - 1) as f64);
            let line: Vec<(f64, f64)> = (0..=40).map(|k| k as f64 / 40.0).map(|x| at(x, f.eval(x).clamp(0.0, 1.0))).collect();
            p.ui.polyline(&line, if i == self.channel { 2.0 } else { 1.0 }, c.1, r);
            if i == self.channel {
                for (k, q) in pts.iter().enumerate() {
                    let (x, y) = at(q.0, q.1);
                    let col = if self.point == Some(k) { p.ui.pal.accent } else { c.1 };
                    p.ui.handle(x, y, col, r);
                }
            }
        }
    }

    fn draw_wheel(&self, p: &mut Panel<'_, '_, Act>) {
        let Some(r) = p.pad("wheel", if p.area.h > 460 { 128.0 } else { 104.0 }) else { return };
        let (cx, cy, rad) = (r.x + r.w / 2, r.y + r.h / 2, r.h / 2 - 5);
        for y in -rad..=rad {
            for x in -rad..=rad {
                let d = ((x * x + y * y) as f64).sqrt() / rad as f64;
                if d <= 1.0 {
                    let hue = (-y as f64).atan2(x as f64).to_degrees().rem_euclid(360.0);
                    p.ui.fb.put_px(cx + x, cy + y, craft_hsv(hue, d, if p.ui.dark { 0.72 } else { 0.95 }));
                }
            }
        }
        let (name, _, _) = RANGES[self.range];
        let get = |k: &str| controls::get(&self.photo().s, &format!("grading.{name}.{k}")).unwrap_or(0.0);
        let (hue, sat) = (get("hue").to_radians(), get("sat") / 100.0);
        let at = (cx as f64 + hue.cos() * sat * rad as f64, cy as f64 - hue.sin() * sat * rad as f64);
        p.ui.line((cx as f64, cy as f64), at, 1.2, [255, 255, 255], r);
        p.ui.handle(at.0, at.1, [20, 24, 32], r);
    }

    fn mask_panel(&self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let tool = |t: Tool, id: &'static str, en: &'static str| (l.t(id, en).to_string(), self.tool == t, Cmd::App(Act::Tool(t)));
        p.chips(&[
            tool(Tool::Linear, "+ Gradien", "+ Linear"),
            tool(Tool::Radial, "+ Radial", "+ Radial"),
            tool(Tool::Brush, "+ Kuas", "+ Brush"),
            tool(Tool::ColorRange, "+ Warna", "+ Color"),
            (l.t("+ Luminans", "+ Luminance").into(), false, Cmd::App(Act::Luminance)),
        ]);
        let masks = &self.photo().s.masks;
        if masks.is_empty() {
            p.card(&[l.t("Belum ada masker", "No masks yet").into(), l.t("Pilih alat, lalu seret", "Pick a tool, then drag").into(), l.t("di atas foto.", "on the photo.").into()]);
            return;
        }
        let rows = masks
            .iter()
            .map(|m| Row { note: if m.invert { "INV".into() } else { String::new() }, on: m.visible, selected: self.mask == Some(m.id), action: Some(Cmd::App(Act::Mask(m.id))), ..Row::new(m.name.clone()) })
            .collect();
        p.list(rows);
        let Some(m) = self.mask.and_then(|id| masks.iter().find(|m| m.id == id)) else { return };
        p.space(5.0);
        p.chips(&[
            (l.t("Sembunyi", "Hide").into(), !m.visible, Cmd::App(Act::MaskSeen(m.id))),
            (l.t("Balik", "Invert").into(), m.invert, Cmd::App(Act::MaskInvert)),
            (l.t("Warnai", "Tint").into(), self.overlay, Cmd::App(Act::Overlay)),
            (l.t("Hapus", "Delete").into(), false, Cmd::App(Act::DropMask)),
        ]);
        if self.tool == Tool::Brush {
            p.slider(Slider { id: "brush.size", label: l.t("Ukuran kuas", "Brush size"), value: self.brush.0 * 100.0, range: (1.0, 25.0), default: 6.0, digits: 0 });
        }
        let mut a = m.adjust;
        for (id, ids, en, range, f) in LOCALS {
            p.slider(Slider { id, label: l.t(ids, en), value: *f(&mut a), range: (-range, range), default: 0.0, digits: if range < 10.0 { 2 } else { 0 } });
        }
    }

    /// A slider or a pad moved, so the next pictures are drafts until it rests.
    fn moving(&mut self, first: bool) {
        if first {
            let p = self.photo_mut();
            p.history.keep(p.s.clone());
        }
        self.live = Some(bz_win::now_ms());
    }

    fn apply_preset(&mut self, i: usize, amount: f64, on: DevelopSettings) {
        let p = &mut self.photos[self.cur];
        // a raw file's white is in kelvin; the presets are written for a rendered photo at 6500
        let mut preset = presets::ALL[i].preset();
        if p.info.raw && !p.info.relative_wb {
            if let Some(o) = preset.settings.as_object_mut() {
                o.remove("wb");
            }
        }
        p.s = preset.apply_on(&on, &on, amount / 100.0);
        self.preset = Some((i, amount, on));
    }
}

fn craft_hsv(h: f64, s: f64, v: f64) -> [u8; 3] {
    let f = |n: f64| {
        let k = (n + h / 60.0) % 6.0;
        ((v - v * s * k.min(4.0 - k).clamp(0.0, 1.0)) * 255.0) as u8
    };
    [f(5.0), f(3.0), f(1.0)]
}

fn star(ui: &mut Ui<'_, Act>, r: Rect, col: [u8; 3]) {
    let (cx, cy, rad) = (r.x as f64 + r.w as f64 / 2.0, r.y as f64 + r.h as f64 / 2.0, r.w as f64 / 2.0);
    for y in r.y..r.y + r.h {
        for x in r.x..r.x + r.w {
            let (dx, dy) = (x as f64 + 0.5 - cx, y as f64 + 0.5 - cy);
            let a = (dx.atan2(-dy).rem_euclid(std::f64::consts::TAU / 5.0) - std::f64::consts::TAU / 10.0).abs();
            // the edge from an inner corner (a = 0) to a point (a = 36 degrees)
            let edge = 0.42 + 0.58 * (a / (std::f64::consts::TAU / 10.0)).powf(1.4);
            if (dx * dx + dy * dy).sqrt() <= rad * edge {
                ui.fb.put_px(x, y, col);
            }
        }
    }
}

impl Craft for LightCraft {
    type Act = Act;
    const NAME: &'static str = "LightCraft";
    const VERSION: &'static str = "0.24.0";
    const BADGE: &'static str = "Lc";
    const OPENS: &'static [&'static str] = &["jpg", "jpeg", "png", "tif", "tiff", "webp", "gif", "bmp", "psd", "dng", "cr2", "cr3", "nef", "arw", "raf", "orf", "rw2", "json"];

    fn new(lang: Lang) -> Self {
        let demo = |id: &'static str, en: &'static str, bytes: &[u8]| Photo::open(lang.t(id, en), bytes);
        let photos: Vec<Photo> = [
            demo("Sawah", "Rice field", include_bytes!("../assets/sawah.jpg")),
            demo("Kopi", "Coffee", include_bytes!("../assets/kopi.jpg")),
            demo("Jalan tua", "Old street", include_bytes!("../assets/jalan.jpg")),
        ]
        .into_iter()
        .flatten()
        .collect();
        let mut app = Self {
            view: View::new(photos[0].page(true)),
            photos,
            cur: 0,
            section: Section::Light,
            tool: Tool::Hand,
            mask: None,
            compare: Compare::Off,
            band: 3,
            range: 0,
            channel: 0,
            point: None,
            preset_group: 0,
            preset: None,
            clipboard: None,
            clipping: false,
            overlay: true,
            strip: true,
            split: 0.5,
            brush: (0.06, 60.0, false),
            shown: Vec::new(),
            histogram: None,
            live: None,
            grab: None,
            render_ms: 0,
            news: None,
        };
        app.view.margin = 12;
        app
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [45, 212, 191], [251, 146, 60]) } else { CraftPalette::new(false, [13, 148, 136], [234, 88, 12]) }
    }

    fn subtitle(&self, _lang: Lang) -> String {
        self.photo().name.clone()
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::Spark, Act::Auto)
    }

    fn tabs(&self, l: Lang, _device: DeviceClass) -> Vec<Tab<Act>> {
        let b = big::<Act>;
        let sec = |s: Section, w: i32| {
            let (_, id, en) = SECTIONS.iter().find(|x| x.0 == s).copied().unwrap_or(SECTIONS[0]);
            b(l.t(id, en), Icon::None, w, Act::Section(s)).active(self.section == s)
        };
        let tool = |t: Tool, id: &'static str, en: &'static str, w: i32| b(l.t(id, en), Icon::None, w, Act::Tool(t)).active(self.tool == t);
        let cmp = |c: Compare, id: &'static str, en: &'static str| b(l.t(id, en), Icon::None, 74, Act::Compare(c)).active(self.compare == c);
        let large = |x: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(x);
        let gray = self.photo().s.treatment == Treatment::Bw;
        let tab = |title: &str, is_file: bool, groups| Tab { title: title.into(), is_file, groups };
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(
                        l.t("Ekspor", "Export"),
                        vec![
                            large(b("JPEG", Icon::Export, 54, Act::Export("jpg"))),
                            large(b("PNG", Icon::Export, 50, Act::Export("png"))),
                            stack(b("TIFF 16 bit", Icon::Export, 88, Act::Export("tif")), b(l.t("Setelan", "Settings"), Icon::Save, 88, Act::Export("json"))),
                        ],
                    ),
                    group(
                        l.t("Koleksi", "Library"),
                        self.photos.iter().take(4).enumerate().map(|(i, p)| large(b(&p.name.chars().take(10).collect::<String>(), Icon::Paper, 66, Act::Photo(i)).active(i == self.cur))).collect(),
                    ),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(
                        l.t("Cepat", "Quick"),
                        vec![
                            large(b(l.t("Otomatis", "Auto"), Icon::Spark, 62, Act::Auto).accent(true)),
                            stack(b(l.t("Hitam putih", "Black & white"), Icon::Moon, 98, Act::Gray).active(gray), b("Reset", Icon::Reset, 98, Act::Reset)),
                        ],
                    ),
                    group(l.t("Setelan", "Settings"), vec![stack(b(l.t("Salin", "Copy"), Icon::Doc, 72, Act::Copy), b(l.t("Tempel", "Paste"), Icon::Paper, 72, Act::Paste))]),
                    group(
                        "Preset",
                        vec![RibbonColumn::Cluster2 {
                            top: [2usize, 12, 14].map(|i| b(l.t(presets::ALL[i].name.0, presets::ALL[i].name.1), Icon::None, 92, Act::Preset(i))).to_vec(),
                            bottom: [5usize, 9, 21].map(|i| b(l.t(presets::ALL[i].name.0, presets::ALL[i].name.1), Icon::None, 92, Act::Preset(i))).to_vec(),
                        }],
                    ),
                ],
            ),
            tab(
                l.t("Kembangkan", "Develop"),
                false,
                vec![
                    group(
                        l.t("Nada & warna", "Tone & color"),
                        vec![RibbonColumn::Cluster2 {
                            top: vec![sec(Section::Light, 62), sec(Section::Color, 58), sec(Section::Curve, 56)],
                            bottom: vec![sec(Section::Mixer, 62), sec(Section::Grading, 58), sec(Section::Effects, 56)],
                        }],
                    ),
                    group(
                        l.t("Lainnya", "More"),
                        vec![RibbonColumn::Cluster2 { top: vec![sec(Section::Detail, 62), sec(Section::Geometry, 62)], bottom: vec![sec(Section::Masks, 62), sec(Section::Presets, 62)] }],
                    ),
                    group(
                        l.t("Putih", "White balance"),
                        vec![stack(b(l.t("Otomatis", "Auto"), Icon::Spark, 82, Act::White(WbMode::Auto)), b(l.t("Bawaan", "As shot"), Icon::Sun, 82, Act::White(WbMode::AsShot)))],
                    ),
                ],
            ),
            tab(
                l.t("Alat", "Tools"),
                false,
                vec![
                    group(
                        l.t("Potong & putar", "Crop & rotate"),
                        vec![
                            large(tool(Tool::Crop, "Potong", "Crop", 54)),
                            stack(b(l.t("Putar kiri", "Rotate left"), Icon::Undo, 88, Act::Turn(false)), b(l.t("Putar kanan", "Rotate right"), Icon::Redo, 88, Act::Turn(true))),
                            stack(b(l.t("Cermin", "Mirror"), Icon::None, 60, Act::Flip(true)), b(l.t("Balik", "Flip"), Icon::None, 60, Act::Flip(false))),
                        ],
                    ),
                    group(
                        l.t("Sebagian foto", "Part of the photo"),
                        vec![RibbonColumn::Cluster2 {
                            top: vec![tool(Tool::Linear, "Gradien", "Linear", 62), tool(Tool::Radial, "Radial", "Radial", 56)],
                            bottom: vec![tool(Tool::Brush, "Kuas", "Brush", 62), tool(Tool::ColorRange, "Warna", "Color", 56)],
                        }],
                    ),
                    group(
                        l.t("Perbaiki", "Repair"),
                        vec![stack(tool(Tool::Heal, "Hapus noda", "Remove spot", 88), b(l.t("Batal semua", "Undo all"), Icon::None, 88, Act::DropSpots))],
                    ),
                ],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(b(l.t("Pas", "Fit"), Icon::PagePortrait, 44, Act::Fit)), stack(b("+", Icon::ZoomIn, 48, Act::Zoom(1.5)), b("-", Icon::ZoomOut, 48, Act::Zoom(1.0 / 1.5)))]),
                    group(l.t("Bandingkan", "Compare"), vec![stack(cmp(Compare::Before, "Sebelum", "Before"), cmp(Compare::Split, "Belah", "Split"))]),
                    group(
                        l.t("Tampilkan", "Show"),
                        vec![stack(b(l.t("Terpotong", "Clipping"), Icon::None, 78, Act::Clipping).active(self.clipping), b(l.t("Strip film", "Filmstrip"), Icon::None, 78, Act::Strip).active(self.strip))],
                    ),
                ],
            ),
        ]
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        match a {
            Act::Photo(i) if i < self.photos.len() => {
                (self.cur, self.mask, self.point, self.preset) = (i, None, None, None);
                self.fit();
                let (w, h) = self.photo().size();
                return format!("{}: {w} x {h}", self.photo().name);
            }
            Act::Photo(_) => {}
            Act::Section(s) => {
                self.section = s;
                if self.tool != Tool::Hand && (s == Section::Geometry) != (self.tool == Tool::Crop) {
                    self.tool = Tool::Hand;
                    self.fit();
                }
            }
            Act::Tool(t) => {
                self.tool = if self.tool == t { Tool::Hand } else { t };
                match t {
                    Tool::Crop => self.section = Section::Geometry,
                    Tool::Linear | Tool::Radial | Tool::Brush | Tool::ColorRange => {
                        self.section = Section::Masks;
                        self.mask = None;
                    }
                    _ => {}
                }
                self.compare = Compare::Off;
                self.fit();
                return match self.tool {
                    Tool::Hand => l.t("Alat dilepas", "Tool put away"),
                    Tool::Crop => l.t("Seret sudut atau sisi bingkai", "Drag a corner or a side of the frame"),
                    Tool::Linear => l.t("Seret dari bagian penuh ke bagian tanpa efek", "Drag from full effect to none"),
                    Tool::Radial => l.t("Seret dari pusat ke luar", "Drag outward from the center"),
                    Tool::Brush => l.t("Sapukan kuas pada foto", "Paint on the photo"),
                    Tool::ColorRange => l.t("Klik warna pada foto", "Click a color in the photo"),
                    Tool::Heal => l.t("Klik noda pada foto", "Click a spot in the photo"),
                }
                .into();
            }
            Act::Auto => {
                self.photo_mut().auto();
                let e = self.photo().s.light.exposure;
                return format!("{} ({e:+.2} EV)", l.t("Disetel otomatis", "Set automatically"));
            }
            Act::Reset => {
                self.preset = None;
                self.mask = None;
                self.photo_mut().edit(|_| {});
                let p = self.photo_mut();
                p.s = p.start.clone();
                self.fit();
                return l.t("Kembali ke foto asli", "Back to the original photo").into();
            }
            Act::Gray => {
                if self.photo().s.treatment == Treatment::Bw {
                    self.photo_mut().edit(|s| s.treatment = Treatment::Color);
                    return l.t("Berwarna", "In color").into();
                }
                self.photo_mut().auto_gray();
                return l.t("Hitam putih, campuran warna otomatis", "Black and white, automatic mix").into();
            }
            Act::White(WbMode::Auto) => {
                self.photo_mut().auto_white();
                return format!("{}: {:.0} K", l.t("Putih otomatis", "Automatic white"), self.photo().s.wb.temp);
            }
            Act::White(m) => self.photo_mut().edit(|s| s.wb = develop::WhiteBalance { mode: m, ..Default::default() }),
            Act::Copy => {
                self.clipboard = Some(self.photo().s.clone());
                return l.t("Setelan disalin", "Settings copied").into();
            }
            Act::Paste => {
                let Some(c) = self.clipboard.clone() else { return l.t("Belum ada setelan yang disalin", "No settings copied yet").into() };
                // what belongs to the photo stays: its frame, masks and repairs
                self.photo_mut().edit(|s| {
                    let old = std::mem::replace(s, c);
                    (s.crop, s.orientation, s.geometry, s.masks, s.spots) = (old.crop, old.orientation, old.geometry, old.masks, old.spots);
                });
                return l.t("Setelan ditempel", "Settings pasted").into();
            }
            Act::Preset(i) => {
                // a second preset replaces the first
                let on = self.preset.take().map_or_else(|| self.photo().s.clone(), |p| p.2);
                self.photo_mut().edit(|_| {});
                self.apply_preset(i, 100.0, on);
                return format!("Preset: {}", l.t(presets::ALL[i].name.0, presets::ALL[i].name.1));
            }
            Act::PresetGroup(g) => self.preset_group = g,
            Act::Export(ext) => {
                let stem: String = self.photo().name.chars().filter(char::is_ascii_alphanumeric).take(8).collect();
                return match self.photo().export(ext).and_then(|b| save_document(&stem, ext, &b).map(|p| (p, b.len()))) {
                    Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Tersimpan:", "Saved:"), n / 1024),
                    Err(e) => format!("{}: {e}", l.t("Gagal menyimpan", "Cannot save")),
                };
            }
            Act::Compare(c) => self.compare = if self.compare == c { Compare::Off } else { c },
            Act::Clipping => self.clipping = !self.clipping,
            Act::Strip => self.strip = !self.strip,
            Act::Zoom(k) => {
                self.view.zoom_by(k);
                return format!("{:.0}%", self.view.scale() * 100.0);
            }
            Act::Fit => self.fit(),
            Act::Turn(right) => {
                self.photo_mut().turn(if right { Orientation::Rotate90 } else { Orientation::Rotate270 });
                self.fit();
            }
            Act::Flip(h) => self.photo_mut().turn(if h { Orientation::FlipH } else { Orientation::FlipV }),
            Act::Aspect(a) => {
                let (w, h) = self.photo().page(false);
                // a tall photo takes the tall form of a shape
                let a = a.map(|(x, y)| if (w < h) == (x < y) || x == y { (x, y) } else if w < h || x < y { (y, x) } else { (x, y) });
                self.photo_mut().edit(|s| {
                    s.crop.aspect = a;
                    s.crop.geometry = crop_fit_angle(w, h, s.crop.geometry.angle, a.map(|(x, y)| x as f64 / y as f64));
                });
                self.fit();
            }
            Act::Band(b) => self.band = b,
            Act::Range(r) => self.range = r,
            Act::Channel(c) => (self.channel, self.point) = (c, None),
            Act::DropPoint => {
                let (ch, pt) = (self.channel, self.point.take());
                self.photo_mut().edit(|s| {
                    let c = curve_of(s, ch);
                    match pt.filter(|i| *i > 0 && *i + 1 < c.len()) {
                        Some(i) => drop(c.remove(i)),
                        None => c.clear(),
                    }
                });
            }
            Act::Mask(id) => (self.mask, self.tool, self.section) = (Some(id), Tool::Hand, Section::Masks),
            Act::MaskSeen(id) => self.photo_mut().edit(|s| s.masks.iter_mut().filter(|m| m.id == id).for_each(|m| m.visible = !m.visible)),
            Act::MaskInvert => {
                let id = self.mask;
                self.photo_mut().edit(|s| s.masks.iter_mut().filter(|m| Some(m.id) == id).for_each(|m| m.invert = !m.invert));
            }
            Act::DropMask => {
                let id = self.mask.take();
                self.photo_mut().edit(|s| s.masks.retain(|m| Some(m.id) != id));
            }
            Act::Luminance => {
                let shape = MaskShape::LuminanceRange { lo: 0.0, hi: 0.35, lo_feather: 0.0, hi_feather: 0.2 };
                self.mask = Some(self.photo_mut().add_mask(l.t("Bagian gelap", "Dark areas"), shape));
                (self.section, self.tool) = (Section::Masks, Tool::Hand);
            }
            Act::DropSpots => self.photo_mut().edit(|s| s.spots.clear()),
            Act::Overlay => self.overlay = !self.overlay,
            Act::Stars(i, n) => {
                if let Some(p) = self.photos.get_mut(i) {
                    p.stars = n;
                }
                return format!("{}: {n}/5", l.t("Nilai", "Rating"));
            }
        }
        String::new()
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let strip = if self.strip && area.h > 260 { ui.px(68.0) } else { 0 };
        let photo = Rect::new(area.x, area.y, area.w, area.h - strip);
        self.view.area = photo;
        self.view.page = self.photo().page(self.cropped());
        match self.compare {
            Compare::Off => self.draw_picture(ui, false, photo),
            Compare::Before => self.draw_picture(ui, true, photo),
            Compare::Split => {
                let page = self.view.page_rect();
                let x = page.x + (page.w as f64 * self.split) as i32;
                let x = x.clamp(photo.x + 1, photo.x + photo.w - 1);
                self.draw_picture(ui, true, Rect::new(photo.x, photo.y, x - photo.x, photo.h));
                self.draw_picture(ui, false, Rect::new(x, photo.y, photo.x + photo.w - x, photo.h));
                ui.fb.fill_rect(x - 1, photo.y, 2, photo.h, [255, 255, 255]);
                ui.fb.fill_round_rect(x - 9, photo.y + photo.h / 2 - 9, 18, 18, 9, ui.pal.accent, Some([255, 255, 255]));
                for (s, right) in [(ui.lang.t("SEBELUM", "BEFORE"), false), (ui.lang.t("SESUDAH", "AFTER"), true)] {
                    let w = ui.text_width(1, s, 9.5);
                    let at = if right { x + 14 } else { x - 14 - w };
                    ui.fb.fill_rect_alpha(at - 5, photo.y + 8, w + 10, ui.px(16.0), [0, 0, 0], 130);
                    ui.text(1, s, 9.5, at, photo.y + 10, w + 8, [255, 255, 255]);
                }
            }
        }
        if self.tool == Tool::Crop {
            self.draw_crop(ui, photo);
        }
        if self.section == Section::Masks {
            self.draw_mask(ui, photo);
        }
        if strip > 0 {
            self.draw_strip(ui, Rect::new(area.x, area.y + area.h - strip, area.w, strip));
        }
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        self.draw_histogram(p);
        if p.area.h > 330 {
            let chips: Vec<_> = SECTIONS.iter().map(|(s, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect();
            p.chips(&chips);
        }
        let sliders = |p: &mut Panel<'_, '_, Act>, ids: &[&str]| ids.iter().for_each(|id| self.control(p, id));
        match self.section {
            Section::Light => {
                p.chips(&[(l.t("Otomatis", "Auto").into(), false, Cmd::App(Act::Auto)), ("Reset".into(), false, Cmd::App(Act::Reset))]);
                sliders(p, &["light.exposure", "light.contrast", "light.highlights", "light.shadows", "light.whites", "light.blacks"]);
            }
            Section::Color => {
                let bw = self.photo().s.treatment == Treatment::Bw;
                p.chips(&[
                    (l.t("Putih otomatis", "Auto white").into(), self.photo().s.wb.mode == WbMode::Auto, Cmd::App(Act::White(WbMode::Auto))),
                    (l.t("Bawaan", "As shot").into(), self.photo().s.wb.mode == WbMode::AsShot, Cmd::App(Act::White(WbMode::AsShot))),
                    (l.t("Hitam putih", "B&W").into(), bw, Cmd::App(Act::Gray)),
                ]);
                sliders(p, &["wb.temp", "wb.tint", "color.vibrance", "color.saturation"]);
            }
            Section::Curve => {
                self.draw_curve(p);
                sliders(p, &["curve.highlights", "curve.lights", "curve.darks", "curve.shadows", "curve.refineSaturation"]);
            }
            Section::Mixer => {
                let sw: Vec<_> = BAND_COLORS.iter().enumerate().map(|(i, c)| (*c, i == self.band, Cmd::App(Act::Band(i)))).collect();
                p.swatches(&sw);
                let band = BANDS[self.band];
                if self.photo().s.treatment == Treatment::Bw {
                    BANDS.iter().for_each(|b| self.control(p, &format!("bw.{b}")));
                } else {
                    ["hue", "sat", "lum"].iter().for_each(|k| self.control(p, &format!("mixer.{band}.{k}")));
                }
            }
            Section::Grading => {
                let chips: Vec<_> = RANGES.iter().enumerate().map(|(i, r)| (l.t(r.1, r.2).to_string(), i == self.range, Cmd::App(Act::Range(i)))).collect();
                p.chips(&chips);
                self.draw_wheel(p);
                let name = RANGES[self.range].0;
                ["hue", "sat", "lum"].iter().for_each(|k| self.control(p, &format!("grading.{name}.{k}")));
                sliders(p, &["grading.blending", "grading.balance"]);
            }
            Section::Effects => sliders(p, &["effects.texture", "effects.clarity", "effects.dehaze", "vignette.amount", "vignette.midpoint", "grain.amount", "grain.size"]),
            Section::Detail => sliders(p, &["detail.sharpenAmount", "detail.sharpenRadius", "detail.sharpenDetail", "detail.sharpenMasking", "detail.nrLuminance", "detail.nrColor"]),
            Section::Geometry => {
                p.chips(&[(l.t("Potong", "Crop").into(), self.tool == Tool::Crop, Cmd::App(Act::Tool(Tool::Crop)))]);
                let now = self.photo().s.crop.aspect;
                let chips: Vec<_> = ASPECTS.iter().map(|(s, a)| (if a.is_none() { l.t("Asli", "Original").to_string() } else { s.to_string() }, now == *a || now.map(|(x, y)| (y, x)) == *a, Cmd::App(Act::Aspect(*a)))).collect();
                p.chips(&chips);
                p.slider(Slider { id: "crop.angle", label: l.t("Luruskan", "Straighten"), value: self.photo().s.crop.geometry.angle, range: (-15.0, 15.0), default: 0.0, digits: 1 });
                sliders(p, &["geometry.vertical", "geometry.horizontal"]);
            }
            Section::Masks => self.mask_panel(p),
            Section::Presets => {
                let groups = presets::groups();
                let chips: Vec<_> = groups.iter().enumerate().map(|(i, g)| (l.t(g.0, g.1).to_string(), i == self.preset_group, Cmd::App(Act::PresetGroup(i)))).collect();
                p.chips(&chips);
                if let Some((_, amount, _)) = &self.preset {
                    p.slider(Slider { id: "preset.amount", label: l.t("Kekuatan preset", "Preset amount"), value: *amount, range: (0.0, 200.0), default: 100.0, digits: 0 });
                }
                let on = self.preset.as_ref().map(|x| x.0);
                let rows = presets::ALL
                    .iter()
                    .enumerate()
                    .filter(|(_, x)| x.group == groups[self.preset_group])
                    .map(|(i, x)| Row { selected: on == Some(i), action: Some(Cmd::App(Act::Preset(i))), ..Row::new(l.t(x.name.0, x.name.1)) })
                    .collect();
                p.list(rows);
            }
        }
    }

    fn status(&self, _lang: Lang) -> String {
        let (w, h) = self.photo().page(true);
        format!("{w:.0}x{h:.0} · {:.0}% · {} ms", self.view.scale() * 100.0, self.render_ms)
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        let p = &mut self.photos[self.cur];
        let r = p.history.step(back, &mut p.s);
        self.preset = None;
        self.point = None;
        if self.mask.is_some_and(|id| self.photo().s.masks.iter().all(|m| m.id != id)) {
            self.mask = None;
        }
        r
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        match id {
            "brush.size" => self.brush.0 = v / 100.0,
            "preset.amount" => {
                self.moving(first);
                if let Some((i, _, on)) = self.preset.take() {
                    self.apply_preset(i, v, on);
                }
            }
            "crop.angle" => {
                self.moving(first);
                let (w, h) = self.photo().page(false);
                let s = &mut self.photo_mut().s;
                s.crop.geometry = crop_fit_angle(w, h, v, s.crop.aspect.map(|(x, y)| x as f64 / y as f64));
            }
            "wb.temp" | "wb.tint" => {
                self.moving(first);
                let p = &mut self.photos[self.cur];
                let (t, tint) = pipeline::auto::current_wb(&p.info, &p.s);
                (p.s.wb.mode, p.s.wb.temp, p.s.wb.tint) = (WbMode::Custom, t, tint);
                controls::set(&mut p.s, id, v);
            }
            _ if id.starts_with("mask.") => {
                self.moving(first);
                if let (Some(m), Some(l)) = (self.mask.and_then(|m| self.photos[self.cur].mask(m)), LOCALS.iter().find(|l| l.0 == id)) {
                    *l.4(&mut m.adjust) = v;
                }
            }
            _ => {
                self.moving(first);
                controls::set(&mut self.photo_mut().s, id, v);
            }
        }
        String::new()
    }

    fn pad(&mut self, id: &str, x: f64, y: f64, (w, h): (i32, i32), first: bool) -> String {
        self.moving(first);
        if id == "wheel" {
            // the wheel is in the middle of the pad, 5 pixels from its top and bottom
            let radius = (h / 2 - 5) as f64;
            let (dx, dy) = ((x - 0.5) * w as f64 / radius, (0.5 - y) * h as f64 / radius);
            let sat = (dx * dx + dy * dy).sqrt().min(1.0) * 100.0;
            let hue = dy.atan2(dx).to_degrees().rem_euclid(360.0);
            let name = RANGES[self.range].0;
            let s = &mut self.photo_mut().s;
            controls::set(s, &format!("grading.{name}.hue"), hue.round());
            controls::set(s, &format!("grading.{name}.sat"), sat.round());
            return format!("{hue:.0}° · {sat:.0}%");
        }
        let y = 1.0 - y;
        let ch = self.channel;
        let held = self.point;
        let c = curve_of(&mut self.photos[self.cur].s, ch);
        if c.is_empty() {
            c.extend([Point::new(0.0, 0.0), Point::new(1.0, 1.0)]);
        }
        let i = if first {
            match c.iter().position(|p| (p.x - x).abs() < 0.06 && (p.y - y).abs() < 0.12) {
                Some(i) => i,
                None => {
                    let i = c.iter().position(|p| p.x > x).unwrap_or(c.len());
                    c.insert(i, Point::new(x, y));
                    i
                }
            }
        } else {
            held.unwrap_or(0).min(c.len() - 1)
        };
        // points keep their order
        let lo = if i == 0 { 0.0 } else { c[i - 1].x + 0.02 };
        let hi = if i + 1 >= c.len() { 1.0 } else { c[i + 1].x - 0.02 };
        c[i] = Point::new(x.clamp(lo.min(hi), hi.max(lo)), y);
        self.point = Some(i);
        format!("{:.0} -> {:.0}", c[i].x * 255.0, c[i].y * 255.0)
    }

    fn settled(&mut self) {
        self.live = None;
    }

    fn down(&mut self, x: i32, y: i32, mods: u8, l: Lang) -> Option<String> {
        if y >= self.view.area.y + self.view.area.h {
            return None;
        }
        let page = self.view.page_rect();
        if self.compare == Compare::Split && (x - page.x - (page.w as f64 * self.split) as i32).abs() < 14 {
            self.grab = Some(Grab::Split);
            return None;
        }
        match self.tool {
            Tool::Hand => self.grab = Some(Grab::Pan(x, y)),
            Tool::Crop => {
                let p = self.crop_at(x, y);
                let r = self.photo().s.crop.geometry.rect;
                let (tx, ty) = (14.0 / (self.view.scale() * self.view.page.0), 14.0 / (self.view.scale() * self.view.page.1));
                let side = |v: f64, a: f64, b: f64, t: f64| if (v - a).abs() < t { -1 } else if (v - b).abs() < t { 1 } else { 0 };
                let (sx, sy) = (side(p.x, r.x0, r.x1, tx), side(p.y, r.y0, r.y1, ty));
                let inside = p.x > r.x0 - tx && p.x < r.x1 + tx && p.y > r.y0 - ty && p.y < r.y1 + ty;
                if inside {
                    self.photo_mut().edit(|_| {});
                    self.grab = Some(if sx == 0 && sy == 0 { Grab::CropMove(p, r) } else { Grab::CropEdge(sx, sy) });
                }
            }
            Tool::Linear | Tool::Radial => {
                let p = self.mask_at(x, y);
                let (name, shape) = if self.tool == Tool::Linear {
                    (l.t("Gradien", "Linear"), MaskShape::Linear { start: p, end: Point::new(p.x, p.y + 0.02) })
                } else {
                    ("Radial", MaskShape::Radial { center: p, rx: 0.02, ry: 0.02, angle: 0.0, feather: 60.0, invert: false })
                };
                let id = self.photo_mut().add_mask(name, shape);
                self.mask = Some(id);
                self.grab = Some(if self.tool == Tool::Linear { Grab::Linear(id) } else { Grab::Radial(id, p) });
                return Some(format!("{name} {id}"));
            }
            Tool::Brush => {
                let p = self.mask_at(x, y);
                let erase = self.brush.2 || mods != 0;
                let stroke = BrushStroke { points: vec![p], size: self.brush.0, feather: self.brush.1, flow: 100.0, density: 100.0, erase, auto_mask: false, pressure: Vec::new() };
                let brush = |m: &develop::Mask| m.components.iter().any(|c| matches!(c.shape, MaskShape::Brush { .. }));
                let id = match self.mask.filter(|id| self.photo().s.masks.iter().any(|m| m.id == *id && brush(m))) {
                    Some(id) => {
                        self.photo_mut().edit(|_| {});
                        if let Some(MaskShape::Brush { strokes }) = self.photo_mut().mask(id).and_then(|m| m.components.first_mut()).map(|c| &mut c.shape) {
                            strokes.push(stroke);
                        }
                        id
                    }
                    None => self.photo_mut().add_mask(l.t("Kuas", "Brush"), MaskShape::Brush { strokes: vec![stroke] }),
                };
                (self.mask, self.grab) = (Some(id), Some(Grab::Stroke(id)));
            }
            Tool::ColorRange => {
                let p = self.mask_at(x, y);
                let ph = self.photo();
                let req = pipeline::RenderRequest::fit(700, 700);
                let c = pipeline::color_range_sample(&ph.src, &ph.info, &ph.s, &req, p)?;
                let id = self.photo_mut().add_mask(l.t("Warna", "Color"), MaskShape::ColorRange { samples: vec![c], refine: 50.0 });
                (self.mask, self.tool) = (Some(id), Tool::Hand);
                return Some(l.t("Masker dari warna yang diklik", "Mask from the clicked color").into());
            }
            Tool::Heal => {
                let p = self.mask_at(x, y);
                self.photo_mut().edit(|s| s.spots.push(Spot { points: vec![p], size: 0.022, ..Default::default() }));
                return Some(format!("{}: {}", l.t("Noda dihapus", "Spots removed"), self.photo().s.spots.len()));
            }
        }
        None
    }

    fn drag(&mut self, x: i32, y: i32, _mods: u8) -> bool {
        let Some(g) = self.grab else { return false };
        match g {
            Grab::Pan(px, py) => {
                self.view.pan(x - px, y - py);
                self.grab = Some(Grab::Pan(x, y));
                return self.view.zoom > 1.0;
            }
            Grab::Split => {
                let page = self.view.page_rect();
                self.split = ((x - page.x) as f64 / page.w.max(1) as f64).clamp(0.0, 1.0);
                return true;
            }
            Grab::CropMove(from, r) => {
                let p = self.crop_at(x, y);
                let (dx, dy) = ((p.x - from.x).clamp(-r.x0, 1.0 - r.x1), (p.y - from.y).clamp(-r.y0, 1.0 - r.y1));
                self.set_crop(lightcraft_geom::Rect { x0: r.x0 + dx, y0: r.y0 + dy, x1: r.x1 + dx, y1: r.y1 + dy });
            }
            Grab::CropEdge(sx, sy) => {
                let p = self.crop_at(x, y);
                let g = self.photo().s.crop;
                let mut r = g.geometry.rect;
                match sx {
                    -1 => r.x0 = p.x.clamp(0.0, r.x1 - 0.05),
                    1 => r.x1 = p.x.clamp(r.x0 + 0.05, 1.0),
                    _ => {}
                }
                match sy {
                    -1 => r.y0 = p.y.clamp(0.0, r.y1 - 0.05),
                    1 => r.y1 = p.y.clamp(r.y0 + 0.05, 1.0),
                    _ => {}
                }
                if let Some((aw, ah)) = g.aspect {
                    // the other side follows, from the corner that stays
                    let k = aw as f64 / ah as f64 * self.view.page.1 / self.view.page.0;
                    if sx != 0 {
                        let h = (r.width() / k).min(if sy < 0 { r.y1 } else { 1.0 - r.y0 });
                        if sy < 0 { r.y0 = r.y1 - h } else { r.y1 = r.y0 + h }
                        let w = h * k;
                        if sx < 0 { r.x0 = r.x1 - w } else { r.x1 = r.x0 + w }
                    } else {
                        let w = (r.height() * k).min(1.0 - r.x0);
                        r.x1 = r.x0 + w;
                        let h = w / k;
                        if sy < 0 { r.y0 = r.y1 - h } else { r.y1 = r.y0 + h }
                    }
                }
                self.set_crop(r);
            }
            Grab::Linear(id) => {
                let p = self.mask_at(x, y);
                self.live = Some(bz_win::now_ms());
                if let Some(MaskShape::Linear { end, .. }) = self.photo_mut().mask(id).and_then(|m| m.components.first_mut()).map(|c| &mut c.shape) {
                    *end = p;
                }
            }
            Grab::Radial(id, c) => {
                let p = self.mask_at(x, y);
                self.live = Some(bz_win::now_ms());
                let (w, h) = self.photo().size();
                let (w, h) = if self.photo().s.orientation.swaps_axes() { (h, w) } else { (w, h) };
                let long = w.max(h) as f64;
                if let Some(MaskShape::Radial { rx, ry, .. }) = self.photo_mut().mask(id).and_then(|m| m.components.first_mut()).map(|c| &mut c.shape) {
                    (*rx, *ry) = (((p.x - c.x).abs() * w as f64 / long).max(0.02), ((p.y - c.y).abs() * h as f64 / long).max(0.02));
                }
            }
            Grab::Stroke(id) => {
                let p = self.mask_at(x, y);
                self.live = Some(bz_win::now_ms());
                if let Some(MaskShape::Brush { strokes }) = self.photo_mut().mask(id).and_then(|m| m.components.first_mut()).map(|c| &mut c.shape) {
                    if let Some(s) = strokes.last_mut().filter(|s| s.points.last().is_none_or(|q| q.dist(p) > 0.004)) {
                        s.points.push(p);
                    }
                }
            }
        }
        true
    }

    fn up(&mut self) {
        (self.grab, self.live) = (None, None);
    }

    fn wheel(&mut self, dy: i32) {
        self.view.zoom_by(if dy > 0 { 1.25 } else { 0.8 });
    }

    fn down_other(&mut self, _x: i32, _y: i32, _button: i32, l: Lang) -> Option<String> {
        self.compare = if self.compare == Compare::Before { Compare::Off } else { Compare::Before };
        Some(if self.compare == Compare::Before { l.t("Sebelum disunting", "Before editing") } else { l.t("Sesudah disunting", "After editing") }.into())
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        let a = match char::from_u32(key)? {
            '0'..='5' => Act::Stars(self.cur, (key - 48) as u8),
            'a' => Act::Auto,
            'b' => Act::Compare(Compare::Before),
            'c' => Act::Tool(Tool::Crop),
            '\\' => Act::Compare(Compare::Split),
            '+' | '=' => Act::Zoom(1.5),
            '-' => Act::Zoom(1.0 / 1.5),
            'f' => Act::Fit,
            _ => return None,
        };
        Some(self.act(a, l))
    }

    /// A slider that rests is rendered in full, also while the button is still down.
    fn tick(&mut self) -> bool {
        if self.live.is_some_and(|t| bz_win::now_ms() > t + 600) {
            self.live = None;
            return true;
        }
        false
    }

    fn busy(&self) -> bool {
        self.live.is_some()
    }

    fn news(&mut self) -> Option<String> {
        self.news.take()
    }

    fn option(&mut self, name: &str, value: &str, l: Lang) {
        match name {
            "photo" => drop(self.act(Act::Photo(value.parse().unwrap_or(0)), l)),
            "section" => {
                if let Some(s) = SECTIONS.iter().find(|s| s.2.eq_ignore_ascii_case(value)) {
                    self.section = s.0;
                }
            }
            "auto" => drop(self.act(Act::Auto, l)),
            "preset" => {
                if let Some(i) = presets::ALL.iter().position(|p| p.name.1.eq_ignore_ascii_case(value)) {
                    self.act(Act::Preset(i), l);
                    self.preset_group = presets::groups().iter().position(|g| *g == presets::ALL[i].group).unwrap_or(0);
                }
            }
            "split" => self.compare = Compare::Split,
            "crop" => {
                self.act(Act::Tool(Tool::Crop), l);
                self.act(Act::Aspect(Some((16, 9))), l);
            }
            "mask" => {
                let shape = MaskShape::Linear { start: Point::new(0.5, 0.98), end: Point::new(0.5, 0.45) };
                self.mask = Some(self.photo_mut().add_mask(l.t("Gradien", "Linear"), shape));
                self.section = Section::Masks;
            }
            "curve" => {
                let c = curve_of(&mut self.photo_mut().s, 0);
                *c = [(0.0, 0.03), (0.25, 0.2), (0.7, 0.82), (1.0, 1.0)].map(|(x, y)| Point::new(x, y)).to_vec();
                self.section = Section::Curve;
            }
            "stars" => value.chars().zip(&mut self.photos).for_each(|(c, p)| p.stars = c.to_digit(6).unwrap_or(0) as u8),
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        let bytes = std::fs::read(path).map_err(|e| e.to_string())?;
        if path.to_ascii_lowercase().ends_with(".json") {
            let v = serde_json::from_slice(&bytes).map_err(|e| e.to_string())?;
            let s = DevelopSettings::from_json(&v).map_err(|e| e.to_string())?;
            self.photo_mut().edit(|now| *now = s);
            self.fit();
            return Ok(l.t("Setelan dipasang", "Settings applied").into());
        }
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path);
        let p = Photo::open(name.rsplit_once('.').map_or(name, |n| n.0), &bytes)?;
        let (w, h) = p.size();
        self.photos.push(p);
        self.act(Act::Photo(self.photos.len() - 1), l);
        Ok(format!("{name}: {w} x {h}"))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.photo().export(ext)
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}

impl LightCraft {
    fn set_crop(&mut self, r: lightcraft_geom::Rect) {
        let (w, h) = self.photo().page(false);
        let g = &mut self.photo_mut().s.crop.geometry;
        g.rect = r;
        *g = g.constrained(w, h);
    }
}
