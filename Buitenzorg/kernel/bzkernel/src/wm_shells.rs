//! The hand-held shells added in Sulur S4, on top of the shared phone engine
//! in `wm_mobile.rs` (status bar, shade, drawer, recent apps):
//!
//! * **Ubin** (the tiled-phone pattern) -- a scrolling start screen of live
//!   tiles (small 1x1, medium 2x2, wide 4x2) that show the clock, unread
//!   notifications and the battery, an A-Z list beside it, and back / start /
//!   search buttons.
//! * **Saku** (the PDA pattern) -- a top bar with the Start menu, the current
//!   title and the clock; a "Hari Ini" (Today) screen of summary rows; two
//!   soft keys at the bottom.
//! * **Kotak Masuk** (the keyboard-phone pattern) -- the hub: every message
//!   in one list, opened from the left edge; active frames of the running
//!   apps; a second page of apps; typing on the home screen searches.
//! * **Kartu Layanan** (the service-card pattern) -- cards with live data on
//!   the home screen (clock, device, notifications, running apps), a grid and
//!   a dock; a long press on an app shows its card.
//!
//! As everywhere in Buitenzorg's shells, only interaction patterns are
//! borrowed: names, colours, glyphs and artwork are our own.

use super::mobile::{label_of, launcher_apps, DOCK, INDICATOR_H, NAV_H, STATUS_H};
use super::*;
use crate::shellpack::Layout;
use alloc::format;

/// Saku's top bar and soft-key bar.
pub(super) const PDA_TOP: i32 = 34;
pub(super) const SOFTKEY_H: i32 = 42;

/// A live tile's content.
#[derive(Clone, Copy, PartialEq)]
enum Live {
    Clock,
    Notes,
    Battery,
    App,
}

/// One tile of the Ubin start screen: (launch name, width, height in units, content, colour).
const TILES: [(&str, i32, i32, Live, u32); 14] = [
    ("mclock", 4, 2, Live::Clock, 0x2E6B45),
    ("@notes", 2, 2, Live::Notes, 0x8A5A2B),
    ("mnotes", 2, 2, Live::App, 0x3C7A5A),
    ("msetting", 1, 1, Live::App, 0x4B5E52),
    ("mcalc", 1, 1, Live::App, 0x2F5D7A),
    ("mfiles", 1, 1, Live::App, 0x6D7B2E),
    ("peramban", 1, 1, Live::App, 0x2B6F7A),
    ("@battery", 2, 2, Live::Battery, 0x5A6B2E),
    ("mmusik", 2, 2, Live::App, 0x7A3B5A),
    ("masisten", 4, 2, Live::App, 0x3B4F7A),
    ("mstudio", 2, 2, Live::App, 0x2E5F55),
    ("mkonsol", 1, 1, Live::App, 0x333F38),
    ("mimage", 1, 1, Live::App, 0x7A6A2B),
    ("mtasks", 2, 1, Live::App, 0x5A3B2E),
];

/// Saku's Start menu: favourites, then "Program" (every app) and settings.
const PDA_MENU: [&str; 6] = ["mnotes", "mfiles", "mcalc", "peramban", "mmusik", "mclock"];
const PDA_MENU_ROW: i32 = 40;

/// Kartu's grid (apps not in the dock).
const CARD_APPS: [&str; 8] = ["mfiles", "mcalc", "mclock", "mimage", "mstudio", "mkonsol", "masisten", "mtasks"];

/// Saku's Today rows: (kind, label).
#[derive(Clone, Copy, PartialEq)]
enum TodayRow {
    Date,
    Notes,
    Battery,
    Network,
    Running,
    Shortcuts,
}
const TODAY: [TodayRow; 6] = [TodayRow::Date, TodayRow::Notes, TodayRow::Running, TodayRow::Battery, TodayRow::Network, TodayRow::Shortcuts];
const TODAY_SHORTCUTS: [&str; 4] = ["mnotes", "peramban", "mcalc", "mfiles"];

fn rgb(c: u32) -> Color {
    gfx::rgb((c >> 16) as u8, (c >> 8) as u8, c as u8)
}

/// A battery glyph (14x8 body + tip) at (x, y): fill by charge, a bar when charging.
pub(super) fn draw_battery(canvas: &mut Canvas, x: i32, y: i32, pct: i32, charging: bool, fg: Color, low: Color) {
    outline_rounded(canvas, x, y, 18, 10, 2, 1, fg);
    canvas.fill_rect(x + 18, y + 3, 2, 4, fg);
    let w = (14 * pct.clamp(0, 100) / 100).max(1);
    canvas.fill_rect(x + 2, y + 2, w, 6, if pct <= 15 && !charging { low } else { fg });
    if charging {
        // a small bolt beside it
        canvas.draw_line(x + 25, y, x + 22, y + 5, fg);
        canvas.draw_line(x + 22, y + 5, x + 26, y + 5, fg);
        canvas.draw_line(x + 26, y + 5, x + 23, y + 10, fg);
    }
}

fn battery_text() -> String {
    let (p, c, _) = crate::handheld::battery();
    if p < 0 {
        "Listrik".into()
    } else if c {
        format!("{} % mengisi", p)
    } else {
        format!("{} %", p)
    }
}

fn network_text() -> String {
    match crate::net::info() {
        Some(i) if i.ip != [0, 0, 0, 0] && i.ip != [127, 0, 0, 1] => format!("{}.{}.{}.{}", i.ip[0], i.ip[1], i.ip[2], i.ip[3]),
        _ => "Tidak terhubung".into(),
    }
}

impl Wm {
    // ---------------------------------------------------------------- Ubin

    /// Tile unit size and the left margin.
    fn ubin_unit(&self) -> (i32, i32) {
        let (_, r, _, l) = self.safe_i32();
        let w = self.width - l - r;
        // a unit fits four across, but never so tall that a 2x2 tile leaves the screen
        let u = ((w - 24 - 3 * 8) / 4).clamp(24, ((self.height - 140) / 5).max(24));
        (u, l + (w - (4 * u + 3 * 8)) / 2)
    }

    /// Every tile's rectangle (scroll applied), packed into a 4-column grid.
    pub(super) fn ubin_tiles(&self) -> Vec<(usize, (i32, i32, i32, i32))> {
        let (u, x0) = self.ubin_unit();
        let top = self.insets().0 + 18 - self.mob.scroll;
        let mut used = [[false; 4]; 40];
        let mut out = Vec::new();
        for (i, (_, w, h, _, _)) in TILES.iter().enumerate() {
            'find: for row in 0..40 - *h as usize {
                for col in 0..=(4 - *w) as usize {
                    let free = (row..row + *h as usize).all(|r| (col..col + *w as usize).all(|c| !used[r][c]));
                    if free {
                        for r in row..row + *h as usize {
                            for c in col..col + *w as usize {
                                used[r][c] = true;
                            }
                        }
                        let (x, y) = (x0 + col as i32 * (u + 8), top + row as i32 * (u + 8));
                        out.push((i, (x, y, w * u + (w - 1) * 8, h * u + (h - 1) * 8)));
                        break 'find;
                    }
                }
            }
        }
        out
    }

    /// "Semua aplikasi" under the tiles.
    pub(super) fn ubin_all_link(&self) -> (i32, i32, i32, i32) {
        let bottom = self.ubin_tiles().iter().map(|(_, r)| r.1 + r.3).max().unwrap_or(0);
        let (_, x0) = self.ubin_unit();
        (x0, bottom + 14, 220, 40)
    }

    pub(super) fn ubin_max_scroll(&self) -> i32 {
        let mut v = self.clone();
        v.mob.scroll = 0;
        let end = v.ubin_all_link();
        (end.1 + end.3 + 12 - (self.height - self.insets().1)).max(0)
    }

    pub(super) fn ubin_home_click(&mut self, cx: i32, cy: i32) -> bool {
        if hit(cx, cy, self.ubin_all_link()) {
            self.open_drawer();
            return true;
        }
        for (i, r) in self.ubin_tiles() {
            if hit(cx, cy, r) {
                match TILES[i].3 {
                    Live::Clock => self.launch("mclock"),
                    Live::Notes => self.open_shade(),
                    Live::Battery => self.launch("msetting"),
                    Live::App => self.launch(TILES[i].0),
                }
                return true;
            }
        }
        true
    }

    fn draw_ubin_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (t, b) = self.insets();
        blend_rounded(canvas, 0, t, self.width, self.height - t - b, 0, gfx::rgb(0x05, 0x0D, 0x09), 200);
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        let (tt, n) = tray_time();
        let time = core::str::from_utf8(&tt[..n]).unwrap_or("");
        for (i, (x, y, w, h)) in self.ubin_tiles() {
            if y + h <= t || y >= self.height - b {
                continue;
            }
            let (name, tw, _, live, color) = TILES[i];
            let bg = if self.shell.accent != 0 && live == Live::Clock { accent } else { rgb(color) };
            fill_rounded(canvas, x, y, w, h, 3, bg);
            match live {
                Live::Clock => {
                    canvas.draw_text_scaled(x + 14, y + 10, time, fg, gfx::TextStyle::Heading, 2, 1, 255);
                    let (day, d, month) = today();
                    canvas.draw_text_styled(x + 16, y + h - 30, &format!("{}, {} {}", day, d, month), fg, x + w - 10, gfx::TextStyle::Strong);
                }
                Live::Notes => {
                    let unread = crate::notify::unread();
                    canvas.draw_text_scaled(x + 14, y + 10, &format!("{}", unread), fg, gfx::TextStyle::Heading, 2, 1, 255);
                    let last = crate::notify::list().last().map(|n| n.title.clone()).unwrap_or_else(|| "Tidak ada pesan".into());
                    canvas.draw_text_styled(x + 12, y + h - 46, &last, fg, x + w - 8, gfx::TextStyle::Body);
                    canvas.draw_text_styled(x + 12, y + h - 24, "Notifikasi", fg, x + w - 8, gfx::TextStyle::Body);
                }
                Live::Battery => {
                    let (p, c, _) = crate::handheld::battery();
                    let big = if p < 0 { "AC".into() } else { format!("{}%", p) };
                    canvas.draw_text_scaled(x + 14, y + 10, &big, fg, gfx::TextStyle::Heading, 2, 1, 255);
                    if p >= 0 {
                        draw_battery(canvas, x + 14, y + h - 52, p, c, fg, gfx::rgb(0xE0, 0x6B, 0x5C));
                    }
                    canvas.draw_text_styled(x + 12, y + h - 24, "Baterai", fg, x + w - 8, gfx::TextStyle::Body);
                }
                Live::App => {
                    let big = h > 80 || w > 2 * h;
                    let sz = crate::icons::size(big);
                    let label = label_of(name);
                    if tw >= 2 && h > 80 {
                        draw_app_icon(canvas, name, label, x + (w - sz) / 2, y + (h - sz) / 2 - 8, big);
                        canvas.draw_text_styled(x + 10, y + h - 24, label, fg, x + w - 8, gfx::TextStyle::Body);
                    } else {
                        draw_app_icon(canvas, name, label, x + (w - sz) / 2, y + (h - sz) / 2, big);
                    }
                }
            }
        }
        let l = self.ubin_all_link();
        if l.1 < self.height - b && l.1 + l.3 > t {
            canvas.draw_text_styled(l.0 + 4, l.1 + 10, "Semua aplikasi  >", fg, l.0 + l.2, gfx::TextStyle::Strong);
        }
    }

    // ---------------------------------------------------------------- Saku (PDA)

    pub(super) fn pda_start_button(&self) -> (i32, i32, i32, i32) {
        let (st, _, _, l) = self.safe_i32();
        (l, st, 104, PDA_TOP)
    }

    /// Saku's Start menu rows: favourites, then "Program", "Pengaturan".
    pub(super) fn pda_menu_row(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, _, h) = self.pda_start_button();
        (x + 4, y + h + 4 + i as i32 * PDA_MENU_ROW + if i >= PDA_MENU.len() { 10 } else { 0 }, (self.width - 8).min(280), PDA_MENU_ROW)
    }

    pub(super) fn pda_soft_keys(&self) -> [(i32, i32, i32, i32); 2] {
        let y = self.height - self.insets().1;
        let w = self.width / 2;
        [(0, y, w, SOFTKEY_H), (w, y, self.width - w, SOFTKEY_H)]
    }

    fn pda_today_row(&self, i: usize) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        let (_, r, _, l) = self.safe_i32();
        let h = if i == 0 { 92 } else { 58 };
        let y = t + 10 + if i == 0 { 0 } else { 92 + 6 + (i as i32 - 1) * 64 };
        (l + 10, y, self.width - l - r - 20, h)
    }

    pub(super) fn pda_click(&mut self, cx: i32, cy: i32) -> bool {
        let (t, b) = self.insets();
        if self.mob.pda_menu {
            self.mob.pda_menu = false;
            for i in 0..PDA_MENU.len() + 2 {
                if hit(cx, cy, self.pda_menu_row(i)) {
                    match i {
                        i if i < PDA_MENU.len() => self.launch(PDA_MENU[i]),
                        6 => self.open_drawer(),
                        _ => self.launch("msetting"),
                    }
                    return true;
                }
            }
            return true;
        }
        if cy < t {
            if hit(cx, cy, self.pda_start_button()) {
                self.close_start();
                self.center_open = false;
                self.mob.recents = false;
                self.mob.pda_menu = true;
            } else {
                self.open_shade();
            }
            return true;
        }
        if cy >= self.height - b {
            let [left, right] = self.pda_soft_keys();
            if hit(cx, cy, left) {
                if self.home_showing() && !self.start_open {
                    self.open_shade();
                } else {
                    self.go_home();
                }
            } else if hit(cx, cy, right) {
                if self.start_open {
                    self.close_start();
                } else {
                    self.open_drawer();
                }
            }
            return true;
        }
        false
    }

    pub(super) fn pda_home_click(&mut self, cx: i32, cy: i32) -> bool {
        for (i, row) in TODAY.iter().enumerate() {
            let r = self.pda_today_row(i);
            if !hit(cx, cy, r) {
                continue;
            }
            match row {
                TodayRow::Notes => self.open_shade(),
                TodayRow::Running => {
                    self.mob.recents = true;
                }
                TodayRow::Battery => self.launch("msetting"),
                TodayRow::Network => self.launch("mjaring"),
                TodayRow::Date => self.launch("mwaktu"),
                TodayRow::Shortcuts => {
                    let cw = r.2 / TODAY_SHORTCUTS.len() as i32;
                    let k = ((cx - r.0) / cw.max(1)).clamp(0, TODAY_SHORTCUTS.len() as i32 - 1) as usize;
                    self.launch(TODAY_SHORTCUTS[k]);
                }
            }
            return true;
        }
        true
    }

    fn draw_pda_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (t, b) = self.insets();
        // a light Today page, the PDA's classic look in Buitenzorg's colours
        let paper = gfx::rgb(0xEE, 0xF3, 0xE6);
        let ink = gfx::rgb(0x1E, 0x2B, 0x22);
        let muted = gfx::rgb(0x5B, 0x6B, 0x60);
        let accent = self.shell_accent(th);
        blend_rounded(canvas, 0, t, self.width, self.height - t - b, 0, paper, 236);
        for (i, row) in TODAY.iter().enumerate() {
            let (x, y, w, h) = self.pda_today_row(i);
            if y >= self.height - b {
                break;
            }
            if i > 0 {
                canvas.fill_rect(x, y - 3, w, 1, gfx::rgb(0xC9, 0xD4, 0xC2));
            }
            let (head, line): (String, String) = match row {
                TodayRow::Date => {
                    let (tt, n) = tray_time();
                    let (day, d, month) = today();
                    let (y0, _, _, _, _, _) = crate::clock::now();
                    canvas.draw_text_scaled(x + 4, y + 6, core::str::from_utf8(&tt[..n]).unwrap_or(""), ink, gfx::TextStyle::Heading, 2, 1, 255);
                    canvas.draw_text_styled(x + w / 2, y + 16, &format!("{}", day), accent, x + w, gfx::TextStyle::Strong);
                    canvas.draw_text_styled(x + w / 2, y + 40, &format!("{} {} {}", d, month, y0), muted, x + w, gfx::TextStyle::Body);
                    continue;
                }
                TodayRow::Notes => {
                    let u = crate::notify::unread();
                    ("Pesan".into(), if u == 0 { "Tidak ada notifikasi baru".into() } else { format!("{} notifikasi belum dibaca", u) })
                }
                TodayRow::Running => {
                    let n = self.recent_windows().len();
                    ("Tugas".into(), if n == 0 { "Tidak ada aplikasi yang berjalan".into() } else { format!("{} aplikasi berjalan", n) })
                }
                TodayRow::Battery => ("Daya".into(), battery_text()),
                TodayRow::Network => ("Jaringan".into(), network_text()),
                TodayRow::Shortcuts => {
                    let cw = w / TODAY_SHORTCUTS.len() as i32;
                    for (k, name) in TODAY_SHORTCUTS.iter().enumerate() {
                        let s = crate::icons::size(false);
                        let ix = x + k as i32 * cw + (cw - s) / 2;
                        draw_app_icon(canvas, name, label_of(name), ix, y + 6, false);
                        let lw = gfx::text_width(label_of(name), gfx::TextStyle::Body).min(cw - 4);
                        canvas.draw_text_styled(x + k as i32 * cw + (cw - lw) / 2, y + 6 + s + 4, label_of(name), ink, x + (k as i32 + 1) * cw - 2, gfx::TextStyle::Body);
                    }
                    continue;
                }
            };
            fill_rounded(canvas, x + 2, y + 10, 6, h - 24, 3, accent);
            canvas.draw_text_styled(x + 18, y + 6, &head, muted, x + w, gfx::TextStyle::Body);
            canvas.draw_text_styled(x + 18, y + 26, &line, ink, x + w, gfx::TextStyle::Strong);
        }
    }

    fn draw_pda_bars(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (t, b) = self.insets();
        let bar = darken(th.taskbar_bg, 20);
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        canvas.fill_rect(0, 0, self.width, t, bar);
        let (sx, sy, sw, sh) = self.pda_start_button();
        if self.mob.pda_menu {
            fill_rounded(canvas, sx + 2, sy + 3, sw - 4, sh - 6, 6, shift(bar, 30));
        }
        // the Start button: a sprout (Buitenzorg's own mark)
        let (gx, gy) = (sx + 12, sy + sh / 2);
        fill_rounded(canvas, gx, gy - 8, 7, 12, 4, accent);
        fill_rounded(canvas, gx + 7, gy - 4, 7, 9, 4, shift(accent, 30));
        canvas.fill_rect(gx + 6, gy + 2, 2, 8, accent);
        canvas.draw_text_styled(sx + 32, sy + (sh - 18) / 2, "Mulai", fg, sx + sw, gfx::TextStyle::Strong);
        let title = if self.start_open {
            String::from("Program")
        } else {
            self.shown_windows().last().map(|w| w.title.clone()).unwrap_or_else(|| "Hari Ini".into())
        };
        canvas.draw_text_styled(sx + sw + 8, sy + (sh - 18) / 2, &title, fg, self.width - 120, gfx::TextStyle::Body);
        let (tt, n) = tray_time();
        let time = core::str::from_utf8(&tt[..n]).unwrap_or("");
        let tw = gfx::text_width(time, gfx::TextStyle::Strong);
        canvas.draw_text_styled(self.width - self.safe_i32().1 - tw - 10, sy + (sh - 18) / 2, time, fg, self.width, gfx::TextStyle::Strong);
        let (p, c, _) = crate::handheld::battery();
        if p >= 0 {
            draw_battery(canvas, self.width - self.safe_i32().1 - tw - 46, sy + sh / 2 - 5, p, c, fg, gfx::rgb(0xE0, 0x6B, 0x5C));
        }
        // soft keys
        let y = self.height - b;
        canvas.fill_rect(0, y, self.width, b, bar);
        canvas.fill_rect(self.width / 2, y + 8, 1, SOFTKEY_H - 16, darken(fg, 140));
        let left = if self.home_showing() && !self.start_open { "Notifikasi" } else { "Beranda" };
        let right = if self.start_open { "Tutup" } else { "Aplikasi" };
        for (k, label) in [left, right].iter().enumerate() {
            let r = self.pda_soft_keys()[k];
            let lw = gfx::text_width(label, gfx::TextStyle::Strong);
            canvas.draw_text_styled(r.0 + (r.2 - lw) / 2, r.1 + (SOFTKEY_H - 18) / 2, label, fg, r.0 + r.2, gfx::TextStyle::Strong);
        }
        if self.mob.pda_menu {
            let (x, y0, w, _) = self.pda_menu_row(0);
            let last = self.pda_menu_row(PDA_MENU.len() + 1);
            let h = last.1 + last.3 - y0 + 8;
            blend_rounded(canvas, x + 4, y0 + 4, w, h, 6, gfx::rgb(0, 0, 0), 90);
            fill_rounded(canvas, x, y0 - 4, w, h, 6, gfx::rgb(0xF4, 0xF7, 0xEF));
            let ink = gfx::rgb(0x1E, 0x2B, 0x22);
            for i in 0..PDA_MENU.len() + 2 {
                let (rx, ry, rw, rh) = self.pda_menu_row(i);
                let (name, label) = match i {
                    i if i < PDA_MENU.len() => (PDA_MENU[i], label_of(PDA_MENU[i])),
                    6 => ("@programs", "Program"),
                    _ => ("msetting", "Pengaturan"),
                };
                if i == PDA_MENU.len() {
                    canvas.fill_rect(rx + 8, ry - 6, rw - 16, 1, gfx::rgb(0xC9, 0xD4, 0xC2));
                }
                if hit(self.cursor.0, self.cursor.1, (rx, ry, rw, rh)) {
                    fill_rounded(canvas, rx + 2, ry, rw - 4, rh, 4, shift(accent, 40));
                }
                let s = crate::icons::size(false);
                if !name.starts_with('@') {
                    draw_app_icon(canvas, name, label, rx + 8, ry + (rh - s) / 2, false);
                }
                canvas.draw_text_styled(rx + 16 + s, ry + (rh - 18) / 2, label, ink, rx + rw - 6, gfx::TextStyle::Body);
            }
        }
    }

    // ---------------------------------------------------------------- Kotak Masuk (hub)

    /// The tab on the left edge that opens the hub.
    pub(super) fn hub_tab(&self) -> (i32, i32, i32, i32) {
        let (_, _, _, l) = self.safe_i32();
        (l, self.height / 2 - 60, 22, 120)
    }

    /// An active frame (running app card), two per row.
    pub(super) fn hub_frame(&self, i: usize) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        let (_, r, _, l) = self.safe_i32();
        let w = (self.width - l - r - 30 - 12 - 24) / 2;
        let h = (w * 4 / 3).min(220);
        (l + 30 + (i as i32 % 2) * (w + 12), t + 64 + (i as i32 / 2) * (h + 12), w, h)
    }

    fn hub_frames(&self) -> usize {
        let (_, b) = self.insets();
        let mut n = 0;
        while n < 8 && self.hub_frame(n).1 + self.hub_frame(n).3 <= self.height - b - 24 {
            n += 1;
        }
        n
    }

    fn hub_frame_close(&self, i: usize) -> (i32, i32, i32, i32) {
        let (x, y, w, _) = self.hub_frame(i);
        (x + w - 40, y + 4, 36, 36)
    }

    /// The app grid on the hub's second home page.
    pub(super) fn hub_cell(&self, i: usize) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        let (_, r, _, l) = self.safe_i32();
        let cols = 4;
        let cw = (self.width - l - r - 16) / cols;
        (l + 8 + cw * (i as i32 % cols), t + 64 + 100 * (i as i32 / cols), cw, 96)
    }

    /// One hub message row.
    pub(super) fn hub_row(&self, i: usize) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        (12, t + 64 + i as i32 * 74, self.width - 24, 68)
    }

    pub(super) fn hub_mark_read(&self) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        (self.width - 160, t + 14, 148, 34)
    }

    pub(super) fn hub_click(&mut self, cx: i32, cy: i32) -> bool {
        if self.mob.hub_open {
            if hit(cx, cy, self.hub_mark_read()) {
                crate::notify::mark_all_read();
                return true;
            }
            let notes = crate::notify::list();
            for (i, n) in notes.iter().rev().enumerate() {
                let r = self.hub_row(i);
                if r.1 > self.height {
                    break;
                }
                if hit(cx, cy, r) {
                    crate::notify::remove(n.id);
                    return true;
                }
            }
            if cy < self.insets().0 + 56 && cx < 80 {
                self.mob.hub_open = false; // the back arrow
            }
            return true;
        }
        if hit(cx, cy, self.hub_tab()) {
            self.mob.hub_open = true;
            return true;
        }
        if self.mob.page == 0 {
            let list = self.recent_windows();
            for (i, (id, _)) in list.iter().take(self.hub_frames()).enumerate() {
                if hit(cx, cy, self.hub_frame_close(i)) {
                    self.press_button(*id, TitleButton::Close);
                    return true;
                }
                if hit(cx, cy, self.hub_frame(i)) {
                    self.focus(*id);
                    return true;
                }
            }
        } else {
            let apps = launcher_apps();
            for (i, (name, _)) in apps.iter().enumerate() {
                let r = self.hub_cell(i);
                if r.1 > self.height {
                    break;
                }
                if hit(cx, cy, r) {
                    self.launch(name);
                    return true;
                }
            }
        }
        // the page dots
        let (_, b) = self.insets();
        if cy >= self.height - b - 40 {
            self.mob.page = (self.mob.page + 1) % 2;
        }
        true
    }

    fn draw_hub_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (t, b) = self.insets();
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        blend_rounded(canvas, 0, t, self.width, self.height - t - b, 0, gfx::rgb(0x07, 0x0B, 0x0A), 170);
        let title = if self.mob.page == 0 { "Bingkai aktif" } else { "Aplikasi" };
        canvas.draw_text_styled(36, t + 20, title, fg, self.width - 20, gfx::TextStyle::Heading);
        if self.mob.page == 0 {
            let list = self.recent_windows();
            if list.is_empty() {
                let (tt, n) = tray_time();
                canvas.draw_text_scaled(36, t + 80, core::str::from_utf8(&tt[..n]).unwrap_or(""), fg, gfx::TextStyle::Heading, 3, 2, 255);
                canvas.draw_text_styled(40, t + 190, "Tidak ada aplikasi aktif. Ketik untuk mencari.", crate::theme::LICHEN, self.width - 20, gfx::TextStyle::Body);
            }
            for (i, (_, title)) in list.iter().take(self.hub_frames()).enumerate() {
                let (x, y, w, h) = self.hub_frame(i);
                fill_rounded(canvas, x, y, w, h, 6, shift(th.taskbar_bg, 16));
                fill_rounded(canvas, x, y + h - 6, w, 6, 3, accent);
                let sz = crate::icons::size(true);
                draw_app_icon(canvas, &title.to_ascii_lowercase(), title, x + (w - sz) / 2, y + (h - sz) / 2 - 10, true);
                canvas.draw_text_styled(x + 10, y + h - 32, title, fg, x + w - 8, gfx::TextStyle::Strong);
                let (bx, by, bw, bh) = self.hub_frame_close(i);
                let (mx, my) = (bx + bw / 2, by + bh / 2);
                canvas.draw_line(mx - 6, my - 6, mx + 6, my + 6, fg);
                canvas.draw_line(mx + 6, my - 6, mx - 6, my + 6, fg);
            }
        } else {
            for (i, (name, label)) in launcher_apps().iter().enumerate() {
                let r = self.hub_cell(i);
                if r.1 + r.3 > self.height - b - 30 {
                    break;
                }
                self.draw_launcher_icon(canvas, name, label, r, fg, true);
            }
        }
        // the hub tab on the left edge: unread count
        let (x, y, w, h) = self.hub_tab();
        fill_rounded(canvas, x, y, w, h, 6, accent);
        let unread = crate::notify::unread();
        let num = format!("{}", unread.min(99));
        canvas.draw_text_styled(x + 2, y + h / 2 - 9, &num, th.taskbar_bg, x + w, gfx::TextStyle::Strong);
        // page dots
        for p in 0..2 {
            let on = p as usize == self.mob.page;
            fill_rounded(canvas, self.width / 2 - 10 + p * 14, self.height - b - 22, 8, 8, 4, if on { fg } else { darken(fg, 150) });
        }
    }

    fn draw_hub_panel(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (t, b) = self.insets();
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let accent = self.shell_accent(th);
        canvas.fill_rect(0, t, self.width, self.height - t - b, darken(th.taskbar_bg, 30));
        // back arrow + title
        let (ax, ay) = (24, t + 30);
        canvas.draw_line(ax, ay, ax + 10, ay - 10, fg);
        canvas.draw_line(ax, ay, ax + 10, ay + 10, fg);
        canvas.draw_line(ax + 1, ay, ax + 11, ay - 10, fg);
        canvas.draw_line(ax + 1, ay, ax + 11, ay + 10, fg);
        canvas.draw_text_styled(48, t + 18, "Kotak Masuk", fg, self.width / 2 + 40, gfx::TextStyle::Heading);
        let r = self.hub_mark_read();
        outline_rounded(canvas, r.0, r.1, r.2, r.3, r.3 / 2, 1, crate::theme::LICHEN);
        canvas.draw_text_styled(r.0 + 14, r.1 + 8, "Tandai dibaca", fg, r.0 + r.2 - 4, gfx::TextStyle::Body);
        let notes = crate::notify::list();
        if notes.is_empty() {
            canvas.draw_text_styled(24, t + 84, "Semua pesan sudah dibaca. Kotak masuk kosong.", crate::theme::LICHEN, self.width - 20, gfx::TextStyle::Body);
        }
        for (i, n) in notes.iter().rev().enumerate() {
            let (x, y, w, h) = self.hub_row(i);
            if y + h > self.height - b {
                break;
            }
            fill_rounded(canvas, x, y, w, h, 8, shift(th.taskbar_bg, if n.read { 10 } else { 22 }));
            if !n.read {
                fill_rounded(canvas, x, y + 8, 5, h - 16, 2, accent);
            }
            self.draw_note_text(canvas, th, n, x + 16, y + 6, x + w - 10);
        }
    }

    // ---------------------------------------------------------------- Kartu Layanan

    /// The service cards: 0 clock, 1 device (squares), 2 notifications, 3 running apps (wide).
    pub(super) fn cards_card(&self, i: usize) -> (i32, i32, i32, i32) {
        let (t, _) = self.insets();
        let (_, r, _, l) = self.safe_i32();
        let w = self.width - l - r - 24;
        let half = (w - 12) / 2;
        let sq = half.min(170);
        match i {
            0 => (l + 12, t + 12, half, sq),
            1 => (l + 24 + half, t + 12, half, sq),
            2 => (l + 12, t + 24 + sq, w, 96),
            _ => (l + 12, t + 132 + sq, w, 84),
        }
    }

    pub(super) fn cards_cell(&self, i: usize) -> (i32, i32, i32, i32) {
        let (_, r, _, l) = self.safe_i32();
        let top = self.cards_card(3).1 + self.cards_card(3).3 + 8;
        let cols = self.columns();
        let cw = (self.width - l - r - 16) / cols;
        (l + 8 + cw * (i as i32 % cols), top + 96 * (i as i32 / cols), cw, 92)
    }

    /// The running-app icons inside the wide card 3.
    fn cards_running(&self, k: usize) -> (i32, i32, i32, i32) {
        let (x, y, _, h) = self.cards_card(3);
        (x + 104 + k as i32 * 78, y + (h - 52) / 2, 72, 52)
    }

    /// A long press on an app's icon: its service card.
    pub(super) fn cards_long_press(&mut self, x: i32, y: i32) -> bool {
        if self.shell.layout != Layout::Cards || !self.home_showing() {
            return false;
        }
        for (i, name) in CARD_APPS.iter().enumerate() {
            if hit(x, y, self.cards_cell(i)) {
                // the press already asked to launch it: a long press shows the card instead
                if self.pending.as_deref() == Some(*name) {
                    self.pending = None;
                }
                self.mob.card = Some(name);
                return true;
            }
        }
        false
    }

    pub(super) fn card_popup_rect(&self) -> (i32, i32, i32, i32) {
        let w = (self.width - 48).min(380);
        ((self.width - w) / 2, self.height / 2 - 130, w, 260)
    }

    fn card_buttons(&self) -> [(i32, i32, i32, i32); 2] {
        let (x, y, w, h) = self.card_popup_rect();
        let bw = (w - 36) / 2;
        [(x + 12, y + h - 58, bw, 46), (x + 24 + bw, y + h - 58, bw, 46)]
    }

    pub(super) fn cards_click(&mut self, cx: i32, cy: i32) -> bool {
        if let Some(name) = self.mob.card {
            let [open, close] = self.card_buttons();
            if hit(cx, cy, open) {
                self.mob.card = None;
                self.launch(name);
            } else if hit(cx, cy, close) || !hit(cx, cy, self.card_popup_rect()) {
                self.mob.card = None;
            }
            return true;
        }
        let list = self.recent_windows();
        for k in 0..list.len().min(4) {
            if hit(cx, cy, self.cards_running(k)) {
                self.focus(list[k].0);
                return true;
            }
        }
        match (0..4).find(|&i| hit(cx, cy, self.cards_card(i))) {
            Some(0) => self.launch("mclock"),
            Some(1) => self.open_shade(),
            Some(2) => self.open_shade(),
            Some(_) => self.mob.recents = true,
            None => {
                for (i, name) in CARD_APPS.iter().enumerate() {
                    if hit(cx, cy, self.cards_cell(i)) {
                        self.launch(name);
                        return true;
                    }
                }
                if let Some(i) = (0..DOCK.len()).find(|&i| hit(cx, cy, self.dock_icon(i))) {
                    self.launch(DOCK[i]);
                }
            }
        }
        true
    }

    fn draw_cards_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let fg = gfx::rgb(0xF4, 0xFA, 0xEE);
        let ink = gfx::rgb(0x18, 0x24, 0x1C);
        let muted = gfx::rgb(0x55, 0x66, 0x5A);
        let accent = self.shell_accent(th);
        let glass = gfx::rgb(0xF6, 0xF9, 0xF2);
        for i in 0..4 {
            let (x, y, w, h) = self.cards_card(i);
            blend_rounded(canvas, x, y, w, h, 22, glass, 226);
            match i {
                0 => {
                    let (tt, n) = tray_time();
                    canvas.draw_text_scaled(x + 16, y + 14, core::str::from_utf8(&tt[..n]).unwrap_or(""), ink, gfx::TextStyle::Heading, 2, 1, 255);
                    let (day, d, month) = today();
                    canvas.draw_text_styled(x + 18, y + h - 52, day, accent, x + w - 8, gfx::TextStyle::Strong);
                    canvas.draw_text_styled(x + 18, y + h - 30, &format!("{} {}", d, month), muted, x + w - 8, gfx::TextStyle::Body);
                }
                1 => {
                    canvas.draw_text_styled(x + 16, y + 14, "Perangkat", muted, x + w - 8, gfx::TextStyle::Body);
                    let (p, c, _) = crate::handheld::battery();
                    if p >= 0 {
                        draw_battery(canvas, x + 18, y + 46, p, c, ink, gfx::rgb(0xC0, 0x4B, 0x3C));
                    }
                    canvas.draw_text_styled(x + 50, y + 42, &battery_text(), ink, x + w - 8, gfx::TextStyle::Strong);
                    canvas.draw_text_styled(x + 18, y + 76, &network_text(), ink, x + w - 8, gfx::TextStyle::Body);
                    let bw = w - 36;
                    fill_rounded(canvas, x + 18, y + h - 30, bw, 8, 4, gfx::rgb(0xD5, 0xDD, 0xCF));
                    fill_rounded(canvas, x + 18, y + h - 30, bw * crate::handheld::brightness() as i32 / 100, 8, 4, accent);
                }
                2 => {
                    canvas.draw_text_styled(x + 16, y + 10, "Notifikasi", muted, x + w - 8, gfx::TextStyle::Body);
                    let notes = crate::notify::list();
                    match notes.last() {
                        Some(n) => {
                            canvas.draw_text_styled(x + 16, y + 34, &n.title, ink, x + w - 12, gfx::TextStyle::Strong);
                            canvas.draw_text_styled(x + 16, y + 58, &n.body, muted, x + w - 12, gfx::TextStyle::Body);
                        }
                        None => {
                            canvas.draw_text_styled(x + 16, y + 40, "Tidak ada notifikasi.", ink, x + w - 12, gfx::TextStyle::Body);
                        }
                    }
                }
                _ => {
                    canvas.draw_text_styled(x + 16, y + 12, "Sedang", muted, x + w - 8, gfx::TextStyle::Body);
                    canvas.draw_text_styled(x + 16, y + 32, "berjalan", muted, x + w - 8, gfx::TextStyle::Body);
                    let list = self.recent_windows();
                    if list.is_empty() {
                        canvas.draw_text_styled(x + 110, y + h / 2 - 9, "Tidak ada", ink, x + w - 8, gfx::TextStyle::Body);
                    }
                    for (k, (_, title)) in list.iter().take(4).enumerate() {
                        let (ix, iy, _, _) = self.cards_running(k);
                        draw_app_icon(canvas, &title.to_ascii_lowercase(), title, ix + 26, iy + 4, false);
                        let tw = gfx::text_width(title, gfx::TextStyle::Body).min(70);
                        canvas.draw_text_styled(ix + (72 - tw) / 2, iy + 30, title, ink, ix + 71, gfx::TextStyle::Body);
                    }
                }
            }
        }
        for (i, name) in CARD_APPS.iter().enumerate() {
            let r = self.cards_cell(i);
            if r.1 + r.3 > self.dock_rect().1 - 4 {
                break;
            }
            self.draw_launcher_icon(canvas, name, label_of(name), r, fg, true);
        }
        self.draw_dock(canvas, th, true);
    }

    fn draw_card_popup(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let Some(name) = self.mob.card else { return };
        blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), 140);
        let (x, y, w, h) = self.card_popup_rect();
        fill_rounded(canvas, x, y, w, h, 24, gfx::rgb(0xF6, 0xF9, 0xF2));
        let ink = gfx::rgb(0x18, 0x24, 0x1C);
        let accent = self.shell_accent(th);
        let label = label_of(name);
        draw_app_icon(canvas, name, label, x + 20, y + 20, true);
        canvas.draw_text_styled(x + 32 + crate::icons::size(true), y + 26, label, ink, x + w - 12, gfx::TextStyle::Heading);
        canvas.draw_text_styled(x + 22, y + 92, "Kartu layanan", accent, x + w - 12, gfx::TextStyle::Strong);
        let running = self.windows.iter().any(|w| w.title.eq_ignore_ascii_case(label) || w.title.to_ascii_lowercase() == name);
        canvas.draw_text_styled(x + 22, y + 118, if running { "Sedang berjalan." } else { "Belum dibuka." }, ink, x + w - 12, gfx::TextStyle::Body);
        let [open, close] = self.card_buttons();
        fill_rounded(canvas, open.0, open.1, open.2, open.3, 14, accent);
        fill_rounded(canvas, close.0, close.1, close.2, close.3, 14, gfx::rgb(0xDD, 0xE4, 0xD7));
        for (r, t, c) in [(open, "Buka", th.taskbar_bg), (close, "Tutup", ink)] {
            let lw = gfx::text_width(t, gfx::TextStyle::Strong);
            canvas.draw_text_styled(r.0 + (r.2 - lw) / 2, r.1 + 13, t, c, r.0 + r.2, gfx::TextStyle::Strong);
        }
    }

    // ---------------------------------------------------------------- dispatch

    /// The home screen of an S4 shell (under the windows).
    pub(super) fn draw_s4_home(&self, canvas: &mut Canvas, th: &theme::Theme) -> bool {
        match self.shell.layout {
            Layout::Ubin => self.draw_ubin_home(canvas, th),
            Layout::Pda => self.draw_pda_home(canvas, th),
            Layout::Hub => self.draw_hub_home(canvas, th),
            Layout::Cards => self.draw_cards_home(canvas, th),
            _ => return false,
        }
        true
    }

    /// Overlays of the S4 shells (over the windows, before the bars).
    pub(super) fn draw_s4_front(&self, canvas: &mut Canvas, th: &theme::Theme) {
        if self.shell.layout == Layout::Hub && self.mob.hub_open {
            self.draw_hub_panel(canvas, th);
        }
        if self.shell.layout == Layout::Cards {
            self.draw_card_popup(canvas, th);
        }
    }

    /// The S4 shells' own bars (Saku); true = drawn (no status/nav bar).
    pub(super) fn draw_s4_bars(&self, canvas: &mut Canvas, th: &theme::Theme) -> bool {
        if self.shell.layout == Layout::Pda {
            self.draw_pda_bars(canvas, th);
            return true;
        }
        false
    }

    /// A press on the home screen of an S4 shell.
    pub(super) fn s4_home_click(&mut self, cx: i32, cy: i32) -> Option<bool> {
        Some(match self.shell.layout {
            Layout::Ubin => self.ubin_home_click(cx, cy),
            Layout::Pda => self.pda_home_click(cx, cy),
            Layout::Hub => self.hub_click(cx, cy),
            Layout::Cards => self.cards_click(cx, cy),
            _ => return None,
        })
    }

    /// Gestures of the S4 shells; None = the shared phone handling.
    pub(super) fn s4_gesture(&mut self, kind: u64, dir: u64) -> Option<bool> {
        use bz_abi::gesture::{self as g, direction as d};
        let home = self.home_showing() && !self.start_open && !self.mob.recents && !self.center_open;
        match (self.shell.layout, kind, dir) {
            (Layout::Hub, g::EDGE_SWIPE, d::RIGHT) | (Layout::Hub, g::SWIPE, d::RIGHT) if home || self.mob.hub_open => {
                self.mob.hub_open = true;
                Some(true)
            }
            (Layout::Hub, g::SWIPE, d::LEFT) if self.mob.hub_open => {
                self.mob.hub_open = false;
                Some(true)
            }
            (Layout::Hub, g::SWIPE, d::LEFT) if home => {
                self.mob.page = (self.mob.page + 1) % 2;
                Some(true)
            }
            (Layout::Ubin, g::SWIPE, d::LEFT) if home => {
                self.open_drawer(); // the A-Z list beside the tiles
                Some(true)
            }
            (Layout::Ubin, g::SWIPE, d::UP) | (Layout::Ubin, g::SWIPE, d::DOWN) if home => {
                let step = if dir == d::UP { 240 } else { -240 };
                self.mob.scroll = (self.mob.scroll + step).clamp(0, self.ubin_max_scroll());
                Some(true)
            }
            (Layout::Cards, g::LONG_PRESS, _) => {
                let (x, y) = self.cursor;
                Some(self.cards_long_press(x, y))
            }
            (Layout::Pda, g::EDGE_SWIPE, d::DOWN) | (Layout::Pda, g::SWIPE, d::DOWN) if home => {
                self.open_shade();
                Some(true)
            }
            _ => None,
        }
    }

    /// The Ubin navigation bar's third button: search.
    pub(super) fn ubin_search(&mut self) {
        self.open_drawer();
        self.search_armed = true; // the search button: type at once
    }

    #[allow(dead_code)]
    fn s4_unused(&self) -> i32 {
        NAV_H + INDICATOR_H + STATUS_H
    }
}

/// The S4 shells on the live window manager (part of `SHELL LAYOUTS OK`):
/// each fits the window between its own bars and its home screen answers.
pub(super) fn s4_self_test(wm: &mut Wm, id: u32, get: &dyn Fn(&str) -> Result<crate::shellpack::Pack, &'static str>) -> Result<usize, &'static str> {
    let (w, h) = (wm.width, wm.height);
    let mut checks = 0;
    let client = |wm: &Wm| wm.windows.iter().find(|x| x.id == id).map(|x| (x.y + BORDER + TITLE_H, x.y + x.h - BORDER));
    // Ubin: tiles launch, the third button searches, a swipe left = A-Z list
    wm.focus(id);
    wm.apply_shell(get("ubin")?);
    if client(wm) != Some((STATUS_H, h - NAV_H)) {
        return Err("Ubin: window not fitted");
    }
    wm.go_home();
    let tiles = wm.ubin_tiles();
    let bottom = h - wm.insets().1;
    let (ti, r) = tiles.iter().find(|(i, r)| TILES[*i].3 == Live::App && r.1 + r.3 <= bottom).copied().ok_or("Ubin: no app tile on screen")?;
    let want = TILES[ti].0;
    wm.shell_click(r.0 + 4, r.1 + 4);
    if wm.pending.take().as_deref() != Some(want) {
        return Err("Ubin: a tile did not launch");
    }
    let search = wm.nav_buttons()[2];
    wm.shell_click(search.0 + 5, search.1 + 5);
    let searched = wm.start_open;
    wm.close_start();
    wm.mobile_gesture(bz_abi::gesture::SWIPE, bz_abi::gesture::direction::LEFT as i32);
    if !searched || !wm.start_open {
        return Err("Ubin: search button / A-Z list");
    }
    wm.close_start();
    checks += 1;
    // Saku (PDA): Start menu row launches, soft keys go home / open apps
    wm.focus(id);
    wm.apply_shell(get("saku")?);
    if client(wm) != Some((PDA_TOP, h - SOFTKEY_H)) {
        return Err("Saku: window not fitted between the top bar and the soft keys");
    }
    let start = wm.pda_start_button();
    wm.shell_click(start.0 + 10, start.1 + 10);
    let row = wm.pda_menu_row(2);
    wm.shell_click(row.0 + 20, row.1 + 10);
    if wm.pending.take().as_deref() != Some(PDA_MENU[2]) || wm.mob.pda_menu {
        return Err("Saku: Start menu row");
    }
    let [left, right] = wm.pda_soft_keys();
    wm.shell_click(left.0 + 10, left.1 + 10);
    let home = wm.home_showing();
    wm.shell_click(right.0 + 10, right.1 + 10);
    if !home || !wm.start_open {
        return Err("Saku: soft keys");
    }
    wm.close_start();
    checks += 1;
    // Kotak Masuk: the hub opens from the left edge, frames show the running app
    wm.focus(id);
    wm.apply_shell(get("kotak-masuk")?);
    wm.go_home();
    wm.mob.page = 0;
    let f = wm.hub_frame(0);
    wm.shell_click(f.0 + f.2 / 2, f.1 + f.3 / 2);
    if wm.home_showing() {
        return Err("Kotak Masuk: an active frame did not bring the app back");
    }
    wm.go_home();
    wm.mobile_gesture(bz_abi::gesture::EDGE_SWIPE, bz_abi::gesture::direction::RIGHT as i32);
    let hub = wm.mob.hub_open;
    wm.back();
    let typed = wm.home_key('k') == Some(true) && wm.start_open && wm.search == "k";
    wm.close_start();
    wm.search.clear();
    if !hub || wm.mob.hub_open || !typed {
        return Err("Kotak Masuk: hub / type to search");
    }
    checks += 1;
    // Kartu Layanan: a cell launches; a long press shows its card instead
    wm.focus(id);
    wm.apply_shell(get("kartu")?);
    wm.go_home();
    let c = wm.cards_cell(1);
    wm.shell_click(c.0 + c.2 / 2, c.1 + 20);
    let launched = wm.pending.clone();
    wm.cursor = (c.0 + c.2 / 2, c.1 + 20);
    wm.mobile_gesture(bz_abi::gesture::LONG_PRESS, 0);
    if launched.as_deref() != Some(CARD_APPS[1]) || wm.pending.is_some() || wm.mob.card != Some(CARD_APPS[1]) {
        return Err("Kartu Layanan: cell / long press");
    }
    let [open, _] = wm.card_buttons();
    wm.shell_click(open.0 + 5, open.1 + 5);
    if wm.pending.take().as_deref() != Some(CARD_APPS[1]) || wm.mob.card.is_some() {
        return Err("Kartu Layanan: the card's Buka button");
    }
    checks += 1;
    let _ = w;
    Ok(checks)
}
