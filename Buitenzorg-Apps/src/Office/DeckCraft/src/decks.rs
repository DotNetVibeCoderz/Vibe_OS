//! Flagship 16:9 presentation deck builders (bilingual ID & EN) using genuine
//! upstream `storytold/deckcraft` `deckcraft-model` AST (gradients, rounded shapes,
//! native DrawingML `Chart`, `Table`, transitions, and speaker notes).

use std::sync::Arc;

use deckcraft_color::{Rgba, SchemeSlot};
use deckcraft_geom::{Size, Xfrm};
use deckcraft_model::anim::Transition;
use deckcraft_model::chart::{Chart, ChartType, Series};
use deckcraft_model::style::{ColorRef, Fill, Gradient, GradientShape, GradientStop, Line};
use deckcraft_model::table::{Cell, Row, Table};
use deckcraft_model::text::{Align, Anchor, BodyProps, ParaProps, Paragraph, Run, RunProps, TextBody};
use deckcraft_model::theme::builtin_themes;
use deckcraft_model::{
    Background, Geom, LayoutType, Presentation, Shape, ShapeId, ShapeKind, Slide, SlideId, defaults,
};

use crate::i18n::Lang;

fn rgb(r: u8, g: u8, b: u8) -> ColorRef {
    ColorRef::rgb(Rgba::rgb(r, g, b))
}

fn styled_text(lines: &[(&str, f64, bool, ColorRef, Align)], anchor: Anchor) -> TextBody {
    let mut paragraphs = Vec::with_capacity(lines.len());
    for (txt, size, bold, col, align) in lines {
        let mut r = Run::new(*txt);
        r.props = RunProps {
            font: Some("Inter".into()),
            size: Some(*size),
            bold: Some(*bold),
            fill: Some(Fill::solid(col.clone())),
            ..Default::default()
        };
        let p = Paragraph {
            props: ParaProps {
                align: Some(*align),
                ..Default::default()
            },
            runs: vec![r],
            ..Default::default()
        };
        paragraphs.push(p);
    }
    TextBody {
        body: BodyProps {
            anchor: Some(anchor),
            inset_l: Some(12.0),
            inset_r: Some(12.0),
            inset_t: Some(8.0),
            inset_b: Some(8.0),
            ..Default::default()
        },
        paragraphs,
        ..Default::default()
    }
}

fn rect_shape(
    p: &mut Presentation,
    name: &str,
    geom: &str,
    [x, y, w, h]: [f64; 4],
    fill: Fill,
    line: Option<Line>,
    text: Option<TextBody>,
) -> Shape {
    let id = ShapeId(p.alloc_id().unwrap_or(500));
    Shape {
        id,
        name: name.into(),
        xfrm: Some(Xfrm::new(x, y, w, h)),
        kind: ShapeKind::Shape,
        geom: Geom::preset(geom),
        fill: Some(fill),
        line,
        text,
        ..Default::default()
    }
}

fn dark_gradient_bg(c1: (u8, u8, u8), c2: (u8, u8, u8)) -> Background {
    Background::Fill {
        fill: Fill::Gradient(Gradient {
            stops: vec![
                GradientStop { pos: 0.0, color: rgb(c1.0, c1.1, c1.2) },
                GradientStop { pos: 1.0, color: rgb(c2.0, c2.1, c2.2) },
            ],
            shape: GradientShape::Linear { angle: 135.0, scaled: true },
            flip: None,
            rotate_with_shape: true,
            tile: [0.0; 4],
        }),
    }
}

fn blank_slide(p: &mut Presentation, name: &str, bg: Background, trans: &str, notes: &str) -> Slide {
    let layout = defaults::layout_of_kind(p, LayoutType::Blank)
        .or_else(|| p.masters.first().and_then(|m| m.layouts.last().map(|l| l.id)))
        .unwrap_or_default();
    let id = SlideId(p.alloc_id().unwrap_or(300));
    Slide {
        id,
        layout,
        name: name.into(),
        background: Some(bg),
        show_master_shapes: false,
        transition: Some(Transition {
            kind: trans.into(),
            option: "l".into(),
            duration_ms: 450,
            advance_on_click: true,
            ..Default::default()
        }),
        notes: TextBody::from_text(notes),
        has_notes_slide: true,
        ..Default::default()
    }
}

/// Builds a flagship 4-slide 16:9 keynote deck demonstrating Vello CPU rendering,
/// gradients, KPI cards, native `Chart`, and styled `Table`.
pub fn flagship_deck(lang: Lang, theme_idx: usize) -> Presentation {
    let themes = builtin_themes();
    let theme = themes.get(theme_idx % themes.len().max(1)).cloned().unwrap_or_default();
    let mut p = defaults::blank_presentation(defaults::WIDE, theme, false);
    p.props.title = lang.t("Keynote Ekosistem Buitenzorg OS 2026", "Buitenzorg OS Ecosystem Keynote 2026").into();
    p.props.author = "Buitenzorg Apps · storytold/deckcraft".into();

    let coral = rgb(249, 115, 22);
    let amber = rgb(251, 191, 36);
    let cyan = rgb(56, 189, 248);
    let emerald = rgb(16, 185, 129);
    let white = rgb(248, 250, 252);
    let slate = rgb(148, 163, 184);
    let card_bg = Fill::solid(rgb(20, 30, 48));
    let card_border = Some(Line::solid(rgb(51, 65, 85), 1.2));

    // =========================================================================
    // SLIDE 1 — HERO KEYNOTE COVER
    // =========================================================================
    let mut s1 = blank_slide(
        &mut p,
        lang.t("Sampul Keynote", "Keynote Cover"),
        dark_gradient_bg((10, 16, 30), (22, 26, 48)),
        "fade",
        lang.t(
            "Selamat datang di Keynote Buitenzorg OS 2026 — dirender 100% di Rust dengan DeckCraft & Vello CPU.",
            "Welcome to the Buitenzorg OS 2026 Keynote — rendered 100% in pure Rust with DeckCraft & Vello CPU.",
        ),
    );
    // Decorative accent ribbon bar on left
    s1.shapes.push(rect_shape(
        &mut p, "AccentBar", "roundRect", [48.0, 56.0, 10.0, 310.0],
        Fill::Gradient(Gradient {
            stops: vec![
                GradientStop { pos: 0.0, color: coral.clone() },
                GradientStop { pos: 1.0, color: amber.clone() },
            ],
            shape: GradientShape::Linear { angle: 90.0, scaled: true },
            flip: None, rotate_with_shape: true, tile: [0.0; 4],
        }),
        None, None,
    ));
    // Tag badge
    s1.shapes.push(rect_shape(
        &mut p, "TagPill", "roundRect", [80.0, 58.0, 320.0, 32.0],
        Fill::solid(rgb(36, 26, 24)),
        Some(Line::solid(coral.clone(), 1.2)),
        Some(styled_text(&[(lang.t("WAVE 14 · STUDIO PRESENTASI PURE-RUST", "WAVE 14 · PURE-RUST PRESENTATION STUDIO"), 11.0, true, coral.clone(), Align::Center)], Anchor::Middle)),
    ));
    // Hero Headline
    s1.shapes.push(rect_shape(
        &mut p, "HeroTitle", "rect", [76.0, 104.0, 820.0, 150.0],
        Fill::None, None,
        Some(styled_text(
            &[
                (lang.t("Ekosistem Buitenzorg OS", "Buitenzorg OS Ecosystem"), 44.0, true, white.clone(), Align::Left),
                (lang.t("Kantor & Kreatif Native Rust", "Native Pure-Rust Office Suite"), 34.0, true, cyan.clone(), Align::Left),
            ],
            Anchor::Top,
        )),
    ));
    // Subtitle
    s1.shapes.push(rect_shape(
        &mut p, "HeroSub", "rect", [76.0, 260.0, 760.0, 80.0],
        Fill::None, None,
        Some(styled_text(
            &[(
                lang.t(
                    "Port resmi storytold/deckcraft v0.20.0 — Baca/Tulis .PPTX, Ekspor .PDF Searchable & Rendering Vello CPU tanpa ketergantungan X11.",
                    "Official port of storytold/deckcraft v0.20.0 — Native .PPTX Read/Write, Searchable .PDF Export & Vello CPU Rendering with zero X11.",
                ),
                16.0, false, slate.clone(), Align::Left,
            )],
            Anchor::Top,
        )),
    ));
    // 3 KPI Metric Cards along bottom
    let kpis = [
        ("133+", lang.t("Aplikasi Live QEMU", "Live QEMU Apps"), coral.clone()),
        (".PPTX", lang.t("Kompatibel PowerPoint", "PowerPoint Native"), cyan.clone()),
        ("Vello", lang.t("Render Vektor CPU SIMD", "CPU Vector Renderer"), emerald.clone()),
    ];
    for (i, (val, lbl, col)) in kpis.iter().enumerate() {
        let kx = 80.0 + (i as f64) * 276.0;
        s1.shapes.push(rect_shape(
            &mut p, &format!("KPI_{i}"), "roundRect", [kx, 378.0, 256.0, 108.0],
            card_bg.clone(), card_border.clone(),
            Some(styled_text(
                &[
                    (val, 30.0, true, col.clone(), Align::Left),
                    (lbl, 13.0, false, slate.clone(), Align::Left),
                ],
                Anchor::Middle,
            )),
        ));
    }
    p.slides.push(Arc::new(s1));

    // =========================================================================
    // SLIDE 2 — NATIVE LIVE CLUSTERED COLUMN CHART (ShapeKind::Chart)
    // =========================================================================
    let mut s2 = blank_slide(
        &mut p,
        lang.t("Pertumbuhan Ekosistem", "Ecosystem Growth"),
        dark_gradient_bg((12, 18, 32), (16, 28, 44)),
        "push",
        lang.t(
            "Grafik di samping dirender langsung oleh mesin DrawingML chart di dalam deckcraft-render (Vello CPU) dan tersimpan utuh ke file .PPTX.",
            "This chart is rendered natively by deckcraft-render's DrawingML engine (Vello CPU) and persists intact when saved to .PPTX.",
        ),
    );
    s2.shapes.push(rect_shape(
        &mut p, "S2Title", "rect", [48.0, 32.0, 860.0, 56.0],
        Fill::None, None,
        Some(styled_text(
            &[(lang.t("Pertumbuhan Aplikasi & Paket Pasar 2026", "2026 Ecosystem Apps & Marketplace Growth"), 28.0, true, white.clone(), Align::Left)],
            Anchor::Middle,
        )),
    ));
    let mut chart = Chart {
        kind: ChartType::Column,
        title: Some(lang.t("Aplikasi Terverifikasi Live QEMU per Kuartal", "Live QEMU Verified Apps per Quarter").into()),
        categories: vec!["Wave 1-4".into(), "Wave 5-7".into(), "Wave 8-10".into(), "Wave 11-14".into()],
        legend: Some("b".into()),
        data_labels: true,
        gridlines: true,
        chart_fill: Some(Fill::solid(rgb(248, 250, 252))),
        plot_fill: Some(Fill::solid(rgb(241, 245, 249))),
        ..Default::default()
    };
    chart.series.push(Series {
        name: lang.t("Aplikasi OS", "OS Apps").into(),
        values: vec![Some(39.0), Some(71.0), Some(113.0), Some(134.0)],
        fill: Some(Fill::solid(coral.clone())),
        ..Default::default()
    });
    chart.series.push(Series {
        name: lang.t("Paket Pasar", "Marketplace Pkgs").into(),
        values: vec![Some(45.0), Some(80.0), Some(122.0), Some(144.0)],
        fill: Some(Fill::solid(cyan.clone())),
        ..Default::default()
    });
    let cid = ShapeId(p.alloc_id().unwrap_or(600));
    s2.shapes.push(Shape {
        id: cid,
        name: "GrowthChart".into(),
        xfrm: Some(Xfrm::new(48.0, 102.0, 560.0, 392.0)),
        kind: ShapeKind::Chart(Box::new(chart)),
        ..Default::default()
    });
    // Right insights column
    s2.shapes.push(rect_shape(
        &mut p, "S2Insights", "roundRect", [632.0, 102.0, 280.0, 392.0],
        card_bg.clone(), card_border.clone(),
        Some(styled_text(
            &[
                (lang.t("Sorotan Utama", "Key Highlights"), 20.0, true, amber.clone(), Align::Left),
                (lang.t("• 100% Verifikasi Live QEMU", "• 100% Live QEMU Verified"), 14.5, true, white.clone(), Align::Left),
                (lang.t("  Semua aplikasi lolos uji otomatis & visual QA.", "  Every app passes automated selftest & visual QA."), 12.5, false, slate.clone(), Align::Left),
                (lang.t("• Wave 14 ArtCraft Pure-Rust", "• Wave 14 ArtCraft Pure-Rust"), 14.5, true, coral.clone(), Align::Left),
                (lang.t("  WordCraft, GridCraft, DeckCraft, PdfCraft & 6 studio kreatif lainnya.", "  WordCraft, GridCraft, DeckCraft, PdfCraft & 6 creative studios."), 12.5, false, slate.clone(), Align::Left),
                (lang.t("• Ribbon Responsif Multi-Layar", "• Multi-Screen Responsive Ribbon"), 14.5, true, emerald.clone(), Align::Left),
                (lang.t("  Otomatis adaptif di Ponsel, Tablet, PC & TV.", "  Adapts seamlessly across Phone, Tablet, PC & TV."), 12.5, false, slate.clone(), Align::Left),
            ],
            Anchor::Top,
        )),
    ));
    p.slides.push(Arc::new(s2));

    // =========================================================================
    // SLIDE 3 — NATIVE EXECUTIVE COMPARISON TABLE (ShapeKind::Table)
    // =========================================================================
    let mut s3 = blank_slide(
        &mut p,
        lang.t("Matriks Kompatibilitas", "Compatibility Matrix"),
        dark_gradient_bg((12, 18, 30), (24, 24, 42)),
        "wipe",
        lang.t(
            "Tabel ini dibuat dengan deckcraft-model::Table dan akan terbuka utuh sebagai tabel PowerPoint asli di Microsoft Office maupun LibreOffice.",
            "This table uses deckcraft-model::Table and opens as a native editable table in Microsoft PowerPoint and LibreOffice Impress.",
        ),
    );
    s3.shapes.push(rect_shape(
        &mut p, "S3Title", "rect", [48.0, 32.0, 860.0, 56.0],
        Fill::None, None,
        Some(styled_text(
            &[(lang.t("Matriks Kemampuan DeckCraft v0.20", "DeckCraft v0.20 Capability Matrix"), 28.0, true, white.clone(), Align::Left)],
            Anchor::Middle,
        )),
    ));
    let rows_data = if lang == Lang::Id {
        [
            ["Format / Modul", "Baca", "Simpan", "Mesin Pustaka Rust"],
            ["PowerPoint (.PPTX)", "Penuh", "Penuh", "deckcraft-pptx + craft-drawingml"],
            ["Dokumen PDF (.PDF)", "Ekspor", "Searchable", "deckcraft-pdf + krilla"],
            ["Gambar Slide (.PNG)", "Render", "2x Retina", "deckcraft-render (Vello CPU)"],
            ["UI Multi-Layar", "Adaptif", "4 Layar", "craft-bz-ui (HP/Tab/PC/TV)"],
        ]
    } else {
        [
            ["Format / Module", "Import", "Export", "Pure-Rust Engine Crate"],
            ["PowerPoint (.PPTX)", "Full", "Full", "deckcraft-pptx + craft-drawingml"],
            ["Searchable PDF (.PDF)", "—", "Vector+Text", "deckcraft-pdf + krilla"],
            ["Slide Image (.PNG)", "Live", "2x Retina", "deckcraft-render (Vello CPU)"],
            ["Multi-Screen Chrome", "Auto", "4 Devices", "craft-bz-ui (Phone/Tab/PC/TV)"],
        ]
    };
    let mut table = Table {
        cols: vec![220.0, 120.0, 150.0, 374.0],
        rows: Vec::new(),
        style: "medium2-accent1".into(),
        first_row: true,
        band_row: true,
        ..Default::default()
    };
    for (ri, rdata) in rows_data.iter().enumerate() {
        let mut cells = Vec::new();
        for txt in rdata {
            let mut cell = Cell::new(txt);
            cell.fill = Some(Fill::solid(if ri == 0 {
                rgb(234, 88, 12)
            } else if ri % 2 == 1 {
                rgb(241, 245, 249)
            } else {
                rgb(226, 232, 240)
            }));
            cell.text = styled_text(
                &[(
                    txt,
                    if ri == 0 { 14.5 } else { 13.5 },
                    ri == 0,
                    if ri == 0 { white.clone() } else { rgb(15, 23, 42) },
                    Align::Left,
                )],
                Anchor::Middle,
            );
            cells.push(cell);
        }
        table.rows.push(Row { height: if ri == 0 { 52.0 } else { 62.0 }, cells });
    }
    let tid = ShapeId(p.alloc_id().unwrap_or(650));
    s3.shapes.push(Shape {
        id: tid,
        name: "FeatureTable".into(),
        xfrm: Some(Xfrm::new(48.0, 114.0, 864.0, 300.0)),
        kind: ShapeKind::Table(table),
        ..Default::default()
    });
    s3.shapes.push(rect_shape(
        &mut p, "S3Footer", "roundRect", [48.0, 444.0, 864.0, 52.0],
        card_bg.clone(), card_border.clone(),
        Some(styled_text(
            &[(
                lang.t(
                    "Tips: Tekan F5 atau klik 'Tayang' di Ribbon untuk masuk Mode Presentasi Layar Penuh!",
                    "Tip: Press F5 or click 'Present' on the Ribbon to launch Full-Screen Slideshow Mode!",
                ),
                13.5, false, amber.clone(), Align::Center,
            )],
            Anchor::Middle,
        )),
    ));
    p.slides.push(Arc::new(s3));

    // =========================================================================
    // SLIDE 4 — 3-PILLAR ARCHITECTURE CARDS
    // =========================================================================
    let mut s4 = blank_slide(
        &mut p,
        lang.t("Arsitektur & Penutup", "Architecture & Closing"),
        dark_gradient_bg((14, 20, 36), (10, 32, 42)),
        "morph",
        lang.t(
            "Slide penutup merangkum arsitektur tiga lapis DeckCraft di Buitenzorg OS. Terima kasih!",
            "Closing slide summarizing DeckCraft's three-layer architecture on Buitenzorg OS. Thank you!",
        ),
    );
    s4.shapes.push(rect_shape(
        &mut p, "S4Title", "rect", [48.0, 34.0, 860.0, 58.0],
        Fill::None, None,
        Some(styled_text(
            &[(lang.t("Arsitektur Tiga Lapis di Buitenzorg OS", "Three-Layer Architecture on Buitenzorg OS"), 28.0, true, white.clone(), Align::Left)],
            Anchor::Middle,
        )),
    ));
    let pillars = [
        (
            "01",
            lang.t("Inti storytold/deckcraft", "storytold/deckcraft Core"),
            lang.t("AST presentasi, resolusi master/layout, parser OOXML .PPTX, grafik DrawingML & ekspor PDF krilla.", "Presentation AST, master/layout resolution, OOXML .PPTX parser, DrawingML charts & krilla PDF export."),
            coral.clone(),
        ),
        (
            "02",
            lang.t("Rasterizer Vello CPU", "Vello CPU Rasterizer"),
            lang.t("Rendering vektor SIMD akurat sub-piksel: gradien, bayangan halus, teks OpenType harfrust & skrifa.", "Sub-pixel SIMD vector rendering: gradients, soft shadows, OpenType shaping via harfrust & skrifa."),
            cyan.clone(),
        ),
        (
            "03",
            lang.t("Chrome craft-bz-ui", "craft-bz-ui Chrome"),
            lang.t("Ribbon Multi-Tab ala Microsoft Office yang ringan (+40 KB) dan responsif untuk HP, Tablet, PC & TV.", "Ultra-lightweight (+40 KB) MS-Office Multi-Tab Ribbon adapting cleanly to Phone, Tablet, PC & TV."),
            emerald.clone(),
        ),
    ];
    for (i, (num, heading, body, col)) in pillars.iter().enumerate() {
        let px = 48.0 + (i as f64) * 296.0;
        s4.shapes.push(rect_shape(
            &mut p, &format!("Pillar_{i}"), "roundRect", [px, 118.0, 272.0, 300.0],
            card_bg.clone(), Some(Line::solid(col.clone(), 1.8)),
            Some(styled_text(
                &[
                    (num, 36.0, true, col.clone(), Align::Left),
                    (heading, 18.0, true, white.clone(), Align::Left),
                    (body, 13.0, false, slate.clone(), Align::Left),
                ],
                Anchor::Top,
            )),
        ));
    }
    s4.shapes.push(rect_shape(
        &mut p, "S4CTA", "roundRect", [48.0, 444.0, 864.0, 52.0],
        Fill::solid(rgb(234, 88, 12)), None,
        Some(styled_text(
            &[("bz install deckcraft   ·   run deckcraft   ·   github.com/storytold/deckcraft", 14.5, true, white, Align::Center)],
            Anchor::Middle,
        )),
    ));
    p.slides.push(Arc::new(s4));

    p.fix_next_id();
    p
}

/// Inserts a new blank themed content slide into `p` and returns its index.
pub fn append_new_slide(p: &mut Presentation, lang: Lang) -> usize {
    let idx = p.slides.len() + 1;
    let mut sl = blank_slide(
        p,
        &format!("Slide {idx}"),
        dark_gradient_bg((14, 22, 38), (24, 32, 52)),
        "fade",
        lang.t("Catatan pembicara untuk slide baru.", "Speaker notes for new slide."),
    );
    sl.shapes.push(rect_shape(
        p, "NewTitle", "rect", [56.0, 56.0, 848.0, 76.0],
        Fill::None, None,
        Some(styled_text(
            &[(
                &format!("{} #{idx}", lang.t("Slide Baru — Buitenzorg OS", "New Slide — Buitenzorg OS")),
                32.0, true, rgb(248, 250, 252), Align::Left,
            )],
            Anchor::Middle,
        )),
    ));
    sl.shapes.push(rect_shape(
        p, "NewCard", "roundRect", [56.0, 152.0, 848.0, 290.0],
        Fill::solid(rgb(22, 34, 54)),
        Some(Line::solid(ColorRef::scheme(SchemeSlot::Accent1), 1.6)),
        Some(styled_text(
            &[(
                lang.t(
                    "Gunakan tab Sisipkan di Ribbon untuk menambahkan Kartu, Grafik Batang, Grafik Lingkaran, atau Tabel baru ke slide ini.",
                    "Use the Insert tab on the Ribbon to add Cards, Column Charts, Pie Charts, or Tables onto this slide.",
                ),
                17.0, false, rgb(203, 213, 225), Align::Left,
            )],
            Anchor::Middle,
        )),
    ));
    p.slides.push(Arc::new(sl));
    p.fix_next_id();
    p.slides.len() - 1
}

/// Inserts a callout card, column chart, pie chart, or 3x3 table onto the current slide.
pub fn insert_element(p: &mut Presentation, slide_idx: usize, kind: &str, lang: Lang) {
    let offset = ((p.slides.get(slide_idx).map(|s| s.shapes.len()).unwrap_or(0) % 4) as f64) * 26.0;
    let id = ShapeId(p.alloc_id().unwrap_or(900));
    let shape = match kind {
        "card" => Shape {
            id,
            name: "InsertedCard".into(),
            xfrm: Some(Xfrm::new(140.0 + offset, 150.0 + offset, 340.0, 130.0)),
            kind: ShapeKind::Shape,
            geom: Geom::preset("roundRect"),
            fill: Some(Fill::solid(rgb(249, 115, 22))),
            line: Some(Line::solid(rgb(255, 237, 213), 1.5)),
            text: Some(styled_text(
                &[
                    (lang.t("Kartu Sorotan", "Highlight Card"), 20.0, true, rgb(255, 255, 255), Align::Center),
                    ("DeckCraft · Vello CPU", 13.0, false, rgb(255, 237, 213), Align::Center),
                ],
                Anchor::Middle,
            )),
            ..Default::default()
        },
        "chart_col" | "chart_pie" => {
            let ct = if kind == "chart_pie" { ChartType::Pie } else { ChartType::Column };
            let mut ch = Chart::sample(ct);
            ch.title = Some(lang.t("Grafik Data Langsung", "Live Data Chart").into());
            ch.chart_fill = Some(Fill::solid(rgb(248, 250, 252)));
            Shape {
                id,
                name: "InsertedChart".into(),
                xfrm: Some(Xfrm::new(220.0 + offset, 130.0 + offset, 440.0, 290.0)),
                kind: ShapeKind::Chart(Box::new(ch)),
                ..Default::default()
            }
        }
        _ => {
            let mut tbl = Table {
                cols: vec![160.0, 140.0, 140.0],
                rows: vec![
                    Row { height: 42.0, cells: vec![Cell::new("Item"), Cell::new("Q3"), Cell::new("Q4")] },
                    Row { height: 42.0, cells: vec![Cell::new("Buitenzorg"), Cell::new("124"), Cell::new("134")] },
                    Row { height: 42.0, cells: vec![Cell::new("Craft Suite"), Cell::new("2"), Cell::new("10")] },
                ],
                style: "medium2-accent1".into(),
                first_row: true,
                band_row: true,
                ..Default::default()
            };
            for c in &mut tbl.rows[0].cells {
                c.fill = Some(Fill::solid(rgb(234, 88, 12)));
            }
            Shape {
                id,
                name: "InsertedTable".into(),
                xfrm: Some(Xfrm::new(240.0 + offset, 180.0 + offset, 440.0, 130.0)),
                kind: ShapeKind::Table(tbl),
                ..Default::default()
            }
        }
    };
    if let Some(s) = p.slides.get_mut(slide_idx) {
        Arc::make_mut(s).shapes.push(shape);
    }
    p.fix_next_id();
}

/// Applies one of upstream `deckcraft_model::theme::builtin_themes()` to the presentation master.
pub fn apply_theme(p: &mut Presentation, theme_idx: usize) -> String {
    let themes = builtin_themes();
    let th = themes.get(theme_idx % themes.len().max(1)).cloned().unwrap_or_default();
    let name = th.name.clone();
    if let Some(m) = p.masters.first_mut() {
        Arc::make_mut(m).theme = th;
    }
    name
}

/// Sets slide transition on active slide.
pub fn set_transition(p: &mut Presentation, slide_idx: usize, kind: &str) {
    if let Some(s) = p.slides.get_mut(slide_idx) {
        Arc::make_mut(s).transition = Some(Transition {
            kind: kind.into(),
            option: "l".into(),
            duration_ms: 450,
            advance_on_click: true,
            ..Default::default()
        });
    }
}

/// Changes slide aspect ratio (`16:9` Wide 960x540 or `4:3` Standard 720x540).
pub fn set_slide_size(p: &mut Presentation, size: Size) {
    p.slide_size = size;
}
