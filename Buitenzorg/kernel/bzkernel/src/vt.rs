//! The screen of a terminal: what a program writes, escape sequences and all,
//! becomes a grid of cells ([`Screen`]).
//!
//! Generic code without a `crate::` reference: a PC test includes this file by
//! path (`tools/vttest`), the kernel puts a [`Screen`] behind every terminal
//! (`tty.rs`) and draws it (`termdraw.rs`).
//!
//! What is understood is what xterm and Windows Terminal understand:
//!
//! * SGR: bold, dim, italic, underline (also double / curly), blink, inverse,
//!   hidden, strikethrough; 16, 256 and 24-bit colours, `;` or `:` between;
//! * cursor moves, erasing, inserting and deleting lines and characters, the
//!   scroll region, tab stops, save / restore, the alternate screen;
//! * modes: autowrap, origin, insert, cursor keys, bracketed paste, mouse
//!   reports (X10, button, drag, any; SGR), focus, synchronized output;
//! * OSC: title, folder, hyperlinks, colours asked and set, the clipboard;
//! * Sixel pictures (DCS q), DEC line drawing, REP;
//! * characters two cells wide, and marks that combine with the one before.
//!
//! **Lines remember that they were wrapped**, so [`Screen::resize`] lays the
//! whole history out again at the new width, and more of it shows in a taller
//! window.

use alloc::boxed::Box;
use alloc::collections::VecDeque;
use alloc::string::String;
use alloc::vec::Vec;

// --- cells -------------------------------------------------------------------

/// Bits of [`Cell`] above the character.
pub const BOLD: u32 = 1 << 21;
pub const DIM: u32 = 1 << 22;
pub const ITALIC: u32 = 1 << 23;
pub const UNDERLINE: u32 = 1 << 24;
/// With [`UNDERLINE`]: double or curly.
pub const UNDERLINE2: u32 = 1 << 25;
pub const BLINK: u32 = 1 << 26;
pub const INVERSE: u32 = 1 << 27;
pub const HIDDEN: u32 = 1 << 28;
pub const STRIKE: u32 = 1 << 29;
/// The first of two cells of a wide character.
pub const WIDE: u32 = 1 << 30;
/// The second one; alone, the place at the end of a row where a wide character
/// did not fit.
pub const SPACER: u32 = 1 << 31;
const CHAR: u32 = (1 << 21) - 1;
const STYLE: u32 = !(CHAR | WIDE | SPACER);

/// A colour: the default, a palette index, or red green blue.
#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub struct Color(pub u32);

impl Color {
    pub const DEFAULT: Color = Color(0);
    pub const fn index(i: u8) -> Color {
        Color(1 << 24 | i as u32)
    }
    pub const fn rgb(r: u8, g: u8, b: u8) -> Color {
        Color(2 << 24 | (r as u32) << 16 | (g as u32) << 8 | b as u32)
    }
    /// The palette index, if it is one.
    pub fn as_index(self) -> Option<u8> {
        (self.0 >> 24 == 1).then_some(self.0 as u8)
    }
    /// 0xRRGGBB, if it is one.
    pub fn as_rgb(self) -> Option<u32> {
        (self.0 >> 24 == 2).then_some(self.0 & 0xFF_FFFF)
    }
}

/// One cell: a character, its style bits and two colours.
#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub struct Cell {
    bits: u32,
    pub fg: Color,
    pub bg: Color,
}

impl Cell {
    fn blank(bg: Color) -> Cell {
        Cell { bits: 0, fg: Color::DEFAULT, bg }
    }
    pub fn ch(&self) -> char {
        match self.bits & CHAR {
            0 => ' ',
            c => char::from_u32(c).unwrap_or(' '),
        }
    }
    pub fn has(&self, flag: u32) -> bool {
        self.bits & flag != 0
    }
    /// The character and every flag.
    pub fn raw(&self) -> u32 {
        self.bits
    }
    pub fn style(&self) -> u32 {
        self.bits & STYLE
    }
    /// Nothing was written here, and nothing shows.
    pub fn is_blank(&self) -> bool {
        self.bits & !BOLD & !DIM & !ITALIC == 0 && self.bg == Color::DEFAULT
    }
}

/// A strip of a picture, as high as a row.
#[derive(Clone, Debug, Default)]
pub struct Strip {
    /// The cell it starts in, and the size of a cell when it was made.
    pub col: u16,
    pub cell_w: u16,
    pub cell_h: u16,
    /// Pixels a row.
    pub w: u16,
    /// 0xAARRGGBB, `w * cell_h` of them; alpha 0 shows the cell.
    pub px: Vec<u32>,
}

/// What few rows have.
#[derive(Clone, Debug, Default)]
struct Extra {
    /// Hyperlinks: from, up to, index into [`Screen::links`].
    links: Vec<(u16, u16, u16)>,
    /// Marks that combine with the character of a cell.
    marks: Vec<(u16, char)>,
    strips: Vec<Strip>,
}

#[derive(Clone, Debug, Default)]
pub struct Row {
    /// On the screen as many as there are columns; in the history without the
    /// blanks at the end.
    pub cells: Vec<Cell>,
    /// The line goes on in the next row.
    pub wrapped: bool,
    extra: Option<Box<Extra>>,
}

impl Row {
    fn new(cols: usize, bg: Color) -> Row {
        Row { cells: alloc::vec![Cell::blank(bg); cols], wrapped: false, extra: None }
    }
    fn extra(&mut self) -> &mut Extra {
        self.extra.get_or_insert_with(Default::default)
    }
    pub fn strips(&self) -> &[Strip] {
        self.extra.as_ref().map_or(&[], |e| &e.strips)
    }
    pub fn marks(&self) -> &[(u16, char)] {
        self.extra.as_ref().map_or(&[], |e| &e.marks)
    }
    pub fn link_at(&self, col: usize) -> Option<u16> {
        let e = self.extra.as_ref()?;
        e.links.iter().find(|(a, b, _)| (*a as usize) <= col && col < *b as usize).map(|(_, _, l)| *l)
    }
    /// Cells up to the last one that shows something.
    pub fn used(&self) -> usize {
        self.cells.iter().rposition(|c| !c.is_blank()).map_or(0, |i| i + 1)
    }
    fn has_picture(&self) -> bool {
        !self.strips().is_empty()
    }
    /// Cells from..to get something else: what hung on them goes.
    fn clear_extra(&mut self, from: usize, to: usize) {
        let Some(e) = self.extra.as_mut() else { return };
        let (from16, to16) = (from as u16, to.min(u16::MAX as usize) as u16);
        e.marks.retain(|(c, _)| *c < from16 || *c >= to16);
        if e.links.iter().any(|(a, b, _)| *a < to16 && *b > from16) {
            let mut left = Vec::with_capacity(e.links.len() + 1);
            for &(a, b, l) in &e.links {
                if a < from16.min(b) {
                    left.push((a, b.min(from16), l));
                }
                if b > to16.max(a) {
                    left.push((a.max(to16), b, l));
                }
            }
            e.links = left;
        }
        for s in &mut e.strips {
            let (cw, w) = (s.cell_w as usize, s.w as usize);
            let x0 = from.saturating_sub(s.col as usize).saturating_mul(cw).min(w);
            let x1 = to.saturating_sub(s.col as usize).saturating_mul(cw).min(w);
            if x0 < x1 {
                for line in s.px.chunks_mut(w) {
                    line[x0..x1].fill(0);
                }
            }
        }
        e.strips.retain(|s| s.px.iter().any(|p| p >> 24 != 0));
        if e.links.is_empty() && e.marks.is_empty() && e.strips.is_empty() {
            self.extra = None;
        }
    }
    /// For the history: without the blanks at the end.
    fn packed(mut self) -> Row {
        if !self.wrapped {
            let n = self.used();
            self.cells.truncate(n);
        }
        self.cells.shrink_to_fit();
        self
    }
    fn widen(&mut self, cols: usize) {
        let blank = Cell::blank(Color::DEFAULT);
        self.cells.resize(cols, if self.wrapped { Cell { bits: SPACER, ..blank } } else { blank });
    }
    /// Without the places at the end where a wide character did not fit.
    fn close(&mut self) {
        while let [.., before, last] = self.cells[..] {
            if !last.has(SPACER) || before.has(WIDE) {
                break;
            }
            self.cells.pop();
        }
    }
    /// Halves of wide characters that lost the other half become blank.
    fn mend(&mut self) {
        for i in 0..self.cells.len() {
            let c = self.cells[i];
            let alone = c.has(WIDE) && !self.cells.get(i + 1).is_some_and(|n| n.has(SPACER)) || c.has(SPACER) && (i == 0 || !self.cells[i - 1].has(WIDE));
            if alone {
                self.cells[i] = Cell::blank(c.bg);
            }
        }
    }
}

/// How many cells a character takes: 0, 1 or 2.
pub fn width(c: char) -> usize {
    if (c as u32) < 0x300 {
        return 1;
    }
    unicode_width::UnicodeWidthChar::width(c).unwrap_or(0).min(2)
}

// --- the screen --------------------------------------------------------------

/// Mouse reports a program asked for.
#[derive(Clone, Copy, PartialEq, Eq, Debug, PartialOrd)]
pub enum Mouse {
    Off,
    /// Presses only (X10).
    Press,
    /// Presses and releases.
    Buttons,
    /// And moves while a button is down.
    Drag,
    /// And every move.
    Any,
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Shape {
    Bar = 0,
    Block = 1,
    Underline = 2,
}

#[derive(Clone, Copy, Debug, PartialEq)]
struct Pen {
    row: usize,
    col: usize,
    /// The last column was written: the next character goes to the next row.
    full: bool,
    style: u32,
    fg: Color,
    bg: Color,
    origin: bool,
    /// G0 and G1 are DEC line drawing; which of them is in use.
    lines: [bool; 2],
    shift: usize,
}

const PEN: Pen = Pen { row: 0, col: 0, full: false, style: 0, fg: Color::DEFAULT, bg: Color::DEFAULT, origin: false, lines: [false; 2], shift: 0 };

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum State {
    Ground,
    Escape,
    /// After `ESC` and an intermediate byte.
    EscapeMore(u8),
    Csi,
    Osc,
    Dcs,
    /// The body of a DCS: a picture, or nothing we know.
    Sixel,
    Skip,
    /// `ESC` inside a string: `\` ends it.
    StringEnd(bool),
}

const MAX_PARAMS: usize = 32;
/// Longest OSC string kept.
const MAX_OSC: usize = 64 * 1024;
/// Pictures: pixels of one, and rows of the history that may hold them.
const MAX_PIXELS: usize = 4 << 20;

pub struct Screen {
    cols: usize,
    rows: usize,
    grid: Vec<Row>,
    /// The main screen while the alternate one shows.
    behind: Option<(Vec<Row>, Pen, Pen)>,
    history: VecDeque<Row>,
    limit: usize,
    /// How many rows left the history for good: `dropped + history.len()` is
    /// the number of the screen's first row, whatever scrolls.
    dropped: u64,
    pen: Pen,
    saved: Pen,
    top: usize,
    bottom: usize,
    tabs: Vec<bool>,
    // modes
    wrap: bool,
    insert: bool,
    /// A line feed goes to the start of the line too.
    pub newline: bool,
    pub app_cursor: bool,
    pub paste: bool,
    pub mouse: Mouse,
    pub mouse_sgr: bool,
    pub focus: bool,
    pub visible: bool,
    pub shape: Shape,
    pub blinking: bool,
    /// Between `?2026h` and `l`: do not draw yet.
    pub sync: bool,
    // strings
    pub title: String,
    pub links: Vec<String>,
    link: u16,
    /// Palette entries a program changed.
    pub palette: Vec<(u8, u32)>,
    pub front: Option<u32>,
    pub back: Option<u32>,
    /// What the colours are when nothing was changed, for a program that asks:
    /// text and background, and the first sixteen.
    pub theme: [u32; 2],
    pub colors: [u32; 16],
    // for whoever holds the screen
    /// Answers to the program: they are its input.
    pub reply: Vec<u8>,
    pub bells: u32,
    /// Text a program put on the clipboard.
    pub copied: Option<String>,
    /// Changes with whatever shows.
    pub generation: u64,
    /// A cell in pixels, for pictures and size reports.
    pub cell: (usize, usize),
    /// A row and column that keep their place in the text when it scrolls or
    /// is laid out again (the start of the line being edited).
    mark: Option<(u64, usize)>,
    // parser
    state: State,
    params: [u32; MAX_PARAMS],
    /// `:` came before this parameter.
    joined: [bool; MAX_PARAMS],
    count: usize,
    private: u8,
    middle: u8,
    osc: Vec<u8>,
    utf: [u8; 4],
    utf_len: usize,
    last: char,
    sixel: Option<Box<Sixel>>,
}

impl Screen {
    pub fn new(cols: usize, rows: usize, limit: usize) -> Screen {
        let (cols, rows) = (cols.clamp(2, 1000), rows.clamp(1, 500));
        Screen {
            cols,
            rows,
            grid: (0..rows).map(|_| Row::new(cols, Color::DEFAULT)).collect(),
            behind: None,
            history: VecDeque::new(),
            limit,
            dropped: 0,
            pen: PEN,
            saved: PEN,
            top: 0,
            bottom: rows,
            tabs: tab_stops(cols),
            wrap: true,
            insert: false,
            newline: true,
            app_cursor: false,
            paste: false,
            mouse: Mouse::Off,
            mouse_sgr: false,
            focus: false,
            visible: true,
            shape: Shape::Bar,
            blinking: true,
            sync: false,
            title: String::new(),
            links: Vec::new(),
            link: 0,
            palette: Vec::new(),
            front: None,
            back: None,
            theme: [0xD8E2DA, 0x101512],
            colors: [0; 16],
            reply: Vec::new(),
            bells: 0,
            copied: None,
            generation: 1,
            cell: (8, 18),
            mark: None,
            state: State::Ground,
            params: [0; MAX_PARAMS],
            joined: [false; MAX_PARAMS],
            count: 0,
            private: 0,
            middle: 0,
            osc: Vec::new(),
            utf: [0; 4],
            utf_len: 0,
            last: ' ',
            sixel: None,
        }
    }

    pub fn cols(&self) -> usize {
        self.cols
    }
    pub fn rows(&self) -> usize {
        self.rows
    }
    /// Row and column of the cursor.
    pub fn cursor(&self) -> (usize, usize) {
        (self.pen.row, self.pen.col)
    }
    pub fn is_alternate(&self) -> bool {
        self.behind.is_some()
    }
    pub fn history_len(&self) -> usize {
        if self.behind.is_some() { 0 } else { self.history.len() }
    }
    /// Rows down to the last one in use, the history included.
    pub fn total(&self) -> usize {
        self.history_len() + self.rows
    }
    /// The number of the screen's first row, counted from the beginning.
    pub fn first(&self) -> u64 {
        self.dropped + self.history.len() as u64
    }
    /// Row `r` of a view `back` rows up in the history.
    pub fn view(&self, back: usize, r: usize) -> Option<&Row> {
        let at = (self.history_len() + r).checked_sub(back.min(self.history_len()))?;
        match at.checked_sub(self.history_len()) {
            None => self.history.get(at),
            Some(r) => self.grid.get(r),
        }
    }
    /// The number of the first row of that view.
    pub fn view_first(&self, back: usize) -> u64 {
        self.first() - back.min(self.history_len()) as u64
    }
    fn numbered(&self, n: u64) -> Option<&Row> {
        let at = n.checked_sub(self.dropped)? as usize;
        match at.checked_sub(self.history.len()) {
            None => self.history.get(at),
            Some(r) => self.grid.get(r),
        }
    }

    /// Row `r` of the screen as text.
    pub fn line(&self, r: usize) -> String {
        self.grid.get(r).map(row_text).unwrap_or_default()
    }

    /// Text between two places (row number, column), both included; lines that
    /// were only wrapped come out whole.
    pub fn text(&self, from: (u64, usize), to: (u64, usize)) -> String {
        let (from, to) = if from <= to { (from, to) } else { (to, from) };
        let mut out = String::new();
        let mut n = from.0.max(self.dropped);
        while n <= to.0 {
            let Some(row) = self.numbered(n) else { break };
            let a = if n == from.0 { from.1 } else { 0 };
            let b = if n == to.0 { (to.1 + 1).min(row.cells.len()) } else { row.cells.len() };
            let end = if row.wrapped { b } else { b.min(row.used()) };
            let marks = row.marks();
            for c in a.min(end)..end {
                let cell = &row.cells[c];
                if !cell.has(SPACER) {
                    out.push(cell.ch());
                    out.extend(marks.iter().filter(|(m, _)| *m as usize == c).map(|(_, x)| *x));
                }
            }
            if n < to.0 && !row.wrapped {
                out.push('\n');
            }
            n += 1;
        }
        out
    }

    /// The word around a place, as (row, from, to).
    pub fn word(&self, at: (u64, usize)) -> Option<(u64, usize, usize)> {
        let row = self.numbered(at.0)?;
        let part = |c: usize| row.cells.get(c).is_some_and(|x| !x.is_blank() && !" \t\"'`()[]{}<>|,;│".contains(x.ch()));
        if !part(at.1) {
            return Some((at.0, at.1, at.1));
        }
        let a = (0..at.1).rev().take_while(|&c| part(c)).last().unwrap_or(at.1);
        let b = (at.1..row.cells.len()).take_while(|&c| part(c)).last().unwrap_or(at.1);
        Some((at.0, a, b))
    }

    pub fn link_at(&self, at: (u64, usize)) -> Option<&str> {
        let l = self.numbered(at.0)?.link_at(at.1)?;
        self.links.get(l as usize).map(|s| s.as_str())
    }

    // --- the line being edited ------------------------------------------------

    /// Remember where the cursor is.
    pub fn set_mark(&mut self) {
        self.mark = Some((self.first() + self.pen.row as u64, self.pen.col));
    }
    /// Back to the mark; everything after it is erased.
    pub fn to_mark(&mut self) {
        let Some((n, col)) = self.mark else { return };
        let row = (n.saturating_sub(self.first()) as usize).min(self.rows - 1);
        self.pen.row = row;
        self.pen.col = col.min(self.cols - 1);
        self.pen.full = false;
        let (style, bg) = (self.pen.style, self.pen.bg);
        self.pen.bg = Color::DEFAULT;
        self.erase_display(0);
        (self.pen.style, self.pen.bg) = (style, bg);
    }

    /// The line being edited, from the mark on: the cursor stands between the
    /// two parts.
    pub fn edit(&mut self, before: &str, after: &str) {
        self.to_mark();
        self.write(before);
        let (n, col, full) = (self.first() + self.pen.row as u64, self.pen.col, self.pen.full);
        if !after.is_empty() {
            self.write(after);
            self.pen.row = n.saturating_sub(self.first()) as usize;
            self.pen.col = col;
            self.pen.full = full;
        }
    }
    /// The cursor behind the last line in use.
    pub fn to_end(&mut self) {
        let last = self.grid.iter().rposition(|r| r.used() > 0 || r.has_picture()).unwrap_or(0);
        self.pen.row = last.max(self.pen.row);
        self.pen.full = false;
        self.pen.col = self.grid[self.pen.row].used().min(self.cols - 1);
    }

    // --- output ---------------------------------------------------------------

    pub fn write(&mut self, text: &str) {
        self.feed(text.as_bytes());
    }

    pub fn feed(&mut self, bytes: &[u8]) {
        self.generation += 1;
        for &b in bytes {
            self.byte(b);
        }
    }

    fn byte(&mut self, b: u8) {
        match self.state {
            State::Osc => return self.osc_byte(b),
            State::Sixel => {
                match b {
                    0x1b => self.state = State::StringEnd(true),
                    0x9c => self.picture_done(),
                    0x18 | 0x1a => {
                        self.sixel = None;
                        self.state = State::Ground;
                    }
                    _ => {
                        if let Some(s) = self.sixel.as_mut() {
                            s.byte(b);
                        }
                    }
                }
                return;
            }
            State::Skip => {
                match b {
                    0x1b => self.state = State::StringEnd(false),
                    0x07 | 0x18 | 0x1a => self.state = State::Ground,
                    _ => {}
                }
                return;
            }
            State::StringEnd(_) => {
                if b == b'\\' {
                    return self.picture_done();
                }
                self.sixel = None;
                self.state = State::Escape;
            }
            _ => {}
        }
        match b {
            0x1b => {
                self.state = State::Escape;
                self.utf_len = 0;
                return;
            }
            0x18 | 0x1a => {
                self.state = State::Ground;
                return;
            }
            0..=0x1f => return self.control(b),
            _ => {}
        }
        match self.state {
            State::Ground => self.ground(b),
            State::Escape => self.escape(b),
            State::EscapeMore(m) => self.escape_more(m, b),
            State::Csi | State::Dcs => self.parameter(b),
            _ => {}
        }
    }

    fn ground(&mut self, b: u8) {
        if b < 0x80 || b >= 0xC0 {
            if self.utf_len > 0 {
                self.print('\u{FFFD}');
            }
            self.utf_len = 0;
        }
        if b < 0x80 {
            if b != 0x7f {
                self.print(b as char);
            }
            return;
        }
        if b >= 0xF5 || b < 0xC0 && self.utf_len == 0 {
            return self.print('\u{FFFD}');
        }
        self.utf[self.utf_len] = b;
        self.utf_len += 1;
        let need = match self.utf[0] {
            0xC0..=0xDF => 2,
            0xE0..=0xEF => 3,
            _ => 4,
        };
        if self.utf_len == need {
            let c = core::str::from_utf8(&self.utf[..need]).ok().and_then(|s| s.chars().next()).unwrap_or('\u{FFFD}');
            self.utf_len = 0;
            // C1 controls as characters: CSI, OSC, DCS
            match c {
                '\u{9b}' => self.begin(State::Csi),
                '\u{80}'..='\u{9f}' => {}
                c => self.print(c),
            }
        }
    }

    fn control(&mut self, b: u8) {
        match b {
            0x07 => self.bells += 1,
            0x08 => {
                self.pen.col = self.pen.col.saturating_sub(1);
                self.pen.full = false;
            }
            0x09 => {
                self.pen.col = (self.pen.col + 1..self.cols).find(|&c| self.tabs[c]).unwrap_or(self.cols - 1);
                self.pen.full = false;
            }
            0x0a..=0x0c => {
                self.line_feed();
                if self.newline {
                    self.pen.col = 0;
                }
            }
            0x0d => {
                self.pen.col = 0;
                self.pen.full = false;
            }
            0x0e => self.pen.shift = 1,
            0x0f => self.pen.shift = 0,
            _ => {}
        }
    }

    fn print(&mut self, c: char) {
        let c = if self.pen.lines[self.pen.shift] { line_drawing(c) } else { c };
        let w = width(c);
        if w == 0 {
            return self.combine(c);
        }
        if self.pen.full && self.wrap {
            self.grid[self.pen.row].wrapped = true;
            self.line_feed();
            self.pen.col = 0;
        }
        if w == 2 && self.pen.col + 1 >= self.cols {
            if !self.wrap {
                return;
            }
            let bg = self.pen.bg;
            self.put(self.pen.row, self.pen.col, Cell::blank(bg));
            self.grid[self.pen.row].cells[self.pen.col].bits = SPACER;
            self.grid[self.pen.row].wrapped = true;
            self.line_feed();
            self.pen.col = 0;
        }
        let (row, col) = (self.pen.row, self.pen.col);
        if self.insert {
            self.insert_cells(w);
        }
        let mut cell = Cell { bits: c as u32 | self.pen.style, fg: self.pen.fg, bg: self.pen.bg };
        if c == ' ' {
            cell.bits &= !CHAR;
        }
        if w == 2 {
            cell.bits |= WIDE;
            self.put(row, col, cell);
            self.put(row, col + 1, Cell { bits: SPACER | self.pen.style, ..cell });
        } else {
            self.put(row, col, cell);
        }
        if self.link != 0 {
            let l = self.link - 1;
            let links = &mut self.grid[row].extra().links;
            match links.iter_mut().find(|x| x.2 == l && x.1 as usize == col) {
                Some(x) => x.1 += w as u16,
                None => links.push((col as u16, (col + w) as u16, l)),
            }
        }
        self.last = c;
        if col + w >= self.cols {
            self.pen.col = self.cols - 1;
            self.pen.full = true;
        } else {
            self.pen.col = col + w;
            self.pen.full = false;
        }
    }

    /// One cell written; half of a wide character it hits goes too.
    fn put(&mut self, row: usize, col: usize, cell: Cell) {
        let cols = self.cols;
        let r = &mut self.grid[row];
        let old = r.cells[col];
        if old.has(SPACER) && col > 0 && r.cells[col - 1].has(WIDE) && !cell.has(SPACER) {
            r.cells[col - 1] = Cell::blank(r.cells[col - 1].bg);
        }
        if old.has(WIDE) && col + 1 < cols && !cell.has(WIDE) {
            r.cells[col + 1] = Cell::blank(r.cells[col + 1].bg);
        }
        if r.extra.is_some() {
            r.clear_extra(col, col + 1);
        }
        r.cells[col] = cell;
    }

    /// A mark joins the character before the cursor.
    fn combine(&mut self, c: char) {
        let (row, mut col) = (self.pen.row, self.pen.col);
        if !self.pen.full {
            if col == 0 {
                return;
            }
            col -= 1;
        }
        let r = &mut self.grid[row];
        if r.cells[col].has(SPACER) && col > 0 {
            col -= 1;
        }
        match unicode_normalization::char::compose(r.cells[col].ch(), c) {
            Some(whole) => r.cells[col].bits = r.cells[col].bits & !CHAR | whole as u32,
            // a joiner has no picture of its own
            None if c != '\u{200d}' && c != '\u{200b}' => {
                let marks = &mut r.extra().marks;
                if marks.iter().filter(|(m, _)| *m as usize == col).count() < 4 {
                    marks.push((col as u16, c));
                }
            }
            None => {}
        }
    }

    // --- scrolling ------------------------------------------------------------

    fn line_feed(&mut self) {
        self.pen.full = false;
        if self.pen.row + 1 == self.bottom {
            self.scroll_up(1);
        } else if self.pen.row + 1 < self.rows {
            self.pen.row += 1;
        }
    }

    /// The region goes up: the first rows leave it, into the history when it
    /// begins at the top of the main screen.
    fn scroll_up(&mut self, n: usize) {
        let bg = self.pen.bg;
        for _ in 0..n.min(self.bottom - self.top) {
            let row = self.grid.remove(self.top);
            self.grid.insert(self.bottom - 1, Row::new(self.cols, bg));
            if self.top == 0 && self.behind.is_none() && self.limit > 0 {
                self.history.push_back(row.packed());
                while self.history.len() > self.limit {
                    self.history.pop_front();
                    self.dropped += 1;
                }
            }
        }
    }

    fn scroll_down(&mut self, n: usize) {
        let bg = self.pen.bg;
        for _ in 0..n.min(self.bottom - self.top) {
            self.grid.remove(self.bottom - 1);
            self.grid.insert(self.top, Row::new(self.cols, bg));
        }
    }

    fn insert_lines(&mut self, n: usize, delete: bool) {
        if self.pen.row < self.top || self.pen.row >= self.bottom {
            return;
        }
        let (bg, row) = (self.pen.bg, self.pen.row);
        for _ in 0..n.min(self.bottom - row) {
            if delete {
                self.grid.remove(row);
                self.grid.insert(self.bottom - 1, Row::new(self.cols, bg));
            } else {
                self.grid.remove(self.bottom - 1);
                self.grid.insert(row, Row::new(self.cols, bg));
            }
        }
        self.pen.col = 0;
        self.pen.full = false;
    }

    fn insert_cells(&mut self, n: usize) {
        let (bg, col, cols) = (self.pen.bg, self.pen.col, self.cols);
        let r = &mut self.grid[self.pen.row];
        r.clear_extra(col, cols);
        let n = n.min(cols - col);
        r.cells.copy_within(col..cols - n, col + n);
        r.cells[col..col + n].fill(Cell::blank(bg));
        r.wrapped = false;
        r.mend();
    }

    fn delete_cells(&mut self, n: usize) {
        let (bg, col, cols) = (self.pen.bg, self.pen.col, self.cols);
        let r = &mut self.grid[self.pen.row];
        r.clear_extra(col, cols);
        let n = n.min(cols - col);
        r.cells.copy_within(col + n..cols, col);
        r.cells[cols - n..].fill(Cell::blank(bg));
        r.wrapped = false;
        r.mend();
        self.pen.full = false;
    }

    // --- erasing --------------------------------------------------------------

    fn erase(&mut self, row: usize, from: usize, to: usize) {
        let bg = self.pen.bg;
        let r = &mut self.grid[row];
        r.clear_extra(from, if to >= self.cols { usize::MAX } else { to });
        // halves of wide characters at both ends
        let from = if from > 0 && from < self.cols && r.cells[from].has(SPACER) && r.cells[from - 1].has(WIDE) { from - 1 } else { from };
        let to = if to < self.cols && r.cells[to].has(SPACER) { to + 1 } else { to };
        r.cells[from..to.min(self.cols)].fill(Cell::blank(bg));
        if to >= self.cols {
            r.wrapped = false;
        }
    }

    fn erase_line(&mut self, how: u32) {
        let (row, col) = (self.pen.row, self.pen.col);
        match how {
            0 => self.erase(row, col, self.cols),
            1 => self.erase(row, 0, col + 1),
            _ => self.erase(row, 0, self.cols),
        }
        self.pen.full = false;
    }

    fn erase_display(&mut self, how: u32) {
        let row = self.pen.row;
        match how {
            0 => {
                self.erase_line(0);
                for r in row + 1..self.rows {
                    self.erase(r, 0, self.cols);
                }
            }
            1 => {
                for r in 0..row {
                    self.erase(r, 0, self.cols);
                }
                self.erase_line(1);
            }
            2 => {
                // What was there goes to the history, as Windows Terminal does.
                if self.behind.is_none() {
                    let used = self.grid.iter().rposition(|r| r.used() > 0 || r.has_picture()).map_or(0, |r| r + 1);
                    let (top, bottom, bg) = (self.top, self.bottom, self.pen.bg);
                    (self.top, self.bottom) = (0, self.rows);
                    self.scroll_up(used);
                    (self.top, self.bottom, self.pen.bg) = (top, bottom, bg);
                }
                for r in 0..self.rows {
                    self.erase(r, 0, self.cols);
                }
            }
            3 => self.clear_history(),
            _ => {}
        }
    }

    pub fn clear_history(&mut self) {
        self.dropped += self.history.len() as u64;
        self.history.clear();
        self.generation += 1;
    }

    /// `clear`: an empty screen without a history.
    pub fn clear(&mut self) {
        self.write("\u{1b}[H\u{1b}[2J\u{1b}[3J");
    }

    // --- cursor ---------------------------------------------------------------

    fn go(&mut self, row: usize, col: usize) {
        let (lo, hi) = if self.pen.origin { (self.top, self.bottom) } else { (0, self.rows) };
        self.pen.row = row.saturating_add(lo).min(hi - 1);
        self.pen.col = col.min(self.cols - 1);
        self.pen.full = false;
    }

    fn up(&mut self, n: usize) {
        let lo = if self.pen.row >= self.top { self.top } else { 0 };
        self.pen.row = self.pen.row.saturating_sub(n).max(lo);
        self.pen.full = false;
    }

    fn down(&mut self, n: usize) {
        let hi = if self.pen.row < self.bottom { self.bottom } else { self.rows };
        self.pen.row = self.pen.row.saturating_add(n).min(hi - 1);
        self.pen.full = false;
    }

    // --- escape sequences -----------------------------------------------------

    fn begin(&mut self, state: State) {
        self.state = state;
        self.params = [0; MAX_PARAMS];
        self.joined = [false; MAX_PARAMS];
        self.count = 0;
        self.private = 0;
        self.middle = 0;
    }

    fn escape(&mut self, b: u8) {
        self.state = State::Ground;
        match b {
            b'[' => self.begin(State::Csi),
            b']' => {
                self.osc.clear();
                self.state = State::Osc;
            }
            b'P' => self.begin(State::Dcs),
            b'X' | b'^' | b'_' => self.state = State::Skip,
            b'(' | b')' | b'*' | b'+' | b'#' | b'%' | b' ' => self.state = State::EscapeMore(b),
            b'7' => self.saved = self.pen,
            b'8' => self.restore(),
            b'D' => self.line_feed(),
            b'E' => {
                self.line_feed();
                self.pen.col = 0;
            }
            b'M' => {
                self.pen.full = false;
                if self.pen.row == self.top { self.scroll_down(1) } else { self.pen.row = self.pen.row.saturating_sub(1) }
            }
            b'H' => self.tabs[self.pen.col] = true,
            b'Z' => self.identify(),
            b'c' => self.reset(),
            _ => {}
        }
    }

    fn escape_more(&mut self, m: u8, b: u8) {
        self.state = State::Ground;
        match m {
            b'(' => self.pen.lines[0] = b == b'0',
            b')' => self.pen.lines[1] = b == b'0',
            b'#' if b == b'8' => {
                for r in &mut self.grid {
                    r.extra = None;
                    r.cells.fill(Cell { bits: 'E' as u32, fg: Color::DEFAULT, bg: Color::DEFAULT });
                }
            }
            _ => {}
        }
    }

    fn restore(&mut self) {
        self.pen = self.saved;
        self.pen.row = self.pen.row.min(self.rows - 1);
        self.pen.col = self.pen.col.min(self.cols - 1);
    }

    /// Everything as it was at the start; the text goes, the history stays.
    pub fn reset(&mut self) {
        if let Some((grid, ..)) = self.behind.take() {
            self.grid = grid;
        }
        self.reset_modes();
        self.pen = PEN;
        self.saved = PEN;
        self.erase_display(2);
        self.title.clear();
        self.palette.clear();
        (self.front, self.back) = (None, None);
    }

    /// The program that set them has ended: modes and the pen as at the
    /// start, the main screen, a cursor that shows.
    pub fn reset_modes(&mut self) {
        if self.behind.is_some() {
            self.alternate(false, true);
        }
        self.state = State::Ground;
        self.sixel = None;
        self.osc.clear();
        self.utf_len = 0;
        self.link = 0;
        (self.top, self.bottom) = (0, self.rows);
        self.tabs = tab_stops(self.cols);
        self.wrap = true;
        self.newline = true;
        self.insert = false;
        self.app_cursor = false;
        self.paste = false;
        self.mouse = Mouse::Off;
        self.mouse_sgr = false;
        self.focus = false;
        self.visible = true;
        self.shape = Shape::Bar;
        self.blinking = true;
        self.sync = false;
        let (row, col, full) = (self.pen.row, self.pen.col, self.pen.full);
        self.pen = Pen { row, col, full, ..PEN };
        self.generation += 1;
    }

    fn identify(&mut self) {
        // a VT220 with Sixel (4) and colours (22), OSC 52 (52)
        self.reply.extend_from_slice(b"\x1b[?62;4;22;52c");
    }

    fn parameter(&mut self, b: u8) {
        match b {
            b'0'..=b'9' => {
                if self.count == 0 {
                    self.count = 1;
                }
                let p = &mut self.params[self.count - 1];
                *p = p.saturating_mul(10).saturating_add((b - b'0') as u32).min(1 << 20);
            }
            b';' | b':' => {
                if self.count == 0 {
                    self.count = 1;
                }
                if self.count < MAX_PARAMS {
                    self.count += 1;
                    self.joined[self.count - 1] = b == b':';
                }
            }
            b'<'..=b'?' => self.private = b,
            0x20..=0x2f => self.middle = b,
            0x40..=0x7e => {
                let dcs = self.state == State::Dcs;
                self.state = State::Ground;
                if !dcs {
                    self.sequence(b);
                } else if b == b'q' && self.middle == 0 && self.private == 0 {
                    self.sixel = Some(Box::new(Sixel::new(self.p(1, 0) != 1)));
                    self.state = State::Sixel;
                } else {
                    self.state = State::Skip;
                }
            }
            _ => {}
        }
    }

    /// Parameter `i`, or `default` when it is missing or 0.
    fn p(&self, i: usize, default: u32) -> u32 {
        if i < self.count && self.params[i] != 0 { self.params[i] } else { default }
    }

    fn sequence(&mut self, b: u8) {
        let n = self.p(0, 1) as usize;
        match (self.private, self.middle, b) {
            (b'?', 0, b'h') => (0..self.count).for_each(|i| self.mode(self.params[i], true)),
            (b'?', 0, b'l') => (0..self.count).for_each(|i| self.mode(self.params[i], false)),
            (b'?', b'$', b'p') => {
                let m = self.p(0, 0);
                let set = self.mode_set(m);
                self.answer(format_args!("\x1b[?{};{}$y", m, set.map_or(0, |s| if s { 1 } else { 2 })));
            }
            (b'>', 0, b'c') => self.reply.extend_from_slice(b"\x1b[>1;10;0c"),
            (b'>', 0, b'q') => self.reply.extend_from_slice(b"\x1bP>|Buitenzorg 1.0\x1b\\"),
            (0, b' ', b'q') => {
                let s = self.p(0, 0);
                self.blinking = s == 0 || s % 2 == 1;
                self.shape = match s {
                    1 | 2 => Shape::Block,
                    3 | 4 => Shape::Underline,
                    _ => Shape::Bar,
                };
            }
            (0, b'!', b'p') => self.reset_modes(),
            (0, 0, _) => self.plain_sequence(b, n),
            _ => {}
        }
    }

    fn plain_sequence(&mut self, b: u8, n: usize) {
        match b {
            b'A' => self.up(n),
            b'B' | b'e' => self.down(n),
            b'C' | b'a' => {
                self.pen.col = (self.pen.col + n).min(self.cols - 1);
                self.pen.full = false;
            }
            b'D' => {
                self.pen.col = self.pen.col.saturating_sub(n);
                self.pen.full = false;
            }
            b'E' => {
                self.down(n);
                self.pen.col = 0;
            }
            b'F' => {
                self.up(n);
                self.pen.col = 0;
            }
            b'G' | b'`' => {
                self.pen.col = (n - 1).min(self.cols - 1);
                self.pen.full = false;
            }
            b'd' => self.go(n - 1, self.pen.col),
            b'H' | b'f' => self.go(n - 1, self.p(1, 1) as usize - 1),
            b'I' => (0..n.min(self.cols)).for_each(|_| self.control(0x09)),
            b'Z' => {
                for _ in 0..n.min(self.cols) {
                    self.pen.col = (0..self.pen.col).rev().find(|&c| self.tabs[c]).unwrap_or(0);
                }
                self.pen.full = false;
            }
            b'J' => self.erase_display(self.p(0, 0)),
            b'K' => self.erase_line(self.p(0, 0)),
            b'L' => self.insert_lines(n, false),
            b'M' => self.insert_lines(n, true),
            b'@' => self.insert_cells(n),
            b'P' => self.delete_cells(n),
            b'X' => {
                let (row, col) = (self.pen.row, self.pen.col);
                self.erase(row, col, (col + n).min(self.cols));
            }
            b'S' => self.scroll_up(n),
            b'T' => self.scroll_down(n),
            b'b' => {
                let c = self.last;
                (0..n.min(self.cols * self.rows)).for_each(|_| self.print(c));
            }
            b'g' => match self.p(0, 0) {
                0 => self.tabs[self.pen.col] = false,
                3 => self.tabs.fill(false),
                _ => {}
            },
            b'h' | b'l' => {
                for i in 0..self.count {
                    match self.params[i] {
                        4 => self.insert = b == b'h',
                        20 => self.newline = b == b'h',
                        _ => {}
                    }
                }
            }
            b'm' => self.styles(),
            b'n' => match self.p(0, 0) {
                5 => self.reply.extend_from_slice(b"\x1b[0n"),
                6 => {
                    let row = self.pen.row - if self.pen.origin { self.top } else { 0 };
                    let col = self.pen.col;
                    self.answer(format_args!("\x1b[{};{}R", row + 1, col + 1));
                }
                _ => {}
            },
            b'c' => self.identify(),
            b'r' => {
                let (top, bottom) = (n, (self.p(1, self.rows as u32) as usize).min(self.rows));
                if top < bottom {
                    (self.top, self.bottom) = (top - 1, bottom);
                    self.go(0, 0);
                }
            }
            b's' => self.saved = self.pen,
            b'u' => self.restore(),
            b't' => {
                let (w, h) = self.cell;
                match self.p(0, 0) {
                    14 => {
                        let (r, c) = (self.rows, self.cols);
                        self.answer(format_args!("\x1b[4;{};{}t", r * h, c * w));
                    }
                    16 => self.answer(format_args!("\x1b[6;{};{}t", h, w)),
                    18 => {
                        let (r, c) = (self.rows, self.cols);
                        self.answer(format_args!("\x1b[8;{};{}t", r, c));
                    }
                    _ => {}
                }
            }
            _ => {}
        }
    }

    fn answer(&mut self, text: core::fmt::Arguments) {
        let _ = core::fmt::write(&mut Bytes(&mut self.reply), text);
    }

    fn mode_set(&self, m: u32) -> Option<bool> {
        Some(match m {
            1 => self.app_cursor,
            6 => self.pen.origin,
            7 => self.wrap,
            12 => self.blinking,
            25 => self.visible,
            9 => self.mouse == Mouse::Press,
            1000 => self.mouse == Mouse::Buttons,
            1002 => self.mouse == Mouse::Drag,
            1003 => self.mouse == Mouse::Any,
            1004 => self.focus,
            1006 => self.mouse_sgr,
            47 | 1047 | 1049 => self.behind.is_some(),
            2004 => self.paste,
            2026 => self.sync,
            _ => return None,
        })
    }

    fn mode(&mut self, m: u32, on: bool) {
        match m {
            1 => self.app_cursor = on,
            6 => {
                self.pen.origin = on;
                self.go(0, 0);
            }
            7 => self.wrap = on,
            12 => self.blinking = on,
            25 => self.visible = on,
            9 => self.mouse = if on { Mouse::Press } else { Mouse::Off },
            1000 => self.mouse = if on { Mouse::Buttons } else { Mouse::Off },
            1002 => self.mouse = if on { Mouse::Drag } else { Mouse::Off },
            1003 => self.mouse = if on { Mouse::Any } else { Mouse::Off },
            1004 => self.focus = on,
            1006 => self.mouse_sgr = on,
            47 | 1047 => self.alternate(on, false),
            1048 => if on { self.saved = self.pen } else { self.restore() },
            1049 => self.alternate(on, true),
            2004 => self.paste = on,
            2026 => self.sync = on,
            _ => {}
        }
    }

    fn alternate(&mut self, on: bool, keep_pen: bool) {
        if on == self.behind.is_some() {
            return;
        }
        if on {
            let fresh = (0..self.rows).map(|_| Row::new(self.cols, Color::DEFAULT)).collect();
            let main = core::mem::replace(&mut self.grid, fresh);
            self.behind = Some((main, self.pen, self.saved));
            if keep_pen {
                self.pen = Pen { row: 0, col: 0, full: false, ..self.pen };
            }
        } else if let Some((main, pen, saved)) = self.behind.take() {
            self.grid = main;
            self.saved = saved;
            if keep_pen {
                self.pen = pen;
            }
            self.pen.row = self.pen.row.min(self.rows - 1);
            self.pen.col = self.pen.col.min(self.cols - 1);
        }
        (self.top, self.bottom) = (0, self.rows);
    }

    // --- colours and styles ---------------------------------------------------

    fn styles(&mut self) {
        if self.count == 0 {
            self.count = 1;
        }
        let mut i = 0;
        while i < self.count {
            let v = self.params[i];
            // what `:` joined belongs to this one
            let mut end = i + 1;
            while end < self.count && self.joined[end] {
                end += 1;
            }
            let mut next = end;
            let on = |pen: &mut Pen, flag: u32| pen.style |= flag;
            let pen = &mut self.pen;
            match v {
                0 => (pen.style, pen.fg, pen.bg) = (0, Color::DEFAULT, Color::DEFAULT),
                1 => on(pen, BOLD),
                2 => on(pen, DIM),
                3 => on(pen, ITALIC),
                4 => {
                    pen.style &= !(UNDERLINE | UNDERLINE2);
                    match if end > i + 1 { self.params[i + 1] } else { 1 } {
                        0 => {}
                        1 => on(pen, UNDERLINE),
                        _ => on(pen, UNDERLINE | UNDERLINE2),
                    }
                }
                5 | 6 => on(pen, BLINK),
                7 => on(pen, INVERSE),
                8 => on(pen, HIDDEN),
                9 => on(pen, STRIKE),
                21 => on(pen, UNDERLINE | UNDERLINE2),
                22 => pen.style &= !(BOLD | DIM),
                23 => pen.style &= !ITALIC,
                24 => pen.style &= !(UNDERLINE | UNDERLINE2),
                25 => pen.style &= !BLINK,
                27 => pen.style &= !INVERSE,
                28 => pen.style &= !HIDDEN,
                29 => pen.style &= !STRIKE,
                30..=37 => pen.fg = Color::index((v - 30) as u8),
                39 => pen.fg = Color::DEFAULT,
                40..=47 => pen.bg = Color::index((v - 40) as u8),
                49 => pen.bg = Color::DEFAULT,
                90..=97 => pen.fg = Color::index((v - 90 + 8) as u8),
                100..=107 => pen.bg = Color::index((v - 100 + 8) as u8),
                38 | 48 | 58 => {
                    let (color, used) = if end > i + 1 {
                        (joined_color(&self.params[i + 1..end]), end - i)
                    } else {
                        let (c, n) = listed_color(&self.params[i + 1..self.count]);
                        (c, n + 1)
                    };
                    next = i + used;
                    if let Some(c) = color {
                        match v {
                            38 => pen.fg = c,
                            48 => pen.bg = c,
                            _ => {}
                        }
                    }
                }
                _ => {}
            }
            i = next;
        }
    }

    // --- strings --------------------------------------------------------------

    fn osc_byte(&mut self, b: u8) {
        match b {
            0x07 | 0x9c if b == 0x07 || self.osc.last().is_none_or(|l| *l < 0x80) => {
                self.state = State::Ground;
                self.osc_done();
            }
            0x1b => {
                self.osc_done();
                self.state = State::StringEnd(false);
            }
            0x18 | 0x1a => self.state = State::Ground,
            _ if self.osc.len() < MAX_OSC => self.osc.push(b),
            _ => {}
        }
    }

    fn osc_done(&mut self) {
        let raw = core::mem::take(&mut self.osc);
        let text = String::from_utf8_lossy(&raw);
        let (code, rest) = text.split_once(';').unwrap_or((&text, ""));
        match code {
            "0" | "2" => self.title = rest.chars().filter(|c| !c.is_control()).take(200).collect(),
            "8" => {
                let url = rest.split_once(';').map_or("", |(_, u)| u);
                self.link = 0;
                if !url.is_empty() && url.len() <= 2048 {
                    let at = self.links.iter().position(|l| l == url).or_else(|| {
                        (self.links.len() < 4096).then(|| {
                            self.links.push(String::from(url));
                            self.links.len() - 1
                        })
                    });
                    self.link = at.map_or(0, |i| i as u16 + 1);
                }
            }
            "4" => {
                let mut parts = rest.split(';');
                while let (Some(i), Some(c)) = (parts.next(), parts.next()) {
                    let Ok(i) = i.parse::<u8>() else { continue };
                    if c == "?" {
                        let v = self.palette.iter().find(|(k, _)| *k == i).map_or_else(|| self.colors.get(i as usize).copied().unwrap_or_else(|| palette(i)), |(_, v)| *v);
                        self.answer(format_args!("\x1b]4;{};{}\x1b\\", i, Spec(v)));
                    } else if let Some(v) = parse_color(c) {
                        self.palette.retain(|(k, _)| *k != i);
                        self.palette.push((i, v));
                    }
                }
            }
            "104" => {
                if rest.is_empty() {
                    self.palette.clear();
                } else {
                    let gone: Vec<u8> = rest.split(';').filter_map(|n| n.parse().ok()).collect();
                    self.palette.retain(|(k, _)| !gone.contains(k));
                }
            }
            "10" | "11" => {
                let which = (code == "11") as usize;
                if rest == "?" {
                    let set = if which == 0 { self.front } else { self.back };
                    let v = set.unwrap_or(self.theme[which]);
                    self.answer(format_args!("\x1b]{};{}\x1b\\", code, Spec(v)));
                } else if let Some(v) = parse_color(rest) {
                    if which == 0 { self.front = Some(v) } else { self.back = Some(v) }
                }
            }
            "110" => self.front = None,
            "111" => self.back = None,
            "52" => {
                if let Some((_, data)) = rest.split_once(';') {
                    self.copied = base64(data).and_then(|b| String::from_utf8(b).ok()).or(self.copied.take());
                }
            }
            _ => {}
        }
    }

    // --- pictures -------------------------------------------------------------

    fn picture_done(&mut self) {
        self.state = State::Ground;
        let Some(s) = self.sixel.take() else { return };
        let (w, h, px) = s.finish();
        self.picture(w, h, &px);
    }

    /// A picture at the cursor, which goes on below it. Its rows scroll with
    /// the text.
    pub fn picture(&mut self, w: usize, h: usize, px: &[u32]) {
        let (cw, ch) = (self.cell.0.max(1), self.cell.1.max(1));
        let col = self.pen.col;
        let shown = w.min((self.cols - col) * cw);
        if shown == 0 || h == 0 || px.len() < w * h {
            return;
        }
        self.generation += 1;
        let rows = h.div_ceil(ch);
        for r in 0..rows {
            let mut strip = alloc::vec![0u32; shown * ch];
            for y in 0..ch.min(h - r * ch) {
                let from = (r * ch + y) * w;
                strip[y * shown..(y + 1) * shown].copy_from_slice(&px[from..from + shown]);
            }
            let row = &mut self.grid[self.pen.row];
            let cells = shown.div_ceil(cw);
            row.clear_extra(col, col + cells);
            let end = (col + cells).min(row.cells.len());
            row.cells[col..end].fill(Cell::blank(Color::DEFAULT));
            row.wrapped = false;
            row.mend();
            row.extra().strips.push(Strip { col: col as u16, cell_w: cw as u16, cell_h: ch as u16, w: shown as u16, px: strip });
            self.line_feed();
        }
        self.pen.col = 0;
    }

    // --- another size ---------------------------------------------------------

    /// Lay everything out for a window of another size. Lines that were
    /// wrapped are joined and wrapped again; a taller window shows more of the
    /// history. The alternate screen is only cut or widened: its program
    /// draws it again.
    pub fn resize(&mut self, cols: usize, rows: usize) {
        let (cols, rows) = (cols.clamp(2, 1000), rows.clamp(1, 500));
        if (cols, rows) == (self.cols, self.rows) {
            return;
        }
        self.generation += 1;
        let alternate = self.behind.take().map(|(main, pen, saved)| {
            let alt = core::mem::replace(&mut self.grid, main);
            (alt, core::mem::replace(&mut self.pen, pen), core::mem::replace(&mut self.saved, saved))
        });
        self.lay_out(cols, rows);
        if let Some((mut alt, mut pen, saved)) = alternate {
            alt.truncate(rows);
            for r in &mut alt {
                r.wrapped = false;
                r.widen(cols);
                r.mend();
            }
            alt.resize_with(rows, || Row::new(cols, Color::DEFAULT));
            pen.row = pen.row.min(rows - 1);
            pen.col = pen.col.min(cols - 1);
            pen.full = false;
            let main = core::mem::replace(&mut self.grid, alt);
            self.behind = Some((main, core::mem::replace(&mut self.pen, pen), core::mem::replace(&mut self.saved, saved)));
        }
        (self.cols, self.rows) = (cols, rows);
        (self.top, self.bottom) = (0, rows);
        self.tabs = tab_stops(cols);
    }

    fn lay_out(&mut self, cols: usize, rows: usize) {
        let first = self.history.len();
        let used = self.grid.iter().rposition(|r| r.used() > 0 || r.has_picture()).map_or(0, |r| r + 1).max(self.pen.row + 1);
        // The cursor and the mark as (row in `all`, column).
        let cursor = (first + self.pen.row, self.pen.col + self.pen.full as usize);
        let mark = self.mark.and_then(|(n, c)| n.checked_sub(self.dropped).map(|n| (n as usize, c)));
        let (mut new_cursor, mut new_mark) = ((0, 0), None);
        let mut all: VecDeque<Row> = core::mem::take(&mut self.history);
        all.extend(self.grid.drain(..).take(used));
        let mut out: VecDeque<Row> = VecDeque::with_capacity(all.len());
        let mut index = 0;
        while let Some(mut row) = all.pop_front() {
            let begin = index;
            index += 1;
            let mut keep = |line: usize, at: usize, out_len: usize, place: &dyn Fn(usize) -> (usize, usize)| {
                if cursor.0 == line {
                    let (r, c) = place(at + cursor.1);
                    new_cursor = (out_len + r, c);
                }
                if let Some((l, c)) = mark {
                    if l == line {
                        let (r, c) = place(at + c);
                        new_mark = Some((out_len + r, c));
                    }
                }
            };
            if !row.wrapped && row.cells.len().min(row.used()) <= cols && !(cursor.0 == begin && cursor.1 > cols) {
                // The usual case: the line fits.
                keep(begin, 0, out.len(), &|c| (0, c));
                row.cells.truncate(row.used().max(0));
                out.push_back(row);
                continue;
            }
            // The whole line: the rows that were wrapped, one after another.
            let mut starts = alloc::vec![0usize];
            let mut whole = Row { cells: core::mem::take(&mut row.cells), wrapped: false, extra: row.extra.take() };
            let mut goes_on = row.wrapped;
            while goes_on {
                let Some(mut more) = all.pop_front() else { break };
                index += 1;
                whole.close();
                let at = whole.cells.len();
                starts.push(at);
                whole.cells.append(&mut more.cells);
                if let Some(e) = more.extra.take() {
                    let w = whole.extra();
                    w.links.extend(e.links.iter().map(|&(a, b, l)| (a + at as u16, b.saturating_add(at as u16), l)));
                    w.marks.extend(e.marks.iter().map(|&(c, m)| (c + at as u16, m)));
                    w.strips.extend(e.strips);
                }
                goes_on = more.wrapped;
            }
            whole.close();
            let length = whole.used();
            if whole.cells.len() < length.max(1) {
                whole.widen(1);
            }
            // Where the new rows begin.
            let mut cuts = alloc::vec![0usize];
            let mut at = 0;
            while length - at > cols {
                let mut cut = at + cols;
                if whole.cells[cut].has(SPACER) {
                    cut -= 1;
                }
                at = cut;
                cuts.push(cut);
            }
            let place = |c: usize| {
                let r = cuts.iter().rposition(|&cut| cut <= c).unwrap_or(0);
                (r + (c - cuts[r]) / cols, (c - cuts[r]) % cols)
            };
            for (i, &at) in starts.iter().enumerate() {
                keep(begin + i, at, out.len(), &place);
            }
            for (i, &a) in cuts.iter().enumerate() {
                let b = cuts.get(i + 1).copied().unwrap_or(length).max(a);
                let mut part = Row { cells: whole.cells[a..b].to_vec(), wrapped: i + 1 < cuts.len(), extra: None };
                if let Some(e) = &whole.extra {
                    let (a16, b16) = (a as u16, b as u16);
                    let links: Vec<_> = e.links.iter().filter(|l| l.0 < b16 && l.1 > a16).map(|&(x, y, l)| (x.max(a16) - a16, y.min(b16) - a16, l)).collect();
                    let marks: Vec<_> = e.marks.iter().filter(|m| m.0 >= a16 && m.0 < b16).map(|&(c, m)| (c - a16, m)).collect();
                    let strips = if i == 0 { e.strips.clone() } else { Vec::new() };
                    if !links.is_empty() || !marks.is_empty() || !strips.is_empty() {
                        part.extra = Some(Box::new(Extra { links, marks, strips }));
                    }
                }
                out.push_back(part);
            }
        }
        // The cursor may stand past the end of its line.
        while out.len() <= new_cursor.0 {
            out.push_back(Row::default());
        }
        // The end of the text shows, and the cursor; what is more than a
        // screen below the cursor goes.
        let above = out.len().saturating_sub(rows).min(new_cursor.0);
        self.grid = out.split_off(above).into_iter().take(rows).collect();
        for r in &mut self.grid {
            r.widen(cols);
        }
        self.grid.resize_with(rows, || Row::new(cols, Color::DEFAULT));
        self.history = out;
        while self.history.len() > self.limit {
            self.history.pop_front();
            self.dropped += 1;
        }
        let above = above as u64;
        self.pen.row = (new_cursor.0 as u64 - above).min(rows as u64 - 1) as usize;
        self.pen.full = new_cursor.1 >= cols;
        self.pen.col = new_cursor.1.min(cols - 1);
        self.saved.row = self.saved.row.min(rows - 1);
        self.saved.col = self.saved.col.min(cols - 1);
        self.mark = new_mark.map(|(r, c)| (self.dropped_before(above) + r as u64, c.min(cols - 1)));
    }

    /// The number the first row of the new layout has.
    fn dropped_before(&self, above: u64) -> u64 {
        (self.dropped + self.history.len() as u64).saturating_sub(above)
    }
}

fn row_text(row: &Row) -> String {
    let marks = row.marks();
    let mut s = String::new();
    for (c, cell) in row.cells[..row.used()].iter().enumerate() {
        if !cell.has(SPACER) {
            s.push(cell.ch());
            s.extend(marks.iter().filter(|(m, _)| *m as usize == c).map(|(_, x)| *x));
        }
    }
    s
}

fn tab_stops(cols: usize) -> Vec<bool> {
    (0..cols).map(|c| c % 8 == 0 && c > 0).collect()
}

/// DEC line drawing: `lqqk` is a corner, two lines and a corner.
fn line_drawing(c: char) -> char {
    const FROM_BACKTICK: &str = "◆▒␉␌␍␊°±␤␋┘┐┌└┼⎺⎻─⎼⎽├┤┴┬│≤≥π≠£·";
    match c {
        '`'..='~' => FROM_BACKTICK.chars().nth(c as usize - '`' as usize).unwrap_or(c),
        c => c,
    }
}

fn byte(v: u32) -> u8 {
    v.min(255) as u8
}

/// `38;5;N` or `38;2;R;G;B`: the colour, and how many parameters it took.
fn listed_color(p: &[u32]) -> (Option<Color>, usize) {
    match p {
        [5, i, ..] => (Some(Color::index(byte(*i))), 2),
        [2, r, g, b, ..] => (Some(Color::rgb(byte(*r), byte(*g), byte(*b))), 4),
        _ => (None, p.len()),
    }
}

/// `38:5:N`, `38:2:R:G:B` or `38:2:space:R:G:B`.
fn joined_color(p: &[u32]) -> Option<Color> {
    match p {
        [5, i, ..] => Some(Color::index(byte(*i))),
        [2, _, r, g, b, ..] | [2, r, g, b] => Some(Color::rgb(byte(*r), byte(*g), byte(*b))),
        _ => None,
    }
}

struct Bytes<'a>(&'a mut Vec<u8>);
impl core::fmt::Write for Bytes<'_> {
    fn write_str(&mut self, s: &str) -> core::fmt::Result {
        self.0.extend_from_slice(s.as_bytes());
        Ok(())
    }
}

/// `rgb:RRRR/GGGG/BBBB`.
struct Spec(u32);
impl core::fmt::Display for Spec {
    fn fmt(&self, f: &mut core::fmt::Formatter) -> core::fmt::Result {
        let [_, r, g, b] = self.0.to_be_bytes();
        write!(f, "rgb:{r:02x}{r:02x}/{g:02x}{g:02x}/{b:02x}{b:02x}")
    }
}

/// `#RRGGBB` or `rgb:R/G/B` with one to four digits each.
fn parse_color(s: &str) -> Option<u32> {
    if let Some(hex) = s.strip_prefix('#') {
        return (hex.len() == 6).then(|| u32::from_str_radix(hex, 16).ok()).flatten();
    }
    let mut out = 0;
    let mut n = 0;
    for part in s.strip_prefix("rgb:")?.split('/') {
        let v = u32::from_str_radix(part, 16).ok()?;
        let v = match part.len() {
            1 => v * 17,
            2 => v,
            3 => v >> 4,
            4 => v >> 8,
            _ => return None,
        };
        out = out << 8 | v;
        n += 1;
    }
    (n == 3).then_some(out)
}

/// Colour 16..=255 of xterm's palette (the first sixteen are the scheme's).
pub fn palette(i: u8) -> u32 {
    match i {
        0..=15 => 0,
        16..=231 => {
            let n = i as u32 - 16;
            let level = |v: u32| if v == 0 { 0 } else { 55 + v * 40 };
            level(n / 36) << 16 | level(n / 6 % 6) << 8 | level(n % 6)
        }
        _ => (8 + (i as u32 - 232) * 10) * 0x01_0101,
    }
}

pub fn base64(s: &str) -> Option<Vec<u8>> {
    let mut out = Vec::with_capacity(s.len() * 3 / 4);
    let (mut acc, mut bits) = (0u32, 0);
    for b in s.bytes() {
        let v = match b {
            b'A'..=b'Z' => b - b'A',
            b'a'..=b'z' => b - b'a' + 26,
            b'0'..=b'9' => b - b'0' + 52,
            b'+' | b'-' => 62,
            b'/' | b'_' => 63,
            b'=' | b'\r' | b'\n' => continue,
            _ => return None,
        };
        acc = acc << 6 | v as u32;
        bits += 6;
        if bits >= 8 {
            bits -= 8;
            out.push((acc >> bits) as u8);
        }
    }
    Some(out)
}

// --- a line that is typed --------------------------------------------------------

/// A line and the place in it where typing goes on.
#[derive(Clone, Debug, Default)]
pub struct Editor {
    pub text: Vec<char>,
    pub pos: usize,
}

impl Editor {
    pub fn set(&mut self, text: &str) {
        self.text = text.chars().collect();
        self.pos = self.text.len();
    }
    pub fn before(&self) -> String {
        self.text[..self.pos].iter().collect()
    }
    pub fn after(&self) -> String {
        self.text[self.pos..].iter().collect()
    }
    pub fn all(&self) -> String {
        self.text.iter().collect()
    }
    pub fn take(&mut self) -> String {
        self.pos = 0;
        core::mem::take(&mut self.text).into_iter().collect()
    }
    pub fn insert(&mut self, c: char) {
        if self.text.len() < 4096 {
            self.text.insert(self.pos, c);
            self.pos += 1;
        }
    }
    fn word_before(&self) -> usize {
        let mut i = self.pos;
        while i > 0 && self.text[i - 1] == ' ' {
            i -= 1;
        }
        while i > 0 && self.text[i - 1] != ' ' {
            i -= 1;
        }
        i
    }
    /// A key that edits: true when it was one. Navigation keys are the
    /// desktop's (U+F700..: up, down, left, right, home, end, delete).
    pub fn key(&mut self, c: char, mods: u8) -> bool {
        match c {
            '\u{F702}' if mods & CTRL != 0 => self.pos = self.word_before(),
            '\u{F702}' => self.pos = self.pos.saturating_sub(1),
            '\u{F703}' if mods & CTRL != 0 => {
                while self.pos < self.text.len() && self.text[self.pos] != ' ' {
                    self.pos += 1;
                }
                while self.pos < self.text.len() && self.text[self.pos] == ' ' {
                    self.pos += 1;
                }
            }
            '\u{F703}' => self.pos = (self.pos + 1).min(self.text.len()),
            '\u{F704}' | '\u{1}' => self.pos = 0,
            '\u{F705}' | '\u{5}' => self.pos = self.text.len(),
            '\u{F706}' => {
                if self.pos < self.text.len() {
                    self.text.remove(self.pos);
                }
            }
            '\u{8}' | '\u{7f}' => {
                if self.pos > 0 {
                    self.pos -= 1;
                    self.text.remove(self.pos);
                }
            }
            // Ctrl+U, Ctrl+K: to the start, to the end; Ctrl+W: the word
            '\u{15}' => {
                self.text.drain(..self.pos);
                self.pos = 0;
            }
            '\u{b}' => self.text.truncate(self.pos),
            '\u{17}' => {
                let from = self.word_before();
                self.text.drain(from..self.pos);
                self.pos = from;
            }
            '\u{E000}'..='\u{F8FF}' => return false,
            c if !c.is_control() => self.insert(c),
            _ => return false,
        }
        true
    }
}

// --- keys and the mouse, as a program reads them -------------------------------

/// Modifiers of a key or click.
pub const SHIFT: u8 = 1;
pub const ALT: u8 = 2;
pub const CTRL: u8 = 4;

/// Keys without a character.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Key {
    Up,
    Down,
    Right,
    Left,
    Home,
    End,
    Insert,
    Delete,
    PageUp,
    PageDown,
    F(u8),
}

impl Screen {
    /// The bytes a key sends.
    pub fn key(&self, key: Key, mods: u8) -> Vec<u8> {
        let mut out = Vec::new();
        let m = mods as u32 + 1;
        let mut w = Bytes(&mut out);
        let letter = match key {
            Key::Up => b'A',
            Key::Down => b'B',
            Key::Right => b'C',
            Key::Left => b'D',
            Key::Home => b'H',
            Key::End => b'F',
            Key::F(n @ 1..=4) => b'P' + n - 1,
            _ => 0,
        };
        use core::fmt::Write;
        let _ = if letter != 0 {
            let l = letter as char;
            match key {
                _ if m > 1 => write!(w, "\x1b[1;{m}{l}"),
                Key::F(_) => write!(w, "\x1bO{l}"),
                _ if self.app_cursor => write!(w, "\x1bO{l}"),
                _ => write!(w, "\x1b[{l}"),
            }
        } else {
            let n = match key {
                Key::Insert => 2,
                Key::Delete => 3,
                Key::PageUp => 5,
                Key::PageDown => 6,
                Key::F(n @ 5) => n + 10,
                Key::F(n @ 6..=10) => n + 11,
                Key::F(n @ 11..=12) => n + 12,
                _ => return Vec::new(),
            };
            if m > 1 { write!(w, "\x1b[{n};{m}~") } else { write!(w, "\x1b[{n}~") }
        };
        out
    }

    /// A key of the desktop (a character, or U+F700.. for the others) as the
    /// bytes a program reads. Empty for a key that has none.
    pub fn typed(&self, c: char, mods: u8) -> Vec<u8> {
        let (c, mods) = match c {
            // Shift + arrows and the like come 0x20 higher
            '\u{F720}'..='\u{F728}' => (char::from_u32(c as u32 - 0x20).unwrap_or(c), mods | SHIFT),
            c => (c, mods),
        };
        match c {
            '\u{F700}' => self.key(Key::Up, mods),
            '\u{F701}' => self.key(Key::Down, mods),
            '\u{F702}' => self.key(Key::Left, mods),
            '\u{F703}' => self.key(Key::Right, mods),
            '\u{F704}' => self.key(Key::Home, mods),
            '\u{F705}' => self.key(Key::End, mods),
            '\u{F706}' => self.key(Key::Delete, mods),
            '\u{F707}' => self.key(Key::PageUp, mods),
            '\u{F708}' => self.key(Key::PageDown, mods),
            '\u{F709}'..='\u{F714}' => self.key(Key::F((c as u32 - 0xF708) as u8), mods),
            '\u{F715}' => alloc::vec![0],
            '\u{F717}' => self.key(Key::Insert, mods),
            '\u{E000}'..='\u{F8FF}' => Vec::new(),
            '\t' if mods & SHIFT != 0 => b"\x1b[Z".to_vec(),
            '\n' | '\r' => self.character('\r', mods),
            '\u{8}' => self.character(if mods & CTRL != 0 { '\u{8}' } else { '\u{7f}' }, mods),
            c => self.character(c, mods),
        }
    }

    /// A character with Alt, or one alone.
    pub fn character(&self, c: char, mods: u8) -> Vec<u8> {
        let mut out = Vec::new();
        if mods & ALT != 0 {
            out.push(0x1b);
        }
        out.extend_from_slice(c.encode_utf8(&mut [0; 4]).as_bytes());
        out
    }

    /// Pasted text; a program that asked is told where it begins and ends.
    pub fn pasted(&self, text: &str) -> Vec<u8> {
        let text = text.replace("\r\n", "\r").replace('\n', "\r").replace('\u{1b}', "");
        let mut out = Vec::with_capacity(text.len() + 12);
        if self.paste {
            out.extend_from_slice(b"\x1b[200~");
        }
        out.extend_from_slice(text.as_bytes());
        if self.paste {
            out.extend_from_slice(b"\x1b[201~");
        }
        out
    }

    /// A mouse report, if the program wants this one. `button`: 0 left, 1
    /// middle, 2 right, 3 none (a move), 64 wheel up, 65 wheel down.
    pub fn mouse(&self, button: u8, down: bool, moved: bool, col: usize, row: usize, mods: u8) -> Vec<u8> {
        let wanted = match self.mouse {
            Mouse::Off => false,
            Mouse::Press => down && !moved,
            Mouse::Buttons => !moved,
            Mouse::Drag => !moved || button != 3,
            Mouse::Any => true,
        };
        let mut out = Vec::new();
        if !wanted {
            return out;
        }
        let code = button as u32 + if moved { 32 } else { 0 } + ((mods & SHIFT) as u32 * 4) + ((mods & ALT) as u32 * 4) + ((mods & CTRL) as u32 * 4);
        if self.mouse_sgr {
            use core::fmt::Write;
            let _ = write!(Bytes(&mut out), "\x1b[<{};{};{}{}", code, col + 1, row + 1, if down || moved { 'M' } else { 'm' });
        } else {
            let code = if !down && !moved { code & !3 | 3 } else { code };
            out.extend_from_slice(&[0x1b, b'[', b'M', (32 + code) as u8, (33 + col.min(222)) as u8, (33 + row.min(222)) as u8]);
        }
        out
    }
}

// --- Sixel ---------------------------------------------------------------------

struct Sixel {
    /// 0xAARRGGBB rows of `stride` pixels.
    px: Vec<u32>,
    stride: usize,
    w: usize,
    h: usize,
    x: usize,
    y: usize,
    colors: Vec<u32>,
    color: usize,
    /// What is not drawn takes colour 0.
    filled: bool,
    command: u8,
    numbers: [u32; 5],
    count: usize,
    /// The size the picture says it has.
    said: (usize, usize),
}

impl Sixel {
    fn new(filled: bool) -> Sixel {
        // the VT340's colours
        const FIRST: [u32; 16] = [
            0x000000, 0x3333CC, 0xCC2121, 0x33CC33, 0xCC33CC, 0x33CCCC, 0xCCCC33, 0x878787, 0x424242, 0x545499, 0x994242, 0x549954, 0x995499, 0x549999, 0x999954, 0xCCCCCC,
        ];
        let mut colors = alloc::vec![0u32; 1024];
        colors[..16].copy_from_slice(&FIRST);
        Sixel { px: Vec::new(), stride: 0, w: 0, h: 0, x: 0, y: 0, colors, color: 0, filled, command: 0, numbers: [0; 5], count: 0, said: (0, 0) }
    }

    fn byte(&mut self, b: u8) {
        match b {
            b'0'..=b'9' if self.command != 0 => {
                let n = &mut self.numbers[self.count.min(4)];
                *n = n.saturating_mul(10).saturating_add((b - b'0') as u32).min(1 << 16);
            }
            b';' if self.command != 0 => self.count += 1,
            _ => {
                let repeat = if self.command == b'!' { self.numbers[0].max(1) as usize } else { 1 };
                self.end_command();
                match b {
                    b'"' | b'#' | b'!' => {
                        self.command = b;
                        self.numbers = [0; 5];
                        self.count = 0;
                    }
                    b'$' => self.x = 0,
                    b'-' => {
                        self.x = 0;
                        self.y += 6;
                    }
                    0x3f..=0x7e => self.dots(b - 0x3f, repeat),
                    _ => {}
                }
            }
        }
    }

    fn end_command(&mut self) {
        let n = self.numbers;
        match self.command {
            b'#' => {
                self.color = n[0].min(1023) as usize;
                if self.count >= 4 {
                    let part = |v: u32| v.min(100) * 255 / 100;
                    self.colors[self.color] = if n[1] == 2 { part(n[2]) << 16 | part(n[3]) << 8 | part(n[4]) } else { hls(n[2], n[3], n[4]) };
                }
            }
            b'"' if self.count >= 3 => {
                self.said = (n[2] as usize, n[3] as usize);
                if self.said.0 * self.said.1 <= MAX_PIXELS {
                    self.room(self.said.0, self.said.1);
                }
            }
            _ => {}
        }
        self.command = 0;
    }

    fn room(&mut self, w: usize, h: usize) -> bool {
        if w > self.stride {
            let stride = w.max(self.stride * 2).min(1 << 14);
            if w > stride || stride * self.px.len().checked_div(self.stride).unwrap_or(0) > MAX_PIXELS {
                return false;
            }
            let rows = self.px.len().checked_div(self.stride).unwrap_or(0);
            let mut px = alloc::vec![0u32; stride * rows];
            for r in 0..rows {
                px[r * stride..r * stride + self.stride].copy_from_slice(&self.px[r * self.stride..(r + 1) * self.stride]);
            }
            (self.px, self.stride) = (px, stride);
        }
        let need = self.stride * h;
        if need > MAX_PIXELS {
            return false;
        }
        if need > self.px.len() {
            self.px.resize(need, 0);
        }
        true
    }

    fn dots(&mut self, bits: u8, repeat: usize) {
        let repeat = repeat.min(1 << 14);
        let end = self.x + repeat;
        if bits != 0 && self.room(end, self.y + 6) {
            let color = 0xFF00_0000 | self.colors[self.color];
            for i in 0..6 {
                if bits >> i & 1 != 0 {
                    let from = (self.y + i) * self.stride;
                    self.px[from + self.x..from + end].fill(color);
                    self.h = self.h.max(self.y + i + 1);
                }
            }
        }
        self.x = end;
        self.w = self.w.max(end.min(1 << 14));
    }

    fn finish(mut self: Box<Self>) -> (usize, usize, Vec<u32>) {
        self.end_command();
        let (w, h) = (if self.said.0 > 0 { self.said.0 } else { self.w }, if self.said.1 > 0 { self.said.1 } else { self.h });
        if w == 0 || h == 0 || w * h > MAX_PIXELS || !self.room(w, h) {
            return (0, 0, Vec::new());
        }
        let mut out = Vec::with_capacity(w * h);
        for r in 0..h {
            out.extend_from_slice(&self.px[r * self.stride..r * self.stride + w]);
        }
        if self.filled {
            let back = 0xFF00_0000 | self.colors[0];
            for p in out.iter_mut().filter(|p| **p == 0) {
                *p = back;
            }
        }
        (w, h, out)
    }
}

/// Hue 0..360 (blue at 0, as DEC has it), lightness and saturation in percent.
fn hls(h: u32, l: u32, s: u32) -> u32 {
    let (h, l, s) = ((h + 240) % 360, l.min(100) as i32, s.min(100) as i32);
    let c = (100 - (2 * l - 100).abs()) * s / 100;
    let sector = (h % 120) as i32;
    let x = c * (60 - (sector - 60).abs()) / 60;
    let m = l - c / 2;
    let (r, g, b) = match h / 60 {
        0 => (c, x, 0),
        1 => (x, c, 0),
        2 => (0, c, x),
        3 => (0, x, c),
        4 => (x, 0, c),
        _ => (c, 0, x),
    };
    let part = |v: i32| ((v + m).clamp(0, 100) * 255 / 100) as u32;
    part(r) << 16 | part(g) << 8 | part(b)
}
