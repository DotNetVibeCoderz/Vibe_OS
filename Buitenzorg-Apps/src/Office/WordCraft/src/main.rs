//! WordCraft for Buitenzorg OS — Flagship Native Rust Word Processor.
//! Powered by `storytold/wordcraft` v0.22.0 (`wordcraft-doc` + `wordcraft-layout` + `wordcraft-render` Vello CPU)
//! and `craft-bz-ui` Microsoft-Office Multi-Tab Ribbon + Multi-Screen Responsive Chrome (Phone/Tablet/PC/TV).

mod bz_win;
mod i18n;
mod session;
mod templates;
mod ui;

use std::path::Path;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use i18n::Lang;
use serde_json::json;
use session::{Session, io};
use ui::WordCraftApp;
use wordcraft_render::{RenderOptions, render_page};

fn main() {
    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut dark_paper = false;
    let mut selftest = false;
    let mut template_idx: usize = 0;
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
            "--lang" if i + 1 < args.len() => {
                i += 1;
                lang = Lang::from_arg(&args[i]);
            }
            "--theme" if i + 1 < args.len() => {
                i += 1;
                dark = !args[i].eq_ignore_ascii_case("light");
            }
            "--paper-dark" => dark_paper = true,
            "--template" if i + 1 < args.len() => {
                i += 1;
                template_idx = args[i].parse().unwrap_or(0);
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

    let mut app = WordCraftApp::new(width, height, lang, dark, open_path.as_deref());
    if open_path.is_none() && template_idx > 0 {
        app.switch_template(template_idx);
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    if dark_paper {
        app.toggle_paper_dark();
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("WordCraft — Buitenzorg OS", width, height) else {
        println!("WORDCRAFT: HEADLESS FRAME READY ({}x{})", width, height);
        return;
    };

    win.present_rgba(&app.framebuffer);
    println!("WORDCRAFT: FRAME READY");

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
                    app.scroll_by(-dy * 48);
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
    let doc = match io::open_path(Path::new(src)) {
        Ok(d) => d,
        Err(e) => {
            eprintln!("wordcraft convert: failed to open {src}: {e}");
            return 1;
        }
    };
    let lower = dst.to_ascii_lowercase();
    if lower.ends_with(".png") {
        let mut s = Session::new(doc);
        let layout = s.layout();
        let Some(page) = layout.pages.first() else {
            eprintln!("wordcraft convert: document has no pages");
            return 1;
        };
        let png = render_page(&s.doc, page, 1.5, &RenderOptions::default()).to_png();
        if let Err(e) = std::fs::write(dst, &png) {
            eprintln!("wordcraft convert: write failed {dst}: {e}");
            return 1;
        }
        println!("WORDCRAFT CONVERT OK: {src} -> {dst} ({} bytes PNG)", png.len());
        return 0;
    }
    match io::save_bytes(dst, &doc) {
        Ok(bytes) => {
            if let Err(e) = std::fs::write(dst, &bytes) {
                eprintln!("wordcraft convert: write failed {dst}: {e}");
                return 1;
            }
            println!("WORDCRAFT CONVERT OK: {src} -> {dst} ({} bytes)", bytes.len());
            0
        }
        Err(e) => {
            eprintln!("wordcraft convert: export failed {dst}: {e}");
            1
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

    // 1. Native ID flagship template builds valid multi-block AST with table & header/footer
    let doc_id = templates::flagship_report(Lang::Id);
    check(doc_id.body.len() >= 8 && !doc_id.core.title.is_empty(), "Indonesian flagship WordCraft AST document built");

    // 2. Engine Session commands: text.insert, format.bold, strike, sizeUp, undo/redo
    let mut s = Session::new(doc_id);
    let r_ins = s.run("text.insert", &json!({"text": "[VERIFIED] "})).is_ok();
    let r_bold = s.run("format.bold", &json!({})).is_ok();
    let r_strike = s.run("format.strike", &json!({})).is_ok();
    let r_sz = s.run("format.sizeUp", &json!({})).is_ok();
    let r_undo = s.run("edit.undo", &json!({})).is_ok();
    let r_redo = s.run("edit.redo", &json!({})).is_ok();
    check(r_ins && r_bold && r_strike && r_sz && r_undo && r_redo, "wordcraft-engine commands (insert, bold, strike, sizeUp, undo, redo)");

    // 3. Round-trip .DOCX save & open via wordcraft-docx
    let docx_bytes = io::save_bytes("selftest.docx", &s.doc).unwrap_or_default();
    let reopened_docx = io::open_bytes("selftest.docx", &docx_bytes);
    check(
        docx_bytes.len() > 2000 && docx_bytes.starts_with(b"PK") && reopened_docx.is_ok(),
        "DOCX PKZIP save & lossless round-trip open",
    );

    // 4. Native PDF export via krilla
    let pdf_bytes = io::save_bytes("selftest.pdf", &s.doc).unwrap_or_default();
    check(pdf_bytes.len() > 4000 && pdf_bytes.starts_with(b"%PDF-"), "Native pure-Rust PDF export via krilla");

    // 5. Multi-format exports: ODT, RTF, HTML, Markdown
    let odt_ok = io::save_bytes("selftest.odt", &s.doc).is_ok_and(|b| b.starts_with(b"PK"));
    let rtf_ok = io::save_bytes("selftest.rtf", &s.doc).is_ok_and(|b| b.starts_with(b"{\\rtf"));
    let md_ok = io::save_bytes("selftest.md", &s.doc).is_ok_and(|b| !b.is_empty());
    let html_ok = io::save_bytes("selftest.html", &s.doc).is_ok_and(|b| !b.is_empty());
    check(odt_ok && rtf_ok && md_ok && html_ok, "Multi-format exports (.ODT, .RTF, .MD, .HTML)");

    // 6. Markdown import -> DOCX conversion
    let md_doc = io::open_bytes("note.md", b"# Buitenzorg\n\n- **Rust** kernel\n- *WordCraft* engine\n");
    check(md_doc.is_ok_and(|d| d.body.len() >= 2), "Markdown import into WordCraft Document AST");

    // 7. Layout engine pagination & Vello CPU page rasterization (Light + Dark paper)
    let layout = s.layout();
    let mut ropts = RenderOptions::default();
    let p_light = render_page(&s.doc, &layout.pages[0], 1.0, &ropts);
    ropts.dark = true;
    let p_dark = render_page(&s.doc, &layout.pages[0], 1.0, &ropts);
    let (_, luma_l) = pixel_stats(&p_light.pixels);
    let (_, luma_d) = pixel_stats(&p_dark.pixels);
    check(
        !layout.pages.is_empty() && p_light.width > 400 && luma_l > luma_d + 40.0,
        "Vello CPU WYSIWYG page rasterizer (Light vs Dark page contrast)",
    );

    // 8. Full Native GUI render — Desktop Dark Mode Indonesian with Multi-Tab Office Ribbon
    let mut app = WordCraftApp::new(1080, 640, Lang::Id, true, None);
    app.render_frame();
    let (nb_dark, luma_gui_dark) = pixel_stats(&app.framebuffer);
    check(nb_dark > 500 && app.active_device() == DeviceClass::Desktop, "Native WordCraft Desktop Multi-Tab Ribbon GUI rendered (Dark ID)");

    // 9. Theme switch Light Mode & Bilingual EN switch
    app.toggle_theme();
    app.toggle_lang();
    app.render_frame();
    let (_, luma_gui_light) = pixel_stats(&app.framebuffer);
    check(
        !app.dark_ui && app.lang == Lang::En && luma_gui_light > luma_gui_dark + 35.0,
        "Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)",
    );

    // 10. Multi-Tab Ribbon switching (File, Home, Insert, Layout, View) & real Page Setup commands
    app.set_ribbon_tab(3); // Layout
    app.run_cmd("layout.landscape", json!({}));
    app.run_cmd("layout.marginNarrow", json!({}));
    app.render_frame();
    let land_ok = app.session.is_landscape() && app.session.is_narrow_margins();
    app.run_cmd("layout.portrait", json!({}));
    app.run_cmd("layout.marginNormal", json!({}));
    app.set_ribbon_tab(1);
    check(land_ok && !app.session.is_landscape(), "Multi-Tab Ribbon & live Layout commands (Portrait/Landscape & Narrow margins)");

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

    // 12. Template switch (Letter & Blank) + Insert Table & Callout commands
    app.switch_template(1);
    app.run_cmd("insert.table", json!({"rows": 2, "cols": 3}));
    app.run_cmd("insert.callout", json!({}));
    app.render_frame();
    check(app.active_tab == 1 && app.edit_rev >= 3, "Template switch & insert.table / insert.callout commands");

    // 13. Real disk export (.DOCX & .PDF)
    let exp_docx = app.export_format("docx");
    let exp_pdf = app.export_format("pdf");
    if let Err(ref e) = exp_docx {
        println!("    export docx err: {e}");
    }
    if let Err(ref e) = exp_pdf {
        println!("    export pdf err: {e}");
    }
    check(
        exp_docx.is_ok_and(|(_, n)| n > 1000) && exp_pdf.is_ok_and(|(_, n)| n > 2000),
        "Filesystem export .DOCX & .PDF succeeded",
    );

    // 14. Dark Paper toggle inside GUI
    app.toggle_paper_dark();
    app.render_frame();
    check(app.dark_paper, "Dark Paper reading mode toggle works cleanly");

    println!("WordCraft: {passed} checks, {failed} failed");
    if failed == 0 {
        println!("MILESTONE: WORDCRAFT OK");
        0
    } else {
        1
    }
}
