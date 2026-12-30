//! DesignCraft UI powered by `craft-bz-ui` (`render_ribbon_chrome` 5-Tab Office Ribbon +
//! Phone/Tablet/Desktop/TV Responsive Chrome) and live `designcraft-render` Vello CPU page rendering.

use std::collections::HashMap;
use std::path::Path;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect as UiRect,
    RibbonBtn, RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab,
    TextPainter, render_ribbon_chrome,
};
use designcraft_compose::Cache;
use designcraft_doc::{
    Align, Content, Document, Fill, Item, ItemId, ParaAttrs, ParaFormat, Shape, SpreadRef,
    Stroke, StrokeAlign,
};
use designcraft_geom::{Affine, Rect as DcRect, shapes};
use designcraft_pdf::{Marks, PdfOptions, export_pdf};
use designcraft_render::{Placed, RenderOptions, Rendered, Renderer};
use fontdue::{Font, FontSettings};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::docs::{DocTemplate, EDITORIAL_SWATCHES, build_document};
use crate::i18n::{Lang, strings};

struct FontPair {
    regular: Font,
    bold: Font,
    mono: Font,
    cache: HashMap<(u8, u16, char), (fontdue::Metrics, Vec<u8>)>,
}

impl FontPair {
    fn new() -> Self {
        // Reuse genuine OFL fonts already bundled in `designcraft-fonts` — zero duplicate bloat!
        let bundled = designcraft_fonts::bundled();
        let regular = Font::from_bytes(bundled[0], FontSettings::default()).expect("regular font");
        let bold = Font::from_bytes(*bundled.get(1).unwrap_or(&bundled[0]), FontSettings::default()).expect("bold font");
        let mono = Font::from_bytes(*bundled.get(0).unwrap_or(&bundled[0]), FontSettings::default()).expect("mono font");
        Self {
            regular,
            bold,
            mono,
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
    SelectTemplate(DocTemplate),
    SelectPage(usize),
    SelectItem(usize),
    PrevItem,
    NextItem,
    DeleteSelected,
    ApplySwatch(usize),
    OpacityDelta(f32),
    RotateDelta(f64),
    InsertTextFrame,
    InsertRect,
    InsertOval,
    InsertQuote,
    AddPage,
    ToggleGuides,
    ToggleBleed,
    ToggleCropMarks,
    TogglePreview,
    ToggleOverprint,
    ZoomIn,
    ZoomOut,
    ZoomReset,
    ExportPdf,
    ExportPng,
}

pub struct DesignCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub template: DocTemplate,
    pub doc: Document,
    pub compose_cache: Cache,
    pub renderer: Renderer,
    pub page_idx: usize,
    pub selected_item_idx: Option<usize>,
    pub show_guides: bool,
    pub show_bleed: bool,
    pub crop_marks: bool,
    pub preview_mode: bool,
    pub overprint_preview: bool,
    pub zoom_pct: i32,
    pub ribbon: RibbonState,
    pub status_msg: String,
    pub render_dirty: bool,
    cached_render: Option<Rendered>,
    cached_canvas_key: (u32, u32, usize, i32, bool, bool, bool),
    cached_view: Affine,
    cached_viewport: UiRect,
    fonts: FontPair,
    ribbon_hits: Vec<(UiRect, RibbonHit<Action>)>,
    hits: Vec<(UiRect, Action)>,
}

impl DesignCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        let template = DocTemplate::Magazine;
        let doc = build_document(template, lang);
        let status_msg = strings(lang).status_ready.to_string();
        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark,
            template,
            doc,
            compose_cache: Cache::new(),
            renderer: Renderer::new(),
            page_idx: 0,
            selected_item_idx: Some(0),
            show_guides: true,
            show_bleed: true,
            crop_marks: true,
            preview_mode: false,
            overprint_preview: false,
            zoom_pct: 100,
            ribbon: RibbonState::default(),
            status_msg,
            render_dirty: true,
            cached_render: None,
            cached_canvas_key: (0, 0, usize::MAX, 0, false, false, false),
            cached_view: Affine::IDENTITY,
            cached_viewport: UiRect::new(0, 0, 1, 1),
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
        self.render_dirty = true;
    }

    pub fn set_ribbon_tab(&mut self, tab: usize) {
        self.ribbon.active_tab = tab.min(4);
        self.ribbon.phone_page = 0;
    }

    pub fn select_page(&mut self, idx: usize) {
        if self.doc.spreads.is_empty() {
            return;
        }
        self.page_idx = idx.min(self.doc.spreads.len() - 1);
        let count = self.doc.spreads[self.page_idx].items.len();
        self.selected_item_idx = if count > 0 { Some(0) } else { None };
        self.render_dirty = true;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        if w > 0 && h > 0 {
            self.width = w;
            self.height = h;
            self.framebuffer.resize((w as usize) * (h as usize) * 4, 0);
            self.render_dirty = true;
        }
    }

    pub fn export_pdf_bytes(&self) -> Result<Vec<u8>, String> {
        let opts = PdfOptions {
            bleed: self.show_bleed,
            marks: if self.crop_marks { Marks::ALL } else { Marks::NONE },
            compress: true,
            title: Some(self.doc.title.clone()),
            author: Some("DesignCraft for Buitenzorg OS".into()),
            ..PdfOptions::default()
        };
        export_pdf(&self.doc, &self.compose_cache, &opts).map_err(|e| e.to_string())
    }

    pub fn export_current_page_png(&mut self, w: u32, h: u32) -> Vec<u8> {
        let sr = SpreadRef::Doc(self.page_idx.min(self.doc.spreads.len().saturating_sub(1)));
        let Some(sp) = self.doc.spread(sr) else {
            return Vec::new();
        };
        let b = sp.bounds();
        let pad = 16.0;
        let sx = (w as f64 - pad * 2.0) / b.width().max(1.0);
        let sy = (h as f64 - pad * 2.0) / b.height().max(1.0);
        let scale = sx.min(sy);
        let ox = (w as f64 - b.width() * scale) * 0.5 - b.x0 * scale;
        let oy = (h as f64 - b.height() * scale) * 0.5 - b.y0 * scale;
        let view = Affine::translate((ox, oy)) * Affine::scale(scale);
        let placed = [Placed { spread: sr, xf: Affine::IDENTITY }];
        let opts = RenderOptions {
            background: Some([255, 255, 255, 255]),
            paper: true,
            printing_only: true,
            page_shadow: false,
            overprint_preview: self.overprint_preview,
            ..RenderOptions::default()
        };
        let rendered = self.renderer.render(&self.doc, &self.compose_cache, &placed, (w, h), view, &opts);
        rendered.to_png()
    }

    fn selected_item_id(&self) -> Option<ItemId> {
        let sp = self.doc.spreads.get(self.page_idx)?;
        let idx = self.selected_item_idx?;
        sp.items.get(idx).map(|it| it.id)
    }

    pub fn apply_action(&mut self, action: Action) {
        let st = strings(self.lang);
        match action {
            Action::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
            Action::CloseDrawer => self.ribbon.drawer_open = false,
            Action::ToggleTheme => {
                self.dark = !self.dark;
                self.render_dirty = true;
            }
            Action::ToggleLang => {
                self.lang = self.lang.toggle();
                self.doc = build_document(self.template, self.lang);
                self.compose_cache = Cache::new();
                self.renderer.clear_caches();
                self.page_idx = self.page_idx.min(self.doc.spreads.len().saturating_sub(1));
                self.selected_item_idx = Some(0);
                self.status_msg = strings(self.lang).status_ready.to_string();
                self.render_dirty = true;
            }
            Action::CycleDevice => {
                self.ribbon.device_override = self.ribbon.device_override.cycle();
                self.ribbon.drawer_open = false;
                self.render_dirty = true;
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::SelectTemplate(tpl) => {
                self.template = tpl;
                self.doc = build_document(tpl, self.lang);
                self.compose_cache = Cache::new();
                self.renderer.clear_caches();
                self.page_idx = 0;
                self.selected_item_idx = Some(0);
                self.status_msg = format!("{} — {}", self.doc.title, st.status_ready);
                self.render_dirty = true;
            }
            Action::SelectPage(p) => {
                self.select_page(p);
                self.ribbon.drawer_open = false;
            }
            Action::SelectItem(idx) => {
                if let Some(sp) = self.doc.spreads.get(self.page_idx) {
                    if idx < sp.items.len() {
                        self.selected_item_idx = Some(idx);
                        self.status_msg = format!("Selected: {}", sp.items[idx].name);
                    }
                }
            }
            Action::PrevItem => {
                if let Some(sp) = self.doc.spreads.get(self.page_idx) {
                    if !sp.items.is_empty() {
                        let cur = self.selected_item_idx.unwrap_or(0);
                        let next = if cur == 0 { sp.items.len() - 1 } else { cur - 1 };
                        self.selected_item_idx = Some(next);
                        self.status_msg = format!("Selected: {}", sp.items[next].name);
                    }
                }
            }
            Action::NextItem => {
                if let Some(sp) = self.doc.spreads.get(self.page_idx) {
                    if !sp.items.is_empty() {
                        let cur = self.selected_item_idx.unwrap_or(0);
                        let next = (cur + 1) % sp.items.len();
                        self.selected_item_idx = Some(next);
                        self.status_msg = format!("Selected: {}", sp.items[next].name);
                    }
                }
            }
            Action::DeleteSelected => {
                if let Some(id) = self.selected_item_id() {
                    let _ = self.doc.remove_item(id);
                    let count = self.doc.spreads.get(self.page_idx).map(|s| s.items.len()).unwrap_or(0);
                    self.selected_item_idx = if count > 0 { Some(0) } else { None };
                    self.render_dirty = true;
                    self.status_msg = if self.lang.is_en() { "Item deleted".into() } else { "Objek dihapus".into() };
                }
            }
            Action::ApplySwatch(sw_idx) => {
                if let Some(&(sw_name, _, _)) = EDITORIAL_SWATCHES.get(sw_idx) {
                    if let Some(id) = self.selected_item_id() {
                        if let Some(it) = self.doc.item_mut(id) {
                            it.fill = Fill::swatch(sw_name);
                            self.render_dirty = true;
                            self.status_msg = format!("Fill -> {sw_name}");
                        }
                    }
                }
            }
            Action::OpacityDelta(delta) => {
                if let Some(id) = self.selected_item_id() {
                    if let Some(it) = self.doc.item_mut(id) {
                        it.opacity = (it.opacity + delta).clamp(0.15, 1.0);
                        let pct = (it.opacity * 100.0).round() as i32;
                        self.render_dirty = true;
                        self.status_msg = format!("Opacity: {pct}%");
                    }
                }
            }
            Action::RotateDelta(deg) => {
                if let Some(id) = self.selected_item_id() {
                    if let Some(it) = self.doc.item_mut(id) {
                        if let Some(b) = it.path.bounds() {
                            let c = b.center();
                            let rot = Affine::translate((c.x, c.y))
                                * Affine::rotate(deg.to_radians())
                                * Affine::translate((-c.x, -c.y));
                            it.xf = it.xf * rot;
                            self.render_dirty = true;
                            self.status_msg = format!("Rotate {:+.0} deg", deg);
                        }
                    }
                }
            }
            Action::InsertTextFrame => {
                let sr = SpreadRef::Doc(self.page_idx);
                let lid = self.doc.default_layer();
                let n = self.doc.spreads[self.page_idx].items.len();
                let y = 120.0 + ((n % 5) as f64) * 58.0;
                let text = if self.lang.is_en() {
                    "New Editorial Note — Crafted with DesignCraft & HarfRust."
                } else {
                    "Catatan Editorial Baru — Ditata oleh DesignCraft & HarfRust."
                };
                let para = ParaFormat {
                    para: ParaAttrs {
                        align: Some(Align::Left),
                        hyphenate: Some(false),
                        ..Default::default()
                    },
                    ..Default::default()
                };
                if let Ok((iid, sid)) = self.doc.add_text_frame(sr, DcRect::new(64.0, y, 360.0, y + 66.0), lid, text, para) {
                    if let Some(story) = self.doc.story_mut(sid) {
                        story.format_chars(0..text.len(), |f| {
                            f.over.font_family = Some("Inter".into());
                            f.over.font_style = Some("SemiBold".into());
                            f.over.size = Some(13.0);
                            f.over.fill = Some("Deep Indigo".into());
                        });
                    }
                    if let Some(it) = self.doc.item_mut(iid) {
                        it.name = format!("Text Frame {}", n + 1);
                        it.fill = Fill::swatch("Soft Lilac");
                        it.stroke = Stroke {
                            swatch: "Editorial Violet".into(),
                            weight: 1.2,
                            align: StrokeAlign::Inside,
                            ..Stroke::none()
                        };
                    }
                    self.selected_item_idx = Some(self.doc.spreads[self.page_idx].items.len().saturating_sub(1));
                    self.render_dirty = true;
                    self.status_msg = if self.lang.is_en() { "Inserted Text Frame".into() } else { "Bingkai Teks ditambahkan".into() };
                }
            }
            Action::InsertRect => {
                let sr = SpreadRef::Doc(self.page_idx);
                let lid = self.doc.default_layer();
                let n = self.doc.spreads[self.page_idx].items.len();
                let x = 90.0 + ((n % 4) as f64) * 44.0;
                let y = 180.0 + ((n % 4) as f64) * 44.0;
                let id = ItemId(self.doc.alloc());
                let mut it = Item::new(id, lid, Shape::Rectangle, shapes::rectangle(DcRect::new(x, y, x + 150.0, y + 92.0)));
                it.name = format!("Accent Box {}", n + 1);
                it.fill = Fill::swatch("Editorial Violet");
                it.opacity = 0.85;
                let _ = self.doc.insert_item(sr, it, None);
                self.selected_item_idx = Some(self.doc.spreads[self.page_idx].items.len().saturating_sub(1));
                self.render_dirty = true;
            }
            Action::InsertOval => {
                let sr = SpreadRef::Doc(self.page_idx);
                let lid = self.doc.default_layer();
                let n = self.doc.spreads[self.page_idx].items.len();
                let x = 350.0 + ((n % 3) as f64) * 28.0;
                let y = 210.0 + ((n % 3) as f64) * 32.0;
                let id = ItemId(self.doc.alloc());
                let mut it = Item::new(id, lid, Shape::Oval, shapes::ellipse(DcRect::new(x, y, x + 110.0, y + 110.0)));
                it.name = format!("Badge Oval {}", n + 1);
                it.fill = Fill::swatch("Studio Magenta");
                it.opacity = 0.88;
                let _ = self.doc.insert_item(sr, it, None);
                self.selected_item_idx = Some(self.doc.spreads[self.page_idx].items.len().saturating_sub(1));
                self.render_dirty = true;
            }
            Action::InsertQuote => {
                let sr = SpreadRef::Doc(self.page_idx);
                let lid = self.doc.default_layer();
                let n = self.doc.spreads[self.page_idx].items.len();
                let quote = if self.lang.is_en() {
                    "\"Design is intelligence made visible.\""
                } else {
                    "\"Desain adalah kecerdasan yang dapat dilihat.\""
                };
                if let Ok((iid, sid)) = self.doc.add_text_frame(sr, DcRect::new(72.0, 560.0, 510.0, 646.0), lid, quote, ParaFormat::default()) {
                    if let Some(story) = self.doc.story_mut(sid) {
                        story.format_chars(0..quote.len(), |f| {
                            f.over.font_family = Some("Source Serif 4".into());
                            f.over.font_style = Some("Bold".into());
                            f.over.size = Some(19.0);
                            f.over.fill = Some("[Paper]".into());
                        });
                    }
                    if let Some(it) = self.doc.item_mut(iid) {
                        it.name = format!("Pull Quote {}", n + 1);
                        it.fill = Fill::swatch("Bogor Emerald");
                    }
                    self.selected_item_idx = Some(self.doc.spreads[self.page_idx].items.len().saturating_sub(1));
                    self.render_dirty = true;
                }
            }
            Action::AddPage => {
                let after = Some(self.doc.page_count().saturating_sub(1));
                if self.doc.insert_pages(after, 1, None).is_ok() {
                    let new_idx = self.doc.spreads.len().saturating_sub(1);
                    self.page_idx = new_idx;
                    self.selected_item_idx = None;
                    self.render_dirty = true;
                    self.status_msg = format!("{} {} ({})", st.page_word, new_idx + 1, self.doc.spreads.len());
                }
            }
            Action::ToggleGuides => self.show_guides = !self.show_guides,
            Action::ToggleBleed => self.show_bleed = !self.show_bleed,
            Action::ToggleCropMarks => self.crop_marks = !self.crop_marks,
            Action::TogglePreview => {
                self.preview_mode = !self.preview_mode;
                self.render_dirty = true;
            }
            Action::ToggleOverprint => {
                self.overprint_preview = !self.overprint_preview;
                self.render_dirty = true;
            }
            Action::ZoomIn => {
                self.zoom_pct = (self.zoom_pct + 15).min(200);
                self.render_dirty = true;
            }
            Action::ZoomOut => {
                self.zoom_pct = (self.zoom_pct - 15).max(55);
                self.render_dirty = true;
            }
            Action::ZoomReset => {
                self.zoom_pct = 100;
                self.render_dirty = true;
            }
            Action::ExportPdf => {
                let done = self.export_pdf_bytes().map_err(|e| e.to_string());
                self.save_export("DESIGN", "pdf", done);
            }
            Action::ExportPng => {
                let png = self.export_current_page_png(794, 1123);
                self.save_export("DCPAGE", "png", Ok(png));
            }
        }
    }

    /// Saves an exported file to the disk and says where it went, or why not.
    fn save_export(&mut self, stem: &str, ext: &str, bytes: Result<Vec<u8>, String>) {
        let done = bytes.and_then(|b| Ok((b.len(), craft_bz_ui::save_document(stem, ext, &b)?)));
        let kind = ext.to_uppercase();
        self.status_msg = match done {
            Ok((n, path)) => format!("{kind} OK: {} KB -> {path}", n / 1024),
            Err(e) => format!("{kind} Error: {e}"),
        };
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
        // Hit-test page items on the canvas
        if self.cached_viewport.contains(x, y) {
            let lx = (x - self.cached_viewport.x) as f64;
            let ly = (y - self.cached_viewport.y) as f64;
            let pt = self.cached_view.inverse() * designcraft_geom::Point::new(lx, ly);
            if let Some(sp) = self.doc.spreads.get(self.page_idx) {
                for (i, it) in sp.items.iter().enumerate().rev() {
                    if let Some(raw_b) = it.path.bounds() {
                        let b = it.xf.transform_rect_bbox(raw_b);
                        if b.contains(pt) {
                            self.selected_item_idx = Some(i);
                            self.status_msg = format!("Selected: {}", it.name);
                            return;
                        }
                    }
                }
            }
        }
    }

    pub fn handle_wheel(&mut self, dy: i32) {
        // positive = the wheel turned away from the user: back towards the first page
        if dy < 0 && self.page_idx + 1 < self.doc.spreads.len() {
            self.select_page(self.page_idx + 1);
        } else if dy > 0 && self.page_idx > 0 {
            self.select_page(self.page_idx - 1);
        }
    }

    pub fn handle_key(&mut self, key: u32) {
        match key {
            KEY_RIGHT | KEY_PGDN | KEY_DOWN => {
                if self.page_idx + 1 < self.doc.spreads.len() {
                    self.select_page(self.page_idx + 1);
                }
            }
            KEY_LEFT | KEY_PGUP | KEY_UP => {
                if self.page_idx > 0 {
                    self.select_page(self.page_idx - 1);
                }
            }
            KEY_HOME => self.select_page(0),
            KEY_END => self.select_page(self.doc.spreads.len().saturating_sub(1)),
            43 | 61 => self.apply_action(Action::ZoomIn),  // '+' / '='
            45 => self.apply_action(Action::ZoomOut),      // '-'
            48 => self.apply_action(Action::ZoomReset),    // '0'
            103 | 71 => self.apply_action(Action::ToggleGuides), // 'g' / 'G'
            112 | 80 => self.apply_action(Action::TogglePreview), // 'p' / 'P'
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
                    title: st.grp_templates.into(),
                    columns: vec![
                        RibbonColumn::Large(
                            RibbonBtn::new(st.tpl_magazine, Icon::Doc, 64, Action::SelectTemplate(DocTemplate::Magazine))
                                .active(self.template == DocTemplate::Magazine),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.tpl_brochure, Icon::Table, 76, Action::SelectTemplate(DocTemplate::Brochure))
                                .active(self.template == DocTemplate::Brochure),
                            Some(
                                RibbonBtn::new(st.tpl_poster, Icon::Spark, 76, Action::SelectTemplate(DocTemplate::Poster))
                                    .active(self.template == DocTemplate::Poster),
                            ),
                        ),
                    ],
                },
                RibbonGroup {
                    title: st.grp_export.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.export_pdf, Icon::Pdf, 74, Action::ExportPdf).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(st.export_png, Icon::Export, 74, Action::ExportPng)),
                    ],
                },
            ],
        };

        let tab_home = RibbonTab {
            title: st.tab_home.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_select.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.prev_item, Icon::Undo, 66, Action::PrevItem),
                            Some(RibbonBtn::new(st.next_item, Icon::Redo, 66, Action::NextItem)),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(st.delete_item, Icon::Reset, 54, Action::DeleteSelected)),
                    ],
                },
                RibbonGroup {
                    title: st.grp_swatch.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Violet", Icon::Spark, 64, Action::ApplySwatch(0)),
                            Some(RibbonBtn::new("Magenta", Icon::Spark, 64, Action::ApplySwatch(1))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Indigo", Icon::Spark, 64, Action::ApplySwatch(2)),
                            Some(RibbonBtn::new("Emerald", Icon::Spark, 64, Action::ApplySwatch(3))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Amber", Icon::Spark, 60, Action::ApplySwatch(4)),
                            Some(RibbonBtn::new("Ivory", Icon::Spark, 60, Action::ApplySwatch(5))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: st.grp_transform.into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.opacity_dn, Icon::ZoomOut, 64, Action::OpacityDelta(-0.15)),
                            Some(RibbonBtn::new(st.opacity_up, Icon::ZoomIn, 64, Action::OpacityDelta(0.15))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(st.rot_l, Icon::Undo, 64, Action::RotateDelta(-10.0)),
                            Some(RibbonBtn::new(st.rot_r, Icon::Redo, 64, Action::RotateDelta(10.0))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: st.grp_guides.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.guides_btn, Icon::Margins, 64, Action::ToggleGuides).active(self.show_guides)),
                        RibbonColumn::Large(RibbonBtn::new(st.preview_btn, Icon::Paper, 66, Action::TogglePreview).active(self.preview_mode)),
                    ],
                },
            ],
        };

        let tab_insert = RibbonTab {
            title: st.tab_insert.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_frames.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.add_text, Icon::Doc, 58, Action::InsertTextFrame).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(st.add_rect, Icon::Table, 58, Action::InsertRect)),
                        RibbonColumn::Large(RibbonBtn::new(st.add_oval, Icon::Spark, 58, Action::InsertOval)),
                        RibbonColumn::Large(RibbonBtn::new(st.add_quote, Icon::AlignJustify, 64, Action::InsertQuote)),
                    ],
                },
                RibbonGroup {
                    title: st.grp_pages.into(),
                    columns: vec![RibbonColumn::Large(RibbonBtn::new(st.add_page, Icon::PageBreak, 62, Action::AddPage))],
                },
            ],
        };

        let tab_layout = RibbonTab {
            title: st.tab_layout.into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: st.grp_guides.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.guides_btn, Icon::Margins, 68, Action::ToggleGuides).active(self.show_guides)),
                        RibbonColumn::Large(RibbonBtn::new(st.bleed_btn, Icon::PagePortrait, 78, Action::ToggleBleed).active(self.show_bleed)),
                    ],
                },
                RibbonGroup {
                    title: st.grp_prepress.into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(st.marks_btn, Icon::Pdf, 86, Action::ToggleCropMarks).active(self.crop_marks)),
                        RibbonColumn::Large(RibbonBtn::new(st.overprint_btn, Icon::Spark, 78, Action::ToggleOverprint).active(self.overprint_preview)),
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
                        RibbonColumn::Large(RibbonBtn::new(st.fit_btn, Icon::PagePortrait, 54, Action::ZoomReset)),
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
                HeaderAction { label: "PDF".into(), icon: Icon::Pdf, width: 50, accent: true, action: Action::ExportPdf },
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
            badge: "DS",
            app_title: st.app_title,
            subtitle: format!("{} {}/{}", st.page_word, self.page_idx + 1, self.doc.spreads.len().max(1)),
            tabs: vec![tab_file, tab_home, tab_insert, tab_layout, tab_view],
            qat: vec![
                RibbonBtn::new("P", Icon::Pdf, 24, Action::ExportPdf).accent(true),
                RibbonBtn::new("G", Icon::Margins, 24, Action::ToggleGuides).active(self.show_guides),
            ],
            right_actions,
        }
    }

    fn ensure_rendered(&mut self, vw: u32, vh: u32) {
        let key = (vw, vh, self.page_idx, self.zoom_pct, self.preview_mode, self.overprint_preview, self.dark);
        if !self.render_dirty && self.cached_render.is_some() && self.cached_canvas_key == key {
            return;
        }
        let sr = SpreadRef::Doc(self.page_idx.min(self.doc.spreads.len().saturating_sub(1)));
        let Some(sp) = self.doc.spread(sr) else {
            return;
        };
        let b = sp.bounds();
        let bleed = if self.show_bleed { 12.0 } else { 0.0 };
        let margin = 20.0 + bleed;
        let fit_sx = (vw as f64 - margin * 2.0).max(40.0) / b.width().max(1.0);
        let fit_sy = (vh as f64 - margin * 2.0).max(40.0) / b.height().max(1.0);
        let scale = fit_sx.min(fit_sy) * (self.zoom_pct as f64 / 100.0);
        let ox = (vw as f64 - b.width() * scale) * 0.5 - b.x0 * scale;
        let oy = (vh as f64 - b.height() * scale) * 0.5 - b.y0 * scale;
        let view = Affine::translate((ox, oy)) * Affine::scale(scale);
        let placed = [Placed { spread: sr, xf: Affine::IDENTITY }];
        let pal = CraftPalette::design(self.dark);
        let opts = RenderOptions {
            background: Some([pal.desk[0], pal.desk[1], pal.desk[2], 255]),
            paper: true,
            printing_only: self.preview_mode,
            page_shadow: true,
            overprint_preview: self.overprint_preview,
            ..RenderOptions::default()
        };
        let rendered = self.renderer.render(&self.doc, &self.compose_cache, &placed, (vw, vh), view, &opts);
        self.cached_render = Some(rendered);
        self.cached_view = view;
        self.cached_canvas_key = key;
        self.render_dirty = false;
    }

    pub fn render_frame(&mut self) {
        let w = self.width as i32;
        let h = self.height as i32;
        let device = self.device_class();
        let metrics = device.metrics();
        let pal = CraftPalette::design(self.dark);
        let st = strings(self.lang);
        let scale = device.font_scale();

        self.hits.clear();
        let body_y = metrics.chrome_h();
        let body_h = (h - body_y - metrics.status_h).max(60);
        let side_w = if metrics.sidebar_docked { metrics.sidebar_w } else { 0 };
        let vp = UiRect::new(side_w, body_y, (w - side_w).max(60), body_h);
        self.cached_viewport = vp;
        self.ensure_rendered(vp.w as u32, vp.h as u32);

        let spec = self.build_ribbon_spec(device);
        let mut raw = std::mem::take(&mut self.framebuffer);
        let mut fb = FrameBuf::new(&mut raw, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);

        // 1. Unified Multi-Tab Office Ribbon & Top Bar
        let layout = render_ribbon_chrome(&mut fb, &mut self.fonts, pal, &self.ribbon, &spec);
        self.ribbon_hits = layout.hits;

        // 2. Blit Vello CPU rendered page onto center viewport
        if let Some(rendered) = &self.cached_render {
            let rw = rendered.width as i32;
            let rh = rendered.height as i32;
            let cw = rw.min(vp.w);
            let ch = rh.min(vp.h);
            for py in 0..ch {
                let dst_y = vp.y + py;
                if dst_y < 0 || dst_y >= fb.height {
                    continue;
                }
                for px in 0..cw {
                    let dst_x = vp.x + px;
                    if dst_x < 0 || dst_x >= fb.width {
                        continue;
                    }
                    let si = ((py * rw + px) * 4) as usize;
                    let di = ((dst_y * fb.width + dst_x) * 4) as usize;
                    fb.pixels[di] = rendered.pixels[si];
                    fb.pixels[di + 1] = rendered.pixels[si + 1];
                    fb.pixels[di + 2] = rendered.pixels[si + 2];
                    fb.pixels[di + 3] = 255;
                }
            }
        }

        // 3. Non-printing DesignCraft Studio Overlays (Bleed, Margin Guides, Column Gutters, Selection)
        if !self.preview_mode {
            self.draw_canvas_overlays(&mut fb, vp, &pal);
        }

        // 4. Left Sidebar (Pages, Swatches, Layers/Items) — docked on PC/TV, slide-over on Phone/Tablet
        if metrics.sidebar_docked {
            let sr = UiRect::new(0, body_y, metrics.sidebar_w, body_h);
            self.draw_sidebar(&mut fb, sr, &pal, scale);
        } else if self.ribbon.drawer_open {
            fb.fill_rect_alpha(0, body_y, w, body_h, [4, 7, 14], 150);
            let dw = metrics.sidebar_w.min(w - 36);
            self.hits.push((UiRect::new(dw, body_y, (w - dw).max(1), body_h), Action::CloseDrawer));
            let sr = UiRect::new(0, body_y, dw, body_h);
            self.draw_sidebar(&mut fb, sr, &pal, scale);
        }

        // 5. Status Bar
        let sy = h - metrics.status_h;
        fb.fill_rect(0, sy, w, metrics.status_h, pal.bar);
        fb.fill_rect(0, sy, w, 1, pal.border);
        let item_count = self.doc.spreads.get(self.page_idx).map(|s| s.items.len()).unwrap_or(0);
        let left_status = format!(
            "{} {}/{}  |  {} {}  |  {}",
            st.page_word,
            self.page_idx + 1,
            self.doc.spreads.len(),
            item_count,
            st.items_word,
            self.status_msg
        );
        let right_status = format!("A4 210x297mm | {}% | {} | Vello CPU", self.zoom_pct, device.code());
        let rw_txt = self.fonts.measure_width(2, &right_status, 10.0 * scale);
        self.fonts.draw_text(&mut fb, 0, &left_status, 10.5 * scale, 10, sy + 6, (w - rw_txt - 26).max(60), 16, pal.muted);
        if w > 480 {
            self.fonts.draw_text(&mut fb, 2, &right_status, 10.0 * scale, w - rw_txt - 10, sy + 6, rw_txt + 6, 16, pal.accent);
        }

        self.framebuffer = raw;
    }

    fn draw_canvas_overlays(&self, fb: &mut FrameBuf<'_>, vp: UiRect, pal: &CraftPalette) {
        let Some(sp) = self.doc.spreads.get(self.page_idx) else {
            return;
        };
        let to_screen = |r: DcRect| -> UiRect {
            let p0 = self.cached_view * designcraft_geom::Point::new(r.x0, r.y0);
            let p1 = self.cached_view * designcraft_geom::Point::new(r.x1, r.y1);
            UiRect::new(
                vp.x + p0.x.round() as i32,
                vp.y + p0.y.round() as i32,
                (p1.x - p0.x).round() as i32,
                (p1.y - p0.y).round() as i32,
            )
        };
        let pb = sp.bounds();
        // Red 3mm Print Bleed Box
        if self.show_bleed {
            let b = self.doc.settings.bleed;
            let bleed_r = DcRect::new(pb.x0 - b[1], pb.y0 - b[0], pb.x1 + b[3], pb.y1 + b[2]);
            let sr = to_screen(bleed_r);
            fb.stroke_rect(sr.x, sr.y, sr.w, sr.h, [239, 68, 68]);
        }
        // Magenta Margin Guides + Violet Column Guides
        if self.show_guides {
            if let Some(pg) = sp.pages.first() {
                let m = &pg.margins;
                let inner = DcRect::new(pb.x0 + m.inside, pb.y0 + m.top, pb.x1 - m.outside, pb.y1 - m.bottom);
                let ir = to_screen(inner);
                fb.stroke_rect(ir.x, ir.y, ir.w, ir.h, [236, 72, 153]);
                if pg.columns.count > 1 {
                    let cols = pg.columns.count as f64;
                    let gut = pg.columns.gutter;
                    let cw = (inner.width() - gut * (cols - 1.0)) / cols;
                    for c in 0..pg.columns.count {
                        let x0 = inner.x0 + c as f64 * (cw + gut);
                        let cr = to_screen(DcRect::new(x0, inner.y0, x0 + cw, inner.y1));
                        fb.stroke_rect(cr.x, cr.y, cr.w, cr.h, [168, 85, 247]);
                    }
                }
            }
        }
        // Active Selection Bounding Box with corner handles
        if let Some(idx) = self.selected_item_idx {
            if let Some(it) = sp.items.get(idx) {
                if let Some(raw_b) = it.path.bounds() {
                    let b = it.xf.transform_rect_bbox(raw_b);
                    let sr = to_screen(b);
                    if sr.w > 2 && sr.h > 2 {
                        fb.stroke_rect_thick(sr.x, sr.y, sr.w, sr.h, 2, pal.accent);
                        for (hx, hy) in [
                            (sr.x - 3, sr.y - 3),
                            (sr.x + sr.w - 3, sr.y - 3),
                            (sr.x - 3, sr.y + sr.h - 3),
                            (sr.x + sr.w - 3, sr.y + sr.h - 3),
                        ] {
                            fb.fill_rect(hx, hy, 6, 6, [255, 255, 255]);
                            fb.stroke_rect(hx, hy, 6, 6, pal.accent);
                        }
                    }
                }
            }
        }
    }

    fn draw_sidebar(&mut self, fb: &mut FrameBuf<'_>, r: UiRect, pal: &CraftPalette, scale: f32) {
        let st = strings(self.lang);
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x + r.w - 1, r.y, 1, r.h, pal.border);

        let mut cy = r.y + 10;
        let pad = 10;
        let cw = r.w - pad * 2;

        // Section 1: PAGES
        self.fonts.draw_text(fb, 1, st.sidebar_pages, 10.5 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (18.0 * scale) as i32;

        let page_count = self.doc.spreads.len();
        for p in 0..page_count.min(5) {
            let active = p == self.page_idx;
            let row = UiRect::new(r.x + pad, cy, cw, (32.0 * scale) as i32);
            let bg = if active { pal.accent } else { pal.card };
            let fg = if active { pal.accent_ink } else { pal.ink };
            let border = if active { None } else { Some(pal.border) };
            fb.fill_round_rect(row.x, row.y, row.w, row.h, 6, bg, border);
            let n_items = self.doc.spreads[p].items.len();
            let title = format!("{} {}  ({} {})", st.page_word, p + 1, n_items, st.items_word);
            self.fonts.draw_text(fb, if active { 1 } else { 0 }, &title, 11.2 * scale, row.x + 10, row.y + (9.0 * scale) as i32, row.w - 16, 18, fg);
            self.hits.push((row, Action::SelectPage(p)));
            cy += row.h + 5;
        }

        // Divider
        cy += 6;
        fb.fill_rect(r.x + pad, cy, cw, 1, pal.divider);
        cy += 9;

        // Section 2: COLOR SWATCHES
        self.fonts.draw_text(fb, 1, st.sidebar_swatches, 10.5 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (18.0 * scale) as i32;

        let cols = 4;
        let gap = 5;
        let sw_w = (cw - gap * (cols - 1)) / cols;
        let sw_h = (22.0 * scale) as i32;
        for (i, &(_name, rgb, _)) in EDITORIAL_SWATCHES.iter().enumerate() {
            let col_i = (i as i32) % cols;
            let row_i = (i as i32) / cols;
            let sr = UiRect::new(r.x + pad + col_i * (sw_w + gap), cy + row_i * (sw_h + gap), sw_w, sw_h);
            fb.fill_round_rect(sr.x, sr.y, sr.w, sr.h, 4, rgb, Some(pal.border));
            self.hits.push((sr, Action::ApplySwatch(i)));
        }
        cy += 2 * (sw_h + gap) + 8;

        // Divider
        fb.fill_rect(r.x + pad, cy, cw, 1, pal.divider);
        cy += 9;

        // Section 3: PAGE ITEMS / LAYERS
        self.fonts.draw_text(fb, 1, st.sidebar_layers, 10.5 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (18.0 * scale) as i32;

        let items_info: Vec<(usize, String, &'static str)> = self
            .doc
            .spreads
            .get(self.page_idx)
            .map(|sp| {
                sp.items
                    .iter()
                    .enumerate()
                    .rev()
                    .map(|(i, it)| {
                        let kind = match &it.content {
                            Content::Text(_) => "T",
                            Content::Graphic(_) => "IMG",
                            Content::Group { .. } => "GRP",
                            Content::Unassigned => "SHP",
                        };
                        let name = if it.name.is_empty() {
                            format!("Item {}", i + 1)
                        } else {
                            it.name.clone()
                        };
                        (i, name, kind)
                    })
                    .collect()
            })
            .unwrap_or_default();

        let item_h = (24.0 * scale) as i32;
        for (idx, name, kind) in items_info {
            if cy + item_h > r.y + r.h - 6 {
                break;
            }
            let active = self.selected_item_idx == Some(idx);
            let row = UiRect::new(r.x + pad, cy, cw, item_h);
            let bg = if active { pal.btn_active } else { pal.card };
            let fg = if active { pal.accent_ink } else { pal.ink };
            fb.fill_round_rect(row.x, row.y, row.w, row.h, 4, bg, None);
            let badge = UiRect::new(row.x + 4, row.y + 4, 28, item_h - 8);
            fb.fill_round_rect(badge.x, badge.y, badge.w, badge.h, 3, if active { [255, 255, 255] } else { pal.btn }, None);
            self.fonts.draw_text(fb, 2, kind, 9.0 * scale, badge.x + 4, badge.y + 3, 24, 14, pal.accent);
            self.fonts.draw_text(fb, if active { 1 } else { 0 }, &name, 10.6 * scale, row.x + 38, row.y + (5.0 * scale) as i32, row.w - 44, 16, fg);
            self.hits.push((row, Action::SelectItem(idx)));
            cy += item_h + 3;
        }
    }

    pub fn export_pdf_to_path(&self, path: &Path) -> Result<usize, String> {
        let bytes = self.export_pdf_bytes()?;
        std::fs::write(path, &bytes).map_err(|e| e.to_string())?;
        Ok(bytes.len())
    }
}
