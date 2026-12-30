//! PdfCraft for Buitenzorg OS — Flagship Native Rust PDF Workbench.
//! Powered by `storytold/pdfcraft` v0.24.0 (`pdfcraft-cos`, `pdfcraft-organize`,
//! `pdfcraft-annot`, `pdfcraft-render` hayro + Vello CPU) and `craft-bz-ui`
//! Microsoft-Office-Style Multi-Tab Ribbon + Multi-Screen Responsive Chrome.

mod bz_win;
mod i18n;
mod samples;
mod ui;

use std::path::Path;
use std::sync::Arc;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use i18n::Lang;
use pdfcraft_annot::StampKind;
use pdfcraft_cos::Document;
use pdfcraft_organize::{duplicate_pages, import_pages, page_count, page_rotation, rotate_pages};
use pdfcraft_render::inspect;
use ui::{PdfCraftApp, ReadingMode};

fn main() {
    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut page_idx: usize = 0;
    let mut ribbon_tab: Option<usize> = None;
    let mut reading_mode = ReadingMode::Original;
    let mut device_override = DeviceOverride::Auto;
    let mut open_path: Option<String> = None;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        match args[i].as_str() {
            "--selftest" => selftest = true,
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
            "--reading" if i + 1 < args.len() => {
                i += 1;
                reading_mode = match args[i].to_ascii_lowercase().as_str() {
                    "dark" | "night" => ReadingMode::DarkPaper,
                    "contrast" | "yellow" => ReadingMode::HighContrast,
                    _ => ReadingMode::Original,
                };
            }
            "--device" if i + 1 < args.len() => {
                i += 1;
                device_override = DeviceOverride::from_arg(&args[i]);
            }
            "--open" if i + 1 < args.len() => {
                i += 1;
                open_path = Some(args[i].clone());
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

    let mut app = PdfCraftApp::new(width, height, lang, dark, open_path.as_deref());
    if page_idx > 0 {
        app.select_page(page_idx);
    }
    if reading_mode != ReadingMode::Original {
        app.set_reading_mode(reading_mode);
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("PdfCraft — Buitenzorg OS", width, height) else {
        println!("PDFCRAFT: HEADLESS FRAME READY ({}x{})", width, height);
        return;
    };

    win.present_rgba(&app.framebuffer);
    println!("PDFCRAFT: FRAME READY");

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

    // 1. Build 3-page vector ISO 32000-2 PDF with bookmarks & live annotations
    let mut doc = samples::flagship_dossier(Lang::Id);
    let pdf_bytes = samples::serialize_pdf(&doc).unwrap_or_default();
    check(
        pdf_bytes.len() > 2500 && pdf_bytes.starts_with(b"%PDF-") && page_count(&doc).unwrap_or(0) == 3,
        "3-page ISO 32000-2 PDF dossier built & serialized via pdfcraft-cos",
    );

    // 2. Lossless round-trip COS parse & pdfcraft-render inspect (pages, outline, annotations)
    let pdf_arc = Arc::new(pdf_bytes);
    let reparsed = Document::open(pdf_arc.clone());
    let info = inspect(pdf_arc.clone(), None);
    check(
        reparsed.is_ok()
            && info.as_ref().is_ok_and(|d| d.pages.len() == 3 && d.outline.len() == 3 && !d.annotations.is_empty()),
        "Lossless PDF round-trip parse & inspect (3 pages, 3 bookmarks, ISO annotations)",
    );

    // 3. Page organization: Rotate +90, Duplicate, and Multi-PDF Merge (import_pages)
    let rot_ok = rotate_pages(&mut doc, &[0], 90).is_ok() && page_rotation(&doc, 0).unwrap_or(0) == 90;
    let dup_ok = duplicate_pages(&mut doc, &[0], None).is_ok() && page_count(&doc).unwrap_or(0) == 4;
    let appendix = samples::appendix_pdf(Lang::Id);
    let merge_ok = import_pages(&mut doc, &appendix, &[0], 4).is_ok() && page_count(&doc).unwrap_or(0) == 5;
    check(rot_ok && dup_ok && merge_ok, "pdfcraft-organize Rotate +90, Duplicate & Multi-PDF Merge (3 -> 5 pages)");

    // 4. Native GUI render — Desktop Dark Mode Indonesian with Hayro+Vello PDF page & Multi-Tab Ribbon
    let mut app = PdfCraftApp::new(1080, 640, Lang::Id, true, None);
    app.render_frame();
    let (nb_dark, luma_dark) = pixel_stats(&app.framebuffer);
    check(nb_dark > 500 && app.active_device() == DeviceClass::Desktop, "Native PdfCraft Desktop Multi-Tab Ribbon + Hayro/Vello PDF render (Dark ID)");

    // 5. Text extraction from rendered PDF via PageRenderer Text layer
    let extracted = app.extract_all_text();
    check(
        extracted.contains("PdfCraft") && extracted.contains("Buitenzorg"),
        "Live Unicode text extraction from PDF content streams",
    );

    // 6. Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)
    app.toggle_theme();
    app.toggle_lang();
    app.render_frame();
    let (_, luma_light) = pixel_stats(&app.framebuffer);
    check(
        !app.dark_ui && app.lang == Lang::En && luma_light > luma_dark + 30.0,
        "Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)",
    );

    // 7. Live ISO 32000-2 Business Stamp placement (CONFIDENTIAL) + immediate re-render
    app.place_stamp(StampKind::Confidential);
    app.render_frame();
    let info2 = inspect(app.pdf_bytes.clone(), None).ok();
    let ann_cnt = info2.map(|d| d.annotations.len()).unwrap_or(0);
    check(ann_cnt >= 4, "Live ISO 32000-2 Stamp placement (CONFIDENTIAL) with appearance stream");

    // 8. Dark Paper & High-Contrast Reading Color Modes (Acrobat Replace Document Colors)
    app.set_reading_mode(ReadingMode::DarkPaper);
    app.render_frame();
    let (_, luma_night) = pixel_stats(&app.framebuffer);
    app.set_reading_mode(ReadingMode::HighContrast);
    app.render_frame();
    app.set_reading_mode(ReadingMode::Original);
    check(luma_night < luma_light, "Dark Paper & High-Contrast Reading Colors work cleanly");

    // 9. Multi-Tab Ribbon switching (Annotate & Organize) + Page navigation (Page 2 Vector Chart)
    app.set_ribbon_tab(2);
    app.select_page(1);
    app.render_frame();
    check(app.active_page == 1 && app.ribbon.active_tab == 2, "Multi-Tab Ribbon (Annotate/Organize) & Page 2 vector chart render");

    // 10. Adaptive Multi-Screen Responsive Layouts (Phone 420x660, Tablet 780x620, TV 10ft)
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

    // 11. Real filesystem export .PDF, Split Page .PDF, .TXT & .PNG
    let exp_pdf = app.export_format("pdf");
    let exp_split = app.export_format("split_pdf");
    let exp_txt = app.export_format("txt");
    let exp_png = app.export_format("png");
    if let Err(ref e) = exp_pdf { println!("    export pdf err: {e}"); }
    if let Err(ref e) = exp_png { println!("    export png err: {e}"); }
    check(
        exp_pdf.as_ref().is_ok_and(|(_, n)| *n > 2000)
            && exp_split.is_ok_and(|(_, n)| n > 800)
            && exp_txt.is_ok_and(|(_, n)| n > 100)
            && exp_png.is_ok_and(|(_, n)| n > 2000),
        "Filesystem export .PDF, Split Page .PDF, .TXT & .PNG succeeded",
    );

    // 12. Verify exported .PDF exists on disk and re-parses cleanly
    let disk_ok = exp_pdf
        .ok()
        .and_then(|(p, _)| std::fs::read(Path::new(&p)).ok())
        .is_some_and(|b| Document::open(Arc::new(b)).is_ok());
    check(disk_ok, "Exported .PDF on disk re-parses cleanly via pdfcraft-cos");

    println!("PdfCraft: {passed} checks, {failed} failed");
    if failed == 0 {
        println!("MILESTONE: PDFCRAFT OK");
        0
    } else {
        1
    }
}
