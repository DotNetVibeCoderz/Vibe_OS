//! `vttest png FILE COLS ROWS OUT.png [SCHEME] [PX]`: what a program wrote,
//! drawn by the kernel's own code with the fonts the images carry.

use std::collections::HashMap;
use std::sync::Arc;

use crate::termdraw::{Glyph, Glyphs, Look, View};
use crate::vt::{Screen, Shape};

pub struct Fonts {
    faces: Vec<ttf_parser::Face<'static>>,
    cache: HashMap<(char, u32, bool, usize), Option<Arc<Glyph>>>,
}

struct Pen {
    r: ab_glyph_rasterizer::Rasterizer,
    s: f32,
    dx: f32,
    dy: f32,
    last: ab_glyph_rasterizer::Point,
    start: ab_glyph_rasterizer::Point,
}

impl Pen {
    fn at(&self, x: f32, y: f32) -> ab_glyph_rasterizer::Point {
        ab_glyph_rasterizer::point(x * self.s - self.dx, self.dy - y * self.s)
    }
}

impl ttf_parser::OutlineBuilder for Pen {
    fn move_to(&mut self, x: f32, y: f32) {
        self.last = self.at(x, y);
        self.start = self.last;
    }
    fn line_to(&mut self, x: f32, y: f32) {
        let p = self.at(x, y);
        self.r.draw_line(self.last, p);
        self.last = p;
    }
    fn quad_to(&mut self, a: f32, b: f32, x: f32, y: f32) {
        let p = self.at(x, y);
        self.r.draw_quad(self.last, self.at(a, b), p);
        self.last = p;
    }
    fn curve_to(&mut self, a: f32, b: f32, c: f32, d: f32, x: f32, y: f32) {
        let p = self.at(x, y);
        self.r.draw_cubic(self.last, self.at(a, b), self.at(c, d), p);
        self.last = p;
    }
    fn close(&mut self) {
        self.r.draw_line(self.last, self.start);
        self.last = self.start;
    }
}

impl Fonts {
    pub fn load(dir: &str) -> Fonts {
        let face = |n: &str| {
            let data: &'static [u8] = Box::leak(std::fs::read(format!("{dir}/{n}")).unwrap_or_else(|e| panic!("{dir}/{n}: {e}")).into_boxed_slice());
            ttf_parser::Face::parse(data, 0).unwrap()
        };
        let files: Vec<String> = std::fs::read_dir(dir).unwrap().filter_map(|e| e.ok()).map(|e| e.file_name().into_string().unwrap()).collect();
        let find = |p: &str| files.iter().find(|f| f.to_ascii_uppercase().starts_with(p)).unwrap_or_else(|| panic!("no {p}* in {dir}")).clone();
        Fonts { faces: vec![face(&find("JETBRAINSMONO-R")), face(&find("JETBRAINSMONO-B")), face(&find("PLUSJAKARTASANS-R"))], cache: HashMap::new() }
    }
}

impl Glyphs for Fonts {
    fn cell(&mut self, px: u32, line: u32) -> (usize, usize, i32) {
        let f = &self.faces[0];
        let s = px as f32 / f.units_per_em() as f32;
        let w = (f.glyph_hor_advance(f.glyph_index('M').unwrap()).unwrap() as f32 * s).round();
        let (a, d) = ((f.ascender() as f32 * s).round() as i32, (-f.descender() as f32 * s).round() as i32);
        let h = (a + d) * line as i32 / 100;
        (w as usize, h as usize, a + (h - a - d) / 2)
    }
    fn get(&mut self, c: char, px: u32, bold: bool, cells: usize) -> Option<Arc<Glyph>> {
        let faces = &self.faces;
        self.cache.entry((c, px, bold, cells)).or_insert_with(|| {
            let order = if bold { [1, 0, 2] } else { [0, 1, 2] };
            let (f, id) = order.iter().find_map(|&i| faces[i].glyph_index(c).filter(|g| g.0 != 0).map(|g| (&faces[i], g)))?;
            let s = px as f32 / f.units_per_em() as f32;
            let Some(bb) = f.glyph_bounding_box(id) else { return Some(Arc::new(Glyph::default())) };
            let (x0, x1) = ((bb.x_min as f32 * s).floor(), (bb.x_max as f32 * s).ceil());
            let (y0, y1) = ((bb.y_min as f32 * s).floor(), (bb.y_max as f32 * s).ceil());
            let (w, h) = ((x1 - x0) as usize, (y1 - y0) as usize);
            let zero = ab_glyph_rasterizer::point(0.0, 0.0);
            let mut pen = Pen { r: ab_glyph_rasterizer::Rasterizer::new(w, h), s, dx: x0, dy: y1, last: zero, start: zero };
            f.outline_glyph(id, &mut pen)?;
            let mut cov = vec![0u8; w * h];
            pen.r.for_each_pixel(|i, a| cov[i] = (a.clamp(0.0, 1.0) * 255.0) as u8);
            Some(Arc::new(Glyph { w, h, left: x0 as i32, top: y1 as i32, cov, px: Vec::new() }))
        }).clone()
    }
}

pub fn look(scheme: &str, px: u32) -> Arc<Look> {
    let scheme = crate::termscheme::built_in().into_iter().find(|s| s.name.eq_ignore_ascii_case(scheme)).expect("no such scheme");
    Arc::new(Look { scheme, px, line: 100, pad: 8, opacity: 100, shape: Shape::Bar, blink: true, bright: false })
}

pub fn save(path: &str, v: &View) {
    let f = std::io::BufWriter::new(std::fs::File::create(path).unwrap());
    let mut e = png::Encoder::new(f, v.w as u32, v.h as u32);
    e.set_color(png::ColorType::Rgb);
    e.set_depth(png::BitDepth::Eight);
    let bytes: Vec<u8> = v.pixels.iter().flat_map(|p| [(p >> 16) as u8, (p >> 8) as u8, *p as u8]).collect();
    e.write_header().unwrap().write_image_data(&bytes).unwrap();
}

pub fn run(args: &[String]) {
    let n = |i: usize, d: usize| args.get(i).and_then(|a| a.parse().ok()).unwrap_or(d);
    let (cols, rows) = (n(1, 100), n(2, 40));
    let look = look(args.get(4).map_or("Kebun", |s| s), n(5, 14) as u32);
    let mut fonts = Fonts::load(concat!(env!("CARGO_MANIFEST_DIR"), "/../../assets/fonts"));
    let (cw, ch, _) = fonts.cell(look.px, look.line);
    let mut v = View::new(cols * cw + 8 + 9, rows * ch + 16, &look, &mut fonts);
    let mut s = Screen::new(v.cols, v.rows, 5000);
    s.cell = (cw, ch);
    s.feed(&std::fs::read(&args[0]).unwrap());
    v.back = n(6, 0);
    let t = std::time::Instant::now();
    v.paint(&s, &look, &mut fonts);
    println!("{}x{} cells of {}x{}, drawn in {:?}", v.cols, v.rows, cw, ch, t.elapsed());
    save(&args[3], &v);
}
