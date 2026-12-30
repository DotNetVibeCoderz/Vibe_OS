//! The built-in presets of LightCraft (crates/engine/src/presets.rs upstream), with Indonesian names.

use lightcraft_develop::Preset;

pub struct Info {
    pub group: (&'static str, &'static str),
    pub name: (&'static str, &'static str),
    json: &'static str,
}

impl Info {
    pub fn preset(&self) -> Preset {
        Preset {
            id: self.name.1.into(),
            name: self.name.1.into(),
            group: self.group.1.into(),
            settings: serde_json::from_str(self.json).unwrap_or_default(),
            favorite: false,
            builtin: true,
        }
    }
}

/// The groups in the order of [`ALL`].
pub fn groups() -> Vec<(&'static str, &'static str)> {
    let mut out: Vec<(&str, &str)> = Vec::new();
    for p in &ALL {
        if !out.contains(&p.group) {
            out.push(p.group);
        }
    }
    out
}

#[rustfmt::skip]
pub static ALL: [Info; 41] = [
    Info { group: ("Warna", "Color"), name: ("Kilau Hangat", "Warm Glow"), json: r##"{"treatment": "color", "wb": {"mode": "custom", "temp": 7200.0, "tint": 8.0}, "light": {"contrast": 8.0, "shadows": 12.0}, "color": {"vibrance": 18.0}}"## },
    Info { group: ("Warna", "Color"), name: ("Pagi Sejuk", "Cool Morning"), json: r##"{"treatment": "color", "wb": {"mode": "custom", "temp": 5600.0, "tint": -4.0}, "light": {"highlights": -20.0}, "color": {"vibrance": 10.0}, "grading": {"shadows": {"hue": 215.0, "sat": 12.0, "lum": 0.0}}}"## },
    Info { group: ("Warna", "Color"), name: ("Teal & Jingga", "Teal & Orange"), json: r##"{"treatment": "color", "grading": {"shadows": {"hue": 195.0, "sat": 28.0, "lum": 0.0}, "highlights": {"hue": 35.0, "sat": 22.0, "lum": 0.0}, "balance": 10.0}, "color": {"vibrance": 12.0}, "light": {"contrast": 14.0}}"## },
    Info { group: ("Warna", "Color"), name: ("Warna Pop", "Vivid Pop"), json: r##"{"treatment": "color", "color": {"vibrance": 40.0, "saturation": 8.0}, "light": {"contrast": 18.0, "whites": 10.0, "blacks": -10.0}, "effects": {"clarity": 12.0}}"## },
    Info { group: ("Warna", "Color"), name: ("Pastel Lembut", "Soft Pastel"), json: r##"{"treatment": "color", "light": {"contrast": -25.0, "highlights": -30.0, "shadows": 35.0, "blacks": 20.0}, "color": {"saturation": -18.0, "vibrance": 10.0}, "curve": {"shadows": 25.0}}"## },
    Info { group: ("Film", "Film"), name: ("Matte Pudar", "Faded Matte"), json: r##"{"treatment": "color", "curve": {"shadows": 40.0, "highlights": -15.0}, "light": {"contrast": -10.0}, "color": {"saturation": -12.0}, "grain": {"amount": 18.0, "size": 25.0, "roughness": 50.0}}"## },
    Info { group: ("Film", "Film"), name: ("Film Hangat", "Warm Film"), json: r##"{"treatment": "color", "wb": {"mode": "custom", "temp": 6900.0, "tint": 5.0}, "curve": {"shadows": 22.0}, "grading": {"highlights": {"hue": 45.0, "sat": 15.0, "lum": 0.0}}, "grain": {"amount": 22.0, "size": 30.0, "roughness": 55.0}, "vignette": {"amount": -12.0}}"## },
    Info { group: ("Film", "Film"), name: ("Film Redup", "Muted Film"), json: r##"{"treatment": "color", "color": {"saturation": -25.0, "vibrance": 5.0}, "light": {"contrast": 10.0}, "curve": {"shadows": 18.0}, "grain": {"amount": 15.0}}"## },
    Info { group: ("Hitam Putih", "B&W"), name: ("Kontras Tinggi", "High Contrast"), json: r##"{"treatment": "bw", "light": {"contrast": 45.0, "whites": 20.0, "blacks": -25.0}, "effects": {"clarity": 20.0}, "bw_mix": {"blue": -30.0, "red": 15.0}}"## },
    Info { group: ("Hitam Putih", "B&W"), name: ("Lembut", "Soft"), json: r##"{"treatment": "bw", "light": {"contrast": -15.0, "shadows": 25.0}, "curve": {"shadows": 15.0}}"## },
    Info { group: ("Hitam Putih", "B&W"), name: ("Nada Selenium", "Selenium Tone"), json: r##"{"treatment": "bw", "light": {"contrast": 20.0}, "grading": {"shadows": {"hue": 285.0, "sat": 18.0, "lum": 0.0}, "highlights": {"hue": 40.0, "sat": 10.0, "lum": 0.0}}}"## },
    Info { group: ("Hitam Putih", "B&W"), name: ("Nada Sepia", "Sepia Tone"), json: r##"{"treatment": "bw", "grading": {"shadows": {"hue": 32.0, "sat": 22.0, "lum": 0.0}, "highlights": {"hue": 42.0, "sat": 18.0, "lum": 0.0}}, "curve": {"shadows": 10.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Lanskap Tajam", "Crisp Landscape"), json: r##"{"treatment": "color", "light": {"highlights": -45.0, "shadows": 30.0, "contrast": 12.0}, "effects": {"clarity": 22.0, "dehaze": 12.0, "texture": 15.0}, "color": {"vibrance": 25.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Jam Emas", "Golden Hour"), json: r##"{"treatment": "color", "wb": {"mode": "custom", "temp": 7600.0, "tint": 12.0}, "light": {"highlights": -35.0, "shadows": 20.0}, "grading": {"highlights": {"hue": 38.0, "sat": 25.0, "lum": 5.0}}, "vignette": {"amount": -15.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Jam Biru", "Blue Hour Boost"), json: r##"{"treatment": "color", "wb": {"mode": "custom", "temp": 5200.0, "tint": 6.0}, "light": {"shadows": 25.0, "exposure": 0.2}, "mixer": {"blue": {"hue": 0.0, "sat": 25.0, "lum": 0.0}, "purple": {"hue": 0.0, "sat": 15.0, "lum": 0.0}}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Pemandangan", "Crisp Vista"), json: r##"{"treatment": "color", "effects": {"dehaze": 15.0, "clarity": 18.0, "texture": 12.0}, "light": {"contrast": 12.0, "highlights": -25.0, "shadows": 18.0}, "color": {"vibrance": 20.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Langit Dalam", "Deep Sky"), json: r##"{"treatment": "color", "mixer": {"blue": {"lum": -25.0, "sat": 15.0}, "aqua": {"lum": -10.0}}, "light": {"highlights": -30.0}, "effects": {"dehaze": 10.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Hijau Subur", "Lush Greens"), json: r##"{"treatment": "color", "mixer": {"green": {"hue": 12.0, "sat": 18.0, "lum": 8.0}, "yellow": {"hue": 10.0, "sat": 10.0}}, "color": {"vibrance": 12.0}, "effects": {"clarity": 8.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Gurun Hangat", "Desert Warmth"), json: r##"{"treatment": "color", "mixer": {"orange": {"sat": 15.0, "lum": 5.0}, "yellow": {"hue": -8.0, "sat": 10.0}, "blue": {"sat": -10.0}}, "grading": {"highlights": {"hue": 38.0, "sat": 12.0, "lum": 0.0}}, "light": {"contrast": 10.0}}"## },
    Info { group: ("Lanskap", "Landscape"), name: ("Kabut Pagi", "Misty Morning"), json: r##"{"treatment": "color", "effects": {"dehaze": -18.0, "clarity": -12.0}, "light": {"contrast": -18.0, "highlights": -10.0}, "grading": {"shadows": {"hue": 210.0, "sat": 10.0, "lum": 0.0}}, "color": {"saturation": -10.0}}"## },
    Info { group: ("Potret", "Portrait"), name: ("Kulit Lembut", "Soft Skin"), json: r##"{"treatment": "color", "effects": {"texture": -25.0, "clarity": -10.0}, "light": {"contrast": -5.0, "shadows": 15.0}, "mixer": {"orange": {"hue": 0.0, "sat": -8.0, "lum": 10.0}}}"## },
    Info { group: ("Potret", "Portrait"), name: ("Terang & Ringan", "Bright & Airy"), json: r##"{"treatment": "color", "light": {"exposure": 0.45, "contrast": -15.0, "highlights": -40.0, "shadows": 40.0, "whites": 15.0}, "color": {"vibrance": 8.0, "saturation": -8.0}}"## },
    Info { group: ("Potret", "Portrait"), name: ("Potret Muram", "Moody Portrait"), json: r##"{"treatment": "color", "light": {"exposure": -0.25, "contrast": 20.0, "highlights": -30.0, "blacks": -12.0}, "color": {"saturation": -15.0}, "vignette": {"amount": -25.0, "midpoint": 40.0}, "mixer": {"orange": {"sat": 6.0}}}"## },
    Info { group: ("Potret", "Portrait"), name: ("Cahaya Emas", "Golden Glow"), json: r##"{"treatment": "color", "grading": {"highlights": {"hue": 40.0, "sat": 18.0, "lum": 0.0}, "midtones": {"hue": 35.0, "sat": 8.0, "lum": 0.0}}, "light": {"shadows": 15.0}, "effects": {"clarity": -8.0}}"## },
    Info { group: ("Potret", "Portrait"), name: ("Studio Bersih", "Clean Studio"), json: r##"{"treatment": "color", "light": {"contrast": 10.0, "whites": 15.0, "blacks": -8.0}, "effects": {"texture": -10.0}, "color": {"vibrance": 5.0}}"## },
    Info { group: ("Gaya", "Style"), name: ("Muram", "Moody"), json: r##"{"treatment": "color", "light": {"exposure": -0.3, "contrast": 20.0, "highlights": -30.0, "blacks": -15.0}, "color": {"saturation": -20.0}, "grading": {"shadows": {"hue": 200.0, "sat": 15.0, "lum": -5.0}}, "vignette": {"amount": -30.0}}"## },
    Info { group: ("Gaya", "Style"), name: ("Sinematik", "Cinematic"), json: r##"{"treatment": "color", "curve": {"shadows": 20.0, "highlights": -10.0}, "grading": {"shadows": {"hue": 190.0, "sat": 25.0, "lum": 0.0}, "highlights": {"hue": 30.0, "sat": 18.0, "lum": 0.0}}, "light": {"contrast": 15.0}, "vignette": {"amount": -20.0}}"## },
    Info { group: ("Kota", "Urban"), name: ("Jalanan Keras", "Gritty Street"), json: r##"{"treatment": "color", "effects": {"clarity": 35.0, "texture": 20.0}, "light": {"contrast": 25.0, "blacks": -15.0}, "color": {"saturation": -30.0}, "vignette": {"amount": -18.0}}"## },
    Info { group: ("Kota", "Urban"), name: ("Malam Neon", "Neon Night"), json: r##"{"treatment": "color", "mixer": {"magenta": {"sat": 20.0}, "purple": {"sat": 18.0}, "blue": {"sat": 12.0}, "aqua": {"sat": 15.0}}, "light": {"contrast": 18.0, "blacks": -12.0}, "color": {"vibrance": 15.0}, "grading": {"shadows": {"hue": 250.0, "sat": 15.0, "lum": 0.0}}}"## },
    Info { group: ("Kota", "Urban"), name: ("Beton Sejuk", "Concrete Cool"), json: r##"{"treatment": "color", "grading": {"shadows": {"hue": 205.0, "sat": 14.0, "lum": 0.0}, "highlights": {"hue": 200.0, "sat": 6.0, "lum": 0.0}}, "color": {"saturation": -20.0}, "light": {"contrast": 12.0}, "effects": {"clarity": 15.0}}"## },
    Info { group: ("Kota", "Urban"), name: ("Kota Pudar", "Faded Urban"), json: r##"{"treatment": "color", "curve": {"shadows": 30.0}, "color": {"saturation": -22.0}, "light": {"contrast": -8.0}, "grain": {"amount": 12.0, "size": 25.0, "roughness": 45.0}}"## },
    Info { group: ("Makanan", "Food"), name: ("Segar & Cerah", "Fresh & Bright"), json: r##"{"treatment": "color", "light": {"exposure": 0.25, "shadows": 20.0, "whites": 10.0}, "color": {"vibrance": 22.0}, "effects": {"texture": 15.0}}"## },
    Info { group: ("Makanan", "Food"), name: ("Meja Hangat", "Warm Table"), json: r##"{"treatment": "color", "grading": {"midtones": {"hue": 32.0, "sat": 10.0, "lum": 0.0}}, "mixer": {"orange": {"sat": 10.0}, "red": {"sat": 8.0}}, "light": {"contrast": 8.0}}"## },
    Info { group: ("Makanan", "Food"), name: ("Gelap & Pekat", "Dark & Moody"), json: r##"{"treatment": "color", "light": {"exposure": -0.3, "contrast": 22.0, "highlights": -20.0, "blacks": -15.0}, "effects": {"texture": 18.0}, "vignette": {"amount": -22.0}}"## },
    Info { group: ("Musim", "Seasons"), name: ("Emas Gugur", "Autumn Gold"), json: r##"{"treatment": "color", "mixer": {"green": {"hue": -30.0, "sat": -10.0}, "yellow": {"hue": -15.0, "sat": 15.0}, "orange": {"sat": 18.0}}, "grading": {"highlights": {"hue": 40.0, "sat": 10.0, "lum": 0.0}}}"## },
    Info { group: ("Musim", "Seasons"), name: ("Biru Dingin", "Winter Blue"), json: r##"{"treatment": "color", "grading": {"shadows": {"hue": 215.0, "sat": 18.0, "lum": 0.0}, "highlights": {"hue": 205.0, "sat": 8.0, "lum": 0.0}}, "color": {"saturation": -12.0}, "light": {"whites": 12.0}}"## },
    Info { group: ("Musim", "Seasons"), name: ("Semi Segar", "Spring Fresh"), json: r##"{"treatment": "color", "mixer": {"green": {"hue": 10.0, "sat": 12.0, "lum": 10.0}, "magenta": {"sat": 10.0}}, "light": {"shadows": 15.0}, "color": {"vibrance": 15.0}}"## },
    Info { group: ("Musim", "Seasons"), name: ("Kabut Kemarau", "Summer Haze"), json: r##"{"treatment": "color", "effects": {"dehaze": -12.0}, "curve": {"shadows": 18.0}, "grading": {"highlights": {"hue": 45.0, "sat": 14.0, "lum": 0.0}}, "light": {"contrast": -10.0}}"## },
    Info { group: ("Lawas", "Vintage"), name: ("Instan 70-an", "Instant ’70s"), json: r##"{"treatment": "color", "curve": {"shadows": 28.0, "highlights": -18.0}, "grading": {"shadows": {"hue": 170.0, "sat": 14.0, "lum": 0.0}, "highlights": {"hue": 45.0, "sat": 18.0, "lum": 0.0}}, "color": {"saturation": -10.0}, "vignette": {"amount": -15.0}, "grain": {"amount": 20.0, "size": 30.0, "roughness": 55.0}}"## },
    Info { group: ("Lawas", "Vintage"), name: ("Silang Proses", "Cross Process"), json: r##"{"treatment": "color", "grading": {"shadows": {"hue": 230.0, "sat": 25.0, "lum": 0.0}, "highlights": {"hue": 60.0, "sat": 25.0, "lum": 0.0}}, "light": {"contrast": 22.0}, "color": {"saturation": 10.0}}"## },
    Info { group: ("Lawas", "Vintage"), name: ("Lewati Pemutih", "Bleach Bypass"), json: r##"{"treatment": "color", "color": {"saturation": -40.0}, "light": {"contrast": 35.0, "highlights": -15.0}, "effects": {"clarity": 15.0}}"## },
];
