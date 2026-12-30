//! The canvas, the command line, the panel and the commands of CadCraft.

use cadcraft_color::Color;
use cadcraft_doc::{Entity, EntityKind, Handle, Lineweight, Space};
use cadcraft_engine::Input;
use cadcraft_engine::grips::{GripMode, stretch_shown};
use cadcraft_engine::snap::mode;
use cadcraft_geom::Vec2;
use craft_bz_app::{Cmd, Craft, CraftPalette, DeviceClass, Icon, Lang, Panel, Rect, RibbonBtn, RibbonColumn, Row, Slider, Tab, Ui, big, bz_win, group, save_document, stack};
use serde_json::json;

use crate::board::Board;
use crate::{sample, words};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Section {
    Object,
    Layers,
    Snap,
    Tools,
    Sheets,
}

const SECTIONS: [(Section, &str, &str); 5] = [
    (Section::Object, "Objek", "Object"),
    (Section::Layers, "Layer", "Layers"),
    (Section::Snap, "Tangkap", "Snap"),
    (Section::Tools, "Alat", "Tools"),
    (Section::Sheets, "Lembar", "Sheets"),
];

/// Example drawings: id, Indonesian, English.
pub const SAMPLES: [(&str, &str, &str); 6] = [
    ("empty", "Kosong", "Empty"),
    ("house", "Rumah 36", "House"),
    ("gear", "Roda gigi", "Gear"),
    ("bracket", "Braket", "Bracket"),
    ("plan", "Denah kantor", "Floor plan"),
    ("apartment", "Apartemen", "Apartment"),
];

/// Commands: the engine's name, Indonesian, English.
const DRAW: [(&str, &str, &str); 12] = [
    ("line", "Garis", "Line"),
    ("pline", "Sambung", "Polyline"),
    ("circle", "Lingkaran", "Circle"),
    ("arc", "Busur", "Arc"),
    ("rectang", "Kotak", "Rectangle"),
    ("polygon", "Segi-n", "Polygon"),
    ("ellipse", "Elips", "Ellipse"),
    ("spline", "Kurva", "Spline"),
    ("-hatch", "Arsir", "Hatch"),
    ("donut", "Cincin", "Donut"),
    ("xline", "Garis bantu", "Xline"),
    ("point", "Titik", "Point"),
];
const EDIT: [(&str, &str, &str); 18] = [
    ("move", "Pindah", "Move"),
    ("copy", "Salin", "Copy"),
    ("rotate", "Putar", "Rotate"),
    ("scale", "Skala", "Scale"),
    ("mirror", "Cermin", "Mirror"),
    ("offset", "Sejajar", "Offset"),
    ("trim", "Potong", "Trim"),
    ("extend", "Perpanjang", "Extend"),
    ("fillet", "Lengkung", "Fillet"),
    ("erase", "Hapus", "Erase"),
    ("chamfer", "Serong", "Chamfer"),
    ("stretch", "Tarik", "Stretch"),
    ("arrayrect", "Larik baris", "Grid array"),
    ("arraypolar", "Larik putar", "Polar array"),
    ("explode", "Uraikan", "Explode"),
    ("join", "Gabung", "Join"),
    ("break", "Putus", "Break"),
    ("lengthen", "Panjang", "Lengthen"),
];
const NOTE: [(&str, &str, &str); 12] = [
    ("dimlinear", "Datar/tegak", "Linear"),
    ("dimaligned", "Miring", "Aligned"),
    ("dimradius", "Jari-jari", "Radius"),
    ("dimdiameter", "Garis tengah", "Diameter"),
    ("dimangular", "Sudut", "Angle"),
    ("dimcontinue", "Lanjutan", "Continue"),
    ("dimbaseline", "Dari dasar", "Baseline"),
    ("text", "Teks", "Text"),
    ("leader", "Keterangan", "Leader"),
    ("dist", "Jarak", "Distance"),
    ("area", "Luas", "Area"),
    ("list", "Rincian", "List"),
];

const SNAPS: [(u32, &str, &str); 10] = [
    (mode::END, "Ujung", "Endpoint"),
    (mode::MID, "Tengah", "Midpoint"),
    (mode::CEN, "Pusat", "Center"),
    (mode::INT, "Potongan", "Intersection"),
    (mode::QUA, "Kuadran", "Quadrant"),
    (mode::PER, "Tegak lurus", "Perpendicular"),
    (mode::TAN, "Singgung", "Tangent"),
    (mode::NOD, "Titik", "Node"),
    (mode::NEA, "Terdekat", "Nearest"),
    (mode::EXT, "Perpanjangan", "Extension"),
];

const AIDS: [(&str, &str, &str); 7] = [
    ("grid", "Kisi", "Grid"),
    ("snap", "Lompat kisi", "Grid snap"),
    ("ortho", "Tegak/datar", "Ortho"),
    ("polar", "Sudut polar", "Polar"),
    ("osnap", "Tangkap", "Object snap"),
    ("otrack", "Pelacakan", "Tracking"),
    ("lwdisplay", "Tebal garis", "Lineweight"),
];

const ACI: [u8; 13] = [7, 1, 30, 2, 3, 4, 5, 6, 32, 140, 200, 8, 252];
const WEIGHTS: [f64; 6] = [0.13, 0.18, 0.25, 0.35, 0.5, 0.7];
const LINES: [(&str, &str, &str); 5] = [("ByLayer", "Ikut layer", "ByLayer"), ("Continuous", "Utuh", "Solid"), ("DASHED", "Putus-putus", "Dashed"), ("CENTER", "Sumbu", "Center"), ("HIDDEN", "Tersembunyi", "Hidden")];

#[derive(Clone, Debug, PartialEq)]
pub enum Act {
    /// Start a command of the engine.
    Run(&'static str),
    /// One of the words the running command offers.
    Word(String),
    Enter,
    Cancel,
    Sample(usize),
    Section(Section),
    Aid(&'static str),
    Osnap(u32),
    Layer(String),
    /// A switch of the current layer.
    Flag(&'static str),
    NewLayer,
    DropLayer,
    ToLayer,
    ByLayer,
    Color(u8),
    Weight(usize),
    Line(usize),
    All,
    Same,
    Hand,
    Sheet(String),
    NewSheet,
    Fit,
    Zoom(f64),
    Export(&'static str),
}

enum Grab {
    Pan(i32, i32),
    Grip { object: Handle, index: usize },
    /// Pressed here for a point or a selection; `window`: this press began a window.
    Press { at: (i32, i32), window: bool },
}

pub struct CadCraft {
    pub b: Board,
    pub section: Section,
    /// What is typed on the command line.
    pub line: String,
    grab: Option<Grab>,
    hand: bool,
    pointer: Option<(i32, i32)>,
    under: Option<Handle>,
    dark: bool,
    file: String,
    news: Option<String>,
}

fn name<'t>(list: &[(&'t str, &'t str, &'t str)], id: &str, l: Lang) -> &'t str {
    list.iter().find(|x| x.0 == id).map_or("", |x| if l.is_en() { x.2 } else { x.1 })
}

fn number(v: f64) -> String {
    let s = format!("{v:.2}");
    s.trim_end_matches('0').trim_end_matches('.').to_string()
}

impl CadCraft {
    fn said(&mut self, r: Result<(), String>, l: Lang) -> String {
        match r {
            Ok(()) => self.b.said(1).pop().map(|s| words::question(&s, l.is_en())).unwrap_or_default(),
            Err(e) => format!("{}: {e}", l.t("Tidak bisa", "Cannot")),
        }
    }

    /// Set one property of the selected objects.
    fn property(&mut self, key: &str, v: serde_json::Value, l: Lang) -> String {
        match self.b.run("properties.set", json!({ key: v })) {
            Ok(r) => format!("{} {}", r["changed"].as_u64().unwrap_or(0), l.t("objek diubah", "objects changed")),
            Err(e) => format!("{}: {e}", l.t("Tidak bisa", "Cannot")),
        }
    }

    fn layer_name(&self) -> String {
        self.b.s.current_common().layer
    }

    pub fn aid(&self, id: &str) -> bool {
        let s = self.b.s.drafting_settings();
        match id {
            "grid" => s.gridmode,
            "snap" => s.snapmode,
            "ortho" => s.orthomode,
            "polar" => s.polarmode,
            "osnap" => s.osmode & mode::OFF == 0 && s.osmode != 0,
            "otrack" => s.otrack,
            _ => s.lwdisplay,
        }
    }

    /// Length and area of an object, where it has them.
    pub fn measure(e: &Entity) -> (Option<f64>, Option<f64>) {
        let turn = |a: f64| a.rem_euclid(std::f64::consts::TAU);
        match &e.kind {
            EntityKind::Line(x) => (Some(x.a.xy().dist(x.b.xy())), None),
            EntityKind::Circle(c) => (Some(std::f64::consts::TAU * c.radius), Some(std::f64::consts::PI * c.radius * c.radius)),
            EntityKind::Arc(a) => (Some(a.radius * turn(a.end - a.start)), None),
            EntityKind::LwPolyline(p) => {
                let n = p.vertices.len();
                let (mut len, mut area) = (0.0, 0.0);
                for i in 0..if p.closed { n } else { n.saturating_sub(1) } {
                    let (a, b) = (&p.vertices[i], &p.vertices[(i + 1) % n]);
                    let chord = a.p.dist(b.p);
                    area += (a.p.x * b.p.y - b.p.x * a.p.y) / 2.0;
                    if a.bulge.abs() > 1e-9 {
                        let sweep = 4.0 * a.bulge.atan();
                        let r = chord / (2.0 * (sweep / 2.0).sin().abs()).max(1e-12);
                        len += r * sweep.abs();
                        area += r * r * (sweep - sweep.sin()) / 2.0;
                    } else {
                        len += chord;
                    }
                }
                (Some(len), p.closed.then_some(area.abs()))
            }
            _ => (None, None),
        }
    }

    fn draw_canvas(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        self.dark = ui.dark;
        self.b.place(area);
        let (w, h) = (area.w.max(1) as usize, area.h.max(1) as usize);
        let picture = self.b.picture(ui.dark);
        ui.image(area, w, h, picture, area);
        let (acc, acc2, ink) = (ui.pal.accent, ui.pal.accent2, ui.pal.ink);
        let dark = ui.dark;
        let prompting = self.b.s.prompting();
        // what the pointer is on, with the piece that TRIM would take away
        if let Some(h) = self.under
            && self.grab.is_none()
        {
            let part = self.b.s.highlight(h, self.b.raw);
            let c = if part.is_some() { [239, 68, 68] } else { acc2 };
            let objects = part.or_else(|| self.b.doc().entity(h).map(|e| vec![(**e).clone()])).unwrap_or_default();
            for (l, _) in self.b.lines(&objects, dark) {
                ui.polyline(&l, 2.0, c, area);
            }
        }
        let selected = self.b.selected();
        if selected.len() <= 400 {
            for (l, _) in self.b.lines(&selected, dark) {
                ui.polyline(&l, 2.0, acc, area);
            }
        }
        if let Some(Grab::Grip { object, index }) = self.grab {
            let shown = self.b.doc().entity(object).and_then(|e| stretch_shown(self.b.doc(), e, index, self.b.at, None));
            for (l, _) in self.b.lines(&shown.into_iter().collect::<Vec<_>>(), dark) {
                ui.polyline(&l, 2.0, acc2, area);
            }
        }
        let grips = self.b.grips();
        for (_, _, p) in &grips {
            ui.handle(p.0, p.1, acc, area);
        }
        let Some((mx, my)) = self.pointer.filter(|p| area.contains(p.0, p.1)) else { return };
        if prompting {
            for (l, c) in self.b.lines(&self.b.s.preview(self.b.at), dark) {
                ui.polyline(&l, 1.4, c, area);
            }
            for (a, b) in self.b.paths() {
                let long = ((a.0 - b.0).powi(2) + (a.1 - b.1).powi(2)).sqrt().max(1.0);
                let n = (long / 8.0).min(600.0) as i32;
                for i in 0..n {
                    let t = f64::from(i) * 8.0 / long;
                    let (x, y) = (a.0 + (b.0 - a.0) * t, a.1 + (b.1 - a.1) * t);
                    if area.contains(x as i32, y as i32) {
                        ui.fb.fill_rect(x as i32, y as i32, 2, 1, acc2);
                    }
                }
            }
        }
        if let Some(pw) = &self.b.s.pending_window {
            let (a, b) = (self.b.to_screen(pw.corner), (f64::from(mx), f64::from(my)));
            let crossing = b.0 < a.0;
            let c = if crossing { [34, 197, 94] } else { [59, 130, 246] };
            let r = Rect::new(a.0.min(b.0) as i32, a.1.min(b.1) as i32, (a.0 - b.0).abs() as i32, (a.1 - b.1).abs() as i32);
            let (x, y) = (r.x.max(area.x), r.y.max(area.y));
            let (x1, y1) = ((r.x + r.w).min(area.x + area.w), (r.y + r.h).min(area.y + area.h));
            if x1 > x && y1 > y {
                ui.fb.fill_rect_alpha(x, y, x1 - x, y1 - y, c, 45);
            }
            ui.frame(r, c, area);
        }
        // the crosshair, and a box to pick with when objects are wanted
        let at = self.b.to_screen(self.b.at);
        let (cx, cy) = (at.0 as i32, at.1 as i32);
        let wants_point = self.b.wants_point();
        let arm = if wants_point { area.w + area.h } else { 14 };
        let cross = craft_bz_app::mix(ink, ui.pal.desk, 0.35);
        for (x, y, w, h) in [(cx - arm, cy, arm - 4, 1), (cx + 5, cy, arm, 1), (cx, cy - arm, 1, arm - 4), (cx, cy + 5, 1, arm)] {
            let (x0, y0) = (x.max(area.x), y.max(area.y));
            let (x1, y1) = ((x + w).min(area.x + area.w), (y + h).min(area.y + area.h));
            if x1 > x0 && y1 > y0 {
                ui.fb.fill_rect(x0, y0, x1 - x0, y1 - y0, cross);
            }
        }
        if !wants_point {
            ui.frame(Rect::new(cx - 4, cy - 4, 9, 9), cross, area);
        }
        let mut tag = String::new();
        if let Some(hit) = &self.b.snap {
            let r = Rect::new(cx - 6, cy - 6, 13, 13);
            ui.frame(r, [34, 197, 94], area);
            ui.frame(Rect::new(r.x + 1, r.y + 1, r.w - 2, r.h - 2), [34, 197, 94], area);
            tag = SNAPS.iter().find(|s| hit.mode & s.0 != 0).map_or(hit.name, |s| ui.lang.t(s.1, s.2)).to_string();
        }
        if prompting {
            let v = self.b.s.live_value(self.b.at).or_else(|| {
                let base = self.b.s.current_prompt()?.base?;
                let d = self.b.at - base;
                Some(format!("{} < {:.0}°", number(d.len()), d.y.atan2(d.x).to_degrees().rem_euclid(360.0)))
            });
            if let Some(v) = v {
                tag = if tag.is_empty() { v } else { format!("{tag} · {v}") };
            }
        }
        if !tag.is_empty() {
            let size = ui.px(9.5) as f32;
            let w = ui.text_width(2, &tag, size) + 10;
            let r = Rect::new((cx + 14).min(area.x + area.w - w - 2), (cy + 16).min(area.y + area.h - 20), w, 17);
            ui.fb.fill_rect(r.x, r.y, r.w, r.h, ui.pal.card);
            ui.frame(r, ui.pal.border, area);
            ui.text_mid(2, &tag, size, r, ink);
        }
    }

    fn draw_line(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let l = ui.lang;
        ui.fb.fill_rect(area.x, area.y, area.w, area.h, ui.pal.card);
        ui.fb.fill_rect(area.x, area.y, area.w, 1, ui.pal.border);
        let row = ui.px(17.0);
        let size = ui.px(10.0) as f32;
        let rows = ((area.h - 6) / row).max(1);
        let mut said = self.b.said(rows as usize - 1);
        if said.is_empty() {
            said = vec![
                l.t("Ketik perintah seperti LINE, C, atau TRIM, atau pilih dari Ribbon.", "Type a command such as LINE, C or TRIM, or pick one from the Ribbon.").into(),
                l.t("Klik kanan = Enter. Roda mouse = zoom. Ctrl+seret = geser.", "Right click = Enter. Mouse wheel = zoom. Ctrl+drag = pan.").into(),
            ];
            said.truncate(rows as usize - 1);
        }
        for (i, s) in said.iter().enumerate() {
            ui.text(2, &words::question(s, l.is_en()), size, area.x + 10, area.y + 4 + i as i32 * row, area.w - 20, ui.pal.muted);
        }
        let y = area.y + 4 + (rows - 1) * row;
        let (mut text, mut words_offered) = (l.t("Perintah:", "Command:").to_string(), Vec::new());
        if let Some(p) = self.b.s.current_prompt() {
            let id = self.b.s.active_command_id().unwrap_or("").trim_start_matches('-').to_uppercase();
            text = format!("{id}  {}", words::question(&p.message, l.is_en()));
            if let Some(d) = &p.default {
                text += &format!(" <{d}>");
            }
            text.push(':');
            words_offered = p.keywords;
        }
        let w = ui.text_width(2, &text, size).min(area.w * 6 / 10);
        ui.text(2, &text, size, area.x + 10, y, w + 2, ui.pal.ink);
        let mut x = area.x + 16 + w;
        let typed = format!("{}_", self.line);
        let tw = ui.text_width(2, &typed, size);
        ui.text(2, &typed, size, x, y, area.w / 3, ui.pal.accent);
        x += tw + 10;
        if self.b.s.prompting() {
            let mut chips: Vec<(String, Act)> = words_offered.into_iter().map(|k| (k.clone(), Act::Word(k))).collect();
            chips.insert(0, ("Enter".into(), Act::Enter));
            chips.insert(1, ("Esc".into(), Act::Cancel));
            let small = ui.px(9.0) as f32;
            for (s, a) in chips {
                let w = ui.text_width(1, &s, small) + 12;
                if x + w > area.x + area.w - 4 {
                    break;
                }
                let r = Rect::new(x, y - 2, w, row - 1);
                ui.button(r, "", false, a);
                ui.text_mid(1, &s, small, r, ui.pal.ink);
                x += w + 4;
            }
        }
    }

    fn object_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let all = self.b.selected();
        let d = self.b.doc();
        let act = |a| Cmd::App(a);
        if all.is_empty() {
            p.card(&[l.t("Tidak ada yang terpilih", "Nothing is selected").into(), l.t("Klik objek, atau seret kotak.", "Click an object, or drag a box.").into()]);
            p.title(l.t("GAMBAR", "DRAWING"));
            let e = d.extents(&Space::Model);
            p.card(&[format!("{} {}", d.model.len(), l.t("objek", "objects")), if e.is_empty() { "-".into() } else { format!("{} x {}", number(e.width()), number(e.height())) }]);
            let mut kinds: Vec<(&str, usize)> = Vec::new();
            for e in d.model.iter() {
                let k = e.kind.type_name();
                match kinds.iter_mut().find(|x| x.0 == k) {
                    Some(x) => x.1 += 1,
                    None => kinds.push((k, 1)),
                }
            }
            kinds.sort_by_key(|k| std::cmp::Reverse(k.1));
            p.list(kinds.into_iter().take(9).map(|(k, n)| Row { note: n.to_string(), ..Row::new(words::kind(k, l.is_en())) }).collect());
            p.chips(&[(l.t("Pilih semua", "Select all").into(), false, act(Act::All))]);
            return;
        }
        let first = &all[0];
        let kind = words::kind(first.kind.type_name(), l.is_en()).to_string();
        let title = if all.len() == 1 { kind } else { format!("{} {}", all.len(), l.t("objek", "objects")) };
        let (mut len, mut area) = (0.0, 0.0);
        for e in &all {
            let m = Self::measure(e);
            len += m.0.unwrap_or(0.0);
            area += m.1.unwrap_or(0.0);
        }
        let mut lines = vec![title, format!("layer {}", first.common.layer)];
        if len > 0.0 {
            lines.push(format!("{} {}", l.t("panjang", "length"), number(len)));
        }
        if area > 0.0 {
            lines.push(format!("{} {}", l.t("luas", "area"), number(area)));
        }
        p.card(&lines);
        if let [one] = all.as_slice() {
            let near = |v: f64| (0.0, (v * 2.0).max(1e-3));
            match &one.kind {
                EntityKind::Circle(c) => p.slider(Slider { id: "radius", label: l.t("Jari-jari", "Radius"), value: c.radius, range: near(c.radius), default: c.radius, digits: 1 }),
                EntityKind::Arc(c) => p.slider(Slider { id: "radius", label: l.t("Jari-jari", "Radius"), value: c.radius, range: near(c.radius), default: c.radius, digits: 1 }),
                EntityKind::Text(t) => {
                    p.card(&[t.value.clone()]);
                    p.slider(Slider { id: "height", label: l.t("Tinggi huruf", "Text height"), value: t.height, range: near(t.height), default: t.height, digits: 1 });
                }
                EntityKind::Dimension(m) => p.card(&[format!("{} {}", l.t("ukuran", "measures"), number(m.measurement))]),
                _ => {}
            }
        }
        p.title(l.t("WARNA", "COLOR"));
        self.colors(p, first.common.color);
        p.title(l.t("GARIS", "LINE"));
        let lines: Vec<_> = LINES.iter().enumerate().map(|(i, x)| (l.t(x.1, x.2).to_string(), first.common.linetype.eq_ignore_ascii_case(x.0), act(Act::Line(i)))).collect();
        p.chips(&lines);
        let weights: Vec<_> = WEIGHTS.iter().enumerate().map(|(i, w)| (format!("{w}"), first.common.lineweight == Lineweight::Mm100((w * 100.0).round() as u16), act(Act::Weight(i)))).collect();
        p.chips(&weights);
        p.chips(&[
            (l.t("Ke layer aktif", "To current layer").into(), false, act(Act::ToLayer)),
            (l.t("Pilih serupa", "Select similar").into(), false, act(Act::Same)),
            (l.t("Hapus", "Erase").into(), false, act(Act::Run("erase"))),
        ]);
    }

    fn colors(&self, p: &mut Panel<'_, '_, Act>, now: Color) {
        let l = p.ui.lang;
        let back = if self.dark { crate::board::DARK } else { crate::board::LIGHT };
        let all: Vec<_> = ACI
            .iter()
            .map(|c| {
                let r = cadcraft_color::display_rgb(cadcraft_color::aci_rgb(*c), *c == 7, back);
                ([r.0, r.1, r.2], now == Color::Index(*c), Cmd::App(Act::Color(*c)))
            })
            .collect();
        p.swatches(&all);
        p.chips(&[(l.t("Ikut layer", "ByLayer").into(), now == Color::ByLayer, Cmd::App(Act::ByLayer))]);
    }

    fn layers_panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let d = self.b.doc();
        let now = self.layer_name();
        let back = if self.dark { crate::board::DARK } else { crate::board::LIGHT };
        let rows: Vec<_> = d
            .layers
            .iter()
            .map(|x| {
                let c = cadcraft_color::display_rgb(x.color.resolve(x.color, x.color), x.color == Color::Index(7), back);
                let n = d.model.iter().filter(|e| e.common.layer.eq_ignore_ascii_case(&x.name)).count();
                let mut note = n.to_string();
                if x.locked {
                    note = format!("{} {n}", l.t("kunci", "locked"));
                }
                if x.frozen {
                    note = format!("{} {n}", l.t("beku", "frozen"));
                }
                Row { note, color: Some([c.0, c.1, c.2]), on: x.on && !x.frozen, selected: x.name.eq_ignore_ascii_case(&now), action: Some(Cmd::App(Act::Layer(x.name.clone()))), ..Row::new(x.name.clone()) }
            })
            .collect();
        p.title(&format!("LAYER ({})", rows.len()));
        p.list(rows);
        let Some(x) = d.layer(&now).cloned() else { return };
        p.chips(&[
            (l.t("Tampil", "On").into(), x.on, Cmd::App(Act::Flag("on"))),
            (l.t("Beku", "Frozen").into(), x.frozen, Cmd::App(Act::Flag("frozen"))),
            (l.t("Terkunci", "Locked").into(), x.locked, Cmd::App(Act::Flag("locked"))),
            (l.t("Dicetak", "Plot").into(), x.plot, Cmd::App(Act::Flag("plot"))),
        ]);
        p.slider(Slider { id: "layer.clear", label: l.t("Tembus pandang %", "Transparency %"), value: f64::from(x.transparency), range: (0.0, 90.0), default: 0.0, digits: 0 });
        p.chips(&[("+ Layer".into(), false, Cmd::App(Act::NewLayer)), (l.t("Hapus layer", "Delete layer").into(), false, Cmd::App(Act::DropLayer))]);
        if self.b.s.selection().is_empty() {
            p.title(l.t("WARNA LAYER", "LAYER COLOR"));
            self.colors(p, x.color);
        }
    }
}

impl Craft for CadCraft {
    type Act = Act;
    const NAME: &'static str = "CadCraft";
    const VERSION: &'static str = "0.22.1";
    const BADGE: &'static str = "Cd";
    const OPENS: &'static [&'static str] = &["dxf", "dwg", "dwt", "svg", "pdf"];

    fn new(l: Lang) -> Self {
        let mut c = Self {
            b: Board::new(),
            section: Section::Layers,
            line: String::new(),
            grab: None,
            hand: false,
            pointer: None,
            under: None,
            dark: true,
            file: String::new(),
            news: None,
        };
        c.act(Act::Sample(1), l);
        c
    }

    fn palette(dark: bool) -> CraftPalette {
        if dark { CraftPalette::new(true, [56, 189, 248], [251, 191, 36]) } else { CraftPalette::new(false, [2, 119, 189], [217, 119, 6]) }
    }

    fn subtitle(&self, l: Lang) -> String {
        format!("{} · {} {}", self.file, self.b.doc().entity_count(), l.t("objek", "objects"))
    }

    fn quick(&self) -> (Icon, Act) {
        (Icon::PageLandscape, Act::Fit)
    }

    fn tabs(&self, l: Lang, _device: DeviceClass) -> Vec<Tab<Act>> {
        let b = big::<Act>;
        let large = |x: RibbonBtn<Cmd<Act>>| RibbonColumn::Large(x);
        let two = |top: Vec<_>, bottom: Vec<_>| RibbonColumn::Cluster2 { top, bottom };
        let tab = |title: &str, is_file: bool, groups| Tab { title: title.into(), is_file, groups };
        let running = self.b.s.active_command_id().unwrap_or("").to_string();
        let cmd = |list: &[(&'static str, &'static str, &'static str)], id: &'static str, w: i32| b(name(list, id, l), Icon::None, w, Act::Run(id)).active(running == id);
        let start = |i: usize, w: i32| b(l.t(SAMPLES[i].1, SAMPLES[i].2), Icon::None, w, Act::Sample(i));
        let sec = |i: usize, w: i32| b(l.t(SECTIONS[i].1, SECTIONS[i].2), Icon::None, w, Act::Section(SECTIONS[i].0)).active(self.section == SECTIONS[i].0);
        let aid = |id: &'static str, w: i32| b(name(&AIDS, id, l), Icon::None, w, Act::Aid(id)).active(self.aid(id));
        let out = |name: &str, ext: &'static str| b(name, Icon::None, 50, Act::Export(ext));
        vec![
            tab(
                l.t("Berkas", "File"),
                true,
                vec![
                    group(l.t("Mulai", "Start"), vec![two(vec![start(0, 78), start(1, 78), start(2, 78)], vec![start(3, 78), start(4, 88), start(5, 82)])]),
                    group(l.t("Simpan", "Save"), vec![large(b("DXF", Icon::Save, 50, Act::Export("dxf"))), large(b("DWG", Icon::Save, 50, Act::Export("dwg")))]),
                    group(l.t("Cetak & ekspor", "Plot & export"), vec![large(b("PDF", Icon::Pdf, 50, Act::Export("pdf"))), stack(out("SVG", "svg"), out("PNG", "png"))]),
                ],
            ),
            tab(
                l.t("Beranda", "Home"),
                false,
                vec![
                    group(
                        l.t("Gambar", "Draw"),
                        vec![
                            large(b(l.t("Garis", "Line"), Icon::Line, 48, Act::Run("line")).active(running == "line")),
                            two(
                                vec![cmd(&DRAW, "pline", 62), cmd(&DRAW, "circle", 70), cmd(&DRAW, "rectang", 66)],
                                vec![cmd(&DRAW, "arc", 62), cmd(&DRAW, "ellipse", 70), cmd(&DRAW, "-hatch", 66)],
                            ),
                        ],
                    ),
                    group(
                        l.t("Ubah", "Modify"),
                        vec![two(
                            vec![cmd(&EDIT, "move", 58), cmd(&EDIT, "copy", 58), cmd(&EDIT, "rotate", 58), cmd(&EDIT, "scale", 58), cmd(&EDIT, "mirror", 62)],
                            vec![cmd(&EDIT, "offset", 58), cmd(&EDIT, "trim", 58), cmd(&EDIT, "extend", 76), cmd(&EDIT, "fillet", 66), cmd(&EDIT, "erase", 52)],
                        )],
                    ),
                ],
            ),
            tab(
                l.t("Anotasi", "Annotate"),
                false,
                vec![
                    group(
                        l.t("Ukuran", "Dimension"),
                        vec![two(
                            vec![cmd(&NOTE, "dimlinear", 80), cmd(&NOTE, "dimradius", 66), cmd(&NOTE, "dimangular", 60)],
                            vec![cmd(&NOTE, "dimaligned", 60), cmd(&NOTE, "dimdiameter", 86), cmd(&NOTE, "dimcontinue", 66)],
                        )],
                    ),
                    group(l.t("Tulisan", "Text"), vec![stack(cmd(&NOTE, "text", 76), cmd(&NOTE, "leader", 76))]),
                    group(l.t("Hitung", "Measure"), vec![two(vec![cmd(&NOTE, "dist", 56), cmd(&NOTE, "area", 56)], vec![cmd(&NOTE, "list", 62)])]),
                ],
            ),
            tab(
                l.t("Susun", "Arrange"),
                false,
                vec![
                    group(l.t("Larik", "Array"), vec![stack(cmd(&EDIT, "arrayrect", 80), cmd(&EDIT, "arraypolar", 80))]),
                    group(
                        l.t("Bentuk", "Shape"),
                        vec![two(vec![cmd(&EDIT, "chamfer", 64), cmd(&EDIT, "stretch", 58), cmd(&EDIT, "lengthen", 66)], vec![cmd(&EDIT, "explode", 64), cmd(&EDIT, "join", 60), cmd(&EDIT, "break", 58)])],
                    ),
                    group("Layer", vec![stack(b("+ Layer", Icon::None, 78, Act::NewLayer), b(l.t("Pindahkan", "Move here"), Icon::None, 78, Act::ToLayer)), large(sec(1, 52))]),
                ],
            ),
            tab(
                l.t("Tampilan", "View"),
                false,
                vec![
                    group("Zoom", vec![large(b(l.t("Pas", "Fit"), Icon::PageLandscape, 44, Act::Fit)), stack(b("+", Icon::ZoomIn, 48, Act::Zoom(1.25)), b("-", Icon::ZoomOut, 48, Act::Zoom(0.8))), large(b(l.t("Geser", "Pan"), Icon::None, 46, Act::Hand).active(self.hand))]),
                    group(l.t("Bantu", "Aids"), vec![two(vec![aid("grid", 74), aid("ortho", 78), aid("osnap", 80)], vec![aid("snap", 74), aid("polar", 78), aid("lwdisplay", 80)])]),
                    group("Panel", vec![two(vec![sec(0, 58), sec(1, 58)], vec![sec(2, 64), sec(4, 58)])]),
                ],
            ),
        ]
    }

    fn act(&mut self, a: Act, l: Lang) -> String {
        let empty = self.b.s.selection().is_empty();
        match a {
            Act::Run("erase") if !empty && !self.b.s.prompting() => {
                let n = self.b.s.selection().len();
                let r = self.b.run("erase.selection", json!({}));
                return match r {
                    Ok(_) => format!("{n} {}", l.t("objek dihapus", "objects erased")),
                    Err(e) => e,
                };
            }
            Act::Run(id) => {
                self.line.clear();
                self.hand = false;
                let r = self.b.start(id);
                if let Err(e) = r {
                    return format!("{}: {e}", l.t("Tidak bisa", "Cannot"));
                }
                return self.b.s.current_prompt().map(|p| words::question(&p.message, l.is_en())).unwrap_or_default();
            }
            Act::Word(k) => {
                self.line.clear();
                let r = self.b.s.input(Input::Keyword(k)).map_err(|e| e.to_string());
                return self.said(r, l);
            }
            Act::Enter => {
                let line = std::mem::take(&mut self.line);
                let r = if line.is_empty() { self.b.enter() } else { self.b.typed(&line) };
                return self.said(r, l);
            }
            Act::Cancel => {
                self.line.clear();
                self.hand = false;
                if !self.b.s.prompting() {
                    self.b.s.set_selection(Vec::new());
                }
                self.b.s.cancel();
                self.b.s.pending_window = None;
            }
            Act::Sample(i) => {
                let (id, a, b) = SAMPLES[i.min(SAMPLES.len() - 1)];
                let d = match id {
                    "house" => sample::house(),
                    "gear" => sample::gear(),
                    "bracket" => cadcraft_engine::sample::bracket(),
                    "plan" => cadcraft_engine::sample::floor_plan(),
                    "apartment" => match cadcraft_io::read(include_bytes!("../assets/apartment.dxf"), "apartment.dxf") {
                        Ok(d) => d,
                        Err(e) => return e.to_string(),
                    },
                    _ => cadcraft_doc::Drawing::new_metric(),
                };
                self.file = l.t(a, b).into();
                self.b.load(d, a);
                self.under = None;
                return l.t(a, b).into();
            }
            Act::Section(s) => self.section = s,
            Act::Aid(id) => {
                let on = !self.aid(id);
                if id == "osnap" && on && self.b.s.settings.osmode & 0x3fff == 0 {
                    self.b.s.settings.osmode = mode::END | mode::MID | mode::CEN | mode::INT;
                }
                if let Err(e) = self.b.run(id, json!({ "on": on })) {
                    return e;
                }
                return format!("{}: {}", name(&AIDS, id, l), if on { l.t("nyala", "on") } else { l.t("mati", "off") });
            }
            Act::Osnap(m) => self.b.s.settings.osmode ^= m,
            Act::Layer(n) => {
                if let Err(e) = self.b.run("layer.current", json!({ "name": n })) {
                    return e;
                }
                return format!("Layer {n}");
            }
            Act::Flag(key) => {
                let n = self.layer_name();
                let on = self.b.doc().layer(&n).is_some_and(|x| match key {
                    "on" => x.on,
                    "frozen" => x.frozen,
                    "locked" => x.locked,
                    _ => x.plot,
                });
                return self.b.run("layer.set", json!({ "name": n, key: !on })).err().unwrap_or_default();
            }
            Act::NewLayer => {
                let n = (1..).map(|i| format!("LAYER{i}")).find(|n| self.b.doc().layer(n).is_none()).unwrap_or_default();
                let color = ACI[self.b.doc().layers.len() % ACI.len()];
                self.section = Section::Layers;
                return match self.b.run("layer.new", json!({"name": n, "color": color, "current": true})) {
                    Ok(_) => format!("Layer {n}"),
                    Err(e) => e,
                };
            }
            Act::DropLayer => {
                let n = self.layer_name();
                let _ = self.b.run("layer.current", json!({"name": "0"}));
                return match self.b.run("layer.delete", json!({ "name": n })) {
                    Ok(_) => format!("{} {n}", l.t("Dihapus:", "Deleted:")),
                    Err(e) => {
                        let _ = self.b.run("layer.current", json!({ "name": n }));
                        e
                    }
                };
            }
            Act::ToLayer | Act::Same if empty => return l.t("Pilih objek dulu", "Select objects first").into(),
            Act::ToLayer => return self.property("layer", json!(self.layer_name()), l),
            Act::Same => {
                let hs: Vec<_> = self.b.s.selection().iter().map(|h| format!("{:X}", h.0)).collect();
                if let Err(e) = self.b.run("selectsimilar", json!({ "handles": hs })) {
                    return e;
                }
                return format!("{} {}", self.b.s.selection().len(), l.t("objek terpilih", "objects selected"));
            }
            Act::Color(_) | Act::ByLayer => {
                let c = if let Act::Color(c) = a { json!(c) } else { json!("ByLayer") };
                if !empty {
                    return self.property("color", c, l);
                }
                if self.section == Section::Layers && c.is_number() {
                    let n = self.layer_name();
                    return self.b.run("layer.set", json!({"name": n, "color": c})).err().unwrap_or_default();
                }
                return self.b.run("color", json!({ "color": c })).err().unwrap_or_default();
            }
            Act::Weight(i) => return self.property("lineweight", json!(WEIGHTS[i]), l),
            Act::Line(i) => {
                let n = LINES[i].0;
                if self.b.doc().linetype(n).is_none() && i > 1 {
                    let _ = self.b.run("linetype", json!({ "load": n }));
                }
                return self.property("linetype", json!(n), l);
            }
            Act::All => {
                let _ = self.b.run("selectall", json!({}));
                self.section = Section::Object;
                return format!("{} {}", self.b.s.selection().len(), l.t("objek terpilih", "objects selected"));
            }
            Act::Hand => self.hand = !self.hand,
            Act::Sheet(n) => {
                let r = self.b.run("layout.set", json!({ "name": n }));
                self.b.fill_sheet();
                self.b.fit();
                return r.err().unwrap_or(n);
            }
            Act::NewSheet => {
                let r = self.b.run("layout.new", json!({}));
                return match r {
                    Ok(v) => {
                        let n = v["name"].as_str().unwrap_or_default().to_string();
                        self.act(Act::Sheet(n), l)
                    }
                    Err(e) => e,
                };
            }
            Act::Fit => self.b.fit(),
            Act::Zoom(k) => self.b.zoom(k, self.b.view().center),
            Act::Export(ext) => {
                return match self.b.export(ext).and_then(|b| save_document("GAMBAR", ext, &b).map(|p| (p, b.len()))) {
                    Ok((p, n)) => format!("{} {p} ({} KB)", l.t("Disimpan", "Saved"), n.div_ceil(1024)),
                    Err(e) => format!("{}: {e}", l.t("Gagal", "Failed")),
                };
            }
        }
        String::new()
    }

    fn draw(&mut self, ui: &mut Ui<'_, Act>, area: Rect) {
        let h = ui.px(if area.w < 480 { 40.0 } else { 57.0 }).min(area.h / 3);
        self.draw_canvas(ui, Rect::new(area.x, area.y, area.w, area.h - h));
        self.draw_line(ui, Rect::new(area.x, area.y + area.h - h, area.w, h));
    }

    fn panel(&mut self, p: &mut Panel<'_, '_, Act>) {
        let l = p.ui.lang;
        let chips: Vec<_> = SECTIONS.iter().map(|(s, id, en)| (l.t(id, en).to_string(), *s == self.section, Cmd::App(Act::Section(*s)))).collect();
        p.chips(&chips);
        let act = |a| Cmd::App(a);
        let running = self.b.s.active_command_id().unwrap_or("").to_string();
        let tools = |list: &[(&'static str, &'static str, &'static str)]| -> Vec<_> { list.iter().map(|x| (l.t(x.1, x.2).to_string(), running == x.0, act(Act::Run(x.0)))).collect() };
        match self.section {
            Section::Object => self.object_panel(p),
            Section::Layers => self.layers_panel(p),
            Section::Snap => {
                p.title(l.t("TITIK YANG DITANGKAP", "POINTS TO SNAP TO"));
                let m = self.b.s.settings.osmode;
                let chips: Vec<_> = SNAPS.iter().map(|x| (l.t(x.1, x.2).to_string(), m & x.0 != 0 && m & mode::OFF == 0, act(Act::Osnap(x.0)))).collect();
                p.chips(&chips);
                p.title(l.t("ALAT BANTU", "DRAFTING AIDS"));
                let chips: Vec<_> = AIDS.iter().map(|x| (l.t(x.1, x.2).to_string(), self.aid(x.0), act(Act::Aid(x.0)))).collect();
                p.chips(&chips);
                p.slider(Slider { id: "polar", label: l.t("Kelipatan sudut", "Angle step"), value: self.b.s.settings.polarang.to_degrees(), range: (5.0, 90.0), default: 90.0, digits: 0 });
                p.slider(Slider { id: "aperture", label: l.t("Jangkauan tangkap", "Snap reach"), value: self.b.s.settings.aperture, range: (4.0, 30.0), default: 10.0, digits: 0 });
            }
            Section::Tools => {
                p.title(l.t("GAMBAR", "DRAW"));
                p.chips(&tools(&DRAW));
                p.title(l.t("UBAH", "MODIFY"));
                p.chips(&tools(&EDIT));
                p.title(l.t("UKURAN DAN TEKS", "DIMENSIONS AND TEXT"));
                p.chips(&tools(&NOTE));
            }
            Section::Sheets => {
                let now = self.b.s.space();
                p.title(l.t("MODEL DAN LEMBAR CETAK", "MODEL AND SHEETS"));
                let mut names = vec!["Model".to_string()];
                names.extend(self.b.doc().paper_space_layouts().iter().map(|x| x.name.clone()));
                p.list(names.into_iter().map(|n| Row { selected: now.tab_name() == n, action: Some(act(Act::Sheet(n.clone()))), ..Row::new(n) }).collect());
                p.chips(&[(l.t("Lembar baru", "New sheet").into(), false, act(Act::NewSheet))]);
                p.title(l.t("MULAI DARI CONTOH", "START FROM AN EXAMPLE"));
                let chips: Vec<_> = SAMPLES.iter().enumerate().map(|(i, s)| (l.t(s.1, s.2).to_string(), false, act(Act::Sample(i)))).collect();
                p.chips(&chips);
            }
        }
    }

    fn status(&self, _l: Lang) -> String {
        format!("{}, {} · {} ms", number(self.b.at.x), number(self.b.at.y), self.b.draw_ms)
    }

    fn step(&mut self, back: bool) -> Option<(usize, usize)> {
        if self.b.s.prompting() {
            self.b.s.cancel();
        }
        (if back { self.b.s.undo() } else { self.b.s.redo() }).ok()??;
        self.under = None;
        self.b.s.state().ok().map(|s| (s.undo.len(), s.redo.len()))
    }

    fn slide(&mut self, id: &str, v: f64, first: bool) -> String {
        match id {
            "polar" => self.b.s.settings.polarang = v.round().max(1.0).to_radians(),
            "aperture" => self.b.s.settings.aperture = v,
            _ => {
                // the changes of one drag are one step to undo
                if !first {
                    let sel = self.b.s.selection();
                    let _ = self.b.s.undo();
                    self.b.s.set_selection(sel);
                }
                let r = if id == "layer.clear" {
                    let n = self.layer_name();
                    self.b.run("layer.set", json!({"name": n, "transparency": v.round() as u8}))
                } else {
                    self.b.run("properties.set", json!({ id: v.max(1e-3) }))
                };
                return r.err().unwrap_or_default();
            }
        }
        String::new()
    }

    fn down(&mut self, x: i32, y: i32, mods: u8, l: Lang) -> Option<String> {
        if !self.b.area.contains(x, y) {
            return None;
        }
        self.pointer = Some((x, y));
        if self.hand || mods & bz_win::MOD_CTRL != 0 {
            self.grab = Some(Grab::Pan(x, y));
            return None;
        }
        if let Some((object, index, _)) = self.b.grips().into_iter().find(|g| (g.2.0 - f64::from(x)).abs() < 7.0 && (g.2.1 - f64::from(y)).abs() < 7.0) {
            self.b.track_to(x, y, false);
            self.grab = Some(Grab::Grip { object, index });
            return None;
        }
        let shift = mods & bz_win::MOD_SHIFT != 0;
        self.b.track_to(x, y, shift);
        let had = self.b.s.pending_window.is_some();
        let running = self.b.s.prompting();
        let r = self.b.press(shift);
        self.grab = Some(Grab::Press { at: (x, y), window: !had && self.b.s.pending_window.is_some() });
        if !running && !self.b.s.selection().is_empty() {
            self.section = Section::Object;
        }
        self.under = None;
        match r {
            Err(e) => Some(format!("{}: {e}", l.t("Tidak bisa", "Cannot"))),
            Ok(()) if running => Some(self.said(Ok(()), l)),
            Ok(()) => Some(format!("{} {}", self.b.s.selection().len(), l.t("objek terpilih", "objects selected"))),
        }
    }

    fn down_other(&mut self, x: i32, y: i32, button: i32, l: Lang) -> Option<String> {
        if !self.b.area.contains(x, y) {
            return None;
        }
        Some(self.act(if button == bz_win::BUTTON_MIDDLE { Act::Fit } else { Act::Enter }, l))
    }

    fn drag(&mut self, x: i32, y: i32, mods: u8) -> bool {
        if self.pointer == Some((x, y)) {
            return false;
        }
        self.pointer = Some((x, y));
        if let Some(Grab::Pan(x0, y0)) = self.grab {
            self.b.pan(x - x0, y - y0);
            self.grab = Some(Grab::Pan(x, y));
            return true;
        }
        self.b.track_to(x, y, mods & bz_win::MOD_SHIFT != 0);
        if let Some(Grab::Grip { .. }) = self.grab {
            // a grip snaps like the point of a command does
            let ap = self.b.s.settings.aperture / self.b.scale();
            let osmode = self.b.s.settings.osmode;
            if osmode & mode::OFF == 0
                && let Some(hit) = cadcraft_engine::snap::osnap(self.b.doc(), &self.b.s.space(), self.b.raw, ap, osmode & !(mode::PER | mode::TAN | mode::PAR | mode::EXT), None, false)
            {
                (self.b.at, self.b.snap) = (hit.point, Some(hit));
            }
        }
        self.grab.is_some()
    }

    fn up(&mut self) {
        let r = match self.grab.take() {
            Some(Grab::Grip { object, index }) => {
                let from = self.b.s.grips_of(object).ok().and_then(|g| g.get(index).copied());
                let r = if from.is_some_and(|f| f.dist(self.b.at) * self.b.scale() > 2.0) { self.b.s.grip_edit(object, index, self.b.at, GripMode::Stretch).map_err(|e| e.to_string()) } else { Ok(()) };
                self.b.snap = None;
                r
            }
            Some(Grab::Press { at, window }) => {
                let (x, y) = self.pointer.unwrap_or(at);
                let far = (x - at.0).abs().max((y - at.1).abs()) > 12;
                // a drag gives both corners of a window, or both ends of a line
                if far && (window || self.b.wants_point() && self.b.s.current_prompt().is_some_and(|p| p.base.is_some())) {
                    self.b.press(false)
                } else {
                    if !self.b.s.prompting() {
                        self.b.s.idle_release();
                    }
                    Ok(())
                }
            }
            _ => Ok(()),
        };
        if !self.b.s.prompting() && !self.b.s.selection().is_empty() {
            self.section = Section::Object;
        }
        if let Err(e) = r {
            self.news = Some(format!("DRAW {e}"));
        }
    }

    fn hover(&mut self, x: i32, y: i32) -> bool {
        let was = self.pointer.filter(|p| self.b.area.contains(p.0, p.1)).is_some();
        self.pointer = Some((x, y));
        if !self.b.area.contains(x, y) {
            self.under = None;
            return was;
        }
        self.b.track_to(x, y, false);
        self.under = None;
        if !self.b.wants_point() && self.b.s.pending_window.is_none() && !self.hand {
            let ap = 5.0 / self.b.scale();
            self.under = self.b.s.pick_object(&self.b.s.space(), self.b.raw, ap).ok().flatten();
        }
        true
    }

    fn wheel(&mut self, dy: i32) {
        self.b.zoom(1.2f64.powi(dy.clamp(-5, 5)), if self.pointer.is_some_and(|p| self.b.area.contains(p.0, p.1)) { self.b.raw } else { self.b.view().center });
        if let Some((x, y)) = self.pointer {
            self.b.track_to(x, y, false);
        }
    }

    fn key(&mut self, key: u32, l: Lang) -> Option<String> {
        let (w, h) = (self.b.area.w / 8, self.b.area.h / 8);
        match key {
            bz_win::KEY_LEFT => self.b.pan(w, 0),
            bz_win::KEY_RIGHT => self.b.pan(-w, 0),
            bz_win::KEY_UP => self.b.pan(0, h),
            bz_win::KEY_DOWN => self.b.pan(0, -h),
            bz_win::KEY_HOME => self.b.fit(),
            bz_win::KEY_PGUP => self.b.zoom(1.25, self.b.view().center),
            bz_win::KEY_PGDN => self.b.zoom(0.8, self.b.view().center),
            _ => match char::from_u32(key)? {
                '\u{1b}' => return Some(self.act(Act::Cancel, l)),
                '\r' | '\n' => return Some(self.act(Act::Enter, l)),
                ' ' if !self.b.s.space_is_text(&self.line) => return Some(self.act(Act::Enter, l)),
                '\u{8}' | '\u{7f}' if self.line.is_empty() && !self.b.s.selection().is_empty() && !self.b.s.prompting() => return Some(self.act(Act::Run("erase"), l)),
                '\u{8}' | '\u{7f}' => drop(self.line.pop()),
                c if !c.is_control() => self.line.push(c),
                _ => return None,
            },
        }
        Some(String::new())
    }

    fn news(&mut self) -> Option<String> {
        self.news.take()
    }

    fn option(&mut self, opt: &str, value: &str, l: Lang) {
        match opt {
            "start" => {
                if let Some(i) = SAMPLES.iter().position(|s| s.0 == value) {
                    self.act(Act::Sample(i), l);
                }
            }
            "section" => {
                if let Some(s) = SECTIONS.iter().find(|s| s.2.eq_ignore_ascii_case(value)) {
                    self.section = s.0;
                }
            }
            // lines for the command line, with ; between them
            "type" => {
                for part in value.split(';') {
                    let r = if part.is_empty() { self.b.enter() } else { self.b.typed(part) };
                    if let Err(e) = r {
                        eprintln!("--type {part}: {e}");
                    }
                }
            }
            // center x, center y, height of the view
            "view" => {
                let v: Vec<f64> = value.split(',').filter_map(|v| v.parse().ok()).collect();
                if let [x, y, h] = v[..] {
                    self.b.set_view(Vec2::new(x, y), h);
                }
            }
            // where the pointer is, in the drawing
            "at" => {
                let v: Vec<f64> = value.split(',').filter_map(|v| v.parse().ok()).collect();
                if let [x, y] = v[..] {
                    let p = self.b.to_screen(Vec2::new(x, y));
                    self.hover(p.0 as i32, p.1 as i32);
                }
            }
            "layer" => drop(self.act(Act::Layer(value.into()), l)),
            "sheet" => drop(self.act(Act::Sheet(value.into()), l)),
            "aid" => {
                if let Some(a) = AIDS.iter().find(|a| a.0 == value) {
                    self.act(Act::Aid(a.0), l);
                }
            }
            "pick" => {
                let hs = self.b.doc().model.iter().filter(|e| e.common.layer.eq_ignore_ascii_case(value)).map(|e| e.handle).collect();
                self.b.s.set_selection(hs);
                self.section = Section::Object;
            }
            _ => {}
        }
    }

    fn open(&mut self, path: &str, l: Lang) -> Result<String, String> {
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path);
        let n = self.b.open(name, &std::fs::read(path).map_err(|e| e.to_string())?)?;
        self.file = name.into();
        self.under = None;
        Ok(format!("{name}: {n} {}, {} layer", l.t("objek", "objects"), self.b.doc().layers.len()))
    }

    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        self.b.export(ext)
    }

    fn selftest() -> i32 {
        crate::selftest::run()
    }
}
