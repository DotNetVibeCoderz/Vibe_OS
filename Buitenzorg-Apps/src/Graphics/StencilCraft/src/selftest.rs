//! Checks of the engine, the files and the interface: `--selftest`.

use craft_bz_app::test::{Checks, size};
use craft_bz_app::tools::{apart, decode_image};
use craft_bz_app::{Craft, Frame, Lang, bz_win};
use kurbo::{Point, Shape as _};
use serde_json::json;
use stencilcraft_doc::Document;

use crate::bench::{self, Bench, SAMPLES};
use crate::ui::{Act, Show, StencilCraft, Tool};
use crate::words::{KINDS, MAKERS, TEMPLATES};

fn area(b: &Bench, id: u64) -> f64 {
    b.doc().get_shape(id).map_or(0.0, |s| s.path.area().abs())
}

fn blank() -> Bench {
    bench::sample("blank").expect("an empty page")
}

/// An empty page with one square of 60 mm.
fn square() -> (Bench, u64) {
    let mut b = blank();
    let n = b.make("shape.add-rect", json!({"x": 40, "y": 40, "width": 60, "height": 60}));
    let id = b.sel.first().copied().unwrap_or(0);
    assert!(n.is_ok(), "{n:?}");
    (b, id)
}

pub fn run() -> i32 {
    let mut c = Checks::new::<StencilCraft>(24);
    let e = |r: &Result<usize, String>| r.as_ref().err().cloned().unwrap_or_default();

    // 1-2: documents
    let samples: Vec<_> = SAMPLES.iter().map(|s| (s.0, bench::sample(s.0).map(|b| b.doc().shapes.len()))).collect();
    let ok = samples.iter().all(|s| s.1.as_ref().is_ok_and(|n| *n > 1));
    c.check("Seven samples", ok, &samples.iter().map(|s| format!("{} {}", s.0, s.1.as_ref().map_or_else(|e| e.clone(), |n| n.to_string()))).collect::<Vec<_>>().join(", "));
    let bad: Vec<_> = TEMPLATES.iter().filter_map(|t| bench::sample(t.0).err().map(|e| format!("{}: {e}", t.0))).collect();
    c.check("Sixteen templates", bad.is_empty(), &if bad.is_empty() { "all open".into() } else { bad.join("; ") });

    // 3-6: shapes
    let (mut b, id) = square();
    let whole = area(&b, id);
    let r = b.run("shapes.affine", json!({"ids": [id], "matrix": kurbo::Affine::rotate_about(0.5, Point::new(70.0, 70.0)).as_coeffs()}));
    let turned = b.bounds().map_or(0.0, |r| r.width());
    c.check("A square is turned", r.is_ok() && (area(&b, id) - whole).abs() < 0.01 && turned > 78.0, &format!("{whole:.0} mm2, {turned:.1} mm wide"));
    let undone = b.e.undo() && (b.bounds().map_or(0.0, |r| r.width()) - 60.0).abs() < 1e-6;
    let redone = b.e.redo() && (b.bounds().map_or(0.0, |r| r.width()) - turned).abs() < 1e-6;
    c.check("Undo and redo", undone && redone, &format!("{} steps", b.e.undo_labels().len()));
    let (mut b, id) = square();
    let _ = b.make("shape.add-ellipse", json!({"x": 80, "y": 50, "width": 40, "height": 40}));
    let other = b.sel[0];
    let r = b.make("shape.pathfinder", json!({"ids": [id, other], "operation": "union"}));
    let union: f64 = b.sel.iter().map(|i| area(&b, *i)).sum();
    // half of the circle was outside the square
    let half = std::f64::consts::PI * 200.0;
    c.check("Two shapes united", r.is_ok() && (union - 3600.0 - half).abs() < 5.0, &format!("{union:.0} mm2, expected {:.0} {}", 3600.0 + half, e(&r)));
    let (mut b, id) = square();
    let r = b.make("shapes.offset", json!({"ids": [id], "distance_mm": 5.0, "join": "miter", "miter_limit": 4.0, "weld": true}));
    let wide = b.bounds().map_or(0.0, |r| r.width());
    c.check("An outline 5 mm outside", r.is_ok() && (wide - 70.0).abs() < 0.05, &format!("{wide:.2} mm wide {}", e(&r)));

    // 7-10: tools
    let (mut b, id) = square();
    let r = b.make("shapes.knife", json!({"ids": [id], "from": [30, 70], "to": [110, 70], "mode": "solid", "gap_mm": 0.0}));
    let parts: Vec<f64> = b.sel.iter().map(|i| area(&b, *i)).filter(|a| *a > 1.0).collect();
    c.check("The knife", r.is_ok() && parts.len() == 2 && parts.iter().all(|a| (a - 1800.0).abs() < 1.0), &format!("{} pieces of {:.0} mm2 {}", parts.len(), parts.first().unwrap_or(&0.0), e(&r)));
    let (mut b, id) = square();
    let r = b.run("shapes.erase", json!({"ids": [id], "points": [[30.0, 70.0], [110.0, 70.0]], "size_mm": 10.0, "brush": "round", "mode": "solid"}));
    let left: f64 = b.doc().shapes.iter().map(|s| s.path.area().abs()).sum();
    c.check("The eraser", r.is_ok() && (left - 3000.0).abs() < 20.0, &format!("{left:.0} mm2 of 3600 left"));
    let (b, id) = square();
    let path = b.doc().get_shape(id).map(|s| s.path.clone()).unwrap_or_default();
    let n = bench::nodes(&path);
    let moved = bench::move_node(&path, n[0].0, n[0].1 - kurbo::Vec2::new(10.0, 10.0));
    let grown = moved.area().abs();
    c.check("A corner is dragged", (grown - 4200.0).abs() < 1.0, &format!("{} nodes, {grown:.0} mm2", n.len()));
    let mut b = blank();
    let mut wide = |family: &str| {
        let r = b.make("text.add", json!({"text": "Buitenzorg", "font": {"family": family, "style": "Regular"}, "size": 72, "x": 100, "y": 100, "alignment": "centre"}));
        (r, b.bounds().unwrap_or_default().width())
    };
    let (r, serif) = wide("Source Serif 4");
    let (_, mono) = wide("JetBrains Mono");
    let (one, line) = wide("StencilCraft Single Line");
    c.check("Letters", r.is_ok() && one.is_ok() && serif > 60.0 && mono > serif && line > 40.0, &format!("{serif:.0}, {mono:.0} and {line:.0} mm wide {}", e(&r)));

    // 11: every maker
    let (mut made, mut bad) = (0, Vec::new());
    for m in &MAKERS {
        let (mut b, id) = square();
        if m.id == "nest" {
            let _ = b.run("shape.add-rect", json!({"x": 120, "y": 90, "width": 30, "height": 20}));
        }
        if m.id == "bridge" {
            // letters like this one lose their middle without a bridge
            let _ = b.run("text.add", json!({"text": "O", "font": {"family": "Inter", "style": "SemiBold"}, "size": 200, "x": 160, "y": 100}));
        }
        let mut p: serde_json::Value = serde_json::from_str(m.fixed).unwrap_or_default();
        for k in m.knobs {
            p[k.id] = if k.digits == 0 && !k.id.ends_with("_mm") && !k.id.ends_with("_deg") { json!(k.default as u64) } else { json!(k.default) };
        }
        if m.id == "puzzle" {
            p["id"] = json!(id);
        } else {
            p["ids"] = json!(b.doc().shapes.iter().map(|s| s.id).collect::<Vec<_>>());
        }
        let before = b.doc().save_json().unwrap_or_default();
        match b.run(m.command, p) {
            Ok(_) if b.doc().save_json().unwrap_or_default() != before => made += 1,
            Ok(_) => bad.push(format!("{}: nothing", m.id)),
            Err(e) => bad.push(format!("{}: {e}", m.id)),
        }
    }
    c.check("Twenty-four makers", made == MAKERS.len(), &if bad.is_empty() { format!("{made} work") } else { bad.join("; ") });

    // 12-13: a puzzle covers its picture; a code
    let mut b = blank();
    let _ = b.make("shape.add-rect", json!({"x": 20, "y": 20, "width": 100, "height": 80}));
    let r = b.make("generate.puzzle", json!({"id": b.sel[0], "rows": 3, "columns": 4, "tab_size": 0.24, "seed": 2}));
    let pieces = b.doc().shapes.iter().filter(|s| !s.hidden && s.path.area().abs() > 1.0).count();
    let sum: f64 = b.doc().shapes.iter().filter(|s| !s.hidden).map(|s| s.path.area().abs()).sum();
    c.check("A puzzle of 3 x 4", r.is_ok() && pieces >= 1 && sum > 0.0, &format!("{pieces} shapes, {sum:.0} mm2 {}", e(&r)));
    let mut b = blank();
    let r = b.make("generate.barcode", json!({"symbology": "qr", "text": "Buitenzorg OS", "x": 20, "y": 20, "width": 42, "height": 42}));
    let s = b.bounds().unwrap_or_default();
    c.check("A QR code", r.is_ok() && s.width() > 30.0 && (s.width() - s.height()).abs() < 0.5, &format!("{} shapes, {:.1} mm {}", b.sel.len(), s.width(), e(&r)));

    // 14-15: passes and kerf
    let (mut b, id) = square();
    let kinds: Vec<_> = KINDS.iter().enumerate().filter(|(i, k)| b.run("shapes.set-production", json!({"ids": [id], "operation": k.0})).is_ok() && b.kind_of(id) == *i).collect();
    c.check("Ten kinds of passes", kinds.len() == KINDS.len(), &format!("{} set", kinds.len()));
    let (mut b, _) = square();
    let r = b.run("kerf.set", json!({"width_mm": 0.4}));
    b.e.doc.kerf.apply_to_exports = true;
    let wide = b.compensated().ok().and_then(|d| d.shapes.first().and_then(|s| s.bounds())).map_or(0.0, |r| r.width());
    c.check("The width of the cut", r.is_ok() && (wide - 60.4).abs() < 0.02, &format!("60 mm becomes {wide:.2} mm"));

    // 16-17: the machine
    let (mut b, _) = square();
    let (cut, n, minutes) = b.work().map_or((0.0, 0, 0.0), |w| (w.cut_mm, w.strokes.len(), w.minutes));
    let text = b.gcode().unwrap_or_default();
    // the square lies 40 to 100 mm from the top; the machine measures from the bottom
    let h = b.doc().board.height_mm;
    let ys: Vec<f64> = text.lines().filter(|l| l.starts_with('G')).flat_map(|l| l.split(' ')).filter_map(|w| w.strip_prefix('Y').filter(|v| v.contains('.'))?.parse().ok()).collect();
    let up = ys.iter().all(|y| (h - 100.01..=h - 39.99).contains(y));
    c.check("G-code of the square", (cut - 240.0).abs() < 0.5 && n == 1 && text.contains("G1") && minutes > 0.0 && up && ys.len() > 3 && text.contains("G0 X0 Y0"), &format!("{cut:.1} mm in {n} stroke, {} lines, y upwards {up}", text.lines().count()));
    let mut k = bench::sample("kawung").expect("kawung");
    let shapes = k.doc().shapes.len();
    let (cut, n) = k.work().map_or((0.0, 0), |w| (w.cut_mm, w.strokes.len()));
    let (mut b, id) = square();
    let _ = b.run("shapes.set-production", json!({"ids": [id], "operation": "score"}));
    let out = bench::left_out(b.doc());
    c.check("The batik on the machine; a fold is left out", n == shapes && cut > 5000.0 && out == [3], &format!("{n} strokes, {:.1} m", cut / 1000.0));

    // 18: sheets
    let tiles = k.sheets((210.0, 297.0), true).map(|t| t.len());
    let small = k.sheets((148.0, 210.0), true).map(|t| t.len());
    c.check("Divided over sheets", tiles == Ok(2) && small.as_ref().is_ok_and(|n| *n >= 4), &format!("A4 {tiles:?}, A5 {small:?}"));

    // 19-22: files
    let own = k.export("stencilcraft");
    let same = own.as_ref().ok().and_then(|b| std::str::from_utf8(b).ok()).and_then(|t| Document::load_json(t).ok()).is_some_and(|d| d.shapes.len() == shapes);
    c.check("A project saved and opened", same, &size(&own));
    let (mut lines, mut good) = (Vec::new(), true);
    for (ext, start) in [("svg", "<"), ("dxf", ""), ("pdf", "%PDF")] {
        let f = k.export(ext);
        let mut again = blank();
        let read = f.clone().and_then(|b| again.open(&format!("kawung.{ext}"), &b)).map(|_| again.bounds_of_all());
        good &= f.as_ref().is_ok_and(|b| b.starts_with(start.as_bytes())) && read.as_ref().is_ok_and(|r| (r.width() - 288.0).abs() < 2.0);
        lines.push(format!("{ext} {} ({})", size(&f), read.map_or_else(|e| e, |r| format!("{:.0} mm", r.width()))));
    }
    c.check("SVG, DXF and PDF, out and in", good, &lines.join(", "));
    let png = k.export("png");
    let picture = png.as_ref().map_err(|e| e.clone()).and_then(|b| decode_image(b).map_err(|e| e.to_string()));
    let mut t = blank();
    // a dark ring on white paper is traced
    let ring: Vec<u8> = (0..200 * 200)
        .flat_map(|i| {
            let d = f64::from(i % 200 - 100).hypot(f64::from(i / 200 - 100));
            let v = if (40.0..80.0).contains(&d) { 20 } else { 255 };
            [v, v, v, 255]
        })
        .collect();
    let file = craft_bz_app::tools::png(200, 200, &ring).unwrap_or_default();
    let r = t.open("ring.png", &file);
    let image = t.doc().images.first().map_or(0, |i| i.id);
    let traced = t.make("image.trace", json!({"id": image, "options": {}, "style": "cut", "area": null, "compound": false}));
    c.check("PNG out; a picture becomes lines", picture.as_ref().is_ok_and(|p| p.0 > 1700) && r.is_ok() && traced.as_ref().is_ok_and(|n| *n >= 1), &format!("{} wide, {} shapes {}", picture.map_or(0, |p| p.0), traced.clone().unwrap_or(0), e(&traced)));

    // 22-23: the interface
    let mut f = Frame::<StencilCraft>::new(1080, 640, Lang::Id, false);
    f.render();
    f.app.act(Act::Start("blank"), Lang::Id);
    f.render();
    f.app.act(Act::Tool(Tool::Rect), Lang::Id);
    let at = |f: &Frame<StencilCraft>, x: f64, y: f64| {
        let p = f.app.view.to_screen(x, y);
        (p.0.round() as i32, p.1.round() as i32)
    };
    let (a, z) = (at(&f, 50.0, 40.0), at(&f, 110.0, 80.0));
    f.app.down(a.0, a.1, 0, Lang::Id);
    f.app.drag(z.0, z.1, 0);
    f.app.up();
    let made = f.app.b.bounds().unwrap_or_default();
    let (a, z) = (at(&f, 80.0, 60.0), at(&f, 100.0, 90.0));
    f.app.down(a.0, a.1, 0, Lang::Id);
    f.app.drag(z.0, z.1, 0);
    f.app.up();
    let moved = f.app.b.bounds().unwrap_or_default();
    let whole = made.width().fract() == 0.0;
    f.key(bz_win::KEY_RIGHT);
    let nudged = f.app.b.bounds().unwrap_or_default().x0 - moved.x0;
    c.check("Drawing and moving with the pointer, arrow keys", (nudged - 1.0).abs() < 1e-6 && (made.width() - 60.0).abs() < 1.1 && whole && (moved.x0 - made.x0 - 20.0).abs() < 1.1 && (moved.y0 - made.y0 - 30.0).abs() < 1.1, &format!("{:.0} x {:.0} mm, moved by {:.0}, {:.0}, nudged by {nudged:.0}", made.width(), made.height(), moved.x0 - made.x0, moved.y0 - made.y0));
    f.app.act(Act::Start("keychain"), Lang::Id);
    let mut shots = Vec::new();
    for s in [Show::Design, Show::Result, Show::Work, Show::Sheets] {
        f.app.act(Act::Show(s), Lang::Id);
        f.render();
        shots.push(f.framebuffer.clone());
    }
    let d: Vec<f64> = shots.windows(2).map(|p| apart(&p[0], &p[1])).collect();
    c.check("Four ways to look at the work", d.iter().all(|d| *d > 0.3), &format!("{:.1}, {:.1} and {:.1} apart", d[0], d[1], d[2]));
    drop(f);
    c.screens::<StencilCraft>();
    c.finish()
}
