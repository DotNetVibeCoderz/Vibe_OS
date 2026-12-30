//! Direct Buitenzorg OS document session & multi-format I/O engine built on top of
//! genuine upstream `storytold/wordcraft` v0.22.0 crates (`wordcraft-doc`, `wordcraft-layout`,
//! `wordcraft-docx`, `wordcraft-pdf`, and `wordcraft-formats`).

use std::sync::Arc;

use serde_json::Value;
use wordcraft_doc::props::{Align, Border, BorderStyle, Borders, CharProps, LineSpacing, NumRef, Rgb};
use wordcraft_doc::{Block, Document, ListKind, Paragraph, Table, para_block};
use wordcraft_layout::{DocLayout, LayoutCache, LayoutOptions, layout};

pub mod io {
    use std::path::Path;
    use wordcraft_doc::Document;
    use wordcraft_formats::{html, markdown, odt, rtf, txt};
    use wordcraft_pdf::PdfOptions;

    fn ext_of(name: &str) -> String {
        let file = name.rsplit(['/', '\\']).next().unwrap_or(name);
        file.rsplit_once('.')
            .map(|(_, e)| e.to_ascii_lowercase())
            .unwrap_or_default()
    }

    pub fn open_path(path: &Path) -> Result<Document, String> {
        let bytes = std::fs::read(path).map_err(|e| format!("{}: {e}", path.display()))?;
        open_bytes(&path.to_string_lossy(), &bytes)
    }

    pub fn open_bytes(name: &str, bytes: &[u8]) -> Result<Document, String> {
        let ext = ext_of(name);
        let mut doc = match ext.as_str() {
            "docx" | "docm" | "dotx" | "dotm" => {
                wordcraft_docx::read(bytes).map_err(|e| e.to_string())?
            }
            "odt" | "ott" => odt::import(bytes)?,
            "fodt" => odt::import_flat(bytes)?,
            "rtf" => rtf::import(bytes)?,
            "md" | "markdown" => markdown::import(&txt::decode(bytes))?,
            "html" | "htm" | "xhtml" => html::import_page(&html::decode(bytes), &|_| None)?,
            "txt" | "text" | "" => txt::import(bytes),
            other => return Err(format!("unsupported format: .{other}")),
        };
        doc.ensure_nonempty();
        Ok(doc)
    }

    pub fn save_bytes(name: &str, doc: &Document) -> Result<Vec<u8>, String> {
        let ext = ext_of(name);
        match ext.as_str() {
            "docx" | "docm" | "dotx" | "dotm" => {
                wordcraft_docx::write(doc).map_err(|e| e.to_string())
            }
            "pdf" => wordcraft_pdf::export(doc, &PdfOptions::default()).map_err(|e| e.to_string()),
            "odt" => odt::export(doc),
            "rtf" => rtf::export(doc).map(String::into_bytes),
            "md" | "markdown" => markdown::export(doc).map(String::into_bytes),
            "html" | "htm" => html::export(doc).map(String::into_bytes),
            "txt" | "text" => Ok(txt::export(doc)),
            other => Err(format!("unsupported export format: .{other}")),
        }
    }
}

pub struct Session {
    pub doc: Document,
    cache: LayoutCache,
    undo_stack: Vec<Document>,
    redo_stack: Vec<Document>,
    caret_block: usize,
    caret_off: usize,
    typing: CharProps,
}

impl Session {
    pub fn new(mut doc: Document) -> Self {
        doc.ensure_nonempty();
        Self {
            doc,
            cache: LayoutCache::new(),
            undo_stack: Vec::new(),
            redo_stack: Vec::new(),
            caret_block: 0,
            caret_off: 0,
            typing: CharProps::default(),
        }
    }

    pub fn layout(&mut self) -> DocLayout {
        layout(&self.doc, &mut self.cache, &LayoutOptions::default())
    }

    pub fn is_landscape(&self) -> bool {
        self.doc.last_section.landscape || self.doc.last_section.page_w > self.doc.last_section.page_h
    }

    pub fn is_a4(&self) -> bool {
        let short = self.doc.last_section.page_w.min(self.doc.last_section.page_h);
        (short - 595.28).abs() < 8.0
    }

    pub fn is_narrow_margins(&self) -> bool {
        self.doc.last_section.margin_left <= 42.0
    }

    pub fn typing_props(&self) -> &CharProps {
        &self.typing
    }

    fn push_undo(&mut self) {
        if self.undo_stack.len() >= 40 {
            self.undo_stack.remove(0);
        }
        self.undo_stack.push(self.doc.clone());
        self.redo_stack.clear();
    }

    fn ensure_para_caret(&mut self) -> Option<usize> {
        if self.doc.body.is_empty() {
            self.doc.body.push(Arc::new(Block::Para(Paragraph::new())));
        }
        if self.caret_block >= self.doc.body.len() {
            self.caret_block = self.doc.body.len().saturating_sub(1);
        }
        if !matches!(self.doc.body.get(self.caret_block).map(|b| b.as_ref()), Some(Block::Para(_))) {
            if let Some(pos) = self.doc.body.iter().position(|b| matches!(b.as_ref(), Block::Para(_))) {
                self.caret_block = pos;
                self.caret_off = 0;
            } else {
                self.doc.body.push(Arc::new(Block::Para(Paragraph::new())));
                self.caret_block = self.doc.body.len() - 1;
                self.caret_off = 0;
            }
        }
        Some(self.caret_block)
    }

    fn mutate_current_para<F>(&mut self, f: F) -> Result<(), String>
    where
        F: FnOnce(&mut Paragraph, &mut usize, &mut CharProps),
    {
        let idx = self.ensure_para_caret().ok_or("no paragraph")?;
        let blk = self.doc.body.get_mut(idx).ok_or("missing block")?;
        if let Block::Para(p) = Arc::make_mut(blk) {
            self.caret_off = p.clamp(self.caret_off);
            f(p, &mut self.caret_off, &mut self.typing);
            p.touch();
            Ok(())
        } else {
            Err("current block is not a paragraph".into())
        }
    }

    pub fn run(&mut self, cmd: &str, params: &Value) -> Result<(), String> {
        match cmd {
            "caret.docStart" => {
                self.caret_block = 0;
                self.caret_off = 0;
                let _ = self.ensure_para_caret();
                Ok(())
            }
            "caret.home" => {
                self.caret_off = 0;
                Ok(())
            }
            "caret.end" => {
                if let Some(idx) = self.ensure_para_caret()
                    && let Some(Block::Para(p)) = self.doc.body.get(idx).map(|b| b.as_ref())
                {
                    self.caret_off = p.len();
                }
                Ok(())
            }
            "caret.left" => {
                if let Some(idx) = self.ensure_para_caret()
                    && let Some(Block::Para(p)) = self.doc.body.get(idx).map(|b| b.as_ref())
                {
                    let cur = p.clamp(self.caret_off);
                    if cur > 0 {
                        let prev = p.text[..cur]
                            .char_indices()
                            .next_back()
                            .map(|(i, _)| i)
                            .unwrap_or(0);
                        self.caret_off = prev;
                    }
                }
                Ok(())
            }
            "caret.right" => {
                if let Some(idx) = self.ensure_para_caret()
                    && let Some(Block::Para(p)) = self.doc.body.get(idx).map(|b| b.as_ref())
                {
                    let cur = p.clamp(self.caret_off);
                    if cur < p.len() {
                        let step = p.text[cur..].chars().next().map(|c| c.len_utf8()).unwrap_or(0);
                        self.caret_off = (cur + step).min(p.len());
                    }
                }
                Ok(())
            }
            "edit.undo" => {
                let prev = self.undo_stack.pop().ok_or("nothing to undo")?;
                self.redo_stack.push(self.doc.clone());
                self.doc = prev;
                self.cache = LayoutCache::new();
                Ok(())
            }
            "edit.redo" => {
                let next = self.redo_stack.pop().ok_or("nothing to redo")?;
                self.undo_stack.push(self.doc.clone());
                self.doc = next;
                self.cache = LayoutCache::new();
                Ok(())
            }
            "text.insert" => {
                let s = params.get("text").and_then(|v| v.as_str()).unwrap_or("");
                if s.is_empty() {
                    return Ok(());
                }
                self.push_undo();
                self.mutate_current_para(|p, off, typing| {
                    let props = if *typing == CharProps::default() {
                        p.props_at(*off).clone()
                    } else {
                        typing.clone()
                    };
                    if let Ok(added) = p.insert_text(*off, s, &props) {
                        *off += added;
                    }
                })
            }
            "text.backspace" => {
                self.push_undo();
                self.mutate_current_para(|p, off, _| {
                    if *off > 0 {
                        let prev = p.text[..*off]
                            .char_indices()
                            .next_back()
                            .map(|(i, _)| i)
                            .unwrap_or(0);
                        let _ = p.delete(prev, *off);
                        *off = prev;
                    }
                })
            }
            "text.newline" => {
                self.push_undo();
                let idx = self.ensure_para_caret().ok_or("no paragraph")?;
                let mut tail_text = String::new();
                let mut mark = self.typing.clone();
                if let Some(blk) = self.doc.body.get_mut(idx)
                    && let Block::Para(p) = Arc::make_mut(blk)
                {
                    let off = p.clamp(self.caret_off);
                    tail_text = p.text[off..].to_string();
                    mark = p.props_at(off).clone();
                    let end = p.len();
                    if off < end {
                        let _ = p.delete(off, end);
                    }
                    p.touch();
                }
                let new_p = Paragraph::with_text(&tail_text, mark);
                let insert_at = (idx + 1).min(self.doc.body.len());
                self.doc.body.insert(insert_at, Arc::new(Block::Para(new_p)));
                self.caret_block = insert_at;
                self.caret_off = 0;
                Ok(())
            }
            "format.bold" => {
                self.push_undo();
                let next = !self.typing.bold.unwrap_or(false);
                self.typing.bold = Some(next);
                self.mutate_current_para(|p, _, _| {
                    for r in &mut p.runs {
                        r.props.bold = Some(next);
                    }
                })
            }
            "format.italic" => {
                self.push_undo();
                let next = !self.typing.italic.unwrap_or(false);
                self.typing.italic = Some(next);
                self.mutate_current_para(|p, _, _| {
                    for r in &mut p.runs {
                        r.props.italic = Some(next);
                    }
                })
            }
            "format.underline" => {
                self.push_undo();
                let next = self.typing.underline.is_none();
                let u = if next { Some(wordcraft_doc::props::Underline::Single) } else { None };
                self.typing.underline = u;
                self.mutate_current_para(|p, _, _| {
                    for r in &mut p.runs {
                        r.props.underline = u;
                    }
                })
            }
            "format.strike" => {
                self.push_undo();
                let next = !self.typing.strike.unwrap_or(false);
                self.typing.strike = Some(next);
                self.mutate_current_para(|p, _, _| {
                    for r in &mut p.runs {
                        r.props.strike = Some(next);
                    }
                })
            }
            "format.sizeUp" | "format.sizeDown" => {
                self.push_undo();
                let delta = if cmd == "format.sizeUp" { 2.0 } else { -2.0 };
                let cur = self.typing.size.unwrap_or(11.0);
                let next = (cur + delta).clamp(8.0, 36.0);
                self.typing.size = Some(next);
                self.mutate_current_para(|p, _, _| {
                    for r in &mut p.runs {
                        r.props.size = Some(next);
                    }
                })
            }
            "format.clear" => {
                self.push_undo();
                self.typing = CharProps::default();
                self.mutate_current_para(|p, _, _| {
                    for r in &mut p.runs {
                        r.props = CharProps::default();
                    }
                })
            }
            "para.heading1" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.style = Some("Heading1".into()))
            }
            "para.heading2" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.style = Some("Heading2".into()))
            }
            "para.heading3" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.style = Some("Heading3".into()))
            }
            "para.normal" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| {
                    p.props.style = None;
                    p.props.numbering = None;
                })
            }
            "para.alignLeft" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.align = Some(Align::Left))
            }
            "para.alignCenter" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.align = Some(Align::Center))
            }
            "para.alignRight" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.align = Some(Align::Right))
            }
            "para.alignJustify" => {
                self.push_undo();
                self.mutate_current_para(|p, _, _| p.props.align = Some(Align::Justify))
            }
            "para.space115" | "para.space15" => {
                self.push_undo();
                let mult = if cmd == "para.space15" { 1.5 } else { 1.15 };
                self.mutate_current_para(|p, _, _| {
                    p.props.line_spacing = Some(LineSpacing::Multiple(mult));
                })
            }
            "para.bullets" | "para.numbering" => {
                self.push_undo();
                let kind = if cmd == "para.bullets" { ListKind::Bullet } else { ListKind::Numbered };
                let mut num = (*self.doc.numbering).clone();
                let list_id = num.add_list(kind);
                self.doc.numbering = Arc::new(num);
                self.mutate_current_para(|p, _, _| {
                    p.props.style = Some("ListParagraph".into());
                    p.props.numbering = Some(NumRef { num: list_id, level: 0 });
                })
            }
            "insert.callout" => {
                self.push_undo();
                let mut cp = Paragraph::with_text(
                    "Catatan Penting — WordCraft Buitenzorg OS",
                    CharProps {
                        italic: Some(true),
                        bold: Some(true),
                        ..Default::default()
                    },
                );
                cp.props.shading = Some(Rgb(0xE0, 0xF2, 0xFE));
                cp.props.borders = Some(Borders {
                    left: Some(Border {
                        style: BorderStyle::Single,
                        width: 3.0,
                        color: Some(Rgb(0x02, 0x84, 0xC7)),
                        space: 8.0,
                    }),
                    ..Default::default()
                });
                let at = (self.caret_block + 1).min(self.doc.body.len());
                self.doc.body.insert(at, Arc::new(Block::Para(cp)));
                self.caret_block = at;
                self.caret_off = 0;
                Ok(())
            }
            "insert.pageBreak" => {
                self.push_undo();
                let mut pb = Paragraph::with_text(" ", CharProps::default());
                pb.props.page_break_before = Some(true);
                let at = (self.caret_block + 1).min(self.doc.body.len());
                self.doc.body.insert(at, Arc::new(Block::Para(pb)));
                self.caret_block = at;
                self.caret_off = 0;
                self.cache = LayoutCache::new();
                Ok(())
            }
            "layout.paperA4" | "layout.paperLetter" => {
                self.push_undo();
                let (sw, sh) = if cmd == "layout.paperA4" { (595.28, 841.89) } else { (612.0, 792.0) };
                if self.is_landscape() {
                    self.doc.last_section.page_w = sh;
                    self.doc.last_section.page_h = sw;
                    self.doc.last_section.landscape = true;
                } else {
                    self.doc.last_section.page_w = sw;
                    self.doc.last_section.page_h = sh;
                    self.doc.last_section.landscape = false;
                }
                self.cache = LayoutCache::new();
                Ok(())
            }
            "layout.portrait" | "layout.landscape" => {
                self.push_undo();
                let want_land = cmd == "layout.landscape";
                let lo = self.doc.last_section.page_w.min(self.doc.last_section.page_h);
                let hi = self.doc.last_section.page_w.max(self.doc.last_section.page_h);
                self.doc.last_section.landscape = want_land;
                if want_land {
                    self.doc.last_section.page_w = hi;
                    self.doc.last_section.page_h = lo;
                } else {
                    self.doc.last_section.page_w = lo;
                    self.doc.last_section.page_h = hi;
                }
                self.cache = LayoutCache::new();
                Ok(())
            }
            "layout.marginNormal" | "layout.marginNarrow" => {
                self.push_undo();
                let m = if cmd == "layout.marginNarrow" { 36.0 } else { 72.0 };
                self.doc.last_section.margin_top = m;
                self.doc.last_section.margin_bottom = m;
                self.doc.last_section.margin_left = m;
                self.doc.last_section.margin_right = m;
                self.cache = LayoutCache::new();
                Ok(())
            }
            "insert.table" => {
                self.push_undo();
                let rows = params.get("rows").and_then(|v| v.as_u64()).unwrap_or(3).clamp(1, 12) as usize;
                let cols = params.get("cols").and_then(|v| v.as_u64()).unwrap_or(3).clamp(1, 8) as usize;
                let mut t = Table::new(rows, cols, 468.0);
                t.props.style = Some("GridTable4AccentBlue".into());
                for r in 0..rows {
                    for c in 0..cols {
                        if let Some(cell) = t.rows.get_mut(r).and_then(|x| x.cells.get_mut(c)) {
                            let lbl = if r == 0 {
                                format!("Col {}", c + 1)
                            } else {
                                format!("R{}C{}", r, c + 1)
                            };
                            cell.blocks = vec![para_block(Paragraph::with_text(&lbl, CharProps::default()))];
                        }
                    }
                }
                if let Some(first) = t.rows.first_mut() {
                    first.props.header = true;
                }
                let at = (self.caret_block + 1).min(self.doc.body.len());
                self.doc.body.insert(at, Arc::new(Block::Table(t)));
                Ok(())
            }
            "insert.horizontalLine" => {
                self.push_undo();
                let mut hr = Paragraph::new();
                hr.props.borders = Some(Borders {
                    bottom: Some(Border {
                        style: BorderStyle::Single,
                        width: 1.0,
                        color: Some(Rgb(0x94, 0xA3, 0xB8)),
                        space: 4.0,
                    }),
                    ..Default::default()
                });
                let at = (self.caret_block + 1).min(self.doc.body.len());
                self.doc.body.insert(at, Arc::new(Block::Para(hr)));
                self.caret_block = at;
                self.caret_off = 0;
                Ok(())
            }
            other => Err(format!("unknown command: {other}")),
        }
    }
}
