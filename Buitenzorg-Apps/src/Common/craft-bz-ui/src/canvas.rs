//! Fast straight-RGBA8 framebuffer primitives & text painter trait.

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Rect {
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
}

impl Rect {
    pub const fn new(x: i32, y: i32, w: i32, h: i32) -> Self {
        Self { x, y, w, h }
    }

    pub fn contains(self, px: i32, py: i32) -> bool {
        px >= self.x && py >= self.y && px < self.x + self.w && py < self.y + self.h
    }
}

/// Abstracts glyph rasterization so both Vello CPU (`wordcraft-render`) and `fontdue`
/// apps reuse the same Ribbon & responsive chrome with zero font duplication.
pub trait TextPainter {
    /// `face`: `0` = Regular, `1` = SemiBold/Bold, `2` = Monospace.
    fn draw_text(
        &mut self,
        fb: &mut FrameBuf<'_>,
        face: u8,
        text: &str,
        size: f32,
        x: i32,
        y: i32,
        max_w: i32,
        h: i32,
        color: [u8; 3],
    );

    /// Approximate or exact pixel advance width for clean centering & Ribbon sizing.
    fn measure_width(&mut self, face: u8, text: &str, size: f32) -> i32 {
        let factor = match face {
            2 => 0.60,
            1 => 0.57,
            _ => 0.54,
        };
        ((text.chars().count() as f32) * size * factor).ceil() as i32
    }
}

pub struct FrameBuf<'a> {
    pub pixels: &'a mut [u8],
    pub width: i32,
    pub height: i32,
}

impl<'a> FrameBuf<'a> {
    pub fn new(pixels: &'a mut [u8], width: u32, height: u32) -> Self {
        Self {
            pixels,
            width: width as i32,
            height: height as i32,
        }
    }

    #[inline]
    pub fn put_px(&mut self, x: i32, y: i32, col: [u8; 3]) {
        if x < 0 || y < 0 || x >= self.width || y >= self.height {
            return;
        }
        let i = ((y as usize) * (self.width as usize) + (x as usize)) * 4;
        if i + 3 < self.pixels.len() {
            self.pixels[i] = col[0];
            self.pixels[i + 1] = col[1];
            self.pixels[i + 2] = col[2];
            self.pixels[i + 3] = 255;
        }
    }

    pub fn fill_rect(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3]) {
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(self.width);
        let y1 = (y + h).min(self.height);
        if x0 >= x1 || y0 >= y1 {
            return;
        }
        for py in y0..y1 {
            let mut idx = ((py as usize) * (self.width as usize) + (x0 as usize)) * 4;
            for _ in x0..x1 {
                self.pixels[idx] = col[0];
                self.pixels[idx + 1] = col[1];
                self.pixels[idx + 2] = col[2];
                self.pixels[idx + 3] = 255;
                idx += 4;
            }
        }
    }

    pub fn fill_rect_alpha(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3], alpha: u8) {
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(self.width);
        let y1 = (y + h).min(self.height);
        if x0 >= x1 || y0 >= y1 {
            return;
        }
        let a = alpha as u32;
        let inv = 255 - a;
        for py in y0..y1 {
            let mut idx = ((py as usize) * (self.width as usize) + (x0 as usize)) * 4;
            for _ in x0..x1 {
                self.pixels[idx] = ((col[0] as u32 * a + self.pixels[idx] as u32 * inv) / 255) as u8;
                self.pixels[idx + 1] = ((col[1] as u32 * a + self.pixels[idx + 1] as u32 * inv) / 255) as u8;
                self.pixels[idx + 2] = ((col[2] as u32 * a + self.pixels[idx + 2] as u32 * inv) / 255) as u8;
                self.pixels[idx + 3] = 255;
                idx += 4;
            }
        }
    }

    pub fn stroke_rect(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3]) {
        self.fill_rect(x, y, w, 1, col);
        self.fill_rect(x, y + h - 1, w, 1, col);
        self.fill_rect(x, y, 1, h, col);
        self.fill_rect(x + w - 1, y, 1, h, col);
    }

    pub fn stroke_rect_thick(&mut self, x: i32, y: i32, w: i32, h: i32, thickness: i32, col: [u8; 3]) {
        let t = thickness.max(1);
        self.fill_rect(x, y, w, t, col);
        self.fill_rect(x, y + h - t, w, t, col);
        self.fill_rect(x, y, t, h, col);
        self.fill_rect(x + w - t, y, t, h, col);
    }

    pub fn fill_round_rect(
        &mut self,
        x: i32,
        y: i32,
        w: i32,
        h: i32,
        r: i32,
        fill: [u8; 3],
        border: Option<[u8; 3]>,
    ) {
        if w <= 0 || h <= 0 {
            return;
        }
        let rad = r.min(w / 2).min(h / 2).max(0);
        let r2 = rad * rad;
        let r_in2 = (rad - 1).max(0) * (rad - 1).max(0);
        let x0 = x.max(0);
        let y0 = y.max(0);
        let x1 = (x + w).min(self.width);
        let y1 = (y + h).min(self.height);
        for py in y0..y1 {
            let ly = py - y;
            let dy = if ly < rad {
                rad - 1 - ly
            } else if ly >= h - rad {
                ly - (h - rad)
            } else {
                0
            };
            for px in x0..x1 {
                let lx = px - x;
                let dx = if lx < rad {
                    rad - 1 - lx
                } else if lx >= w - rad {
                    lx - (w - rad)
                } else {
                    0
                };
                let d2 = dx * dx + dy * dy;
                if d2 > r2 {
                    continue;
                }
                let col = if let Some(bc) = border {
                    let on_edge = lx == 0
                        || ly == 0
                        || lx == w - 1
                        || ly == h - 1
                        || (dx > 0 && dy > 0 && d2 >= r_in2);
                    if on_edge { bc } else { fill }
                } else {
                    fill
                };
                let idx = ((py as usize) * (self.width as usize) + (px as usize)) * 4;
                self.pixels[idx] = col[0];
                self.pixels[idx + 1] = col[1];
                self.pixels[idx + 2] = col[2];
                self.pixels[idx + 3] = 255;
            }
        }
    }

    pub fn draw_line(&mut self, mut x0: i32, mut y0: i32, x1: i32, y1: i32, col: [u8; 3]) {
        let dx = (x1 - x0).abs();
        let sx = if x0 < x1 { 1 } else { -1 };
        let dy = -(y1 - y0).abs();
        let sy = if y0 < y1 { 1 } else { -1 };
        let mut err = dx + dy;
        loop {
            self.put_px(x0, y0, col);
            if x0 == x1 && y0 == y1 {
                break;
            }
            let e2 = 2 * err;
            if e2 >= dy {
                err += dy;
                x0 += sx;
            }
            if e2 <= dx {
                err += dx;
                y0 += sy;
            }
        }
    }

    pub fn blit_clipped(&mut self, x: i32, y: i32, w: i32, h: i32, src: &[u8], clip: Rect) {
        let cx0 = clip.x.max(0);
        let cy0 = clip.y.max(0);
        let cx1 = (clip.x + clip.w).min(self.width);
        let cy1 = (clip.y + clip.h).min(self.height);
        let x0 = x.max(cx0);
        let y0 = y.max(cy0);
        let x1 = (x + w).min(cx1);
        let y1 = (y + h).min(cy1);
        for yy in y0..y1 {
            let sy = yy - y;
            for xx in x0..x1 {
                let sx = xx - x;
                let si = ((sy * w + sx) * 4) as usize;
                if si + 3 >= src.len() {
                    continue;
                }
                let di = ((yy as usize) * (self.width as usize) + (xx as usize)) * 4;
                self.pixels[di] = src[si];
                self.pixels[di + 1] = src[si + 1];
                self.pixels[di + 2] = src[si + 2];
                self.pixels[di + 3] = 255;
            }
        }
    }

    pub fn stroke_rect_clipped(&mut self, x: i32, y: i32, w: i32, h: i32, col: [u8; 3], clip: Rect) {
        let cx0 = clip.x.max(0);
        let cy0 = clip.y.max(0);
        let cx1 = (clip.x + clip.w).min(self.width);
        let cy1 = (clip.y + clip.h).min(self.height);
        for xx in x.max(cx0)..(x + w).min(cx1) {
            for yy in [y, y + h - 1] {
                if yy >= cy0 && yy < cy1 {
                    self.put_px(xx, yy, col);
                }
            }
        }
        for yy in y.max(cy0)..(y + h).min(cy1) {
            for xx in [x, x + w - 1] {
                if xx >= cx0 && xx < cx1 {
                    self.put_px(xx, yy, col);
                }
            }
        }
    }
}
