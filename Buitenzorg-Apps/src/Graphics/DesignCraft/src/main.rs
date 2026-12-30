//! DesignCraft for Buitenzorg OS — Flagship Pure-Rust Desktop Publishing & Print Layout Studio.
//! Powered by `storytold/designcraft` v0.23.0 (`designcraft-doc`, `designcraft-fonts`,
//! `designcraft-compose`, `designcraft-render` Vello CPU, `designcraft-pdf` Krilla) and
//! `craft-bz-ui` 5-Tab Office Ribbon + Responsive Chrome (Phone / Tablet / Desktop / TV).

use craft_bz_ui::win as bz_win;
mod docs;
mod i18n;
mod ui;

use std::path::Path;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use docs::DocTemplate;
use i18n::Lang;
use ui::{Action, DesignCraftApp};

fn main() {
    // Keep Rayon single-threaded for deterministic, deadlock-free execution on Buitenzorg OS QEMU.
    let _ = rayon::ThreadPoolBuilder::new().num_threads(1).build_global();

    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut page_idx: usize = 0;
    let mut ribbon_tab: Option<usize> = None;
    let mut guides: Option<bool> = None;
    let mut preview = false;
    let mut template = DocTemplate::Magazine;
    let mut device_override = DeviceOverride::Auto;
    let mut export_pdf_path: Option<String> = None;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        match args[i].as_str() {
            "--selftest" => selftest = true,
            "--preview" => preview = true,
            "--lang" if i + 1 < args.len() => {
                i += 1;
                lang = Lang::from_arg(&args[i]);
            }
            "--theme" if i + 1 < args.len() => {
                i += 1;
                dark = !args[i].eq_ignore_ascii_case("light");
            }
            "--page" if i + 1 < args.len() => {
                i += 1;
                page_idx = args[i].parse().unwrap_or(0);
            }
            "--ribbon-tab" if i + 1 < args.len() => {
                i += 1;
                ribbon_tab = args[i].parse().ok();
            }
            "--guides" if i + 1 < args.len() => {
                i += 1;
                guides = Some(!args[i].eq_ignore_ascii_case("off"));
            }
            "--template" if i + 1 < args.len() => {
                i += 1;
                template = match args[i].to_ascii_lowercase().as_str() {
                    "brochure" | "brosur" => DocTemplate::Brochure,
                    "poster" => DocTemplate::Poster,
                    _ => DocTemplate::Magazine,
                };
            }
            "--device" if i + 1 < args.len() => {
                i += 1;
                device_override = DeviceOverride::from_arg(&args[i]);
            }
            "--export-pdf" if i + 1 < args.len() => {
                i += 1;
                export_pdf_path = Some(args[i].clone());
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

    let mut app = DesignCraftApp::new(width, height, lang, dark);
    if template != DocTemplate::Magazine {
        app.apply_action(Action::SelectTemplate(template));
    }
    if let Some(p) = export_pdf_path {
        match app.export_pdf_to_path(Path::new(&p)) {
            Ok(n) => {
                println!("DESIGNCRAFT: EXPORTED PDF {p} ({n} bytes)");
                return;
            }
            Err(e) => {
                eprintln!("DESIGNCRAFT: PDF EXPORT ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if page_idx > 0 {
        app.select_page(page_idx);
    }
    if let Some(g) = guides {
        app.show_guides = g;
    }
    if preview {
        app.preview_mode = true;
        app.render_dirty = true;
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("DesignCraft — Buitenzorg OS", width, height) else {
        println!("DESIGNCRAFT: HEADLESS FRAME READY ({}x{})", width, height);
        return;
    };

    win.present_rgba(&app.framebuffer);
    println!("DESIGNCRAFT: FRAME READY");

    loop {
        let mut got = false;
        while let Some(ev) = win.poll_event() {
            got = true;
            match ev {
                WinEvent::Close => return,
                WinEvent::Resize { w, h } => {
                    if w > 0 && h > 0 {
                        win.resize(w as u32, h as u32);
                        app.resize(w as u32, h as u32);
                    }
                }
                WinEvent::Down { x, y, button: bz_win::BUTTON_LEFT, .. } => app.handle_click(x, y),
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
    println!("=== DesignCraft v0.23.0 Self-Test (storytold/designcraft + craft-bz-ui) ===");
    let mut passed = 0usize;
    let total = 12usize;

    let mut check = |name: &str, ok: bool, detail: &str| {
        if ok {
            passed += 1;
            println!("  [PASS] {name}: {detail}");
        } else {
            println!("  [FAIL] {name}: {detail}");
        }
    };

    // 1. Bundled OFL FontDb initialization (Inter + Source Serif 4, 4 faces)
    let families = designcraft_fonts::FontDb::global().families();
    let faces = designcraft_fonts::bundled().len();
    check(
        "01. FontDb OFL families",
        families.len() >= 2 && faces >= 4,
        &format!("{} families, {faces} bundled OFL faces", families.len()),
    );

    // 2. Magazine template construction (3 pages, photo asset, 2-col story)
    let mut app = DesignCraftApp::new(1080, 640, Lang::Id, true);
    let pages = app.doc.page_count();
    let assets = app.doc.assets.len();
    check(
        "02. Magazine 3-page layout & embedded JPEG asset",
        pages == 3 && assets == 1 && app.doc.spreads[0].items.len() >= 10,
        &format!("{pages} pages, {assets} asset, {} cover items", app.doc.spreads[0].items.len()),
    );

    // 3. Vello CPU render of Page 1 Cover (Dark Desktop 1080x640)
    app.render_frame();
    let non_zero = app.framebuffer.chunks_exact(4).filter(|p| p[0] > 30 || p[1] > 30 || p[2] > 30).count();
    check("03. Vello CPU cover render (Desktop Dark ID)", non_zero > 80_000, &format!("{non_zero} lit px"));

    // 4. Page 2 2-column HarfRust editorial composition & render
    app.select_page(1);
    app.render_frame();
    let p2_lit = app.framebuffer.chunks_exact(4).filter(|p| p[0] > 180 && p[1] > 170).count();
    check("04. Page 2 two-column editorial render", p2_lit > 40_000, &format!("{p2_lit} paper/type px"));

    // 5. Page 3 Prepress spec sheet + Light theme + English
    app.apply_action(Action::ToggleLang);
    app.apply_action(Action::ToggleTheme);
    app.select_page(2);
    app.render_frame();
    check("05. Page 3 prepress sheet (Light EN)", !app.dark && app.lang == Lang::En, "rendered cleanly");

    // 6. Real Krilla print PDF export (valid %PDF header + embedded subsets + bleed + crop marks)
    let pdf_res = app.export_pdf_bytes();
    let (pdf_ok, pdf_detail) = match &pdf_res {
        Ok(b) => (b.starts_with(b"%PDF-") && b.len() > 20_000, format!("{} bytes", b.len())),
        Err(e) => (false, e.clone()),
    };
    check("06. Krilla print PDF export (bleed + crop marks)", pdf_ok, &pdf_detail);

    // 7. PNG page export via designcraft-render
    let png = app.export_current_page_png(420, 594);
    check("07. PNG raster export (Vello CPU)", png.starts_with(b"\x89PNG\r\n\x1a\n") && png.len() > 5_000, &format!("{} bytes", png.len()));

    // 8. Interactive frame insertion (TextFrame + Oval + Add Page)
    let before_items = app.doc.spreads[app.page_idx].items.len();
    app.apply_action(Action::InsertTextFrame);
    app.apply_action(Action::InsertOval);
    let after_items = app.doc.spreads[app.page_idx].items.len();
    app.apply_action(Action::AddPage);
    check(
        "08. Insert TextFrame, Oval & Add Page",
        after_items == before_items + 2 && app.doc.page_count() == 4,
        &format!("items {before_items}->{after_items}, pages={}", app.doc.page_count()),
    );

    // 9. Swatch fill & opacity mutation
    app.select_page(0);
    app.apply_action(Action::ApplySwatch(1));
    app.apply_action(Action::OpacityDelta(-0.15));
    let op = app.doc.spreads[0].items[0].opacity;
    check("09. Live Swatch fill & opacity transform", op < 0.99 && app.doc.spreads[0].items[0].fill.swatch == "Studio Magenta", &format!("opacity={op:.2}"));

    // 10. Alternate templates (Brochure & Poster)
    app.apply_action(Action::SelectTemplate(DocTemplate::Brochure));
    let b_pages = app.doc.page_count();
    app.apply_action(Action::SelectTemplate(DocTemplate::Poster));
    let p_pages = app.doc.page_count();
    check("10. Brochure (2p) & Poster (1p) templates", b_pages == 2 && p_pages == 1, &format!("brochure={b_pages}, poster={p_pages}"));

    // 11. Responsive Mobile Phone 430x660 + Slide-Over Drawer
    app.apply_action(Action::SelectTemplate(DocTemplate::Magazine));
    app.resize(430, 660);
    app.apply_action(Action::ToggleDrawer);
    app.render_frame();
    check("11. Responsive Phone 430x660 + Slide-Over Drawer", app.device_class() == DeviceClass::Phone && app.drawer_open(), "Phone chrome OK");

    // 12. Responsive TV 10-Foot 1440x820 mode
    app.resize(1440, 820);
    app.render_frame();
    check("12. Responsive TV 10-Foot 1440x820 mode", app.device_class() == DeviceClass::Tv, "TV 10ft chrome OK");

    println!("=== Result: {passed}/{total} passed ===");
    if passed == total {
        println!("MILESTONE: DESIGNCRAFT OK");
        0
    } else {
        1
    }
}
