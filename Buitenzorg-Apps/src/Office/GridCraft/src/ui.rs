//! Native Buitenzorg OS GUI for GridCraft v0.20.0 (storytold/gridcraft).
//! Renders Top Bar, Formula Bar, Quick Action Ribbon, interactive spreadsheet grid,
//! live Bar/Trend Analytics Chart, Cell Inspector, Sheet Tabs, and Status Bar directly
//! to an RGBA framebuffer with crisp OFL font rasterization via `fontdue`.

use std::collections::HashMap;
use std::path::PathBuf;

use fontdue::{Font, FontSettings};
use gridcraft_calc::Calc;
use gridcraft_core::{CellRef, Value, col_to_letters};
use gridcraft_model::{Cell, Formula, Workbook};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::engine_io::{format_cell_text, open_path, save_bytes};
use crate::i18n::Lang;
use crate::workbooks;

static INTER_REG: &[u8] = include_bytes!("../fonts/Inter-Regular.ttf");
static INTER_BOLD: &[u8] = include_bytes!("../fonts/Inter-SemiBold.ttf");
static JB_MONO: &[u8] = include_bytes!("../fonts/JetBrainsMono-Regular.ttf");

const TOP_H: i32 = 46;
const RIBBON_H: i32 = 40;
const FBAR_H: i32 = 34;
const CHROME_H: i32 = TOP_H + RIBBON_H + FBAR_H;
const SHEETBAR_H: i32 = 30;
const STATUS_H: i32 = 28;
const PANEL_W: i32 = 286;
const ROW_HDR_W: i32 = 42;
const COL_HDR_H: i32 = 26;
const ROW_H: i32 = 28;

#[derive(Clone, Copy)]
struct Rect {
    x: i32,
    y: i32,
    w: i32,
    h: i32,
}

impl Rect {
    fn contains(&self, px: i32, py: i32) -> bool {
        px >= self.x && py >= self.y && px < self.x + self.w && py < self.y + self.h
    }
}

#[derive(Clone)]
enum Action {
    SelectSheet(usize),
    SelectCell(u32, u32),
    FocusFormulaBar,
    QuickFormula(&'static str),
    ScaleColUp,
    ToggleChart,
    Export(&'static str),
    ToggleTheme,
    ToggleLang,
    ResetWorkbook,
}

struct Hit {
    rect: Rect,
    action: Action,
}

#[derive(Clone, Copy)]
struct Palette {
    bar: [u8; 3],
    ribbon: [u8; 3],
    panel: [u8; 3],
    card: [u8; 3],
    grid_bg: [u8; 3],
    grid_alt: [u8; 3],
    hdr_bg: [u8; 3],
    table_hdr: [u8; 3],
    tot_bg: [u8; 3],
    btn: [u8; 3],
    btn_hi: [u8; 3],
    border: [u8; 3],
    ink: [u8; 3],
    muted: [u8; 3],
    accent: [u8; 3],
    accent2: [u8; 3],
    sel_bg: [u8; 3],
}

fn palette(dark: bool) -> Palette {
    if dark {
        Palette {
            bar: [10, 17, 26],
            ribbon: [13, 22, 34],
            panel: [11, 18, 28],
            card: [17, 27, 42],
            grid_bg: [12, 19, 30],
            grid_alt: [15, 24, 37],
            hdr_bg: [18, 30, 46],
            table_hdr: [12, 108, 78],
            tot_bg: [16, 40, 44],
            btn: [23, 36, 54],
            btn_hi: [16, 185, 129],
            border: [34, 50, 72],
            ink: [241, 247, 255],
            muted: [148, 168, 194],
            accent: [16, 185, 129],
            accent2: [56, 189, 248],
            sel_bg: [18, 56, 52],
        }
    } else {
        Palette {
            bar: [255, 255, 255],
            ribbon: [245, 249, 252],
            panel: [249, 252, 255],
            card: [255, 255, 255],
            grid_bg: [255, 255, 255],
            grid_alt: [247, 250, 253],
            hdr_bg: [232, 240, 248],
            table_hdr: [5, 130, 92],
            tot_bg: [232, 248, 242],
            btn: [232, 240, 248],
            btn_hi: [5, 150, 105],
            border: [204, 218, 232],
            ink: [15, 23, 42],
            muted: [78, 96, 120],
            accent: [5, 150, 105],
            accent2: [2, 132, 199],
            sel_bg: [212, 245, 232],
        }
    }
}

pub struct GridCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark_ui: bool,
    pub show_chart: bool,
    pub wb: Workbook,
    pub calc: Calc,
    pub active_sheet: usize,
    pub sel: CellRef,
    pub editing: bool,
    pub edit_buf: String,
    pub status_msg: String,
    pub dirty: bool,
    pub edit_rev: u64,
    f_reg: Font,
    f_bold: Font,
    f_mono: Font,
    glyph_cache: HashMap<(u8, u16, char), (fontdue::Metrics, Vec<u8>)>,
    hits: Vec<Hit>,
}

impl GridCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark_ui: bool, open_file: Option<&str>) -> Self {
        let f_reg = Font::from_bytes(INTER_REG, FontSettings::default()).unwrap();
        let f_bold = Font::from_bytes(INTER_BOLD, FontSettings::default()).unwrap();
        let f_mono = Font::from_bytes(JB_MONO, FontSettings::default()).unwrap();

        let (mut wb, status_msg) = if let Some(p) = open_file {
            match open_path(std::path::Path::new(p)) {
                Ok(w) => (w, format!("{}: {p}", lang.t("Dibuka", "Opened"))),
                Err(e) => (
                    workbooks::financial_workbook(lang),
                    format!("{}: {e}", lang.t("Gagal buka, muat sampel", "Open failed, loaded sample")),
                ),
            }
        } else {
            (
                workbooks::financial_workbook(lang),
                lang.t(
                    "Siap — klik sel & ketik angka atau rumus =SUM(...), =IF(...), =PMT(...) lalu Enter",
                    "Ready — click any cell & type numbers or =SUM(...), =IF(...), =PMT(...) then press Enter",
                )
                .to_string(),
            )
        };

        let mut calc = Calc::new();
        calc.recalc_all(&mut wb);

        let mut app = Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark_ui,
            show_chart: true,
            wb,
            calc,
            active_sheet: 0,
            sel: CellRef::new(7, 5), // F8 Total Net Profit formula!
            editing: false,
            edit_buf: String::new(),
            status_msg,
            dirty: true,
            edit_rev: 1,
            f_reg,
            f_bold,
            f_mono,
            glyph_cache: HashMap::new(),
            hits: Vec::new(),
        };
        app.sync_edit_buf();
        app
    }

    pub fn sync_edit_buf(&mut self) {
        self.edit_buf = self.raw_cell_input(self.sel);
    }

    pub fn raw_cell_input(&self, c: CellRef) -> String {
        if let Some(sh) = self.wb.sheet(self.active_sheet)
            && let Some(cell) = sh.cell(c)
        {
            if let Some(f) = &cell.formula {
                return format!("={}", f.text);
            }
            return match &cell.value {
                Value::Empty => String::new(),
                Value::Number(n) => {
                    if (n.fract()).abs() < 1e-9 {
                        format!("{}", *n as i64)
                    } else {
                        format!("{n}")
                    }
                }
                Value::Text(s) => s.to_string(),
                Value::Bool(b) => if *b { "TRUE" } else { "FALSE" }.into(),
                Value::Error(e) => e.as_str().into(),
                Value::Array(_) => "{ARRAY}".into(),
            };
        }
        String::new()
    }

    pub fn set_cell_input(&mut self, c: CellRef, raw: &str) {
        let trimmed = raw.trim();
        let existing_style = self
            .wb
            .sheet(self.active_sheet)
            .map(|s| s.style_id(c))
            .unwrap_or_default();

        if let Some(sh) = self.wb.sheet_mut(self.active_sheet) {
            if trimmed.is_empty() {
                sh.remove_cell(c);
            } else if trimmed.starts_with('=') {
                let mut cell = Cell::formula(Formula::new(trimmed));
                cell.style = existing_style;
                sh.set_cell(c, cell);
            } else if let Ok(num) = trimmed.replace(',', "").parse::<f64>() {
                let mut cell = Cell::value(Value::number(num));
                cell.style = existing_style;
                sh.set_cell(c, cell);
            } else if trimmed.eq_ignore_ascii_case("true") {
                let mut cell = Cell::value(Value::Bool(true));
                cell.style = existing_style;
                sh.set_cell(c, cell);
            } else if trimmed.eq_ignore_ascii_case("false") {
                let mut cell = Cell::value(Value::Bool(false));
                cell.style = existing_style;
                sh.set_cell(c, cell);
            } else {
                let mut cell = Cell::value(Value::from(trimmed));
                cell.style = existing_style;
                sh.set_cell(c, cell);
            }
        }
        self.calc.recalc_all(&mut self.wb);
        self.edit_rev += 1;
        self.editing = false;
        self.sync_edit_buf();
        let addr = format!("{}{}", col_to_letters(c.col), c.row + 1);
        let disp = self
            .wb
            .sheet(self.active_sheet)
            .map(|s| format_cell_text(&self.wb, s, c))
            .unwrap_or_default();
        self.status_msg = format!(
            "{} {addr} = {disp} ({} {})",
            self.lang.t("Dihitung ulang:", "Recalculated:"),
            self.calc.last_recalc_cells,
            self.lang.t("sel", "cells")
        );
        self.dirty = true;
    }

    pub fn switch_sheet(&mut self, idx: usize) {
        if idx < self.wb.sheets.len() {
            self.active_sheet = idx;
            self.wb.set_active_sheet(idx);
            self.sel = match idx {
                0 => CellRef::new(7, 5),
                1 => CellRef::new(7, 4),
                _ => CellRef::new(1, 2),
            };
            self.editing = false;
            self.sync_edit_buf();
            self.dirty = true;
        }
    }

    pub fn toggle_theme(&mut self) {
        self.dark_ui = !self.dark_ui;
        self.dirty = true;
    }

    pub fn toggle_lang(&mut self) {
        self.lang = self.lang.toggle();
        let active = self.active_sheet;
        self.wb = workbooks::financial_workbook(self.lang);
        self.calc = Calc::new();
        self.calc.recalc_all(&mut self.wb);
        self.active_sheet = active.min(self.wb.sheets.len().saturating_sub(1));
        self.sync_edit_buf();
        self.status_msg = self
            .lang
            .t("Bahasa dialihkan ke Bahasa Indonesia", "Language switched to English")
            .to_string();
        self.dirty = true;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        self.width = w.max(640);
        self.height = h.max(420);
        self.framebuffer.resize((self.width as usize) * (self.height as usize) * 4, 0);
        self.dirty = true;
    }

    pub fn export_format(&mut self, ext: &str) -> Result<(PathBuf, usize), String> {
        let vname = format!("GCDOC.{ext}");
        let bytes = save_bytes(&vname, &self.wb, self.active_sheet)?;
        let ext_up = ext.to_ascii_uppercase();
        let ext3: String = ext_up.chars().take(3).collect();
        let candidates: Vec<PathBuf> = if std::path::Path::new("/disk").exists() {
            let _ = std::fs::create_dir_all("/disk/DOCS");
            vec![
                PathBuf::from(format!("/disk/DOCS/GCDOC.{ext_up}")),
                PathBuf::from(format!("/disk/DOCS/GCDOC.{ext3}")),
                PathBuf::from(format!("/disk/GCDOC.{ext3}")),
                PathBuf::from(format!("/ram/GCDOC.{ext3}")),
            ]
        } else {
            let d = std::env::temp_dir().join("buitenzorg-gridcraft");
            let _ = std::fs::create_dir_all(&d);
            vec![d.join(&vname)]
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

    pub fn handle_click(&mut self, x: i32, y: i32) {
        for h in &self.hits {
            if h.rect.contains(x, y) {
                let act = h.action.clone();
                match act {
                    Action::SelectSheet(i) => self.switch_sheet(i),
                    Action::SelectCell(r, c) => {
                        if self.editing {
                            let b = self.edit_buf.clone();
                            self.set_cell_input(self.sel, &b);
                        }
                        self.sel = CellRef::new(r, c);
                        self.editing = false;
                        self.sync_edit_buf();
                        self.dirty = true;
                    }
                    Action::FocusFormulaBar => {
                        self.editing = true;
                        self.dirty = true;
                    }
                    Action::QuickFormula(kind) => {
                        let col = col_to_letters(self.sel.col);
                        let expr = match kind {
                            "SUM" => format!("=SUM({col}2:{col}7)"),
                            "AVG" => format!("=AVERAGE({col}2:{col}7)"),
                            "MAX" => format!("=MAX({col}2:{col}7)"),
                            "PMT" => "=ABS(PMT(0.08/12,36,-120000))".into(),
                            _ => "=SUM(B2:B7)".into(),
                        };
                        self.set_cell_input(self.sel, &expr);
                    }
                    Action::ScaleColUp => {
                        // Bump B2..B7 by +10% to prove live dependency-graph cascade!
                        if let Some(sh) = self.wb.sheet_mut(self.active_sheet) {
                            for r in 1..=6u32 {
                                let cr = CellRef::new(r, 1);
                                if let Value::Number(v) = sh.value(cr) {
                                    let st = sh.style_id(cr);
                                    let mut cell = Cell::value(Value::number((v * 1.10).round()));
                                    cell.style = st;
                                    sh.set_cell(cr, cell);
                                }
                            }
                        }
                        self.calc.recalc_all(&mut self.wb);
                        self.edit_rev += 1;
                        self.sync_edit_buf();
                        self.status_msg = self
                            .lang
                            .t("Skenario +10% diterapkan — seluruh rumus otomatis dihitung ulang!", "Applied +10% scenario — all dependent formulas recalculated!")
                            .to_string();
                        self.dirty = true;
                    }
                    Action::ToggleChart => {
                        self.show_chart = !self.show_chart;
                        self.dirty = true;
                    }
                    Action::Export(ext) => {
                        if let Err(e) = self.export_format(ext) {
                            self.status_msg = format!("{} .{ext}: {e}", self.lang.t("Gagal ekspor", "Export failed"));
                            self.dirty = true;
                        }
                    }
                    Action::ToggleTheme => self.toggle_theme(),
                    Action::ToggleLang => self.toggle_lang(),
                    Action::ResetWorkbook => {
                        self.wb = workbooks::financial_workbook(self.lang);
                        self.calc = Calc::new();
                        self.calc.recalc_all(&mut self.wb);
                        self.sync_edit_buf();
                        self.status_msg = self.lang.t("Buku kerja direset ke bawaan", "Workbook reset to defaults").to_string();
                        self.dirty = true;
                    }
                }
                return;
            }
        }
    }

    pub fn handle_key(&mut self, k: u32) {
        if self.editing {
            match k {
                10 | 13 => {
                    let b = self.edit_buf.clone();
                    self.set_cell_input(self.sel, &b);
                }
                27 => {
                    self.editing = false;
                    self.sync_edit_buf();
                    self.dirty = true;
                }
                8 | 127 => {
                    self.edit_buf.pop();
                    self.dirty = true;
                }
                c if (32..=126).contains(&c) => {
                    if let Some(ch) = char::from_u32(c) {
                        self.edit_buf.push(ch);
                        self.dirty = true;
                    }
                }
                _ => {}
            }
            return;
        }
        match k {
            KEY_UP => {
                self.sel = CellRef::new(self.sel.row.saturating_sub(1), self.sel.col);
                self.sync_edit_buf();
                self.dirty = true;
            }
            KEY_DOWN => {
                self.sel = CellRef::new((self.sel.row + 1).min(15), self.sel.col);
                self.sync_edit_buf();
                self.dirty = true;
            }
            KEY_LEFT => {
                self.sel = CellRef::new(self.sel.row, self.sel.col.saturating_sub(1));
                self.sync_edit_buf();
                self.dirty = true;
            }
            KEY_RIGHT => {
                self.sel = CellRef::new(self.sel.row, (self.sel.col + 1).min(7));
                self.sync_edit_buf();
                self.dirty = true;
            }
            KEY_HOME => {
                self.sel = CellRef::new(self.sel.row, 0);
                self.sync_edit_buf();
                self.dirty = true;
            }
            KEY_END => {
                self.sel = CellRef::new(self.sel.row, 7);
                self.sync_edit_buf();
                self.dirty = true;
            }
            KEY_PGUP => self.switch_sheet(self.active_sheet.saturating_sub(1)),
            KEY_PGDN => self.switch_sheet((self.active_sheet + 1).min(self.wb.sheets.len().saturating_sub(1))),
            10 | 13 => {
                self.editing = true;
                self.dirty = true;
            }
            8 | 127 => {
                self.set_cell_input(self.sel, "");
            }
            c if (32..=126).contains(&c) => {
                if let Some(ch) = char::from_u32(c) {
                    self.editing = true;
                    self.edit_buf = ch.to_string();
                    self.dirty = true;
                }
            }
            _ => {}
        }
    }

    pub fn render_frame(&mut self) {
        self.hits.clear();
        let w = self.width as i32;
        let h = self.height as i32;
        let p = palette(self.dark_ui);

        // Background
        self.fill_rect(0, 0, w, h, p.grid_bg);

        // 1. Top Header Bar (0..TOP_H)
        self.fill_rect(0, 0, w, TOP_H, p.bar);
        self.fill_rect(0, TOP_H - 1, w, 1, p.border);
        self.fill_round_rect(12, 8, 30, 30, 8, p.btn_hi, None);
        self.draw_text(1, "GC", 12.5, 16, 15, 24, [255, 255, 255]);
        self.draw_text(1, "GridCraft", 14.5, 50, 7, 110, p.ink);
        self.draw_text(2, "v0.20 · Rust", 9.5, 50, 26, 110, p.accent);

        // Top Workbook Sheet Quick Tabs
        let mut tx = 166;
        let sheet_names: Vec<String> = self.wb.sheets.iter().map(|s| s.name.clone()).collect();
        for (si, sname) in sheet_names.iter().enumerate() {
            let active = si == self.active_sheet;
            let bw = (sname.len() as i32 * 7 + 22).clamp(84, 134);
            self.button(
                Rect { x: tx, y: 9, w: bw, h: 28 },
                sname,
                if active { p.btn_hi } else { p.btn },
                if active { [4, 24, 18] } else { p.ink },
                Action::SelectSheet(si),
            );
            tx += bw + 6;
        }

        // Right-aligned header actions
        let mut rx = w - 12;
        rx -= 66;
        self.button(
            Rect { x: rx, y: 9, w: 66, h: 28 },
            if self.dark_ui { self.lang.t("Terang", "Light") } else { self.lang.t("Gelap", "Dark") },
            p.btn,
            p.ink,
            Action::ToggleTheme,
        );
        rx -= 46;
        self.button(
            Rect { x: rx, y: 9, w: 40, h: 28 },
            self.lang.code(),
            p.btn,
            p.ink,
            Action::ToggleLang,
        );
        rx -= 102;
        self.button(
            Rect { x: rx, y: 9, w: 96, h: 28 },
            self.lang.t("Ekspor PDF", "Export PDF"),
            p.accent2,
            [4, 20, 34],
            Action::Export("pdf"),
        );
        rx -= 114;
        self.button(
            Rect { x: rx, y: 9, w: 108, h: 28 },
            self.lang.t("Simpan XLSX", "Save XLSX"),
            p.accent,
            [4, 24, 18],
            Action::Export("xlsx"),
        );

        // 2. Quick Formula & Analytics Ribbon (TOP_H..TOP_H+RIBBON_H)
        self.fill_rect(0, TOP_H, w, RIBBON_H, p.ribbon);
        self.fill_rect(0, TOP_H + RIBBON_H - 1, w, 1, p.border);
        let ry = TOP_H + 6;
        let mut bx = 12;
        let tools: [(&str, i32, Action, bool); 9] = [
            ("=SUM", 58, Action::QuickFormula("SUM"), false),
            ("=AVG", 58, Action::QuickFormula("AVG"), false),
            ("=MAX", 58, Action::QuickFormula("MAX"), false),
            ("=PMT", 58, Action::QuickFormula("PMT"), false),
            ("+10% What-If", 104, Action::ScaleColUp, true),
            ("CSV", 46, Action::Export("csv"), false),
            ("TSV", 46, Action::Export("tsv"), false),
            (self.lang.t("Reset", "Reset"), 56, Action::ResetWorkbook, false),
            (self.lang.t("Grafik", "Chart"), 64, Action::ToggleChart, self.show_chart),
        ];
        for (lbl, bw, act, hi) in tools {
            if bx + bw > w - 16 {
                break;
            }
            self.button(
                Rect { x: bx, y: ry, w: bw, h: 27 },
                lbl,
                if hi { p.btn_hi } else { p.btn },
                if hi { [4, 24, 18] } else { p.ink },
                act,
            );
            bx += bw + 6;
        }

        // 3. Formula Bar (TOP_H+RIBBON_H..CHROME_H)
        let fby = TOP_H + RIBBON_H;
        self.fill_rect(0, fby, w, FBAR_H, p.bar);
        self.fill_rect(0, CHROME_H - 1, w, 1, p.border);
        let addr_str = format!("{}{}", col_to_letters(self.sel.col), self.sel.row + 1);
        self.fill_round_rect(12, fby + 4, 62, 25, 6, p.card, Some(p.accent));
        self.draw_text(2, &addr_str, 12.0, 26, fby + 9, 44, p.accent);
        self.draw_text(1, "fx", 12.5, 84, fby + 9, 24, p.muted);
        let fx_rect = Rect { x: 108, y: fby + 4, w: w - 122, h: 25 };
        self.fill_round_rect(
            fx_rect.x,
            fx_rect.y,
            fx_rect.w,
            fx_rect.h,
            6,
            p.card,
            Some(if self.editing { p.accent } else { p.border }),
        );
        let ftext = if self.editing {
            format!("{}|", self.edit_buf)
        } else {
            self.edit_buf.clone()
        };
        self.draw_text(2, &ftext, 11.5, fx_rect.x + 10, fx_rect.y + 6, fx_rect.w - 20, p.ink);
        self.hits.push(Hit { rect: fx_rect, action: Action::FocusFormulaBar });

        // 4. Main Spreadsheet Grid Area
        let right_w = if self.show_chart { PANEL_W } else { 0 };
        let grid_w = (w - right_w).max(400);
        let grid_h = h - CHROME_H - SHEETBAR_H - STATUS_H;
        let gy0 = CHROME_H;

        let col_widths: [i32; 8] = if self.active_sheet == 2 {
            [86, 224, 102, 232, 64, 64, 64, 64]
        } else {
            [110, 88, 82, 92, 82, 92, 66, 80]
        };
        let vis_cols = if self.active_sheet == 2 { 4usize } else { 8usize };

        // Top-left corner cell
        self.fill_rect(0, gy0, ROW_HDR_W, COL_HDR_H, p.hdr_bg);
        self.stroke_rect(0, gy0, ROW_HDR_W, COL_HDR_H, p.border);

        // Column headers A..H
        let mut cx = ROW_HDR_W;
        for c in 0..vis_cols {
            let cw = col_widths[c];
            if cx >= grid_w {
                break;
            }
            let draw_w = cw.min(grid_w - cx);
            let is_sel_col = self.sel.col as usize == c;
            self.fill_rect(cx, gy0, draw_w, COL_HDR_H, if is_sel_col { p.sel_bg } else { p.hdr_bg });
            self.stroke_rect(cx, gy0, draw_w, COL_HDR_H, p.border);
            let lbl = col_to_letters(c as u32);
            self.draw_text(
                1,
                &lbl,
                11.5,
                cx + draw_w / 2 - 4,
                gy0 + 6,
                draw_w - 8,
                if is_sel_col { p.accent } else { p.muted },
            );
            cx += cw;
        }

        // Rows 0..vis_rows
        let vis_rows = ((grid_h - COL_HDR_H) / ROW_H).clamp(1, 18) as u32;
        for r in 0..vis_rows {
            let ry = gy0 + COL_HDR_H + (r as i32) * ROW_H;
            let is_sel_row = self.sel.row == r;
            self.fill_rect(0, ry, ROW_HDR_W, ROW_H, if is_sel_row { p.sel_bg } else { p.hdr_bg });
            self.stroke_rect(0, ry, ROW_HDR_W, ROW_H, p.border);
            let rlbl = format!("{}", r + 1);
            self.draw_text(
                2,
                &rlbl,
                10.5,
                12,
                ry + 7,
                ROW_HDR_W - 14,
                if is_sel_row { p.accent } else { p.muted },
            );

            let is_hdr = r == 0;
            let is_tot = (self.active_sheet == 0 && (7..=10).contains(&r))
                || (self.active_sheet == 1 && r == 7);

            let mut cx = ROW_HDR_W;
            for c in 0..vis_cols {
                let cw = col_widths[c];
                if cx >= grid_w {
                    break;
                }
                let draw_w = cw.min(grid_w - cx);
                let cr = CellRef::new(r, c as u32);
                let is_sel = self.sel == cr;
                let bg = if is_sel {
                    p.sel_bg
                } else if is_hdr {
                    p.table_hdr
                } else if is_tot {
                    p.tot_bg
                } else if r % 2 == 1 {
                    p.grid_bg
                } else {
                    p.grid_alt
                };
                self.fill_rect(cx, ry, draw_w, ROW_H, bg);
                self.stroke_rect(cx, ry, draw_w, ROW_H, p.border);

                let cell_text = self
                    .wb
                    .sheet(self.active_sheet)
                    .map(|sh| format_cell_text(&self.wb, sh, cr))
                    .unwrap_or_default();
                let is_num = self
                    .wb
                    .sheet(self.active_sheet)
                    .is_some_and(|sh| matches!(sh.value(cr), Value::Number(_)));
                let has_formula = self
                    .wb
                    .sheet(self.active_sheet)
                    .and_then(|sh| sh.cell(cr))
                    .is_some_and(|cell| cell.formula.is_some());

                if !cell_text.is_empty() {
                    let fg = if is_hdr {
                        [255, 255, 255]
                    } else if cell_text.starts_with('#') {
                        [248, 113, 113]
                    } else if is_tot && is_num {
                        p.accent
                    } else if has_formula && c == 7 {
                        p.accent2
                    } else {
                        p.ink
                    };
                    let face = if is_hdr || is_tot {
                        1
                    } else if is_num {
                        2
                    } else {
                        0
                    };
                    let max_chars = ((draw_w - 10) / 7).max(2) as usize;
                    let clipped: String = cell_text.chars().take(max_chars).collect();
                    let tx_pos = if is_num && !is_hdr {
                        let tw = (clipped.len() as i32) * 6;
                        (cx + draw_w - tw - 8).max(cx + 5)
                    } else {
                        cx + 6
                    };
                    self.draw_text(face, &clipped, 10.8, tx_pos, ry + 7, draw_w - 10, fg);
                }

                if is_sel {
                    self.stroke_rect_thick(cx, ry, draw_w, ROW_H, p.accent);
                    // Active cell fill handle dot
                    self.fill_rect(cx + draw_w - 6, ry + ROW_H - 6, 6, 6, p.accent);
                }

                self.hits.push(Hit {
                    rect: Rect { x: cx, y: ry, w: draw_w, h: ROW_H },
                    action: Action::SelectCell(r, c as u32),
                });
                cx += cw;
            }
        }

        // 5. Right Panel: Live Analytics Chart + Cell Inspector
        if self.show_chart {
            let px = w - PANEL_W;
            self.fill_rect(px, gy0, PANEL_W, grid_h + SHEETBAR_H, p.panel);
            self.fill_rect(px, gy0, 1, grid_h + SHEETBAR_H, p.border);

            let mut cy = gy0 + 12;
            self.draw_text(
                1,
                self.lang.t("GRAFIK ANALITIK LIVE", "LIVE ANALYTICS CHART"),
                11.0,
                px + 14,
                cy,
                PANEL_W - 28,
                p.accent,
            );
            cy += 22;

            // Chart Card
            let ch_h = 196;
            self.fill_round_rect(px + 12, cy, PANEL_W - 24, ch_h, 8, p.card, Some(p.border));
            self.draw_live_chart(px + 20, cy + 12, PANEL_W - 40, ch_h - 24, p);
            cy += ch_h + 14;

            // Formula & Cell Inspector Card
            self.draw_text(
                1,
                self.lang.t("INSPEKTOR RUMUS", "FORMULA INSPECTOR"),
                11.0,
                px + 14,
                cy,
                PANEL_W - 28,
                p.accent2,
            );
            cy += 20;
            self.fill_round_rect(px + 12, cy, PANEL_W - 24, 114, 8, p.card, Some(p.border));
            let val_txt = self
                .wb
                .sheet(self.active_sheet)
                .map(|s| format_cell_text(&self.wb, s, self.sel))
                .unwrap_or_default();
            let raw_txt = self.raw_cell_input(self.sel);
            let is_f = raw_txt.starts_with('=');
            self.draw_text(
                1,
                &format!("{}: {addr_str}  ({})", self.lang.t("Sel Aktif", "Active Cell"), if is_f { "Formula" } else { "Value" }),
                11.5,
                px + 22,
                cy + 10,
                PANEL_W - 44,
                p.ink,
            );
            self.draw_text(
                2,
                &format!("{}: {}", self.lang.t("Nilai", "Value"), val_txt.chars().take(20).collect::<String>()),
                11.0,
                px + 22,
                cy + 32,
                PANEL_W - 44,
                p.accent,
            );
            self.draw_text(
                2,
                &format!("fx: {}", raw_txt.chars().take(25).collect::<String>()),
                10.5,
                px + 22,
                cy + 53,
                PANEL_W - 44,
                p.accent2,
            );
            self.draw_text(
                2,
                &format!("{}: {}  ·  {}", self.lang.t("Recalc", "Recalc"), self.calc.last_recalc_cells, "400+ fns"),
                10.0,
                px + 22,
                cy + 74,
                PANEL_W - 44,
                p.muted,
            );
            self.draw_text(2, "storytold/gridcraft v0.20", 10.0, px + 22, cy + 93, PANEL_W - 44, p.accent);
            cy += 126;

            // Quick Multi-Format Export Buttons
            let fmts: [(&str, &str); 4] = [(".XLSX", "xlsx"), (".PDF", "pdf"), (".CSV", "csv"), (".TSV", "tsv")];
            let bw = (PANEL_W - 32) / 2;
            for (fi, (lbl, ext)) in fmts.iter().enumerate() {
                let col = (fi % 2) as i32;
                let row = (fi / 2) as i32;
                let bx = px + 12 + col * (bw + 8);
                let by = cy + row * 32;
                let hi = fi < 2;
                self.button(
                    Rect { x: bx, y: by, w: bw, h: 26 },
                    lbl,
                    if hi { p.accent } else { p.btn },
                    if hi { [4, 24, 18] } else { p.ink },
                    Action::Export(ext),
                );
            }
        }

        // 6. Bottom Sheet Tabs Bar
        let sby_tabs = h - STATUS_H - SHEETBAR_H;
        self.fill_rect(0, sby_tabs, grid_w, SHEETBAR_H, p.ribbon);
        self.fill_rect(0, sby_tabs, grid_w, 1, p.border);
        let mut sx = 12;
        for (si, sname) in sheet_names.iter().enumerate() {
            let active = si == self.active_sheet;
            let bw = (sname.len() as i32 * 7 + 22).clamp(80, 130);
            self.button(
                Rect { x: sx, y: sby_tabs + 3, w: bw, h: 23 },
                sname,
                if active { p.btn_hi } else { p.btn },
                if active { [4, 24, 18] } else { p.ink },
                Action::SelectSheet(si),
            );
            sx += bw + 6;
        }

        // 7. Bottom Status Bar
        let sby = h - STATUS_H;
        self.fill_rect(0, sby, w, STATUS_H, p.bar);
        self.fill_rect(0, sby, w, 1, p.border);
        self.draw_text(0, &self.status_msg.clone(), 10.8, 12, sby + 7, w - 340, p.ink);
        let right_stat = format!(
            "{} {}  ·  {} {}",
            self.lang.t("Lembar", "Sheet"),
            self.active_sheet + 1,
            self.wb.sheets.len(),
            self.lang.t("tabs · Pure Rust", "tabs · Pure Rust")
        );
        self.draw_text(2, &right_stat, 10.5, w - 260, sby + 7, 250, p.accent2);

        self.dirty = false;
    }

    fn draw_live_chart(&mut self, x: i32, y: i32, w: i32, h: i32, p: Palette) {
        let mut labels = Vec::new();
        let mut series_a = Vec::new();
        let mut series_b = Vec::new();
        if let Some(sh) = self.wb.sheet(self.active_sheet) {
            let col_a = 1u32;
            let col_b = if self.active_sheet == 0 { 5u32 } else { 2u32 };
            for r in 1..=6u32 {
                let lbl: String = format_cell_text(&self.wb, sh, CellRef::new(r, 0))
                    .chars()
                    .take(3)
                    .collect();
                let va = match sh.value(CellRef::new(r, col_a)) {
                    Value::Number(v) => v.max(0.0),
                    _ => 0.0,
                };
                let vb = match sh.value(CellRef::new(r, col_b)) {
                    Value::Number(v) => v.max(0.0),
                    _ => 0.0,
                };
                if !lbl.is_empty() || va > 0.0 {
                    labels.push(lbl);
                    series_a.push(va);
                    series_b.push(vb);
                }
            }
        }

        let title = if self.active_sheet == 0 {
            self.lang.t("Pendapatan vs Laba Bersih", "Revenue vs Net Profit")
        } else if self.active_sheet == 1 {
            self.lang.t("Anggaran vs Realisasi", "Budget vs Actual")
        } else {
            self.lang.t("Output Uji Rumus Live", "Live Formula Output")
        };
        self.draw_text(1, title, 11.0, x, y, w, p.ink);

        let plot_y = y + 22;
        let plot_h = h - 62;
        let max_v = series_a
            .iter()
            .chain(series_b.iter())
            .copied()
            .fold(1.0f64, f64::max);

        // Subtle horizontal gridlines
        for g in 0..=3 {
            let gy = plot_y + (plot_h * g) / 3;
            self.fill_rect(x, gy, w, 1, p.border);
        }

        let n = series_a.len().max(1) as i32;
        let slot_w = w / n;
        for i in 0..series_a.len() {
            let sx = x + (i as i32) * slot_w + 4;
            let bw = ((slot_w - 12) / 2).max(6);
            let ha = ((series_a[i] / max_v) * (plot_h as f64)).round() as i32;
            let hb = ((series_b[i] / max_v) * (plot_h as f64)).round() as i32;
            self.fill_rect(sx, plot_y + plot_h - ha, bw, ha.max(2), p.accent2);
            self.fill_rect(sx + bw + 2, plot_y + plot_h - hb, bw, hb.max(2), p.accent);
            self.draw_text(2, &labels[i], 9.2, sx, plot_y + plot_h + 6, slot_w, p.muted);
        }

        // Legend
        self.fill_rect(x, y + h - 8, 8, 8, p.accent2);
        self.draw_text(
            0,
            if self.active_sheet == 0 { self.lang.t("Pendapatan", "Revenue") } else { self.lang.t("Target", "Budget") },
            9.5,
            x + 12,
            y + h - 10,
            90,
            p.muted,
        );
        self.fill_rect(x + 114, y + h - 8, 8, 8, p.accent);
        self.draw_text(
            0,
            if self.active_sheet == 0 { self.lang.t("Laba", "Profit") } else { self.lang.t("Aktual", "Actual") },
            9.5,
            x + 126,
            y + h - 10,
            90,
            p.muted,
        );
    }

    fn button(&mut self, rect: Rect, label: &str, bg: [u8; 3], fg: [u8; 3], action: Action) {
        self.fill_round_rect(rect.x, rect.y, rect.w, rect.h, 7, bg, None);
        self.draw_text(1, label, 10.8, rect.x + 8, rect.y + 6, rect.w - 14, fg);
        self.hits.push(Hit { rect, action });
    }

    fn draw_text(&mut self, face_kind: u8, text: &str, size: f32, x: i32, y: i32, max_w: i32, color: [u8; 3]) {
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
                let font = match face_kind {
                    1 => &self.f_bold,
                    2 => &self.f_mono,
                    _ => &self.f_reg,
                };
                let (m, bmp) = font.rasterize(ch, size);
                self.glyph_cache.insert(key, (m, bmp));
            }
            if let Some((m, bmp)) = self.glyph_cache.get(&key) {
                let gx0 = cx.round() as i32 + m.xmin;
                let gy0 = baseline - m.height as i32 - m.ymin;
                let w = self.width as i32;
                let h = self.height as i32;
                for row in 0..m.height as i32 {
                    let dy = gy0 + row;
                    if dy < 0 || dy >= h {
                        continue;
                    }
                    let row_off = (row as usize) * m.width;
                    for col in 0..m.width as i32 {
                        let dx = gx0 + col;
                        if dx < 0 || dx >= w || dx as f32 >= limit {
                            continue;
                        }
                        let cov = bmp[row_off + col as usize] as u32;
                        if cov == 0 {
                            continue;
                        }
                        let idx = ((dy as usize) * (self.width as usize) + (dx as usize)) * 4;
                        let inv = 255 - cov;
                        self.framebuffer[idx] = ((color[0] as u32 * cov + self.framebuffer[idx] as u32 * inv) / 255) as u8;
                        self.framebuffer[idx + 1] = ((color[1] as u32 * cov + self.framebuffer[idx + 1] as u32 * inv) / 255) as u8;
                        self.framebuffer[idx + 2] = ((color[2] as u32 * cov + self.framebuffer[idx + 2] as u32 * inv) / 255) as u8;
                        self.framebuffer[idx + 3] = 255;
                    }
                }
                cx += m.advance_width;
            }
        }
    }

    fn fill_rect(&mut self, x: i32, y: i32, w: i32, h: i32, c: [u8; 3]) {
        let bw = self.width as i32;
        let bh = self.height as i32;
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(bw);
        let y1 = (y + h).min(bh);
        if x0 >= x1 || y0 >= y1 {
            return;
        }
        for py in y0..y1 {
            let mut idx = ((py as usize) * (self.width as usize) + (x0 as usize)) * 4;
            for _ in x0..x1 {
                self.framebuffer[idx] = c[0];
                self.framebuffer[idx + 1] = c[1];
                self.framebuffer[idx + 2] = c[2];
                self.framebuffer[idx + 3] = 255;
                idx += 4;
            }
        }
    }

    fn stroke_rect(&mut self, x: i32, y: i32, w: i32, h: i32, c: [u8; 3]) {
        self.fill_rect(x, y, w, 1, c);
        self.fill_rect(x, y + h - 1, w, 1, c);
        self.fill_rect(x, y, 1, h, c);
        self.fill_rect(x + w - 1, y, 1, h, c);
    }

    fn stroke_rect_thick(&mut self, x: i32, y: i32, w: i32, h: i32, c: [u8; 3]) {
        self.fill_rect(x, y, w, 2, c);
        self.fill_rect(x, y + h - 2, w, 2, c);
        self.fill_rect(x, y, 2, h, c);
        self.fill_rect(x + w - 2, y, 2, h, c);
    }

    fn fill_round_rect(&mut self, x: i32, y: i32, w: i32, h: i32, r: i32, fill: [u8; 3], border: Option<[u8; 3]>) {
        let bw = self.width as i32;
        let bh = self.height as i32;
        let rad = r.min(w / 2).min(h / 2).max(1);
        let r2 = rad * rad;
        let r_in2 = (rad - 1).max(0) * (rad - 1).max(0);
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(bw);
        let y1 = (y + h).min(bh);
        for py in y0..y1 {
            let ly = py - y;
            for px in x0..x1 {
                let lx = px - x;
                let dx = if lx < rad { rad - 1 - lx } else if lx >= w - rad { lx - (w - rad) } else { 0 };
                let dy = if ly < rad { rad - 1 - ly } else if ly >= h - rad { ly - (h - rad) } else { 0 };
                let d2 = dx * dx + dy * dy;
                if d2 > r2 {
                    continue;
                }
                let col = if let Some(bc) = border {
                    let on_edge = lx == 0 || ly == 0 || lx == w - 1 || ly == h - 1 || (dx > 0 && dy > 0 && d2 >= r_in2);
                    if on_edge { bc } else { fill }
                } else {
                    fill
                };
                let idx = ((py as usize) * (self.width as usize) + (px as usize)) * 4;
                self.framebuffer[idx] = col[0];
                self.framebuffer[idx + 1] = col[1];
                self.framebuffer[idx + 2] = col[2];
                self.framebuffer[idx + 3] = 255;
            }
        }
    }
}
