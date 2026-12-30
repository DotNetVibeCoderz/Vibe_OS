//! Native Buitenzorg OS WordCraft GUI built directly over `wordcraft-engine` + `wordcraft-render` (Vello CPU).
//! Renders an obsidian/glasshouse studio chrome (Top Bar, Ribbon, Outline/Export Sidebar,
//! Status Bar) plus live WYSIWYG pages rasterized by Vello CPU into a straight RGBA8 framebuffer.

use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::Arc;

use serde_json::json;
use wordcraft_doc::Block;
use wordcraft_fonts::{FontDb, FontFace};
use wordcraft_render::{DARK_PAPER, RenderOptions, Rendered, render_page, render_text_line};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::i18n::Lang;
use crate::templates;

const TOP_H: i32 = 46;
const RIBBON_H: i32 = 42;
const CHROME_H: i32 = TOP_H + RIBBON_H;
const STATUS_H: i32 = 28;
const SIDEBAR_W: i32 = 236;

#[derive(Clone, Copy)]
struct Rect {
    x: i32,
    y: i32,
    w: i32,
    h: i32,
}

impl Rect {
    fn contains(self, px: i32, py: i32) -> bool {
        px >= self.x && px < self.x + self.w && py >= self.y && py < self.y + self.h
    }
}

#[derive(Clone)]
enum Action {
    SwitchDoc(usize),
    Cmd(&'static str),
    InsertTable,
    Export(&'static str),
    Zoom(i32),
    TogglePaperDark,
    ToggleTheme,
    ToggleLang,
    ScrollToY(i32),
}

struct Hit {
    rect: Rect,
    action: Action,
}

#[derive(Clone, Copy)]
struct Palette {
    bar: [u8; 3],
    ribbon: [u8; 3],
    sidebar: [u8; 3],
    card: [u8; 3],
    btn: [u8; 3],
    btn_hi: [u8; 3],
    border: [u8; 3],
    ink: [u8; 3],
    muted: [u8; 3],
    accent: [u8; 3],
    accent2: [u8; 3],
    desk: [u8; 3],
}

fn palette(dark: bool) -> Palette {
    if dark {
        Palette {
            bar: [11, 17, 27],
            ribbon: [14, 21, 34],
            sidebar: [11, 17, 27],
            card: [18, 27, 43],
            btn: [24, 36, 56],
            btn_hi: [14, 165, 233],
            border: [34, 49, 74],
            ink: [241, 247, 255],
            muted: [148, 168, 194],
            accent: [16, 185, 129],
            accent2: [56, 189, 248],
            desk: [10, 15, 24],
        }
    } else {
        Palette {
            bar: [255, 255, 255],
            ribbon: [246, 249, 253],
            sidebar: [250, 252, 255],
            card: [255, 255, 255],
            btn: [232, 239, 248],
            btn_hi: [2, 132, 199],
            border: [206, 218, 232],
            ink: [15, 23, 42],
            muted: [78, 96, 120],
            accent: [5, 150, 105],
            accent2: [2, 132, 199],
            desk: [224, 232, 242],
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
    pub zoom_pct: i32,
    pub scroll_y: i32,
    pub active_tab: usize,
    pub session: crate::session::Session,
    pub status_msg: String,
    pub dirty: bool,
    pub edit_rev: u64,
    pub opened_path: Option<String>,
    face_reg: Arc<FontFace>,
    face_bold: Arc<FontFace>,
    face_mono: Arc<FontFace>,
    text_cache: HashMap<(u8, u16, u16, String), Rendered>,
    page_cache: HashMap<(u64, usize, i32, bool), Rendered>,
    hits: Vec<Hit>,
}

impl WordCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark_ui: bool, open_file: Option<&str>) -> Self {
        let db = FontDb::global();
        let face_reg = db.face("Inter", "Regular");
        let face_bold = db.face("Inter", "SemiBold");
        let face_mono = db.face("JetBrains Mono", "Regular");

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
                    "Siap — ketik langsung atau gunakan Ribbon untuk memformat & ekspor .DOCX / .PDF",
                    "Ready — type directly or use the Ribbon to format & export .DOCX / .PDF",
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
            zoom_pct: 100,
            scroll_y: 0,
            active_tab: 0,
            session: crate::session::Session::new(doc),
            status_msg,
            dirty: true,
            edit_rev: 1,
            opened_path,
            face_reg,
            face_bold,
            face_mono,
            text_cache: HashMap::new(),
            page_cache: HashMap::new(),
            hits: Vec::new(),
        };
        // Position caret neatly near start so immediate typing appends visibly.
        let _ = app.session.run("caret.docStart", &json!({}));
        app
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        self.width = w.max(640);
        self.height = h.max(420);
        self.framebuffer.resize((self.width as usize) * (self.height as usize) * 4, 0);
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

    pub fn handle_click(&mut self, x: i32, y: i32) {
        for h in &self.hits {
            if h.rect.contains(x, y) {
                let act = h.action.clone();
                match act {
                    Action::SwitchDoc(i) => self.switch_template(i),
                    Action::Cmd(id) => self.run_cmd(id, json!({})),
                    Action::InsertTable => self.run_cmd("insert.table", json!({"rows": 3, "cols": 3})),
                    Action::Export(ext) => {
                        if let Err(e) = self.export_format(ext) {
                            self.status_msg = format!("{} .{ext}: {e}", self.lang.t("Gagal ekspor", "Export failed"));
                            self.dirty = true;
                        }
                    }
                    Action::Zoom(delta) => {
                        self.zoom_pct = (self.zoom_pct + delta).clamp(65, 160);
                        self.page_cache.clear();
                        self.dirty = true;
                    }
                    Action::TogglePaperDark => self.toggle_paper_dark(),
                    Action::ToggleTheme => self.toggle_theme(),
                    Action::ToggleLang => self.toggle_lang(),
                    Action::ScrollToY(target_y) => {
                        self.scroll_y = target_y.max(0);
                        self.dirty = true;
                    }
                }
                return;
            }
        }
    }

    pub fn handle_key(&mut self, k: u32) {
        match k {
            KEY_UP => self.scroll_by(-48),
            KEY_DOWN => self.scroll_by(48),
            KEY_PGUP => self.scroll_by(-280),
            KEY_PGDN => self.scroll_by(280),
            KEY_LEFT => self.run_cmd("caret.left", json!({})),
            KEY_RIGHT => self.run_cmd("caret.right", json!({})),
            KEY_HOME => self.run_cmd("caret.home", json!({})),
            KEY_END => self.run_cmd("caret.end", json!({})),
            8 | 127 => self.run_cmd("text.backspace", json!({})),
            10 | 13 => self.run_cmd("text.newline", json!({})),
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
                        let short: String = txt.trim().chars().take(26).collect();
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

    pub fn render_frame(&mut self) {
        self.hits.clear();
        let w = self.width as i32;
        let h = self.height as i32;
        let p = palette(self.dark_ui);

        // Clear workspace
        self.fill_rect(0, 0, w, h, p.desk);

        // 1. Compute live document layout & render visible pages with Vello CPU
        let layout = self.session.layout();
        let page_count = layout.pages.len().max(1);
        let canvas_x = SIDEBAR_W;
        let canvas_w = (w - SIDEBAR_W).max(320);
        let canvas_y = CHROME_H;
        let canvas_h = (h - CHROME_H - STATUS_H).max(200);

        let base_fit = ((canvas_w as f32 - 56.0) / layout.pages.first().map(|pg| pg.w).unwrap_or(595.0)).clamp(0.55, 1.35);
        let scale = (base_fit * (self.zoom_pct as f32 / 100.0)).clamp(0.45, 2.0);
        let gap = 24i32;

        let mut opts = RenderOptions::default();
        opts.dark = self.dark_paper;
        opts.dark_paper = DARK_PAPER;
        opts.baseline_snap = true;
        opts.hinting = true;

        let mut cur_y = canvas_y + 18 - self.scroll_y;
        let mut active_page = 1usize;

        for (pi, page) in layout.pages.iter().enumerate() {
            let pw = ((page.w * scale).round() as i32).max(1);
            let ph = ((page.h * scale).round() as i32).max(1);
            let px = canvas_x + ((canvas_w - pw) / 2).max(16);

            if cur_y + ph >= canvas_y && cur_y < canvas_y + canvas_h {
                if cur_y <= canvas_y + canvas_h / 2 {
                    active_page = pi + 1;
                }
                // Soft drop shadow behind page
                self.fill_rect_alpha(px + 5, cur_y + 6, pw, ph, [0, 0, 0], if self.dark_ui { 115 } else { 42 });
                let key = (self.edit_rev, pi, self.zoom_pct, self.dark_paper);
                if !self.page_cache.contains_key(&key) {
                    if self.page_cache.len() > 8 {
                        self.page_cache.clear();
                    }
                    let rendered = render_page(&self.session.doc, page, scale, &opts);
                    self.page_cache.insert(key, rendered);
                }
                if let Some(rend) = self.page_cache.get(&key) {
                    let pixels = rend.to_straight();
                    let rw = rend.width as i32;
                    let rh = rend.height as i32;
                    self.blit_clipped(
                        px,
                        cur_y,
                        rw,
                        rh,
                        &pixels,
                        Rect { x: canvas_x, y: canvas_y, w: canvas_w, h: canvas_h },
                    );
                }
                // Crisp page border
                self.stroke_rect_clipped(
                    px,
                    cur_y,
                    pw,
                    ph,
                    p.border,
                    Rect { x: canvas_x, y: canvas_y, w: canvas_w, h: canvas_h },
                );
            }
            cur_y += ph + gap;
        }

        // 2. Left Sidebar (Document Inspector, Outline & Quick Export)
        self.fill_rect(0, CHROME_H, SIDEBAR_W, h - CHROME_H - STATUS_H, p.sidebar);
        self.fill_rect(SIDEBAR_W - 1, CHROME_H, 1, h - CHROME_H - STATUS_H, p.border);

        let (words, paras, tables, headings) = self.doc_stats();
        let mut sy = CHROME_H + 14;
        self.draw_text(
            1,
            self.lang.t("INSPEKTOR DOKUMEN", "DOCUMENT INSPECTOR"),
            11.0,
            14,
            sy,
            SIDEBAR_W - 28,
            18,
            p.accent,
        );
        sy += 24;

        // Stats card
        self.fill_round_rect(12, sy, SIDEBAR_W - 24, 92, 8, p.card, Some(p.border));
        let title_str = if self.session.doc.core.title.is_empty() {
            self.lang.t("Tanpa Judul", "Untitled").to_string()
        } else {
            self.session.doc.core.title.chars().take(24).collect()
        };
        self.draw_text(1, &title_str, 12.0, 22, sy + 8, SIDEBAR_W - 44, 18, p.ink);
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
        let st3 = "storytold/wordcraft v0.22";
        self.draw_text(2, &st1, 10.5, 22, sy + 30, SIDEBAR_W - 44, 16, p.accent2);
        self.draw_text(2, &st2, 10.5, 22, sy + 49, SIDEBAR_W - 44, 16, p.muted);
        self.draw_text(2, st3, 10.0, 22, sy + 69, SIDEBAR_W - 44, 16, p.accent);
        sy += 106;

        // Outline headings
        self.draw_text(
            1,
            self.lang.t("KERANGKA JUDUL", "DOCUMENT OUTLINE"),
            11.0,
            14,
            sy,
            SIDEBAR_W - 28,
            18,
            p.muted,
        );
        sy += 22;
        for (hi, (htxt, _bidx)) in headings.iter().take(6).enumerate() {
            let hr = Rect { x: 12, y: sy, w: SIDEBAR_W - 24, h: 24 };
            self.fill_round_rect(hr.x, hr.y, hr.w, hr.h, 6, p.card, Some(p.border));
            self.draw_text(0, htxt, 11.0, hr.x + 8, hr.y + 3, hr.w - 16, 18, p.ink);
            self.hits.push(Hit {
                rect: hr,
                action: Action::ScrollToY((hi as i32) * 110),
            });
            sy += 28;
        }
        sy += 10;

        // Quick 6-Format Export Grid
        self.draw_text(
            1,
            self.lang.t("EKSPOR MULTI-FORMAT", "MULTI-FORMAT EXPORT"),
            11.0,
            14,
            sy,
            SIDEBAR_W - 28,
            18,
            p.accent,
        );
        sy += 22;
        let fmts: [(&str, &str); 6] = [
            (".DOCX", "docx"),
            (".PDF", "pdf"),
            (".MD", "md"),
            (".HTML", "html"),
            (".RTF", "rtf"),
            (".ODT", "odt"),
        ];
        for (fi, (lbl, ext)) in fmts.iter().enumerate() {
            let col = (fi % 2) as i32;
            let row = (fi / 2) as i32;
            let bw = (SIDEBAR_W - 32) / 2;
            let bx = 12 + col * (bw + 8);
            let by = sy + row * 32;
            let hi = fi < 2;
            self.button(
                Rect { x: bx, y: by, w: bw, h: 26 },
                lbl,
                if hi { p.accent } else { p.btn },
                if hi { [4, 24, 18] } else { p.ink },
                Action::Export(ext),
            );
        }

        // 3. Top Header Bar (0..TOP_H)
        self.fill_rect(0, 0, w, TOP_H, p.bar);
        self.fill_rect(0, TOP_H - 1, w, 1, p.border);
        self.fill_round_rect(12, 8, 30, 30, 8, p.btn_hi, None);
        self.draw_text(1, "WC", 12.0, 15, 14, 26, 18, [255, 255, 255]);
        self.draw_text(1, "WordCraft", 14.5, 50, 7, 108, 18, p.ink);
        self.draw_text(2, "v0.22 · Rust", 9.5, 50, 26, 110, 14, p.accent);

        // Document quick-switch tabs
        let tab_labels = [
            self.lang.t("Laporan", "Handbook"),
            self.lang.t("Surat", "Letter"),
            self.lang.t("Baru", "Blank"),
        ];
        let mut tx = 166;
        for (ti, lbl) in tab_labels.iter().enumerate() {
            let active = self.active_tab == ti;
            self.button(
                Rect { x: tx, y: 9, w: 84, h: 28 },
                lbl,
                if active { p.btn_hi } else { p.btn },
                if active { [255, 255, 255] } else { p.ink },
                Action::SwitchDoc(ti),
            );
            tx += 90;
        }

        // Right-aligned header actions
        let mut rx = w - 12;
        rx -= 68;
        self.button(
            Rect { x: rx, y: 9, w: 68, h: 28 },
            if self.dark_ui { self.lang.t("Terang", "Light") } else { self.lang.t("Gelap", "Dark") },
            p.btn,
            p.ink,
            Action::ToggleTheme,
        );
        rx -= 48;
        self.button(
            Rect { x: rx, y: 9, w: 42, h: 28 },
            self.lang.code(),
            p.btn,
            p.ink,
            Action::ToggleLang,
        );
        rx -= 104;
        self.button(
            Rect { x: rx, y: 9, w: 98, h: 28 },
            self.lang.t("Ekspor PDF", "Export PDF"),
            p.accent2,
            [4, 20, 34],
            Action::Export("pdf"),
        );
        rx -= 114;
        self.button(
            Rect { x: rx, y: 9, w: 108, h: 28 },
            self.lang.t("Simpan DOCX", "Save DOCX"),
            p.accent,
            [4, 24, 18],
            Action::Export("docx"),
        );

        // 4. Ribbon Formatting Bar (TOP_H..CHROME_H)
        self.fill_rect(0, TOP_H, w, RIBBON_H, p.ribbon);
        self.fill_rect(0, CHROME_H - 1, w, 1, p.border);
        let ry = TOP_H + 7;
        let mut bx = 12;
        let ribbon_items: [(&str, i32, Action); 15] = [
            ("Undo", 48, Action::Cmd("edit.undo")),
            ("Redo", 48, Action::Cmd("edit.redo")),
            ("B", 30, Action::Cmd("format.bold")),
            ("I", 30, Action::Cmd("format.italic")),
            ("U", 30, Action::Cmd("format.underline")),
            ("H1", 34, Action::Cmd("para.heading1")),
            ("H2", 34, Action::Cmd("para.heading2")),
            ("Norm", 48, Action::Cmd("para.normal")),
            ("Left", 44, Action::Cmd("para.alignLeft")),
            ("Ctr", 38, Action::Cmd("para.alignCenter")),
            ("List", 42, Action::Cmd("para.bullets")),
            ("1.2.", 40, Action::Cmd("para.numbering")),
            ("+Table", 62, Action::InsertTable),
            ("Line", 44, Action::Cmd("insert.horizontalLine")),
            ("Paper", 54, Action::TogglePaperDark),
        ];
        for (lbl, bw, act) in ribbon_items {
            if bx + bw > w - 138 {
                break;
            }
            let is_paper = matches!(act, Action::TogglePaperDark) && self.dark_paper;
            self.button(
                Rect { x: bx, y: ry, w: bw, h: 28 },
                lbl,
                if is_paper { p.btn_hi } else { p.btn },
                if is_paper { [255, 255, 255] } else { p.ink },
                act,
            );
            bx += bw + 6;
        }

        // Right-aligned Zoom controls on Ribbon
        let zx = w - 126;
        self.button(Rect { x: zx, y: ry, w: 28, h: 28 }, "-", p.btn, p.ink, Action::Zoom(-15));
        let ztxt = format!("{}%", self.zoom_pct);
        self.draw_text(2, &ztxt, 11.0, zx + 32, ry + 5, 48, 18, p.ink);
        self.button(Rect { x: zx + 84, y: ry, w: 28, h: 28 }, "+", p.btn, p.ink, Action::Zoom(15));

        // 5. Status Bar (H-STATUS_H..H)
        let sby = h - STATUS_H;
        self.fill_rect(0, sby, w, STATUS_H, p.bar);
        self.fill_rect(0, sby, w, 1, p.border);
        self.draw_text(0, &self.status_msg.clone(), 11.0, 14, sby + 5, w - 340, 18, p.ink);
        let right_stat = format!(
            "{} {active_page}/{page_count}  ·  {words} {}  ·  {}%",
            self.lang.t("Halaman", "Page"),
            self.lang.t("kata", "words"),
            self.zoom_pct
        );
        self.draw_text(2, &right_stat, 10.5, w - 310, sby + 6, 298, 16, p.accent2);

        self.dirty = false;
    }

    fn button(&mut self, rect: Rect, label: &str, bg: [u8; 3], fg: [u8; 3], action: Action) {
        self.fill_round_rect(rect.x, rect.y, rect.w, rect.h, 7, bg, None);
        let pad_x = 6;
        self.draw_text(1, label, 11.0, rect.x + pad_x, rect.y + 5, rect.w - pad_x * 2, rect.h - 10, fg);
        self.hits.push(Hit { rect, action });
    }

    fn draw_text(
        &mut self,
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
            if self.text_cache.len() > 260 {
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
        let fbw = self.width as i32;
        let fbh = self.height as i32;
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
                self.framebuffer[di] = ((color[0] as u32 * a + self.framebuffer[di] as u32 * inv) / 255) as u8;
                self.framebuffer[di + 1] = ((color[1] as u32 * a + self.framebuffer[di + 1] as u32 * inv) / 255) as u8;
                self.framebuffer[di + 2] = ((color[2] as u32 * a + self.framebuffer[di + 2] as u32 * inv) / 255) as u8;
                self.framebuffer[di + 3] = 255;
            }
        }
    }

    fn fill_rect(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3]) {
        let fbw = self.width as i32;
        let fbh = self.height as i32;
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(fbw);
        let y1 = (y + h).min(fbh);
        for yy in y0..y1 {
            for xx in x0..x1 {
                let i = ((yy * fbw + xx) * 4) as usize;
                self.framebuffer[i] = col[0];
                self.framebuffer[i + 1] = col[1];
                self.framebuffer[i + 2] = col[2];
                self.framebuffer[i + 3] = 255;
            }
        }
    }

    fn fill_rect_alpha(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3], alpha: u8) {
        let fbw = self.width as i32;
        let fbh = self.height as i32;
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(fbw);
        let y1 = (y + h).min(fbh);
        let a = alpha as u32;
        let inv = 255 - a;
        for yy in y0..y1 {
            for xx in x0..x1 {
                let i = ((yy * fbw + xx) * 4) as usize;
                self.framebuffer[i] = ((col[0] as u32 * a + self.framebuffer[i] as u32 * inv) / 255) as u8;
                self.framebuffer[i + 1] = ((col[1] as u32 * a + self.framebuffer[i + 1] as u32 * inv) / 255) as u8;
                self.framebuffer[i + 2] = ((col[2] as u32 * a + self.framebuffer[i + 2] as u32 * inv) / 255) as u8;
            }
        }
    }

    fn fill_round_rect(&mut self, x: i32, y: i32, w: i32, h: i32, r: i32, col: [u8; 3], border: Option<[u8; 3]>) {
        let fbw = self.width as i32;
        let fbh = self.height as i32;
        let rr = r.min(w / 2).min(h / 2).max(0);
        let r2 = rr * rr;
        let ir2 = (rr - 1).max(0) * (rr - 1).max(0);
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(fbw);
        let y1 = (y + h).min(fbh);
        for yy in y0..y1 {
            let ly = yy - y;
            let dy = if ly < rr { rr - 1 - ly } else if ly >= h - rr { ly - (h - rr) } else { 0 };
            for xx in x0..x1 {
                let lx = xx - x;
                let dx = if lx < rr { rr - 1 - lx } else if lx >= w - rr { lx - (w - rr) } else { 0 };
                let d2 = dx * dx + dy * dy;
                if d2 > r2 {
                    continue;
                }
                let is_edge = lx == 0 || lx == w - 1 || ly == 0 || ly == h - 1 || (dx > 0 && dy > 0 && d2 > ir2);
                let c = if is_edge { border.unwrap_or(col) } else { col };
                let i = ((yy * fbw + xx) * 4) as usize;
                self.framebuffer[i] = c[0];
                self.framebuffer[i + 1] = c[1];
                self.framebuffer[i + 2] = c[2];
                self.framebuffer[i + 3] = 255;
            }
        }
    }

    fn blit_clipped(&mut self, x: i32, y: i32, w: i32, h: i32, src: &[u8], clip: Rect) {
        let fbw = self.width as i32;
        let fbh = self.height as i32;
        let cx0 = clip.x.max(0);
        let cy0 = clip.y.max(0);
        let cx1 = (clip.x + clip.w).min(fbw);
        let cy1 = (clip.y + clip.h).min(fbh);
        let x0 = x.max(cx0);
        let y0 = y.max(cy0);
        let x1 = (x + w).min(cx1);
        let y1 = (y + h).min(cy1);
        for yy in y0..y1 {
            let sy = yy - y;
            for xx in x0..x1 {
                let sx = xx - x;
                let si = ((sy * w + sx) * 4) as usize;
                if si + 3 >= src.len() {
                    continue;
                }
                let di = ((yy * fbw + xx) * 4) as usize;
                self.framebuffer[di] = src[si];
                self.framebuffer[di + 1] = src[si + 1];
                self.framebuffer[di + 2] = src[si + 2];
                self.framebuffer[di + 3] = 255;
            }
        }
    }

    fn stroke_rect_clipped(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3], clip: Rect) {
        let fbw = self.width as i32;
        let fbh = self.height as i32;
        let cx0 = clip.x.max(0);
        let cy0 = clip.y.max(0);
        let cx1 = (clip.x + clip.w).min(fbw);
        let cy1 = (clip.y + clip.h).min(fbh);
        for xx in x.max(cx0)..(x + w).min(cx1) {
            for yy in [y, y + h - 1] {
                if yy >= cy0 && yy < cy1 {
                    let i = ((yy * fbw + xx) * 4) as usize;
                    self.framebuffer[i] = col[0];
                    self.framebuffer[i + 1] = col[1];
                    self.framebuffer[i + 2] = col[2];
                    self.framebuffer[i + 3] = 255;
                }
            }
        }
        for yy in y.max(cy0)..(y + h).min(cy1) {
            for xx in [x, x + w - 1] {
                if xx >= cx0 && xx < cx1 {
                    let i = ((yy * fbw + xx) * 4) as usize;
                    self.framebuffer[i] = col[0];
                    self.framebuffer[i + 1] = col[1];
                    self.framebuffer[i + 2] = col[2];
                    self.framebuffer[i + 3] = 255;
                }
            }
        }
    }
}
