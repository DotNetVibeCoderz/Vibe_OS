//! The picture of the bench, drawn with tiny-skia.

use std::collections::HashMap;

use craft_bz_app::tools::View;
use kurbo::{Affine, BezPath, PathEl, Point, Rect};
use stencilcraft_doc::{Document, Shape};
use tiny_skia::{Color, FillRule, Paint, Path, PathBuilder, Pixmap, PixmapPaint, Stroke, StrokeDash, Transform};

use crate::bench::{self, Work};
use crate::words::KINDS;

pub struct Canvas {
    pub map: Pixmap,
    /// Bench millimetres to pixels.
    k: f64,
    dx: f64,
    dy: f64,
    pictures: HashMap<(u64, usize), Pixmap>,
}

fn paint(c: [u8; 3], a: f32) -> Paint<'static> {
    let mut p = Paint { anti_alias: true, ..Paint::default() };
    p.set_color(Color::from_rgba8(c[0], c[1], c[2], (a.clamp(0.0, 1.0) * 255.0) as u8));
    p
}

pub fn hex(c: &str) -> Option<[u8; 3]> {
    let c = c.strip_prefix('#')?;
    let v = u32::from_str_radix(c.get(..6)?, 16).ok()?;
    Some([(v >> 16) as u8, (v >> 8) as u8, v as u8])
}

impl Canvas {
    pub fn new() -> Self {
        Self { map: Pixmap::new(1, 1).expect("one pixel"), k: 1.0, dx: 0.0, dy: 0.0, pictures: HashMap::new() }
    }

    /// Take the size and the zoom of the view; clear to the color of the table.
    pub fn start(&mut self, v: &View, table: [u8; 3]) {
        let (w, h) = (v.area.w.max(1) as u32, v.area.h.max(1) as u32);
        if (self.map.width(), self.map.height()) != (w, h) {
            self.map = Pixmap::new(w, h).unwrap_or_else(|| Pixmap::new(1, 1).expect("one pixel"));
        }
        self.map.fill(Color::from_rgba8(table[0], table[1], table[2], 255));
        self.k = v.scale();
        let o = v.to_screen(0.0, 0.0);
        (self.dx, self.dy) = (o.0 - v.area.x as f64, o.1 - v.area.y as f64);
    }

    fn path(&self, path: &BezPath, extra: Affine) -> Option<Path> {
        let a = Affine::new([self.k, 0.0, 0.0, self.k, self.dx, self.dy]) * extra;
        let p = |q: Point| {
            let q = a * q;
            ((q.x as f32).clamp(-3e4, 3e4), (q.y as f32).clamp(-3e4, 3e4))
        };
        let mut b = PathBuilder::new();
        for e in path.elements() {
            match *e {
                PathEl::MoveTo(q) => b.move_to(p(q).0, p(q).1),
                PathEl::LineTo(q) => b.line_to(p(q).0, p(q).1),
                PathEl::QuadTo(u, q) => b.quad_to(p(u).0, p(u).1, p(q).0, p(q).1),
                PathEl::CurveTo(u, v, q) => b.cubic_to(p(u).0, p(u).1, p(v).0, p(v).1, p(q).0, p(q).1),
                PathEl::ClosePath => b.close(),
            }
        }
        b.finish()
    }

    pub fn fill(&mut self, path: &BezPath, extra: Affine, c: [u8; 3], a: f32) {
        if let Some(p) = self.path(path, extra) {
            self.map.fill_path(&p, &paint(c, a), FillRule::EvenOdd, Transform::identity(), None);
        }
    }

    pub fn stroke(&mut self, path: &BezPath, extra: Affine, c: [u8; 3], a: f32, width: f32, dash: Option<[f32; 2]>) {
        if let Some(p) = self.path(path, extra) {
            let s = Stroke { width, dash: dash.and_then(|d| StrokeDash::new(d.to_vec(), 0.0)), ..Stroke::default() };
            self.map.stroke_path(&p, &paint(c, a), &s, Transform::identity(), None);
        }
    }

    pub fn rect(&mut self, r: Rect, c: [u8; 3], a: f32) {
        self.fill(&kurbo::Shape::to_path(&r, 0.1), Affine::IDENTITY, c, a);
    }

    /// The sheet of material with its shadow and grid.
    pub fn board(&mut self, doc: &Document, sheet: [u8; 3], grid: Option<[u8; 3]>) {
        let r = Rect::new(0.0, 0.0, doc.board.width_mm, doc.board.height_mm);
        for i in (1..5).rev() {
            let d = i as f64 / self.k;
            self.rect(Rect::new(r.x0 + d, r.y0 + d, r.x1 + d, r.y1 + d), [0, 0, 0], 0.07);
        }
        self.rect(r, sheet, 1.0);
        let Some(g) = grid else { return };
        for (step, alpha) in [(1.0, 0.22), (10.0, 0.4), (50.0, 0.75)] {
            if step * self.k < 5.0 {
                continue;
            }
            let mut lines = BezPath::new();
            let mut v = step;
            while v < r.x1.max(r.y1) {
                if v < r.x1 {
                    lines.move_to((v, 0.0));
                    lines.line_to((v, r.y1));
                }
                if v < r.y1 {
                    lines.move_to((0.0, v));
                    lines.line_to((r.x1, v));
                }
                v += step;
            }
            self.stroke(&lines, Affine::IDENTITY, g, alpha, 1.0, None);
        }
    }

    pub fn images(&mut self, doc: &Document, moved: &dyn Fn(u64) -> Affine) {
        for i in &doc.images {
            let key = (i.id, i.png_base64.len());
            if !self.pictures.contains_key(&key) {
                let Ok(px) = stencilcraft_raster::image_pixels(i) else { continue };
                let Some(mut map) = Pixmap::new(px.width(), px.height()) else { continue };
                for (d, s) in map.data_mut().chunks_exact_mut(4).zip(px.as_raw().chunks_exact(4)) {
                    let a = u16::from(s[3]);
                    for k in 0..3 {
                        d[k] = ((u16::from(s[k]) * a + 127) / 255) as u8;
                    }
                    d[3] = s[3];
                }
                self.pictures.retain(|k, _| k.0 != i.id);
                self.pictures.insert(key, map);
            }
            let Some(map) = self.pictures.get(&key) else { continue };
            let c = i.centre();
            let a = Affine::new([self.k, 0.0, 0.0, self.k, self.dx, self.dy])
                * moved(i.id)
                * Affine::rotate_about(i.rotation_deg.to_radians(), c)
                * Affine::translate((i.x_mm, i.y_mm))
                * Affine::scale_non_uniform(i.width_mm / f64::from(i.width_px.max(1)), i.height_mm / f64::from(i.height_px.max(1)));
            let m = a.as_coeffs().map(|v| v as f32);
            let how = PixmapPaint { quality: tiny_skia::FilterQuality::Bilinear, ..PixmapPaint::default() };
            self.map.draw_pixmap(0, 0, map.as_ref(), &how, Transform::from_row(m[0], m[1], m[2], m[3], m[4], m[5]), None);
        }
    }

    /// The lines of the drawing: each in the color of its pass.
    pub fn design(&mut self, doc: &Document, kind: &dyn Fn(u64) -> usize, moved: &dyn Fn(u64) -> Affine, sel: &[u64]) {
        let seen = |s: &&Shape| !s.hidden && doc.layer_of_shape(s.id).and_then(|i| doc.layers.get(i)).is_none_or(|l| l.visible);
        for s in doc.shapes.iter().filter(seen) {
            let a = moved(s.id);
            let (k, on) = (kind(s.id), sel.contains(&s.id));
            let fill = s.production.fill_color.as_deref().and_then(hex);
            if let Some(c) = fill {
                self.fill(&s.path, a, c, 1.0);
            }
            let ink = s.production.line_color.as_deref().and_then(hex).unwrap_or(KINDS[k].3);
            let width = match s.production.stroke_width_mm {
                Some(w) if w * self.k > 1.0 => (w * self.k) as f32,
                Some(0.0) if fill.is_some() && !on => continue,
                _ => 1.3,
            };
            let dash = matches!(k, 3 | 6 | 9).then_some([6.0, 4.0]);
            if on {
                self.stroke(&s.path, a, [255, 196, 0], 0.45, width + 4.0, None);
            }
            self.stroke(&s.path, a, ink, if fill.is_some() && !on { 0.55 } else { 1.0 }, width, dash);
        }
    }

    /// The finished piece: the material with everything that is cut taken away.
    pub fn result(&mut self, doc: &Document, table: [u8; 3], sheet: [u8; 3]) {
        let mark = |c: [u8; 3]| c.map(|v| (f32::from(v) * 0.62) as u8);
        let passes: Vec<_> = doc.production_sequence().collect();
        // the largest piece that is cut out is what remains; without one it is the board
        let mut cut: Vec<&Shape> = passes.iter().filter(|(o, _)| bench::cuts(o.kind)).flat_map(|(_, s)| s.iter().copied()).collect();
        cut.sort_by(|a, b| kurbo::Shape::area(&b.path).abs().total_cmp(&kurbo::Shape::area(&a.path).abs()));
        for (i, s) in cut.iter().enumerate() {
            let Some(b) = s.bounds() else { continue };
            let depth = cut[..i].iter().filter(|o| o.bounds().is_some_and(|o| o.contains(b.center()) && o.area() > b.area() * 1.01)).count();
            let colored = s.production.fill_color.as_deref().and_then(hex);
            let whole = cut.first().and_then(|f| f.bounds()).is_some_and(|f| f.area() > 0.55 * doc.board.width_mm * doc.board.height_mm);
            let c = colored.unwrap_or(if (depth % 2 == 1) == whole { table } else { sheet });
            if i == 0 && whole {
                self.rect(Rect::new(0.0, 0.0, doc.board.width_mm, doc.board.height_mm), table, 1.0);
            }
            self.fill(&s.path, Affine::IDENTITY, c, 1.0);
            self.stroke(&s.path, Affine::IDENTITY, mark(sheet), 0.5, 1.0, None);
        }
        for (o, shapes) in passes.iter().filter(|(o, _)| !bench::cuts(o.kind)) {
            for s in shapes {
                match s.production.fill_color.as_deref().and_then(hex) {
                    Some(c) => self.fill(&s.path, Affine::IDENTITY, c, 1.0),
                    None if o.kind == stencilcraft_doc::OperationKind::Engrave => self.fill(&s.path, Affine::IDENTITY, mark(sheet), 0.9),
                    None => self.stroke(&s.path, Affine::IDENTITY, mark(sheet), 0.8, 1.4, Some([5.0, 4.0])),
                }
            }
        }
    }

    /// The way of the tool up to `at` millimetres of cutting. Returns where the tool is.
    pub fn tool_path(&mut self, w: &Work, at: f64, travel: [u8; 3]) -> Option<Point> {
        let mut tool = None;
        let mut last = w.home;
        for s in &w.strokes {
            let line = |points: &[Point]| {
                let mut p = BezPath::new();
                for (i, q) in points.iter().enumerate() {
                    if i == 0 { p.move_to(*q) } else { p.line_to(*q) }
                }
                p
            };
            let (first, end) = (s.points[0], s.points[s.points.len() - 1]);
            self.stroke(&line(&[last, first]), Affine::IDENTITY, travel, 0.35, 1.0, Some([3.0, 5.0]));
            last = end;
            let c = KINDS[s.kind].3;
            if at >= s.from + s.length {
                self.stroke(&line(&s.points), Affine::IDENTITY, c, 1.0, 1.9, None);
                tool = Some(end);
                continue;
            }
            self.stroke(&line(&s.points), Affine::IDENTITY, c, 0.25, 1.2, None);
            if at > s.from {
                let (mut left, mut done) = (at - s.from, vec![first]);
                for p in s.points.windows(2) {
                    let d = p[0].distance(p[1]);
                    if left <= d {
                        done.push(p[0].lerp(p[1], left / d.max(1e-9)));
                        break;
                    }
                    left -= d;
                    done.push(p[1]);
                }
                self.stroke(&line(&done), Affine::IDENTITY, c, 1.0, 1.9, None);
                tool = done.last().copied();
            }
        }
        tool
    }
}
