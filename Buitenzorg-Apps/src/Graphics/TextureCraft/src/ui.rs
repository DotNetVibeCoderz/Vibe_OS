//! The work area, the panel and the commands of TextureCraft.

use craft_bz_app::{
    Cmd, Craft, CraftPalette, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, big, bz_win, group, save_document, stack,
};
use serde_json::{Value, json};
use texturecraft_core::{Channel, LayerId, LayerKind, Source};
use texturecraft_engine::session::StackTarget;
use texturecraft_engine::{ViewMode, materials::MATERIALS};
use texturecraft_geom::glam::Vec2;

use crate::studio::{self, MODELS, Studio};
use crate::words;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Show {
    Model,
    Split,
    Flat,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Layers,
    Material,
    Brush,
    Mask,
    Scene,
}

const SECTIONS: [(Section, &str, &str); 5] = [
    (Section::Layers, "Layer", "Layers"),
    (Section::Material, "Material", "Materials"),
    (Section::Brush, "Kuas", "Brush"),
    (Section::Mask, "Masker", "Mask"),
    (Section::Scene, "Model", "Model"),
];

/// The tools: the engine's name (`orbit` and `text` are ours), Indonesian, English.
const TOOLS: [(&str, &str, &str); 8] = [
    ("paint", "Kuas", "Paint"),
    ("eraser", "Hapus", "Erase"),
    ("polygonFill", "Isi bidang", "Fill"),
    ("smudge", "Gosok", "Smudge"),
    ("clone", "Klon", "Clone"),
    ("colorPicker", "Ambil", "Pick"),
    ("text", "Teks", "Text"),
    ("orbit", "Putar", "Orbit"),
];

const LIGHTS: [(&str, &str, &str); 6] = [
    ("Studio Soft", "Studio", "Studio"),
    ("Studio Contrast", "Kontras", "Contrast"),
    ("Overcast", "Mendung", "Overcast"),
    ("Sunset", "Senja", "Sunset"),
    ("Warehouse", "Gudang", "Warehouse"),
    ("Night", "Malam", "Night"),
];

/// What the model shows: the engine's view mode, Indonesian, English.
const VIEWS: [(&str, &str, &str); 12] = [
    ("material", "Material", "Material"),
    ("baseColor", "Warna", "Color"),
    ("roughness", "Kasar", "Rough"),
    ("metallic", "Logam", "Metal"),
    ("height", "Relief", "Height"),
    ("normalHeightMesh", "Normal", "Normal"),
    ("map:ambientOcclusion", "Celah", "Occlusion"),
    ("map:curvature", "Lengkung", "Curvature"),
    ("map:thickness", "Tebal", "Thickness"),
    ("map:position", "Posisi", "Position"),
    ("mask", "Masker", "Mask"),
    ("uvChecker", "Catur UV", "UV checker"),
];

/// Paint colors, sRGB.
const COLORS: [[u8; 3]; 16] = [
    [255, 255, 255],
    [30, 34, 42],
    [148, 156, 168],
    [226, 54, 44],
    [240, 122, 28],
    [250, 196, 34],
    [92, 184, 70],
    [20, 156, 130],
    [44, 128, 232],
    [96, 76, 214],
    [212, 72, 160],
    [120, 72, 40],
    [234, 206, 164],
    [16, 52, 104],
    [152, 24, 40],
    [178, 222, 240],
];

const PAINTED: [Channel; 4] = [Channel::BaseColor, Channel::Roughness, Channel::Metallic, Channel::Height];
const SIZES: [u32; 4] = [256, 512, 1024, 2048];
const THUMBS: &[u8] = include_bytes!("../assets/thumbs.png");
/// Side of one picture in [`THUMBS`], and pictures in a row.
pub const THUMB: usize = 56;
pub const THUMB_ROW: usize = 12;

#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    Start(&'static str),
    Tool(&'static str),
    Section(Section),
    Show(Show),
    View(&'static str),
    Page(i32),
    Smart(bool),
    /// An entry of the material library: a new layer, or the brush's material.
    Material(usize),
    OnBrush,
    Layer(u64),
    OnMask(bool),
    AddPaint,
    AddFill,
    AddFolder,
    Delete,
    Duplicate,
    Move(i32),
    Eye(u64),
    Blend(&'static str),
    Color(usize),
    Channel(Channel),
    Brush(&'static str),
    Mirror(&'static str),
    FillMode(&'static str),
    MaskNew(bool),
    MaskInvert,
    MaskRemove,
    SmartMask(&'static str),
    Generator(&'static str),
    RemoveEffect(u64),
    Set(usize),
    Side(u32),
    Light(&'static str),
    Tone,
    Camera(&'static str),
    Bake,
    Fit,
    Zoom(f64),
    Export(&'static str),
    ExportMaps,
}

enum Grab {
    Orbit(i32, i32),
    Pan(i32, i32),
    Paint,
    PaintFlat,
    Flat,
}

pub struct TextureCraft {
    pub st: Studio,
    pub tool: &'static str,
    pub show: Show,
    pub section: Section,
    pub model: Rect,
    pub flat: Rect,
    /// The texture point in the middle of the flat view, and how much larger than fitting it is.
    at: (f64, f64),
    zoom: f64,
    fit: bool,
    page: usize,
    pages: usize,
    smart: bool,
    on_brush: bool,
    text: String,
    grab: Option<Grab>,
    last: (i32, i32),
    pointer: Option<(i32, i32)>,
    /// Seams of the texture, for the flat view.
    seams: Option<(u64, Vec<(Vec2, Vec2)>)>,
    thumbs: (usize, Vec<u8>),
    todo: usize,
    ms: u64,
    news: Option<String>,
    /// Whether the picture has to be drawn at once although tiles are open.
    pub picture_ms: u64,
}

fn rgb8(v: [f32; 3]) -> [u8; 3] {
    v.map(|v| (texturecraft_texel::linear_to_srgb(v.clamp(0.0, 1.0)) * 255.0 + 0.5) as u8)
}

fn hex(c: [u8; 3]) -> String {
    format!("#{:02x}{:02x}{:02x}", c[0], c[1], c[2])
}

fn name_of(all: &[(&'static str, &'static str, &'static str)], id: &str, l: Lang) -> String {
    all.iter().find(|x| x.0 == id).map_or(id.into(), |x| l.t(x.1, x.2).into())
}

impl TextureCraft {
    fn need(l: Lang) -> String {
        l.t("Pilih sebuah layer dulu", "Select a layer first").into()
    }

    fn done(r: Result<Value, String>, l: Lang, ok: String) -> String {
        match r {
            Ok(_) => ok,
            Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
        }
    }

    pub fn load(&mut self, id: &'static str, side: u32, l: Lang) -> String {
        let made = studio::start(id, side).and_then(|mut s| {
            if id != "kendi" {
                return Ok(s);
            }
            studio::decorate(&mut s)?;
            studio::settled(s)
        });
        match made {
            Ok(s) => {
                self.st.replace(s);
                (self.at, self.zoom, self.seams, self.fit) = ((0.5, 0.5), 1.0, None, true);
                self.tool_defaults();
                name_of(&MODELS, id, l)
            }
            Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
        }
    }

    fn tool_defaults(&mut self) {
        let _ = self.st.run("tool.brush", json!({"size": 22, "hardness": 70}));
        let _ = self.st.run("tool.material", json!({"channel": "baseColor", "color": hex(COLORS[5])}));
        let _ = self.st.run("tool.material", json!({"channel": "height", "enabled": false}));
        self.set_tool("paint");
    }

    fn set_tool(&mut self, id: &'static str) {
        self.tool = id;
        if !matches!(id, "orbit" | "text") {
            let _ = self.st.run("tool.select", json!({ "tool": id }));
        }
    }

    pub fn viewport(&self) -> Vec2 {
        Vec2::new(self.model.w as f32, self.model.h as f32)
    }

    fn on_model(&self, x: i32, y: i32) -> Vec2 {
        Vec2::new((x - self.model.x) as f32 + 0.5, (y - self.model.y) as f32 + 0.5)
    }

    /// The square that the texture fills in the flat view.
    fn page_rect(&self) -> (f64, f64, f64, f64) {
        let set = &self.st.s.doc.project.texture_sets[self.st.s.ts()];
        let (w, h) = set.size();
        let k = ((self.flat.w - 24) as f64 / w as f64).min((self.flat.h - 24) as f64 / h as f64).max(0.01) * self.zoom;
        let (w, h) = (w as f64 * k, h as f64 * k);
        (self.flat.x as f64 + self.flat.w as f64 / 2.0 - self.at.0 * w, self.flat.y as f64 + self.flat.h as f64 / 2.0 - self.at.1 * h, w, h)
    }

    fn to_uv(&self, x: i32, y: i32) -> Vec2 {
        let (px, py, w, h) = self.page_rect();
        Vec2::new(((x as f64 + 0.5 - px) / w) as f32, ((y as f64 + 0.5 - py) / h) as f32)
    }

    /// The layers of the active texture set, top first: id, name, depth.
    pub fn layers(&self) -> Vec<(LayerId, usize)> {
        fn walk(p: &texturecraft_core::Project, ids: &[LayerId], depth: usize, out: &mut Vec<(LayerId, usize)>) {
            for id in ids.iter().rev() {
                out.push((*id, depth));
                if let Some(LayerKind::Group { children, collapsed: false, .. }) = p.layers.get(id).map(|l| &l.kind) {
                    walk(p, children, depth + 1, out);
                }
            }
        }
        let p = &self.st.s.doc.project;
        let mut out = Vec::new();
        if let Some(set) = p.texture_sets.get(self.st.s.ts()) {
            walk(p, &set.stack, 0, &mut out);
        }
        out
    }

    fn on_mask(&self) -> bool {
        !matches!(self.st.s.target, StackTarget::Content)
    }

    fn selected(&self) -> Option<&texturecraft_core::Layer> {
        self.st.s.doc.project.layers.get(&self.st.selected()?)
    }

    /// Paint needs a paint layer, unless a mask is painted.
    fn ready_to_paint(&mut self, l: Lang) -> Option<String> {
        let paint = self.on_mask() || self.selected().is_some_and(|y| matches!(y.kind, LayerKind::Paint));
        if paint {
            return None;
        }
        self.st.run("layer.add.paint", json!({"name": l.t("Lukisan", "Painting")})).ok()?;
        Some(l.t("Layer lukis baru dibuat", "A new paint layer was added").into())
    }

    fn place_text(&mut self, x: i32, y: i32, l: Lang) -> String {
        let text = if self.text.is_empty() { "BUITENZORG".to_string() } else { self.text.clone() };
        let color = self.st.s.tool.values.get(&Channel::BaseColor).copied().unwrap_or([1.0; 3]);
        let image = match self.st.run("resource.text", json!({"text": text, "size": 128, "color": color})) {
            Ok(v) => v,
            Err(e) => return e,
        };
        let name = image.get("resource").or_else(|| image.get("name")).or_else(|| image.get("image")).cloned().unwrap_or(image);
        let (at, v) = (self.on_model(x, y), self.viewport());
        let r = self.st.run("layer.add.decal", json!({"image": name, "x": at.x, "y": at.y, "viewport": [v.x, v.y]}));
        Self::done(r, l, format!("{} \"{text}\"", l.t("Stiker", "Sticker")))
    }

    fn draw_model(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        self.model = r;
        if r.w < 8 || r.h < 8 {
            return;
        }
        if std::mem::take(&mut self.fit) {
            self.st.s.viewport = self.viewport();
            let _ = self.st.run("viewport.frame", json!({}));
            self.st.s.camera.zoom(if r.w > r.h { 0.2 } else { 0.06 });
        }
        let t = bz_win::now_ms();
        self.st.draw(r.w as usize, r.h as usize, ui.dark);
        self.picture_ms = bz_win::now_ms() - t;
        ui.image(r, r.w as usize, r.h as usize, &self.st.view.rgb, r);
        // the size of the brush on the surface
        if let Some((x, y)) = self.pointer.filter(|p| r.contains(p.0, p.1) && !matches!(self.tool, "orbit" | "text" | "polygonFill" | "colorPicker"))
            && let Some(hit) = self.st.s.pick(self.on_model(x, y), self.viewport())
        {
            let (lo, hi) = self.st.s.mesh.bounds();
            let radius = self.st.s.tool.brush.size * (hi - lo).length();
            let (n, aspect) = (hit.nrm.normalize_or_zero(), r.w as f32 / r.h as f32);
            let (a, vp) = (n.any_orthonormal_vector(), self.st.s.camera.view_proj(aspect));
            let b = n.cross(a);
            let ring: Vec<(f64, f64)> = (0..=36)
                .map(|i| {
                    let (sin, cos) = (i as f32 / 36.0 * std::f32::consts::TAU).sin_cos();
                    let p = vp.project_point3(hit.pos + (a * cos + b * sin) * radius);
                    (r.x as f64 + ((p.x * 0.5 + 0.5) * r.w as f32) as f64, r.y as f64 + ((0.5 - p.y * 0.5) * r.h as f32) as f64)
                })
                .collect();
            ui.polyline(&ring, 2.6, [0, 0, 0], r);
            ui.polyline(&ring, 1.2, [255, 255, 255], r);
        }
        let l = ui.lang;
        let left = self.st.s.pending_tiles();
        if left > 0 && self.todo > 0 {
            let k = 1.0 - left as f32 / self.todo.max(left) as f32;
            ui.fb.fill_rect(r.x, r.y, r.w, 3, ui.pal.border);
            ui.fb.fill_rect(r.x, r.y, (r.w as f32 * k) as i32, 3, ui.pal.accent);
            let s = format!("{} {:.0}%", l.t("Menyusun tekstur", "Building textures"), k * 100.0);
            ui.text(2, &s, 10.0, r.x + 10, r.y + ui.px(18.0), r.w - 20, if ui.dark { [230, 236, 244] } else { [30, 41, 59] });
        } else {
            let id = self.view_id();
            if id != "material" {
                let s = name_of(&VIEWS, &id, l);
                ui.text(2, &s, 10.0, r.x + 10, r.y + ui.px(18.0), r.w - 20, if ui.dark { [230, 236, 244] } else { [30, 41, 59] });
            }
        }
        if self.tool == "text" {
            let s = if self.text.is_empty() { l.t("Ketik teksnya, lalu klik model", "Type the text, then click the model").to_string() } else { format!("{}_", self.text) };
            let w = ui.text_width(1, &s, 13.0) + 24;
            let b = Rect::new(r.x + (r.w - w) / 2, r.y + r.h - ui.px(40.0), w, ui.px(28.0));
            ui.fb.fill_rect(b.x, b.y, b.w, b.h, ui.pal.card);
            ui.frame(b, ui.pal.accent, r);
            let ink = ui.pal.ink;
            ui.text_mid(1, &s, 13.0, b, ink);
        }
    }

    fn draw_flat(&mut self, ui: &mut Ui<'_, Act>, r: Rect) {
        self.flat = r;
        ui.fb.fill_rect(r.x, r.y, r.w, r.h, ui.pal.desk);
        let ts = self.st.s.ts();
        if self.show == Show::Flat {
            // the 3D view keeps the textures up to date; here they are only shown
            crate::view::settle(&mut self.st.skins);
        }
        let (x, y, w, h) = self.page_rect();
        let page = Rect::new(x as i32, y as i32, w as i32, h as i32);
        if let Some(skin) = self.st.skins.get(ts) {
            let (tw, th) = skin.size();
            ui.image(page, tw, th, skin.texels().as_flattened(), r);
        }
        let mesh_id = self.st.s.mesh_id.wrapping_mul(64) + ts as u64;
        if self.seams.as_ref().is_none_or(|s| s.0 != mesh_id) {
            let m = &self.st.s.mesh;
            let material = self.st.s.doc.project.texture_sets[ts].material;
            let edges = m.uv_seam_edges();
            let lines = edges.get(material).map(|e| e.iter().map(|(a, b)| (m.uvs[*a as usize], m.uvs[*b as usize])).collect()).unwrap_or_default();
            self.seams = Some((mesh_id, lines));
        }
        let to = |uv: Vec2| (x + uv.x as f64 * w, y + uv.y as f64 * h);
        if let Some((_, lines)) = &self.seams {
            for (a, b) in lines.iter().take(6000) {
                ui.line(to(*a), to(*b), 1.0, ui.pal.accent, r);
            }
        }
        let border = ui.pal.border;
        ui.frame(page, border, r);
        if let Some((px, py)) = self.pointer.filter(|p| r.contains(p.0, p.1)) {
            let k = self.st.s.tool.brush.uv_stamp_radius(1.0) as f64 * w;
            let ring: Vec<(f64, f64)> = (0..=32).map(|i| (i as f64 / 32.0 * std::f64::consts::TAU).sin_cos()).map(|(s, c)| (px as f64 + c * k, py as f64 + s * k)).collect();
            ui.polyline(&ring, 2.6, [0, 0, 0], r);
            ui.polyline(&ring, 1.2, [255, 255, 255], r);
        }
        let set = &self.st.s.doc.project.texture_sets[ts];
        let s = format!("UV · {} · {} px", set.name, set.resolution);
        let muted = ui.pal.muted;
        ui.text(2, &s, 10.0, r.x + 10, r.y + ui.px(18.0), r.w - 20, muted);
    }

    fn layers_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let sets: Vec<_> =
            self.st.s.doc.project.texture_sets.iter().enumerate().map(|(i, s)| (s.name.clone(), i == self.st.s.ts(), Cmd::App(Act::Set(i)))).collect();
        if sets.len() > 1 {
            p.chips(&sets);
        }
        let all = self.layers();
        p.title(&format!("LAYER ({})", all.len()));
        let selected = self.st.selected();
        let rows: Vec<Row<Act>> = all
            .iter()
            .take(9)
            .filter_map(|(id, depth)| {
                let y = self.st.s.doc.project.layers.get(id)?;
                let color = match &y.kind {
                    LayerKind::Fill(f) => match f.sources.get(&Channel::BaseColor) {
                        Some(Source::Uniform(v)) => Some(rgb8(*v)),
                        Some(Source::Procedural { low, high, .. }) => Some(rgb8([0, 1, 2].map(|i| (low[i] + high[i]) * 0.5))),
                        _ => None,
                    },
                    _ => None,
                };
                let kind = match y.kind {
                    LayerKind::Paint => l.t("lukis", "paint"),
                    LayerKind::Fill(_) => l.t("isi", "fill"),
                    LayerKind::Group { .. } => "folder",
                    _ => l.t("salinan", "copy"),
                };
                let note = format!("{kind}{}", if y.mask.is_some() { " +M" } else { "" });
                Some(Row { note, depth: *depth as i32, on: y.visible, selected: selected == Some(*id), color, action: Some(Cmd::App(Act::Layer(id.0))), ..Row::new(y.name.clone()) })
            })
            .collect();
        p.list(rows);
        p.chips(&[
            (l.t("+ Lukis", "+ Paint").into(), false, Cmd::App(Act::AddPaint)),
            (l.t("+ Isi", "+ Fill").into(), false, Cmd::App(Act::AddFill)),
            (l.t("+ Folder", "+ Folder").into(), false, Cmd::App(Act::AddFolder)),
        ]);
        let Some(y) = self.selected().cloned() else { return };
        p.chips(&[
            (l.t("Tampil", "Visible").into(), y.visible, Cmd::App(Act::Eye(y.id.0))),
            (l.t("Naik", "Up").into(), false, Cmd::App(Act::Move(1))),
            (l.t("Turun", "Down").into(), false, Cmd::App(Act::Move(-1))),
            (l.t("Hapus", "Delete").into(), false, Cmd::App(Act::Delete)),
        ]);
        if y.mask.is_some() {
            p.chips(&[(l.t("Isi layer", "Content").into(), !self.on_mask(), Cmd::App(Act::OnMask(false))), (l.t("Masker", "Mask").into(), self.on_mask(), Cmd::App(Act::OnMask(true)))]);
        }
        let blend = y.blend(Channel::BaseColor).or_else(|| y.channels.values().next().copied());
        p.slider(Slider { id: "layer.opacity", label: l.t("Keburaman %", "Opacity %"), value: blend.map_or(100.0, |b| b.opacity as f64 * 100.0), range: (0.0, 100.0), default: 100.0, digits: 0 });
        let mode = blend.map_or("Normal", |b| b.mode.label());
        p.chips(&words::BLENDS.iter().map(|b| (l.t(b.1, b.2).to_string(), b.0 == mode, Cmd::App(Act::Blend(b.0)))).collect::<Vec<_>>());
        if let LayerKind::Fill(f) = &y.kind {
            let now = match f.sources.get(&Channel::BaseColor) {
                Some(Source::Uniform(v)) => Some(rgb8(*v)),
                _ => None,
            };
            p.swatches(&COLORS.iter().enumerate().map(|(i, c)| (*c, now == Some(*c), Cmd::App(Act::Color(i)))).collect::<Vec<_>>());
            for (c, id) in [(Channel::Roughness, "fill.roughness"), (Channel::Metallic, "fill.metallic")] {
                if let Some(Source::Uniform(v)) = f.sources.get(&c) {
                    p.slider(Slider { id, label: words::channel(c, l.is_en()), value: v[0] as f64, range: (0.0, 1.0), default: if c == Channel::Roughness { 0.5 } else { 0.0 }, digits: 2 });
                }
            }
        }
    }

    fn material_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&[(l.t("Pintar", "Smart").into(), self.smart, Cmd::App(Act::Smart(true))), (l.t("Polos", "Plain").into(), !self.smart, Cmd::App(Act::Smart(false)))]);
        let all: Vec<usize> = (0..MATERIALS.len()).filter(|i| MATERIALS[*i].smart == self.smart).collect();
        if !self.smart {
            p.chips(&[(l.t("Jadi layer", "As a layer").into(), !self.on_brush, Cmd::App(Act::OnBrush)), (l.t("Untuk kuas", "For the brush").into(), self.on_brush, Cmd::App(Act::OnBrush))]);
        }
        let (cols, gap) = (3, 6);
        let w = (p.w - gap * (cols - 1)) / cols;
        let pic = p.ui.px(46.0).min(w - 4);
        let h = pic + p.ui.px(34.0);
        let fit = (((p.left() - p.ui.px(30.0)) / (h + gap)).max(1) * cols) as usize;
        self.pages = all.len().div_ceil(fit).max(1);
        self.page = self.page.min(self.pages - 1);
        p.chips(&[
            ("<".into(), false, Cmd::App(Act::Page(-1))),
            (format!("{} / {} · {}", self.page + 1, self.pages, all.len()), true, Cmd::App(Act::Page(1))),
            (">".into(), false, Cmd::App(Act::Page(1))),
        ]);
        let brush = self.st.s.tool.material.clone();
        let shown: Vec<usize> = all.into_iter().skip(self.page * fit).take(fit).collect();
        for row in shown.chunks(cols as usize) {
            let Some(r) = p.room(h as f32 / p.ui.scale) else { break };
            for (k, i) in row.iter().enumerate() {
                let m = &MATERIALS[*i];
                let c = Rect::new(r.x + k as i32 * (w + gap), r.y, w, r.h);
                let at = Rect::new(c.x + (c.w - pic) / 2, c.y + 3, pic, pic);
                let (tw, px) = (self.thumbs.0, &self.thumbs.1);
                let (sx, sy) = (i % THUMB_ROW * THUMB, i / THUMB_ROW * THUMB);
                let mut one = Vec::with_capacity(THUMB * THUMB * 4);
                for y in 0..THUMB {
                    let from = ((sy + y) * tw + sx) * 4;
                    if let Some(line) = px.get(from..from + THUMB * 4) {
                        one.extend_from_slice(line);
                    }
                }
                if one.len() == THUMB * THUMB * 4 {
                    // the pictures have a clear background
                    let back = p.ui.pal.card;
                    for q in one.chunks_exact_mut(4) {
                        let a = u32::from(q[3]);
                        for k in 0..3 {
                            q[k] = ((u32::from(q[k]) * a + u32::from(back[k]) * (255 - a)) / 255) as u8;
                        }
                        q[3] = 255;
                    }
                    p.ui.image(at, THUMB, THUMB, &one, c);
                }
                let on = !self.smart && self.on_brush && brush.as_deref() == Some(m.id);
                let col = if on { p.ui.pal.accent } else { p.ui.pal.ink };
                let name = words::material(m.id, m.label, l.is_en());
                // a long name takes two lines
                let lines = match name.rsplit_once(' ').filter(|_| p.ui.text_width(0, &name, 9.0) > c.w - 4) {
                    Some((a, b)) => vec![a.to_string(), b.to_string()],
                    None => vec![name],
                };
                for (n, line) in lines.iter().enumerate() {
                    let tw = p.ui.text_width(0, line, 9.0).min(c.w - 2);
                    p.ui.text(0, line, 9.0, c.x + (c.w - tw) / 2, c.y + pic + p.ui.px(13.0 + 11.0 * n as f32), c.w - 2, col);
                }
                if on {
                    p.ui.frame(c, col, c);
                }
                p.ui.hit(c, Act::Material(*i));
            }
        }
    }

    fn brush_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&TOOLS.iter().map(|t| (l.t(t.1, t.2).to_string(), t.0 == self.tool, Cmd::App(Act::Tool(t.0)))).collect::<Vec<_>>());
        if self.tool == "polygonFill" {
            let now = self.st.s.tool.fill_mode;
            let all = [("triangle", "Segitiga", "Triangle"), ("polygon", "Bidang", "Polygon"), ("uvIsland", "Pulau UV", "UV island"), ("mesh", "Semua", "Whole mesh")];
            let id = format!("{now:?}").to_lowercase();
            p.chips(&all.iter().map(|m| (l.t(m.1, m.2).to_string(), id.contains(&m.0.to_lowercase()), Cmd::App(Act::FillMode(m.0)))).collect::<Vec<_>>());
        }
        let b = self.st.s.tool.brush.clone();
        p.slider(Slider { id: "brush.size", label: l.t("Ukuran", "Size"), value: b.size as f64 * 400.0, range: (0.5, 100.0), default: 22.0, digits: 0 });
        p.slider(Slider { id: "brush.hardness", label: l.t("Kekerasan %", "Hardness %"), value: b.hardness as f64 * 100.0, range: (0.0, 100.0), default: 70.0, digits: 0 });
        p.slider(Slider { id: "brush.flow", label: l.t("Aliran %", "Flow %"), value: b.flow as f64 * 100.0, range: (1.0, 100.0), default: 100.0, digits: 0 });
        p.chips(&words::BRUSHES.iter().map(|b| (l.t(b.1, b.2).to_string(), false, Cmd::App(Act::Brush(b.0)))).collect::<Vec<_>>());
        if self.on_mask() {
            p.slider(Slider { id: "tool.mask", label: l.t("Nilai masker", "Mask value"), value: self.st.s.tool.mask_value as f64, range: (0.0, 1.0), default: 1.0, digits: 2 });
        } else {
            p.title(l.t("CAT", "PAINT"));
            let now = self.st.s.tool.values.get(&Channel::BaseColor).map(|v| rgb8(*v));
            p.swatches(&COLORS.iter().enumerate().map(|(i, c)| (*c, now == Some(*c), Cmd::App(Act::Color(i)))).collect::<Vec<_>>());
            p.chips(&PAINTED.iter().map(|c| (words::channel(*c, l.is_en()).to_string(), self.st.s.tool.enabled.contains(c), Cmd::App(Act::Channel(*c)))).collect::<Vec<_>>());
            for (c, id, range, default) in
                [(Channel::Roughness, "tool.roughness", (0.0, 1.0), 0.5), (Channel::Metallic, "tool.metallic", (0.0, 1.0), 0.0), (Channel::Height, "tool.height", (-1.0, 1.0), 0.3)]
            {
                if self.st.s.tool.enabled.contains(&c) {
                    let v = self.st.s.tool.values.get(&c).map_or(default, |v| v[0] as f64);
                    p.slider(Slider { id, label: words::channel(c, l.is_en()), value: v, range, default, digits: 2 });
                }
            }
        }
        let y = &b.symmetry;
        let axis = |id: &'static str, on: bool| (format!("{} {}", l.t("Cermin", "Mirror"), id.to_uppercase()), y.enabled && on, Cmd::App(Act::Mirror(id)));
        p.chips(&[axis("x", y.x), axis("y", y.y), axis("z", y.z)]);
    }

    fn mask_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let Some(y) = self.selected().cloned() else {
            p.card(&[Self::need(l)]);
            return;
        };
        p.card(&[y.name.clone(), if y.mask.is_some() { l.t("dengan masker", "with a mask") } else { l.t("tanpa masker", "no mask") }.into()]);
        p.chips(&[
            (l.t("Hitam", "Black").into(), false, Cmd::App(Act::MaskNew(false))),
            (l.t("Putih", "White").into(), false, Cmd::App(Act::MaskNew(true))),
            (l.t("Balik", "Invert").into(), false, Cmd::App(Act::MaskInvert)),
            (l.t("Buang", "Remove").into(), false, Cmd::App(Act::MaskRemove)),
        ]);
        p.title(l.t("MASKER PINTAR", "SMART MASKS"));
        p.chips(&words::MASKS.iter().map(|m| (l.t(m.1, m.2).to_string(), false, Cmd::App(Act::SmartMask(m.0)))).collect::<Vec<_>>());
        p.title(l.t("PEMBANGKIT", "GENERATORS"));
        p.chips(&words::GENERATORS.iter().map(|m| (l.t(m.1, m.2).to_string(), false, Cmd::App(Act::Generator(m.0)))).collect::<Vec<_>>());
        let Some(m) = &y.mask else { return };
        if m.effects.is_empty() {
            return;
        }
        p.title(l.t("ISI MASKER (KLIK = BUANG)", "IN THE MASK (CLICK = REMOVE)"));
        let rows = m.effects.iter().rev().map(|e| Row { on: e.visible, action: Some(Cmd::App(Act::RemoveEffect(e.id.0))), ..Row::new(e.name.clone()) }).collect();
        p.list(rows);
    }

    fn scene_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let d = self.st.s.doc.project.display.clone();
        let set = &self.st.s.doc.project.texture_sets[self.st.s.ts()];
        let m = &self.st.s.mesh;
        p.card(&[self.st.s.doc.project.name.clone(), format!("{} {} · {} set", m.triangle_count(), l.t("segitiga", "triangles"), self.st.skins.len())]);
        p.title(l.t("UKURAN TEKSTUR", "TEXTURE SIZE"));
        p.chips(&SIZES.iter().map(|s| (s.to_string(), set.resolution == *s, Cmd::App(Act::Side(*s)))).collect::<Vec<_>>());
        p.title(l.t("TAMPILKAN", "SHOW"));
        let now = self.view_id();
        p.chips(&VIEWS.iter().map(|v| (l.t(v.1, v.2).to_string(), v.0 == now, Cmd::App(Act::View(v.0)))).collect::<Vec<_>>());
        p.title(l.t("CAHAYA", "LIGHT"));
        p.chips(&LIGHTS.iter().map(|v| (l.t(v.1, v.2).to_string(), v.0 == d.environment, Cmd::App(Act::Light(v.0)))).collect::<Vec<_>>());
        p.slider(Slider { id: "view.rotation", label: l.t("Putar cahaya", "Turn the light"), value: d.env_rotation as f64, range: (0.0, 360.0), default: 0.0, digits: 0 });
        p.slider(Slider { id: "view.exposure", label: l.t("Pajanan", "Exposure"), value: d.env_exposure as f64, range: (-3.0, 3.0), default: 0.0, digits: 1 });
        p.chips(&[
            (l.t("Nada film", "Film tones").into(), d.tone_mapping == texturecraft_core::ToneMapping::AcesFilmic, Cmd::App(Act::Tone)),
            (l.t("Panggang ulang peta", "Bake the maps again").into(), false, Cmd::App(Act::Bake)),
        ]);
    }

    fn view_id(&self) -> String {
        match &self.st.s.view {
            ViewMode::Material => "material".into(),
            ViewMode::Channel(c) => c.id().into(),
            ViewMode::MeshMap(m) => format!("map:{}", m.id()),
            ViewMode::UvChecker => "uvChecker".into(),
            ViewMode::Mask(_) => "mask".into(),
            ViewMode::NormalHeightMesh => "normalHeightMesh".into(),
            _ => String::new(),
        }
    }

    /// Work left over from the last change starts its own progress bar.
    fn count(&mut self) {
        self.todo = self.st.s.pending_tiles();
    }
}

impl Craft for TextureCraft {
    type Act = Act;
    const NAME: &'static str = "TextureCraft";
    const VERSION: &'static str = "0.7.4";
    const BADGE: &'static str = "Tx";
    const OPENS: &'static [&'static str] = &["tcraft", "obj", "glb", "gltf", "fbx", "stl", "ply", "dae"];

    fn new(l: Lang) -> Self {
        let s = studio::start("sample", 512).unwrap_or_else(|e| panic!("the sample project: {e}"));
        let mut me = Self {
            st: Studio::new(s),
            tool: "paint",
            show: Show::Model,
            section: Section::Layers,
            model: Rect::new(0, 0, 1, 1),
            flat: Rect::new(0, 0, 1, 1),
            at: (0.5, 0.5),
            zoom: 1.0,
            fit: true,
            page: 0,
            pages: 1,
            smart: true,
            on_brush: false,
            text: String::new(),
            grab: None,
            last: (0, 0),
            pointer: None,
            seams: None,
            thumbs: craft_bz_app::tools::decode_image(THUMBS).map(|t| (t.0, t.2)).unwrap_or_default(),
            todo: 0,
            ms: 0,
            news: None,
            picture_ms: 0,
        };
        me.st.s.camera.set_angles(0.6, 0.35);
        me.act(Act::Fit, l);
        me.tool_defaults();
        me.count();
        me
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [240, 128, 66], [94, 234, 212]) } else { CraftPalette::new(false, [190, 78, 26], [13, 148, 136]) }
    }

    fn subtitle(&self, _l: Lang) -> String {
        format!("{} · {}", self.st.s.doc.project.name, self.st.s.doc.project.texture_sets[self.st.s.ts()].name)
    }

    fn tabs(&self, l: Lang, _d: DeviceClass) -> Vec<Tab<Act>> {
        let b = |label: &str, icon: Icon, w: i32, a: Act| big(label, icon, w, a);
        let large = |b: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(b);
        let tab = |title: &str, file: bool, groups| Tab { title: title.into(), is_file: file, groups };
        let start = |i: usize| b(l.t(MODELS[i].1, MODELS[i].2), Icon::None, if i == 0 { 92 } else { 58 }, Act::Start(MODELS[i].0));
        let tool = |i: usize| b(l.t(TOOLS[i].1, TOOLS[i].2), Icon::None, 66, Act::Tool(TOOLS[i].0)).active(self.tool == TOOLS[i].0);
        let mask = |i: usize| b(l.t(words::MASKS[i].1, words::MASKS[i].2), Icon::None, 96, Act::SmartMask(words::MASKS[i].0));
        let show = |s: Show, id: &str, en: &str, w: i32| b(if l.is_en() { en } else { id }, Icon::None, w, Act::Show(s)).active(self.show == s);
        let smart = |id: &str| {
            let i = MATERIALS.iter().position(|m| m.id == id).unwrap_or(0);
            b(&words::material(id, MATERIALS[i].label, l.is_en()), Icon::None, 118, Act::Material(i))
        };
        let view = |i: usize, w: i32| b(l.t(VIEWS[i].1, VIEWS[i].2), Icon::None, w, Act::View(VIEWS[i].0)).active(self.view_id() == VIEWS[i].0);
        let cam = |id: &'static str, a: &str, e: &str| b(if l.is_en() { e } else { a }, Icon::None, 54, Act::Camera(id));
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(l.t("Model baru", "New model"), vec![RibbonColumn::Cluster2 { top: (0..4).map(start).collect(), bottom: (4..8).map(start).collect() }]),
                    group(l.t("Simpan", "Save"), vec![large(b(".tcraft", Icon::Save, 58, Act::Export("tcraft")))]),
                    group(
                        l.t("Ekspor", "Export"),
                        vec![
                            large(b(l.t("Peta PNG", "PNG maps"), Icon::Export, 66, Act::ExportMaps)),
                            stack(b("GLB", Icon::None, 50, Act::Export("glb")), b("PNG", Icon::None, 50, Act::Export("png"))),
                        ],
                    ),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(l.t("Alat", "Tools"), vec![RibbonColumn::Cluster2 { top: (0..4).map(tool).collect(), bottom: (4..8).map(tool).collect() }]),
                    group(
                        l.t("Material pintar", "Smart materials"),
                        vec![RibbonColumn::Cluster2 {
                            top: ["steel_painted_worn", "copper_patina"].map(smart).into(),
                            bottom: ["wood_chipped_paint", "stone_mossy"].map(smart).into(),
                        }],
                    ),
                ],
            ),
            tab(
                "Layer",
                false,
                vec![
                    group(
                        l.t("Baru", "New"),
                        vec![
                            large(b(l.t("Lukis", "Paint"), Icon::Spark, 48, Act::AddPaint).accent(true)),
                            stack(b(l.t("Isi", "Fill"), Icon::None, 58, Act::AddFill), b("Folder", Icon::None, 58, Act::AddFolder)),
                        ],
                    ),
                    group(
                        l.t("Susunan", "Order"),
                        vec![
                            stack(b(l.t("Naik", "Up"), Icon::None, 56, Act::Move(1)), b(l.t("Turun", "Down"), Icon::None, 56, Act::Move(-1))),
                            stack(b(l.t("Gandakan", "Duplicate"), Icon::None, 88, Act::Duplicate), b(l.t("Hapus", "Delete"), Icon::None, 88, Act::Delete)),
                        ],
                    ),
                    group(
                        l.t("Masker", "Mask"),
                        vec![
                            stack(b(l.t("Hitam", "Black"), Icon::None, 56, Act::MaskNew(false)), b(l.t("Putih", "White"), Icon::None, 56, Act::MaskNew(true))),
                            stack(b(l.t("Balik", "Invert"), Icon::None, 56, Act::MaskInvert), b(l.t("Buang", "Remove"), Icon::None, 56, Act::MaskRemove)),
                        ],
                    ),
                ],
            ),
            tab(
                l.t("Efek", "Effects"),
                false,
                vec![
                    group(l.t("Masker pintar", "Smart masks"), vec![RibbonColumn::Cluster2 { top: [0, 2, 3, 5].map(mask).into(), bottom: [6, 7, 8, 9].map(mask).into() }]),
                    group(l.t("Cermin", "Mirror"), vec![large(b(l.t("Cermin X", "Mirror X"), Icon::None, 62, Act::Mirror("x")).active(self.st.s.tool.brush.symmetry.enabled && self.st.s.tool.brush.symmetry.x))]),
                ],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(b(l.t("Pas", "Fit"), Icon::PagePortrait, 40, Act::Fit)), stack(b("+", Icon::ZoomIn, 44, Act::Zoom(1.3)), b("-", Icon::ZoomOut, 44, Act::Zoom(1.0 / 1.3)))]),
                    group(l.t("Bidang kerja", "Work area"), vec![RibbonColumn::Cluster2 { top: vec![show(Show::Model, "3D", "3D", 40), show(Show::Flat, "UV", "UV", 40)], bottom: vec![show(Show::Split, "Belah", "Split", 86)] }]),
                    group(l.t("Kamera", "Camera"), vec![stack(cam("front", "Depan", "Front"), cam("right", "Kanan", "Right")), stack(cam("top", "Atas", "Top"), cam("back", "Belakang", "Back"))]),
                    group(l.t("Tampilkan", "Show"), vec![RibbonColumn::Cluster2 { top: vec![view(0, 64), view(1, 58)], bottom: vec![view(2, 58), view(11, 64)] }]),
                ],
            ),
        ]
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::Spark, Act::AddPaint)
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        let en = l.is_en();
        let sel = self.st.selected().map(|i| i.0);
        let r = match a {
            Act::Start(id) => {
                let m = self.load(id, 512, l);
                self.st.work(0.0);
                self.count();
                return m;
            }
            Act::Tool(id) => {
                self.set_tool(id);
                if id == "clone" {
                    let _ = self.st.run("tool.cloneSource", json!({"clear": true}));
                    return l.t("Klik titik sumber dulu, lalu lukis di tempat lain", "Click the source first, then paint elsewhere").into();
                }
                return name_of(&TOOLS, id, l);
            }
            Act::Section(s) => {
                (self.section, self.page) = (s, 0);
                return String::new();
            }
            Act::Show(s) => {
                self.show = s;
                return String::new();
            }
            Act::View(id) => {
                let r = self.st.run("viewport.view", json!({ "mode": id }));
                return Self::done(r, l, name_of(&VIEWS, id, l));
            }
            Act::Page(d) => {
                self.page = (self.page as i32 + d).rem_euclid(self.pages.max(1) as i32) as usize;
                return String::new();
            }
            Act::Smart(on) => {
                (self.smart, self.page) = (on, 0);
                return String::new();
            }
            Act::OnBrush => {
                self.on_brush = !self.on_brush;
                return String::new();
            }
            Act::Material(i) => {
                let Some(m) = MATERIALS.get(i) else { return String::new() };
                let name = words::material(m.id, m.label, en);
                if self.on_brush && !m.smart {
                    self.set_tool("paint");
                    let r = self.st.run("tool.material", json!({ "material": m.id }));
                    return Self::done(r, l, format!("{}: {name}", l.t("Kuas", "Brush")));
                }
                let r = self.st.run("material.apply", json!({ "material": m.id }));
                if let (Ok(_), Some(id)) = (&r, self.st.selected()) {
                    let _ = self.st.run("layer.rename", json!({"layer": id.0, "name": name}));
                }
                self.section = Section::Layers;
                self.count();
                return Self::done(r, l, name);
            }
            Act::Layer(id) => {
                let folder = matches!(self.st.s.doc.project.layers.get(&LayerId(id)).map(|y| &y.kind), Some(LayerKind::Group { .. }));
                if folder && sel == Some(id) {
                    let folded = matches!(self.selected().map(|y| &y.kind), Some(LayerKind::Group { collapsed: true, .. }));
                    self.st.run("layer.set", json!({"layer": id, "collapsed": !folded}))
                } else {
                    self.st.run("layer.select", json!({ "layer": id }))
                }
            }
            Act::OnMask(on) => match sel {
                Some(id) => {
                    let r = self.st.run("layer.select", json!({"layer": id, "target": if on { "mask" } else { "content" }}));
                    return Self::done(r, l, if on { l.t("Kuas melukis masker", "The brush paints the mask") } else { l.t("Kuas melukis layer", "The brush paints the layer") }.into());
                }
                None => return Self::need(l),
            },
            Act::AddPaint => self.st.run("layer.add.paint", json!({"name": l.t("Lukisan", "Painting")})),
            Act::AddFill => {
                let c = self.st.s.tool.values.get(&Channel::BaseColor).copied().unwrap_or([0.5; 3]);
                self.st.run("layer.add.fill", json!({"name": l.t("Isi", "Fill"), "color": c, "roughness": 0.5, "metallic": 0.0}))
            }
            Act::AddFolder => self.st.run("layer.add.group", json!({"name": "Folder"})),
            Act::Set(i) => self.st.run("textureSet.select", json!({ "ts": i })),
            Act::Side(s) => {
                let mut r = Ok(Value::Null);
                for i in 0..self.st.skins.len() {
                    r = r.and(self.st.run("textureSet.resolution", json!({"ts": i, "resolution": s})));
                }
                self.st.work(0.0);
                self.count();
                return Self::done(r, l, format!("{} {s} px", l.t("Tekstur", "Textures")));
            }
            Act::Light(id) => {
                let r = self.st.run("display.set", json!({ "environment": id }));
                return Self::done(r, l, name_of(&LIGHTS, id, l));
            }
            Act::Tone => {
                let film = self.st.s.doc.project.display.tone_mapping == texturecraft_core::ToneMapping::AcesFilmic;
                self.st.run("display.set", json!({"toneMapping": if film { "linear" } else { "aces" }}))
            }
            Act::Camera(id) => {
                let r = self.st.run(&format!("camera.view.{id}"), json!({}));
                self.st.s.camera.zoom(0.25);
                r
            }
            Act::Bake => {
                let r = studio::bake(&mut self.st.s).map(|()| Value::Null);
                self.count();
                return Self::done(r, l, l.t("Peta model diukur ulang", "The model was measured again").into());
            }
            Act::Fit => {
                (self.at, self.zoom, self.fit) = ((0.5, 0.5), 1.0, true);
                return String::new();
            }
            Act::Zoom(k) => {
                if self.show == Show::Flat {
                    self.zoom = (self.zoom * k).clamp(0.5, 24.0);
                } else {
                    self.st.s.camera.zoom(k.ln() as f32);
                }
                return String::new();
            }
            Act::Brush(id) => {
                let r = self.st.run("brush.preset.apply", json!({ "preset": id }));
                if self.tool != "eraser" {
                    self.set_tool("paint");
                }
                return Self::done(r, l, name_of(&words::BRUSHES, id, l));
            }
            Act::Mirror(axis) => {
                let y = &self.st.s.tool.brush.symmetry;
                let now = y.enabled && match axis { "x" => y.x, "y" => y.y, _ => y.z };
                let mut p = json!({"symmetryOn": true});
                if !y.enabled {
                    (p["symmetryX"], p["symmetryY"], p["symmetryZ"]) = (json!(false), json!(false), json!(false));
                }
                p[format!("symmetry{}", axis.to_uppercase())] = json!(!now);
                let r = self.st.run("tool.brush", p);
                let y = &self.st.s.tool.brush.symmetry;
                if !(y.x || y.y || y.z) {
                    let _ = self.st.run("tool.brush", json!({"symmetryOn": false}));
                }
                return Self::done(r, l, format!("{} {}: {}", l.t("Cermin", "Mirror"), axis.to_uppercase(), if now { l.t("mati", "off") } else { l.t("nyala", "on") }));
            }
            Act::FillMode(m) => self.st.run("tool.fillMode", json!({ "mode": m })),
            Act::Channel(c) => {
                let on = self.st.s.tool.enabled.contains(&c);
                self.st.run("tool.material", json!({"channel": c.id(), "enabled": !on}))
            }
            Act::Color(i) => {
                let c = hex(COLORS[i.min(COLORS.len() - 1)]);
                let fill = matches!(self.selected().map(|y| &y.kind), Some(LayerKind::Fill(_)));
                if self.section == Section::Layers && fill {
                    self.st.run("layer.fill.set", json!({"channel": "baseColor", "color": c}))
                } else {
                    self.st.run("tool.material", json!({"channel": "baseColor", "color": c, "enabled": true}))
                }
            }
            Act::Export(ext) => {
                return match self.export(ext).and_then(|b| save_document("TEXTURE", ext, &b).map(|p| (p, b.len()))) {
                    Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Disimpan", "Saved"), n / 1024),
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
            Act::ExportMaps => {
                let files = match self.st.maps() {
                    Ok(f) => f,
                    Err(e) => return format!("{}: {e}", l.t("Gagal", "Failed")),
                };
                for (name, bytes) in &files {
                    if let Err(e) = save_document(name, "png", bytes) {
                        return format!("{}: {e}", l.t("Gagal", "Failed"));
                    }
                }
                return format!("{} PNG {} /disk/DOCS", files.len(), l.t("disimpan di", "saved in"));
            }
            _ if sel.is_none() => return Self::need(l),
            Act::Delete => self.st.run("layer.remove", json!({})),
            Act::Duplicate => self.st.run("layer.duplicate", json!({})),
            Act::Move(d) => self.st.run("layer.move", json!({ "delta": d })),
            Act::Eye(id) => self.st.run("layer.visible", json!({ "layer": id })),
            Act::Blend(m) => self.st.run("layer.blend", json!({"channel": "all", "mode": m})),
            Act::MaskNew(white) => self.st.run(if white { "mask.add.white" } else { "mask.add.black" }, json!({})),
            Act::MaskInvert => self.st.run("mask.invert", json!({})),
            Act::MaskRemove => self.st.run("mask.remove", json!({})),
            Act::SmartMask(id) => {
                let r = self.st.run("mask.smart.apply", json!({ "name": id }));
                self.count();
                return Self::done(r, l, name_of(&words::MASKS, id, l));
            }
            Act::Generator(id) => {
                if self.selected().is_some_and(|y| y.mask.is_none()) {
                    let _ = self.st.run("mask.add.black", json!({}));
                }
                let r = self.st.run("effect.add.generator", json!({ "generator": id }));
                self.count();
                return Self::done(r, l, name_of(&words::GENERATORS, id, l));
            }
            Act::RemoveEffect(id) => self.st.run("effect.remove", json!({ "effect": id })),
        };
        self.count();
        Self::done(r, l, String::new())
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let gone = Rect::new(0, 0, 0, 0);
        match self.show {
            Show::Model => {
                self.draw_model(ui, area);
                self.flat = gone;
            }
            Show::Flat => {
                self.draw_flat(ui, area);
                self.model = gone;
            }
            Show::Split if area.w > area.h => {
                let w = area.w * 55 / 100;
                self.draw_model(ui, Rect::new(area.x, area.y, w, area.h));
                self.draw_flat(ui, Rect::new(area.x + w + 1, area.y, area.w - w - 1, area.h));
                ui.fb.fill_rect(area.x + w, area.y, 1, area.h, ui.pal.border);
            }
            Show::Split => {
                let h = area.h / 2;
                self.draw_model(ui, Rect::new(area.x, area.y, area.w, h));
                self.draw_flat(ui, Rect::new(area.x, area.y + h + 1, area.w, area.h - h - 1));
            }
        }
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        p.chips(&SECTIONS.iter().map(|(s, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect::<Vec<_>>());
        match self.section {
            Section::Layers => self.layers_panel(p),
            Section::Material => self.material_panel(p),
            Section::Brush => self.brush_panel(p),
            Section::Mask => self.mask_panel(p),
            Section::Scene => self.scene_panel(p),
        }
    }

    fn status(&self, l: Lang) -> String {
        let set = &self.st.s.doc.project.texture_sets[self.st.s.ts()];
        format!("{} px · {} layer · {} ms", set.resolution, self.layers().len(), self.ms).replace("layer", l.t("layer", "layers"))
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        if back { self.st.s.undo() } else { self.st.s.redo() }.ok()?;
        self.count();
        Some((self.st.s.iter_history_labels().len(), self.st.s.iter_redo_labels().len()))
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        let _ = first;
        let r = match id {
            "brush.size" => self.st.run("tool.brush", json!({ "size": v })),
            "brush.hardness" => self.st.run("tool.brush", json!({ "hardness": v })),
            "brush.flow" => self.st.run("tool.brush", json!({ "flow": v })),
            "tool.mask" => self.st.run("tool.material", json!({ "maskValue": v })),
            "tool.roughness" | "tool.metallic" | "tool.height" => self.st.run("tool.material", json!({"channel": &id[5..], "value": v})),
            "layer.opacity" => self.st.run("layer.blend", json!({"channel": "all", "opacity": v / 100.0})),
            "fill.roughness" | "fill.metallic" => self.st.run("layer.fill.set", json!({"channel": &id[5..], "value": v})),
            "view.rotation" => self.st.run("display.set", json!({ "rotation": v })),
            "view.exposure" => self.st.run("display.set", json!({ "exposure": v })),
            _ => Ok(Value::Null),
        };
        r.err().unwrap_or_default()
    }

    fn down(&mut self, x: i32, y: i32, mods: u8, l: Lang) -> Option<String> {
        (self.last, self.pointer) = ((x, y), Some((x, y)));
        let pan = mods & bz_win::MOD_CTRL != 0;
        if self.flat.contains(x, y) {
            if pan || self.tool == "orbit" {
                self.grab = Some(Grab::Flat);
                return None;
            }
            if self.tool == "text" || self.tool == "colorPicker" {
                return Some(l.t("Pakai alat ini di tampilan 3D", "Use this tool in the 3D view").into());
            }
            let said = self.ready_to_paint(l);
            if let Err(e) = self.st.s.begin_stroke_uv(self.to_uv(x, y), 1.0) {
                return Some(e.to_string());
            }
            self.grab = Some(Grab::PaintFlat);
            return said;
        }
        if !self.model.contains(x, y) {
            return None;
        }
        if pan {
            self.grab = Some(Grab::Pan(x, y));
            return None;
        }
        let (at, view) = (self.on_model(x, y), self.viewport());
        let hit = self.st.s.pick(at, view);
        let Some(hit) = hit.filter(|_| self.tool != "orbit") else {
            self.grab = Some(Grab::Orbit(x, y));
            return None;
        };
        if self.tool == "text" {
            return Some(self.place_text(x, y, l));
        }
        if self.tool == "colorPicker" {
            let r = self.st.s.color_pick(at, view);
            self.set_tool("paint");
            return Some(match r {
                Ok(c) => format!("{} {}", l.t("Warna", "Color"), c.get(&Channel::BaseColor).map_or(String::new(), |c| hex(rgb8(*c)))),
                Err(e) => e.to_string(),
            });
        }
        if self.tool == "clone" && self.st.s.tool.clone_source.is_none() {
            let r = self.st.run("tool.cloneSource", json!({"x": at.x, "y": at.y, "viewport": [view.x, view.y]}));
            return Some(Self::done(r, l, l.t("Sumber dipilih; sekarang lukis di tempat lain", "Source set; now paint elsewhere").into()));
        }
        // the brush works on the texture set under it
        if let Some(ts) = self.st.s.texture_set_of_material(hit.material).filter(|ts| *ts != self.st.s.ts()) {
            let _ = self.st.run("textureSet.select", json!({ "ts": ts }));
        }
        let said = self.ready_to_paint(l);
        match self.st.s.begin_stroke(at, view, 1.0) {
            Ok(_) => {
                self.grab = Some(Grab::Paint);
                said
            }
            Err(e) => Some(e.to_string()),
        }
    }

    fn drag(&mut self, x: i32, y: i32, _mods: u8) -> bool {
        if (x, y) == self.last {
            return false;
        }
        let from = std::mem::replace(&mut self.last, (x, y));
        self.pointer = Some((x, y));
        match &mut self.grab {
            Some(Grab::Orbit(x0, y0)) => {
                let (dx, dy) = ((x - *x0) as f32, (y - *y0) as f32);
                (*x0, *y0) = (x, y);
                self.st.s.camera.orbit(dx * 0.008, dy * 0.008);
            }
            Some(Grab::Pan(x0, y0)) => {
                let h = self.model.h.max(1) as f32;
                let (dx, dy) = ((x - *x0) as f32 / h, (y - *y0) as f32 / h);
                (*x0, *y0) = (x, y);
                self.st.s.camera.pan(dx, dy);
            }
            Some(Grab::Flat) => {
                let (_, _, w, h) = self.page_rect();
                self.at.0 -= (x - from.0) as f64 / w;
                self.at.1 -= (y - from.1) as f64 / h;
            }
            Some(Grab::Paint) => {
                let at = self.on_model(x, y);
                self.st.s.continue_stroke(at, 1.0);
                self.st.work(20.0);
            }
            Some(Grab::PaintFlat) => {
                let at = self.to_uv(x, y);
                self.st.s.continue_stroke_uv(at, 1.0);
                self.st.work(20.0);
            }
            None => return false,
        }
        true
    }

    fn up(&mut self) {
        if matches!(self.grab.take(), Some(Grab::Paint | Grab::PaintFlat)) {
            let t = bz_win::now_ms();
            match self.st.s.end_stroke() {
                Ok(()) => self.news = Some(format!("STROKE done in {} ms", bz_win::now_ms() - t)),
                Err(e) => self.news = Some(format!("STROKE {e}")),
            }
            self.count();
        }
    }

    fn hover(&mut self, x: i32, y: i32) -> bool {
        self.last = (x, y);
        let old = self.pointer.replace((x, y));
        let inside = |p: (i32, i32)| self.model.contains(p.0, p.1) || self.flat.contains(p.0, p.1);
        old != self.pointer && (inside((x, y)) || old.is_some_and(inside)) && self.tool != "orbit"
    }

    fn wheel(&mut self, dy: i32) {
        let k = if dy > 0 { 1.15 } else { 1.0 / 1.15 };
        if self.flat.contains(self.last.0, self.last.1) {
            self.zoom = (self.zoom * k).clamp(0.5, 24.0);
        } else {
            self.st.s.camera.zoom(k.ln() as f32);
        }
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        let c = char::from_u32(key)?;
        if self.tool == "text" {
            match c {
                '\u{8}' | '\u{7f}' => drop(self.text.pop()),
                '\u{1b}' => self.set_tool("paint"),
                c if !c.is_control() && self.text.chars().count() < 24 => self.text.push(c),
                _ => return None,
            }
            return Some(self.text.clone());
        }
        let size = self.st.s.tool.brush.size as f64 * 400.0;
        let a = match c {
            '1' => Act::Show(Show::Model),
            '2' => Act::Show(Show::Split),
            '3' => Act::Show(Show::Flat),
            'b' => Act::Tool("paint"),
            'e' => Act::Tool("eraser"),
            'g' => Act::Tool("polygonFill"),
            'i' => Act::Tool("colorPicker"),
            'r' => Act::Tool("orbit"),
            'x' => Act::Mirror("x"),
            'f' => Act::Fit,
            '+' | '=' => Act::Zoom(1.3),
            '-' => Act::Zoom(1.0 / 1.3),
            '[' | ']' => {
                let v = if c == '[' { size / 1.25 } else { size * 1.25 }.clamp(0.5, 100.0);
                self.slide("brush.size", v, true);
                return Some(format!("{} {v:.0}", l.t("Ukuran kuas", "Brush size")));
            }
            '\u{7f}' | '\u{8}' => Act::Delete,
            _ => return None,
        };
        Some(self.act(a, l))
    }

    fn tick(&mut self) -> bool {
        if self.grab.is_some() {
            return false;
        }
        if self.st.s.pending_tiles() > 0 || self.st.stale() {
            let t = bz_win::now_ms();
            let new = self.st.work(60.0);
            self.ms = bz_win::now_ms() - t;
            if self.st.s.pending_tiles() == 0 && self.todo > 0 {
                self.news = Some(format!("TEXTURES ready: {} tiles", self.todo));
                self.todo = 0;
                return true;
            }
            return new;
        }
        self.show != Show::Flat && self.st.refine()
    }

    fn busy(&self) -> bool {
        self.st.s.pending_tiles() > 0 || (self.show != Show::Flat && self.st.view.passes < crate::view::PASSES)
    }

    fn shown(&mut self, ms: u64) {
        self.ms = ms;
    }

    fn news(&mut self) -> Option<String> {
        self.news.take()
    }

    fn option(&mut self, name: &str, value: &str, l: Lang) {
        let known = |all: &[(&'static str, &'static str, &'static str)]| all.iter().find(|x| x.0 == value).map(|x| x.0);
        match name {
            "start" => drop(known(&MODELS).map(|id| self.act(Act::Start(id), l))),
            "material" => drop(MATERIALS.iter().position(|m| m.id == value).map(|i| self.act(Act::Material(i), l))),
            "tool" => drop(known(&TOOLS).map(|id| self.act(Act::Tool(id), l))),
            "view" => drop(known(&VIEWS).map(|id| self.act(Act::View(id), l))),
            "light" => drop(known(&LIGHTS).map(|id| self.act(Act::Light(id), l))),
            "show" => self.show = match value { "uv" => Show::Flat, "split" => Show::Split, _ => Show::Model },
            "section" => self.section = match value { "material" => Section::Material, "brush" => Section::Brush, "mask" => Section::Mask, "model" => Section::Scene, _ => Section::Layers },
            "plain" => self.smart = value != "1",
            "mask" => drop(known(&words::MASKS).map(|id| self.act(Act::SmartMask(id), l))),
            "set" => drop(self.act(Act::Set(value.parse().unwrap_or(0)), l)),
            "side" => drop(self.act(Act::Side(value.parse().unwrap_or(512)), l)),
            "color" => drop(self.act(Act::Color(value.parse().unwrap_or(5)), l)),
            "fill" => {
                self.act(Act::AddFill, l);
                self.section = Section::Layers;
                self.act(Act::Color(value.parse().unwrap_or(5)), l);
            }
            "camera" => {
                let v: Vec<f32> = value.split(',').filter_map(|v| v.parse().ok()).collect();
                if let [yaw, pitch, zoom] = v[..] {
                    self.st.s.camera.set_angles(yaw.to_radians(), pitch.to_radians());
                    self.st.s.viewport = Vec2::new(4.0, 3.0);
                    let _ = self.st.run("viewport.frame", json!({}));
                    self.st.s.camera.zoom(zoom);
                    self.fit = false;
                }
            }
            "text" => self.text = value.into(),
            // a curl of paint across the model, for pictures and tests
            "scribble" => {
                self.model = Rect::new(0, 0, 800, 600);
                if std::mem::take(&mut self.fit) {
                    self.st.s.viewport = self.viewport();
                    let _ = self.st.run("viewport.frame", json!({}));
                }
                self.ready_to_paint(l);
                let points: Vec<Vec2> = (0..60).map(|i| i as f32 / 59.0).map(|t| Vec2::new(300.0 + t * 200.0, 270.0 + (t * 14.0).sin() * 55.0)).collect();
                let v = self.viewport();
                if let Err(e) = self.st.s.stroke_points(&points, v) {
                    self.news = Some(e.to_string());
                }
            }
            // for tests and pictures: go on when the textures are ready
            "wait" => self.st.finish(),
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path).to_string();
        let bytes = std::fs::read(path).map_err(|e| e.to_string())?;
        self.st.load_bytes(&name, &bytes)?;
        (self.at, self.zoom, self.seams) = ((0.5, 0.5), 1.0, None);
        self.act(Act::Fit, l);
        self.tool_defaults();
        self.st.work(0.0);
        self.count();
        Ok(format!("{name}: {} {}", self.st.s.mesh.triangle_count(), l.t("segitiga", "triangles")))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.st.finish();
        match ext {
            "tcraft" => self.st.s.to_project_bytes().map_err(|e| e.to_string()),
            "glb" => self.st.s.mesh_glb_bytes().map_err(|e| e.to_string()),
            "png" => self.st.picture(1200, 900),
            _ => Err(format!(".{ext}?")),
        }
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}
