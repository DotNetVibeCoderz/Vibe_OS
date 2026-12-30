//! Native Buitenzorg OS GUI for GridCraft v0.20.0 (`storytold/gridcraft`) powered by
//! `craft-bz-ui` Microsoft-Excel-Style Multi-Tab Ribbon + Multi-Screen Responsive Chrome
//! (Phone / Tablet / Desktop PC / 10-Foot TV) and crisp OFL font rasterization via `fontdue`.

use std::collections::HashMap;
use std::path::PathBuf;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn,
    RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, TextPainter,
    render_ribbon_chrome,
};
use fontdue::{Font, FontSettings};
use gridcraft_calc::Calc;
use gridcraft_core::{CellRef, Value, col_to_letters};
use gridcraft_model::{Cell, Formula, NumFmt, Style, Workbook};

use crate::bz_win::{KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_PGDN, KEY_PGUP, KEY_RIGHT, KEY_UP};
use crate::engine_io::{format_cell_text, open_path, save_bytes};
use crate::i18n::Lang;
use crate::workbooks;

static INTER_REG: &[u8] = include_bytes!("../fonts/Inter-Regular.ttf");
static INTER_BOLD: &[u8] = include_bytes!("../fonts/Inter-SemiBold.ttf");
static JB_MONO: &[u8] = include_bytes!("../fonts/JetBrainsMono-Regular.ttf");

const FBAR_H: i32 = 32;
const SHEETBAR_H: i32 = 28;
const PANEL_W: i32 = 284;
const ROW_HDR_W: i32 = 40;
const COL_HDR_H: i32 = 26;
const ROW_H: i32 = 28;

#[derive(Clone)]
enum Action {
    SelectSheet(usize),
    SelectCell(u32, u32),
    FocusFormulaBar,
    ClearCell,
    FormatNum(&'static str),
    ToggleBold,
    QuickFormula(&'static str),
    ScaleCol(f64),
    RecalcAll,
    ToggleChart,
    Export(&'static str),
    ToggleTheme,
    ToggleLang,
    ResetWorkbook,
    CycleDevice,
    SetDevice(DeviceOverride),
    CloseDrawer,
}

struct Hit {
    rect: Rect,
    action: Action,
}

#[derive(Clone, Copy)]
struct GridColors {
    grid_bg: [u8; 3],
    grid_alt: [u8; 3],
    hdr_bg: [u8; 3],
    table_hdr: [u8; 3],
    tot_bg: [u8; 3],
    sel_bg: [u8; 3],
}

fn grid_colors(dark: bool) -> GridColors {
    if dark {
        GridColors {
            grid_bg: [12, 19, 30],
            grid_alt: [15, 24, 37],
            hdr_bg: [18, 30, 46],
            table_hdr: [12, 108, 78],
            tot_bg: [16, 40, 44],
            sel_bg: [18, 56, 52],
        }
    } else {
        GridColors {
            grid_bg: [255, 255, 255],
            grid_alt: [247, 250, 253],
            hdr_bg: [232, 240, 248],
            table_hdr: [5, 130, 92],
            tot_bg: [232, 248, 242],
            sel_bg: [212, 245, 232],
        }
    }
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
        let mut total = 0.0f32;
        for ch in text.chars() {
            total += f.metrics(ch, size).advance_width;
        }
        total.ceil() as i32
    }
}

pub struct GridCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark_ui: bool,
    pub show_chart: bool,
    pub ribbon: RibbonState,
    pub wb: Workbook,
    pub calc: Calc,
    pub active_sheet: usize,
    pub sel: CellRef,
    pub editing: bool,
    pub edit_buf: String,
    pub status_msg: String,
    pub dirty: bool,
    pub edit_rev: u64,
    painter: FontdueTextPainter,
    ribbon_hits: Vec<(Rect, RibbonHit<Action>)>,
    hits: Vec<Hit>,
    last_focused_action: Option<Action>,
    last_focusable_count: usize,
}

impl GridCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark_ui: bool, open_file: Option<&str>) -> Self {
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
                    "Siap — gunakan Ribbon multi-tab atau ketik rumus =SUM(...), =IF(...), =PMT(...) lalu Enter",
                    "Ready — use the multi-tab Ribbon or type =SUM(...), =IF(...), =PMT(...) then press Enter",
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
            ribbon: RibbonState::default(),
            wb,
            calc,
            active_sheet: 0,
            sel: CellRef::new(7, 5),
            editing: false,
            edit_buf: String::new(),
            status_msg,
            dirty: true,
            edit_rev: 1,
            painter: FontdueTextPainter::new(),
            ribbon_hits: Vec::new(),
            hits: Vec::new(),
            last_focused_action: None,
            last_focusable_count: 0,
        };
        app.sync_edit_buf();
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

    pub fn apply_cell_format(&mut self, fmt: Option<&str>, toggle_bold: bool) {
        let sid = self
            .wb
            .sheet(self.active_sheet)
            .map(|s| s.style_id(self.sel))
            .unwrap_or_default();
        let mut st: Style = self.wb.styles.get(sid).clone();
        if let Some(f) = fmt {
            st.num_fmt = NumFmt::new(f);
        }
        if toggle_bold {
            st.font.bold = !st.font.bold;
        }
        let new_id = self.wb.styles.intern(st);
        if let Some(sh) = self.wb.sheet_mut(self.active_sheet) {
            if let Some(existing) = sh.cell(self.sel).cloned() {
                let mut updated = existing;
                updated.style = new_id;
                sh.set_cell(self.sel, updated);
            }
        }
        self.edit_rev += 1;
        self.status_msg = self.lang.t("Format sel diperbarui", "Cell format updated").to_string();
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
        self.width = w.max(360);
        self.height = h.max(400);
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

    fn execute_action(&mut self, act: Action) {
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
            Action::ClearCell => self.set_cell_input(self.sel, ""),
            Action::FormatNum(fmt) => self.apply_cell_format(Some(fmt), false),
            Action::ToggleBold => self.apply_cell_format(None, true),
            Action::QuickFormula(kind) => {
                let col = col_to_letters(self.sel.col);
                let expr = match kind {
                    "SUM" => format!("=SUM({col}2:{col}7)"),
                    "AVG" => format!("=AVERAGE({col}2:{col}7)"),
                    "MAX" => format!("=MAX({col}2:{col}7)"),
                    "MIN" => format!("=MIN({col}2:{col}7)"),
                    "PMT" => "=ABS(PMT(0.08/12,36,-120000))".into(),
                    "FV" => "=FV(0.06/12,24,-5000,0,0)".into(),
                    "STDEV" => format!("=STDEV({col}2:{col}7)"),
                    "IF" => format!("=IF({col}2>=200000,\"Target\",\"Pantau\")"),
                    _ => "=SUM(B2:B7)".into(),
                };
                self.set_cell_input(self.sel, &expr);
            }
            Action::ScaleCol(factor) => {
                if let Some(sh) = self.wb.sheet_mut(self.active_sheet) {
                    for r in 1..=6u32 {
                        let cr = CellRef::new(r, 1);
                        if let Value::Number(v) = sh.value(cr) {
                            let st = sh.style_id(cr);
                            let mut cell = Cell::value(Value::number((v * factor).round()));
                            cell.style = st;
                            sh.set_cell(cr, cell);
                        }
                    }
                }
                self.calc.recalc_all(&mut self.wb);
                self.edit_rev += 1;
                self.sync_edit_buf();
                self.status_msg = if factor >= 1.0 {
                    self.lang.t("Skenario +10% diterapkan — seluruh rumus dihitung ulang!", "Applied +10% scenario — all formulas recalculated!")
                } else {
                    self.lang.t("Skenario -10% diterapkan — seluruh rumus dihitung ulang!", "Applied -10% scenario — all formulas recalculated!")
                }
                .to_string();
                self.dirty = true;
            }
            Action::RecalcAll => {
                self.calc.recalc_all(&mut self.wb);
                self.sync_edit_buf();
                self.status_msg = format!(
                    "{} ({} {})",
                    self.lang.t("Semua rumus dihitung ulang", "Recalculated all formulas"),
                    self.calc.last_recalc_cells,
                    self.lang.t("sel", "cells")
                );
                self.dirty = true;
            }
            Action::ToggleChart => {
                if self.active_device().metrics().sidebar_docked {
                    self.show_chart = !self.show_chart;
                } else {
                    self.ribbon.drawer_open = !self.ribbon.drawer_open;
                }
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
                if self.active_device() == DeviceClass::Tv
                    && let Some(act) = self.last_focused_action.clone()
                {
                    self.execute_action(act);
                } else {
                    self.editing = true;
                    self.dirty = true;
                }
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

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let l = self.lang;
        let dev_ov = self.ribbon.device_override;

        let tab_file = RibbonTab {
            title: "File".into(),
            is_file: true,
            groups: vec![
                RibbonGroup {
                    title: l.t("Ekspor Buku Kerja", "Export Workbook").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(".XLSX", Icon::Save, 64, Action::Export("xlsx")).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new(".PDF", Icon::Pdf, 58, Action::Export("pdf"))),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(".CSV", Icon::Export, 64, Action::Export("csv")),
                            Some(RibbonBtn::new(".TSV", Icon::Export, 64, Action::Export("tsv"))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Lembar Kerja", "Sheets").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Keuangan", "Finance"), Icon::Table, 74, Action::SelectSheet(0)).active(self.active_sheet == 0)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Anggaran", "Budget"), Icon::Table, 74, Action::SelectSheet(1)).active(self.active_sheet == 1)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Lab Rumus", "Formulas"), Icon::Formula, 78, Action::SelectSheet(2)).active(self.active_sheet == 2)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Sampel", "Reset").into(),
                    columns: vec![RibbonColumn::Large(RibbonBtn::new("Reset", Icon::Reset, 60, Action::ResetWorkbook))],
                },
            ],
        };

        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Sunting", "Edit").into(),
                    columns: vec![RibbonColumn::Stack2(
                        RibbonBtn::new("Edit fx", Icon::Formula, 72, Action::FocusFormulaBar),
                        Some(RibbonBtn::new(l.t("Hapus", "Clear"), Icon::Reset, 72, Action::ClearCell)),
                    )],
                },
                RibbonGroup {
                    title: l.t("Format Angka", "Number Format").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("B", Icon::None, 28, Action::ToggleBold),
                            RibbonBtn::new("#,##0", Icon::None, 52, Action::FormatNum("#,##0")),
                            RibbonBtn::new("0.0%", Icon::None, 46, Action::FormatNum("0.0%")),
                        ],
                        bottom: vec![
                            RibbonBtn::new("0.00", Icon::None, 46, Action::FormatNum("0.00")),
                            RibbonBtn::new(l.t("Umum", "General"), Icon::None, 84, Action::FormatNum("General")),
                        ],
                    }],
                },
                RibbonGroup {
                    title: l.t("Rumus Cepat", "AutoSum").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("=SUM", Icon::None, 52, Action::QuickFormula("SUM")),
                            RibbonBtn::new("=AVG", Icon::None, 52, Action::QuickFormula("AVG")),
                        ],
                        bottom: vec![
                            RibbonBtn::new("=MAX", Icon::None, 52, Action::QuickFormula("MAX")),
                            RibbonBtn::new("=MIN", Icon::None, 52, Action::QuickFormula("MIN")),
                        ],
                    }],
                },
                RibbonGroup {
                    title: l.t("Analitik", "Analytics").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("+10%", Icon::TrendingUp, 58, Action::ScaleCol(1.10)).accent(true)),
                        RibbonColumn::Large(
                            RibbonBtn::new(l.t("Grafik", "Chart"), Icon::Chart, 60, Action::ToggleChart)
                                .active(if device.metrics().sidebar_docked { self.show_chart } else { self.ribbon.drawer_open }),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Simpan", "Export").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("XLSX", Icon::Save, 58, Action::Export("xlsx"))),
                        RibbonColumn::Large(RibbonBtn::new("PDF", Icon::Pdf, 52, Action::Export("pdf"))),
                    ],
                },
            ],
        };

        let tab_formulas = RibbonTab {
            title: l.t("Rumus", "Formulas").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Statistik & Matematika", "Math & Stats").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("=SUM", Icon::Formula, 60, Action::QuickFormula("SUM")).accent(true)),
                        RibbonColumn::Cluster2 {
                            top: vec![
                                RibbonBtn::new("=AVG", Icon::None, 54, Action::QuickFormula("AVG")),
                                RibbonBtn::new("=MAX", Icon::None, 54, Action::QuickFormula("MAX")),
                            ],
                            bottom: vec![
                                RibbonBtn::new("=MIN", Icon::None, 54, Action::QuickFormula("MIN")),
                                RibbonBtn::new("=STDEV", Icon::None, 60, Action::QuickFormula("STDEV")),
                            ],
                        },
                    ],
                },
                RibbonGroup {
                    title: l.t("Finansial & Logika", "Financial & Logic").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![
                            RibbonBtn::new("=PMT", Icon::None, 56, Action::QuickFormula("PMT")),
                            RibbonBtn::new("=FV", Icon::None, 50, Action::QuickFormula("FV")),
                        ],
                        bottom: vec![
                            RibbonBtn::new("=IF", Icon::None, 50, Action::QuickFormula("IF")),
                            RibbonBtn::new(l.t("Lab", "Lab"), Icon::None, 56, Action::SelectSheet(2)),
                        ],
                    }],
                },
                RibbonGroup {
                    title: l.t("Kalkulasi", "Calculation").into(),
                    columns: vec![RibbonColumn::Large(RibbonBtn::new("Recalc", Icon::Spark, 64, Action::RecalcAll))],
                },
            ],
        };

        let tab_data = RibbonTab {
            title: "Data".into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Simulasi What-If", "What-If Analysis").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("+10%", Icon::TrendingUp, 64, Action::ScaleCol(1.10)).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new("-10%", Icon::TrendingUp, 64, Action::ScaleCol(0.90))),
                        RibbonColumn::Large(RibbonBtn::new("Reset", Icon::Reset, 60, Action::ResetWorkbook)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Visualisasi", "Charts").into(),
                    columns: vec![RibbonColumn::Large(
                        RibbonBtn::new(l.t("Grafik Live", "Live Chart"), Icon::Chart, 78, Action::ToggleChart)
                            .active(if device.metrics().sidebar_docked { self.show_chart } else { self.ribbon.drawer_open }),
                    )],
                },
                RibbonGroup {
                    title: l.t("Pertukaran Data", "Data Exchange").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(".XLSX", Icon::Save, 62, Action::Export("xlsx"))),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(".CSV", Icon::Export, 62, Action::Export("csv")),
                            Some(RibbonBtn::new(".TSV", Icon::Export, 62, Action::Export("tsv"))),
                        ),
                    ],
                },
            ],
        };

        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Panel & Tema", "Panels & Theme").into(),
                    columns: vec![
                        RibbonColumn::Large(
                            RibbonBtn::new(l.t("Panel Grafik", "Chart Panel"), Icon::Chart, 82, Action::ToggleChart)
                                .active(if device.metrics().sidebar_docked { self.show_chart } else { self.ribbon.drawer_open }),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(
                                if self.dark_ui { l.t("Tema Terang", "Light Theme") } else { l.t("Tema Gelap", "Dark Theme") },
                                if self.dark_ui { Icon::Sun } else { Icon::Moon },
                                92,
                                Action::ToggleTheme,
                            ),
                            Some(RibbonBtn::new(l.t("Bahasa: ID/EN", "Lang: EN/ID"), Icon::Spark, 92, Action::ToggleLang)),
                        ),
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
                HeaderAction {
                    label: "XLSX".into(),
                    icon: Icon::Save,
                    width: 52,
                    accent: true,
                    action: Action::Export("xlsx"),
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

        let cur_sheet_name = self
            .wb
            .sheet(self.active_sheet)
            .map(|s| s.name.clone())
            .unwrap_or_else(|| "Sheet1".into());

        RibbonSpec {
            badge: "GC",
            app_title: "GridCraft",
            subtitle: cur_sheet_name,
            tabs: vec![tab_file, tab_home, tab_formulas, tab_data, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Save, 24, Action::Export("xlsx")).accent(true),
                RibbonBtn::new("R", Icon::Spark, 24, Action::RecalcAll),
            ],
            right_actions,
        }
    }

    pub fn render_frame(&mut self) {
        self.hits.clear();
        let w = self.width as i32;
        let h = self.height as i32;
        let pal = CraftPalette::grid(self.dark_ui);
        let gc = grid_colors(self.dark_ui);
        let device = self.active_device();
        let metrics = device.metrics();
        let fscale = device.font_scale();
        let chrome_h = metrics.chrome_h();
        let fbar_h = (FBAR_H as f32 * fscale) as i32;
        let status_h = metrics.status_h;

        let spec = self.build_ribbon_spec(device);
        let sheet_names: Vec<String> = self.wb.sheets.iter().map(|s| s.name.clone()).collect();
        let addr_str = format!("{}{}", col_to_letters(self.sel.col), self.sel.row + 1);
        let raw_sel = self.raw_cell_input(self.sel);
        let val_sel = self
            .wb
            .sheet(self.active_sheet)
            .map(|s| format_cell_text(&self.wb, s, self.sel))
            .unwrap_or_default();

        // Pre-collect chart series before borrowing framebuffer
        let mut ch_labels = Vec::new();
        let mut ch_a = Vec::new();
        let mut ch_b = Vec::new();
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
                    ch_labels.push(lbl);
                    ch_a.push(va);
                    ch_b.push(vb);
                }
            }
        }

        // Pre-collect visible grid cells
        let panel_docked = metrics.sidebar_docked && self.show_chart;
        let panel_w = if device == DeviceClass::Tv { 300 } else { PANEL_W };
        let right_w = if panel_docked { panel_w } else { 0 };
        let grid_w = (w - right_w).max(260);
        let gy0 = chrome_h + fbar_h;
        let grid_h = (h - gy0 - SHEETBAR_H - status_h).max(120);
        let row_h = (ROW_H as f32 * fscale) as i32;
        let col_hdr_h = (COL_HDR_H as f32 * fscale) as i32;
        let vis_rows = ((grid_h - col_hdr_h) / row_h).clamp(1, 18) as u32;
        let col_widths: [i32; 8] = if self.active_sheet == 2 {
            [86, 224, 102, 232, 64, 64, 64, 64]
        } else if device == DeviceClass::Phone {
            [92, 82, 78, 86, 78, 86, 62, 74]
        } else {
            [110, 88, 82, 92, 82, 92, 66, 80]
        };
        let vis_cols = if self.active_sheet == 2 { 4usize } else { 8usize };

        let mut cell_grid: Vec<(u32, usize, String, bool, bool, bool)> = Vec::new();
        if let Some(sh) = self.wb.sheet(self.active_sheet) {
            for r in 0..vis_rows {
                for c in 0..vis_cols {
                    let cr = CellRef::new(r, c as u32);
                    let txt = format_cell_text(&self.wb, sh, cr);
                    let is_num = matches!(sh.value(cr), Value::Number(_));
                    let has_f = sh.cell(cr).is_some_and(|cell| cell.formula.is_some());
                    let is_bold = self.wb.styles.get(sh.style_id(cr)).font.bold;
                    cell_grid.push((r, c, txt, is_num, has_f, is_bold));
                }
            }
        }

        // Paint Framebuffer
        let mut fb = FrameBuf::new(&mut self.framebuffer, self.width, self.height);
        fb.fill_rect(0, 0, w, h, gc.grid_bg);

        // 1. Formula Bar (chrome_h .. chrome_h + fbar_h)
        let fby = chrome_h;
        fb.fill_rect(0, fby, w, fbar_h, pal.bar);
        fb.fill_rect(0, fby + fbar_h - 1, w, 1, pal.border);
        let addr_w = if device == DeviceClass::Phone { 52 } else { 62 };
        fb.fill_round_rect(10, fby + 4, addr_w, fbar_h - 8, 6, pal.card, Some(pal.accent));
        self.painter.draw_text(&mut fb, 2, &addr_str, 11.5 * fscale, 20, fby + 8, addr_w - 10, 18, pal.accent);
        self.painter.draw_text(&mut fb, 1, "fx", 12.0 * fscale, 10 + addr_w + 8, fby + 8, 22, 18, pal.muted);
        let fx_x = 10 + addr_w + 32;
        let fx_rect = Rect::new(fx_x, fby + 4, (w - fx_x - 10).max(80), fbar_h - 8);
        fb.fill_round_rect(
            fx_rect.x,
            fx_rect.y,
            fx_rect.w,
            fx_rect.h,
            6,
            pal.card,
            Some(if self.editing { pal.accent } else { pal.border }),
        );
        let ftext = if self.editing {
            format!("{}|", self.edit_buf)
        } else {
            self.edit_buf.clone()
        };
        self.painter.draw_text(&mut fb, 2, &ftext, 11.0 * fscale, fx_rect.x + 8, fx_rect.y + 5, fx_rect.w - 16, 18, pal.ink);
        self.hits.push(Hit { rect: fx_rect, action: Action::FocusFormulaBar });

        // 2. Main Spreadsheet Grid Area
        fb.fill_rect(0, gy0, ROW_HDR_W, col_hdr_h, gc.hdr_bg);
        fb.stroke_rect(0, gy0, ROW_HDR_W, col_hdr_h, pal.border);

        let mut cx = ROW_HDR_W;
        for c in 0..vis_cols {
            let cw = ((col_widths[c] as f32) * fscale) as i32;
            if cx >= grid_w {
                break;
            }
            let draw_w = cw.min(grid_w - cx);
            let is_sel_col = self.sel.col as usize == c;
            fb.fill_rect(cx, gy0, draw_w, col_hdr_h, if is_sel_col { gc.sel_bg } else { gc.hdr_bg });
            fb.stroke_rect(cx, gy0, draw_w, col_hdr_h, pal.border);
            let lbl = col_to_letters(c as u32);
            self.painter.draw_text(
                &mut fb,
                1,
                &lbl,
                11.0 * fscale,
                cx + draw_w / 2 - 4,
                gy0 + 6,
                draw_w - 8,
                18,
                if is_sel_col { pal.accent } else { pal.muted },
            );
            cx += cw;
        }

        for r in 0..vis_rows {
            let ry = gy0 + col_hdr_h + (r as i32) * row_h;
            let is_sel_row = self.sel.row == r;
            fb.fill_rect(0, ry, ROW_HDR_W, row_h, if is_sel_row { gc.sel_bg } else { gc.hdr_bg });
            fb.stroke_rect(0, ry, ROW_HDR_W, row_h, pal.border);
            let rlbl = format!("{}", r + 1);
            self.painter.draw_text(
                &mut fb,
                2,
                &rlbl,
                10.5 * fscale,
                10,
                ry + 7,
                ROW_HDR_W - 12,
                16,
                if is_sel_row { pal.accent } else { pal.muted },
            );

            let is_hdr = r == 0;
            let is_tot = (self.active_sheet == 0 && (7..=10).contains(&r))
                || (self.active_sheet == 1 && r == 7);

            let mut cx = ROW_HDR_W;
            for c in 0..vis_cols {
                let cw = ((col_widths[c] as f32) * fscale) as i32;
                if cx >= grid_w {
                    break;
                }
                let draw_w = cw.min(grid_w - cx);
                let cr = CellRef::new(r, c as u32);
                let is_sel = self.sel == cr;
                let bg = if is_sel {
                    gc.sel_bg
                } else if is_hdr {
                    gc.table_hdr
                } else if is_tot {
                    gc.tot_bg
                } else if r % 2 == 1 {
                    gc.grid_bg
                } else {
                    gc.grid_alt
                };
                fb.fill_rect(cx, ry, draw_w, row_h, bg);
                fb.stroke_rect(cx, ry, draw_w, row_h, pal.border);

                let idx = (r as usize) * vis_cols + c;
                if let Some((_, _, cell_text, is_num, has_formula, is_bold)) = cell_grid.get(idx)
                    && !cell_text.is_empty()
                {
                    let fg = if is_hdr {
                        [255, 255, 255]
                    } else if cell_text.starts_with('#') {
                        [248, 113, 113]
                    } else if is_tot && *is_num {
                        pal.accent
                    } else if *has_formula && c == 7 {
                        pal.accent2
                    } else {
                        pal.ink
                    };
                    let face = if is_hdr || is_tot || *is_bold {
                        1
                    } else if *is_num {
                        2
                    } else {
                        0
                    };
                    let max_chars = ((draw_w - 10) / 7).max(2) as usize;
                    let clipped: String = cell_text.chars().take(max_chars).collect();
                    let tx_pos = if *is_num && !is_hdr {
                        let tw = self.painter.measure_width(face, &clipped, 10.6 * fscale);
                        (cx + draw_w - tw - 7).max(cx + 5)
                    } else {
                        cx + 6
                    };
                    self.painter.draw_text(&mut fb, face, &clipped, 10.6 * fscale, tx_pos, ry + 7, draw_w - 10, 18, fg);
                }

                if is_sel {
                    fb.stroke_rect_thick(cx, ry, draw_w, row_h, 2, pal.accent);
                    fb.fill_rect(cx + draw_w - 6, ry + row_h - 6, 6, 6, pal.accent);
                }
                self.hits.push(Hit {
                    rect: Rect::new(cx, ry, draw_w, row_h),
                    action: Action::SelectCell(r, c as u32),
                });
                cx += cw;
            }
        }

        // 3. Bottom Sheet Tabs Bar
        let sby_tabs = h - status_h - SHEETBAR_H;
        fb.fill_rect(0, sby_tabs, grid_w, SHEETBAR_H, pal.ribbon);
        fb.fill_rect(0, sby_tabs, grid_w, 1, pal.border);
        let mut sx = 10;
        for (si, sname) in sheet_names.iter().enumerate() {
            let active = si == self.active_sheet;
            let bw = (self.painter.measure_width(1, sname, 10.5) + 20).clamp(76, 134);
            if sx + bw > grid_w - 8 {
                break;
            }
            let r = Rect::new(sx, sby_tabs + 3, bw, 22);
            fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, if active { pal.accent } else { pal.btn }, Some(pal.border));
            let tw = self.painter.measure_width(1, sname, 10.5);
            self.painter.draw_text(
                &mut fb,
                1,
                sname,
                10.5,
                r.x + (r.w - tw).max(4) / 2,
                r.y + 4,
                r.w - 6,
                16,
                if active { pal.accent_ink } else { pal.ink },
            );
            self.hits.push(Hit { rect: r, action: Action::SelectSheet(si) });
            sx += bw + 6;
        }

        // 4. Right Analytics & Formula Inspector Panel (Docked on Desktop/TV, Slide-Over Drawer on Phone/Tablet!)
        let show_drawer = !metrics.sidebar_docked && self.ribbon.drawer_open;
        if show_drawer {
            fb.fill_rect_alpha(0, gy0, w, grid_h + SHEETBAR_H, [0, 0, 0], 130);
            let pw = panel_w.min(w - 36);
            self.hits.push(Hit {
                rect: Rect::new(0, gy0, (w - pw).max(0), grid_h + SHEETBAR_H),
                action: Action::CloseDrawer,
            });
        }

        if panel_docked || show_drawer {
            let pw = panel_w.min(w - 36);
            let px = w - pw;
            fb.fill_rect(px, gy0, pw, grid_h + SHEETBAR_H, pal.sidebar);
            fb.fill_rect(px, gy0, 1, grid_h + SHEETBAR_H, pal.border);

            let mut cy = gy0 + 10;
            self.painter.draw_text(
                &mut fb,
                1,
                self.lang.t("GRAFIK ANALITIK LIVE", "LIVE ANALYTICS CHART"),
                10.5 * fscale,
                px + 12,
                cy,
                pw - 24,
                16,
                pal.accent,
            );
            cy += 20;

            // Live Bar Chart Card
            let ch_h = 186;
            fb.fill_round_rect(px + 10, cy, pw - 20, ch_h, 8, pal.card, Some(pal.border));
            let ch_x = px + 18;
            let ch_y = cy + 10;
            let ch_w = pw - 36;
            let ch_inner_h = ch_h - 20;
            let title = if self.active_sheet == 0 {
                self.lang.t("Pendapatan vs Laba Bersih", "Revenue vs Net Profit")
            } else if self.active_sheet == 1 {
                self.lang.t("Anggaran vs Realisasi", "Budget vs Actual")
            } else {
                self.lang.t("Output Uji Rumus Live", "Live Formula Output")
            };
            self.painter.draw_text(&mut fb, 1, title, 10.6, ch_x, ch_y, ch_w, 16, pal.ink);
            let plot_y = ch_y + 20;
            let plot_h = ch_inner_h - 56;
            let max_v = ch_a.iter().chain(ch_b.iter()).copied().fold(1.0f64, f64::max);
            for g in 0..=3 {
                let ly = plot_y + (plot_h * g) / 3;
                fb.fill_rect(ch_x, ly, ch_w, 1, pal.border);
            }
            let n = ch_a.len().max(1) as i32;
            let slot_w = ch_w / n;
            for i in 0..ch_a.len() {
                let bx = ch_x + (i as i32) * slot_w + 4;
                let bw = ((slot_w - 12) / 2).max(6);
                let ha = ((ch_a[i] / max_v) * (plot_h as f64)).round() as i32;
                let hb = ((ch_b[i] / max_v) * (plot_h as f64)).round() as i32;
                fb.fill_rect(bx, plot_y + plot_h - ha, bw, ha.max(2), pal.accent2);
                fb.fill_rect(bx + bw + 2, plot_y + plot_h - hb, bw, hb.max(2), pal.accent);
                self.painter.draw_text(&mut fb, 2, &ch_labels[i], 9.0, bx, plot_y + plot_h + 6, slot_w, 14, pal.muted);
            }
            // Chart legend
            fb.fill_rect(ch_x, ch_y + ch_inner_h - 8, 8, 8, pal.accent2);
            self.painter.draw_text(
                &mut fb,
                0,
                if self.active_sheet == 0 { self.lang.t("Pendapatan", "Revenue") } else { self.lang.t("Target", "Budget") },
                9.2,
                ch_x + 12,
                ch_y + ch_inner_h - 10,
                92,
                14,
                pal.muted,
            );
            fb.fill_rect(ch_x + 110, ch_y + ch_inner_h - 8, 8, 8, pal.accent);
            self.painter.draw_text(
                &mut fb,
                0,
                if self.active_sheet == 0 { self.lang.t("Laba", "Profit") } else { self.lang.t("Aktual", "Actual") },
                9.2,
                ch_x + 122,
                ch_y + ch_inner_h - 10,
                90,
                14,
                pal.muted,
            );
            cy += ch_h + 12;

            // Formula Inspector Card
            if cy + 126 < gy0 + grid_h + SHEETBAR_H {
                self.painter.draw_text(
                    &mut fb,
                    1,
                    self.lang.t("INSPEKTOR RUMUS", "FORMULA INSPECTOR"),
                    10.5 * fscale,
                    px + 12,
                    cy,
                    pw - 24,
                    16,
                    pal.accent2,
                );
                cy += 18;
                fb.fill_round_rect(px + 10, cy, pw - 20, 108, 8, pal.card, Some(pal.border));
                let is_f = raw_sel.starts_with('=');
                self.painter.draw_text(
                    &mut fb,
                    1,
                    &format!("{}: {addr_str} ({})", self.lang.t("Sel", "Cell"), if is_f { "Formula" } else { "Value" }),
                    11.0,
                    px + 18,
                    cy + 8,
                    pw - 36,
                    16,
                    pal.ink,
                );
                self.painter.draw_text(
                    &mut fb,
                    2,
                    &format!("{}: {}", self.lang.t("Nilai", "Value"), val_sel.chars().take(20).collect::<String>()),
                    10.5,
                    px + 18,
                    cy + 28,
                    pw - 36,
                    16,
                    pal.accent,
                );
                self.painter.draw_text(
                    &mut fb,
                    2,
                    &format!("fx: {}", raw_sel.chars().take(24).collect::<String>()),
                    10.0,
                    px + 18,
                    cy + 48,
                    pw - 36,
                    16,
                    pal.accent2,
                );
                self.painter.draw_text(
                    &mut fb,
                    2,
                    &format!("Recalc: {} · 400+ fns · {}", self.calc.last_recalc_cells, device.code()),
                    9.6,
                    px + 18,
                    cy + 68,
                    pw - 36,
                    16,
                    pal.muted,
                );
                self.painter.draw_text(&mut fb, 2, "storytold/gridcraft v0.20", 9.6, px + 18, cy + 86, pw - 36, 16, pal.accent);
                cy += 118;
            }

            // Quick Multi-Format Export Grid
            if cy + 62 <= gy0 + grid_h + SHEETBAR_H {
                let fmts: [(&str, &str); 4] = [(".XLSX", "xlsx"), (".PDF", "pdf"), (".CSV", "csv"), (".TSV", "tsv")];
                let bw = (pw - 28) / 2;
                for (fi, (lbl, ext)) in fmts.iter().enumerate() {
                    let col = (fi % 2) as i32;
                    let row = (fi / 2) as i32;
                    let r = Rect::new(px + 10 + col * (bw + 8), cy + row * 30, bw, 24);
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

        // 5. Shared Multi-Tab Office Ribbon Chrome (Topmost)
        let rres = render_ribbon_chrome(&mut fb, &mut self.painter, pal, &self.ribbon, &spec);
        self.ribbon_hits = rres.hits;
        self.last_focused_action = rres.focused_action;
        self.last_focusable_count = rres.focusable_count;

        // 6. Bottom Status Bar
        let sby = h - status_h;
        fb.fill_rect(0, sby, w, status_h, pal.bar);
        fb.fill_rect(0, sby, w, 1, pal.border);
        let right_res = if device == DeviceClass::Phone { 96 } else { 260 };
        self.painter.draw_text(
            &mut fb,
            0,
            &self.status_msg,
            10.2 * fscale,
            10,
            sby + (status_h - (14.0 * fscale) as i32) / 2,
            (w - right_res).max(60),
            18,
            pal.ink,
        );
        let right_stat = if device == DeviceClass::Phone {
            format!("{addr_str} · {}", device.code())
        } else {
            format!(
                "{} {}/{} · {} · {}",
                self.lang.t("Lembar", "Sheet"),
                self.active_sheet + 1,
                self.wb.sheets.len(),
                device.name(self.lang == Lang::En),
                "Pure Rust"
            )
        };
        self.painter.draw_text(
            &mut fb,
            2,
            &right_stat,
            10.0 * fscale,
            w - right_res + 8,
            sby + (status_h - (13.0 * fscale) as i32) / 2,
            right_res - 14,
            16,
            pal.accent2,
        );

        self.dirty = false;
    }
}
