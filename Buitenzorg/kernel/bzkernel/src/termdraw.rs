//! A terminal's screen as pixels: the view of one window ([`View`]) -- the
//! size of its cells, how far it is scrolled back, what is selected, where
//! the pointer is -- and the drawing of it in the colours of a [`Look`].
//!
//! Only rows that changed are drawn again: a row has a key made of everything
//! it shows. Generic code without a `crate::` reference; glyphs come from
//! whoever draws ([`Glyphs`]): the kernel's fonts, or a font file on the PC
//! (`tools/vttest png`).

use alloc::collections::BTreeMap;
use alloc::string::String;
use alloc::sync::Arc;
use alloc::vec::Vec;

use super::termglyph;
use super::vt::{self, Cell, Color, Mouse, Row, Screen, Shape};

// --- colours --------------------------------------------------------------------

/// A colour scheme, as Windows Terminal has them.
#[derive(Clone, Debug, PartialEq)]
pub struct Scheme {
    pub name: String,
    pub front: u32,
    pub back: u32,
    pub cursor: u32,
    pub selection: u32,
    /// Black, red, green, yellow, blue, purple, cyan, white; then the bright ones.
    pub colors: [u32; 16],
}

/// What a user chose, resolved.
#[derive(Clone, Debug, PartialEq)]
pub struct Look {
    pub scheme: Scheme,
    /// Font size in pixels.
    pub px: u32,
    /// Row height in percent of the font's.
    pub line: u32,
    /// Between the window's edge and the text.
    pub pad: u32,
    /// 100 = nothing shows through.
    pub opacity: u32,
    pub shape: Shape,
    pub blink: bool,
    /// Bold text in the first eight colours takes the bright ones.
    pub bright: bool,
}

fn mix(a: u32, b: u32, t: u32) -> u32 {
    // t = 0..=256 of b
    let one = |s: u32| (((a >> s & 0xFF) * (256 - t) + (b >> s & 0xFF) * t) >> 8) << s;
    one(16) | one(8) | one(0)
}

/// How bright, 0..=255.
pub fn luma(c: u32) -> u32 {
    ((c >> 16 & 0xFF) * 77 + (c >> 8 & 0xFF) * 150 + (c & 0xFF) * 29) >> 8
}

// --- glyphs ---------------------------------------------------------------------

/// Coverage of a character: its box relative to the pen on the baseline.
#[derive(Clone, Default)]
pub struct Glyph {
    pub w: usize,
    pub h: usize,
    pub left: i32,
    pub top: i32,
    pub cov: Vec<u8>,
    /// A picture in its own colours (emoji), 0xAARRGGBB; then `cov` is empty.
    pub px: Vec<u32>,
}

/// Where glyphs come from.
pub trait Glyphs {
    /// Cell width, row height and baseline at a font size.
    fn cell(&mut self, px: u32, line: u32) -> (usize, usize, i32);
    /// `cells` = 1 or 2, how many it may cover. None = no font has it.
    fn get(&mut self, c: char, px: u32, bold: bool, cells: usize) -> Option<Arc<Glyph>>;
}

// --- the view -------------------------------------------------------------------

/// How a selection grows.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum By {
    Cell,
    Word,
    Line,
}

/// A place in the text: the number of a row, and a column.
type Place = (u64, usize);

pub struct View {
    /// Pixels of the window.
    pub w: usize,
    pub h: usize,
    /// Font size (zoom: it may differ from the look's).
    pub px: u32,
    pub cell_w: usize,
    pub cell_h: usize,
    base: i32,
    pad: usize,
    pub cols: usize,
    pub rows: usize,
    /// Rows scrolled back.
    pub back: usize,
    /// Fixed end and moving end.
    selection: Option<(Place, Place)>,
    by: By,
    anchor: (Place, Place),
    selecting: bool,
    /// Dragging the scroll bar: how far below its top it was taken.
    bar: Option<i32>,
    /// The mouse button a program was told of.
    held: Option<u8>,
    last_cell: (usize, usize),
    last_click: (u64, Place, u8),
    pub focused: bool,
    /// The blinking half in which things show.
    pub phase: bool,
    blinks: bool,
    /// Pixels 0xTTRRGGBB, T = how much of what is behind shows through.
    pub pixels: Vec<u32>,
    keys: Vec<u64>,
    look: Option<Arc<Look>>,
    special: BTreeMap<char, Arc<Glyph>>,
    link: Option<Place>,
}

/// What a click or key asks of whoever owns the view.
#[derive(Default, Debug, PartialEq)]
pub struct Asked {
    /// Bytes for the program.
    pub send: Vec<u8>,
    /// Text for the clipboard.
    pub copy: Option<String>,
    /// Paste the clipboard here.
    pub paste: bool,
    /// Open this.
    pub open: Option<String>,
    pub redraw: bool,
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Pointer {
    Down,
    Up,
    Move,
}

fn hash(k: u64, v: u64) -> u64 {
    (k ^ v).wrapping_mul(0x9E37_79B9_7F4A_7C15).rotate_left(29)
}

impl View {
    pub fn new(w: usize, h: usize, look: &Look, glyphs: &mut dyn Glyphs) -> View {
        let mut v = View {
            w,
            h,
            px: look.px,
            cell_w: 8,
            cell_h: 18,
            base: 14,
            pad: 0,
            cols: 80,
            rows: 24,
            back: 0,
            selection: None,
            by: By::Cell,
            anchor: ((0, 0), (0, 0)),
            selecting: false,
            bar: None,
            held: None,
            last_cell: (usize::MAX, 0),
            last_click: (0, (0, 0), 0),
            focused: true,
            phase: true,
            blinks: false,
            pixels: Vec::new(),
            keys: Vec::new(),
            look: None,
            special: BTreeMap::new(),
            link: None,
        };
        v.measure(look, glyphs);
        v
    }

    /// Cells for the window's size and font. True when the number of columns
    /// or rows changed.
    pub fn measure(&mut self, look: &Look, glyphs: &mut dyn Glyphs) -> bool {
        let old = (self.cols, self.rows);
        (self.cell_w, self.cell_h, self.base) = glyphs.cell(self.px, look.line);
        self.pad = look.pad as usize;
        // the scroll bar lives in the right margin
        let right = self.pad.max(9);
        self.cols = (self.w.saturating_sub(self.pad + right) / self.cell_w.max(1)).max(2);
        self.rows = (self.h.saturating_sub(2 * self.pad) / self.cell_h.max(1)).max(1);
        self.keys.clear();
        self.special.clear();
        old != (self.cols, self.rows)
    }

    pub fn resize(&mut self, w: usize, h: usize, look: &Look, glyphs: &mut dyn Glyphs) -> bool {
        (self.w, self.h) = (w, h);
        self.measure(look, glyphs)
    }

    /// Follow new output unless the user is reading further up: then the same
    /// rows stay in view.
    pub fn follow(&mut self, screen: &Screen, first_before: u64) {
        if self.back > 0 {
            self.back = (self.back + screen.first().saturating_sub(first_before) as usize).min(screen.history_len());
        }
    }

    pub fn scroll(&mut self, screen: &Screen, rows: isize) -> bool {
        let to = (self.back as isize).saturating_add(rows).clamp(0, screen.history_len() as isize) as usize;
        core::mem::replace(&mut self.back, to) != to
    }

    pub fn selected(&self) -> bool {
        self.selection.is_some()
    }
    pub fn select_nothing(&mut self) -> bool {
        self.selection.take().is_some()
    }
    pub fn select_all(&mut self, screen: &Screen) {
        let first = screen.first() - screen.history_len() as u64;
        self.selection = Some(((first, 0), (first + screen.total() as u64 - 1, screen.cols() - 1)));
    }
    pub fn selection_text(&self, screen: &Screen) -> Option<String> {
        let (a, b) = self.selection?;
        Some(String::from(screen.text(a, b).trim_end_matches('\n'))).filter(|t| !t.is_empty())
    }

    // --- the pointer --------------------------------------------------------------

    /// The cell under a point (clamped to the screen), and whether the point
    /// is in the right half of it.
    fn cell_at(&self, x: i32, y: i32) -> (usize, usize) {
        let col = (x - self.pad as i32).max(0) as usize / self.cell_w.max(1);
        let row = (y - self.pad as i32).max(0) as usize / self.cell_h.max(1);
        (col.min(self.cols - 1), row.min(self.rows - 1))
    }

    fn place(&self, screen: &Screen, (col, row): (usize, usize)) -> Place {
        (screen.view_first(self.back) + row as u64, col)
    }

    /// The scroll bar's thumb: top and height.
    fn thumb(&self, screen: &Screen) -> Option<(i32, i32)> {
        let past = screen.history_len();
        if past == 0 {
            return None;
        }
        let (total, track) = (past + self.rows, self.h as i32 - 4);
        let size = (track * self.rows as i32 / total as i32).max(24).min(track);
        let top = 2 + ((track - size) as i64 * (past - self.back.min(past)) as i64 / past as i64) as i32;
        Some((top, size))
    }

    /// The pointer in this window. `button`: 0 left, 1 middle, 2 right.
    /// `now` in ms. Shift keeps the pointer from a program that asked for it.
    pub fn pointer(&mut self, screen: &Screen, what: Pointer, button: u8, x: i32, y: i32, mods: u8, now: u64) -> Asked {
        let mut asked = Asked::default();
        let at = self.cell_at(x, y);
        let theirs = screen.mouse != Mouse::Off && mods & vt::SHIFT == 0 && self.back == 0;
        if what == Pointer::Move {
            let moved = core::mem::replace(&mut self.last_cell, at) != at;
            if let Some(take) = self.bar {
                asked.redraw = self.drag_bar(screen, y - take);
            } else if self.selecting {
                asked.redraw = self.grow(screen, at, y);
            } else if let Some(b) = self.held {
                if moved {
                    asked.send = screen.mouse(b, true, true, at.0, at.1, mods);
                }
            } else {
                if theirs && moved {
                    asked.send = screen.mouse(3, false, true, at.0, at.1, mods);
                }
                let place = self.place(screen, at);
                let link = (mods & vt::CTRL != 0 && screen.link_at(place).is_some()).then_some(place);
                asked.redraw = core::mem::replace(&mut self.link, link) != link;
            }
            return asked;
        }
        if what == Pointer::Up {
            self.bar = None;
            if let Some(b) = self.held.take() {
                asked.send = screen.mouse(b, false, false, at.0, at.1, mods);
            }
            if core::mem::take(&mut self.selecting) && self.by == By::Cell && self.selection.is_some_and(|(a, b)| a == b) {
                self.selection = None;
                asked.redraw = true;
            }
            return asked;
        }
        self.last_cell = at;
        if button == 0 && x >= self.w as i32 - 9 {
            if let Some((top, size)) = self.thumb(screen) {
                // on the thumb: hold it there; beside it: its middle comes here
                let take = if y >= top && y < top + size { y - top } else { size / 2 };
                self.bar = Some(take);
                asked.redraw = self.drag_bar(screen, y - take);
                return asked;
            }
        }
        let place = self.place(screen, at);
        if button == 0 && mods & vt::CTRL != 0 {
            if let Some(url) = screen.link_at(place) {
                asked.open = Some(String::from(url));
                return asked;
            }
        }
        if theirs {
            self.held = Some(button);
            asked.send = screen.mouse(button, true, false, at.0, at.1, mods);
            return asked;
        }
        match button {
            0 => {
                let again = now.saturating_sub(self.last_click.0) < 500 && self.last_click.1 == place;
                let count = if again { self.last_click.2 % 3 + 1 } else { 1 };
                self.last_click = (now, place, count);
                self.selecting = true;
                asked.redraw = true;
                if mods & vt::SHIFT != 0 && self.selection.is_some() {
                    self.grow(screen, at, y);
                    return asked;
                }
                self.by = [By::Cell, By::Word, By::Line][count as usize - 1];
                self.anchor = self.whole(screen, place);
                self.selection = Some(self.anchor);
            }
            // As in Windows Terminal: with a selection copy it, else paste.
            2 => match self.selection_text(screen) {
                Some(text) => {
                    asked.copy = Some(text);
                    self.selection = None;
                    asked.redraw = true;
                }
                None => asked.paste = true,
            },
            _ => {}
        }
        asked
    }

    /// The word or line a place is in, or only the place.
    fn whole(&self, screen: &Screen, p: Place) -> (Place, Place) {
        match self.by {
            By::Cell => (p, p),
            By::Word => screen.word(p).map_or((p, p), |(n, a, b)| ((n, a), (n, b))),
            By::Line => ((p.0, 0), (p.0, self.cols - 1)),
        }
    }

    fn grow(&mut self, screen: &Screen, at: (usize, usize), y: i32) -> bool {
        // Past the edge: scroll.
        if y < 0 {
            self.scroll(screen, 1);
        } else if y >= self.h as i32 {
            self.scroll(screen, -1);
        }
        let (a, b) = self.whole(screen, self.place(screen, at));
        let new = if a < self.anchor.0 { (self.anchor.1, a) } else { (self.anchor.0, b.max(self.anchor.1)) };
        core::mem::replace(&mut self.selection, Some(new)) != Some(new) || y < 0 || y >= self.h as i32
    }

    fn drag_bar(&mut self, screen: &Screen, top: i32) -> bool {
        let Some((_, size)) = self.thumb(screen) else { return false };
        let room = (self.h as i32 - 4 - size).max(1);
        let past = screen.history_len();
        let to = past - ((top - 2).clamp(0, room) as i64 * past as i64 / room as i64) as usize;
        core::mem::replace(&mut self.back, to) != to
    }

    /// The wheel, `notches` > 0 = back: to the program, as arrow keys on the
    /// alternate screen, or through the history. A notch is three rows.
    pub fn wheel(&mut self, screen: &Screen, notches: i32, x: i32, y: i32, mods: u8) -> Asked {
        self.scroll_rows(screen, notches.clamp(-20, 20) * 3, 3, x, y, mods)
    }

    /// The same by rows (fingers); a program with the mouse on hears of every
    /// `per` rows as a turn of the wheel.
    pub fn scroll_rows(&mut self, screen: &Screen, rows: i32, per: usize, x: i32, y: i32, mods: u8) -> Asked {
        let mut asked = Asked::default();
        let up = rows > 0;
        let n = (rows.unsigned_abs() as usize).div_ceil(per);
        if screen.mouse != Mouse::Off && mods & vt::SHIFT == 0 {
            let at = self.cell_at(x, y);
            for _ in 0..n {
                asked.send.extend(screen.mouse(if up { 64 } else { 65 }, true, false, at.0, at.1, mods));
            }
        } else if screen.is_alternate() {
            for _ in 0..rows.unsigned_abs() {
                asked.send.extend(screen.key(if up { vt::Key::Up } else { vt::Key::Down }, 0));
            }
        } else {
            asked.redraw = self.scroll(screen, rows as isize);
        }
        asked
    }

    // --- drawing ------------------------------------------------------------------

    /// Whether anything on the screen blinks (then `phase` matters).
    pub fn blinks(&self) -> bool {
        self.blinks
    }

    /// Draw what changed. True when something did.
    pub fn paint(&mut self, screen: &Screen, look: &Arc<Look>, glyphs: &mut dyn Glyphs) -> bool {
        if self.pixels.len() != self.w * self.h || self.look.as_deref() != Some(&**look) {
            self.pixels.clear();
            self.pixels.resize(self.w * self.h, 0);
            self.keys.clear();
            self.look = Some(look.clone());
        }
        let look = look.clone();
        let colors = Colors::new(screen, &look);
        let mut any = false;
        let margins = hash(colors.back as u64, colors.clear as u64);
        if self.keys.is_empty() {
            self.keys = alloc::vec![0; self.rows + 2];
        }
        if core::mem::replace(&mut self.keys[self.rows], margins) != margins {
            self.pixels.fill(colors.back | colors.clear);
            self.keys[..self.rows].fill(0);
            self.keys[self.rows + 1] = 0;
            any = true;
        }
        let mut blinks = false;
        for r in 0..self.rows {
            let Some(row) = screen.view(self.back, r) else { continue };
            let n = screen.view_first(self.back) + r as u64;
            let cursor = self.cursor_in(screen, &look, r, &mut blinks);
            let chosen = self.chosen(n);
            let key = self.row_key(row, &colors, cursor, chosen, n, &mut blinks);
            if core::mem::replace(&mut self.keys[r], key) != key {
                self.row(row, r, &colors, cursor, chosen, n, glyphs);
                any = true;
            }
        }
        self.blinks = blinks;
        any | self.paint_bar(screen, &colors)
    }

    /// Column and shape of the cursor when it is in row `r` of the view.
    fn cursor_in(&self, screen: &Screen, look: &Look, r: usize, blinks: &mut bool) -> Option<(usize, u8)> {
        let (row, col) = screen.cursor();
        if !screen.visible || row + self.back != r {
            return None;
        }
        if !self.focused {
            return Some((col, 3));
        }
        // the user's shape, unless the program chose one
        let shape = if screen.shape == Shape::Bar { look.shape } else { screen.shape };
        if screen.blinking && look.blink {
            *blinks = true;
            if !self.phase {
                return None;
            }
        }
        Some((col, shape as u8))
    }

    /// Columns of row `n` that are selected.
    fn chosen(&self, n: u64) -> Option<(usize, usize)> {
        let (a, b) = self.selection?;
        let (a, b) = if a <= b { (a, b) } else { (b, a) };
        if n < a.0 || n > b.0 || self.selecting && a == b && self.by == By::Cell {
            return None;
        }
        Some((if n == a.0 { a.1 } else { 0 }, if n == b.0 { b.1 + 1 } else { self.cols }))
    }

    fn row_key(&self, row: &Row, colors: &Colors, cursor: Option<(usize, u8)>, chosen: Option<(usize, usize)>, n: u64, blinks: &mut bool) -> u64 {
        let mut k = 1u64;
        for c in row.cells.iter().take(self.cols) {
            let (a, b) = (c.raw(), c.bg.0);
            k = hash(k, (a as u64) << 32 | c.fg.0 as u64);
            if b != 0 {
                k = hash(k, b as u64);
            }
            if a & vt::BLINK != 0 {
                *blinks = true;
                k = hash(k, self.phase as u64 + 2);
            }
        }
        for &(c, m) in row.marks() {
            k = hash(k, (c as u64) << 32 | m as u64);
        }
        for s in row.strips() {
            k = hash(k, (s.px.as_ptr() as u64) ^ (s.col as u64) << 48);
            k = hash(k, s.px.iter().step_by(97).fold(0, |k, p| hash(k, *p as u64)));
        }
        if let Some((c, s)) = cursor {
            k = hash(k, (c as u64) << 8 | s as u64 | 1 << 40);
        }
        if let Some((a, b)) = chosen {
            k = hash(k, (a as u64) << 20 | b as u64 | 1 << 41);
        }
        if row.link_at(0).is_some() || row.cells.iter().enumerate().any(|(c, _)| row.link_at(c).is_some()) {
            let l = self.link.filter(|l| l.0 == n).and_then(|l| row.link_at(l.1));
            k = hash(k, l.map_or(7, |l| l as u64 + 100));
        }
        hash(k, colors.key) | 1
    }

    #[allow(clippy::too_many_arguments)]
    fn row(&mut self, row: &Row, r: usize, colors: &Colors, cursor: Option<(usize, u8)>, chosen: Option<(usize, usize)>, n: u64, glyphs: &mut dyn Glyphs) {
        let (cw, ch) = (self.cell_w, self.cell_h);
        let (left, top) = (self.pad, self.pad + r * ch);
        if top + ch > self.h {
            return;
        }
        let right = (left + self.cols * cw).min(self.w);
        for y in top..top + ch {
            self.pixels[y * self.w + left..y * self.w + right].fill(colors.back | colors.clear);
        }
        let cells = &row.cells[..row.cells.len().min(self.cols)];
        let blank = Cell::default();
        let shown = |c: usize| cells.get(c).unwrap_or(&blank);
        let hover = self.link.filter(|l| l.0 == n).and_then(|l| row.link_at(l.1));
        // backgrounds, as runs
        let back_of = |c: usize| {
            let (_, back) = colors.of(shown(c));
            match chosen {
                Some((a, b)) if c >= a && c < b => Some(colors.selection),
                _ => back,
            }
        };
        let mut c = 0;
        while c < self.cols {
            let b = back_of(c);
            let mut e = c + 1;
            while e < self.cols && back_of(e) == b {
                e += 1;
            }
            if let Some(b) = b {
                self.fill(left + c * cw, top, (e - c) * cw, ch, b);
            }
            c = e;
        }
        for s in row.strips() {
            self.strip(s, left, top);
        }
        let block = matches!(cursor, Some((_, 1)));
        if let Some((c, 1)) = cursor {
            let wide = shown(c).has(vt::WIDE) as usize + 1;
            self.fill(left + c * cw, top, wide * cw, ch, colors.cursor);
        }
        let line = termglyph::stroke(cw);
        let clip = (left, top, right, top + ch);
        for (c, cell) in cells.iter().enumerate() {
            if cell.has(vt::SPACER) || cell.has(vt::BLINK) && !self.phase {
                continue;
            }
            let x = left + c * cw;
            let (mut front, back) = colors.of(cell);
            if let Some(b) = back.filter(|&b| b != front && cell.fg.as_rgb().is_none() && !matches!(cell.ch(), '\u{2500}'..='\u{28FF}')) {
                // a scheme's own colours, one on the other: legible. (The same colour
                // twice hides text on purpose, and an exact colour is a picture's.)
                let (f, b) = (luma(front) as i32, luma(b) as i32);
                if (f - b).abs() < 70 {
                    front = if b > 120 { 0x10_1010 } else { 0xFF_FFFF };
                }
            }
            if block && cursor.is_some_and(|k| k.0 == c) {
                front = back.unwrap_or(colors.back);
            } else if chosen.is_some_and(|(a, b)| c >= a && c < b) {
                // readable on the selection's colour
                let (f, s) = (luma(front) as i32, luma(colors.selection) as i32);
                if (f - s).abs() < 60 {
                    front = if s > 128 { 0 } else { 0xFF_FFFF };
                }
            }
            let wide = cell.has(vt::WIDE) as usize + 1;
            let ch_ = cell.ch();
            if ch_ != ' ' && !cell.has(vt::HIDDEN) {
                self.glyph(ch_, x, top, wide, cell, front, clip, glyphs);
                for &(_, m) in row.marks().iter().filter(|m| m.0 as usize == c) {
                    if let Some(g) = glyphs.get(m, self.px, cell.has(vt::BOLD), wide) {
                        // a mark's own advance is nothing: it hangs over the cell
                        let x = x as i32 + if g.left < 0 { cw as i32 } else { 0 };
                        self.draw(&g, x, top as i32 + self.base, front, false, clip);
                    }
                }
            }
            let link = row.link_at(c);
            if cell.has(vt::UNDERLINE) || link.is_some() {
                let y = (top as i32 + self.base + 1 + line as i32).min((top + ch - line) as i32) as usize;
                if cell.has(vt::UNDERLINE2) {
                    self.fill(x, (y - line - 1).max(top), wide * cw, line, front);
                    self.fill(x, (y + 1).min(top + ch - line), wide * cw, line, front);
                } else if link.is_some() && hover != link && !cell.has(vt::UNDERLINE) {
                    for k in (0..wide * cw).step_by(3) {
                        self.fill(x + k, y, 1, line, front);
                    }
                } else {
                    self.fill(x, y, wide * cw, line, front);
                }
            }
            if cell.has(vt::STRIKE) {
                let y = (top as i32 + self.base - self.px as i32 * 3 / 10).max(top as i32) as usize;
                self.fill(x, y, wide * cw, line, front);
            }
        }
        if let Some((c, s)) = cursor.filter(|k| k.1 != 1) {
            let (x, w) = (left + c * cw, (shown(c).has(vt::WIDE) as usize + 1) * cw);
            let t = (line + 1).max(2);
            match s {
                0 => self.fill(x, top, t, ch, colors.cursor),
                2 => self.fill(x, top + ch - t, w, t, colors.cursor),
                _ => {
                    self.fill(x, top, w, 1, colors.cursor);
                    self.fill(x, top + ch - 1, w, 1, colors.cursor);
                    self.fill(x, top, 1, ch, colors.cursor);
                    self.fill(x + w - 1, top, 1, ch, colors.cursor);
                }
            }
        }
    }

    #[allow(clippy::too_many_arguments)]
    fn glyph(&mut self, c: char, x: usize, top: usize, wide: usize, cell: &Cell, front: u32, clip: (usize, usize, usize, usize), glyphs: &mut dyn Glyphs) {
        let (cw, ch) = (self.cell_w, self.cell_h);
        let own = match self.special.get(&c) {
            // two cells wide it is an emoji, which a font has
            _ if wide > 1 && matches!(c, '\u{2722}'..='\u{273D}') => None,
            Some(g) => Some(g.clone()),
            None => termglyph::draw(c, cw, ch).map(|cov| {
                let g = Arc::new(Glyph { w: cw, h: ch, cov, ..Glyph::default() });
                self.special.insert(c, g.clone());
                g
            }),
        };
        if let Some(g) = own {
            return self.draw(&g, x as i32, top as i32, front, false, clip);
        }
        match glyphs.get(c, self.px, cell.has(vt::BOLD), wide) {
            Some(g) if g.cov.is_empty() && !g.px.is_empty() => {
                // a picture: in the middle of its cells
                let x = x as i32 + ((wide * cw) as i32 - g.w as i32) / 2;
                self.draw(&g, x, top as i32 + (ch as i32 - g.h as i32) / 2, front, false, clip)
            }
            Some(g) => self.draw(&g, x as i32, top as i32 + self.base, front, cell.has(vt::ITALIC), clip),
            None if termglyph::like(c).is_some_and(|l| glyphs.get(l, self.px, false, wide).is_some()) => {
                let same = termglyph::like(c).unwrap_or(c);
                self.glyph(same, x, top, wide, cell, front, clip, glyphs)
            }
            None if !c.is_whitespace() => {
                // no font has it: a frame
                let (x, y, w, h) = (x + 1, top + ch / 5, wide * cw - 2, ch * 3 / 5);
                let f = mix(self.pixels[top * self.w + x] & 0xFF_FFFF, front, 128);
                self.fill(x, y, w, 1, f);
                self.fill(x, y + h - 1, w, 1, f);
                self.fill(x, y, 1, h, f);
                self.fill(x + w - 1, y, 1, h, f);
            }
            None => {}
        }
    }

    fn fill(&mut self, x: usize, y: usize, w: usize, h: usize, c: u32) {
        let (x1, y1) = ((x + w).min(self.w), (y + h).min(self.h));
        for y in y..y1 {
            if x < x1 {
                self.pixels[y * self.w + x..y * self.w + x1].fill(c);
            }
        }
    }

    /// A glyph with its pen at (x, y); slanted when it stands in for an italic.
    fn draw(&mut self, g: &Glyph, x: i32, y: i32, front: u32, slant: bool, clip: (usize, usize, usize, usize)) {
        let (x0, y0) = (x + g.left, y - g.top);
        for r in 0..g.h as i32 {
            let py = y0 + r;
            if py < clip.1 as i32 || py >= clip.3 as i32 {
                continue;
            }
            // 12 degrees, about the middle of the small letters
            let lean = if slant { (g.top - r - self.px as i32 / 4) * 7 / 32 } else { 0 };
            let line = py as usize * self.w;
            for i in 0..g.w {
                let px = x0 + lean + i as i32;
                if px < clip.0 as i32 || px >= clip.2 as i32 {
                    continue;
                }
                let at = r as usize * g.w + i;
                let (a, c) = if g.cov.is_empty() { (g.px[at] >> 24, g.px[at]) } else { (g.cov[at] as u32, front) };
                if a == 0 {
                    continue;
                }
                let p = &mut self.pixels[line + px as usize];
                let a = a + (a >> 7);
                *p = mix(*p & 0xFF_FFFF, c, a) | ((*p >> 24) * (256 - a) >> 8) << 24;
            }
        }
    }

    fn strip(&mut self, s: &vt::Strip, left: usize, top: usize) {
        let (cw, ch) = (self.cell_w, self.cell_h);
        let (sw, sh, w) = (s.cell_w as usize, s.cell_h as usize, s.w as usize);
        let x0 = left + s.col as usize * cw;
        let shown = (w * cw).div_ceil(sw).min((left + self.cols * cw).saturating_sub(x0));
        for y in 0..ch {
            let from = &s.px[y * sh / ch * w..];
            let to = (top + y) * self.w + x0;
            for x in 0..shown {
                let c = from[(x * sw / cw).min(w - 1)];
                if c >> 24 != 0 {
                    self.pixels[to + x] = c & 0xFF_FFFF;
                }
            }
        }
    }

    fn paint_bar(&mut self, screen: &Screen, colors: &Colors) -> bool {
        let thumb = self.thumb(screen);
        let key = hash(thumb.map_or(5, |(a, b)| (a as u64) << 32 | b as u64), (self.back > 0 || self.bar.is_some()) as u64) | 1;
        if core::mem::replace(&mut self.keys[self.rows + 1], key) == key {
            return false;
        }
        let x = self.w.saturating_sub(7);
        self.fill(x, 0, 7, self.h, colors.back | colors.clear);
        if let Some((top, size)) = thumb {
            let c = mix(colors.back, colors.front, if self.back > 0 || self.bar.is_some() { 150 } else { 60 });
            self.fill(x + 2, top as usize, 3, size as usize, c);
        }
        true
    }
}

/// A screen's colours: the scheme's, and what the program changed.
struct Colors {
    front: u32,
    back: u32,
    cursor: u32,
    selection: u32,
    table: [u32; 256],
    bright: bool,
    /// The see-through part of the background, in bits 24..32.
    clear: u32,
    key: u64,
}

impl Colors {
    fn new(screen: &Screen, look: &Look) -> Colors {
        let s = &look.scheme;
        let mut table = [0; 256];
        for (i, c) in table.iter_mut().enumerate() {
            *c = if i < 16 { s.colors[i] } else { vt::palette(i as u8) };
        }
        let mut key = 3;
        for &(i, c) in &screen.palette {
            table[i as usize] = c;
            key = hash(key, (i as u64) << 32 | c as u64);
        }
        let (front, back) = (screen.front.unwrap_or(s.front), screen.back.unwrap_or(s.back));
        key = hash(hash(key, front as u64), back as u64);
        Colors {
            front,
            back,
            cursor: s.cursor,
            selection: s.selection,
            table,
            bright: look.bright,
            clear: ((100 - look.opacity.min(100)) * 255 / 100) << 24,
            key,
        }
    }

    /// Text colour, and the background unless it is the default.
    fn of(&self, cell: &Cell) -> (u32, Option<u32>) {
        let one = |c: Color| c.as_rgb().or_else(|| c.as_index().map(|i| self.table[i as usize]));
        let front = match cell.fg.as_index() {
            Some(i @ 0..=7) if self.bright && cell.has(vt::BOLD) => self.table[i as usize + 8],
            _ => one(cell.fg).unwrap_or(self.front),
        };
        let back = one(cell.bg);
        let (mut f, b) = if cell.has(vt::INVERSE) { (back.unwrap_or(self.back), Some(front)) } else { (front, back) };
        if cell.has(vt::DIM) {
            f = mix(f, b.unwrap_or(self.back), 110);
        }
        (f, b)
    }
}
