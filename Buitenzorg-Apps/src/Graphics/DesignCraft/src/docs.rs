//! Built-in editorial publication templates built directly on `designcraft-doc` v0.23.0.
//! Includes a 3-page Nusantara Heritage magazine spread (with embedded Mount Salak / Kebun Raya
//! Bogor cover photography, 2-column HarfRust-shaped typography, pull-quote, and prepress spec
//! sheet), a 2-page product brochure, and a bold print exhibition poster.

use std::sync::Arc;

use designcraft_color::{Color, Swatch};
use designcraft_doc::build::NewDocument;
use designcraft_doc::{
    Align, Asset, AssetData, AssetId, Content, Document, Fill, Fitting, Graphic, Intent, Item,
    ItemId, Leading, Margins, ParaAttrs, ParaFormat, Shape, SpreadRef, Stroke, StrokeAlign,
    TextFrameOptions,
};
use designcraft_geom::{Affine, Rect, Unit, shapes, units};

use crate::i18n::Lang;

/// Shared Mount Salak / Kebun Raya Bogor golden-hour photography (800x533 JPEG).
pub const SALAK_PHOTO_JPG: &[u8] = include_bytes!("../../PhotoCraft/assets/salak_sunrise.jpg");

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum DocTemplate {
    Magazine,
    Brochure,
    Poster,
}

/// Editorial CMYK/RGB swatch palette registered on every publication.
pub const EDITORIAL_SWATCHES: &[(&str, [u8; 3], [f32; 4])] = &[
    ("Editorial Violet", [139, 92, 246], [0.56, 0.72, 0.0, 0.0]),
    ("Studio Magenta", [219, 39, 119], [0.08, 0.94, 0.24, 0.0]),
    ("Deep Indigo", [24, 24, 58], [0.95, 0.92, 0.35, 0.60]),
    ("Bogor Emerald", [13, 148, 136], [0.84, 0.14, 0.45, 0.05]),
    ("Golden Amber", [217, 119, 6], [0.05, 0.56, 0.98, 0.02]),
    ("Warm Ivory", [250, 247, 242], [0.01, 0.02, 0.04, 0.0]),
    ("Slate Charcoal", [30, 41, 59], [0.78, 0.64, 0.46, 0.52]),
    ("Soft Lilac", [243, 232, 255], [0.08, 0.14, 0.0, 0.0]),
];

fn register_swatches(doc: &mut Document) {
    for &(name, rgb, _cmyk) in EDITORIAL_SWATCHES {
        let c = Color::rgb(
            rgb[0] as f32 / 255.0,
            rgb[1] as f32 / 255.0,
            rgb[2] as f32 / 255.0,
        );
        doc.swatches.push(Swatch::color(name, c));
    }
}

fn add_rect_item(
    doc: &mut Document,
    spread: SpreadRef,
    r: Rect,
    name: &str,
    fill_swatch: &str,
    stroke_swatch: Option<(&str, f64)>,
    opacity: f32,
) -> ItemId {
    let lid = doc.default_layer();
    let id = ItemId(doc.alloc());
    let mut it = Item::new(id, lid, Shape::Rectangle, shapes::rectangle(r));
    it.name = name.into();
    it.fill = Fill::swatch(fill_swatch);
    it.opacity = opacity;
    if let Some((sw, wt)) = stroke_swatch {
        it.stroke = Stroke {
            swatch: sw.into(),
            weight: wt,
            align: StrokeAlign::Inside,
            ..Stroke::none()
        };
    }
    let _ = doc.insert_item(spread, it, None);
    id
}

fn add_oval_item(
    doc: &mut Document,
    spread: SpreadRef,
    r: Rect,
    name: &str,
    fill_swatch: &str,
    opacity: f32,
) -> ItemId {
    let lid = doc.default_layer();
    let id = ItemId(doc.alloc());
    let mut it = Item::new(id, lid, Shape::Oval, shapes::ellipse(r));
    it.name = name.into();
    it.fill = Fill::swatch(fill_swatch);
    it.opacity = opacity;
    let _ = doc.insert_item(spread, it, None);
    id
}

fn add_photo_item(
    doc: &mut Document,
    spread: SpreadRef,
    r: Rect,
    name: &str,
    asset: AssetId,
    nat_w: f64,
    nat_h: f64,
) -> ItemId {
    let lid = doc.default_layer();
    let id = ItemId(doc.alloc());
    let mut it = Item::new(id, lid, Shape::Rectangle, shapes::rectangle(r));
    it.name = name.into();
    // Scale image proportionally to fill the frame (FillProportionally).
    let sx = r.width() / nat_w.max(1.0);
    let sy = r.height() / nat_h.max(1.0);
    let s = sx.max(sy);
    let dw = nat_w * s;
    let dh = nat_h * s;
    let tx = r.x0 + (r.width() - dw) * 0.5;
    let ty = r.y0 + (r.height() - dh) * 0.5;
    it.content = Content::Graphic(Graphic {
        transparency: Default::default(),
        layer_options: None,
        asset,
        size: (nat_w, nat_h),
        xf: Affine::translate((tx, ty)) * Affine::scale(s),
        clip: None,
        auto_fit: Fitting::FillProportionally,
        fit_align: 4,
        crop: [0.0; 4],
        wrap: Default::default(),
        fill: Fill::none(),
        color: None,
    });
    let _ = doc.insert_item(spread, it, None);
    id
}

#[allow(clippy::too_many_arguments)]
fn add_styled_text(
    doc: &mut Document,
    spread: SpreadRef,
    r: Rect,
    name: &str,
    text: &str,
    family: &str,
    style: &str,
    size_pt: f64,
    color_swatch: &str,
    align: Align,
    leading_pt: Option<f64>,
    columns: u32,
) -> ItemId {
    let lid = doc.default_layer();
    let para = ParaFormat {
        para: ParaAttrs {
            align: Some(align),
            hyphenate: Some(false),
            space_after: Some(6.0),
            ..Default::default()
        },
        ..Default::default()
    };
    let Ok((iid, sid)) = doc.add_text_frame(spread, r, lid, text, para) else {
        return ItemId(0);
    };
    if let Some(st) = doc.story_mut(sid) {
        st.format_chars(0..text.len(), |f| {
            f.over.font_family = Some(family.into());
            f.over.font_style = Some(style.into());
            f.over.size = Some(size_pt);
            f.over.fill = Some(color_swatch.into());
            if let Some(ld) = leading_pt {
                f.over.leading = Some(Leading::Points(ld));
            }
        });
    }
    if let Some(it) = doc.item_mut(iid) {
        it.name = name.into();
        if columns > 1 {
            if let Content::Text(tf) = &mut it.content {
                tf.options = TextFrameOptions {
                    columns,
                    gutter: 18.0,
                    column_rule: true,
                    column_rule_weight: 0.75,
                    column_rule_color: "Editorial Violet".into(),
                    column_rule_tint: 0.45,
                    ..TextFrameOptions::default()
                };
            }
        }
    }
    iid
}

fn embed_salak_asset(doc: &mut Document) -> AssetId {
    let aid = AssetId(doc.alloc());
    doc.assets.insert(
        aid,
        Arc::new(Asset {
            id: aid,
            name: "salak_sunrise.jpg".into(),
            mime: "image/jpeg".into(),
            data: AssetData::embedded(SALAK_PHOTO_JPG.to_vec()),
            ..Default::default()
        }),
    );
    aid
}

pub fn build_document(tpl: DocTemplate, lang: Lang) -> Document {
    match tpl {
        DocTemplate::Magazine => build_magazine(lang),
        DocTemplate::Brochure => build_brochure(lang),
        DocTemplate::Poster => build_poster(lang),
    }
}

/// 3-Page A4 Editorial Magazine ("NUSANTARA HERITAGE — Edisi Buitenzorg 2026")
fn build_magazine(lang: Lang) -> Document {
    let mm = units::PT_PER_MM;
    let w = 210.0 * mm; // 595.28 pt
    let h = 297.0 * mm; // 841.89 pt
    let nd = NewDocument {
        title: if lang.is_en() {
            "Nusantara Heritage — Issue 14".into()
        } else {
            "Nusantara Heritage — Edisi 14".into()
        },
        intent: Intent::Print,
        width: w,
        height: h,
        pages: 3,
        start_page: 1,
        facing_pages: false,
        columns: 2,
        gutter: 18.0,
        margins: Margins::uniform(40.0),
        bleed: [3.0 * mm; 4], // Standard 3mm print bleed
        units: Unit::Millimeters,
        ..NewDocument::default()
    };
    let mut doc = Document::new(&nd);
    register_swatches(&mut doc);
    let photo = embed_salak_asset(&mut doc);

    // ─── PAGE 1: MAGAZINE COVER ──────────────────────────────────────────────
    let p0 = SpreadRef::Doc(0);
    // Top editorial header backdrop
    add_rect_item(&mut doc, p0, Rect::new(0.0, 0.0, w, 178.0), "Cover Header Band", "Deep Indigo", None, 1.0);
    // Violet + Magenta ribbon strip
    add_rect_item(&mut doc, p0, Rect::new(0.0, 172.0, w * 0.68, 178.0), "Violet Rule", "Editorial Violet", None, 1.0);
    add_rect_item(&mut doc, p0, Rect::new(w * 0.68, 172.0, w, 178.0), "Magenta Rule", "Studio Magenta", None, 1.0);

    // Kicker & Issue badge
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 26.0, w - 40.0, 46.0),
        "Cover Kicker",
        if lang.is_en() {
            "SPECIAL EDITION  |  BUITENZORG DESIGN & ARCHITECTURE  |  VOL. 14 · 2026"
        } else {
            "EDISI KHUSUS  |  DESAIN & ARSITEKTUR BUITENZORG  |  VOL. 14 · 2026"
        },
        "Inter",
        "SemiBold",
        9.5,
        "[Paper]",
        Align::Left,
        None,
        1,
    );

    // Masthead
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(38.0, 48.0, w - 38.0, 132.0),
        "Masthead NUSANTARA",
        "NUSANTARA",
        "Source Serif 4",
        "Bold",
        64.0,
        "[Paper]",
        Align::Left,
        Some(64.0),
        1,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 128.0, w - 40.0, 160.0),
        "Cover Subtitle",
        if lang.is_en() {
            "HERITAGE, TROPICAL BOTANY & MODERN PRINTING CRAFT"
        } else {
            "WARISAN BUDAYA, BOTANI TROPIS & SENI TATA LETAK MODERN"
        },
        "Inter",
        "Regular",
        13.0,
        "Soft Lilac",
        Align::Left,
        None,
        1,
    );

    // Hero Full-Bleed Photography Frame (Mount Salak & Kebun Raya Bogor)
    add_photo_item(
        &mut doc,
        p0,
        Rect::new(0.0, 178.0, w, 624.0),
        "Hero Photo: Mount Salak Sunrise",
        photo,
        800.0,
        533.0,
    );

    // Semi-transparent editorial callout pill on cover photo
    add_rect_item(
        &mut doc,
        p0,
        Rect::new(40.0, 468.0, 405.0, 596.0),
        "Cover Feature Box",
        "Deep Indigo",
        Some(("Editorial Violet", 2.0)),
        0.88,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(56.0, 482.0, 390.0, 502.0),
        "Feature Tag",
        if lang.is_en() { "COVER STORY" } else { "LIPUTAN UTAMA" },
        "Inter",
        "Bold",
        10.0,
        "Golden Amber",
        Align::Left,
        None,
        1,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(56.0, 502.0, 390.0, 586.0),
        "Feature Headline",
        if lang.is_en() {
            "Golden Dawn Over Mount Salak & Buitenzorg Gardens"
        } else {
            "Fajar Emas di Kaki Gunung Salak & Kebun Raya Bogor"
        },
        "Source Serif 4",
        "Bold",
        24.0,
        "[Paper]",
        Align::Left,
        Some(28.0),
        1,
    );

    // Circular issue seal badge
    add_oval_item(&mut doc, p0, Rect::new(456.0, 488.0, 554.0, 586.0), "Issue Badge Oval", "Studio Magenta", 0.96);
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(462.0, 514.0, 548.0, 566.0),
        "Badge Caption",
        if lang.is_en() { "PRINT\nPDF/X-4\n300 DPI" } else { "CETAK\nPDF/X-4\n300 DPI" },
        "Inter",
        "Bold",
        12.5,
        "[Paper]",
        Align::Center,
        Some(15.0),
        1,
    );

    // Bottom Ivory Cover Strip with 3 Story Teasers
    add_rect_item(&mut doc, p0, Rect::new(0.0, 624.0, w, h), "Cover Footer Panel", "Warm Ivory", None, 1.0);
    add_rect_item(&mut doc, p0, Rect::new(40.0, 646.0, 206.0, 650.0), "Teaser Rule 1", "Editorial Violet", None, 1.0);
    add_rect_item(&mut doc, p0, Rect::new(222.0, 646.0, 388.0, 650.0), "Teaser Rule 2", "Bogor Emerald", None, 1.0);
    add_rect_item(&mut doc, p0, Rect::new(404.0, 646.0, 555.0, 650.0), "Teaser Rule 3", "Studio Magenta", None, 1.0);

    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 658.0, 206.0, 770.0),
        "Teaser 1",
        if lang.is_en() {
            "01 / TYPOGRAPHY\nMulti-column OpenType shaping with HarfRust & Vello CPU."
        } else {
            "01 / TIPOGRAFI\nPenataan multi-kolom OpenType dengan HarfRust & Vello CPU."
        },
        "Inter",
        "SemiBold",
        10.5,
        "Slate Charcoal",
        Align::Left,
        Some(15.0),
        1,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(222.0, 658.0, 388.0, 770.0),
        "Teaser 2",
        if lang.is_en() {
            "02 / PREPRESS\nCMYK swatches, 3mm print bleed & selectable vector PDF."
        } else {
            "02 / PRA-CETAK\nSwatch CMYK, bleed cetak 3mm & ekspor PDF vektor murni."
        },
        "Inter",
        "SemiBold",
        10.5,
        "Slate Charcoal",
        Align::Left,
        Some(15.0),
        1,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(404.0, 658.0, 555.0, 770.0),
        "Teaser 3",
        if lang.is_en() {
            "03 / BUITENZORG OS\nZero-bloat native Rust publishing crafted for all screens."
        } else {
            "03 / BUITENZORG OS\nPenerbitan Rust natif ultra-ringan untuk semua layar."
        },
        "Inter",
        "SemiBold",
        10.5,
        "Slate Charcoal",
        Align::Left,
        Some(15.0),
        1,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 796.0, w - 40.0, 822.0),
        "Cover Colophon",
        "DESIGNCRAFT v0.23.0  ·  BUITENZORG OS EDITION  ·  ISSN 2987-4410",
        "Inter",
        "Regular",
        8.5,
        "Editorial Violet",
        Align::Center,
        None,
        1,
    );

    // ─── PAGE 2: 2-COLUMN EDITORIAL FEATURE SPREAD ───────────────────────────
    let p1 = SpreadRef::Doc(1);
    add_rect_item(&mut doc, p1, Rect::new(0.0, 0.0, w, h), "Editorial Paper", "Warm Ivory", None, 1.0);
    add_rect_item(&mut doc, p1, Rect::new(40.0, 40.0, w - 40.0, 44.0), "Running Header Rule", "Editorial Violet", None, 1.0);
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 50.0, w - 40.0, 68.0),
        "Section Running Head",
        if lang.is_en() {
            "FEATURE ESSAY  —  LANDSCAPE & BOTANICAL HERITAGE"
        } else {
            "ESAI UTAMA  —  LANSKAP & WARISAN BOTANI"
        },
        "Inter",
        "Bold",
        9.5,
        "Editorial Violet",
        Align::Left,
        None,
        1,
    );
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 74.0, w - 40.0, 146.0),
        "Article Headline",
        if lang.is_en() {
            "Living Architecture: Two Centuries of Bogor's Botanical Sanctuary"
        } else {
            "Arsitektur Hidup: Dua Abad Suaka Botani Kota Buitenzorg"
        },
        "Source Serif 4",
        "Bold",
        28.0,
        "Deep Indigo",
        Align::Left,
        Some(33.0),
        1,
    );
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 152.0, w - 40.0, 192.0),
        "Article Deck",
        if lang.is_en() {
            "How misty mornings beneath Mount Salak inspired a clean typographic language for Buitenzorg OS's native desktop publishing suite."
        } else {
            "Bagaimana kabut pagi di kaki Gunung Salak menginspirasi tata letak tipografi bersih bagi studio penerbitan natif Buitenzorg OS."
        },
        "Source Serif 4",
        "Italic",
        13.0,
        "Slate Charcoal",
        Align::Left,
        Some(18.0),
        1,
    );

    // Embedded inset photo + caption
    add_photo_item(&mut doc, p1, Rect::new(40.0, 206.0, 355.0, 412.0), "Inset Photo", photo, 800.0, 533.0);
    // Pull-quote card beside the photo
    add_rect_item(
        &mut doc,
        p1,
        Rect::new(372.0, 206.0, w - 40.0, 412.0),
        "Pull Quote Card",
        "Soft Lilac",
        Some(("Editorial Violet", 1.5)),
        1.0,
    );
    add_rect_item(&mut doc, p1, Rect::new(372.0, 206.0, 378.0, 412.0), "Quote Accent Bar", "Studio Magenta", None, 1.0);
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(392.0, 224.0, w - 54.0, 396.0),
        "Pull Quote Text",
        if lang.is_en() {
            "\"Precision grid systems and crisp vector typography turn raw data into timeless editorial stories — even on lightweight bare-metal hardware.\"\n\n— Buitenzorg Design Guild"
        } else {
            "\"Sistem grid presisi dan tipografi vektor tajam mengubah gagasan mentah menjadi karya editorial abadi — bahkan di perangkat keras ringan.\"\n\n— Serikat Desain Buitenzorg"
        },
        "Source Serif 4",
        "SemiBold",
        13.5,
        "Deep Indigo",
        Align::Left,
        Some(19.5),
        1,
    );

    // Genuine 2-Column Threaded Editorial Body Frame!
    let body = if lang.is_en() {
        "Founded in 1817 at the foot of Mount Salak, Kebun Raya Bogor blends scientific taxonomy with serene tropical geometry. Palms align along axial promenades, lotus ponds mirror the dawn sky, and every specimen carries a meticulous archival label.\n\n\
        DesignCraft brings that same typographic discipline to Buitenzorg OS. Built directly on storytold/designcraft's pure-Rust composition engine, every paragraph is shaped via HarfRust and Skrifa, rasterized cleanly with Vello CPU, and exported to press-ready PDF via Krilla with embedded font subsets.\n\n\
        From multi-column newsletters and academic journals to posters and print brochures, designers control exact millimeter grids, 3mm bleed boxes, CMYK color swatches, and live page spreads without external runtime bloat.\n\n\
        Because the entire pipeline runs natively as a static ELF with zero unsafe code in the engine, rendering stays crisp on desktop workstations, tablets, and compact handheld screens alike."
    } else {
        "Didirikan tahun 1817 di kaki Gunung Salak, Kebun Raya Bogor memadukan taksonomi ilmiah dengan geometri tropis yang tenang. Barisan pohon palem membentuk koridor simetris, kolam teratai memantulkan cahaya fajar, dan setiap koleksi memiliki label arsip yang rapi.\n\n\
        DesignCraft membawa disiplin tipografi yang sama ke Buitenzorg OS. Dibangun langsung di atas mesin tata letak Rust murni storytold/designcraft, setiap paragraf dibentuk oleh HarfRust dan Skrifa, dirender tajam oleh Vello CPU, serta diekspor ke PDF siap cetak melalui Krilla.\n\n\
        Mulai dari majalah multi-kolom dan jurnal akademik hingga brosur dan poster pameran, desainer mengatur grid milimeter presisi, area bleed 3mm, palet warna CMYK, serta halaman cetak tanpa ketergantungan runtime berat.\n\n\
        Seluruh alur kerja berjalan sebagai ELF statis natif dengan nol kode unsafe di mesin intinya, menjaga hasil render tetap tajam di PC desktop, tablet, maupun layar ponsel."
    };
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 434.0, w - 40.0, 772.0),
        "2-Column Editorial Story",
        body,
        "Source Serif 4",
        "Regular",
        10.5,
        "Slate Charcoal",
        Align::LeftJustified,
        Some(15.5),
        2,
    );

    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 796.0, w - 40.0, 818.0),
        "Page 2 Folio",
        "02  ·  NUSANTARA HERITAGE  ·  DESIGNCRAFT EDITORIAL SUITE",
        "Inter",
        "Regular",
        8.5,
        "Editorial Violet",
        Align::Right,
        None,
        1,
    );

    // ─── PAGE 3: PREPRESS SPEC SHEET & FEATURE SHOWCASE ──────────────────────
    let p2 = SpreadRef::Doc(2);
    add_rect_item(&mut doc, p2, Rect::new(0.0, 0.0, w, 148.0), "Spec Header Banner", "Editorial Violet", None, 1.0);
    add_styled_text(
        &mut doc,
        p2,
        Rect::new(40.0, 34.0, w - 40.0, 62.0),
        "Spec Kicker",
        if lang.is_en() { "TECHNICAL SPECIFICATIONS" } else { "SPESIFIKASI PRA-CETAK" },
        "Inter",
        "Bold",
        10.5,
        "Soft Lilac",
        Align::Left,
        None,
        1,
    );
    add_styled_text(
        &mut doc,
        p2,
        Rect::new(40.0, 62.0, w - 40.0, 128.0),
        "Spec Headline",
        if lang.is_en() {
            "Press-Ready Production Pipeline"
        } else {
            "Alur Produksi Cetak Profesional"
        },
        "Source Serif 4",
        "Bold",
        32.0,
        "[Paper]",
        Align::Left,
        Some(36.0),
        1,
    );

    // 3 Feature Cards
    let cards = [
        (
            "Editorial Violet",
            if lang.is_en() { "VELLO CPU\nRASTERIZER" } else { "RASTERISASI\nVELLO CPU" },
            if lang.is_en() {
                "Anti-aliased vector paths, alpha blending, gradients, and crisp OpenType outlines with zero GPU dependency."
            } else {
                "Kurva vektor anti-alias, transparansi, gradien, dan glif OpenType tajam tanpa ketergantungan GPU."
            },
        ),
        (
            "Bogor Emerald",
            if lang.is_en() { "KRILLA PDF\nPRINT ENGINE" } else { "MESIN PDF\nCETAK KRILLA" },
            if lang.is_en() {
                "Exports real selectable text with embedded font subsets, TrimBox/BleedBox geometry, and registration marks."
            } else {
                "Ekspor teks vektor yang dapat diseleksi dengan subset font tertanam, kotak Trim/Bleed, dan tanda potong."
            },
        ),
        (
            "Studio Magenta",
            if lang.is_en() { "MULTI-SCREEN\nRESPONSIVE UI" } else { "UI RESPONSIF\nMULTI-LAYAR" },
            if lang.is_en() {
                "Fluent 5-Tab Ribbon adapts automatically across Phone, Tablet, Desktop PC, and 10-Foot TV displays."
            } else {
                "Ribbon 5-Tab otomatis beradaptasi di layar Ponsel, Tablet, PC Desktop, hingga TV 10-Kaki."
            },
        ),
    ];

    for (idx, (sw, title, desc)) in cards.iter().enumerate() {
        let x0 = 40.0 + idx as f64 * 176.0;
        let x1 = x0 + 162.0;
        add_rect_item(
            &mut doc,
            p2,
            Rect::new(x0, 178.0, x1, 412.0),
            &format!("Spec Card {}", idx + 1),
            "Warm Ivory",
            Some((sw, 1.5)),
            1.0,
        );
        add_rect_item(
            &mut doc,
            p2,
            Rect::new(x0, 178.0, x1, 192.0),
            &format!("Spec Card Bar {}", idx + 1),
            sw,
            None,
            1.0,
        );
        add_styled_text(
            &mut doc,
            p2,
            Rect::new(x0 + 12.0, 206.0, x1 - 12.0, 258.0),
            &format!("Card Title {}", idx + 1),
            title,
            "Inter",
            "Bold",
            13.5,
            "Deep Indigo",
            Align::Left,
            Some(17.0),
            1,
        );
        add_styled_text(
            &mut doc,
            p2,
            Rect::new(x0 + 12.0, 266.0, x1 - 12.0, 398.0),
            &format!("Card Desc {}", idx + 1),
            desc,
            "Inter",
            "Regular",
            10.0,
            "Slate Charcoal",
            Align::Left,
            Some(15.0),
            1,
        );
    }

    // Swatch Verification Strip
    add_rect_item(&mut doc, p2, Rect::new(40.0, 444.0, w - 40.0, 624.0), "Swatch Spec Panel", "Deep Indigo", None, 1.0);
    add_styled_text(
        &mut doc,
        p2,
        Rect::new(58.0, 462.0, w - 58.0, 492.0),
        "Swatch Strip Heading",
        if lang.is_en() { "PUBLICATION COLOR SYSTEM · CMYK & RGB SWATCHES" } else { "SISTEM WARNA PUBLIKASI · SWATCH CMYK & RGB" },
        "Inter",
        "Bold",
        11.0,
        "Soft Lilac",
        Align::Left,
        None,
        1,
    );
    let bar_swatches = [
        "Editorial Violet",
        "Studio Magenta",
        "Bogor Emerald",
        "Golden Amber",
        "Soft Lilac",
        "Warm Ivory",
    ];
    for (idx, sw) in bar_swatches.iter().enumerate() {
        let bx = 58.0 + idx as f64 * 80.0;
        add_rect_item(&mut doc, p2, Rect::new(bx, 504.0, bx + 68.0, 574.0), sw, sw, None, 1.0);
        add_styled_text(
            &mut doc,
            p2,
            Rect::new(bx, 582.0, bx + 68.0, 610.0),
            &format!("Label {sw}"),
            sw.split_whitespace().last().unwrap_or(sw),
            "Inter",
            "Regular",
            8.0,
            "[Paper]",
            Align::Center,
            None,
            1,
        );
    }

    // Production checklist footer card
    add_rect_item(
        &mut doc,
        p2,
        Rect::new(40.0, 650.0, w - 40.0, 774.0),
        "Prepress Notes",
        "Soft Lilac",
        Some(("Editorial Violet", 1.0)),
        1.0,
    );
    add_styled_text(
        &mut doc,
        p2,
        Rect::new(58.0, 668.0, w - 58.0, 760.0),
        "Prepress Checklist",
        if lang.is_en() {
            "PREPRESS SUMMARY\nFormat: ISO A4 (210 × 297 mm)  |  Bleed: 3.0 mm all sides  |  Margins: 14.1 mm\nFonts: Source Serif 4, Source Sans 3, JetBrains Mono (SIL OFL 1.1 embedded subsets)\nEngine: storytold/designcraft v0.23.0 (Apache-2.0 OR MIT) — Ported to Buitenzorg OS"
        } else {
            "RINGKASAN PRA-CETAK\nFormat: ISO A4 (210 × 297 mm)  |  Bleed: 3.0 mm semua sisi  |  Margin: 14.1 mm\nFont: Source Serif 4, Source Sans 3, JetBrains Mono (SIL OFL 1.1 subset tertanam)\nMesin: storytold/designcraft v0.23.0 (Apache-2.0 OR MIT) — Port Buitenzorg OS"
        },
        "Inter",
        "Regular",
        9.0,
        "Deep Indigo",
        Align::Left,
        Some(15.5),
        1,
    );
    add_styled_text(
        &mut doc,
        p2,
        Rect::new(40.0, 796.0, w - 40.0, 818.0),
        "Page 3 Folio",
        "03  ·  NUSANTARA HERITAGE  ·  PREPRESS & PRODUCTION",
        "Inter",
        "Regular",
        8.5,
        "Editorial Violet",
        Align::Right,
        None,
        1,
    );

    doc
}

/// 2-Page Product Brochure
fn build_brochure(lang: Lang) -> Document {
    let mm = units::PT_PER_MM;
    let w = 210.0 * mm;
    let h = 297.0 * mm;
    let mut doc = Document::new(&NewDocument {
        title: if lang.is_en() { "Buitenzorg OS Brochure".into() } else { "Brosur Buitenzorg OS".into() },
        intent: Intent::Print,
        width: w,
        height: h,
        pages: 2,
        facing_pages: false,
        columns: 2,
        gutter: 16.0,
        margins: Margins::uniform(36.0),
        bleed: [3.0 * mm; 4],
        units: Unit::Millimeters,
        ..NewDocument::default()
    });
    register_swatches(&mut doc);
    let photo = embed_salak_asset(&mut doc);

    let p0 = SpreadRef::Doc(0);
    add_rect_item(&mut doc, p0, Rect::new(0.0, 0.0, w, 340.0), "Brochure Hero Bg", "Deep Indigo", None, 1.0);
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 46.0, w - 40.0, 146.0),
        "Brochure Title",
        if lang.is_en() { "BUITENZORG\nCREATIVE SUITE" } else { "BUITENZORG\nCREATIVE SUITE" },
        "Source Serif 4",
        "Bold",
        46.0,
        "[Paper]",
        Align::Left,
        Some(50.0),
        1,
    );
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 168.0, w - 40.0, 260.0),
        "Brochure Lead",
        if lang.is_en() {
            "Pure-Rust desktop publishing, photography, spreadsheets, slides, and PDF engineering — engineered for speed and clarity."
        } else {
            "Studio penerbitan desktop, fotografi, spreadsheet, presentasi, dan PDF berbasis Rust murni — dirancang untuk kecepatan dan kejernihan."
        },
        "Inter",
        "Regular",
        15.0,
        "Soft Lilac",
        Align::Left,
        Some(22.0),
        1,
    );
    add_photo_item(&mut doc, p0, Rect::new(40.0, 272.0, w - 40.0, 620.0), "Brochure Photo", photo, 800.0, 533.0);
    add_rect_item(&mut doc, p0, Rect::new(40.0, 646.0, w - 40.0, 784.0), "Brochure CTA", "Editorial Violet", None, 1.0);
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(60.0, 668.0, w - 60.0, 766.0),
        "CTA Copy",
        if lang.is_en() {
            "INSTALL IN ONE COMMAND\nbz install designcraft\nStatic native ELF · Offline-first · OpenType & Krilla PDF"
        } else {
            "PASANG DALAM SATU PERINTAH\nbz install designcraft\nELF statis natif · Siap Luring · OpenType & Krilla PDF"
        },
        "Inter",
        "Bold",
        16.0,
        "[Paper]",
        Align::Center,
        Some(24.0),
        1,
    );

    let p1 = SpreadRef::Doc(1);
    add_rect_item(&mut doc, p1, Rect::new(0.0, 0.0, w, h), "Back Cover Paper", "Warm Ivory", None, 1.0);
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 52.0, w - 40.0, 120.0),
        "Back Heading",
        if lang.is_en() { "Why Teams Choose DesignCraft" } else { "Mengapa Memilih DesignCraft" },
        "Source Serif 4",
        "Bold",
        28.0,
        "Deep Indigo",
        Align::Left,
        None,
        1,
    );
    add_styled_text(
        &mut doc,
        p1,
        Rect::new(40.0, 130.0, w - 40.0, 720.0),
        "Back Columns",
        if lang.is_en() {
            "1. True Typographic Fidelity\nEvery frame composes with HarfRust OpenType shaping, proper kerning, multi-column text flow, and crisp Vello CPU rendering.\n\n2. Print-Ready Output\nExport directly to PDF with embedded font subsets, exact millimeter TrimBox and 3mm BleedBox geometry, plus optional crop marks.\n\n3. Portable Anywhere\nRuns seamlessly across Buitenzorg OS desktops, tablets, mobile layouts, and 10-foot displays with bilingual Indonesian & English menus."
        } else {
            "1. Presisi Tipografi Sejati\nSetiap bingkai ditata menggunakan HarfRust OpenType, kerning presisi, aliran teks multi-kolom, serta render Vello CPU tajam.\n\n2. Siap Naik Cetak\nEkspor langsung ke PDF dengan subset font tertanam, ukuran TrimBox milimeter presisi, Bleed 3mm, serta tanda potong opsional.\n\n3. Adaptif di Semua Layar\nBerjalan mulus di desktop Buitenzorg OS, tablet, ponsel, dan layar TV 10-kaki dengan antarmuka dwibahasa Indonesia & Inggris."
        },
        "Inter",
        "Regular",
        12.5,
        "Slate Charcoal",
        Align::Left,
        Some(20.0),
        2,
    );
    doc
}

/// 1-Page Exhibition Poster
fn build_poster(lang: Lang) -> Document {
    let mm = units::PT_PER_MM;
    let w = 210.0 * mm;
    let h = 297.0 * mm;
    let mut doc = Document::new(&NewDocument {
        title: if lang.is_en() { "Bogor Print Expo Poster".into() } else { "Poster Pameran Cetak Bogor".into() },
        intent: Intent::Print,
        width: w,
        height: h,
        pages: 1,
        facing_pages: false,
        margins: Margins::uniform(32.0),
        bleed: [3.0 * mm; 4],
        units: Unit::Millimeters,
        ..NewDocument::default()
    });
    register_swatches(&mut doc);
    let photo = embed_salak_asset(&mut doc);
    let p0 = SpreadRef::Doc(0);
    add_rect_item(&mut doc, p0, Rect::new(0.0, 0.0, w, h), "Poster Backdrop", "Deep Indigo", None, 1.0);
    add_oval_item(&mut doc, p0, Rect::new(310.0, -40.0, 640.0, 290.0), "Violet Orb", "Editorial Violet", 0.55);
    add_oval_item(&mut doc, p0, Rect::new(-80.0, 520.0, 260.0, 860.0), "Magenta Orb", "Studio Magenta", 0.45);
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(40.0, 44.0, w - 40.0, 200.0),
        "Poster Headline",
        if lang.is_en() { "BOGOR\nPRINT\nBIENNALE" } else { "BIENNALE\nDESAIN\nBOGOR" },
        "Source Serif 4",
        "Bold",
        54.0,
        "[Paper]",
        Align::Left,
        Some(56.0),
        1,
    );
    add_photo_item(&mut doc, p0, Rect::new(40.0, 240.0, w - 40.0, 590.0), "Poster Centerpiece", photo, 800.0, 533.0);
    add_rect_item(&mut doc, p0, Rect::new(40.0, 618.0, w - 40.0, 790.0), "Poster Info Card", "Warm Ivory", Some(("Golden Amber", 2.0)), 0.96);
    add_styled_text(
        &mut doc,
        p0,
        Rect::new(62.0, 640.0, w - 62.0, 770.0),
        "Poster Details",
        if lang.is_en() {
            "OCTOBER 17 – 25, 2026  ·  KEBUN RAYA PAVILION\nFeaturing live workshops on pure-Rust editorial typography, color management, and open publishing."
        } else {
            "17 – 25 OKTOBER 2026  ·  PAVILIUN KEBUN RAYA\nMenghadirkan lokakarya langsung tipografi editorial Rust murni, manajemen warna CMYK, dan penerbitan terbuka."
        },
        "Inter",
        "SemiBold",
        14.0,
        "Deep Indigo",
        Align::Left,
        Some(22.0),
        1,
    );
    doc
}
