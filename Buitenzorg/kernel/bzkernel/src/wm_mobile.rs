//! The shells other than the Kebun desktop (Sulur S3): what `shellpack.rs`
//! picks, drawn and driven here.
//!
//! * **Kebun tablet** keeps the Kebun taskbar, but Start opens a full-screen
//!   launcher and every window fills the space above the taskbar.
//! * **Kebun Saku** (the Android pattern) has a status bar, a home screen
//!   (clock, favourites, a search pill, a dock), an A-Z app drawer, three
//!   navigation buttons (back / home / recent apps), and a pull-down shade.
//! * **Taman** (the iOS pattern) has a status bar, a paged icon grid, a glass
//!   dock without labels, page dots, a home-indicator pill (tap or swipe up =
//!   home, again = the app switcher), and the same shade.
//! * **Kios** shows one program full screen with no chrome; the recovery key
//!   asks for the service PIN.
//!
//! Only interaction patterns are borrowed. The names, colours, icons and
//! artwork are Buitenzorg's own.
//!
//! Windows in these shells are *fitted*: they fill the space between the bars.
//! In the phone shells the title bar sits under the status bar, so an app
//! shows edge to edge. `saved` keeps the desktop geometry for the way back.

use super::*;
use crate::shellpack::{Layout, Nav, Pack};
use alloc::format;

pub(super) const STATUS_H: i32 = 28;
pub(super) const NAV_H: i32 = 48;
pub(super) const INDICATOR_H: i32 = 22;

/// Saku's home screen: the favourites grid and the dock.
const FAVORITES: [&str; 8] = ["mfiles", "mcalc", "mstudio", "mkonsol", "mclock", "mimage", "masisten", "mtasks"];
pub(super) const DOCK: [&str; 4] = ["peramban", "mnotes", "mmusik", "msetting"];

const DRAWER_ROW: i32 = 56;
const DRAWER_HEAD: i32 = 30;
const RECENT_H: i32 = 96;
const PIN_MAX: usize = 8;

/// Phone-shell state that is not the Kebun desktop's.
#[derive(Clone, Default)]
pub(super) struct Mobile {
    /// The recent-apps screen is up.
    pub recents: bool,
    /// Taman's home page.
    pub page: usize,
    /// The drawer's / tablet launcher's scroll offset (pixels).
    pub scroll: i32,
    /// The Kios service PIN being typed (None = no dialog).
    pub pin: Option<String>,
    pub pin_wrong: bool,
    /// Saku (PDA): the Start menu is open.
    pub pda_menu: bool,
    /// Kotak Masuk: the hub panel is open.
    pub hub_open: bool,
    /// Kartu Layanan: the service card shown (launch name).
    pub card: Option<&'static str>,
    /// Layar Lebar: the focused card (row, column).
    pub tv: (usize, usize),
    /// Bezel: the app ring is up (else the watch face), and its selection.
    pub ring: bool,
    pub ring_sel: usize,
}

pub(super) fn label_of(name: &str) -> &'static str {
    for c in CATEGORIES.iter() {
        if let Some(a) = c.apps.iter().find(|a| a.0 == name) {
            return a.1;
        }
    }
    DESKTOP.iter().find(|a| a.0 == name).map(|a| a.1).or_else(|| crate::bzpkg::title_of(name)).unwrap_or("")
}

/// Every launchable app in Start-menu order (no system @actions, no duplicates).
pub(super) fn launcher_apps() -> Vec<(&'static str, &'static str)> {
    let mut v: Vec<(&'static str, &'static str)> = Vec::new();
    for i in 0..CATEGORIES.len() {
        for a in cat_apps(i) {
            if !a.0.starts_with('@') && !v.iter().any(|x| x.0 == a.0) {
                v.push(a);
            }
        }
    }
    v
}

/// The drawer's list: alphabetical, case-insensitive.
fn sorted_apps() -> Vec<(&'static str, &'static str)> {
    let mut v = launcher_apps();
    v.sort_by_key(|a| a.1.to_ascii_lowercase());
    v
}

#[derive(Clone, Copy)]
enum Row {
    Head(char),
    App(&'static str, &'static str),
    Hit(usize),
}

fn initial(label: &str) -> char {
    label.chars().next().map(|c| c.to_ascii_uppercase()).filter(|c| c.is_ascii_alphabetic()).unwrap_or('#')
}

impl Wm {
    pub(super) fn layout(&self) -> Layout {
        self.shell.layout
    }

    /// Saku or Taman: a phone shell with a status bar and a home screen.
    pub(super) fn is_phone(&self) -> bool {
        !matches!(self.shell.layout, Layout::Desktop | Layout::Tablet | Layout::Kiosk)
    }

    /// A phone shell with the back / home / third button bar.
    pub(super) fn has_nav_buttons(&self) -> bool {
        self.shell.nav == Nav::Buttons && matches!(self.shell.layout, Layout::Saku | Layout::Ubin)
    }

    /// The Kebun taskbar is shown (desktop and tablet).
    pub(super) fn has_taskbar(&self) -> bool {
        matches!(self.shell.layout, Layout::Desktop | Layout::Tablet)
    }

    /// Screen rows the shell keeps for itself: (top, bottom), the safe area included.
    pub(super) fn insets(&self) -> (i32, i32) {
        let (st, _, sb, _) = self.safe_i32();
        let (t, b) = match self.shell.layout {
            Layout::Desktop | Layout::Tablet => (0, TASKBAR_H),
            Layout::Saku | Layout::Ubin => (STATUS_H, if self.shell.nav == Nav::Buttons { NAV_H } else { INDICATOR_H }),
            Layout::Pda => (super::shells::PDA_TOP, super::shells::SOFTKEY_H),
            Layout::Taman | Layout::Hub | Layout::Cards => (STATUS_H, INDICATOR_H),
            Layout::Kiosk => (0, 0),
            Layout::Tv | Layout::Watch => self.big_insets(),
        };
        if self.has_taskbar() {
            (t, b)
        } else {
            (t + st, b + sb)
        }
    }

    /// The safe area (top, right, bottom, left) as i32.
    pub(super) fn safe_i32(&self) -> (i32, i32, i32, i32) {
        let (t, r, b, l) = self.safe;
        (t as i32, r as i32, b as i32, l as i32)
    }

    pub(super) fn shell_accent(&self, th: &theme::Theme) -> Color {
        if self.shell.accent != 0 {
            self.shell.accent
        } else {
            th.accent
        }
    }

    pub(super) fn shown_windows(&self) -> impl Iterator<Item = &Window> {
        self.windows.iter().filter(move |w| w.workspace == self.workspace && w.state != WinState::Minimized && !w.title.starts_with("widget:"))
    }

    /// A phone shell with no app on screen.
    pub(super) fn home_showing(&self) -> bool {
        self.is_phone() && self.shown_windows().next().is_none()
    }

    /// Is (x, y) the shell's rather than a window's? (pointer, wheel, touch routing)
    pub(super) fn on_chrome(&self, x: i32, y: i32) -> bool {
        if self.fs_window().is_some() {
            return false;
        }
        if self.start_open || self.mob.pin.is_some() || self.in_osk(x, y) {
            return true;
        }
        match self.shell.layout {
            Layout::Desktop | Layout::Tablet => y >= self.height - TASKBAR_H,
            Layout::Kiosk => false,
            _ => {
                let (t, b) = self.insets();
                self.mob.recents || self.center_open || self.home_showing() || self.mob.hub_open || self.mob.card.is_some() || self.mob.pda_menu || y < t || y >= self.height - b
            }
        }
    }

    /// The rectangle a fitted window gets.
    fn fit_rect(&self) -> (i32, i32, i32, i32) {
        let (t, b) = self.insets();
        match self.shell.layout {
            Layout::Desktop | Layout::Tablet => (0, 0, self.width, self.height - TASKBAR_H),
            // frameless: the borders off screen, the title bar under the status bar
            _ => {
                let (_, r, _, l) = self.safe_i32();
                (l - BORDER, t - TITLE_H - BORDER, self.width - l - r + 2 * BORDER, self.height - t - b + TITLE_H + 2 * BORDER)
            }
        }
    }

    /// Fit window `id` to the shell (only in shells that maximize).
    pub(super) fn fit_window(&mut self, id: u32) {
        if !self.shell.layout.maximizes() {
            return;
        }
        let r = self.fit_rect();
        let Some(w) = self.windows.iter_mut().find(|w| w.id == id) else { return };
        if w.title.starts_with("widget:") || w.state == WinState::Minimized {
            return;
        }
        if w.state == WinState::Normal {
            w.saved = (w.x, w.y, w.w, w.h);
        }
        (w.x, w.y, w.w, w.h) = r;
        w.state = WinState::Maximized;
        w.fitted = true;
        self.sync_client(id);
    }

    /// Switch to another shell: close every shell overlay, fit or unfit the windows.
    pub(super) fn apply_shell(&mut self, pack: Pack) {
        let was = self.shell.layout;
        if self.shell.name != pack.name && self.animations_live() {
            self.shell_anim = Some(crate::interrupts::ticks());
        }
        self.shell = pack;
        self.close_start();
        self.center_open = false;
        self.ctx_menu = None;
        self.mob = Mobile::default();
        self.drag = Drag::None;
        let ids: Vec<u32> = self.windows.iter().map(|w| w.id).collect();
        if self.shell.layout.maximizes() {
            for id in ids {
                self.fit_window(id);
            }
        } else if was != Layout::Desktop {
            for id in ids {
                let Some(w) = self.windows.iter_mut().find(|w| w.id == id) else { continue };
                if !w.fitted {
                    continue;
                }
                w.fitted = false;
                if w.state == WinState::Maximized {
                    (w.x, w.y, w.w, w.h) = w.saved;
                    w.state = WinState::Normal;
                    self.sync_client(id);
                } else if w.state == WinState::Minimized {
                    // gone home on the phone: it comes back where it was on the desktop
                    (w.x, w.y, w.w, w.h) = w.saved;
                    self.sync_client(id);
                }
            }
        }
    }

    /// Home: every app off screen (minimized; their geometry kept), overlays closed.
    pub(super) fn go_home(&mut self) {
        self.close_start();
        self.center_open = false;
        self.mob.recents = false;
        self.mob.pda_menu = false;
        self.mob.hub_open = false;
        self.mob.card = None;
        let ws = self.workspace;
        for w in self.windows.iter_mut().filter(|w| w.workspace == ws && !w.title.starts_with("widget:")) {
            w.state = WinState::Minimized;
        }
    }

    /// Back: close the topmost overlay, else hand Esc to the app on screen.
    pub(super) fn back(&mut self) {
        if self.mob.pin.is_some() {
            self.mob.pin = None;
        } else if self.mob.card.is_some() {
            self.mob.card = None;
        } else if self.mob.pda_menu {
            self.mob.pda_menu = false;
        } else if self.mob.hub_open {
            self.mob.hub_open = false;
        } else if self.start_open {
            self.close_start();
        } else if self.center_open {
            self.center_open = false;
        } else if self.mob.recents {
            self.mob.recents = false;
        } else if !self.home_showing() {
            crate::keyboard::push_typed('\u{1b}');
        }
    }

    pub(super) fn open_shade(&mut self) {
        self.center_open = true;
        self.close_start();
        self.mob.recents = false;
        self.mob.pda_menu = false;
        crate::notify::mark_all_read();
    }

    pub(super) fn open_drawer(&mut self) {
        self.mob.pda_menu = false;
        self.close_start();
        self.start_open = true;
        self.center_open = false;
        self.mob.recents = false;
        self.mob.scroll = 0;
    }

    pub(super) fn launch(&mut self, name: &str) {
        self.mob.pda_menu = false;
        self.mob.card = None;
        self.pending = Some(String::from(name));
        self.close_start();
        self.center_open = false;
        self.mob.recents = false;
    }

    // ---- geometry shared by drawing and hit-testing ----

    pub(super) fn nav_buttons(&self) -> [(i32, i32, i32, i32); 3] {
        let y = self.height - NAV_H;
        let w = self.width;
        [(w / 4 - 36, y, 72, NAV_H), (w / 2 - 36, y, 72, NAV_H), (3 * w / 4 - 36, y, 72, NAV_H)]
    }

    pub(super) fn columns(&self) -> i32 {
        if self.shell.columns > 0 {
            self.shell.columns as i32
        } else if self.width > self.height {
            6
        } else {
            4
        }
    }

    pub(super) fn dock_rect(&self) -> (i32, i32, i32, i32) {
        let (_, b) = self.insets();
        (12, self.height - b - 96, self.width - 24, 84)
    }

    pub(super) fn dock_icon(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, w, h) = self.dock_rect();
        let n = DOCK.len() as i32;
        let cell = w / n;
        (x + cell * i as i32, y, cell, h)
    }

    fn saku_search(&self) -> (i32, i32, i32, i32) {
        let (_, dy, _, _) = self.dock_rect();
        (20, dy - 60, self.width - 40, 44)
    }

    fn saku_fav(&self, i: usize) -> (i32, i32, i32, i32) {
        let cols = self.columns();
        let cw = (self.width - 16) / cols;
        let top = STATUS_H + 190;
        (8 + cw * (i as i32 % cols), top + 96 * (i as i32 / cols), cw, 92)
    }

    /// Taman's grid: (cell w, cell h, rows, cols, top).
    fn taman_grid(&self) -> (i32, i32, i32, i32, i32) {
        let cols = self.columns();
        let cw = (self.width - 16) / cols;
        let ch = 100;
        let top = STATUS_H + 24;
        let (_, dy, _, _) = self.dock_rect();
        let rows = ((dy - 34 - top) / ch).max(1);
        (cw, ch, rows, cols, top)
    }

    fn taman_apps() -> Vec<(&'static str, &'static str)> {
        launcher_apps().into_iter().filter(|a| !DOCK.contains(&a.0)).collect()
    }

    fn taman_pages(&self) -> usize {
        let (_, _, rows, cols, _) = self.taman_grid();
        let per = (rows * cols) as usize;
        Self::taman_apps().len().div_ceil(per).max(1)
    }

    fn taman_cell(&self, slot: usize) -> (i32, i32, i32, i32) {
        let (cw, ch, _, cols, top) = self.taman_grid();
        (8 + cw * (slot as i32 % cols), top + ch * (slot as i32 / cols), cw, ch)
    }

    /// The drawer / tablet launcher panel.
    fn launcher_rect(&self) -> (i32, i32, i32, i32) {
        let (t, b) = self.insets();
        (0, t, self.width, self.height - t - b)
    }

    fn launcher_search(&self) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.launcher_rect();
        let sw = (w - 40).min(520);
        (x + (w - sw) / 2, y + 14, sw, 44)
    }

    /// The drawer's rows at their y (scroll applied), visible or not.
    fn drawer_rows(&self) -> Vec<(i32, Row)> {
        let (_, _, _, sh) = self.launcher_search();
        let mut y = self.launcher_rect().1 + 14 + sh + 12 - self.mob.scroll;
        let mut out = Vec::new();
        if !self.search.is_empty() {
            for i in 0..self.results.len().min(20) {
                out.push((y, Row::Hit(i)));
                y += DRAWER_ROW;
            }
            return out;
        }
        let mut last = '\0';
        for (name, label) in sorted_apps() {
            let c = initial(label);
            if c != last {
                out.push((y, Row::Head(c)));
                y += DRAWER_HEAD;
                last = c;
            }
            out.push((y, Row::App(name, label)));
            y += DRAWER_ROW;
        }
        out
    }

    fn drawer_max_scroll(&self) -> i32 {
        let rows = {
            let mut m = self.clone_light();
            m.mob.scroll = 0;
            m.drawer_rows()
        };
        let (_, y, _, h) = self.launcher_rect();
        let end = rows.last().map_or(0, |(ry, r)| ry + if matches!(r, Row::Head(_)) { DRAWER_HEAD } else { DRAWER_ROW });
        (end - (y + h) + 16).max(0)
    }

    /// The tablet launcher's grid cell `i`.
    fn tablet_cell(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.launcher_rect();
        let cols = if self.shell.columns > 0 { self.shell.columns as i32 } else { ((w - 80) / 124).max(3) };
        let gw = cols * 124;
        let x0 = x + (w - gw) / 2;
        let y0 = y + 14 + 44 + 28 - self.mob.scroll;
        (x0 + 124 * (i as i32 % cols), y0 + 112 * (i as i32 / cols), 124, 112)
    }

/// Quick settings in the shade: quiet, theme, rotation, brightness, Settings.
pub(super) const SHADE_TILES: usize = 5;

/// The brightness tile's steps: 100 -> 70 -> 40 -> 20 -> 100.
pub(super) fn next_brightness(now: u32) -> u32 {
    match now {
        n if n > 70 => 70,
        n if n > 40 => 40,
        n if n > 20 => 20,
        _ => 100,
    }
}

    fn shade_rect(&self) -> (i32, i32, i32, i32) {
        let w = self.width.min(560);
        let h = (self.height * 7 / 10).max(260);
        ((self.width - w) / 2, 0, w, h)
    }

    fn shade_tile(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.shade_rect();
        let tw = (w - 24 - (Self::SHADE_TILES as i32 - 1) * 8) / Self::SHADE_TILES as i32;
        (x + 12 + i as i32 * (tw + 8), y + STATUS_H + 72, tw, 64)
    }

    fn shade_card(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.shade_rect();
        (x + 12, y + STATUS_H + 182 + i as i32 * (CENTER_CARD_H + 8), w - 24, CENTER_CARD_H)
    }

    fn shade_cards(&self) -> usize {
        let (_, y, _, h) = self.shade_rect();
        ((y + h - 12 - (y + STATUS_H + 182)) / (CENTER_CARD_H + 8)).max(0) as usize
    }

    fn shade_clear(&self) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.shade_rect();
        (x + w - 12 - 110, y + STATUS_H + 146, 110, 26)
    }

    pub(super) fn recent_windows(&self) -> Vec<(u32, String)> {
        let ws = self.workspace;
        self.windows.iter().rev().filter(|w| w.workspace == ws && !w.title.starts_with("widget:")).map(|w| (w.id, w.title.clone())).collect()
    }

    fn recent_card(&self, i: usize) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        let w = (self.width - 40).min(560);
        ((self.width - w) / 2, t + 64 + i as i32 * (RECENT_H + 12), w, RECENT_H)
    }

    fn recent_close(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.recent_card(i);
        (x + w - 52, y + 24, 44, 44)
    }

    fn recent_clear(&self) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        let (x, _, w, _) = self.recent_card(0);
        (x + w - 130, t + 18, 130, 32)
    }

    fn recent_slots(&self) -> usize {
        let (t, b) = self.insets();
        ((self.height - b - t - 64) / (RECENT_H + 12)).max(1) as usize
    }

    fn pin_rect(&self) -> (i32, i32, i32, i32) {
        let (w, h) = (300, 440);
        ((self.width - w) / 2, (self.height - h) / 2, w, h)
    }

    /// PIN keypad key `i` (0..12): 1-9, delete, 0, OK.
    fn pin_key(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, _, _) = self.pin_rect();
        (x + 18 + 92 * (i as i32 % 3), y + 150 + 68 * (i as i32 / 3), 80, 56)
    }

    /// A light copy for layout questions (no windows).
    fn clone_light(&self) -> MobileView {
        MobileView { width: self.width, height: self.height, shell: self.shell.clone(), search: self.search.clone(), results: self.results.len(), mob: self.mob.clone() }
    }

    // ---- input ----

    /// A press on the shell in a layout other than the desktop. Some(true) =
    /// consumed, None = let the Kebun code handle it (the tablet's taskbar).
    pub(super) fn mobile_click(&mut self, cx: i32, cy: i32) -> Option<bool> {
        match self.shell.layout {
            Layout::Desktop => None,
            Layout::Kiosk => Some(false),
            Layout::Tablet => {
                if !self.start_open {
                    return None;
                }
                if cy >= self.height - TASKBAR_H {
                    return None; // the Start button closes it
                }
                Some(self.launcher_click(cx, cy))
            }
            _ => Some(self.phone_click(cx, cy)),
        }
    }

    fn launcher_click(&mut self, cx: i32, cy: i32) -> bool {
        if hit(cx, cy, self.launcher_search()) {
            self.search_armed = true; // the keyboard comes up for it
            return true; // typing goes to the search box
        }
        if !self.search.is_empty() {
            let rows = self.drawer_rows();
            for (y, r) in rows {
                if let Row::Hit(i) = r {
                    if cy >= y && cy < y + DRAWER_ROW {
                        if let Some(a) = self.results.get(i).map(|h| h.action.clone()) {
                            self.launch(&a);
                        }
                        return true;
                    }
                }
            }
            return true;
        }
        if self.shell.layout == Layout::Tablet {
            let apps = launcher_apps();
            if let Some(i) = (0..apps.len()).find(|&i| hit(cx, cy, self.tablet_cell(i))) {
                self.launch(apps[i].0);
            } else {
                self.close_start();
            }
            return true;
        }
        let (_, ly, _, lh) = self.launcher_rect();
        if cy < ly || cy >= ly + lh {
            self.close_start();
            return true;
        }
        for (y, r) in self.drawer_rows() {
            if let Row::App(name, _) = r {
                if cy >= y && cy < y + DRAWER_ROW {
                    self.launch(name);
                    return true;
                }
            }
        }
        true
    }

    fn phone_click(&mut self, cx: i32, cy: i32) -> bool {
        let (t, b) = self.insets();
        if let Some(r) = self.big_click(cx, cy) {
            return r; // TV / watch
        }
        if self.shell.layout == Layout::Pda && !self.center_open && !self.mob.recents && self.pda_click(cx, cy) {
            return true; // Saku's top bar, soft keys and Start menu
        }
        if self.mob.card.is_some() {
            return self.cards_click(cx, cy);
        }
        // the bars first: they stay reachable over everything
        if cy >= self.height - b {
            if self.has_nav_buttons() {
                let [back, home, recents] = self.nav_buttons();
                if hit(cx, cy, back) {
                    self.back();
                } else if hit(cx, cy, home) {
                    self.go_home();
                } else if hit(cx, cy, recents) && self.shell.layout == Layout::Ubin {
                    self.ubin_search();
                } else if hit(cx, cy, recents) {
                    let open = !self.mob.recents;
                    self.close_start();
                    self.center_open = false;
                    self.mob.recents = open;
                }
            } else if self.home_showing() && !self.start_open && !self.center_open && !self.mob.recents {
                self.mob.recents = true; // the indicator on the home screen: the switcher
            } else {
                self.go_home();
            }
            return true;
        }
        if cy < t && !self.center_open {
            self.open_shade();
            return true;
        }
        if self.mob.hub_open {
            return self.hub_click(cx, cy);
        }
        if self.center_open {
            self.shade_click(cx, cy);
            return true;
        }
        if self.mob.recents {
            self.recents_click(cx, cy);
            return true;
        }
        if self.start_open {
            return self.launcher_click(cx, cy);
        }
        if !self.home_showing() {
            return false; // the app's own area
        }
        if let Some(r) = self.s4_home_click(cx, cy) {
            return r;
        }
        match self.shell.layout {
            Layout::Saku => {
                if hit(cx, cy, self.saku_search()) {
                    self.open_drawer();
                    self.search_armed = true; // the pill is a search box: type at once
                    return true;
                }
                if let Some(i) = (0..FAVORITES.len()).find(|&i| hit(cx, cy, self.saku_fav(i))) {
                    self.launch(FAVORITES[i]);
                    return true;
                }
            }
            _ => {
                let (_, _, rows, cols, _) = self.taman_grid();
                let per = (rows * cols) as usize;
                let apps = Self::taman_apps();
                let first = self.mob.page.min(self.taman_pages() - 1) * per;
                for slot in 0..per {
                    if first + slot < apps.len() && hit(cx, cy, self.taman_cell(slot)) {
                        self.launch(apps[first + slot].0);
                        return true;
                    }
                }
                let (_, dy, _, _) = self.dock_rect();
                if cy >= dy - 30 && cy < dy {
                    self.mob.page = (self.mob.page + 1) % self.taman_pages();
                    return true;
                }
            }
        }
        if let Some(i) = (0..DOCK.len()).find(|&i| hit(cx, cy, self.dock_icon(i))) {
            self.launch(DOCK[i]);
        }
        true
    }

    fn shade_click(&mut self, cx: i32, cy: i32) {
        if !hit(cx, cy, self.shade_rect()) {
            self.center_open = false;
            return;
        }
        if hit(cx, cy, self.shade_tile(0)) {
            crate::notify::set_dnd(!crate::notify::dnd());
        } else if hit(cx, cy, self.shade_tile(1)) {
            self.pending = Some(String::from("@theme"));
        } else if hit(cx, cy, self.shade_tile(2)) {
            // turn the screen: portrait <-> landscape (setting ORIENTATION)
            let portrait = self.height > self.width;
            crate::device::set_orientation_setting(if portrait { 2 } else { 1 });
        } else if hit(cx, cy, self.shade_tile(3)) {
            crate::handheld::set_brightness(Self::next_brightness(crate::handheld::brightness()));
        } else if hit(cx, cy, self.shade_tile(4)) {
            self.launch("msetting");
        } else if hit(cx, cy, self.shade_clear()) {
            crate::notify::clear();
        } else {
            let notes = crate::notify::list();
            for (i, n) in notes.iter().rev().take(self.shade_cards()).enumerate() {
                if hit(cx, cy, self.shade_card(i)) {
                    crate::notify::remove(n.id);
                    break;
                }
            }
        }
    }

    fn recents_click(&mut self, cx: i32, cy: i32) {
        let list = self.recent_windows();
        if !list.is_empty() && hit(cx, cy, self.recent_clear()) {
            for (id, _) in list {
                self.press_button(id, TitleButton::Close);
            }
            self.mob.recents = false;
            return;
        }
        for (i, (id, _)) in list.iter().take(self.recent_slots()).enumerate() {
            if hit(cx, cy, self.recent_close(i)) {
                self.press_button(*id, TitleButton::Close);
                return;
            }
            if hit(cx, cy, self.recent_card(i)) {
                self.mob.recents = false;
                self.focus(*id);
                return;
            }
        }
        self.mob.recents = false;
    }

    pub(super) fn pin_click(&mut self, cx: i32, cy: i32) {
        if !hit(cx, cy, self.pin_rect()) {
            self.mob.pin = None;
            return;
        }
        for i in 0..12 {
            if hit(cx, cy, self.pin_key(i)) {
                let c = match i {
                    0..=8 => char::from(b'1' + i as u8),
                    9 => '\u{8}',
                    10 => '0',
                    _ => '\n',
                };
                self.pin_key_char(c);
                return;
            }
        }
    }

    /// A key for the PIN dialog: digits, Backspace, Enter (check), Esc.
    pub(super) fn pin_key_char(&mut self, c: char) {
        let Some(pin) = self.mob.pin.as_mut() else { return };
        match c {
            '0'..='9' if pin.len() < PIN_MAX => {
                pin.push(c);
                self.mob.pin_wrong = false;
            }
            '\u{8}' => {
                pin.pop();
            }
            '\u{1b}' => self.mob.pin = None,
            '\n' | '\r' => {
                let typed = core::mem::take(pin);
                if crate::shellpack::unlock(&typed) {
                    self.mob.pin = None;
                } else {
                    self.mob.pin_wrong = true;
                }
            }
            _ => {}
        }
    }

    /// A gesture over the shell. Returns true when it was used.
    pub(super) fn mobile_gesture(&mut self, kind: u64, param: i32) -> bool {
        use bz_abi::gesture::{self as g, direction as d};
        let dir = (param & 0xF) as u64;
        match self.shell.layout {
            Layout::Kiosk => kind == g::EDGE_SWIPE, // swallowed: a kiosk has no edges
            Layout::Desktop | Layout::Tablet => false,
            _ => {
                if let Some(used) = self.s4_gesture(kind, dir) {
                    return used;
                }
                if let Some(used) = self.big_gesture(kind, dir) {
                    return used;
                }
                if kind == g::EDGE_SWIPE {
                    match dir {
                        d::UP => {
                            if self.home_showing() && !self.start_open && !self.mob.recents {
                                if self.shell.layout == Layout::Saku {
                                    self.open_drawer();
                                } else {
                                    self.mob.recents = true;
                                }
                            } else {
                                self.go_home();
                            }
                        }
                        d::DOWN => self.open_shade(),
                        _ => self.back(), // a side edge = back, as on phones
                    }
                    return true;
                }
                if kind != g::SWIPE {
                    return false;
                }
                if self.start_open {
                    let step = 4 * DRAWER_ROW;
                    match dir {
                        d::UP => self.mob.scroll = (self.mob.scroll + step).min(self.drawer_max_scroll()),
                        d::DOWN => {
                            if self.mob.scroll == 0 {
                                self.close_start();
                            } else {
                                self.mob.scroll = (self.mob.scroll - step).max(0);
                            }
                        }
                        _ => return false,
                    }
                    return true;
                }
                if self.home_showing() && !self.mob.recents && !self.center_open {
                    match (self.shell.layout, dir) {
                        (Layout::Taman, d::LEFT) => self.mob.page = (self.mob.page + 1).min(self.taman_pages() - 1),
                        (Layout::Taman, d::RIGHT) => self.mob.page = self.mob.page.saturating_sub(1),
                        (Layout::Saku, d::UP) => self.open_drawer(),
                        (_, d::DOWN) => {
                            self.center_open = true;
                            crate::notify::mark_all_read();
                        }
                        _ => return false,
                    }
                    return true;
                }
                false
            }
        }
    }

    /// Wheel notches over the shell (positive = away from the user).
    pub(super) fn mobile_wheel(&mut self, notches: i64) -> bool {
        if self.start_open && self.shell.layout != Layout::Desktop {
            let max = self.drawer_max_scroll();
            self.mob.scroll = (self.mob.scroll - notches as i32 * DRAWER_ROW).clamp(0, max.max(0));
            return true;
        }
        if self.shell.layout == Layout::Ubin && self.home_showing() {
            self.mob.scroll = (self.mob.scroll - notches as i32 * 60).clamp(0, self.ubin_max_scroll());
            return true;
        }
        if let Some(used) = self.big_wheel(notches) {
            return used;
        }
        if self.shell.layout == Layout::Taman && self.home_showing() {
            let n = self.taman_pages();
            self.mob.page = if notches < 0 { (self.mob.page + 1).min(n - 1) } else { self.mob.page.saturating_sub(1) };
            return true;
        }
        false
    }

    /// What the shell's own drawing depends on beyond the Kebun keys.
    pub(super) fn mobile_key(&self) -> u64 {
        let mut k = gfx::mix(self.shell.layout as u64, self.shell.accent as u64);
        k = gfx::mix(k, (self.mob.recents as u64) | (self.mob.pin_wrong as u64) << 1 | (self.home_showing() as u64) << 2);
        k = gfx::mix(k, self.mob.page as u64 | (self.mob.scroll as u32 as u64) << 16);
        k = gfx::mix(k, self.mob.pin.as_ref().map_or(0, |p| p.len() as u64 + 1));
        k = gfx::mix(k, (self.mob.pda_menu as u64) | (self.mob.hub_open as u64) << 1 | self.mob.card.map_or(0, |c| c.len() as u64 + 1) << 2);
        k = gfx::mix(k, self.big_key());
        if self.is_phone() {
            let (p, c, _) = crate::handheld::battery();
            k = gfx::mix(k, (p as u32 as u64) << 1 | c as u64);
            k = gfx::mix(k, crate::handheld::brightness() as u64);
            let (t, n) = tray_time();
            k = gfx::mix_bytes(k, &t[..n]);
            k = gfx::mix(gfx::mix(k, crate::notify::unread() as u64), crate::net::link_kind() as u64);
            k = gfx::mix(k, crate::notify::dnd() as u64);
        }
        k
    }

    // ---- drawing ----

    /// Under the windows: the phone home screen.
    pub(super) fn draw_shell_back(&self, canvas: &mut Canvas, th: &theme::Theme) {
        if !self.home_showing() {
            return;
        }
        if self.draw_s4_home(canvas, th) || self.draw_big_home(canvas, th) {
            return;
        }
        // a scrim so labels read on any wallpaper
        let (_, dy, _, _) = self.dock_rect();
        // (soft gradients: a hard-edged band read as a stray panel)
        let top = if self.shell.layout == Layout::Saku { STATUS_H + 170 } else { STATUS_H + 60 };
        fade(canvas, 0, top, self.width, 96, 0);
        fade(canvas, dy - 90, self.height - dy + 90, self.width, 0, 80);
        match self.shell.layout {
            Layout::Saku => self.draw_saku_home(canvas, th),
            _ => self.draw_taman_home(canvas, th),
        }
    }

    fn draw_saku_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let white = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        let (t, n) = tray_time();
        let time = core::str::from_utf8(&t[..n]).unwrap_or("");
        let x = 28;
        canvas.draw_text_scaled(x + 2, STATUS_H + 28, time, gfx::rgb(0x06, 0x12, 0x0C), gfx::TextStyle::Heading, 3, 2, 150);
        canvas.draw_text_scaled(x, STATUS_H + 26, time, white, gfx::TextStyle::Heading, 3, 2, 255);
        let (day, d, month) = today();
        let date = format!("{}, {} {}", day, d, month);
        shadowed_text(canvas, x + 4, STATUS_H + 112, &date, crate::theme::LICHEN, self.width - 20, gfx::TextStyle::Strong);
        // the leaf rule: Saku's one accent
        fill_rounded(canvas, x + 4, STATUS_H + 140, 56, 4, 2, accent);
        for (i, name) in FAVORITES.iter().enumerate() {
            let r = self.saku_fav(i);
            self.draw_launcher_icon(canvas, name, label_of(name), r, white, true);
        }
        let s = self.saku_search();
        blend_rounded(canvas, s.0, s.1, s.2, s.3, s.3 / 2, gfx::rgb(0xFF, 0xFF, 0xFF), 46);
        draw_search_glass(canvas, s.0 + 18, s.1 + s.3 / 2, white);
        canvas.draw_text_styled(s.0 + 44, s.1 + 13, "Cari aplikasi dan berkas", crate::theme::LICHEN, s.0 + s.2 - 12, gfx::TextStyle::Body);
        self.draw_dock(canvas, th, true);
    }

    fn draw_taman_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let white = gfx::rgb(0xFF, 0xFF, 0xFF);
        let (_, _, rows, cols, _) = self.taman_grid();
        let per = (rows * cols) as usize;
        let apps = Self::taman_apps();
        let pages = self.taman_pages();
        let page = self.mob.page.min(pages - 1);
        for slot in 0..per {
            if let Some((name, label)) = apps.get(page * per + slot) {
                self.draw_launcher_icon(canvas, name, label, self.taman_cell(slot), white, true);
            }
        }
        // page dots
        let (_, dy, _, _) = self.dock_rect();
        let total = pages as i32 * 14 - 6;
        let x0 = (self.width - total) / 2;
        for p in 0..pages as i32 {
            let on = p as usize == page;
            fill_rounded(canvas, x0 + p * 14, dy - 20, 8, 8, 4, if on { white } else { darken(white, 150) });
        }
        self.draw_dock(canvas, th, false);
    }

    pub(super) fn draw_dock(&self, canvas: &mut Canvas, th: &theme::Theme, labels: bool) {
        let (x, y, w, h) = self.dock_rect();
        let glass = if self.shell.layout == Layout::Taman { gfx::rgb(0xFF, 0xFF, 0xFF) } else { th.taskbar_bg };
        blend_rounded(canvas, x, y, w, h, 24, glass, if self.shell.layout == Layout::Taman { 52 } else { 170 });
        for (i, name) in DOCK.iter().enumerate() {
            let r = self.dock_icon(i);
            let label = if labels { label_of(name) } else { "" };
            self.draw_launcher_icon(canvas, name, label, r, gfx::rgb(0xF4, 0xFA, 0xEE), labels);
        }
    }

    /// An app icon centred in `r`, with its label under it (empty = none).
    pub(super) fn draw_launcher_icon(&self, canvas: &mut Canvas, name: &str, label: &str, r: (i32, i32, i32, i32), color: Color, hover: bool) {
        let sz = crate::icons::size(true);
        let ix = r.0 + (r.2 - sz) / 2;
        let iy = r.1 + if label.is_empty() { (r.3 - sz) / 2 } else { 8 };
        if hover && hit(self.cursor.0, self.cursor.1, r) && !self.is_phone() {
            blend_rounded(canvas, r.0 + 4, r.1 + 2, r.2 - 8, r.3 - 4, 12, gfx::rgb(0xFF, 0xFF, 0xFF), 30);
        }
        draw_app_icon(canvas, name, if label.is_empty() { name } else { label }, ix, iy, true);
        if !label.is_empty() {
            let tw = gfx::text_width(label, gfx::TextStyle::Body).min(r.2 - 6);
            shadowed_text(canvas, r.0 + (r.2 - tw) / 2, iy + sz + 6, label, color, r.0 + r.2 - 3, gfx::TextStyle::Body);
        }
    }

    /// Over the windows: bars and the shell's panels.
    pub(super) fn draw_shell_front(&self, canvas: &mut Canvas, th: &theme::Theme) {
        match self.shell.layout {
            Layout::Desktop => {}
            Layout::Kiosk => {}
            Layout::Tablet => {
                if self.start_open {
                    self.draw_tablet_launcher(canvas, th);
                }
            }
            _ => {
                if self.start_open {
                    self.draw_drawer(canvas, th);
                }
                if self.mob.recents {
                    self.draw_recents(canvas, th);
                }
                self.draw_s4_front(canvas, th);
                if !self.draw_s4_bars(canvas, th) && !self.draw_big_bars(canvas, th) {
                    self.draw_status(canvas, th);
                    self.draw_bottom(canvas, th);
                }
                if self.center_open {
                    self.draw_shade(canvas, th);
                }
            }
        }
        if self.mob.pin.is_some() {
            self.draw_pin(canvas, th);
        }
    }

    fn draw_status(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let over_home = self.home_showing() && !self.start_open && !self.mob.recents;
        let bg = if self.shell.layout == Layout::Taman { gfx::rgb(0, 0, 0) } else { darken(th.taskbar_bg, 30) };
        if !over_home {
            canvas.fill_rect(0, 0, self.width, STATUS_H, bg);
        }
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let (t, n) = tray_time();
        let time = core::str::from_utf8(&t[..n]).unwrap_or("");
        if self.shell.layout == Layout::Taman {
            // time on the left, bold; icons on the right
            canvas.draw_text_styled(22, 6, time, fg, self.width / 2, gfx::TextStyle::Strong);
        } else {
            canvas.draw_text_styled(14, 6, time, fg, self.width / 2, gfx::TextStyle::Body);
        }
        let mut rx = self.width - 12;
        // bell + unread count
        let unread = crate::notify::unread();
        rx -= 22;
        draw_bell(canvas, rx, 6, fg);
        if unread > 0 {
            fill_rounded(canvas, rx + 13, 4, 8, 8, 4, self.shell_accent(th));
        }
        if crate::notify::dnd() {
            rx -= 20;
            canvas.ellipse(rx, 8, 12, 12, fg, false);
            canvas.fill_rect(rx + 3, 13, 7, 2, fg);
        }
        // battery: percentage + glyph (only when there is one)
        let (pct, charging, _) = crate::handheld::battery();
        if pct >= 0 {
            rx -= 30;
            super::shells::draw_battery(canvas, rx, 9, pct, charging, fg, gfx::rgb(0xE0, 0x6B, 0x5C));
            let s = format!("{}%", pct);
            let tw = gfx::text_width(&s, gfx::TextStyle::Body);
            rx -= tw + 4;
            canvas.draw_text_styled(rx, 6, &s, fg, rx + tw + 2, gfx::TextStyle::Body);
        }
        rx -= 32;
        let mut quiet = *th;
        quiet.text = fg;
        draw_net_icon(canvas, &quiet, (rx, 2, 30, STATUS_H - 4), false, false);
    }

    fn draw_bottom(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (_, b) = self.insets();
        let y = self.height - b;
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let over_home = self.home_showing() && !self.start_open && !self.mob.recents;
        if self.has_nav_buttons() {
            if !over_home || self.shell.layout == Layout::Ubin {
                canvas.fill_rect(0, y, self.width, b, darken(th.taskbar_bg, 30));
            }
            let [back, home, recents] = self.nav_buttons();
            // back: a left-pointing triangle
            let (bx, by) = (back.0 + back.2 / 2, back.1 + back.3 / 2);
            for i in 0..9 {
                canvas.fill_rect(bx - 5 + i, by - i * 6 / 9, 1, 1 + 2 * (i * 6 / 9), fg);
            }
            // home: a ring
            canvas.ellipse(home.0 + home.2 / 2 - 8, home.1 + home.3 / 2 - 8, 16, 16, fg, false);
            canvas.ellipse(home.0 + home.2 / 2 - 7, home.1 + home.3 / 2 - 7, 14, 14, fg, false);
            // recents: a rounded square, filled with the accent while open
            // (Ubin: the third button searches -- a magnifying glass)
            let (qx, qy) = (recents.0 + recents.2 / 2 - 7, recents.1 + recents.3 / 2 - 7);
            if self.shell.layout == Layout::Ubin {
                draw_search_glass(canvas, qx + 7, qy + 7, fg);
            } else if self.mob.recents {
                fill_rounded(canvas, qx, qy, 14, 14, 3, self.shell_accent(th));
            } else {
                outline_rounded(canvas, qx, qy, 14, 14, 3, 2, fg);
            }
        } else {
            if !over_home {
                canvas.fill_rect(0, y, self.width, b, gfx::rgb(0, 0, 0));
            }
            let w = (self.width / 3).clamp(100, 140);
            fill_rounded(canvas, (self.width - w) / 2, y + b - 10, w, 5, 3, fg);
        }
    }

    fn draw_drawer(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (x, y, w, h) = self.launcher_rect();
        let bg = darken(th.taskbar_bg, 18);
        canvas.fill_rect(x, y, w, h, bg);
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        for (ry, r) in self.drawer_rows() {
            if ry + DRAWER_ROW <= y + 70 || ry >= y + h {
                continue;
            }
            match r {
                Row::Head(c) => {
                    let mut b = [0u8; 4];
                    canvas.draw_text_styled(x + 24, ry + 8, c.encode_utf8(&mut b), accent, x + 60, gfx::TextStyle::Strong);
                    canvas.fill_rect(x + 46, ry + 16, w - 70, 1, darken(fg, 170));
                }
                Row::App(name, label) => {
                    let s = crate::icons::size(false);
                    draw_app_icon(canvas, name, label, x + 24, ry + (DRAWER_ROW - s) / 2, false);
                    canvas.draw_text_styled(x + 24 + s + 16, ry + 18, label, fg, x + w - 20, gfx::TextStyle::Body);
                }
                Row::Hit(i) => {
                    if let Some(hit_) = self.results.get(i) {
                        if i == self.sel {
                            blend_rounded(canvas, x + 12, ry + 2, w - 24, DRAWER_ROW - 4, 12, accent, 60);
                        }
                        let s = crate::icons::size(false);
                        if !hit_.icon.is_empty() {
                            draw_app_icon(canvas, &hit_.icon, &hit_.label, x + 24, ry + (DRAWER_ROW - s) / 2, false);
                        }
                        canvas.draw_text_styled(x + 24 + s + 16, ry + 8, &hit_.label, fg, x + w - 20, gfx::TextStyle::Strong);
                        canvas.draw_text_styled(x + 24 + s + 16, ry + 28, &hit_.detail, crate::theme::LICHEN, x + w - 20, gfx::TextStyle::Body);
                    }
                }
            }
        }
        // the search field stays on top of the scrolled list
        canvas.fill_rect(x, y, w, 70, bg);
        self.draw_search_field(canvas, th, self.launcher_search());
        if !self.search.is_empty() && self.results.is_empty() {
            canvas.draw_text_styled(x + 24, y + 90, "Tidak ada yang cocok.", crate::theme::LICHEN, x + w - 20, gfx::TextStyle::Body);
        }
    }

    fn draw_search_field(&self, canvas: &mut Canvas, th: &theme::Theme, s: (i32, i32, i32, i32)) {
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        fill_rounded(canvas, s.0, s.1, s.2, s.3, s.3 / 2, shift(th.taskbar_bg, 22));
        draw_search_glass(canvas, s.0 + 18, s.1 + s.3 / 2, fg);
        if self.search.is_empty() {
            canvas.draw_text_styled(s.0 + 44, s.1 + 13, "Cari aplikasi dan berkas", crate::theme::LICHEN, s.0 + s.2 - 12, gfx::TextStyle::Body);
        } else {
            let end = canvas.draw_text_styled(s.0 + 44, s.1 + 13, &self.search, fg, s.0 + s.2 - 12, gfx::TextStyle::Body);
            canvas.fill_rect(end + 2, s.1 + 12, 2, 20, self.shell_accent(th));
        }
    }

    fn draw_tablet_launcher(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (x, y, w, h) = self.launcher_rect();
        blend_rounded(canvas, x, y, w, h, 0, darken(th.taskbar_bg, 20), 225);
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        if self.search.is_empty() {
            for (i, (name, label)) in launcher_apps().iter().enumerate() {
                let r = self.tablet_cell(i);
                if r.1 + r.3 <= y + 70 || r.1 >= y + h {
                    continue;
                }
                self.draw_launcher_icon(canvas, name, label, r, fg, true);
            }
        } else {
            let s = self.launcher_search();
            for (ry, r) in self.drawer_rows() {
                let Row::Hit(i) = r else { continue };
                let Some(hit_) = self.results.get(i) else { continue };
                if ry >= y + h {
                    break;
                }
                if i == self.sel {
                    blend_rounded(canvas, s.0, ry + 2, s.2, DRAWER_ROW - 4, 12, self.shell_accent(th), 60);
                }
                canvas.draw_text_styled(s.0 + 16, ry + 8, &hit_.label, fg, s.0 + s.2 - 16, gfx::TextStyle::Strong);
                canvas.draw_text_styled(s.0 + 16, ry + 28, &hit_.detail, crate::theme::LICHEN, s.0 + s.2 - 16, gfx::TextStyle::Body);
            }
        }
        blend_rounded(canvas, x, y, w, 70, 0, darken(th.taskbar_bg, 20), 255);
        self.draw_search_field(canvas, th, self.launcher_search());
    }

    fn draw_recents(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (t, b) = self.insets();
        blend_rounded(canvas, 0, t, self.width, self.height - t - b, 0, gfx::rgb(0, 0, 0), 190);
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let list = self.recent_windows();
        let (cx0, _, _, _) = self.recent_card(0);
        canvas.draw_text_styled(cx0, t + 22, "Aplikasi terbaru", fg, self.width / 2 + 60, gfx::TextStyle::Strong);
        if list.is_empty() {
            canvas.draw_text_styled(cx0, t + 70, "Tidak ada aplikasi yang terbuka.", crate::theme::LICHEN, self.width - 20, gfx::TextStyle::Body);
            return;
        }
        let c = self.recent_clear();
        outline_rounded(canvas, c.0, c.1, c.2, c.3, c.3 / 2, 1, crate::theme::LICHEN);
        canvas.draw_text_styled(c.0 + 18, c.1 + 8, "Tutup semua", fg, c.0 + c.2 - 6, gfx::TextStyle::Body);
        for (i, (_, title)) in list.iter().take(self.recent_slots()).enumerate() {
            let (x, y, w, h) = self.recent_card(i);
            fill_rounded(canvas, x, y, w, h, 18, shift(th.taskbar_bg, 14));
            fill_rounded(canvas, x, y, 6, h, 3, self.shell_accent(th));
            let label: &str = title;
            draw_app_icon(canvas, &title.to_ascii_lowercase(), label, x + 20, y + (h - crate::icons::size(true)) / 2, true);
            canvas.draw_text_styled(x + 84, y + h / 2 - 9, label, fg, x + w - 64, gfx::TextStyle::Strong);
            let (bx, by, bw, bh) = self.recent_close(i);
            let (mx, my) = (bx + bw / 2, by + bh / 2);
            canvas.draw_line(mx - 7, my - 7, mx + 7, my + 7, fg);
            canvas.draw_line(mx + 7, my - 7, mx - 7, my + 7, fg);
            canvas.draw_line(mx - 6, my - 7, mx + 8, my + 7, fg);
            canvas.draw_line(mx + 8, my - 7, mx - 6, my + 7, fg);
        }
    }

    fn draw_shade(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (x, y, w, h) = self.shade_rect();
        blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), 110);
        fill_rounded(canvas, x, y - 24, w, h + 24, 24, darken(th.taskbar_bg, 12));
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        let (t, n) = tray_time();
        let time = core::str::from_utf8(&t[..n]).unwrap_or("");
        canvas.draw_text_scaled(x + 20, y + STATUS_H + 4, time, fg, gfx::TextStyle::Heading, 1, 1, 255);
        let (day, d, month) = today();
        let date = format!("{}, {} {}", day, d, month);
        canvas.draw_text_styled(x + 20, y + STATUS_H + 36, &date, crate::theme::LICHEN, x + w - 20, gfx::TextStyle::Body);
        let bright = format!("Terang {}%", crate::handheld::brightness());
        let tiles: [(&str, bool); Self::SHADE_TILES] = [
            ("Senyap", crate::notify::dnd()),
            (if th.dark { "Terang" } else { "Gelap" }, false),
            (if self.height > self.width { "Mendatar" } else { "Tegak" }, false),
            (bright.as_str(), crate::handheld::brightness() < 100),
            ("Setelan", false),
        ];
        for (i, (label, on)) in tiles.iter().enumerate() {
            let (tx, ty, tw, tht) = self.shade_tile(i);
            if *on {
                fill_rounded(canvas, tx, ty, tw, tht, 18, accent);
            } else {
                fill_rounded(canvas, tx, ty, tw, tht, 18, shift(th.taskbar_bg, 26));
            }
            let lw = gfx::text_width(label, gfx::TextStyle::Strong).min(tw - 8);
            canvas.draw_text_styled(tx + (tw - lw) / 2, ty + tht / 2 - 9, label, if *on { th.taskbar_bg } else { fg }, tx + tw - 4, gfx::TextStyle::Strong);
        }
        canvas.draw_text_styled(x + 20, y + STATUS_H + 150, "Notifikasi", fg, x + w / 2, gfx::TextStyle::Strong);
        let notes = crate::notify::list();
        if notes.is_empty() {
            canvas.draw_text_styled(x + 20, y + STATUS_H + 190, "Tidak ada notifikasi.", crate::theme::LICHEN, x + w - 20, gfx::TextStyle::Body);
        } else {
            let c = self.shade_clear();
            outline_rounded(canvas, c.0, c.1, c.2, c.3, c.3 / 2, 1, crate::theme::LICHEN);
            canvas.draw_text_styled(c.0 + 12, c.1 + 5, "Hapus semua", fg, c.0 + c.2 - 4, gfx::TextStyle::Body);
            for (i, n) in notes.iter().rev().take(self.shade_cards()).enumerate() {
                let (rx, ry, rw, rh) = self.shade_card(i);
                fill_rounded(canvas, rx, ry, rw, rh, 14, shift(th.taskbar_bg, 20));
                self.draw_note_text(canvas, th, n, rx + 14, ry + 6, rx + rw - 12);
            }
        }
        // the handle
        fill_rounded(canvas, x + w / 2 - 24, y + h - 12, 48, 4, 2, darken(fg, 120));
    }

    fn draw_pin(&self, canvas: &mut Canvas, th: &theme::Theme) {
        blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), 170);
        let (x, y, w, h) = self.pin_rect();
        fill_rounded(canvas, x, y, w, h, 20, th.win_body);
        outline_rounded(canvas, x, y, w, h, 20, 1, th.win_border);
        let title = "PIN layanan";
        let tw = gfx::text_width(title, gfx::TextStyle::Heading);
        canvas.draw_text_styled(x + (w - tw) / 2, y + 22, title, th.text, x + w - 10, gfx::TextStyle::Heading);
        let hint = if self.mob.pin_wrong { "PIN salah. Coba lagi." } else { "Keluar dari mode kios" };
        let hw = gfx::text_width(hint, gfx::TextStyle::Body);
        let hint_color = if self.mob.pin_wrong { gfx::rgb(0xE0, 0x6B, 0x5C) } else { darken(th.text, 60) };
        canvas.draw_text_styled(x + (w - hw) / 2, y + 60, hint, hint_color, x + w - 10, gfx::TextStyle::Body);
        let typed = self.mob.pin.as_ref().map_or(0, |p| p.len()) as i32;
        let slots = (PIN_MAX as i32).min(typed.max(4));
        let x0 = x + (w - (slots * 22 - 8)) / 2;
        for i in 0..slots {
            if i < typed {
                fill_rounded(canvas, x0 + i * 22, y + 100, 14, 14, 7, self.shell_accent(th));
            } else {
                outline_rounded(canvas, x0 + i * 22, y + 100, 14, 14, 7, 2, darken(th.text, 60));
            }
        }
        for i in 0..12 {
            let (kx, ky, kw, kh) = self.pin_key(i);
            let label = match i {
                0..=8 => ["1", "2", "3", "4", "5", "6", "7", "8", "9"][i],
                9 => "Hapus",
                10 => "0",
                _ => "OK",
            };
            let bg = if i == 11 { self.shell_accent(th) } else { shift(th.win_body, 18) };
            fill_rounded(canvas, kx, ky, kw, kh, 14, bg);
            let style = if i < 9 || i == 10 { gfx::TextStyle::Heading } else { gfx::TextStyle::Strong };
            let lw = gfx::text_width(label, style);
            let fg = if i == 11 { th.win_body } else { th.text };
            canvas.draw_text_styled(kx + (kw - lw) / 2, ky + (kh - gfx::line_height(style)) / 2, label, fg, kx + kw, style);
        }
    }
}

/// Layout questions answered without the windows (the drawer's height).
struct MobileView {
    width: i32,
    height: i32,
    shell: Pack,
    search: String,
    results: usize,
    mob: Mobile,
}

impl MobileView {
    fn drawer_rows(&self) -> Vec<(i32, Row)> {
        let (t, b) = match self.shell.layout {
            Layout::Saku | Layout::Ubin => (STATUS_H, if self.shell.nav == Nav::Buttons { NAV_H } else { INDICATOR_H }),
            Layout::Pda => (super::shells::PDA_TOP, super::shells::SOFTKEY_H),
            Layout::Taman | Layout::Hub | Layout::Cards => (STATUS_H, INDICATOR_H),
            Layout::Kiosk | Layout::Tv | Layout::Watch => (0, 0),
            _ => (0, TASKBAR_H),
        };
        let _ = (self.width, self.height, b);
        let mut y = t + 14 + 44 + 12 - self.mob.scroll;
        let mut out = Vec::new();
        if !self.search.is_empty() {
            for i in 0..self.results.min(20) {
                out.push((y, Row::Hit(i)));
                y += DRAWER_ROW;
            }
            return out;
        }
        let mut last = '\0';
        for (name, label) in sorted_apps() {
            let c = initial(label);
            if c != last {
                out.push((y, Row::Head(c)));
                y += DRAWER_HEAD;
                last = c;
            }
            out.push((y, Row::App(name, label)));
            y += DRAWER_ROW;
        }
        out
    }
}

/// A magnifying glass centred at (x, y).
fn draw_search_glass(canvas: &mut Canvas, x: i32, y: i32, color: Color) {
    canvas.ellipse(x - 7, y - 7, 12, 12, color, false);
    canvas.ellipse(x - 6, y - 6, 10, 10, color, false);
    canvas.draw_line(x + 3, y + 3, x + 7, y + 7, color);
    canvas.draw_line(x + 4, y + 3, x + 8, y + 7, color);
}

/// A small bell with its top-left at (x, y).
fn draw_bell(canvas: &mut Canvas, x: i32, y: i32, color: Color) {
    fill_rounded(canvas, x + 3, y + 1, 10, 11, 5, color);
    canvas.fill_rect(x + 1, y + 10, 14, 3, color);
    canvas.fill_rect(x + 6, y + 14, 4, 2, color);
}

// ---- the WM's public face for the shell engine ----

/// The active shell changed (`shellpack::generation`): apply it. Call from
/// the desktop loop; returns true when the screen needs a redraw.
pub fn shell_poll() -> bool {
    // a reply to the shell offer (given under the WM lock, acted on here)
    let reply = OFFER_REPLY.swap(0, core::sync::atomic::Ordering::Relaxed);
    if reply != 0 {
        crate::shellpack::answer(reply - 1);
    }
    let mut offered = false;
    let offers = crate::shellpack::offers();
    if WM.lock().as_ref().is_some_and(|w| w.offer_seen != offers) {
        let offer = crate::shellpack::offer(); // shellpack lock before WM
        if let Some(wm) = WM.lock().as_mut() {
            wm.offer_seen = offers;
            if wm.offer != offer {
                wm.offer = offer;
                offered = true;
            }
        }
    }
    let gen = crate::shellpack::generation();
    if WM.lock().as_ref().is_none_or(|w| w.shell_gen == gen) {
        return offered;
    }
    let pack = crate::shellpack::active(); // takes the shellpack lock: before WM
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    wm.shell_gen = gen;
    if wm.shell.name == pack.name && wm.shell == pack {
        return false;
    }
    wm.apply_shell(pack);
    true
}

/// The logical screen changed size (a rotation, a new safe area): every
/// window is re-fitted or kept on screen, shell overlays close. Fitted and
/// maximized windows get RESIZE.
pub fn resize_screen(w: usize, h: usize) {
    {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return };
        wm.resize(w as i32, h as i32);
    }
    screen_overwritten();
}

/// The window manager's screen (width, height).
pub fn screen_size() -> Option<(i32, i32)> {
    WM.lock().as_ref().map(|w| (w.width, w.height))
}

/// The same size again: the safe area or the round flag changed.
pub fn resize_screen_same() {
    if let Some((w, h)) = crate::framebuffer::dimensions() {
        resize_screen(w, h);
    }
}

impl Wm {
    pub(super) fn resize(&mut self, w: i32, h: i32) {
        self.width = w;
        self.height = h;
        self.cursor = (self.cursor.0.clamp(0, w - 1), self.cursor.1.clamp(0, h - 1));
        self.close_start();
        self.ctx_menu = None;
        self.drag = Drag::None;
        self.mob.scroll = 0;
        self.mob.page = 0;
        self.safe = crate::display::safe_area();
        let ids: Vec<u32> = self.windows.iter().map(|w| w.id).collect();
        for id in ids {
            let Some(win) = self.windows.iter_mut().find(|x| x.id == id) else { continue };
            if win.fitted {
                win.state = WinState::Normal;
                let saved = win.saved;
                self.fit_window(id);
                if let Some(win) = self.windows.iter_mut().find(|x| x.id == id) {
                    win.saved = saved;
                }
                continue;
            }
            if win.state == WinState::Maximized {
                (win.x, win.y, win.w, win.h) = (0, 0, w, h - TASKBAR_H);
                self.sync_client(id);
                continue;
            }
            // keep a free window reachable: its title bar on screen
            win.w = win.w.min(w);
            win.h = win.h.min(h - TASKBAR_H);
            win.x = win.x.clamp(0, (w - win.w).max(0));
            win.y = win.y.clamp(0, (h - TASKBAR_H - TITLE_H).max(0));
            let s = &mut win.saved;
            s.0 = s.0.clamp(0, (w - s.2.min(w)).max(0));
            s.1 = s.1.clamp(0, (h - TASKBAR_H - TITLE_H).max(0));
        }
    }
}

/// The recovery key in a locked Kios with a PIN: ask for it.
pub fn open_pin() {
    if let Some(wm) = WM.lock().as_mut() {
        wm.mob.pin = Some(String::new());
        wm.mob.pin_wrong = false;
    }
}

/// Self-test of the shell layouts on the live window manager: in Saku a
/// window is fitted edge to edge between the bars and the shell owns the
/// bars; the home button empties the screen and a favourite queues its
/// launch; the drawer opens from the search pill and launches a row; the
/// shade and recent apps open and close; Taman's indicator goes home and then
/// opens the switcher; Kios has no chrome and its PIN dialog takes digits; the
/// desktop again puts the window back where it was.
pub fn shell_layout_self_test() -> Result<usize, &'static str> {
    use crate::shellpack::builtins;
    let packs = builtins();
    let get = |n: &str| packs.iter().find(|p| p.name == n).cloned().ok_or("no built-in shell");
    let (saku, taman, kios, tablet) = (get("kebun-saku")?, get("taman")?, get("kios")?, get("kebun-tablet")?);
    // a toast (e.g. "shell changed") would sit on the shade / clicks below it
    crate::notify::dismiss_toast();
    let id = create_app_window("Uji shell", 320, 240);
    if id == 0 {
        return Err("no window system");
    }
    let mut checks = 0usize;
    let mut g = WM.lock();
    let wm = g.as_mut().ok_or("no window system")?;
    let saved_shell = wm.shell.clone();
    let saved_pending = wm.pending.take();
    let saved_ws = wm.workspace;
    // only our window on screen
    let others: Vec<(u32, WinState)> = wm.windows.iter().filter(|w| w.id != id && w.workspace == saved_ws).map(|w| (w.id, w.state)).collect();
    for w in wm.windows.iter_mut().filter(|w| w.id != id && w.workspace == saved_ws) {
        w.state = WinState::Minimized;
    }
    let orig = wm.windows.iter().find(|w| w.id == id).map(|w| (w.x, w.y, w.w, w.h)).ok_or("window")?;
    let rect = |wm: &Wm| wm.windows.iter().find(|w| w.id == id).map(|w| (w.x, w.y, w.w, w.h, w.state));
    let result = (|| {
        let (w, h) = (wm.width, wm.height);
        // Saku: fitted between the status bar and the navigation bar
        wm.apply_shell(saku.clone());
        let (x, y, ww, wh, st) = rect(wm).ok_or("window")?;
        let client_top = y + BORDER + TITLE_H;
        if x != -BORDER || ww != w + 2 * BORDER || client_top != STATUS_H || y + wh - BORDER != h - NAV_H || st != WinState::Maximized {
            return Err("Saku: window not fitted between the bars");
        }
        checks += 1;
        if !wm.on_chrome(w / 2, 4) || !wm.on_chrome(w / 2, h - 4) || wm.on_chrome(w / 2, h / 2) {
            return Err("Saku: bars / app area routing");
        }
        checks += 1;
        // home: the window goes, the home screen takes the pointer
        let home = wm.nav_buttons()[1];
        wm.shell_click(home.0 + 5, home.1 + 5);
        if !wm.home_showing() || !wm.on_chrome(w / 2, h / 2) {
            return Err("Saku: home button");
        }
        checks += 1;
        let fav = wm.saku_fav(1);
        wm.shell_click(fav.0 + fav.2 / 2, fav.1 + 20);
        if wm.pending.take().as_deref() != Some(FAVORITES[1]) {
            return Err("Saku: a favourite did not launch");
        }
        checks += 1;
        // the drawer from the search pill; a row launches
        let s = wm.saku_search();
        wm.shell_click(s.0 + 30, s.1 + 10);
        if !wm.start_open {
            return Err("Saku: the search pill did not open the drawer");
        }
        let row = wm.drawer_rows().into_iter().find_map(|(ry, r)| if let Row::App(n, _) = r { Some((ry, n)) } else { None }).ok_or("drawer rows")?;
        wm.shell_click(w / 2, row.0 + 10);
        if wm.pending.take().as_deref() != Some(row.1) || wm.start_open {
            return Err("Saku: a drawer row did not launch");
        }
        checks += 1;
        // the shade from the status bar, closed by a tap below it
        wm.shell_click(w / 2, 6);
        let opened = wm.center_open;
        // quick settings: the brightness tile steps the backlight (put back after)
        let was = crate::handheld::brightness();
        let bt = wm.shade_tile(3);
        wm.shell_click(bt.0 + bt.2 / 2, bt.1 + bt.3 / 2);
        let stepped = crate::handheld::brightness() == Wm::next_brightness(was);
        crate::handheld::set_brightness(was);
        wm.shell_click(w / 2, h - NAV_H - 6);
        if !opened || wm.center_open {
            return Err("Saku: the shade");
        }
        if !stepped || Wm::next_brightness(100) != 70 || Wm::next_brightness(20) != 100 {
            return Err("Saku: the shade's brightness tile");
        }
        checks += 1;
        // recent apps: our window is listed; a tap on it brings it back fitted
        let recents = wm.nav_buttons()[2];
        wm.shell_click(recents.0 + 5, recents.1 + 5);
        if !wm.mob.recents || wm.recent_windows().first().map(|r| r.0) != Some(id) {
            return Err("Saku: recent apps");
        }
        let card = wm.recent_card(0);
        wm.shell_click(card.0 + 40, card.1 + 20);
        if wm.mob.recents || wm.home_showing() || rect(wm).map(|r| r.4) != Some(WinState::Maximized) {
            return Err("Saku: a recent card did not restore the app");
        }
        checks += 1;
        // the edge swipe up from an app goes home
        wm.mobile_gesture(bz_abi::gesture::EDGE_SWIPE, bz_abi::gesture::direction::UP as i32);
        if !wm.home_showing() {
            return Err("Saku: edge swipe up");
        }
        checks += 1;
        wm.focus(id);
        // Taman: the indicator goes home, then opens the switcher
        wm.apply_shell(taman.clone());
        let (_, y, _, wh, _) = rect(wm).ok_or("window")?;
        if y + BORDER + TITLE_H != STATUS_H || y + wh - BORDER != h - INDICATOR_H {
            return Err("Taman: window not fitted");
        }
        wm.shell_click(w / 2, h - 5);
        let home = wm.home_showing();
        wm.shell_click(w / 2, h - 5);
        if !home || !wm.mob.recents {
            return Err("Taman: home indicator");
        }
        wm.mob.recents = false;
        checks += 1;
        if wm.taman_pages() > 1 {
            wm.mobile_gesture(bz_abi::gesture::SWIPE, bz_abi::gesture::direction::LEFT as i32);
            if wm.mob.page != 1 {
                return Err("Taman: page swipe");
            }
        }
        checks += 1;
        // Tablet: maximized above the taskbar, Start = the full-screen launcher
        wm.focus(id);
        wm.apply_shell(tablet.clone());
        if rect(wm).map(|r| (r.0, r.1, r.2, r.3)) != Some((0, 0, w, h - TASKBAR_H)) {
            return Err("tablet: window not maximized above the taskbar");
        }
        wm.start_open = true;
        let apps = launcher_apps();
        let c = wm.tablet_cell(2);
        wm.shell_click(c.0 + c.2 / 2, c.1 + 20);
        if wm.pending.take().as_deref() != Some(apps[2].0) || wm.start_open {
            return Err("tablet: launcher cell");
        }
        checks += 1;
        // Kios: no chrome; the PIN dialog takes digits and Esc closes it
        wm.apply_shell(kios.clone());
        let (x, y, _, _, _) = rect(wm).ok_or("window")?;
        if x != -BORDER || y + BORDER + TITLE_H != 0 || wm.on_chrome(w / 2, 2) || wm.on_chrome(w / 2, h - 2) {
            return Err("Kios: chrome left on screen");
        }
        wm.mob.pin = Some(String::new());
        let k5 = wm.pin_key(4);
        wm.shell_click(k5.0 + 5, k5.1 + 5);
        wm.pin_key_char('7');
        let typed = wm.mob.pin.clone();
        wm.pin_key_char('\u{1b}');
        if typed.as_deref() != Some("57") || wm.mob.pin.is_some() {
            return Err("Kios: PIN dialog");
        }
        checks += 1;
        checks += super::shells::s4_self_test(wm, id, &get)?;
        checks += super::big::big_self_test(wm, id, &get)?;
        // back to the desktop: the window where it was
        wm.focus(id);
        wm.apply_shell(get("kebun")?);
        if rect(wm).map(|r| (r.0, r.1, r.2, r.3, r.4)) != Some((orig.0, orig.1, orig.2, orig.3, WinState::Normal)) {
            return Err("desktop: window not put back");
        }
        checks += 1;
        Ok(checks)
    })();
    wm.apply_shell(saved_shell);
    wm.pending = saved_pending;
    for (oid, st) in others {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == oid) {
            w.state = st;
        }
    }
    drop(g);
    close(id);
    result
}

/// Text over the wallpaper: a soft dark halo first, so a light label stays
/// readable over a bright sky or water.
fn shadowed_text(canvas: &mut Canvas, x: i32, y: i32, text: &str, color: Color, clip: i32, style: gfx::TextStyle) {
    let shade = gfx::rgb(0x06, 0x12, 0x0C);
    for (dx, dy) in [(1, 1), (0, 1), (1, 0), (-1, 1), (1, 2)] {
        canvas.draw_text_styled(x + dx, y + dy, text, shade, clip + dx, style);
    }
    canvas.draw_text_styled(x, y, text, color, clip, style);
}

/// A black scrim fading from `from` to `to` alpha over `h` rows (4-row steps).
fn fade(canvas: &mut Canvas, y: i32, h: i32, w: i32, from: i32, to: i32) {
    let mut row = 0;
    while row < h {
        let step = 4.min(h - row);
        let a = from + (to - from) * (row + step / 2) / h.max(1);
        if a > 0 {
            blend_rounded(canvas, 0, y + row, w, step, 0, gfx::rgb(0, 0, 0), a.min(255) as u8);
        }
        row += step;
    }
}

/// Shell `beranda` / `home`: every app off screen (the phone shells' home
/// button, also handy over serial / bz-link).
pub fn go_home_now() -> bool {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    wm.go_home();
    drop(g);
    screen_overwritten();
    true
}
