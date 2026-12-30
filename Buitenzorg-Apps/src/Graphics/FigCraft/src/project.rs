//! FigCraft design document: a genuine `figcraft-doc` scene graph built in code — the
//! "Buitenzorg Mobile Banking & OS Design System" file with three frames (Mobile Home with Figma
//! Auto-Layout, Component Library with Boolean logo marks, Analytics Dashboard), laid out by
//! `figcraft-layout`, rendered by `figcraft-render` (tiny-skia CPU), exported by `figcraft-svg`
//! and `figcraft-pdf` (krilla).

use std::sync::OnceLock;

use figcraft_color::{Color, ColorStop, Gradient, GradientKind, Paint};
use figcraft_doc::{
    AutoLayout, BoolOp, Corners, CrossAlign, Document, Effect, EffectKind, LayoutMode, MainAlign, Node, NodeId,
    NodeKind, Shadow, Shared, Sizing, TextAlignH, TextData,
};
use figcraft_geom::Affine;
use figcraft_render::{Options, Pixmap, View};

const FONT_REG: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-Regular.ttf");
const FONT_BOLD: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/Inter-SemiBold.ttf");
const FONT_MONO: &[u8] = include_bytes!("../../../Office/GridCraft/fonts/JetBrainsMono-Regular.ttf");

/// Family + style names of the faces registered in `figcraft-text`'s font database.
#[derive(Clone, Debug)]
pub struct Faces {
    pub family: String,
    pub regular: String,
    pub bold_family: String,
    pub bold: String,
    pub mono_family: String,
    pub count: usize,
}

static FACES: OnceLock<Faces> = OnceLock::new();

/// Register the shared OFL Inter / JetBrains Mono faces with `figcraft_text::load_font_bytes`.
pub fn faces() -> &'static Faces {
    FACES.get_or_init(|| {
        let _ = figcraft_text::opt_out_of_system_fonts();
        let reg = figcraft_text::load_font_bytes(FONT_REG.to_vec());
        let bold = figcraft_text::load_font_bytes(FONT_BOLD.to_vec());
        let mono = figcraft_text::load_font_bytes(FONT_MONO.to_vec());
        let family = reg.first().cloned().unwrap_or_else(|| "Inter".into());
        let bold_family = bold.first().cloned().unwrap_or_else(|| family.clone());
        let mono_family = mono.first().cloned().unwrap_or_else(|| "JetBrains Mono".into());
        let pick = |fam: &str, want: &[&str], fallback: &str| -> String {
            let styles = figcraft_text::family_styles(fam);
            for w in want {
                if let Some(s) = styles.iter().find(|s| s.to_ascii_lowercase().replace(' ', "").contains(w)) {
                    return s.clone();
                }
            }
            styles.first().cloned().unwrap_or_else(|| fallback.into())
        };
        let regular = pick(&family, &["regular"], "Regular");
        let bold_style = pick(&bold_family, &["semibold", "bold"], "Regular");
        figcraft_text::clear_layout_cache();
        Faces { count: reg.len() + bold.len() + mono.len(), family, regular, bold_family, bold: bold_style, mono_family }
    })
}

pub fn rgb(hex: u32) -> Color {
    Color::from_rgba8((hex >> 16) as u8, (hex >> 8) as u8, hex as u8, 255)
}

fn lin(c1: Color, c2: Color, w: f64, h: f64) -> Paint {
    let mut g = Gradient {
        kind: GradientKind::Linear,
        stops: vec![ColorStop { position: 0.0, color: c1 }, ColorStop { position: 1.0, color: c2 }],
        from: (0.0, 0.0),
        to: (1.0, 1.0),
        width: (0.0, 1.0),
    };
    g.square_linear_width(w, h);
    Paint::gradient(g)
}

fn shadow(alpha: f32, dy: f64, blur: f64) -> Effect {
    Effect {
        kind: EffectKind::DropShadow(Shadow { color: Color::new(0.02, 0.04, 0.12, alpha), offset: (0.0, dy), radius: blur, ..Default::default() }),
        visible: true,
    }
}

/// Small scene builder over a `figcraft_doc::Document`.
pub struct Builder<'a> {
    pub doc: &'a mut Document,
}

impl Builder<'_> {
    #[allow(clippy::too_many_arguments)]
    pub fn node(&mut self, parent: NodeId, kind: NodeKind, name: &str, x: f64, y: f64, w: f64, h: f64, fill: Option<Paint>) -> NodeId {
        let id = self.doc.alloc_id();
        let mut n = Node::new(id, kind, name, w, h);
        n.transform = Affine::translate((x, y));
        if let Some(f) = fill {
            n.fills = vec![f];
        }
        self.doc.insert(n, parent, None).unwrap_or(id)
    }

    pub fn frame(&mut self, parent: NodeId, name: &str, x: f64, y: f64, w: f64, h: f64, fill: Paint, radius: f64) -> NodeId {
        let id = self.node(parent, NodeKind::Frame, name, x, y, w, h, Some(fill));
        self.radius(id, radius);
        id
    }

    pub fn rect(&mut self, parent: NodeId, name: &str, x: f64, y: f64, w: f64, h: f64, fill: Paint, radius: f64) -> NodeId {
        let id = self.node(parent, NodeKind::Rectangle, name, x, y, w, h, Some(fill));
        self.radius(id, radius);
        id
    }

    pub fn ellipse(&mut self, parent: NodeId, name: &str, x: f64, y: f64, d: f64, fill: Paint) -> NodeId {
        self.node(parent, NodeKind::Ellipse { start: 0.0, sweep: std::f64::consts::TAU, inner: 0.0 }, name, x, y, d, d, Some(fill))
    }

    pub fn radius(&mut self, id: NodeId, r: f64) {
        if let Some(n) = self.doc.node_mut(id) {
            n.corners = Corners { radii: [r; 4], ..Corners::default() };
        }
    }

    pub fn effect(&mut self, id: NodeId, e: Effect) {
        if let Some(n) = self.doc.node_mut(id) {
            n.effects.push(e);
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub fn text(&mut self, parent: NodeId, name: &str, s: &str, x: f64, y: f64, size: f64, bold: bool, color: Color) -> NodeId {
        let f = faces();
        let mut td = TextData::new(s);
        td.style.font_family = if bold { f.bold_family.clone() } else { f.family.clone() };
        td.style.font_style = if bold { f.bold.clone() } else { f.regular.clone() };
        td.style.font_size = size;
        td.align_h = TextAlignH::Left;
        let id = self.doc.alloc_id();
        let mut n = Node::new(id, NodeKind::Text(Shared::new(td)), name, 10.0, size * 1.3);
        n.transform = Affine::translate((x, y));
        n.fills = vec![Paint::solid(color)];
        if let Some((w, h)) = figcraft_text::auto_size(&n) {
            n.width = w;
            n.height = h;
        }
        self.doc.insert(n, parent, None).unwrap_or(id)
    }

    pub fn auto_layout(&mut self, id: NodeId, mode: LayoutMode, gap: f64, pad: f64, hug: bool) {
        if let Some(n) = self.doc.node_mut(id) {
            n.layout = Some(AutoLayout {
                mode,
                gap,
                padding: [pad; 4],
                main_align: MainAlign::Min,
                cross_align: CrossAlign::Center,
                ..AutoLayout::default()
            });
            if hug {
                n.child_layout.sizing_h = Sizing::Hug;
                n.child_layout.sizing_v = Sizing::Hug;
            }
        }
    }
}

/// Ids of the frames and key layers the UI drives.
#[derive(Clone, Debug)]
pub struct DesignIds {
    pub page: NodeId,
    pub mobile: NodeId,
    pub components: NodeId,
    pub dashboard: NodeId,
    pub hero: NodeId,
    pub actions: NodeId,
    pub tx_list: NodeId,
    pub logo_bool: NodeId,
    pub insert_zone: NodeId,
    pub kpis: Vec<NodeId>,
    pub buttons: Vec<NodeId>,
}

/// Build the full design system file.
pub fn build_design(id_lang: bool) -> (Document, DesignIds) {
    let mut doc = Document::new("Buitenzorg Mobile Banking & OS Design System");
    let page = doc.pages.first().copied().unwrap_or(NodeId(0));
    if let Some(p) = doc.node_mut(page) {
        p.name = if id_lang { "Sistem Desain" } else { "Design System" }.into();
        if let NodeKind::Page { background, .. } = &mut p.kind {
            *background = rgb(0x1B1F2A);
        }
    }
    let mut b = Builder { doc: &mut doc };
    let t = |id: &'static str, en: &'static str| if id_lang { id } else { en };

    let violet = rgb(0x8B5CF6);
    let emerald = rgb(0x10B981);
    let ink = rgb(0x0F172A);
    let muted = rgb(0x64748B);
    let white = Color::WHITE;

    // ── Frame 1: Mobile Home 390×780 ─────────────────────────────────────────────────────
    let mobile = b.frame(page, t("Beranda Seluler", "Mobile Home"), 0.0, 0.0, 390.0, 780.0, Paint::solid(rgb(0xF5F7FB)), 36.0);
    b.effect(mobile, shadow(0.35, 18.0, 40.0));
    b.text(mobile, "Status 9:41", "9:41", 28.0, 18.0, 14.0, true, ink);
    b.text(mobile, "Status 5G", "5G  •••  100%", 280.0, 18.0, 12.0, false, ink);
    b.text(mobile, t("Salam", "Greeting"), t("Selamat pagi, Sari", "Good morning, Sari"), 24.0, 58.0, 15.0, false, muted);
    b.text(mobile, t("Judul", "Title"), "Buitenzorg Bank", 24.0, 80.0, 26.0, true, ink);
    let avatar = b.ellipse(mobile, "Avatar", 322.0, 66.0, 44.0, lin(violet, emerald, 44.0, 44.0));
    let _ = avatar;
    b.text(mobile, "Avatar SR", "SR", 333.0, 78.0, 15.0, true, white);

    let hero = b.frame(mobile, t("Kartu Saldo", "Balance Card"), 20.0, 128.0, 350.0, 176.0, lin(rgb(0x7C3AED), rgb(0x059669), 350.0, 176.0), 24.0);
    b.effect(hero, shadow(0.45, 14.0, 28.0));
    b.ellipse(hero, "Orb A", 230.0, -60.0, 180.0, Paint::solid(Color::new(1.0, 1.0, 1.0, 0.10)));
    b.ellipse(hero, "Orb B", 270.0, 90.0, 120.0, Paint::solid(Color::new(1.0, 1.0, 1.0, 0.08)));
    b.text(hero, t("Label Saldo", "Balance Label"), t("Total Saldo", "Total Balance"), 22.0, 22.0, 13.0, false, Color::new(1.0, 1.0, 1.0, 0.8));
    b.text(hero, t("Nilai Saldo", "Balance Value"), "Rp 128.450.000", 22.0, 44.0, 30.0, true, white);
    b.text(hero, t("Kartu", "Card"), "•••• 4821   VISA", 22.0, 128.0, 14.0, false, Color::new(1.0, 1.0, 1.0, 0.85));
    let chip = b.rect(hero, "Chip +12.4%", 250.0, 124.0, 78.0, 26.0, Paint::solid(Color::new(1.0, 1.0, 1.0, 0.22)), 13.0);
    let _ = chip;
    b.text(hero, "Chip label", "▲ 12.4%", 262.0, 129.0, 12.0, true, white);

    // Quick actions — a real Figma auto-layout row (horizontal, gap 12, padding 0, hug).
    let actions = b.frame(mobile, t("Aksi Cepat (Auto Layout)", "Quick Actions (Auto Layout)"), 20.0, 322.0, 350.0, 84.0, Paint::solid(Color::TRANSPARENT), 0.0);
    b.auto_layout(actions, LayoutMode::Horizontal, 12.0, 0.0, true);
    let mut buttons = Vec::new();
    for (i, (lbl, c)) in [(t("Transfer", "Transfer"), violet), (t("Bayar", "Pay"), emerald), (t("Isi Ulang", "Top Up"), rgb(0xF59E0B)), (t("Lainnya", "More"), rgb(0x0EA5E9))].iter().enumerate() {
        let pill = b.frame(actions, &format!("Pill {}", i + 1), 0.0, 0.0, 78.0, 84.0, Paint::solid(white), 20.0);
        b.effect(pill, shadow(0.12, 6.0, 14.0));
        b.ellipse(pill, "Icon", 23.0, 12.0, 32.0, Paint::solid(*c));
        b.text(pill, "Label", lbl, 10.0, 54.0, 12.0, true, ink);
        buttons.push(pill);
    }

    // Transactions list — vertical auto layout stack.
    b.text(mobile, t("Judul Transaksi", "Transactions Title"), t("Transaksi Terakhir", "Recent Transactions"), 24.0, 424.0, 17.0, true, ink);
    let tx_list = b.frame(mobile, t("Daftar Transaksi (Auto Layout)", "Transactions (Auto Layout)"), 20.0, 456.0, 350.0, 220.0, Paint::solid(white), 20.0);
    b.auto_layout(tx_list, LayoutMode::Vertical, 6.0, 12.0, false);
    for (name, amt, c) in [
        (t("Kopi Kebun Raya", "Kebun Raya Coffee"), "- Rp 38.000", rgb(0xF97316)),
        (t("Gaji Desember", "December Salary"), "+ Rp 24.500.000", emerald),
        (t("KRL Bogor–Jakarta", "KRL Bogor–Jakarta"), "- Rp 6.000", rgb(0x0EA5E9)),
        (t("Listrik PLN", "PLN Electricity"), "- Rp 512.000", violet),
    ] {
        let row = b.frame(tx_list, name, 0.0, 0.0, 326.0, 44.0, Paint::solid(Color::TRANSPARENT), 0.0);
        b.ellipse(row, "Dot", 4.0, 6.0, 32.0, Paint::solid(c.with_alpha(0.18)));
        b.ellipse(row, "Dot core", 14.0, 16.0, 12.0, Paint::solid(c));
        b.text(row, "Name", name, 48.0, 12.0, 14.0, false, ink);
        b.text(row, "Amount", amt, 210.0, 12.0, 14.0, true, if amt.starts_with('+') { emerald } else { ink });
    }

    // Bottom tab bar
    let tabbar = b.frame(mobile, t("Bilah Tab", "Tab Bar"), 0.0, 700.0, 390.0, 80.0, Paint::solid(white), 0.0);
    b.effect(tabbar, shadow(0.10, -4.0, 16.0));
    for (i, lbl) in [t("Beranda", "Home"), t("Kartu", "Cards"), t("Statistik", "Stats"), t("Profil", "Profile")].iter().enumerate() {
        let x = 30.0 + i as f64 * 92.0;
        let col = if i == 0 { violet } else { rgb(0x94A3B8) };
        b.rect(tabbar, "Tab icon", x + 8.0, 14.0, 24.0, 24.0, Paint::solid(col), 7.0);
        b.text(tabbar, "Tab label", lbl, x, 44.0, 11.0, i == 0, col);
    }

    // ── Frame 2: Component Library ───────────────────────────────────────────────────────
    let components = b.frame(page, t("Pustaka Komponen", "Component Library"), 450.0, 0.0, 560.0, 780.0, Paint::solid(rgb(0xFFFFFF)), 28.0);
    b.effect(components, shadow(0.30, 16.0, 36.0));
    b.text(components, "Title", t("Komponen & Token", "Components & Tokens"), 32.0, 28.0, 24.0, true, ink);
    b.text(components, "Sub", "Buitenzorg Design System v0.21", 32.0, 62.0, 13.0, false, muted);

    // Buttons (primary / secondary / ghost)
    b.text(components, "Buttons H", t("Tombol", "Buttons"), 32.0, 100.0, 14.0, true, muted);
    let mut lib_buttons = Vec::new();
    for (i, (lbl, fill, fg)) in [
        (t("Utama", "Primary"), lin(violet, rgb(0x6D28D9), 140.0, 44.0), white),
        (t("Sekunder", "Secondary"), Paint::solid(rgb(0xD1FAE5)), rgb(0x047857)),
        (t("Hantu", "Ghost"), Paint::solid(rgb(0xF1F5F9)), ink),
    ]
    .into_iter()
    .enumerate()
    {
        let x = 32.0 + i as f64 * 166.0;
        let btn = b.node(components, NodeKind::Component { description: "Button".into(), props: Default::default(), prop_order: vec![] }, &format!("Button/{lbl}"), x, 126.0, 150.0, 46.0, Some(fill));
        b.radius(btn, 23.0);
        if i == 0 {
            b.effect(btn, shadow(0.25, 6.0, 14.0));
        }
        b.text(btn, "Label", lbl, 44.0, 13.0, 15.0, true, fg);
        lib_buttons.push(btn);
    }

    // Badges
    b.text(components, "Badges H", "Badges", 32.0, 196.0, 14.0, true, muted);
    for (i, (lbl, c)) in [("Success", emerald), ("Pending", rgb(0xF59E0B)), ("Failed", rgb(0xEF4444)), ("New", violet)].iter().enumerate() {
        let x = 32.0 + i as f64 * 116.0;
        b.rect(components, &format!("Badge/{lbl}"), x, 222.0, 100.0, 30.0, Paint::solid(c.with_alpha(0.15)), 15.0);
        b.ellipse(components, "dot", x + 12.0, 233.0, 8.0, Paint::solid(*c));
        b.text(components, "Badge label", lbl, x + 28.0, 228.0, 13.0, true, *c);
    }

    // Avatars
    b.text(components, "Avatars H", t("Avatar", "Avatars"), 32.0, 276.0, 14.0, true, muted);
    for i in 0..5 {
        let c = [violet, emerald, rgb(0xF59E0B), rgb(0x0EA5E9), rgb(0xEC4899)][i];
        b.ellipse(components, &format!("Avatar {}", i + 1), 32.0 + i as f64 * 40.0, 302.0, 52.0, Paint::solid(c));
    }

    // Icons: star & polygon
    b.text(components, "Icons H", t("Ikon Vektor", "Vector Icons"), 300.0, 276.0, 14.0, true, muted);
    b.node(components, NodeKind::Star { count: 5, inner_ratio: 0.45 }, "Icon/Star", 300.0, 300.0, 58.0, 58.0, Some(Paint::solid(rgb(0xF59E0B))));
    b.node(components, NodeKind::Polygon { count: 6 }, "Icon/Hexagon", 372.0, 300.0, 58.0, 58.0, Some(lin(violet, emerald, 58.0, 58.0)));
    b.node(components, NodeKind::Star { count: 8, inner_ratio: 0.7 }, "Icon/Badge", 444.0, 300.0, 58.0, 58.0, Some(Paint::solid(emerald)));

    // Boolean logo mark: union of two circles minus a centre circle.
    b.text(components, "Bool H", t("Logo Boolean (Union / Subtract)", "Boolean Logo (Union / Subtract)"), 32.0, 384.0, 14.0, true, muted);
    let logo_bool = b.node(components, NodeKind::BooleanOp { op: BoolOp::Subtract }, "Logo/Buitenzorg Mark", 32.0, 412.0, 170.0, 120.0, Some(lin(violet, emerald, 170.0, 120.0)));
    let uni = b.node(logo_bool, NodeKind::BooleanOp { op: BoolOp::Union }, "Union", 0.0, 0.0, 170.0, 120.0, None);
    b.ellipse(uni, "Leaf A", 0.0, 0.0, 120.0, Paint::solid(violet));
    b.ellipse(uni, "Leaf B", 50.0, 0.0, 120.0, Paint::solid(emerald));
    b.ellipse(logo_bool, "Hole", 60.0, 35.0, 50.0, Paint::solid(white));

    // Insert zone for user-added shapes
    let insert_zone = b.frame(components, t("Area Sisipan", "Insert Zone"), 240.0, 404.0, 288.0, 140.0, Paint::solid(rgb(0xF8FAFC)), 16.0);

    // Color tokens
    b.text(components, "Tokens H", t("Token Warna", "Color Tokens"), 32.0, 566.0, 14.0, true, muted);
    for (i, (nm, c)) in [("violet-500", violet), ("emerald-500", emerald), ("amber-500", rgb(0xF59E0B)), ("sky-500", rgb(0x0EA5E9)), ("slate-900", ink)].iter().enumerate() {
        let x = 32.0 + i as f64 * 100.0;
        b.rect(components, &format!("Token/{nm}"), x, 594.0, 84.0, 84.0, Paint::solid(*c), 16.0);
        b.text(components, "Token name", nm, x, 686.0, 11.0, false, muted);
        b.text(components, "Token hex", &format!("#{}", c.to_hex()), x, 704.0, 11.0, true, ink);
    }

    // ── Frame 3: Analytics Dashboard (desktop artboard) ──────────────────────────────────
    let dashboard = b.frame(page, t("Dasbor Analitik", "Analytics Dashboard"), 1070.0, 0.0, 900.0, 560.0, Paint::solid(rgb(0x0F172A)), 24.0);
    b.effect(dashboard, shadow(0.40, 18.0, 40.0));
    b.rect(dashboard, "Sidebar", 0.0, 0.0, 190.0, 560.0, Paint::solid(rgb(0x111C33)), 0.0);
    b.text(dashboard, "Brand", "◆ Buitenzorg", 24.0, 26.0, 18.0, true, white);
    for (i, lbl) in [t("Ringkasan", "Overview"), t("Transaksi", "Transactions"), t("Nasabah", "Customers"), t("Laporan", "Reports"), t("Pengaturan", "Settings")].iter().enumerate() {
        let y = 86.0 + i as f64 * 44.0;
        if i == 0 {
            b.rect(dashboard, "Nav active", 12.0, y - 8.0, 166.0, 36.0, Paint::solid(violet.with_alpha(0.25)), 10.0);
        }
        b.text(dashboard, "Nav", lbl, 30.0, y, 14.0, i == 0, if i == 0 { white } else { rgb(0x94A3B8) });
    }
    b.text(dashboard, "Dash title", t("Ringkasan Kinerja Q4 2026", "Q4 2026 Performance Overview"), 220.0, 26.0, 22.0, true, white);
    let mut kpis = Vec::new();
    for (i, (lbl, val, delta, c)) in [
        (t("Pendapatan", "Revenue"), "Rp 8,4 M", "+18%", emerald),
        (t("Pengguna Aktif", "Active Users"), "214.900", "+9%", violet),
        (t("Transaksi", "Transactions"), "1,2 Jt", "+24%", rgb(0x0EA5E9)),
    ]
    .into_iter()
    .enumerate()
    {
        let x = 220.0 + i as f64 * 222.0;
        let card = b.frame(dashboard, &format!("KPI/{lbl}"), x, 76.0, 206.0, 110.0, Paint::solid(rgb(0x1E293B)), 16.0);
        b.text(card, "KPI label", lbl, 18.0, 16.0, 13.0, false, rgb(0x94A3B8));
        b.text(card, "KPI value", val, 18.0, 40.0, 26.0, true, white);
        b.rect(card, "Delta chip", 18.0, 78.0, 56.0, 22.0, Paint::solid(c.with_alpha(0.22)), 11.0);
        b.text(card, "Delta", delta, 28.0, 81.0, 12.0, true, c);
        kpis.push(card);
    }
    let chart = b.frame(dashboard, t("Grafik Mingguan", "Weekly Chart"), 220.0, 206.0, 650.0, 326.0, Paint::solid(rgb(0x1E293B)), 16.0);
    b.text(chart, "Chart title", t("Volume Transaksi per Hari", "Daily Transaction Volume"), 20.0, 18.0, 15.0, true, white);
    let vals = [0.42, 0.58, 0.51, 0.74, 0.66, 0.88, 0.95, 0.71, 0.83, 0.62, 0.9, 0.78];
    for (i, v) in vals.iter().enumerate() {
        let h = 220.0 * v;
        let x = 30.0 + i as f64 * 50.0;
        b.rect(chart, "Bar", x, 290.0 - h, 30.0, h, lin(violet, emerald, 30.0, h), 8.0);
    }

    figcraft_layout::layout_page(b.doc, page, &figcraft_layout::NoMeasure);

    let ids = DesignIds {
        page,
        mobile,
        components,
        dashboard,
        hero,
        actions,
        tx_list,
        logo_bool,
        insert_zone,
        kpis,
        buttons: lib_buttons.into_iter().chain(buttons).collect(),
    };
    (doc, ids)
}

/// Render the page region `origin` at `scale` into a straight RGBA8 buffer.
pub fn render_rgba(doc: &Document, page: NodeId, origin: (f64, f64), scale: f64, w: u32, h: u32, outline: bool, bg: Color) -> Option<Pixmap> {
    let view = View { origin, scale, width: w.max(1), height: h.max(1) };
    let opts = Options { background: Some(bg), outline_mode: outline, ..Default::default() };
    figcraft_render::render_view(doc, page, &view, &opts)
}

pub fn export_svg(doc: &Document, ids: &[NodeId]) -> Option<String> {
    figcraft_svg::export_svg(doc, ids, &figcraft_svg::SvgOptions::default())
}

pub fn export_pdf(doc: &Document, ids: &[NodeId]) -> Result<Vec<u8>, String> {
    figcraft_pdf::export_pdf(doc, ids, &figcraft_pdf::PdfOptions::default()).map_err(|e| e.to_string())
}

pub fn export_png(doc: &Document, page: NodeId, frame: NodeId) -> Result<Vec<u8>, String> {
    let b = doc.world_bounds(frame).ok_or("no bounds")?;
    let scale = 1.0;
    let w = (b.width() * scale).ceil() as u32 + 80;
    let h = (b.height() * scale).ceil() as u32 + 80;
    let pix = render_rgba(doc, page, (b.x0 - 40.0, b.y0 - 40.0), scale, w, h, false, rgb(0x1B1F2A)).ok_or("render failed")?;
    pix.encode_png().map_err(|e| e.to_string())
}
