//! The document on the bench: the engine's commands, the samples and the files.

use kurbo::{Affine, BezPath, Circle, Ellipse, Point, Rect, RoundedRect, Shape as _, Vec2};
use serde_json::{Value, json};
use stencilcraft_doc::{CutStyle, Document, GroupChild, OperationKind};
use stencilcraft_engine::{Command, Engine};
use stencilcraft_gcode::{GcodeSettings, preview};
use stencilcraft_import as import;
use stencilcraft_kerf::OffsetOptions;
use stencilcraft_tiling::{SheetOptions, TileScope};

/// Samples: id, Indonesian, English.
pub const SAMPLES: [(&str, &str, &str); 7] = [
    ("kawung", "Batik kawung", "Kawung batik"),
    ("letters", "Huruf stensil", "Stencil letters"),
    ("keychain", "Gantungan kunci", "Keychain"),
    ("puzzle", "Puzzle hati", "Heart puzzle"),
    ("botanical", "Botani", "Botanical"),
    ("rosette", "Roset", "Rosette"),
    ("herbs", "Label herbal", "Herbs label"),
];

pub const SHEET_GAP: f64 = 10.0;

/// The way of the tool: passes in the order of the machine.
pub struct Work {
    /// The near left corner, where the machine starts.
    pub home: Point,
    pub strokes: Vec<Stroke>,
    pub cut_mm: f64,
    pub travel_mm: f64,
    pub minutes: f64,
    pub lines: usize,
}

pub struct Stroke {
    pub kind: usize,
    pub points: Vec<Point>,
    /// Millimetres of cutting before this stroke.
    pub from: f64,
    pub length: f64,
}

/// Letters for the text tool (all SIL OFL); the engine ships none of its own.
fn fonts() {
    static ONCE: std::sync::Once = std::sync::Once::new();
    ONCE.call_once(|| {
        let db = vectorcraft_text::FontDb::global();
        let more: [&[u8]; 3] = [
            include_bytes!("../../../Office/WordCraft/patches/wordcraft-fonts/fonts/SourceSans3-Regular.ttf"),
            include_bytes!("../../../Office/WordCraft/patches/wordcraft-fonts/fonts/SourceSerif4-Regular.ttf"),
            include_bytes!("../../../Office/WordCraft/patches/wordcraft-fonts/fonts/SourceSerif4-Bold.ttf"),
        ];
        for face in craft_bz_fonts::faces().into_iter().chain(more) {
            db.add_font(face.to_vec());
        }
    });
}

pub struct Bench {
    pub e: Engine,
    pub sel: Vec<u64>,
    work: Option<(u64, u64, Work)>,
}

fn ids_in(v: &Value, out: &mut Vec<u64>) {
    match v {
        Value::Object(m) => {
            for (k, v) in m {
                match (k.as_str(), v) {
                    ("id", Value::Number(n)) => out.extend(n.as_u64()),
                    ("ids" | "shape_ids", Value::Array(a)) => out.extend(a.iter().filter_map(Value::as_u64)),
                    _ => ids_in(v, out),
                }
            }
        }
        Value::Array(a) => a.iter().for_each(|v| ids_in(v, out)),
        _ => {}
    }
}

impl Bench {
    pub fn new(doc: Document) -> Self {
        fonts();
        Self { e: Engine::new(doc), sel: Vec::new(), work: None }
    }

    /// One command of the engine; the shapes it made or changed.
    pub fn run(&mut self, id: &str, params: Value) -> Result<Vec<u64>, String> {
        // text goes on a layer that is there; shapes make their own
        if id.starts_with("text.") && self.doc().layers.is_empty() {
            self.run("layer.add", json!({"name": "Layer 1"}))?;
        }
        let c: Command = serde_json::from_value(json!({"command": id, "params": params})).map_err(|e| format!("{id}: {e}"))?;
        let effect = self.e.run(c).map_err(|e| e.to_string())?;
        let mut ids = Vec::new();
        ids_in(&serde_json::to_value(&effect).unwrap_or_default(), &mut ids);
        self.tidy();
        Ok(ids)
    }

    /// Like [`Bench::run`], and what it made is selected.
    pub fn make(&mut self, id: &str, params: Value) -> Result<usize, String> {
        let made = self.run(id, params)?;
        let made: Vec<u64> = made.into_iter().filter(|i| self.e.doc.get_shape(*i).is_some()).collect();
        let n = made.len();
        if n > 0 {
            self.sel = made;
        }
        Ok(n)
    }

    /// Forget selected shapes that are gone.
    pub fn tidy(&mut self) {
        let doc = &self.e.doc;
        self.sel.retain(|id| doc.get_shape(*id).is_some_and(|s| !s.hidden) || doc.images.iter().any(|i| i.id == *id));
    }

    pub fn doc(&self) -> &Document {
        &self.e.doc
    }

    pub fn kind_of(&self, id: u64) -> usize {
        self.doc().operation_of_shape(id).map_or(crate::words::KINDS.len() - 1, |o| crate::words::kind(o.kind))
    }

    pub fn bounds(&self) -> Option<Rect> {
        let shapes = self.sel.iter().filter_map(|id| self.doc().get_shape(*id)).filter_map(|s| s.bounds());
        let images = self.sel.iter().filter_map(|id| self.doc().images.iter().find(|i| i.id == *id)).map(|i| i.bounds());
        shapes.chain(images).reduce(|a, b| a.union(b))
    }

    /// The shape at a point, with everything in its group; topmost first.
    pub fn at(&self, p: Point, reach: f64) -> Vec<u64> {
        let doc = self.doc();
        let near = |path: &BezPath, d: f64| path.segments().any(|s| kurbo::ParamCurveNearest::nearest(&s, p, 0.05).distance_sq < d * d);
        let usable = |s: &&stencilcraft_doc::Shape| !s.hidden && !s.locked && s.bounds().is_some_and(|b| b.inflate(reach, reach).contains(p));
        let hit = doc.shapes.iter().rev().filter(usable).find(|s| near(&s.path, reach)).or_else(|| {
            let mut inside: Vec<_> = doc.shapes.iter().rev().filter(usable).filter(|s| s.path.winding(p) != 0).collect();
            inside.sort_by(|a, b| a.path.area().abs().total_cmp(&b.path.area().abs()));
            inside.into_iter().next()
        });
        match hit {
            Some(s) => match doc.group_chain(GroupChild::Shape(s.id)).last() {
                Some(g) => doc.group_shapes(*g),
                None => vec![s.id],
            },
            None => doc.images.iter().rev().find(|i| i.contains(p)).map(|i| vec![i.id]).unwrap_or_default(),
        }
    }

    pub fn bounds_of_all(&self) -> Rect {
        self.doc().shapes.iter().filter_map(|s| s.bounds()).reduce(|a, b| a.union(b)).unwrap_or_default()
    }

    pub fn inside(&self, r: Rect) -> Vec<u64> {
        let fits = |b: Rect| r.contains(Point::new(b.x0, b.y0)) && r.contains(Point::new(b.x1, b.y1));
        self.doc().shapes.iter().filter(|s| !s.hidden && !s.locked && s.bounds().is_some_and(fits)).map(|s| s.id).collect()
    }

    /// The drawing after the width of the cut is taken into account.
    pub fn compensated(&self) -> Result<Document, String> {
        stencilcraft_kerf::apply_for_export(self.doc(), &OffsetOptions::default()).map(|d| d.into_owned()).map_err(|e| e.to_string())
    }

    /// The job for a laser. In a document y grows downwards and on a GRBL machine, whose zero is the
    /// near left corner, upwards: without turning it over the work would come out mirrored.
    pub fn gcode(&self) -> Result<String, String> {
        let r = stencilcraft_gcode::export_report(&self.compensated()?, &GcodeSettings::default()).map_err(|e| e.to_string())?;
        let h = self.doc().board.height_mm;
        // points have decimals; the plain `Y0` at the end is the way home
        let turned = |word: &str| match word.strip_prefix('Y').filter(|v| v.contains('.')).and_then(|v| v.parse::<f64>().ok()) {
            Some(y) => format!("Y{:.4}", h - y),
            None => word.to_string(),
        };
        let line = |line: &str| {
            let (code, note) = line.split_at(line.find(';').unwrap_or(line.len()));
            code.split(' ').map(turned).collect::<Vec<_>>().join(" ") + note
        };
        Ok(r.text.lines().map(|l| line(l) + "\n").collect())
    }

    /// The way of the tool, read back from the G-code.
    pub fn work(&mut self) -> Result<&Work, String> {
        let key = (self.e.instance_id(), self.e.revision());
        if self.work.as_ref().is_none_or(|w| (w.0, w.1) != key) {
            let text = self.gcode()?;
            let made = preview::parse(&text).map_err(|e| e.to_string())?;
            let h = self.doc().board.height_mm;
            let mut w = Work { home: Point::new(0.0, h), strokes: Vec::new(), cut_mm: 0.0, travel_mm: 0.0, minutes: 0.0, lines: text.lines().count() };
            let mut at = w.home;
            for op in &made.operations {
                let kind = crate::words::KINDS.iter().position(|k| k.0.kind_name() == op.kind).unwrap_or(0);
                let feed = op.feed.unwrap_or(1000.0).max(1.0);
                for path in &op.paths {
                    let mut points: Vec<Point> = path.points.iter().map(|p| Point::new(p.x, h - p.y)).collect();
                    if path.closed
                        && let Some(first) = points.first().copied()
                    {
                        points.push(first);
                    }
                    let Some((first, last)) = points.first().copied().zip(points.last().copied()) else { continue };
                    let length: f64 = points.windows(2).map(|p| p[0].distance(p[1])).sum();
                    w.travel_mm += at.distance(first);
                    w.strokes.push(Stroke { kind, points, from: w.cut_mm, length });
                    w.cut_mm += length;
                    w.minutes += length / feed + at.distance(first) / 6000.0;
                    at = last;
                }
            }
            self.work = Some((key.0, key.1, w));
        }
        self.work.as_ref().map(|w| &w.2).ok_or_else(String::new)
    }

    pub fn sheets(&self, sheet: (f64, f64), marks: bool) -> Result<Vec<Document>, String> {
        let o = SheetOptions { sheet_w: sheet.0, sheet_h: sheet.1, overlap_mm: SHEET_GAP, marks, scope: TileScope::Page };
        stencilcraft_tiling::tile_document_with(&self.compensated()?, &o).map_err(|e| e.to_string())
    }

    pub fn export(&self, ext: &str) -> Result<Vec<u8>, String> {
        let text = |e: &dyn std::fmt::Display| e.to_string();
        match ext {
            "stencilcraft" => self.doc().save_json().map(String::into_bytes).map_err(|e| text(&e)),
            "svg" => stencilcraft_svg::export(&self.compensated()?).map(String::into_bytes).map_err(|e| text(&e)),
            "pdf" => stencilcraft_pdf::export(&self.compensated()?).map_err(|e| text(&e)),
            "gcode" => self.gcode().map(String::into_bytes),
            "png" => import::write_document(self.doc(), "png", 150.0).map_err(|e| text(&e)),
            _ => import::write_document(&self.compensated()?, ext, 150.0).map_err(|e| text(&e)),
        }
    }

    pub fn open(&mut self, name: &str, bytes: &[u8]) -> Result<(), String> {
        let doc = if name.to_ascii_lowercase().ends_with(".stencilcraft") {
            Document::load_json(std::str::from_utf8(bytes).map_err(|e| e.to_string())?).map_err(|e| e.to_string())?
        } else {
            import::import_bytes_with_warnings(bytes, name, &import::ImportOptions::default()).map_err(|e| e.to_string())?.0
        };
        *self = Self::new(doc);
        Ok(())
    }
}

fn ellipse(c: Point, rx: f64, ry: f64, turn: f64) -> BezPath {
    Ellipse::new(c, (rx, ry), turn.to_radians()).to_path(0.01)
}

fn page(w: f64, h: f64, title: &str) -> Bench {
    let mut doc = Document::default();
    (doc.board.width_mm, doc.board.height_mm) = (w, h);
    doc.meta.title = title.into();
    Bench::new(doc)
}

/// Kawung: four seeds around a point, over and over; a stencil for cloth or walls.
fn kawung() -> Result<Bench, String> {
    let mut b = page(300.0, 240.0, "Batik kawung");
    let mut cuts: Vec<(BezPath, CutStyle)> = Vec::new();
    let (cell, cols, rows) = (54.0, 5, 4);
    let start = Point::new((300.0 - cell * (cols - 1) as f64) / 2.0, (240.0 - cell * (rows - 1) as f64) / 2.0);
    for (r, c) in (0..rows).flat_map(|r| (0..cols).map(move |c| (r, c))) {
        let at = start + Vec2::new(c as f64, r as f64) * cell;
        for k in 0..4 {
            let turn = 45.0 + 90.0 * k as f64;
            let way = Vec2::from_angle(turn.to_radians());
            // each seed has a heart that a bridge holds
            let seed = ellipse(at + way * 19.0, 15.5, 8.6, turn);
            cuts.push((seed, CutStyle::Cut));
        }
        cuts.push((ellipse(at, 1.7, 1.7, 0.0), CutStyle::Cut));
        if r + 1 < rows && c + 1 < cols {
            let mid = at + Vec2::new(cell / 2.0, cell / 2.0);
            cuts.push((Affine::rotate_about(std::f64::consts::FRAC_PI_4, mid) * RoundedRect::from_rect(Rect::from_center_size(mid, (7.0, 7.0)), 1.2).to_path(0.01), CutStyle::Cut));
        }
    }
    b.run("shape.add-paths", json!({ "shapes": cuts }))?;
    let edge = RoundedRect::new(6.0, 6.0, 294.0, 234.0, 8.0).to_path(0.01);
    let mut rim = vec![(edge, CutStyle::Cut)];
    for (x, y) in [(14.0, 14.0), (286.0, 14.0), (14.0, 226.0), (286.0, 226.0)] {
        rim.push((Circle::new((x, y), 2.5).to_path(0.01), CutStyle::Cut));
    }
    b.run("shape.add-paths", json!({ "shapes": rim }))?;
    Ok(b)
}

fn letters() -> Result<Bench, String> {
    let mut b = page(260.0, 120.0, "BOGOR");
    b.run("shape.add-rounded-rect", json!({"x": 8, "y": 8, "width": 244, "height": 104, "radius": 10}))?;
    let ids = b.run("text.add", json!({"text": "BOGOR", "font": {"family": "Inter", "style": "SemiBold"}, "size": 170, "x": 130, "y": 82, "alignment": "centre", "letter_spacing": 8}))?;
    let ids = b.run("text.to-outlines", json!({ "ids": ids })).unwrap_or(ids);
    b.run("shapes.bridge", json!({"ids": ids, "width_mm": 4.0, "direction": "vertical"}))?;
    Ok(b)
}

fn keychain() -> Result<Bench, String> {
    let mut b = page(160.0, 100.0, "Gantungan kunci");
    b.run("shape.add-rounded-rect", json!({"x": 20, "y": 25, "width": 120, "height": 50, "radius": 25}))?;
    b.run("shape.add-ellipse", json!({"x": 29, "y": 43.5, "width": 13, "height": 13}))?;
    let ids = b.run("text.add", json!({"text": "Raya", "font": {"family": "Source Serif 4", "style": "Regular"}, "size": 78, "x": 86, "y": 59, "alignment": "centre"}))?;
    b.run("shapes.set-production", json!({"ids": ids, "operation": "engrave"}))?;
    let ids = b.run("shape.add-rounded-rect", json!({"x": 23.5, "y": 28.5, "width": 113, "height": 43, "radius": 21.5}))?;
    b.run("shapes.set-production", json!({"ids": ids, "operation": "kiss-cut"}))?;
    Ok(b)
}

fn puzzle() -> Result<Bench, String> {
    let mut b = page(200.0, 180.0, "Puzzle hati");
    let ids = b.run("generate.shape", json!({"shape": {"kind": "heart"}, "x": 25, "y": 15, "width": 150, "height": 150}))?;
    let id = ids.first().copied().ok_or("no heart")?;
    b.run("generate.puzzle", json!({"id": id, "rows": 4, "columns": 5, "tab_size": 0.24, "seed": 3}))?;
    Ok(b)
}

pub fn sample(id: &str) -> Result<Bench, String> {
    let file = |bytes: &str| Document::load_json(bytes).map(Bench::new).map_err(|e| e.to_string());
    let b = match id {
        "kawung" => kawung()?,
        "letters" => letters()?,
        "keychain" => keychain()?,
        "puzzle" => puzzle()?,
        "botanical" => file(include_str!("../assets/botanical-stencil.stencilcraft"))?,
        "rosette" => file(include_str!("../assets/editor-rosette.stencilcraft"))?,
        "herbs" => file(include_str!("../assets/editor-herbs-label.stencilcraft"))?,
        _ => {
            let mut b = page(300.0, 200.0, "");
            b.run("document.new-from-template", json!({ "template": id }))?;
            b
        }
    };
    // a fresh engine has no steps to undo
    Ok(Bench::new(b.e.doc))
}

/// The points of a path that can be dragged: element, which of its points, place.
pub fn nodes(path: &BezPath) -> Vec<(usize, Point)> {
    path.elements().iter().enumerate().filter_map(|(i, e)| e.end_point().map(|p| (i, p))).collect()
}

/// `path` with one of its nodes at `to`; the handles beside it go along.
pub fn move_node(path: &BezPath, node: usize, to: Point) -> BezPath {
    use kurbo::PathEl::{ClosePath, CurveTo, LineTo, MoveTo, QuadTo};
    let mut e = path.elements().to_vec();
    let Some(old) = e.get(node).and_then(|e| e.end_point()) else { return path.clone() };
    let by = to - old;
    // a closed curve ends where it starts
    let start = (0..=node).rev().find(|i| matches!(e[*i], MoveTo(_))).unwrap_or(0);
    let end = (start + 1..e.len()).find(|i| matches!(e[*i], MoveTo(_))).unwrap_or(e.len());
    let mut group = vec![node];
    let last = (start + 1..end).rev().find(|i| !matches!(e[*i], ClosePath));
    if let Some(last) = last {
        let (a, b) = (e[start].end_point(), e[last].end_point());
        if a.zip(b).is_some_and(|(a, b)| a.distance(b) < 1e-6) {
            if node == start {
                group.push(last);
            } else if node == last {
                group.push(start);
            }
        }
    }
    for i in group {
        match &mut e[i] {
            MoveTo(p) | LineTo(p) | QuadTo(_, p) => *p += by,
            CurveTo(_, b, p) => {
                *b += by;
                *p += by;
            }
            ClosePath => {}
        }
        if let Some(CurveTo(a, ..)) = e.get_mut(i + 1).filter(|_| i + 1 < end) {
            *a += by;
        }
    }
    BezPath::from_vec(e)
}

/// Passes with shapes that a laser cannot do: they stay out of the G-code.
pub fn left_out(doc: &Document) -> Vec<usize> {
    let mut out: Vec<usize> = doc.operations.iter().filter(|o| !o.members.is_empty() && !o.kind.is_guide() && stencilcraft_gcode::support(o.kind).is_err()).map(|o| crate::words::kind(o.kind)).collect();
    out.sort_unstable();
    out.dedup();
    out
}

/// Whether a pass of this kind goes through the material.
pub fn cuts(k: OperationKind) -> bool {
    matches!(k, OperationKind::Cut | OperationKind::DieCut | OperationKind::Punch)
}
