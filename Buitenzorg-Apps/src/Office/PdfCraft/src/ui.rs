//! Native Buitenzorg OS GUI for PdfCraft v0.24.0 (`storytold/pdfcraft`) powered by
//! `pdfcraft-render` (`hayro` + Vello CPU) + `pdfcraft-organize` + `pdfcraft-annot`
//! and `craft-bz-ui` Multi-Tab Office Ribbon & Multi-Screen Responsive Chrome
//! (Phone / Tablet / Desktop PC / 10-Foot TV).

use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::Arc;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn,
    RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, TextPainter,
    render_ribbon_chrome,
};
use fontdue::{Font, FontSettings};
use pdfcraft_annot::{
    Markup, Meta, NewAnnotation, NoteIcon, Shape, StampKind, Style, add_annotation, rect_quad,
};
use pdfcraft_cos::Document;
use pdfcraft_organize::{
    delete_pages, duplicate_pages, import_pages, insert_blank_page, page_count, page_rotation,
    reverse_pages, rotate_pages,
};
use pdfcraft_render::{
    PageRenderer, ReadingColors, RenderConfig, RenderRequest, RequestKind, inspect,
};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::i18n::Lang;
use crate::samples;

static INTER_REG: &[u8] = include_bytes!("../../GridCraft/fonts/Inter-Regular.ttf");
static INTER_BOLD: &[u8] = include_bytes!("../../GridCraft/fonts/Inter-SemiBold.ttf");
static JB_MONO: &[u8] = include_bytes!("../../GridCraft/fonts/JetBrainsMono-Regular.ttf");

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum ReadingMode {
    Original,
    DarkPaper,
    HighContrast,
}

impl ReadingMode {
    fn to_colors(self) -> ReadingColors {
        match self {
            Self::Original => ReadingColors::default(),
            Self::DarkPaper => ReadingColors::WHITE_ON_BLACK,
            Self::HighContrast => ReadingColors::YELLOW_ON_BLACK,
        }
    }
}

#[derive(Clone)]
enum Action {
    SelectPage(usize),
    PrevPage,
    NextPage,
    Zoom(i32),
    ZoomReset,
    AddStamp(StampKind),
    AddHighlight,
    AddNote,
    AddBox,
    ToggleHideComments,
    Rotate(i64),
    DuplicatePage,
    InsertBlank,
    ReversePages,
    DeletePage,
    MergeAppendix,
    SplitCurrentPage,
    SetReading(ReadingMode),
    ToggleSidebar,
    ToggleTheme,
    ToggleLang,
    ResetDoc,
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

fn premul_to_straight(src: &[u8]) -> Vec<u8> {
    let mut out = src.to_vec();
    for px in out.chunks_exact_mut(4) {
        let a = px[3] as u32;
        if a > 0 && a < 255 {
            px[0] = ((px[0] as u32 * 255 + a / 2) / a).min(255) as u8;
            px[1] = ((px[1] as u32 * 255 + a / 2) / a).min(255) as u8;
            px[2] = ((px[2] as u32 * 255 + a / 2) / a).min(255) as u8;
        }
        px[3] = 255;
    }
    out
}

pub fn encode_rgba_png(w: u32, h: u32, rgba: &[u8]) -> Result<Vec<u8>, String> {
    let mut buf = Vec::new();
    {
        let mut enc = png::Encoder::new(&mut buf, w, h);
        enc.set_color(png::ColorType::Rgba);
        enc.set_depth(png::BitDepth::Eight);
        let mut writer = enc.write_header().map_err(|e| e.to_string())?;
        writer.write_image_data(rgba).map_err(|e| e.to_string())?;
    }
    Ok(buf)
}

pub struct PdfCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark_ui: bool,
    pub reading_mode: ReadingMode,
    pub hide_comments: bool,
    pub show_sidebar_desktop: bool,
    pub zoom_pct: i32,
    pub scroll_y: i32,
    pub active_page: usize,
    pub ribbon: RibbonState,
    pub doc: Document,
    pub pdf_bytes: Arc<Vec<u8>>,
    pub renderer: PageRenderer,
    pub status_msg: String,
    pub dirty: bool,
    pub edit_rev: u64,
    annot_seq: u32,
    painter: FontdueTextPainter,
    page_cache: HashMap<(u64, usize, u32, u8, bool), (u32, u32, Vec<u8>)>,
    ribbon_hits: Vec<(Rect, RibbonHit<Action>)>,
    hits: Vec<Hit>,
    last_focused_action: Option<Action>,
    last_focusable_count: usize,
}

impl PdfCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark_ui: bool, open_file: Option<&str>) -> Self {
        let (doc, status_msg) = if let Some(path) = open_file {
            match std::fs::read(path)
                .map_err(|e| e.to_string())
                .and_then(|b| Document::open(Arc::new(b)).map_err(|e| e.to_string()))
            {
                Ok(d) => (d, format!("{}: {path}", lang.t("Dibuka", "Opened"))),
                Err(e) => (
                    samples::flagship_dossier(lang),
                    format!("{}: {e}", lang.t("Gagal buka, muat sampel", "Open failed, loaded sample")),
                ),
            }
        } else {
            (
                samples::flagship_dossier(lang),
                lang.t(
                    "Siap — klik tab Anotasi untuk Stempel/Sorot, tab Atur untuk Putar/Gabung/Pisah PDF",
                    "Ready — use Annotate for Stamps/Highlights or Organize to Rotate/Merge/Split PDFs",
                )
                .to_string(),
            )
        };

        let bytes = Arc::new(samples::serialize_pdf(&doc).unwrap_or_default());
        let renderer = PageRenderer::new(bytes.clone(), RenderConfig::default());

        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark_ui,
            reading_mode: ReadingMode::Original,
            hide_comments: false,
            show_sidebar_desktop: true,
            zoom_pct: 100,
            scroll_y: 0,
            active_page: 0,
            ribbon: RibbonState::default(),
            doc,
            pdf_bytes: bytes,
            renderer,
            status_msg,
            dirty: true,
            edit_rev: 1,
            annot_seq: 10,
            painter: FontdueTextPainter::new(),
            page_cache: HashMap::new(),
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

    pub fn set_reading_mode(&mut self, mode: ReadingMode) {
        self.reading_mode = mode;
        self.rebuild_renderer();
        self.dirty = true;
    }

    fn rebuild_renderer(&mut self) {
        let cfg = RenderConfig {
            reading_colors: self.reading_mode.to_colors(),
            hide_comments: self.hide_comments,
            ..Default::default()
        };
        self.renderer = PageRenderer::new(self.pdf_bytes.clone(), cfg);
        self.page_cache.clear();
    }

    fn commit_doc_change(&mut self, msg: String) {
        if let Ok(bytes) = samples::serialize_pdf(&self.doc) {
            self.pdf_bytes = Arc::new(bytes);
            self.edit_rev += 1;
            self.rebuild_renderer();
            let total = self.total_pages().max(1);
            self.active_page = self.active_page.min(total - 1);
            self.status_msg = msg;
        }
        self.dirty = true;
    }

    pub fn total_pages(&self) -> usize {
        page_count(&self.doc).unwrap_or_else(|_| self.renderer.page_count()).max(1)
    }

    pub fn select_page(&mut self, idx: usize) {
        let n = self.total_pages();
        self.active_page = idx.min(n - 1);
        self.scroll_y = 0;
        self.ribbon.drawer_open = false;
        self.dirty = true;
    }

    pub fn toggle_theme(&mut self) {
        self.dark_ui = !self.dark_ui;
        self.dirty = true;
    }

    pub fn toggle_lang(&mut self) {
        self.lang = self.lang.toggle();
        self.doc = samples::flagship_dossier(self.lang);
        let msg = self.lang.t("Bahasa dialihkan ke Bahasa Indonesia", "Language switched to English").to_string();
        self.commit_doc_change(msg);
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        self.width = w.max(360);
        self.height = h.max(400);
        self.framebuffer.resize((self.width as usize) * (self.height as usize) * 4, 0);
        self.page_cache.clear();
        self.dirty = true;
    }

    pub fn extract_all_text(&mut self) -> String {
        let n = self.total_pages();
        let mut out = String::new();
        for p in 0..n {
            let res = self.renderer.render(RenderRequest {
                page: p,
                kind: RequestKind::Text,
                scale: 1.0,
                ..Default::default()
            });
            if let Some(pt) = res.text {
                out.push_str(&format!("--- Page {} ---\n", p + 1));
                let mut prev_line = None;
                for (gi, g) in pt.glyphs.iter().enumerate() {
                    let ln = pt.line_of.get(gi).copied();
                    if prev_line.is_some() && prev_line != ln {
                        out.push('\n');
                    } else if gi > 0 && pt.space_before.get(gi).copied().unwrap_or(false) {
                        out.push(' ');
                    }
                    out.push_str(&g.text);
                    prev_line = ln;
                }
                out.push_str("\n\n");
            }
        }
        out
    }

    pub fn export_format(&mut self, ext: &str) -> Result<(PathBuf, usize), String> {
        let bytes: Vec<u8> = match ext {
            "pdf" => samples::serialize_pdf(&self.doc)?,
            "split_pdf" => {
                let mut single = Document::new_empty();
                import_pages(&mut single, &self.doc, &[self.active_page], 0).map_err(|e| e.to_string())?;
                samples::serialize_pdf(&single)?
            }
            "txt" => self.extract_all_text().into_bytes(),
            "png" => {
                let rp = self.renderer.render(RenderRequest {
                    page: self.active_page,
                    kind: RequestKind::Pixels,
                    scale: 1.5,
                    ..Default::default()
                });
                let straight = premul_to_straight(&rp.rgba);
                encode_rgba_png(rp.width, rp.height, &straight)?
            }
            other => return Err(format!("unsupported export: .{other}")),
        };
        let real_ext = if ext == "split_pdf" { "pdf" } else { ext };
        let stem = if ext == "split_pdf" { "PCPAGE" } else { "PCDOC" };
        let ext_up = real_ext.to_ascii_uppercase();
        let candidates: Vec<PathBuf> = if std::path::Path::new("/disk").exists() {
            let _ = std::fs::create_dir_all("/disk/DOCS");
            vec![
                PathBuf::from(format!("/disk/DOCS/{stem}.{ext_up}")),
                PathBuf::from(format!("/disk/{stem}.{ext_up}")),
                PathBuf::from(format!("/ram/{stem}.{ext_up}")),
            ]
        } else {
            let d = std::env::temp_dir().join("buitenzorg-pdfcraft");
            let _ = std::fs::create_dir_all(&d);
            vec![d.join(format!("{stem}.{real_ext}"))]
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

    pub fn place_stamp(&mut self, stamp: StampKind) {
        self.annot_seq += 1;
        let dy = ((self.annot_seq % 4) as f64) * 48.0;
        let shape = Shape::Stamp {
            rect: [380.0, 560.0 - dy, 536.0, 608.0 - dy],
            stamp,
            by: Some("Buitenzorg OS".into()),
        };
        let _ = add_annotation(
            &mut self.doc,
            &NewAnnotation {
                page: self.active_page,
                style: Style::default_for(&shape),
                shape,
                contents: format!("{stamp:?} via PdfCraft"),
                author: "PdfCraft".into(),
            },
            &Meta { date: Some("D:20261230141500+07'00'".into()), id: format!("pc-st-{}", self.annot_seq) },
        );
        self.commit_doc_change(format!("{} `{stamp:?}`", self.lang.t("Stempel ditambahkan:", "Placed stamp:")));
    }

    fn execute_action(&mut self, act: Action) {
        match act {
            Action::SelectPage(i) => self.select_page(i),
            Action::PrevPage => self.select_page(self.active_page.saturating_sub(1)),
            Action::NextPage => self.select_page(self.active_page + 1),
            Action::Zoom(delta) => {
                self.zoom_pct = (self.zoom_pct + delta).clamp(60, 175);
                self.page_cache.clear();
                self.dirty = true;
            }
            Action::ZoomReset => {
                self.zoom_pct = 100;
                self.page_cache.clear();
                self.dirty = true;
            }
            Action::AddStamp(st) => self.place_stamp(st),
            Action::AddHighlight => {
                self.annot_seq += 1;
                let dy = ((self.annot_seq % 5) as f64) * 24.0;
                let shape = Shape::TextMarkup {
                    kind: Markup::Highlight,
                    quads: vec![rect_quad([54.0, 510.0 - dy, 460.0, 526.0 - dy])],
                };
                let _ = add_annotation(
                    &mut self.doc,
                    &NewAnnotation {
                        page: self.active_page,
                        style: Style::default_for(&shape),
                        shape,
                        contents: "Highlighted via PdfCraft".into(),
                        author: "PdfCraft".into(),
                    },
                    &Meta { date: None, id: format!("pc-hi-{}", self.annot_seq) },
                );
                self.commit_doc_change(self.lang.t("Sorotan kuning ditambahkan", "Yellow highlight added").into());
            }
            Action::AddNote => {
                self.annot_seq += 1;
                let dy = ((self.annot_seq % 5) as f64) * 32.0;
                let shape = Shape::Note { at: [520.0, 510.0 - dy], icon: NoteIcon::Comment };
                let _ = add_annotation(
                    &mut self.doc,
                    &NewAnnotation {
                        page: self.active_page,
                        style: Style::default_for(&shape),
                        shape,
                        contents: "Review note added on Buitenzorg OS".into(),
                        author: "PdfCraft".into(),
                    },
                    &Meta { date: None, id: format!("pc-nt-{}", self.annot_seq) },
                );
                self.commit_doc_change(self.lang.t("Catatan tempel ditambahkan", "Sticky note added").into());
            }
            Action::AddBox => {
                self.annot_seq += 1;
                let shape = Shape::Rectangle { rect: [46.0, 446.0, 548.0, 562.0] };
                let _ = add_annotation(
                    &mut self.doc,
                    &NewAnnotation {
                        page: self.active_page,
                        style: Style::default_for(&shape),
                        shape,
                        contents: "Callout box".into(),
                        author: "PdfCraft".into(),
                    },
                    &Meta { date: None, id: format!("pc-bx-{}", self.annot_seq) },
                );
                self.commit_doc_change(self.lang.t("Kotak anotasi ditambahkan", "Rectangle callout added").into());
            }
            Action::ToggleHideComments => {
                self.hide_comments = !self.hide_comments;
                self.rebuild_renderer();
                self.status_msg = if self.hide_comments {
                    self.lang.t("Anotasi disembunyikan sementara", "Annotations hidden in view")
                } else {
                    self.lang.t("Anotasi ditampilkan kembali", "Annotations visible")
                }
                .into();
                self.dirty = true;
            }
            Action::Rotate(deg) => {
                if rotate_pages(&mut self.doc, &[self.active_page], deg).is_ok() {
                    let rot = page_rotation(&self.doc, self.active_page).unwrap_or(0);
                    self.commit_doc_change(format!("{} ({rot}°)", self.lang.t("Halaman diputar", "Page rotated")));
                }
            }
            Action::DuplicatePage => {
                if duplicate_pages(&mut self.doc, &[self.active_page], None).is_ok() {
                    self.active_page += 1;
                    self.commit_doc_change(self.lang.t("Halaman diduplikasi", "Page duplicated").into());
                }
            }
            Action::InsertBlank => {
                let at = self.active_page + 1;
                if insert_blank_page(&mut self.doc, at, 595.28, 841.89).is_ok() {
                    self.active_page = at;
                    self.commit_doc_change(self.lang.t("Halaman A4 kosong disisipkan", "Inserted blank A4 page").into());
                }
            }
            Action::ReversePages => {
                let n = self.total_pages();
                let all: Vec<usize> = (0..n).collect();
                if reverse_pages(&mut self.doc, &all).is_ok() {
                    self.commit_doc_change(self.lang.t("Urutan halaman dibalik", "Reversed page order").into());
                }
            }
            Action::DeletePage => {
                if self.total_pages() > 1 && delete_pages(&mut self.doc, &[self.active_page]).is_ok() {
                    self.commit_doc_change(self.lang.t("Halaman dihapus", "Page deleted").into());
                }
            }
            Action::MergeAppendix => {
                let app_pdf = samples::appendix_pdf(self.lang);
                let at = self.total_pages();
                if import_pages(&mut self.doc, &app_pdf, &[0], at).is_ok() {
                    self.active_page = at;
                    self.commit_doc_change(self.lang.t("Lampiran PDF berhasil digabungkan (+1 hal)", "Merged appendix PDF (+1 page)").into());
                }
            }
            Action::SplitCurrentPage => {
                if let Err(e) = self.export_format("split_pdf") {
                    self.status_msg = format!("Split: {e}");
                    self.dirty = true;
                }
            }
            Action::SetReading(m) => {
                self.set_reading_mode(m);
                self.status_msg = self.lang.t("Mode warna baca diperbarui", "Reading color mode updated").into();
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
            Action::ResetDoc => {
                self.doc = samples::flagship_dossier(self.lang);
                self.active_page = 0;
                self.reading_mode = ReadingMode::Original;
                self.hide_comments = false;
                let msg = self.lang.t("Dokumen direset ke sampel", "Document reset to sample").into();
                self.commit_doc_change(msg);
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
            9 => {
                if self.last_focusable_count > 0 {
                    let next = self.ribbon.tv_focus_idx.map(|i| (i + 1) % self.last_focusable_count).unwrap_or(0);
                    self.ribbon.tv_focus_idx = Some(next);
                    self.dirty = true;
                }
            }
            27 => {
                self.ribbon.drawer_open = false;
                self.ribbon.tv_focus_idx = None;
                self.dirty = true;
            }
            KEY_UP => {
                self.scroll_y = (self.scroll_y - 48).clamp(0, 1200);
                self.dirty = true;
            }
            KEY_DOWN => {
                self.scroll_y = (self.scroll_y + 48).clamp(0, 1200);
                self.dirty = true;
            }
            KEY_LEFT | KEY_PGUP => self.execute_action(Action::PrevPage),
            KEY_RIGHT | KEY_PGDN => self.execute_action(Action::NextPage),
            KEY_HOME => self.select_page(0),
            KEY_END => self.select_page(self.total_pages().saturating_sub(1)),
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

        let tab_file = RibbonTab {
            title: "File".into(),
            is_file: true,
            groups: vec![
                RibbonGroup {
                    title: l.t("Ekspor PDF", "Export PDF").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(".PDF", Icon::Save, 60, Action::Export("pdf")).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(".TXT", Icon::Doc, 58, Action::Export("txt"))),
                        RibbonColumn::Large(RibbonBtn::new(".PNG", Icon::Export, 58, Action::Export("png"))),
                    ],
                },
                RibbonGroup {
                    title: l.t("Pisah & Reset", "Split & Reset").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Pisah 1 Hal", "Split Page"), Icon::PageBreak, 76, Action::SplitCurrentPage)),
                        RibbonColumn::Large(RibbonBtn::new("Reset", Icon::Reset, 58, Action::ResetDoc)),
                    ],
                },
            ],
        };

        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Navigasi", "Pages").into(),
                    columns: vec![RibbonColumn::Stack2(
                        RibbonBtn::new(l.t("Berikut", "Next"), Icon::Redo, 68, Action::NextPage),
                        Some(RibbonBtn::new(l.t("Sebelum", "Prev"), Icon::Undo, 68, Action::PrevPage)),
                    )],
                },
                RibbonGroup {
                    title: l.t("Anotasi Cepat", "Quick Annotate").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("APPROVED", Icon::Spark, 76, Action::AddStamp(StampKind::Approved)).accent(true)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Sorot", "Highlight"), Icon::Line, 78, Action::AddHighlight),
                            Some(RibbonBtn::new(l.t("Catatan", "Note"), Icon::Doc, 78, Action::AddNote)),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Halaman", "Organize").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Putar 90", "Rotate 90"), Icon::Reset, 70, Action::Rotate(90))),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Duplikat", "Duplicate"), Icon::Doc, 74, Action::DuplicatePage),
                            Some(RibbonBtn::new(l.t("+Gabung", "+Merge"), Icon::PageBreak, 74, Action::MergeAppendix)),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Simpan", "Export").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("PDF", Icon::Save, 54, Action::Export("pdf"))),
                        RibbonColumn::Large(RibbonBtn::new("TXT", Icon::Export, 54, Action::Export("txt"))),
                    ],
                },
            ],
        };

        let tab_annot = RibbonTab {
            title: l.t("Anotasi", "Annotate").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Stempel Bisnis ISO 32000-2", "ISO 32000-2 Business Stamps").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("APPROVED", Icon::Spark, 78, Action::AddStamp(StampKind::Approved)).accent(true)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("CONFIDENTIAL", Icon::Pdf, 104, Action::AddStamp(StampKind::Confidential)),
                            Some(RibbonBtn::new("DRAFT", Icon::Doc, 104, Action::AddStamp(StampKind::Draft))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new("FINAL", Icon::Save, 58, Action::AddStamp(StampKind::Final))),
                    ],
                },
                RibbonGroup {
                    title: l.t("Tandai & Catat", "Markup & Notes").into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Sorot", "Highlight"), Icon::Line, 78, Action::AddHighlight),
                            Some(RibbonBtn::new(l.t("Catatan", "Note"), Icon::Doc, 78, Action::AddNote)),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Kotak", "Box"), Icon::Margins, 78, Action::AddBox),
                            Some(RibbonBtn::new(l.t("Sembunyi", "Hide All"), Icon::Sidebar, 78, Action::ToggleHideComments).active(self.hide_comments)),
                        ),
                    ],
                },
            ],
        };

        let tab_org = RibbonTab {
            title: l.t("Atur", "Organize").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Rotasi", "Rotate").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("+90°", Icon::Redo, 56, Action::Rotate(90)).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new("-90°", Icon::Undo, 56, Action::Rotate(-90))),
                    ],
                },
                RibbonGroup {
                    title: l.t("Kelola Halaman", "Page Structure").into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("+Kosong", "+Blank"), Icon::Doc, 76, Action::InsertBlank),
                            Some(RibbonBtn::new(l.t("Duplikat", "Duplicate"), Icon::Spark, 76, Action::DuplicatePage)),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Balik", "Reverse"), Icon::Reset, 74, Action::ReversePages),
                            Some(RibbonBtn::new(l.t("Hapus", "Delete"), Icon::Line, 74, Action::DeletePage)),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Gabung & Pisah", "Merge & Split").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Gabung PDF", "Merge PDF"), Icon::PageBreak, 82, Action::MergeAppendix)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Pisah Hal", "Split Page"), Icon::Export, 72, Action::SplitCurrentPage)),
                    ],
                },
            ],
        };

        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Warna Baca", "Reading Colors").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Asli", "Normal"), Icon::Paper, 56, Action::SetReading(ReadingMode::Original)).active(self.reading_mode == ReadingMode::Original)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Gelap", "Dark"), Icon::Moon, 58, Action::SetReading(ReadingMode::DarkPaper)).active(self.reading_mode == ReadingMode::DarkPaper)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Kontras", "High-C"), Icon::Sun, 66, Action::SetReading(ReadingMode::HighContrast)).active(self.reading_mode == ReadingMode::HighContrast)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Panel & Zoom", "Panels & Zoom").into(),
                    columns: vec![
                        RibbonColumn::Large(
                            RibbonBtn::new(l.t("Inspektor", "Inspector"), Icon::Sidebar, 70, Action::ToggleSidebar)
                                .active(if device.metrics().sidebar_docked { self.show_sidebar_desktop } else { self.ribbon.drawer_open }),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Zoom +", Icon::ZoomIn, 70, Action::Zoom(15)),
                            Some(RibbonBtn::new("Zoom -", Icon::ZoomOut, 70, Action::Zoom(-15))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new("100%", Icon::Doc, 52, Action::ZoomReset)),
                    ],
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
                HeaderAction { label: "PDF".into(), icon: Icon::Save, width: 48, accent: true, action: Action::Export("pdf") },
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
            badge: "PC",
            app_title: "PdfCraft",
            subtitle: format!("{} {}/{}", l.t("Hal", "Pg"), self.active_page + 1, self.total_pages()),
            tabs: vec![tab_file, tab_home, tab_annot, tab_org, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Save, 24, Action::Export("pdf")).accent(true),
                RibbonBtn::new("R", Icon::Redo, 24, Action::Rotate(90)),
            ],
            right_actions,
        }
    }

    fn get_or_render_page(&mut self, page_idx: usize, scale: f32, preview: bool) -> (u32, u32, Vec<u8>) {
        let sc_key = (scale * 100.0).round() as u32;
        let rm_key = match self.reading_mode {
            ReadingMode::Original => 0,
            ReadingMode::DarkPaper => 1,
            ReadingMode::HighContrast => 2,
        };
        let key = (self.edit_rev, page_idx, sc_key, rm_key, self.hide_comments);
        if let Some(hit) = self.page_cache.get(&key) {
            return hit.clone();
        }
        if self.page_cache.len() > 16 {
            self.page_cache.clear();
        }
        let rp = self.renderer.render(RenderRequest {
            page: page_idx,
            kind: RequestKind::Pixels,
            scale,
            preview,
            ..Default::default()
        });
        let straight = premul_to_straight(&rp.rgba);
        let entry = (rp.width, rp.height, straight);
        self.page_cache.insert(key, entry.clone());
        entry
    }

    pub fn render_frame(&mut self) {
        self.hits.clear();
        let w = self.width as i32;
        let h = self.height as i32;
        let pal = CraftPalette::pdf(self.dark_ui);
        let device = self.active_device();
        let metrics = device.metrics();
        let fscale = device.font_scale();
        let chrome_h = metrics.chrome_h();
        let status_h = metrics.status_h;

        let sidebar_w = if device == DeviceClass::Tv { 268 } else { 232 };
        let sidebar_docked_vis = metrics.sidebar_docked && self.show_sidebar_desktop;
        let canvas_x = if sidebar_docked_vis { sidebar_w } else { 0 };
        let canvas_w = (w - canvas_x).max(240);
        let canvas_y = chrome_h;
        let canvas_h = (h - chrome_h - status_h).max(160);

        let total_pages = self.total_pages();
        let info = inspect(self.pdf_bytes.clone(), None).ok();
        let annot_count: usize = info.as_ref().map(|d| d.annotations.len()).unwrap_or(0);
        let outline_items: Vec<(String, usize)> = info
            .as_ref()
            .map(|d| d.outline.iter().take(5).map(|o| (o.title.clone(), o.page.unwrap_or(0))).collect())
            .unwrap_or_default();
        let cur_rot = page_rotation(&self.doc, self.active_page).unwrap_or(0);

        // Render main active PDF page via hayro + Vello CPU
        let pad = if device == DeviceClass::Phone { 20.0 } else { 44.0 };
        let base_fit = ((canvas_w as f32 - pad) / 595.28).clamp(0.45, 1.35);
        let scale = (base_fit * (self.zoom_pct as f32 / 100.0)).clamp(0.40, 2.0);
        let (pw, ph, main_px) = self.get_or_render_page(self.active_page, scale, false);

        // Pre-render page thumbnails if sidebar or drawer visible
        let show_drawer = !metrics.sidebar_docked && self.ribbon.drawer_open;
        let mut thumbs: Vec<(usize, u32, u32, Vec<u8>)> = Vec::new();
        if sidebar_docked_vis || show_drawer {
            for pi in 0..total_pages.min(4) {
                let (tw, th, tpx) = self.get_or_render_page(pi, 0.145, true);
                thumbs.push((pi, tw, th, tpx));
            }
        }

        let spec = self.build_ribbon_spec(device);

        let mut fb = FrameBuf::new(&mut self.framebuffer, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);

        // 1. Center PDF Page Canvas
        let px = canvas_x + ((canvas_w - pw as i32) / 2).max(8);
        let py = canvas_y + 14 - self.scroll_y;
        let clip = Rect::new(canvas_x, canvas_y, canvas_w, canvas_h);
        fb.fill_rect_alpha(px + 5, py + 6, pw as i32, ph as i32, [0, 0, 0], if self.dark_ui { 125 } else { 48 });
        fb.blit_clipped(px, py, pw as i32, ph as i32, &main_px, clip);
        fb.stroke_rect_clipped(px, py, pw as i32, ph as i32, pal.border, clip);

        // 2. Left Page Thumbnails + PDF Inspector Sidebar (Docked on Desktop/TV, Slide-Over Drawer on Phone/Tablet!)
        if show_drawer {
            fb.fill_rect_alpha(0, canvas_y, w, canvas_h, [0, 0, 0], 130);
            self.hits.push(Hit {
                rect: Rect::new(sidebar_w, canvas_y, (w - sidebar_w).max(0), canvas_h),
                action: Action::CloseDrawer,
            });
        }

        if sidebar_docked_vis || show_drawer {
            let sw = sidebar_w.min(w - 36);
            fb.fill_rect(0, canvas_y, sw, canvas_h, pal.sidebar);
            fb.fill_rect(sw - 1, canvas_y, 1, canvas_h, pal.border);

            let mut sy = canvas_y + 10;
            self.painter.draw_text(
                &mut fb,
                1,
                self.lang.t("INSPEKTOR PDF", "PDF INSPECTOR"),
                10.2 * fscale,
                12,
                sy,
                sw - 24,
                16,
                pal.accent,
            );
            sy += 20;

            // Metadata Card
            fb.fill_round_rect(10, sy, sw - 20, 82, 8, pal.card, Some(pal.border));
            let s1 = format!(
                "{}: {}/{total_pages}  ·  {cur_rot}°",
                self.lang.t("Hal", "Pg"),
                self.active_page + 1
            );
            let s2 = format!(
                "{}: {annot_count}  ·  {:.1} KiB",
                self.lang.t("Anotasi", "Annots"),
                self.pdf_bytes.len() as f64 / 1024.0
            );
            let s3 = format!("storytold/pdfcraft v0.24 · {}", device.code());
            self.painter.draw_text(&mut fb, 1, &s1, 10.8, 18, sy + 9, sw - 36, 16, pal.ink);
            self.painter.draw_text(&mut fb, 2, &s2, 10.0, 18, sy + 32, sw - 36, 16, pal.accent2);
            self.painter.draw_text(&mut fb, 2, &s3, 9.5, 18, sy + 54, sw - 36, 16, pal.accent);
            sy += 92;

            // Bookmarks (if any)
            if !outline_items.is_empty() && sy + 64 < canvas_y + canvas_h {
                self.painter.draw_text(
                    &mut fb,
                    1,
                    self.lang.t("MARKAH BUKU", "BOOKMARKS"),
                    10.0,
                    12,
                    sy,
                    sw - 24,
                    16,
                    pal.muted,
                );
                sy += 18;
                for (title, pg) in outline_items.iter().take(3) {
                    let br = Rect::new(10, sy, sw - 20, 22);
                    let act = *pg == self.active_page;
                    fb.fill_round_rect(br.x, br.y, br.w, br.h, 6, pal.card, Some(if act { pal.accent } else { pal.border }));
                    let short: String = title.chars().take(24).collect();
                    self.painter.draw_text(&mut fb, if act { 1 } else { 0 }, &short, 10.0, br.x + 8, br.y + 4, br.w - 16, 14, if act { pal.accent } else { pal.ink });
                    self.hits.push(Hit { rect: br, action: Action::SelectPage(*pg) });
                    sy += 26;
                }
                sy += 6;
            }

            // 2-Column Live Rendered Page Thumbnails Grid
            self.painter.draw_text(
                &mut fb,
                1,
                self.lang.t("HALAMAN PDF", "PDF PAGES"),
                10.0,
                12,
                sy,
                sw - 24,
                16,
                pal.muted,
            );
            sy += 18;
            let cell_w = (sw - 28) / 2;
            for (ti, (pi, tw, th, tpx)) in thumbs.iter().enumerate() {
                let col = (ti % 2) as i32;
                let row = (ti / 2) as i32;
                let bx = 10 + col * (cell_w + 8);
                let by = sy + row * (*th as i32 + 24);
                if by + (*th as i32) + 18 > canvas_y + canvas_h {
                    break;
                }
                let act = *pi == self.active_page;
                let r = Rect::new(bx, by, cell_w, *th as i32 + 18);
                fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, pal.card, Some(if act { pal.accent } else { pal.border }));
                let tx = r.x + (r.w - *tw as i32) / 2;
                fb.blit_clipped(tx, r.y + 4, *tw as i32, *th as i32, tpx, Rect::new(0, canvas_y, sw, canvas_h));
                let plbl = format!("{} {}", self.lang.t("Hal", "Pg"), pi + 1);
                let lw = self.painter.measure_width(1, &plbl, 9.2);
                self.painter.draw_text(
                    &mut fb,
                    1,
                    &plbl,
                    9.2,
                    r.x + (r.w - lw) / 2,
                    r.y + *th as i32 + 5,
                    r.w - 4,
                    12,
                    if act { pal.accent } else { pal.muted },
                );
                self.hits.push(Hit { rect: r, action: Action::SelectPage(*pi) });
            }
        }

        // 3. Shared Multi-Tab Office Ribbon Chrome (Topmost)
        let rres = render_ribbon_chrome(&mut fb, &mut self.painter, pal, &self.ribbon, &spec);
        self.ribbon_hits = rres.hits;
        self.last_focused_action = rres.focused_action;
        self.last_focusable_count = rres.focusable_count;

        // 4. Bottom Status Bar
        let sby = h - status_h;
        fb.fill_rect(0, sby, w, status_h, pal.bar);
        fb.fill_rect(0, sby, w, 1, pal.border);
        let right_res = if device == DeviceClass::Phone { 116 } else { 310 };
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
            format!("{}/{total_pages} · {}", self.active_page + 1, device.code())
        } else {
            format!(
                "{} {}/{total_pages} · {annot_count} {} · {}% · {}",
                self.lang.t("Hal", "Pg"),
                self.active_page + 1,
                self.lang.t("anotasi", "annots"),
                self.zoom_pct,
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
