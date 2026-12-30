//! FigCraft for Buitenzorg OS — Flagship Pure-Rust UI/UX Design Tool, Auto-Layout & Prototype Studio.
//! Powered by `storytold/figcraft` v0.21.0 (`figcraft-doc`, `figcraft-layout`, `figcraft-text`,
//! `figcraft-render`, `figcraft-svg`, `figcraft-pdf`) and `craft-bz-ui` 5-Tab Office Ribbon
//! + Multi-Screen Responsive Chrome (Phone / Tablet / Desktop / TV).

use craft_bz_ui::win as bz_win;
mod i18n;
mod project;
mod ui;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use figcraft_doc::LayoutMode;
use i18n::Lang;
use ui::{Action, FigCraftApp, Focus, Shape};

fn main() {
    // Keep the CPU rasterizer single-threaded so execution is deterministic and deadlock-free on
    // Buitenzorg OS's POSIX futex runtime under QEMU.
    let _ = rayon::ThreadPoolBuilder::new().num_threads(1).build_global();

    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut outline = false;
    let mut vertical = false;
    let mut shapes = false;
    let mut drawer = false;
    let mut focus: Option<Focus> = None;
    let mut select: Option<String> = None;
    let mut ribbon_tab: Option<usize> = None;
    let mut export: Option<String> = None;
    let mut device_override = DeviceOverride::Auto;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        match args[i].as_str() {
            "--selftest" => selftest = true,
            "--outline" => outline = true,
            "--vertical" => vertical = true,
            "--shapes-demo" => shapes = true,
            "--drawer" => drawer = true,
            "--lang" if i + 1 < args.len() => {
                i += 1;
                lang = Lang::from_arg(&args[i]);
            }
            "--theme" if i + 1 < args.len() => {
                i += 1;
                dark = !args[i].eq_ignore_ascii_case("light");
            }
            "--ribbon-tab" if i + 1 < args.len() => {
                i += 1;
                ribbon_tab = args[i].parse().ok();
            }
            "--focus" if i + 1 < args.len() => {
                i += 1;
                focus = Some(match args[i].to_ascii_lowercase().as_str() {
                    "mobile" | "seluler" => Focus::Mobile,
                    "components" | "library" | "komponen" => Focus::Components,
                    "dashboard" | "dasbor" => Focus::Dashboard,
                    _ => Focus::All,
                });
            }
            "--select" if i + 1 < args.len() => {
                i += 1;
                select = Some(args[i].to_ascii_lowercase());
            }
            "--export" if i + 1 < args.len() => {
                i += 1;
                export = Some(args[i].clone());
            }
            "--device" if i + 1 < args.len() => {
                i += 1;
                device_override = DeviceOverride::from_arg(&args[i]);
            }
            "--size" if i + 2 < args.len() => {
                if let (Ok(w), Ok(h)) = (args[i + 1].parse::<u32>(), args[i + 2].parse::<u32>()) {
                    width = w.clamp(380, 1260);
                    height = h.clamp(420, 700);
                }
                i += 2;
            }
            _ => {}
        }
        i += 1;
    }

    if selftest {
        std::process::exit(run_selftest());
    }

    let mut app = FigCraftApp::new(width, height, lang, dark);
    if let Some(f) = focus {
        app.apply_action(Action::Focus(f));
    }
    if vertical {
        app.apply_action(Action::ToggleDirection);
    }
    if shapes {
        for s in [Shape::Rect, Shape::Star, Shape::Polygon, Shape::Boolean, Shape::Ellipse] {
            app.apply_action(Action::Insert(s));
        }
    }
    if let Some(s) = select {
        let id = match s.as_str() {
            "actions" => app.ids.actions,
            "transactions" => app.ids.tx_list,
            "logo" => app.ids.logo_bool,
            "kpi" => app.ids.kpis[0],
            _ => app.ids.hero,
        };
        app.apply_action(Action::Select(id));
    }
    if outline {
        app.apply_action(Action::ToggleOutline);
    }
    if let Some(p) = export {
        match app.export_to_path(&p) {
            Ok(n) => {
                println!("FIGCRAFT: EXPORTED {p} ({n} bytes)");
                return;
            }
            Err(e) => {
                eprintln!("FIGCRAFT: EXPORT ERROR: {e}");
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
    app.render_frame();

    let Some(mut win) = NativeWindow::open("FigCraft — Buitenzorg OS", width, height) else {
        println!("FIGCRAFT: HEADLESS FRAME READY ({width}x{height})");
        #[cfg(not(all(target_os = "linux", target_env = "musl")))]
        if let Ok(p) = std::env::var("FIGCRAFT_FRAME_DUMP") {
            let _ = std::fs::write(p, &app.framebuffer);
        }
        return;
    };

    win.track_drag(true);
    win.present_rgba(&app.framebuffer);
    println!("FIGCRAFT: FRAME READY");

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
                WinEvent::Down { x, y, button: bz_win::BUTTON_LEFT, .. } => app.handle_click(x, y),
                WinEvent::Drag { x, y, .. } => got |= app.handle_drag(x, y),
                WinEvent::Up { .. } => app.end_drag(),
                WinEvent::Wheel { dy } => app.handle_wheel(dy),
                WinEvent::Key(k) => {
                    if k == 27 || k == b'q' as u32 {
                        return;
                    }
                    app.handle_key(k);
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
    println!("=== FigCraft v0.21.0 Self-Test (storytold/figcraft + craft-bz-ui) ===");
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

    // 1. Font database: the three bundled OFL faces are registered with figcraft-text
    let f = project::faces();
    check("01. figcraft-text font database", f.count == 3 && f.family.contains("Inter") && f.mono_family.contains("JetBrains"), &format!("{} faces: {} / {}", f.count, f.family, f.mono_family));

    // 2. Design file: 3 frames in one page scene graph
    let mut app = FigCraftApp::new(1080, 640, Lang::Id, true);
    let frames = app.doc.node(app.ids.page).map_or(0, |n| n.children.len());
    check("02. figcraft-doc scene graph", frames == 3 && app.node_count() > 100, &format!("{frames} frames, {} nodes", app.node_count()));

    // 3. Auto Layout placed the four quick-action pills left to right with a 12 px gap
    let gap = app.pill_gaps();
    check("03. Auto Layout horizontal, gap 12", gap.len() == 3 && gap.iter().all(|g| (g.0 - 12.0).abs() < 0.5), &format!("{gap:?}"));

    // 4. Live CPU canvas has all three frames on it
    let cov = app.canvas_coverage(820, 480);
    check("04. figcraft-render CPU canvas", cov > 0.25 && cov < 0.99, &format!("{:.1}% of the canvas painted", cov * 100.0));

    // 5. Auto Layout switched to vertical and gap raised: the pills stack
    app.apply_action(Action::ToggleDirection);
    app.apply_action(Action::GapDelta(8.0));
    let mode = app.doc.node(app.ids.actions).and_then(|n| n.layout.as_ref()).map(|a| a.mode);
    let v = app.pill_gaps();
    check("05. Auto Layout to vertical, gap 20", mode == Some(LayoutMode::Vertical) && v.len() == 3 && v.iter().all(|g| (g.1 - 20.0).abs() < 0.5), &format!("{v:?}"));
    app.apply_action(Action::ResetDoc);

    // 6. Boolean group: the hole of the logo is empty, its body is painted
    let (body, hole) = app.logo_probe();
    check("06. Boolean Subtract/Union logo", body && !hole, &format!("body painted={body}, hole painted={hole}"));

    // 7. Insert star, polygon and boolean shapes, then recolor the selection
    let before = app.node_count();
    for s in [Shape::Rect, Shape::Ellipse, Shape::Star, Shape::Polygon, Shape::Text, Shape::Boolean] {
        app.apply_action(Action::Insert(s));
    }
    app.apply_action(Action::Recolor(1));
    let added = app.node_count() - before;
    check("07. Insert 6 shapes & recolor", added == 8 && app.selected_fill_hex() == Some("10B981".into()), &format!("+{added} nodes, fill {:?}", app.selected_fill_hex()));

    // 8. SVG export carries the frames as real markup
    let svg = project::export_svg(&app.doc, &app.export_targets()).unwrap_or_default();
    check("08. figcraft-svg export", svg.starts_with("<svg") && svg.trim_end().ends_with("</svg>") && svg.contains("<path") && svg.contains("inearGradient"), &format!("{} bytes", svg.len()));

    // 9. PDF export through krilla
    let pdf = project::export_pdf(&app.doc, &app.export_targets()).unwrap_or_default();
    check("09. figcraft-pdf export", pdf.starts_with(b"%PDF-") && pdf.len() > 5_000, &format!("{} bytes", pdf.len()));

    // 10. PNG export of the mobile frame
    let png = project::export_png(&app.doc, app.ids.page, app.ids.mobile).unwrap_or_default();
    check("10. PNG frame export", png.starts_with(b"\x89PNG\r\n\x1a\n") && png.len() > 10_000, &format!("{} bytes", png.len()));

    // 11. Light + English + phone chrome with the drawer open
    app.apply_action(Action::ToggleTheme);
    app.apply_action(Action::ToggleLang);
    app.resize(430, 660);
    app.apply_action(Action::ToggleDrawer);
    app.render_frame();
    check(
        "11. Light EN + Phone 430x660 + drawer",
        !app.dark && app.lang == Lang::En && app.device_class() == DeviceClass::Phone && app.drawer_open(),
        "Phone chrome OK",
    );

    // 12. 10-foot TV chrome
    app.resize(1440, 820);
    app.render_frame();
    check("12. Responsive TV 10-Foot 1440x820 mode", app.device_class() == DeviceClass::Tv, "TV 10ft chrome OK");

    // 13. The mouse: a layer dragged 40 x 25 px, a pill dragged past the others in its Auto Layout, undo of both
    app = FigCraftApp::new(1080, 640, Lang::Id, true);
    app.apply_action(Action::Insert(Shape::Rect));
    let rect = app.selected.unwrap_or(app.ids.hero);
    app.render_frame();
    let start = app.screen_center(rect).unwrap_or_default();
    app.handle_click(start.0, start.1);
    let still = !app.handle_drag(start.0 + 1, start.1);
    app.handle_drag(start.0 + 20, start.1 + 10);
    app.handle_drag(start.0 + 40, start.1 + 25);
    app.end_drag();
    app.render_frame();
    let end = app.screen_center(rect).unwrap_or_default();
    let moved = (end.0 - start.0 - 40).abs() <= 1 && (end.1 - start.1 - 25).abs() <= 1;
    app.apply_action(Action::Undo);
    let back = app.screen_center(rect) == Some(start);
    let order = |app: &FigCraftApp| app.doc.node(app.ids.actions).map(|n| n.children.clone()).unwrap_or_default();
    let before = order(&app);
    let (first, last) = (before[0], before[before.len() - 1]);
    app.apply_action(Action::Select(first));
    let (a, b) = (app.screen_center(first).unwrap_or_default(), app.screen_center(last).unwrap_or_default());
    app.handle_click(a.0, a.1);
    app.handle_drag(b.0 + 6, b.1);
    app.end_drag();
    let reordered = before.len() > 1 && order(&app).last() == Some(&first);
    app.apply_action(Action::Undo);
    check("13. Mouse drag, Auto Layout order, undo", still && moved && back && reordered && order(&app) == before, &format!("{start:?} -> {end:?}, undone={back}, reordered={reordered}"));

    println!("=== Result: {passed}/{total} passed ===");
    if passed == total {
        println!("MILESTONE: FIGCRAFT OK");
        0
    } else {
        1
    }
}
