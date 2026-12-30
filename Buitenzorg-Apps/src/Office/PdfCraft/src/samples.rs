//! Rich multi-page ISO 32000-2 vector PDF sample generator powered by genuine
//! upstream `pdfcraft-cos`, `pdfcraft-organize`, and `pdfcraft-annot`.

use pdfcraft_annot::{Markup, Meta, NewAnnotation, NoteIcon, Shape, StampKind, Style, add_annotation, rect_quad};
use pdfcraft_cos::{Dict, Document, Object, Stream, write_full};
use pdfcraft_organize::{add_bookmark, set_info};

use crate::i18n::Lang;

fn esc_pdf(s: &str) -> String {
    let mut out = String::with_capacity(s.len());
    for ch in s.chars() {
        let c = if ch.is_ascii() { ch } else { ' ' };
        match c {
            '\\' => out.push_str("\\\\"),
            '(' => out.push_str("\\("),
            ')' => out.push_str("\\)"),
            _ => out.push(c),
        }
    }
    out
}

fn font_resources(doc: &mut Document) -> Dict {
    let mut f1 = Dict::new();
    f1.set(b"Type".to_vec(), Object::name("Font"));
    f1.set(b"Subtype".to_vec(), Object::name("Type1"));
    f1.set(b"BaseFont".to_vec(), Object::name("Helvetica"));
    let r1 = doc.add(f1);

    let mut f2 = Dict::new();
    f2.set(b"Type".to_vec(), Object::name("Font"));
    f2.set(b"Subtype".to_vec(), Object::name("Type1"));
    f2.set(b"BaseFont".to_vec(), Object::name("Helvetica-Bold"));
    let r2 = doc.add(f2);

    let mut f3 = Dict::new();
    f3.set(b"Type".to_vec(), Object::name("Font"));
    f3.set(b"Subtype".to_vec(), Object::name("Type1"));
    f3.set(b"BaseFont".to_vec(), Object::name("Courier"));
    let r3 = doc.add(f3);

    let mut fonts = Dict::new();
    fonts.set(b"F1".to_vec(), Object::Ref(r1));
    fonts.set(b"F2".to_vec(), Object::Ref(r2));
    fonts.set(b"F3".to_vec(), Object::Ref(r3));

    let mut res = Dict::new();
    res.set(b"Font".to_vec(), Object::Dict(fonts));
    res
}

fn add_vector_page(doc: &mut Document, w: f64, h: f64, resources: &Dict, ops: &str) {
    let tree = doc
        .root()
        .and_then(|r| doc.get(r).as_dict().and_then(|d| d.reference(b"Pages")))
        .unwrap();
    let stream_ref = doc.add(Object::Stream(Stream::flate(Dict::new(), ops.as_bytes())));
    let mut page = Dict::new();
    page.set(b"Type".to_vec(), Object::name("Page"));
    page.set(b"Parent".to_vec(), Object::Ref(tree));
    page.set(
        b"MediaBox".to_vec(),
        Object::Array(vec![0.into(), 0.into(), Object::Real(w), Object::Real(h)]),
    );
    page.set(b"Resources".to_vec(), Object::Dict(resources.clone()));
    page.set(b"Contents".to_vec(), Object::Ref(stream_ref));
    let pref = doc.add(page);

    let mut kids = doc
        .get(tree)
        .as_dict()
        .and_then(|d| d.get(b"Kids"))
        .and_then(|k| k.as_array().cloned())
        .unwrap_or_default();
    kids.push(Object::Ref(pref));
    let count = kids.len() as i64;
    let _ = doc.update_dict(tree, |d| {
        d.set(b"Count".to_vec(), Object::Int(count));
        d.set(b"Kids".to_vec(), Object::Array(kids));
    });
}

fn text_line(out: &mut String, font: &str, sz: f64, x: f64, y: f64, r: f64, g: f64, b: f64, txt: &str) {
    out.push_str(&format!(
        "BT {r:.3} {g:.3} {b:.3} rg /{font} {sz:.1} Tf 1 0 0 1 {x:.1} {y:.1} Tm ({}) Tj ET\n",
        esc_pdf(txt)
    ));
}

fn fill_rect(out: &mut String, x: f64, y: f64, w: f64, h: f64, r: f64, g: f64, b: f64) {
    out.push_str(&format!("{r:.3} {g:.3} {b:.3} rg {x:.1} {y:.1} {w:.1} {h:.1} re f\n"));
}

fn stroke_rect(out: &mut String, x: f64, y: f64, w: f64, h: f64, lw: f64, r: f64, g: f64, b: f64) {
    out.push_str(&format!("{lw:.2} w {r:.3} {g:.3} {b:.3} RG {x:.1} {y:.1} {w:.1} {h:.1} re S\n"));
}

/// Builds a rich 3-page A4 executive technical dossier PDF with bookmarks, vector chart,
/// structured table, and live ISO 32000-2 annotations (Stamp + Highlight).
pub fn flagship_dossier(lang: Lang) -> Document {
    let mut doc = Document::new_empty();
    let res = font_resources(&mut doc);
    let (pw, ph) = (595.28, 841.89);

    // =========================================================================
    // PAGE 1 — EXECUTIVE COVER & TECHNICAL SUMMARY
    // =========================================================================
    let mut p1 = String::new();
    // Top crimson executive banner
    fill_rect(&mut p1, 0.0, ph - 118.0, pw, 118.0, 0.08, 0.11, 0.18);
    fill_rect(&mut p1, 0.0, ph - 122.0, pw, 4.0, 0.86, 0.15, 0.15);
    text_line(&mut p1, "F3", 10.0, 48.0, ph - 38.0, 0.97, 0.45, 0.45, "BUITENZORG OS · WAVE 14 ARTCRAFT SUITE · ISO 32000-2");
    text_line(
        &mut p1, "F2", 24.0, 48.0, ph - 72.0, 1.0, 1.0, 1.0,
        lang.t("Dossier Teknis PdfCraft v0.24", "PdfCraft v0.24 Technical Dossier"),
    );
    text_line(
        &mut p1, "F1", 11.5, 48.0, ph - 96.0, 0.80, 0.85, 0.92,
        lang.t(
            "Studio Workbench PDF Murni Rust — Port Resmi storytold/pdfcraft (hayro + Vello CPU)",
            "Pure-Rust PDF Workbench Studio — Official Port of storytold/pdfcraft (hayro + Vello CPU)",
        ),
    );

    // Document Metadata Summary Box
    fill_rect(&mut p1, 48.0, 610.0, pw - 96.0, 86.0, 0.96, 0.97, 0.99);
    stroke_rect(&mut p1, 48.0, 610.0, pw - 96.0, 86.0, 0.8, 0.82, 0.86, 0.91);
    text_line(&mut p1, "F2", 11.5, 64.0, 674.0, 0.10, 0.15, 0.25, lang.t("RINGKASAN DOKUMEN & ARSITEKTUR", "DOCUMENT & ARCHITECTURE SUMMARY"));
    text_line(&mut p1, "F1", 10.5, 64.0, 652.0, 0.22, 0.28, 0.36, lang.t("Mesin Render   : pdfcraft-render (hayro + Vello CPU SIMD)", "Render Engine  : pdfcraft-render (hayro + Vello CPU SIMD)"));
    text_line(&mut p1, "F1", 10.5, 64.0, 636.0, 0.22, 0.28, 0.36, lang.t("Objek & Edits  : pdfcraft-cos + pdfcraft-organize + pdfcraft-annot", "COS & Edits    : pdfcraft-cos + pdfcraft-organize + pdfcraft-annot"));
    text_line(&mut p1, "F1", 10.5, 64.0, 620.0, 0.22, 0.28, 0.36, lang.t("Lisensi        : Apache-2.0 OR MIT (storytold/pdfcraft)", "License        : Apache-2.0 OR MIT (storytold/pdfcraft)"));

    // Section 1
    text_line(&mut p1, "F2", 15.0, 48.0, 566.0, 0.78, 0.12, 0.16, lang.t("1. Kemampuan Inti PdfCraft di Buitenzorg OS", "1. Core PdfCraft Capabilities on Buitenzorg OS"));
    let bullets = if lang == Lang::Id {
        [
            "- Rendering halaman PDF presisi sub-piksel menggunakan hayro dan Vello CPU tanpa Poppler/MuPDF.",
            "- Anotasi resmi ISO 32000-2: Stempel APPROVED/CONFIDENTIAL/DRAFT, Sorot Kuning & Catatan.",
            "- Manajemen halaman penuh: Putar +/-90 derajat, Duplikat, Tambah Halaman, Balik, Gabung & Pisah PDF.",
            "- Ekstraksi lapisan teks penuh (.TXT), Warna Baca Mode Gelap & Kontras Tinggi untuk aksesibilitas.",
            "- Ribbon Multi-Tab ala Office & antarmuka adaptif untuk Ponsel, Tablet, Desktop PC & TV 10-kaki.",
        ]
    } else {
        [
            "- Sub-pixel accurate PDF page rasterization via hayro & Vello CPU with zero Poppler/MuPDF C deps.",
            "- Genuine ISO 32000-2 annotations: APPROVED/CONFIDENTIAL/DRAFT stamps, Yellow Highlights & Notes.",
            "- Full page organization: Rotate +/-90 deg, Duplicate, Insert Blank, Reverse, Merge & Split PDFs.",
            "- Full Unicode text-layer extraction (.TXT) plus Dark Paper & High-Contrast Reading Color modes.",
            "- MS-Office Multi-Tab Ribbon & adaptive responsive chrome across Phone, Tablet, Desktop & 10ft TV.",
        ]
    };
    let mut y = 538.0;
    for b in bullets {
        text_line(&mut p1, "F1", 10.8, 56.0, y, 0.14, 0.18, 0.26, b);
        y -= 22.0;
    }

    // Vector Compliance Table on Page 1
    text_line(&mut p1, "F2", 14.0, 48.0, 396.0, 0.10, 0.16, 0.28, lang.t("2. Matriks Audit Fitur & Standar ISO", "2. Feature & ISO Compliance Matrix"));
    fill_rect(&mut p1, 48.0, 356.0, pw - 96.0, 26.0, 0.80, 0.15, 0.18);
    text_line(&mut p1, "F2", 10.5, 58.0, 365.0, 1.0, 1.0, 1.0, lang.t("Modul Workbench", "Workbench Module"));
    text_line(&mut p1, "F2", 10.5, 250.0, 365.0, 1.0, 1.0, 1.0, "ISO 32000-2");
    text_line(&mut p1, "F2", 10.5, 380.0, 365.0, 1.0, 1.0, 1.0, "Status");
    let trows = [
        ("COS Parser & Serializer", "Sec 7.3 - 7.5", "Active (Pure Rust)"),
        ("Hayro + Vello Rasterizer", "Sec 8 - 9", "Active (SIMD CPU)"),
        ("Annotations & Rubber Stamps", "Sec 12.5", "Active (Live AP)"),
        ("Page Tree Merge / Split / Rotate", "Sec 7.7.3", "Active (CoW)"),
        ("Reading Colors & Accessibility", "Viewer Prefs", "Active (3 Modes)"),
    ];
    for (i, (c1, c2, c3)) in trows.iter().enumerate() {
        let ry = 330.0 - (i as f64) * 26.0;
        if i % 2 == 0 {
            fill_rect(&mut p1, 48.0, ry, pw - 96.0, 26.0, 0.96, 0.97, 0.99);
        }
        stroke_rect(&mut p1, 48.0, ry, pw - 96.0, 26.0, 0.5, 0.84, 0.87, 0.91);
        text_line(&mut p1, "F1", 10.0, 58.0, ry + 8.0, 0.12, 0.16, 0.24, c1);
        text_line(&mut p1, "F3", 9.8, 250.0, ry + 8.0, 0.25, 0.32, 0.42, c2);
        text_line(&mut p1, "F2", 9.8, 380.0, ry + 8.0, 0.06, 0.52, 0.36, c3);
    }

    // Footer
    stroke_rect(&mut p1, 48.0, 58.0, pw - 96.0, 0.8, 0.6, 0.80, 0.84, 0.88);
    text_line(&mut p1, "F3", 9.0, 48.0, 40.0, 0.45, 0.50, 0.58, "PdfCraft v0.24.0 · Buitenzorg OS");
    text_line(&mut p1, "F3", 9.0, pw - 110.0, 40.0, 0.45, 0.50, 0.58, lang.t("Halaman 1 / 3", "Page 1 / 3"));
    add_vector_page(&mut doc, pw, ph, &res, &p1);

    // =========================================================================
    // PAGE 2 — VECTOR PERFORMANCE BENCHMARK & ARCHITECTURE DIAGRAM
    // =========================================================================
    let mut p2 = String::new();
    fill_rect(&mut p2, 0.0, ph - 74.0, pw, 74.0, 0.10, 0.14, 0.22);
    text_line(&mut p2, "F2", 18.0, 48.0, ph - 46.0, 1.0, 1.0, 1.0, lang.t("Analitik Ukuran Paket & Performa Wave 14", "Wave 14 Package Footprint & Performance"));

    // Vector bar chart drawn directly in PDF path operators!
    text_line(&mut p2, "F2", 13.0, 48.0, 718.0, 0.12, 0.16, 0.24, lang.t("Perbandingan Ukuran Biner Native ELF (Batas Heap Kernel < 16 MiB)", "Native Static ELF Footprint Comparison (Kernel Heap Ceiling < 16 MiB)"));
    fill_rect(&mut p2, 48.0, 456.0, pw - 96.0, 240.0, 0.97, 0.98, 0.99);
    stroke_rect(&mut p2, 48.0, 456.0, pw - 96.0, 240.0, 0.8, 0.82, 0.86, 0.91);
    let bars = [
        ("WordCraft", 14.9, 0.06, 0.58, 0.88),
        ("GridCraft", 6.88, 0.06, 0.68, 0.48),
        ("DeckCraft", 12.2, 0.94, 0.42, 0.10),
        ("PdfCraft", 9.4, 0.86, 0.16, 0.18),
    ];
    // 16 MiB ceiling dashed line
    stroke_rect(&mut p2, 74.0, 660.0, pw - 148.0, 0.8, 1.0, 0.86, 0.18, 0.18);
    text_line(&mut p2, "F3", 9.0, 76.0, 666.0, 0.82, 0.14, 0.16, "16.0 MiB Kernel Heap Budget");
    for (i, (name, mib, r, g, b)) in bars.iter().enumerate() {
        let bx = 92.0 + (i as f64) * 114.0;
        let bh = (*mib / 16.0) * 170.0;
        fill_rect(&mut p2, bx, 490.0, 66.0, bh, *r, *g, *b);
        text_line(&mut p2, "F2", 10.0, bx + 6.0, 490.0 + bh + 6.0, 0.12, 0.16, 0.24, &format!("{mib:.1} MiB"));
        text_line(&mut p2, "F2", 10.0, bx + 4.0, 470.0, 0.18, 0.24, 0.34, name);
    }

    text_line(&mut p2, "F2", 13.0, 48.0, 412.0, 0.12, 0.16, 0.24, lang.t("Alur Pemrosesan Dokumen Copy-on-Write", "Copy-on-Write Document Processing Pipeline"));
    let steps = [
        lang.t("1. Parse COS: Membaca struktur xref, stream Flate/ASCII85 & pohon halaman secara malas.", "1. COS Parse: Lazily loads xref tables, Flate streams, and inherited page trees."),
        lang.t("2. Organize: Mutasi Copy-on-Write menjaga objek tak tersentuh 100% utuh.", "2. Organize: Copy-on-write edits preserve every untouched PDF object verbatim."),
        lang.t("3. Annotate: Menghasilkan appearance stream (/AP /N) standar Acrobat secara instan.", "3. Annotate: Generates Acrobat-compatible normal appearance streams (/AP /N) live."),
        lang.t("4. Rasterize: hayro + Vello CPU merender vektor & warna baca langsung ke framebuffer.", "4. Rasterize: hayro + Vello CPU renders vector artwork & reading colors to RGBA."),
    ];
    let mut y2 = 384.0;
    for st in steps {
        text_line(&mut p2, "F1", 10.8, 56.0, y2, 0.16, 0.22, 0.30, st);
        y2 -= 24.0;
    }
    stroke_rect(&mut p2, 48.0, 58.0, pw - 96.0, 0.8, 0.6, 0.80, 0.84, 0.88);
    text_line(&mut p2, "F3", 9.0, 48.0, 40.0, 0.45, 0.50, 0.58, "PdfCraft v0.24.0 · Buitenzorg OS");
    text_line(&mut p2, "F3", 9.0, pw - 110.0, 40.0, 0.45, 0.50, 0.58, lang.t("Halaman 2 / 3", "Page 2 / 3"));
    add_vector_page(&mut doc, pw, ph, &res, &p2);

    // =========================================================================
    // PAGE 3 — SIGN-OFF & APPROVAL SHEET
    // =========================================================================
    let mut p3 = String::new();
    fill_rect(&mut p3, 0.0, ph - 74.0, pw, 74.0, 0.10, 0.14, 0.22);
    text_line(&mut p3, "F2", 18.0, 48.0, ph - 46.0, 1.0, 1.0, 1.0, lang.t("Lembar Pengesahan & Stempel Digital", "Sign-Off & Digital Stamp Verification Sheet"));
    text_line(&mut p3, "F1", 11.2, 48.0, 706.0, 0.16, 0.22, 0.30, lang.t("Gunakan tab Anotasi pada Ribbon untuk membubuhkan stempel APPROVED, CONFIDENTIAL, DRAFT, atau FINAL.", "Use the Annotate tab on the Ribbon to place APPROVED, CONFIDENTIAL, DRAFT, or FINAL vector stamps."));
    stroke_rect(&mut p3, 48.0, 460.0, pw - 96.0, 210.0, 1.0, 0.72, 0.76, 0.82);
    text_line(&mut p3, "F3", 10.0, 64.0, 646.0, 0.40, 0.46, 0.55, lang.t("AREA STEMPEL & PENINJAUAN RESMI", "OFFICIAL STAMP & REVIEW AREA"));
    text_line(&mut p3, "F1", 10.5, 64.0, 500.0, 0.20, 0.26, 0.35, "Verifikasi Host PC & Live QEMU : LULUS / PASSED");
    text_line(&mut p3, "F1", 10.5, 64.0, 480.0, 0.20, 0.26, 0.35, "Perintah Pasar OS              : bz install pdfcraft && run pdfcraft");
    stroke_rect(&mut p3, 48.0, 58.0, pw - 96.0, 0.8, 0.6, 0.80, 0.84, 0.88);
    text_line(&mut p3, "F3", 9.0, 48.0, 40.0, 0.45, 0.50, 0.58, "PdfCraft v0.24.0 · Buitenzorg OS");
    text_line(&mut p3, "F3", 9.0, pw - 110.0, 40.0, 0.45, 0.50, 0.58, lang.t("Halaman 3 / 3", "Page 3 / 3"));
    add_vector_page(&mut doc, pw, ph, &res, &p3);

    // Metadata & ISO 32000-2 Bookmarks
    let _ = set_info(&mut doc, "Title", lang.t("Dossier Teknis PdfCraft v0.24", "PdfCraft v0.24 Technical Dossier"));
    let _ = set_info(&mut doc, "Author", "Buitenzorg OS · storytold/pdfcraft");
    let _ = set_info(&mut doc, "Producer", "PdfCraft v0.24.0 (Pure Rust)");
    let _ = add_bookmark(&mut doc, &[], 0, lang.t("1. Ringkasan Eksekutif", "1. Executive Summary"), 0);
    let _ = add_bookmark(&mut doc, &[], 1, lang.t("2. Performa Wave 14", "2. Wave 14 Performance"), 1);
    let _ = add_bookmark(&mut doc, &[], 2, lang.t("3. Lembar Pengesahan", "3. Approval Sheet"), 2);

    // Pre-place a crisp APPROVED stamp on Page 1 & highlight so user immediately sees live ISO annotations!
    let stamp_shape = Shape::Stamp {
        rect: [418.0, 622.0, 536.0, 668.0],
        stamp: StampKind::Approved,
        by: Some("Buitenzorg OS".into()),
    };
    let _ = add_annotation(
        &mut doc,
        &NewAnnotation {
            page: 0,
            style: Style::default_for(&stamp_shape),
            shape: stamp_shape,
            contents: "Verified on Buitenzorg OS".into(),
            author: "PdfCraft".into(),
        },
        &Meta { date: Some("D:20261230140000+07'00'".into()), id: "pc-stamp-1".into() },
    );

    let hi_shape = Shape::TextMarkup {
        kind: Markup::Highlight,
        quads: vec![rect_quad([54.0, 534.0, 398.0, 550.0])],
    };
    let _ = add_annotation(
        &mut doc,
        &NewAnnotation {
            page: 0,
            style: Style::default_for(&hi_shape),
            shape: hi_shape,
            contents: "Core Hayro + Vello CPU rendering".into(),
            author: "PdfCraft".into(),
        },
        &Meta { date: Some("D:20261230140000+07'00'".into()), id: "pc-hi-1".into() },
    );

    let note_shape = Shape::Note { at: [524.0, 540.0], icon: NoteIcon::Comment };
    let _ = add_annotation(
        &mut doc,
        &NewAnnotation {
            page: 0,
            style: Style::default_for(&note_shape),
            shape: note_shape,
            contents: lang.t("Anotasi ISO 32000-2 aktif — klik tab Anotasi untuk menambah stempel baru.", "Live ISO 32000-2 annotation — use the Annotate tab to place new stamps.").into(),
            author: "PdfCraft".into(),
        },
        &Meta { date: Some("D:20261230140000+07'00'".into()), id: "pc-note-1".into() },
    );

    doc
}

/// Builds a 1-page appendix PDF used to demonstrate real multi-PDF merging (`import_pages`).
pub fn appendix_pdf(lang: Lang) -> Document {
    let mut doc = Document::new_empty();
    let res = font_resources(&mut doc);
    let (pw, ph) = (595.28, 841.89);
    let mut ops = String::new();
    fill_rect(&mut ops, 0.0, ph - 82.0, pw, 82.0, 0.06, 0.42, 0.34);
    text_line(&mut ops, "F2", 18.0, 48.0, ph - 50.0, 1.0, 1.0, 1.0, lang.t("Lampiran Gabungan PDF — PdfCraft", "Merged PDF Appendix — PdfCraft"));
    text_line(&mut ops, "F1", 11.5, 48.0, 700.0, 0.14, 0.18, 0.24, lang.t("Halaman ini digabungkan secara langsung menggunakan pdfcraft_organize::import_pages.", "This page was merged live from a second PDF using pdfcraft_organize::import_pages."));
    add_vector_page(&mut doc, pw, ph, &res, &ops);
    doc
}

pub fn serialize_pdf(doc: &Document) -> Result<Vec<u8>, String> {
    write_full(doc, &pdfcraft_cos::SaveOptions::default()).map_err(|e| e.to_string())
}
