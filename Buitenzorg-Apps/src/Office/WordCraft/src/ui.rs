//! Native Buitenzorg OS WordCraft GUI built directly over `wordcraft-doc` + `wordcraft-render` (Vello CPU)
//! and the shared `craft-bz-ui` Microsoft-Office-style Multi-Tab Ribbon & Multi-Device Responsive Chrome
//! (Phone / Tablet / Desktop PC / 10-Foot TV).

use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::Arc;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn,
    RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, TextPainter,
    render_ribbon_chrome,
};
use serde_json::json;
use wordcraft_doc::Block;
use wordcraft_fonts::{FontDb, FontFace};
use wordcraft_render::{DARK_PAPER, RenderOptions, Rendered, render_page, render_text_line};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::i18n::Lang;
use crate::templates;

#[derive(Clone)]
enum Action {
    SwitchDoc(usize),
    Cmd(&'static str),
    InsertTable(usize, usize),
    Export(&'static str),
    Zoom(i32),
    ZoomReset,
    TogglePaperDark,
    ToggleTheme,
    ToggleLang,
    ToggleSidebar,
    CycleDevice,
    SetDevice(DeviceOverride),
    ScrollToY(i32),
    CloseDrawer,
}

struct Hit {
    rect: Rect,
    action: Action,
}

/// Adapts WordCraft's Vello CPU `render_text_line` to `craft_bz_ui::TextPainter`.
struct VelloTextPainter {
    face_reg: Arc<FontFace>,
    face_bold: Arc<FontFace>,
    face_mono: Arc<FontFace>,
    text_cache: HashMap<(u8, u16, u16, String), Rendered>,
}

impl VelloTextPainter {
    fn new() -> Self {
        let db = FontDb::global();
        Self {
            face_reg: db.face("Inter", "Regular"),
            face_bold: db.face("Inter", "SemiBold"),
            face_mono: db.face("JetBrains Mono", "Regular"),
            text_cache: HashMap::new(),
        }
    }
}

impl TextPainter for VelloTextPainter {
    fn draw_text(
        &mut self,
        fb: &mut FrameBuf<'_>,
        face_kind: u8,
        text: &str,
        size: f32,
        x: i32,
        y: i32,
        max_w: i32,
        h: i32,
        color: [u8; 3],
    ) {
        if text.is_empty() || max_w <= 2 || h <= 2 {
            return;
        }
        let key = (face_kind, (size * 10.0) as u16, max_w.min(1200) as u16, text.to_string());
        if !self.text_cache.contains_key(&key) {
            if self.text_cache.len() > 320 {
                self.text_cache.clear();
            }
            let face = match face_kind {
                1 => &self.face_bold,
                2 => &self.face_mono,
                _ => &self.face_reg,
            };
            let r = render_text_line(face, text, size, max_w as f32, h as f32, 0.0, 1.0);
            self.text_cache.insert(key.clone(), r);
        }
        let Some(rend) = self.text_cache.get(&key) else {
            return;
        };
        let rw = rend.width as i32;
        let rh = rend.height as i32;
        let fbw = fb.width;
        let fbh = fb.height;
        let pixels = &rend.pixels;

        for sy in 0..rh {
            let dy = y + sy;
            if dy < 0 || dy >= fbh {
                continue;
            }
            for sx in 0..rw {
                let dx = x + sx;
                if dx < 0 || dx >= fbw {
                    continue;
                }
                let si = ((sy * rw + sx) * 4) as usize;
                let a = 255u32.saturating_sub(pixels[si] as u32);
                if a == 0 {
                    continue;
                }
                let di = ((dy * fbw + dx) * 4) as usize;
                let inv = 255 - a;
                fb.pixels[di] = ((color[0] as u32 * a + fb.pixels[di] as u32 * inv) / 255) as u8;
                fb.pixels[di + 1] = ((color[1] as u32 * a + fb.pixels[di + 1] as u32 * inv) / 255) as u8;
                fb.pixels[di + 2] = ((color[2] as u32 * a + fb.pixels[di + 2] as u32 * inv) / 255) as u8;
                fb.pixels[di + 3] = 255;
            }
        }
    }
}

pub struct WordCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark_ui: bool,
    pub dark_paper: bool,
    pub show_sidebar_desktop: bool,
    pub zoom_pct: i32,
    pub scroll_y: i32,
    pub active_tab: usize,
    pub ribbon: RibbonState,
    pub session: crate::session::Session,
    pub status_msg: String,
    pub dirty: bool,
    pub edit_rev: u64,
    pub opened_path: Option<String>,
    painter: VelloTextPainter,
    page_cache: HashMap<(u64, usize, i32, bool), Rendered>,
    ribbon_hits: Vec<(Rect, RibbonHit<Action>)>,
    hits: Vec<Hit>,
    last_focused_action: Option<Action>,
    last_focusable_count: usize,
}

impl WordCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark_ui: bool, open_file: Option<&str>) -> Self {
        let (doc, opened_path, status_msg) = if let Some(path) = open_file {
            match crate::session::io::open_path(std::path::Path::new(path)) {
                Ok(d) => (
                    d,
                    Some(path.to_string()),
                    format!("{}: {path}", lang.t("Dibuka", "Opened")),
                ),
                Err(e) => (
                    templates::flagship_report(lang),
                    None,
                    format!("{}: {e}", lang.t("Gagal buka, muat templat", "Open failed, loaded sample")),
                ),
            }
        } else {
            (
                templates::flagship_report(lang),
                None,
                lang.t(
                    "Siap — gunakan Ribbon multi-tab untuk memformat, tata letak, dan ekspor .DOCX / .PDF",
                    "Ready — use the multi-tab Ribbon for formatting, page layout & .DOCX / .PDF export",
                )
                .to_string(),
            )
        };

        let mut app = Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark_ui,
            dark_paper: false,
            show_sidebar_desktop: true,
            zoom_pct: 100,
            scroll_y: 0,
            active_tab: 0,
            ribbon: RibbonState::default(),
            session: crate::session::Session::new(doc),
            status_msg,
            dirty: true,
            edit_rev: 1,
            opened_path,
            painter: VelloTextPainter::new(),
            page_cache: HashMap::new(),
            ribbon_hits: Vec::new(),
            hits: Vec::new(),
            last_focused_action: None,
            last_focusable_count: 0,
        };
        let _ = app.session.run("caret.docStart", &json!({}));
        app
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

    pub fn resize(&mut self, w: u32, h: u32) {
        self.width = w.max(360);
        self.height = h.max(400);
        self.framebuffer.resize((self.width as usize) * (self.height as usize) * 4, 0);
        self.page_cache.clear();
        self.dirty = true;
    }

    pub fn switch_template(&mut self, idx: usize) {
        self.active_tab = idx;
        let doc = match idx {
            0 => templates::flagship_report(self.lang),
            1 => templates::official_letter(self.lang),
            _ => templates::blank_doc(self.lang),
        };
        self.session = crate::session::Session::new(doc);
        let _ = self.session.run("caret.docStart", &json!({}));
        self.scroll_y = 0;
        self.opened_path = None;
        self.edit_rev += 1;
        self.page_cache.clear();
        self.status_msg = match idx {
            0 => self.lang.t("Memuat templat Laporan Ekosistem", "Loaded Studio Handbook sample").to_string(),
            1 => self.lang.t("Memuat templat Surat Resmi", "Loaded Formal Letter template").to_string(),
            _ => self.lang.t("Dokumen baru siap diketik", "Blank document ready for typing").to_string(),
        };
        self.dirty = true;
    }

    pub fn toggle_theme(&mut self) {
        self.dark_ui = !self.dark_ui;
        self.dirty = true;
    }

    pub fn toggle_paper_dark(&mut self) {
        self.dark_paper = !self.dark_paper;
        self.page_cache.clear();
        self.dirty = true;
    }

    pub fn toggle_lang(&mut self) {
        self.lang = self.lang.toggle();
        if self.opened_path.is_none() && self.edit_rev <= 2 {
            self.switch_template(self.active_tab);
        }
        self.status_msg = self
            .lang
            .t("Bahasa dialihkan ke Bahasa Indonesia", "Language switched to English")
            .to_string();
        self.dirty = true;
    }

    pub fn scroll_by(&mut self, delta: i32) {
        self.scroll_y = (self.scroll_y + delta).clamp(0, 4800);
        self.dirty = true;
    }

    pub fn run_cmd(&mut self, cmd_id: &str, params: serde_json::Value) {
        match self.session.run(cmd_id, &params) {
            Ok(_) => {
                self.edit_rev += 1;
                self.page_cache.clear();
                self.status_msg = format!("{} `{cmd_id}`", self.lang.t("Diterapkan:", "Applied:"));
            }
            Err(e) => {
                self.status_msg = format!("{cmd_id}: {e}");
            }
        }
        self.dirty = true;
    }

    pub fn export_format(&mut self, ext: &str) -> Result<(PathBuf, usize), String> {
        let virtual_name = format!("WCDOC.{ext}");
        let bytes = crate::session::io::save_bytes(&virtual_name, &self.session.doc)?;
        let ext_upper = ext.to_ascii_uppercase();
        let ext3: String = ext_upper.chars().take(3).collect();
        let candidates: Vec<PathBuf> = if std::path::Path::new("/disk").exists() {
            let _ = std::fs::create_dir_all("/disk/DOCS");
            vec![
                PathBuf::from(format!("/disk/DOCS/WCDOC.{ext_upper}")),
                PathBuf::from(format!("/disk/DOCS/WCDOC.{ext3}")),
                PathBuf::from(format!("/disk/WCDOC.{ext3}")),
                PathBuf::from(format!("/ram/WCDOC.{ext3}")),
            ]
        } else {
            let d = std::env::temp_dir().join("buitenzorg-wordcraft");
            let _ = std::fs::create_dir_all(&d);
            vec![d.join(&virtual_name)]
        };

        let mut last_err = String::new();
        let mut saved_path: Option<PathBuf> = None;
        for out_path in candidates {
            match std::fs::write(&out_path, &bytes) {
                Ok(()) => {
                    saved_path = Some(out_path);
                    break;
                }
                Err(e) => {
                    last_err = format!("{}: {e}", out_path.display());
                }
            }
        }
        let out_path = saved_path.ok_or(last_err)?;
        let sz = bytes.len();
        self.status_msg = format!(
            "{} {} ({:.1} KiB)",
            self.lang.t("Tersimpan:", "Saved:"),
            out_path.display(),
            (sz as f64) / 1024.0
        );
        self.dirty = true;
        Ok((out_path, sz))
    }

    fn execute_action(&mut self, act: Action) {
        match act {
            Action::SwitchDoc(i) => {
                self.switch_template(i);
                self.ribbon.drawer_open = false;
            }
            Action::Cmd(id) => self.run_cmd(id, json!({})),
            Action::InsertTable(r, c) => self.run_cmd("insert.table", json!({"rows": r, "cols": c})),
            Action::Export(ext) => {
                if let Err(e) = self.export_format(ext) {
                    self.status_msg = format!("{} .{ext}: {e}", self.lang.t("Gagal ekspor", "Export failed"));
                    self.dirty = true;
                }
            }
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
            Action::TogglePaperDark => self.toggle_paper_dark(),
            Action::ToggleTheme => self.toggle_theme(),
            Action::ToggleLang => self.toggle_lang(),
            Action::ToggleSidebar => {
                if self.active_device().metrics().sidebar_docked {
                    self.show_sidebar_desktop = !self.show_sidebar_desktop;
                } else {
                    self.ribbon.drawer_open = !self.ribbon.drawer_open;
                }
                self.dirty = true;
            }
            Action::CycleDevice => {
                let next = self.ribbon.device_override.cycle();
                self.set_device_override(next);
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::ScrollToY(target_y) => {
                self.scroll_y = target_y.max(0);
                self.ribbon.drawer_open = false;
                self.dirty = true;
            }
            Action::CloseDrawer => {
                self.ribbon.drawer_open = false;
                self.dirty = true;
            }
        }
    }

    pub fn handle_click(&mut self, x: i32, y: i32) {
        // Check ribbon chrome hits first (topmost layer)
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
        // Check app-specific hits (drawer/sidebar/status controls) in reverse draw order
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
                // Tab cycles TV / keyboard Ribbon focus ring
                if self.last_focusable_count > 0 {
                    let next = self.ribbon.tv_focus_idx.map(|i| (i + 1) % self.last_focusable_count).unwrap_or(0);
                    self.ribbon.tv_focus_idx = Some(next);
                    self.dirty = true;
                }
            }
            27 => {
                // Escape closes drawer or clears keyboard ribbon focus
                self.ribbon.drawer_open = false;
                self.ribbon.tv_focus_idx = None;
                self.dirty = true;
            }
            KEY_UP => self.scroll_by(-48),
            KEY_DOWN => self.scroll_by(48),
            KEY_PGUP => self.scroll_by(-280),
            KEY_PGDN => self.scroll_by(280),
            KEY_LEFT => self.run_cmd("caret.left", json!({})),
            KEY_RIGHT => self.run_cmd("caret.right", json!({})),
            KEY_HOME => self.run_cmd("caret.home", json!({})),
            KEY_END => self.run_cmd("caret.end", json!({})),
            8 | 127 => self.run_cmd("text.backspace", json!({})),
            10 | 13 => {
                if self.active_device() == DeviceClass::Tv
                    && let Some(act) = self.last_focused_action.clone()
                {
                    self.execute_action(act);
                } else {
                    self.run_cmd("text.newline", json!({}));
                }
            }
            c if (32..=126).contains(&c) => {
                if let Some(ch) = char::from_u32(c) {
                    let s = ch.to_string();
                    self.run_cmd("text.insert", json!({"text": s}));
                }
            }
            _ => {}
        }
    }

    fn doc_stats(&self) -> (usize, usize, usize, Vec<(String, usize)>) {
        let mut words = 0usize;
        let mut paras = 0usize;
        let mut tables = 0usize;
        let mut headings = Vec::new();
        for (idx, blk) in self.session.doc.body.iter().enumerate() {
            match blk.as_ref() {
                Block::Para(p) => {
                    paras += 1;
                    let txt = p.plain_text();
                    words += txt.split_whitespace().count();
                    let style = p.props.style.as_deref().unwrap_or("");
                    if matches!(style, "Title" | "Heading1" | "Heading2" | "Heading3")
                        && !txt.trim().is_empty()
                    {
                        let short: String = txt.trim().chars().take(25).collect();
                        headings.push((short, idx));
                    }
                }
                Block::Table(t) => {
                    tables += 1;
                    for row in &t.rows {
                        for cell in &row.cells {
                            for cb in &cell.blocks {
                                if let Block::Para(cp) = cb.as_ref() {
                                    words += cp.plain_text().split_whitespace().count();
                                }
                            }
                        }
                    }
                }
            }
        }
        (words, paras, tables, headings)
    }

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let l = self.lang;
        let tp = self.session.typing_props();
        let is_b = tp.bold.unwrap_or(false);
        let is_i = tp.italic.unwrap_or(false);
        let is_u = tp.underline.is_some();
        let is_s = tp.strike.unwrap_or(false);
        let is_a4 = self.session.is_a4();
        let is_land = self.session.is_landscape();
        let is_narrow = self.session.is_narrow_margins();
        let dev_ov = self.ribbon.device_override;

        let tab_file = RibbonTab {
            title: "File".into(),
            is_file: true,
            groups: vec![
                RibbonGroup {
                    title: l.t("Templat Dokumen", "Templates").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Laporan", "Handbook"), Icon::Doc, 66, Action::SwitchDoc(0)).active(self.active_tab == 0)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Surat", "Letter"), Icon::Doc, 58, Action::SwitchDoc(1)).active(self.active_tab == 1)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Baru", "Blank"), Icon::Spark, 56, Action::SwitchDoc(2)).active(self.active_tab == 2)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Ekspor Multi-Format", "Multi-Format Export").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(".DOCX", Icon::Save, 64, Action::Export("docx")).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(".PDF", Icon::Pdf, 58, Action::Export("pdf"))),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(".MD", Icon::Export, 62, Action::Export("md")),
                            Some(RibbonBtn::new(".HTML", Icon::Export, 62, Action::Export("html"))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(".RTF", Icon::Export, 60, Action::Export("rtf")),
                            Some(RibbonBtn::new(".ODT", Icon::Export, 60, Action::Export("odt"))),
                        ),
                    ],
                },
            ],
        };

        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Riwayat", "History").into(),
                    columns: vec![RibbonColumn::Stack2(
                        RibbonBtn::new(l.t("Urung", "Undo"), Icon::Undo, 66, Action::Cmd("edit.undo")),
                        Some(RibbonBtn::new(l.t("Ulang", "Redo"), Icon::Redo, 66, Action::Cmd("edit.redo"))),
                    )],
                },
                RibbonGroup {
                    title: "Font".into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("B", Icon::None, 28, Action::Cmd("format.bold")).active(is_b),
                            RibbonBtn::new("I", Icon::None, 28, Action::Cmd("format.italic")).active(is_i),
                            RibbonBtn::new("U", Icon::None, 28, Action::Cmd("format.underline")).active(is_u),
                            RibbonBtn::new("S", Icon::None, 28, Action::Cmd("format.strike")).active(is_s),
                            RibbonBtn::new("A-", Icon::None, 32, Action::Cmd("format.sizeDown")),
                            RibbonBtn::new("A+", Icon::None, 32, Action::Cmd("format.sizeUp")),
                        ],
                        bottom: vec![
                            RibbonBtn::new("Normal", Icon::None, 56, Action::Cmd("para.normal")),
                            RibbonBtn::new("H1", Icon::None, 34, Action::Cmd("para.heading1")),
                            RibbonBtn::new("H2", Icon::None, 34, Action::Cmd("para.heading2")),
                            RibbonBtn::new("H3", Icon::None, 34, Action::Cmd("para.heading3")),
                            RibbonBtn::new(l.t("Bersih", "Clear"), Icon::None, 48, Action::Cmd("format.clear")),
                        ],
                    }],
                },
                RibbonGroup {
                    title: l.t("Paragraf", "Paragraph").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("", Icon::AlignLeft, 30, Action::Cmd("para.alignLeft")),
                            RibbonBtn::new("", Icon::AlignCenter, 30, Action::Cmd("para.alignCenter")),
                            RibbonBtn::new("", Icon::AlignRight, 30, Action::Cmd("para.alignRight")),
                            RibbonBtn::new("", Icon::AlignJustify, 30, Action::Cmd("para.alignJustify")),
                        ],
                        bottom: vec![
                            RibbonBtn::new("", Icon::Bullets, 30, Action::Cmd("para.bullets")),
                            RibbonBtn::new("", Icon::Numbers, 30, Action::Cmd("para.numbering")),
                            RibbonBtn::new("1.15", Icon::None, 34, Action::Cmd("para.space115")),
                            RibbonBtn::new("1.5", Icon::None, 30, Action::Cmd("para.space15")),
                        ],
                    }],
                },
                RibbonGroup {
                    title: l.t("Sisipkan", "Insert").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("+Tabel", "+Table"), Icon::Table, 62, Action::InsertTable(3, 3))),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Garis", "Rule"), Icon::Line, 64, Action::Cmd("insert.horizontalLine")),
                            Some(RibbonBtn::new(l.t("Catatan", "Callout"), Icon::Spark, 64, Action::Cmd("insert.callout"))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Simpan", "Export").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("DOCX", Icon::Save, 58, Action::Export("docx")).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new("PDF", Icon::Pdf, 54, Action::Export("pdf"))),
                    ],
                },
            ],
        };

        let tab_insert = RibbonTab {
            title: l.t("Sisipkan", "Insert").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Tabel", "Tables").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Tabel 3x3", "Table 3x3"), Icon::Table, 76, Action::InsertTable(3, 3)).accent(true)),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Tabel 2x4", "Table 2x4"), Icon::Table, 84, Action::InsertTable(2, 4)),
                            Some(RibbonBtn::new(l.t("Garis Pemisah", "Horiz. Rule"), Icon::Line, 84, Action::Cmd("insert.horizontalLine"))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Halaman & Blok", "Pages & Blocks").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Pindah Hal", "Page Break"), Icon::PageBreak, 78, Action::Cmd("insert.pageBreak"))),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Kotak Catatan", "Callout Box"), Icon::Spark, 84, Action::Cmd("insert.callout"))),
                    ],
                },
                RibbonGroup {
                    title: l.t("Templat Cepat", "Quick Templates").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Laporan", "Handbook"), Icon::Doc, 68, Action::SwitchDoc(0)).active(self.active_tab == 0)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Surat", "Letter"), Icon::Doc, 60, Action::SwitchDoc(1)).active(self.active_tab == 1)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Baru", "Blank"), Icon::Doc, 56, Action::SwitchDoc(2)).active(self.active_tab == 2)),
                    ],
                },
            ],
        };

        let tab_layout = RibbonTab {
            title: l.t("Tata Letak", "Layout").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Ukuran Kertas", "Paper Size").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("A4", Icon::PagePortrait, 54, Action::Cmd("layout.paperA4")).active(is_a4)),
                        RibbonColumn::Large(RibbonBtn::new("Letter", Icon::PagePortrait, 60, Action::Cmd("layout.paperLetter")).active(!is_a4)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Orientasi", "Orientation").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Potret", "Portrait"), Icon::PagePortrait, 64, Action::Cmd("layout.portrait")).active(!is_land)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Lanskap", "Landscape"), Icon::PageLandscape, 72, Action::Cmd("layout.landscape")).active(is_land)),
                    ],
                },
                RibbonGroup {
                    title: "Margin".into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("Normal 1\"", Icon::Margins, 76, Action::Cmd("layout.marginNormal")).active(!is_narrow)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Sempit", "Narrow"), Icon::Margins, 68, Action::Cmd("layout.marginNarrow")).active(is_narrow)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Spasi Baris", "Line Spacing").into(),
                    columns: vec![RibbonColumn::Stack2(
                        RibbonBtn::new("1.15x", Icon::AlignJustify, 68, Action::Cmd("para.space115")),
                        Some(RibbonBtn::new("1.5x", Icon::AlignJustify, 68, Action::Cmd("para.space15"))),
                    )],
                },
            ],
        };

        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Mode Baca", "Reading").into(),
                    columns: vec![
                        RibbonColumn::Large(
                            RibbonBtn::new(l.t("Kertas Gelap", "Dark Paper"), Icon::Paper, 84, Action::TogglePaperDark).active(self.dark_paper),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(
                                if self.dark_ui { l.t("Tema Terang", "Light Theme") } else { l.t("Tema Gelap", "Dark Theme") },
                                if self.dark_ui { Icon::Sun } else { Icon::Moon },
                                92,
                                Action::ToggleTheme,
                            ),
                            Some(RibbonBtn::new(
                                l.t("Bahasa: ID/EN", "Lang: EN/ID"),
                                Icon::Spark,
                                92,
                                Action::ToggleLang,
                            )),
                        ),
                    ],
                },
                RibbonGroup {
                    title: "Zoom".into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Zoom +", Icon::ZoomIn, 74, Action::Zoom(15)),
                            Some(RibbonBtn::new("Zoom -", Icon::ZoomOut, 74, Action::Zoom(-15))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new("100%", Icon::Doc, 54, Action::ZoomReset)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Panel", "Panels").into(),
                    columns: vec![RibbonColumn::Large(
                        RibbonBtn::new(l.t("Inspektor", "Inspector"), Icon::Sidebar, 72, Action::ToggleSidebar)
                            .active(if device.metrics().sidebar_docked { self.show_sidebar_desktop } else { self.ribbon.drawer_open }),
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
                HeaderAction {
                    label: "DOCX".into(),
                    icon: Icon::Save,
                    width: 52,
                    accent: true,
                    action: Action::Export("docx"),
                },
                HeaderAction {
                    label: l.code().into(),
                    icon: Icon::None,
                    width: 34,
                    accent: false,
                    action: Action::ToggleLang,
                },
                HeaderAction {
                    label: if self.dark_ui { "L" } else { "D" }.into(),
                    icon: Icon::None,
                    width: 30,
                    accent: false,
                    action: Action::ToggleTheme,
                },
            ]
        } else {
            vec![
                HeaderAction {
                    label: dev_ov.pill_label(device).into(),
                    icon: Icon::Device,
                    width: 78,
                    accent: false,
                    action: Action::CycleDevice,
                },
                HeaderAction {
                    label: l.code().into(),
                    icon: Icon::None,
                    width: 38,
                    accent: false,
                    action: Action::ToggleLang,
                },
                HeaderAction {
                    label: if self.dark_ui { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") }.into(),
                    icon: if self.dark_ui { Icon::Sun } else { Icon::Moon },
                    width: 72,
                    accent: false,
                    action: Action::ToggleTheme,
                },
            ]
        };

        let doc_title = if self.session.doc.core.title.is_empty() {
            l.t("Dokumen", "Document").to_string()
        } else {
            self.session.doc.core.title.clone()
        };

        RibbonSpec {
            badge: "WC",
            app_title: "WordCraft",
            subtitle: doc_title,
            tabs: vec![tab_file, tab_home, tab_insert, tab_layout, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Save, 24, Action::Export("docx")).accent(true),
                RibbonBtn::new("U", Icon::Undo, 24, Action::Cmd("edit.undo")),
                RibbonBtn::new("R", Icon::Redo, 24, Action::Cmd("edit.redo")),
            ],
            right_actions,
        }
    }

    pub fn render_frame(&mut self) {
        self.hits.clear();
        let w = self.width as i32;
        let h = self.height as i32;
        let pal = CraftPalette::word(self.dark_ui);
        let device = self.active_device();
        let metrics = device.metrics();
        let chrome_h = metrics.chrome_h();
        let status_h = metrics.status_h;
        let fscale = device.font_scale();

        let sidebar_docked_visible = metrics.sidebar_docked && self.show_sidebar_desktop;
        let canvas_x = if sidebar_docked_visible { metrics.sidebar_w } else { 0 };
        let canvas_w = (w - canvas_x).max(240);
        let canvas_y = chrome_h;
        let canvas_h = (h - chrome_h - status_h).max(160);

        // Compute live layout & document metrics before borrowing framebuffer
        let layout = self.session.layout();
        let page_count = layout.pages.len().max(1);
        let (words, paras, tables, headings) = self.doc_stats();
        let spec = self.build_ribbon_spec(device);

        // Populate page cache cleanly before framebuffer borrow
        let page_pad = if device == DeviceClass::Phone { 20.0 } else { 52.0 };
        let first_pw = layout.pages.first().map(|pg| pg.w).unwrap_or(595.0);
        let base_fit = ((canvas_w as f32 - page_pad) / first_pw).clamp(0.42, 1.35);
        let scale = (base_fit * (self.zoom_pct as f32 / 100.0)).clamp(0.40, 2.0);
        let gap = if device == DeviceClass::Phone { 14i32 } else { 22i32 };

        let mut opts = RenderOptions::default();
        opts.dark = self.dark_paper;
        opts.dark_paper = DARK_PAPER;
        opts.baseline_snap = true;
        opts.hinting = true;

        let mut cur_y = canvas_y + 14 - self.scroll_y;
        let mut active_page = 1usize;
        let mut draw_pages: Vec<(usize, i32, i32, i32, i32)> = Vec::new();
        for (pi, page) in layout.pages.iter().enumerate() {
            let pw = ((page.w * scale).round() as i32).max(1);
            let ph = ((page.h * scale).round() as i32).max(1);
            let px = canvas_x + ((canvas_w - pw) / 2).max(8);
            if cur_y + ph >= canvas_y && cur_y < canvas_y + canvas_h {
                if cur_y <= canvas_y + canvas_h / 2 {
                    active_page = pi + 1;
                }
                let key = (self.edit_rev, pi, self.zoom_pct, self.dark_paper);
                if !self.page_cache.contains_key(&key) {
                    if self.page_cache.len() > 8 {
                        self.page_cache.clear();
                    }
                    let rendered = render_page(&self.session.doc, page, scale, &opts);
                    self.page_cache.insert(key, rendered);
                }
                draw_pages.push((pi, px, cur_y, pw, ph));
            }
            cur_y += ph + gap;
        }

        // Now paint entire frame directly onto RGBA framebuffer
        let mut fb = FrameBuf::new(&mut self.framebuffer, self.width, self.height);

        // 1. Desk workspace & Vello CPU rendered pages
        fb.fill_rect(0, 0, w, h, pal.desk);
        let clip = Rect::new(canvas_x, canvas_y, canvas_w, canvas_h);
        for (pi, px, py, pw, ph) in draw_pages {
            fb.fill_rect_alpha(px + 5, py + 6, pw, ph, [0, 0, 0], if self.dark_ui { 115 } else { 42 });
            let key = (self.edit_rev, pi, self.zoom_pct, self.dark_paper);
            if let Some(rend) = self.page_cache.get(&key) {
                let pixels = rend.to_straight();
                fb.blit_clipped(px, py, rend.width as i32, rend.height as i32, &pixels, clip);
            }
            fb.stroke_rect_clipped(px, py, pw, ph, pal.border, clip);
        }

        // 2. Inspector Sidebar (Docked on Desktop/TV, or Slide-Over Drawer on Phone/Tablet!)
        let show_drawer = !metrics.sidebar_docked && self.ribbon.drawer_open;
        if show_drawer {
            // Backdrop dim scrim closing drawer on tap
            fb.fill_rect_alpha(0, canvas_y, w, canvas_h, [0, 0, 0], 130);
            self.hits.push(Hit {
                rect: Rect::new(metrics.sidebar_w, canvas_y, (w - metrics.sidebar_w).max(0), canvas_h),
                action: Action::CloseDrawer,
            });
        }

        if sidebar_docked_visible || show_drawer {
            let sw = metrics.sidebar_w.min(w - 36);
            fb.fill_rect(0, canvas_y, sw, canvas_h, pal.sidebar);
            fb.fill_rect(sw - 1, canvas_y, 1, canvas_h, pal.border);

            let mut sy = canvas_y + 12;
            self.painter.draw_text(
                &mut fb,
                1,
                self.lang.t("INSPEKTOR DOKUMEN", "DOCUMENT INSPECTOR"),
                10.5 * fscale,
                12,
                sy,
                sw - 24,
                18,
                pal.accent,
            );
            sy += (20.0 * fscale) as i32;

            // Template quick switcher pills inside sidebar
            let tab_labels = [
                self.lang.t("Laporan", "Report"),
                self.lang.t("Surat", "Letter"),
                self.lang.t("Baru", "Blank"),
            ];
            let pill_w = (sw - 32) / 3;
            for (ti, lbl) in tab_labels.iter().enumerate() {
                let r = Rect::new(12 + (ti as i32) * (pill_w + 4), sy, pill_w, 24);
                let active = self.active_tab == ti;
                fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, if active { pal.accent } else { pal.btn }, Some(pal.border));
                let tw = self.painter.measure_width(1, lbl, 10.0);
                self.painter.draw_text(
                    &mut fb,
                    1,
                    lbl,
                    10.0,
                    r.x + (r.w - tw).max(4) / 2,
                    r.y + 5,
                    r.w - 6,
                    16,
                    if active { pal.accent_ink } else { pal.ink },
                );
                self.hits.push(Hit { rect: r, action: Action::SwitchDoc(ti) });
            }
            sy += 32;

            // Live Stats Card
            let card_h = (96.0 * fscale) as i32;
            fb.fill_round_rect(12, sy, sw - 24, card_h, 8, pal.card, Some(pal.border));
            let title_str = if self.session.doc.core.title.is_empty() {
                self.lang.t("Tanpa Judul", "Untitled").to_string()
            } else {
                self.session.doc.core.title.chars().take(24).collect()
            };
            self.painter.draw_text(&mut fb, 1, &title_str, 11.5 * fscale, 20, sy + 8, sw - 40, 18, pal.ink);
            let st1 = format!(
                "{}: {active_page}/{page_count}  ·  {}: {words}",
                self.lang.t("Hal", "Pg"),
                self.lang.t("Kata", "Words")
            );
            let st2 = format!(
                "{}: {paras}  ·  {}: {tables}",
                self.lang.t("Paragraf", "Paras"),
                self.lang.t("Tabel", "Tables")
            );
            let paper_lbl = format!(
                "{} · {} · {}",
                if self.session.is_a4() { "A4" } else { "Letter" },
                if self.session.is_landscape() {
                    self.lang.t("Lanskap", "Landscape")
                } else {
                    self.lang.t("Potret", "Portrait")
                },
                device.code()
            );
            self.painter.draw_text(&mut fb, 2, &st1, 10.2 * fscale, 20, sy + 30, sw - 40, 16, pal.accent);
            self.painter.draw_text(&mut fb, 2, &st2, 10.2 * fscale, 20, sy + 49, sw - 40, 16, pal.muted);
            self.painter.draw_text(&mut fb, 2, &paper_lbl, 9.8 * fscale, 20, sy + 69, sw - 40, 16, pal.accent2);
            sy += card_h + 12;

            // Document Outline Headings
            if sy + 80 < canvas_y + canvas_h {
                self.painter.draw_text(
                    &mut fb,
                    1,
                    self.lang.t("KERANGKA JUDUL", "DOCUMENT OUTLINE"),
                    10.2 * fscale,
                    12,
                    sy,
                    sw - 24,
                    16,
                    pal.muted,
                );
                sy += 20;
                for (hi, (htxt, _)) in headings.iter().take(5).enumerate() {
                    if sy + 28 > canvas_y + canvas_h - 115 {
                        break;
                    }
                    let hr = Rect::new(12, sy, sw - 24, 24);
                    fb.fill_round_rect(hr.x, hr.y, hr.w, hr.h, 6, pal.card, Some(pal.border));
                    self.painter.draw_text(&mut fb, 0, htxt, 10.5 * fscale, hr.x + 8, hr.y + 4, hr.w - 16, 16, pal.ink);
                    self.hits.push(Hit { rect: hr, action: Action::ScrollToY((hi as i32) * 110) });
                    sy += 28;
                }
                sy += 8;
            }

            // Quick Multi-Format Export Grid
            if sy + 96 <= canvas_y + canvas_h {
                self.painter.draw_text(
                    &mut fb,
                    1,
                    self.lang.t("EKSPOR MULTI-FORMAT", "MULTI-FORMAT EXPORT"),
                    10.2 * fscale,
                    12,
                    sy,
                    sw - 24,
                    16,
                    pal.accent,
                );
                sy += 20;
                let fmts: [(&str, &str); 6] = [
                    (".DOCX", "docx"),
                    (".PDF", "pdf"),
                    (".MD", "md"),
                    (".HTML", "html"),
                    (".RTF", "rtf"),
                    (".ODT", "odt"),
                ];
                let bw = (sw - 32) / 2;
                for (fi, (lbl, ext)) in fmts.iter().enumerate() {
                    let col = (fi % 2) as i32;
                    let row = (fi / 2) as i32;
                    let r = Rect::new(12 + col * (bw + 8), sy + row * 30, bw, 24);
                    let hi = fi < 2;
                    fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, if hi { pal.accent } else { pal.btn }, Some(pal.border));
                    let tw = self.painter.measure_width(1, lbl, 10.2);
                    self.painter.draw_text(
                        &mut fb,
                        1,
                        lbl,
                        10.2,
                        r.x + (r.w - tw).max(4) / 2,
                        r.y + 5,
                        r.w - 6,
                        16,
                        if hi { pal.accent_ink } else { pal.ink },
                    );
                    self.hits.push(Hit { rect: r, action: Action::Export(ext) });
                }
            }
        }

        // 3. Shared Microsoft-Office-Style Multi-Tab Ribbon Chrome (Topmost)
        let rres = render_ribbon_chrome(&mut fb, &mut self.painter, pal, &self.ribbon, &spec);
        self.ribbon_hits = rres.hits;
        self.last_focused_action = rres.focused_action;
        self.last_focusable_count = rres.focusable_count;

        // 4. Bottom Status Bar with inline Zoom & Device indicator
        let sby = h - status_h;
        fb.fill_rect(0, sby, w, status_h, pal.bar);
        fb.fill_rect(0, sby, w, 1, pal.border);

        let right_reserve = if device == DeviceClass::Phone { 150 } else { 320 };
        self.painter.draw_text(
            &mut fb,
            0,
            &self.status_msg,
            10.2 * fscale,
            12,
            sby + (status_h - (14.0 * fscale) as i32) / 2,
            (w - right_reserve).max(60),
            18,
            pal.ink,
        );

        // Zoom - / % / + pills on right edge of Status Bar
        let z_plus = Rect::new(w - 30, sby + 3, 22, status_h - 6);
        let z_minus = Rect::new(w - 98, sby + 3, 22, status_h - 6);
        fb.fill_round_rect(z_minus.x, z_minus.y, z_minus.w, z_minus.h, 5, pal.btn, Some(pal.border));
        self.painter.draw_text(&mut fb, 1, "-", 11.0, z_minus.x + 8, z_minus.y + 3, 12, 14, pal.ink);
        let ztxt = format!("{}%", self.zoom_pct);
        self.painter.draw_text(&mut fb, 2, &ztxt, 10.0 * fscale, w - 72, sby + 6, 40, 14, pal.ink);
        fb.fill_round_rect(z_plus.x, z_plus.y, z_plus.w, z_plus.h, 5, pal.btn, Some(pal.border));
        self.painter.draw_text(&mut fb, 1, "+", 11.0, z_plus.x + 7, z_plus.y + 3, 12, 14, pal.ink);
        self.hits.push(Hit { rect: z_minus, action: Action::Zoom(-15) });
        self.hits.push(Hit { rect: z_plus, action: Action::Zoom(15) });

        if device != DeviceClass::Phone {
            let stat_txt = format!(
                "{} {active_page}/{page_count}  ·  {words} {}  ·  {}",
                self.lang.t("Hal", "Pg"),
                self.lang.t("kata", "words"),
                device.name(self.lang == Lang::En)
            );
            self.painter.draw_text(
                &mut fb,
                2,
                &stat_txt,
                10.0 * fscale,
                w - 314,
                sby + (status_h - (13.0 * fscale) as i32) / 2,
                210,
                16,
                pal.accent,
            );
        }

        self.dirty = false;
    }
}
