//! The bench, the panel and the commands of StencilCraft.

use craft_bz_app::tools::View;
use craft_bz_app::{
    Cmd, Craft, CraftPalette, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, big, bz_win, group, save_document, stack,
};
use kurbo::{Affine, BezPath, Point, Rect as Box2, Vec2};
use serde_json::{Value, json};
use std::collections::HashMap;

use crate::bench::{self, Bench, SAMPLES};
use crate::paint::{Canvas, hex};
use crate::words::{self, FONTS, KINDS, MAKERS, SHAPES, SHEETS, TEMPLATES};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tool {
    Select,
    Nodes,
    Rect,
    Ellipse,
    Line,
    Pen,
    Pencil,
    Knife,
    Eraser,
    Text,
    Qr,
    Bars,
    Shape(usize),
}

/// The tools of the ribbon: Indonesian, English.
const TOOLS: [(Tool, &str, &str); 10] = [
    (Tool::Select, "Pilih", "Select"),
    (Tool::Nodes, "Titik", "Nodes"),
    (Tool::Rect, "Kotak", "Rectangle"),
    (Tool::Ellipse, "Elips", "Ellipse"),
    (Tool::Line, "Lipatan", "Score line"),
    (Tool::Pen, "Garis", "Pen"),
    (Tool::Pencil, "Pensil", "Pencil"),
    (Tool::Knife, "Pisau", "Knife"),
    (Tool::Eraser, "Hapus", "Eraser"),
    (Tool::Text, "Teks", "Text"),
];

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Show {
    Design,
    Result,
    Work,
    Sheets,
}

const SHOWS: [(Show, &str, &str, &str); 4] =
    [(Show::Design, "design", "Desain", "Design"), (Show::Result, "result", "Hasil", "Result"), (Show::Work, "work", "Jalur alat", "Tool path"), (Show::Sheets, "sheets", "Lembar", "Sheets")];

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Object,
    Passes,
    Make,
    Pages,
    Machine,
}

const SECTIONS: [(Section, &str, &str, &str); 5] = [
    (Section::Object, "object", "Objek", "Object"),
    (Section::Passes, "passes", "Proses", "Passes"),
    (Section::Make, "make", "Buat", "Make"),
    (Section::Pages, "pages", "Templat", "Templates"),
    (Section::Machine, "machine", "Mesin", "Machine"),
];

/// Colors for filling a shape: paper and vinyl.
const COLORS: [[u8; 3]; 12] = [
    [255, 255, 255],
    [242, 231, 203],
    [250, 196, 34],
    [236, 110, 38],
    [204, 40, 48],
    [212, 72, 140],
    [96, 60, 160],
    [34, 98, 190],
    [21, 73, 85],
    [60, 140, 90],
    [120, 76, 42],
    [32, 36, 44],
];

#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    Start(&'static str),
    Tool(Tool),
    Show(Show),
    Section(Section),
    Maker(usize),
    Make,
    Kind(usize),
    Fill(Option<usize>),
    Font(usize),
    Pass(u64),
    PassEye(u64),
    PassUp(u64),
    Align(&'static str),
    Spread(&'static str),
    Join(&'static str),
    Mirror(&'static str),
    Duplicate,
    Delete,
    All,
    Group,
    Ungroup,
    Front(&'static str),
    Turn(f64),
    Outlines,
    Bridge,
    Trace,
    Kerf,
    Sheet(usize),
    Marks,
    Snap,
    Grid,
    Play,
    Fit,
    Zoom(f64),
    Export(&'static str),
    SaveSheets,
}

enum Grab {
    /// Move, or resize by a handle (0..8 clockwise from the top left), or turn (8).
    Change { handle: Option<usize>, from: Point, bounds: Box2 },
    Frame(Point),
    Node { id: u64, node: usize, path: BezPath },
    Stroke(Vec<Point>),
    Drag(Point),
    Pan(i32, i32),
}

pub struct StencilCraft {
    pub b: Bench,
    pub tool: Tool,
    pub show: Show,
    pub section: Section,
    pub view: View,
    canvas: Canvas,
    pub maker: usize,
    knobs: HashMap<(usize, &'static str), f64>,
    font: usize,
    text_size: f64,
    text: String,
    typing: bool,
    pen: Vec<Point>,
    grab: Option<Grab>,
    /// What the pointer does to the selection until it is let go.
    change: Affine,
    pointer: Point,
    snap: bool,
    grid: bool,
    sheet: usize,
    marks: bool,
    /// Millimetres of cutting that are shown.
    pub at: f64,
    pub play: bool,
    fit: bool,
    first_step: bool,
    kerf: f64,
    ms: u64,
}

fn name_of(all: &[(&'static str, &'static str, &'static str)], id: &str, l: Lang) -> String {
    all.iter().find(|x| x.0 == id).map_or(id.into(), |x| l.t(x.1, x.2).into())
}

fn hex_of(c: [u8; 3]) -> String {
    format!("#{:02x}{:02x}{:02x}", c[0], c[1], c[2])
}

fn on_screen(v: &View, p: Point) -> (f64, f64) {
    v.to_screen(p.x, p.y)
}

/// The eight handles of a frame, clockwise from the top left.
fn handles(b: Box2) -> [Point; 8] {
    let c = b.center();
    [(b.x0, b.y0), (c.x, b.y0), (b.x1, b.y0), (b.x1, c.y), (b.x1, b.y1), (c.x, b.y1), (b.x0, b.y1), (b.x0, c.y)].map(|p| Point::new(p.0, p.1))
}

impl StencilCraft {
    fn done(r: Result<usize, String>, l: Lang, ok: String) -> String {
        match r {
            Ok(_) => ok,
            Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
        }
    }

    fn need(l: Lang) -> String {
        l.t("Pilih sebuah bentuk dulu", "Select a shape first").into()
    }

    fn page(&mut self) {
        let doc = self.b.doc();
        self.view.page = (doc.board.width_mm.max(1.0), doc.board.height_mm.max(1.0));
    }

    fn knob(&self, maker: usize, k: &words::Knob) -> f64 {
        self.knobs.get(&(maker, k.id)).copied().unwrap_or(k.default)
    }

    fn snapped(&self, p: Point) -> Point {
        if self.snap { Point::new(p.x.round(), p.y.round()) } else { p }
    }

    fn at_pointer(&self, x: i32, y: i32) -> Point {
        let p = self.view.to_page(x, y);
        Point::new(p.0, p.1)
    }

    /// Run the chosen generator on the selection.
    fn make(&mut self, l: Lang) -> String {
        let m = &MAKERS[self.maker];
        if self.b.sel.is_empty() {
            return Self::need(l);
        }
        let mut p: Value = serde_json::from_str(m.fixed).unwrap_or_else(|_| json!({}));
        for k in m.knobs {
            let v = self.knob(self.maker, k);
            p[k.id] = if k.digits == 0 && !k.id.ends_with("_mm") && !k.id.ends_with("_deg") { json!(v.round() as u64) } else { json!(v) };
        }
        if m.id == "puzzle" {
            p["id"] = json!(self.b.sel[0]);
        } else {
            p["ids"] = json!(self.b.sel);
        }
        let r = self.b.make(m.command, p);
        self.work_changed();
        let n = r.as_ref().copied().unwrap_or(0);
        Self::done(r, l, format!("{}: {n} {}", l.t(m.name.0, m.name.1), l.t("bentuk", "shapes")))
    }

    fn work_changed(&mut self) {
        self.first_step = true;
        self.at = f64::MAX;
        self.play = false;
        self.page();
    }

    fn place_text(&mut self, p: Point, l: Lang) -> String {
        if self.text.trim().is_empty() {
            return l.t("Ketik teksnya dulu, lalu klik papan", "Type the text first, then click the board").into();
        }
        let r = match self.tool {
            Tool::Text => {
                let style = if self.font == 0 { "SemiBold" } else { "Regular" };
                self.b.make("text.add", json!({"text": self.text, "font": {"family": FONTS[self.font].0, "style": style}, "size": self.text_size, "x": p.x, "y": p.y, "alignment": "centre"}))
            }
            Tool::Qr => self.b.make("generate.barcode", json!({"symbology": "qr", "text": self.text, "x": p.x - 20.0, "y": p.y - 20.0, "width": 40, "height": 40})),
            _ => self.b.make("generate.barcode", json!({"symbology": "code128", "text": self.text, "x": p.x - 35.0, "y": p.y - 12.0, "width": 70, "height": 24})),
        };
        self.work_changed();
        if r.is_ok() {
            self.tool = Tool::Select;
        }
        Self::done(r, l, format!("\"{}\"", self.text))
    }

    /// Add the shape that was dragged from `a` to `b`.
    fn add_shape(&mut self, a: Point, b: Point) -> Result<usize, String> {
        let mut r = Box2::from_points(a, b);
        if r.width() < 1.0 || r.height() < 1.0 {
            r = Box2::from_center_size(a, (40.0, 40.0));
        }
        let (x, y, w, h) = (r.x0, r.y0, r.width(), r.height());
        let frame = json!({"x": x, "y": y, "width": w, "height": h});
        let c = r.center();
        let radius = w.min(h) / 2.0;
        match self.tool {
            Tool::Rect => self.b.make("shape.add-rect", frame),
            Tool::Ellipse => self.b.make("shape.add-ellipse", frame),
            Tool::Line => self.b.make("generate.score-line", json!({"x0": a.x, "y0": a.y, "x1": b.x, "y1": b.y})),
            Tool::Shape(i) => match SHAPES[i].0 {
                "rounded" => self.b.make("shape.add-rounded-rect", json!({"x": x, "y": y, "width": w, "height": h, "radius": radius * 0.35})),
                "star" => self.b.make("shape.add-star", json!({"cx": c.x, "cy": c.y, "radius": radius, "inner_radius": radius * 0.42, "points": 5, "rotation": 0})),
                "polygon" => self.b.make("shape.add-polygon", json!({"cx": c.x, "cy": c.y, "radius": radius, "sides": 6, "rotation": 0})),
                "gear" => self.b.make("generate.shape", json!({"shape": {"kind": "gear", "teeth": 16, "hole_ratio": 0.35}, "x": x, "y": y, "width": w, "height": h})),
                kind => self.b.make("generate.shape", json!({"shape": {"kind": kind}, "x": x, "y": y, "width": w, "height": h})),
            },
            _ => Ok(0),
        }
    }

    fn close_pen(&mut self, closed: bool, l: Lang) -> String {
        let points = std::mem::take(&mut self.pen);
        if points.len() < 2 {
            return String::new();
        }
        let mut p = BezPath::new();
        p.move_to(points[0]);
        points[1..].iter().for_each(|q| p.line_to(*q));
        if closed && points.len() > 2 {
            p.close_path();
        }
        let r = self.b.make("shape.add-path", json!({"path": p, "style": if closed { "cut" } else { "engrave" }}));
        self.work_changed();
        Self::done(r, l, format!("{} {}", points.len(), l.t("titik", "points")))
    }

    fn grab_change(&self, handle: Option<usize>, from: Point, b: Box2, to: Point) -> Affine {
        let to = self.snapped(to);
        match handle {
            None => {
                let mut d = to - from;
                if self.snap {
                    // the corner goes to a whole millimetre
                    let corner = Point::new(b.x0, b.y0) + d;
                    d += self.snapped(corner) - corner;
                }
                Affine::translate(d)
            }
            Some(8) => {
                let c = b.center();
                let a = (to - c).atan2() + std::f64::consts::FRAC_PI_2;
                Affine::rotate_about(if self.snap { (a.to_degrees() / 5.0).round() * 5.0 } else { a.to_degrees() }.to_radians(), c)
            }
            Some(h) => {
                let hs = handles(b);
                let (at, fixed) = (hs[h], hs[(h + 4) % 8]);
                let size = at - fixed;
                let new = to - fixed;
                let k = |s: f64, n: f64| if s.abs() < 1e-6 { 1.0 } else { (n / s).max(0.02) };
                let (mut kx, mut ky) = (if matches!(h, 1 | 5) { 1.0 } else { k(size.x, new.x) }, if matches!(h, 3 | 7) { 1.0 } else { k(size.y, new.y) });
                if h % 2 == 0 {
                    // corners keep the proportions
                    let both = kx.max(ky);
                    (kx, ky) = (both, both);
                }
                Affine::translate(fixed.to_vec2()) * Affine::scale_non_uniform(kx, ky) * Affine::translate(-fixed.to_vec2())
            }
        }
    }

    fn apply_change(&mut self) -> Result<usize, String> {
        let a = std::mem::replace(&mut self.change, Affine::IDENTITY);
        if a == Affine::IDENTITY {
            return Ok(0);
        }
        let images: Vec<_> = self.b.doc().images.iter().filter(|i| self.b.sel.contains(&i.id)).cloned().collect();
        for i in images {
            let c = a.as_coeffs();
            let (kx, ky) = (Vec2::new(c[0], c[1]).hypot(), Vec2::new(c[2], c[3]).hypot());
            let turn = if c[1].abs() > 1e-9 { c[1].atan2(c[0]).to_degrees() } else { 0.0 };
            let mid = a * i.centre();
            let (w, h) = (i.width_mm * kx, i.height_mm * ky);
            self.b.run("image.set-bounds", json!({"id": i.id, "x": mid.x - w / 2.0, "y": mid.y - h / 2.0, "width": w, "height": h, "rotation_deg": i.rotation_deg + turn}))?;
        }
        let ids: Vec<u64> = self.b.sel.iter().copied().filter(|i| self.b.doc().get_shape(*i).is_some()).collect();
        if ids.is_empty() {
            return Ok(1);
        }
        self.b.run("shapes.affine", json!({"ids": ids, "matrix": a.as_coeffs()})).map(|v| v.len())
    }

    /// Move, resize or turn the selection from the panel; one step however often the slider moves.
    fn set_box(&mut self, id: &str, v: f64, first: bool) -> Result<usize, String> {
        if !first && !self.first_step {
            self.b.e.undo();
            self.b.tidy();
        }
        self.first_step = false;
        let Some(b) = self.b.bounds() else { return Ok(0) };
        let corner = Vec2::new(b.x0, b.y0);
        self.change = match id {
            "x" => Affine::translate((v - b.x0, 0.0)),
            "y" => Affine::translate((0.0, v - b.y0)),
            "w" | "h" => {
                let k = v / if id == "w" { b.width() } else { b.height() }.max(1e-6);
                Affine::translate(corner) * Affine::scale(k) * Affine::translate(-corner)
            }
            _ => Affine::rotate_about(v.to_radians(), b.center()),
        };
        if self.change == Affine::IDENTITY {
            // nothing to take back at the next move
            self.first_step = true;
            return Ok(0);
        }
        self.apply_change()
    }

    fn set_pass(&mut self, key: &str, v: f64) -> Result<usize, String> {
        let Some((id, mut s)) = self.pass().and_then(|o| Some((o.id, serde_json::to_value(&o.settings).ok()?))) else { return Ok(0) };
        s[key] = if key == "passes" { json!(v.round() as u64) } else { json!(v) };
        self.b.run("operation.set-settings", json!({"id": id, "settings": s})).map(|v| v.len())
    }

    /// The pass of the selection, or the first one.
    fn pass(&self) -> Option<&stencilcraft_doc::Operation> {
        let doc = self.b.doc();
        self.b.sel.first().and_then(|id| doc.operation_of_shape(*id)).or_else(|| doc.operations.iter().find(|o| !o.members.is_empty()))
    }

    fn table(dark: bool) -> [u8; 3] {
        if dark { [22, 26, 33] } else { [206, 212, 222] }
    }

    fn sheet_color(dark: bool) -> [u8; 3] {
        if dark { [236, 232, 222] } else { [255, 255, 255] }
    }

    fn object_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some(b) = self.b.bounds() else {
            let doc = self.b.doc();
            p.card(&[
                if doc.meta.title.is_empty() { l.t("Tanpa judul", "Untitled").into() } else { doc.meta.title.clone() },
                format!("{:.0} x {:.0} mm", doc.board.width_mm, doc.board.height_mm),
                format!("{} {}", doc.shapes.len(), l.t("bentuk", "shapes")),
            ]);
            p.title(l.t("PAPAN", "BOARD"));
            let (w, h) = (doc.board.width_mm, doc.board.height_mm);
            p.slider(Slider { id: "board.w", label: l.t("Lebar mm", "Width mm"), value: w, range: (20.0, 900.0), default: 300.0, digits: 0 });
            p.slider(Slider { id: "board.h", label: l.t("Tinggi mm", "Height mm"), value: h, range: (20.0, 900.0), default: 200.0, digits: 0 });
            p.chips(&[(l.t("Pilih semua", "Select all").into(), false, Cmd::App(Act::All)), ("Grid".into(), self.grid, Cmd::App(Act::Grid)), (l.t("Pas mm", "Snap mm").into(), self.snap, Cmd::App(Act::Snap))]);
            self.text_panel(p);
            return;
        };
        let n = self.b.sel.len();
        let first = self.b.sel[0];
        let k = self.b.kind_of(first);
        let shape = self.b.doc().get_shape(first).cloned();
        let what = match &shape {
            Some(s) if s.text.is_some() => format!("{} \"{}\"", l.t("Teks", "Text"), s.text.as_ref().map_or("", |t| &t.text)),
            Some(s) => format!("{} · {} {}", l.t("Bentuk", "Shape"), bench::nodes(&s.path).len(), l.t("titik", "nodes")),
            None => l.t("Gambar", "Picture").into(),
        };
        p.card(&[if n > 1 { format!("{n} {}", l.t("bentuk terpilih", "shapes selected")) } else { what }, format!("{:.1} x {:.1} mm", b.width(), b.height())]);
        let page = self.view.page;
        p.slider(Slider { id: "box.x", label: "X mm", value: b.x0, range: (0.0, page.0), default: 0.0, digits: 1 });
        p.slider(Slider { id: "box.y", label: "Y mm", value: b.y0, range: (0.0, page.1), default: 0.0, digits: 1 });
        p.slider(Slider { id: "box.w", label: l.t("Lebar mm", "Width mm"), value: b.width(), range: (1.0, page.0), default: b.width(), digits: 1 });
        p.chips(&[("-15°".into(), false, Cmd::App(Act::Turn(-15.0))), ("+15°".into(), false, Cmd::App(Act::Turn(15.0))), ("90°".into(), false, Cmd::App(Act::Turn(90.0))), (l.t("Salin", "Copy").into(), false, Cmd::App(Act::Duplicate))]);
        if shape.is_none() {
            p.chips(&[(l.t("Lacak jadi garis", "Trace to lines").into(), true, Cmd::App(Act::Trace)), (l.t("Buang", "Remove").into(), false, Cmd::App(Act::Delete))]);
            return;
        }
        p.title(l.t("PROSES", "PASS"));
        p.chips(&KINDS.iter().enumerate().map(|(i, x)| (l.t(x.1, x.2).to_string(), i == k, Cmd::App(Act::Kind(i)))).collect::<Vec<_>>());
        p.title(l.t("WARNA BAHAN", "MATERIAL COLOR"));
        let now = shape.as_ref().and_then(|s| s.production.fill_color.as_deref()).and_then(hex);
        p.swatches(&COLORS.iter().enumerate().map(|(i, c)| (*c, now == Some(*c), Cmd::App(Act::Fill(Some(i))))).collect::<Vec<_>>());
        let mut more = vec![(l.t("Tanpa warna", "No color").to_string(), now.is_none(), Cmd::App(Act::Fill(None))), (l.t("Jembatan", "Bridges").into(), false, Cmd::App(Act::Bridge))];
        if shape.is_some_and(|s| s.text.is_some()) {
            more.push((l.t("Jadi garis", "To outlines").into(), false, Cmd::App(Act::Outlines)));
        }
        p.chips(&more);
    }

    fn text_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.title(l.t("TEKS DAN KODE", "TEXT AND CODES"));
        p.chips(&[
            (l.t("Teks", "Text").into(), self.tool == Tool::Text, Cmd::App(Act::Tool(Tool::Text))),
            ("QR".into(), self.tool == Tool::Qr, Cmd::App(Act::Tool(Tool::Qr))),
            ("Code 128".into(), self.tool == Tool::Bars, Cmd::App(Act::Tool(Tool::Bars))),
        ]);
        p.chips(&FONTS.iter().enumerate().map(|(i, f)| (if i == 4 { l.t(f.1, "Single line").to_string() } else { f.1.to_string() }, i == self.font, Cmd::App(Act::Font(i)))).collect::<Vec<_>>());
        p.slider(Slider { id: "text.size", label: l.t("Ukuran huruf pt", "Letter size pt"), value: self.text_size, range: (8.0, 300.0), default: 72.0, digits: 0 });
    }

    fn passes_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let doc = self.b.doc();
        let current = self.pass().map(|o| o.id);
        p.title(l.t("URUTAN PROSES", "ORDER OF PASSES"));
        let rows: Vec<Row<Act>> = doc
            .operations
            .iter()
            .filter(|o| !o.members.is_empty())
            .take(10)
            .map(|o| {
                let k = &KINDS[words::kind(o.kind)];
                Row { note: format!("{} · {}", l.t(k.1, k.2), o.members.len()), on: o.visible, selected: Some(o.id) == current, color: Some(k.3), action: Some(Cmd::App(Act::Pass(o.id))), ..Row::new(o.name.clone()) }
            })
            .collect();
        if rows.is_empty() {
            p.card(&[l.t("Belum ada bentuk", "No shapes yet").into()]);
            return;
        }
        p.list(rows);
        let Some(o) = self.pass().cloned() else { return };
        p.chips(&[
            (l.t("Dikerjakan", "Active").into(), o.visible, Cmd::App(Act::PassEye(o.id))),
            (l.t("Lebih dulu", "Earlier").into(), false, Cmd::App(Act::PassUp(o.id))),
        ]);
        let s = &o.settings;
        p.slider(Slider { id: "pass.power", label: l.t("Daya %", "Power %"), value: s.power, range: (0.0, 100.0), default: 50.0, digits: 0 });
        p.slider(Slider { id: "pass.speed_mm_per_min", label: l.t("Laju mm/menit", "Speed mm/min"), value: s.speed_mm_per_min, range: (50.0, 6000.0), default: 1000.0, digits: 0 });
        p.slider(Slider { id: "pass.passes", label: l.t("Ulangan", "Repeats"), value: f64::from(s.passes), range: (1.0, 10.0), default: 1.0, digits: 0 });
        p.slider(Slider { id: "pass.kerf_mm", label: l.t("Lebar potong mm", "Cut width mm"), value: s.kerf_mm, range: (0.0, 3.0), default: 0.0, digits: 2 });
    }

    fn make_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&MAKERS.iter().enumerate().map(|(i, m)| (l.t(m.name.0, m.name.1).to_string(), i == self.maker, Cmd::App(Act::Maker(i)))).collect::<Vec<_>>());
        let m = &MAKERS[self.maker];
        p.title(&l.t(m.name.0, m.name.1).to_uppercase());
        for k in m.knobs {
            p.slider(Slider { id: &format!("make.{}", k.id), label: l.t(k.name.0, k.name.1), value: self.knob(self.maker, k), range: k.range, default: k.default, digits: k.digits });
        }
        let n = self.b.sel.len();
        p.chips(&[(if n == 0 { l.t("Pilih bentuk dulu", "Select a shape first").to_string() } else { format!("{} ({n})", l.t("Buat", "Make")) }, n > 0, Cmd::App(Act::Make))]);
    }

    fn pages_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.title(l.t("CONTOH", "SAMPLES"));
        p.chips(&SAMPLES.iter().map(|t| (l.t(t.1, t.2).to_string(), false, Cmd::App(Act::Start(t.0)))).collect::<Vec<_>>());
        p.title(l.t("TEMPLAT", "TEMPLATES"));
        p.chips(&TEMPLATES.iter().map(|t| (l.t(t.1, t.2).to_string(), false, Cmd::App(Act::Start(t.0)))).collect::<Vec<_>>());
    }

    fn machine_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.title(l.t("LEBAR POTONG (KERF)", "CUT WIDTH (KERF)"));
        let on = self.b.doc().kerf.apply_to_exports && self.b.doc().kerf.width_mm > 0.0;
        p.slider(Slider { id: "kerf", label: l.t("Lebar mm", "Width mm"), value: self.kerf, range: (0.0, 3.0), default: 0.2, digits: 2 });
        p.chips(&[(l.t("Perhitungkan di hasil", "Correct for it").into(), on, Cmd::App(Act::Kerf))]);
        match self.b.work() {
            Ok(w) => {
                let (cut, travel, minutes, lines, n) = (w.cut_mm, w.travel_mm, w.minutes, w.lines, w.strokes.len());
                p.title(l.t("PEKERJAAN MESIN", "MACHINE JOB"));
                p.card(&[
                    format!("{n} {}", l.t("jalur potong", "tool paths")),
                    format!("{} {:.2} m", l.t("memotong", "cutting"), cut / 1000.0),
                    format!("{} {:.2} m", l.t("berpindah", "moving"), travel / 1000.0),
                    format!("{} {:.0}:{:02.0}", l.t("lama kira-kira", "takes about"), minutes.floor(), (minutes.fract() * 60.0).floor()),
                    format!("G-code {lines} {}", l.t("baris", "lines")),
                ]);
                let at = self.at.min(cut);
                p.slider(Slider { id: "work.at", label: l.t("Posisi alat m", "Tool position m"), value: at / 1000.0, range: (0.0, (cut / 1000.0).max(0.001)), default: cut / 1000.0, digits: 2 });
                p.chips(&[(if self.play { l.t("Jeda", "Pause") } else { l.t("Jalankan", "Play") }.into(), self.play, Cmd::App(Act::Play))]);
            }
            Err(e) => p.card(&[e]),
        }
        let out = bench::left_out(self.b.doc());
        if !out.is_empty() {
            let names: Vec<_> = out.iter().map(|k| l.t(KINDS[*k].1, KINDS[*k].2)).collect();
            p.card(&[l.t("Bukan kerja laser, tidak di G-code:", "Not laser work, not in the G-code:").into(), names.join(", ")]);
        }
        p.title(l.t("UKURAN LEMBAR", "SHEET SIZE"));
        p.chips(&SHEETS.iter().enumerate().map(|(i, s)| (l.t(s.1, s.2).to_string(), i == self.sheet, Cmd::App(Act::Sheet(i)))).collect::<Vec<_>>());
        p.chips(&[(l.t("Tanda sambung", "Joining marks").into(), self.marks, Cmd::App(Act::Marks)), (l.t("Simpan lembar", "Save the sheets").into(), false, Cmd::App(Act::SaveSheets))]);
    }
}

impl Craft for StencilCraft {
    type Act = Act;
    const NAME: &'static str = "StencilCraft";
    const VERSION: &'static str = "0.1.1";
    const BADGE: &'static str = "St";
    const OPENS: &'static [&'static str] = &["stencilcraft", "svg", "dxf", "plt", "hpgl", "eps", "pdf", "ai", "cdr", "png", "jpg", "jpeg"];

    fn new(_l: Lang) -> Self {
        let b = bench::sample("kawung").unwrap_or_else(|e| panic!("the kawung sample: {e}"));
        let mut me = Self {
            b,
            tool: Tool::Select,
            show: Show::Design,
            section: Section::Object,
            view: View::new((300.0, 240.0)),
            canvas: Canvas::new(),
            maker: 0,
            knobs: HashMap::new(),
            font: 0,
            text_size: 72.0,
            text: String::new(),
            typing: false,
            pen: Vec::new(),
            grab: None,
            change: Affine::IDENTITY,
            pointer: Point::ZERO,
            snap: true,
            grid: true,
            sheet: 0,
            marks: true,
            at: f64::MAX,
            play: false,
            fit: true,
            first_step: true,
            kerf: 0.2,
            ms: 0,
        };
        me.page();
        me
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [244, 104, 92], [250, 196, 34]) } else { CraftPalette::new(false, [196, 52, 44], [180, 120, 0]) }
    }

    fn subtitle(&self, l: Lang) -> String {
        let t = &self.b.doc().meta.title;
        if t.is_empty() { l.t("Tanpa judul", "Untitled").into() } else { t.clone() }
    }

    fn tabs(&self, l: Lang, _d: DeviceClass) -> Vec<Tab<Act>> {
        let b = |label: &str, icon: Icon, w: i32, a: Act| big(label, icon, w, a);
        let large = |b: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(b);
        let tab = |title: &str, file: bool, groups| Tab { title: title.into(), is_file: file, groups };
        let start = |i: usize| b(l.t(SAMPLES[i].1, SAMPLES[i].2), Icon::None, 104, Act::Start(SAMPLES[i].0));
        let tool = |i: usize| b(l.t(TOOLS[i].1, TOOLS[i].2), Icon::None, 72, Act::Tool(TOOLS[i].0)).active(self.tool == TOOLS[i].0);
        let shape = |i: usize| b(l.t(SHAPES[i].1, SHAPES[i].2), Icon::None, 78, Act::Tool(Tool::Shape(i))).active(self.tool == Tool::Shape(i));
        let maker = |i: usize| b(l.t(MAKERS[i].name.0, MAKERS[i].name.1), Icon::None, 98, Act::Maker(i)).active(self.section == Section::Make && self.maker == i);
        let out = |label: &str, ext: &'static str, w: i32| b(label, Icon::None, w, Act::Export(ext));
        let small = |a: &str, e: &str, w: i32, act: Act| b(if l.is_en() { e } else { a }, Icon::None, w, act);
        let show = |i: usize, w: i32| b(l.t(SHOWS[i].2, SHOWS[i].3), Icon::None, w, Act::Show(SHOWS[i].0)).active(self.show == SHOWS[i].0);
        let two = |a: Vec<RibbonBtn<Cmd<Act>>>, c: Vec<RibbonBtn<Cmd<Act>>>| RibbonColumn::Cluster2 { top: a, bottom: c };
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(l.t("Contoh", "Samples"), vec![two((0..4).map(start).collect(), (4..7).map(start).chain([small("Kosong", "Empty", 104, Act::Start("blank"))]).collect())]),
                    group(l.t("Simpan", "Save"), vec![large(b(".stencilcraft", Icon::Save, 92, Act::Export("stencilcraft")))]),
                    group(l.t("Ekspor", "Export"), vec![large(b("G-code", Icon::Export, 62, Act::Export("gcode"))), two(vec![out("SVG", "svg", 48), out("DXF", "dxf", 48)], vec![out("PDF", "pdf", 48), out("PNG", "png", 48)])]),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(l.t("Alat", "Tools"), vec![two((0..5).map(tool).collect(), (5..10).map(tool).collect())]),
                    group(l.t("Lihat", "Show"), vec![two(vec![show(0, 66), show(1, 66)], vec![show(2, 80), show(3, 66)])]),
                ],
            ),
            tab(
                l.t("Bentuk", "Shapes"),
                false,
                vec![
                    group(l.t("Bentuk siap pakai", "Ready shapes"), vec![two((0..7).map(shape).collect(), (7..14).map(shape).collect())]),
                    group(l.t("Kode", "Codes"), vec![stack(small("QR", "QR", 74, Act::Tool(Tool::Qr)).active(self.tool == Tool::Qr), small("Code 128", "Code 128", 74, Act::Tool(Tool::Bars)).active(self.tool == Tool::Bars))]),
                ],
            ),
            tab(
                l.t("Susun", "Arrange"),
                false,
                vec![
                    group(
                        l.t("Rata", "Align"),
                        vec![two(
                            vec![small("Kiri", "Left", 54, Act::Align("left")), small("Tengah", "Center", 60, Act::Align("horizontal-center")), small("Kanan", "Right", 54, Act::Align("right"))],
                            vec![small("Atas", "Top", 54, Act::Align("top")), small("Tengah", "Middle", 60, Act::Align("vertical-center")), small("Bawah", "Bottom", 54, Act::Align("bottom"))],
                        )],
                    ),
                    group(
                        l.t("Gabung", "Combine"),
                        vec![two(
                            vec![small("Satukan", "Unite", 66, Act::Join("union")), small("Kurangi", "Subtract", 66, Act::Join("difference"))],
                            vec![small("Irisan", "Intersect", 66, Act::Join("intersect")), small("Kecualikan", "Exclude", 66, Act::Join("xor"))],
                        )],
                    ),
                    group(
                        l.t("Salin", "Copy"),
                        vec![two(
                            vec![small("Duplikat", "Duplicate", 66, Act::Duplicate), small("Cermin X", "Mirror X", 66, Act::Mirror("right"))],
                            vec![small("Sebar X", "Spread X", 66, Act::Spread("horizontal")), small("Cermin Y", "Mirror Y", 66, Act::Mirror("below"))],
                        )],
                    ),
                    group(
                        l.t("Objek", "Objects"),
                        vec![two(vec![small("Kelompok", "Group", 74, Act::Group), small("Ke depan", "To front", 66, Act::Front("front"))], vec![small("Lepas", "Ungroup", 74, Act::Ungroup), small("Hapus", "Delete", 66, Act::Delete)])],
                    ),
                ],
            ),
            tab(
                l.t("Efek", "Effects"),
                false,
                vec![group(l.t("Buat dari bentuk terpilih", "Make from the selection"), vec![two([0, 1, 2, 5, 6, 10].map(maker).into(), [14, 15, 16, 17, 18, 23].map(maker).into())])],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(b(l.t("Pas", "Fit"), Icon::PagePortrait, 40, Act::Fit)), stack(b("+", Icon::ZoomIn, 44, Act::Zoom(1.3)), b("-", Icon::ZoomOut, 44, Act::Zoom(1.0 / 1.3)))]),
                    group(l.t("Lihat", "Show"), vec![two(vec![show(0, 66), show(1, 66)], vec![show(2, 80), show(3, 66)])]),
                    group(l.t("Bantuan", "Aids"), vec![stack(small("Grid", "Grid", 66, Act::Grid).active(self.grid), small("Pas mm", "Snap mm", 66, Act::Snap).active(self.snap))]),
                ],
            ),
        ]
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::Chart, Act::Show(if self.show == Show::Design { Show::Result } else { Show::Design }))
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        let ids = self.b.sel.clone();
        self.first_step = true;
        let r = match a {
            Act::Start(id) => {
                return match bench::sample(id) {
                    Ok(b) => {
                        self.b = b;
                        (self.tool, self.change, self.fit) = (Tool::Select, Affine::IDENTITY, true);
                        self.pen.clear();
                        self.work_changed();
                        let all = name_of(&SAMPLES, id, l);
                        if all == id { name_of(&TEMPLATES, id, l) } else { all }
                    }
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
            Act::Tool(t) => {
                self.tool = t;
                self.pen.clear();
                self.typing = matches!(t, Tool::Text | Tool::Qr | Tool::Bars);
                if !matches!(self.show, Show::Design) {
                    self.show = Show::Design;
                }
                return match t {
                    Tool::Text | Tool::Qr | Tool::Bars => l.t("Ketik teksnya, lalu klik papan", "Type the text, then click the board").into(),
                    Tool::Pen => l.t("Klik titik demi titik; Enter selesai, klik titik awal menutup", "Click point by point; Enter ends, clicking the first point closes").into(),
                    Tool::Knife => l.t("Tarik garis melintasi bentuk", "Drag a line across a shape").into(),
                    Tool::Nodes if ids.is_empty() => Self::need(l),
                    Tool::Shape(i) => l.t(SHAPES[i].1, SHAPES[i].2).into(),
                    _ => TOOLS.iter().find(|x| x.0 == t).map_or(String::new(), |x| l.t(x.1, x.2).into()),
                };
            }
            Act::Show(s) => {
                self.show = s;
                if s == Show::Work {
                    self.section = Section::Machine;
                    if let Err(e) = self.b.work() {
                        return e;
                    }
                }
                return String::new();
            }
            Act::Section(s) => {
                self.section = s;
                return String::new();
            }
            Act::Maker(i) => {
                (self.maker, self.section) = (i, Section::Make);
                return String::new();
            }
            Act::Make => return self.make(l),
            Act::Font(i) => {
                self.font = i;
                return String::new();
            }
            Act::Snap => {
                self.snap = !self.snap;
                return String::new();
            }
            Act::Grid => {
                self.grid = !self.grid;
                return String::new();
            }
            Act::Sheet(i) => {
                (self.sheet, self.show) = (i, Show::Sheets);
                return String::new();
            }
            Act::Marks => {
                self.marks = !self.marks;
                return String::new();
            }
            Act::Play => {
                let cut = self.b.work().map_or(0.0, |w| w.cut_mm);
                self.play = !self.play && cut > 0.0;
                if self.play && self.at >= cut {
                    self.at = 0.0;
                }
                self.show = Show::Work;
                return String::new();
            }
            Act::Fit => {
                self.fit = true;
                return String::new();
            }
            Act::Zoom(k) => {
                self.view.zoom_by(k);
                return format!("{:.0}%", self.view.zoom * 100.0);
            }
            Act::Export(ext) => {
                return match self.export(ext).and_then(|b| save_document("STENCIL", if ext == "gcode" { "nc" } else { ext }, &b).map(|p| (p, b.len()))) {
                    Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Disimpan", "Saved"), n.div_ceil(1024)),
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
            Act::SaveSheets => {
                let sheets = match self.b.sheets(SHEETS[self.sheet].0, self.marks) {
                    Ok(s) => s,
                    Err(e) => return format!("{}: {e}", l.t("Gagal", "Failed")),
                };
                for d in &sheets {
                    let r = stencilcraft_pdf::export(d).map_err(|e| e.to_string()).and_then(|b| save_document("SHEET", "pdf", &b));
                    if let Err(e) = r {
                        return format!("{}: {e}", l.t("Gagal", "Failed"));
                    }
                }
                self.show = Show::Sheets;
                return format!("{} PDF {} /disk/DOCS", sheets.len(), l.t("disimpan di", "saved in"));
            }
            Act::All => {
                self.b.sel = self.b.doc().shapes.iter().filter(|s| !s.hidden && !s.locked).map(|s| s.id).collect();
                return format!("{} {}", self.b.sel.len(), l.t("terpilih", "selected"));
            }
            Act::Pass(id) => {
                self.b.sel = self.b.doc().operations.iter().find(|o| o.id == id).map(|o| o.members.clone()).unwrap_or_default();
                self.b.tidy();
                return String::new();
            }
            Act::PassEye(id) => {
                let on = self.b.doc().operations.iter().any(|o| o.id == id && o.visible);
                self.b.run("operation.set-visible", json!({"id": id, "visible": !on}))
            }
            Act::PassUp(id) => {
                let from = self.b.doc().operations.iter().position(|o| o.id == id).unwrap_or(0);
                if from == 0 {
                    return String::new();
                }
                self.b.run("operation.move", json!({"from": from, "to": from - 1}))
            }
            Act::Kerf => {
                let on = self.b.doc().kerf.apply_to_exports && self.b.doc().kerf.width_mm > 0.0;
                let r = self.b.run("kerf.set", json!({"width_mm": if on { 0.0 } else { self.kerf.max(0.01) }}));
                self.b.e.doc.kerf.apply_to_exports = !on;
                r
            }
            _ if ids.is_empty() => return Self::need(l),
            Act::Kind(i) => {
                // the passes hold the shapes, so a change of the pass is a change of its kind
                self.b.run("shapes.set-production", json!({"ids": ids, "operation": KINDS[i].0}))
            }
            Act::Fill(c) => match c {
                Some(i) => self.b.run("shapes.set-production", json!({"ids": ids, "fill_color": hex_of(COLORS[i])})),
                None => self.b.run("shapes.set-production", json!({"ids": ids, "clear": ["fill-color"]})),
            },
            Act::Align(how) => self.b.run("shapes.align", json!({"ids": ids, "alignment": how, "to_board": ids.len() == 1})),
            Act::Spread(axis) => self.b.run("shapes.distribute", json!({"ids": ids, "axis": axis})),
            Act::Join(how) => {
                let r = self.b.make("shape.pathfinder", json!({"ids": ids, "operation": how}));
                self.work_changed();
                return Self::done(r, l, String::new());
            }
            Act::Mirror(side) => {
                let r = self.b.make("shapes.mirror-copy", json!({"ids": ids, "side": side, "gap_mm": 4.0}));
                self.work_changed();
                return Self::done(r, l, String::new());
            }
            Act::Duplicate => {
                let r = self.b.make("shapes.duplicate", json!({"ids": ids, "dx_mm": 8.0, "dy_mm": 8.0}));
                self.work_changed();
                return Self::done(r, l, String::new());
            }
            Act::Delete => {
                let (images, shapes): (Vec<u64>, Vec<u64>) = ids.iter().partition(|i| self.b.doc().get_shape(**i).is_none());
                self.b.run("objects.remove", json!({"shape_ids": shapes, "image_ids": images}))
            }
            Act::Group => self.b.run("group.create", json!({"ids": ids})),
            Act::Ungroup => match self.b.doc().group_chain(stencilcraft_doc::GroupChild::Shape(ids[0])).last().copied() {
                Some(g) => self.b.run("group.ungroup", json!({ "id": g })),
                None => return String::new(),
            },
            Act::Front(order) => self.b.run("shapes.arrange", json!({"ids": ids, "order": order})),
            Act::Turn(d) => {
                let c = self.b.bounds().map_or(Point::ZERO, |b| b.center());
                self.change = Affine::rotate_about(d.to_radians(), c);
                let r = self.apply_change();
                self.work_changed();
                return Self::done(r, l, format!("{d:+.0}°"));
            }
            Act::Outlines => self.b.run("text.to-outlines", json!({ "ids": ids })),
            Act::Bridge => {
                let i = MAKERS.iter().position(|m| m.id == "bridge").unwrap_or(0);
                (self.maker, self.section) = (i, Section::Make);
                return self.make(l);
            }
            Act::Trace => {
                let r = self.b.make("image.trace", json!({"id": ids[0], "options": {}, "style": "cut", "area": null, "compound": false}));
                self.work_changed();
                let n = r.as_ref().copied().unwrap_or(0);
                return Self::done(r, l, format!("{n} {}", l.t("garis dilacak", "lines traced")));
            }
        };
        self.work_changed();
        Self::done(r.map(|v| v.len()), l, String::new())
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        self.view.area = area;
        self.view.margin = ui.px(26.0);
        if std::mem::take(&mut self.fit) {
            self.page();
            self.view.fit();
        }
        let (dark, l) = (ui.dark, ui.lang);
        let (table, sheet) = (Self::table(dark), Self::sheet_color(dark));
        self.canvas.start(&self.view, table);
        let (change, sel) = (self.change, self.b.sel.clone());
        let moved = |id: u64| if sel.contains(&id) { change } else { Affine::IDENTITY };
        let mut tool = None;
        match self.show {
            Show::Design => {
                self.canvas.board(self.b.doc(), sheet, self.grid.then_some([150, 166, 188]));
                self.canvas.images(self.b.doc(), &moved);
                let b = &self.b;
                self.canvas.design(b.doc(), &|id| b.kind_of(id), &moved, &sel);
                if let Some(Grab::Node { id, path, .. }) = &self.grab {
                    let _ = id;
                    self.canvas.stroke(path, Affine::IDENTITY, [255, 160, 0], 1.0, 2.0, None);
                }
            }
            Show::Result => {
                self.canvas.board(self.b.doc(), sheet, None);
                self.canvas.result(self.b.doc(), table, sheet);
            }
            Show::Work => {
                self.canvas.board(self.b.doc(), sheet, None);
                let at = self.at;
                if let Ok(w) = self.b.work() {
                    tool = self.canvas.tool_path(w, at, [90, 100, 120]);
                }
            }
            Show::Sheets => {
                self.canvas.board(self.b.doc(), sheet, None);
                let b = &self.b;
                self.canvas.design(b.doc(), &|id| b.kind_of(id), &moved, &[]);
            }
        }
        let (w, h) = (self.canvas.map.width() as usize, self.canvas.map.height() as usize);
        ui.image(area, w, h, self.canvas.map.data(), area);
        let v = self.view;
        if let Some(t) = tool {
            let (x, y) = on_screen(&v, t);
            ui.dot(x, y, 7.0, [255, 255, 255], area);
            ui.dot(x, y, 5.0, [226, 61, 61], area);
        }
        if self.show == Show::Sheets {
            let (sw, sh) = SHEETS[self.sheet].0;
            if let Ok(tiles) = stencilcraft_tiling::layout(v.page.0, v.page.1, sw, sh, bench::SHEET_GAP) {
                for (i, t) in tiles.iter().enumerate() {
                    let (a, b) = (on_screen(&v, Point::new(t.rect.x0, t.rect.y0)), on_screen(&v, Point::new(t.rect.x1, t.rect.y1)));
                    let r = Rect::new(a.0 as i32, a.1 as i32, (b.0 - a.0) as i32, (b.1 - a.1) as i32);
                    let c = [[34, 98, 190], [236, 110, 38], [60, 140, 90], [176, 40, 88]][i % 4];
                    ui.frame(r, c, area);
                    ui.frame(Rect::new(r.x + 1, r.y + 1, r.w - 2, r.h - 2), c, area);
                    let tag = Rect::new(r.x + 6, r.y + 6, ui.px(24.0), ui.px(20.0));
                    if area.contains(tag.x, tag.y) && area.contains(tag.x + tag.w, tag.y + tag.h) {
                        ui.fb.fill_rect(tag.x, tag.y, tag.w, tag.h, c);
                        ui.text_mid(1, &(i + 1).to_string(), 12.0, tag, [255, 255, 255]);
                    }
                }
            }
        }
        if self.show == Show::Design {
            self.draw_aids(ui, area);
        }
        // the ruler's words
        let note = match self.show {
            Show::Work => {
                let at = self.at;
                self.b.work().map(|w| format!("{:.2} / {:.2} m", at.min(w.cut_mm) / 1000.0, w.cut_mm / 1000.0)).unwrap_or_else(|e| e)
            }
            Show::Sheets => format!("{} · {}", l.t(SHEETS[self.sheet].1, SHEETS[self.sheet].2), l.t("lembar bertumpang 10 mm", "sheets overlap by 10 mm")),
            Show::Result => l.t("Bahan setelah dipotong", "The material after cutting").into(),
            Show::Design => format!("{:.0} x {:.0} mm", v.page.0, v.page.1),
        };
        let ink = if dark { [170, 180, 196] } else { [71, 85, 105] };
        ui.text(2, &note, 10.0, area.x + 10, area.y + ui.px(16.0), area.w - 20, ink);
        if self.typing {
            let s = if self.text.is_empty() { l.t("Ketik teksnya, lalu klik papan", "Type the text, then click the board").to_string() } else { format!("{}_", self.text) };
            let w = (ui.text_width(1, &s, 13.0) + 24).min(area.w - 12);
            let b = Rect::new(area.x + (area.w - w) / 2, area.y + area.h - ui.px(40.0), w, ui.px(28.0));
            ui.fb.fill_rect(b.x, b.y, b.w, b.h, ui.pal.card);
            let (accent, ink) = (ui.pal.accent, ui.pal.ink);
            ui.frame(b, accent, area);
            ui.text_mid(1, &s, 13.0, b, ink);
        }
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&SECTIONS.iter().map(|(s, _, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect::<Vec<_>>());
        match self.section {
            Section::Object => self.object_panel(p),
            Section::Passes => self.passes_panel(p),
            Section::Make => self.make_panel(p),
            Section::Pages => self.pages_panel(p),
            Section::Machine => self.machine_panel(p),
        }
    }

    fn status(&self, _l: Lang) -> String {
        format!("{:.1}, {:.1} mm · {} ms", self.pointer.x, self.pointer.y, self.ms)
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        if !(if back { self.b.e.undo() } else { self.b.e.redo() }) {
            return None;
        }
        self.b.tidy();
        self.work_changed();
        Some((self.b.e.undo_labels().len(), self.b.e.redo_labels().len()))
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        let r = match id.split_once('.').unwrap_or((id, "")) {
            ("make", k) => {
                if let Some(k) = MAKERS[self.maker].knobs.iter().find(|x| x.id == k) {
                    self.knobs.insert((self.maker, k.id), v);
                }
                return String::new();
            }
            ("text", _) => {
                self.text_size = v;
                return String::new();
            }
            ("work", _) => {
                (self.at, self.play, self.show) = (v * 1000.0, false, Show::Work);
                return String::new();
            }
            ("box", k) => self.set_box(k, v, first),
            ("board", k) => {
                if !first && !self.first_step {
                    self.b.e.undo();
                }
                self.first_step = false;
                let (w, h) = (self.b.doc().board.width_mm, self.b.doc().board.height_mm);
                let (w, h) = if k == "w" { (v, h) } else { (w, v) };
                let r = self.b.run("document.set-board", json!({"width_mm": w, "height_mm": h})).map(|v| v.len());
                self.page();
                r
            }
            ("pass", k) => {
                if !first && !self.first_step {
                    self.b.e.undo();
                }
                self.first_step = false;
                self.set_pass(k, v)
            }
            ("kerf", _) => {
                self.kerf = v;
                if self.b.doc().kerf.apply_to_exports && self.b.doc().kerf.width_mm > 0.0 {
                    if !first && !self.first_step {
                        self.b.e.undo();
                    }
                    self.first_step = false;
                    let r = self.b.run("kerf.set", json!({"width_mm": v.max(0.01)})).map(|v| v.len());
                    self.b.e.doc.kerf.apply_to_exports = true;
                    r
                } else {
                    Ok(0)
                }
            }
            _ => Ok(0),
        };
        r.err().unwrap_or_default()
    }

    fn down(&mut self, x: i32, y: i32, mods: u8, l: Lang) -> Option<String> {
        let raw = self.at_pointer(x, y);
        let p = self.snapped(raw);
        self.pointer = raw;
        let reach = 5.0 / self.view.scale();
        if mods & bz_win::MOD_CTRL != 0 || self.show != Show::Design {
            self.grab = Some(Grab::Pan(x, y));
            return None;
        }
        match self.tool {
            Tool::Select => {
                if let Some(b) = self.b.bounds() {
                    let turn = Point::new(b.center().x, b.y0 - 18.0 / self.view.scale());
                    let hs = handles(b);
                    let hit = (0..8).find(|i| hs[*i].distance(raw) < reach * 1.6).or((turn.distance(raw) < reach * 1.8).then_some(8));
                    if hit.is_some() {
                        self.grab = Some(Grab::Change { handle: hit, from: p, bounds: b });
                        return None;
                    }
                }
                let hit = self.b.at(raw, reach);
                let more = mods & bz_win::MOD_SHIFT != 0;
                if hit.is_empty() {
                    if !more {
                        self.b.sel.clear();
                    }
                    self.grab = Some(Grab::Frame(raw));
                    return None;
                }
                if more {
                    if hit.iter().all(|i| self.b.sel.contains(i)) {
                        self.b.sel.retain(|i| !hit.contains(i));
                    } else {
                        self.b.sel.extend(hit);
                    }
                } else if !hit.iter().all(|i| self.b.sel.contains(i)) {
                    self.b.sel = hit;
                }
                self.first_step = true;
                if let Some(b) = self.b.bounds() {
                    self.grab = Some(Grab::Change { handle: None, from: p, bounds: b });
                }
                None
            }
            Tool::Nodes => {
                let shape = self.b.sel.first().and_then(|id| self.b.doc().get_shape(*id)).map(|s| (s.id, s.path.clone()));
                if let Some((id, path)) = shape
                    && let Some((node, _)) = bench::nodes(&path).into_iter().find(|n| n.1.distance(raw) < reach * 1.6)
                {
                    self.grab = Some(Grab::Node { id, node, path });
                    return None;
                }
                self.b.sel = self.b.at(raw, reach).into_iter().take(1).collect();
                None
            }
            Tool::Pen => {
                if self.pen.len() > 2 && self.pen[0].distance(raw) < reach * 2.0 {
                    return Some(self.close_pen(true, l));
                }
                self.pen.push(p);
                None
            }
            Tool::Pencil | Tool::Eraser => {
                self.grab = Some(Grab::Stroke(vec![raw]));
                None
            }
            Tool::Text | Tool::Qr | Tool::Bars => {
                let said = self.place_text(p, l);
                self.typing = matches!(self.tool, Tool::Text | Tool::Qr | Tool::Bars);
                Some(said)
            }
            _ => {
                self.grab = Some(Grab::Drag(p));
                None
            }
        }
    }

    fn drag(&mut self, x: i32, y: i32, _mods: u8) -> bool {
        let raw = self.at_pointer(x, y);
        self.pointer = raw;
        match &mut self.grab {
            Some(Grab::Pan(x0, y0)) => {
                let (dx, dy) = (x - *x0, y - *y0);
                (*x0, *y0) = (x, y);
                self.view.pan(dx, dy);
            }
            Some(Grab::Stroke(points)) => {
                if points.last().is_some_and(|q| q.distance(raw) * self.view.scale() > 2.5) {
                    points.push(raw);
                }
            }
            Some(Grab::Change { handle, from, bounds }) => {
                let (h, f, b) = (*handle, *from, *bounds);
                self.change = self.grab_change(h, f, b, raw);
            }
            Some(Grab::Node { id, node, path }) => {
                let to = if self.snap { Point::new((raw.x * 2.0).round() / 2.0, (raw.y * 2.0).round() / 2.0) } else { raw };
                let _ = id;
                *path = bench::move_node(path, *node, to);
            }
            Some(Grab::Frame(_) | Grab::Drag(_)) => {}
            None => return false,
        }
        true
    }

    fn up(&mut self) {
        let (raw, p) = (self.pointer, self.snapped(self.pointer));
        let r = match self.grab.take() {
            Some(Grab::Change { .. }) => self.apply_change().map(|_| ()),
            Some(Grab::Frame(a)) => {
                let r = Box2::from_points(a, raw);
                if r.width() > 0.5 && r.height() > 0.5 {
                    for i in self.b.inside(r) {
                        if !self.b.sel.contains(&i) {
                            self.b.sel.push(i);
                        }
                    }
                }
                return;
            }
            Some(Grab::Node { id, path, .. }) => self.b.run("shape.set-path", json!({"id": id, "path": path})).map(|_| ()),
            Some(Grab::Stroke(points)) if self.tool == Tool::Pencil && points.len() > 2 => {
                let mut path = BezPath::new();
                path.move_to(points[0]);
                points[1..].iter().for_each(|q| path.line_to(*q));
                let closed = points[0].distance(raw) * self.view.scale() < 14.0;
                if closed {
                    path.close_path();
                }
                self.b
                    .make("shape.add-path", json!({"path": path, "style": if closed { "cut" } else { "engrave" }}))
                    .and_then(|_| self.b.run("path.simplify", json!({"ids": self.b.sel, "tolerance_mm": 1.2 / self.view.scale()})))
                    .map(|_| ())
            }
            Some(Grab::Stroke(points)) if self.tool == Tool::Eraser => {
                let ids = self.targets();
                let points: Vec<[f64; 2]> = points.iter().map(|p| [p.x, p.y]).collect();
                self.b.run("shapes.erase", json!({"ids": ids, "points": points, "size_mm": 14.0 / self.view.scale(), "brush": "round", "mode": "solid"})).map(|_| ())
            }
            Some(Grab::Drag(a)) if self.tool == Tool::Knife => {
                let ids = self.targets();
                self.b.make("shapes.knife", json!({"ids": ids, "from": [a.x, a.y], "to": [p.x, p.y], "mode": "solid", "gap_mm": 0.0})).map(|_| ())
            }
            Some(Grab::Drag(a)) => {
                let r = self.add_shape(a, p).map(|_| ());
                if r.is_ok() && self.tool != Tool::Line {
                    self.tool = Tool::Select;
                }
                r
            }
            _ => return,
        };
        self.work_changed();
        if let Err(e) = r {
            self.b.tidy();
            eprintln!("StencilCraft: {e}");
        }
    }

    fn hover(&mut self, x: i32, y: i32) -> bool {
        let inside = self.view.area.contains(x, y);
        if inside {
            self.pointer = self.at_pointer(x, y);
        }
        inside && !self.pen.is_empty()
    }

    fn wheel(&mut self, dy: i32) {
        // the point under the pointer stays where it is
        let before = self.view.scale();
        self.view.zoom_by(if dy > 0 { 1.2 } else { 1.0 / 1.2 });
        let k = before / self.view.scale();
        if self.view.zoom > 1.0 {
            self.view.at = (self.pointer.x + (self.view.at.0 - self.pointer.x) * k, self.pointer.y + (self.view.at.1 - self.pointer.y) * k);
        }
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        // the arrows move the selection by a millimetre
        let step = match key {
            bz_win::KEY_LEFT => (-1.0, 0.0),
            bz_win::KEY_RIGHT => (1.0, 0.0),
            bz_win::KEY_UP => (0.0, -1.0),
            bz_win::KEY_DOWN => (0.0, 1.0),
            _ => (0.0, 0.0),
        };
        if step != (0.0, 0.0) {
            if self.b.sel.is_empty() {
                return None;
            }
            self.change = Affine::translate(step);
            return Some(self.apply_change().err().unwrap_or_default());
        }
        let c = char::from_u32(key)?;
        if self.typing {
            match c {
                '\u{8}' | '\u{7f}' => drop(self.text.pop()),
                '\u{1b}' => (self.typing, self.tool) = (false, Tool::Select),
                c if !c.is_control() && self.text.chars().count() < 60 => self.text.push(c),
                _ => return None,
            }
            return Some(self.text.clone());
        }
        let a = match c {
            '1' => Act::Show(Show::Design),
            '2' => Act::Show(Show::Result),
            '3' => Act::Show(Show::Work),
            '4' => Act::Show(Show::Sheets),
            'v' => Act::Tool(Tool::Select),
            'n' => Act::Tool(Tool::Nodes),
            'm' => Act::Tool(Tool::Rect),
            'l' => Act::Tool(Tool::Ellipse),
            'p' => Act::Tool(Tool::Pen),
            'b' => Act::Tool(Tool::Pencil),
            'k' => Act::Tool(Tool::Knife),
            't' => Act::Tool(Tool::Text),
            'a' => Act::All,
            'd' => Act::Duplicate,
            'g' => Act::Group,
            'f' => Act::Fit,
            ' ' => Act::Play,
            '+' | '=' => Act::Zoom(1.3),
            '-' => Act::Zoom(1.0 / 1.3),
            '\r' | '\n' => return Some(self.close_pen(false, l)),
            '\u{1b}' => {
                self.pen.clear();
                self.tool = Tool::Select;
                return Some(String::new());
            }
            '\u{7f}' | '\u{8}' => Act::Delete,
            _ => return None,
        };
        Some(self.act(a, l))
    }

    fn tick(&mut self) -> bool {
        if !self.play {
            return false;
        }
        let cut = self.b.work().map_or(0.0, |w| w.cut_mm);
        // the whole job in about twenty seconds
        self.at += (cut / 400.0).max(2.0);
        if self.at >= cut {
            (self.at, self.play) = (cut, false);
        }
        true
    }

    fn busy(&self) -> bool {
        self.play
    }

    fn shown(&mut self, ms: u64) {
        self.ms = ms;
    }

    fn option(&mut self, name: &str, value: &str, l: Lang) {
        match name {
            "start" => {
                self.act(Act::Start(SAMPLES.iter().map(|s| s.0).chain(TEMPLATES.iter().map(|t| t.0)).find(|s| *s == value).unwrap_or("blank")), l);
            }
            "show" => {
                if let Some(s) = SHOWS.iter().find(|s| s.1 == value) {
                    self.act(Act::Show(s.0), l);
                }
            }
            "section" => self.section = SECTIONS.iter().find(|s| s.1 == value).map_or(Section::Object, |s| s.0),
            // select by number (1 = the first shape), or all
            "pick" => {
                if value == "all" {
                    self.act(Act::All, l);
                } else {
                    let ids: Vec<u64> = value.split(',').filter_map(|v| v.parse::<usize>().ok()).filter_map(|i| self.b.doc().shapes.get(i.saturating_sub(1)).map(|s| s.id)).collect();
                    self.b.sel = ids;
                }
            }
            "maker" => {
                if let Some(i) = MAKERS.iter().position(|m| m.id == value) {
                    self.act(Act::Maker(i), l);
                }
            }
            "make" => {
                self.option("maker", value, l);
                self.make(l);
            }
            "at" => {
                let cut = self.b.work().map_or(0.0, |w| w.cut_mm);
                self.at = cut * value.parse::<f64>().unwrap_or(1.0);
            }
            "tool" => {
                if let Some(t) = TOOLS.iter().find(|t| t.2.eq_ignore_ascii_case(value)) {
                    self.act(Act::Tool(t.0), l);
                }
            }
            "sheet" => drop(self.act(Act::Sheet(value.parse().unwrap_or(0).min(SHEETS.len() - 1)), l)),
            "text" => self.text = value.into(),
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path).to_string();
        let bytes = std::fs::read(path).map_err(|e| e.to_string())?;
        self.b.open(&name, &bytes)?;
        (self.fit, self.show, self.tool) = (true, Show::Design, Tool::Select);
        self.work_changed();
        if let Some(i) = self.b.doc().images.first().map(|i| i.id) {
            self.b.sel = vec![i];
            return Ok(format!("{name}: {}", l.t("klik Lacak jadi garis", "click Trace to lines")));
        }
        Ok(format!("{name}: {} {}", self.b.doc().shapes.len(), l.t("bentuk", "shapes")))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.b.export(ext)
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}

impl StencilCraft {
    /// The shapes that a knife or an eraser works on.
    fn targets(&self) -> Vec<u64> {
        if self.b.sel.is_empty() { self.b.doc().shapes.iter().filter(|s| !s.hidden && !s.locked).map(|s| s.id).collect() } else { self.b.sel.clone() }
    }

    /// Frames, handles and lines that follow the pointer.
    fn draw_aids(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let v = self.view;
        let accent = ui.pal.accent;
        let line = |ui: &mut Ui<'_, Act>, a: Point, b: Point, w: f64, c: [u8; 3]| ui.line(on_screen(&v, a), on_screen(&v, b), w, c, area);
        if self.tool == Tool::Nodes {
            let path = match &self.grab {
                Some(Grab::Node { path, .. }) => Some(path.clone()),
                _ => self.b.sel.first().and_then(|id| self.b.doc().get_shape(*id)).map(|s| s.path.clone()),
            };
            for (_, p) in path.iter().flat_map(|p| bench::nodes(p)).take(800) {
                let (x, y) = on_screen(&v, p);
                ui.handle(x, y, accent, area);
            }
        } else if let Some(b) = self.b.bounds() {
            let c = handles(b).map(|p| self.change * p);
            for i in 0..4 {
                line(ui, c[i * 2], c[(i * 2 + 2) % 8], 1.0, accent);
            }
            if self.tool == Tool::Select {
                let top = self.change * Point::new(b.center().x, b.y0 - 18.0 / v.scale());
                line(ui, c[1], top, 1.0, accent);
                let (x, y) = on_screen(&v, top);
                ui.dot(x, y, 5.0, accent, area);
                for p in c {
                    let (x, y) = on_screen(&v, p);
                    ui.handle(x, y, accent, area);
                }
            }
            if self.change != Affine::IDENTITY {
                let s = Box2::from_points(c[0], c[4]);
                let (x, y) = on_screen(&v, Point::new(c[4].x, c[4].y));
                let ink = ui.pal.ink;
                ui.text(2, &format!("{:.1} x {:.1}", s.width(), s.height()), 10.0, x as i32 + 8, y as i32 + ui.px(16.0), 140, ink);
            }
        }
        match &self.grab {
            Some(Grab::Frame(a)) => {
                let c = handles(Box2::from_points(*a, self.pointer));
                (0..4).for_each(|i| line(ui, c[i * 2], c[(i * 2 + 2) % 8], 1.0, accent));
            }
            Some(Grab::Drag(a)) => {
                let to = self.snapped(self.pointer);
                if matches!(self.tool, Tool::Knife | Tool::Line) {
                    line(ui, *a, to, 2.0, accent);
                } else {
                    let c = handles(Box2::from_points(*a, to));
                    (0..4).for_each(|i| line(ui, c[i * 2], c[(i * 2 + 2) % 8], 1.4, accent));
                }
            }
            Some(Grab::Stroke(points)) => {
                let w = if self.tool == Tool::Eraser { 14.0 } else { 2.0 };
                points.windows(2).for_each(|p| line(ui, p[0], p[1], w, accent));
            }
            _ => {}
        }
        if !self.pen.is_empty() {
            self.pen.windows(2).for_each(|p| line(ui, p[0], p[1], 1.6, accent));
            line(ui, self.pen[self.pen.len() - 1], self.snapped(self.pointer), 1.0, accent);
            for p in self.pen.clone() {
                let (x, y) = on_screen(&v, p);
                ui.handle(x, y, accent, area);
            }
        }
    }
}
