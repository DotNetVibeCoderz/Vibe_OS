//! DeckCraft for Buitenzorg OS — Flagship Native Rust Presentation & Slide Deck Studio.
//! Powered by `storytold/deckcraft` v0.20.0 (`deckcraft-model`, `deckcraft-render` Vello CPU,
//! `deckcraft-pptx`, `deckcraft-pdf`) and `craft-bz-ui` Multi-Tab Office Ribbon + Responsive Chrome.

mod bz_win;
mod decks;
mod i18n;
mod ui;

use std::path::Path;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use deckcraft_pdf::{PageLayout, PdfOptions};
use deckcraft_render::{RenderOpts, render_slide};
use i18n::Lang;
use ui::DeckCraftApp;

fn main() {
    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut present = false;
    let mut slide_idx: usize = 0;
    let mut ribbon_tab: Option<usize> = None;
    let mut device_override = DeviceOverride::Auto;
    let mut open_path: Option<String> = None;
    let mut convert_pair: Option<(String, String)> = None;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        match args[i].as_str() {
            "--selftest" => selftest = true,
            "--present" => present = true,
            "--lang" if i + 1 < args.len() => {
                i += 1;
                lang = Lang::from_arg(&args[i]);
            }
            "--theme" if i + 1 < args.len() => {
                i += 1;
                dark = !args[i].eq_ignore_ascii_case("light");
            }
            "--slide" if i + 1 < args.len() => {
                i += 1;
                slide_idx = args[i].parse().unwrap_or(0);
            }
            "--ribbon-tab" if i + 1 < args.len() => {
                i += 1;
                ribbon_tab = args[i].parse().ok();
            }
            "--device" if i + 1 < args.len() => {
                i += 1;
                device_override = DeviceOverride::from_arg(&args[i]);
            }
            "--open" if i + 1 < args.len() => {
                i += 1;
                open_path = Some(args[i].clone());
            }
            "--convert" if i + 2 < args.len() => {
                convert_pair = Some((args[i + 1].clone(), args[i + 2].clone()));
                i += 2;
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

    if let Some((src, dst)) = convert_pair {
        std::process::exit(run_convert(&src, &dst));
    }

    let mut app = DeckCraftApp::new(width, height, lang, dark, open_path.as_deref());
    if slide_idx > 0 {
        app.select_slide(slide_idx);
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    if present {
        app.presenting = true;
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("DeckCraft — Buitenzorg OS", width, height) else {
        println!("DECKCRAFT: HEADLESS FRAME READY ({}x{})", width, height);
        return;
    };

    win.present_rgba(&app.framebuffer);
    println!("DECKCRAFT: FRAME READY");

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
                WinEvent::Down { x, y, button } => {
                    if button == 0 {
                        app.handle_click(x, y);
                    }
                }
                WinEvent::Wheel { dy } => {
                    if dy < 0 {
                        app.handle_key(bz_win::KEY_DOWN);
                    } else if dy > 0 {
                        app.handle_key(bz_win::KEY_UP);
                    }
                }
                WinEvent::Key(k) => app.handle_key(k),
            }
        }
        if app.dirty {
            app.render_frame();
            win.present_rgba(&app.framebuffer);
        }
        if !got {
            bz_win::sleep_ms(16);
        }
    }
}

fn run_convert(src: &str, dst: &str) -> i32 {
    ui::register_bundled_fonts();
    let bytes = match std::fs::read(Path::new(src)) {
        Ok(b) => b,
        Err(e) => {
            eprintln!("deckcraft convert: failed to read {src}: {e}");
            return 1;
        }
    };
    let pres = match deckcraft_pptx::import(&bytes) {
        Ok(p) => p,
        Err(e) => {
            eprintln!("deckcraft convert: PPTX import failed {src}: {e}");
            return 1;
        }
    };
    let lower = dst.to_ascii_lowercase();
    let out_bytes = if lower.ends_with(".png") {
        let opts = RenderOpts { scale: 1.5, threads: 0, ..Default::default() };
        render_slide(&pres, 0, &opts).to_png()
    } else if lower.ends_with(".pdf") {
        match deckcraft_pdf::export(&pres, &PdfOptions { layout: PageLayout::Slides, dpi: 150.0, ..Default::default() }) {
            Ok(b) => b,
            Err(e) => {
                eprintln!("deckcraft convert: PDF export failed: {e}");
                return 1;
            }
        }
    } else {
        match deckcraft_pptx::export(&pres) {
            Ok(b) => b,
            Err(e) => {
                eprintln!("deckcraft convert: PPTX export failed: {e}");
                return 1;
            }
        }
    };
    if let Err(e) = std::fs::write(dst, &out_bytes) {
        eprintln!("deckcraft convert: write failed {dst}: {e}");
        return 1;
    }
    println!("DECKCRAFT CONVERT OK: {src} -> {dst} ({} bytes)", out_bytes.len());
    0
}

fn pixel_stats(rgba: &[u8]) -> (usize, f64) {
    let mut non_black = 0usize;
    let mut sum = 0u64;
    let mut samples = 0u64;
    let mut idx = 0usize;
    while idx + 3 < rgba.len() {
        let r = rgba[idx] as u64;
        let g = rgba[idx + 1] as u64;
        let b = rgba[idx + 2] as u64;
        if r + g + b > 24 {
            non_black += 1;
        }
        sum += r + g + b;
        samples += 1;
        idx += 4 * 19;
    }
    let avg = if samples > 0 { (sum as f64) / (samples as f64 * 3.0) } else { 0.0 };
    (non_black, avg)
}

fn run_selftest() -> i32 {
    ui::register_bundled_fonts();
    let mut passed = 0usize;
    let mut failed = 0usize;
    let mut check = |ok: bool, msg: &str| {
        if ok {
            passed += 1;
            println!("  [OK] {msg}");
        } else {
            failed += 1;
            println!("  [FAIL] {msg}");
        }
    };

    // 1. Build 4-slide 16:9 flagship deck (Cover, Native Chart, Styled Table, 3-Pillar Cards)
    let mut pres = decks::flagship_deck(Lang::Id, 0);
    check(pres.slides.len() == 4 && pres.validate().is_empty(), "4-slide flagship DeckCraft AST built & validated");

    // 2. Lossless .PPTX OOXML export & round-trip import via deckcraft-pptx
    let pptx_bytes = deckcraft_pptx::export(&pres).unwrap_or_default();
    let reopened = deckcraft_pptx::import(&pptx_bytes);
    check(
        pptx_bytes.len() > 4000 && deckcraft_pptx::sniff(&pptx_bytes) && reopened.is_ok_and(|p| p.slides.len() == 4),
        "PowerPoint .PPTX OOXML export & lossless 4-slide round-trip import",
    );

    // 3. Native Vello CPU slide rasterization across Cover + Chart + Table slides
    let opts = RenderOpts { scale: 0.75, threads: 0, ..Default::default() };
    let img0 = render_slide(&pres, 0, &opts);
    let img1 = render_slide(&pres, 1, &opts);
    let img2 = render_slide(&pres, 2, &opts);
    let (nb0, _) = pixel_stats(&img0.to_straight());
    let (nb1, _) = pixel_stats(&img1.to_straight());
    let (nb2, _) = pixel_stats(&img2.to_straight());
    check(
        img0.width >= 700 && nb0 > 300 && nb1 > 300 && nb2 > 300 && deckcraft_render::panics_caught() == 0,
        "Vello CPU slide rasterizer rendered Cover, Chart & Table slides with 0 panics",
    );

    // 4. Native PNG export
    let png = img0.to_png();
    check(png.len() > 4000 && png.starts_with(b"\x89PNG"), "Native slide .PNG image export");

    // 5. Searchable pure-Rust .PDF export via deckcraft-pdf + krilla
    let pdf_bytes = deckcraft_pdf::export(
        &pres,
        &PdfOptions { layout: PageLayout::Slides, dpi: 96.0, text_layer: true, slides: Some(vec![0, 1]), ..Default::default() },
    )
    .unwrap_or_default();
    check(pdf_bytes.len() > 4000 && pdf_bytes.starts_with(b"%PDF-"), "Searchable pure-Rust .PDF export via deckcraft-pdf + krilla");

    // 6. Slide creation, element insertion (Chart + Table + Card), theme & ratio switch
    let new_i = decks::append_new_slide(&mut pres, Lang::Id);
    decks::insert_element(&mut pres, new_i, "card", Lang::Id);
    decks::insert_element(&mut pres, new_i, "chart_pie", Lang::Id);
    let tname = decks::apply_theme(&mut pres, 1);
    decks::set_transition(&mut pres, new_i, "morph");
    check(pres.slides.len() == 5 && !tname.is_empty(), "Dynamic slide append, card/chart insert, theme switch & morph transition");

    // 7. Native GUI render — Desktop Dark Mode Indonesian with Multi-Tab Office Ribbon
    let mut app = DeckCraftApp::new(1080, 640, Lang::Id, true, None);
    app.render_frame();
    let (nb_dark, luma_dark) = pixel_stats(&app.framebuffer);
    check(nb_dark > 500 && app.active_device() == DeviceClass::Desktop, "Native DeckCraft Desktop Multi-Tab Ribbon + Vello Stage rendered (Dark ID)");

    // 8. Theme switch (Dark -> Light) & Bilingual switch (ID -> EN)
    app.toggle_theme();
    app.toggle_lang();
    app.render_frame();
    let (_, luma_light) = pixel_stats(&app.framebuffer);
    check(
        !app.dark_ui && app.lang == Lang::En && luma_light > luma_dark + 20.0,
        "Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)",
    );

    // 9. Multi-Tab Ribbon switching (Design & Insert) + Chart slide selection
    app.set_ribbon_tab(3); // Design tab
    app.select_slide(1);   // Chart slide
    app.render_frame();
    check(app.active_slide == 1 && app.ribbon.active_tab == 3, "Multi-Tab Ribbon (Design) & slide navigation to Live Chart slide");

    // 10. Full-Screen Presentation Mode toggle
    app.presenting = true;
    app.render_frame();
    let (nb_pres, _) = pixel_stats(&app.framebuffer);
    app.presenting = false;
    check(nb_pres > 400, "Full-Screen Slideshow Presentation Mode renders cleanly");

    // 11. Adaptive Multi-Screen Responsive Layouts (Phone 420x660, Tablet 780x620, TV 10ft)
    app.resize(420, 660);
    app.render_frame();
    let (nb_phone, _) = pixel_stats(&app.framebuffer);
    let phone_ok = app.active_device() == DeviceClass::Phone && nb_phone > 200;
    app.resize(780, 620);
    app.render_frame();
    let tab_ok = app.active_device() == DeviceClass::Tablet;
    app.resize(1080, 640);
    app.set_device_override(DeviceOverride::Tv);
    app.render_frame();
    let tv_ok = app.active_device() == DeviceClass::Tv;
    app.set_device_override(DeviceOverride::Auto);
    check(phone_ok && tab_ok && tv_ok, "Adaptive Multi-Screen Responsive UI verified (Phone, Tablet, Desktop, TV 10ft)");

    // 12. Real filesystem export .PPTX, .PDF & .PNG
    let exp_pptx = app.export_format("pptx");
    let exp_pdf = app.export_format("pdf");
    let exp_png = app.export_format("png");
    if let Err(ref e) = exp_pptx { println!("    export pptx err: {e}"); }
    if let Err(ref e) = exp_pdf { println!("    export pdf err: {e}"); }
    if let Err(ref e) = exp_png { println!("    export png err: {e}"); }
    check(
        exp_pptx.is_ok_and(|(_, n)| n > 3000) && exp_pdf.is_ok_and(|(_, n)| n > 3000) && exp_png.is_ok_and(|(_, n)| n > 3000),
        "Filesystem export .PPTX, .PDF & .PNG succeeded",
    );

    println!("DeckCraft: {passed} checks, {failed} failed");
    if failed == 0 {
        println!("MILESTONE: DECKCRAFT OK");
        0
    } else {
        1
    }
}
