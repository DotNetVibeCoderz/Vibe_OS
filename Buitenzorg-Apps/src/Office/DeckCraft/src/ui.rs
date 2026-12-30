//! Native Buitenzorg OS GUI for DeckCraft v0.20.0 (`storytold/deckcraft`) powered by
//! `deckcraft-render` (Vello CPU) + `craft-bz-ui` Microsoft-PowerPoint-Style Multi-Tab Ribbon
//! & Multi-Screen Responsive Chrome (Phone / Tablet / Desktop PC / 10-Foot TV).

use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::Arc;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn,
    RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, TextPainter,
    render_ribbon_chrome,
};
use deckcraft_fonts::FontDb;
use deckcraft_model::{Presentation, defaults};
use deckcraft_pdf::{PageLayout, PdfOptions};
use deckcraft_render::{Image as SlideImg, RenderOpts, render_slide};
use fontdue::{Font, FontSettings};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::decks;
use crate::i18n::Lang;

static INTER_REG: &[u8] = include_bytes!("../../GridCraft/fonts/Inter-Regular.ttf");
static INTER_BOLD: &[u8] = include_bytes!("../../GridCraft/fonts/Inter-SemiBold.ttf");
static JB_MONO: &[u8] = include_bytes!("../../GridCraft/fonts/JetBrainsMono-Regular.ttf");

pub fn register_bundled_fonts() {
    static ONCE: std::sync::Once = std::sync::Once::new();
    ONCE.call_once(|| {
        let db = FontDb::global();
        let _ = db.add_font(INTER_REG.to_vec());
        let _ = db.add_font(INTER_BOLD.to_vec());
        let _ = db.add_font(JB_MONO.to_vec());
    });
}

#[derive(Clone)]
enum Action {
    SelectSlide(usize),
    PrevSlide,
    NextSlide,
    NewSlide,
    DuplicateSlide,
    DeleteSlide,
    InsertEl(&'static str),
    ApplyTheme(usize),
    SetRatio(bool), // true = 16:9, false = 4:3
    SetTransition(&'static str),
    TogglePresent,
    ToggleSidebar,
    ToggleTheme,
    ToggleLang,
    ResetDeck,
    Export(&'static str),
    CycleDevice,
    SetDevice(DeviceOverride),
    CloseDrawer,
}

struct Hit {
    rect: Rect,
    action: Action,
}

struct FontdueTextPainter {
    f_reg: Font,
    f_bold: Font,
    f_mono: Font,
    glyph_cache: HashMap<(u8, u16, char), (fontdue::Metrics, Vec<u8>)>,
}

impl FontdueTextPainter {
    fn new() -> Self {
        Self {
            f_reg: Font::from_bytes(INTER_REG, FontSettings::default()).unwrap(),
            f_bold: Font::from_bytes(INTER_BOLD, FontSettings::default()).unwrap(),
            f_mono: Font::from_bytes(JB_MONO, FontSettings::default()).unwrap(),
            glyph_cache: HashMap::new(),
        }
    }
    fn font(&self, face_kind: u8) -> &Font {
        match face_kind {
            1 => &self.f_bold,
            2 => &self.f_mono,
            _ => &self.f_reg,
        }
    }
}

impl TextPainter for FontdueTextPainter {
    fn draw_text(
        &mut self,
        fb: &mut FrameBuf<'_>,
        face_kind: u8,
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
            if cx >= limit - 4.0 {
                break;
            }
            let key = (face_kind, sz_key, ch);
            if !self.glyph_cache.contains_key(&key) {
                if self.glyph_cache.len() > 2048 {
                    self.glyph_cache.clear();
                }
                let (m, bmp) = self.font(face_kind).rasterize(ch, size);
                self.glyph_cache.insert(key, (m, bmp));
            }
            if let Some((m, bmp)) = self.glyph_cache.get(&key) {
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

    fn measure_width(&mut self, face_kind: u8, text: &str, size: f32) -> i32 {
        let f = self.font(face_kind);
        text.chars().map(|ch| f.metrics(ch, size).advance_width).sum::<f32>().ceil() as i32
    }
}

pub struct DeckCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark_ui: bool,
    pub presenting: bool,
    pub show_sidebar_desktop: bool,
    pub ribbon: RibbonState,
    pub pres: Presentation,
    pub active_slide: usize,
    pub theme_idx: usize,
    pub status_msg: String,
    pub dirty: bool,
    pub edit_rev: u64,
    painter: FontdueTextPainter,
    slide_cache: HashMap<(u64, usize, u32), SlideImg>,
    ribbon_hits: Vec<(Rect, RibbonHit<Action>)>,
    hits: Vec<Hit>,
    last_focused_action: Option<Action>,
    last_focusable_count: usize,
}

impl DeckCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark_ui: bool, open_file: Option<&str>) -> Self {
        register_bundled_fonts();
        let (pres, status_msg) = if let Some(path) = open_file {
            match std::fs::read(path).map_err(|e| e.to_string()).and_then(|b| deckcraft_pptx::import(&b).map_err(|e| e.to_string())) {
                Ok(p) => (p, format!("{}: {path}", lang.t("Dibuka", "Opened"))),
                Err(e) => (
                    decks::flagship_deck(lang, 0),
                    format!("{}: {e}", lang.t("Gagal buka, muat sampel", "Open failed, loaded sample")),
                ),
            }
        } else {
            (
                decks::flagship_deck(lang, 0),
                lang.t(
                    "Siap — klik thumbnail slide, sisipkan grafik/tabel, atau tekan F5 untuk Tayang Penuh",
                    "Ready — pick a slide thumbnail, insert charts/tables, or press F5 for Slideshow",
                )
                .to_string(),
            )
        };

        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark_ui,
            presenting: false,
            show_sidebar_desktop: true,
            ribbon: RibbonState::default(),
            pres,
            active_slide: 0,
            theme_idx: 0,
            status_msg,
            dirty: true,
            edit_rev: 1,
            painter: FontdueTextPainter::new(),
            slide_cache: HashMap::new(),
            ribbon_hits: Vec::new(),
            hits: Vec::new(),
            last_focused_action: None,
            last_focusable_count: 0,
        }
    }

    pub fn active_device(&self) -> DeviceClass {
        self.ribbon.device_override.resolve(self.width, self.height)
    }

    pub fn set_device_override(&mut self, ov: DeviceOverride) {
        self.ribbon.device_override = ov;
        self.ribbon.drawer_open = false;
        self.ribbon.phone_page = 0;
        let resolved = self.active_device();
        self.status_msg = format!(
            "{}: {}",
            self.lang.t("Tata letak layar", "Screen layout"),
            resolved.name(self.lang == Lang::En)
        );
        self.dirty = true;
    }

    pub fn set_ribbon_tab(&mut self, tab: usize) {
        self.ribbon.active_tab = tab.min(4);
        self.ribbon.phone_page = 0;
        self.dirty = true;
    }

    pub fn select_slide(&mut self, idx: usize) {
        if !self.pres.slides.is_empty() {
            self.active_slide = idx.min(self.pres.slides.len() - 1);
            self.ribbon.drawer_open = false;
            self.dirty = true;
        }
    }

    pub fn toggle_theme(&mut self) {
        self.dark_ui = !self.dark_ui;
        self.dirty = true;
    }

    pub fn toggle_lang(&mut self) {
        self.lang = self.lang.toggle();
        self.pres = decks::flagship_deck(self.lang, self.theme_idx);
        self.active_slide = self.active_slide.min(self.pres.slides.len().saturating_sub(1));
        self.edit_rev += 1;
        self.slide_cache.clear();
        self.status_msg = self
            .lang
            .t("Bahasa dialihkan ke Bahasa Indonesia", "Language switched to English")
            .to_string();
        self.dirty = true;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        self.width = w.max(360);
        self.height = h.max(400);
        self.framebuffer.resize((self.width as usize) * (self.height as usize) * 4, 0);
        self.slide_cache.clear();
        self.dirty = true;
    }

    pub fn export_format(&mut self, ext: &str) -> Result<(PathBuf, usize), String> {
        let bytes = match ext {
            "pptx" => deckcraft_pptx::export(&self.pres).map_err(|e| e.to_string())?,
            "pdf" => {
                let opts = PdfOptions {
                    layout: PageLayout::Slides,
                    dpi: 120.0,
                    text_layer: true,
                    ..Default::default()
                };
                deckcraft_pdf::export(&self.pres, &opts).map_err(|e| e.to_string())?
            }
            "png" => {
                let opts = RenderOpts { scale: 1.5, threads: 0, ..Default::default() };
                render_slide(&self.pres, self.active_slide, &opts).to_png()
            }
            other => return Err(format!("unsupported format: .{other}")),
        };
        let ext_up = ext.to_ascii_uppercase();
        let ext3: String = ext_up.chars().take(3).collect();
        let candidates: Vec<PathBuf> = if std::path::Path::new("/disk").exists() {
            let _ = std::fs::create_dir_all("/disk/DOCS");
            vec![
                PathBuf::from(format!("/disk/DOCS/DCDOC.{ext_up}")),
                PathBuf::from(format!("/disk/DOCS/DCDOC.{ext3}")),
                PathBuf::from(format!("/disk/DCDOC.{ext3}")),
                PathBuf::from(format!("/ram/DCDOC.{ext3}")),
            ]
        } else {
            let d = std::env::temp_dir().join("buitenzorg-deckcraft");
            let _ = std::fs::create_dir_all(&d);
            vec![d.join(format!("DCDOC.{ext}"))]
        };
        let mut last_err = String::new();
        let mut saved: Option<PathBuf> = None;
        for p in candidates {
            match std::fs::write(&p, &bytes) {
                Ok(()) => {
                    saved = Some(p);
                    break;
                }
                Err(e) => last_err = format!("{}: {e}", p.display()),
            }
        }
        let out = saved.ok_or(last_err)?;
        let sz = bytes.len();
        self.status_msg = format!(
            "{} {} ({:.1} KiB)",
            self.lang.t("Tersimpan:", "Saved:"),
            out.display(),
            sz as f64 / 1024.0
        );
        self.dirty = true;
        Ok((out, sz))
    }

    fn execute_action(&mut self, act: Action) {
        match act {
            Action::SelectSlide(i) => self.select_slide(i),
            Action::PrevSlide => self.select_slide(self.active_slide.saturating_sub(1)),
            Action::NextSlide => {
                let n = self.pres.slides.len();
                if n > 0 {
                    self.select_slide((self.active_slide + 1).min(n - 1));
                }
            }
            Action::NewSlide => {
                let idx = decks::append_new_slide(&mut self.pres, self.lang);
                self.active_slide = idx;
                self.edit_rev += 1;
                self.slide_cache.clear();
                self.status_msg = format!("{} #{}", self.lang.t("Slide baru ditambahkan:", "Added new slide:"), idx + 1);
                self.dirty = true;
            }
            Action::DuplicateSlide => {
                if let Some(cur) = self.pres.slides.get(self.active_slide).cloned() {
                    let mut dup = (*cur).clone();
                    dup.id = deckcraft_model::SlideId(self.pres.alloc_id().unwrap_or(999));
                    dup.name = format!("{} (Copy)", dup.name);
                    let at = (self.active_slide + 1).min(self.pres.slides.len());
                    self.pres.slides.insert(at, Arc::new(dup));
                    self.active_slide = at;
                    self.edit_rev += 1;
                    self.slide_cache.clear();
                    self.status_msg = self.lang.t("Slide diduplikasi", "Slide duplicated").to_string();
                    self.dirty = true;
                }
            }
            Action::DeleteSlide => {
                if self.pres.slides.len() > 1 {
                    self.pres.slides.remove(self.active_slide);
                    self.active_slide = self.active_slide.min(self.pres.slides.len() - 1);
                    self.edit_rev += 1;
                    self.slide_cache.clear();
                    self.status_msg = self.lang.t("Slide dihapus", "Slide deleted").to_string();
                    self.dirty = true;
                }
            }
            Action::InsertEl(kind) => {
                decks::insert_element(&mut self.pres, self.active_slide, kind, self.lang);
                self.edit_rev += 1;
                self.slide_cache.clear();
                self.status_msg = format!("{} `{kind}`", self.lang.t("Disisipkan ke slide:", "Inserted onto slide:"));
                self.dirty = true;
            }
            Action::ApplyTheme(ti) => {
                self.theme_idx = ti;
                let tname = decks::apply_theme(&mut self.pres, ti);
                self.edit_rev += 1;
                self.slide_cache.clear();
                self.status_msg = format!("{}: {tname}", self.lang.t("Tema dek diterapkan", "Applied deck theme"));
                self.dirty = true;
            }
            Action::SetRatio(wide) => {
                decks::set_slide_size(&mut self.pres, if wide { defaults::WIDE } else { defaults::STANDARD });
                self.edit_rev += 1;
                self.slide_cache.clear();
                self.status_msg = if wide { "Rasio 16:9 Widescreen (960x540)" } else { "Rasio 4:3 Standard (720x540)" }.into();
                self.dirty = true;
            }
            Action::SetTransition(tr) => {
                decks::set_transition(&mut self.pres, self.active_slide, tr);
                self.status_msg = format!("{}: {tr}", self.lang.t("Transisi slide", "Slide transition"));
                self.dirty = true;
            }
            Action::TogglePresent => {
                self.presenting = !self.presenting;
                self.slide_cache.clear();
                self.dirty = true;
            }
            Action::ToggleSidebar => {
                if self.active_device().metrics().sidebar_docked {
                    self.show_sidebar_desktop = !self.show_sidebar_desktop;
                } else {
                    self.ribbon.drawer_open = !self.ribbon.drawer_open;
                }
                self.dirty = true;
            }
            Action::ToggleTheme => self.toggle_theme(),
            Action::ToggleLang => self.toggle_lang(),
            Action::ResetDeck => {
                self.pres = decks::flagship_deck(self.lang, self.theme_idx);
                self.active_slide = 0;
                self.edit_rev += 1;
                self.slide_cache.clear();
                self.status_msg = self.lang.t("Dek presentasi direset ke sampel", "Presentation reset to sample").into();
                self.dirty = true;
            }
            Action::Export(ext) => {
                if let Err(e) = self.export_format(ext) {
                    self.status_msg = format!("{} .{ext}: {e}", self.lang.t("Gagal ekspor", "Export failed"));
                    self.dirty = true;
                }
            }
            Action::CycleDevice => {
                let next = self.ribbon.device_override.cycle();
                self.set_device_override(next);
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::CloseDrawer => {
                self.ribbon.drawer_open = false;
                self.dirty = true;
            }
        }
    }

    pub fn handle_click(&mut self, x: i32, y: i32) {
        if self.presenting {
            if x < (self.width as i32) / 4 {
                self.execute_action(Action::PrevSlide);
            } else if y < 44 && x > (self.width as i32) - 110 {
                self.presenting = false;
                self.dirty = true;
            } else {
                self.execute_action(Action::NextSlide);
            }
            return;
        }
        for (rect, rhit) in self.ribbon_hits.clone() {
            if rect.contains(x, y) {
                match rhit {
                    RibbonHit::SelectTab(ti) => {
                        self.ribbon.active_tab = ti;
                        self.ribbon.phone_page = 0;
                        self.dirty = true;
                    }
                    RibbonHit::ToggleDrawer => {
                        self.ribbon.drawer_open = !self.ribbon.drawer_open;
                        self.dirty = true;
                    }
                    RibbonHit::CyclePhonePage => {
                        self.ribbon.phone_page = self.ribbon.phone_page.wrapping_add(1);
                        self.dirty = true;
                    }
                    RibbonHit::AppAction(act) => self.execute_action(act),
                }
                return;
            }
        }
        for h in self.hits.iter().rev() {
            if h.rect.contains(x, y) {
                let act = h.action.clone();
                self.execute_action(act);
                return;
            }
        }
    }

    pub fn handle_key(&mut self, k: u32) {
        match k {
            27 => {
                if self.presenting {
                    self.presenting = false;
                } else {
                    self.ribbon.drawer_open = false;
                    self.ribbon.tv_focus_idx = None;
                }
                self.dirty = true;
            }
            9 => {
                if self.last_focusable_count > 0 {
                    let next = self.ribbon.tv_focus_idx.map(|i| (i + 1) % self.last_focusable_count).unwrap_or(0);
                    self.ribbon.tv_focus_idx = Some(next);
                    self.dirty = true;
                }
            }
            KEY_LEFT | KEY_UP | KEY_PGUP => self.execute_action(Action::PrevSlide),
            KEY_RIGHT | KEY_DOWN | KEY_PGDN | 32 => self.execute_action(Action::NextSlide),
            KEY_HOME => self.select_slide(0),
            KEY_END => self.select_slide(self.pres.slides.len().saturating_sub(1)),
            10 | 13 => {
                if self.active_device() == DeviceClass::Tv
                    && let Some(act) = self.last_focused_action.clone()
                {
                    self.execute_action(act);
                }
            }
            _ => {}
        }
    }

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let l = self.lang;
        let dev_ov = self.ribbon.device_override;
        let is_wide = self.pres.slide_size.width > 800.0;
        let cur_tr = self
            .pres
            .slides
            .get(self.active_slide)
            .and_then(|s| s.transition.as_ref())
            .map(|t| t.kind.as_str())
            .unwrap_or("fade");

        let tab_file = RibbonTab {
            title: "File".into(),
            is_file: true,
            groups: vec![
                RibbonGroup {
                    title: l.t("Ekspor Dek", "Export Deck").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(".PPTX", Icon::Save, 64, Action::Export("pptx")).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(".PDF", Icon::Pdf, 58, Action::Export("pdf"))),
                        RibbonColumn::Large(RibbonBtn::new(".PNG", Icon::Export, 58, Action::Export("png"))),
                    ],
                },
                RibbonGroup {
                    title: l.t("Presentasi", "Deck").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Tayang", "Present"), Icon::Spark, 66, Action::TogglePresent)),
                        RibbonColumn::Large(RibbonBtn::new("Reset", Icon::Reset, 58, Action::ResetDeck)),
                    ],
                },
            ],
        };

        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: "Slides".into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("+Slide", "+Slide"), Icon::Doc, 60, Action::NewSlide).accent(true)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Duplikat", "Duplicate"), Icon::Spark, 76, Action::DuplicateSlide),
                            Some(RibbonBtn::new(l.t("Hapus", "Delete"), Icon::Reset, 76, Action::DeleteSlide)),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Sisipkan Cepat", "Quick Insert").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("+Kartu", "+Card"), Icon::Doc, 58, Action::InsertEl("card"))),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("+Grafik", "+Chart"), Icon::Chart, 74, Action::InsertEl("chart_col")),
                            Some(RibbonBtn::new(l.t("+Tabel", "+Table"), Icon::Table, 74, Action::InsertEl("table"))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Navigasi", "Slide Show").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Tayang", "Present"), Icon::Spark, 64, Action::TogglePresent)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Berikut", "Next"), Icon::Redo, 68, Action::NextSlide),
                            Some(RibbonBtn::new(l.t("Sebelum", "Prev"), Icon::Undo, 68, Action::PrevSlide)),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Simpan", "Export").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("PPTX", Icon::Save, 58, Action::Export("pptx"))),
                        RibbonColumn::Large(RibbonBtn::new("PDF", Icon::Pdf, 52, Action::Export("pdf"))),
                    ],
                },
            ],
        };

        let tab_insert = RibbonTab {
            title: l.t("Sisipkan", "Insert").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Bentuk & Kartu", "Shapes & Cards").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Kartu Aksen", "Accent Card"), Icon::Doc, 82, Action::InsertEl("card")).accent(true)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Grafik & Data", "Charts & Tables").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Batang", "Column"), Icon::Chart, 66, Action::InsertEl("chart_col"))),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Pie", "Pie"), Icon::Chart, 54, Action::InsertEl("chart_pie"))),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Tabel 3x3", "Table 3x3"), Icon::Table, 76, Action::InsertEl("table"))),
                    ],
                },
            ],
        };

        let tab_design = RibbonTab {
            title: l.t("Desain", "Design").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Tema Dek", "Deck Themes").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("Office", Icon::None, 56, Action::ApplyTheme(0)).active(self.theme_idx == 0),
                            RibbonBtn::new("Atlas", Icon::None, 52, Action::ApplyTheme(1)).active(self.theme_idx == 1),
                        ],
                        bottom: vec![
                            RibbonBtn::new("Facet", Icon::None, 56, Action::ApplyTheme(2)).active(self.theme_idx == 2),
                            RibbonBtn::new("Ion", Icon::None, 52, Action::ApplyTheme(3)).active(self.theme_idx == 3),
                        ],
                    }],
                },
                RibbonGroup {
                    title: l.t("Ukuran Slide", "Slide Size").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("16:9", Icon::PageLandscape, 56, Action::SetRatio(true)).active(is_wide)),
                        RibbonColumn::Large(RibbonBtn::new("4:3", Icon::PagePortrait, 52, Action::SetRatio(false)).active(!is_wide)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Transisi", "Transition").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("Fade", Icon::None, 50, Action::SetTransition("fade")).active(cur_tr == "fade"),
                            RibbonBtn::new("Push", Icon::None, 50, Action::SetTransition("push")).active(cur_tr == "push"),
                        ],
                        bottom: vec![
                            RibbonBtn::new("Wipe", Icon::None, 50, Action::SetTransition("wipe")).active(cur_tr == "wipe"),
                            RibbonBtn::new("Morph", Icon::None, 54, Action::SetTransition("morph")).active(cur_tr == "morph"),
                        ],
                    }],
                },
            ],
        };

        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Presentasi", "Presentation").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Tayang F5", "Slideshow"), Icon::Spark, 76, Action::TogglePresent).accent(true)),
                        RibbonColumn::Large(
                            RibbonBtn::new(l.t("Panel Slide", "Slide Strip"), Icon::Sidebar, 78, Action::ToggleSidebar)
                                .active(if device.metrics().sidebar_docked { self.show_sidebar_desktop } else { self.ribbon.drawer_open }),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Tema & Bahasa", "Theme & Lang").into(),
                    columns: vec![RibbonColumn::Stack2(
                        RibbonBtn::new(
                            if self.dark_ui { l.t("Tema Terang", "Light Theme") } else { l.t("Tema Gelap", "Dark Theme") },
                            if self.dark_ui { Icon::Sun } else { Icon::Moon },
                            92,
                            Action::ToggleTheme,
                        ),
                        Some(RibbonBtn::new(l.t("Bahasa: ID/EN", "Lang: EN/ID"), Icon::Spark, 92, Action::ToggleLang)),
                    )],
                },
                RibbonGroup {
                    title: l.t("Layar Responsif", "Responsive Screen").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("Auto", Icon::None, 44, Action::SetDevice(DeviceOverride::Auto)).active(dev_ov == DeviceOverride::Auto),
                            RibbonBtn::new("HP", Icon::None, 36, Action::SetDevice(DeviceOverride::Phone)).active(dev_ov == DeviceOverride::Phone),
                            RibbonBtn::new("TAB", Icon::None, 40, Action::SetDevice(DeviceOverride::Tablet)).active(dev_ov == DeviceOverride::Tablet),
                        ],
                        bottom: vec![
                            RibbonBtn::new("PC", Icon::None, 44, Action::SetDevice(DeviceOverride::Desktop)).active(dev_ov == DeviceOverride::Desktop),
                            RibbonBtn::new("TV 10ft", Icon::None, 80, Action::SetDevice(DeviceOverride::Tv)).active(dev_ov == DeviceOverride::Tv),
                        ],
                    }],
                },
            ],
        };

        let right_actions = if device == DeviceClass::Phone {
            vec![
                HeaderAction { label: "PPTX".into(), icon: Icon::Save, width: 52, accent: true, action: Action::Export("pptx") },
                HeaderAction { label: l.code().into(), icon: Icon::None, width: 34, accent: false, action: Action::ToggleLang },
                HeaderAction { label: if self.dark_ui { "L" } else { "D" }.into(), icon: Icon::None, width: 30, accent: false, action: Action::ToggleTheme },
            ]
        } else {
            vec![
                HeaderAction { label: dev_ov.pill_label(device).into(), icon: Icon::Device, width: 78, accent: false, action: Action::CycleDevice },
                HeaderAction { label: l.code().into(), icon: Icon::None, width: 38, accent: false, action: Action::ToggleLang },
                HeaderAction {
                    label: if self.dark_ui { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") }.into(),
                    icon: if self.dark_ui { Icon::Sun } else { Icon::Moon },
                    width: 72,
                    accent: false,
                    action: Action::ToggleTheme,
                },
            ]
        };

        RibbonSpec {
            badge: "DC",
            app_title: "DeckCraft",
            subtitle: format!("Slide {}/{}", self.active_slide + 1, self.pres.slides.len().max(1)),
            tabs: vec![tab_file, tab_home, tab_insert, tab_design, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Save, 24, Action::Export("pptx")).accent(true),
                RibbonBtn::new("P", Icon::Spark, 24, Action::TogglePresent),
            ],
            right_actions,
        }
    }

    fn get_or_render_slide(&mut self, slide_idx: usize, target_w: u32) -> SlideImg {
        let key = (self.edit_rev, slide_idx, target_w);
        if let Some(im) = self.slide_cache.get(&key) {
            return im.clone();
        }
        if self.slide_cache.len() > 24 {
            self.slide_cache.clear();
        }
        let scale = (target_w as f64 / self.pres.slide_size.width.max(100.0)).clamp(0.12, 2.0);
        let opts = RenderOpts { scale, threads: 0, ..Default::default() };
        let img = render_slide(&self.pres, slide_idx, &opts);
        self.slide_cache.insert(key, img.clone());
        img
    }

    pub fn render_frame(&mut self) {
        self.hits.clear();
        let w = self.width as i32;
        let h = self.height as i32;
        let pal = CraftPalette::deck(self.dark_ui);

        // Full-Screen Slideshow Presentation Mode!
        if self.presenting {
            let aspect = self.pres.slide_size.width / self.pres.slide_size.height.max(1.0);
            let fit_w = (w as f64).min((h as f64) * aspect).round() as u32;
            let main_img = self.get_or_render_slide(self.active_slide, fit_w.max(240));
            let straight = main_img.to_straight();
            let mut fb = FrameBuf::new(&mut self.framebuffer, self.width, self.height);
            fb.fill_rect(0, 0, w, h, [6, 9, 15]);
            let sx = (w - main_img.width as i32) / 2;
            let sy = (h - main_img.height as i32) / 2;
            fb.blit_clipped(sx, sy, main_img.width as i32, main_img.height as i32, &straight, Rect::new(0, 0, w, h));
            // Subtle exit pill in top-right
            fb.fill_round_rect(w - 102, 10, 92, 26, 6, [18, 26, 40], Some(pal.accent));
            self.painter.draw_text(&mut fb, 1, "ESC · Exit", 10.5, w - 92, 16, 78, 16, pal.accent);
            self.dirty = false;
            return;
        }

        let device = self.active_device();
        let metrics = device.metrics();
        let fscale = device.font_scale();
        let chrome_h = metrics.chrome_h();
        let status_h = metrics.status_h;
        let notes_h = if device == DeviceClass::Phone { 0 } else { 54 };

        let sidebar_w = if device == DeviceClass::Tv { 248 } else { 208 };
        let sidebar_docked_vis = metrics.sidebar_docked && self.show_sidebar_desktop;
        let canvas_x = if sidebar_docked_vis { sidebar_w } else { 0 };
        let canvas_w = (w - canvas_x).max(240);
        let canvas_y = chrome_h;
        let canvas_h = (h - chrome_h - status_h - notes_h).max(160);

        // Render main slide via Vello CPU
        let aspect = self.pres.slide_size.width / self.pres.slide_size.height.max(1.0);
        let pad = if device == DeviceClass::Phone { 18.0 } else { 44.0 };
        let max_sw = (canvas_w as f64 - pad).max(200.0);
        let max_sh = (canvas_h as f64 - pad).max(120.0);
        let fit_w = max_sw.min(max_sh * aspect).round() as u32;
        let main_img = self.get_or_render_slide(self.active_slide, fit_w.max(180));
        let main_straight = main_img.to_straight();

        // Pre-render miniature slide thumbnails if sidebar or drawer is visible
        let show_drawer = !metrics.sidebar_docked && self.ribbon.drawer_open;
        let mut thumbs: Vec<(usize, SlideImg, String)> = Vec::new();
        if sidebar_docked_vis || show_drawer {
            let thumb_w = (sidebar_w - 38).max(120) as u32;
            let count = self.pres.slides.len().min(6);
            for si in 0..count {
                let im = self.get_or_render_slide(si, thumb_w);
                let nm = self.pres.slides.get(si).map(|s| s.name.clone()).unwrap_or_default();
                thumbs.push((si, im, nm));
            }
        }

        let spec = self.build_ribbon_spec(device);
        let notes_txt = self
            .pres
            .slides
            .get(self.active_slide)
            .map(|s| s.notes_text())
            .unwrap_or_default();
        let tr_name = self
            .pres
            .slides
            .get(self.active_slide)
            .and_then(|s| s.transition.as_ref())
            .map(|t| t.kind.clone())
            .unwrap_or_else(|| "none".into());
        let slide_count = self.pres.slides.len().max(1);

        let mut fb = FrameBuf::new(&mut self.framebuffer, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);

        // 1. Center Vello CPU 16:9 Slide Stage
        let sx = canvas_x + (canvas_w - main_img.width as i32) / 2;
        let sy = canvas_y + (canvas_h - main_img.height as i32) / 2;
        fb.fill_rect_alpha(sx + 6, sy + 8, main_img.width as i32, main_img.height as i32, [0, 0, 0], if self.dark_ui { 130 } else { 52 });
        fb.blit_clipped(sx, sy, main_img.width as i32, main_img.height as i32, &main_straight, Rect::new(canvas_x, canvas_y, canvas_w, canvas_h));
        fb.stroke_rect_clipped(sx, sy, main_img.width as i32, main_img.height as i32, pal.border, Rect::new(canvas_x, canvas_y, canvas_w, canvas_h));

        // 2. Speaker Notes Strip (Desktop/Tablet/TV)
        if notes_h > 0 {
            let ny = h - status_h - notes_h;
            fb.fill_rect(canvas_x, ny, canvas_w, notes_h, pal.sidebar);
            fb.fill_rect(canvas_x, ny, canvas_w, 1, pal.border);
            self.painter.draw_text(
                &mut fb,
                1,
                self.lang.t("CATATAN PEMBICARA", "SPEAKER NOTES"),
                9.5 * fscale,
                canvas_x + 14,
                ny + 7,
                220,
                14,
                pal.accent,
            );
            let shown_notes = if notes_txt.is_empty() {
                self.lang.t("Tidak ada catatan pembicara pada slide ini.", "No speaker notes on this slide.")
            } else {
                notes_txt.as_str()
            };
            self.painter.draw_text(
                &mut fb,
                0,
                shown_notes,
                10.8 * fscale,
                canvas_x + 14,
                ny + 25,
                canvas_w - 28,
                22,
                pal.ink,
            );
        }

        // 3. Left Slide Thumbnail Strip (Docked on Desktop/TV, Slide-Over Drawer on Phone/Tablet!)
        if show_drawer {
            fb.fill_rect_alpha(0, canvas_y, w, h - canvas_y - status_h, [0, 0, 0], 130);
            self.hits.push(Hit {
                rect: Rect::new(sidebar_w, canvas_y, (w - sidebar_w).max(0), h - canvas_y - status_h),
                action: Action::CloseDrawer,
            });
        }
        if sidebar_docked_vis || show_drawer {
            let sw = sidebar_w.min(w - 36);
            let sh = h - canvas_y - status_h;
            fb.fill_rect(0, canvas_y, sw, sh, pal.sidebar);
            fb.fill_rect(sw - 1, canvas_y, 1, sh, pal.border);

            let mut ty = canvas_y + 10;
            self.painter.draw_text(
                &mut fb,
                1,
                &format!("{} ({slide_count})", self.lang.t("DAFTAR SLIDE", "SLIDE OUTLINE")),
                10.0 * fscale,
                12,
                ty,
                sw - 24,
                16,
                pal.accent,
            );
            ty += 22;

            for (si, thumb, nm) in &thumbs {
                let tw = thumb.width as i32;
                let th = thumb.height as i32;
                if ty + th + 20 > h - status_h {
                    break;
                }
                let active = *si == self.active_slide;
                let box_r = Rect::new(10, ty, sw - 20, th + 20);
                fb.fill_round_rect(
                    box_r.x,
                    box_r.y,
                    box_r.w,
                    box_r.h,
                    7,
                    pal.card,
                    Some(if active { pal.accent } else { pal.border }),
                );
                let px = box_r.x + (box_r.w - tw) / 2;
                let py = box_r.y + 4;
                let tbuf = thumb.to_straight();
                fb.blit_clipped(px, py, tw, th, &tbuf, Rect::new(0, canvas_y, sw, sh));
                if active {
                    fb.stroke_rect_thick(px, py, tw, th, 2, pal.accent);
                }
                let cap = format!("{}. {}", si + 1, nm.chars().take(18).collect::<String>());
                self.painter.draw_text(
                    &mut fb,
                    if active { 1 } else { 0 },
                    &cap,
                    9.6,
                    box_r.x + 8,
                    py + th + 3,
                    box_r.w - 16,
                    14,
                    if active { pal.accent } else { pal.muted },
                );
                self.hits.push(Hit { rect: box_r, action: Action::SelectSlide(*si) });
                ty += box_r.h + 8;
            }
        }

        // 4. Shared Multi-Tab Office Ribbon Chrome (Topmost)
        let rres = render_ribbon_chrome(&mut fb, &mut self.painter, pal, &self.ribbon, &spec);
        self.ribbon_hits = rres.hits;
        self.last_focused_action = rres.focused_action;
        self.last_focusable_count = rres.focusable_count;

        // 5. Bottom Status Bar
        let sby = h - status_h;
        fb.fill_rect(0, sby, w, status_h, pal.bar);
        fb.fill_rect(0, sby, w, 1, pal.border);
        let right_res = if device == DeviceClass::Phone { 112 } else { 290 };
        self.painter.draw_text(
            &mut fb,
            0,
            &self.status_msg,
            10.2 * fscale,
            12,
            sby + (status_h - (14.0 * fscale) as i32) / 2,
            (w - right_res).max(60),
            18,
            pal.ink,
        );
        let right_stat = if device == DeviceClass::Phone {
            format!("{}/{slide_count} · {}", self.active_slide + 1, device.code())
        } else {
            format!(
                "Slide {}/{slide_count} · {tr_name} · {} · Vello",
                self.active_slide + 1,
                device.name(self.lang == Lang::En)
            )
        };
        self.painter.draw_text(
            &mut fb,
            2,
            &right_stat,
            10.0 * fscale,
            w - right_res + 6,
            sby + (status_h - (13.0 * fscale) as i32) / 2,
            right_res - 12,
            16,
            pal.accent,
        );

        self.dirty = false;
    }
}
