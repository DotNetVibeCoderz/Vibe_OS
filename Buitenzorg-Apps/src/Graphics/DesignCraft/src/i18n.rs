//! Bilingual localization (Bahasa Indonesia & English) for DesignCraft on Buitenzorg OS.

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Lang {
    Id,
    En,
}

impl Lang {
    pub fn from_arg(s: &str) -> Self {
        if s.eq_ignore_ascii_case("en") || s.eq_ignore_ascii_case("english") {
            Self::En
        } else {
            Self::Id
        }
    }

    pub fn toggle(self) -> Self {
        match self {
            Self::Id => Self::En,
            Self::En => Self::Id,
        }
    }

    pub fn is_en(self) -> bool {
        self == Self::En
    }
}

pub struct Strings {
    pub app_title: &'static str,
    pub tab_file: &'static str,
    pub tab_home: &'static str,
    pub tab_insert: &'static str,
    pub tab_layout: &'static str,
    pub tab_view: &'static str,
    pub grp_templates: &'static str,
    pub grp_export: &'static str,
    pub grp_select: &'static str,
    pub grp_swatch: &'static str,
    pub grp_transform: &'static str,
    pub grp_frames: &'static str,
    pub grp_pages: &'static str,
    pub grp_guides: &'static str,
    pub grp_prepress: &'static str,
    pub grp_zoom: &'static str,
    pub grp_appearance: &'static str,
    pub tpl_magazine: &'static str,
    pub tpl_brochure: &'static str,
    pub tpl_poster: &'static str,
    pub export_pdf: &'static str,
    pub export_png: &'static str,
    pub prev_item: &'static str,
    pub next_item: &'static str,
    pub delete_item: &'static str,
    pub opacity_dn: &'static str,
    pub opacity_up: &'static str,
    pub rot_l: &'static str,
    pub rot_r: &'static str,
    pub add_text: &'static str,
    pub add_rect: &'static str,
    pub add_oval: &'static str,
    pub add_quote: &'static str,
    pub add_page: &'static str,
    pub guides_btn: &'static str,
    pub bleed_btn: &'static str,
    pub marks_btn: &'static str,
    pub preview_btn: &'static str,
    pub overprint_btn: &'static str,
    pub fit_btn: &'static str,
    pub panel_btn: &'static str,
    pub theme_dark: &'static str,
    pub theme_light: &'static str,
    pub sidebar_pages: &'static str,
    pub sidebar_layers: &'static str,
    pub sidebar_swatches: &'static str,
    pub page_word: &'static str,
    pub items_word: &'static str,
    pub status_ready: &'static str,
}

pub fn strings(lang: Lang) -> &'static Strings {
    match lang {
        Lang::Id => &ID,
        Lang::En => &EN,
    }
}

static ID: Strings = Strings {
    app_title: "DesignCraft",
    tab_file: "Berkas",
    tab_home: "Beranda",
    tab_insert: "Sisipkan",
    tab_layout: "Tata Letak",
    tab_view: "Tampilan",
    grp_templates: "Templat Publikasi",
    grp_export: "Ekspor Cetak",
    grp_select: "Objek & Bingkai",
    grp_swatch: "Palet Swatch CMYK",
    grp_transform: "Opasitas & Rotasi",
    grp_frames: "Tambah Bingkai",
    grp_pages: "Halaman",
    grp_guides: "Garis Bantu & Bleed",
    grp_prepress: "Pra-Cetak & PDF",
    grp_zoom: "Pembesaran",
    grp_appearance: "Tema & Layar",
    tpl_magazine: "Majalah",
    tpl_brochure: "Brosur",
    tpl_poster: "Poster",
    export_pdf: "Ekspor PDF",
    export_png: "Simpan PNG",
    prev_item: "Prev",
    next_item: "Berikut",
    delete_item: "Hapus",
    opacity_dn: "Opas -",
    opacity_up: "Opas +",
    rot_l: "Putar -",
    rot_r: "Putar +",
    add_text: "Teks",
    add_rect: "Kotak",
    add_oval: "Elips",
    add_quote: "Kutipan",
    add_page: "+ Hal",
    guides_btn: "Panduan",
    bleed_btn: "Bleed 3mm",
    marks_btn: "Tanda Potong",
    preview_btn: "Pratinjau",
    overprint_btn: "Overprint",
    fit_btn: "Pas",
    panel_btn: "Panel",
    theme_dark: "Gelap",
    theme_light: "Terang",
    sidebar_pages: "HALAMAN",
    sidebar_layers: "OBJEK HALAMAN",
    sidebar_swatches: "SWATCH WARNA",
    page_word: "Halaman",
    items_word: "objek",
    status_ready: "Siap — Mesin Tata Letak Vello CPU + Krilla PDF Cetak",
};

static EN: Strings = Strings {
    app_title: "DesignCraft",
    tab_file: "File",
    tab_home: "Home",
    tab_insert: "Insert",
    tab_layout: "Layout",
    tab_view: "View",
    grp_templates: "Templates",
    grp_export: "Print Export",
    grp_select: "Frames & Items",
    grp_swatch: "CMYK Swatches",
    grp_transform: "Opacity & Rotate",
    grp_frames: "Insert Frames",
    grp_pages: "Pages",
    grp_guides: "Guides & Bleed",
    grp_prepress: "Prepress & PDF",
    grp_zoom: "Zoom",
    grp_appearance: "Theme & Screen",
    tpl_magazine: "Magazine",
    tpl_brochure: "Brochure",
    tpl_poster: "Poster",
    export_pdf: "Export PDF",
    export_png: "Save PNG",
    prev_item: "Prev",
    next_item: "Next",
    delete_item: "Delete",
    opacity_dn: "Opac -",
    opacity_up: "Opac +",
    rot_l: "Rot -",
    rot_r: "Rot +",
    add_text: "Text",
    add_rect: "Box",
    add_oval: "Oval",
    add_quote: "Quote",
    add_page: "+ Page",
    guides_btn: "Guides",
    bleed_btn: "3mm Bleed",
    marks_btn: "Crop Marks",
    preview_btn: "Preview",
    overprint_btn: "Overprint",
    fit_btn: "Fit",
    panel_btn: "Panels",
    theme_dark: "Dark",
    theme_light: "Light",
    sidebar_pages: "PAGES",
    sidebar_layers: "PAGE ITEMS",
    sidebar_swatches: "COLOR SWATCHES",
    page_word: "Page",
    items_word: "items",
    status_ready: "Ready — Vello CPU Layout Engine + Krilla Print PDF",
};
