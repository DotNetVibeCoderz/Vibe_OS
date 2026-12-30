//! Drawing for the work area and the side panel.

use craft_bz_fonts::FontPair;
use craft_bz_ui::{CraftPalette, FrameBuf, Rect, TextPainter};

use crate::frame::{Cmd, Lang};

/// What an app draws on, with the places that can be clicked.
pub struct Ui<'a, A> {
    pub fb: FrameBuf<'a>,
    pub fonts: &'a mut FontPair,
    pub pal: CraftPalette,
    pub scale: f32,
    pub lang: Lang,
    pub dark: bool,
    pub hits: Vec<(Rect, Cmd<A>)>,
    pub sliders: Vec<SliderSpot>,
    pub pads: Vec<(String, Rect)>,
}

#[derive(Clone, Debug)]
pub struct SliderSpot {
    pub id: String,
    pub label: String,
    pub bar: Rect,
    pub grab: Rect,
    pub value: f64,
    range: (f64, f64),
    middle: f64,
    digits: usize,
}

impl SliderSpot {
    pub fn value_at(&self, x: i32) -> f64 {
        let t = ((x - self.bar.x) as f64 / self.bar.w.max(1) as f64).clamp(0.0, 1.0);
        let v = self.range.0 + t * (self.range.1 - self.range.0);
        // the default is easy to hit
        if (v - self.middle).abs() < (self.range.1 - self.range.0) * 0.015 {
            return self.middle;
        }
        let k = 10f64.powi(self.digits as i32);
        (v * k).round() / k
    }

    pub fn text(&self, v: f64) -> String {
        if self.range.0 < 0.0 && self.middle == 0.0 { format!("{v:+.*}", self.digits) } else { format!("{v:.*}", self.digits) }
    }
}

/// A slider of the panel.
pub struct Slider<'s> {
    pub id: &'s str,
    pub label: &'s str,
    pub value: f64,
    pub range: (f64, f64),
    pub default: f64,
    pub digits: usize,
}

/// A row of a list in the panel.
pub struct Row<A> {
    pub label: String,
    pub note: String,
    pub depth: i32,
    pub on: bool,
    pub selected: bool,
    pub color: Option<[u8; 3]>,
    pub action: Option<Cmd<A>>,
}

impl<A> Row<A> {
    pub fn new(label: impl Into<String>) -> Self {
        Self { label: label.into(), note: String::new(), depth: 0, on: true, selected: false, color: None, action: None }
    }
}

pub fn mix(a: [u8; 3], b: [u8; 3], t: f32) -> [u8; 3] {
    std::array::from_fn(|i| (a[i] as f32 + (b[i] as f32 - a[i] as f32) * t) as u8)
}

impl<A: Clone> Ui<'_, A> {
    pub fn px(&self, v: f32) -> i32 {
        (v * self.scale).round() as i32
    }

    /// Text at the scale of the device. Faces: 0 regular, 1 bold, 2 monospace.
    pub fn text(&mut self, face: u8, s: &str, size: f32, x: i32, y: i32, max_w: i32, col: [u8; 3]) {
        self.fonts.draw_text(&mut self.fb, face, s, size * self.scale, x, y, max_w, 32, col);
    }

    pub fn text_width(&mut self, face: u8, s: &str, size: f32) -> i32 {
        self.fonts.measure_width(face, s, size * self.scale)
    }

    pub fn text_mid(&mut self, face: u8, s: &str, size: f32, r: Rect, col: [u8; 3]) {
        let w = self.text_width(face, s, size).min(r.w);
        let h = (size * self.scale) as i32;
        self.text(face, s, size, r.x + (r.w - w) / 2, r.y + (r.h - h) / 2 - 1, w + 6, col);
    }

    pub fn hit(&mut self, r: Rect, action: A) {
        self.hits.push((r, Cmd::App(action)));
    }

    /// A small button on the work area.
    pub fn button(&mut self, r: Rect, label: &str, on: bool, action: A) {
        let (bg, fg) = if on { (self.pal.accent, self.pal.accent_ink) } else { (self.pal.btn, self.pal.ink) };
        self.fb.fill_round_rect(r.x, r.y, r.w, r.h, 5, bg, Some(self.pal.border));
        self.text_mid(0, label, 10.0, r, fg);
        self.hit(r, action);
    }

    /// A line with smooth edges.
    pub fn line(&mut self, a: (f64, f64), b: (f64, f64), width: f64, col: [u8; 3], clip: Rect) {
        let half = width / 2.0;
        let (dx, dy) = (b.0 - a.0, b.1 - a.1);
        let len2 = (dx * dx + dy * dy).max(1e-9);
        let far = half + 1.0;
        let (x0, x1) = ((a.0.min(b.0) - far).floor().max(clip.x as f64) as i32, (a.0.max(b.0) + far).ceil().min((clip.x + clip.w) as f64) as i32);
        let (y0, y1) = ((a.1.min(b.1) - far).floor().max(clip.y as f64) as i32, (a.1.max(b.1) + far).ceil().min((clip.y + clip.h) as f64) as i32);
        for y in y0.max(0)..y1.min(self.fb.height) {
            let py = y as f64 + 0.5 - a.1;
            // only the part of the row near the line
            let (mut from, mut to) = (x0, x1);
            if dy.abs() > 1e-6 {
                let (t0, t1) = ((py - far) / dy, (py + far) / dy);
                let (lo, hi) = (a.0 + dx * t0.min(t1).clamp(0.0, 1.0), a.0 + dx * t0.max(t1).clamp(0.0, 1.0));
                from = from.max((lo.min(hi) - far) as i32);
                to = to.min((lo.max(hi) + far) as i32 + 1);
            }
            for x in from.max(0)..to.min(self.fb.width) {
                let px = x as f64 + 0.5 - a.0;
                let t = ((px * dx + py * dy) / len2).clamp(0.0, 1.0);
                let d = ((px - t * dx).powi(2) + (py - t * dy).powi(2)).sqrt();
                let c = (half + 0.5 - d).clamp(0.0, 1.0);
                if c > 0.0 {
                    self.fb.fill_rect_alpha(x, y, 1, 1, col, (c * 255.0) as u8);
                }
            }
        }
    }

    pub fn polyline(&mut self, pts: &[(f64, f64)], width: f64, col: [u8; 3], clip: Rect) {
        for p in pts.windows(2) {
            self.line(p[0], p[1], width, col, clip);
        }
    }

    pub fn dot(&mut self, x: f64, y: f64, r: f64, col: [u8; 3], clip: Rect) {
        self.line((x, y), (x, y), r * 2.0, col, clip);
    }

    /// A small square handle.
    pub fn handle(&mut self, x: f64, y: f64, col: [u8; 3], clip: Rect) {
        let (x, y) = (x.round() as i32, y.round() as i32);
        if clip.contains(x, y) {
            self.fb.fill_rect(x - 3, y - 3, 7, 7, col);
            self.fb.fill_rect(x - 2, y - 2, 5, 5, [255, 255, 255]);
        }
    }

    /// A gray checkerboard, for what is behind a transparent picture.
    pub fn checker(&mut self, r: Rect, clip: Rect) {
        let (a, b) = if self.dark { ([52, 56, 64], [66, 71, 80]) } else { ([255, 255, 255], [222, 226, 232]) };
        for y in r.y.max(clip.y).max(0)..(r.y + r.h).min(clip.y + clip.h).min(self.fb.height) {
            for x in r.x.max(clip.x).max(0)..(r.x + r.w).min(clip.x + clip.w).min(self.fb.width) {
                self.fb.put_px(x, y, if ((x - r.x) / 8 + (y - r.y) / 8) & 1 == 0 { a } else { b });
            }
        }
    }

    /// A picture (straight RGBA8) scaled into `r`, blended over what is there.
    pub fn image(&mut self, r: Rect, w: usize, h: usize, rgba: &[u8], clip: Rect) {
        if w == 0 || h == 0 || rgba.len() < w * h * 4 || r.w <= 0 || r.h <= 0 {
            return;
        }
        let (kx, ky) = (w as f32 / r.w as f32, h as f32 / r.h as f32);
        let same = w as i32 == r.w && h as i32 == r.h;
        for y in r.y.max(clip.y).max(0)..(r.y + r.h).min(clip.y + clip.h).min(self.fb.height) {
            let sy = ((y - r.y) as f32 + 0.5) * ky - 0.5;
            let y0 = sy.floor().max(0.0) as usize;
            let (y1, fy) = ((y0 + 1).min(h - 1), (sy - y0 as f32).clamp(0.0, 1.0));
            for x in r.x.max(clip.x).max(0)..(r.x + r.w).min(clip.x + clip.w).min(self.fb.width) {
                let di = (y as usize * self.fb.width as usize + x as usize) * 4;
                let p: [f32; 4] = if same {
                    let i = ((y - r.y) as usize * w + (x - r.x) as usize) * 4;
                    std::array::from_fn(|c| rgba[i + c] as f32)
                } else {
                    let sx = ((x - r.x) as f32 + 0.5) * kx - 0.5;
                    let x0 = sx.floor().max(0.0) as usize;
                    let (x1, fx) = ((x0 + 1).min(w - 1), (sx - x0 as f32).clamp(0.0, 1.0));
                    let at = |x: usize, y: usize, c: usize| rgba[(y * w + x) * 4 + c] as f32;
                    std::array::from_fn(|c| (at(x0, y0, c) * (1.0 - fx) + at(x1, y0, c) * fx) * (1.0 - fy) + (at(x0, y1, c) * (1.0 - fx) + at(x1, y1, c) * fx) * fy)
                };
                let a = p[3] / 255.0;
                for c in 0..3 {
                    let under = self.fb.pixels[di + c] as f32;
                    self.fb.pixels[di + c] = (p[c] * a + under * (1.0 - a) + 0.5) as u8;
                }
                self.fb.pixels[di + 3] = 255;
            }
        }
    }

    /// The outline of a selection.
    pub fn frame(&mut self, r: Rect, col: [u8; 3], clip: Rect) {
        self.fb.stroke_rect_clipped(r.x, r.y, r.w, r.h, col, clip);
    }
}

/// The side panel, filled from top to bottom. What has no room left is not drawn.
pub struct Panel<'p, 'a, A> {
    pub ui: &'p mut Ui<'a, A>,
    pub area: Rect,
    pub x: i32,
    pub w: i32,
    pub y: i32,
}

impl<'p, 'a, A: Clone> Panel<'p, 'a, A> {
    pub fn new(ui: &'p mut Ui<'a, A>, area: Rect) -> Self {
        ui.fb.fill_rect(area.x, area.y, area.w, area.h, ui.pal.sidebar);
        ui.fb.fill_rect(area.x, area.y, 1, area.h, ui.pal.border);
        Self { ui, area, x: area.x + 10, w: area.w - 20, y: area.y + 9 }
    }

    /// Room left, in pixels.
    pub fn left(&self) -> i32 {
        self.area.y + self.area.h - 6 - self.y
    }

    fn has(&self, h: i32) -> bool {
        self.left() >= h
    }

    pub fn title(&mut self, s: &str) {
        let h = self.ui.px(17.0);
        if self.has(h * 2) {
            let col = self.ui.pal.accent;
            self.ui.text(1, s, 10.0, self.x, self.y, self.w, col);
            self.y += h;
        }
    }

    pub fn space(&mut self, h: f32) {
        self.y += self.ui.px(h);
    }

    /// A card with lines of text; the first is a heading.
    pub fn card(&mut self, lines: &[String]) {
        let step = self.ui.px(16.0);
        let h = step * lines.len() as i32 + 12;
        if !self.has(h) {
            return;
        }
        let pal = self.ui.pal;
        self.ui.fb.fill_round_rect(self.x, self.y, self.w, h, 6, pal.card, Some(pal.border));
        for (i, s) in lines.iter().enumerate() {
            let (face, size, col) = if i == 0 { (1, 11.5, pal.ink) } else { (2, 10.0, pal.muted) };
            self.ui.text(face, s, size, self.x + 8, self.y + 6 + i as i32 * step, self.w - 14, col);
        }
        self.y += h + self.ui.px(9.0);
    }

    pub fn slider(&mut self, s: Slider<'_>) {
        let step = self.ui.px(27.0);
        if !self.has(step) {
            return;
        }
        let pal = self.ui.pal;
        let y = self.y;
        let bar = Rect::new(self.x + 4, y + self.ui.px(15.0), self.w - 8, 5);
        let spot = SliderSpot {
            id: s.id.into(),
            label: s.label.into(),
            bar,
            grab: Rect::new(bar.x - 6, bar.y - 8, bar.w + 12, 21),
            value: s.value,
            range: s.range,
            middle: s.default,
            digits: s.digits,
        };
        let text = spot.text(s.value);
        let tw = self.ui.text_width(2, &text, 10.0);
        let changed = (s.value - s.default).abs() > 1e-9;
        self.ui.text(0, s.label, 10.0, self.x, y, self.w - tw - 8, pal.ink);
        self.ui.text(2, &text, 10.0, self.x + self.w - tw, y, tw + 6, if changed { pal.accent } else { pal.muted });
        let at = |v: f64| bar.x + (((v - s.range.0) / (s.range.1 - s.range.0).max(1e-9)).clamp(0.0, 1.0) * bar.w as f64) as i32;
        let (knob, zero) = (at(s.value), at(s.default));
        self.ui.fb.fill_round_rect(bar.x, bar.y, bar.w, bar.h, 2, pal.btn, None);
        self.ui.fb.fill_rect(knob.min(zero), bar.y, (knob - zero).abs(), bar.h, pal.accent);
        self.ui.fb.fill_round_rect(knob - 5, bar.y - 3, 10, 11, 5, pal.accent, Some(pal.card));
        self.ui.sliders.push(spot);
        self.y += step;
    }

    /// Small buttons side by side, in as many rows as they need.
    pub fn chips(&mut self, items: &[(String, bool, Cmd<A>)]) {
        let h = self.ui.px(21.0);
        let mut x = self.x;
        if !self.has(h) {
            return;
        }
        for (label, on, action) in items {
            let w = (self.ui.text_width(0, label, 10.0) + self.ui.px(14.0)).min(self.w);
            if x > self.x && x + w > self.x + self.w {
                x = self.x;
                self.y += h + 4;
                if !self.has(h) {
                    return;
                }
            }
            let pal = self.ui.pal;
            let r = Rect::new(x, self.y, w, h);
            let (bg, fg) = if *on { (pal.accent, pal.accent_ink) } else { (pal.btn, pal.ink) };
            self.ui.fb.fill_round_rect(r.x, r.y, r.w, r.h, 5, bg, None);
            self.ui.text_mid(0, label, 10.0, r, fg);
            self.ui.hits.push((r, action.clone()));
            x += w + 4;
        }
        self.y += h + self.ui.px(8.0);
    }

    pub fn swatches(&mut self, colors: &[([u8; 3], bool, Cmd<A>)]) {
        let h = self.ui.px(20.0);
        if colors.is_empty() || !self.has(h) {
            return;
        }
        let n = colors.len() as i32;
        let w = (self.w - 4 * (n - 1)) / n;
        for (i, (col, on, action)) in colors.iter().enumerate() {
            let r = Rect::new(self.x + i as i32 * (w + 4), self.y, w, h);
            let edge = if *on { self.ui.pal.ink } else { self.ui.pal.border };
            self.ui.fb.fill_round_rect(r.x, r.y, r.w, r.h, 4, edge, None);
            let e = if *on { 2 } else { 1 };
            self.ui.fb.fill_round_rect(r.x + e, r.y + e, r.w - 2 * e, r.h - 2 * e, 3, *col, None);
            self.ui.hits.push((r, action.clone()));
        }
        self.y += h + self.ui.px(9.0);
    }

    /// Rows of a list; the rest is counted when there is no room. Returns how many were drawn.
    pub fn list(&mut self, rows: Vec<Row<A>>) -> usize {
        let h = self.ui.px(20.0);
        let total = rows.len();
        for (i, row) in rows.into_iter().enumerate() {
            let last = self.left() < h * 2 && i + 1 < total;
            if !self.has(h) || last {
                if self.has(h) {
                    let (s, col) = (format!("+ {}", total - i), self.ui.pal.muted);
                    self.ui.text(0, &s, 10.0, self.x + 8, self.y + 3, self.w, col);
                    self.y += h;
                }
                return i;
            }
            let pal = self.ui.pal;
            let r = Rect::new(self.x, self.y, self.w, h - 2);
            let (bg, fg) = if row.selected { (pal.accent, pal.accent_ink) } else { (pal.btn, if row.on { pal.ink } else { pal.muted }) };
            self.ui.fb.fill_round_rect(r.x, r.y, r.w, r.h, 4, bg, None);
            let x = r.x + 7 + row.depth * 10;
            let dot = row.color.unwrap_or(if row.on { pal.accent2 } else { pal.muted });
            self.ui.fb.fill_round_rect(x, r.y + r.h / 2 - 3, 7, 7, 3, dot, None);
            let nw = if row.note.is_empty() { 0 } else { self.ui.text_width(2, &row.note, 9.5) };
            let ty = r.y + (r.h - self.ui.px(10.0)) / 2 - 1;
            self.ui.text(0, &row.label, 10.0, x + 12, ty, (r.x + r.w - nw - 12 - x - 12).max(10), fg);
            if nw > 0 {
                self.ui.text(2, &row.note, 9.5, r.x + r.w - nw - 6, ty, nw + 6, if row.selected { pal.accent_ink } else { pal.muted });
            }
            if let Some(a) = row.action {
                self.ui.hits.push((r, a));
            }
            self.y += h;
        }
        total
    }

    /// A drawing that reports where the pointer is on it ([`crate::Craft::pad`]).
    pub fn pad(&mut self, id: &str, h: f32) -> Option<Rect> {
        let r = self.room(h)?;
        self.ui.pads.push((id.into(), r));
        Some(r)
    }

    /// Room for a drawing of its own.
    pub fn room(&mut self, h: f32) -> Option<Rect> {
        let h = self.ui.px(h);
        if !self.has(h) {
            return None;
        }
        let r = Rect::new(self.x, self.y, self.w, h);
        let pal = self.ui.pal;
        self.ui.fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, pal.card, Some(pal.border));
        self.y += h + self.ui.px(9.0);
        Some(r)
    }
}
