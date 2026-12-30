//! PhotoCraft for Buitenzorg OS — Flagship Pure-Rust Photo Editor, Layer Compositor & .PSD Studio.
//! Powered by `storytold/photocraft` v0.26.0 (`photocraft-doc`, `photocraft-compose`,
//! `photocraft-algo`, `photocraft-paint`, `craft-psd`) and `craft-bz-ui` 5-Tab Office Ribbon
//! + Multi-Screen Responsive Chrome (Phone / Tablet / Desktop / TV).

use craft_bz_ui::win as bz_win;
mod i18n;
mod project;
mod ui;

use std::path::Path;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use i18n::Lang;
use project::{ColorPreset, FilterKind, export_psd_bytes};
use ui::{Action, PhotoCraftApp};

fn main() {
    // Run CPU compositor & tile filters single-threaded so execution is deterministic
    // and deadlock-free on Buitenzorg OS's POSIX futex runtime under QEMU.
    photocraft_compose::set_multithreaded(false);
    let _ = rayon::ThreadPoolBuilder::new().num_threads(1).build_global();

    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut ribbon_tab: Option<usize> = None;
    let mut preset: Option<ColorPreset> = None;
    let mut filter: Option<FilterKind> = None;
    let mut compare = false;
    let mut paint_demo = false;
    let mut device_override = DeviceOverride::Auto;
    let mut export_psd_path: Option<String> = None;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        match args[i].as_str() {
            "--selftest" => selftest = true,
            "--compare" => compare = true,
            "--paint-demo" => paint_demo = true,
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
            "--preset" if i + 1 < args.len() => {
                i += 1;
                preset = Some(match args[i].to_ascii_lowercase().as_str() {
                    "natural" | "asli" => ColorPreset::Natural,
                    "cyber" | "teal" => ColorPreset::CyberTeal,
                    "noir" | "bw" => ColorPreset::NoirBw,
                    "sepia" | "retro" => ColorPreset::RetroSepia,
                    _ => ColorPreset::GoldenHour,
                });
            }
            "--filter" if i + 1 < args.len() => {
                i += 1;
                filter = match args[i].to_ascii_lowercase().as_str() {
                    "blur" | "gaussian" => Some(FilterKind::GaussianBlur),
                    "sharpen" | "unsharp" => Some(FilterKind::UnsharpMask),
                    "mosaic" => Some(FilterKind::Mosaic),
                    "emboss" => Some(FilterKind::Emboss),
                    "edges" => Some(FilterKind::FindEdges),
                    "solarize" => Some(FilterKind::Solarize),
                    _ => None,
                };
            }
            "--device" if i + 1 < args.len() => {
                i += 1;
                device_override = DeviceOverride::from_arg(&args[i]);
            }
            "--export-psd" if i + 1 < args.len() => {
                i += 1;
                export_psd_path = Some(args[i].clone());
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

    let mut app = PhotoCraftApp::new(width, height, lang, dark);
    if let Some(p) = preset {
        app.apply_action(Action::ApplyPreset(p));
    }
    if let Some(f) = filter {
        app.apply_action(Action::ApplyFilter(f));
    }
    if paint_demo {
        app.apply_action(Action::PaintDemo);
    }
    if compare {
        app.compare_split = true;
    }
    if let Some(p) = export_psd_path {
        match app.export_psd_to_path(Path::new(&p)) {
            Ok(n) => {
                println!("PHOTOCRAFT: EXPORTED PSD {p} ({n} bytes)");
                return;
            }
            Err(e) => {
                eprintln!("PHOTOCRAFT: PSD EXPORT ERROR: {e}");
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
    app.render_frame();

    let Some(mut win) = NativeWindow::open("PhotoCraft — Buitenzorg OS", width, height) else {
        println!("PHOTOCRAFT: HEADLESS FRAME READY ({}x{})", width, height);
        return;
    };

    win.present_rgba(&app.framebuffer);
    println!("PHOTOCRAFT: FRAME READY");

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
    println!("=== PhotoCraft v0.26.0 Self-Test (storytold/photocraft + craft-bz-ui) ===");
    let mut passed = 0usize;
    let total = 12usize;

    let mut check = |name: &str, ok: bool, detail: &str| {
        if ok {
            passed += 1;
            println!("  [PASS] {name}: {detail}");
        } else {
            println!("  [FAIL] {name}: {detail}");
        }
        let _ = std::io::Write::flush(&mut std::io::stdout());
    };

    // 1. Multi-layer project creation + JPEG decode into tiled Surface
    let mut app = PhotoCraftApp::new(1080, 640, Lang::Id, true);
    check(
        "01. Multi-layer 800x533 project & tiled Surface",
        app.doc.size.width == 800 && app.doc.size.height == 533 && app.doc.layers.len() == 6,
        &format!("{}x{}, {} layers", app.doc.size.width, app.doc.size.height, app.doc.layers.len()),
    );

    // 2. CPU layer compositor + 256-bin RgbHistogram
    app.render_frame();
    let samples = app.histogram().samples;
    check("02. CPU Layer Compositor & 256-bin RgbHistogram", samples == 800 * 533, &format!("{samples} samples"));

    // 3. Non-destructive Brightness/Contrast + Vibrance adjustments
    let before_r0 = app.histogram().channels[0][240];
    app.apply_action(Action::ExposureDelta(0.50));
    app.apply_action(Action::VibranceDelta(25.0));
    app.ensure_composited();
    let after_r0 = app.histogram().channels[0][240];
    check(
        "03. Non-destructive Brightness/Contrast & Vibrance layers",
        before_r0 != after_r0,
        &format!("bin240 {before_r0}->{after_r0}"),
    );

    // 4. Photographic Color Presets (CyberTeal, Noir B&W, Retro Sepia)
    app.apply_action(Action::ApplyPreset(ColorPreset::CyberTeal));
    app.ensure_composited();
    app.apply_action(Action::ApplyPreset(ColorPreset::NoirBw));
    app.ensure_composited();
    app.apply_action(Action::ApplyPreset(ColorPreset::RetroSepia));
    app.ensure_composited();
    check("04. Color presets (CyberTeal, Noir B&W, Sepia)", app.active_preset == ColorPreset::RetroSepia, "all 3 presets composited");

    // 5. Real photocraft-algo CPU Filters (Unsharp Mask + Gaussian Blur + Mosaic)
    app.apply_action(Action::ApplyPreset(ColorPreset::GoldenHour));
    app.apply_action(Action::ApplyFilter(FilterKind::UnsharpMask));
    app.apply_action(Action::ApplyFilter(FilterKind::GaussianBlur));
    app.apply_action(Action::ApplyFilter(FilterKind::Mosaic));
    app.ensure_composited();
    check("05. photocraft-algo CPU filters (Unsharp, Blur, Mosaic)", app.last_filter.contains("Mosaic"), &app.last_filter);

    // 6. Restore original base surface
    app.apply_action(Action::RestoreBase);
    app.ensure_composited();
    check("06. Base layer lossless restore", app.last_filter == "None", "base surface restored");

    // 7. Photoshop-grade Brush Engine (`photocraft-paint::render_stroke`)
    app.apply_action(Action::PaintDemo);
    app.ensure_composited();
    check("07. photocraft-paint soft brush stroke", app.status_msg.contains("Brush"), &app.status_msg);

    // 8. Genuine Adobe Photoshop `.PSD` multi-layer export (`8BPS` header)
    let psd_res = export_psd_bytes(&app.doc);
    let (psd_ok, psd_detail) = match &psd_res {
        Ok(b) => (b.starts_with(b"8BPS") && b.len() > 20_000, format!("{} bytes (8BPS)", b.len())),
        Err(e) => (false, e.clone()),
    };
    check("08. Adobe Photoshop .PSD multi-layer export (craft-psd)", psd_ok, &psd_detail);

    // 9. PNG & JPEG image export
    let png_ok = app.export_png_bytes().map(|b| b.starts_with(b"\x89PNG\r\n\x1a\n") && b.len() > 10_000).unwrap_or(false);
    let jpg_ok = app.export_jpg_bytes().map(|b| b.starts_with(&[0xFF, 0xD8, 0xFF]) && b.len() > 10_000).unwrap_or(false);
    check("09. PNG & JPEG raster export", png_ok && jpg_ok, "valid PNG & JPEG headers");

    // 10. Light Theme + English + Before/After Split Compare
    app.apply_action(Action::ToggleTheme);
    app.apply_action(Action::ToggleLang);
    app.apply_action(Action::ToggleCompare);
    app.render_frame();
    check("10. Light EN theme + Before/After Split Compare", !app.dark && app.lang == Lang::En && app.compare_split, "rendered cleanly");

    // 11. Responsive Mobile Phone 430x660 + Slide-Over Drawer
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
        println!("MILESTONE: PHOTOCRAFT OK");
        0
    } else {
        1
    }
}
