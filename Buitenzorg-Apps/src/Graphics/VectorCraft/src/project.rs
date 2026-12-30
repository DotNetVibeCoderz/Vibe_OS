//! VectorCraft document: a genuine `vectorcraft-doc` illustration built in code — the "Bogor, Kota
//! Hujan" poster (Bézier mountains, fern fronds, a Rafflesia bloom, type on a path, a Kawung band cut
//! with `craft-pathops`) beside a Pathfinder & Pen lab artboard. Rendered by `vectorcraft-render`
//! (Vello CPU), read and written by `vectorcraft-svg` and `vectorcraft-pdf`.

use craft_geom::shapes;
use craft_geom::{Affine, Anchor, BezPath, FillRule, PathData, Point, Rect, SubPath, Vec2};
use craft_pathops::{PathfinderOp, Shape, pathfinder};
use vectorcraft_color::{Color, Gradient, GradientGeom, GradientKind, GradientPaint, GradientStop, Paint};
use vectorcraft_doc::appearance::{Appearance, Dash, LineCap, LineJoin, WidthProfile};
use vectorcraft_doc::text::{CharStyle, Justify, TextKind, TextObject};
use vectorcraft_doc::{Artboard, Document, Node, NodeId, NodeKind};
use vectorcraft_render::{RenderOptions, Renderer};
use vectorcraft_text::FontDb;

const FONT_REG: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-Regular.ttf");
const FONT_BOLD: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-SemiBold.ttf");

/// The poster artboard and the lab artboard, in document points.
pub const POSTER: Rect = Rect::new(0.0, 0.0, 540.0, 720.0);
pub const LAB: Rect = Rect::new(580.0, 0.0, 1340.0, 720.0);

/// Add the bundled OFL Inter faces to the text engine; returns how many faces were added.
pub fn register_fonts() -> usize {
    static ADDED: std::sync::OnceLock<usize> = std::sync::OnceLock::new();
    *ADDED.get_or_init(|| {
        let db = FontDb::global();
        db.add_font(FONT_REG.to_vec()) + db.add_font(FONT_BOLD.to_vec())
    })
}

pub fn hex(v: u32) -> Color {
    Color::rgb8((v >> 16) as u8, (v >> 8) as u8, v as u8)
}

pub fn solid(v: u32) -> Paint {
    Paint::solid(hex(v))
}

fn gradient(kind: GradientKind, start: (f64, f64), end: (f64, f64), stops: &[(f32, u32)]) -> Paint {
    let stops = stops.iter().map(|&(o, c)| GradientStop::new(o, hex(c))).collect();
    let mut g = GradientPaint::new(Gradient::new(kind, stops));
    g.geom = Some(GradientGeom { start: start.into(), end: end.into(), aspect: 1.0, focal: None });
    Paint::Gradient(Box::new(g))
}

/// A gradient of `kind` from `a` to `b` fitted to `r`, as the ribbon's gradient buttons apply it.
pub fn fitted_gradient(kind: GradientKind, r: Rect, a: Color, b: Color) -> Paint {
    let c = r.center();
    let (start, end) = match kind {
        GradientKind::Linear => (Point::new(r.x0, r.y0), Point::new(r.x1, r.y1)),
        _ => (c, Point::new(c.x + r.width().max(r.height()) / 2.0, c.y)),
    };
    let mut g = GradientPaint::new(Gradient::new(kind, vec![GradientStop::new(0.0, a), GradientStop::new(1.0, b)]));
    g.geom = Some(GradientGeom { start, end, aspect: 1.0, focal: None });
    Paint::Gradient(Box::new(g))
}

/// A path from SVG path data moved to `at`.
fn svg_path(d: &str, at: (f64, f64)) -> PathData {
    let bp = BezPath::from_svg(d).unwrap_or_default();
    PathData::from_bezpath(&bp).transformed(Affine::translate(at))
}

pub fn circle(cx: f64, cy: f64, r: f64) -> PathData {
    shapes::ellipse(Rect::new(cx - r, cy - r, cx + r, cy + r))
}

/// The Bézier leaf the lab combines with a circle.
pub fn leaf(cx: f64, cy: f64, s: f64) -> PathData {
    svg_path("M0,-50 C34,-34 44,10 0,50 C-44,10 -34,-34 0,-50 Z", (0.0, 0.0)).transformed(Affine::translate((cx, cy)) * Affine::scale(s))
}

/// Combine `paths` (back to front) with a Pathfinder operation.
pub fn combine(op: PathfinderOp, paths: &[PathData]) -> Vec<PathData> {
    let shapes: Vec<Shape> = paths.iter().enumerate().map(|(i, p)| Shape::new(p.clone(), FillRule::NonZero, i as u64)).collect();
    pathfinder(op, &shapes).into_iter().map(|s| s.path).filter(|p| !p.is_empty()).collect()
}

/// A smooth pen path through `points`.
pub fn pen_path(points: &[Point], closed: bool) -> PathData {
    let mut anchors: Vec<Anchor> = points.iter().map(|&p| Anchor::corner(p)).collect();
    let n = points.len();
    for i in 0..n {
        let prev = if i > 0 { Some(points[i - 1]) } else if closed { Some(points[n - 1]) } else { None };
        let next = if i + 1 < n { Some(points[i + 1]) } else if closed { Some(points[0]) } else { None };
        if prev.is_some() && next.is_some() {
            anchors[i].smooth_between(prev, next);
        }
    }
    PathData::single(SubPath::new(anchors, closed))
}

/// Small scene builder that appends objects to one layer.
pub struct Art<'a> {
    pub doc: &'a mut Document,
    pub layer: NodeId,
}

impl Art<'_> {
    pub fn push(&mut self, node: Node) -> NodeId {
        let id = node.id;
        let at = self.doc.children(Some(self.layer)).map_or(0, Vec::len);
        self.doc.insert(Some(self.layer), at, node).unwrap_or(id)
    }

    pub fn path(&mut self, name: &str, path: PathData, fill: Paint, stroke: Paint, width: f64) -> NodeId {
        let id = self.doc.alloc_id();
        let mut n = Node::path(id, path, Appearance::basic(fill, stroke, width));
        n.name = Some(name.into());
        self.push(n)
    }

    pub fn fill(&mut self, name: &str, path: PathData, fill: Paint) -> NodeId {
        self.path(name, path, fill, Paint::None, 0.0)
    }

    /// A stroked open curve with round caps and, when `taper` is set, a width profile that thins to its ends.
    pub fn stroke(&mut self, name: &str, path: PathData, color: u32, width: f64, taper: bool) -> NodeId {
        let id = self.path(name, path, Paint::None, solid(color), width);
        self.edit_stroke(id, |s| {
            s.cap = LineCap::Round;
            s.join = LineJoin::Round;
            if taper {
                s.profile = Some(WidthProfile { points: vec![(0.0, 0.1, 0.1), (0.45, 1.0, 1.0), (1.0, 0.1, 0.1)] });
            }
        });
        id
    }

    pub fn edit_stroke(&mut self, id: NodeId, f: impl FnOnce(&mut vectorcraft_doc::appearance::StrokeLayer)) {
        if let Some(n) = self.doc.node_mut(id) {
            let mut a = (*n.appearance).clone();
            if let Some(s) = a.stroke_mut() {
                f(s);
            }
            n.appearance = a.into();
        }
    }

    pub fn opacity(&mut self, id: NodeId, o: f32) {
        if let Some(n) = self.doc.node_mut(id) {
            n.opacity = o;
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub fn text(&mut self, name: &str, s: &str, x: f64, y: f64, size: f64, bold: bool, color: u32, tracking: f64) -> NodeId {
        let id = self.doc.alloc_id();
        let t = TextObject::point(Point::new(x, y), s, char_style(size, bold, color, tracking));
        let mut n = Node::new(id, NodeKind::Text(Box::new(t)));
        n.name = Some(name.into());
        self.push(n)
    }
}

pub fn char_style(size: f64, bold: bool, color: u32, tracking: f64) -> CharStyle {
    CharStyle {
        font_family: "Inter".into(),
        font_style: if bold { "SemiBold" } else { "Regular" }.into(),
        size,
        tracking,
        fill: solid(color),
        ..CharStyle::default()
    }
}

/// Ids the UI drives.
#[derive(Clone, Debug)]
pub struct ArtIds {
    pub lab_layer: NodeId,
    pub shape_a: NodeId,
    pub shape_b: NodeId,
    pub pen: NodeId,
    pub bloom: NodeId,
    pub title: NodeId,
}

fn frond(art: &mut Art<'_>, base: (f64, f64), angle: f64, scale: f64, colors: [u32; 2]) {
    let place = Affine::translate(base) * Affine::rotate(angle) * Affine::scale(scale);
    let leaflet = svg_path("M0,0 C9,-14 8,-46 0,-66 C-8,-46 -9,-14 0,0 Z", (0.0, 0.0));
    for i in 0..11 {
        let t = i as f64 / 10.0;
        let at = Point::new(26.0 * t * t, -210.0 * t);
        for (side, col) in [(-1.0, colors[0]), (1.0, colors[1])] {
            let a = side * (1.15 - 0.75 * t);
            let s = 1.0 - 0.45 * t;
            let p = leaflet.transformed(place * Affine::translate(at.to_vec2()) * Affine::rotate(a) * Affine::scale(s));
            art.fill("Leaflet", p, solid(col));
        }
    }
    let stem = svg_path("M0,0 C2,-70 10,-150 27,-214", (0.0, 0.0)).transformed(place);
    art.stroke("Stem", stem, 0x0B3B2E, 3.2 * scale, true);
}

/// Build the two-artboard illustration.
pub fn build_art(id_lang: bool) -> (Document, ArtIds) {
    register_fonts();
    let t = |id: &'static str, en: &'static str| if id_lang { id } else { en };
    let mut doc = Document::new(POSTER.width(), POSTER.height());
    doc.title = t("Bogor Kota Hujan", "Bogor, City of Rain").into();
    let lab_board = Artboard { id: 2, name: t("Lab Pathfinder", "Pathfinder Lab").into(), rect: LAB, ..doc.artboards[0].clone() };
    doc.artboards[0].name = t("Poster Bogor", "Bogor Poster").into();
    doc.artboards.push(lab_board);
    let sky = doc.default_layer().unwrap_or(NodeId(1));
    if let Some(n) = doc.node_mut(sky) {
        n.name = Some(t("Langit", "Sky").into());
    }
    let hills = doc.add_layer(Some(t("Gunung", "Mountains")));
    let garden = doc.add_layer(Some(t("Kebun Raya", "Garden")));
    let typo = doc.add_layer(Some(t("Tipografi & Kawung", "Type & Kawung")));
    let lab = doc.add_layer(Some(t("Lab Pathfinder", "Pathfinder Lab")));

    // ── Sky ──
    let mut a = Art { doc: &mut doc, layer: sky };
    a.fill(
        t("Gradasi langit", "Sky gradient"),
        shapes::rectangle(POSTER),
        gradient(GradientKind::Linear, (270.0, 0.0), (270.0, 470.0), &[(0.0, 0x1B1F4B), (0.42, 0x7A2E6B), (0.72, 0xE8604C), (1.0, 0xFDBA5B)]),
    );
    let halo = a.fill(t("Halo matahari", "Sun halo"), circle(392.0, 232.0, 96.0), solid(0xFFD98A));
    a.opacity(halo, 0.28);
    a.fill(t("Matahari", "Sun"), circle(392.0, 232.0, 62.0), gradient(GradientKind::Radial, (380.0, 218.0), (456.0, 218.0), &[(0.0, 0xFFF6D6), (1.0, 0xFFC44D)]));
    for (cx, cy, s) in [(118.0, 196.0, 1.0), (452.0, 168.0, 0.72)] {
        let puff = [
            shapes::ellipse(Rect::new(cx - 62.0 * s, cy - 9.0 * s, cx + 62.0 * s, cy + 15.0 * s)),
            circle(cx - 24.0 * s, cy - 6.0 * s, 20.0 * s),
            circle(cx + 10.0 * s, cy - 13.0 * s, 26.0 * s),
        ];
        for p in combine(PathfinderOp::Unite, &puff) {
            let id = a.fill(t("Awan (Unite)", "Cloud (Unite)"), p, solid(0xFFE7D1));
            a.opacity(id, 0.55);
        }
    }

    // ── Mountains ──
    let mut a = Art { doc: &mut doc, layer: hills };
    a.fill(
        "Gunung Gede",
        svg_path("M0,372 C70,340 112,300 160,276 C186,262 206,276 232,300 C270,334 300,318 340,288 C376,262 410,282 446,312 C486,344 514,352 540,358 L540,520 L0,520 Z", (0.0, 0.0)),
        gradient(GradientKind::Linear, (270.0, 262.0), (270.0, 470.0), &[(0.0, 0x8A3C74), (1.0, 0xD9695F)]),
    );
    a.fill(
        "Gunung Salak",
        svg_path("M0,440 C52,410 88,356 128,312 C146,292 158,300 172,318 C186,336 198,330 212,306 C228,280 240,272 256,292 C300,346 352,402 420,424 C466,438 510,436 540,430 L540,560 L0,560 Z", (0.0, 0.0)),
        gradient(GradientKind::Linear, (200.0, 280.0), (240.0, 520.0), &[(0.0, 0x3E2A66), (1.0, 0x7C3A6E)]),
    );
    a.fill(
        t("Lereng terang", "Lit slope"),
        svg_path("M212,306 C228,280 240,272 256,292 C300,346 352,402 420,424 C350,420 292,392 262,360 C244,340 228,322 212,306 Z", (0.0, 0.0)),
        solid(0x9A4C7C),
    );
    let mist = a.fill(t("Kabut", "Mist"), shapes::ellipse(Rect::new(-60.0, 404.0, 430.0, 452.0)), solid(0xFFD3B0));
    a.opacity(mist, 0.30);

    // ── Garden ──
    let mut a = Art { doc: &mut doc, layer: garden };
    a.fill(
        t("Bukit teh", "Tea hill"),
        svg_path("M0,486 C96,436 204,440 300,470 C396,498 476,474 540,448 L540,720 L0,720 Z", (0.0, 0.0)),
        gradient(GradientKind::Linear, (270.0, 440.0), (270.0, 680.0), &[(0.0, 0x2F8F5B), (1.0, 0x0C4A3A)]),
    );
    for i in 0..6 {
        let y = i as f64 * 25.0;
        let row = svg_path("M-6,510 C96,462 204,466 300,494 C396,520 476,500 546,474", (0.0, y));
        let id = a.stroke(t("Baris teh", "Tea row"), row, 0x7FD08A, 4.0, true);
        a.opacity(id, 0.55 - 0.07 * i as f32);
    }
    frond(&mut a, (40.0, 690.0), 0.10, 0.98, [0x0E6B4C, 0x1B8F62]);
    frond(&mut a, (4.0, 640.0), 0.62, 0.80, [0x0A5A41, 0x167A55]);
    frond(&mut a, (500.0, 690.0), -0.30, 0.98, [0x1B8F62, 0x0E6B4C]);
    frond(&mut a, (540.0, 640.0), -0.80, 0.80, [0x167A55, 0x0A5A41]);

    let (bx, by) = (270.0, 566.0);
    let petal = svg_path("M0,-18 C-66,-26 -76,-98 -26,-114 C-10,-120 10,-120 26,-114 C76,-98 66,-26 0,-18 Z", (0.0, 0.0));
    let mut bloom = NodeId(0);
    for k in 0..5 {
        let place = Affine::translate((bx, by)) * Affine::rotate(k as f64 * std::f64::consts::TAU / 5.0 + 0.63);
        bloom = a.path(
            &format!("{} {}", t("Kelopak", "Petal"), k + 1),
            petal.transformed(place),
            gradient(GradientKind::Radial, (bx, by), (bx + 122.0, by), &[(0.0, 0x7F1D1D), (0.55, 0xDC2626), (1.0, 0xF2583E)]),
            solid(0x6B1212),
            2.0,
        );
        for (x, y, r) in [(-26.0, -62.0, 7.0), (22.0, -54.0, 6.0), (0.0, -88.0, 8.0), (38.0, -86.0, 5.0), (-42.0, -90.0, 4.6), (-4.0, -44.0, 4.0)] {
            a.fill(t("Bercak", "Spot"), circle(x, y, r).transformed(place), solid(0xFFC9B0));
        }
    }
    a.path(t("Mahkota", "Corona"), circle(bx, by, 45.0), gradient(GradientKind::Radial, (bx, by), (bx + 45.0, by), &[(0.0, 0x7F1D1D), (1.0, 0xF97345)]), solid(0x6B1212), 2.0);
    a.fill(t("Rongga", "Cavity"), circle(bx, by, 30.0), gradient(GradientKind::Radial, (bx, by), (bx + 30.0, by), &[(0.0, 0x1F0606), (1.0, 0x6B1212)]));
    for k in 0..10 {
        let ang = k as f64 * std::f64::consts::TAU / 10.0;
        a.fill(t("Tonjolan", "Process"), circle(bx + 17.0 * ang.cos(), by + 17.0 * ang.sin(), 3.2), solid(0xFFB07A));
    }

    // ── Type & Kawung band ──
    let mut a = Art { doc: &mut doc, layer: typo };
    let title = a.text(t("Judul", "Title"), "BOGOR", 34.0, 112.0, 96.0, true, 0xFFF4E0, -20.0);
    a.text(t("Subjudul", "Subtitle"), t("KOTA HUJAN · KEBUN RAYA SEJAK 1817", "CITY OF RAIN · BOTANIC GARDEN SINCE 1817"), 40.0, 142.0, 15.0, true, 0xFFD39A, 90.0);
    let mut arc = BezPath::new();
    let rad = 150.0;
    let (s, e) = (-2.83_f64, -0.31_f64);
    arc.move_to((bx + rad * s.cos(), by + rad * s.sin()));
    for i in 0..4 {
        let (p, q) = (s + (e - s) * i as f64 / 4.0, s + (e - s) * (i + 1) as f64 / 4.0);
        let k = 4.0 / 3.0 * ((q - p) / 4.0).tan() * rad;
        arc.curve_to(
            (bx + rad * p.cos() - k * p.sin(), by + rad * p.sin() + k * p.cos()),
            (bx + rad * q.cos() + k * q.sin(), by + rad * q.sin() - k * q.cos()),
            (bx + rad * q.cos(), by + rad * q.sin()),
        );
    }
    let id = a.doc.alloc_id();
    let mut on_path = TextObject::point(Point::ZERO, t("RAFFLESIA · PUSPA LANGKA", "RAFFLESIA · RARE BLOOM"), char_style(18.5, true, 0xFFF4E0, 120.0));
    on_path.kind = TextKind::OnPath { path: PathData::from_bezpath(&arc), start: 0.0, end: None };
    on_path.para.justify = Justify::Center;
    let mut n = Node::new(id, NodeKind::Text(Box::new(on_path)));
    n.name = Some(t("Teks pada lintasan", "Type on a path").into());
    a.push(n);

    a.fill(t("Pita batik", "Batik band"), shapes::rectangle(Rect::new(0.0, 666.0, 540.0, 720.0)), solid(0x23160F));
    let lens = combine(PathfinderOp::Intersect, &[circle(0.0, -13.0, 21.0), circle(0.0, 13.0, 21.0)]);
    for i in 0..10 {
        let c = Vec2::new(27.0 + i as f64 * 54.0, 693.0);
        for k in 0..4 {
            let q = Affine::translate(c) * Affine::rotate(k as f64 * std::f64::consts::FRAC_PI_2 + std::f64::consts::FRAC_PI_4) * Affine::translate((18.0, 0.0));
            for l in &lens {
                a.path("Kawung (Intersect)", l.transformed(q), solid(0xE9B862), solid(0x8A5A22), 1.2);
            }
        }
        a.fill("Kawung", circle(c.x, c.y, 3.0), solid(0xFFF4E0));
    }

    // ── Lab artboard ──
    let mut a = Art { doc: &mut doc, layer: lab };
    let x0 = LAB.x0;
    let card = |a: &mut Art<'_>, name: &str, r: Rect| {
        a.path(name, shapes::rounded_rectangle(r, 14.0), solid(0xFFFFFF), solid(0xE7DAC3), 1.5);
    };
    let paper = a.fill(t("Kertas", "Paper"), shapes::rectangle(LAB), solid(0xFFF9EE));
    if let Some(n) = a.doc.node_mut(paper) {
        n.locked = true;
    }
    a.text(t("Judul lab", "Lab title"), "Pathfinder & Bézier Lab", x0 + 36.0, 54.0, 30.0, true, 0x2B1B12, -10.0);
    a.text(t("Keterangan", "Caption"), t("Operasi boolean dihitung langsung oleh craft-pathops", "Boolean operations computed live by craft-pathops"), x0 + 36.0, 78.0, 14.0, false, 0x8A6A4A, 0.0);
    for (i, (label, op)) in [("Unite", PathfinderOp::Unite), ("Minus Front", PathfinderOp::MinusFront), ("Intersect", PathfinderOp::Intersect), ("Exclude", PathfinderOp::Exclude)].into_iter().enumerate() {
        let cx = x0 + 36.0 + i as f64 * 174.0;
        card(&mut a, label, Rect::new(cx, 98.0, cx + 162.0, 266.0));
        let (px, py) = (cx + 81.0, 170.0);
        for p in combine(op, &[circle(px - 18.0, py, 42.0), leaf(px + 20.0, py, 1.05)]) {
            a.path(label, p, gradient(GradientKind::Linear, (px - 60.0, py - 50.0), (px + 60.0, py + 50.0), &[(0.0, 0xF59E0B), (1.0, 0xEC4899)]), solid(0x7C2D12), 2.0);
        }
        a.text(label, label, cx + 16.0, 250.0, 14.0, true, 0x2B1B12, 0.0);
    }

    card(&mut a, t("Kartu area kerja", "Workspace card"), Rect::new(x0 + 36.0, 286.0, x0 + 372.0, 496.0));
    a.text(t("Label area kerja", "Workspace label"), t("Area Kerja: A + B", "Workspace: A + B"), x0 + 52.0, 480.0, 14.0, true, 0x2B1B12, 0.0);
    let shape_a = a.path(t("Lingkaran A", "Circle A"), circle(x0 + 172.0, 376.0, 64.0), solid(0xF59E0B), solid(0x7C2D12), 2.0);
    let shape_b = a.path(t("Bintang B", "Star B"), shapes::star(Point::new(x0 + 240.0, 380.0), 72.0, 40.0, 6, 0.0), solid(0xEC4899), solid(0x7C2D12), 2.0);

    card(&mut a, t("Kartu pena", "Pen card"), Rect::new(x0 + 388.0, 286.0, x0 + 724.0, 496.0));
    a.text(t("Label pena", "Pen label"), t("Pena Bézier + Profil Lebar", "Bézier Pen + Width Profile"), x0 + 404.0, 480.0, 14.0, true, 0x2B1B12, 0.0);
    let pts = [(412.0, 420.0), (466.0, 330.0), (520.0, 418.0), (578.0, 326.0), (636.0, 412.0), (698.0, 340.0)].map(|(x, y)| Point::new(x0 + x, y));
    let pen = a.stroke(t("Kurva pena", "Pen curve"), pen_path(&pts, false), 0x0F766E, 13.0, true);

    card(&mut a, t("Kartu gradasi", "Gradient card"), Rect::new(x0 + 36.0, 516.0, x0 + 372.0, 690.0));
    for (i, (label, kind)) in [("Linear", GradientKind::Linear), ("Radial", GradientKind::Radial), ("Conic", GradientKind::Conic)].into_iter().enumerate() {
        let c = Point::new(x0 + 92.0 + i as f64 * 112.0, 588.0);
        let (s, e) = if kind == GradientKind::Linear { ((c.x - 42.0, c.y - 42.0), (c.x + 42.0, c.y + 42.0)) } else { ((c.x, c.y), (c.x + 46.0, c.y)) };
        let shape = match i {
            0 => shapes::polygon(c, 46.0, 6, 0.0),
            1 => circle(c.x, c.y, 43.0),
            _ => shapes::star(c, 48.0, 34.0, 10, 0.0),
        };
        a.fill(label, shape, gradient(kind, s, e, &[(0.0, 0xFDE68A), (0.5, 0xF97316), (1.0, 0xBE185D)]));
        a.text(label, label, c.x - 22.0, 668.0, 13.0, true, 0x2B1B12, 0.0);
    }

    card(&mut a, t("Kartu garis", "Stroke card"), Rect::new(x0 + 388.0, 516.0, x0 + 724.0, 690.0));
    let dashed = a.stroke(t("Garis putus", "Dashed line"), svg_path("M412,560 C470,528 530,592 600,556", (x0, 0.0)), 0xBE185D, 5.0, false);
    a.edit_stroke(dashed, |s| s.dash = Some(Dash { pattern: vec![14.0, 10.0], offset: 0.0, align_corners: false }));
    let dotted = a.stroke(t("Garis titik", "Dotted line"), svg_path("M412,598 C470,566 530,630 600,594", (x0, 0.0)), 0xF59E0B, 7.0, false);
    a.edit_stroke(dotted, |s| s.dash = Some(Dash { pattern: vec![0.1, 13.0], offset: 0.0, align_corners: false }));
    a.stroke("Spiral", shapes::spiral(Point::new(x0 + 662.0, 582.0), 44.0, 80.0, 12, true), 0x0F766E, 4.0, false);
    a.text(t("Label garis", "Stroke label"), t("Putus · Titik · Spiral", "Dash · Dot · Spiral"), x0 + 404.0, 668.0, 13.0, true, 0x2B1B12, 0.0);

    (doc, ArtIds { lab_layer: lab, shape_a, shape_b, pen, bloom, title })
}

/// Bounds of an object in document points; type is measured from its laid-out ink.
pub fn bounds(n: &Node) -> Option<Rect> {
    if let NodeKind::Text(t) = &n.kind {
        let laid = vectorcraft_text::layout(FontDb::global(), t);
        return laid.ink_bounds().map(|b| t.xf.transform_rect_bbox(b)).or_else(|| n.geometric_bounds());
    }
    n.geometric_bounds()
}

/// Render the document through `view` (document points → pixels) over an opaque `background`.
pub fn render_view(r: &mut Renderer, doc: &Document, w: u32, h: u32, view: Affine, outline: bool, background: [u8; 3]) -> Vec<u8> {
    let [cr, cg, cb] = background;
    let opts = RenderOptions { outline, background: Some([cr, cg, cb, 255]), artboards: true, ..RenderOptions::default() };
    r.threads = 0;
    r.render(doc, w, h, view, &opts).pixels
}

pub fn export_svg(doc: &Document, board: usize) -> String {
    vectorcraft_svg::export(doc, &vectorcraft_svg::ExportOptions { artboard: Some(board), outline_text: true, ..Default::default() })
}

pub fn export_pdf(doc: &Document, boards: Vec<usize>) -> Result<Vec<u8>, String> {
    let opts = vectorcraft_pdf::PdfOptions { artboards: Some(boards), ..Default::default() };
    vectorcraft_pdf::export(doc, &opts).map_err(|e| e.to_string())
}

pub fn export_png(r: &mut Renderer, doc: &Document, board: usize, scale: f64) -> Result<Vec<u8>, String> {
    let rect = doc.artboards.get(board).ok_or("no artboard")?.rect;
    r.threads = 0;
    let img = r.render_region(doc, rect, scale, true);
    let mut out = Vec::new();
    let enc = image::codecs::png::PngEncoder::new(&mut out);
    image::ImageEncoder::write_image(enc, &img.to_straight(), img.width, img.height, image::ExtendedColorType::Rgba8).map_err(|e| e.to_string())?;
    Ok(out)
}

/// Open an SVG or PDF file as a document.
pub fn open_bytes(name: &str, bytes: &[u8]) -> Result<Document, String> {
    if bytes.starts_with(b"%PDF-") {
        return vectorcraft_pdf::import(bytes).map_err(|e| e.to_string());
    }
    let text = std::str::from_utf8(bytes).map_err(|_| format!("{name}: not an SVG or PDF file"))?;
    vectorcraft_svg::import(text).map_err(|e| e.to_string())
}
