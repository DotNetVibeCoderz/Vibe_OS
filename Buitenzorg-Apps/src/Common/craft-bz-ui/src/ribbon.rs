//! Authentic Microsoft-Office-style Multi-Tab Ribbon + Multi-Screen Responsive Layout Engine
//! (Phone / Tablet / Desktop PC / 10-Foot TV) for Buitenzorg OS Craft Suite apps.

use crate::canvas::{FrameBuf, Rect, TextPainter};
use crate::icons::{Icon, draw_icon};

/// Active form-factor derived from window dimensions (or explicit override).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum DeviceClass {
    /// `< 640px` width — compact touch-first Mobile Office layout with slide-over drawer.
    Phone,
    /// `640..959px` width — Tablet Office layout with collapsible drawer & touch ribbon.
    Tablet,
    /// `960..1439px` width — Full Microsoft Office Desktop Multi-Tab Grouped Ribbon + sidebar.
    Desktop,
    /// `>= 1440px` or explicit TV mode — 10-Foot TV layout with larger scale & keyboard focus ring.
    Tv,
}

impl DeviceClass {
    pub fn from_size(width: u32, _height: u32) -> Self {
        if width < 640 {
            Self::Phone
        } else if width < 960 {
            Self::Tablet
        } else if width >= 1440 {
            Self::Tv
        } else {
            Self::Desktop
        }
    }

    pub fn code(self) -> &'static str {
        match self {
            Self::Phone => "HP",
            Self::Tablet => "TAB",
            Self::Desktop => "PC",
            Self::Tv => "TV",
        }
    }

    pub fn name(self, is_en: bool) -> &'static str {
        match (self, is_en) {
            (Self::Phone, false) => "Ponsel",
            (Self::Phone, true) => "Phone",
            (Self::Tablet, _) => "Tablet",
            (Self::Desktop, _) => "Desktop",
            (Self::Tv, false) => "TV 10-Kaki",
            (Self::Tv, true) => "TV 10ft",
        }
    }

    pub fn font_scale(self) -> f32 {
        match self {
            Self::Tv => 1.22,
            Self::Phone => 1.0,
            Self::Tablet => 1.0,
            Self::Desktop => 1.0,
        }
    }

    pub fn metrics(self) -> ChromeMetrics {
        match self {
            Self::Phone => ChromeMetrics {
                top_h: 40,
                tab_strip_h: 30,
                ribbon_h: 44,
                status_h: 24,
                sidebar_w: 258,
                sidebar_docked: false,
            },
            Self::Tablet => ChromeMetrics {
                top_h: 40,
                tab_strip_h: 0,
                ribbon_h: 66,
                status_h: 26,
                sidebar_w: 252,
                sidebar_docked: false,
            },
            Self::Desktop => ChromeMetrics {
                top_h: 38,
                tab_strip_h: 0,
                ribbon_h: 74,
                status_h: 26,
                sidebar_w: 244,
                sidebar_docked: true,
            },
            Self::Tv => ChromeMetrics {
                top_h: 48,
                tab_strip_h: 0,
                ribbon_h: 88,
                status_h: 32,
                sidebar_w: 286,
                sidebar_docked: true,
            },
        }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub enum DeviceOverride {
    #[default]
    Auto,
    Phone,
    Tablet,
    Desktop,
    Tv,
}

impl DeviceOverride {
    pub fn from_arg(s: &str) -> Self {
        match s.to_ascii_lowercase().as_str() {
            "phone" | "mobile" | "hp" => Self::Phone,
            "tablet" | "tab" => Self::Tablet,
            "desktop" | "pc" => Self::Desktop,
            "tv" | "10ft" => Self::Tv,
            _ => Self::Auto,
        }
    }

    pub fn resolve(self, width: u32, height: u32) -> DeviceClass {
        match self {
            Self::Auto => DeviceClass::from_size(width, height),
            Self::Phone => DeviceClass::Phone,
            Self::Tablet => DeviceClass::Tablet,
            Self::Desktop => DeviceClass::Desktop,
            Self::Tv => DeviceClass::Tv,
        }
    }

    pub fn cycle(self) -> Self {
        match self {
            Self::Auto => Self::Phone,
            Self::Phone => Self::Tablet,
            Self::Tablet => Self::Desktop,
            Self::Desktop => Self::Tv,
            Self::Tv => Self::Auto,
        }
    }

    pub fn pill_label(self, resolved: DeviceClass) -> &'static str {
        match self {
            Self::Auto => match resolved {
                DeviceClass::Phone => "Auto:HP",
                DeviceClass::Tablet => "Auto:TAB",
                DeviceClass::Desktop => "Auto:PC",
                DeviceClass::Tv => "Auto:TV",
            },
            Self::Phone => "HP",
            Self::Tablet => "TAB",
            Self::Desktop => "PC",
            Self::Tv => "TV",
        }
    }
}

#[derive(Clone, Copy, Debug)]
pub struct ChromeMetrics {
    pub top_h: i32,
    pub tab_strip_h: i32,
    pub ribbon_h: i32,
    pub status_h: i32,
    pub sidebar_w: i32,
    pub sidebar_docked: bool,
}

impl ChromeMetrics {
    pub fn chrome_h(self) -> i32 {
        self.top_h + self.tab_strip_h + self.ribbon_h
    }
}

/// Cohesive Fluent-inspired Craft Suite color palette.
#[derive(Clone, Copy, Debug)]
pub struct CraftPalette {
    pub bar: [u8; 3],
    pub ribbon: [u8; 3],
    pub tab_active: [u8; 3],
    pub sidebar: [u8; 3],
    pub card: [u8; 3],
    pub btn: [u8; 3],
    pub btn_active: [u8; 3],
    pub border: [u8; 3],
    pub divider: [u8; 3],
    pub ink: [u8; 3],
    pub muted: [u8; 3],
    pub accent: [u8; 3],
    pub accent_ink: [u8; 3],
    pub accent2: [u8; 3],
    pub desk: [u8; 3],
    pub focus_ring: [u8; 3],
}

impl CraftPalette {
    pub fn new(dark: bool, accent: [u8; 3], accent2: [u8; 3]) -> Self {
        if dark {
            Self {
                bar: [10, 15, 24],
                ribbon: [15, 23, 36],
                tab_active: [15, 23, 36],
                sidebar: [12, 18, 29],
                card: [19, 29, 45],
                btn: [25, 38, 58],
                btn_active: accent,
                border: [36, 52, 78],
                divider: [44, 63, 92],
                ink: [241, 247, 255],
                muted: [145, 166, 194],
                accent,
                accent_ink: [255, 255, 255],
                accent2,
                desk: [8, 12, 20],
                focus_ring: [250, 204, 21],
            }
        } else {
            Self {
                bar: [238, 243, 250],
                ribbon: [251, 253, 255],
                tab_active: [251, 253, 255],
                sidebar: [245, 248, 252],
                card: [255, 255, 255],
                btn: [230, 238, 248],
                btn_active: accent,
                border: [204, 216, 232],
                divider: [212, 223, 236],
                ink: [15, 23, 42],
                muted: [78, 96, 120],
                accent,
                accent_ink: [255, 255, 255],
                accent2,
                desk: [222, 230, 240],
                focus_ring: [234, 88, 12],
            }
        }
    }

    pub fn word(dark: bool) -> Self {
        if dark {
            Self::new(true, [14, 165, 233], [16, 185, 129])
        } else {
            Self::new(false, [2, 132, 199], [5, 150, 105])
        }
    }

    pub fn grid(dark: bool) -> Self {
        if dark {
            Self::new(true, [16, 185, 129], [56, 189, 248])
        } else {
            Self::new(false, [5, 150, 105], [2, 132, 199])
        }
    }

    pub fn deck(dark: bool) -> Self {
        if dark {
            Self::new(true, [249, 115, 22], [56, 189, 248])
        } else {
            Self::new(false, [234, 88, 12], [2, 132, 199])
        }
    }

    pub fn pdf(dark: bool) -> Self {
        if dark {
            Self::new(true, [239, 68, 68], [56, 189, 248])
        } else {
            Self::new(false, [220, 38, 38], [2, 132, 199])
        }
    }

    pub fn design(dark: bool) -> Self {
        if dark {
            Self::new(true, [168, 85, 247], [236, 72, 153])
        } else {
            Self::new(false, [147, 51, 234], [219, 39, 119])
        }
    }

    pub fn photo(dark: bool) -> Self {
        if dark {
            Self::new(true, [6, 182, 212], [56, 189, 248])
        } else {
            Self::new(false, [8, 145, 178], [2, 132, 199])
        }
    }

    pub fn fig(dark: bool) -> Self {
        if dark {
            Self::new(true, [139, 92, 246], [16, 185, 129])
        } else {
            Self::new(false, [124, 58, 237], [5, 150, 105])
        }
    }

    pub fn vector(dark: bool) -> Self {
        if dark {
            Self::new(true, [245, 158, 11], [236, 72, 153])
        } else {
            Self::new(false, [217, 119, 6], [219, 39, 119])
        }
    }

    pub fn film(dark: bool) -> Self {
        if dark {
            Self::new(true, [244, 63, 94], [56, 189, 248])
        } else {
            Self::new(false, [225, 29, 72], [2, 132, 199])
        }
    }

    pub fn sound(dark: bool) -> Self {
        if dark {
            Self::new(true, [20, 184, 166], [245, 158, 11])
        } else {
            Self::new(false, [13, 148, 136], [217, 119, 6])
        }
    }
}

/// Interactive button inside a Ribbon group or Quick Access bar.
#[derive(Clone, Debug)]
pub struct RibbonBtn<A> {
    pub label: String,
    pub icon: Icon,
    pub width: i32,
    pub active: bool,
    pub accent: bool,
    pub action: A,
}

impl<A> RibbonBtn<A> {
    pub fn new(label: impl Into<String>, icon: Icon, width: i32, action: A) -> Self {
        Self {
            label: label.into(),
            icon,
            width,
            active: false,
            accent: false,
            action,
        }
    }

    pub fn active(mut self, on: bool) -> Self {
        self.active = on;
        self
    }

    pub fn accent(mut self, on: bool) -> Self {
        self.accent = on;
        self
    }
}

/// A column inside an Office Ribbon Group.
#[derive(Clone, Debug)]
pub enum RibbonColumn<A> {
    /// Tall Office Hero button (icon centered on top, caption underneath).
    Large(RibbonBtn<A>),
    /// Two compact buttons stacked vertically.
    Stack2(RibbonBtn<A>, Option<RibbonBtn<A>>),
    /// Classic two-row toolbar cluster (e.g. Font B/I/U/S over Alignment icons).
    Cluster2 {
        top: Vec<RibbonBtn<A>>,
        bottom: Vec<RibbonBtn<A>>,
    },
}

/// Named group inside a Ribbon tab (separated by subtle vertical dividers + bottom caption).
#[derive(Clone, Debug)]
pub struct RibbonGroup<A> {
    pub title: String,
    pub columns: Vec<RibbonColumn<A>>,
}

/// One top-level Office Ribbon Tab (e.g. File, Beranda/Home, Sisipkan/Insert, Tata Letak/Layout, Tampilan/View).
#[derive(Clone, Debug)]
pub struct RibbonTab<A> {
    pub title: String,
    pub is_file: bool,
    pub groups: Vec<RibbonGroup<A>>,
}

/// Utility button placed on the right side of the Title/Tab header.
#[derive(Clone, Debug)]
pub struct HeaderAction<A> {
    pub label: String,
    pub icon: Icon,
    pub width: i32,
    pub accent: bool,
    pub action: A,
}

/// Full specification passed to [`render_ribbon_chrome`] every frame.
pub struct RibbonSpec<A> {
    pub badge: &'static str,
    pub app_title: &'static str,
    pub subtitle: String,
    pub tabs: Vec<RibbonTab<A>>,
    pub qat: Vec<RibbonBtn<A>>,
    pub right_actions: Vec<HeaderAction<A>>,
}

/// Persistent UI state for the shared Ribbon & adaptive drawer/focus engine.
#[derive(Clone, Debug)]
pub struct RibbonState {
    pub active_tab: usize,
    pub drawer_open: bool,
    pub device_override: DeviceOverride,
    pub phone_page: usize,
    pub tv_focus_idx: Option<usize>,
}

impl Default for RibbonState {
    fn default() -> Self {
        Self {
            active_tab: 1, // Default to "Beranda / Home" just like Microsoft Word & Excel!
            drawer_open: false,
            device_override: DeviceOverride::Auto,
            phone_page: 0,
            tv_focus_idx: None,
        }
    }
}

/// Hit target emitted by [`render_ribbon_chrome`].
#[derive(Clone, Debug)]
pub enum RibbonHit<A> {
    SelectTab(usize),
    ToggleDrawer,
    CyclePhonePage,
    AppAction(A),
}

pub struct RibbonLayoutResult<A> {
    pub device: DeviceClass,
    pub metrics: ChromeMetrics,
    pub hits: Vec<(Rect, RibbonHit<A>)>,
    pub focused_action: Option<A>,
    pub focusable_count: usize,
}

fn flatten_tab_buttons<A: Clone>(tab: &RibbonTab<A>) -> Vec<RibbonBtn<A>> {
    let mut out = Vec::new();
    for g in &tab.groups {
        for col in &g.columns {
            match col {
                RibbonColumn::Large(b) => out.push(b.clone()),
                RibbonColumn::Stack2(a, b) => {
                    out.push(a.clone());
                    if let Some(bb) = b {
                        out.push(bb.clone());
                    }
                }
                RibbonColumn::Cluster2 { top, bottom } => {
                    out.extend(top.iter().cloned());
                    out.extend(bottom.iter().cloned());
                }
            }
        }
    }
    out
}

/// Renders the complete adaptive Top Title/Tab Bar + Multi-Tab Grouped Ribbon Body.
/// Returns all interactive hit rects plus the active `DeviceClass` & `ChromeMetrics`.
pub fn render_ribbon_chrome<A: Clone, P: TextPainter>(
    fb: &mut FrameBuf<'_>,
    painter: &mut P,
    pal: CraftPalette,
    state: &RibbonState,
    spec: &RibbonSpec<A>,
) -> RibbonLayoutResult<A> {
    let w = fb.width;
    let device = state.device_override.resolve(fb.width as u32, fb.height as u32);
    let metrics = device.metrics();
    let fscale = device.font_scale();
    let mut hits: Vec<(Rect, RibbonHit<A>)> = Vec::new();
    let mut focusable_actions: Vec<(Rect, A)> = Vec::new();

    let active_tab = state.active_tab.min(spec.tabs.len().saturating_sub(1));

    // =========================================================================
    // 1. TOP TITLE BAR + QUICK ACCESS + RIBBON TABS (Desktop/Tablet/TV)
    // =========================================================================
    fb.fill_rect(0, 0, w, metrics.top_h, pal.bar);
    fb.fill_rect(0, metrics.top_h - 1, w, 1, pal.border);

    let mut lx = 10;

    // Hamburger / Panel toggle button on Phone & Tablet (or always accessible)
    if !metrics.sidebar_docked {
        let bh = if device == DeviceClass::Phone { 28 } else { 26 };
        let by = (metrics.top_h - bh) / 2;
        let r = Rect::new(lx, by, 30, bh);
        let bg = if state.drawer_open { pal.accent } else { pal.btn };
        let fg = if state.drawer_open { pal.accent_ink } else { pal.ink };
        fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, bg, Some(pal.border));
        draw_icon(fb, Icon::Menu, r.x + r.w / 2, r.y + r.h / 2, 13, fg);
        hits.push((r, RibbonHit::ToggleDrawer));
        lx += 36;
    }

    // App Brand Badge
    let badge_sz = if device == DeviceClass::Tv { 30 } else { 24 };
    let badge_y = (metrics.top_h - badge_sz) / 2;
    fb.fill_round_rect(lx, badge_y, badge_sz, badge_sz, 6, pal.accent, None);
    let bw_txt = painter.measure_width(1, spec.badge, 10.5 * fscale);
    painter.draw_text(
        fb,
        1,
        spec.badge,
        10.5 * fscale,
        lx + (badge_sz - bw_txt).max(2) / 2,
        badge_y + (badge_sz - (13.0 * fscale) as i32) / 2,
        badge_sz,
        16,
        pal.accent_ink,
    );
    lx += badge_sz + 8;

    // App Title (shortened on narrow Phone)
    if device != DeviceClass::Phone {
        let tw = painter.measure_width(1, spec.app_title, 13.0 * fscale).min(126);
        painter.draw_text(
            fb,
            1,
            spec.app_title,
            13.0 * fscale,
            lx,
            (metrics.top_h - (16.0 * fscale) as i32) / 2,
            tw + 8,
            20,
            pal.ink,
        );
        lx += tw + 12;
    } else {
        let short_title: String = spec.subtitle.chars().take(15).collect();
        let tw = painter.measure_width(1, &short_title, 11.5).min(124);
        painter.draw_text(fb, 1, &short_title, 11.5, lx, 12, tw + 6, 18, pal.ink);
        lx += tw + 8;
    }

    // Quick Access Toolbar (Desktop & TV)
    if matches!(device, DeviceClass::Desktop | DeviceClass::Tv) && !spec.qat.is_empty() {
        fb.fill_rect(lx, 8, 1, metrics.top_h - 16, pal.divider);
        lx += 8;
        let qsz = if device == DeviceClass::Tv { 30 } else { 24 };
        let qy = (metrics.top_h - qsz) / 2;
        for qb in &spec.qat {
            let r = Rect::new(lx, qy, qsz, qsz);
            let bg = if qb.accent {
                pal.accent
            } else if qb.active {
                pal.card
            } else {
                pal.btn
            };
            let fg = if qb.accent { pal.accent_ink } else { pal.ink };
            fb.fill_round_rect(r.x, r.y, r.w, r.h, 5, bg, None);
            if qb.icon != Icon::None {
                draw_icon(fb, qb.icon, r.x + r.w / 2, r.y + r.h / 2, 12, fg);
            } else {
                painter.draw_text(fb, 1, &qb.label, 9.5 * fscale, r.x + 4, r.y + 5, r.w - 6, 14, fg);
            }
            hits.push((r, RibbonHit::AppAction(qb.action.clone())));
            lx += qsz + 4;
        }
        lx += 6;
    }

    // Right-aligned utility controls (placed right-to-left first so we know exact tab boundary!)
    let mut rx = w - 10;
    let uh = if device == DeviceClass::Tv {
        30
    } else if device == DeviceClass::Phone {
        28
    } else {
        24
    };
    let uy = (metrics.top_h - uh) / 2;
    for act in spec.right_actions.iter().rev() {
        let bw = if device == DeviceClass::Tv {
            ((act.width as f32) * 1.18) as i32
        } else if device == DeviceClass::Phone {
            act.width.min(if act.label.chars().count() > 5 { 60 } else { 54 })
        } else {
            act.width
        };
        if rx - bw < lx + 40 {
            continue;
        }
        rx -= bw;
        let r = Rect::new(rx, uy, bw, uh);
        let bg = if act.accent { pal.accent } else { pal.btn };
        let fg = if act.accent { pal.accent_ink } else { pal.ink };
        fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, bg, Some(pal.border));
        let fs = 10.2 * fscale;
        if act.icon != Icon::None && bw >= 52 {
            draw_icon(fb, act.icon, r.x + 11, r.y + r.h / 2, 12, fg);
            painter.draw_text(fb, 1, &act.label, fs, r.x + 20, r.y + (r.h - (13.0 * fscale) as i32) / 2, r.w - 22, 16, fg);
        } else {
            let tw = painter.measure_width(1, &act.label, fs);
            painter.draw_text(
                fb,
                1,
                &act.label,
                fs,
                r.x + (r.w - tw).max(4) / 2,
                r.y + (r.h - (13.0 * fscale) as i32) / 2,
                r.w - 6,
                16,
                fg,
            );
        }
        hits.push((r, RibbonHit::AppAction(act.action.clone())));
        rx -= 6;
    }

    // =========================================================================
    // 2. RIBBON TAB HEADERS (Inline in Top Bar on Desktop/Tablet/TV; Own Row on Phone)
    // =========================================================================
    if device == DeviceClass::Phone {
        let ty = metrics.top_h;
        fb.fill_rect(0, ty, w, metrics.tab_strip_h, pal.bar);
        fb.fill_rect(0, ty + metrics.tab_strip_h - 1, w, 1, pal.border);
        let mut tx = 8;
        for (ti, tab) in spec.tabs.iter().enumerate() {
            let is_act = ti == active_tab;
            let tw = (painter.measure_width(1, &tab.title, 10.5) + 18).clamp(44, 96);
            if tx + tw > w - 6 {
                break;
            }
            let r = Rect::new(tx, ty + 3, tw, metrics.tab_strip_h - 4);
            if is_act {
                fb.fill_round_rect(r.x, r.y, r.w, r.h + 2, 6, pal.tab_active, Some(pal.border));
                fb.fill_rect(r.x + 6, ty + metrics.tab_strip_h - 3, r.w - 12, 3, pal.accent);
            } else if tab.is_file {
                fb.fill_round_rect(r.x, r.y + 1, r.w, r.h - 3, 6, pal.accent, None);
            }
            let fg = if tab.is_file && !is_act {
                pal.accent_ink
            } else if is_act {
                pal.accent
            } else {
                pal.muted
            };
            let lbl_w = painter.measure_width(1, &tab.title, 10.5);
            painter.draw_text(fb, 1, &tab.title, 10.5, r.x + (r.w - lbl_w).max(4) / 2, r.y + 6, r.w - 6, 16, fg);
            hits.push((r, RibbonHit::SelectTab(ti)));
            tx += tw + 4;
        }
    } else {
        // Inline Microsoft Office Ribbon tabs seamlessly merging into the Ribbon below
        let mut tx = lx + 4;
        let tab_h = metrics.top_h - 6;
        let tab_y = 6;
        let fs = 11.2 * fscale;
        for (ti, tab) in spec.tabs.iter().enumerate() {
            let is_act = ti == active_tab;
            let tw = (painter.measure_width(1, &tab.title, fs) + (24.0 * fscale) as i32).clamp(52, 130);
            if tx + tw > rx - 6 {
                break;
            }
            let r = Rect::new(tx, tab_y, tw, tab_h);
            if is_act {
                fb.fill_round_rect(r.x, r.y, r.w, r.h + 3, 6, pal.tab_active, Some(pal.border));
                // Seamless merge over top bar bottom border
                fb.fill_rect(r.x + 1, metrics.top_h - 2, r.w - 2, 3, pal.ribbon);
                // Crisp Fluent accent indicator bar
                fb.fill_rect(r.x + 10, metrics.top_h - 3, r.w - 20, 3, pal.accent);
            } else if tab.is_file {
                fb.fill_round_rect(r.x, r.y + 2, r.w, r.h - 6, 6, pal.accent, None);
            }
            let fg = if tab.is_file && !is_act {
                pal.accent_ink
            } else if is_act {
                pal.ink
            } else {
                pal.muted
            };
            let lbl_w = painter.measure_width(1, &tab.title, fs);
            painter.draw_text(
                fb,
                1,
                &tab.title,
                fs,
                r.x + (r.w - lbl_w).max(4) / 2,
                r.y + (r.h - (15.0 * fscale) as i32) / 2 - 1,
                r.w - 8,
                18,
                fg,
            );
            hits.push((r, RibbonHit::SelectTab(ti)));
            tx += tw + 4;
        }
    }

    // =========================================================================
    // 3. RIBBON COMMAND SURFACE
    // =========================================================================
    let ry = metrics.top_h + metrics.tab_strip_h;
    let rh = metrics.ribbon_h;
    fb.fill_rect(0, ry, w, rh, pal.ribbon);
    fb.fill_rect(0, ry + rh - 1, w, 1, pal.border);

    if let Some(tab) = spec.tabs.get(active_tab) {
        if device == DeviceClass::Phone {
            // Single touch-friendly horizontal paged Ribbon Strip on Phone
            let flat = flatten_tab_buttons(tab);
            let btn_h = 32;
            let by = ry + (rh - btn_h) / 2;
            let usable_w = w - 44; // reserve 36px for page-cycle button `▸`
            // Paginate deterministically
            let mut pages: Vec<Vec<RibbonBtn<A>>> = vec![Vec::new()];
            let mut cur_w = 8;
            for b in flat {
                let bw = (painter.measure_width(1, &b.label, 10.5) + if b.icon != Icon::None { 28 } else { 16 }).clamp(40, 118);
                if cur_w + bw > usable_w && !pages.last().unwrap().is_empty() {
                    pages.push(Vec::new());
                    cur_w = 8;
                }
                pages.last_mut().unwrap().push(RibbonBtn { width: bw, ..b });
                cur_w += bw + 6;
            }
            let pidx = state.phone_page % pages.len().max(1);
            let mut bx = 8;
            for btn in &pages[pidx] {
                let r = Rect::new(bx, by, btn.width, btn_h);
                draw_ribbon_button(fb, painter, pal, r, btn, false, 10.5, false);
                hits.push((r, RibbonHit::AppAction(btn.action.clone())));
                focusable_actions.push((r, btn.action.clone()));
                bx += btn.width + 6;
            }
            if pages.len() > 1 {
                let more = Rect::new(w - 38, by, 30, btn_h);
                fb.fill_round_rect(more.x, more.y, more.w, more.h, 7, pal.btn, Some(pal.border));
                let lbl = format!("{}/{}", pidx + 1, pages.len());
                painter.draw_text(fb, 2, &lbl, 9.5, more.x + 5, more.y + 9, 24, 14, pal.accent);
                hits.push((more, RibbonHit::CyclePhonePage));
            }
        } else {
            // Desktop / Tablet / TV: Authentic Microsoft Office Grouped Ribbon!
            let caption_h = if device == DeviceClass::Tv { 18 } else { 15 };
            let content_y = ry + 5;
            let content_h = rh - caption_h - 8;
            let gap_y = 4;
            let row_h = (content_h - gap_y) / 2;
            let mut gx = 10;

            for (gi, grp) in tab.groups.iter().enumerate() {
                let start_x = gx;
                // Quick width check so we never clip awkwardly past right edge
                let mut group_w = 0;
                for col in &grp.columns {
                    let cw = column_width(col, fscale);
                    group_w += cw + 5;
                }
                let min_title_w = painter.measure_width(0, &grp.title, 9.5 * fscale) + 14;
                let total_w = group_w.max(min_title_w);
                if start_x + total_w > w - 8 && gi > 0 {
                    break;
                }

                for col in &grp.columns {
                    let cw = column_width(col, fscale);
                    match col {
                        RibbonColumn::Large(btn) => {
                            let r = Rect::new(gx, content_y, cw, content_h);
                            draw_ribbon_button(fb, painter, pal, r, btn, true, 10.2 * fscale, false);
                            hits.push((r, RibbonHit::AppAction(btn.action.clone())));
                            focusable_actions.push((r, btn.action.clone()));
                        }
                        RibbonColumn::Stack2(top_btn, bot_btn) => {
                            let r1 = Rect::new(gx, content_y, cw, row_h);
                            draw_ribbon_button(fb, painter, pal, r1, top_btn, false, 10.2 * fscale, false);
                            hits.push((r1, RibbonHit::AppAction(top_btn.action.clone())));
                            focusable_actions.push((r1, top_btn.action.clone()));
                            if let Some(bb) = bot_btn {
                                let r2 = Rect::new(gx, content_y + row_h + gap_y, cw, row_h);
                                draw_ribbon_button(fb, painter, pal, r2, bb, false, 10.2 * fscale, false);
                                hits.push((r2, RibbonHit::AppAction(bb.action.clone())));
                                focusable_actions.push((r2, bb.action.clone()));
                            }
                        }
                        RibbonColumn::Cluster2 { top, bottom } => {
                            let mut rx_t = gx;
                            for b in top {
                                let bw = ((b.width as f32) * fscale) as i32;
                                let r = Rect::new(rx_t, content_y, bw, row_h);
                                draw_ribbon_button(fb, painter, pal, r, b, false, 10.0 * fscale, false);
                                hits.push((r, RibbonHit::AppAction(b.action.clone())));
                                focusable_actions.push((r, b.action.clone()));
                                rx_t += bw + 4;
                            }
                            let mut rx_b = gx;
                            for b in bottom {
                                let bw = ((b.width as f32) * fscale) as i32;
                                let r = Rect::new(rx_b, content_y + row_h + gap_y, bw, row_h);
                                draw_ribbon_button(fb, painter, pal, r, b, false, 10.0 * fscale, false);
                                hits.push((r, RibbonHit::AppAction(b.action.clone())));
                                focusable_actions.push((r, b.action.clone()));
                                rx_b += bw + 4;
                            }
                        }
                    }
                    gx += cw + 5;
                }

                let actual_w = (gx - start_x).max(min_title_w);
                gx = start_x + actual_w;

                // Centered Microsoft-Office Group Caption along bottom of Ribbon group
                let cap_fs = 9.3 * fscale;
                let cap_w = painter.measure_width(0, &grp.title, cap_fs);
                painter.draw_text(
                    fb,
                    0,
                    &grp.title,
                    cap_fs,
                    start_x + (actual_w - cap_w).max(0) / 2,
                    ry + rh - caption_h - 1,
                    actual_w,
                    caption_h,
                    pal.muted,
                );

                // Vertical Group Divider
                if gi + 1 < tab.groups.len() {
                    fb.fill_rect(gx + 3, ry + 7, 1, rh - 14, pal.divider);
                    gx += 10;
                }
            }
        }
    }

    // =========================================================================
    // 4. TV / KEYBOARD FOCUS RING (10-Foot UI & Accessibility)
    // =========================================================================
    let mut focused_action = None;
    let focusable_count = focusable_actions.len();
    let effective_focus = if device == DeviceClass::Tv {
        Some(state.tv_focus_idx.unwrap_or(0))
    } else {
        state.tv_focus_idx
    };
    if let Some(fidx) = effective_focus
        && focusable_count > 0
    {
        let idx = fidx % focusable_count;
        let (frect, act) = &focusable_actions[idx];
        fb.stroke_rect_thick(frect.x - 2, frect.y - 2, frect.w + 4, frect.h + 4, 2, pal.focus_ring);
        focused_action = Some(act.clone());
    }

    RibbonLayoutResult {
        device,
        metrics,
        hits,
        focused_action,
        focusable_count,
    }
}

fn column_width<A>(col: &RibbonColumn<A>, fscale: f32) -> i32 {
    match col {
        RibbonColumn::Large(b) => ((b.width as f32) * fscale) as i32,
        RibbonColumn::Stack2(a, b) => {
            let aw = a.width;
            let bw = b.as_ref().map(|x| x.width).unwrap_or(0);
            ((aw.max(bw) as f32) * fscale) as i32
        }
        RibbonColumn::Cluster2 { top, bottom } => {
            let tw: i32 = top.iter().map(|b| ((b.width as f32) * fscale) as i32 + 4).sum::<i32>() - 4;
            let bw: i32 = bottom.iter().map(|b| ((b.width as f32) * fscale) as i32 + 4).sum::<i32>() - 4;
            tw.max(bw).max(32)
        }
    }
}

fn draw_ribbon_button<A, P: TextPainter>(
    fb: &mut FrameBuf<'_>,
    painter: &mut P,
    pal: CraftPalette,
    r: Rect,
    btn: &RibbonBtn<A>,
    large: bool,
    font_size: f32,
    _focused: bool,
) {
    let (bg, fg, border) = if btn.accent {
        (pal.accent, pal.accent_ink, None)
    } else if btn.active {
        (pal.btn_active, pal.accent_ink, None)
    } else {
        (pal.btn, pal.ink, Some(pal.border))
    };

    fb.fill_round_rect(r.x, r.y, r.w, r.h, 6, bg, border);

    if large {
        let icon_sz = if r.h >= 54 { 17 } else { 14 };
        draw_icon(fb, btn.icon, r.x + r.w / 2, r.y + r.h / 2 - 8, icon_sz, fg);
        let tw = painter.measure_width(1, &btn.label, font_size);
        let tx = r.x + (r.w - tw).max(4) / 2;
        painter.draw_text(
            fb,
            1,
            &btn.label,
            font_size,
            tx,
            r.y + r.h - (font_size as i32) - 5,
            r.w - 6,
            (font_size as i32) + 4,
            fg,
        );
    } else if btn.icon != Icon::None && r.w >= 46 {
        let icon_sz = 12;
        draw_icon(fb, btn.icon, r.x + 11, r.y + r.h / 2, icon_sz, fg);
        painter.draw_text(
            fb,
            1,
            &btn.label,
            font_size,
            r.x + 21,
            r.y + (r.h - (font_size as i32) - 2) / 2,
            r.w - 23,
            (font_size as i32) + 4,
            fg,
        );
    } else if btn.icon != Icon::None && btn.label.is_empty() {
        draw_icon(fb, btn.icon, r.x + r.w / 2, r.y + r.h / 2, 13, fg);
    } else {
        let tw = painter.measure_width(1, &btn.label, font_size);
        let tx = r.x + (r.w - tw).max(4) / 2;
        painter.draw_text(
            fb,
            1,
            &btn.label,
            font_size,
            tx,
            r.y + (r.h - (font_size as i32) - 2) / 2,
            r.w - 6,
            (font_size as i32) + 4,
            fg,
        );
    }
}
