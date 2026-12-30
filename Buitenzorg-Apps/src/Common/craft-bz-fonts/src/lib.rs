//! The interface fonts of the Craft Suite: Inter and JetBrains Mono (SIL OFL), rasterized by fontdue, behind
//! the [`TextPainter`] that `craft-bz-ui` draws its Ribbon with.

use std::collections::HashMap;

use craft_bz_ui::{FrameBuf, TextPainter};
use fontdue::{Font, FontSettings};

const FONT_REG: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-Regular.ttf");
const FONT_BOLD: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-SemiBold.ttf");
const FONT_MONO: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/JetBrainsMono-Regular.ttf");

/// The font files themselves, for engines that lay out text on their own: regular, semibold, monospace.
pub fn faces() -> [&'static [u8]; 3] {
    [FONT_REG, FONT_BOLD, FONT_MONO]
}

impl Default for FontPair {
    fn default() -> Self {
        Self::new()
    }
}

/// Faces: 0 regular, 1 bold, 2 monospace.
pub struct FontPair {
    regular: Font,
    bold: Font,
    mono: Font,
    cache: HashMap<(u8, u16, char), (fontdue::Metrics, Vec<u8>)>,
}

impl FontPair {
    pub fn new() -> Self {
        Self {
            regular: Font::from_bytes(FONT_REG, FontSettings::default()).expect("regular font"),
            bold: Font::from_bytes(FONT_BOLD, FontSettings::default()).expect("bold font"),
            mono: Font::from_bytes(FONT_MONO, FontSettings::default()).expect("mono font"),
            cache: HashMap::with_capacity(512),
        }
    }

    fn font_for(&self, face: u8) -> &Font {
        match face {
            1 => &self.bold,
            2 => &self.mono,
            _ => &self.regular,
        }
    }
}

impl TextPainter for FontPair {
    fn draw_text(&mut self, fb: &mut FrameBuf<'_>, face: u8, text: &str, size: f32, x: i32, y: i32, max_w: i32, _h: i32, color: [u8; 3]) {
        if text.is_empty() || max_w <= 2 {
            return;
        }
        let sz_key = (size * 10.0) as u16;
        let baseline = y + (size * 0.85) as i32;
        let mut cx = x as f32;
        let limit = (x + max_w) as f32;
        for ch in text.chars() {
            if ch == '\n' || cx >= limit - 4.0 {
                break;
            }
            let key = (face, sz_key, ch);
            if !self.cache.contains_key(&key) {
                if self.cache.len() > 2048 {
                    self.cache.clear();
                }
                let (m, bmp) = self.font_for(face).rasterize(ch, size);
                self.cache.insert(key, (m, bmp));
            }
            if let Some((m, bmp)) = self.cache.get(&key) {
                let gx0 = cx.round() as i32 + m.xmin;
                let gy0 = baseline - m.height as i32 - m.ymin;
                for row in 0..m.height as i32 {
                    let dy = gy0 + row;
                    if dy < 0 || dy >= fb.height {
                        continue;
                    }
                    let row_off = (row as usize) * m.width;
                    for col in 0..m.width as i32 {
                        let dx = gx0 + col;
                        if dx < 0 || dx >= fb.width || dx as f32 >= limit {
                            continue;
                        }
                        let cov = bmp[row_off + col as usize] as u32;
                        if cov == 0 {
                            continue;
                        }
                        let idx = ((dy as usize) * (fb.width as usize) + (dx as usize)) * 4;
                        let inv = 255 - cov;
                        fb.pixels[idx] = ((color[0] as u32 * cov + fb.pixels[idx] as u32 * inv) / 255) as u8;
                        fb.pixels[idx + 1] = ((color[1] as u32 * cov + fb.pixels[idx + 1] as u32 * inv) / 255) as u8;
                        fb.pixels[idx + 2] = ((color[2] as u32 * cov + fb.pixels[idx + 2] as u32 * inv) / 255) as u8;
                        fb.pixels[idx + 3] = 255;
                    }
                }
                cx += m.advance_width;
            }
        }
    }

    fn measure_width(&mut self, face: u8, text: &str, size: f32) -> i32 {
        let f = self.font_for(face);
        text.chars().take_while(|&c| c != '\n').map(|ch| f.metrics(ch, size).advance_width).sum::<f32>().ceil() as i32
    }
}
