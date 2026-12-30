//! The stage, the timeline, the panel and the commands of AniCraft.

use anicraft_doc::{Easing, Element, ElementKind, LayerId, LayerKind, Rgba, TweenKind};
use anicraft_geom::{Affine, Vec2};
use craft_bz_app::tools::View;
use craft_bz_app::{
    Cmd, Craft, CraftPalette, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, big, bz_win, group, save_document, stack,
};
use serde_json::{Value as Json, json};

use crate::movie::Movie;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tool {
    Select,
    Rect,
    Oval,
    Star,
    Line,
    Pencil,
    Brush,
    Eraser,
    Text,
}

const TOOLS: [(Tool, &str, &str); 9] = [
    (Tool::Select, "Pilih", "Select"),
    (Tool::Rect, "Kotak", "Rectangle"),
    (Tool::Oval, "Oval", "Oval"),
    (Tool::Star, "Bintang", "Star"),
    (Tool::Line, "Garis", "Line"),
    (Tool::Pencil, "Pensil", "Pencil"),
    (Tool::Brush, "Kuas", "Brush"),
    (Tool::Eraser, "Hapus", "Eraser"),
    (Tool::Text, "Teks", "Text"),
];

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Object,
    Motion,
    Layers,
    Style,
    Stage,
    Library,
}

const SECTIONS: [(Section, &str, &str); 6] = [
    (Section::Object, "Objek", "Object"),
    (Section::Motion, "Gerak", "Motion"),
    (Section::Layers, "Layer", "Layers"),
    (Section::Style, "Gaya", "Style"),
    (Section::Stage, "Panggung", "Stage"),
    (Section::Library, "Pustaka", "Library"),
];

const EASES: [(&str, &str, &str); 10] = [
    ("Linear", "Lurus", "Linear"),
    ("Sine", "Lembut", "Sine"),
    ("Quad", "Kuadrat", "Quad"),
    ("Cubic", "Kubik", "Cubic"),
    ("Quart", "Quart", "Quart"),
    ("Quint", "Quint", "Quint"),
    ("Circ", "Lingkaran", "Circular"),
    ("Back", "Ancang-ancang", "Back"),
    ("Bounce", "Pantul", "Bounce"),
    ("Elastic", "Kenyal", "Elastic"),
];

const WAYS: [(&str, &str, &str); 3] = [("In", "Masuk", "In"), ("Out", "Keluar", "Out"), ("InOut", "Dua arah", "In-out")];

const COLORS: [u32; 16] = [
    0xffffff, 0x1f2937, 0xef4444, 0xf97316, 0xfacc15, 0x22c55e, 0x14b8a6, 0x3b82f6, 0x6366f1, 0xa855f7, 0xec4899, 0x92400e, 0xfde68a, 0xbae6fd, 0xbbf7d0, 0x94a3b8,
];

const STAGES: [(&str, u32, u32); 4] = [("16:9", 1280, 720), ("1:1", 1080, 1080), ("9:16", 720, 1280), ("4:3", 960, 720)];

/// Examples and templates: id, Indonesian, English.
const STARTS: [(&str, &str, &str); 7] = [
    ("empty", "Kosong", "Empty"),
    ("kite", "Layang-layang", "Kite"),
    ("demo", "Bola pantul", "Bouncing ball"),
    ("arm", "Lengan berangkai", "Linked arm"),
    ("storyboard", "Papan cerita", "Storyboard"),
    ("character-turnaround", "Putaran tokoh", "Turnaround"),
    ("lip-sync", "Bentuk mulut", "Lip sync"),
];

#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    Start(usize),
    Tool(Tool),
    Section(Section),
    Play,
    Go(u32),
    Step(i32),
    Key(bool),
    /// Longer or shorter by one frame.
    Frames(bool),
    ClearKey,
    Tween(&'static str),
    Untween,
    Ease(usize),
    Way(usize),
    Onion,
    Layer(LayerId),
    Eye(LayerId),
    Lock(LayerId),
    NewLayer,
    DropLayer,
    LayerUp(bool),
    Mask,
    Camera,
    Color(u32),
    Target(bool),
    NoPaint,
    Order(bool),
    Flip(bool),
    Copy,
    Paste,
    Double,
    Delete,
    Symbol,
    Apart,
    Place(u64),
    Stage(u32, u32),
    Loop,
    Fit,
    Zoom(f64),
    Export(&'static str),
}

enum Grab {
    /// Selected artwork; `moved`: the gesture has begun.
    Move { at: (f64, f64), moved: bool },
    Scale { center: (f64, f64), from: f64, done: f64 },
    Turn { center: (f64, f64), done: f64 },
    /// A shape being drawn.
    Shape { from: (f64, f64), to: (f64, f64) },
    Stroke(Vec<(f64, f64)>),
    Scrub,
    Key { layer: LayerId, from: u32, to: u32 },
    Pan(i32, i32),
}

pub struct AniCraft {
    pub movie: Movie,
    pub tool: Tool,
    pub section: Section,
    pub view: View,
    pub fill: Option<u32>,
    pub stroke: Option<u32>,
    pub width: f64,
    pub onion: bool,
    /// Colors go to the outline instead of the fill.
    outline: bool,
    ease: usize,
    way: usize,
    grab: Option<Grab>,
    /// Frames area of the timeline, one frame's width, first frame shown, height of a row, first row shown.
    pub cells: Rect,
    pub cell: f64,
    first: u32,
    row: i32,
    top: usize,
    last: (i32, i32),
    news: Option<String>,
}

fn hex(c: u32) -> String {
    format!("#{c:06x}")
}

fn rgb(c: u32) -> [u8; 3] {
    [(c >> 16) as u8, (c >> 8) as u8, c as u8]
}

fn bytes(c: Rgba) -> [u8; 3] {
    [c.r, c.g, c.b].map(|v| (v.clamp(0.0, 1.0) * 255.0) as u8)
}

fn kind_name(e: &Element, l: Lang) -> &'static str {
    match &e.kind {
        ElementKind::Shape(_) => l.t("Bentuk", "Shape"),
        ElementKind::Symbol { .. } => l.t("Simbol", "Symbol"),
        ElementKind::Text(_) => l.t("Teks", "Text"),
        ElementKind::Camera => l.t("Kamera", "Camera"),
        ElementKind::Group { .. } => l.t("Grup", "Group"),
    }
}

impl AniCraft {
    /// The selected elements as they are at the playhead.
    pub fn picked(&self) -> Vec<Element> {
        let ids: Vec<_> = self.movie.s.selection.iter().map(|x| x.1).collect();
        self.movie.s.visible_elements().iter().filter(|e| ids.contains(&e.id)).map(|e| e.as_ref().clone()).collect()
    }

    /// The box around the selection on the stage: x0, y0, x1, y1.
    pub fn bounds(&self) -> Option<[f64; 4]> {
        let mut all: Option<[f64; 4]> = None;
        for (_, id) in self.movie.s.selection.iter() {
            let r = self.movie.s.element_bounds(id);
            if r.is_empty() {
                continue;
            }
            let r = [r.min.x, r.min.y, r.max.x, r.max.y].map(f64::from);
            all = Some(all.map_or(r, |a| [a[0].min(r[0]), a[1].min(r[1]), a[2].max(r[2]), a[3].max(r[3])]));
        }
        all
    }

    fn span(&self) -> Option<(u32, u32, Option<Easing>, Option<TweenKind>, bool)> {
        let k = self.movie.s.active_layer()?.keyframe_at(self.movie.s.frame)?;
        Some((k.start, k.duration, k.tween.as_ref().map(|t| t.easing.clone()), k.tween.as_ref().map(|t| t.kind), k.motion.is_some()))
    }

    fn ease_name(&self) -> String {
        if self.ease == 0 { "Linear".into() } else { format!("{}{}", EASES[self.ease].0, WAYS[self.way].0) }
    }

    fn style(&self) -> Json {
        json!({"fill": self.fill.map(hex), "stroke": self.stroke.map(hex), "stroke_width": self.width, "object": true})
    }

    /// Run one command and say what went wrong.
    fn go(&mut self, id: &str, p: Json, good: &str, l: Lang) -> String {
        match self.movie.run(id, p) {
            Ok(_) => good.into(),
            Err(e) => format!("{}: {e}", l.t("Tidak bisa", "Cannot")),
        }
    }

    /// Commit what was drawn from `a` to `b`.
    fn shape(&mut self, a: (f64, f64), b: (f64, f64)) -> Result<(), String> {
        let (x, y, w, h) = (a.0.min(b.0), a.1.min(b.1), (a.0 - b.0).abs(), (a.1 - b.1).abs());
        let mut p = self.style();
        let long = (w * w + h * h).sqrt();
        if long < 3.0 {
            return Ok(());
        }
        let id = match self.tool {
            Tool::Rect | Tool::Oval => {
                for (k, v) in [("x", x), ("y", y), ("w", w.max(1.0)), ("h", h.max(1.0))] {
                    p[k] = json!(v);
                }
                if self.tool == Tool::Rect { "draw.rect" } else { "draw.ellipse" }
            }
            Tool::Star => {
                for (k, v) in [("cx", a.0), ("cy", a.1), ("outer", long)] {
                    p[k] = json!(v);
                }
                "draw.star"
            }
            Tool::Line => {
                p = json!({"x0": a.0, "y0": a.1, "x1": b.0, "y1": b.1, "stroke": hex(self.stroke.unwrap_or(0x1f2937)), "stroke_width": self.width, "object": true});
                "draw.line"
            }
            _ => return Ok(()),
        };
        self.movie.run(id, p).map(drop)
    }

    fn stroke_done(&mut self, pts: &[(f64, f64)]) -> Result<(), String> {
        let list: Vec<_> = pts.iter().map(|p| json!([p.0, p.1])).collect();
        let (id, p) = match self.tool {
            Tool::Pencil => ("draw.freehand", json!({"points": list, "mode": "smooth", "stroke": hex(self.stroke.unwrap_or(0x1f2937)), "stroke_width": self.width, "object": true})),
            Tool::Brush => ("draw.brush", json!({"points": list, "size": self.width * 3.0, "fill": hex(self.fill.or(self.stroke).unwrap_or(0x1f2937)), "object": true})),
            _ => ("draw.erase", json!({"points": list, "size": self.width * 4.0})),
        };
        self.movie.run(id, p).map(drop)
    }

    fn frame_at(&self, x: i32) -> u32 {
        (self.first as f64 + (x - self.cells.x) as f64 / self.cell.max(1.0)).max(0.0) as u32
    }

    fn row_at(&self, y: i32) -> Option<usize> {
        let k = (y - self.cells.y).checked_div(self.row.max(1)).filter(|_| y >= self.cells.y)? as usize + self.top;
        (k < self.movie.s.doc.timeline(self.movie.s.scene).layers.len()).then_some(k)
    }

    fn draw_stage(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let stage = self.movie.s.doc.stage;
        let page = (stage.width as f64, stage.height as f64);
        self.view.area = area;
        if self.view.page != page {
            self.view.page = page;
            self.view.fit();
        }
        let (s, o) = (self.view.scale(), self.view.to_screen(0.0, 0.0));
        ui.fb.fill_rect(area.x, area.y, area.w, area.h, ui.pal.desk);
        let page = self.view.page_rect();
        let clip = |a: Rect| {
            let (x, y) = (a.x.max(area.x), a.y.max(area.y));
            Rect::new(x, y, ((a.x + a.w).min(area.x + area.w) - x).max(0), ((a.y + a.h).min(area.y + area.h) - y).max(0))
        };
        let paper = clip(page);
        ui.fb.fill_rect(paper.x, paper.y, paper.w, paper.h, bytes(stage.background));
        let at = Affine { m: [s as f32, 0.0, 0.0, s as f32, (o.0 - area.x as f64) as f32, (o.1 - area.y as f64) as f32] };
        let onion = if self.onion { 2 } else { 0 };
        let px = self.movie.picture(area.w.max(1) as u32, area.h.max(1) as u32, at, onion);
        ui.image(area, area.w.max(1) as usize, area.h.max(1) as usize, px, area);
        // what lies beside the stage is not in the film
        for r in [
            Rect::new(area.x, area.y, area.w, page.y - area.y),
            Rect::new(area.x, page.y + page.h, area.w, area.y + area.h - page.y - page.h),
            Rect::new(area.x, page.y, page.x - area.x, page.h),
            Rect::new(page.x + page.w, page.y, area.x + area.w - page.x - page.w, page.h),
        ] {
            let r = clip(r);
            if r.w > 0 && r.h > 0 {
                ui.fb.fill_rect_alpha(r.x, r.y, r.w, r.h, ui.pal.desk, 205);
            }
        }
        ui.frame(page, ui.pal.border, area);
        if self.movie.playing() {
            return;
        }
        let acc = ui.pal.accent;
        if let Some(b) = self.bounds() {
            let (p, q) = (self.view.to_screen(b[0], b[1]), self.view.to_screen(b[2], b[3]));
            let r = Rect::new(p.0 as i32, p.1 as i32, (q.0 - p.0) as i32, (q.1 - p.1) as i32);
            ui.frame(r, acc, area);
            if self.tool == Tool::Select {
                for (x, y) in [p, (q.0, p.1), q, (p.0, q.1)] {
                    ui.handle(x, y, acc, area);
                }
                let mid = (p.0 + q.0) / 2.0;
                ui.line((mid, p.1), (mid, p.1 - 20.0), 1.0, acc, area);
                ui.dot(mid, p.1 - 20.0, 5.0, acc, area);
            }
        }
        match &self.grab {
            Some(Grab::Shape { from, to }) => {
                let (a, b) = (self.view.to_screen(from.0, from.1), self.view.to_screen(to.0, to.1));
                match self.tool {
                    Tool::Line => ui.line(a, b, 2.0, acc, area),
                    Tool::Star => {
                        let r = ((a.0 - b.0).powi(2) + (a.1 - b.1).powi(2)).sqrt();
                        let pts: Vec<_> = (0..=10)
                            .map(|i| {
                                let (t, r) = (std::f64::consts::PI * (i as f64 / 5.0 - 0.5), if i % 2 == 0 { r } else { r * 0.5 });
                                (a.0 + t.cos() * r, a.1 + t.sin() * r)
                            })
                            .collect();
                        ui.polyline(&pts, 1.6, acc, area);
                    }
                    Tool::Oval => {
                        let (cx, cy, rx, ry) = ((a.0 + b.0) / 2.0, (a.1 + b.1) / 2.0, (a.0 - b.0).abs() / 2.0, (a.1 - b.1).abs() / 2.0);
                        let pts: Vec<_> = (0..=36).map(|i| i as f64 / 36.0 * std::f64::consts::TAU).map(|t| (cx + t.cos() * rx, cy + t.sin() * ry)).collect();
                        ui.polyline(&pts, 1.6, acc, area);
                    }
                    _ => ui.frame(Rect::new(a.0.min(b.0) as i32, a.1.min(b.1) as i32, (a.0 - b.0).abs() as i32, (a.1 - b.1).abs() as i32), acc, area),
                }
            }
            Some(Grab::Stroke(pts)) => {
                let pts: Vec<_> = pts.iter().map(|p| self.view.to_screen(p.0, p.1)).collect();
                let (w, c) = match self.tool {
                    Tool::Brush => (self.width * 3.0 * s, rgb(self.fill.or(self.stroke).unwrap_or(0x1f2937))),
                    Tool::Eraser => (self.width * 4.0 * s, ui.pal.muted),
                    _ => (self.width * s, rgb(self.stroke.unwrap_or(0x1f2937))),
                };
                ui.polyline(&pts, w.max(1.0), c, area);
            }
            _ => {}
        }
    }

    fn draw_timeline(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        let (pal, l) = (ui.pal, ui.lang);
        ui.fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        ui.fb.fill_rect(r.x, r.y, r.w, 1, pal.border);
        let head = ui.px(24.0);
        self.row = ui.px(19.0);
        let names = ui.px(if r.w < 480 { 122.0 } else { 168.0 });
        self.cells = Rect::new(r.x + names, r.y + head, r.w - names - 6, r.h - head - 2);
        let s = &self.movie.s;
        let count = s.frame_count().max(1);
        // the whole film when its frames stay wide enough to hit
        self.cell = (self.cells.w as f64 / (count as f64 + 6.0)).clamp(6.0, 16.0);
        let shown = (self.cells.w as f64 / self.cell) as u32;
        if s.frame < self.first {
            self.first = s.frame;
        } else if s.frame + 3 > self.first + shown {
            self.first = s.frame + 3 - shown;
        }
        if count + 6 <= shown {
            self.first = 0;
        }
        let layers = &s.doc.timeline(s.scene).layers;
        let rows = (self.cells.h / self.row).max(1) as usize;
        let active = s.active_layer_index().unwrap_or(0);
        self.top = self.top.min(layers.len().saturating_sub(rows)).min(active).max((active + 1).saturating_sub(rows));
        // transport
        let b = ui.px(20.0);
        let mut x = r.x + 6;
        let playing = self.movie.playing();
        for (k, act) in [Act::Go(0), Act::Play, Act::Step(1)].into_iter().enumerate() {
            let q = Rect::new(x, r.y + (head - b) / 2 + 1, if k == 1 { b + 8 } else { b }, b);
            ui.button(q, "", k == 1, act);
            let c = if k == 1 { pal.accent_ink } else { pal.ink };
            let (cx, cy, u) = (q.x + q.w / 2, q.y + q.h / 2, ui.px(4.5));
            if k == 1 && playing {
                ui.fb.fill_rect(cx - u, cy - u, u - 1, 2 * u, c);
                ui.fb.fill_rect(cx + 1, cy - u, u - 1, 2 * u, c);
            } else {
                let dir = if k == 0 { -1 } else { 1 };
                for i in 0..=2 * u {
                    let half = u - (i / 2);
                    ui.fb.fill_rect(cx + dir * (i - u), cy - half, 1, 2 * half + 1, c);
                }
                if k != 1 {
                    ui.fb.fill_rect(cx + dir * u, cy - u, 2, 2 * u + 1, c);
                }
            }
            x += q.w + 4;
        }
        let now = format!("{}/{count}", s.frame + 1);
        ui.text(2, &now, 9.5, x + 2, r.y + head / 2 - 5, self.cells.x - x - 4, pal.accent);
        // ruler
        let step = if self.cell >= 9.0 { 5 } else { 10 };
        for f in self.first..self.first + shown {
            let fx = self.cells.x + ((f - self.first) as f64 * self.cell) as i32;
            if (f + 1) % step == 0 || f == 0 {
                ui.fb.fill_rect(fx, r.y + head - 5, 1, 5, pal.muted);
                ui.text(2, &(f + 1).to_string(), 8.0, fx + 2, r.y + 4, 40, pal.muted);
            }
        }
        let fps = f64::from(s.doc.stage.fps);
        let mut hits = Vec::new();
        for (k, layer) in layers.iter().enumerate().skip(self.top).take(rows) {
            let y = self.cells.y + (k - self.top) as i32 * self.row;
            let (on, h) = (layer.id == s.layer, self.row - 1);
            ui.fb.fill_rect(r.x, y, names - 2, h, if on { pal.btn_active } else { pal.card });
            ui.fb.fill_rect(r.x, y, 3, h, bytes(layer.color));
            let mid = y + h / 2;
            let eye = Rect::new(r.x + 6, y, ui.px(15.0), h);
            ui.dot(f64::from(eye.x + eye.w / 2), f64::from(mid), 3.6, if !layer.visible { pal.border } else if on { pal.accent_ink } else { pal.accent }, r);
            let lock = Rect::new(eye.x + eye.w, y, ui.px(14.0), h);
            let c = if layer.locked { pal.accent2 } else if on { craft_bz_app::mix(pal.accent, pal.accent_ink, 0.45) } else { pal.border };
            ui.fb.fill_rect(lock.x + 2, mid - 1, 7, 5, c);
            ui.frame(Rect::new(lock.x + 3, mid - 4, 5, 5), c, r);
            let mark = match layer.kind {
                LayerKind::Mask => "◐ ",
                LayerKind::Guide => "· ",
                LayerKind::Camera => "◉ ",
                LayerKind::Folder => "▸ ",
                _ => "",
            };
            let nx = lock.x + lock.w + 2;
            ui.text(u8::from(on), &format!("{mark}{}", layer.name), 9.5, nx, y + (h - ui.px(11.0)) / 2, r.x + names - nx - 4, if on { pal.accent_ink } else { pal.ink });
            hits.push((Rect::new(nx, y, r.x + names - nx - 2, h), Act::Layer(layer.id)));
            hits.push((eye, Act::Eye(layer.id)));
            hits.push((lock, Act::Lock(layer.id)));
            ui.fb.fill_rect(self.cells.x, y, self.cells.w, h, pal.bar);
            for key in &layer.keyframes {
                let end = key.start + key.duration;
                if end <= self.first || key.start >= self.first + shown {
                    continue;
                }
                let at = |f: u32| self.cells.x + (f.saturating_sub(self.first) as f64 * self.cell) as i32;
                let (x0, x1) = (at(key.start.max(self.first)), at(end.min(self.first + shown)));
                let base = match (&key.tween, key.motion.is_some()) {
                    (_, true) => [70, 130, 200],
                    (Some(t), _) if t.kind == TweenKind::Shape => [74, 160, 98],
                    (Some(_), _) => [128, 104, 196],
                    _ if key.elements.is_empty() && key.sound.is_none() => pal.card,
                    _ => pal.btn,
                };
                ui.fb.fill_rect(x0, y + 1, (x1 - x0 - 1).max(1), h - 2, base);
                if let Some(snd) = &key.sound {
                    // the sound as a row of bars of its loudness
                    if let Some(pcm) = s.doc.sound(snd.sound).and_then(|x| x.decoded()).map(|d| d.pcm.clone()) {
                        let per = (f64::from(pcm.rate) / fps * 0.5).max(1.0);
                        let mut fx = x0;
                        while fx < x1 - 2 {
                            let i = (f64::from(self.first) + f64::from(fx - self.cells.x) / self.cell - f64::from(key.start)) * f64::from(pcm.rate) / fps;
                            let top = (0..24).map(|j| pcm.frame((i + per * f64::from(j) / 24.0) as usize)).fold(0f32, |m, v| m.max(v.0.abs()).max(v.1.abs()));
                            let bar = ((top * 2.2).min(1.0) * (h - 4) as f32) as i32;
                            ui.fb.fill_rect(fx, mid - bar / 2, 2, bar.max(1), pal.accent2);
                            fx += 3;
                        }
                    }
                } else if key.tween.is_some() || key.motion.is_some() {
                    ui.fb.fill_rect(x0 + self.cell as i32, mid, (x1 - x0 - self.cell as i32 - 3).max(0), 1, [235, 235, 245]);
                }
                if key.start >= self.first {
                    let (cx, c) = (f64::from(x0) + self.cell / 2.0, if key.elements.is_empty() { pal.muted } else { pal.ink });
                    let c = if key.tween.is_some() || key.motion.is_some() { [250, 250, 255] } else { c };
                    ui.dot(cx, f64::from(mid), 2.9, c, r);
                }
            }
        }
        // the playhead
        let px = self.cells.x + ((s.frame - self.first.min(s.frame)) as f64 * self.cell) as i32;
        let red = [240, 82, 82];
        ui.fb.fill_rect(px, r.y + 2, self.cell as i32, ui.px(14.0), red);
        ui.fb.fill_rect(px + self.cell as i32 / 2, r.y + 2, 1, r.h - 4, red);
        if let Some(Grab::Key { to, .. }) = &self.grab {
            let kx = self.cells.x + (to.saturating_sub(self.first) as f64 * self.cell) as i32;
            ui.frame(Rect::new(kx, self.cells.y, self.cell as i32, self.cells.h), pal.accent2, r);
        }
        for (q, act) in hits {
            ui.hit(q, act);
        }
        if layers.is_empty() {
            ui.text(0, l.t("Belum ada layer", "No layers yet"), 10.0, self.cells.x + 6, self.cells.y + 5, 200, pal.muted);
        }
    }

    fn object_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let all = self.picked();
        let Some(e) = all.first() else {
            p.card(&[
                l.t("Belum ada yang terpilih", "Nothing selected").into(),
                l.t("Klik gambar di panggung,", "Click artwork on the stage,").into(),
                l.t("atau pilih alat lalu seret.", "or pick a tool and drag.").into(),
            ]);
            return;
        };
        let name = if e.name.is_empty() { kind_name(e, l).to_string() } else { e.name.clone() };
        p.card(&[if all.len() > 1 { format!("{} {}", all.len(), l.t("objek", "objects")) } else { name }, format!("{} · frame {}", kind_name(e, l), self.movie.s.frame + 1)]);
        let d = e.transform.decompose();
        let (w, h) = self.view.page;
        let deg = f64::from(d.rotation.to_degrees());
        let row = |p: &mut Panel<'_, '_, Act>, id: &str, label: &str, v: f64, range: (f64, f64), default: f64, digits: usize| p.slider(Slider { id, label, value: v, range, default, digits: digits as _ });
        row(p, "x", "X", f64::from(d.tx), (-w * 0.25, w * 1.25), w / 2.0, 0);
        row(p, "y", "Y", f64::from(d.ty), (-h * 0.25, h * 1.25), h / 2.0, 0);
        row(p, "scale", l.t("Skala %", "Scale %"), f64::from(d.sx) * 100.0, (5.0, 300.0), 100.0, 0);
        row(p, "turn", l.t("Putar", "Rotation"), deg, (-180.0, 180.0), 0.0, 0);
        row(p, "alpha", l.t("Keburaman %", "Opacity %"), f64::from(e.color.transform().mul[3]) * 100.0, (0.0, 100.0), 100.0, 0);
        self.colors(p);
        p.chips(&[
            (l.t("Ke depan", "Front").into(), false, Cmd::App(Act::Order(true))),
            (l.t("Ke belakang", "Back").into(), false, Cmd::App(Act::Order(false))),
            (l.t("Cermin", "Mirror").into(), false, Cmd::App(Act::Flip(true))),
            (l.t("Balik", "Flip").into(), false, Cmd::App(Act::Flip(false))),
        ]);
        p.chips(&[
            (l.t("Gandakan", "Duplicate").into(), false, Cmd::App(Act::Double)),
            (l.t("Hapus", "Delete").into(), false, Cmd::App(Act::Delete)),
            (l.t("Jadikan simbol", "Make symbol").into(), false, Cmd::App(Act::Symbol)),
            (l.t("Uraikan", "Break apart").into(), false, Cmd::App(Act::Apart)),
        ]);
    }

    fn colors(&self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&[
            (l.t("Isi", "Fill").into(), !self.outline, Cmd::App(Act::Target(false))),
            (l.t("Garis tepi", "Outline").into(), self.outline, Cmd::App(Act::Target(true))),
            (l.t("Tanpa warna", "None").into(), if self.outline { self.stroke } else { self.fill }.is_none(), Cmd::App(Act::NoPaint)),
        ]);
        let now = if self.outline { self.stroke } else { self.fill };
        let row: Vec<_> = COLORS.iter().map(|c| (rgb(*c), now == Some(*c), Cmd::App(Act::Color(*c)))).collect();
        p.swatches(&row);
    }

    fn motion_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some((start, len, ease, kind, motion)) = self.span() else {
            p.card(&[l.t("Tidak ada frame di sini", "No frames here").into(), l.t("Tambah frame di Tab Animasi.", "Add frames on the Animate tab.").into()]);
            return;
        };
        let what = match (kind, motion) {
            (_, true) => l.t("gerak", "motion tween"),
            (Some(TweenKind::Shape), _) => l.t("antar-bentuk", "shape tween"),
            (Some(_), _) => l.t("klasik", "classic tween"),
            _ => l.t("diam", "still"),
        };
        p.card(&[format!("Frame {}–{}", start + 1, start + len), format!("{len} frame · {what}")]);
        p.chips(&[
            (l.t("Klasik", "Classic").into(), matches!(kind, Some(TweenKind::Classic)), Cmd::App(Act::Tween("timeline.create_tween"))),
            (l.t("Bentuk", "Shape").into(), matches!(kind, Some(TweenKind::Shape)), Cmd::App(Act::Tween("timeline.create_shape_tween"))),
            (l.t("Gerak", "Motion").into(), motion, Cmd::App(Act::Tween("timeline.create_motion_tween"))),
            (l.t("Tanpa", "None").into(), kind.is_none() && !motion, Cmd::App(Act::Untween)),
        ]);
        p.title(l.t("LAJU GERAK", "EASING"));
        if let Some(r) = p.pad("ease", 96.0) {
            p.ui.fb.fill_rect(r.x, r.y, r.w, r.h, p.ui.pal.card);
            p.ui.frame(r, p.ui.pal.border, r);
            let ease = ease.unwrap_or_else(|| Easing::from_name(&self.ease_name()).unwrap_or_default());
            let (w, h) = (f64::from(r.w - 24), f64::from(r.h) * 0.56);
            let base = f64::from(r.y) + f64::from(r.h) * 0.78;
            for y in [base, base - h] {
                p.ui.line((f64::from(r.x + 8), y), (f64::from(r.x + r.w - 8), y), 1.0, p.ui.pal.border, r);
            }
            let pts: Vec<_> = (0..=48).map(|i| i as f32 / 48.0).map(|t| (f64::from(r.x + 12) + f64::from(t) * w, base - f64::from(ease.apply(t)) * h)).collect();
            p.ui.polyline(&pts, 2.0, p.ui.pal.accent, r);
            let t = if len > 1 { f64::from(self.movie.s.frame - start) / f64::from(len) } else { 0.0 };
            p.ui.dot(f64::from(r.x + 12) + t * w, base - f64::from(ease.apply(t as f32)) * h, 4.0, p.ui.pal.accent2, r);
        }
        let chips: Vec<_> = EASES.iter().enumerate().map(|(i, e)| (l.t(e.1, e.2).to_string(), i == self.ease, Cmd::App(Act::Ease(i)))).collect();
        p.chips(&chips);
        let ways: Vec<_> = WAYS.iter().enumerate().map(|(i, w)| (l.t(w.1, w.2).to_string(), i == self.way && self.ease > 0, Cmd::App(Act::Way(i)))).collect();
        p.chips(&ways);
    }
}

impl Craft for AniCraft {
    type Act = Act;
    const NAME: &'static str = "AniCraft";
    const VERSION: &'static str = "0.4.0";
    const BADGE: &'static str = "An";
    const OPENS: &'static [&'static str] = &["anicraft", "json", "lottie", "fla", "svg", "png", "jpg", "jpeg", "wav", "ogg", "mp3"];

    fn new(_l: Lang) -> Self {
        Self {
            movie: Movie::new(),
            tool: Tool::Select,
            section: Section::Motion,
            view: View::new((1280.0, 720.0)),
            fill: Some(0x3b82f6),
            stroke: None,
            width: 6.0,
            onion: false,
            outline: false,
            ease: 1,
            way: 2,
            grab: None,
            cells: Rect::new(0, 0, 0, 0),
            cell: 10.0,
            first: 0,
            row: 19,
            top: 0,
            last: (0, 0),
            news: None,
        }
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [251, 113, 90], [250, 204, 21]) } else { CraftPalette::new(false, [214, 69, 50], [202, 138, 4]) }
    }

    fn subtitle(&self, l: Lang) -> String {
        let s = &self.movie.s.doc.stage;
        format!("{}x{} · {} fps · {}", s.width, s.height, s.fps, l.t("animasi 2D", "2D animation"))
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::TrendingUp, Act::Play)
    }

    fn tabs(&self, l: Lang, _device: DeviceClass) -> Vec<Tab<Act>> {
        let b = big::<Act>;
        let large = |x: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(x);
        let two = |top: Vec<_>, bottom: Vec<_>| RibbonColumn::Cluster2 { top, bottom };
        let tab = |title: &str, is_file: bool, groups| Tab { title: title.into(), is_file, groups };
        let tool = |i: usize| b(l.t(TOOLS[i].1, TOOLS[i].2), Icon::None, 64, Act::Tool(TOOLS[i].0)).active(self.tool == TOOLS[i].0);
        let start = |i: usize| b(l.t(STARTS[i].1, STARTS[i].2), Icon::None, 96, Act::Start(i));
        let sec = |s: Section, w: i32| {
            let (_, id, en) = SECTIONS.iter().find(|x| x.0 == s).copied().unwrap_or(SECTIONS[0]);
            b(l.t(id, en), Icon::None, w, Act::Section(s)).active(self.section == s)
        };
        let out = |name: &str, ext: &'static str| b(name, Icon::None, 62, Act::Export(ext));
        let layer = self.movie.s.active_layer();
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(l.t("Mulai", "Start"), vec![two(vec![start(0), start(1), start(2)], vec![start(3), start(4), start(6)])]),
                    group(l.t("Simpan", "Save"), vec![large(b(".anicraft", Icon::Save, 66, Act::Export("anicraft")))]),
                    group(
                        l.t("Ekspor", "Export"),
                        vec![two(vec![out("GIF", "gif"), out("Lottie", "json"), out("HTML", "html")], vec![out("WebP", "webp"), out("Sprite", "sheet"), out("SVG", "svg")]), large(b("PNG", Icon::Export, 46, Act::Export("png")))],
                    ),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(l.t("Putar", "Play"), vec![large(b(if self.movie.playing() { "Stop" } else { l.t("Putar", "Play") }, Icon::TrendingUp, 52, Act::Play).accent(true))]),
                    group(l.t("Alat", "Tools"), vec![two((0..5).map(tool).collect(), (5..9).map(tool).collect())]),
                    group(
                        l.t("Papan klip", "Clipboard"),
                        vec![stack(b(l.t("Salin", "Copy"), Icon::None, 60, Act::Copy), b(l.t("Tempel", "Paste"), Icon::None, 60, Act::Paste)), stack(b(l.t("Gandakan", "Duplicate"), Icon::None, 72, Act::Double), b(l.t("Hapus", "Delete"), Icon::None, 72, Act::Delete))],
                    ),
                ],
            ),
            tab(
                l.t("Animasi", "Animate"),
                false,
                vec![
                    group(
                        "Frame",
                        vec![
                            large(b(l.t("Kunci", "Keyframe"), Icon::Spark, 62, Act::Key(false)).accent(true)),
                            stack(b(l.t("Kunci kosong", "Blank key"), Icon::None, 88, Act::Key(true)), b(l.t("Hapus kunci", "Clear key"), Icon::None, 88, Act::ClearKey)),
                            stack(b("+ frame", Icon::None, 62, Act::Frames(true)), b("- frame", Icon::None, 62, Act::Frames(false))),
                        ],
                    ),
                    group(
                        l.t("Gerak antar-kunci", "Tween"),
                        vec![two(
                            vec![b(l.t("Klasik", "Classic"), Icon::None, 62, Act::Tween("timeline.create_tween")), b(l.t("Bentuk", "Shape"), Icon::None, 62, Act::Tween("timeline.create_shape_tween"))],
                            vec![b(l.t("Gerak", "Motion"), Icon::None, 62, Act::Tween("timeline.create_motion_tween")), b(l.t("Tanpa", "None"), Icon::None, 62, Act::Untween)],
                        )],
                    ),
                    group(l.t("Bantu", "Aids"), vec![stack(b(l.t("Bayangan", "Onion skin"), Icon::None, 78, Act::Onion).active(self.onion), b(l.t("Ulang", "Loop"), Icon::None, 78, Act::Loop).active(self.movie.looped)), large(sec(Section::Motion, 56))]),
                ],
            ),
            tab(
                "Layer",
                false,
                vec![
                    group(
                        "Layer",
                        vec![
                            large(b(l.t("Layer baru", "New layer"), Icon::Paper, 70, Act::NewLayer).accent(true)),
                            stack(b(l.t("Naik", "Up"), Icon::None, 56, Act::LayerUp(true)), b(l.t("Turun", "Down"), Icon::None, 56, Act::LayerUp(false))),
                            stack(b(l.t("Hapus", "Delete"), Icon::None, 60, Act::DropLayer), b(l.t("Masker", "Mask"), Icon::None, 60, Act::Mask).active(layer.is_some_and(|x| x.kind == LayerKind::Mask))),
                        ],
                    ),
                    group(
                        l.t("Susunan", "Arrange"),
                        vec![stack(b(l.t("Ke depan", "To front"), Icon::None, 80, Act::Order(true)), b(l.t("Ke belakang", "To back"), Icon::None, 80, Act::Order(false))), stack(b(l.t("Jadi simbol", "To symbol"), Icon::None, 78, Act::Symbol), b(l.t("Uraikan", "Break apart"), Icon::None, 78, Act::Apart))],
                    ),
                    group(l.t("Kamera", "Camera"), vec![large(b(l.t("Kamera", "Camera"), Icon::None, 58, Act::Camera)), large(sec(Section::Library, 58))]),
                ],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(b(l.t("Pas", "Fit"), Icon::PageLandscape, 44, Act::Fit)), stack(b("+", Icon::ZoomIn, 48, Act::Zoom(1.25)), b("-", Icon::ZoomOut, 48, Act::Zoom(0.8)))]),
                    group("Panel", vec![two(vec![sec(Section::Object, 60), sec(Section::Motion, 60), sec(Section::Layers, 60)], vec![sec(Section::Style, 60), sec(Section::Stage, 66), sec(Section::Library, 60)])]),
                ],
            ),
        ]
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        let empty = self.movie.s.selection.is_empty();
        let need = l.t("Pilih gambar di panggung dulu", "Select artwork on the stage first").to_string();
        if !matches!(a, Act::Play | Act::Loop | Act::Section(_) | Act::Zoom(_) | Act::Fit) {
            self.movie.stop();
        }
        match a {
            Act::Start(i) => {
                let (id, a, b) = STARTS[i.min(STARTS.len() - 1)];
                self.view.fit();
                self.first = 0;
                return match self.movie.start(id) {
                    Ok(()) => l.t(a, b).into(),
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
            Act::Tool(t) => {
                self.tool = t;
                if t != Tool::Select {
                    self.movie.s.selection.clear();
                    self.section = Section::Style;
                }
                return TOOLS.iter().find(|x| x.0 == t).map_or(String::new(), |x| l.t(x.1, x.2).into());
            }
            Act::Section(s) => self.section = s,
            Act::Play => {
                self.movie.play();
                return if self.movie.playing() { l.t("Memutar", "Playing") } else { l.t("Berhenti", "Stopped") }.into();
            }
            Act::Go(f) => self.movie.s.set_frame(f),
            Act::Step(d) => {
                let n = self.movie.s.frame_count().max(1) as i64;
                self.movie.s.set_frame((i64::from(self.movie.s.frame) + i64::from(d)).clamp(0, n - 1) as u32);
            }
            Act::Key(blank) => return self.go(if blank { "timeline.insert_blank_keyframe" } else { "timeline.insert_keyframe" }, json!({"advance": true}), l.t("Kunci ditambah", "Keyframe added"), l),
            Act::Frames(more) => return self.go(if more { "timeline.insert_frame" } else { "timeline.remove_frame" }, json!({"all_layers": true}), if more { "+1 frame" } else { "-1 frame" }, l),
            Act::ClearKey => return self.go("timeline.clear_keyframe", json!({}), l.t("Kunci dihapus", "Keyframe cleared"), l),
            Act::Tween(id) => {
                let ease = self.ease_name();
                let p = if id == "timeline.create_motion_tween" { json!({}) } else { json!({ "easing": ease }) };
                self.section = Section::Motion;
                return self.go(id, p, l.t("Gerak antar-kunci dibuat", "Tween created"), l);
            }
            Act::Untween => return self.go("timeline.remove_tween", json!({}), l.t("Gerak antar-kunci dihapus", "Tween removed"), l),
            Act::Ease(_) | Act::Way(_) => {
                match a {
                    Act::Ease(i) => self.ease = i,
                    Act::Way(i) => self.way = i,
                    _ => {}
                }
                let name = self.ease_name();
                if let Some((.., kind, motion)) = self.span() {
                    if kind.is_some() {
                        return self.go("timeline.set_easing", json!({ "easing": name }), &name, l);
                    }
                    if motion {
                        return self.go("motion.set_ease", json!({ "easing": name }), &name, l);
                    }
                }
                return name;
            }
            Act::Onion => self.onion = !self.onion,
            Act::Layer(id) => {
                self.movie.s.layer = id;
                self.movie.s.selection.clear();
            }
            Act::Eye(id) => return self.go("layer.toggle_visible", json!({ "layer": id.0 }), "", l),
            Act::Lock(id) => return self.go("layer.toggle_lock", json!({ "layer": id.0 }), "", l),
            Act::NewLayer => {
                let n = self.movie.s.frame_count().max(1);
                let r = self.go("layer.new", json!({}), l.t("Layer baru", "New layer"), l);
                if self.span().is_some_and(|s| s.1 < n) {
                    let _ = self.movie.run("timeline.resize_span", json!({ "frames": n }));
                }
                return r;
            }
            Act::DropLayer => return self.go("layer.delete", json!({}), l.t("Layer dihapus", "Layer deleted"), l),
            Act::LayerUp(up) => return self.go(if up { "layer.move_up" } else { "layer.move_down" }, json!({}), "", l),
            Act::Mask => return self.go("layer.toggle_mask", json!({}), l.t("Masker untuk layer di bawahnya", "Mask for the layer below"), l),
            Act::Camera => return self.go("camera.add", json!({}), l.t("Layer kamera ada di atas", "The camera layer is on top"), l),
            Act::Target(o) => self.outline = o,
            Act::NoPaint => {
                *(if self.outline { &mut self.stroke } else { &mut self.fill }) = None;
                if !empty {
                    return self.go(if self.outline { "element.set_stroke" } else { "element.set_fill" }, json!({ "color": null }), "", l);
                }
            }
            Act::Color(c) => {
                *(if self.outline { &mut self.stroke } else { &mut self.fill }) = Some(c);
                if empty {
                    return hex(c);
                }
                // symbols have no fill of their own: they get a tint
                if !self.outline && self.picked().iter().all(|e| matches!(e.kind, ElementKind::Symbol { .. })) {
                    return self.go("element.set_color_effect", json!({"style": "tint", "tint": hex(c), "tint_amount": 70}), &hex(c), l);
                }
                return self.go(if self.outline { "element.set_stroke" } else { "element.set_fill" }, json!({ "color": hex(c) }), &hex(c), l);
            }
            Act::Copy | Act::Double | Act::Delete | Act::Symbol | Act::Apart | Act::Order(_) | Act::Flip(_) if empty => return need,
            Act::Order(front) => return self.go(if front { "arrange.bring_to_front" } else { "arrange.send_to_back" }, json!({}), "", l),
            Act::Flip(h) => return self.go(if h { "modify.flip_h" } else { "modify.flip_v" }, json!({}), "", l),
            Act::Copy => return self.go("edit.copy", json!({}), l.t("Disalin", "Copied"), l),
            Act::Paste => return self.go("edit.paste", json!({}), l.t("Ditempel", "Pasted"), l),
            Act::Double => return self.go("edit.duplicate", json!({"dx": 24, "dy": 24}), l.t("Digandakan", "Duplicated"), l),
            Act::Delete => return self.go("edit.delete", json!({}), l.t("Dihapus", "Deleted"), l),
            Act::Symbol => return self.go("modify.convert_to_symbol", json!({"kind": "graphic"}), l.t("Menjadi simbol di pustaka", "Now a symbol in the library"), l),
            Act::Apart => return self.go("modify.break_apart", json!({}), l.t("Diuraikan", "Broken apart"), l),
            Act::Place(id) => return self.go("library.place", json!({ "symbol": id }), l.t("Simbol ditaruh di panggung", "Symbol placed on the stage"), l),
            Act::Stage(w, h) => {
                let r = self.go("doc.set_stage", json!({"width": w, "height": h}), &format!("{w}x{h}"), l);
                self.view.fit();
                return r;
            }
            Act::Loop => self.movie.looped = !self.movie.looped,
            Act::Fit => self.view.fit(),
            Act::Zoom(k) => self.view.zoom_by(k),
            Act::Export(ext) => {
                let (name, kind) = if ext == "sheet" { ("SPRITE", "png") } else { ("ANIMASI", ext) };
                return match self.movie.export(ext, if matches!(ext, "gif" | "webp") { 0.4 } else if ext == "sheet" { 0.2 } else { 1.0 }).and_then(|b| save_document(name, kind, &b).map(|p| (p, b.len()))) {
                    Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Disimpan", "Saved"), n / 1024),
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
        }
        String::new()
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let rows = self.movie.s.doc.timeline(self.movie.s.scene).layers.len().clamp(3, 7) as i32;
        let h = (ui.px(24.0) + rows * ui.px(19.0) + 6).min(area.h * 45 / 100);
        self.draw_stage(ui, Rect::new(area.x, area.y, area.w, area.h - h));
        self.draw_timeline(ui, Rect::new(area.x, area.y + area.h - h, area.w, h));
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let chips: Vec<_> = SECTIONS.iter().map(|(s, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect();
        p.chips(&chips);
        match self.section {
            Section::Object => self.object_panel(p),
            Section::Motion => self.motion_panel(p),
            Section::Style => {
                p.title(l.t("WARNA GAMBAR BARU", "COLOR OF NEW ARTWORK"));
                self.colors(p);
                p.slider(Slider { id: "width", label: l.t("Tebal garis", "Line width"), value: self.width, range: (1.0, 40.0), default: 6.0, digits: 0 });
                p.title(l.t("ALAT", "TOOLS"));
                let chips: Vec<_> = TOOLS.iter().map(|t| (l.t(t.1, t.2).to_string(), self.tool == t.0, Cmd::App(Act::Tool(t.0)))).collect();
                p.chips(&chips);
            }
            Section::Layers => {
                let s = &self.movie.s;
                let rows: Vec<_> = s
                    .doc
                    .timeline(s.scene)
                    .layers
                    .iter()
                    .map(|x| Row { note: format!("{} {}", x.keyframes.len(), l.t("kunci", "keys")), color: Some(bytes(x.color)), on: x.visible, selected: x.id == s.layer, action: Some(Cmd::App(Act::Layer(x.id))), ..Row::new(x.name.clone()) })
                    .collect();
                p.title(&format!("LAYER ({})", rows.len()));
                p.list(rows);
                if let Some(x) = self.movie.s.active_layer() {
                    p.slider(Slider { id: "layer.opacity", label: l.t("Keburaman layer %", "Layer opacity %"), value: f64::from(x.shown_opacity()) * 100.0, range: (0.0, 100.0), default: 100.0, digits: 0 });
                    p.chips(&[
                        (l.t("Tampil", "Visible").into(), x.visible, Cmd::App(Act::Eye(x.id))),
                        (l.t("Terkunci", "Locked").into(), x.locked, Cmd::App(Act::Lock(x.id))),
                        (l.t("Masker", "Mask").into(), x.kind == LayerKind::Mask, Cmd::App(Act::Mask)),
                    ]);
                }
                p.chips(&[
                    ("+ Layer".into(), false, Cmd::App(Act::NewLayer)),
                    (l.t("Naik", "Up").into(), false, Cmd::App(Act::LayerUp(true))),
                    (l.t("Turun", "Down").into(), false, Cmd::App(Act::LayerUp(false))),
                    (l.t("Hapus", "Delete").into(), false, Cmd::App(Act::DropLayer)),
                ]);
            }
            Section::Stage => {
                let st = self.movie.s.doc.stage;
                p.card(&[format!("{} x {} px", st.width, st.height), format!("{} frame · {:.1} s", self.movie.s.frame_count(), f64::from(self.movie.s.frame_count()) / f64::from(st.fps.max(0.1)))]);
                let chips: Vec<_> = STAGES.iter().map(|s| (s.0.to_string(), (st.width, st.height) == (s.1, s.2), Cmd::App(Act::Stage(s.1, s.2)))).collect();
                p.chips(&chips);
                p.slider(Slider { id: "fps", label: l.t("Frame per detik", "Frames per second"), value: f64::from(st.fps), range: (1.0, 60.0), default: 24.0, digits: 0 });
                p.title(l.t("MULAI DARI CONTOH", "START FROM AN EXAMPLE"));
                let chips: Vec<_> = STARTS.iter().enumerate().map(|(i, s)| (l.t(s.1, s.2).to_string(), false, Cmd::App(Act::Start(i)))).collect();
                p.chips(&chips);
            }
            Section::Library => {
                let doc = &self.movie.s.doc;
                p.title(&format!("{} ({})", l.t("SIMBOL", "SYMBOLS"), doc.library.len()));
                let rows: Vec<_> = doc.library.iter().map(|s| Row { note: format!("{} frame", s.timeline.frame_count()), action: Some(Cmd::App(Act::Place(s.id.0))), ..Row::new(s.name.clone()) }).collect();
                if rows.is_empty() {
                    p.card(&[l.t("Pustaka masih kosong", "The library is empty").into(), l.t("Pilih gambar, lalu Jadi simbol.", "Select artwork, then To symbol.").into()]);
                }
                p.list(rows);
                if !doc.sounds.is_empty() {
                    p.title(&format!("{} ({})", l.t("SUARA", "SOUNDS"), doc.sounds.len()));
                    let rows: Vec<_> = doc.sounds.iter().map(|s| Row { note: format!("{:.1} s", s.seconds()), ..Row::new(s.name.clone()) }).collect();
                    p.list(rows);
                }
            }
        }
    }

    fn status(&self, l: Lang) -> String {
        let s = &self.movie.s;
        format!("{} {} · {:.0}% · {} ms", l.t("frame", "frame"), s.frame + 1, self.view.scale() * 100.0, self.movie.draw_ms)
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        self.movie.stop();
        let s = &mut self.movie.s;
        if !(if back { s.can_undo() } else { s.can_redo() }) {
            return None;
        }
        (if back { s.undo() } else { s.redo() }).ok()?;
        Some((s.history_len(), usize::from(s.can_redo())))
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        if first {
            self.movie.s.end_gesture();
            self.movie.s.begin_gesture("Slider");
        }
        let r = match id {
            "x" => self.movie.run("element.set_transform", json!({ "x": v })),
            "y" => self.movie.run("element.set_transform", json!({ "y": v })),
            "scale" => self.movie.run("element.set_transform", json!({"sx": v / 100.0, "sy": v / 100.0})),
            "turn" => self.movie.run("element.set_transform", json!({ "rotation": v })),
            "alpha" => self.movie.run("element.set_alpha", json!({ "alpha": v / 100.0 })),
            "layer.opacity" => self.movie.run("layer.set_opacity", json!({ "opacity": v })),
            "fps" => self.movie.run("doc.set_stage", json!({ "fps": v.round() })),
            "width" => {
                self.width = v;
                Ok(Json::Null)
            }
            _ => Ok(Json::Null),
        };
        r.err().unwrap_or_default()
    }

    fn settled(&mut self) {
        self.movie.s.end_gesture();
    }

    fn down(&mut self, x: i32, y: i32, mods: u8, l: Lang) -> Option<String> {
        self.last = (x, y);
        if self.movie.playing() {
            self.movie.stop();
        }
        if y >= self.cells.y - self.row - 6 && self.cells.w > 0 {
            if x < self.cells.x {
                return None;
            }
            let f = self.frame_at(x).min(self.movie.s.frame_count().saturating_sub(1));
            let mut grab = Grab::Scrub;
            if let Some(k) = self.row_at(y) {
                let layer = self.movie.s.doc.timeline(self.movie.s.scene).layers[k].clone();
                self.movie.s.layer = layer.id;
                if f > 0 && layer.keyframes.iter().any(|q| q.start == f) {
                    grab = Grab::Key { layer: layer.id, from: f, to: f };
                }
            }
            self.movie.s.set_frame(f);
            self.grab = Some(grab);
            return None;
        }
        if !self.view.area.contains(x, y) {
            return None;
        }
        let at = self.view.to_page(x, y);
        match self.tool {
            Tool::Select => {}
            Tool::Pencil | Tool::Brush | Tool::Eraser => {
                self.grab = Some(Grab::Stroke(vec![at]));
                return None;
            }
            Tool::Text => {
                let color = hex(self.fill.unwrap_or(0x1f2937));
                let r = self.go("text.create", json!({"text": l.t("Teks baru", "New text"), "font": "Inter", "size": 64, "bold": true, "color": color, "x": at.0, "y": at.1}), l.t("Ketik untuk mengganti teksnya", "Type to replace the text"), l);
                self.tool = Tool::Select;
                self.section = Section::Object;
                return Some(r);
            }
            _ => {
                self.grab = Some(Grab::Shape { from: at, to: at });
                return None;
            }
        }
        if let Some(b) = self.bounds() {
            let (p, q) = (self.view.to_screen(b[0], b[1]), self.view.to_screen(b[2], b[3]));
            let near = |a: (f64, f64)| (a.0 - f64::from(x)).abs() < 9.0 && (a.1 - f64::from(y)).abs() < 9.0;
            let center = ((b[0] + b[2]) / 2.0, (b[1] + b[3]) / 2.0);
            let (dx, dy) = (at.0 - center.0, at.1 - center.1);
            if near(((p.0 + q.0) / 2.0, p.1 - 20.0)) {
                self.movie.s.begin_gesture("Rotate");
                self.grab = Some(Grab::Turn { center, done: dy.atan2(dx) });
                return None;
            }
            if [p, (q.0, p.1), q, (p.0, q.1)].into_iter().any(near) {
                self.movie.s.begin_gesture("Scale");
                self.grab = Some(Grab::Scale { center, from: (dx * dx + dy * dy).sqrt().max(1.0), done: 1.0 });
                return None;
            }
        }
        let slop = 5.0 / self.view.scale() as f32;
        let Some((layer, id)) = self.movie.s.hit_test(Vec2::new(at.0 as f32, at.1 as f32), slop) else {
            self.movie.s.selection.clear();
            self.grab = Some(Grab::Pan(x, y));
            return None;
        };
        let shift = mods & bz_win::MOD_SHIFT != 0;
        if !self.movie.s.selection.iter().any(|s| s.1 == id) || shift {
            let _ = self.movie.run("element.select", json!({"ids": [id.0], "toggle": shift}));
        }
        self.movie.s.layer = layer;
        self.section = Section::Object;
        self.grab = Some(Grab::Move { at, moved: false });
        None
    }

    fn drag(&mut self, x: i32, y: i32, _mods: u8) -> bool {
        if (x, y) == self.last {
            return false;
        }
        self.last = (x, y);
        let at = self.view.to_page(x, y);
        let next = match self.grab.take() {
            Some(Grab::Move { at: was, moved }) => {
                if !moved {
                    self.movie.s.begin_gesture("Move");
                }
                let r = self.movie.run("element.translate", json!({"dx": at.0 - was.0, "dy": at.1 - was.1}));
                if let Err(e) = r {
                    self.news = Some(format!("MOVE {e}"));
                }
                Grab::Move { at, moved: true }
            }
            Some(Grab::Scale { center, from, done }) => {
                let to = (((at.0 - center.0).powi(2) + (at.1 - center.1).powi(2)).sqrt() / from).clamp(0.02, 50.0);
                let k = to / done;
                let _ = self.movie.run("modify.transform", json!({"a": k, "b": 0, "c": 0, "d": k, "e": center.0 * (1.0 - k), "f": center.1 * (1.0 - k)}));
                Grab::Scale { center, from, done: to }
            }
            Some(Grab::Turn { center, done }) => {
                let to = (at.1 - center.1).atan2(at.0 - center.0);
                let (s, c) = (to - done).sin_cos();
                let (cx, cy) = center;
                let _ = self.movie.run("modify.transform", json!({"a": c, "b": s, "c": -s, "d": c, "e": cx - c * cx + s * cy, "f": cy - s * cx - c * cy}));
                Grab::Turn { center, done: to }
            }
            Some(Grab::Shape { from, .. }) => Grab::Shape { from, to: at },
            Some(Grab::Stroke(mut pts)) => {
                pts.push(at);
                Grab::Stroke(pts)
            }
            Some(Grab::Scrub) => {
                let f = self.frame_at(x).min(self.movie.s.frame_count().saturating_sub(1));
                self.movie.s.set_frame(f);
                Grab::Scrub
            }
            Some(Grab::Key { layer, from, .. }) => Grab::Key { layer, from, to: self.frame_at(x).max(1) },
            Some(Grab::Pan(x0, y0)) => {
                self.view.pan(x - x0, y - y0);
                Grab::Pan(x, y)
            }
            None => return false,
        };
        self.grab = Some(next);
        true
    }

    fn up(&mut self) {
        let done = match self.grab.take() {
            Some(Grab::Shape { from, to }) => self.shape(from, to),
            Some(Grab::Stroke(pts)) => self.stroke_done(&pts),
            Some(Grab::Key { layer, from, to }) if from != to => self
                .movie
                .run("timeline.move_keyframes", json!({"layer": layer.0, "from": from, "by": i64::from(to) - i64::from(from)}))
                .map(|_| self.movie.s.set_frame(to)),
            _ => Ok(()),
        };
        if let Err(e) = done {
            self.news = Some(format!("DRAW {e}"));
        }
        self.movie.s.end_gesture();
    }

    fn wheel(&mut self, dy: i32) {
        self.view.zoom_by(if dy > 0 { 1.15 } else { 1.0 / 1.15 });
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        let (n, f) = (self.movie.s.frame_count().max(1), self.movie.s.frame);
        let nudge = |s: &mut Self, dx: i32, dy: i32| s.movie.run("element.translate", json!({"dx": dx, "dy": dy})).err().unwrap_or_default();
        let picked = !self.movie.s.selection.is_empty();
        match key {
            bz_win::KEY_LEFT if picked => return Some(nudge(self, -2, 0)),
            bz_win::KEY_RIGHT if picked => return Some(nudge(self, 2, 0)),
            bz_win::KEY_UP if picked => return Some(nudge(self, 0, -2)),
            bz_win::KEY_DOWN if picked => return Some(nudge(self, 0, 2)),
            bz_win::KEY_LEFT => return Some(self.act(Act::Step(-1), l)),
            bz_win::KEY_RIGHT => return Some(self.act(Act::Step(1), l)),
            bz_win::KEY_HOME => return Some(self.act(Act::Go(0), l)),
            bz_win::KEY_END => return Some(self.act(Act::Go(n - 1), l)),
            _ => {}
        }
        // text that is selected takes the letters
        if let Some(Element { kind: ElementKind::Text(t), .. }) = self.picked().first() {
            let mut text = t.text.clone();
            match char::from_u32(key)? {
                '\u{8}' | '\u{7f}' => drop(text.pop()),
                '\r' | '\n' => text.push('\n'),
                c if !c.is_control() => {
                    if text == "Teks baru" || text == "New text" {
                        text.clear();
                    }
                    text.push(c);
                }
                _ => return None,
            }
            if text.is_empty() {
                text = " ".into();
            }
            return Some(self.go("text.edit", json!({ "text": text }), &text, l));
        }
        let a = match char::from_u32(key)? {
            ' ' => Act::Play,
            ',' => Act::Step(-1),
            '.' => Act::Step(1),
            'v' => Act::Tool(Tool::Select),
            'r' => Act::Tool(Tool::Rect),
            'o' => Act::Tool(Tool::Oval),
            's' => Act::Tool(Tool::Star),
            'n' => Act::Tool(Tool::Line),
            'p' => Act::Tool(Tool::Pencil),
            'b' => Act::Tool(Tool::Brush),
            'e' => Act::Tool(Tool::Eraser),
            't' => Act::Tool(Tool::Text),
            'k' => Act::Key(false),
            'w' => Act::Tween("timeline.create_tween"),
            'i' => Act::Onion,
            'd' => Act::Double,
            '\u{8}' | '\u{7f}' | 'x' => Act::Delete,
            'f' => Act::Fit,
            '+' | '=' => Act::Zoom(1.25),
            '-' => Act::Zoom(0.8),
            _ => return None,
        };
        let _ = f;
        Some(self.act(a, l))
    }

    fn tick(&mut self) -> bool {
        let was = self.movie.playing();
        let got = self.movie.follow();
        got || was != self.movie.playing()
    }

    fn busy(&self) -> bool {
        self.movie.playing()
    }

    fn news(&mut self) -> Option<String> {
        self.news.take()
    }

    fn option(&mut self, name: &str, value: &str, l: Lang) {
        match name {
            "start" => {
                if let Some(i) = STARTS.iter().position(|s| s.0 == value) {
                    self.act(Act::Start(i), l);
                }
            }
            "frame" => self.movie.s.set_frame(value.parse::<u32>().unwrap_or(1).saturating_sub(1)),
            "section" => {
                self.section = match value {
                    "object" => Section::Object,
                    "layers" => Section::Layers,
                    "style" => Section::Style,
                    "stage" => Section::Stage,
                    "library" => Section::Library,
                    _ => Section::Motion,
                }
            }
            "tool" => {
                if let Some(t) = TOOLS.iter().find(|t| t.2.eq_ignore_ascii_case(value)) {
                    self.tool = t.0;
                }
            }
            "onion" => self.onion = true,
            "play" => self.movie.play(),
            "layer" => {
                let s = &mut self.movie.s;
                if let Some(id) = s.doc.timeline(s.scene).layers.iter().find(|x| x.name.eq_ignore_ascii_case(value)).map(|x| x.id) {
                    s.layer = id;
                }
            }
            "pick" => {
                let layer = self.movie.s.layer.0;
                let _ = self.movie.run("edit.select_all", json!({ "layers": [layer] }));
            }
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path);
        self.movie.open(name, std::fs::read(path).map_err(|e| e.to_string())?)?;
        self.view.fit();
        Ok(format!("{name}: {} layer, {} frame{}", self.movie.s.doc.timeline(self.movie.s.scene).layers.len(), self.movie.s.frame_count(), if self.movie.has_sound() { l.t(", bersuara", ", with sound") } else { "" }))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.movie.export(ext, if matches!(ext, "gif" | "webp") { 0.4 } else { 1.0 })
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}
