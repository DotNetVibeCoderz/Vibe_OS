//! FigCraft UI powered by `craft-bz-ui` (5-Tab Office Ribbon + Phone/Tablet/Desktop/TV chrome),
//! `figcraft-render` live CPU canvas, `figcraft-layout` Auto-Layout and a Layers + Inspector panel.

use std::collections::HashMap;

use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect as UiRect, RibbonBtn, RibbonColumn,
    RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, TextPainter, render_ribbon_chrome,
};
use figcraft_color::{Paint, PaintKind};
use figcraft_doc::{BoolOp, Document, LayoutMode, NodeId, NodeKind};
use figcraft_geom::{Affine, Point, Rect};
use fontdue::{Font, FontSettings};

use crate::bz_win::{KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_UP};
use crate::i18n::Lang;
use crate::project::{self, Builder, DesignIds, rgb};

const FONT_REG: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-Regular.ttf");
const FONT_BOLD: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-SemiBold.ttf");
const FONT_MONO: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/JetBrainsMono-Regular.ttf");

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
    Mobile,
    Components,
    Dashboard,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Shape {
    Rect,
    Ellipse,
    Star,
    Polygon,
    Text,
    Boolean,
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
    ExportSvg,
    ExportPdf,
    ExportPng,
    Select(NodeId),
    SelectNext,
    Recolor(usize),
    RadiusDelta(f64),
    OpacityDelta(f32),
    ToggleVisible,
    Insert(Shape),
    ToggleDirection,
    GapDelta(f64),
    PadDelta(f64),
    Focus(Focus),
    ZoomIn,
    ZoomOut,
    ZoomReset,
    ToggleOutline,
    ToggleFlows,
    Undo,
    Redo,
}

pub const SWATCHES: &[(&str, u32)] = &[("Violet", 0x8B5CF6), ("Emerald", 0x10B981), ("Amber", 0xF59E0B), ("Rose", 0xF43F5E), ("Sky", 0x0EA5E9)];

const UNDO_LIMIT: usize = 40;

/// What a drag with the left button is doing.
#[derive(Clone, Copy)]
enum Drag {
    /// Moving the selected layer. `from`: the document point under the pointer; `saved`: the undo step exists;
    /// `inner`: the layer inside the selected one that a click without a drag selects.
    Move { from: Point, saved: bool, inner: Option<NodeId> },
    /// Moving the view.
    Pan { x: i32, y: i32 },
}

struct Snapshot {
    doc: Document,
    selected: Option<NodeId>,
}

pub struct FigCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub doc: Document,
    pub ids: DesignIds,
    pub selected: Option<NodeId>,
    pub focus: Focus,
    pub zoom_pct: i32,
    pub outline: bool,
    pub flows: bool,
    pub inserted: usize,
    pub ribbon: RibbonState,
    pub status_msg: String,
    /// The user changed the demo file: switching language keeps it.
    edited: bool,
    dirty: bool,
    canvas: Vec<u8>,
    canvas_key: (i32, i32, i32, i32, i32),
    view_origin: (f64, f64),
    view_scale: f64,
    /// Where the user put the middle of the view; `None` = the focused frames.
    view_center: Option<Point>,
    drag: Option<Drag>,
    undo: Vec<Snapshot>,
    redo: Vec<Snapshot>,
    canvas_rect: UiRect,
    fonts: FontPair,
    ribbon_hits: Vec<(UiRect, RibbonHit<Action>)>,
    hits: Vec<(UiRect, Action)>,
}

impl FigCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        let (doc, ids) = project::build_design(!lang.is_en());
        let mut ribbon = RibbonState::default();
        ribbon.active_tab = 1;
        let selected = Some(ids.hero);
        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark,
            doc,
            ids,
            selected,
            focus: Focus::All,
            zoom_pct: 100,
            outline: false,
            flows: true,
            inserted: 0,
            ribbon,
            status_msg: lang.t("Siap — Kanvas Desain + Auto Layout + Ekspor SVG/PDF", "Ready — Design Canvas + Auto Layout + SVG/PDF Export").into(),
            edited: false,
            dirty: true,
            canvas: Vec::new(),
            canvas_key: (0, 0, 0, 0, 0),
            view_origin: (0.0, 0.0),
            view_scale: 1.0,
            view_center: None,
            drag: None,
            undo: Vec::new(),
            redo: Vec::new(),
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

    pub fn node_count(&self) -> usize {
        self.doc.subtree(self.ids.page).len()
    }

    fn relayout(&mut self) {
        figcraft_layout::layout_page(&mut self.doc, self.ids.page, &figcraft_layout::NoMeasure);
        self.dirty = true;
    }

    pub fn export_targets(&self) -> Vec<NodeId> {
        match self.focus {
            Focus::All => vec![self.ids.mobile, self.ids.components, self.ids.dashboard],
            Focus::Mobile => vec![self.ids.mobile],
            Focus::Components => vec![self.ids.components],
            Focus::Dashboard => vec![self.ids.dashboard],
        }
    }

    fn focus_bounds(&self) -> Rect {
        let ids = self.export_targets();
        let mut out: Option<Rect> = None;
        for id in ids {
            if let Some(b) = self.doc.world_bounds(id) {
                out = Some(out.map_or(b, |a| a.union(b)));
            }
        }
        out.unwrap_or(Rect::new(0.0, 0.0, 400.0, 800.0))
    }

    fn selectable(&self) -> Vec<NodeId> {
        let mut v = vec![self.ids.hero, self.ids.actions, self.ids.tx_list, self.ids.logo_bool, self.ids.insert_zone];
        v.extend(self.ids.buttons.iter().copied());
        v.extend(self.ids.kpis.iter().copied());
        v
    }

    fn selected_node_name(&self) -> String {
        self.selected.and_then(|id| self.doc.node(id)).map(|n| n.name.clone()).unwrap_or_else(|| "-".into())
    }

    /// The demo design file in the current language, without the user's edits.
    fn load_demo(&mut self) {
        let (doc, ids) = project::build_design(!self.lang.is_en());
        self.doc = doc;
        self.ids = ids;
        self.selected = Some(self.ids.hero);
        self.inserted = 0;
        self.edited = false;
        // the steps belong to the file that is gone
        self.undo.clear();
        self.redo.clear();
        self.auto_view();
    }

    /// Let the view choose its own middle again.
    fn auto_view(&mut self) {
        self.view_center = None;
        self.dirty = true;
    }

    /// Remember the design file before an edit.
    fn snapshot(&mut self) {
        if self.undo.len() >= UNDO_LIMIT {
            self.undo.remove(0);
        }
        self.undo.push(Snapshot { doc: self.doc.clone(), selected: self.selected });
        self.redo.clear();
        self.edited = true;
    }

    fn step(&mut self, back: bool) {
        let from = if back { &mut self.undo } else { &mut self.redo };
        let Some(s) = from.pop() else {
            self.status_msg = self.lang.t("Tidak ada langkah lagi", "Nothing more to step through").into();
            return;
        };
        let now = Snapshot { doc: std::mem::replace(&mut self.doc, s.doc), selected: std::mem::replace(&mut self.selected, s.selected) };
        if back { self.redo.push(now) } else { self.undo.push(now) }
        self.dirty = true;
        self.status_msg = format!("{} ({} / {})", if back { "Undo" } else { "Redo" }, self.undo.len(), self.redo.len());
    }

    pub fn apply_action(&mut self, action: Action) {
        let l = self.lang;
        let edits = matches!(
            action,
            Action::Recolor(_)
                | Action::RadiusDelta(_)
                | Action::OpacityDelta(_)
                | Action::ToggleVisible
                | Action::Insert(_)
                | Action::ToggleDirection
                | Action::GapDelta(_)
                | Action::PadDelta(_)
        );
        if edits {
            self.snapshot();
        }
        match action {
            Action::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
            Action::CloseDrawer => self.ribbon.drawer_open = false,
            Action::ToggleTheme => {
                self.dark = !self.dark;
                self.dirty = true;
            }
            Action::ToggleLang => {
                self.lang = self.lang.toggle();
                if !self.edited {
                    self.load_demo();
                }
                self.status_msg = self.lang.t("Bahasa: Indonesia", "Language: English").into();
            }
            Action::CycleDevice => {
                self.ribbon.device_override = self.ribbon.device_override.cycle();
                self.ribbon.drawer_open = false;
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::ResetDoc => {
                self.load_demo();
                self.status_msg = l.t("Dokumen direset", "Document reset").into();
            }
            Action::ExportSvg => self.export_document("svg"),
            Action::ExportPdf => self.export_document("pdf"),
            Action::ExportPng => self.export_document("png"),
            Action::Select(id) => {
                self.selected = Some(id);
                self.status_msg = format!("{}: {}", l.t("Pilih", "Select"), self.selected_node_name());
            }
            Action::SelectNext => {
                let list = self.selectable();
                let pos = self.selected.and_then(|s| list.iter().position(|&x| x == s)).map_or(0, |p| (p + 1) % list.len());
                self.apply_action(Action::Select(list[pos]));
            }
            Action::Recolor(i) => {
                if let Some(n) = self.selected.and_then(|id| self.doc.node_mut(id)) {
                    let (name, hex) = SWATCHES[i % SWATCHES.len()];
                    n.fills = vec![Paint::solid(rgb(hex))];
                    self.dirty = true;
                    self.status_msg = format!("Fill -> {name} #{hex:06X}");
                }
            }
            Action::RadiusDelta(d) => {
                if let Some(n) = self.selected.and_then(|id| self.doc.node_mut(id)) {
                    let r = (n.corners.radii[0] + d).clamp(0.0, 80.0);
                    n.corners.radii = [r; 4];
                    self.dirty = true;
                    self.status_msg = format!("{}: {r:.0}px", l.t("Radius sudut", "Corner radius"));
                }
            }
            Action::OpacityDelta(d) => {
                if let Some(n) = self.selected.and_then(|id| self.doc.node_mut(id)) {
                    n.opacity = (n.opacity + d).clamp(0.1, 1.0);
                    self.dirty = true;
                    self.status_msg = format!("{}: {}%", l.t("Opasitas", "Opacity"), (n.opacity * 100.0).round());
                }
            }
            Action::ToggleVisible => {
                if let Some(n) = self.selected.and_then(|id| self.doc.node_mut(id)) {
                    n.visible = !n.visible;
                    self.dirty = true;
                    self.status_msg = format!("{}: {}", n.name, if n.visible { "ON" } else { "OFF" });
                }
            }
            Action::Insert(shape) => self.insert_shape(shape),
            Action::ToggleDirection => {
                if let Some(al) = self.doc.node_mut(self.ids.actions).and_then(|n| n.layout.as_mut()) {
                    al.mode = if al.mode == LayoutMode::Horizontal { LayoutMode::Vertical } else { LayoutMode::Horizontal };
                    let m = al.mode;
                    self.relayout();
                    self.selected = Some(self.ids.actions);
                    self.status_msg = format!("Auto Layout: {m:?}");
                }
            }
            Action::GapDelta(d) => {
                if let Some(al) = self.doc.node_mut(self.ids.actions).and_then(|n| n.layout.as_mut()) {
                    al.gap = (al.gap + d).clamp(0.0, 40.0);
                    let g = al.gap;
                    self.relayout();
                    self.selected = Some(self.ids.actions);
                    self.status_msg = format!("Gap: {g:.0}px");
                }
            }
            Action::PadDelta(d) => {
                if let Some(al) = self.doc.node_mut(self.ids.tx_list).and_then(|n| n.layout.as_mut()) {
                    let p = (al.padding[0] + d).clamp(0.0, 32.0);
                    al.padding = [p; 4];
                    self.relayout();
                    self.selected = Some(self.ids.tx_list);
                    self.status_msg = format!("Padding: {p:.0}px");
                }
            }
            Action::Focus(f) => {
                self.focus = f;
                self.auto_view();
            }
            Action::ZoomIn => self.zoom_pct = (self.zoom_pct + 15).min(250),
            Action::ZoomOut => self.zoom_pct = (self.zoom_pct - 15).max(40),
            Action::ZoomReset => {
                self.zoom_pct = 100;
                self.auto_view();
            }
            Action::ToggleOutline => {
                self.outline = !self.outline;
                self.dirty = true;
            }
            Action::ToggleFlows => self.flows = !self.flows,
            Action::Undo => self.step(true),
            Action::Redo => self.step(false),
        }
    }

    fn insert_shape(&mut self, shape: Shape) {
        let zone = self.ids.insert_zone;
        let i = self.inserted;
        let x = 16.0 + (i % 5) as f64 * 54.0;
        let y = 18.0 + ((i / 5) % 2) as f64 * 60.0;
        let (_, hex) = SWATCHES[i % SWATCHES.len()];
        let fill = Paint::solid(rgb(hex));
        let mut b = Builder { doc: &mut self.doc };
        let id = match shape {
            Shape::Rect => b.rect(zone, "Rectangle", x, y, 44.0, 44.0, fill, 10.0),
            Shape::Ellipse => b.ellipse(zone, "Ellipse", x, y, 44.0, fill),
            Shape::Star => b.node(zone, NodeKind::Star { count: 5, inner_ratio: 0.45 }, "Star", x, y, 44.0, 44.0, Some(fill)),
            Shape::Polygon => b.node(zone, NodeKind::Polygon { count: 6 }, "Polygon", x, y, 44.0, 44.0, Some(fill)),
            Shape::Text => b.text(zone, "Text", "Aa", x + 4.0, y + 6.0, 24.0, true, rgb(0x0F172A)),
            Shape::Boolean => {
                let op = b.node(zone, NodeKind::BooleanOp { op: BoolOp::Exclude }, "Boolean/Exclude", x, y, 44.0, 44.0, Some(fill.clone()));
                b.ellipse(op, "A", 0.0, 0.0, 30.0, fill.clone());
                b.ellipse(op, "B", 14.0, 14.0, 30.0, fill);
                op
            }
        };
        self.inserted += 1;
        self.selected = Some(id);
        self.dirty = true;
        self.status_msg = format!("{} {:?} #{}", self.lang.t("Sisip", "Insert"), shape, self.inserted);
    }

    /// The document point at window position `x`, `y`.
    fn to_doc(&self, x: i32, y: i32) -> Point {
        Point::new(
            self.view_origin.0 + (x - self.canvas_rect.x) as f64 / self.view_scale,
            self.view_origin.1 + (y - self.canvas_rect.y) as f64 / self.view_scale,
        )
    }

    /// Hold the view where it is, so that a frame that moves does not take it along.
    fn hold_view(&mut self) {
        let r = self.canvas_rect;
        let p = self.to_doc(r.x, r.y);
        self.view_center = Some(Point::new(p.x + r.w as f64 / 2.0 / self.view_scale, p.y + r.h as f64 / 2.0 / self.view_scale));
    }

    /// The auto layout that places `id`, if one does: its container and whether that runs across.
    fn placed_by(&self, id: NodeId) -> Option<(NodeId, bool)> {
        let n = self.doc.node(id)?;
        let parent = n.parent?;
        let al = self.doc.node(parent)?.layout.as_ref()?;
        (al.mode != LayoutMode::Grid && !n.child_layout.absolute).then_some((parent, al.mode == LayoutMode::Horizontal))
    }

    /// The pointer moved with the left button held. Returns true when there is something new to show.
    pub fn handle_drag(&mut self, x: i32, y: i32) -> bool {
        match self.drag {
            Some(Drag::Move { from, saved, .. }) => {
                let Some(id) = self.selected else { return false };
                let to = self.to_doc(x, y);
                let d = to - from;
                // a click with an unsteady hand moves nothing
                if d.hypot() * self.view_scale < if saved { 0.5 } else { 4.0 } {
                    return false;
                }
                if let Some((parent, across)) = self.placed_by(id) {
                    // auto layout decides the place, the drag decides the order
                    let along = |p: Point| if across { p.x } else { p.y };
                    let kids = self.doc.node(parent).map(|n| n.children.clone()).unwrap_or_default();
                    let index = kids.iter().filter(|&&k| k != id && self.doc.world_bounds(k).is_some_and(|b| along(b.center()) < along(to))).count();
                    if kids.iter().position(|&k| k == id) == Some(index) {
                        return false;
                    }
                    self.hold_view();
                    if !saved {
                        self.snapshot();
                    }
                    if self.doc.reorder(id, index).is_err() {
                        return false;
                    }
                    self.drag = Some(Drag::Move { from: to, saved: true, inner: None });
                    self.relayout();
                    self.status_msg = format!("Auto Layout: {} -> {}", self.selected_node_name(), index + 1);
                    return true;
                }
                if !saved {
                    self.hold_view();
                    self.snapshot();
                }
                // the drag is in page coordinates, the layer's place in its parent's
                let parent = self.doc.node(id).and_then(|n| n.parent).map_or(Affine::IDENTITY, |p| self.doc.world_transform(p));
                let back = parent.inverse();
                let step = back * to - back * from;
                if let Some(n) = self.doc.node_mut(id) {
                    n.transform = Affine::translate(step) * n.transform;
                    let at = n.transform.translation();
                    self.status_msg = format!("{}: X {:.0}  Y {:.0}", n.name, at.x, at.y);
                }
                self.drag = Some(Drag::Move { from: to, saved: true, inner: None });
                self.dirty = true;
                true
            }
            Some(Drag::Pan { x: x0, y: y0 }) if (x, y) != (x0, y0) => {
                self.hold_view();
                let k = self.view_scale;
                self.view_center = self.view_center.map(|c| Point::new(c.x + (x0 - x) as f64 / k, c.y + (y0 - y) as f64 / k));
                self.drag = Some(Drag::Pan { x, y });
                self.dirty = true;
                true
            }
            _ => false,
        }
    }

    /// The left button went up.
    pub fn end_drag(&mut self) {
        if let Some(Drag::Move { inner: Some(id), .. }) = self.drag.take() {
            self.apply_action(Action::Select(id));
        }
    }

    /// Where the middle of a layer is in the window.
    pub fn screen_center(&self, id: NodeId) -> Option<(i32, i32)> {
        self.doc.world_bounds(id).map(|b| self.to_screen(b.center().x, b.center().y))
    }

    pub fn handle_click(&mut self, x: i32, y: i32) {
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
            let mut best = None;
            for id in self.doc.subtree(self.ids.page) {
                if id == self.ids.page {
                    continue;
                }
                if let Some(b) = self.doc.world_bounds(id) {
                    if b.contains(p) {
                        best = Some(id);
                    }
                }
            }
            match best {
                Some(id) => {
                    // inside the selected layer, a drag moves that layer and a click goes one deeper
                    let held = self.selected.is_some_and(|s| s != id && self.doc.is_ancestor(s, id));
                    if !held {
                        self.apply_action(Action::Select(id));
                    }
                    self.drag = Some(Drag::Move { from: p, saved: false, inner: held.then_some(id) });
                }
                None => self.drag = Some(Drag::Pan { x, y }),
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

    pub fn handle_key(&mut self, key: u32) {
        match key {
            KEY_RIGHT | 9 => self.apply_action(Action::SelectNext),
            KEY_UP => self.apply_action(Action::RadiusDelta(4.0)),
            KEY_DOWN => self.apply_action(Action::RadiusDelta(-4.0)),
            KEY_LEFT => self.apply_action(Action::ToggleDirection),
            43 | 61 => self.apply_action(Action::ZoomIn),
            45 => self.apply_action(Action::ZoomOut),
            48 => self.apply_action(Action::ZoomReset),
            111 | 79 => self.apply_action(Action::ToggleOutline),
            122 | 90 => self.apply_action(Action::Undo),
            121 | 89 => self.apply_action(Action::Redo),
            _ => {}
        }
    }

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let l = self.lang;
        let dev_ov = self.ribbon.device_override;
        let tab_file = RibbonTab {
            title: l.t("Berkas", "File").into(),
            is_file: true,
            groups: vec![
                RibbonGroup { title: l.t("Dokumen", "Document").into(), columns: vec![RibbonColumn::Large(RibbonBtn::new(l.t("Reset", "Reset"), Icon::Reset, 60, Action::ResetDoc))] },
                RibbonGroup {
                    title: l.t("Ekspor Vektor / Citra", "Export Vector / Image").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new("SVG", Icon::Export, 56, Action::ExportSvg).accent(true)),
                        RibbonColumn::Large(RibbonBtn::new("PDF", Icon::Pdf, 56, Action::ExportPdf)),
                        RibbonColumn::Large(RibbonBtn::new("PNG", Icon::Save, 56, Action::ExportPng)),
                    ],
                },
            ],
        };
        let sw = |i: usize| RibbonBtn::new(SWATCHES[i].0, Icon::Spark, 66, Action::Recolor(i));
        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Seleksi", "Selection").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Berikut", "Next"), Icon::Paper, 60, Action::SelectNext).accent(true)),
                        RibbonColumn::Stack2(RibbonBtn::new("Undo", Icon::Undo, 60, Action::Undo), Some(RibbonBtn::new("Redo", Icon::Redo, 60, Action::Redo))),
                    ],
                },
                RibbonGroup {
                    title: l.t("Isian Warna", "Fill").into(),
                    columns: vec![
                        RibbonColumn::Stack2(sw(0), Some(sw(1))),
                        RibbonColumn::Stack2(sw(2), Some(sw(3))),
                        RibbonColumn::Large(sw(4)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Gaya Lapisan", "Layer Style").into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Radius +", "Radius +"), Icon::ZoomIn, 70, Action::RadiusDelta(4.0)),
                            Some(RibbonBtn::new(l.t("Radius -", "Radius -"), Icon::ZoomOut, 70, Action::RadiusDelta(-4.0))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Opas +", "Opac +"), Icon::Sun, 62, Action::OpacityDelta(0.15)),
                            Some(RibbonBtn::new(l.t("Opas -", "Opac -"), Icon::Moon, 62, Action::OpacityDelta(-0.15))),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Mata", "Eye"), Icon::Paper, 50, Action::ToggleVisible)),
                    ],
                },
            ],
        };
        let tab_insert = RibbonTab {
            title: l.t("Sisipkan", "Insert").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Bentuk", "Shapes").into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Persegi", "Rect"), Icon::Table, 66, Action::Insert(Shape::Rect)),
                            Some(RibbonBtn::new(l.t("Elips", "Ellipse"), Icon::Spark, 66, Action::Insert(Shape::Ellipse))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new(l.t("Bintang", "Star"), Icon::Spark, 66, Action::Insert(Shape::Star)),
                            Some(RibbonBtn::new(l.t("Poligon", "Polygon"), Icon::Chart, 66, Action::Insert(Shape::Polygon))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Teks & Boolean", "Text & Boolean").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Teks", "Text"), Icon::Doc, 52, Action::Insert(Shape::Text))),
                        RibbonColumn::Large(RibbonBtn::new("Boolean", Icon::Formula, 68, Action::Insert(Shape::Boolean)).accent(true)),
                    ],
                },
            ],
        };
        let horizontal = self.doc.node(self.ids.actions).and_then(|n| n.layout.as_ref()).is_some_and(|a| a.mode == LayoutMode::Horizontal);
        let tab_layout = RibbonTab {
            title: l.t("Tata Letak", "Layout").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: "Auto Layout".into(),
                    columns: vec![
                        RibbonColumn::Large(
                            RibbonBtn::new(if horizontal { l.t("Ke Vertikal", "To Vertical") } else { l.t("Ke Horizontal", "To Horizontal") }, Icon::PagePortrait, 84, Action::ToggleDirection)
                                .accent(true),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Gap +", Icon::ZoomIn, 58, Action::GapDelta(4.0)),
                            Some(RibbonBtn::new("Gap -", Icon::ZoomOut, 58, Action::GapDelta(-4.0))),
                        ),
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Pad +", Icon::Margins, 58, Action::PadDelta(4.0)),
                            Some(RibbonBtn::new("Pad -", Icon::Margins, 58, Action::PadDelta(-4.0))),
                        ),
                    ],
                },
                RibbonGroup {
                    title: l.t("Prototipe", "Prototype").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(l.t("Alur", "Flows"), Icon::TrendingUp, 56, Action::ToggleFlows).active(self.flows)),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Kerangka", "Outline"), Icon::Line, 66, Action::ToggleOutline).active(self.outline)),
                    ],
                },
            ],
        };
        let fb = |lbl: &str, f: Focus, w: i32| RibbonBtn::new(lbl, Icon::None, w, Action::Focus(f)).active(self.focus == f);
        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                RibbonGroup {
                    title: l.t("Fokus Frame", "Frame Focus").into(),
                    columns: vec![RibbonColumn::Cluster2 {
                        top: vec![fb(l.t("Semua", "All"), Focus::All, 52), fb(l.t("Seluler", "Mobile"), Focus::Mobile, 62)],
                        bottom: vec![fb(l.t("Komponen", "Library"), Focus::Components, 72), fb(l.t("Dasbor", "Dashboard"), Focus::Dashboard, 78)],
                    }],
                },
                RibbonGroup {
                    title: l.t("Kanvas", "Canvas").into(),
                    columns: vec![
                        RibbonColumn::Stack2(
                            RibbonBtn::new("Zoom +", Icon::ZoomIn, 64, Action::ZoomIn),
                            Some(RibbonBtn::new("Zoom -", Icon::ZoomOut, 64, Action::ZoomOut)),
                        ),
                        RibbonColumn::Large(RibbonBtn::new(l.t("Pas", "Fit"), Icon::PageLandscape, 46, Action::ZoomReset)),
                    ],
                },
                RibbonGroup {
                    title: l.t("Tema & Layar", "Theme & Screen").into(),
                    columns: vec![
                        RibbonColumn::Large(RibbonBtn::new(
                            if self.dark { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") },
                            if self.dark { Icon::Sun } else { Icon::Moon },
                            60,
                            Action::ToggleTheme,
                        )),
                        RibbonColumn::Large(RibbonBtn::new("Panel", Icon::Sidebar, 54, Action::ToggleDrawer).active(self.ribbon.drawer_open)),
                        RibbonColumn::Cluster2 {
                            top: vec![
                                RibbonBtn::new("Auto", Icon::None, 44, Action::SetDevice(DeviceOverride::Auto)).active(dev_ov == DeviceOverride::Auto),
                                RibbonBtn::new("HP", Icon::None, 36, Action::SetDevice(DeviceOverride::Phone)).active(dev_ov == DeviceOverride::Phone),
                                RibbonBtn::new("TAB", Icon::None, 40, Action::SetDevice(DeviceOverride::Tablet)).active(dev_ov == DeviceOverride::Tablet),
                            ],
                            bottom: vec![
                                RibbonBtn::new("PC", Icon::None, 44, Action::SetDevice(DeviceOverride::Desktop)).active(dev_ov == DeviceOverride::Desktop),
                                RibbonBtn::new("TV 10ft", Icon::None, 80, Action::SetDevice(DeviceOverride::Tv)).active(dev_ov == DeviceOverride::Tv),
                            ],
                        },
                    ],
                },
            ],
        };

        let lang_code = if l.is_en() { "EN" } else { "ID" };
        let right_actions = if device == DeviceClass::Phone {
            vec![
                HeaderAction { label: "SVG".into(), icon: Icon::Export, width: 52, accent: true, action: Action::ExportSvg },
                HeaderAction { label: lang_code.into(), icon: Icon::None, width: 34, accent: false, action: Action::ToggleLang },
                HeaderAction { label: if self.dark { "L" } else { "D" }.into(), icon: Icon::None, width: 30, accent: false, action: Action::ToggleTheme },
            ]
        } else {
            vec![
                HeaderAction { label: dev_ov.pill_label(device).into(), icon: Icon::Device, width: 78, accent: false, action: Action::CycleDevice },
                HeaderAction { label: lang_code.into(), icon: Icon::None, width: 38, accent: false, action: Action::ToggleLang },
                HeaderAction {
                    label: if self.dark { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") }.into(),
                    icon: if self.dark { Icon::Sun } else { Icon::Moon },
                    width: 72,
                    accent: false,
                    action: Action::ToggleTheme,
                },
            ]
        };
        RibbonSpec {
            badge: "FG",
            app_title: "FigCraft",
            subtitle: format!("3 Frames · {} {}", self.node_count(), l.t("Lapisan", "Layers")),
            tabs: vec![tab_file, tab_home, tab_insert, tab_layout, tab_view],
            qat: vec![
                RibbonBtn::new("S", Icon::Export, 24, Action::ExportSvg).accent(true),
                RibbonBtn::new("O", Icon::Line, 24, Action::ToggleOutline).active(self.outline),
            ],
            right_actions,
        }
    }

    fn ensure_canvas(&mut self, w: i32, h: i32) {
        let key = (w, h, self.zoom_pct, self.focus as i32, self.outline as i32 * 2 + self.dark as i32);
        if !self.dirty && key == self.canvas_key && !self.canvas.is_empty() {
            return;
        }
        let b = self.focus_bounds();
        let pad = 28.0;
        let fit = ((w as f64 - pad * 2.0).max(40.0) / b.width()).min((h as f64 - pad * 2.0).max(40.0) / b.height());
        let scale = (fit * self.zoom_pct as f64 / 100.0).max(0.02);
        let c = self.view_center.unwrap_or(b.center());
        self.view_origin = (c.x - w as f64 / 2.0 / scale, c.y - h as f64 / 2.0 / scale);
        self.view_scale = scale;
        let bg = if self.dark { rgb(0x161A24) } else { rgb(0xE6EAF1) };
        let pix = project::render_rgba(&self.doc, self.ids.page, self.view_origin, scale, w as u32, h as u32, self.outline, bg);
        self.canvas = match pix {
            Some(p) => p.data().to_vec(),
            None => vec![0u8; (w * h * 4) as usize],
        };
        self.canvas_key = key;
        self.dirty = false;
    }

    /// The focused frames as an SVG, PDF or PNG file.
    fn export_bytes(&self, ext: &str) -> Result<Vec<u8>, String> {
        let targets = self.export_targets();
        match ext {
            "svg" => Ok(project::export_svg(&self.doc, &targets).ok_or("SVG export failed")?.into_bytes()),
            "pdf" => project::export_pdf(&self.doc, &targets),
            "png" => project::export_png(&self.doc, self.ids.page, targets[0]),
            other => Err(format!("unknown export type '.{other}' (use .svg, .pdf or .png)")),
        }
    }

    /// The Ribbon's export: into the documents folder, with the result in the status bar.
    fn export_document(&mut self, ext: &str) {
        let done = self.export_bytes(ext).and_then(|b| Ok((b.len(), craft_bz_ui::save_document("FIGCRAFT", ext, &b)?)));
        self.status_msg = match done {
            Ok((n, path)) => format!("{} OK: {} KB -> {path}", ext.to_uppercase(), n.div_ceil(1024)),
            Err(e) => format!("{} Error: {e}", ext.to_uppercase()),
        };
    }

    /// Export the focused frames to `path`; the extension picks SVG, PDF or PNG.
    pub fn export_to_path(&self, path: &str) -> Result<usize, String> {
        let bytes = self.export_bytes(&path.rsplit('.').next().unwrap_or_default().to_ascii_lowercase())?;
        std::fs::write(path, &bytes).map_err(|e| format!("{path}: {e}"))?;
        Ok(bytes.len())
    }

    /// Horizontal and vertical space between consecutive quick-action pills (selftest helper).
    pub fn pill_gaps(&self) -> Vec<(f64, f64)> {
        let kids = self.doc.node(self.ids.actions).map(|n| n.children.clone()).unwrap_or_default();
        let boxes: Vec<Rect> = kids.iter().filter_map(|&id| self.doc.world_bounds(id)).collect();
        boxes.windows(2).map(|p| (p[1].x0 - p[0].x1, p[1].y0 - p[0].y1)).collect()
    }

    /// Whether the body and the hole of the boolean logo are painted (selftest helper).
    pub fn logo_probe(&self) -> (bool, bool) {
        let Some(b) = self.doc.world_bounds(self.ids.logo_bool) else { return (false, true) };
        let (w, h) = (b.width().ceil() as u32, b.height().ceil() as u32);
        let Some(pix) = project::render_rgba(&self.doc, self.ids.page, (b.x0, b.y0), 1.0, w, h, false, rgb(0xFFFFFF)) else { return (false, true) };
        let painted = |x: u32, y: u32| {
            let i = ((y * w + x) * 4) as usize;
            pix.data()[i..i + 3].iter().any(|&c| c < 240)
        };
        (painted(20, 60), painted(85, 60))
    }

    /// The solid fill of the selected layer as hex (selftest helper).
    pub fn selected_fill_hex(&self) -> Option<String> {
        let n = self.doc.node(self.selected?)?;
        n.fills.iter().find_map(|p| match &p.kind {
            PaintKind::Solid { color } => Some(color.to_hex().to_uppercase()),
            _ => None,
        })
    }

    /// Fraction of canvas pixels that differ from the background (selftest helper).
    pub fn canvas_coverage(&mut self, w: i32, h: i32) -> f64 {
        self.ensure_canvas(w, h);
        let bg = if self.dark { [0x16u8, 0x1A, 0x24] } else { [0xE6, 0xEA, 0xF1] };
        let n = self.canvas.chunks_exact(4).filter(|p| p[0] != bg[0] || p[1] != bg[1] || p[2] != bg[2]).count();
        n as f64 / (w * h).max(1) as f64
    }

    pub fn render_frame(&mut self) {
        let w = self.width as i32;
        let h = self.height as i32;
        let device = self.device_class();
        let metrics = device.metrics();
        let pal = CraftPalette::fig(self.dark);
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
        let left_status = format!("{} {}  |  {}", self.node_count(), self.lang.t("lapisan", "layers"), self.status_msg);
        let right_status = format!("{}% | {} | FigCraft Engine", self.zoom_pct, device.code());
        let rw_txt = self.fonts.measure_width(2, &right_status, 10.0 * scale);
        self.fonts.draw_text(&mut fb, 0, &left_status, 10.5 * scale, 10, sy + 6, (w - rw_txt - 26).max(60), 16, pal.muted);
        if w > 480 {
            self.fonts.draw_text(&mut fb, 2, &right_status, 10.0 * scale, w - rw_txt - 10, sy + 6, rw_txt + 6, 16, pal.accent);
        }
        self.framebuffer = raw;
    }

    fn to_screen(&self, x: f64, y: f64) -> (i32, i32) {
        (
            self.canvas_rect.x + ((x - self.view_origin.0) * self.view_scale).round() as i32,
            self.canvas_rect.y + ((y - self.view_origin.1) * self.view_scale).round() as i32,
        )
    }

    fn draw_canvas(&mut self, fb: &mut FrameBuf<'_>, vp: UiRect, pal: &CraftPalette, scale: f32) {
        self.canvas_rect = vp;
        self.ensure_canvas(vp.w, vp.h);
        for row in 0..vp.h {
            let dy = vp.y + row;
            if dy < 0 || dy >= fb.height {
                continue;
            }
            let src = (row * vp.w * 4) as usize;
            let dst = ((dy * fb.width + vp.x) * 4) as usize;
            let n = (vp.w.min(fb.width - vp.x) * 4) as usize;
            if src + n <= self.canvas.len() && dst + n <= fb.pixels.len() {
                fb.pixels[dst..dst + n].copy_from_slice(&self.canvas[src..src + n]);
            }
        }

        // Prototype flow arrows (Mobile → Library → Dashboard).
        if self.flows && self.focus == Focus::All {
            let pairs = [(self.ids.actions, self.ids.components), (self.ids.logo_bool, self.ids.dashboard)];
            for (a, b) in pairs {
                if let (Some(ra), Some(rb)) = (self.doc.world_bounds(a), self.doc.world_bounds(b)) {
                    let (x0, y0) = self.to_screen(ra.x1, (ra.y0 + ra.y1) / 2.0);
                    let (x1, y1) = self.to_screen(rb.x0, rb.y0 + 40.0);
                    draw_line(fb, x0, y0, x1, y1, pal.accent2);
                    fb.fill_round_rect(x0 - 4, y0 - 4, 8, 8, 4, pal.accent2, None);
                    fb.fill_rect(x1 - 6, y1 - 3, 6, 6, pal.accent2);
                }
            }
        }

        // Selection overlay with handles + size tag.
        if let Some(b) = self.selected.and_then(|id| self.doc.world_bounds(id)) {
            let (x0, y0) = self.to_screen(b.x0, b.y0);
            let (x1, y1) = self.to_screen(b.x1, b.y1);
            fb.stroke_rect_thick(x0, y0, (x1 - x0).max(2), (y1 - y0).max(2), 2, pal.accent);
            for (hx, hy) in [(x0, y0), (x1, y0), (x0, y1), (x1, y1)] {
                fb.fill_rect(hx - 4, hy - 4, 8, 8, [255, 255, 255]);
                fb.stroke_rect(hx - 4, hy - 4, 8, 8, pal.accent);
            }
            let tag = format!("{:.0} × {:.0}", b.width(), b.height());
            let tw = self.fonts.measure_width(1, &tag, 10.0 * scale) + 12;
            let tx = (x0 + x1) / 2 - tw / 2;
            fb.fill_round_rect(tx, y1 + 6, tw, (18.0 * scale) as i32, 4, pal.accent, None);
            self.fonts.draw_text(fb, 1, &tag, 10.0 * scale, tx + 6, y1 + 9, tw, 14, pal.accent_ink);
        }
    }

    fn draw_sidebar(&mut self, fb: &mut FrameBuf<'_>, r: UiRect, pal: &CraftPalette, scale: f32) {
        let l = self.lang;
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x, r.y, 1, r.h, pal.border);
        let pad = 10;
        let cw = r.w - pad * 2;
        let mut cy = r.y + 10;

        // Inspector
        self.fonts.draw_text(fb, 1, l.t("INSPEKTUR DESAIN", "DESIGN INSPECTOR"), 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (16.0 * scale) as i32;
        let line_h = (16.0 * scale) as i32;
        let card_h = line_h * 6 + 14;
        fb.fill_round_rect(r.x + pad, cy, cw, card_h, 6, pal.card, Some(pal.border));
        let (name, kind, b, radius, opacity, fill) = match self.selected.and_then(|id| self.doc.node(id).map(|n| (id, n))) {
            Some((id, n)) => {
                let fill = n.fills.iter().find_map(|p| match &p.kind {
                    PaintKind::Solid { color } => Some(format!("#{}", color.to_hex())),
                    PaintKind::Gradient(g) => Some(format!("gradient {}→{}", g.stops.first().map(|s| s.color.to_hex()).unwrap_or_default(), g.stops.last().map(|s| s.color.to_hex()).unwrap_or_default())),
                    _ => None,
                });
                (n.name.clone(), kind_label(&n.kind), self.doc.world_bounds(id), n.corners.radii[0], n.opacity, fill.unwrap_or_else(|| "none".into()))
            }
            None => ("-".into(), "-", None, 0.0, 1.0, "-".into()),
        };
        let b = b.unwrap_or(Rect::ZERO);
        let lines = [
            (1u8, format!("{name}")),
            (2, format!("{kind}")),
            (2, format!("X {:.0}  Y {:.0}", b.x0, b.y0)),
            (2, format!("W {:.0}  H {:.0}", b.width(), b.height())),
            (2, format!("R {radius:.0}px  α {:.0}%", opacity * 100.0)),
            (2, format!("fill: {fill}")),
        ];
        for (i, (face, s)) in lines.iter().enumerate() {
            let col = if i == 0 { pal.ink } else if i == 5 { pal.accent2 } else { pal.muted };
            self.fonts.draw_text(fb, *face, s, (if i == 0 { 11.0 } else { 10.0 }) * scale, r.x + pad + 8, cy + 6 + i as i32 * line_h, cw - 14, 16, col);
        }
        cy += card_h + 8;

        // CSS / design token readout
        let css = format!("border-radius: {radius:.0}px;");
        self.fonts.draw_text(fb, 2, &css, 9.6 * scale, r.x + pad, cy, cw, 14, pal.muted);
        cy += (16.0 * scale) as i32;
        fb.fill_rect(r.x + pad, cy, cw, 1, pal.divider);
        cy += 8;

        // Layers tree
        self.fonts.draw_text(fb, 1, l.t("LAPISAN", "LAYERS"), 10.0 * scale, r.x + pad, cy, cw, 16, pal.accent);
        cy += (18.0 * scale) as i32;
        let row_h = (24.0 * scale) as i32;
        let mut rows: Vec<(NodeId, i32)> = Vec::new();
        let page_kids = self.doc.node(self.ids.page).map(|n| n.children.clone()).unwrap_or_default();
        let expand = match self.focus {
            Focus::Components => self.ids.components,
            Focus::Dashboard => self.ids.dashboard,
            _ => self.ids.mobile,
        };
        for top in page_kids {
            rows.push((top, 0));
            if top == expand {
                for c in self.doc.node(top).map(|n| n.children.clone()).unwrap_or_default() {
                    rows.push((c, 1));
                }
            }
        }
        for (id, depth) in rows {
            if cy + row_h > r.y + r.h - 6 {
                break;
            }
            let Some(n) = self.doc.node(id) else { continue };
            let active = self.selected == Some(id);
            let row = UiRect::new(r.x + pad, cy, cw, row_h);
            if active {
                fb.fill_round_rect(row.x, row.y, row.w, row.h, 5, pal.accent, None);
            }
            let ind = depth * 14;
            let tag = kind_tag(&n.kind);
            let fg = if active { pal.accent_ink } else if depth == 0 { pal.ink } else { pal.muted };
            self.fonts.draw_text(fb, 2, tag, 9.0 * scale, row.x + 6 + ind, row.y + 5, 30, 14, if active { pal.accent_ink } else { pal.accent2 });
            self.fonts.draw_text(fb, if depth == 0 { 1 } else { 0 }, &n.name, 10.4 * scale, row.x + 36 + ind, row.y + 4, row.w - 42 - ind, 16, fg);
            self.hits.push((row, Action::Select(id)));
            cy += row_h + 2;
        }
    }
}

fn kind_label(k: &NodeKind) -> &'static str {
    match k {
        NodeKind::Frame => "Frame",
        NodeKind::Rectangle => "Rectangle",
        NodeKind::Ellipse { .. } => "Ellipse",
        NodeKind::Polygon { .. } => "Polygon",
        NodeKind::Star { .. } => "Star",
        NodeKind::Text(_) => "Text (HarfRust)",
        NodeKind::BooleanOp { .. } => "Boolean Group",
        NodeKind::Component { .. } => "Component",
        NodeKind::Group => "Group",
        _ => "Layer",
    }
}

fn kind_tag(k: &NodeKind) -> &'static str {
    match k {
        NodeKind::Frame => "#",
        NodeKind::Rectangle => "[]",
        NodeKind::Ellipse { .. } => "()",
        NodeKind::Polygon { .. } | NodeKind::Star { .. } => "*",
        NodeKind::Text(_) => "T",
        NodeKind::BooleanOp { .. } => "BO",
        NodeKind::Component { .. } => "<>",
        _ => "-",
    }
}

fn draw_line(fb: &mut FrameBuf<'_>, x0: i32, y0: i32, x1: i32, y1: i32, col: [u8; 3]) {
    let steps = (x1 - x0).abs().max((y1 - y0).abs()).max(1);
    for i in 0..=steps {
        let t = i as f32 / steps as f32;
        // gentle S-curve for a prototype connector look
        let ease = t * t * (3.0 - 2.0 * t);
        let x = x0 as f32 + (x1 - x0) as f32 * t;
        let y = y0 as f32 + (y1 - y0) as f32 * ease;
        let (xi, yi) = (x.round() as i32, y.round() as i32);
        if xi >= 1 && yi >= 1 && xi < fb.width - 1 && yi < fb.height - 1 {
            fb.fill_rect(xi - 1, yi - 1, 2, 2, col);
        }
    }
}
