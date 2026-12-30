//! VectorCraft for Buitenzorg OS — Flagship Pure-Rust Bézier Illustration & Pathfinder Studio.
//! Powered by `storytold/vectorcraft` v0.25.3 (`vectorcraft-doc`, `vectorcraft-render`,
//! `vectorcraft-text`, `vectorcraft-svg`, `vectorcraft-pdf`), `craft-geom` / `craft-pathops` and
//! `craft-bz-ui` 5-Tab Office Ribbon + Multi-Screen Responsive Chrome (Phone / Tablet / Desktop / TV).

use craft_bz_ui::win as bz_win;
mod i18n;
mod project;
mod ui;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use craft_geom::{Affine, Point, Rect};
use craft_pathops::PathfinderOp;
use i18n::Lang;
use ui::{Action, Focus, PathCmd, Shape, VectorCraftApp};
use vectorcraft_color::GradientKind;

fn main() {
    // Keep the CPU rasterizer single-threaded so execution is deterministic and deadlock-free on
    // Buitenzorg OS's POSIX futex runtime under QEMU.
    let _ = rayon::ThreadPoolBuilder::new().num_threads(1).build_global();

    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut outline = false;
    let mut shapes = false;
    let mut drawer = false;
    let mut pen_demo = false;
    let mut focus: Option<Focus> = None;
    let mut select: Option<String> = None;
    let mut pathfinder: Option<PathfinderOp> = None;
    let mut ribbon_tab: Option<usize> = None;
    let mut zoom: Option<i32> = None;
    let mut open: Option<String> = None;
    let mut export: Option<String> = None;
    let mut device_override = DeviceOverride::Auto;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        let next = args.get(i + 1).cloned();
        let mut used = true;
        match (args[i].as_str(), next) {
            ("--lang", Some(v)) => lang = Lang::from_arg(&v),
            ("--theme", Some(v)) => dark = !v.eq_ignore_ascii_case("light"),
            ("--ribbon-tab", Some(v)) => ribbon_tab = v.parse().ok(),
            ("--zoom", Some(v)) => zoom = v.parse().ok(),
            ("--focus", Some(v)) => {
                focus = Some(match v.to_ascii_lowercase().as_str() {
                    "poster" => Focus::Poster,
                    "lab" => Focus::Lab,
                    _ => Focus::All,
                });
            }
            ("--select", Some(v)) => select = Some(v.to_ascii_lowercase()),
            ("--pathfinder", Some(v)) => {
                pathfinder = match v.to_ascii_lowercase().as_str() {
                    "unite" => Some(PathfinderOp::Unite),
                    "minus" | "minus-front" => Some(PathfinderOp::MinusFront),
                    "intersect" => Some(PathfinderOp::Intersect),
                    "exclude" => Some(PathfinderOp::Exclude),
                    "divide" => Some(PathfinderOp::Divide),
                    _ => None,
                };
            }
            ("--open", Some(v)) => open = Some(v),
            ("--export", Some(v)) => export = Some(v),
            ("--device", Some(v)) => device_override = DeviceOverride::from_arg(&v),
            ("--size", Some(v)) => {
                if let (Ok(w), Some(Ok(h))) = (v.parse::<u32>(), args.get(i + 2).map(|s| s.parse::<u32>())) {
                    width = w.clamp(380, 1260);
                    height = h.clamp(420, 700);
                    i += 1;
                }
            }
            (flag, _) => {
                used = false;
                match flag {
                    "--selftest" => selftest = true,
                    "--outline" => outline = true,
                    "--shapes-demo" => shapes = true,
                    "--pen-demo" => pen_demo = true,
                    "--drawer" => drawer = true,
                    _ => {}
                }
            }
        }
        i += if used { 2 } else { 1 };
    }

    if selftest {
        std::process::exit(run_selftest());
    }

    let mut app = VectorCraftApp::new(width, height, lang, dark);
    if let Some(p) = open {
        match app.open_file(&p) {
            Ok(n) => println!("VECTORCRAFT: OPENED {p} ({n} objects)"),
            Err(e) => {
                eprintln!("VECTORCRAFT: OPEN ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if let Some(f) = focus {
        app.apply_action(Action::Focus(f));
    }
    if shapes {
        for s in [Shape::Rect, Shape::Star, Shape::Polygon, Shape::Ellipse, Shape::Spiral] {
            app.apply_action(Action::Insert(s));
        }
    }
    if let Some(op) = pathfinder {
        app.apply_action(Action::SelectPair);
        app.apply_action(Action::Pathfind(op));
    }
    if let Some(s) = select {
        match s.as_str() {
            "pair" => app.apply_action(Action::SelectPair),
            "pen" => app.apply_action(Action::Select(app.ids.pen)),
            "bloom" => app.apply_action(Action::Select(app.ids.bloom)),
            "title" => app.apply_action(Action::Select(app.ids.title)),
            "a" => app.apply_action(Action::Select(app.ids.shape_a)),
            _ => app.apply_action(Action::Select(app.ids.shape_b)),
        }
    }
    if outline {
        app.apply_action(Action::ToggleOutline);
    }
    if let Some(z) = zoom {
        app.zoom_pct = z.clamp(40, 400);
    }
    if let Some(p) = export {
        match app.export_to_path(&p) {
            Ok(n) => {
                println!("VECTORCRAFT: EXPORTED {p} ({n} bytes)");
                return;
            }
            Err(e) => {
                eprintln!("VECTORCRAFT: EXPORT ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    if drawer {
        app.apply_action(Action::ToggleDrawer);
    }
    if pen_demo {
        app.apply_action(Action::TogglePen);
        let x0 = project::LAB.x0;
        for (x, y) in [(60.0, 640.0), (180.0, 300.0), (330.0, 560.0), (470.0, 250.0), (640.0, 520.0)] {
            app.pen_click(Point::new(x0 + x, y));
        }
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("VectorCraft — Buitenzorg OS", width, height) else {
        println!("VECTORCRAFT: HEADLESS FRAME READY ({width}x{height})");
        #[cfg(not(all(target_os = "linux", target_env = "musl")))]
        if let Ok(p) = std::env::var("VECTORCRAFT_FRAME_DUMP") {
            let _ = std::fs::write(p, &app.framebuffer);
        }
        return;
    };

    win.track_drag(true);
    win.present_rgba(&app.framebuffer);
    println!("VECTORCRAFT: FRAME READY");

    loop {
        let mut got = false;
        while let Some(ev) = win.poll_event() {
            // a drag says itself whether it changed anything
            got |= !matches!(ev, WinEvent::Drag { .. } | WinEvent::Up { .. });
            match ev {
                WinEvent::Close => return,
                WinEvent::Resize { w, h } => {
                    if w > 0 && h > 0 {
                        win.resize(w as u32, h as u32);
                        app.resize(w as u32, h as u32);
                    }
                }
                WinEvent::Down { x, y, button: bz_win::BUTTON_LEFT, mods } => app.press(x, y, mods & bz_win::MOD_SHIFT != 0),
                WinEvent::Drag { x, y, .. } => got |= app.handle_drag(x, y),
                WinEvent::Up { .. } => app.end_drag(),
                WinEvent::Wheel { dy } => app.handle_wheel(dy),
                WinEvent::Key(k) => {
                    if app.handle_key(k) {
                        return;
                    }
                }
                _ => {}
            }
        }
        if got {
            app.render_frame();
            win.present_rgba(&app.framebuffer);
        } else {
            bz_win::sleep_ms(16);
        }
    }
}

fn run_selftest() -> i32 {
    println!("=== VectorCraft v0.25.3 Self-Test (storytold/vectorcraft + craft-bz-ui) ===");
    let mut passed = 0usize;
    let total = 13usize;

    let mut check = |name: &str, ok: bool, detail: &str| {
        if ok {
            passed += 1;
            println!("  [PASS] {name}: {detail}");
        } else {
            println!("  [FAIL] {name}: {detail}");
        }
        let _ = std::io::Write::flush(&mut std::io::stdout());
    };

    // 1. Font database: both bundled OFL faces are registered, and type gets real ink
    let faces = project::register_fonts();
    let mut app = VectorCraftApp::new(1080, 640, Lang::Id, true);
    let ink = app.doc.node(app.ids.title).and_then(project::bounds).unwrap_or(Rect::ZERO);
    check("01. vectorcraft-text fonts & layout", faces == 2 && ink.width() > 250.0 && ink.height() > 50.0, &format!("{faces} faces, title ink {:.0}x{:.0} pt", ink.width(), ink.height()));

    // 2. Document: two artboards, five layers
    let n = app.object_count();
    check("02. vectorcraft-doc artwork", app.doc.artboards.len() == 2 && app.doc.layers.len() == 5 && n > 150, &format!("{} artboards, {} layers, {n} objects", app.doc.artboards.len(), app.doc.layers.len()));

    // 3. The four shape modes against exact areas of two overlapping 100x100 squares (overlap 50x100)
    let sq = |x: f64| craft_geom::shapes::rectangle(Rect::new(x, 0.0, x + 100.0, 100.0));
    let area = |op| project::combine(op, &[sq(0.0), sq(50.0)]).iter().map(|p| craft_geom::Shape::area(&p.to_bezpath()).abs()).sum::<f64>();
    let got = [area(PathfinderOp::Unite), area(PathfinderOp::MinusFront), area(PathfinderOp::Intersect), area(PathfinderOp::Exclude)];
    let ok = got.iter().zip([15000.0, 5000.0, 5000.0, 10000.0]).all(|(a, b)| (a - b).abs() < 5.0);
    check("03. craft-pathops shape modes", ok, &format!("Unite/Minus/Intersect/Exclude = {got:.0?}"));

    // 4. Live CPU canvas: both artboards painted, and the sun is where it was drawn
    let cov = app.canvas_coverage(820, 480);
    let sun = app.pixel_at(820, 480, Point::new(392.0, 232.0));
    check("04. vectorcraft-render CPU canvas", cov > 0.4 && cov < 0.99 && sun[0] > 230 && sun[1] > 170, &format!("{:.1}% painted, sun rgb {sun:?}", cov * 100.0));

    // 5. Pathfinder on the canvas: A and B become one shape, undo brings both back
    app.apply_action(Action::SelectPair);
    let pair = app.sel.len();
    app.apply_action(Action::Pathfind(PathfinderOp::Unite));
    let one = app.object_count();
    app.apply_action(Action::Undo);
    let back = app.object_count();
    app.apply_action(Action::Redo);
    let again = app.object_count();
    app.apply_action(Action::ResetDoc);
    check("05. Pathfinder Unite + undo/redo", pair == 2 && one == n - 1 && back == n && again == one, &format!("{n} -> {one} -> undo {back} -> redo {again}"));

    // 6. Bézier pen: five clicks make a smooth curve through every point
    app.apply_action(Action::TogglePen);
    let pts = [(40.0, 40.0), (120.0, 160.0), (220.0, 60.0), (320.0, 180.0), (420.0, 70.0)].map(|(x, y)| Point::new(x, y));
    for p in pts {
        app.pen_click(p);
    }
    app.apply_action(Action::FinishPen);
    let path = app.sel.first().and_then(|&id| app.doc.node(id)).and_then(|n| n.path_data()).cloned().unwrap_or_default();
    let smooth = path.anchors().filter(|(_, _, a)| a.has_in() && a.has_out()).count();
    let through = path.anchors().zip(pts).all(|((_, _, a), p)| a.p.distance(p) < 1e-6);
    check("06. Bézier pen tool", path.anchor_count() == 5 && smooth == 3 && through, &format!("{} anchors, {smooth} smooth", path.anchor_count()));

    // 7. Path operations: offset grows a 100 pt circle by 6 pt on each side, outlining makes a ring
    let c = project::circle(0.0, 0.0, 50.0);
    let grown = craft_pathops::offset_path(&c, 6.0, craft_pathops::Join::Round, 4.0).bounds().unwrap_or(Rect::ZERO);
    let ring = craft_geom::Shape::area(&craft_pathops::outline_stroke(&c, 10.0, craft_pathops::Cap::Round, craft_pathops::Join::Round, 4.0).to_bezpath()).abs();
    app.apply_action(Action::Select(app.ids.pen));
    app.apply_action(Action::Path(PathCmd::OutlineStroke));
    let filled = app.doc.node(app.ids.pen).is_some_and(|n| !n.appearance.fill_paint().is_none() && n.appearance.stroke_width() == 0.0);
    check("07. Offset path & outline stroke", (grown.width() - 112.0).abs() < 0.5 && (ring - 1000.0 * std::f64::consts::PI).abs() < 20.0 && filled, &format!("width {:.1}, ring area {ring:.0}", grown.width()));

    // 8. Insert shapes, gradient, stroke, shadow, duplicate, rotate
    app.apply_action(Action::ResetDoc);
    for s in [Shape::Rect, Shape::Ellipse, Shape::Polygon, Shape::Spiral, Shape::Text, Shape::Star] {
        app.apply_action(Action::Insert(s));
    }
    app.apply_action(Action::Gradient(GradientKind::Radial));
    app.apply_action(Action::StrokeDelta(3.0));
    app.apply_action(Action::ToggleShadow);
    app.apply_action(Action::Duplicate);
    app.apply_action(Action::Rotate);
    let star = app.sel.first().and_then(|&id| app.doc.node(id)).cloned();
    let look = star.as_ref().map(ui::paint_of).unwrap_or_default();
    let width = star.as_ref().map_or(0.0, |n| n.appearance.stroke_width());
    let added = app.object_count() - n;
    check("08. Insert, gradient, stroke, shadow", added == 7 && look.starts_with("Radial #FDE68A") && width == 5.0 && app.has_shadow(), &format!("+{added} objects, {look}, stroke {width} pt"));
    app.apply_action(Action::ResetDoc);

    // 9. SVG export, read back as the same picture
    let svg = project::export_svg(&app.doc, 0);
    let (dist, count) = match project::open_bytes("poster.svg", svg.as_bytes()) {
        Ok(back) => {
            let mut r = vectorcraft_render::Renderer::new();
            let mut shot = |d: &vectorcraft_doc::Document| project::render_view(&mut r, d, 270, 360, Affine::scale(0.5), false, [255, 255, 255]);
            let (a, b) = (shot(&app.doc), shot(&back));
            let mut n = 0;
            back.layers.iter().for_each(|l| l.walk(&mut |_| n += 1));
            (a.iter().zip(&b).map(|(x, y)| x.abs_diff(*y) as f64).sum::<f64>() / a.len() as f64, n)
        }
        Err(e) => {
            println!("         svg import: {e}");
            (255.0, 0)
        }
    };
    check("09. vectorcraft-svg round trip", svg.contains("<svg") && svg.contains("inearGradient") && dist < 4.0, &format!("{} bytes, {count} objects read back, mean difference {dist:.2}/255", svg.len()));

    // 10. PDF export: one page per artboard
    let pdf = project::export_pdf(&app.doc, vec![0, 1]);
    let bytes = pdf.as_ref().map_or(0, Vec::len);
    let pages = pdf.as_ref().ok().and_then(|b| project::open_bytes("poster.pdf", b).ok()).map_or(0, |d| d.artboards.len());
    check("10. vectorcraft-pdf export", pdf.as_ref().is_ok_and(|b| b.starts_with(b"%PDF-")) && bytes > 10_000 && pages == 2, &format!("{bytes} bytes, {pages} pages read back {}", pdf.err().unwrap_or_default()));

    // 11. PNG export of the poster, then light + English + phone chrome with the drawer open
    let mut r = vectorcraft_render::Renderer::new();
    let png = project::export_png(&mut r, &app.doc, 0, 1.0).unwrap_or_default();
    let size = png.get(16..24).map(|b| (u32::from_be_bytes([b[0], b[1], b[2], b[3]]), u32::from_be_bytes([b[4], b[5], b[6], b[7]])));
    app.apply_action(Action::ToggleTheme);
    app.apply_action(Action::ToggleLang);
    app.resize(430, 660);
    app.apply_action(Action::ToggleDrawer);
    app.render_frame();
    let phone = !app.dark && app.lang == Lang::En && app.device_class() == DeviceClass::Phone && app.drawer_open();
    check("11. PNG export + Light EN Phone 430x660", size == Some((540, 720)) && phone, &format!("PNG {size:?} {} bytes, phone chrome {phone}", png.len()));

    // 12. 10-foot TV chrome
    app.resize(1440, 820);
    app.render_frame();
    check("12. Responsive TV 10-Foot 1440x820 mode", app.device_class() == DeviceClass::Tv, "TV 10ft chrome OK");

    // 13. The mouse: drag one object, Shift-click a second and drag both, undo, drag the empty pasteboard
    app = VectorCraftApp::new(1080, 640, Lang::Id, true);
    app.apply_action(Action::Focus(Focus::Lab));
    app.render_frame();
    let at = |app: &VectorCraftApp, id| app.doc.node(id).and_then(project::bounds).unwrap_or(Rect::ZERO);
    let (a, b) = (app.ids.shape_a, app.ids.shape_b);
    let (a0, b0) = (at(&app, a), at(&app, b));
    // a point of A that B does not cover
    let (x, y) = app.to_screen(Point::new(a0.x0 + 12.0, a0.center().y));
    app.press(x, y, false);
    let picked = app.sel == [a];
    let still = !app.handle_drag(x + 1, y);
    app.handle_drag(x + 30, y + 20);
    app.end_drag();
    let step = at(&app, a).origin() - a0.origin();
    let ratio = step.x / step.y;
    app.apply_action(Action::Undo);
    let undone = (at(&app, a).origin() - a0.origin()).hypot() < 1e-6;
    app.render_frame();
    // inside the star, to the right of A
    let (bx, by) = app.to_screen(Point::new(b0.center().x + 24.0, b0.center().y));
    app.press(x, y, false);
    app.press(bx, by, true);
    let pair = app.sel.len() == 2;
    app.handle_drag(bx + 24, by);
    app.end_drag();
    let both = (at(&app, a).x0 - a0.x0 - (at(&app, b).x0 - b0.x0)).abs() < 1e-6 && at(&app, b).x0 > b0.x0;
    app.render_frame();
    let corner = app.to_screen(Point::ZERO);
    // a place on the pasteboard with no object under it
    let (px, py) = (200..600).step_by(9).flat_map(|y| (4..800).step_by(9).map(move |x| (x, y))).find(|&(x, y)| app.on_canvas(x, y) && app.hit_test(app.to_doc(x, y)).is_none()).unwrap_or((3, 330));
    app.press(px, py, false);
    app.handle_drag(px + 30, py + 10);
    app.end_drag();
    app.render_frame();
    let now = app.to_screen(Point::ZERO);
    let panned = (now.0 - corner.0 - 30).abs() <= 1 && (now.1 - corner.1 - 10).abs() <= 1;
    check("13. Mouse drag, Shift select, pan, undo", picked && still && (ratio - 1.5).abs() < 0.01 && undone && pair && both && panned, &format!("moved {:.0} x {:.0} pt, undone={undone}, pair={both}, panned={panned} from ({px}, {py})", step.x, step.y));

    println!("=== Result: {passed}/{total} passed ===");
    if passed == total {
        println!("MILESTONE: VECTORCRAFT OK");
        0
    } else {
        1
    }
}
