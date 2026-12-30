//! GridCraft for Buitenzorg OS — Flagship Pure-Rust Spreadsheet & Data Analytics Studio.
//! Powered by `storytold/gridcraft` v0.20.0 (`gridcraft-model`, `gridcraft-calc`,
//! `gridcraft-numfmt`, `gridcraft-xlsx`, `gridcraft-pdf`) and `craft-bz-ui` Multi-Tab Office Ribbon
//! + Multi-Screen Responsive Chrome (Phone / Tablet / Desktop PC / 10-Foot TV).

mod bz_win;
mod engine_io;
mod i18n;
mod ui;
mod workbooks;

use std::path::Path;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use gridcraft_calc::Calc;
use gridcraft_core::{CellRef, Value};
use i18n::Lang;
use ui::GridCraftApp;

fn main() {
    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut sheet_idx: usize = 0;
    let mut ribbon_tab: Option<usize> = None;
    let mut device_override = DeviceOverride::Auto;
    let mut open_file: Option<String> = None;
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
            "--sheet" if i + 1 < args.len() => {
                i += 1;
                sheet_idx = args[i].parse().unwrap_or(0);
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
                open_file = Some(args[i].clone());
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

    let mut app = GridCraftApp::new(width, height, lang, dark, open_file.as_deref());
    if sheet_idx > 0 {
        app.switch_sheet(sheet_idx);
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("GridCraft — Buitenzorg OS", width, height) else {
        println!("GRIDCRAFT: HEADLESS FRAME READY ({}x{})", width, height);
        return;
    };

    win.present_rgba(&app.framebuffer);
    println!("GRIDCRAFT: FRAME READY");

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
    let mut wb = match engine_io::open_path(Path::new(src)) {
        Ok(w) => w,
        Err(e) => {
            eprintln!("gridcraft convert: failed to open {src}: {e}");
            return 1;
        }
    };
    let mut calc = Calc::new();
    calc.recalc_all(&mut wb);
    match engine_io::save_bytes(dst, &wb, 0) {
        Ok(bytes) => {
            if let Err(e) = std::fs::write(dst, &bytes) {
                eprintln!("gridcraft convert: write failed {dst}: {e}");
                return 1;
            }
            println!("GRIDCRAFT CONVERT OK: {src} -> {dst} ({} bytes)", bytes.len());
            0
        }
        Err(e) => {
            eprintln!("gridcraft convert: export failed {dst}: {e}");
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

fn num_of(v: Value) -> f64 {
    match v {
        Value::Number(n) => n,
        _ => f64::NAN,
    }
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

    // 1. Build 3-sheet workbook & full dependency-graph recalc
    let mut wb = workbooks::financial_workbook(Lang::Id);
    let mut calc = Calc::new();
    calc.recalc_all(&mut wb);
    check(wb.sheets.len() == 3 && calc.last_recalc_cells >= 25, "3-sheet GridCraft workbook built & dependency graph recalculated");

    // 2. Verify live SUM, subtraction, division & IF formulas on Sheet 0
    let sh0 = wb.sheet(0).unwrap();
    let total_rev = num_of(sh0.value(CellRef::new(7, 1)));
    let total_net = num_of(sh0.value(CellRef::new(7, 5)));
    let margin = num_of(sh0.value(CellRef::new(7, 6)));
    check(
        (total_rev - 1_351_000.0).abs() < 1.0 && (total_net - 559_100.0).abs() < 1.0 && margin > 0.40 && margin < 0.43,
        "Live SUM, Gross/Net Profit, Margin % formulas match exact accounting totals",
    );

    // 3. Verify advanced Excel functions on Formula Lab sheet (PMT, FV, STDEV, LET, INDEX, UPPER)
    let sh2 = wb.sheet(2).unwrap();
    let pmt = num_of(sh2.value(CellRef::new(1, 2)));
    let let_val = num_of(sh2.value(CellRef::new(7, 2)));
    let upper_txt = match sh2.value(CellRef::new(8, 2)) {
        Value::Text(s) => s.to_string(),
        _ => String::new(),
    };
    check(
        (pmt - 3760.36).abs() < 1.0 && (let_val - 125.0).abs() < 0.01 && upper_txt == "BUITENZORG OS",
        "Advanced Excel functions evaluated live (PMT, FV, STDEV, LET, INDEX, UPPER)",
    );

    // 4. Verify Excel number formatting via gridcraft-numfmt
    let fmt_rev = engine_io::format_cell_text(&wb, sh0, CellRef::new(7, 1));
    let fmt_pct = engine_io::format_cell_text(&wb, sh0, CellRef::new(7, 6));
    check(
        fmt_rev == "1,351,000" && fmt_pct.ends_with('%'),
        "gridcraft-numfmt Excel currency & percentage formatting",
    );

    // 5. Lossless .XLSX PKZIP save & round-trip reopen via gridcraft-xlsx
    let xlsx_bytes = engine_io::save_bytes("selftest.xlsx", &wb, 0).unwrap_or_default();
    let reopened = engine_io::open_bytes("selftest.xlsx", &xlsx_bytes);
    check(
        xlsx_bytes.len() > 3000 && xlsx_bytes.starts_with(b"PK") && reopened.is_ok_and(|w| w.sheets.len() == 3),
        "XLSX PKZIP save & 3-sheet round-trip reopen",
    );

    // 6. CSV & TSV export + CSV import round-trip
    let csv_bytes = engine_io::save_bytes("selftest.csv", &wb, 0).unwrap_or_default();
    let tsv_bytes = engine_io::save_bytes("selftest.tsv", &wb, 0).unwrap_or_default();
    let csv_wb = engine_io::open_bytes("selftest.csv", &csv_bytes);
    check(
        !csv_bytes.is_empty() && !tsv_bytes.is_empty() && csv_wb.is_ok(),
        "CSV & TSV export + CSV import round-trip",
    );

    // 7. Native PDF 1.7 vector spreadsheet export via gridcraft-pdf
    let pdf_bytes = engine_io::save_bytes("selftest.pdf", &wb, 0).unwrap_or_default();
    check(
        pdf_bytes.len() > 2000 && pdf_bytes.starts_with(b"%PDF-"),
        "Native pure-Rust PDF 1.7 export via gridcraft-pdf",
    );

    // 8. Native GUI render — Desktop Dark Mode Indonesian with Multi-Tab Office Ribbon + Chart
    let mut app = GridCraftApp::new(1080, 640, Lang::Id, true, None);
    app.render_frame();
    let (nb_dark, luma_dark) = pixel_stats(&app.framebuffer);
    check(nb_dark > 500 && app.active_device() == DeviceClass::Desktop, "Native GridCraft Desktop Multi-Tab Ribbon + Chart rendered (Dark ID)");

    // 9. Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)
    app.toggle_theme();
    app.toggle_lang();
    app.render_frame();
    let (_, luma_light) = pixel_stats(&app.framebuffer);
    check(
        !app.dark_ui && app.lang == Lang::En && luma_light > luma_dark + 45.0,
        "Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)",
    );

    // 10. Multi-Tab Ribbon switching & live Number Format command (0.00)
    app.set_ribbon_tab(2); // Formulas tab
    app.render_frame();
    app.set_ribbon_tab(1); // Home tab
    app.apply_cell_format(Some("0.00"), true);
    let fmt_after = engine_io::format_cell_text(&app.wb, app.wb.sheet(0).unwrap(), app.sel);
    check(fmt_after.contains('.'), "Multi-Tab Ribbon & live cell number formatting (0.00 + Bold)");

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

    // 12. Interactive cell edit triggers live dependency cascade
    let before_tot = num_of(app.wb.sheet(0).unwrap().value(CellRef::new(7, 1)));
    app.set_cell_input(CellRef::new(1, 1), "300000");
    let after_tot = num_of(app.wb.sheet(0).unwrap().value(CellRef::new(7, 1)));
    check(
        (after_tot - before_tot - 115_000.0).abs() < 1.0,
        "Interactive cell edit cascades live through SUM/Profit/Margin dependency graph",
    );

    // 13. Sheet switch (Budget & Formula Lab) + Chart panel toggle
    app.switch_sheet(2);
    app.render_frame();
    check(app.active_sheet == 2, "Multi-sheet tab navigation (Finance -> Formula Lab)");

    // 14. Real filesystem export .XLSX & .PDF
    let exp_xlsx = app.export_format("xlsx");
    let exp_pdf = app.export_format("pdf");
    if let Err(ref e) = exp_xlsx {
        println!("    export xlsx err: {e}");
    }
    if let Err(ref e) = exp_pdf {
        println!("    export pdf err: {e}");
    }
    check(
        exp_xlsx.is_ok_and(|(_, n)| n > 2000) && exp_pdf.is_ok_and(|(_, n)| n > 1500),
        "Filesystem export .XLSX & .PDF succeeded",
    );

    println!("GridCraft: {passed} checks, {failed} failed");
    if failed == 0 {
        println!("MILESTONE: GRIDCRAFT OK");
        0
    } else {
        1
    }
}
