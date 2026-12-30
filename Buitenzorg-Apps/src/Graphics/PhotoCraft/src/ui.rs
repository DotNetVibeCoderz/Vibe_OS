//! PhotoCraft UI powered by `craft-bz-ui` (`render_ribbon_chrome` 5-Tab Office Ribbon +
//! Phone/Tablet/Desktop/TV Responsive Chrome), `photocraft-compose` real CPU layer compositor,
//! `photocraft-algo` 256-bin live RGB Histogram & CPU filters, and `photocraft-paint` brush engine.

use std::collections::HashMap;
use std::path::Path;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect as UiRect,
    RibbonBtn, RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab,
    TextPainter, render_ribbon_chrome,
};
use fontdue::{Font, FontSettings};
use photocraft_algo::histogram::{BINS, RgbHistogram};
use photocraft_color::PixelFormat;
use photocraft_compose::{Buffer, render as compose_render};
use photocraft_doc::{Adjustment, Document, LayerContent};
use photocraft_geom::Rect as PcRect;
use photocraft_raster::{Rgba8Image, Surface};

use crate::bz_win::{KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_UP};
use crate::i18n::{Lang, strings};
use crate::project::{
    CYCLE_BLENDS, ColorPreset, FilterKind, apply_color_preset, apply_cpu_filter,
    build_default_project, encode_jpeg, encode_png, export_psd_bytes, paint_demo_stroke,
};

// Share the 3 compact SIL OFL fonts already shipped in GridCraft — zero extra repo bloat.
const FONT_REG: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-Regular.ttf");
const FONT_BOLD: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-SemiBold.ttf");
const FONT_MONO: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/JetBrainsMono-Regular.ttf");

struct FontPair {
    regular: Font,
    bold: Font,
    mono: Font,
    cache: HashMap<(u8, u16, char), (fontdue::Metrics, Vec<u8>)>,
}

impl FontPair {
    fn new() -> Self {
        Self {
            regular: Font::from_bytes(FONT_REG, FontSettings::default()).expect("regular font"),
            bold: Font::from_bytes(FONT_BOLD, FontSettings::default()).expect("bold font"),
            mono: Font::from_bytes(FONT_MONO, FontSettings::default()).expect("mono font"),
            cache: HashMap::with_capacity(512),
        }
    }

    fn font_for(&self, face: u8) -> &Font {
        match face {
            1 => &self.bold,
            2 => &self.mono,
            _ => &self.regular,
        }
    }
}

impl TextPainter for FontPair {
    fn draw_text(
        &mut self,
        fb: &mut FrameBuf<'_>,
        face: u8,
        text: &str,
        size: f32,
        x: i32,
        y: i32,
        max_w: i32,
        _h: i32,
        color: [u8; 3],
    ) {
        if text.is_empty() || max_w <= 2 {
            return;
        }
        let sz_key = (size * 10.0) as u16;
        let baseline = y + (size * 0.85) as i32;
        let mut cx = x as f32;
        let limit = (x + max_w) as f32;
        for ch in text.chars() {
            if ch == '\n' || cx >= limit - 4.0 {
                break;
            }
            let key = (face, sz_key, ch);
            if !self.cache.contains_key(&key) {
                if self.cache.len() > 2048 {
                    self.cache.clear();
                }
                let (m, bmp) = self.font_for(face).rasterize(ch, size);
                self.cache.insert(key, (m, bmp));
            }
            if let Some((m, bmp)) = self.cache.get(&key) {
                let gx0 = cx.round() as i32 + m.xmin;
                let gy0 = baseline - m.height as i32 - m.ymin;
                for row in 0..m.height as i32 {
                    let dy = gy0 + row;
                    if dy < 0 || dy >= fb.height {
                        continue;
                    }
                    let row_off = (row as usize) * m.width;
                    for col in 0..m.width as i32 {
                        let dx = gx0 + col;
                        if dx < 0 || dx >= fb.width || dx as f32 >= limit {
                            continue;
                        }
                        let cov = bmp[row_off + col as usize] as u32;
                        if cov == 0 {
                            continue;
                        }
                        let idx = ((dy as usize) * (fb.width as usize) + (dx as usize)) * 4;
                        let inv = 255 - cov;
                        fb.pixels[idx] = ((color[0] as u32 * cov + fb.pixels[idx] as u32 * inv) / 255) as u8;
                        fb.pixels[idx + 1] = ((color[1] as u32 * cov + fb.pixels[idx + 1] as u32 * inv) / 255) as u8;
                        fb.pixels[idx + 2] = ((color[2] as u32 * cov + fb.pixels[idx + 2] as u32 * inv) / 255) as u8;
                        fb.pixels[idx + 3] = 255;
                    }
                }
                cx += m.advance_width;
            }
        }
    }

    fn measure_width(&mut self, face: u8, text: &str, size: f32) -> i32 {
        let f = self.font_for(face);
        text.chars()
            .take_while(|&c| c != '\n')
            .map(|ch| f.metrics(ch, size).advance_width)
            .sum::<f32>()
            .ceil() as i32
    }
}

#[derive(Clone, Debug, PartialEq)]
pub enum Action {
    ToggleDrawer,
    CloseDrawer,
    ToggleTheme,
    ToggleLang,
    CycleDevice,
    SetDevice(DeviceOverride),
    ResetProject,
    ExportPsd,
    ExportPng,
    ExportJpg,
    PaintDemo,
    ClearPaint,
    SelectBrushColor(usize),
    SelectLayer(usize),
    ToggleLayerVis(usize),
    ToggleActiveLayerVis,
    CycleBlendMode,
    LayerOpacityDelta(f32),
    ExposureDelta(f32),
    ContrastDelta(f32),
    VibranceDelta(f32),
    TempDelta(f32),
    ApplyPreset(ColorPreset),
    ApplyFilter(FilterKind),
    RestoreBase,
    ToggleCompare,
    ZoomIn,
    ZoomOut,
    ZoomReset,
}

const BRUSH_COLORS: &[(&str, [f32; 4])] = &[
    ("Gold", [1.0, 0.84, 0.28, 1.0]),
    ("Cyan", [0.08, 0.85, 0.96, 1.0]),
    ("Rose", [0.96, 0.32, 0.58, 1.0]),
    ("White", [1.0, 1.0, 1.0, 1.0]),
];

pub struct PhotoCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub doc: Document,
    original_base: Surface,
    original_rgba: Rgba8Image,
    pub active_layer: usize,
    pub active_preset: ColorPreset,
    pub brush_color_idx: usize,
    pub brush_size: f32,
    pub compare_split: bool,
    pub zoom_pct: i32,
    pub ribbon: RibbonState,
    pub status_msg: String,
    pub last_filter: String,
    pub dirty: bool,
    cached_buf: Option<Buffer>,
    cached_rgba: Option<Rgba8Image>,
    cached_hist: RgbHistogram,
    img_draw_rect: UiRect,
    fonts: FontPair,
    ribbon_hits: Vec<(UiRect, RibbonHit<Action>)>,
    hits: Vec<(UiRect, Action)>,
}

impl PhotoCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        let (doc, base_surf) = build_default_project(lang);
        let rect = PcRect::from_xywh(0, 0, doc.size.width, doc.size.height);
        let mut base_only = Document::new("orig", doc.size, doc.mode, doc.depth);
        base_only.layers = vec![photocraft_doc::Layer::new("orig", LayerContent::Raster(base_surf.clone()))].into();
        let original_rgba = compose_render(&base_only, rect).over_background([0.0, 0.0, 0.0]).to_rgba8();
        let status_msg = strings(lang).status_ready.to_string();
        let active_layer = doc.layers.len().saturating_sub(1);
        let mut ribbon = RibbonState::default();
        ribbon.active_tab = 2; // Start on Adjust tab to highlight photography controls!
        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark,
            doc,
            original_base: base_surf,
            original_rgba,
            active_layer,
            active_preset: ColorPreset::GoldenHour,
            brush_color_idx: 0,
            brush_size: 26.0,
            compare_split: false,
            zoom_pct: 100,
            ribbon,
            status_msg,
            last_filter: "None".into(),
            dirty: true,
            cached_buf: None,
            cached_rgba: None,
            cached_hist: RgbHistogram::default(),
            img_draw_rect: UiRect::new(0, 0, 1, 1),
            fonts: FontPair::new(),
            ribbon_hits: Vec::with_capacity(64),
            hits: Vec::with_capacity(64),
        }
    }

    pub fn device_class(&self) -> DeviceClass {
        self.ribbon.device_override.resolve(self.width, self.height)
    }

    pub fn drawer_open(&self) -> bool {
        self.ribbon.drawer_open
    }

    pub fn set_device_override(&mut self, ov: DeviceOverride) {
        self.ribbon.device_override = ov;
        self.ribbon.drawer_open = false;
    }

    pub fn set_ribbon_tab(&mut self, tab: usize) {
        self.ribbon.active_tab = tab.min(4);
        self.ribbon.phone_page = 0;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        if w > 0 && h > 0 {
            self.width = w;
            self.height = h;
            self.framebuffer.resize((w as usize) * (h as usize) * 4, 0);
        }
    }

    pub fn ensure_composited(&mut self) {
        if !self.dirty && self.cached_rgba.is_some() {
            return;
        }
        let rect = PcRect::from_xywh(0, 0, self.doc.size.width, self.doc.size.height);
        let buf = compose_render(&self.doc, rect);
        self.cached_hist = RgbHistogram::from_rgba(&buf.px);
        let rgba = buf.over_background([0.08, 0.10, 0.14]).to_rgba8();
        self.cached_buf = Some(buf);
        self.cached_rgba = Some(rgba);
        self.dirty = false;
    }

    pub fn histogram(&self) -> &RgbHistogram {
        &self.cached_hist
    }

    pub fn export_psd_to_path(&self, path: &Path) -> Result<usize, String> {
        let bytes = export_psd_bytes(&self.doc)?;
        std::fs::write(path, &bytes).map_err(|e| e.to_string())?;
        Ok(bytes.len())
    }

    pub fn export_png_bytes(&mut self) -> Result<Vec<u8>, String> {
        self.ensure_composited();
        let buf = self.cached_buf.as_ref().ok_or("no composite buffer")?;
        encode_png(buf)
    }

    pub fn export_jpg_bytes(&mut self) -> Result<Vec<u8>, String> {
        self.ensure_composited();
        let buf = self.cached_buf.as_ref().ok_or("no composite buffer")?;
        encode_jpeg(buf)
    }

    pub fn apply_action(&mut self, action: Action) {
        match action {
            Action::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
            Action::CloseDrawer => self.ribbon.drawer_open = false,
            Action::ToggleTheme => self.dark = !self.dark,
            Action::ToggleLang => {
                self.lang = self.lang.toggle();
                self.status_msg = strings(self.lang).status_ready.to_string();
            }
            Action::CycleDevice => {
                self.ribbon.device_override = self.ribbon.device_override.cycle();
                self.ribbon.drawer_open = false;
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::ResetProject => {
                let (doc, base) = build_default_project(self.lang);
                self.doc = doc;
                self.original_base = base;
                self.active_preset = ColorPreset::GoldenHour;
                self.last_filter = "None".into();
                self.compare_split = false;
                self.dirty = true;
                self.status_msg = strings(self.lang).status_ready.to_string();
            }
            Action::ExportPsd => match export_psd_bytes(&self.doc) {
                Ok(b) => {
                    let out = "/tmp/photocraft-export.psd";
                    let _ = std::fs::write(out, &b);
                    self.status_msg = format!("PSD OK: {} KB -> {}", b.len() / 1024, out);
                }
                Err(e) => self.status_msg = format!("PSD Error: {e}"),
            },
            Action::ExportPng => match self.export_png_bytes() {
                Ok(b) => {
                    let out = "/tmp/photocraft-export.png";
                    let _ = std::fs::write(out, &b);
                    self.status_msg = format!("PNG OK: {} KB -> {}", b.len() / 1024, out);
                }
                Err(e) => self.status_msg = format!("PNG Error: {e}"),
            },
            Action::ExportJpg => match self.export_jpg_bytes() {
                Ok(b) => {
                    let out = "/tmp/photocraft-export.jpg";
                    let _ = std::fs::write(out, &b);
                    self.status_msg = format!("JPG OK: {} KB -> {}", b.len() / 1024, out);
                }
                Err(e) => self.status_msg = format!("JPG Error: {e}"),
            },
            Action::PaintDemo => {
                let col = BRUSH_COLORS[self.brush_color_idx].1;
                paint_demo_stroke(&mut self.doc, col, self.brush_size, 180.0, 210.0, 610.0, 175.0);
                self.dirty = true;
                self.status_msg = format!("Brush stroke ({})", BRUSH_COLORS[self.brush_color_idx].0);
            }
            Action::ClearPaint => {
                if let Some(l) = self.doc.layers.last_mut() {
                    if matches!(l.content, LayerContent::Raster(_)) {
                        l.content = LayerContent::Raster(Surface::new(PixelFormat::RGBA8));
                        self.dirty = true;
                        self.status_msg = "Brush layer cleared".into();
                    }
                }
            }
            Action::SelectBrushColor(i) => {
                self.brush_color_idx = i % BRUSH_COLORS.len();
                self.status_msg = format!("Brush -> {}", BRUSH_COLORS[self.brush_color_idx].0);
            }
            Action::SelectLayer(idx) => {
                if idx < self.doc.layers.len() {
                    self.active_layer = idx;
                    self.status_msg = format!("Layer: {}", self.doc.layers[idx].name);
                }
            }
            Action::ToggleLayerVis(idx) => {
                if let Some(l) = self.doc.layers.get_mut(idx) {
                    l.visible = !l.visible;
                    self.dirty = true;
                    self.status_msg = format!("{}: {}", l.name, if l.visible { "ON" } else { "OFF" });
                }
            }
            Action::ToggleActiveLayerVis => {
                let idx = self.active_layer;
                self.apply_action(Action::ToggleLayerVis(idx));
            }
            Action::CycleBlendMode => {
                if let Some(l) = self.doc.layers.get_mut(self.active_layer) {
                    let pos = CYCLE_BLENDS.iter().position(|&b| b == l.blend).unwrap_or(0);
                    l.blend = CYCLE_BLENDS[(pos + 1) % CYCLE_BLENDS.len()];
                    self.dirty = true;
                    self.status_msg = format!("Blend: {:?}", l.blend);
                }
            }
            Action::LayerOpacityDelta(d) => {
                if let Some(l) = self.doc.layers.get_mut(self.active_layer) {
                    l.opacity = (l.opacity + d).clamp(0.10, 1.0);
                    self.dirty = true;
                    self.status_msg = format!("Opacity: {}%", (l.opacity * 100.0).round() as i32);
                }
            }
            Action::ExposureDelta(d) => {
                if let Some(l) = self.doc.layers.get_mut(2) {
                    l.visible = true;
                    if let LayerContent::Adjustment(Adjustment::Light { exposure, .. }) = &mut l.content {
                        *exposure = (*exposure + d).clamp(-2.5, 2.5);
                        self.dirty = true;
                        self.status_msg = format!("Exposure: {:+.2} EV", *exposure);
                    }
                }
            }
            Action::ContrastDelta(d) => {
                if let Some(l) = self.doc.layers.get_mut(2) {
                    l.visible = true;
                    if let LayerContent::Adjustment(Adjustment::Light { contrast, .. }) = &mut l.content {
                        *contrast = (*contrast + d).clamp(-80.0, 80.0);
                        self.dirty = true;
                        self.status_msg = format!("Contrast: {:+.0}", *contrast);
                    }
                }
            }
            Action::VibranceDelta(d) => {
                if let Some(l) = self.doc.layers.get_mut(3) {
                    l.visible = true;
                    if let LayerContent::Adjustment(Adjustment::Vibrance { vibrance, .. }) = &mut l.content {
                        *vibrance = (*vibrance + d).clamp(-100.0, 100.0);
                        self.dirty = true;
                        self.status_msg = format!("Vibrance: {:+.0}", *vibrance);
                    }
                }
            }
            Action::TempDelta(d) => {
                if let Some(l) = self.doc.layers.get_mut(3) {
                    l.visible = true;
                    if let LayerContent::Adjustment(Adjustment::Vibrance { temperature, .. }) = &mut l.content {
                        *temperature = (*temperature + d).clamp(-100.0, 100.0);
                        self.dirty = true;
                        self.status_msg = format!("Temperature: {:+.0}", *temperature);
                    }
                }
            }
            Action::ApplyPreset(p) => {
                self.active_preset = p;
                apply_color_preset(&mut self.doc, p);
                self.dirty = true;
                self.status_msg = format!("Preset: {:?}", p);
            }
            Action::ApplyFilter(kind) => {
                let lbl = apply_cpu_filter(&mut self.doc, kind);
                self.last_filter = lbl.into();
                self.dirty = true;
                self.status_msg = format!("Filter: {lbl}");
            }
            Action::RestoreBase => {
                if let Some(l) = self.doc.layers.first_mut() {
                    l.content = LayerContent::Raster(self.original_base.clone());
                    self.last_filter = "None".into();
                    self.dirty = true;
                    self.status_msg = "Base photo restored".into();
                }
            }
            Action::ToggleCompare => self.compare_split = !self.compare_split,
            Action::ZoomIn => self.zoom_pct = (self.zoom_pct + 15).min(200),
            Action::ZoomOut => self.zoom_pct = (self.zoom_pct - 15).max(55),
            Action::ZoomReset => self.zoom_pct = 100,
        }
    }

    pub fn handle_click(&mut self, x: i32, y: i32) {
        for (rect, hit) in self.ribbon_hits.clone().into_iter().rev() {
            if rect.contains(x, y) {
                match hit {
                    RibbonHit::SelectTab(t) => {
                        self.ribbon.active_tab = t;
                        self.ribbon.phone_page = 0;
                    }
                    RibbonHit::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
                    RibbonHit::CyclePhonePage => self.ribbon.phone_page = self.ribbon.phone_page.wrapping_add(1),
                    RibbonHit::AppAction(a) => self.apply_action(a),
                }
                return;
            }
        }
        for (rect, act) in self.hits.clone().into_iter().rev() {
            if rect.contains(x, y) {
                self.apply_action(act);
                return;
            }
        }
        if self.ribbon.drawer_open {
            self.ribbon.drawer_open = false;
            return;
        }
        if self.img_draw_rect.contains(x, y) && self.img_draw_rect.w > 0 && self.img_draw_rect.h > 0 {
            let ix = ((x - self.img_draw_rect.x) as f64 / self.img_draw_rect.w as f64) * self.doc.size.width as f64;
            let iy = ((y - self.img_draw_rect.y) as f64 / self.img_draw_rect.h as f64) * self.doc.size.height as f64;
            let col = BRUSH_COLORS[self.brush_color_idx].1;
            paint_demo_stroke(&mut self.doc, col, self.brush_size, ix - 8.0, iy, ix + 8.0, iy);
            self.dirty = true;
            self.status_msg = format!("Painted @ ({:.0}, {:.0})", ix, iy);
        }
    }

    pub fn handle_wheel(&mut self, dy: i32) {
        if dy > 0 {
            self.apply_action(Action::ZoomOut);
        } else if dy < 0 {
            self.apply_action(Action::ZoomIn);
        }
    }

    pub fn handle_key(&mut self, key: u32) {
        match key {
            KEY_UP => self.apply_action(Action::ExposureDelta(0.20)),
            KEY_DOWN => self.apply_action(Action::ExposureDelta(-0.20)),
            KEY_RIGHT => self.apply_action(Action::VibranceDelta(15.0)),
            KEY_LEFT => self.apply_action(Action::VibranceDelta(-15.0)),
            43 | 61 => self.apply_action(Action::ZoomIn),
            45 => self.apply_action(Action::ZoomOut),
            48 => self.apply_action(Action::ZoomReset),
            99 | 67 => self.apply_action(Action::ToggleCompare), // 'c' / 'C'
            _ => {}
        }
    }

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let st = strings(self.lang);
        let dev_ov = self.ribbon.device_override;

        let tab_file = RibbonTab {
            title: st.tab_file.into(),
            is_file: true,
            groups: vec![
                RibbonGroup {
                    title: st.grp_project.into(),
                    columns: vec![RibbonColumn::Large(RibbonBtn::new(st.reset_doc, Icon::Reset, 64, Action::ResetProject))],
                },
                RibbonGroup {
                    title: st.grp_export.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.export_psd, Icon::Save, 78, Action::ExportPsd).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(st.export_png, Icon::Export, 74, Action::ExportPng)),
                        RibbonColumn::Large(RibbonBtn::new(st.export_jpg, Icon::Doc, 74, Action::ExportJpg)),
                    ],
                },
            ],
        };

        let tab_home = RibbonTab {
            title: st.tab_home.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_brush.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.paint_stroke, Icon::Spark, 74, Action::PaintDemo).accent(true)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Gold", Icon::Spark, 56, Action::SelectBrushColor(0)).active(self.brush_color_idx == 0),
                            Some(RibbonBtn::new("Cyan", Icon::Spark, 56, Action::SelectBrushColor(1)).active(self.brush_color_idx == 1)),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Rose", Icon::Spark, 56, Action::SelectBrushColor(2)).active(self.brush_color_idx == 2),
                            Some(RibbonBtn::new(st.clear_paint, Icon::Reset, 56, Action::ClearPaint)),
                        ),
                    ],
                },
                RibbonGroup {
                    title: st.grp_layer.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.blend_next, Icon::Table, 62, Action::CycleBlendMode)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.opac_dn, Icon::ZoomOut, 62, Action::LayerOpacityDelta(-0.15)),
                            Some(RibbonBtn::new(st.opac_up, Icon::ZoomIn, 62, Action::LayerOpacityDelta(0.15))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(st.toggle_vis, Icon::Paper, 54, Action::ToggleActiveLayerVis)),
                    ],
                },
            ],
        };

        let tab_adjust = RibbonTab {
            title: st.tab_adjust.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_light.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.exp_up, Icon::ZoomIn, 58, Action::ExposureDelta(0.25)),
                            Some(RibbonBtn::new(st.exp_dn, Icon::ZoomOut, 58, Action::ExposureDelta(-0.25))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.con_up, Icon::TrendingUp, 58, Action::ContrastDelta(15.0)),
                            Some(RibbonBtn::new(st.con_dn, Icon::Line, 58, Action::ContrastDelta(-15.0))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: st.grp_color.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.vib_up, Icon::Spark, 58, Action::VibranceDelta(18.0)),
                            Some(RibbonBtn::new(st.vib_dn, Icon::Reset, 58, Action::VibranceDelta(-18.0))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.temp_up, Icon::Sun, 64, Action::TempDelta(20.0)),
                            Some(RibbonBtn::new(st.temp_dn, Icon::Moon, 64, Action::TempDelta(-20.0))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: st.grp_presets.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.preset_natural, Icon::Paper, 64, Action::ApplyPreset(ColorPreset::Natural))
                                .active(self.active_preset == ColorPreset::Natural),
                            Some(
                                RibbonBtn::new(st.preset_golden, Icon::Sun, 64, Action::ApplyPreset(ColorPreset::GoldenHour))
                                    .active(self.active_preset == ColorPreset::GoldenHour),
                            ),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.preset_cyber, Icon::Spark, 62, Action::ApplyPreset(ColorPreset::CyberTeal))
                                .active(self.active_preset == ColorPreset::CyberTeal),
                            Some(
                                RibbonBtn::new(st.preset_noir, Icon::Moon, 62, Action::ApplyPreset(ColorPreset::NoirBw))
                                    .active(self.active_preset == ColorPreset::NoirBw),
                            ),
                        ),
                        RibbonColumn::Large(
                            RibbonBtn::new(st.preset_sepia, Icon::Doc, 58, Action::ApplyPreset(ColorPreset::RetroSepia))
                                .active(self.active_preset == ColorPreset::RetroSepia),
                        ),
                    ],
                },
            ],
        };

        let tab_filter = RibbonTab {
            title: st.tab_filter.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_blur_sharp.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.flt_blur, Icon::Spark, 68, Action::ApplyFilter(FilterKind::GaussianBlur))),
                        RibbonColumn::Large(RibbonBtn::new(st.flt_sharpen, Icon::TrendingUp, 72, Action::ApplyFilter(FilterKind::UnsharpMask)).accent(true)),
                    ],
                },
                RibbonGroup {
                    title: st.grp_stylize.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.flt_mosaic, Icon::Table, 68, Action::ApplyFilter(FilterKind::Mosaic)),
                            Some(RibbonBtn::new(st.flt_emboss, Icon::Margins, 68, Action::ApplyFilter(FilterKind::Emboss))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.flt_edges, Icon::Chart, 68, Action::ApplyFilter(FilterKind::FindEdges)),
                            Some(RibbonBtn::new(st.flt_solarize, Icon::Sun, 68, Action::ApplyFilter(FilterKind::Solarize))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(st.flt_restore, Icon::Undo, 58, Action::RestoreBase)),
                    ],
                },
            ],
        };

        let tab_view = RibbonTab {
            title: st.tab_view.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_zoom.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Zoom +", Icon::ZoomIn, 66, Action::ZoomIn),
                            Some(RibbonBtn::new("Zoom -", Icon::ZoomOut, 66, Action::ZoomOut)),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(st.fit_btn, Icon::PageLandscape, 54, Action::ZoomReset)),
                        RibbonColumn::Large(RibbonBtn::new(st.compare_btn, Icon::Margins, 64, Action::ToggleCompare).active(self.compare_split)),
                    ],
                },
                RibbonGroup {
                    title: st.grp_appearance.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(
                            if self.dark { st.theme_light } else { st.theme_dark },
                            if self.dark { Icon::Sun } else { Icon::Moon },
                            64,
                            Action::ToggleTheme,
                        )),
                        RibbonColumn::Large(RibbonBtn::new(st.panel_btn, Icon::Sidebar, 62, Action::ToggleDrawer).active(self.ribbon.drawer_open)),
                        RibbonColumn::Cluster2 {
                            top: vec![
                                RibbonBtn::new("Auto", Icon::None, 44, Action::SetDevice(DeviceOverride::Auto)).active(dev_ov == DeviceOverride::Auto),
                                RibbonBtn::new("HP", Icon::None, 36, Action::SetDevice(DeviceOverride::Phone)).active(dev_ov == DeviceOverride::Phone),
                                RibbonBtn::new("TAB", Icon::None, 40, Action::SetDevice(DeviceOverride::Tablet)).active(dev_ov == DeviceOverride::Tablet),
                            ],
                            bottom: vec![
                                RibbonBtn::new("PC", Icon::None, 44, Action::SetDevice(DeviceOverride::Desktop)).active(dev_ov == DeviceOverride::Desktop),
                                RibbonBtn::new("TV 10ft", Icon::None, 80, Action::SetDevice(DeviceOverride::Tv)).active(dev_ov == DeviceOverride::Tv),
                            ],
                        },
                    ],
                },
            ],
        };

        let lang_code = if self.lang.is_en() { "EN" } else { "ID" };
        let right_actions = if device == DeviceClass::Phone {
            vec![
                HeaderAction { label: "PSD".into(), icon: Icon::Save, width: 52, accent: true, action: Action::ExportPsd },
                HeaderAction { label: lang_code.into(), icon: Icon::None, width: 34, accent: false, action: Action::ToggleLang },
                HeaderAction { label: if self.dark { "L" } else { "D" }.into(), icon: Icon::None, width: 30, accent: false, action: Action::ToggleTheme },
            ]
        } else {
            vec![
                HeaderAction { label: dev_ov.pill_label(device).into(), icon: Icon::Device, width: 78, accent: false, action: Action::CycleDevice },
                HeaderAction { label: lang_code.into(), icon: Icon::None, width: 38, accent: false, action: Action::ToggleLang },
                HeaderAction {
                    label: if self.dark { st.theme_light } else { st.theme_dark }.into(),
                    icon: if self.dark { Icon::Sun } else { Icon::Moon },
                    width: 72,
                    accent: false,
                    action: Action::ToggleTheme,
                },
            ]
        };

        RibbonSpec {
            badge: "PC",
            app_title: st.app_title,
            subtitle: format!("{}x{} · {} Lyr", self.doc.size.width, self.doc.size.height, self.doc.layers.len()),
            tabs: vec![tab_file, tab_home, tab_adjust, tab_filter, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Save, 24, Action::ExportPsd).accent(true),
                RibbonBtn::new("C", Icon::Margins, 24, Action::ToggleCompare).active(self.compare_split),
            ],
            right_actions,
        }
    }

    pub fn render_frame(&mut self) {
        self.ensure_composited();

        let w = self.width as i32;
        let h = self.height as i32;
        let device = self.device_class();
        let metrics = device.metrics();
        let pal = CraftPalette::photo(self.dark);
        let scale = device.font_scale();

        self.hits.clear();
        let spec = self.build_ribbon_spec(device);
        let mut raw = std::mem::take(&mut self.framebuffer);
        let mut fb = FrameBuf::new(&mut raw, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);

        // 1. Unified Multi-Tab Office Ribbon & Top Bar
        let layout = render_ribbon_chrome(&mut fb, &mut self.fonts, pal, &self.ribbon, &spec);
        self.ribbon_hits = layout.hits;

        // 2. Center Photo Viewport + Right Studio Sidebar (Histogram + Layers + Inspector)
        let body_y = metrics.chrome_h();
        let body_h = (h - body_y - metrics.status_h).max(60);
        let side_w = if metrics.sidebar_docked { metrics.sidebar_w + 18 } else { 0 };
        let vp = UiRect::new(0, body_y, (w - side_w).max(60), body_h);
        self.draw_photo_viewport(&mut fb, vp, &pal, scale);

        // 3. Right Studio Inspector (docked on Desktop/TV, slide-over drawer on Phone/Tablet)
        if metrics.sidebar_docked {
            let sr = UiRect::new(w - side_w, body_y, side_w, body_h);
            self.draw_inspector(&mut fb, sr, &pal, scale);
        } else if self.ribbon.drawer_open {
            fb.fill_rect_alpha(0, body_y, w, body_h, [4, 7, 14], 150);
            let dw = (metrics.sidebar_w + 16).min(w - 32);
            self.hits.push((UiRect::new(0, body_y, (w - dw).max(1), body_h), Action::CloseDrawer));
            let sr = UiRect::new(w - dw, body_y, dw, body_h);
            self.draw_inspector(&mut fb, sr, &pal, scale);
        }

        // 4. Status Bar
        let sy = h - metrics.status_h;
        fb.fill_rect(0, sy, w, metrics.status_h, pal.bar);
        fb.fill_rect(0, sy, w, 1, pal.border);
        let left_status = format!(
            "{}x{} RGB8  |  {} layers  |  {}",
            self.doc.size.width,
            self.doc.size.height,
            self.doc.layers.len(),
            self.status_msg
        );
        let right_status = format!("{}% | {} | PhotoCraft Engine", self.zoom_pct, device.code());
        let rw_txt = self.fonts.measure_width(2, &right_status, 10.0 * scale);
        self.fonts.draw_text(&mut fb, 0, &left_status, 10.5 * scale, 10, sy + 6, (w - rw_txt - 26).max(60), 16, pal.muted);
        if w > 480 {
            self.fonts.draw_text(&mut fb, 2, &right_status, 10.0 * scale, w - rw_txt - 10, sy + 6, rw_txt + 6, 16, pal.accent);
        }

        self.framebuffer = raw;
    }

    fn draw_photo_viewport(&mut self, fb: &mut FrameBuf<'_>, vp: UiRect, pal: &CraftPalette, scale: f32) {
        let Some(comp) = &self.cached_rgba else {
            return;
        };
        let iw = comp.width as f32;
        let ih = comp.height as f32;
        let pad = 18.0;
        let sx = (vp.w as f32 - pad * 2.0).max(40.0) / iw;
        let sy = (vp.h as f32 - pad * 2.0).max(40.0) / ih;
        let fit = sx.min(sy) * (self.zoom_pct as f32 / 100.0);
        let dw = (iw * fit).round().max(1.0) as i32;
        let dh = (ih * fit).round().max(1.0) as i32;
        let ox = vp.x + (vp.w - dw) / 2;
        let oy = vp.y + (vp.h - dh) / 2;
        self.img_draw_rect = UiRect::new(ox, oy, dw, dh);

        // Studio drop-shadow behind canvas frame
        fb.fill_rect(ox + 4, oy + 5, dw, dh, if self.dark { [4, 7, 12] } else { [176, 186, 200] });

        let split_x = ox + dw / 2;
        let y0 = oy.max(vp.y);
        let y1 = (oy + dh).min(vp.y + vp.h);
        let x0 = ox.max(vp.x);
        let x1 = (ox + dw).min(vp.x + vp.w);
        let sw = comp.width as usize;
        let sh_i = comp.height as usize;

        for py in y0..y1 {
            let v = ((py - oy) as f32 / dh.max(1) as f32) * (sh_i.saturating_sub(1) as f32);
            let sy_i = (v.round() as usize).min(sh_i.saturating_sub(1));
            for px in x0..x1 {
                let u = ((px - ox) as f32 / dw.max(1) as f32) * (sw.saturating_sub(1) as f32);
                let sx_i = (u.round() as usize).min(sw.saturating_sub(1));
                let src_img = if self.compare_split && px < split_x {
                    &self.original_rgba
                } else {
                    comp
                };
                let si = (sy_i * sw + sx_i) * 4;
                let di = ((py * fb.width + px) * 4) as usize;
                fb.pixels[di] = src_img.pixels[si];
                fb.pixels[di + 1] = src_img.pixels[si + 1];
                fb.pixels[di + 2] = src_img.pixels[si + 2];
                fb.pixels[di + 3] = 255;
            }
        }

        fb.stroke_rect(x0, y0, (x1 - x0).max(1), (y1 - y0).max(1), pal.border);

        if self.compare_split && split_x > x0 && split_x < x1 {
            let st = strings(self.lang);
            fb.fill_rect(split_x - 1, y0, 2, (y1 - y0).max(1), pal.accent);
            let pw = (74.0 * scale) as i32;
            let ph = (22.0 * scale) as i32;
            fb.fill_round_rect(x0 + 10, y0 + 10, pw, ph, 4, [15, 23, 36], Some(pal.border));
            fb.fill_round_rect(x1 - pw - 10, y0 + 10, pw, ph, 4, pal.accent, None);
            self.fonts.draw_text(fb, 1, st.before_lbl, 10.0 * scale, x0 + 18, y0 + 15, pw - 10, 14, [241, 247, 255]);
            self.fonts.draw_text(fb, 1, st.after_lbl, 10.0 * scale, x1 - pw - 2, y0 + 15, pw - 10, 14, pal.accent_ink);
        }
    }

    fn draw_inspector(&mut self, fb: &mut FrameBuf<'_>, r: UiRect, pal: &CraftPalette, scale: f32) {
        let st = strings(self.lang);
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x, r.y, 1, r.h, pal.border);

        let pad = 10;
        let cw = r.w - pad * 2;
        let mut cy = r.y + 10;

        // 1. Live 256-Bin RGB Histogram (`photocraft_algo::histogram::RgbHistogram`)
        self.fonts.draw_text(fb, 1, st.sidebar_hist, 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (16.0 * scale) as i32;

        let hist_h = (82.0 * scale) as i32;
        let hr = UiRect::new(r.x + pad, cy, cw, hist_h);
        fb.fill_round_rect(hr.x, hr.y, hr.w, hr.h, 6, if self.dark { [9, 14, 22] } else { [234, 240, 248] }, Some(pal.border));

        let mut peak = 1u64;
        for c in 0..3 {
            for b in 2..(BINS - 2) {
                peak = peak.max(self.cached_hist.channels[c][b]);
            }
        }
        let inner_w = (hr.w - 8).max(16);
        let inner_h = (hr.h - 10).max(16);
        for dx in 0..inner_w {
            let bin = ((dx as usize) * (BINS - 1)) / (inner_w as usize);
            let rr = ((self.cached_hist.channels[0][bin] as f64 / peak as f64).min(1.0) * inner_h as f64) as i32;
            let gg = ((self.cached_hist.channels[1][bin] as f64 / peak as f64).min(1.0) * inner_h as f64) as i32;
            let bb = ((self.cached_hist.channels[2][bin] as f64 / peak as f64).min(1.0) * inner_h as f64) as i32;
            let px = hr.x + 4 + dx;
            let base_y = hr.y + hr.h - 4;
            if rr > 0 {
                fb.fill_rect_alpha(px, base_y - rr, 1, rr, [239, 68, 68], 130);
            }
            if gg > 0 {
                fb.fill_rect_alpha(px, base_y - gg, 1, gg, [34, 197, 94], 115);
            }
            if bb > 0 {
                fb.fill_rect_alpha(px, base_y - bb, 1, bb, [56, 189, 248], 130);
            }
        }
        cy += hist_h + 10;

        // 2. Active Adjustments Readout Card
        self.fonts.draw_text(fb, 1, st.sidebar_inspector, 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (16.0 * scale) as i32;

        let (ev, con) = match self.doc.layers.get(2).map(|l| &l.content) {
            Some(LayerContent::Adjustment(Adjustment::Light { exposure, contrast, .. })) => (*exposure, *contrast),
            _ => (0.0, 0.0),
        };
        let (vib, temp) = match self.doc.layers.get(3).map(|l| &l.content) {
            Some(LayerContent::Adjustment(Adjustment::Vibrance { vibrance, temperature, .. })) => (*vibrance, *temperature),
            _ => (0.0, 0.0),
        };
        let card_h = (66.0 * scale) as i32;
        let card = UiRect::new(r.x + pad, cy, cw, card_h);
        fb.fill_round_rect(card.x, card.y, card.w, card.h, 6, pal.card, Some(pal.border));
        let l1 = format!("EV: {:+.2}   Con: {:+.0}", ev, con);
        let l2 = format!("Vib: {:+.0}   Temp: {:+.0}", vib, temp);
        let l3 = format!("Filter: {}", self.last_filter);
        self.fonts.draw_text(fb, 2, &l1, 10.4 * scale, card.x + 8, card.y + 8, card.w - 14, 16, pal.ink);
        self.fonts.draw_text(fb, 2, &l2, 10.4 * scale, card.x + 8, card.y + (26.0 * scale) as i32, card.w - 14, 16, pal.ink);
        self.fonts.draw_text(fb, 2, &l3, 9.8 * scale, card.x + 8, card.y + (44.0 * scale) as i32, card.w - 14, 16, pal.muted);
        cy += card_h + 10;

        // Divider
        fb.fill_rect(r.x + pad, cy, cw, 1, pal.divider);
        cy += 9;

        // 3. Interactive Photoshop-Order Layers Panel (top layer first)
        self.fonts.draw_text(fb, 1, st.sidebar_layers, 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (18.0 * scale) as i32;

        let row_h = (34.0 * scale) as i32;
        for idx in (0..self.doc.layers.len()).rev() {
            if cy + row_h > r.y + r.h - 6 {
                break;
            }
            let l = &self.doc.layers[idx];
            let active = idx == self.active_layer;
            let row = UiRect::new(r.x + pad, cy, cw, row_h);
            let bg = if active { pal.accent } else { pal.card };
            let fg = if active { pal.accent_ink } else { pal.ink };
            let sub_fg = if active { [224, 248, 255] } else { pal.muted };
            let border = if active { None } else { Some(pal.border) };
            fb.fill_round_rect(row.x, row.y, row.w, row.h, 6, bg, border);

            let eye_r = UiRect::new(row.x + 5, row.y + 6, 26, row_h - 12);
            fb.fill_round_rect(
                eye_r.x,
                eye_r.y,
                eye_r.w,
                eye_r.h,
                4,
                if l.visible {
                    if active { [255, 255, 255] } else { pal.btn }
                } else {
                    pal.desk
                },
                None,
            );
            self.fonts.draw_text(
                fb,
                2,
                if l.visible { "ON" } else { "--" },
                9.0 * scale,
                eye_r.x + 4,
                eye_r.y + 4,
                22,
                14,
                if l.visible { pal.accent } else { pal.muted },
            );
            self.hits.push((eye_r, Action::ToggleLayerVis(idx)));

            let kind = match &l.content {
                LayerContent::Raster(_) => "PX",
                LayerContent::Adjustment(_) => "ADJ",
                LayerContent::Fill(_) => "GRD",
                _ => "LYR",
            };
            let title = format!("[{kind}] {}", l.name);
            let meta = format!("{:?}  ·  {}%", l.blend, (l.opacity * 100.0).round() as i32);
            self.fonts.draw_text(fb, if active { 1 } else { 0 }, &title, 10.6 * scale, row.x + 37, row.y + 4, row.w - 42, 16, fg);
            self.fonts.draw_text(fb, 2, &meta, 9.2 * scale, row.x + 37, row.y + (19.0 * scale) as i32, row.w - 42, 14, sub_fg);

            let sel_r = UiRect::new(row.x + 34, row.y, row.w - 34, row.h);
            self.hits.push((sel_r, Action::SelectLayer(idx)));
            cy += row_h + 4;
        }
    }
}
