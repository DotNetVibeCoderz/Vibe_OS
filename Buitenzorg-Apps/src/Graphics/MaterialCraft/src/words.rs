//! Indonesian names for the library, whose own names are English.

/// The name of a ready material from its path: `sbs://materials/pbr/bricks_001.sbs`.
pub fn material(path: &str, en: bool) -> String {
    let file = path.rsplit('/').next().unwrap_or(path).trim_end_matches(".sbs");
    let (stem, number) = match file.rsplit_once('_') {
        Some((a, n)) if n.chars().all(|c| c.is_ascii_digit()) => (a, n.trim_start_matches('0')),
        _ => (file, ""),
    };
    let known = [
        ("bricks", "Bata", "Bricks"),
        ("cardboard", "Kardus", "Cardboard"),
        ("classic_brown_concrete", "Beton cokelat", "Brown concrete"),
        ("concrete", "Beton", "Concrete"),
        ("concrete_pavement", "Paving beton", "Concrete pavement"),
        ("fabric", "Kain", "Fabric"),
        ("gravel", "Kerikil", "Gravel"),
        ("metal", "Logam", "Metal"),
        ("metal_plate", "Pelat logam", "Metal plate"),
        ("old_painted_planks", "Papan cat tua", "Old painted planks"),
        ("paper", "Kertas", "Paper"),
        ("rough_concrete_with_lines", "Beton kasar bergaris", "Rough concrete with lines"),
        ("tiles", "Ubin", "Tiles"),
        ("wood_american_cherry", "Kayu ceri", "American cherry wood"),
    ];
    let name = known.iter().find(|k| k.0 == stem).map_or_else(|| stem.replace('_', " "), |k| if en { k.2 } else { k.1 }.to_string());
    if number.is_empty() { name } else { format!("{name} {number}") }
}

/// The empty graphs and worked examples that a new material can start from.
pub const STARTERS: [(&str, &str, &str); 6] = [
    ("empty", "Graf kosong", "Empty graph"),
    ("layered", "Dasar", "Base"),
    ("layered_coat", "Berlapis pernis", "Coated"),
    ("sheen", "Beludru", "Sheen"),
    ("noise", "Pola derau", "Noise pattern"),
    ("lattice", "Kisi", "Lattice"),
];

pub const CATEGORIES: [(&str, &str); 10] = [
    ("Atomic nodes", "Node dasar"),
    ("Texture generators", "Pembuat tekstur"),
    ("Filters", "Filter"),
    ("Material filters", "Filter material"),
    ("Mesh-based generators", "Berbasis model"),
    ("Spline & Path tools", "Kurva & jalur"),
    ("PBR materials", "Material PBR"),
    ("Graph items", "Unsur graf"),
    ("3D view", "Tampilan 3D"),
    ("Functions", "Fungsi"),
];

/// Common words in the names of controls.
const WORDS: [(&str, &str); 62] = [
    ("Scale", "Skala"),
    ("Disorder", "Ketakaturan"),
    ("Intensity", "Intensitas"),
    ("Angle", "Sudut"),
    ("Rotation", "Putaran"),
    ("Position", "Posisi"),
    ("Offset", "Geseran"),
    ("Size", "Ukuran"),
    ("Contrast", "Kontras"),
    ("Brightness", "Kecerahan"),
    ("Balance", "Keseimbangan"),
    ("Opacity", "Keburaman"),
    ("Color", "Warna"),
    ("Output Color", "Warna"),
    ("Hue", "Rona"),
    ("Saturation", "Saturasi"),
    ("Lightness", "Kecerahan"),
    ("Roughness", "Kekasaran"),
    ("Metallic", "Logam"),
    ("Height", "Tinggi"),
    ("Height Scale", "Skala tinggi"),
    ("Width", "Lebar"),
    ("Pattern", "Pola"),
    ("Blending Mode", "Mode campuran"),
    ("X Amount", "Jumlah X"),
    ("Y Amount", "Jumlah Y"),
    ("Number", "Jumlah"),
    ("Amount", "Jumlah"),
    ("Random Seed", "Benih acak"),
    ("Invert", "Balik"),
    ("Iterations", "Ulangan"),
    ("Samples", "Sampel"),
    ("Smoothness", "Kehalusan"),
    ("Softness", "Kelembutan"),
    ("Quality", "Mutu"),
    ("Radius", "Radius"),
    ("Distance", "Jarak"),
    ("Spread", "Sebaran"),
    ("Threshold", "Ambang"),
    ("Tiling", "Pengubinan"),
    ("Tile", "Ubin"),
    ("Bricks", "Bata"),
    ("Bevel", "Lereng"),
    ("Gap", "Celah"),
    ("Middle Size", "Ukuran tengah"),
    ("Interstice", "Celah"),
    ("Slope", "Kemiringan"),
    ("Luminance Variation", "Variasi terang"),
    ("Color Variation", "Variasi warna"),
    ("Normal Intensity", "Kekuatan normal"),
    ("Normal Format", "Format normal"),
    ("In Low", "Masuk gelap"),
    ("In Mid", "Masuk tengah"),
    ("In High", "Masuk terang"),
    ("Out Low", "Keluar gelap"),
    ("Out High", "Keluar terang"),
    ("Grayscale Weights", "Bobot abu-abu"),
    ("Alpha Blending", "Campur alfa"),
    ("Shape", "Bentuk"),
    ("Speed", "Kecepatan"),
    ("Hardness", "Kekerasan"),
    ("Mask", "Masker"),
];

pub fn control(label: &str, en: bool) -> String {
    if en {
        return label.into();
    }
    WORDS.iter().find(|w| w.0.eq_ignore_ascii_case(label)).map_or_else(|| label.to_string(), |w| w.1.to_string())
}

/// The channels of a material: engine name, Indonesian, English, name of the exported file.
pub const CHANNELS: [(&str, &str, &str); 9] = [
    ("baseColor", "Warna dasar", "Base color"),
    ("normal", "Normal", "Normal"),
    ("roughness", "Kekasaran", "Roughness"),
    ("metallic", "Logam", "Metallic"),
    ("height", "Tinggi", "Height"),
    ("ambientOcclusion", "Bayangan celah", "Occlusion"),
    ("emissive", "Cahaya sendiri", "Emissive"),
    ("opacity", "Keburaman", "Opacity"),
    ("specularLevel", "Pantulan", "Specular"),
];

pub fn channel(id: &str, en: bool) -> String {
    CHANNELS.iter().find(|c| c.0.eq_ignore_ascii_case(id)).map_or_else(|| id.to_string(), |c| if en { c.2 } else { c.1 }.to_string())
}
