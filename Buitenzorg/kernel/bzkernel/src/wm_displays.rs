//! Displays beyond the main one: `displays.rs` decides which exist, where they
//! sit and which shell each runs; this part of the window manager draws them
//! and lets the pointer and windows cross over.
//!
//! An *extended* display sits to the right of the main screen in one shared
//! coordinate space: a window whose x is past the main screen's width is on
//! that display, so dragging a window across the edge moves it, and a
//! relative pointer roams every display. Each display runs a shell of its own
//! (chosen from its size like the main one, or by the user):
//!
//! * a **desktop** layout (Kebun) shows its wallpaper, the windows on it with
//!   their frames, and a slim bar (display name, shell, clock, its windows);
//! * a **fitted** layout (Layar Lebar for a TV, Kios, the handheld shells)
//!   shows the top window on it alone, edge to edge -- a presentation screen.
//!
//! A *mirrored* display shows the main screen scaled to its size instead.

use super::*;
use crate::shellpack::Layout;
use alloc::format;

/// The bar along the bottom of a desktop-layout extra display.
pub(super) const BAR_H: i32 = 30;

/// One display beyond the main screen, as the window manager sees it.
#[derive(Clone)]
pub struct ExtraDisplay {
    /// The output's number (1, 2, ...: virtio-gpu scanout).
    pub id: u32,
    /// Left edge in the shared coordinate space (right of the main screen).
    pub x: i32,
    pub w: i32,
    pub h: i32,
    /// The layout of the shell it runs, and that shell's title.
    pub layout: Layout,
    pub shell: String,
    /// Shows the main screen instead of a space of its own.
    pub mirror: bool,
}

fn fitted(layout: Layout) -> bool {
    layout != Layout::Desktop
}

impl Wm {
    /// The area the pointer may roam: the main screen plus every extended display.
    pub(super) fn span(&self) -> (i32, i32) {
        let (mut w, mut h) = (self.width, self.height);
        for d in self.extras.iter().filter(|d| !d.mirror) {
            w = w.max(d.x + d.w);
            h = h.max(d.h);
        }
        (w, h)
    }

    /// The extended display holding the point x, if it is not on the main screen.
    pub(super) fn extra_at(&self, x: i32) -> Option<usize> {
        if x < self.width {
            return None;
        }
        self.extras.iter().position(|d| !d.mirror && x >= d.x && x < d.x + d.w)
    }

    /// The extended display a window is on (by its centre).
    pub(super) fn extra_of(&self, w: &Window) -> Option<usize> {
        self.extra_at(w.x + w.w / 2)
    }

    /// Where a maximized window on the display holding x goes.
    pub(super) fn work_area_at(&self, x: i32) -> (i32, i32, i32, i32) {
        match self.extra_at(x) {
            Some(i) => {
                let d = &self.extras[i];
                if fitted(d.layout) {
                    (d.x, 0, d.w, d.h)
                } else {
                    (d.x, 0, d.w, d.h - BAR_H)
                }
            }
            None => (0, 0, self.width, self.height - TASKBAR_H),
        }
    }

    /// Keep the windows on a fitted display filling it, frameless (desktop
    /// loop). Returns whether one changed.
    pub(super) fn fit_extras(&mut self) -> bool {
        let mut changed = Vec::new();
        for i in 0..self.windows.len() {
            let w = &self.windows[i];
            if w.workspace != self.workspace || w.state == WinState::Minimized || w.title.starts_with("widget:") {
                continue;
            }
            let Some(di) = self.extra_of(w) else { continue };
            let d = &self.extras[di];
            if !fitted(d.layout) {
                // fitted earlier (frameless, above the top edge), and the
                // display went back to a desktop shell: its own geometry again
                if w.y < 0 && w.state == WinState::Normal {
                    let w = &mut self.windows[i];
                    (w.x, w.y, w.w, w.h) = w.saved;
                    changed.push(w.id);
                }
                continue;
            }
            let r = (d.x - BORDER, -TITLE_H - BORDER, d.w + 2 * BORDER, d.h + TITLE_H + 2 * BORDER);
            if (w.x, w.y, w.w, w.h) != r {
                let w = &mut self.windows[i];
                if w.state == WinState::Normal {
                    w.saved = (w.x, w.y, w.w, w.h);
                }
                (w.x, w.y, w.w, w.h) = r;
                changed.push(w.id);
            }
        }
        for id in &changed {
            self.sync_client(*id);
        }
        !changed.is_empty()
    }

    /// Move window `id` to display `n` (0 = the main screen), keeping its
    /// size where it fits.
    pub(super) fn move_to_display(&mut self, id: u32, n: u32) -> bool {
        let area = if n == 0 {
            (0, 0, self.width, self.height - TASKBAR_H)
        } else {
            match self.extras.iter().find(|d| d.id == n && !d.mirror) {
                Some(d) => (d.x, 0, d.w, d.h - if fitted(d.layout) { 0 } else { BAR_H }),
                None => return false,
            }
        };
        let Some(w) = self.windows.iter_mut().find(|w| w.id == id) else { return false };
        if w.state == WinState::Maximized || w.y < 0 {
            // leaving a fitted display: its own geometry again
            (w.x, w.y, w.w, w.h) = w.saved;
            w.state = WinState::Normal;
        }
        w.w = w.w.min(area.2).max(MIN_W);
        w.h = w.h.min(area.3).max(MIN_H);
        w.x = area.0 + (area.2 - w.w) / 2;
        w.y = area.1 + (area.3 - w.h) / 2;
        let id = w.id;
        self.sync_client(id);
        self.focus(id);
        true
    }

    /// What extra display `i` shows, as a number: it is redrawn when this changes.
    pub(super) fn extra_key(&self, i: usize) -> u64 {
        let Some(d) = self.extras.get(i) else { return 0 };
        let th = theme::current();
        let mut k = gfx::mix(theme_key(&th), self.workspace as u64);
        k = gfx::mix(k, (d.w as u64) << 32 | d.h as u64);
        k = gfx::mix_bytes(k, d.shell.as_bytes());
        k = gfx::mix(k, d.layout as u64);
        let (hh, mm) = read_clock();
        k = gfx::mix(k, (hh as u64) << 8 | mm as u64);
        let (cx, cy) = self.cursor;
        if cx >= d.x && cx < d.x + d.w {
            k = gfx::mix(k, (cx as u64) << 32 | cy as u64);
        }
        for w in self.windows.iter().filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized) {
            if w.x + w.w <= d.x || w.x >= d.x + d.w {
                continue;
            }
            k = gfx::mix(k, w.id as u64);
            k = gfx::mix(k, (w.x as u64) << 48 ^ (w.y as u64) << 32 ^ (w.w as u64) << 16 ^ w.h as u64);
            k = gfx::mix_bytes(k, w.title.as_bytes());
            for line in &w.lines {
                k = gfx::mix_bytes(k, line.as_bytes());
            }
            if let Some(c) = &w.canvas {
                k = gfx::mix(k, c.lock().gen);
            }
        }
        if let Some(top) = self.windows.iter().filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized).next_back() {
            k = gfx::mix(k, top.id as u64);
        }
        k
    }

    /// Compose extra display `i` into `canvas` (its own size).
    pub(super) fn compose_extra(&self, i: usize, canvas: &mut Canvas) {
        let Some(d) = self.extras.get(i) else { return };
        let th = theme::current();
        crate::wallpaper::paint_other(canvas, &th, self.workspace);
        // The windows on this display, moved into its own coordinates.
        let mine: Vec<Window> = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized && !w.title.starts_with("widget:"))
            .filter(|w| w.x + w.w > d.x && w.x < d.x + d.w)
            .map(|w| {
                let mut w = w.clone();
                w.x -= d.x;
                w
            })
            .collect();
        let radius = if self.rounded && th.title_style != theme::TitleStyle::Beveled { 8 } else { 0 };
        if fitted(d.layout) {
            match mine.last() {
                Some(top) => match &top.canvas {
                    Some(app) => Self::blit_app(canvas, top, app, 0, 0),
                    None => {
                        canvas.fill_rect(0, 0, d.w, d.h, th.win_body);
                        let mut ty = 16;
                        for line in &top.lines {
                            if ty > d.h - 16 {
                                break;
                            }
                            canvas.draw_text(16, ty, line, th.text, d.w - 16);
                            ty += gfx::glyph_height() as i32 + 3;
                        }
                    }
                },
                None => self.draw_extra_idle(canvas, d, &th),
            }
        } else {
            let top_id = mine.last().map(|w| w.id);
            for w in &mine {
                self.draw_window(canvas, w, Some(w.id) == top_id, &th, radius);
            }
            self.draw_extra_bar(canvas, d, &th, &mine);
        }
        let (cx, cy) = self.cursor;
        if cx >= d.x && cx < d.x + d.w && self.lock_active().is_none() {
            draw_cursor_at(canvas, &th, (cx - d.x, cy), self.pointer_look());
        }
    }

    /// A fitted display with no window on it: what it is and how to use it.
    fn draw_extra_idle(&self, canvas: &mut Canvas, d: &ExtraDisplay, th: &theme::Theme) {
        let (hh, mm) = read_clock();
        let clock = format!("{:02}:{:02}", hh, mm);
        let w = gfx::text_width(&clock, gfx::TextStyle::Heading);
        blend_rounded(canvas, d.w / 2 - 220, d.h / 2 - 70, 440, 140, 18, gfx::rgb(0, 0, 0), 120);
        canvas.draw_text_styled(d.w / 2 - w / 2, d.h / 2 - 50, &clock, th.title_text, i32::MAX, gfx::TextStyle::Heading);
        let a = format!("Layar {} - {}", d.id + 1, d.shell);
        let aw = gfx::text_width(&a, gfx::TextStyle::Strong);
        canvas.draw_text_styled(d.w / 2 - aw / 2, d.h / 2 - 4, &a, th.title_text, i32::MAX, gfx::TextStyle::Strong);
        let b = "Seret jendela ke sini, atau: monitor pindah ID";
        let bw = gfx::text_width(b, gfx::TextStyle::Body);
        canvas.draw_text_styled(d.w / 2 - bw / 2, d.h / 2 + 22, b, crate::theme::LICHEN, i32::MAX, gfx::TextStyle::Body);
    }

    /// The bar of a desktop-layout extra display.
    fn draw_extra_bar(&self, canvas: &mut Canvas, d: &ExtraDisplay, th: &theme::Theme, mine: &[Window]) {
        let y = d.h - BAR_H;
        blend_rounded(canvas, 0, y, d.w, BAR_H, 0, th.taskbar_bg, 220);
        canvas.fill_rect(0, y, d.w, 1, th.accent);
        let label = format!("Layar {}  -  {}", d.id + 1, d.shell);
        canvas.draw_text_styled(12, y + 7, &label, th.title_text, i32::MAX, gfx::TextStyle::Strong);
        let mut x = 24 + gfx::text_width(&label, gfx::TextStyle::Strong);
        let top = mine.last().map(|w| w.id);
        for w in mine.iter().filter(|w| w.x + w.w / 2 >= 0 && w.x + w.w / 2 < d.w) {
            if x + 150 > d.w - 80 {
                break;
            }
            let (bg, fg) = if Some(w.id) == top { (th.accent, th.taskbar_bg) } else { (shift(th.taskbar_bg, 30), th.title_text) };
            fill_rounded(canvas, x, y + 4, 140, BAR_H - 8, 6, bg);
            canvas.draw_text(x + 8, y + 7, &w.title, fg, x + 134);
            x += 148;
        }
        let (hh, mm) = read_clock();
        let clock = format!("{:02}:{:02}", hh, mm);
        let cw = gfx::text_width(&clock, gfx::TextStyle::Body);
        canvas.draw_text_styled(d.w - cw - 12, y + 7, &clock, th.title_text, i32::MAX, gfx::TextStyle::Body);
    }

    /// A press on an extended display's own bar: a window button focuses its window.
    pub(super) fn extra_bar_click(&mut self, i: usize, x: i32, y: i32) -> bool {
        let Some(d) = self.extras.get(i).cloned() else { return false };
        if fitted(d.layout) || y < d.h - BAR_H {
            return false;
        }
        let label = format!("Layar {}  -  {}", d.id + 1, d.shell);
        let mut bx = d.x + 24 + gfx::text_width(&label, gfx::TextStyle::Strong);
        let ids: Vec<u32> = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized && !w.title.starts_with("widget:"))
            .filter(|w| w.x + w.w / 2 >= d.x && w.x + w.w / 2 < d.x + d.w)
            .map(|w| w.id)
            .collect();
        for id in ids {
            if bx + 150 > d.x + d.w - 80 {
                break;
            }
            if x >= bx && x < bx + 140 {
                self.focus(id);
                return true;
            }
            bx += 148;
        }
        true
    }
}
