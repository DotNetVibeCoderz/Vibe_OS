//! The work area, the panel and the commands of MaterialCraft.

use craft_bz_app::{
    Cmd, Craft, CraftPalette, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, big, bz_win, group, save_document, stack,
};
use materialcraft_core::{NodeId, Value};
use serde_json::json;

use crate::studio::{Control, Studio, THUMB, materials, parts, whole};
use crate::words;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Show {
    Split,
    Model,
    Graph,
    Map,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Gallery,
    Node,
    Library,
    Model,
    Maps,
}

const SECTIONS: [(Section, &str, &str); 5] = [
    (Section::Gallery, "Material", "Materials"),
    (Section::Node, "Node", "Node"),
    (Section::Library, "Pustaka", "Library"),
    (Section::Model, "Model 3D", "3D model"),
    (Section::Maps, "Peta", "Maps"),
];

const SHAPES: [(&str, &str, &str); 8] = [
    ("rounded_cube", "Kubus", "Cube"),
    ("sphere", "Bola", "Sphere"),
    ("material_ball", "Bola uji", "Test ball"),
    ("cylinder", "Tabung", "Cylinder"),
    ("torus", "Torus", "Torus"),
    ("plane", "Bidang", "Plane"),
    ("cloth", "Kain", "Cloth"),
    ("crate", "Peti", "Crate"),
];

/// The procedural lights; the photographs of upstream are not in the package.
const LIGHTS: [(&str, &str, &str); 6] = [
    ("studio", "Studio", "Studio"),
    ("contrast", "Kontras", "Contrast"),
    ("overcast", "Mendung", "Overcast"),
    ("sunset", "Senja", "Sunset"),
    ("warehouse", "Gudang", "Warehouse"),
    ("night", "Malam", "Night"),
];

const SIZES: [u32; 4] = [128, 256, 512, 1024];

#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    /// A ready material of the library.
    Material(usize),
    Starter(usize),
    Show(Show),
    Section(Section),
    Page(i32),
    Category(usize),
    Add(String),
    Delete,
    Duplicate,
    Mute,
    /// A parameter of the selected node: a switch or the next choice.
    Set(String, serde_json::Value),
    Default,
    Shape(&'static str),
    Light(&'static str),
    Relief,
    Ground,
    Wires,
    Channel(&'static str),
    Size(u32),
    Seed,
    Fit,
    Zoom(f64),
    Export(&'static str),
    ExportMaps,
}

enum Grab {
    Orbit(i32, i32),
    Pan(i32, i32),
    Node { id: NodeId, off: (f32, f32), first: bool },
    Wire { from: NodeId, port: String, at: (i32, i32) },
}

pub struct MaterialCraft {
    pub studio: Studio,
    pub show: Show,
    pub section: Section,
    /// The graph point in the middle of its view, and pixels for one unit.
    at: (f32, f32),
    pub zoom: f32,
    fit: bool,
    pub graph: Rect,
    pub model: Rect,
    page: usize,
    pages: usize,
    category: usize,
    material: Option<usize>,
    channel: Option<&'static str>,
    grab: Option<Grab>,
    last: (i32, i32),
    /// The last change of something that moves, in milliseconds of the clock.
    live: Option<u64>,
    news: Option<String>,
    /// Finished nodes shown last, and when.
    counted: usize,
    painted: u64,
}

const CARD: f32 = materialcraft_engine::NODE_CARD_SIDE;

/// Where the ports of a side lie along a card, in graph units.
fn port_y(i: usize, n: usize, h: f32) -> f32 {
    h * (i as f32 + 1.0) / (n as f32 + 1.0)
}

fn json_of(v: &Value, part: usize, x: f64) -> serde_json::Value {
    let mut all = parts(v);
    if let Some(p) = all.get_mut(part) {
        *p = x as f32;
    }
    let one = |x: f32| if whole(v) { json!(x.round() as i64) } else { json!(x) };
    if all.len() == 1 { one(all[0]) } else { all.into_iter().map(one).collect() }
}

impl MaterialCraft {
    fn material_name(i: usize, l: Lang) -> String {
        materials().get(i).map(|p| words::material(p, l.is_en())).unwrap_or_default()
    }

    /// Card of a node on the screen: its square and its height in graph units.
    fn card(&self, pos: [f32; 2], h: f32) -> Rect {
        let (x, y) = self.to_screen(pos[0], pos[1]);
        Rect::new(x, y, (CARD * self.zoom) as i32, (h * self.zoom) as i32)
    }

    fn to_screen(&self, x: f32, y: f32) -> (i32, i32) {
        let r = self.graph;
        (r.x + r.w / 2 + ((x - self.at.0) * self.zoom) as i32, r.y + r.h / 2 + ((y - self.at.1) * self.zoom) as i32)
    }

    fn to_graph(&self, x: i32, y: i32) -> (f32, f32) {
        let r = self.graph;
        (self.at.0 + (x - r.x - r.w / 2) as f32 / self.zoom, self.at.1 + (y - r.y - r.h / 2) as f32 / self.zoom)
    }

    /// Every node with its card and its input and output ports.
    pub(crate) fn cards(&self) -> Vec<(NodeId, Rect, Vec<(String, i32, i32)>, Vec<(String, i32, i32)>)> {
        let Ok(g) = self.studio.s.graph() else { return Vec::new() };
        g.nodes
            .iter()
            .map(|n| {
                let (ins, outs) = self.studio.ports(n);
                let h = materialcraft_engine::node_card_height(ins.len(), outs.len());
                let side = |ports: Vec<materialcraft_engine::eval::Port>, x: f32| {
                    let k = ports.len();
                    ports.into_iter().enumerate().map(|(i, p)| { let (sx, sy) = self.to_screen(n.pos[0] + x, n.pos[1] + port_y(i, k, h)); (p.id, sx, sy) }).collect()
                };
                (n.id, self.card(n.pos, h), side(ins, 0.0), side(outs, CARD))
            })
            .collect()
    }

    /// Bring the whole graph into its view.
    fn fit_graph(&mut self) {
        let Ok(g) = self.studio.s.graph() else { return };
        let (mut lo, mut hi) = ([f32::MAX; 2], [f32::MIN; 2]);
        for n in &g.nodes {
            for k in 0..2 {
                (lo[k], hi[k]) = (lo[k].min(n.pos[k]), hi[k].max(n.pos[k] + CARD + if k == 1 { 24.0 } else { 0.0 }));
            }
        }
        if g.nodes.is_empty() {
            (lo, hi) = ([-200.0; 2], [200.0; 2]);
        }
        self.at = ((lo[0] + hi[0]) / 2.0, (lo[1] + hi[1]) / 2.0);
        let (w, h) = (self.graph.w.max(60) as f32 - 36.0, self.graph.h.max(60) as f32 - 36.0);
        self.zoom = (w / (hi[0] - lo[0])).min(h / (hi[1] - lo[1])).clamp(0.05, 1.4);
        if self.zoom < 0.34 {
            // too big to read whole: start where most of its nodes are, outputs counting more
            self.zoom = 0.45;
            let (w, h) = (w / self.zoom / 2.0, h / self.zoom / 2.0);
            let mut best = 0;
            for c in &g.nodes {
                let (x, y) = (c.pos[0] - w + 2.0 * CARD, c.pos[1] + CARD / 2.0);
                let seen = |n: &&materialcraft_core::Node| (n.pos[0] + CARD / 2.0 - x).abs() < w - CARD / 2.0 && (n.pos[1] + CARD / 2.0 - y).abs() < h - CARD / 2.0;
                let score: usize = g.nodes.iter().filter(seen).map(|n| if n.def == "output" { 3 } else { 1 }).sum();
                if score > best {
                    (best, self.at) = (score, (x, y));
                }
            }
        }
    }

    fn moving(&mut self) {
        self.live = Some(bz_win::now_ms());
    }

    fn load(&mut self, what: &str, name: &str, l: Lang) -> String {
        let side = self.studio.side();
        match self.studio.load(what, name, side) {
            Ok(()) => {
                (self.fit, self.page, self.channel) = (true, 0, None);
                format!("{name}: {} node", self.studio.s.graph().map_or(0, |g| g.nodes.len()))
            }
            Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
        }
    }

    fn pick(&mut self, id: NodeId) {
        if self.studio.selected() != Some(id) {
            self.page = 0;
        }
        self.studio.s.selection = vec![id];
    }

    fn draw_model(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        self.model = r;
        // while something moves, a third of the pixels each way is enough
        let part = if self.live.is_some() { 3 } else { 1 };
        let (w, h) = ((r.w / part).max(8) as u32, (r.h / part).max(8) as u32);
        let draft = self.live.is_some();
        let (px, (w, h)) = self.studio.shot(w, h, draft);
        ui.image(r, w as usize, h as usize, px, r);
        let s = format!("{} · {}", ui.lang.t("MODEL 3D", "3D MODEL"), SHAPES.iter().find(|s| s.0 == self.studio.s.view3d.scene).map_or("", |s| ui.lang.t(s.1, s.2)));
        ui.text(1, &s, 9.0, r.x + 9, r.y + 7, r.w - 16, [205, 210, 218]);
        if let Some((n, _)) = self.studio.progress() {
            let all = self.studio.s.graph().map_or(1, |g| g.nodes.len()).max(1);
            ui.fb.fill_rect(r.x, r.y + r.h - 4, r.w, 4, ui.pal.border);
            ui.fb.fill_rect(r.x, r.y + r.h - 4, r.w * n.min(all) as i32 / all as i32, 4, ui.pal.accent);
        }
    }

    fn draw_map(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        ui.fb.fill_rect(r.x, r.y, r.w, r.h, ui.pal.desk);
        let side = (r.w.min(r.h) - 28).max(16);
        let at = Rect::new(r.x + (r.w - side) / 2, r.y + (r.h - side) / 2 + 6, side, side);
        let id = self.studio.selected();
        let (name, px) = match (self.channel, id) {
            (Some(c), _) => (words::channel(c, ui.lang.is_en()), self.studio.map(c).and_then(|m| materialcraft_engine::nodes::thumbnail::rgba8(m, [side as u32; 2], &|| false))),
            (None, Some(id)) => (self.studio.node(id).map(|n| self.studio.title(n)).unwrap_or_default(), self.studio.node_image(id, side as u32, side as u32)),
            _ => (ui.lang.t("Pilih sebuah node atau peta", "Pick a node or a map").into(), None),
        };
        if let Some(px) = px {
            ui.checker(at, r);
            ui.image(at, side as usize, side as usize, &px, r);
            ui.frame(at, ui.pal.border, r);
        }
        ui.text(1, &format!("2D · {name}"), 9.0, r.x + 9, r.y + 7, r.w - 16, ui.pal.muted);
    }

    fn draw_graph(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        self.graph = r;
        if self.fit {
            self.fit = false;
            self.fit_graph();
        }
        let pal = ui.pal;
        ui.fb.fill_rect(r.x, r.y, r.w, r.h, pal.desk);
        let step = (50.0 * self.zoom).max(12.0);
        let (ox, oy) = self.to_screen(0.0, 0.0);
        let mut y = r.y as f32 + (oy - r.y).rem_euclid(step as i32) as f32;
        while y < (r.y + r.h) as f32 {
            let mut x = r.x as f32 + (ox - r.x).rem_euclid(step as i32) as f32;
            while x < (r.x + r.w) as f32 {
                ui.fb.fill_rect(x as i32, y as i32, 1, 1, pal.border);
                x += step;
            }
            y += step;
        }
        let cards = self.cards();
        let find = |id: NodeId| cards.iter().find(|c| c.0 == id);
        let sel = self.studio.selected();
        let wire = |ui: &mut Ui<'_, Act>, a: (i32, i32), b: (i32, i32), col: [u8; 3], w: f64| {
            let (ax, ay, bx, by) = (a.0 as f64, a.1 as f64, b.0 as f64, b.1 as f64);
            let k = ((bx - ax).abs() * 0.5).clamp(12.0, 90.0);
            let pts: Vec<_> = (0..=14)
                .map(|i| {
                    let t = i as f64 / 14.0;
                    let (u, uu, tt) = (1.0 - t, (1.0 - t) * (1.0 - t), t * t);
                    (uu * u * ax + 3.0 * uu * t * (ax + k) + 3.0 * u * tt * (bx - k) + tt * t * bx, uu * u * ay + 3.0 * uu * t * ay + 3.0 * u * tt * by + tt * t * by)
                })
                .collect();
            ui.polyline(&pts, w, col, r);
        };
        if let Ok(g) = self.studio.s.graph() {
            for c in &g.connections {
                let (Some(a), Some(b)) = (find(c.from), find(c.to)) else { continue };
                let a = a.3.iter().find(|p| p.0 == c.from_port).or(a.3.first());
                let b = b.2.iter().find(|p| p.0 == c.to_port);
                if let (Some(a), Some(b)) = (a, b) {
                    let hot = sel == Some(c.from) || sel == Some(c.to);
                    wire(ui, (a.1, a.2), (b.1, b.2), if hot { pal.accent } else { pal.muted }, if hot { 2.2 } else { 1.4 });
                }
            }
        }
        if let Some(Grab::Wire { from, port, at }) = &self.grab
            && let Some(p) = find(*from).and_then(|c| c.3.iter().find(|p| p.0 == *port))
        {
            wire(ui, (p.1, p.2), *at, pal.accent2, 2.4);
        }
        let bad = self.studio.failures();
        for (id, c, ins, outs) in &cards {
            if c.x > r.x + r.w || c.y > r.y + r.h || c.x + c.w < r.x || c.y + c.h + 20 < r.y {
                continue;
            }
            let (on, off) = (sel == Some(*id), self.studio.node(*id).is_some_and(|n| n.disabled));
            let edge = if on { pal.accent } else if bad.iter().any(|b| b.0 == *id) { [230, 70, 70] } else { pal.border };
            let clip = |a: Rect| {
                let (x0, y0) = (a.x.max(r.x), a.y.max(r.y));
                Rect::new(x0, y0, (a.x + a.w).min(r.x + r.w) - x0, (a.y + a.h).min(r.y + r.h) - y0)
            };
            let e = if on { 2 } else { 1 };
            let (o, i) = (clip(Rect::new(c.x - e, c.y - e, c.w + 2 * e, c.h + 2 * e)), clip(*c));
            ui.fb.fill_rect(o.x, o.y, o.w, o.h, edge);
            ui.fb.fill_rect(i.x, i.y, i.w, i.h, pal.card);
            let s = c.w.min(c.h);
            let pic = Rect::new(c.x + (c.w - s) / 2, c.y + (c.h - s) / 2, s, s);
            if let Some(px) = self.studio.thumb(*id) {
                ui.image(pic, THUMB as usize, THUMB as usize, px, i);
            }
            if off {
                ui.line((c.x as f64, c.y as f64), ((c.x + c.w) as f64, (c.y + c.h) as f64), 2.0, [230, 70, 70], i);
            }
            let rad = (self.zoom * 5.0).clamp(2.5, 6.0) as f64;
            for p in ins {
                ui.dot(p.1 as f64, p.2 as f64, rad, pal.accent2, r);
            }
            for p in outs {
                ui.dot(p.1 as f64, p.2 as f64, rad, pal.accent, r);
            }
            if self.zoom > 0.42
                && let Some(n) = self.studio.node(*id)
            {
                let (name, y) = (self.studio.title(n), c.y + c.h + 3);
                if y > r.y && y + 12 < r.y + r.h && c.x >= r.x {
                    ui.text(0, &name, 8.5, c.x, y, (c.w + 6).min(r.x + r.w - c.x), if on { pal.accent } else { pal.muted });
                }
            }
        }
        let n = cards.len();
        ui.text(1, &format!("{} · {n} NODE{}", ui.lang.t("GRAF", "GRAPH"), if ui.lang.is_en() { "S" } else { "" }), 9.0, r.x + 9, r.y + 7, r.w - 16, pal.muted);
    }

    fn control(&self, p: &mut Panel<'_, '_, Act>, c: &Control) {
        let label = words::control(&c.label, p.ui.lang.is_en());
        match &c.value {
            Value::Bool(on) => p.chips(&[(label, *on, Cmd::App(Act::Set(c.id.clone(), json!(!on))))]),
            v @ (Value::Enum(_) | Value::Int(_)) if !c.options.is_empty() => {
                let now = match v {
                    Value::Enum(i) => *i as i32,
                    Value::Int(i) => *i,
                    _ => 0,
                };
                let stored = |i: usize| c.stored.get(i).copied().unwrap_or(i as i32);
                let i = (0..c.options.len()).find(|i| stored(*i) == now).unwrap_or(0);
                let next = stored((i + 1) % c.options.len());
                p.chips(&[(format!("{label}: {}  >", c.options.get(i).map_or("?", |s| s.as_str())), false, Cmd::App(Act::Set(c.id.clone(), json!(next))))]);
            }
            v => {
                let (now, plain) = (parts(v), parts(&c.default));
                let names: &[&str] = if matches!(v, Value::Color(_)) { &["R", "G", "B", "A"] } else { &["X", "Y", "Z", "W"] };
                let k = if c.angle { 360.0 } else { 1.0 };
                for (i, x) in now.iter().enumerate() {
                    if matches!(v, Value::Color(_)) && i == 3 {
                        break;
                    }
                    let id = format!("node:{}:{i}", c.id);
                    let name = if now.len() > 1 { format!("{label} {}", names[i.min(3)]) } else { label.clone() };
                    let digits = if whole(v) || c.angle { 0 } else { 2 };
                    p.slider(Slider { id: &id, label: &name, value: *x as f64 * k, range: (c.min as f64 * k, c.max as f64 * k), default: plain.get(i).copied().unwrap_or(0.0) as f64 * k, digits });
                }
            }
        }
    }

    fn node_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some(n) = self.studio.selected().and_then(|id| self.studio.node(id)).cloned() else {
            p.card(&[
                l.t("Belum ada node terpilih", "No node selected").into(),
                l.t("Klik kartu di graf.", "Click a card in the graph.").into(),
                l.t("Seret dari titik kanan ke", "Drag from a dot on the right").into(),
                l.t("titik kiri untuk menyambung.", "to one on the left to wire.").into(),
            ]);
            return;
        };
        let ms = self.studio.s.cooked.nodes.get(&n.id).map_or(0.0, |r| r.ms);
        let mut head = vec![self.studio.title(&n), format!("{} · {ms:.0} ms", if n.def == "graph_instance" { l.t("dari pustaka", "from the library") } else { &n.def })];
        if let Some((_, e)) = self.studio.failures().into_iter().find(|f| f.0 == n.id) {
            head.push(e);
        }
        p.card(&head);
        p.chips(&[
            (l.t("Lewati", "Bypass").into(), n.disabled, Cmd::App(Act::Mute)),
            (l.t("Gandakan", "Duplicate").into(), false, Cmd::App(Act::Duplicate)),
            (l.t("Hapus", "Delete").into(), false, Cmd::App(Act::Delete)),
        ]);
        let controls = self.studio.controls(&n);
        // rows that one page holds
        let height = |c: &Control| if matches!(c.value, Value::Bool(_)) || !c.options.is_empty() { 29.0 } else { 27.0 * parts(&c.value).len().min(if matches!(c.value, Value::Color(_)) { 3 } else { 4 }) as f32 };
        let room = p.left() - p.ui.px(34.0);
        let (mut pages, mut used) = (vec![Vec::new()], 0);
        for c in &controls {
            let h = p.ui.px(height(c));
            if used + h > room && used > 0 {
                pages.push(Vec::new());
                used = 0;
            }
            used += h;
            if let Some(last) = pages.last_mut() {
                last.push(c);
            }
        }
        self.pages = pages.len();
        self.page = self.page.min(pages.len() - 1);
        if pages.len() > 1 {
            p.chips(&[("<".into(), false, Cmd::App(Act::Page(-1))), (format!("{} / {}", self.page + 1, pages.len()), true, Cmd::App(Act::Page(1))), (">".into(), false, Cmd::App(Act::Page(1)))]);
        }
        if controls.is_empty() {
            p.card(&[l.t("Node ini tanpa setelan", "This node has no settings").into()]);
        }
        for c in &pages[self.page] {
            self.control(p, c);
        }
    }

    fn library_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let mut names: Vec<String> = Vec::new();
        for e in self.studio.library() {
            if !names.contains(&e.category) {
                names.push(e.category.clone());
            }
        }
        if names.is_empty() {
            return;
        }
        self.category = self.category.min(names.len() - 1);
        let name = names[self.category].clone();
        let (top, sub) = name.split_once('/').unwrap_or((&name, ""));
        let top = if l.is_en() { top } else { words::CATEGORIES.iter().find(|c| c.0 == top).map_or(top, |c| c.1) };
        p.title(&format!("{top} {}", if sub.is_empty() { String::new() } else { format!("› {sub}") }).to_uppercase());
        let n = names.len();
        p.chips(&[
            ("<<".into(), false, Cmd::App(Act::Category((self.category + n - 1) % n))),
            (format!("{} / {n}", self.category + 1), false, Cmd::App(Act::Category((self.category + 1) % n))),
            (">>".into(), false, Cmd::App(Act::Category((self.category + 1) % n))),
        ]);
        let all: Vec<_> = self.studio.library().iter().filter(|e| e.category == name).cloned().collect();
        let fit = ((p.left() - p.ui.px(34.0)) / p.ui.px(20.0)).max(1) as usize;
        self.pages = all.len().div_ceil(fit).max(1);
        self.page = self.page.min(self.pages - 1);
        if self.pages > 1 {
            p.chips(&[("<".into(), false, Cmd::App(Act::Page(-1))), (format!("{} / {}", self.page + 1, self.pages), true, Cmd::App(Act::Page(1))), (">".into(), false, Cmd::App(Act::Page(1)))]);
        }
        let rows = all.into_iter().skip(self.page * fit).take(fit).map(|e| Row { note: "+".into(), action: Some(Cmd::App(Act::Add(e.id))), ..Row::new(e.label) }).collect();
        p.list(rows);
    }
}

impl Craft for MaterialCraft {
    type Act = Act;
    const NAME: &'static str = "MaterialCraft";
    const VERSION: &'static str = "0.5.1";
    const BADGE: &'static str = "Mt";
    const OPENS: &'static [&'static str] = &["mcraft", "sbs", "mcmat", "png", "jpg", "jpeg"];

    fn new(l: Lang) -> Self {
        let mut app = Self {
            studio: Studio::new(),
            show: Show::Split,
            section: Section::Gallery,
            at: (0.0, 0.0),
            zoom: 1.0,
            fit: true,
            graph: Rect::new(0, 0, 400, 300),
            model: Rect::new(0, 0, 0, 0),
            page: 0,
            pages: 1,
            category: 0,
            material: Some(0),
            channel: None,
            grab: None,
            last: (0, 0),
            live: None,
            news: None,
            counted: 0,
            painted: 0,
        };
        app.studio.view().distance = 3.7;
        let name = Self::material_name(0, l);
        app.load(materials()[0], &name, l);
        app
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [34, 197, 194], [250, 176, 70]) } else { CraftPalette::new(false, [13, 134, 140], [217, 119, 6]) }
    }

    fn subtitle(&self, _l: Lang) -> String {
        self.studio.name.clone()
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::Spark, Act::Seed)
    }

    fn set_lang(&mut self, l: Lang) {
        if let Some(i) = self.material {
            self.studio.name = Self::material_name(i, l);
        }
    }

    fn tabs(&self, l: Lang, _device: DeviceClass) -> Vec<Tab<Act>> {
        let b = big::<Act>;
        let large = |x: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(x);
        let tab = |title: &str, is_file: bool, groups| Tab { title: title.into(), is_file, groups };
        let view = &self.studio.s.view3d;
        let sec = |s: Section, w: i32| {
            let (_, id, en) = SECTIONS.iter().find(|x| x.0 == s).copied().unwrap_or(SECTIONS[0]);
            b(l.t(id, en), Icon::None, w, Act::Section(s)).active(self.section == s)
        };
        let show = |s: Show, id: &'static str, en: &'static str, w: i32| b(l.t(id, en), Icon::None, w, Act::Show(s)).active(self.show == s);
        let shape = |i: usize| b(l.t(SHAPES[i].1, SHAPES[i].2), Icon::None, 62, Act::Shape(SHAPES[i].0)).active(view.scene == SHAPES[i].0);
        let light = |i: usize| b(l.t(LIGHTS[i].1, LIGHTS[i].2), Icon::None, 66, Act::Light(LIGHTS[i].0)).active(view.environment == LIGHTS[i].0);
        let ready = |i: usize| b(&Self::material_name(i, l), Icon::None, 92, Act::Material(i)).active(self.material == Some(i));
        let size = |s: u32| b(&s.to_string(), Icon::None, 46, Act::Size(s)).active(self.studio.side() == s);
        let node = |id: &str, name: &str| b(name, Icon::None, 74, Act::Add(id.into()));
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(
                        l.t("Baru", "New"),
                        vec![stack(b(l.t("Kosong", "Empty"), Icon::Paper, 70, Act::Starter(0)), b(l.t("Dasar", "Base"), Icon::Paper, 70, Act::Starter(1)))],
                    ),
                    group(
                        l.t("Simpan & ekspor", "Save & export"),
                        vec![
                            large(b(".mcraft", Icon::Save, 60, Act::Export("mcraft"))),
                            large(b(l.t("Semua peta", "All maps"), Icon::Export, 74, Act::ExportMaps)),
                            large(b(l.t("Gambar 3D", "3D picture"), Icon::Export, 72, Act::Export("png"))),
                        ],
                    ),
                    group(l.t("Ukuran peta", "Map size"), vec![RibbonColumn::Cluster2 { top: vec![size(128), size(256)], bottom: vec![size(512), size(1024)] }]),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(l.t("Cepat", "Quick"), vec![large(b(l.t("Acak ulang", "Reshuffle"), Icon::Spark, 72, Act::Seed).accent(true))]),
                    group(
                        l.t("Material siap pakai", "Ready materials"),
                        vec![RibbonColumn::Cluster2 { top: [0, 24, 29].map(ready).to_vec(), bottom: [17, 20, 14].map(ready).to_vec() }],
                    ),
                    group(l.t("Panel", "Panel"), vec![RibbonColumn::Cluster2 { top: vec![sec(Section::Gallery, 66), sec(Section::Node, 52)], bottom: vec![sec(Section::Library, 66), sec(Section::Maps, 52)] }]),
                ],
            ),
            tab(
                "Node",
                false,
                vec![
                    group(
                        l.t("Tambah", "Add"),
                        vec![RibbonColumn::Cluster2 {
                            top: vec![node("node:uniform", l.t("Warna", "Color")), node("node:blend", l.t("Campur", "Blend")), node("node:levels", "Levels")],
                            bottom: vec![node("node:gradient_map", l.t("Peta gradien", "Gradient map")), node("node:normal", "Normal"), node("node:output", l.t("Keluaran", "Output"))],
                        }],
                    ),
                    group(
                        l.t("Terpilih", "Selected"),
                        vec![
                            stack(b(l.t("Gandakan", "Duplicate"), Icon::Doc, 84, Act::Duplicate), b(l.t("Hapus", "Delete"), Icon::Reset, 84, Act::Delete)),
                            stack(b(l.t("Lewati", "Bypass"), Icon::None, 70, Act::Mute), b(l.t("Bawaan", "Defaults"), Icon::None, 70, Act::Default)),
                        ],
                    ),
                    group(l.t("Lainnya", "More"), vec![large(sec(Section::Library, 62))]),
                ],
            ),
            tab(
                "Model",
                false,
                vec![
                    group(l.t("Bentuk", "Shape"), vec![RibbonColumn::Cluster2 { top: (0..4).map(shape).collect(), bottom: (4..8).map(shape).collect() }]),
                    group(l.t("Cahaya", "Light"), vec![RibbonColumn::Cluster2 { top: (0..3).map(light).collect(), bottom: (3..6).map(light).collect() }]),
                    group("Relief", vec![stack(b("Relief", Icon::None, 62, Act::Relief).active(view.displacement), b(l.t("Lantai", "Floor"), Icon::None, 62, Act::Ground).active(view.ground_plane))]),
                ],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(b(l.t("Pas", "Fit"), Icon::PagePortrait, 44, Act::Fit)), stack(b("+", Icon::ZoomIn, 48, Act::Zoom(1.3)), b("-", Icon::ZoomOut, 48, Act::Zoom(1.0 / 1.3)))]),
                    group(
                        l.t("Bidang kerja", "Work area"),
                        vec![RibbonColumn::Cluster2 {
                            top: vec![show(Show::Split, "Belah", "Split", 56), show(Show::Model, "Model 3D", "3D model", 68)],
                            bottom: vec![show(Show::Graph, "Graf", "Graph", 56), show(Show::Map, "Peta 2D", "2D map", 68)],
                        }],
                    ),
                ],
            ),
        ]
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        let en = l.is_en();
        let ids: Vec<u64> = self.studio.s.selection.iter().map(|i| i.0).collect();
        let need = l.t("Pilih sebuah node dulu", "Select a node first").to_string();
        let fail = |e: String| format!("{}: {e}", l.t("Gagal", "Failed"));
        match a {
            Act::Material(i) => {
                let Some(path) = materials().get(i).copied() else { return String::new() };
                self.material = Some(i);
                return self.load(path, &Self::material_name(i, l), l);
            }
            Act::Starter(i) => {
                let (id, a, b) = words::STARTERS[i.min(words::STARTERS.len() - 1)];
                self.material = None;
                return self.load(id, l.t(a, b), l);
            }
            Act::Show(s) => self.show = s,
            Act::Section(s) => (self.section, self.page) = (s, 0),
            Act::Page(d) => self.page = (self.page as i32 + d).rem_euclid(self.pages.max(1) as i32) as usize,
            Act::Category(i) => (self.category, self.page) = (i, 0),
            Act::Add(id) => {
                let (x, y) = self.to_graph(self.graph.x + self.graph.w / 2, self.graph.y + self.graph.h / 2);
                let before: Vec<NodeId> = self.studio.s.graph().map(|g| g.nodes.iter().map(|n| n.id).collect()).unwrap_or_default();
                if let Err(e) = self.studio.run("library.add", json!({"entry": id, "at": [x - CARD / 2.0, y - CARD / 2.0]})) {
                    return fail(e);
                }
                let new = self.studio.s.graph().ok().and_then(|g| g.nodes.iter().map(|n| n.id).find(|i| !before.contains(i)));
                if let Some(id) = new {
                    self.pick(id);
                    self.section = Section::Node;
                    return format!("+ {}", self.studio.node(id).map(|n| self.studio.title(n)).unwrap_or_default());
                }
            }
            Act::Delete | Act::Duplicate | Act::Mute if ids.is_empty() => return need,
            Act::Delete => {
                return match self.studio.run("edit.delete", json!({"ids": ids})) {
                    Ok(_) => l.t("Node dihapus", "Node deleted").into(),
                    Err(e) => fail(e),
                };
            }
            Act::Duplicate => {
                if let Err(e) = self.studio.run("edit.duplicate", json!({"ids": ids})) {
                    return fail(e);
                }
                return l.t("Node digandakan", "Node duplicated").into();
            }
            Act::Mute => {
                if let Err(e) = self.studio.run("graph.node.disable", json!({"ids": ids})) {
                    return fail(e);
                }
            }
            Act::Set(id, v) => {
                let Some(n) = self.studio.selected() else { return need };
                if let Err(e) = self.studio.set(n, &id, v, true) {
                    return fail(e);
                }
                self.studio.s.finish_edit();
            }
            Act::Default => {
                let Some(id) = self.studio.selected() else { return need };
                return match self.studio.run("graph.node.reset", json!({"id": id.0})) {
                    Ok(_) => l.t("Setelan node kembali ke bawaan", "The node is back to its defaults").into(),
                    Err(e) => fail(e),
                };
            }
            Act::Shape(s) => {
                self.studio.view().scene = s.into();
                return SHAPES.iter().find(|x| x.0 == s).map_or(String::new(), |x| l.t(x.1, x.2).into());
            }
            Act::Light(s) => {
                self.studio.view().environment = s.into();
                return LIGHTS.iter().find(|x| x.0 == s).map_or(String::new(), |x| l.t(x.1, x.2).into());
            }
            Act::Relief => {
                let v = self.studio.view();
                v.displacement = !v.displacement;
            }
            Act::Ground => {
                let v = self.studio.view();
                v.ground_plane = !v.ground_plane;
            }
            Act::Wires => {
                let v = self.studio.view();
                v.wireframe = !v.wireframe;
            }
            Act::Channel(c) => {
                (self.channel, self.show) = (Some(c), Show::Map);
                return words::channel(c, en);
            }
            Act::Size(s) => {
                if let Err(e) = self.studio.resize(s) {
                    return fail(e);
                }
                return format!("{} {s} px", l.t("Peta", "Maps"));
            }
            Act::Seed => {
                let now = self.studio.s.graph().ok().and_then(|g| g.nodes.first().map(|_| self.studio.epoch)).unwrap_or(0);
                let seed = (now.wrapping_mul(7919) + 104_729) % 99_991;
                return match self.studio.run("graph.seed", json!({"seed": seed, "inheritance": "absolute"})) {
                    Ok(_) => format!("{} {seed}", l.t("Benih acak", "Random seed")),
                    Err(e) => fail(e),
                };
            }
            Act::Fit => {
                self.fit = true;
                let v = self.studio.view();
                (v.yaw, v.pitch, v.distance) = (35.0, 25.0, 3.7);
            }
            Act::Zoom(k) => {
                if self.show == Show::Model {
                    let v = self.studio.view();
                    v.distance = (v.distance / k as f32).clamp(1.2, 9.0);
                } else {
                    self.zoom = (self.zoom * k as f32).clamp(0.08, 3.0);
                }
            }
            Act::Export(ext) => {
                return match self.export(ext).and_then(|b| save_document("MATERIAL", ext, &b).map(|p| (p, b.len()))) {
                    Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Disimpan", "Saved"), n / 1024),
                    Err(e) => fail(e),
                };
            }
            Act::ExportMaps => {
                let files = match self.studio.export_maps(self.studio.side()) {
                    Ok(f) => f,
                    Err(e) => return fail(e),
                };
                for f in &files {
                    if let Err(e) = save_document(f.file.rsplit_once('.').map_or(&f.file, |x| x.0), "png", &f.bytes) {
                        return fail(e);
                    }
                }
                return format!("{} PNG {} /disk/DOCS", files.len(), l.t("disimpan di", "saved in"));
            }
        }
        String::new()
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        self.studio.follow();
        match self.show {
            Show::Model => self.draw_model(ui, area),
            Show::Graph => self.draw_graph(ui, area),
            Show::Map => self.draw_map(ui, area),
            Show::Split if area.w > area.h => {
                let w = (area.w * 42 / 100).min(area.h * 5 / 4);
                self.draw_graph(ui, Rect::new(area.x + w + 1, area.y, area.w - w - 1, area.h));
                self.draw_model(ui, Rect::new(area.x, area.y, w, area.h));
                ui.fb.fill_rect(area.x + w, area.y, 1, area.h, ui.pal.border);
            }
            Show::Split => {
                let h = area.h / 2;
                self.draw_graph(ui, Rect::new(area.x, area.y + h + 1, area.w, area.h - h - 1));
                self.draw_model(ui, Rect::new(area.x, area.y, area.w, h));
                ui.fb.fill_rect(area.x, area.y + h, area.w, 1, ui.pal.border);
            }
        }
        if self.show != Show::Split && self.show != Show::Graph {
            self.graph = Rect::new(0, 0, 0, 0);
        }
        if self.show != Show::Split && self.show != Show::Model {
            self.model = Rect::new(0, 0, 0, 0);
        }
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let chips: Vec<_> = SECTIONS.iter().map(|(s, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect();
        p.chips(&chips);
        match self.section {
            Section::Gallery => {
                p.title(l.t("MULAI DARI AWAL", "START FROM SCRATCH"));
                let chips: Vec<_> = words::STARTERS.iter().enumerate().map(|(i, s)| (l.t(s.1, s.2).to_string(), false, Cmd::App(Act::Starter(i)))).collect();
                p.chips(&chips);
                let all = materials();
                p.title(&format!("{} ({})", l.t("MATERIAL SIAP PAKAI", "READY MATERIALS"), all.len()));
                let fit = ((p.left() - p.ui.px(34.0)) / p.ui.px(20.0)).max(1) as usize;
                self.pages = all.len().div_ceil(fit).max(1);
                self.page = self.page.min(self.pages - 1);
                p.chips(&[("<".into(), false, Cmd::App(Act::Page(-1))), (format!("{} / {}", self.page + 1, self.pages), true, Cmd::App(Act::Page(1))), (">".into(), false, Cmd::App(Act::Page(1)))]);
                let rows = (0..all.len())
                    .skip(self.page * fit)
                    .take(fit)
                    .map(|i| Row { selected: self.material == Some(i), action: Some(Cmd::App(Act::Material(i))), ..Row::new(Self::material_name(i, l)) })
                    .collect();
                p.list(rows);
            }
            Section::Node => self.node_panel(p),
            Section::Library => self.library_panel(p),
            Section::Model => {
                let v = self.studio.s.view3d.clone();
                let row = |all: &[(&'static str, &'static str, &'static str)], now: &str, act: fn(&'static str) -> Act| -> Vec<_> { all.iter().map(|s| (l.t(s.1, s.2).to_string(), s.0 == now, Cmd::App(act(s.0)))).collect() };
                p.title(l.t("BENTUK", "SHAPE"));
                p.chips(&row(&SHAPES, &v.scene, Act::Shape));
                p.title(l.t("CAHAYA", "LIGHT"));
                p.chips(&row(&LIGHTS, &v.environment, Act::Light));
                p.slider(Slider { id: "view.rotation", label: l.t("Putar cahaya", "Turn the light"), value: v.env_rotation as f64, range: (0.0, 360.0), default: 0.0, digits: 0 });
                p.slider(Slider { id: "view.exposure", label: l.t("Pajanan", "Exposure"), value: v.exposure as f64, range: (-3.0, 3.0), default: 0.0, digits: 1 });
                p.slider(Slider { id: "view.tiling", label: l.t("Ulangan", "Repeats"), value: v.tiling as f64, range: (0.5, 6.0), default: 1.0, digits: 1 });
                p.slider(Slider { id: "view.relief", label: l.t("Tinggi relief", "Relief height"), value: v.height_scale as f64, range: (0.0, 0.3), default: materialcraft_engine::View3d::BASE_HEIGHT_SCALE as f64, digits: 3 });
                p.chips(&[
                    ("Relief".into(), v.displacement, Cmd::App(Act::Relief)),
                    (l.t("Lantai", "Floor").into(), v.ground_plane, Cmd::App(Act::Ground)),
                    (l.t("Jaring", "Wireframe").into(), v.wireframe, Cmd::App(Act::Wires)),
                ]);
            }
            Section::Maps => {
                p.title(&format!("{} · {} px", l.t("PETA KELUARAN", "OUTPUT MAPS"), self.studio.side()));
                for c in self.studio.channels() {
                    let Some(r) = p.room(58.0) else { break };
                    let side = r.h - 10;
                    if let Some(px) = self.studio.map(c).and_then(|m| materialcraft_engine::nodes::thumbnail::rgba8(m, [side as u32; 2], &|| false)) {
                        p.ui.image(Rect::new(r.x + 5, r.y + 5, side, side), side as usize, side as usize, &px, r);
                    }
                    let (x, w) = (r.x + side + 14, r.w - side - 18);
                    let col = if self.channel == Some(c) { p.ui.pal.accent } else { p.ui.pal.ink };
                    p.ui.text(1, &words::channel(c, l.is_en()), 11.0, x, r.y + p.ui.px(13.0), w, col);
                    if let Some(m) = self.studio.map(c) {
                        let s = format!("{}x{} {}", m.width(), m.height(), if m.is_gray() { l.t("abu-abu", "gray") } else { l.t("warna", "color") });
                        p.ui.text(2, &s, 9.5, x, r.y + p.ui.px(30.0), w, p.ui.pal.muted);
                    }
                    p.ui.hit(r, Act::Channel(c));
                }
                let chips: Vec<_> = SIZES.iter().map(|s| (s.to_string(), self.studio.side() == *s, Cmd::App(Act::Size(*s)))).collect();
                p.chips(&chips);
            }
        }
    }

    fn status(&self, l: Lang) -> String {
        if let Some((n, ms)) = self.studio.progress() {
            return format!("{} {n}/{} · {:.0} s", l.t("mengolah node", "cooking node"), self.studio.s.graph().map_or(0, |g| g.nodes.len()), ms as f64 / 1000.0);
        }
        format!("{} px · {} {} ms · 3D {} ms", self.studio.side(), l.t("olah", "cook"), self.studio.cook_ms, self.studio.render_ms)
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        self.studio.s.finish_edit();
        let done = if back { self.studio.s.undo() } else { self.studio.s.redo() };
        done?;
        let g = &self.studio.s;
        Some((g.history().len(), g.can_redo() as usize))
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        self.moving();
        if let Some((param, part)) = id.strip_prefix("node:").and_then(|r| r.rsplit_once(':')) {
            let Some(n) = self.studio.selected() else { return String::new() };
            let Some(c) = self.studio.node(n).map(|n| self.studio.controls(n)).and_then(|all| all.into_iter().find(|c| c.id == param)) else { return String::new() };
            let value = json_of(&c.value, part.parse().unwrap_or(0), if c.angle { v / 360.0 } else { v });
            if let Err(e) = self.studio.set(n, param, value, first) {
                return e;
            }
            return String::new();
        }
        let view = self.studio.view();
        match id {
            "view.rotation" => view.env_rotation = v as f32,
            "view.exposure" => view.exposure = v as f32,
            "view.tiling" => view.tiling = v as f32,
            "view.relief" => view.height_scale = v as f32,
            _ => {}
        }
        String::new()
    }

    fn settled(&mut self) {
        self.studio.s.finish_edit();
        self.live = None;
    }

    fn down(&mut self, x: i32, y: i32, _mods: u8, l: Lang) -> Option<String> {
        self.last = (x, y);
        if self.model.contains(x, y) {
            self.grab = Some(Grab::Orbit(x, y));
            return None;
        }
        if !self.graph.contains(x, y) {
            return None;
        }
        let cards = self.cards();
        let near = |p: &(String, i32, i32)| (p.1 - x).pow(2) + (p.2 - y).pow(2) <= 81;
        if let Some((id, p)) = cards.iter().find_map(|c| c.3.iter().find(|p| near(p)).map(|p| (c.0, p.0.clone()))) {
            self.grab = Some(Grab::Wire { from: id, port: p, at: (x, y) });
            return Some(l.t("Seret ke titik masukan sebuah node", "Drag to an input of a node").into());
        }
        // a wire is taken off at its end
        if let Some((id, p)) = cards.iter().find_map(|c| c.2.iter().find(|p| near(p)).map(|p| (c.0, p.0.clone()))) {
            let wire = self.studio.s.graph().ok()?.connections.iter().find(|c| c.to == id && c.to_port == p).cloned()?;
            if let Err(e) = self.studio.run("graph.disconnect", json!({"to": id.0, "toPort": p})) {
                return Some(e);
            }
            self.grab = Some(Grab::Wire { from: wire.from, port: wire.from_port, at: (x, y) });
            return Some(l.t("Sambungan dilepas", "Wire taken off").into());
        }
        if let Some(c) = cards.iter().rev().find(|c| c.1.contains(x, y)) {
            let (gx, gy) = self.to_graph(x, y);
            let n = self.studio.node(c.0)?;
            let (off, name) = ((gx - n.pos[0], gy - n.pos[1]), self.studio.title(n));
            self.pick(c.0);
            (self.channel, self.section) = (None, Section::Node);
            self.grab = Some(Grab::Node { id: c.0, off, first: true });
            return Some(name);
        }
        self.studio.s.selection.clear();
        self.grab = Some(Grab::Pan(x, y));
        None
    }

    fn drag(&mut self, x: i32, y: i32, _mods: u8) -> bool {
        if (x, y) == self.last {
            return false;
        }
        self.last = (x, y);
        match self.grab.take() {
            Some(Grab::Orbit(x0, y0)) => {
                let v = self.studio.view();
                v.yaw = (v.yaw - (x - x0) as f32 * 0.6).rem_euclid(360.0);
                v.pitch = (v.pitch + (y - y0) as f32 * 0.5).clamp(-85.0, 85.0);
                self.grab = Some(Grab::Orbit(x, y));
                self.moving();
            }
            Some(Grab::Pan(x0, y0)) => {
                self.at.0 -= (x - x0) as f32 / self.zoom;
                self.at.1 -= (y - y0) as f32 / self.zoom;
                self.grab = Some(Grab::Pan(x, y));
            }
            Some(Grab::Node { id, off, first }) => {
                let (gx, gy) = self.to_graph(x, y);
                if first {
                    self.studio.s.begin_group("Move node");
                }
                let _ = self.studio.run("graph.node.move", json!({"ids": [id.0], "to": [gx - off.0, gy - off.1]}));
                self.grab = Some(Grab::Node { id, off, first: false });
            }
            Some(Grab::Wire { from, port, .. }) => self.grab = Some(Grab::Wire { from, port, at: (x, y) }),
            None => return false,
        }
        true
    }

    fn up(&mut self) {
        // one drag is one undo step
        self.studio.s.end_group();
        if let Some(Grab::Wire { from, port, at: (x, y) }) = self.grab.take() {
            let to = self.cards().into_iter().find_map(|c| {
                let near = c.2.iter().min_by_key(|p| (p.1 - x).pow(2) + (p.2 - y).pow(2))?;
                let close = (near.1 - x).pow(2) + (near.2 - y).pow(2) <= 196;
                (c.0 != from && (close || c.1.contains(x, y))).then(|| (c.0, near.0.clone()))
            });
            if let Some((to, to_port)) = to
                && let Err(e) = self.studio.run("graph.connect", json!({"from": from.0, "fromPort": port, "to": to.0, "toPort": to_port}))
            {
                self.news = Some(format!("WIRE {e}"));
            }
        }
        self.studio.s.finish_edit();
        self.live = None;
    }

    fn wheel(&mut self, dy: i32) {
        let k = if dy > 0 { 1.15 } else { 1.0 / 1.15 };
        if self.model.contains(self.last.0, self.last.1) || self.show == Show::Model {
            let v = self.studio.view();
            v.distance = (v.distance / k).clamp(1.2, 9.0);
        } else {
            self.zoom = (self.zoom * k).clamp(0.08, 3.0);
        }
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        let a = match char::from_u32(key)? {
            '1' => Act::Show(Show::Split),
            '2' => Act::Show(Show::Model),
            '3' => Act::Show(Show::Graph),
            '4' => Act::Show(Show::Map),
            'r' => Act::Seed,
            'f' => Act::Fit,
            'd' => Act::Duplicate,
            'x' | '\u{7f}' | '\u{8}' => Act::Delete,
            '+' | '=' => Act::Zoom(1.3),
            '-' => Act::Zoom(1.0 / 1.3),
            _ => return None,
        };
        Some(self.act(a, l))
    }

    /// The full picture follows when nothing moved for a moment.
    fn tick(&mut self) -> bool {
        if self.studio.follow() {
            self.news = Some(format!("COOKED {}: {} nodes in {} ms", self.studio.name, self.studio.s.cooked.nodes.len(), self.studio.cook_ms));
            return true;
        }
        let now = bz_win::now_ms();
        if self.live.is_some_and(|t| now > t + 500) {
            self.live = None;
            return true;
        }
        // show the nodes that a long cook has finished
        if let Some((n, _)) = self.studio.progress()
            && n != self.counted
            && now > self.painted + 250
        {
            (self.counted, self.painted) = (n, now);
            return true;
        }
        false
    }

    fn busy(&self) -> bool {
        self.live.is_some()
    }

    fn news(&mut self) -> Option<String> {
        self.news.take()
    }

    fn option(&mut self, name: &str, value: &str, l: Lang) {
        match name {
            "material" => {
                if let Some(i) = materials().iter().position(|p| p.contains(value)) {
                    self.act(Act::Material(i), l);
                }
            }
            "show" => self.show = match value { "model" => Show::Model, "graph" => Show::Graph, "map" => Show::Map, _ => Show::Split },
            "section" => self.section = match value { "node" => Section::Node, "library" => Section::Library, "model" => Section::Model, "maps" => Section::Maps, _ => Section::Gallery },
            "shape" => drop(SHAPES.iter().find(|s| s.0 == value).map(|s| self.act(Act::Shape(s.0), l))),
            "light" => drop(LIGHTS.iter().find(|s| s.0 == value).map(|s| self.act(Act::Light(s.0), l))),
            "category" => self.category = value.parse().unwrap_or(0),
            "pick" => {
                let id = self.studio.s.graph().ok().and_then(|g| g.nodes.iter().find(|n| self.studio.title(n).to_lowercase().contains(&value.to_lowercase())).map(|n| n.id));
                if let Some(id) = id {
                    self.pick(id);
                    self.section = Section::Node;
                }
            }
            // for tests and pictures: go on when the material is ready
            "wait" => drop(self.studio.cook()),
            "map-size" => drop(self.act(Act::Size(value.parse().unwrap_or(256)), l)),
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path);
        let ext = name.rsplit('.').next().unwrap_or("").to_ascii_lowercase();
        if matches!(ext.as_str(), "png" | "jpg" | "jpeg") {
            self.studio.run("file.importBitmap", json!({ "path": path }))?;
            return Ok(format!("{name}: {}", l.t("masuk ke Resources", "added to Resources")));
        }
        let bytes = std::fs::read(path).map_err(|e| e.to_string())?;
        let side = self.studio.side();
        self.studio.load_bytes(&bytes, name, side)?;
        (self.material, self.fit, self.page) = (None, true, 0);
        Ok(format!("{name}: {} node", self.studio.s.graph().map_or(0, |g| g.nodes.len())))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.studio.cook();
        match ext {
            "mcraft" => self.studio.save(),
            "png" => craft_bz_app::tools::png(960, 960, &self.studio.picture(960, 960, false, 4)),
            _ => Err(format!(".{ext}?")),
        }
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}
