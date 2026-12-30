//! Undo, pan and zoom, pictures.

use craft_bz_ui::Rect;

/// Undo steps: whole copies of the document, which the Craft documents share cheaply.
pub struct History<D> {
    undo: Vec<D>,
    redo: Vec<D>,
    limit: usize,
}

impl<D> Default for History<D> {
    fn default() -> Self {
        Self::new(40)
    }
}

impl<D> History<D> {
    pub fn new(limit: usize) -> Self {
        Self { undo: Vec::new(), redo: Vec::new(), limit }
    }

    /// Keep the document as it is before an edit.
    pub fn keep(&mut self, now: D) {
        if self.undo.len() >= self.limit {
            self.undo.remove(0);
        }
        self.undo.push(now);
        self.redo.clear();
    }

    /// The last edit changed nothing: drop its step.
    pub fn forget(&mut self) -> Option<D> {
        self.undo.pop()
    }

    pub fn step(&mut self, back: bool, now: &mut D) -> Option<(usize, usize)> {
        let other = if back { self.undo.pop() } else { self.redo.pop() }?;
        let was = std::mem::replace(now, other);
        if back { self.redo.push(was) } else { self.undo.push(was) }
        Some((self.undo.len(), self.redo.len()))
    }

    pub fn clear(&mut self) {
        self.undo.clear();
        self.redo.clear();
    }

    pub fn len(&self) -> usize {
        self.undo.len()
    }

    pub fn is_empty(&self) -> bool {
        self.undo.is_empty()
    }
}

/// Pan and zoom over a page. `zoom` 1 fits the page into the area.
#[derive(Clone, Copy, Debug)]
pub struct View {
    pub zoom: f64,
    /// The point of the page in the middle of the area.
    pub at: (f64, f64),
    pub page: (f64, f64),
    pub area: Rect,
    pub margin: i32,
}

impl View {
    pub fn new(page: (f64, f64)) -> Self {
        Self { zoom: 1.0, at: (page.0 / 2.0, page.1 / 2.0), page, area: Rect::new(0, 0, 1, 1), margin: 18 }
    }

    pub fn fit(&mut self) {
        self.zoom = 1.0;
        self.at = (self.page.0 / 2.0, self.page.1 / 2.0);
    }

    /// Pixels of the screen for one unit of the page.
    pub fn scale(&self) -> f64 {
        let (w, h) = ((self.area.w - 2 * self.margin).max(8) as f64, (self.area.h - 2 * self.margin).max(8) as f64);
        (w / self.page.0.max(1e-9)).min(h / self.page.1.max(1e-9)) * self.zoom
    }

    pub fn to_screen(&self, x: f64, y: f64) -> (f64, f64) {
        let k = self.scale();
        (self.area.x as f64 + self.area.w as f64 / 2.0 + (x - self.at.0) * k, self.area.y as f64 + self.area.h as f64 / 2.0 + (y - self.at.1) * k)
    }

    pub fn to_page(&self, x: i32, y: i32) -> (f64, f64) {
        let k = self.scale();
        (self.at.0 + (x as f64 - self.area.x as f64 - self.area.w as f64 / 2.0) / k, self.at.1 + (y as f64 - self.area.y as f64 - self.area.h as f64 / 2.0) / k)
    }

    /// The page on the screen.
    pub fn page_rect(&self) -> Rect {
        let (a, b) = (self.to_screen(0.0, 0.0), self.to_screen(self.page.0, self.page.1));
        let (x, y) = (a.0.round() as i32, a.1.round() as i32);
        Rect::new(x, y, b.0.round() as i32 - x, b.1.round() as i32 - y)
    }

    pub fn zoom_by(&mut self, k: f64) {
        self.zoom = (self.zoom * k).clamp(0.2, 40.0);
        if self.zoom <= 1.0 {
            self.at = (self.page.0 / 2.0, self.page.1 / 2.0);
        }
    }

    pub fn pan(&mut self, dx: i32, dy: i32) {
        let k = self.scale();
        self.at.0 = (self.at.0 - dx as f64 / k).clamp(0.0, self.page.0);
        self.at.1 = (self.at.1 - dy as f64 / k).clamp(0.0, self.page.1);
    }
}

/// The files with these extensions in the folders of the user.
pub fn documents(exts: &[&str]) -> Vec<String> {
    let host = std::env::var("CRAFT_DOCS").unwrap_or_default();
    let mut out = Vec::new();
    for dir in ["/disk/DOCS", "/disk/PICTURES", "/disk/MUSIC", "/disk", "/ram", host.as_str()] {
        if cfg!(windows) && dir != host || dir.is_empty() {
            continue;
        }
        let Ok(entries) = std::fs::read_dir(dir) else { continue };
        let mut names: Vec<String> = entries
            .flatten()
            .map(|e| e.file_name().to_string_lossy().into_owned())
            .filter(|n| n.rsplit_once('.').is_some_and(|(_, e)| exts.iter().any(|x| x.eq_ignore_ascii_case(e))))
            .collect();
        names.sort_by_key(|n| n.to_ascii_lowercase());
        out.extend(names.into_iter().map(|n| format!("{}/{n}", dir.trim_end_matches('/'))));
    }
    out
}

pub fn png(w: usize, h: usize, rgba: &[u8]) -> Result<Vec<u8>, String> {
    encode(w, h, rgba, image::ImageFormat::Png)
}

pub fn jpeg(w: usize, h: usize, rgba: &[u8], quality: u8) -> Result<Vec<u8>, String> {
    let rgb: Vec<u8> = rgba.chunks_exact(4).flat_map(|p| [p[0], p[1], p[2]]).collect();
    let mut out = Vec::new();
    image::codecs::jpeg::JpegEncoder::new_with_quality(&mut out, quality).encode(&rgb, w as u32, h as u32, image::ExtendedColorType::Rgb8).map_err(|e| e.to_string())?;
    Ok(out)
}

fn encode(w: usize, h: usize, rgba: &[u8], format: image::ImageFormat) -> Result<Vec<u8>, String> {
    let mut out = std::io::Cursor::new(Vec::new());
    image::write_buffer_with_format(&mut out, rgba, w as u32, h as u32, image::ExtendedColorType::Rgba8, format).map_err(|e| e.to_string())?;
    Ok(out.into_inner())
}

/// PNG or JPEG to straight RGBA8, turned as its EXIF says.
pub fn decode_image(bytes: &[u8]) -> Result<(usize, usize, Vec<u8>), String> {
    use image::ImageDecoder;
    let mut d = image::ImageReader::new(std::io::Cursor::new(bytes)).with_guessed_format().map_err(|e| e.to_string())?.into_decoder().map_err(|e| e.to_string())?;
    let turn = d.orientation().unwrap_or(image::metadata::Orientation::NoTransforms);
    let mut img = image::DynamicImage::from_decoder(d).map_err(|e| e.to_string())?;
    img.apply_orientation(turn);
    let rgba = img.into_rgba8();
    Ok((rgba.width() as usize, rgba.height() as usize, rgba.into_raw()))
}

/// Mean difference between two pictures of the same size.
pub fn apart(a: &[u8], b: &[u8]) -> f64 {
    if a.len() != b.len() {
        return f64::MAX;
    }
    a.iter().zip(b).map(|(x, y)| x.abs_diff(*y) as f64).sum::<f64>() / a.len().max(1) as f64
}

/// Mean brightness (0 to 255) and mean distance between the channels.
pub fn tone(px: &[u8]) -> (f64, f64) {
    let n = (px.len() / 4).max(1) as f64;
    let (mut luma, mut chroma) = (0.0, 0.0);
    for p in px.chunks_exact(4) {
        luma += 0.2126 * p[0] as f64 + 0.7152 * p[1] as f64 + 0.0722 * p[2] as f64;
        chroma += (p[0].max(p[1]).max(p[2]) - p[0].min(p[1]).min(p[2])) as f64;
    }
    (luma / n, chroma / n)
}
