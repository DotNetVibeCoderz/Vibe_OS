//! Names in Indonesian and English, and the tables of tools and generators.

use stencilcraft_doc::OperationKind;

/// The passes a shape can have: the engine's kind, Indonesian, English, color.
pub const KINDS: [(OperationKind, &str, &str, [u8; 3]); 10] = [
    (OperationKind::Cut, "Potong", "Cut", [226, 61, 61]),
    (OperationKind::KissCut, "Potong stiker", "Kiss cut", [236, 110, 38]),
    (OperationKind::DieCut, "Potong tembus", "Die cut", [176, 40, 88]),
    (OperationKind::Score, "Lipat", "Score", [22, 150, 90]),
    (OperationKind::Engrave, "Ukir", "Engrave", [40, 108, 224]),
    (OperationKind::Draw, "Pena", "Pen", [128, 74, 212]),
    (OperationKind::Perforate, "Perforasi", "Perforate", [196, 138, 12]),
    (OperationKind::Punch, "Lubangi", "Punch", [12, 148, 168]),
    (OperationKind::PrintThenCut, "Cetak & potong", "Print then cut", [92, 104, 122]),
    (OperationKind::Guide, "Garis bantu", "Guide", [150, 160, 174]),
];

pub fn kind(k: OperationKind) -> usize {
    KINDS.iter().position(|x| x.0 == k).unwrap_or(0)
}

/// Shapes of `generate.shape`: parameters, Indonesian, English.
pub const SHAPES: [(&str, &str, &str); 14] = [
    ("heart", "Hati", "Heart"),
    ("star", "Bintang", "Star"),
    ("polygon", "Segi enam", "Hexagon"),
    ("gear", "Roda gigi", "Gear"),
    ("ring", "Cincin", "Ring"),
    ("crescent", "Sabit", "Crescent"),
    ("speech-bubble", "Balon kata", "Bubble"),
    ("banner", "Pita", "Banner"),
    ("arrow", "Panah", "Arrow"),
    ("triangle", "Segitiga", "Triangle"),
    ("scallop-circle", "Bunga", "Scallops"),
    ("scallop-square", "Prangko", "Stamp"),
    ("spiral", "Spiral", "Spiral"),
    ("rounded", "Kotak lengkung", "Rounded"),
];

pub struct Knob {
    pub id: &'static str,
    pub name: (&'static str, &'static str),
    pub range: (f64, f64),
    pub default: f64,
    pub digits: usize,
}

const fn knob(id: &'static str, a: &'static str, b: &'static str, lo: f64, hi: f64, default: f64, digits: usize) -> Knob {
    Knob { id, name: (a, b), range: (lo, hi), default, digits }
}

/// Something the app makes out of the selected shapes.
pub struct Maker {
    pub id: &'static str,
    pub name: (&'static str, &'static str),
    pub command: &'static str,
    /// Parameters that never change, as JSON.
    pub fixed: &'static str,
    pub knobs: &'static [Knob],
}

pub const MAKERS: [Maker; 24] = [
    Maker { id: "puzzle", name: ("Puzzle", "Puzzle"), command: "generate.puzzle", fixed: "{}", knobs: &[knob("rows", "Baris", "Rows", 1.0, 12.0, 4.0, 0), knob("columns", "Kolom", "Columns", 1.0, 12.0, 5.0, 0), knob("tab_size", "Ukuran lidah", "Tab size", 0.15, 0.35, 0.25, 2), knob("seed", "Variasi", "Variation", 1.0, 50.0, 1.0, 0)] },
    Maker { id: "lattice", name: ("Kisi", "Lattice"), command: "generate.lattice", fixed: r#"{"hole":"hexagon"}"#, knobs: &[knob("hole_mm", "Lubang mm", "Hole mm", 2.0, 30.0, 7.0, 1), knob("wall_mm", "Dinding mm", "Wall mm", 0.5, 10.0, 1.8, 1), knob("border_mm", "Tepi mm", "Border mm", 0.0, 20.0, 4.0, 1)] },
    Maker { id: "hatch", name: ("Arsir", "Hatch"), command: "generate.fill", fixed: r#"{"pattern":"lines"}"#, knobs: &[knob("spacing_mm", "Jarak mm", "Spacing mm", 0.4, 10.0, 2.0, 1), knob("angle_deg", "Sudut", "Angle", 0.0, 180.0, 45.0, 0), knob("inset_mm", "Sisipan mm", "Inset mm", 0.0, 10.0, 0.0, 1)] },
    Maker { id: "crosshatch", name: ("Arsir silang", "Cross-hatch"), command: "generate.fill", fixed: r#"{"pattern":"cross-hatch"}"#, knobs: &[knob("spacing_mm", "Jarak mm", "Spacing mm", 0.4, 10.0, 2.5, 1), knob("angle_deg", "Sudut", "Angle", 0.0, 90.0, 45.0, 0)] },
    Maker { id: "concentric", name: ("Isi sejajar", "Concentric"), command: "generate.fill", fixed: r#"{"pattern":"concentric"}"#, knobs: &[knob("spacing_mm", "Jarak mm", "Spacing mm", 0.4, 10.0, 2.0, 1)] },
    Maker { id: "stipple", name: ("Titik-titik", "Stipple"), command: "generate.fill", fixed: r#"{"pattern":"stipple-random"}"#, knobs: &[knob("spacing_mm", "Jarak mm", "Spacing mm", 1.0, 10.0, 3.0, 1), knob("dot_mm", "Titik mm", "Dot mm", 0.3, 5.0, 1.0, 1), knob("seed", "Variasi", "Variation", 1.0, 50.0, 1.0, 0)] },
    Maker { id: "stones", name: ("Manik di tepi", "Stones on edge"), command: "generate.rhinestone", fixed: r#"{"layout":"outline"}"#, knobs: &[knob("stone_mm", "Manik mm", "Stone mm", 1.5, 8.0, 2.8, 1), knob("spacing_mm", "Jarak mm", "Spacing mm", 0.3, 5.0, 1.0, 1), knob("lines", "Baris manik", "Lines", 1.0, 5.0, 1.0, 0)] },
    Maker { id: "stonefill", name: ("Manik penuh", "Stone fill"), command: "generate.rhinestone", fixed: r#"{"layout":"fill","pattern":"hex"}"#, knobs: &[knob("stone_mm", "Manik mm", "Stone mm", 1.5, 8.0, 2.8, 1), knob("spacing_mm", "Jarak mm", "Spacing mm", 0.3, 5.0, 1.0, 1)] },
    Maker { id: "punch", name: ("Lubang jahit", "Stitch holes"), command: "generate.punch", fixed: "{}", knobs: &[knob("spacing_mm", "Jarak mm", "Spacing mm", 2.0, 15.0, 5.0, 1), knob("diameter_mm", "Diameter mm", "Diameter mm", 0.8, 6.0, 1.5, 1)] },
    Maker { id: "perforate", name: ("Garis putus", "Perforate"), command: "generate.perforate", fixed: "{}", knobs: &[knob("cut_mm", "Potong mm", "Cut mm", 0.5, 20.0, 4.0, 1), knob("gap_mm", "Sela mm", "Gap mm", 0.3, 20.0, 2.0, 1)] },
    Maker { id: "wavy", name: ("Tepi ombak", "Wavy edge"), command: "generate.wavy", fixed: "{}", knobs: &[knob("amplitude_mm", "Tinggi mm", "Height mm", 0.3, 8.0, 1.5, 1), knob("wavelength_mm", "Panjang mm", "Length mm", 2.0, 40.0, 8.0, 1)] },
    Maker { id: "arc", name: ("Lengkung", "Arc"), command: "generate.warp", fixed: r#"{"style":"arc"}"#, knobs: &[knob("bend", "Kuat", "Bend", -1.0, 1.0, 0.5, 2)] },
    Maker { id: "flag", name: ("Bendera", "Flag"), command: "generate.warp", fixed: r#"{"style":"flag"}"#, knobs: &[knob("bend", "Kuat", "Bend", -1.0, 1.0, 0.4, 2)] },
    Maker { id: "bulge", name: ("Gembung", "Bulge"), command: "generate.warp", fixed: r#"{"style":"bulge"}"#, knobs: &[knob("bend", "Kuat", "Bend", -1.0, 1.0, 0.5, 2)] },
    Maker { id: "offset", name: ("Sejajar luar", "Offset"), command: "shapes.offset", fixed: r#"{"join":"round","miter_limit":4.0,"weld":true}"#, knobs: &[knob("distance_mm", "Jarak mm", "Distance mm", -15.0, 30.0, 4.0, 1)] },
    Maker { id: "sticker", name: ("Stiker", "Sticker"), command: "shapes.create-sticker", fixed: r#"{"cut":"kiss-cut"}"#, knobs: &[knob("border_mm", "Tepi mm", "Border mm", 0.0, 20.0, 3.0, 1)] },
    Maker { id: "bridge", name: ("Jembatan", "Bridges"), command: "shapes.bridge", fixed: r#"{"direction":"vertical"}"#, knobs: &[knob("width_mm", "Lebar mm", "Width mm", 0.3, 12.0, 2.5, 1)] },
    Maker { id: "weed", name: ("Garis kupas", "Weed lines"), command: "generate.weed", fixed: r#"{"direction":"both"}"#, knobs: &[knob("margin_mm", "Tepi mm", "Margin mm", 1.0, 20.0, 4.0, 1), knob("spacing_mm", "Jarak mm", "Spacing mm", 0.0, 60.0, 25.0, 0), knob("clearance_mm", "Sela mm", "Clearance mm", 0.0, 5.0, 1.0, 1)] },
    Maker { id: "marks", name: ("Tanda paskan", "Registration"), command: "generate.registration", fixed: r#"{"mark":"crosshair","style":"engrave"}"#, knobs: &[knob("margin_mm", "Tepi mm", "Margin mm", 1.0, 30.0, 6.0, 1), knob("arm_mm", "Lengan mm", "Arm mm", 2.0, 25.0, 8.0, 1)] },
    Maker { id: "row", name: ("Deret", "Row"), command: "shapes.replicate-array", fixed: r#"{"axis":"horizontal"}"#, knobs: &[knob("count", "Salinan", "Copies", 1.0, 20.0, 3.0, 0), knob("gap_mm", "Sela mm", "Gap mm", 0.0, 50.0, 5.0, 1)] },
    Maker { id: "column", name: ("Kolom", "Column"), command: "shapes.replicate-array", fixed: r#"{"axis":"vertical"}"#, knobs: &[knob("count", "Salinan", "Copies", 1.0, 20.0, 3.0, 0), knob("gap_mm", "Sela mm", "Gap mm", 0.0, 50.0, 5.0, 1)] },
    Maker { id: "fillboard", name: ("Penuhi papan", "Fill the board"), command: "shapes.replicate-fill", fixed: "{}", knobs: &[knob("gap_mm", "Sela mm", "Gap mm", 0.0, 50.0, 5.0, 1)] },
    Maker { id: "spin", name: ("Salin putar", "Rotate copies"), command: "shapes.rotate-copies", fixed: r#"{"half_turn":false}"#, knobs: &[knob("count", "Jumlah", "Count", 1.0, 24.0, 5.0, 0)] },
    Maker { id: "nest", name: ("Hemat bahan", "Nest"), command: "shapes.nest", fixed: r#"{"algorithm":"bounding-box","rotation_step_deg":90.0,"voxel_mm":1.0}"#, knobs: &[knob("spacing_mm", "Sela mm", "Gap mm", 0.0, 20.0, 3.0, 1)] },
];

/// Ready pages of the engine: id, Indonesian, English.
pub const TEMPLATES: [(&str, &str, &str); 16] = [
    ("card", "Kartu lipat", "Folded card"),
    ("greetings-card", "Kartu ucapan", "Greeting card"),
    ("gift-tag", "Label hadiah", "Gift tag"),
    ("sticker-sheet", "Lembar stiker", "Sticker sheet"),
    ("vinyl-sticker", "Stiker vinil", "Vinyl sticker"),
    ("heat-transfer-tshirt", "Sablon kaus", "T-shirt transfer"),
    ("stencil", "Stensil", "Stencil"),
    ("embossed-card", "Kartu timbul", "Embossed card"),
    ("foil-stamp-notebook", "Buku berfoil", "Foil notebook"),
    ("acrylic-light", "Lampu akrilik", "Acrylic light"),
    ("metal-engraved-decor", "Hiasan logam", "Engraved metal"),
    ("coin-case", "Dompet koin", "Coin case"),
    ("faux-leather-tray", "Baki kulit", "Leather tray"),
    ("leather-earrings", "Anting kulit", "Leather earrings"),
    ("leather-keychain", "Gantungan kulit", "Leather keychain"),
    ("blank", "Kosong", "Empty"),
];

/// Font families that are part of the program: name in the engine, shown name.
pub const FONTS: [(&str, &str); 5] =
    [("Inter", "Inter"), ("Source Sans 3", "Source Sans"), ("Source Serif 4", "Source Serif"), ("JetBrains Mono", "JetBrains Mono"), ("StencilCraft Single Line", "Garis tunggal")];

/// Sizes of sheets: millimetres, name.
pub const SHEETS: [((f64, f64), &str, &str); 5] = [((210.0, 297.0), "A4", "A4"), ((297.0, 210.0), "A4 rebah", "A4 wide"), ((297.0, 420.0), "A3", "A3"), ((148.0, 210.0), "A5", "A5"), ((304.8, 304.8), "12 inci", "12 inch")];
