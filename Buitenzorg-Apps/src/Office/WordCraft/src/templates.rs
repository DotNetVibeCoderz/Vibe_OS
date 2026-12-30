//! Built-in rich documents for WordCraft on Buitenzorg OS (ID & EN),
//! constructed natively using `wordcraft_doc::Document` AST (headings, tables,
//! bullet/numbered lists, quotes, headers, footers, colors & page numbers).

use std::sync::Arc;
use wordcraft_doc::para::InlineObject;
use wordcraft_doc::props::{
    Align, Border, BorderStyle, Borders, CharProps, NumRef, Rgb, TextColor,
};
use wordcraft_doc::{Block, Document, ListKind, Paragraph, PartKind, Table, para_block};

use crate::i18n::Lang;

fn para(text: &str) -> Paragraph {
    Paragraph::with_text(text, CharProps::default())
}

fn styled(text: &str, style: &str) -> Paragraph {
    para(text).styled(style)
}

fn add(p: &mut Paragraph, text: &str, props: CharProps) {
    let at = p.len();
    let _ = p.insert_text(at, text, &props);
}

fn bold() -> CharProps {
    CharProps { bold: Some(true), ..Default::default() }
}

fn italic() -> CharProps {
    CharProps { italic: Some(true), ..Default::default() }
}

fn accent_bold(r: u8, g: u8, b: u8) -> CharProps {
    CharProps {
        bold: Some(true),
        color: Some(TextColor::Rgb(Rgb(r, g, b))),
        ..Default::default()
    }
}

/// Document 0: Rich Flagship Report (Bilingual ID/EN).
pub fn flagship_report(lang: Lang) -> Document {
    if lang == Lang::En {
        let mut d = Document::new();
        d.core.title = "Buitenzorg OS — WordCraft Handbook".into();
        d.core.creator = "WordCraft · Buitenzorg OS".into();

        let mut b: Vec<Block> = Vec::new();
        b.push(Block::Para(styled("Buitenzorg OS Ecosystem Report", "Title")));
        b.push(Block::Para(styled(
            "Pure-Rust Word Processor — Official Port of storytold/wordcraft v0.22.0",
            "Subtitle",
        )));

        let mut intro = para("This document is composed, paginated, and rasterized natively on ");
        add(&mut intro, "Buitenzorg OS", accent_bold(0x05, 0x96, 0x69));
        add(&mut intro, " using the pure-Rust ", CharProps::default());
        add(&mut intro, "WordCraft", bold());
        add(&mut intro, " document engine with ", CharProps::default());
        add(&mut intro, "Vello CPU", italic());
        add(
            &mut intro,
            " SIMD page rendering and full interoperability for DOCX, ODT, RTF, PDF, Markdown, and HTML.",
            CharProps::default(),
        );
        b.push(Block::Para(intro));

        b.push(Block::Para(styled("1. Core Document Capabilities", "Heading1")));
        let mut num = (*d.numbering).clone();
        let bullets = num.add_list(ListKind::Bullet);
        d.numbering = Arc::new(num);

        for (lead, rest) in [
            ("Microsoft Word (.DOCX): ", "Lossless WordprocessingML read/write preserving styles, tables, lists, headers, and footers."),
            ("Native PDF Export: ", "Direct pure-Rust vector PDF generation via krilla with embedded font subsets."),
            ("WYSIWYG Typography: ", "OpenType shaping via harfrust & skrifa with bidirectional layout and crisp Vello CPU rendering."),
            ("Open Document Formats: ", "Built-in OpenDocument (.ODT), Rich Text (.RTF), Markdown (.MD), HTML5, and plain text support."),
        ] {
            let mut p = Paragraph::new().styled("ListParagraph");
            add(&mut p, lead, bold());
            add(&mut p, rest, CharProps::default());
            p.props.numbering = Some(NumRef { num: bullets, level: 0 });
            b.push(Block::Para(p));
        }

        let mut quote = styled(
            "\"One pure-Rust document engine — fast, deterministic, zero X11/Wayland dependencies, ready for real office work.\"",
            "Quote",
        );
        quote.props.space_before = Some(10.0);
        b.push(Block::Para(quote));

        b.push(Block::Para(styled("2. Format Compatibility Matrix", "Heading2")));
        let rows = [
            ["Format", "Open", "Export", "Upstream Engine"],
            ["Word (.docx)", "Yes", "Yes", "wordcraft-docx + craft-docx"],
            ["PDF (.pdf)", "Export", "Yes", "wordcraft-pdf + krilla"],
            ["OpenDoc (.odt)", "Yes", "Yes", "wordcraft-formats + craft-odf"],
            ["RTF / MD / HTML", "Yes", "Yes", "wordcraft-formats"],
            ["Page Raster", "Live", "PNG", "wordcraft-render + vello_cpu"],
        ];
        let mut t = Table::new(rows.len(), 4, 468.0);
        t.props.style = Some("GridTable4AccentBlue".into());
        for (r, row) in rows.iter().enumerate() {
            for (c, txt) in row.iter().enumerate() {
                if let Some(cell) = t.rows.get_mut(r).and_then(|x| x.cells.get_mut(c)) {
                    cell.blocks = vec![para_block(para(txt))];
                }
            }
        }
        if let Some(r) = t.rows.first_mut() {
            r.props.header = true;
        }
        b.push(Block::Table(t));

        b.push(Block::Para(styled("3. Studio Workflow on Buitenzorg OS", "Heading2")));
        let mut closing = para("Use the Ribbon above to toggle ");
        add(&mut closing, "Bold (B)", bold());
        add(&mut closing, ", ", CharProps::default());
        add(&mut closing, "Italic (I)", italic());
        add(&mut closing, ", ", CharProps::default());
        add(&mut closing, "Headings, Lists, Tables", accent_bold(0x02, 0x84, 0xC7));
        add(
            &mut closing,
            ", type directly onto the canvas, and save .DOCX or export .PDF straight to /disk.",
            CharProps::default(),
        );
        b.push(Block::Para(closing));

        d.body = b.into_iter().map(Arc::new).collect();

        let mut hd = styled("WordCraft · Buitenzorg OS\t\tFlagship Edition v0.22", "Header");
        hd.props.borders = Some(Borders {
            bottom: Some(Border {
                style: BorderStyle::Single,
                width: 0.5,
                color: Some(Rgb(0xBF, 0xBF, 0xBF)),
                space: 4.0,
            }),
            ..Default::default()
        });
        let hid = d.add_part(PartKind::Header, vec![para_block(hd)]);
        d.last_section.headers.default = Some(hid);

        let mut f = Paragraph::new().styled("Footer");
        f.props.align = Some(Align::Center);
        let _ = f.insert_object(
            0,
            InlineObject::Field {
                instr: "PAGE".into(),
                result: "1".into(),
                locked: false,
                dirty: false,
                code: false,
                form: String::new(),
            },
            &CharProps::default(),
        );
        let fid = d.add_part(PartKind::Footer, vec![para_block(f)]);
        d.last_section.footers.default = Some(fid);
        return d;
    }
    let mut d = Document::new();
    d.core.title = "Laporan Ekosistem Buitenzorg OS".into();
    d.core.creator = "WordCraft · Buitenzorg OS".into();

    let mut b: Vec<Block> = Vec::new();
    b.push(Block::Para(styled("Laporan Ekosistem Buitenzorg OS", "Title")));
    b.push(Block::Para(styled(
        "Pengolah Kata Native Rust — Port Resmi storytold/wordcraft v0.22.0",
        "Subtitle",
    )));

    let mut intro = para("Dokumen ini disusun, ditata, dan dirender secara penuh di atas ");
    add(&mut intro, "Buitenzorg OS", accent_bold(0x05, 0x96, 0x69));
    add(&mut intro, " menggunakan mesin pengolah kata murni Rust ", CharProps::default());
    add(&mut intro, "WordCraft", bold());
    add(&mut intro, " dengan rasterizer CPU SIMD ", CharProps::default());
    add(&mut intro, "Vello CPU", italic());
    add(
        &mut intro,
        " serta kompatibilitas berkas penuh untuk DOCX, DOC, ODT, RTF, PDF, Markdown, dan HTML.",
        CharProps::default(),
    );
    b.push(Block::Para(intro));

    b.push(Block::Para(styled("1. Kemampuan Format Dokumen", "Heading1")));
    let mut num = (*d.numbering).clone();
    let bullets = num.add_list(ListKind::Bullet);
    d.numbering = Arc::new(num);

    for (lead, rest) in [
        ("Microsoft Word (.DOCX & .DOC): ", "Baca dan simpan penuh gaya paragraf, tabel, daftar, header/footer, dan enkripsi kata sandi."),
        ("Ekspor & Impor PDF Native: ", "Menghasilkan dokumen PDF siap cetak via pustaka Rust krilla tanpa dependensi eksternal."),
        ("Tata Letak WYSIWYG Presisi: ", "Shaping OpenType via harfrust & skrifa lengkap dengan dukungan penulisan kiri-ke-kanan maupun RTL."),
        ("Multi-Format Terbuka: ", "Mendukung OpenDocument (.ODT), Rich Text (.RTF), Markdown (.MD), HTML5, LaTeX, dan teks polos."),
    ] {
        let mut p = Paragraph::new().styled("ListParagraph");
        add(&mut p, lead, bold());
        add(&mut p, rest, CharProps::default());
        p.props.numbering = Some(NumRef { num: bullets, level: 0 });
        b.push(Block::Para(p));
    }

    let mut quote = styled(
        "\"Satu mesin dokumen murni Rust — cepat, deterministik, bebas dependensi X11/Wayland, dan siap untuk pekerjaan kantor nyata.\"",
        "Quote",
    );
    quote.props.space_before = Some(10.0);
    b.push(Block::Para(quote));

    b.push(Block::Para(styled("2. Matriks Format & Ekosistem", "Heading2")));
    let rows = [
        ["Format", "Baca", "Simpan", "Mesin Pustaka"],
        ["Word (.docx)", "Ya", "Ya", "wordcraft-docx + quick-xml"],
        ["Word Lama (.doc)", "Ya", "Konversi", "wordcraft-docbin (OLE2 CFB)"],
        ["PDF (.pdf)", "Ya", "Ya", "krilla + hayro (Pure Rust)"],
        ["ODT / RTF / MD", "Ya", "Ya", "wordcraft-formats"],
        ["Rendering Halaman", "Live", "PNG/JPG", "vello_cpu + harfrust + skrifa"],
    ];
    let mut t = Table::new(rows.len(), 4, 468.0);
    t.props.style = Some("GridTable4AccentBlue".into());
    for (r, row) in rows.iter().enumerate() {
        for (c, txt) in row.iter().enumerate() {
            if let Some(cell) = t.rows.get_mut(r).and_then(|x| x.cells.get_mut(c)) {
                cell.blocks = vec![para_block(para(txt))];
            }
        }
    }
    if let Some(r) = t.rows.first_mut() {
        r.props.header = true;
    }
    b.push(Block::Table(t));

    b.push(Block::Para(styled("3. Alur Kerja di Buitenzorg OS", "Heading2")));
    let mut closing = para("Gunakan bilah alat di atas untuk menerapkan ");
    add(&mut closing, "Tebal (B)", bold());
    add(&mut closing, ", ", CharProps::default());
    add(&mut closing, "Miring (I)", italic());
    add(&mut closing, ", ", CharProps::default());
    add(&mut closing, "Heading, Daftar, Tabel", accent_bold(0x02, 0x84, 0xC7));
    add(
        &mut closing,
        ", mengetik langsung di halaman, serta menyimpan berkas .DOCX maupun mengekspor .PDF ke partisi /disk.",
        CharProps::default(),
    );
    b.push(Block::Para(closing));

    d.body = b.into_iter().map(Arc::new).collect();

    // Header & Footer with page number field
    let mut hd = styled("WordCraft · Buitenzorg OS\t\tEdisi Flagship v0.22", "Header");
    hd.props.borders = Some(Borders {
        bottom: Some(Border {
            style: BorderStyle::Single,
            width: 0.5,
            color: Some(Rgb(0xBF, 0xBF, 0xBF)),
            space: 4.0,
        }),
        ..Default::default()
    });
    let hid = d.add_part(PartKind::Header, vec![para_block(hd)]);
    d.last_section.headers.default = Some(hid);

    let mut f = Paragraph::new().styled("Footer");
    f.props.align = Some(Align::Center);
    let _ = f.insert_object(
        0,
        InlineObject::Field {
            instr: "PAGE".into(),
            result: "1".into(),
            locked: false,
            dirty: false,
            code: false,
            form: String::new(),
        },
        &CharProps::default(),
    );
    let fid = d.add_part(PartKind::Footer, vec![para_block(f)]);
    d.last_section.footers.default = Some(fid);
    d
}

/// Document 1: Formal Indonesian / English Business Letter.
pub fn official_letter(lang: Lang) -> Document {
    if lang == Lang::En {
        let mut d = Document::new();
        d.core.title = "Official Partnership Letter".into();
        d.core.creator = "WordCraft · Buitenzorg OS".into();
        let lines = vec![
            styled("GRAVICODE STUDIOS · BOGOR", "Title"),
            styled("Jl. Pajajaran No. 88, Bogor · hello@buitenzorg.os", "Subtitle"),
            para("Bogor, December 30, 2026"),
            para("Ref: 042/GS-BZ/XII/2026  ·  Subject: WordCraft Launch on Buitenzorg OS"),
            para(""),
            para("Dear Developers & Buitenzorg OS Community,"),
            para(
                "We are proud to bring WordCraft v0.22.0 to Buitenzorg OS as our flagship pure-Rust word processor. Microsoft Word (.docx), OpenDocument (.odt), RTF, Markdown, HTML, and vector PDF exports now work locally without any cloud dependency.",
            ),
            para(
                "Heartfelt thanks to the open-source storytold/wordcraft project (Apache-2.0 / MIT) for its clean Rust document architecture.",
            ),
            para("Warm regards,"),
            styled("Buitenzorg-Apps Engineering Team", "Heading2"),
        ];
        d.body = lines.into_iter().map(|p| Arc::new(Block::Para(p))).collect();
        return d;
    }
    let mut d = Document::new();
    d.core.title = "Surat Resmi Kerja Sama".into();
    d.core.creator = "WordCraft · Buitenzorg OS".into();
    let lines = vec![
        styled("GRAVICODE STUDIOS · BOGOR", "Title"),
        styled("Jl. Pajajaran No. 88, Bogor Tengah · halo@buitenzorg.os", "Subtitle"),
        para("Bogor, 30 Desember 2026"),
        para("Nomor: 042/GS-BZ/XII/2026  ·  Perihal: Peluncuran WordCraft untuk Buitenzorg OS"),
        para(""),
        para("Yth. Rekan Pengembang & Pengguna Ekosistem Buitenzorg OS,"),
        para(
            "Dengan bangga kami menghadirkan WordCraft v0.22.0 sebagai pengolah kata flagship berbasis Rust murni di Buitenzorg OS. Seluruh dokumen Microsoft Word (.docx/.doc), OpenDocument (.odt), RTF, Markdown, hingga PDF kini dapat dibuka, disunting, dan diekspor secara lokal tanpa ketergantungan layanan awan.",
        ),
        para(
            "Terima kasih kepada proyek sumber terbuka storytold/wordcraft (Apache-2.0 / MIT) atas arsitektur mesin dokumen yang bersih serta dukungan komunitas Buitenzorg OS.",
        ),
        para("Hormat kami,"),
        styled("Tim Pengembang Buitenzorg-Apps", "Heading2"),
    ];
    d.body = lines.into_iter().map(|p| Arc::new(Block::Para(p))).collect();
    d
}

/// Document 2: Clean Blank Document ready for typing.
pub fn blank_doc(lang: Lang) -> Document {
    let mut d = Document::new();
    d.core.title = lang.t("Dokumen Baru", "Untitled Document").into();
    let mut b = vec![
        Block::Para(styled(lang.t("Dokumen Baru", "Untitled Document"), "Heading1")),
        Block::Para(para(lang.t(
            "Mulai mengetik di sini atau gunakan bilah alat di atas untuk menyisipkan tabel, daftar, dan ekspor .DOCX / .PDF.",
            "Start typing here or use the toolbar above to insert tables, lists, and export .DOCX / .PDF.",
        ))),
    ];
    d.body = b.drain(..).map(Arc::new).collect();
    d
}
