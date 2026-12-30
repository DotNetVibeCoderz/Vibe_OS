//! The picture, the timeline, the panel and the commands of EffectCraft.

use craft_bz_app::tools::View;
use craft_bz_app::{
    Cmd, Craft, CraftPalette, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, big, bz_win, group, save_document, stack,
};
use effectcraft_engine::effects;
use effectcraft_keyframe::Value;
use effectcraft_project::{GroupKind, Layer, LayerId, LayerSource, Node, ParamUi, PropGroup, Property, Uid};
use effectcraft_time::Tick;
use serde_json::{Value as Json, json};

use crate::studio::{Film, STARTS, Studio};
use crate::words::{self, BACKS, BLENDS, CATEGORIES, CUTS, MOVES, POPULAR, TEXTS};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tool {
    Select,
    Text,
    Rect,
    Oval,
    Star,
    Pen,
    Mask,
}

/// Tools: Indonesian, English.
const TOOLS: [(Tool, &str, &str); 7] = [
    (Tool::Select, "Pilih", "Select"),
    (Tool::Text, "Teks", "Text"),
    (Tool::Rect, "Kotak", "Rectangle"),
    (Tool::Oval, "Elips", "Ellipse"),
    (Tool::Star, "Bintang", "Star"),
    (Tool::Pen, "Pena", "Pen"),
    (Tool::Mask, "Masker", "Mask"),
];

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Layer,
    Effects,
    Library,
    Comp,
}

const SECTIONS: [(Section, &str, &str, &str); 4] =
    [(Section::Layer, "layer", "Layer", "Layer"), (Section::Effects, "effects", "Efek", "Effects"), (Section::Library, "library", "Pustaka", "Library"), (Section::Comp, "comp", "Komposisi", "Composition")];

/// Parts of the library: the last ones are categories of effects.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Shelf {
    Popular,
    Text,
    Moves,
    Cuts,
    Backs,
    Category(usize),
}

const COLORS: [[u8; 3]; 14] = [
    [255, 255, 255],
    [255, 217, 138],
    [250, 196, 34],
    [240, 128, 48],
    [226, 72, 61],
    [214, 64, 140],
    [140, 84, 220],
    [70, 96, 220],
    [40, 150, 220],
    [32, 178, 150],
    [92, 184, 92],
    [120, 128, 144],
    [40, 48, 68],
    [12, 14, 22],
];

#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    Start(usize),
    Tool(Tool),
    Section(Section),
    Shelf(Shelf),
    Page(i32),
    Layer(LayerId),
    Eye(LayerId),
    Solo(LayerId),
    Lock(LayerId),
    Fx(&'static str),
    Preset(&'static str),
    TextPreset(&'static str),
    Back(&'static str),
    PickFx(Uid),
    FxEye(Uid),
    FxDelete(Uid),
    FxUp(Uid),
    Option(Uid, u32),
    Check(Uid, bool),
    Paint(Uid, usize),
    Key(Uid),
    TextColor(usize),
    TextStyle(&'static str),
    Backdrop(usize),
    Blend(&'static str),
    Switch(&'static str),
    Parent,
    Matte(&'static str),
    New(&'static str),
    Duplicate,
    Delete,
    Order(&'static str),
    Align(&'static str),
    Trim(&'static str),
    Split,
    Precompose,
    Type,
    Ease,
    Play,
    Go(i64),
    Step(i64),
    Jump(&'static str),
    Work(&'static str),
    CompSize(u32, u32),
    Fps(u32),
    Size(usize),
    Export(&'static str),
    Cancel,
    Fit,
    Zoom(f64),
}

enum Grab {
    Move { at: (f64, f64), from: Vec<(LayerId, [f64; 2])>, first: bool },
    Scale { center: (f64, f64), from: f64, scale: [f64; 2], first: bool },
    Turn { center: (f64, f64), from: f64, angle: f64, first: bool },
    Shape { from: (f64, f64), to: (f64, f64) },
    Scrub,
    /// Move a layer in time (0), or its start (-1) or its end (1).
    Bar { edge: i32, at: Tick, first: bool },
    Keys { at: Tick, first: bool },
    Pan(i32, i32),
}

/// A line of the timeline.
#[derive(Clone, Copy, PartialEq)]
enum Line {
    Layer(LayerId),
    Prop(LayerId, Uid),
}

pub struct EffectCraft {
    pub st: Studio,
    pub tool: Tool,
    pub section: Section,
    pub shelf: Shelf,
    page: i32,
    pub view: View,
    /// The picture of the composition in the window.
    lines: Vec<Line>,
    top: usize,
    row: i32,
    /// Where time runs in the timeline.
    pub bars: Rect,
    names: i32,
    fx: Option<Uid>,
    grab: Option<Grab>,
    pen: Vec<(f64, f64)>,
    typing: Option<LayerId>,
    film: Option<Film>,
    size: usize,
    news: Option<String>,
    pointer: (f64, f64),
    lang: Lang,
    /// Counts drags.
    gesture: u64,
}

/// Sizes of films: share of the composition, label.
const SIZES: [(f64, &str); 4] = [(0.25, "25%"), (0.5, "50%"), (0.75, "75%"), (1.0, "100%")];

fn hue(l: &Layer) -> [u8; 3] {
    match l.source {
        LayerSource::Text => [226, 92, 92],
        LayerSource::Shape => [92, 150, 236],
        LayerSource::Solid { .. } => [222, 160, 62],
        LayerSource::Null => [150, 158, 172],
        LayerSource::Camera | LayerSource::Light { .. } => [196, 120, 220],
        LayerSource::Comp { .. } => [150, 130, 96],
        _ => [84, 178, 130],
    }
}

fn color_json(c: [u8; 3]) -> Json {
    json!([f64::from(c[0]) / 255.0, f64::from(c[1]) / 255.0, f64::from(c[2]) / 255.0, 1.0])
}

fn color_hex(c: [u8; 3]) -> String {
    format!("#{:02x}{:02x}{:02x}", c[0], c[1], c[2])
}

fn seconds(t: Tick) -> f64 {
    t.seconds()
}

/// Every setting below a group that can be shown: `f` gets the heading of a subgroup and the setting.
fn settings<'a>(g: &'a PropGroup, head: &'a str, f: &mut dyn FnMut(&'a str, &'a Property)) {
    for c in &g.children {
        match c {
            Node::Prop(p) => f(head, p),
            Node::Group(g) => settings(g, &g.name, f),
        }
    }
}

impl EffectCraft {
    fn ran<T>(r: Result<T, String>, l: Lang, ok: &str) -> String {
        match r {
            Ok(_) => ok.into(),
            Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
        }
    }

    fn need(l: Lang) -> String {
        l.t("Pilih layer dulu", "Select a layer first").into()
    }

    /// The value of a setting of a layer at this moment.
    fn value(&self, l: &Layer, p: &Property) -> Value {
        p.value_at(l.layer_time(self.st.s.time()))
    }

    fn keyed_now(&self, l: &Layer, p: &Property) -> bool {
        let r = self.st.rate();
        let f = self.st.frame();
        p.keys.iter().any(|k| r.frame_at(l.comp_time(k.time)) == f)
    }

    /// The effect whose settings are shown.
    fn effect<'a>(&self, l: &'a Layer) -> Option<&'a PropGroup> {
        let e = l.effects()?;
        self.fx.and_then(|u| e.groups().find(|g| g.uid == u)).or_else(|| e.groups().last())
    }

    /// The name that joins all steps of one drag into one step to undo.
    fn joined(&mut self, first: bool) -> String {
        self.gesture += u64::from(first);
        format!("drag{}", self.gesture)
    }

    fn put(&mut self, layer: LayerId, uid: Uid, v: Json, first: bool) -> Result<(), String> {
        let merge = self.joined(first);
        self.st.run("prop.set", json!({"layer": layer.0, "prop": uid, "value": v, "merge": merge})).map(drop)
    }

    fn tick_at(&self, x: i32) -> Tick {
        let d = self.st.comp().map_or(1, |c| c.duration.0.max(1));
        let k = f64::from(x - self.bars.x) / f64::from(self.bars.w.max(1));
        self.st.rate().snap(Tick((k.clamp(0.0, 1.0) * d as f64) as i64))
    }

    fn line_at(&self, y: i32) -> Option<Line> {
        if y < self.bars.y || self.row == 0 {
            return None;
        }
        self.lines.get(((y - self.bars.y) / self.row) as usize + self.top).copied()
    }

    // ---- drawing ----

    fn draw_stage(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        self.view.area = area;
        let Some((w, h)) = self.st.comp().map(|c| (f64::from(c.width), f64::from(c.height))) else {
            ui.fb.fill_rect(area.x, area.y, area.w, area.h, ui.pal.desk);
            return;
        };
        if self.view.page != (w, h) {
            self.view.page = (w, h);
            self.view.fit();
        }
        ui.fb.fill_rect(area.x, area.y, area.w, area.h, ui.pal.desk);
        let page = self.view.page_rect();
        // never more pixels than a window of this size needs
        let most = (1_300_000.0 / (w * h)).sqrt();
        let scale = (self.view.scale().min(1.0).min(most) * 400.0).round() / 400.0;
        if let Some(s) = self.st.picture(scale.max(0.02)) {
            ui.image(page, s.w, s.h, &s.px, area);
        }
        ui.frame(page, ui.pal.border, area);
        if self.st.playing() {
            return;
        }
        let acc = ui.pal.accent;
        let picked = self.st.picked();
        for (i, id) in picked.iter().enumerate() {
            let Some(q) = self.st.layer(*id).and_then(|l| self.st.corners(l)) else { continue };
            let c = q.map(|p| self.view.to_screen(p.0, p.1));
            for k in 0..4 {
                ui.line(c[k], c[(k + 1) % 4], 1.2, acc, area);
            }
            if i == 0 && self.tool == Tool::Select {
                c.iter().for_each(|p| ui.handle(p.0, p.1, acc, area));
                let (mid, up) = self.turn_handle(c);
                ui.line(mid, up, 1.0, acc, area);
                ui.dot(up.0, up.1, 5.0, acc, area);
            }
        }
        if let Some(Grab::Shape { from, to }) = &self.grab {
            let (a, b) = (self.view.to_screen(from.0, from.1), self.view.to_screen(to.0, to.1));
            let r = Rect::new(a.0.min(b.0) as i32, a.1.min(b.1) as i32, (a.0 - b.0).abs() as i32, (a.1 - b.1).abs() as i32);
            if self.tool == Tool::Oval {
                let (cx, cy, rx, ry) = ((a.0 + b.0) / 2.0, (a.1 + b.1) / 2.0, (a.0 - b.0).abs() / 2.0, (a.1 - b.1).abs() / 2.0);
                let pts: Vec<_> = (0..=36).map(|i| f64::from(i) / 36.0 * std::f64::consts::TAU).map(|t| (cx + t.cos() * rx, cy + t.sin() * ry)).collect();
                ui.polyline(&pts, 1.6, acc, area);
            } else {
                ui.frame(r, acc, area);
            }
        }
        if !self.pen.is_empty() {
            let mut pts: Vec<_> = self.pen.iter().map(|p| self.view.to_screen(p.0, p.1)).collect();
            pts.push(self.view.to_screen(self.pointer.0, self.pointer.1));
            ui.polyline(&pts, 1.6, acc, area);
            pts.pop();
            pts.iter().for_each(|p| ui.handle(p.0, p.1, acc, area));
        }
    }

    /// The middle of the top edge and the handle over it, or under it where there is no room above.
    fn turn_handle(&self, c: [(f64, f64); 4]) -> ((f64, f64), (f64, f64)) {
        let mid = ((c[0].0 + c[1].0) / 2.0, (c[0].1 + c[1].1) / 2.0);
        let low = ((c[2].0 + c[3].0) / 2.0, (c[2].1 + c[3].1) / 2.0);
        let (dx, dy) = (mid.0 - low.0, mid.1 - low.1);
        let n = dx.hypot(dy).max(1e-6);
        let a = self.view.area;
        let up = |k: f64| (mid.0 + dx / n * k, mid.1 + dy / n * k);
        let far = up(20.0);
        (mid, if a.contains(far.0 as i32, far.1 as i32 - 6) { far } else { up(-20.0) })
    }

    fn collect_lines(&mut self) {
        let picked = self.st.picked();
        let mut out = Vec::new();
        if let Some(c) = self.st.comp() {
            for l in c.layers.iter() {
                out.push(Line::Layer(l.id));
                if picked.first() == Some(&l.id) {
                    l.props.visit_props(&mut |p| {
                        if !p.keys.is_empty() && out.len() < 400 {
                            out.push(Line::Prop(l.id, p.uid));
                        }
                    });
                }
            }
        }
        self.lines = out;
    }

    fn draw_timeline(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        let (pal, l) = (ui.pal, ui.lang);
        ui.fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        ui.fb.fill_rect(r.x, r.y, r.w, 1, pal.border);
        self.collect_lines();
        let head = ui.px(24.0);
        self.row = ui.px(18.0);
        self.names = ui.px(if r.w < 480 { 132.0 } else { 196.0 });
        self.bars = Rect::new(r.x + self.names, r.y + head, r.w - self.names - 10, r.h - head - 2);
        let rows = (self.bars.h / self.row).max(1) as usize;
        self.top = self.top.min(self.lines.len().saturating_sub(rows));
        let Some(c) = self.st.comp() else { return };
        let (d, rate, work) = (c.duration.0.max(1) as f64, c.frame_rate, c.work_area);
        let at = |t: Tick| self.bars.x + (t.0 as f64 / d * f64::from(self.bars.w)) as i32;
        // transport
        let b = ui.px(20.0);
        let mut x = r.x + 6;
        let playing = self.st.playing();
        for (k, act) in [Act::Go(0), Act::Play, Act::Step(1)].into_iter().enumerate() {
            let q = Rect::new(x, r.y + (head - b) / 2 + 1, if k == 1 { b + 8 } else { b }, b);
            ui.button(q, "", k == 1, act);
            let col = if k == 1 { pal.accent_ink } else { pal.ink };
            let (cx, cy, u) = (q.x + q.w / 2, q.y + q.h / 2, ui.px(4.5));
            if k == 1 && playing {
                ui.fb.fill_rect(cx - u, cy - u, u - 1, 2 * u, col);
                ui.fb.fill_rect(cx + 1, cy - u, u - 1, 2 * u, col);
            } else {
                let dir = if k == 0 { -1 } else { 1 };
                for i in 0..=2 * u {
                    let half = u - (i / 2);
                    ui.fb.fill_rect(cx + dir * (i - u), cy - half, 1, 2 * half + 1, col);
                }
                if k != 1 {
                    ui.fb.fill_rect(cx + dir * u, cy - u, 2, 2 * u + 1, col);
                }
            }
            x += q.w + 4;
        }
        let now = self.st.s.time();
        let f = self.st.frame();
        let base = rate.as_f64().round().max(1.0) as i64;
        let code = if self.bars.x - x < ui.px(66.0) { format!("{}:{:02}", f / base, f % base) } else { format!("{:02}:{:02}:{:02}", f / base / 60, f / base % 60, f % base) };
        ui.text(2, &code, 10.5, x + 4, r.y + head / 2 - 6, self.bars.x - x - 6, pal.accent);
        // ruler: seconds
        let long = seconds(c.duration);
        let step = [0.25, 0.5, 1.0, 2.0, 5.0, 10.0, 30.0, 60.0].into_iter().find(|s| s / long * f64::from(self.bars.w) >= 42.0).unwrap_or(120.0);
        let mut t = 0.0;
        while t < long - 1e-6 {
            let fx = at(Tick::from_seconds_f64(t));
            ui.fb.fill_rect(fx, r.y + head - 6, 1, 6, pal.muted);
            let s = if step < 1.0 { format!("{t:.1}s") } else { format!("{t:.0}s") };
            ui.text(2, &s, 8.0, fx + 3, r.y + 4, 40, pal.muted);
            t += step;
        }
        // what is played, and the frames that are ready
        let (wa, wb) = (at(work.0), at(work.1));
        ui.fb.fill_rect(wa, r.y + head - 3, wb - wa, 3, pal.border);
        let per = (f64::from(self.bars.w) / self.st.frames() as f64 * self.st.stride() as f64).max(1.0) as i32 + 1;
        for f in self.st.ready() {
            ui.fb.fill_rect(at(rate.tick_of(f)), r.y + head - 3, per, 3, [64, 190, 110]);
        }
        let picked = self.st.picked();
        let mut hits = Vec::new();
        for (k, line) in self.lines.iter().enumerate().skip(self.top).take(rows) {
            let (y, h) = (self.bars.y + (k - self.top) as i32 * self.row, self.row - 1);
            let mid = y + h / 2;
            ui.fb.fill_rect(self.bars.x, y, self.bars.w, h, pal.bar);
            match line {
                Line::Layer(id) => {
                    let Some(layer) = c.layers.iter().find(|x| x.id == *id) else { continue };
                    let (on, tint) = (picked.contains(id), hue(layer));
                    let ink = if on { pal.accent_ink } else { pal.ink };
                    ui.fb.fill_rect(r.x, y, self.names - 2, h, if on { pal.btn_active } else { pal.card });
                    ui.fb.fill_rect(r.x, y, 3, h, tint);
                    let eye = Rect::new(r.x + 5, y, ui.px(15.0), h);
                    ui.dot(f64::from(eye.x + eye.w / 2), f64::from(mid), 3.6, if !layer.switches.video { pal.border } else if on { pal.accent_ink } else { pal.accent }, r);
                    let lock = Rect::new(eye.x + eye.w, y, ui.px(14.0), h);
                    let col = if layer.switches.locked { pal.accent2 } else if on { craft_bz_app::mix(pal.accent, pal.accent_ink, 0.45) } else { pal.border };
                    ui.fb.fill_rect(lock.x + 2, mid - 1, 7, 5, col);
                    ui.frame(Rect::new(lock.x + 3, mid - 4, 5, 5), col, r);
                    let nx = lock.x + lock.w + 2;
                    let fx = layer.effects().is_some_and(|e| e.groups().next().is_some());
                    let room = r.x + self.names - nx - if fx { ui.px(20.0) } else { 4 };
                    ui.text(u8::from(on), &layer.name, 9.5, nx, y + (h - ui.px(11.0)) / 2, room, ink);
                    if fx {
                        ui.text(2, "fx", 8.5, r.x + self.names - ui.px(16.0), y + (h - ui.px(10.0)) / 2, ui.px(14.0), if on { pal.accent_ink } else { pal.muted });
                    }
                    hits.push((Rect::new(nx, y, r.x + self.names - nx - 2, h), Act::Layer(*id)));
                    hits.push((eye, Act::Eye(*id)));
                    hits.push((lock, Act::Lock(*id)));
                    let (x0, x1) = (at(layer.in_point.max(Tick(0))), at(layer.out_point.min(c.duration)));
                    let dim = if layer.switches.video { 1.0 } else { 0.35 };
                    let fill = craft_bz_app::mix(pal.bar, tint, if on { 0.95 } else { 0.6 } * dim);
                    ui.fb.fill_rect(x0, y + 2, (x1 - x0).max(2), h - 4, fill);
                    if on {
                        for e in [x0, x1 - 3] {
                            ui.fb.fill_rect(e, y + 2, 3, h - 4, [255, 255, 255]);
                        }
                    }
                    layer.props.visit_props(&mut |p| {
                        for key in &p.keys {
                            let kx = at(layer.comp_time(key.time));
                            if (self.bars.x..=self.bars.x + self.bars.w).contains(&kx) {
                                ui.fb.fill_rect(kx - 1, mid - 1, 3, 3, [255, 255, 255]);
                            }
                        }
                    });
                }
                Line::Prop(id, uid) => {
                    let Some((layer, p)) = c.layers.iter().find(|x| x.id == *id).and_then(|x| Some((x, x.props.find(*uid)?))) else { continue };
                    ui.fb.fill_rect(r.x, y, self.names - 2, h, pal.sidebar);
                    ui.text(0, &format!("◆ {}", words::setting(&p.name, l)), 9.0, r.x + ui.px(26.0), y + (h - ui.px(10.0)) / 2, self.names - ui.px(30.0), pal.muted);
                    for key in &p.keys {
                        let kx = at(layer.comp_time(key.time));
                        if !(self.bars.x..=self.bars.x + self.bars.w).contains(&kx) {
                            continue;
                        }
                        let on = self.st.s.state.selected_keys.iter().any(|k| k.layer == *id && k.prop == *uid && k.time == key.time);
                        let (n, col) = (ui.px(4.0), if on { pal.accent } else { pal.accent2 });
                        for i in -n..=n {
                            let half = n - i.abs();
                            ui.fb.fill_rect(kx + i, mid - half, 1, 2 * half + 1, col);
                        }
                    }
                }
            }
        }
        let px = at(now);
        let red = [240, 82, 82];
        ui.fb.fill_rect(px - 4, r.y + 2, 9, ui.px(9.0), red);
        ui.fb.fill_rect(px, r.y + 2, 1, r.h - 4, red);
        for (q, act) in hits {
            ui.hit(q, act);
        }
        if self.lines.is_empty() {
            ui.text(0, l.t("Belum ada layer: pakai alat, Pustaka, atau buka gambar", "No layers yet: use a tool, the Library, or open a picture"), 10.0, self.bars.x + 6, self.bars.y + 5, self.bars.w - 12, pal.muted);
        }
    }

    // ---- panel ----

    /// Controls for one setting. Returns false when the panel is full.
    fn control(&self, p: &mut Panel<'_, '_, Act>, layer: &Layer, q: &Property, i: usize) -> bool {
        let l = p.ui.lang;
        if p.left() < p.ui.px(46.0) {
            return false;
        }
        let name = words::setting(&q.name, l);
        let v = self.value(layer, q);
        let tag = |n: String| if q.expr.as_ref().is_some_and(|e| e.enabled) { format!("{n} (f)") } else if self.keyed_now(layer, q) { format!("◆ {n}") } else if q.keys.is_empty() { n } else { format!("◇ {n}") };
        let base = v.as_f64();
        let id = |k: usize| format!("p.{}.{k}", q.uid);
        match &q.ui {
            ParamUi::Hidden | ParamUi::Path | ParamUi::Text | ParamUi::File { .. } | ParamUi::Gradient | ParamUi::Layer | ParamUi::Mask => return true,
            ParamUi::Checkbox => p.chips(&[(tag(name), v.as_bool(), Cmd::App(Act::Check(q.uid, !v.as_bool())))]),
            ParamUi::Popup { options } => {
                let now = v.as_enum() as usize;
                if options.len() <= 5 {
                    let chips: Vec<_> = options.iter().enumerate().filter(|o| !o.1.starts_with('-')).map(|(k, o)| (o.clone(), k == now, Cmd::App(Act::Option(q.uid, k as u32)))).collect();
                    p.chips(&chips);
                } else {
                    let n = options.len();
                    let to = |d: usize| Cmd::App(Act::Option(q.uid, ((now + d) % n) as u32));
                    p.chips(&[("<".into(), false, to(n - 1)), (format!("{name}: {}", options.get(now).map_or("", |s| s)), true, to(1)), (">".into(), false, to(1))]);
                }
            }
            ParamUi::Color => {
                let c = v.as_color().map(|x| (x.clamp(0.0, 1.0) * 255.0).round() as u8);
                p.title(&tag(name).to_uppercase());
                let now = [c[0], c[1], c[2]];
                let mut list: Vec<_> = COLORS.iter().enumerate().map(|(k, x)| (*x, *x == now, Cmd::App(Act::Paint(q.uid, k)))).collect();
                if !COLORS.contains(&now) {
                    list.insert(0, (now, true, Cmd::App(Act::PickFx(self.fx.unwrap_or(0)))));
                    list.pop();
                }
                p.swatches(&list);
            }
            ParamUi::Slider { slider_min, slider_max, decimals, .. } => p.slider(Slider { id: &id(0), label: &tag(name), value: base, range: (*slider_min, slider_max.max(base)), default: base, digits: usize::from((*decimals).min(2)) }),
            ParamUi::Percent => p.slider(Slider { id: &id(0), label: &format!("{} %", tag(name)), value: base, range: (0.0, 100f64.max(base)), default: base, digits: 0 }),
            ParamUi::Angle => p.slider(Slider { id: &id(0), label: &format!("{} °", tag(name)), value: base, range: ((-180f64).min(base), 360f64.max(base)), default: base, digits: 0 }),
            _ => {
                let parts = v.components();
                let (w, h) = self.view.page;
                let place = matches!(q.ui, ParamUi::Point | ParamUi::Point3) || q.spatial;
                for (k, x) in parts.iter().take(if layer.is_3d() { 3 } else { 2 }).enumerate() {
                    if p.left() < p.ui.px(30.0) {
                        return false;
                    }
                    let range = if place {
                        let far = if k == 1 { h } else { w };
                        ((-0.25 * far).min(*x), (1.25 * far).max(*x))
                    } else {
                        (0f64.min(*x), (if base.abs() < 100.0 { 200.0 } else { base.abs() * 2.0 }).max(*x))
                    };
                    let axis = if parts.len() > 1 { [" X", " Y", " Z"][k] } else { "" };
                    p.slider(Slider { id: &id(k), label: &format!("{}{axis}", tag(name.clone())), value: *x, range, default: *x, digits: usize::from(range.1 < 20.0) });
                }
            }
        }
        let _ = i;
        true
    }

    fn layer_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some(layer) = self.st.current().cloned() else {
            p.card(&[l.t("Tidak ada layer terpilih", "No layer selected").into(), l.t("Klik gambar atau timeline", "Click the picture or timeline").into()]);
            p.title(l.t("LAYER BARU", "NEW LAYER"));
            let new = |a: &str, id: &'static str| (a.to_string(), false, Cmd::App(Act::New(id)));
            p.chips(&[new(l.t("Teks", "Text"), "text"), new(l.t("Bidang warna", "Solid"), "solid"), new(l.t("Penyesuai", "Adjustment"), "adjust"), new("Null", "null"), new(l.t("Kamera", "Camera"), "camera"), new(l.t("Lampu", "Light"), "light")]);
            return;
        };
        let many = self.st.picked().len();
        p.card(&[
            if many > 1 { format!("{many} {}", l.t("layer terpilih", "layers selected")) } else { layer.name.clone() },
            format!("{:.2} - {:.2} s", seconds(layer.in_point), seconds(layer.out_point)),
        ]);
        if let Some(d) = matches!(layer.source, LayerSource::Text).then(|| layer.props.prop("text/sourceText")).flatten().map(|q| self.value(&layer, q)).and_then(|v| v.as_text().cloned()) {
            p.slider(Slider { id: "text.size", label: l.t("Ukuran huruf", "Letter size"), value: d.size, range: (8.0, 400.0), default: 96.0, digits: 0 });
            p.swatches(&COLORS.iter().enumerate().map(|(k, c)| (*c, false, Cmd::App(Act::TextColor(k)))).collect::<Vec<_>>());
            let on = self.typing == Some(layer.id);
            p.chips(&[
                (l.t("Ketik", "Type").into(), on, Cmd::App(Act::Type)),
                ("Regular".into(), false, Cmd::App(Act::TextStyle("Regular"))),
                ("Bold".into(), false, Cmd::App(Act::TextStyle("Bold"))),
            ]);
        }
        if let Some(t) = layer.transform() {
            p.title(l.t("TRANSFORMASI", "TRANSFORM"));
            let ids: &[&str] = if layer.is_3d() { &["position", "scale", "rotationX", "rotationY", "rotation", "opacity"] } else { &["position", "scale", "rotation", "opacity"] };
            let mut keys = Vec::new();
            for id in ids {
                let Some(q) = t.get(id) else { continue };
                keys.push((format!("◆ {}", words::setting(&q.name, l)), self.keyed_now(&layer, q), Cmd::App(Act::Key(q.uid))));
                if *id == "scale" {
                    let v = self.value(&layer, q).as_f64();
                    p.slider(Slider { id: "scale", label: &format!("{} %", words::setting("Scale", l)), value: v, range: (0.0, 300f64.max(v)), default: 100.0, digits: 0 });
                } else if !self.control(p, &layer, q, 0) {
                    break;
                }
            }
            p.title(l.t("KEYFRAME DI WAKTU INI", "KEYFRAME AT THIS TIME"));
            p.chips(&keys);
        }
        p.title(l.t("CAMPURAN", "BLENDING"));
        let mode = layer.blend_mode.label();
        if p.left() > p.ui.px(190.0) {
            p.chips(&BLENDS.iter().map(|b| (l.t(b.1, b.2).to_string(), b.0 == mode, Cmd::App(Act::Blend(b.0)))).collect::<Vec<_>>());
        } else {
            let (n, i) = (BLENDS.len(), BLENDS.iter().position(|b| b.0 == mode).unwrap_or(0));
            let to = |d: usize| Cmd::App(Act::Blend(BLENDS[(i + d) % n].0));
            p.chips(&[("<".into(), false, to(n - 1)), (l.t(BLENDS[i].1, BLENDS[i].2).into(), true, to(1)), (">".into(), false, to(1))]);
        }
        let s = &layer.switches;
        p.title(l.t("SAKLAR", "SWITCHES"));
        p.chips(&[
            ("3D".into(), s.three_d, Cmd::App(Act::Switch("threeD"))),
            (l.t("Blur gerak", "Motion blur").into(), s.motion_blur, Cmd::App(Act::Switch("motionBlur"))),
            ("Solo".into(), s.solo, Cmd::App(Act::Solo(layer.id))),
            (l.t("Induk: layer atasnya", "Parent: layer above").into(), layer.parent.is_some(), Cmd::App(Act::Parent)),
            (l.t("Matte alfa", "Alpha matte").into(), layer.track_matte.is_some(), Cmd::App(Act::Matte(if layer.track_matte.is_some() { "none" } else { "alpha" }))),
        ]);
    }

    fn effects_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some(layer) = self.st.current().cloned() else {
            p.card(&[Self::need(l)]);
            return;
        };
        let Some(g) = self.effect(&layer).cloned() else {
            p.card(&[layer.name.clone(), l.t("belum ada efek", "no effects yet").into()]);
            p.chips(&[(l.t("Buka Pustaka", "Open the Library").into(), true, Cmd::App(Act::Section(Section::Library)))]);
            return;
        };
        let name = |g: &PropGroup| match &g.kind {
            GroupKind::Effect { effect, .. } => words::effect(effect, &g.name, l),
            _ => g.name.clone(),
        };
        p.title(&layer.name.to_uppercase());
        let rows: Vec<Row<Act>> = layer.effects().into_iter().flat_map(|e| e.groups()).take(8).map(|e| Row { on: e.enabled, selected: e.uid == g.uid, action: Some(Cmd::App(Act::PickFx(e.uid))), ..Row::new(name(e)) }).collect();
        p.list(rows);
        p.chips(&[
            (l.t("Aktif", "On").into(), g.enabled, Cmd::App(Act::FxEye(g.uid))),
            (l.t("Naikkan", "Up").into(), false, Cmd::App(Act::FxUp(g.uid))),
            (l.t("Buang", "Remove").into(), false, Cmd::App(Act::FxDelete(g.uid))),
        ]);
        let effect = match &g.kind {
            GroupKind::Effect { effect, .. } => effect.clone(),
            _ => String::new(),
        };
        let mut list: Vec<(&str, &Property)> = Vec::new();
        settings(&g, "", &mut |h, q| list.push((h, q)));
        let shown = |q: &Property| {
            let value = |id: &str| g.prop(id).map(|q| self.value(&layer, q));
            effectcraft_effects::catalog::param_shown(&effect, &q.match_id, &value)
        };
        let list: Vec<_> = list.into_iter().filter(|x| shown(x.1) && !matches!(x.1.ui, ParamUi::Hidden | ParamUi::Path | ParamUi::Text | ParamUi::File { .. } | ParamUi::Gradient | ParamUi::Layer | ParamUi::Mask)).collect();
        // pages of settings that fit
        let per = ((p.left() - p.ui.px(40.0)) / p.ui.px(40.0)).max(2);
        let pages = (list.len() as i32 + per - 1) / per;
        let page = self.page.clamp(0, (pages - 1).max(0));
        for (i, (_, q)) in list.iter().enumerate().skip((page * per) as usize).take(per as usize) {
            if !self.control(p, &layer, q, i) {
                break;
            }
        }
        let first = list.get((page * per) as usize).map(|x| x.1.uid);
        let mut more = Vec::new();
        if pages > 1 {
            more.push((format!("{} {}/{pages}", l.t("Setelan", "Settings"), page + 1), false, Cmd::App(Act::Page((page + 1) % pages))));
        }
        if let Some(u) = first {
            more.push((l.t("◆ Setelan pertama", "◆ First setting").into(), false, Cmd::App(Act::Key(u))));
        }
        p.chips(&more);
    }

    fn library_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let head = |s: Shelf, a: &str| (a.to_string(), self.shelf == s, Cmd::App(Act::Shelf(s)));
        p.chips(&[head(Shelf::Popular, l.t("Populer", "Popular")), head(Shelf::Text, l.t("Teks", "Text")), head(Shelf::Moves, l.t("Gerak", "Motion")), head(Shelf::Cuts, l.t("Transisi", "Transitions")), head(Shelf::Backs, l.t("Latar", "Backgrounds"))]);
        let chip = |a: String, act: Act| (a, false, Cmd::App(act));
        let (title, chips): (String, Vec<_>) = match self.shelf {
            Shelf::Popular => (l.t("EFEK UNTUK LAYER", "EFFECTS FOR THE LAYER").into(), POPULAR.iter().map(|e| chip(l.t(e.1, e.2).into(), Act::Fx(e.0))).collect()),
            Shelf::Text => (l.t("ANIMASI HURUF", "TEXT ANIMATIONS").into(), TEXTS.iter().map(|e| chip(l.t(e.1, e.2).into(), Act::TextPreset(e.0))).collect()),
            Shelf::Moves => (l.t("GERAK SIAP PAKAI", "READY MOTION").into(), MOVES.iter().map(|e| chip(l.t(e.1, e.2).into(), Act::Preset(e.0))).collect()),
            Shelf::Cuts => (l.t("MASUK DAN KELUAR", "IN AND OUT").into(), CUTS.iter().map(|e| chip(l.t(e.1, e.2).into(), Act::Preset(e.0))).collect()),
            Shelf::Backs => (l.t("LAYER LATAR BARU", "NEW BACKGROUND LAYER").into(), BACKS.iter().map(|e| chip(l.t(e.1, e.2).into(), Act::Back(e.0))).collect()),
            Shelf::Category(c) => {
                let cat = CATEGORIES[c];
                let all: Vec<_> = effects::all().into_iter().filter(|e| e.category == cat.0).collect();
                let per = 24;
                let pages = all.len().div_ceil(per).max(1);
                let page = self.page as usize % pages;
                let mut v: Vec<_> = all.iter().skip(page * per).take(per).map(|e| chip(words::effect(e.id, e.name, l), Act::Fx(e.id))).collect();
                if pages > 1 {
                    v.push((format!("{} {}/{pages} >", l.t("Halaman", "Page"), page + 1), true, Cmd::App(Act::Page((page as i32 + 1) % pages as i32))));
                }
                (format!("{} ({})", l.t(cat.1, cat.0), all.len()).to_uppercase(), v)
            }
        };
        p.title(&title);
        p.chips(&chips);
        p.title(l.t("SEMUA EFEK", "ALL EFFECTS"));
        p.chips(&CATEGORIES.iter().enumerate().map(|(i, c)| head(Shelf::Category(i), l.t(c.1, c.0))).collect::<Vec<_>>());
    }

    fn comp_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some(c) = self.st.comp() else { return };
        let (w, h, fps, long, back, n) = (c.width, c.height, c.frame_rate.as_f64(), seconds(c.duration), c.background, c.layers.len());
        p.card(&[self.title(), format!("{w} x {h} · {fps:.2} fps"), format!("{long:.1} s · {n} layer")]);
        p.title(l.t("UKURAN", "SIZE"));
        let size = |a: &str, x: u32, y: u32| (a.to_string(), (w, h) == (x, y), Cmd::App(Act::CompSize(x, y)));
        p.chips(&[size("16:9 HD", 1280, 720), size("Full HD", 1920, 1080), size("1:1", 1080, 1080), size("9:16", 1080, 1920), size("4:5", 1080, 1350)]);
        p.title(l.t("FRAME PER DETIK", "FRAMES PER SECOND"));
        p.chips(&[12, 24, 25, 30, 60].map(|f| (f.to_string(), (fps - f64::from(f)).abs() < 0.05, Cmd::App(Act::Fps(f)))));
        p.slider(Slider { id: "comp.duration", label: l.t("Panjang detik", "Length seconds"), value: long, range: (1.0, 60f64.max(long)), default: 6.0, digits: 1 });
        p.title(l.t("LATAR", "BACKGROUND"));
        let now = back.map(|v| (v.clamp(0.0, 1.0) * 255.0).round() as u8);
        p.swatches(&COLORS.iter().enumerate().map(|(k, x)| (*x, *x == now, Cmd::App(Act::Backdrop(k)))).collect::<Vec<_>>());
        p.title(l.t("BAGIAN YANG DIPUTAR", "PART THAT PLAYS"));
        p.chips(&[
            (l.t("Mulai di sini", "Starts here").into(), false, Cmd::App(Act::Work("begin"))),
            (l.t("Sampai di sini", "Ends here").into(), false, Cmd::App(Act::Work("end"))),
            (l.t("Semuanya", "All").into(), false, Cmd::App(Act::Work("all"))),
        ]);
        p.title(l.t("EKSPOR VIDEO", "EXPORT VIDEO"));
        p.chips(&SIZES.iter().enumerate().map(|(i, s)| (s.1.to_string(), i == self.size, Cmd::App(Act::Size(i)))).collect::<Vec<_>>());
        if let Some(f) = &self.film {
            let (done, total) = f.progress();
            p.card(&[format!(".{}  {done}/{total}", f.ext), l.t("Anda bisa terus bekerja", "You can keep working").into()]);
            p.chips(&[(l.t("Batalkan", "Cancel").into(), true, Cmd::App(Act::Cancel))]);
        } else {
            p.chips(&["mp4", "gif", "webm", "mov", "wav"].map(|e| (e.to_uppercase(), false, Cmd::App(Act::Export(e)))));
        }
    }

    fn title(&self) -> String {
        self.st.s.active_comp_id().and_then(|c| self.st.s.project.item(c)).map(|i| i.name.clone()).unwrap_or_default()
    }

    fn save(&mut self, ext: &str, bytes: Result<Vec<u8>, String>, l: Lang) -> String {
        match bytes.and_then(|b| save_document("EFFECT", ext, &b).map(|p| (p, b.len()))) {
            Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Disimpan", "Saved"), n.div_ceil(1024)),
            Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
        }
    }

    fn picked_json(&self) -> Json {
        json!(self.st.picked().iter().map(|i| i.0).collect::<Vec<_>>())
    }

    /// Change the text of the layer that is being typed.
    fn type_key(&mut self, id: LayerId, c: char, l: Lang) -> Option<String> {
        let layer = self.st.layer(id)?;
        let mut text = self.value(layer, layer.props.prop("text/sourceText")?).as_text()?.text.clone();
        match c {
            '\u{8}' | '\u{7f}' => drop(text.pop()),
            '\u{1b}' => {
                self.typing = None;
                return Some(l.t("Selesai mengetik", "Done typing").into());
            }
            '\r' | '\n' => text.push('\n'),
            c if !c.is_control() => {
                if text == "Teks baru" || text == "New text" {
                    text.clear();
                }
                text.push(c);
            }
            _ => return None,
        }
        let r = self.st.run("layer.setText", json!({"layer": id.0, "text": text, "merge": "typing"}));
        Some(Self::ran(r, l, &text.replace('\n', " / ")))
    }

    fn end_pen(&mut self, closed: bool, l: Lang) -> String {
        let pts: Vec<[f64; 2]> = std::mem::take(&mut self.pen).into_iter().map(|p| [p.0, p.1]).collect();
        if pts.len() < 2 {
            return String::new();
        }
        let _ = self.st.run("edit.deselectAll", json!({}));
        let r = self.st.run("shape.newPath", json!({"space": "comp", "closed": closed, "vertices": pts, "fill": if closed { json!("#28a0dc") } else { json!(false) }, "stroke": "#ffffff", "strokeType": if closed { "none" } else { "solid" }, "strokeWidth": 8}));
        self.tool = Tool::Select;
        Self::ran(r, l, l.t("Bentuk baru", "New shape"))
    }

    fn add_shape(&mut self, a: (f64, f64), b: (f64, f64)) -> Result<(), String> {
        let (mut w, mut h) = ((a.0 - b.0).abs(), (a.1 - b.1).abs());
        let (mut cx, mut cy) = ((a.0 + b.0) / 2.0, (a.1 + b.1) / 2.0);
        if w < 4.0 && h < 4.0 {
            (w, h, cx, cy) = (220.0, 220.0, a.0, a.1);
        }
        if self.tool == Tool::Mask {
            let Some(layer) = self.st.current() else { return Err("select a layer".into()) };
            let id = layer.id;
            // corners in the space of the layer
            let q = self.st.corners(layer).ok_or("no picture")?;
            let (ux, uy) = ((q[1].0 - q[0].0, q[1].1 - q[0].1), (q[3].0 - q[0].0, q[3].1 - q[0].1));
            let size = self.st.source_box(id).ok_or("no picture")?;
            let into = |x: f64, y: f64| {
                let (dx, dy) = (x - q[0].0, y - q[0].1);
                let d = ux.0 * uy.1 - ux.1 * uy.0;
                let (s, t) = ((dx * uy.1 - dy * uy.0) / d, (ux.0 * dy - ux.1 * dx) / d);
                (size[0] + s * (size[2] - size[0]), size[1] + t * (size[3] - size[1]))
            };
            let (p, r) = (into(cx - w / 2.0, cy - h / 2.0), into(cx + w / 2.0, cy + h / 2.0));
            return self.st.run("layer.addMask", json!({"layer": id.0, "shape": "ellipse", "rect": [p.0, p.1, r.0 - p.0, r.1 - p.1]})).map(drop);
        }
        let (kind, fill) = match self.tool {
            Tool::Oval => ("ellipse", "#fac422"),
            Tool::Star => ("star", "#f08030"),
            _ => ("rect", "#28a0dc"),
        };
        self.st.run("edit.deselectAll", json!({}))?;
        self.st.run("shape.newShape", json!({"kind": kind, "size": [w, h], "position": [cx, cy], "space": "comp", "fill": fill, "strokeType": "none"})).map(drop)
    }
}

impl Craft for EffectCraft {
    type Act = Act;
    const NAME: &'static str = "EffectCraft";
    const VERSION: &'static str = "0.27.1";
    const BADGE: &'static str = "Fx";
    const OPENS: &'static [&'static str] = &["ecproj", "json", "lottie", "aep", "aepx", "svg", "png", "jpg", "jpeg", "gif", "webp", "mp4", "mov", "webm", "wav", "mp3"];

    fn new(l: Lang) -> Self {
        let mut st = Studio::new();
        if let Err(e) = st.start("rain") {
            eprintln!("EffectCraft: {e}");
        }
        Self {
            st,
            tool: Tool::Select,
            section: Section::Layer,
            shelf: Shelf::Popular,
            page: 0,
            view: View::new((1280.0, 720.0)),
            lines: Vec::new(),
            top: 0,
            row: 0,
            bars: Rect::new(0, 0, 0, 0),
            names: 0,
            fx: None,
            grab: None,
            pen: Vec::new(),
            typing: None,
            film: None,
            size: 1,
            news: None,
            pointer: (0.0, 0.0),
            lang: l,
            gesture: 0,
        }
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [167, 122, 255], [250, 196, 34]) } else { CraftPalette::new(false, [104, 58, 208], [190, 120, 0]) }
    }

    fn subtitle(&self, _l: Lang) -> String {
        self.title()
    }

    fn set_lang(&mut self, l: Lang) {
        self.lang = l;
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::Spark, Act::Section(Section::Library))
    }

    fn tabs(&self, l: Lang, _d: DeviceClass) -> Vec<Tab<Act>> {
        let large = |b: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(b);
        let two = |a: Vec<RibbonBtn<Cmd<Act>>>, c: Vec<RibbonBtn<Cmd<Act>>>| RibbonColumn::Cluster2 { top: a, bottom: c };
        let tab = |title: &str, file: bool, groups| Tab { title: title.into(), is_file: file, groups };
        let small = |a: &str, e: &str, w: i32, act: Act| big(if l.is_en() { e } else { a }, Icon::None, w, act);
        let start = |i: usize| small(STARTS[i].1, STARTS[i].2, 104, Act::Start(i));
        let tool = |i: usize| small(TOOLS[i].1, TOOLS[i].2, 66, Act::Tool(TOOLS[i].0)).active(self.tool == TOOLS[i].0);
        let fx = |i: usize| small(POPULAR[i].1, POPULAR[i].2, 104, Act::Fx(POPULAR[i].0));
        let shelf = |a: &str, e: &str, s: Shelf| small(a, e, 84, Act::Shelf(s)).active(self.section == Section::Library && self.shelf == s);
        let playing = self.st.playing();
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(l.t("Mulai dari", "Start from"), vec![two((0..6).map(start).collect(), (6..11).map(start).collect())]),
                    group(l.t("Simpan", "Save"), vec![large(big(".ecproj", Icon::Save, 60, Act::Export("ecproj")))]),
                    group(l.t("Ekspor", "Export"), vec![large(big("MP4", Icon::Export, 48, Act::Export("mp4"))), two(vec![small("GIF", "GIF", 48, Act::Export("gif")), small("WebM", "WebM", 52, Act::Export("webm"))], vec![small("PNG", "PNG", 48, Act::Export("png")), small("Lottie", "Lottie", 52, Act::Export("json"))])]),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(l.t("Alat", "Tools"), vec![two((0..4).map(tool).collect(), (4..7).map(tool).collect())]),
                    group(
                        l.t("Layer baru", "New layer"),
                        vec![two(
                            vec![small("Teks", "Text", 66, Act::New("text")), small("Bidang", "Solid", 66, Act::New("solid")), small("Null", "Null", 58, Act::New("null"))],
                            vec![small("Penyesuai", "Adjust", 66, Act::New("adjust")), small("Kamera", "Camera", 66, Act::New("camera")), small("Lampu", "Light", 58, Act::New("light"))],
                        )],
                    ),
                    group(l.t("Putar", "Play"), vec![large(small(if playing { "Jeda" } else { "Putar" }, if playing { "Pause" } else { "Play" }, 56, Act::Play).accent(true))]),
                ],
            ),
            tab(
                "Layer",
                false,
                vec![
                    group(
                        l.t("Urutan", "Order"),
                        vec![two(vec![small("Ke depan", "To front", 72, Act::Order("front")), small("Maju", "Forward", 60, Act::Order("forward"))], vec![small("Ke belakang", "To back", 72, Act::Order("back")), small("Mundur", "Back", 60, Act::Order("backward"))])],
                    ),
                    group(
                        l.t("Waktu", "Time"),
                        vec![two(
                            vec![small("Mulai di sini", "Start here", 88, Act::Trim("trimInToTime")), small("Geser ke sini", "Move here", 88, Act::Trim("moveInToTime"))],
                            vec![small("Akhiri di sini", "End here", 88, Act::Trim("trimOutToTime")), small("Belah", "Split", 88, Act::Split)],
                        )],
                    ),
                    group(
                        l.t("Ubah", "Edit"),
                        vec![two(vec![small("Duplikat", "Duplicate", 72, Act::Duplicate), small("Tengah X", "Center X", 66, Act::Align("hcenter"))], vec![small("Hapus", "Delete", 72, Act::Delete), small("Tengah Y", "Center Y", 66, Act::Align("vcenter"))])],
                    ),
                    group(l.t("Keyframe", "Keyframes"), vec![stack(small("Haluskan", "Easy ease", 74, Act::Ease), small("Pra-komposisi", "Precompose", 88, Act::Precompose))]),
                ],
            ),
            tab(
                l.t("Efek", "Effects"),
                false,
                vec![
                    group(l.t("Efek", "Effects"), vec![two([0, 4, 5, 8, 15].map(fx).into(), [22, 25, 27, 36, 37].map(fx).into())]),
                    group(l.t("Pustaka", "Library"), vec![two(vec![shelf("Teks", "Text", Shelf::Text), shelf("Transisi", "Transitions", Shelf::Cuts)], vec![shelf("Gerak", "Motion", Shelf::Moves), shelf("Latar", "Backdrops", Shelf::Backs)])]),
                ],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(big(l.t("Pas", "Fit"), Icon::PagePortrait, 40, Act::Fit)), stack(big("+", Icon::ZoomIn, 44, Act::Zoom(1.3)), big("-", Icon::ZoomOut, 44, Act::Zoom(1.0 / 1.3)))]),
                    group(
                        l.t("Lompat ke", "Go to"),
                        vec![two(vec![small("Awal", "Start", 60, Act::Go(0)), small("Key sebelumnya", "Previous key", 96, Act::Jump("time.previousKey"))], vec![small("Akhir", "End", 60, Act::Go(i64::MAX)), small("Key berikutnya", "Next key", 96, Act::Jump("time.nextKey"))])],
                    ),
                    group(l.t("Panel", "Panel"), vec![two(SECTIONS[..2].iter().map(|s| small(s.2, s.3, 78, Act::Section(s.0)).active(self.section == s.0)).collect(), SECTIONS[2..].iter().map(|s| small(s.2, s.3, 78, Act::Section(s.0)).active(self.section == s.0)).collect())]),
                ],
            ),
        ]
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        let ids = self.picked_json();
        let one = self.st.picked().first().copied();
        let r: Result<(), String> = match a {
            Act::Start(i) => {
                let r = self.st.start(STARTS[i].0);
                (self.fx, self.typing, self.top, self.page, self.tool) = (None, None, 0, 0, Tool::Select);
                self.pen.clear();
                self.view.zoom = 1.0;
                return Self::ran(r, l, l.t(STARTS[i].1, STARTS[i].2));
            }
            Act::Tool(t) => {
                self.tool = t;
                self.typing = None;
                self.pen.clear();
                return match t {
                    Tool::Pen => l.t("Klik titik demi titik; Enter selesai, klik titik awal menutup", "Click point by point; Enter ends, clicking the first point closes").into(),
                    Tool::Text => l.t("Klik tempat teksnya", "Click where the text goes").into(),
                    Tool::Mask if one.is_none() => Self::need(l),
                    Tool::Mask => l.t("Seret di atas layer: hanya bagian itu yang terlihat", "Drag over the layer: only that part shows").into(),
                    _ => TOOLS.iter().find(|x| x.0 == t).map_or(String::new(), |x| l.t(x.1, x.2).into()),
                };
            }
            Act::Section(s) => {
                (self.section, self.page) = (s, 0);
                return String::new();
            }
            Act::Shelf(s) => {
                (self.section, self.shelf, self.page) = (Section::Library, s, 0);
                return String::new();
            }
            Act::Page(p) => {
                self.page = p;
                return String::new();
            }
            Act::Layer(id) => {
                self.st.pick(&[id]);
                (self.fx, self.typing, self.page) = (None, None, 0);
                return String::new();
            }
            Act::Play => {
                self.typing = None;
                self.st.play();
                return String::new();
            }
            Act::Go(f) => {
                self.st.stop();
                self.st.go(f);
                return String::new();
            }
            Act::Step(d) => {
                self.st.stop();
                let f = self.st.frame() + d;
                self.st.go(f);
                return String::new();
            }
            Act::Jump(id) => self.st.run(id, json!({})).map(drop),
            Act::Fit => {
                self.view.fit();
                return String::new();
            }
            Act::Zoom(k) => {
                self.view.zoom_by(k);
                return format!("{:.0}%", self.view.zoom * 100.0);
            }
            Act::PickFx(u) => {
                (self.fx, self.page) = (Some(u), 0);
                return String::new();
            }
            Act::Size(i) => {
                self.size = i;
                return String::new();
            }
            Act::Cancel => {
                if let Some(f) = &self.film {
                    f.cancel();
                }
                return String::new();
            }
            Act::Export(ext @ ("mp4" | "gif" | "webm" | "mov" | "wav")) => {
                if self.film.is_some() {
                    return l.t("Satu ekspor masih berjalan", "An export is still running").into();
                }
                self.st.stop();
                let share = SIZES[self.size].0 * if ext == "gif" { 0.5 } else { 1.0 };
                return match self.st.film(ext, share, (ext == "gif").then_some(12.0)) {
                    Ok(f) => {
                        self.film = Some(f);
                        self.section = Section::Comp;
                        format!("{} .{ext}", l.t("Membuat", "Making"))
                    }
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
            Act::Export(ext) => {
                let b = self.st.export(ext);
                return self.save(ext, b, l);
            }
            Act::CompSize(w, h) => {
                let r = self.st.run("comp.settings", json!({"width": w, "height": h, "anchor": 4}));
                self.view.zoom = 1.0;
                r.map(drop)
            }
            Act::Fps(f) => self.st.run("comp.settings", json!({ "frameRate": f })).map(drop),
            Act::Backdrop(i) => self.st.run("comp.settings", json!({ "background": color_hex(COLORS[i]) })).map(drop),
            Act::Work(w) => match w {
                "all" => {
                    let d = self.st.comp().map_or(1.0, |c| seconds(c.duration));
                    self.st.run("comp.workArea", json!({"start": 0, "end": d})).map(drop)
                }
                w => self.st.run("comp.workArea", json!({ "set": w })).map(drop),
            },
            Act::New(kind) => {
                let _ = self.st.run("edit.deselectAll", json!({}));
                let (w, h) = self.view.page;
                let r = match kind {
                    "text" => self.st.add("layer.newText", json!({"text": l.t("Teks baru", "New text"), "font": "Inter", "style": "Bold", "size": 96, "fill": "#ffffff", "justify": "center", "position": [w / 2.0, h / 2.0]})),
                    "solid" => self.st.add("layer.newSolid", json!({"color": "#4660dc"})),
                    "adjust" => self.st.add("layer.newAdjustment", json!({})),
                    "null" => self.st.add("layer.newNull", json!({})),
                    "camera" => self.st.add("layer.newCamera", json!({"preset": "35mm"})),
                    _ => self.st.add("layer.newLight", json!({"kind": "Point"})),
                };
                self.section = Section::Layer;
                if kind == "text"
                    && let Ok(id) = &r
                {
                    self.typing = Some(*id);
                    return l.t("Ketik teksnya, Esc selesai", "Type the text, Esc ends").into();
                }
                r.map(drop)
            }
            Act::Back(id) => {
                let r = self.st.run("edit.deselectAll", json!({})).and_then(|_| self.st.add("layer.newSolid", json!({"name": l.t("Latar", "Background"), "color": "#000000"})));
                r.and_then(|n| {
                    self.st.run("anim.applyBuiltinPreset", json!({"preset": id, "layers": [n.0]}))?;
                    self.st.run("layer.arrange", json!({"layers": [n.0], "to": "back"}))?;
                    self.st.run("layer.moveInToStart", json!({"layers": [n.0]})).map(drop)
                })
            }
            _ if one.is_none() => return Self::need(l),
            Act::Eye(id) => {
                let on = self.st.layer(id).is_some_and(|x| x.switches.video);
                self.st.run("layer.setSwitch", json!({"layers": [id.0], "switch": "video", "value": !on})).map(drop)
            }
            Act::Solo(id) => {
                let on = self.st.layer(id).is_some_and(|x| x.switches.solo);
                self.st.run("layer.setSwitch", json!({"layers": [id.0], "switch": "solo", "value": !on})).map(drop)
            }
            Act::Lock(id) => {
                let on = self.st.layer(id).is_some_and(|x| x.switches.locked);
                self.st.run("layer.setSwitch", json!({"layers": [id.0], "switch": "lock", "value": !on})).map(drop)
            }
            Act::Fx(id) => {
                let name = effects::find(id).map_or(String::new(), |e| words::effect(id, e.name, l));
                let r = self.st.run("effect.apply", json!({"effect": id, "layers": ids}));
                (self.fx, self.page, self.section) = (None, 0, Section::Effects);
                return Self::ran(r, l, &name);
            }
            Act::Preset(id) => self.st.run("anim.applyBuiltinPreset", json!({"preset": id, "layers": ids})).map(drop),
            Act::TextPreset(id) => {
                let text = self.st.current().is_some_and(|x| matches!(x.source, LayerSource::Text));
                if !text {
                    return l.t("Pilih layer teks dulu", "Select a text layer first").into();
                }
                // from where the layer begins, so that it can be seen
                let t = self.st.current().map_or(Tick(0), |x| x.in_point.max(Tick(0)));
                let was = self.st.s.time();
                self.st.s.set_time(t);
                let r = self.st.run("layer.applyTextPreset", json!({"layer": one.map(|i| i.0), "preset": id}));
                self.st.s.set_time(was);
                r.map(drop)
            }
            Act::FxEye(u) => {
                let on = self.st.current().and_then(|x| x.props.find_group(u)).is_some_and(|g| g.enabled);
                self.st.run("effect.toggle", json!({"layer": one.map(|i| i.0), "effect": u, "value": !on})).map(drop)
            }
            Act::FxDelete(u) => {
                self.fx = None;
                self.st.run("effect.remove", json!({"layer": one.map(|i| i.0), "effect": u})).map(drop)
            }
            Act::FxUp(u) => {
                let at = self.st.current().and_then(|x| x.effects()).and_then(|e| e.groups().position(|g| g.uid == u)).unwrap_or(0);
                if at == 0 {
                    return String::new();
                }
                self.st.run("effect.reorder", json!({"layer": one.map(|i| i.0), "effect": u, "index": at - 1})).map(drop)
            }
            Act::Option(u, v) => self.put(one.unwrap_or(LayerId(0)), u, json!(v), true),
            Act::Check(u, v) => self.put(one.unwrap_or(LayerId(0)), u, json!(v), true),
            Act::Paint(u, i) => self.put(one.unwrap_or(LayerId(0)), u, color_json(COLORS[i]), true),
            Act::Key(u) => {
                let still = self.st.current().and_then(|x| x.props.find(u)).is_none_or(|p| p.keys.is_empty());
                let id = if still { "prop.toggleAnimation" } else { "prop.toggleKey" };
                self.st.run(id, json!({"layer": one.map(|i| i.0), "prop": u})).map(drop)
            }
            Act::TextColor(i) => self.st.run("layer.setText", json!({"layer": one.map(|i| i.0), "fill": color_hex(COLORS[i])})).map(drop),
            Act::TextStyle(s) => self.st.run("layer.setText", json!({"layer": one.map(|i| i.0), "style": s})).map(drop),
            Act::Blend(m) => self.st.run("layer.setBlendMode", json!({"layers": ids, "mode": m})).map(drop),
            Act::Switch(s) => {
                let r = self.st.run("layer.setSwitch", json!({"layers": ids, "switch": s})).map(drop);
                if s == "motionBlur" {
                    let _ = self.st.run("comp.setSwitch", json!({"switch": "motionBlur", "value": true}));
                }
                r
            }
            Act::Parent => {
                let (has, up) = self.st.comp().map_or((false, None), |c| {
                    let i = c.layers.iter().position(|x| Some(x.id) == one).unwrap_or(0);
                    (c.layers.get(i).is_some_and(|x| x.parent.is_some()), i.checked_sub(1).and_then(|i| c.layers.get(i)).map(|x| x.id.0))
                });
                self.st.run("layer.setParent", json!({"layers": ids, "parent": if has { None } else { up }})).map(drop)
            }
            Act::Matte(op) => self.st.run("layer.trackMatte", json!({"layers": ids, "op": op})).map(drop),
            Act::Duplicate => self.st.run("edit.duplicate", json!({ "layers": ids })).map(drop),
            Act::Delete => {
                self.typing = None;
                if self.st.s.state.selected_keys.is_empty() { self.st.run("edit.clear", json!({ "layers": ids })).map(drop) } else { self.st.run("keys.delete", json!({})).map(drop) }
            }
            Act::Order(to) => self.st.run("layer.arrange", json!({"layers": ids, "to": to})).map(drop),
            Act::Align(edge) => self.st.run("layer.align", json!({"layers": ids, "edge": edge})).map(drop),
            Act::Trim(op) => self.st.run("layer.timing", json!({"layers": ids, "op": op})).map(drop),
            Act::Split => self.st.run("edit.splitLayer", json!({ "layers": ids })).map(drop),
            Act::Precompose => self.st.run("layer.precompose", json!({"layers": ids, "mode": "move"})).map(drop),
            Act::Type => {
                self.typing = if self.typing.is_some() { None } else { one };
                return String::new();
            }
            Act::Ease => {
                if self.st.s.state.selected_keys.is_empty() {
                    let _ = self.st.run("keys.selectAll", json!({ "layers": ids }));
                }
                self.st.run("keys.easyEase", json!({})).map(drop)
            }
        };
        Self::ran(r, l, "")
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let phone = area.w < 480;
        // as high as its layers need, so that the picture gets the rest
        let rows = self.st.comp().map_or(0, |c| c.layers.len()).max(5) as i32;
        let h = (area.h * if phone { 40 } else { 38 } / 100).min(ui.px(30.0) + rows * ui.px(18.0)).max(ui.px(96.0));
        self.draw_stage(ui, Rect::new(area.x, area.y, area.w, area.h - h));
        self.draw_timeline(ui, Rect::new(area.x, area.y + area.h - h, area.w, h));
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&SECTIONS.iter().map(|(s, _, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect::<Vec<_>>());
        match self.section {
            Section::Layer => self.layer_panel(p),
            Section::Effects => self.effects_panel(p),
            Section::Library => self.library_panel(p),
            Section::Comp => self.comp_panel(p),
        }
    }

    fn status(&self, l: Lang) -> String {
        let film = self.film.as_ref().map(|f| {
            let (a, b) = f.progress();
            format!("{} .{} {a}/{b} · ", l.t("Membuat", "Making"), f.ext)
        });
        format!("{}{}/{} · {} ms", film.unwrap_or_default(), self.st.frame() + 1, self.st.frames(), self.st.ms)
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        if !(if back { self.st.s.undo() } else { self.st.s.redo() }) {
            return None;
        }
        Some((self.st.s.history.undo.len(), self.st.s.history.redo.len()))
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        let merge = if id.starts_with("comp.") || id == "text.size" { self.joined(first) } else { String::new() };
        let Some(layer) = self.st.current() else {
            return match id {
                "comp.duration" => self.st.run("comp.settings", json!({"duration": v, "merge": merge})).err().unwrap_or_default(),
                _ => String::new(),
            };
        };
        let lid = layer.id;
        let r = match id {
            "comp.duration" => self.st.run("comp.settings", json!({"duration": v, "merge": merge})).map(drop),
            "text.size" => self.st.run("layer.setText", json!({"layer": lid.0, "size": v.round(), "merge": merge})).map(drop),
            "scale" => {
                let q = layer.transform().and_then(|t| t.get("scale")).map(|q| (q.uid, self.value(layer, q).components()));
                match q {
                    Some((u, c)) => {
                        // both directions keep their proportions
                        let k = if c[0].abs() < 1e-6 { 1.0 } else { v / c[0] };
                        let all: Vec<f64> = c.iter().enumerate().map(|(i, x)| if i == 0 || x.abs() < 1e-6 { v } else { x * k }).collect();
                        self.put(lid, u, json!(all), first)
                    }
                    None => Ok(()),
                }
            }
            _ => {
                let mut it = id.split('.').skip(1).filter_map(|x| x.parse::<u64>().ok());
                let (Some(u), Some(k)) = (it.next(), it.next()) else { return String::new() };
                let Some(now) = layer.props.find(u).map(|q| self.value(layer, q)) else { return String::new() };
                let mut c = now.components();
                if let Some(x) = c.get_mut(k as usize) {
                    *x = v;
                }
                let j = if c.len() == 1 { json!(c[0]) } else { json!(c) };
                self.put(lid, u, j, first)
            }
        };
        r.err().unwrap_or_default()
    }

    fn down(&mut self, x: i32, y: i32, mods: u8, l: Lang) -> Option<String> {
        self.st.stop();
        self.typing = self.typing.filter(|_| self.tool == Tool::Text);
        if y >= self.bars.y - self.row - 8 && self.bars.w > 0 {
            if x < self.bars.x - 4 {
                return None;
            }
            let t = self.tick_at(x);
            match self.line_at(y) {
                Some(Line::Layer(id)) => {
                    let Some(layer) = self.st.layer(id) else { return None };
                    let (a, b) = (layer.in_point, layer.out_point);
                    let d = self.st.comp().map_or(1, |c| c.duration.0.max(1)) as f64;
                    let px = |t: Tick| self.bars.x + (t.0 as f64 / d * f64::from(self.bars.w)) as i32;
                    let (x0, x1) = (px(a.max(Tick(0))), px(b).min(self.bars.x + self.bars.w));
                    let was = self.st.picked().contains(&id);
                    if !was || mods & bz_win::MOD_SHIFT != 0 {
                        let mut all = if mods & bz_win::MOD_SHIFT != 0 { self.st.picked() } else { Vec::new() };
                        all.push(id);
                        self.st.pick(&all);
                        (self.fx, self.page) = (None, 0);
                    }
                    let edge = if (x - x0).abs() <= 5 { -1 } else if (x - x1).abs() <= 5 { 1 } else { 0 };
                    if (x0 - 5..=x1 + 5).contains(&x) {
                        self.grab = Some(Grab::Bar { edge, at: t, first: true });
                    }
                    return None;
                }
                Some(Line::Prop(id, uid)) => {
                    let layer = self.st.layer(id)?;
                    let d = self.st.comp().map_or(1, |c| c.duration.0.max(1)) as f64;
                    let near = layer.props.find(uid)?.keys.iter().map(|k| k.time).find(|k| {
                        let kx = f64::from(self.bars.x) + layer.comp_time(*k).0 as f64 / d * f64::from(self.bars.w);
                        (kx - f64::from(x)).abs() < 6.0
                    });
                    if let Some(k) = near {
                        let on = self.st.s.state.selected_keys.iter().any(|s| s.layer == id && s.prop == uid && s.time == k);
                        if !on {
                            let r = self.st.run("keys.select", json!({"keys": [{"layer": id.0, "prop": uid, "time": seconds(k)}], "add": mods & bz_win::MOD_SHIFT != 0}));
                            if let Err(e) = r {
                                return Some(e);
                            }
                        }
                        self.grab = Some(Grab::Keys { at: t, first: true });
                        return None;
                    }
                }
                None => {}
            }
            self.st.s.set_time(t);
            self.grab = Some(Grab::Scrub);
            return None;
        }
        if !self.view.area.contains(x, y) {
            return None;
        }
        let at = self.view.to_page(x, y);
        self.pointer = at;
        if mods & bz_win::MOD_CTRL != 0 {
            self.grab = Some(Grab::Pan(x, y));
            return None;
        }
        match self.tool {
            Tool::Select => {}
            Tool::Text => {
                let _ = self.st.run("edit.deselectAll", json!({}));
                let r = self.st.add("layer.newText", json!({"text": l.t("Teks baru", "New text"), "font": "Inter", "style": "Bold", "size": 96, "fill": "#ffffff", "justify": "center", "position": [at.0, at.1]}));
                self.tool = Tool::Select;
                self.section = Section::Layer;
                return Some(match r {
                    Ok(id) => {
                        self.typing = Some(id);
                        l.t("Ketik teksnya, Esc selesai", "Type the text, Esc ends").into()
                    }
                    Err(e) => e,
                });
            }
            Tool::Pen => {
                if self.pen.len() > 2 {
                    let p = self.view.to_screen(self.pen[0].0, self.pen[0].1);
                    if (p.0 - f64::from(x)).hypot(p.1 - f64::from(y)) < 10.0 {
                        return Some(self.end_pen(true, l));
                    }
                }
                self.pen.push(at);
                return None;
            }
            _ => {
                self.grab = Some(Grab::Shape { from: at, to: at });
                return None;
            }
        }
        // the frame of the selected layer
        if let Some(layer) = self.st.current()
            && !layer.switches.locked
            && let Some(q) = self.st.corners(layer)
        {
            let c = q.map(|p| self.view.to_screen(p.0, p.1));
            let near = |p: (f64, f64)| (p.0 - f64::from(x)).abs() < 9.0 && (p.1 - f64::from(y)).abs() < 9.0;
            let center = self.st.anchor(layer).unwrap_or(((q[0].0 + q[2].0) / 2.0, (q[0].1 + q[2].1) / 2.0));
            let (dx, dy) = (at.0 - center.0, at.1 - center.1);
            let get = |id: &str| layer.transform().and_then(|t| t.get(id)).map(|p| self.value(layer, p).components()).unwrap_or_default();
            if near(self.turn_handle(c).1) {
                let angle = get("rotation").first().copied().unwrap_or(0.0);
                self.grab = Some(Grab::Turn { center, from: dy.atan2(dx), angle, first: true });
                return None;
            }
            if c.into_iter().any(near) {
                let s = get("scale");
                self.grab = Some(Grab::Scale { center, from: dx.hypot(dy).max(1.0), scale: [s.first().copied().unwrap_or(100.0), s.get(1).copied().unwrap_or(100.0)], first: true });
                return None;
            }
        }
        let Some(id) = self.st.at(at.0, at.1) else {
            let _ = self.st.run("edit.deselectAll", json!({}));
            return None;
        };
        let mut all = self.st.picked();
        if !all.contains(&id) {
            if mods & bz_win::MOD_SHIFT == 0 {
                all.clear();
            }
            all.push(id);
            self.st.pick(&all);
            (self.fx, self.page) = (None, 0);
        }
        let from = all
            .iter()
            .filter_map(|id| {
                let l = self.st.layer(*id)?;
                let p = l.transform()?.get("position")?;
                Some((*id, self.value(l, p).as_vec2()))
            })
            .collect();
        self.grab = Some(Grab::Move { at, from, first: true });
        None
    }

    fn drag(&mut self, x: i32, y: i32, _mods: u8) -> bool {
        let at = self.view.to_page(x, y);
        self.pointer = at;
        let Some(g) = self.grab.take() else { return false };
        let one = self.st.picked().first().copied();
        let mut r = Ok(());
        let next = match g {
            Grab::Move { at: was, from, first } => {
                let (dx, dy) = (at.0 - was.0, at.1 - was.1);
                let mut first = first;
                if !first || dx.hypot(dy) * self.view.scale() > 3.0 {
                    for (id, p) in &from {
                        let Some(q) = self.st.layer(*id).and_then(|l| l.transform()).and_then(|t| t.get("position")).map(|q| (q.uid, q.value.components().len())) else { continue };
                        let mut v = vec![(p[0] + dx).round(), (p[1] + dy).round()];
                        if q.1 > 2 {
                            let z = self.st.layer(*id).and_then(|l| Some(self.value(l, l.transform()?.get("position")?).as_vec3()[2])).unwrap_or(0.0);
                            v.push(z);
                        }
                        r = self.put(*id, q.0, json!(v), first);
                        first = false;
                    }
                }
                Grab::Move { at: was, from, first }
            }
            Grab::Scale { center, from, scale, first } => {
                let k = (at.0 - center.0).hypot(at.1 - center.1) / from;
                if let Some((id, u, n)) = one.and_then(|id| self.st.layer(id)?.transform()?.get("scale").map(|q| (id, q.uid, q.value.components().len()))) {
                    let mut v = vec![(scale[0] * k * 10.0).round() / 10.0, (scale[1] * k * 10.0).round() / 10.0];
                    v.extend((2..n).map(|_| 100.0));
                    r = self.put(id, u, json!(v), first);
                }
                Grab::Scale { center, from, scale, first: false }
            }
            Grab::Turn { center, from, angle, first } => {
                let mut to = angle + ((at.1 - center.1).atan2(at.0 - center.0) - from).to_degrees();
                if (to / 45.0 - (to / 45.0).round()).abs() < 0.05 {
                    to = (to / 45.0).round() * 45.0;
                }
                if let Some((id, u)) = one.and_then(|id| self.st.layer(id)?.transform()?.get("rotation").map(|q| (id, q.uid))) {
                    r = self.put(id, u, json!((to * 10.0).round() / 10.0), first);
                }
                Grab::Turn { center, from, angle, first: false }
            }
            Grab::Shape { from, .. } => Grab::Shape { from, to: at },
            Grab::Scrub => {
                let t = self.tick_at(x);
                self.st.s.set_time(t);
                Grab::Scrub
            }
            Grab::Bar { edge, at: was, first } => {
                let t = self.tick_at(x);
                if t == was {
                    self.grab = Some(Grab::Bar { edge, at: was, first });
                    return true;
                }
                let d = seconds(Tick(t.0 - was.0));
                let key = ["inDelta", "delta", "outDelta"][(edge + 1) as usize];
                let merge = self.joined(first);
                r = self.st.run("layer.timing", json!({"layers": self.picked_json(), key: d, "merge": merge})).map(drop);
                Grab::Bar { edge, at: t, first: false }
            }
            Grab::Keys { at: was, first } => {
                let t = self.tick_at(x);
                if t == was {
                    self.grab = Some(Grab::Keys { at: was, first });
                    return true;
                }
                let merge = self.joined(first);
                r = self.st.run("keys.move", json!({"delta": seconds(Tick(t.0 - was.0)), "merge": merge})).map(drop);
                Grab::Keys { at: t, first: false }
            }
            Grab::Pan(x0, y0) => {
                self.view.pan(x - x0, y - y0);
                Grab::Pan(x, y)
            }
        };
        if let Err(e) = r {
            self.news = Some(e);
        }
        self.grab = Some(next);
        true
    }

    fn up(&mut self) {
        if let Some(Grab::Shape { from, to }) = self.grab.take() {
            let r = self.add_shape(from, to);
            self.tool = Tool::Select;
            self.section = Section::Layer;
            if let Err(e) = r {
                self.news = Some(e);
            }
        }
    }

    fn hover(&mut self, x: i32, y: i32) -> bool {
        if self.pen.is_empty() || !self.view.area.contains(x, y) {
            return false;
        }
        self.pointer = self.view.to_page(x, y);
        true
    }

    fn wheel(&mut self, dy: i32) {
        self.view.zoom_by(if dy > 0 { 1.15 } else { 1.0 / 1.15 });
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        if let Some(id) = self.typing {
            return self.type_key(id, char::from_u32(key)?, l);
        }
        let picked = !self.st.picked().is_empty();
        let nudge = |s: &mut Self, x: i32, y: i32| {
            let ids = s.picked_json();
            s.st.run("layer.nudge", json!({"layers": ids, "x": x, "y": y})).err().unwrap_or_default()
        };
        match key {
            bz_win::KEY_LEFT if picked => return Some(nudge(self, -4, 0)),
            bz_win::KEY_RIGHT if picked => return Some(nudge(self, 4, 0)),
            bz_win::KEY_UP if picked => return Some(nudge(self, 0, -4)),
            bz_win::KEY_DOWN if picked => return Some(nudge(self, 0, 4)),
            bz_win::KEY_LEFT => return Some(self.act(Act::Step(-1), l)),
            bz_win::KEY_RIGHT => return Some(self.act(Act::Step(1), l)),
            bz_win::KEY_UP => {
                self.top = self.top.saturating_sub(1);
                return Some(String::new());
            }
            bz_win::KEY_DOWN => {
                self.top += 1;
                return Some(String::new());
            }
            bz_win::KEY_HOME => return Some(self.act(Act::Go(0), l)),
            bz_win::KEY_END => return Some(self.act(Act::Go(i64::MAX), l)),
            _ => {}
        }
        let a = match char::from_u32(key)? {
            ' ' => Act::Play,
            ',' => Act::Step(-1),
            '.' => Act::Step(1),
            'v' => Act::Tool(Tool::Select),
            't' => Act::Tool(Tool::Text),
            'r' => Act::Tool(Tool::Rect),
            'o' => Act::Tool(Tool::Oval),
            'p' => Act::Tool(Tool::Pen),
            'm' => Act::Tool(Tool::Mask),
            '[' => Act::Trim("trimInToTime"),
            ']' => Act::Trim("trimOutToTime"),
            's' => Act::Split,
            'd' => Act::Duplicate,
            'j' => Act::Jump("time.previousKey"),
            'k' => Act::Jump("time.nextKey"),
            'f' => Act::Fit,
            '+' | '=' => Act::Zoom(1.25),
            '-' => Act::Zoom(0.8),
            '\u{8}' | '\u{7f}' | 'x' => Act::Delete,
            '\r' | '\n' if !self.pen.is_empty() => return Some(self.end_pen(false, l)),
            '\r' | '\n' => Act::Type,
            '\u{1b}' => {
                self.pen.clear();
                self.tool = Tool::Select;
                return Some(String::new());
            }
            _ => return None,
        };
        Some(self.act(a, l))
    }

    fn tick(&mut self) -> bool {
        let mut paint = self.st.follow();
        if let Some(r) = self.film.as_ref().and_then(|f| f.finished()) {
            let ext = self.film.take().map_or("", |f| f.ext);
            let s = self.save(ext, r, self.lang);
            self.news = Some(s);
            paint = true;
        }
        paint || self.film.is_some()
    }

    fn busy(&self) -> bool {
        self.st.playing() || self.st.waiting()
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
            "time" => {
                let t = Tick::from_seconds_f64(value.parse().unwrap_or(0.0));
                let t = self.st.rate().snap(t);
                self.st.s.set_time(t);
            }
            "layer" => {
                if let Some(id) = self.st.comp().and_then(|c| c.layers.iter().find(|x| x.name.eq_ignore_ascii_case(value)).map(|x| x.id)) {
                    self.st.pick(&[id]);
                }
            }
            "section" => self.section = SECTIONS.iter().find(|s| s.1 == value).map_or(Section::Layer, |s| s.0),
            "shelf" => {
                self.shelf = match value {
                    "text" => Shelf::Text,
                    "motion" => Shelf::Moves,
                    "transitions" => Shelf::Cuts,
                    "backgrounds" => Shelf::Backs,
                    v => CATEGORIES.iter().position(|c| c.0.eq_ignore_ascii_case(v)).map_or(Shelf::Popular, Shelf::Category),
                };
                self.section = Section::Library;
            }
            "fx" => {
                if let Some(e) = POPULAR.iter().find(|e| e.0 == value || e.2.eq_ignore_ascii_case(value)) {
                    self.act(Act::Fx(e.0), l);
                }
            }
            "play" => self.st.play(),
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        self.st.open(path)?;
        (self.fx, self.typing, self.top) = (None, None, 0);
        Ok(format!("{} · {} layer {}", path.rsplit(['/', '\\']).next().unwrap_or(path), self.st.comp().map_or(0, |c| c.layers.len()), l.t("di komposisi", "in the composition")))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.st.export(ext)
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}
