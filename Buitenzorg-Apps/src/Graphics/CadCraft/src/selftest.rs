use cadcraft_doc::{EntityKind, Handle};
use cadcraft_geom::Vec2;
use craft_bz_app::test::size;
use craft_bz_app::tools::{decode_image, tone};
use craft_bz_app::{Checks, Craft, Frame, Lang};
use serde_json::json;

use crate::board::{Board, DARK};
use crate::ui::{Act, CadCraft};

type Win = Frame<CadCraft>;

const ESC: u32 = 27;
const ENTER: u32 = 13;

fn at(f: &Win, x: f64, y: f64) -> (i32, i32) {
    let p = f.app.b.to_screen(Vec2::new(x, y));
    (p.0.round() as i32, p.1.round() as i32)
}

fn click(f: &mut Win, x: f64, y: f64) {
    let p = at(f, x, y);
    f.click(p.0, p.1, 0);
    f.released();
    f.render();
}

fn pull(f: &mut Win, a: (f64, f64), b: (f64, f64)) {
    let p = at(f, a.0, a.1);
    f.click(p.0, p.1, 0);
    for k in 1..=4 {
        let t = f64::from(k) / 4.0;
        let q = at(f, a.0 + (b.0 - a.0) * t, a.1 + (b.1 - a.1) * t);
        f.dragged(q.0, q.1, 0);
    }
    f.released();
    f.render();
}

fn keys(f: &mut Win, s: &str) {
    for c in s.chars() {
        f.key(if c == '\n' { ENTER } else { c as u32 });
    }
}

fn count(f: &Win) -> usize {
    f.app.b.doc().model.len()
}

fn last(f: &Win) -> Option<EntityKind> {
    f.app.b.doc().model.last().map(|e| e.kind.clone())
}

/// An empty metric drawing that shows 1000 by 600 units or so.
fn blank(f: &mut Win) {
    f.key(ESC);
    f.act(Act::Sample(0));
    f.render();
    f.app.b.set_view(Vec2::new(500.0, 300.0), 700.0);
    f.render();
}

fn ends(k: &Option<EntityKind>) -> Option<(Vec2, Vec2)> {
    if let Some(EntityKind::Line(l)) = k { Some((l.a.xy(), l.b.xy())) } else { None }
}

pub fn run() -> i32 {
    let mut t = Checks::new::<CadCraft>(20);
    let mut f = Win::new(1080, 640, Lang::Id, true);
    f.render();

    let d = f.app.b.doc();
    let kinds: std::collections::BTreeSet<_> = d.model.iter().map(|e| e.kind.type_name()).collect();
    let e = d.extents(&cadcraft_doc::Space::Model);
    t.check("Example: the house", d.layers.len() == 11 && d.model.len() > 55 && kinds.len() >= 7 && (e.width() - 8260.0).abs() < 300.0, &format!("{} objects of {} kinds, {} layers, {:.0} x {:.0}", d.model.len(), kinds.len(), d.layers.len(), e.width(), e.height()));

    let drawn = f.app.b.picture(true).to_vec();
    let ink = drawn.chunks_exact(4).filter(|p| p[0].abs_diff(DARK.0) as u32 + p[1].abs_diff(DARK.1) as u32 + p[2].abs_diff(DARK.2) as u32 > 60).count();
    let (light, _) = tone(f.app.b.picture(false));
    t.check("The picture of the drawing, dark and light", ink > 4000 && light > 200.0, &format!("{ink} pixels of lines; {light:.0} mean brightness on white"));

    // LINE with the mouse: the second line starts at the end of the first, though the click is off by some pixels
    blank(&mut f);
    f.act(Act::Aid("polar"));
    f.act(Act::Run("line"));
    for (x, y) in [(200.0, 200.0), (603.0, 200.0), (600.0, 451.0)] {
        click(&mut f, x, y);
    }
    f.key(ENTER);
    f.act(Act::Run("line"));
    click(&mut f, 603.0, 454.0);
    click(&mut f, 197.0, 203.0);
    f.key(ENTER);
    let l = f.app.b.doc().model.iter().filter_map(|e| ends(&Some(e.kind.clone()))).collect::<Vec<_>>();
    let closed = l.len() == 3 && l[2].0 == l[1].1 && l[2].1 == l[0].0;
    t.check("LINE by clicks; snapping to endpoints", closed && !f.app.b.s.prompting(), &format!("{} lines, the third joins their ends exactly: {closed}", l.len()));

    // the same command typed, with absolute, relative and polar points
    blank(&mut f);
    keys(&mut f, "line\n100,100\n@300,0\n@200<90\nc\n");
    let l = f.app.b.doc().model.iter().filter_map(|e| ends(&Some(e.kind.clone()))).collect::<Vec<_>>();
    let ok = l.len() == 3 && l[1].1.dist(Vec2::new(400.0, 300.0)) < 1e-6 && l[2].1.dist(Vec2::new(100.0, 100.0)) < 1e-9;
    t.check("Typed: absolute, relative and polar points", ok, &format!("corner at {:?}", l.get(1).map(|x| (x.1.x.round(), x.1.y.round()))));

    keys(&mut f, "c 700,300 80 ");
    let radius = if let Some(EntityKind::Circle(c)) = last(&f) { c.radius } else { 0.0 };
    f.act(Act::Run("rectang"));
    pull(&mut f, (50.0, 400.0), (250.0, 500.0));
    let m = f.app.b.doc().model.last().map(|e| CadCraft::measure(e)).unwrap_or_default();
    t.check("Alias C with spaces; a rectangle by one drag", radius == 80.0 && m.1.is_some_and(|a| (a - 20_000.0).abs() < 900.0), &format!("radius {radius}, area {:.0}", m.1.unwrap_or(0.0)));

    // OFFSET inwards, then FILLET at a corner, typed and clicked
    blank(&mut f);
    keys(&mut f, "rectang\n200,150\n800,450\n");
    keys(&mut f, "offset\n50\n");
    click(&mut f, 500.0, 150.0);
    click(&mut f, 500.0, 300.0);
    f.key(ESC);
    let a = f.app.b.doc().model.last().map(|e| CadCraft::measure(e)).unwrap_or_default().1.unwrap_or(0.0);
    t.check("OFFSET", count(&f) == 2 && (a - 100_000.0).abs() < 1.0, &format!("500 x 200 inside, area {a:.0}"));

    blank(&mut f);
    keys(&mut f, "line\n200,200\n600,200\n\nline\n600,200\n600,500\n\nfillet\nr\n60\n");
    click(&mut f, 500.0, 200.0);
    click(&mut f, 600.0, 400.0);
    f.key(ESC);
    let arc = f.app.b.doc().model.iter().find_map(|e| if let EntityKind::Arc(a) = &e.kind { Some((a.radius, a.center.x, a.center.y)) } else { None });
    t.check("FILLET", arc.is_some_and(|a| (a.0 - 60.0).abs() < 1e-6 && (a.1 - 540.0).abs() < 1e-6 && (a.2 - 260.0).abs() < 1e-6), &format!("arc {arc:?}"));

    blank(&mut f);
    keys(&mut f, "line\n200,300\n800,300\n\nline\n500,100\n500,500\n\ntrim\n");
    click(&mut f, 700.0, 300.0);
    f.key(ENTER);
    let l = f.app.b.doc().model.iter().filter_map(|e| ends(&Some(e.kind.clone()))).collect::<Vec<_>>();
    t.check("TRIM", l.iter().any(|x| (x.0.dist(x.1) - 300.0).abs() < 1e-6), &format!("lengths {:?}", l.iter().map(|x| x.0.dist(x.1).round()).collect::<Vec<_>>()));

    // selecting: to the right takes what is inside, to the left what is touched
    blank(&mut f);
    keys(&mut f, "circle\n300,300\n60\ncircle\n600,300\n60\n");
    pull(&mut f, (200.0, 200.0), (600.0, 420.0));
    let inside = f.app.b.s.selection().len();
    f.key(ESC);
    pull(&mut f, (600.0, 420.0), (200.0, 200.0));
    let touched = f.app.b.s.selection().len();
    t.check("Window and crossing selection", inside == 1 && touched == 2, &format!("{inside} inside, {touched} touched"));

    keys(&mut f, "move\n0,0\n0,-150\n");
    let low = f.app.b.doc().model.iter().all(|e| matches!(&e.kind, EntityKind::Circle(c) if (c.center.y - 150.0).abs() < 1e-9));
    f.key(ESC);
    // the panel's slider is one step to undo however far it goes
    let first = f.app.b.doc().model.iter().next().map(|e| e.handle).unwrap_or(Handle(0));
    f.app.b.s.set_selection(vec![first]);
    let undo = f.app.b.s.state().map(|s| s.undo.len()).unwrap_or(0);
    for (i, r) in [70.0, 90.0, 120.0].into_iter().enumerate() {
        f.app.slide("radius", r, i == 0);
    }
    let after = f.app.b.s.state().map(|s| s.undo.len()).unwrap_or(0);
    let big = matches!(f.app.b.doc().entity(first).map(|e| e.kind.clone()), Some(EntityKind::Circle(c)) if c.radius == 120.0);
    t.check("MOVE a selection; radius with the slider", low && big && after == undo + 1, &format!("both at y = 150: {low}; radius 120: {big}, {} undo step", after - undo));

    // a grip: the end of a line goes to the center of a circle
    blank(&mut f);
    keys(&mut f, "line\n200,200\n500,200\n\ncircle\n700,400\n50\n");
    click(&mut f, 300.0, 200.0);
    let grips = f.app.b.grips().len();
    pull(&mut f, (500.0, 200.0), (703.0, 398.0));
    let l = f.app.b.doc().model.iter().find_map(|e| ends(&Some(e.kind.clone())));
    t.check("Dragging a grip, with snapping", grips == 3 && l.is_some_and(|l| l.1.dist(Vec2::new(700.0, 400.0)) < 1e-9), &format!("{grips} grips; the end is at {:?}", l.map(|l| (l.1.x, l.1.y))));

    blank(&mut f);
    keys(&mut f, "circle\n500,450\n40\n");
    let h = f.app.b.doc().model.last().map(|e| format!("{:X}", e.handle.0)).unwrap_or_default();
    let r = f.app.b.run("arraypolar", json!({"handles": [h], "center": [500, 300], "count": 8, "associative": false}));
    let n = count(&f);
    keys(&mut f, "dimlinear\n100,100\n700,100\n400,50\n");
    let dim = if let Some(EntityKind::Dimension(d)) = last(&f) { d.measurement } else { 0.0 };
    t.check("Polar array and a dimension", r.is_ok() && n == 8 && (dim - 600.0).abs() < 1e-9, &format!("{n} circles, the dimension says {dim}"));

    blank(&mut f);
    keys(&mut f, "rectang\n100,100\n500,400\ncircle\n300,250\n80\n");
    let r = f.app.b.run("hatch", json!({"points": [[130, 130]], "pattern": "ANSI31", "scale": 8}));
    let area = hatched(&f);
    let want = 120_000.0 - std::f64::consts::PI * 6400.0;
    t.check("Hatching around an island", r.is_ok() && (area - want).abs() < 200.0, &format!("area {area:.0} of {want:.0} {}", r.err().unwrap_or_default()));

    // layers: hidden ones are not drawn, locked ones not erased
    f.act(Act::NewLayer);
    keys(&mut f, "circle\n800,300\n100\n");
    let on = f.app.b.picture(true).to_vec();
    f.act(Act::Flag("on"));
    let off = f.app.b.picture(true).to_vec();
    f.act(Act::Flag("on"));
    f.act(Act::Flag("locked"));
    let n = count(&f);
    let _ = f.app.b.run("selectall", json!({}));
    f.act(Act::Run("erase"));
    t.check("Layers: hidden and locked", on != off && count(&f) == 1 && n == 4, &format!("{n} objects, {} left after erasing all", count(&f)));

    let before = count(&f);
    f.app.step(true);
    let back = count(&f);
    f.app.step(false);
    t.check("Undo and redo", back == n && count(&f) == before, &format!("{before} -> {back} -> {}", count(&f)));

    // ORTHO and TEXT
    blank(&mut f);
    f.act(Act::Aid("ortho"));
    f.act(Act::Run("line"));
    click(&mut f, 200.0, 200.0);
    click(&mut f, 700.0, 230.0);
    f.key(ESC);
    f.act(Act::Aid("ortho"));
    let flat = ends(&last(&f)).is_some_and(|l| (l.0.y - l.1.y).abs() < 1e-9 && l.1.x - l.0.x > 400.0);
    keys(&mut f, "text\n200,400\n30\n0\nBuitenzorg OS\n\n");
    let text = if let Some(EntityKind::Text(x)) = last(&f) { x.value } else { String::new() };
    t.check("Ortho; text on the command line", flat && text == "Buitenzorg OS", &format!("level: {flat}; text \"{text}\""));

    // files
    f.act(Act::Sample(1));
    let (n, e) = (f.app.b.doc().entity_count(), f.app.b.doc().extents(&cadcraft_doc::Space::Model));
    let mut told = Vec::new();
    let mut good = true;
    for ext in ["dxf", "dwg"] {
        let file = f.app.b.export(ext);
        let mut again = Board::new();
        let got = file.as_ref().map_err(Clone::clone).and_then(|b| again.open(&format!("x.{ext}"), b));
        let e2 = again.doc().extents(&cadcraft_doc::Space::Model);
        good &= got.as_ref().is_ok_and(|m| *m == n) && (e2.width() - e.width()).abs() < 1.0 && again.doc().layers.len() == 11;
        told.push(format!("{ext} {} -> {got:?}", size(&file)));
    }
    t.check("DXF and DWG, saved and opened again", good, &format!("{n} objects; {}", told.join(", ")));

    let (pdf, svg, png) = (f.app.b.export("pdf"), f.app.b.export("svg"), f.app.b.export("png"));
    let image = png.as_ref().ok().and_then(|b| decode_image(b).ok()).map(|p| (p.0, p.1, tone(&p.2).1));
    let ok = pdf.as_ref().is_ok_and(|b| b.starts_with(b"%PDF")) && svg.as_ref().is_ok_and(|b| b.windows(4).any(|w| w == b"<svg")) && image.is_some_and(|i| i.0 == 1600);
    t.check("PDF, SVG and PNG", ok, &format!("{}, {}, {}; picture {image:?}", size(&pdf), size(&svg), size(&png)));

    f.act(Act::Sample(5));
    let (rooms, n) = (f.app.b.doc().model.iter().any(|e| matches!(e.kind, EntityKind::Table(_))), count(&f));
    f.act(Act::NewSheet);
    let paper = f.app.b.s.space().is_paper();
    f.render();
    let sheet = tone(f.app.b.picture(true));
    f.act(Act::Sheet("Model".into()));
    t.check("An architect's file; a sheet for printing", rooms && n > 50 && paper && sheet.0 > 100.0, &format!("{n} objects with a table; the sheet's brightness is {:.0}", sheet.0));

    t.screens::<CadCraft>();
    t.finish()
}

/// The area of the hatch in the drawing.
fn hatched(f: &Win) -> f64 {
    let hatch = f.app.b.doc().model.iter().find_map(|e| if let EntityKind::Hatch(h) = &e.kind { cadcraft_engine::cmd::hatch_area(h, 1 << 24) } else { None });
    hatch.map_or(0.0, |a| a.0)
}
