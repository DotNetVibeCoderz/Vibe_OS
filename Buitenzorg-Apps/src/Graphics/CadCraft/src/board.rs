//! The drawing session and its picture.

use std::sync::Arc;

use cadcraft_color::Rgb;
use cadcraft_doc::{Drawing, Entity, Handle, Space};
use cadcraft_engine::cmd::{exchange, file};
use cadcraft_engine::snap::SnapHit;
use cadcraft_engine::snap::tracking::{CursorQuery, PathShape, Track};
use cadcraft_engine::{Input, Session, View};
use cadcraft_geom::{Bounds2, Vec2};
use cadcraft_render::{DisplayList, Kind, Options, paper, raster};
use craft_bz_app::{Rect, bz_win};
use serde_json::{Value as Json, json};

pub const DARK: Rgb = Rgb(24, 31, 40);
pub const LIGHT: Rgb = Rgb(255, 255, 255);

/// Gives the engine the readers and writers of the file formats.
fn formats() {
    static ONCE: std::sync::Once = std::sync::Once::new();
    ONCE.call_once(|| {
        crate::dwg::set_up();
        file::set_io(file::IoHooks {
            read: |b, name| cadcraft_io::read(b, name).map_err(|e| e.to_string()),
            write: |d, name| cadcraft_io::write(d, name).map_err(|e| e.to_string()),
            plot: Some(|d, space, opts| cadcraft_io::plotter::plot(d, space, opts).map_err(|e| e.to_string())),
        });
        file::set_image_decoder(|b| cadcraft_io::raster::decode(b).map_err(|e| e.to_string()));
        file::set_write_as(|d, name, o| cadcraft_io::write_with(d, name, &cadcraft_io::SaveOptions { version: o.version, binary: o.binary }).map_err(|e| e.to_string()));
        exchange::set_pdf_import(|bytes, options| cadcraft_io::pdf_read::read_json(bytes, options).map_err(|e| e.to_string()));
        file::set_entity_codec(file::EntityCodec { groups: cadcraft_io::entity_groups, entity: cadcraft_io::entity_from_groups });
        file::set_entity_sub_record(cadcraft_io::entity_sub_record);
        file::set_object_records(cadcraft_io::object_records);
    });
}

/// The bright colors of a drawing made for a dark screen (yellow, cyan), darker so that they show on white.
pub fn readable(c: [u8; 3]) -> [u8; 3] {
    let (hi, lo) = (c[0].max(c[1]).max(c[2]) as i32, c[0].min(c[1]).min(c[2]) as i32);
    let light = (54 * c[0] as i32 + 183 * c[1] as i32 + 19 * c[2] as i32) / 256;
    let k = 65025 - (hi - lo) * (light - 110).max(0);
    c.map(|v| (v as i32 * k / 65025) as u8)
}

/// What the picture shows; when it is the same again, the picture is too.
#[derive(Clone, PartialEq)]
struct Shown {
    doc: usize,
    revision: u64,
    space: Space,
    weights: bool,
}

pub struct Board {
    pub s: Session,
    pub area: Rect,
    /// The pointer in the drawing: as it is, and after snapping.
    pub raw: Vec2,
    pub at: Vec2,
    pub snap: Option<SnapHit>,
    pub track: Option<Track>,
    /// Kept so that the drawing a [`Shown`] names cannot give its address to another one.
    holds: Option<Arc<Drawing>>,
    list: Option<(Shown, f64, DisplayList)>,
    picture: Vec<u8>,
    picture_of: Option<(Shown, [f64; 3], (i32, i32), bool, bool)>,
    pub draw_ms: u64,
}

impl Board {
    pub fn new() -> Self {
        formats();
        let mut s = Session::new();
        s.no_file_system = true;
        s.settings.gridmode = true;
        Self {
            s,
            area: Rect::new(0, 0, 800, 480),
            raw: Vec2::ZERO,
            at: Vec2::ZERO,
            snap: None,
            track: None,
            holds: None,
            list: None,
            picture: Vec::new(),
            picture_of: None,
            draw_ms: 0,
        }
    }

    pub fn doc(&self) -> &Drawing {
        self.s.doc().expect("a drawing is always open")
    }

    /// Show `d` in place of the drawing that is open.
    pub fn load(&mut self, d: Drawing, title: &str) {
        self.s.cancel();
        self.s.open_drawing(d, title, None);
        while self.s.docs.len() > 1 {
            self.s.docs.remove(0);
        }
        self.s.active = 0;
        self.s.bump_doc_epoch();
        self.fit();
    }

    pub fn run(&mut self, id: &str, p: Json) -> Result<Json, String> {
        self.s.execute(id, &p).map_err(|e| e.to_string())
    }

    pub fn view(&self) -> View {
        self.s.state().map(|st| st.view()).unwrap_or_default()
    }

    /// Pixels for one unit.
    pub fn scale(&self) -> f64 {
        self.area.h.max(1) as f64 / self.view().height.max(1e-12)
    }

    pub fn set_view(&mut self, center: Vec2, height: f64) {
        if let Ok(st) = self.s.state_mut() {
            st.set_view(View { center, height: height.clamp(1e-6, 1e12), twist: 0.0 });
        }
    }

    pub fn place(&mut self, area: Rect) {
        self.area = area;
        self.s.viewport_px = (area.w.max(1) as f64, area.h.max(1) as f64);
    }

    /// The sheet of paper that is shown, in its own units.
    fn sheet(&self) -> Option<Bounds2> {
        self.s.space().layout().and_then(|n| paper::sheet(self.doc(), n)).map(|s| s.bounds())
    }

    /// Give a sheet that shows nothing yet a window onto the drawing.
    pub fn fill_sheet(&mut self) {
        let space = self.s.space();
        let empty = self.doc().space(&space).is_some_and(|s| s.iter().all(|e| Drawing::is_sheet_viewport(&space, e)));
        if space.is_paper() && empty {
            let _ = self.run("mview", json!({"option": "fit"}));
        }
    }

    pub fn fit(&mut self) {
        let b = self.sheet().unwrap_or_else(|| self.doc().extents(&self.s.space()));
        if b.is_empty() {
            self.set_view(Vec2::new(6000.0, 4000.0), 10_000.0);
            return;
        }
        let k = self.area.w.max(1) as f64 / self.area.h.max(1) as f64;
        self.set_view(b.center(), (b.height().max(b.width() / k) * 1.12).max(1e-3));
    }

    pub fn zoom(&mut self, k: f64, about: Vec2) {
        let v = self.view();
        self.set_view(about + (v.center - about) * (1.0 / k), v.height / k);
    }

    pub fn pan(&mut self, dx: i32, dy: i32) {
        let (v, s) = (self.view(), self.scale());
        self.set_view(v.center - Vec2::new(dx as f64 / s, -dy as f64 / s), v.height);
    }

    pub fn to_screen(&self, p: Vec2) -> (f64, f64) {
        let (v, s) = (self.view(), self.scale());
        (
            self.area.x as f64 + self.area.w as f64 / 2.0 + (p.x - v.center.x) * s,
            self.area.y as f64 + self.area.h as f64 / 2.0 - (p.y - v.center.y) * s,
        )
    }

    pub fn to_world(&self, x: i32, y: i32) -> Vec2 {
        let (v, s) = (self.view(), self.scale());
        Vec2::new(
            v.center.x + (x as f64 + 0.5 - self.area.x as f64 - self.area.w as f64 / 2.0) / s,
            v.center.y - (y as f64 + 0.5 - self.area.y as f64 - self.area.h as f64 / 2.0) / s,
        )
    }

    /// Whether the running command waits for a point (and not for objects).
    pub fn wants_point(&self) -> bool {
        self.s.prompting() && !self.s.picking_objects() && self.s.current_prompt().is_some_and(|p| p.accept.point)
    }

    /// Move the pointer, with object snaps, tracking, grid and ortho as they are set.
    pub fn track_to(&mut self, x: i32, y: i32, shift: bool) {
        self.raw = self.to_world(x, y);
        (self.at, self.snap, self.track) = (self.raw, None, None);
        if self.wants_point() && self.s.pending_window.is_none() {
            let px = 1.0 / self.scale();
            let p = self.s.current_prompt();
            let q = CursorQuery {
                base: p.as_ref().and_then(|p| p.base),
                deferred: p.as_ref().is_some_and(|p| p.deferred),
                corner: p.as_ref().is_some_and(|p| p.corner),
                aperture: self.s.settings.aperture * px,
                tol: 6.0 * px,
                now: bz_win::now_ms() as f64 / 1000.0,
                shift,
            };
            let r = self.s.snap_cursor(self.raw, &q);
            (self.at, self.snap, self.track) = (r.point, r.snap, r.track);
        }
        self.s.cursor = self.at;
    }

    /// The button went down where the pointer is: a point for the running command, or a selection.
    pub fn press(&mut self, shift: bool) -> Result<(), String> {
        let r = if !self.s.prompting() {
            self.s.idle_press(self.raw, shift)
        } else if let Some(hit) = self.snap {
            self.s.input_snapped(hit)
        } else {
            self.s.input(Input::Point(self.at))
        };
        r.map_err(|e| e.to_string())
    }

    pub fn enter(&mut self) -> Result<(), String> {
        self.s.input(Input::Enter).map_err(|e| e.to_string())
    }

    pub fn typed(&mut self, line: &str) -> Result<(), String> {
        self.s.cmdline(line).map_err(|e| e.to_string())
    }

    pub fn start(&mut self, name: &str) -> Result<(), String> {
        if self.s.prompting() {
            self.s.cancel();
        }
        self.s.start(name).map_err(|e| e.to_string())
    }

    fn shown(&self) -> Option<Shown> {
        let st = self.s.state().ok()?;
        Some(Shown { doc: Arc::as_ptr(&st.doc) as usize, revision: st.revision, space: st.space.clone(), weights: self.s.settings.lwdisplay })
    }

    /// Lines of the grid: distance between them, and how many make a thick one.
    pub fn grid_step(&self) -> f64 {
        let (s, mut step) = (self.scale(), 1.0f64);
        while step * s < 9.0 {
            step *= 10.0;
        }
        while step * s >= 90.0 {
            step /= 10.0;
        }
        step
    }

    /// The drawing as it looks in the area, RGBA.
    pub fn picture(&mut self, dark: bool) -> &[u8] {
        let v = self.view();
        let size = (self.area.w.max(1), self.area.h.max(1));
        let Some(shown) = self.shown() else { return &self.picture };
        let key = Some((shown.clone(), [v.center.x, v.center.y, v.height], size, dark, self.s.settings.gridmode));
        if key == self.picture_of {
            return &self.picture;
        }
        let t0 = bz_win::now_ms();
        let scale = self.scale();
        // the list keeps for zooms near the one it was made for
        let fresh = self.list.as_ref().is_some_and(|(k, at, _)| *k == shown && scale <= at * 1.6 && scale >= at / 2.5);
        if !fresh {
            let (list, holds) = {
                let st = self.s.state().expect("a drawing is always open");
                let opts = Options {
                    tolerance: 0.35 / scale,
                    min_dash: 2.0 / scale,
                    lineweights: self.s.settings.lwdisplay,
                    view_height: v.height,
                    transparency: true,
                    on_screen: true,
                    ..Options::default()
                };
                (cadcraft_render::build(&st.doc, &st.space, &opts), st.doc.clone())
            };
            self.holds = Some(holds);
            self.list = Some((shown, scale, list));
        }
        let sheet = self.sheet();
        let back = if dark && sheet.is_none() { DARK } else { LIGHT };
        let view = raster::View { center: v.center, scale, width: size.0 as u32, height: size.1 as u32 };
        let o = raster::RasterOptions { background: back, hairline: 1.0, px_per_mm: if self.s.settings.lwdisplay { 3.4 } else { 0.0 }, ..Default::default() };
        if let Some(p) = self.list.as_ref().and_then(|(.., l)| raster::render(l, &view, &o)) {
            self.picture = p.data().to_vec();
        }
        if back == LIGHT {
            self.picture.chunks_exact_mut(4).for_each(|p| {
                let c = readable([p[0], p[1], p[2]]);
                p[..3].copy_from_slice(&c);
            });
        }
        if let Some(b) = sheet {
            // the table that the paper lies on
            let (a, z) = (self.to_screen(b.min), self.to_screen(b.max));
            let (x0, x1) = ((a.0 - self.area.x as f64) as i32, (z.0 - self.area.x as f64) as i32);
            let (y0, y1) = ((z.1 - self.area.y as f64) as i32, (a.1 - self.area.y as f64) as i32);
            let (table, edge) = if dark { ([15, 20, 28], [71, 85, 105]) } else { ([209, 217, 228], [100, 116, 139]) };
            for (i, p) in self.picture.chunks_exact_mut(4).enumerate() {
                let (x, y) = (i as i32 % size.0, i as i32 / size.0);
                if x < x0 || x > x1 || y < y0 || y > y1 {
                    p[..3].copy_from_slice(&table);
                } else if x == x0 || x == x1 || y == y0 || y == y1 {
                    p[..3].copy_from_slice(&edge);
                }
            }
        } else if self.s.settings.gridmode {
            self.grid(size, dark, back);
        }
        self.picture_of = key;
        self.draw_ms = bz_win::now_ms() - t0;
        &self.picture
    }

    /// Grid lines, only where the paper is empty.
    fn grid(&mut self, (w, h): (i32, i32), dark: bool, back: Rgb) {
        let step = self.grid_step();
        let (thin, thick) = if dark { ([33, 42, 54], [44, 56, 71]) } else { ([238, 242, 247], [219, 226, 235]) };
        let (a, b) = (self.to_world(self.area.x, self.area.y + h), self.to_world(self.area.x + w, self.area.y));
        let back = [back.0, back.1, back.2];
        let mut put = |x: i32, y: i32, c: [u8; 3]| {
            let i = ((y * w + x) * 4) as usize;
            if let Some(p) = self.picture.get_mut(i..i + 3)
                && p == back
            {
                p.copy_from_slice(&c);
            }
        };
        let (v, s) = (self.s.state().map(|st| st.view()).unwrap_or_default(), h as f64 / self.s.state().map(|st| st.view().height).unwrap_or(1.0));
        for major in [true, false] {
            let c = if major { thick } else { thin };
            for i in (a.x / step).ceil() as i64..=(b.x / step).floor() as i64 {
                let x = (w as f64 / 2.0 + (i as f64 * step - v.center.x) * s) as i32;
                if (i % 5 == 0) == major && (0..w).contains(&x) {
                    (0..h).for_each(|y| put(x, y, c));
                }
            }
            for i in (a.y / step).ceil() as i64..=(b.y / step).floor() as i64 {
                let y = (h as f64 / 2.0 - (i as f64 * step - v.center.y) * s) as i32;
                if (i % 5 == 0) == major && (0..h).contains(&y) {
                    (0..w).for_each(|x| put(x, y, c));
                }
            }
        }
    }

    /// Objects as lines on the screen with their colors: selected ones and those still being drawn.
    pub fn lines(&self, objects: &[Entity], dark: bool) -> Vec<(Vec<(f64, f64)>, [u8; 3])> {
        if objects.is_empty() {
            return Vec::new();
        }
        let scale = self.scale();
        let l = cadcraft_render::build_entities(self.doc(), objects.iter(), &Options { tolerance: 0.5 / scale, min_dash: 2.0 / scale, ..Options::default() });
        let back = if dark { DARK } else { LIGHT };
        let mut out = Vec::new();
        for p in l.prims.iter().take(6000) {
            let c = p.display_rgb(back);
            let c = if dark { [c.0, c.1, c.2] } else { readable([c.0, c.1, c.2]) };
            match p.kind {
                Kind::Polyline => out.push((l.points(p).iter().map(|q| self.to_screen(*q)).collect(), c)),
                Kind::Tris => {
                    for ring in l.fill_boundary(p) {
                        let mut ring: Vec<_> = ring.iter().map(|q| self.to_screen(*q)).collect();
                        ring.extend(ring.first().copied());
                        out.push((ring, c));
                    }
                }
                Kind::Infinite { ray } => {
                    if let [base, dir] = *l.points(p) {
                        let far = 2.0 * (self.area.w + self.area.h) as f64 / scale + base.dist(self.view().center);
                        out.push((vec![self.to_screen(if ray { base } else { base - dir * far }), self.to_screen(base + dir * far)], c));
                    }
                }
                _ => {}
            }
        }
        out
    }

    pub fn selected(&self) -> Vec<Entity> {
        let d = self.doc();
        self.s.selection().iter().filter_map(|h| d.entity(*h).map(|e| (**e).clone())).collect()
    }

    /// Grips of the selection on the screen (at most 200 objects show them).
    pub fn grips(&self) -> Vec<(Handle, usize, (f64, f64))> {
        let sel = self.s.selection();
        if self.s.prompting() || sel.len() > 200 {
            return Vec::new();
        }
        sel.iter().flat_map(|h| self.s.grips_of(*h).unwrap_or_default().into_iter().enumerate().map(|(i, p)| (*h, i, self.to_screen(p)))).collect()
    }

    /// The lines that tracking follows, on the screen.
    pub fn paths(&self) -> Vec<((f64, f64), (f64, f64))> {
        let far = 2.0 * (self.area.w + self.area.h) as f64 / self.scale();
        self.track.iter().flat_map(|t| t.paths.iter().map(move |p| (t, p))).filter_map(|(t, p)| match p.shape {
            PathShape::Ray { origin, .. } => Some((self.to_screen(origin), self.to_screen(t.point))),
            PathShape::Line { dir, .. } => Some((self.to_screen(t.point - dir * far), self.to_screen(t.point + dir * far))),
            _ => None,
        }).collect()
    }

    pub fn open(&mut self, name: &str, bytes: &[u8]) -> Result<usize, String> {
        let d = crate::dwg::read(bytes, name)?;
        let n = d.entity_count();
        self.load(d, name);
        Ok(n)
    }

    pub fn export(&self, ext: &str) -> Result<Vec<u8>, String> {
        let (d, space) = (self.doc(), self.s.space());
        match ext {
            "png" => cadcraft_io::png(d, &space, 1600, 1100).map_err(|e| e.to_string()),
            "svg" => Ok(cadcraft_io::svg::export(d, &space).into_bytes()),
            "pdf" => cadcraft_io::plotter::plot(d, &space, &json!({"paper": "A4", "landscape": true, "fit": true})).map_err(|e| e.to_string()),
            "dwg" => crate::dwg::write(d),
            _ => cadcraft_io::write(d, format!("x.{ext}")).map_err(|e| e.to_string()),
        }
    }

    /// The last lines that the engine said.
    pub fn said(&self, n: usize) -> Vec<String> {
        let mut l: Vec<_> = self.s.log.iter().flat_map(|s| s.lines()).filter(|s| !s.trim().is_empty()).map(str::to_string).collect();
        l.split_off(l.len().saturating_sub(n))
    }
}
