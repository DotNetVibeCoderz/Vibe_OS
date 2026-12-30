//! VectorCraft UI powered by `craft-bz-ui` (5-Tab Office Ribbon + Phone/Tablet/Desktop/TV chrome) over the
//! live `vectorcraft-render` canvas: selection with anchors and handles, the Bézier pen, Pathfinder,
//! path operations, gradients, undo/redo and a Layers + Appearance panel.

use std::collections::HashMap;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect as UiRect, RibbonBtn, RibbonColumn,
    RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, TextPainter, render_ribbon_chrome,
};
use craft_geom::kurbo::ParamCurveNearest;
use craft_geom::{Affine, PathData, Point, Rect, Shape as _, shapes};
use craft_pathops::{Join, PathfinderOp};
use fontdue::{Font, FontSettings};
use vectorcraft_color::{Color, GradientKind, Paint};
use vectorcraft_doc::{Document, Effect, Node, NodeId, NodeKind};
use vectorcraft_render::Renderer;

use crate::bz_win::{KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_UP};
use crate::i18n::Lang;
use crate::project::{self, Art, ArtIds, hex};

const FONT_REG: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-Regular.ttf");
const FONT_BOLD: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-SemiBold.ttf");
const FONT_MONO: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/JetBrainsMono-Regular.ttf");
const SHADOW: &str = "stylize.dropShadow";
const UNDO_LIMIT: usize = 40;

struct FontPair {
    regular: Font,
    bold: Font,
    mono: Font,
    cache: HashMap<(u8, u16, char), (fontdue::Metrics, Vec<u8>)>,
}

impl FontPair {
    fn new() -> Self {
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

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Focus {
    All,
    Poster,
    Lab,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Shape {
    Rect,
    Ellipse,
    Polygon,
    Star,
    Spiral,
    Text,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PathCmd {
    Offset,
    OutlineStroke,
    Simplify,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ExportKind {
    Svg,
    Pdf,
    Png,
}

#[derive(Clone, Debug, PartialEq)]
pub enum Action {
    ToggleDrawer,
    CloseDrawer,
    ToggleTheme,
    ToggleLang,
    CycleDevice,
    SetDevice(DeviceOverride),
    ResetDoc,
    Export(ExportKind),
    Undo,
    Redo,
    Select(NodeId),
    SelectNext,
    SelectPair,
    ToggleLayer(NodeId),
    Recolor(usize),
    Gradient(GradientKind),
    StrokeDelta(f64),
    OpacityDelta(f32),
    ToggleShadow,
    Insert(Shape),
    TogglePen,
    FinishPen,
    Duplicate,
    Rotate,
    Delete,
    Pathfind(PathfinderOp),
    Path(PathCmd),
    Focus(Focus),
    ZoomIn,
    ZoomOut,
    ZoomReset,
    ToggleOutline,
}

pub const SWATCHES: &[(&str, u32)] = &[("Amber", 0xF59E0B), ("Rose", 0xEC4899), ("Teal", 0x0F766E), ("Indigo", 0x4F46E5), ("Leaf", 0x22A559)];

#[derive(Clone)]
struct Snapshot {
    doc: Document,
    sel: Vec<NodeId>,
}

/// What a drag with the left button is doing.
#[derive(Clone, Copy)]
enum Drag {
    /// Moving the selection. `from`: the document point under the pointer; `saved`: the undo step exists.
    Move { from: Point, saved: bool },
    /// Moving the view.
    Pan { x: i32, y: i32 },
}

pub struct VectorCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub doc: Document,
    pub ids: ArtIds,
    pub sel: Vec<NodeId>,
    pub focus: Focus,
    pub zoom_pct: i32,
    pub outline: bool,
    pub pen: Option<Vec<Point>>,
    pub inserted: usize,
    pub ribbon: RibbonState,
    pub status_msg: String,
    /// The demo artwork is open (not a file the user opened).
    demo: bool,
    undo: Vec<Snapshot>,
    redo: Vec<Snapshot>,
    renderer: Renderer,
    dirty: bool,
    canvas: Vec<u8>,
    canvas_key: (i32, i32, i32, i32, i32),
    view_origin: (f64, f64),
    view_scale: f64,
    /// Where the user put the middle of the view; `None` = the focused artboards (or, zoomed in, the selection).
    view_center: Option<Point>,
    drag: Option<Drag>,
    canvas_rect: UiRect,
    fonts: FontPair,
    ribbon_hits: Vec<(UiRect, RibbonHit<Action>)>,
    hits: Vec<(UiRect, Action)>,
}

impl VectorCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        let (doc, ids) = project::build_art(!lang.is_en());
        let sel = vec![ids.shape_b];
        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark,
            doc,
            ids,
            sel,
            focus: Focus::All,
            zoom_pct: 100,
            outline: false,
            pen: None,
            inserted: 0,
            ribbon: RibbonState::default(),
            status_msg: lang.t("Siap — Pena Bézier + Pathfinder + SVG/PDF", "Ready — Bézier Pen + Pathfinder + SVG/PDF").into(),
            demo: true,
            undo: Vec::new(),
            redo: Vec::new(),
            renderer: Renderer::new(),
            dirty: true,
            canvas: Vec::new(),
            canvas_key: (0, 0, 0, 0, 0),
            view_origin: (0.0, 0.0),
            view_scale: 1.0,
            view_center: None,
            drag: None,
            canvas_rect: UiRect::new(0, 0, 1, 1),
            fonts: FontPair::new(),
            ribbon_hits: Vec::with_capacity(64),
            hits: Vec::with_capacity(64),
        }
    }

    pub fn device_class(&self) -> DeviceClass {
        self.ribbon.device_override.resolve(self.width, self.height)
    }

    pub fn drawer_open(&self) -> bool {
        self.ribbon.drawer_open
    }

    pub fn set_device_override(&mut self, ov: DeviceOverride) {
        self.ribbon.device_override = ov;
        self.ribbon.drawer_open = false;
    }

    pub fn set_ribbon_tab(&mut self, tab: usize) {
        self.ribbon.active_tab = tab.min(4);
        self.ribbon.phone_page = 0;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        if w > 0 && h > 0 {
            self.width = w;
            self.height = h;
            self.framebuffer.resize((w as usize) * (h as usize) * 4, 0);
        }
    }

    /// Objects in the document, layers not counted.
    pub fn object_count(&self) -> usize {
        let mut n = 0;
        for layer in &self.doc.layers {
            layer.walk(&mut |x| n += usize::from(!x.is_layer()));
        }
        n
    }

    /// Open an SVG or PDF file in place of the demo artwork.
    pub fn open_file(&mut self, path: &str) -> Result<usize, String> {
        let bytes = std::fs::read(path).map_err(|e| format!("{path}: {e}"))?;
        let doc = project::open_bytes(path, &bytes)?;
        self.snapshot();
        self.doc = doc;
        self.demo = false;
        self.sel.clear();
        self.focus = Focus::All;
        self.auto_view();
        self.status_msg = format!("{}: {path}", self.lang.t("Dibuka", "Opened"));
        Ok(self.object_count())
    }

    /// The artboards the view shows and the export commands write.
    pub fn target_boards(&self) -> Vec<usize> {
        let n = self.doc.artboards.len();
        match self.focus {
            Focus::Poster if n > 0 => vec![0],
            Focus::Lab if n > 1 => vec![1],
            _ => (0..n).collect(),
        }
    }

    fn focus_bounds(&self) -> Rect {
        let boards = self.target_boards();
        boards.iter().filter_map(|&i| self.doc.artboards.get(i)).map(|b| b.rect).reduce(|a, b| a.union(b)).unwrap_or(project::POSTER)
    }

    fn snapshot(&mut self) {
        if self.undo.len() >= UNDO_LIMIT {
            self.undo.remove(0);
        }
        self.undo.push(Snapshot { doc: self.doc.clone(), sel: self.sel.clone() });
        self.redo.clear();
    }

    fn step(&mut self, back: bool) {
        let from = if back { &mut self.undo } else { &mut self.redo };
        let Some(s) = from.pop() else {
            self.status_msg = self.lang.t("Tidak ada langkah lagi", "Nothing more to step through").into();
            return;
        };
        let now = Snapshot { doc: std::mem::replace(&mut self.doc, s.doc), sel: std::mem::replace(&mut self.sel, s.sel) };
        if back { self.redo.push(now) } else { self.undo.push(now) }
        self.dirty = true;
        self.status_msg = format!("{} ({} / {})", if back { "Undo" } else { "Redo" }, self.undo.len(), self.redo.len());
    }

    /// Unlocked objects on visible layers, back to front.
    fn selectable(&self) -> Vec<NodeId> {
        let mut out = Vec::new();
        for layer in self.doc.layers.iter().filter(|l| l.visible && !l.locked) {
            for n in layer.children().into_iter().flatten() {
                if n.visible && !n.locked {
                    out.push(n.id);
                }
            }
        }
        out
    }

    fn first(&self) -> Option<&Node> {
        self.sel.first().and_then(|&id| self.doc.node(id))
    }

    fn layer_of(&self, id: NodeId) -> Option<NodeId> {
        self.doc.layers.iter().find(|l| {
            let mut hit = false;
            l.walk(&mut |n| hit |= n.id == id);
            hit
        }).map(|l| l.id)
    }

    /// The layer new objects go to: the selection's, else the lab, else the top one.
    fn target_layer(&self) -> Option<NodeId> {
        self.sel.first().and_then(|&id| self.layer_of(id)).or_else(|| self.doc.node(self.ids.lab_layer).map(|n| n.id)).or_else(|| self.doc.default_layer())
    }

    /// Edit every selected object as one undo step. Nothing selected: says so.
    fn edit_selection(&mut self, f: impl Fn(&mut Node)) -> bool {
        if self.sel.is_empty() {
            self.status_msg = self.lang.t("Pilih objek dulu", "Select an object first").into();
            return false;
        }
        self.snapshot();
        for id in self.sel.clone() {
            if let Some(n) = self.doc.node_mut(id) {
                f(n);
            }
        }
        self.dirty = true;
        true
    }

    fn reset_doc(&mut self) {
        let (doc, ids) = project::build_art(!self.lang.is_en());
        self.doc = doc;
        self.ids = ids;
        self.sel = vec![self.ids.shape_b];
        self.demo = true;
        self.pen = None;
        self.inserted = 0;
        self.undo.clear();
        self.redo.clear();
        self.auto_view();
    }

    pub fn apply_action(&mut self, action: Action) {
        let l = self.lang;
        match action {
            Action::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
            Action::CloseDrawer => self.ribbon.drawer_open = false,
            Action::ToggleTheme => self.dark = !self.dark,
            Action::ToggleLang => {
                self.lang = self.lang.toggle();
                // The demo's own texts follow the language until the user has edited it.
                if self.demo && self.undo.is_empty() && self.redo.is_empty() {
                    self.reset_doc();
                }
                self.status_msg = self.lang.t("Bahasa: Indonesia", "Language: English").into();
            }
            Action::CycleDevice => {
                self.ribbon.device_override = self.ribbon.device_override.cycle();
                self.ribbon.drawer_open = false;
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::ResetDoc => {
                self.reset_doc();
                self.status_msg = l.t("Dokumen direset", "Document reset").into();
            }
            Action::Export(kind) => {
                let ext = match kind {
                    ExportKind::Svg => "svg",
                    ExportKind::Pdf => "pdf",
                    ExportKind::Png => "png",
                };
                let done = self.export_bytes(ext).and_then(|b| Ok((b.len(), craft_bz_ui::save_document("VECTOR", ext, &b)?)));
                self.status_msg = match done {
                    Ok((n, path)) => format!("{} OK: {} KB -> {path}", ext.to_uppercase(), n.div_ceil(1024)),
                    Err(e) => format!("{} Error: {e}", ext.to_uppercase()),
                };
            }
            Action::Undo => self.step(true),
            Action::Redo => self.step(false),
            Action::Select(id) => {
                self.sel = vec![id];
                let name = self.first().map(node_name).unwrap_or_else(|| "-".into());
                self.status_msg = format!("{}: {name}", l.t("Pilih", "Select"));
            }
            Action::SelectNext => {
                let list = self.selectable();
                if !list.is_empty() {
                    let pos = self.sel.first().and_then(|s| list.iter().position(|x| x == s)).map_or(0, |p| (p + 1) % list.len());
                    self.auto_view();
                    self.apply_action(Action::Select(list[pos]));
                }
            }
            Action::SelectPair => {
                self.sel = [self.ids.shape_a, self.ids.shape_b].into_iter().filter(|&id| self.doc.node(id).is_some()).collect();
                self.status_msg = format!("{}: {}", l.t("Terpilih", "Selected"), self.sel.len());
            }
            Action::ToggleLayer(id) => {
                self.snapshot();
                if let Some(n) = self.doc.node_mut(id) {
                    n.visible = !n.visible;
                    self.status_msg = format!("{}: {}", node_name(n), if n.visible { "ON" } else { "OFF" });
                }
                self.dirty = true;
            }
            Action::Recolor(i) => {
                let (name, rgb) = SWATCHES[i % SWATCHES.len()];
                if self.edit_selection(|n| set_paint(n, Paint::solid(hex(rgb)))) {
                    self.status_msg = format!("{}: {name} #{rgb:06X}", l.t("Isian", "Fill"));
                }
            }
            Action::Gradient(kind) => {
                let (a, b) = (hex(0xFDE68A), hex(0xBE185D));
                if self.edit_selection(|n| {
                    if let Some(r) = project::bounds(n) {
                        set_paint(n, project::fitted_gradient(kind, r, a, b));
                    }
                }) {
                    self.status_msg = format!("{}: {kind:?}", l.t("Gradasi", "Gradient"));
                }
            }
            Action::StrokeDelta(d) => {
                if self.edit_selection(|n| {
                    let mut a = (*n.appearance).clone();
                    if a.stroke_width() == 0.0 {
                        a.set_stroke(Paint::solid(hex(0x2B1B12)));
                        if let Some(s) = a.stroke_mut() {
                            s.width = 0.0;
                        }
                    }
                    if let Some(s) = a.stroke_mut() {
                        s.width = (s.width + d).clamp(0.0, 60.0);
                    }
                    n.appearance = a.into();
                }) {
                    let w = self.first().map_or(0.0, |n| n.appearance.stroke_width());
                    self.status_msg = format!("{}: {w:.1} pt", l.t("Tebal garis", "Stroke weight"));
                }
            }
            Action::OpacityDelta(d) => {
                if self.edit_selection(|n| n.opacity = (n.opacity + d).clamp(0.1, 1.0)) {
                    let o = self.first().map_or(1.0, |n| n.opacity);
                    self.status_msg = format!("{}: {:.0}%", l.t("Opasitas", "Opacity"), o * 100.0);
                }
            }
            Action::ToggleShadow => {
                if self.edit_selection(|n| {
                    let mut a = (*n.appearance).clone();
                    if let Some(i) = a.effects.iter().position(|e| e.id == SHADOW) {
                        a.effects.remove(i);
                    } else {
                        a.effects.push(Effect { id: SHADOW.into(), params: serde_json::json!({ "x": 5, "y": 6, "blur": 4, "opacity": 45 }), visible: true });
                    }
                    n.appearance = a.into();
                }) {
                    self.status_msg = format!("{}: {}", l.t("Bayangan", "Drop shadow"), if self.has_shadow() { "ON" } else { "OFF" });
                }
            }
            Action::Insert(shape) => self.insert_shape(shape),
            Action::TogglePen => {
                if self.pen.is_some() {
                    self.finish_pen(false);
                } else {
                    self.pen = Some(Vec::new());
                    self.status_msg = l.t("Pena: klik titik, Enter = selesai, Esc = batal", "Pen: click points, Enter = finish, Esc = cancel").into();
                }
            }
            Action::FinishPen => self.finish_pen(false),
            Action::Duplicate => self.duplicate(),
            Action::Rotate => {
                if let Some(c) = self.selection_bounds().map(|b| b.center()) {
                    if self.edit_selection(|n| n.transform(Affine::rotate_about(15f64.to_radians(), c), false)) {
                        self.status_msg = l.t("Putar 15°", "Rotated 15°").into();
                    }
                }
            }
            Action::Delete => {
                if self.sel.is_empty() {
                    return;
                }
                self.snapshot();
                let n = self.sel.len();
                for id in std::mem::take(&mut self.sel) {
                    let _ = self.doc.remove(id);
                }
                self.dirty = true;
                self.status_msg = format!("{}: {n}", l.t("Dihapus", "Deleted"));
            }
            Action::Pathfind(op) => self.pathfind(op),
            Action::Path(cmd) => self.path_command(cmd),
            Action::Focus(f) => {
                self.focus = f;
                self.auto_view();
            }
            Action::ZoomIn => self.zoom_pct = (self.zoom_pct + 15).min(400),
            Action::ZoomOut => self.zoom_pct = (self.zoom_pct - 15).max(40),
            Action::ZoomReset => {
                self.zoom_pct = 100;
                self.auto_view();
            }
            Action::ToggleOutline => self.outline = !self.outline,
        }
    }

    pub fn has_shadow(&self) -> bool {
        self.first().is_some_and(|n| n.appearance.effects.iter().any(|e| e.id == SHADOW))
    }

    fn insert_shape(&mut self, shape: Shape) {
        let Some(layer) = self.target_layer() else { return };
        self.snapshot();
        // New objects go to the middle of the view, each a little further along.
        let i = self.inserted;
        let c = self.focus_bounds().center() + craft_geom::Vec2::new((i % 5) as f64 * 34.0 - 68.0, ((i / 5) % 5) as f64 * 34.0 - 40.0);
        let (_, rgb) = SWATCHES[i % SWATCHES.len()];
        let fill = Paint::solid(hex(rgb));
        let edge = Paint::solid(hex(0x2B1B12));
        let mut art = Art { doc: &mut self.doc, layer };
        let l = self.lang;
        let id = match shape {
            Shape::Rect => art.path(l.t("Persegi", "Rectangle"), shapes::rounded_rectangle(Rect::from_center_size(c, (96.0, 72.0)), 12.0), fill, edge, 2.0),
            Shape::Ellipse => art.path(l.t("Elips", "Ellipse"), shapes::ellipse(Rect::from_center_size(c, (92.0, 76.0))), fill, edge, 2.0),
            Shape::Polygon => art.path(l.t("Poligon", "Polygon"), shapes::polygon(c, 46.0, 6, 0.0), fill, edge, 2.0),
            Shape::Star => art.path(l.t("Bintang", "Star"), shapes::star(c, 50.0, 23.0, 5, 0.0), fill, edge, 2.0),
            Shape::Spiral => art.path("Spiral", shapes::spiral(c, 48.0, 82.0, 12, true), Paint::None, fill, 5.0),
            Shape::Text => art.text(l.t("Teks", "Text"), "Vektor", c.x - 60.0, c.y, 40.0, true, rgb, 0.0),
        };
        self.inserted += 1;
        self.sel = vec![id];
        self.dirty = true;
        self.status_msg = format!("{}: {shape:?}", l.t("Sisip", "Insert"));
    }

    fn duplicate(&mut self) {
        if self.sel.is_empty() {
            return;
        }
        self.snapshot();
        let mut out = Vec::new();
        for id in self.sel.clone() {
            let (Some(layer), Some(n)) = (self.layer_of(id), self.doc.node(id)) else { continue };
            // Containers hold objects with ids of their own; only single objects are copied.
            if n.children().is_some() {
                continue;
            }
            let mut copy = n.clone();
            copy.id = self.doc.alloc_id();
            copy.transform(Affine::translate((18.0, 18.0)), false);
            out.push(Art { doc: &mut self.doc, layer }.push(copy));
        }
        if !out.is_empty() {
            self.sel = out;
        }
        self.dirty = true;
        self.status_msg = format!("{}: {}", self.lang.t("Duplikat", "Duplicated"), self.sel.len());
    }

    /// Combine the selected paths (or the lab's A and B) with a Pathfinder operation.
    fn pathfind(&mut self, op: PathfinderOp) {
        let l = self.lang;
        let mut picked: Vec<NodeId> = self.selectable().into_iter().filter(|id| self.sel.contains(id)).collect();
        picked.retain(|&id| self.doc.node(id).is_some_and(|n| n.path_data().is_some()));
        if picked.len() < 2 {
            picked = [self.ids.shape_a, self.ids.shape_b].into_iter().filter(|&id| self.demo && self.doc.node(id).is_some()).collect();
        }
        if picked.len() < 2 {
            self.status_msg = l.t("Pathfinder perlu 2 bentuk (Undo untuk mengulang)", "Pathfinder needs 2 shapes (Undo to retry)").into();
            return;
        }
        let paths: Vec<PathData> = picked.iter().filter_map(|&id| self.doc.node(id)?.path_data().cloned()).collect();
        // As in Illustrator, Minus Front keeps the back object's look; the others keep the front one's.
        let keep = if op == PathfinderOp::MinusFront { picked[0] } else { picked[picked.len() - 1] };
        let (Some(look), Some(layer)) = (self.doc.node(keep).map(|n| (*n.appearance).clone()), self.layer_of(keep)) else { return };
        let out = project::combine(op, &paths);
        if out.is_empty() {
            self.status_msg = l.t("Hasil kosong: bentuk tidak bertumpuk", "Empty result: the shapes do not overlap").into();
            return;
        }
        self.snapshot();
        for id in &picked {
            let _ = self.doc.remove(*id);
        }
        let mut made = Vec::new();
        for p in out {
            let id = self.doc.alloc_id();
            let mut n = Node::path(id, p, look.clone());
            n.name = Some(format!("{op:?}"));
            made.push(Art { doc: &mut self.doc, layer }.push(n));
        }
        self.status_msg = format!("Pathfinder {op:?}: {} -> {}", picked.len(), made.len());
        self.sel = made;
        self.dirty = true;
    }

    fn path_command(&mut self, cmd: PathCmd) {
        let l = self.lang;
        let Some((id, path, look)) = self.first().and_then(|n| Some((n.id, n.path_data()?.clone(), (*n.appearance).clone()))) else {
            self.status_msg = l.t("Pilih sebuah lintasan dulu", "Select a path first").into();
            return;
        };
        let before = path.anchor_count();
        let mut new_look = look.clone();
        let out = match cmd {
            PathCmd::Offset => craft_pathops::offset_path(&path, 6.0, Join::Round, 4.0),
            PathCmd::OutlineStroke => {
                let Some(s) = look.stroke().filter(|s| s.width > 0.0 && !s.paint.is_none()) else {
                    self.status_msg = l.t("Objek ini tidak punya garis", "This object has no stroke").into();
                    return;
                };
                new_look = vectorcraft_doc::appearance::Appearance::basic(s.paint.clone(), Paint::None, 0.0);
                craft_pathops::outline_stroke(&path, s.width, craft_pathops::Cap::Round, Join::Round, 4.0)
            }
            PathCmd::Simplify => craft_pathops::simplify(&path, 1.5),
        };
        if out.is_empty() {
            self.status_msg = l.t("Operasi tidak menghasilkan lintasan", "The operation made no path").into();
            return;
        }
        self.snapshot();
        let after = out.anchor_count();
        if let Some(n) = self.doc.node_mut(id) {
            if let Some(p) = n.path_data_mut() {
                *p = out;
            }
            n.appearance = new_look.into();
        }
        self.dirty = true;
        self.status_msg = format!("{cmd:?}: {before} -> {after} {}", l.t("titik", "anchors"));
    }

    fn finish_pen(&mut self, closed: bool) {
        let Some(pts) = self.pen.take() else { return };
        if pts.len() < 2 {
            self.status_msg = self.lang.t("Pena dibatalkan", "Pen cancelled").into();
            return;
        }
        let Some(layer) = self.target_layer() else { return };
        self.snapshot();
        let path = project::pen_path(&pts, closed);
        let mut art = Art { doc: &mut self.doc, layer };
        let name = self.lang.t("Kurva pena", "Pen curve");
        let id = if closed {
            art.path(name, path, Paint::solid(hex(0xF59E0B)), Paint::solid(hex(0x2B1B12)), 2.0)
        } else {
            art.stroke(name, path, 0xBE185D, 6.0, false)
        };
        self.sel = vec![id];
        self.dirty = true;
        self.status_msg = format!("{}: {} {}", self.lang.t("Kurva Bézier", "Bézier curve"), pts.len(), self.lang.t("titik", "anchors"));
    }

    /// Add a pen point at document point `p`; near the first point it closes the path.
    pub fn pen_click(&mut self, p: Point) {
        let near = 9.0 / self.view_scale.max(0.01);
        let Some(pts) = self.pen.as_mut() else { return };
        if pts.len() > 2 && pts[0].distance(p) < near {
            self.finish_pen(true);
            return;
        }
        pts.push(p);
    }

    pub fn selection_bounds(&self) -> Option<Rect> {
        self.sel.iter().filter_map(|&id| project::bounds(self.doc.node(id)?)).reduce(|a, b| a.union(b))
    }

    fn nudge(&mut self, dx: f64, dy: f64) {
        if self.edit_selection(|n| n.transform(Affine::translate((dx, dy)), false)) {
            if let Some(b) = self.selection_bounds() {
                self.status_msg = format!("X {:.0}  Y {:.0}", b.x0, b.y0);
            }
        }
    }

    /// The front-most unlocked object at document point `p`.
    pub fn hit_test(&self, p: Point) -> Option<NodeId> {
        let tol = 4.0 / self.view_scale.max(0.01);
        self.selectable().into_iter().rev().find(|&id| {
            let Some(n) = self.doc.node(id) else { return false };
            let Some(path) = n.path_data() else { return project::bounds(n).is_some_and(|b| b.contains(p)) };
            let reach = tol + n.appearance.stroke_width() / 2.0;
            if !n.geometric_bounds().is_some_and(|b| b.inflate(reach, reach).contains(p)) {
                return false;
            }
            let bp = path.to_bezpath();
            (!n.appearance.fill_paint().is_none() && bp.winding(p) != 0) || bp.segments().any(|s| s.nearest(p, 0.1).distance_sq <= reach * reach)
        })
    }

    /// The document point at window position `x`, `y`.
    pub fn to_doc(&self, x: i32, y: i32) -> Point {
        Point::new(
            self.view_origin.0 + (x - self.canvas_rect.x) as f64 / self.view_scale,
            self.view_origin.1 + (y - self.canvas_rect.y) as f64 / self.view_scale,
        )
    }

    pub fn on_canvas(&self, x: i32, y: i32) -> bool {
        self.canvas_rect.contains(x, y)
    }

    /// Let the view choose its own middle again.
    fn auto_view(&mut self) {
        self.view_center = None;
        self.dirty = true;
    }

    /// Hold the view where it is, so that it does not follow a selection that moves.
    fn hold_view(&mut self) {
        let r = self.canvas_rect;
        self.view_center = Some(self.to_doc(r.x, r.y) + craft_geom::Vec2::new(r.w as f64 / 2.0, r.h as f64 / 2.0) / self.view_scale);
    }

    /// The pointer moved with the left button held. Returns true when there is something new to show.
    pub fn handle_drag(&mut self, x: i32, y: i32) -> bool {
        match self.drag {
            Some(Drag::Move { from, saved }) => {
                let to = self.to_doc(x, y);
                let d = to - from;
                // a click with an unsteady hand moves nothing
                if d.hypot() * self.view_scale < if saved { 0.5 } else { 4.0 } {
                    return false;
                }
                if !saved {
                    self.hold_view();
                    self.snapshot();
                }
                for id in self.sel.clone() {
                    if let Some(n) = self.doc.node_mut(id) {
                        n.transform(Affine::translate(d), false);
                    }
                }
                self.drag = Some(Drag::Move { from: to, saved: true });
                self.dirty = true;
                if let Some(b) = self.selection_bounds() {
                    self.status_msg = format!("X {:.0}  Y {:.0}", b.x0, b.y0);
                }
                true
            }
            Some(Drag::Pan { x: x0, y: y0 }) if (x, y) != (x0, y0) => {
                self.hold_view();
                let d = craft_geom::Vec2::new((x0 - x) as f64, (y0 - y) as f64) / self.view_scale;
                self.view_center = self.view_center.map(|c| c + d);
                self.drag = Some(Drag::Pan { x, y });
                self.dirty = true;
                true
            }
            _ => false,
        }
    }

    pub fn end_drag(&mut self) {
        self.drag = None;
    }

    /// The left button went down. `add` (Shift): add the object to the selection, or take it out.
    pub fn press(&mut self, x: i32, y: i32, add: bool) {
        self.drag = None;
        for (rect, hit) in self.ribbon_hits.clone().into_iter().rev() {
            if rect.contains(x, y) {
                match hit {
                    RibbonHit::SelectTab(t) => {
                        self.ribbon.active_tab = t;
                        self.ribbon.phone_page = 0;
                    }
                    RibbonHit::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
                    RibbonHit::CyclePhonePage => self.ribbon.phone_page = self.ribbon.phone_page.wrapping_add(1),
                    RibbonHit::AppAction(a) => self.apply_action(a),
                }
                return;
            }
        }
        for (rect, act) in self.hits.clone().into_iter().rev() {
            if rect.contains(x, y) {
                self.apply_action(act);
                return;
            }
        }
        if self.ribbon.drawer_open {
            self.ribbon.drawer_open = false;
            return;
        }
        if self.canvas_rect.contains(x, y) {
            let p = self.to_doc(x, y);
            if self.pen.is_some() {
                self.pen_click(p);
            } else if let Some(id) = self.hit_test(p) {
                // dragging one of several selected objects moves them all
                match self.sel.iter().position(|&s| s == id) {
                    Some(i) if add => {
                        self.sel.remove(i);
                    }
                    None if add => self.sel.push(id),
                    Some(_) => {}
                    None => {
                        self.hold_view();
                        self.apply_action(Action::Select(id));
                    }
                }
                self.drag = Some(Drag::Move { from: p, saved: false });
            } else {
                self.drag = Some(Drag::Pan { x, y });
                self.sel.clear();
                self.status_msg = self.lang.t("Tidak ada seleksi", "Nothing selected").into();
            }
        }
    }

    pub fn handle_wheel(&mut self, dy: i32) {
        // positive = the wheel turned away from the user
        if dy > 0 {
            self.apply_action(Action::ZoomIn);
        } else if dy < 0 {
            self.apply_action(Action::ZoomOut);
        }
    }

    /// Handle a key press. Returns true when the app should close.
    pub fn handle_key(&mut self, key: u32) -> bool {
        match key {
            27 if self.pen.is_some() => {
                self.pen = None;
                self.status_msg = self.lang.t("Pena dibatalkan", "Pen cancelled").into();
            }
            27 | 113 => return true,
            10 | 13 => self.apply_action(Action::FinishPen),
            9 => self.apply_action(Action::SelectNext),
            8 | 127 => self.apply_action(Action::Delete),
            KEY_LEFT => self.nudge(-4.0, 0.0),
            KEY_RIGHT => self.nudge(4.0, 0.0),
            KEY_UP => self.nudge(0.0, -4.0),
            KEY_DOWN => self.nudge(0.0, 4.0),
            43 | 61 => self.apply_action(Action::ZoomIn),
            45 => self.apply_action(Action::ZoomOut),
            48 => self.apply_action(Action::ZoomReset),
            91 => self.apply_action(Action::StrokeDelta(-1.0)),
            93 => self.apply_action(Action::StrokeDelta(1.0)),
            100 => self.apply_action(Action::Duplicate),
            111 => self.apply_action(Action::ToggleOutline),
            112 => self.apply_action(Action::TogglePen),
            122 => self.apply_action(Action::Undo),
            121 => self.apply_action(Action::Redo),
            _ => {}
        }
        false
    }

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let l = self.lang;
        let dev_ov = self.ribbon.device_override;
        let group = |title: &str, columns: Vec<RibbonColumn<Action>>| RibbonGroup { title: title.into(), columns };
        let tab_file = RibbonTab {
            title: l.t("Berkas", "File").into(),
            is_file: true,
            groups: vec![
                group(l.t("Dokumen", "Document"), vec![RibbonColumn::Large(RibbonBtn::new("Reset", Icon::Reset, 60, Action::ResetDoc))]),
                group(
                    l.t("Ekspor Vektor / Citra", "Export Vector / Image"),
                    vec![
                        RibbonColumn::Large(RibbonBtn::new("SVG", Icon::Export, 56, Action::Export(ExportKind::Svg)).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new("PDF", Icon::Pdf, 56, Action::Export(ExportKind::Pdf))),
                        RibbonColumn::Large(RibbonBtn::new("PNG", Icon::Save, 56, Action::Export(ExportKind::Png))),
                    ],
                ),
            ],
        };
        let sw = |i: usize| RibbonBtn::new(SWATCHES[i].0, Icon::Spark, 66, Action::Recolor(i));
        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Riwayat", "History"),
                    vec![RibbonColumn::Stack2(RibbonBtn::new("Undo", Icon::Undo, 60, Action::Undo), Some(RibbonBtn::new("Redo", Icon::Redo, 60, Action::Redo)))],
                ),
                group(
                    l.t("Isian Warna", "Fill"),
                    vec![RibbonColumn::Stack2(sw(0), Some(sw(1))), RibbonColumn::Stack2(sw(2), Some(sw(3)))],
                ),
                group(
                    l.t("Gradasi", "Gradient"),
                    vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Linear", Icon::Paper, 64, Action::Gradient(GradientKind::Linear)),
                            Some(RibbonBtn::new("Radial", Icon::Sun, 64, Action::Gradient(GradientKind::Radial))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new("Conic", Icon::Chart, 52, Action::Gradient(GradientKind::Conic))),
                    ],
                ),
                group(
                    l.t("Garis & Efek", "Stroke & Effect"),
                    vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Garis +", "Stroke +"), Icon::ZoomIn, 72, Action::StrokeDelta(1.0)),
                            Some(RibbonBtn::new(l.t("Garis -", "Stroke -"), Icon::ZoomOut, 72, Action::StrokeDelta(-1.0))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Opas +", "Opac +"), Icon::Sun, 66, Action::OpacityDelta(0.15)),
                            Some(RibbonBtn::new(l.t("Opas -", "Opac -"), Icon::Moon, 66, Action::OpacityDelta(-0.15))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Bayangan", "Shadow"), Icon::Doc, 68, Action::ToggleShadow).active(self.has_shadow())),
                    ],
                ),
            ],
        };
        let tab_insert = RibbonTab {
            title: l.t("Sisipkan", "Insert").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Alat Pena", "Pen Tool"),
                    vec![RibbonColumn::Large(RibbonBtn::new(l.t("Pena Bézier", "Bézier Pen"), Icon::TrendingUp, 82, Action::TogglePen).accent(true).active(self.pen.is_some()))],
                ),
                group(
                    l.t("Bentuk", "Shapes"),
                    vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Persegi", "Rect"), Icon::Table, 72, Action::Insert(Shape::Rect)),
                            Some(RibbonBtn::new(l.t("Elips", "Ellipse"), Icon::Sun, 72, Action::Insert(Shape::Ellipse))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Poligon", "Polygon"), Icon::Chart, 72, Action::Insert(Shape::Polygon)),
                            Some(RibbonBtn::new(l.t("Bintang", "Star"), Icon::Spark, 72, Action::Insert(Shape::Star))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Spiral", Icon::Reset, 66, Action::Insert(Shape::Spiral)),
                            Some(RibbonBtn::new(l.t("Teks", "Text"), Icon::Doc, 66, Action::Insert(Shape::Text))),
                        ),
                    ],
                ),
                group(
                    l.t("Objek", "Object"),
                    vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Duplikat", "Duplicate"), Icon::Paper, 80, Action::Duplicate),
                            Some(RibbonBtn::new(l.t("Putar 15°", "Rotate 15°"), Icon::Redo, 80, Action::Rotate)),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Hapus", "Delete"), Icon::Line, 54, Action::Delete)),
                    ],
                ),
            ],
        };
        let pf = |label: &str, icon: Icon, op: PathfinderOp| RibbonBtn::new(label, icon, 84, Action::Pathfind(op));
        let tab_path = RibbonTab {
            title: "Pathfinder".into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Seleksi", "Selection"),
                    vec![RibbonColumn::Stack2(
                        RibbonBtn::new("A + B", Icon::Table, 72, Action::SelectPair).active(self.sel.len() > 1),
                        Some(RibbonBtn::new(l.t("Berikut", "Next"), Icon::Redo, 72, Action::SelectNext)),
                    )],
                ),
                group(
                    l.t("Mode Bentuk", "Shape Modes"),
                    vec![
                        RibbonColumn::Stack2(pf("Unite", Icon::Spark, PathfinderOp::Unite).accent(true), Some(pf("Minus Front", Icon::ZoomOut, PathfinderOp::MinusFront))),
                        RibbonColumn::Stack2(pf("Intersect", Icon::Formula, PathfinderOp::Intersect), Some(pf("Exclude", Icon::Paper, PathfinderOp::Exclude))),
                        RibbonColumn::Large(RibbonBtn::new("Divide", Icon::Table, 58, Action::Pathfind(PathfinderOp::Divide))),
                    ],
                ),
                group(
                    l.t("Lintasan", "Path"),
                    vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Offset +6", Icon::Margins, 80, Action::Path(PathCmd::Offset)),
                            Some(RibbonBtn::new(l.t("Sederhana", "Simplify"), Icon::TrendingUp, 80, Action::Path(PathCmd::Simplify))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Urai Garis", "Outline"), Icon::Line, 74, Action::Path(PathCmd::OutlineStroke))),
                    ],
                ),
            ],
        };
        let fb = |lbl: &str, f: Focus, w: i32| RibbonBtn::new(lbl, Icon::None, w, Action::Focus(f)).active(self.focus == f);
        let dev = |lbl: &str, w: i32, ov: DeviceOverride| RibbonBtn::new(lbl, Icon::None, w, Action::SetDevice(ov)).active(dev_ov == ov);
        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                group(
                    "Artboard",
                    vec![RibbonColumn::Cluster2 {
                        top: vec![fb(l.t("Semua", "All"), Focus::All, 60), fb("Poster", Focus::Poster, 60)],
                        bottom: vec![fb("Lab", Focus::Lab, 124)],
                    }],
                ),
                group(
                    l.t("Kanvas", "Canvas"),
                    vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Zoom +", Icon::ZoomIn, 64, Action::ZoomIn),
                            Some(RibbonBtn::new("Zoom -", Icon::ZoomOut, 64, Action::ZoomOut)),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Pas", "Fit"), Icon::PageLandscape, 46, Action::ZoomReset)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Kerangka", "Outline"), Icon::Line, 66, Action::ToggleOutline).active(self.outline)),
                    ],
                ),
                group(
                    l.t("Tema & Layar", "Theme & Screen"),
                    vec![
                        RibbonColumn::Large(RibbonBtn::new(
                            if self.dark { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") },
                            if self.dark { Icon::Sun } else { Icon::Moon },
                            60,
                            Action::ToggleTheme,
                        )),
                        RibbonColumn::Large(RibbonBtn::new("Panel", Icon::Sidebar, 54, Action::ToggleDrawer).active(self.ribbon.drawer_open)),
                        RibbonColumn::Cluster2 {
                            top: vec![dev("Auto", 44, DeviceOverride::Auto), dev("HP", 36, DeviceOverride::Phone), dev("TAB", 40, DeviceOverride::Tablet)],
                            bottom: vec![dev("PC", 44, DeviceOverride::Desktop), dev("TV 10ft", 80, DeviceOverride::Tv)],
                        },
                    ],
                ),
            ],
        };

        let lang_code = if l.is_en() { "EN" } else { "ID" };
        let action = |label: &str, icon: Icon, width: i32, accent: bool, action: Action| HeaderAction { label: label.into(), icon, width, accent, action };
        let right_actions = if device == DeviceClass::Phone {
            vec![
                action("SVG", Icon::Export, 52, true, Action::Export(ExportKind::Svg)),
                action(lang_code, Icon::None, 34, false, Action::ToggleLang),
                action(if self.dark { "L" } else { "D" }, Icon::None, 30, false, Action::ToggleTheme),
            ]
        } else {
            vec![
                action(dev_ov.pill_label(device), Icon::Device, 78, false, Action::CycleDevice),
                action(lang_code, Icon::None, 38, false, Action::ToggleLang),
                action(if self.dark { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") }, if self.dark { Icon::Sun } else { Icon::Moon }, 72, false, Action::ToggleTheme),
            ]
        };
        RibbonSpec {
            badge: "VC",
            app_title: "VectorCraft",
            // (a phone shows the first 15 characters)
            subtitle: format!("{} {}", self.object_count(), l.t("Objek", "Objects")),
            tabs: vec![tab_file, tab_home, tab_insert, tab_path, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Export, 24, Action::Export(ExportKind::Svg)).accent(true),
                RibbonBtn::new("U", Icon::Undo, 24, Action::Undo),
            ],
            right_actions,
        }
    }

    fn pasteboard(&self) -> [u8; 3] {
        if self.dark { [0x1A, 0x18, 0x16] } else { [0xDD, 0xD8, 0xD0] }
    }

    fn ensure_canvas(&mut self, w: i32, h: i32) {
        let key = (w, h, self.zoom_pct, self.focus as i32, self.outline as i32 * 2 + self.dark as i32);
        if !self.dirty && key == self.canvas_key && !self.canvas.is_empty() {
            return;
        }
        let b = self.focus_bounds();
        let pad = 22.0;
        let fit = ((w as f64 - pad * 2.0).max(40.0) / b.width()).min((h as f64 - pad * 2.0).max(40.0) / b.height());
        let scale = (fit * self.zoom_pct as f64 / 100.0).max(0.02);
        // Zoomed in, the view follows the selection.
        let auto = || if self.zoom_pct > 100 { self.selection_bounds().map_or(b.center(), |s| s.center()) } else { b.center() };
        let c = self.view_center.unwrap_or_else(auto);
        self.view_origin = (c.x - w as f64 / 2.0 / scale, c.y - h as f64 / 2.0 / scale);
        self.view_scale = scale;
        let view = Affine::scale(scale) * Affine::translate((-self.view_origin.0, -self.view_origin.1));
        let bg = self.pasteboard();
        self.canvas = project::render_view(&mut self.renderer, &self.doc, w as u32, h as u32, view, self.outline, bg);
        self.canvas_key = key;
        self.dirty = false;
    }

    /// The focused artboards as a file. SVG and PNG hold one artboard, PDF one page per artboard.
    fn export_bytes(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        let boards = self.target_boards();
        let first = *boards.first().ok_or("no artboard")?;
        match ext {
            "svg" => Ok(project::export_svg(&self.doc, first).into_bytes()),
            "pdf" => project::export_pdf(&self.doc, boards),
            "png" => project::export_png(&mut self.renderer, &self.doc, first, 1.5),
            other => Err(format!("unknown export type '.{other}' (use .svg, .pdf or .png)")),
        }
    }

    /// Export the focused artboards to `path`; the extension picks SVG, PDF or PNG.
    pub fn export_to_path(&mut self, path: &str) -> Result<usize, String> {
        let bytes = self.export_bytes(&path.rsplit('.').next().unwrap_or_default().to_ascii_lowercase())?;
        std::fs::write(path, &bytes).map_err(|e| format!("{path}: {e}"))?;
        Ok(bytes.len())
    }

    /// Fraction of canvas pixels that differ from the pasteboard (selftest helper).
    pub fn canvas_coverage(&mut self, w: i32, h: i32) -> f64 {
        self.ensure_canvas(w, h);
        let bg = self.pasteboard();
        let n = self.canvas.chunks_exact(4).filter(|p| p[..3] != bg).count();
        n as f64 / (w * h).max(1) as f64
    }

    /// The canvas colour at document point `p` (selftest helper).
    pub fn pixel_at(&mut self, w: i32, h: i32, p: Point) -> [u8; 3] {
        self.ensure_canvas(w, h);
        let x = ((p.x - self.view_origin.0) * self.view_scale) as i32;
        let y = ((p.y - self.view_origin.1) * self.view_scale) as i32;
        if x < 0 || y < 0 || x >= w || y >= h {
            return self.pasteboard();
        }
        let i = ((y * w + x) * 4) as usize;
        [self.canvas[i], self.canvas[i + 1], self.canvas[i + 2]]
    }

    pub fn render_frame(&mut self) {
        let w = self.width as i32;
        let h = self.height as i32;
        let device = self.device_class();
        let metrics = device.metrics();
        let pal = CraftPalette::vector(self.dark);
        let scale = device.font_scale();

        self.hits.clear();
        let spec = self.build_ribbon_spec(device);
        let mut raw = std::mem::take(&mut self.framebuffer);
        let mut fb = FrameBuf::new(&mut raw, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);

        let layout = render_ribbon_chrome(&mut fb, &mut self.fonts, pal, &self.ribbon, &spec);
        self.ribbon_hits = layout.hits;

        let body_y = metrics.chrome_h();
        let body_h = (h - body_y - metrics.status_h).max(60);
        let side_w = if metrics.sidebar_docked { metrics.sidebar_w + 30 } else { 0 };
        let vp = UiRect::new(0, body_y, (w - side_w).max(60), body_h);
        self.draw_canvas(&mut fb, vp, &pal, scale);

        if metrics.sidebar_docked {
            let sr = UiRect::new(w - side_w, body_y, side_w, body_h);
            self.draw_sidebar(&mut fb, sr, &pal, scale);
        } else if self.ribbon.drawer_open {
            fb.fill_rect_alpha(0, body_y, w, body_h, [4, 7, 14], 150);
            let dw = (metrics.sidebar_w + 24).min(w - 32);
            self.hits.push((UiRect::new(0, body_y, (w - dw).max(1), body_h), Action::CloseDrawer));
            let sr = UiRect::new(w - dw, body_y, dw, body_h);
            self.draw_sidebar(&mut fb, sr, &pal, scale);
        }

        let sy = h - metrics.status_h;
        fb.fill_rect(0, sy, w, metrics.status_h, pal.bar);
        fb.fill_rect(0, sy, w, 1, pal.border);
        let left_status = format!("{} {}  |  {}", self.object_count(), self.lang.t("objek", "objects"), self.status_msg);
        let right_status = format!("{}% | {} | Vello CPU", self.zoom_pct, device.code());
        let rw_txt = self.fonts.measure_width(2, &right_status, 10.0 * scale);
        let left_w = if w > 480 { w - rw_txt - 26 } else { w - 20 };
        self.fonts.draw_text(&mut fb, 0, &left_status, 10.5 * scale, 10, sy + 6, left_w.max(60), 16, pal.muted);
        if w > 480 {
            self.fonts.draw_text(&mut fb, 2, &right_status, 10.0 * scale, w - rw_txt - 10, sy + 6, rw_txt + 6, 16, pal.accent);
        }
        self.framebuffer = raw;
    }

    pub fn to_screen(&self, p: Point) -> (i32, i32) {
        (
            self.canvas_rect.x + ((p.x - self.view_origin.0) * self.view_scale).round() as i32,
            self.canvas_rect.y + ((p.y - self.view_origin.1) * self.view_scale).round() as i32,
        )
    }

    fn draw_canvas(&mut self, fb: &mut FrameBuf<'_>, vp: UiRect, pal: &CraftPalette, scale: f32) {
        self.canvas_rect = vp;
        self.ensure_canvas(vp.w, vp.h);
        fb.blit_clipped(vp.x, vp.y, vp.w, vp.h, &self.canvas, vp);

        // Artboard names.
        for i in self.target_boards() {
            let b = &self.doc.artboards[i];
            let (x, y) = self.to_screen(Point::new(b.rect.x0, b.rect.y0));
            let name = format!("{} · {}", i + 1, b.name);
            if y - 16 > vp.y {
                self.fonts.draw_text(fb, 1, &name, 10.0 * scale, x.max(vp.x + 4), y - 15, 240, 14, pal.muted);
            }
        }

        // Selection: outline, anchors with their handles, bounding box and size tag.
        let mark = pal.accent2;
        for &id in &self.sel {
            let Some(path) = self.doc.node(id).and_then(|n| n.path_data()) else { continue };
            for seg in path.to_bezpath().segments() {
                let mut last = None;
                for k in 0..=12 {
                    let (x, y) = self.to_screen(craft_geom::ParamCurve::eval(&seg, k as f64 / 12.0));
                    if let Some((px, py)) = last {
                        clip_line(fb, vp, px, py, x, y, mark);
                    }
                    last = Some((x, y));
                }
            }
            if path.anchor_count() <= 60 {
                for (_, _, a) in path.anchors() {
                    let (x, y) = self.to_screen(a.p);
                    for hdl in [a.h_in, a.h_out] {
                        let (hx, hy) = self.to_screen(hdl);
                        if (hx, hy) != (x, y) {
                            clip_line(fb, vp, x, y, hx, hy, mark);
                            clip_box(fb, vp, hx, hy, 2, mark, mark);
                        }
                    }
                    clip_box(fb, vp, x, y, 3, [255, 255, 255], mark);
                }
            }
        }
        if let Some(b) = self.selection_bounds() {
            let (x0, y0) = self.to_screen(Point::new(b.x0, b.y0));
            let (x1, y1) = self.to_screen(Point::new(b.x1, b.y1));
            fb.stroke_rect_clipped(x0 - 3, y0 - 3, (x1 - x0).max(2) + 6, (y1 - y0).max(2) + 6, pal.accent, vp);
            let tag = format!("{:.0} × {:.0} pt", b.width(), b.height());
            let tw = self.fonts.measure_width(1, &tag, 10.0 * scale) + 12;
            let th = (18.0 * scale) as i32;
            let tx = ((x0 + x1) / 2 - tw / 2).clamp(vp.x + 2, (vp.x + vp.w - tw - 2).max(vp.x + 2));
            let ty = (y1 + 8).clamp(vp.y + 2, vp.y + vp.h - th - 2);
            fb.fill_round_rect(tx, ty, tw, th, 4, pal.accent, None);
            self.fonts.draw_text(fb, 1, &tag, 10.0 * scale, tx + 6, ty + 3, tw, 14, pal.accent_ink);
        }

        // The pen path being drawn.
        if let Some(pts) = &self.pen {
            if pts.len() > 1 {
                for seg in project::pen_path(pts, false).to_bezpath().segments() {
                    for k in 0..12 {
                        let (x, y) = self.to_screen(craft_geom::ParamCurve::eval(&seg, k as f64 / 12.0));
                        let (x1, y1) = self.to_screen(craft_geom::ParamCurve::eval(&seg, (k + 1) as f64 / 12.0));
                        clip_line(fb, vp, x, y, x1, y1, pal.accent);
                        clip_line(fb, vp, x, y + 1, x1, y1 + 1, pal.accent);
                    }
                }
            }
            for &p in pts {
                let (x, y) = self.to_screen(p);
                clip_box(fb, vp, x, y, 4, [255, 255, 255], pal.accent);
            }
        }
    }

    fn draw_sidebar(&mut self, fb: &mut FrameBuf<'_>, r: UiRect, pal: &CraftPalette, scale: f32) {
        let l = self.lang;
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x, r.y, 1, r.h, pal.border);
        let pad = 10;
        let cw = r.w - pad * 2;
        let mut cy = r.y + 10;

        self.fonts.draw_text(fb, 1, l.t("TAMPILAN OBJEK", "APPEARANCE"), 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (16.0 * scale) as i32;
        let line_h = (16.0 * scale) as i32;
        let card_h = line_h * 6 + 14;
        fb.fill_round_rect(r.x + pad, cy, cw, card_h, 6, pal.card, Some(pal.border));
        let b = self.selection_bounds().unwrap_or(Rect::ZERO);
        let lines: Vec<(u8, String)> = match self.first() {
            Some(n) => {
                let anchors = n.path_data().map_or(0, PathData::anchor_count);
                let more = if self.sel.len() > 1 { format!(" +{}", self.sel.len() - 1) } else { String::new() };
                vec![
                    (1, format!("{}{more}", node_name(n))),
                    (2, if anchors > 0 { format!("{} · {anchors} {}", kind_label(&n.kind), l.t("titik", "anchors")) } else { kind_label(&n.kind).into() }),
                    (2, format!("X {:.0}  Y {:.0}", b.x0, b.y0)),
                    (2, format!("W {:.0}  H {:.0}", b.width(), b.height())),
                    (2, format!("{} {:.1}pt  α {:.0}%", l.t("garis", "stroke"), n.appearance.stroke_width(), n.opacity * 100.0)),
                    (2, format!("{}: {}", l.t("isian", "fill"), paint_label(&node_paint(n)))),
                ]
            }
            None => vec![(1, l.t("Tidak ada seleksi", "Nothing selected").into()), (0, l.t("Klik objek di kanvas", "Click an object on the canvas").into())],
        };
        for (i, (face, s)) in lines.iter().enumerate() {
            let col = if i == 0 { pal.ink } else if i == 5 { pal.accent2 } else { pal.muted };
            self.fonts.draw_text(fb, *face, s, (if i == 0 { 11.0 } else { 10.0 }) * scale, r.x + pad + 8, cy + 6 + i as i32 * line_h, cw - 14, 16, col);
        }
        cy += card_h + 8;

        // Swatches
        let n = SWATCHES.len() as i32;
        let gap = 6;
        let sw = (cw - gap * (n - 1)) / n;
        let sh = (20.0 * scale) as i32;
        for (i, (_, rgb)) in SWATCHES.iter().enumerate() {
            let x = r.x + pad + i as i32 * (sw + gap);
            let col = [(rgb >> 16) as u8, (rgb >> 8) as u8, *rgb as u8];
            fb.fill_round_rect(x, cy, sw, sh, 5, col, Some(pal.border));
            self.hits.push((UiRect::new(x, cy, sw, sh), Action::Recolor(i)));
        }
        cy += sh + 8;
        fb.fill_rect(r.x + pad, cy, cw, 1, pal.divider);
        cy += 8;

        // Layers, top one first, the selection's layer opened.
        self.fonts.draw_text(fb, 1, l.t("LAPISAN", "LAYERS"), 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (18.0 * scale) as i32;
        let row_h = (24.0 * scale) as i32;
        let open = self.sel.first().and_then(|&id| self.layer_of(id));
        let mut rows: Vec<(NodeId, bool, String, bool, [u8; 3])> = Vec::new();
        for layer in self.doc.layers.iter().rev() {
            let color = if let NodeKind::Layer { color, .. } = &layer.kind { color.rgb() } else { pal.accent };
            let kids = layer.children().map_or(0, Vec::len);
            rows.push((layer.id, true, format!("{} ({kids})", node_name(layer)), layer.visible, color));
            if open == Some(layer.id) {
                let list: Vec<&std::sync::Arc<Node>> = layer.children().into_iter().flatten().rev().collect();
                // Eight objects around the selected one.
                let at = list.iter().position(|n| self.sel.contains(&n.id)).unwrap_or(0);
                let from = at.saturating_sub(3).min(list.len().saturating_sub(8));
                for n in list.iter().skip(from).take(8) {
                    rows.push((n.id, false, node_name(n), n.visible, color));
                }
            }
        }
        for (id, is_layer, name, visible, color) in rows {
            if cy + row_h > r.y + r.h - 6 {
                break;
            }
            let active = self.sel.contains(&id);
            let ind = if is_layer { 0 } else { 14 };
            let row = UiRect::new(r.x + pad + ind, cy, cw - ind, row_h);
            if active {
                fb.fill_round_rect(row.x, row.y, row.w, row.h, 5, pal.accent, None);
            }
            fb.fill_round_rect(row.x + 6, row.y + row_h / 2 - 5, 4, 10, 2, color, None);
            let fg = if active { pal.accent_ink } else if is_layer { pal.ink } else { pal.muted };
            let eye_w = if is_layer { 30 } else { 0 };
            self.fonts.draw_text(fb, u8::from(is_layer), &name, 10.4 * scale, row.x + 16, row.y + 4, row.w - 20 - eye_w, 16, fg);
            if is_layer {
                let ex = row.x + row.w - eye_w;
                self.fonts.draw_text(fb, 2, if visible { "ON" } else { "OFF" }, 9.0 * scale, ex, row.y + 5, eye_w, 14, if visible { pal.accent2 } else { pal.muted });
                self.hits.push((row, Action::ToggleLayer(id)));
            } else {
                self.hits.push((row, Action::Select(id)));
            }
            cy += row_h + 2;
        }
    }
}

fn node_name(n: &Node) -> String {
    n.name.clone().filter(|s| !s.is_empty()).unwrap_or_else(|| format!("<{}>", kind_label(&n.kind)))
}

/// What a fill command shows and changes: type's own colour, an open line's stroke, else the fill.
fn node_paint(n: &Node) -> Paint {
    if let NodeKind::Text(t) = &n.kind {
        return t.runs.first().map_or(Paint::None, |r| r.style.fill.clone());
    }
    let fill = n.appearance.fill_paint();
    if fill.is_none() { n.appearance.stroke().map_or(Paint::None, |s| s.paint.clone()) } else { fill }
}

fn set_paint(n: &mut Node, p: Paint) {
    if let NodeKind::Text(t) = &mut n.kind {
        for r in &mut t.runs {
            r.style.fill = p.clone();
        }
        return;
    }
    let mut a = (*n.appearance).clone();
    if a.fill_paint().is_none() && a.stroke_width() > 0.0 { a.set_stroke(p) } else { a.set_fill(p) }
    n.appearance = a.into();
}

fn paint_label(p: &Paint) -> String {
    let up = |c: &Color| c.to_hex().to_uppercase();
    match p {
        Paint::None => "-".into(),
        Paint::Solid { color, .. } => up(color),
        Paint::Gradient(g) => {
            let s = &g.gradient.stops;
            format!("{:?} {}→{}", g.gradient.kind, s.first().map(|s| up(&s.color)).unwrap_or_default(), s.last().map(|s| up(&s.color)).unwrap_or_default())
        }
        Paint::Pattern { pattern, .. } => pattern.clone(),
    }
}

/// The paint of an object as the sidebar shows it (selftest helper).
pub fn paint_of(n: &Node) -> String {
    paint_label(&node_paint(n))
}

fn kind_label(k: &NodeKind) -> &'static str {
    match k {
        NodeKind::Layer { .. } => "Layer",
        NodeKind::Group { .. } => "Group",
        NodeKind::Path { .. } => "Path",
        NodeKind::Compound { .. } => "Compound Path",
        NodeKind::Text(_) => "Text (HarfRust)",
        NodeKind::Image { .. } => "Image",
        _ => "Object",
    }
}

fn clip_line(fb: &mut FrameBuf<'_>, vp: UiRect, x0: i32, y0: i32, x1: i32, y1: i32, col: [u8; 3]) {
    let steps = (x1 - x0).abs().max((y1 - y0).abs()).max(1);
    if steps > 8192 {
        return;
    }
    for i in 0..=steps {
        let (x, y) = (x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps);
        if vp.contains(x, y) {
            fb.put_px(x, y, col);
        }
    }
}

/// A square of half-size `s` around a point, drawn only when it lies wholly in the canvas.
fn clip_box(fb: &mut FrameBuf<'_>, vp: UiRect, x: i32, y: i32, s: i32, fill: [u8; 3], edge: [u8; 3]) {
    if vp.contains(x - s, y - s) && vp.contains(x + s, y + s) {
        fb.fill_rect(x - s, y - s, s * 2 + 1, s * 2 + 1, fill);
        fb.stroke_rect(x - s, y - s, s * 2 + 1, s * 2 + 1, edge);
    }
}
