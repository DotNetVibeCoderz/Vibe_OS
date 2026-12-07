//! The two shells that are not phones (Sulur S5 / S6), on the shared phone
//! engine of `wm_mobile.rs`:
//!
//! * **Layar Lebar** (the TV pattern, S5) -- seen from the sofa: rows of
//!   large cards ("Sedang berjalan", "Aplikasi", "Hiburan") moved through
//!   with a remote's d-pad (arrow keys, or a game pad), one card always in
//!   focus and drawn larger with a ring; OK launches, Back returns. The whole
//!   home stays inside the overscan-safe area (`display::safe_area`).
//! * **Bezel** (the watch pattern, S6) -- a watch face (analog, digital,
//!   Kebun, minimal -- SETTING `WATCH_FACE`), a tap or swipe up shows the
//!   app ring, the crown (= the wheel; up / down keys) turns the selection,
//!   a tap or Enter launches. On a round screen everything stays inside the
//!   circle.
//!
//! Interaction patterns only: the look and names are Buitenzorg's own.

use super::mobile::{label_of, launcher_apps};
use super::*;
use crate::shellpack::Layout;
use alloc::format;

/// The TV home's rows: (title, apps). Row 0 (running apps) is filled live.
const TV_FUN: [&str; 7] = ["mvideo", "mmusik", "mradio", "mnes", "mruang", "mbaca", "mimage"];
/// Watch ring: the apps that make sense on a wrist.
const WATCH_APPS: [&str; 8] = ["mclock", "mnotes", "mmusik", "mcalc", "masisten", "msetting", "mradio", "mtasks"];

/// sin(deg) * 1024, integer only (Bhaskara I's approximation, < 0.2 % off).
pub(super) fn sin1024(deg: i32) -> i32 {
    let d = deg.rem_euclid(360);
    let (x, sign) = if d < 180 { (d, 1) } else { (d - 180, -1) };
    let p = x * (180 - x);
    sign * (4 * p * 1024) / (40500 - p)
}

pub(super) fn cos1024(deg: i32) -> i32 {
    sin1024(deg + 90)
}

impl Wm {
    /// Rows a TV / watch keeps for itself (none: everything is the shell's
    /// own drawing, the safe area is added by `insets`).
    pub(super) fn big_insets(&self) -> (i32, i32) {
        (0, 0)
    }

    // ---------------------------------------------------------------- Layar Lebar

    /// The TV rows (title, apps), running apps first (only when some run).
    pub(super) fn tv_rows(&self) -> Vec<(&'static str, Vec<(String, String)>)> {
        let mut rows = Vec::new();
        let running: Vec<(String, String)> = self.recent_windows().into_iter().map(|(id, t)| (format!("#{}", id), t)).collect();
        if !running.is_empty() {
            rows.push(("Sedang berjalan", running));
        }
        rows.push(("Aplikasi", launcher_apps().into_iter().filter(|(n, _)| !TV_FUN.contains(n)).map(|(n, l)| (n.into(), l.into())).collect()));
        rows.push(("Hiburan", TV_FUN.iter().map(|n| (String::from(*n), String::from(label_of(n)))).collect()));
        rows
    }

    /// The safe frame of the TV home (x, y, w, h).
    fn tv_frame(&self) -> (i32, i32, i32, i32) {
        let (t, r, b, l) = self.safe_i32();
        (l, t, self.width - l - r, self.height - t - b)
    }

    /// Card size and the visible cards per row.
    fn tv_card_size(&self) -> (i32, i32, usize) {
        let (_, _, fw, _) = self.tv_frame();
        let per = if fw >= 1100 { 5 } else { 4 };
        let w = (fw - 2 * 48 - (per as i32 - 1) * 24) / per as i32;
        (w, w * 9 / 16 + 34, per)
    }

    /// Card `col` of row `row` (scrolled so the focused card is visible).
    pub(super) fn tv_card(&self, row: usize, col: usize) -> (i32, i32, i32, i32) {
        let (fx, fy, _, fh) = self.tv_frame();
        let (w, h, per) = self.tv_card_size();
        let top = fy + (fh / 5).clamp(90, 180);
        let first = if row == self.mob.tv.0 { self.mob.tv.1.saturating_sub(per - 1) } else { 0 };
        let x = fx + 48 + (col as i32 - first as i32) * (w + 24);
        (x, top + row as i32 * (h + 62), w, h)
    }

    /// Move the TV focus: 0 up, 1 down, 2 left, 3 right.
    pub(super) fn tv_move(&mut self, dir: u8) {
        let rows = self.tv_rows();
        let (mut r, mut c) = self.mob.tv;
        r = r.min(rows.len() - 1);
        match dir {
            0 => r = r.saturating_sub(1),
            1 => r = (r + 1).min(rows.len() - 1),
            2 => c = c.saturating_sub(1),
            _ => c += 1,
        }
        // keep the column inside the row; a row change keeps the screen position
        c = c.min(rows[r].1.len().saturating_sub(1));
        self.mob.tv = (r, c);
    }

    /// OK on the focused TV card.
    pub(super) fn tv_activate(&mut self) {
        let rows = self.tv_rows();
        let (r, c) = self.mob.tv;
        let Some((name, _)) = rows.get(r).and_then(|row| row.1.get(c)) else { return };
        if let Some(id) = name.strip_prefix('#').and_then(|s| s.parse::<u32>().ok()) {
            self.focus(id);
        } else {
            let n = name.clone();
            self.launch(&n);
        }
    }

    fn draw_tv_home(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let fg = gfx::rgb(0xF2, 0xF7, 0xEC);
        let muted = crate::theme::LICHEN;
        let accent = self.shell_accent(th);
        // a dark scrim from the bottom: cards over any wallpaper
        blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0x03, 0x08, 0x05), 150);
        let (fx, fy, fw, _) = self.tv_frame();
        canvas.draw_text_scaled(fx + 48, fy + 28, "Layar Lebar", fg, gfx::TextStyle::Heading, 2, 1, 255);
        let (tt, n) = tray_time();
        let time = core::str::from_utf8(&tt[..n]).unwrap_or("");
        let tw = gfx::text_width(time, gfx::TextStyle::Heading) * 2;
        canvas.draw_text_scaled(fx + fw - 48 - tw, fy + 28, time, fg, gfx::TextStyle::Heading, 2, 1, 255);
        let (day, d, month) = today();
        let date = format!("{}, {} {}", day, d, month);
        let dw = gfx::text_width(&date, gfx::TextStyle::Body);
        canvas.draw_text_styled(fx + fw - 48 - dw, fy + 84, &date, muted, fx + fw, gfx::TextStyle::Body);
        let rows = self.tv_rows();
        let (fr, fc) = (self.mob.tv.0.min(rows.len() - 1), self.mob.tv.1);
        for (r, (title, cards)) in rows.iter().enumerate() {
            let (_, y, _, h) = self.tv_card(r, 0);
            if y + h > self.height {
                break;
            }
            canvas.draw_text_styled(fx + 48, y - 30, title, if r == fr { fg } else { muted }, fx + fw, gfx::TextStyle::Strong);
            for (c, (name, label)) in cards.iter().enumerate() {
                let (x, y, w, h) = self.tv_card(r, c);
                if x + w < fx || x > fx + fw {
                    continue;
                }
                let focused = r == fr && c == fc;
                let (x, y, w, h) = if focused { (x - 8, y - 6, w + 16, h + 12) } else { (x, y, w, h) };
                if focused {
                    blend_rounded(canvas, x + 6, y + 10, w, h, 14, gfx::rgb(0, 0, 0), 120);
                }
                fill_rounded(canvas, x, y, w, h, 14, if focused { shift(th.taskbar_bg, 34) } else { shift(th.taskbar_bg, 12) });
                if focused {
                    outline_rounded(canvas, x - 4, y - 4, w + 8, h + 8, 18, 4, accent);
                }
                let icon = if name.starts_with('#') { label.to_ascii_lowercase() } else { name.clone() };
                let sz = crate::icons::size(true);
                draw_app_icon(canvas, &icon, label, x + (w - sz) / 2, y + (h - 34 - sz) / 2, true);
                canvas.draw_text_styled(x + 14, y + h - 30, label, fg, x + w - 10, if focused { gfx::TextStyle::Strong } else { gfx::TextStyle::Body });
            }
        }
        let hint = "Panah: pindah   OK/Enter: buka   Kembali/Esc: tutup aplikasi";
        let (_, _, _, fh) = self.tv_frame();
        canvas.draw_text_styled(fx + 48, fy + fh - 34, hint, muted, fx + fw - 40, gfx::TextStyle::Body);
    }

    fn tv_click(&mut self, cx: i32, cy: i32) -> bool {
        let rows = self.tv_rows();
        for (r, (_, cards)) in rows.iter().enumerate() {
            for c in 0..cards.len() {
                if hit(cx, cy, self.tv_card(r, c)) {
                    self.mob.tv = (r, c);
                    self.tv_activate();
                    return true;
                }
            }
        }
        true
    }

    // ---------------------------------------------------------------- Bezel

    /// The watch's circle (centre x, centre y, radius).
    pub(super) fn watch_circle(&self) -> (i32, i32, i32) {
        let (t, r, b, l) = self.safe_i32();
        let (w, h) = (self.width - l - r, self.height - t - b);
        (l + w / 2, t + h / 2, w.min(h) / 2)
    }

    /// App `i` on the ring (a square hit box).
    pub(super) fn ring_slot(&self, i: usize) -> (i32, i32, i32, i32) {
        let (cx, cy, r) = self.watch_circle();
        let n = WATCH_APPS.len() as i32;
        // the selection sits at the top; the others around it
        let deg = (i as i32 - self.mob.ring_sel as i32) * 360 / n - 90;
        let rr = r * 64 / 100;
        let s = (r * 34 / 100).max(36);
        let x = cx + rr * cos1024(deg) / 1024;
        let y = cy + rr * sin1024(deg) / 1024;
        (x - s / 2, y - s / 2, s, s)
    }

    fn ring_centre(&self) -> (i32, i32, i32, i32) {
        let (cx, cy, r) = self.watch_circle();
        let s = r * 50 / 100;
        (cx - s / 2, cy - s / 2, s, s)
    }

    /// The crown (or up / down): turn the ring; on the face it opens the ring.
    pub(super) fn crown(&mut self, steps: i32) {
        if !self.mob.ring {
            self.mob.ring = true;
            return;
        }
        let n = WATCH_APPS.len() as i32;
        self.mob.ring_sel = (self.mob.ring_sel as i32 + steps).rem_euclid(n) as usize;
    }

    fn watch_click(&mut self, cx: i32, cy: i32) -> bool {
        if !self.mob.ring {
            self.mob.ring = true;
            return true;
        }
        if hit(cx, cy, self.ring_centre()) {
            self.launch(WATCH_APPS[self.mob.ring_sel]);
            return true;
        }
        for i in 0..WATCH_APPS.len() {
            if hit(cx, cy, self.ring_slot(i)) {
                if i == self.mob.ring_sel {
                    self.launch(WATCH_APPS[i]);
                } else {
                    self.mob.ring_sel = i;
                }
                return true;
            }
        }
        self.mob.ring = false; // outside: back to the face
        true
    }

    fn draw_watch(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (cx, cy, r) = self.watch_circle();
        let fg = gfx::rgb(0xF2, 0xF7, 0xEC);
        let muted = crate::theme::LICHEN;
        let accent = self.shell_accent(th);
        canvas.fill_rect(0, 0, self.width, self.height, gfx::rgb(0, 0, 0));
        if self.mob.ring {
            canvas.ellipse(cx - r + 2, cy - r + 2, 2 * r - 4, 2 * r - 4, gfx::rgb(0x0E, 0x1A, 0x13), true);
            for (i, name) in WATCH_APPS.iter().enumerate() {
                let (x, y, w, h) = self.ring_slot(i);
                let sel = i == self.mob.ring_sel;
                if sel {
                    canvas.ellipse(x - 5, y - 5, w + 10, h + 10, accent, true);
                }
                let sz = crate::icons::size(w >= 44);
                draw_app_icon(canvas, name, label_of(name), x + (w - sz) / 2, y + (h - sz) / 2, w >= 44);
            }
            let label = label_of(WATCH_APPS[self.mob.ring_sel]);
            let lw = gfx::text_width(label, gfx::TextStyle::Strong);
            canvas.draw_text_styled(cx - lw / 2, cy - 9, label, fg, cx + r, gfx::TextStyle::Strong);
            return;
        }
        let (_, _, _, hh, mm, ss) = crate::clock::now();
        match crate::handheld::watch_face() {
            0 | 2 => {
                // analog: ticks, hands; Kebun = leaf-green dial with a sprout
                let dial = if crate::handheld::watch_face() == 2 { gfx::rgb(0x12, 0x2E, 0x1E) } else { gfx::rgb(0x10, 0x14, 0x12) };
                canvas.ellipse(cx - r + 2, cy - r + 2, 2 * r - 4, 2 * r - 4, dial, true);
                for k in 0..60 {
                    let deg = k * 6 - 90;
                    let (inner, col) = if k % 5 == 0 { (r * 80 / 100, fg) } else { (r * 88 / 100, darken(fg, 120)) };
                    let outer = r * 93 / 100;
                    canvas.draw_line(cx + inner * cos1024(deg) / 1024, cy + inner * sin1024(deg) / 1024, cx + outer * cos1024(deg) / 1024, cy + outer * sin1024(deg) / 1024, col);
                }
                if crate::handheld::watch_face() == 2 {
                    fill_rounded(canvas, cx - 14, cy - r / 2, 12, 20, 6, accent);
                    fill_rounded(canvas, cx + 2, cy - r / 2 + 6, 12, 15, 6, shift(accent, 30));
                }
                let hand = |canvas: &mut Canvas, deg: i32, len: i32, thick: i32, col: Color| {
                    let (dx, dy) = (len * cos1024(deg - 90) / 1024, len * sin1024(deg - 90) / 1024);
                    for t in -thick / 2..=thick / 2 {
                        canvas.draw_line(cx + t, cy, cx + dx + t, cy + dy, col);
                        canvas.draw_line(cx, cy + t, cx + dx, cy + dy + t, col);
                    }
                };
                hand(canvas, (hh as i32 % 12) * 30 + mm as i32 / 2, r * 50 / 100, 4, fg);
                hand(canvas, mm as i32 * 6, r * 74 / 100, 3, fg);
                hand(canvas, ss as i32 * 6, r * 80 / 100, 0, accent);
                canvas.ellipse(cx - 5, cy - 5, 10, 10, accent, true);
            }
            1 => {
                // digital: big time, date, battery
                let (tt, n) = tray_time();
                let time = core::str::from_utf8(&tt[..n]).unwrap_or("");
                let scale = if r > 180 { 3 } else { 2 };
                let tw = gfx::text_width(time, gfx::TextStyle::Heading) * scale + (n as i32 - 1) * 2;
                canvas.draw_text_scaled(cx - tw / 2, cy - 12 * scale - 8, time, fg, gfx::TextStyle::Heading, scale, 2, 255);
                let (day, d, month) = today();
                let date = format!("{} {} {}", day, d, month);
                let dw = gfx::text_width(&date, gfx::TextStyle::Strong);
                canvas.draw_text_styled(cx - dw / 2, cy + 12 * scale, &date, accent, cx + r, gfx::TextStyle::Strong);
            }
            _ => {
                // minimal: two hands on black, one dot at twelve
                canvas.ellipse(cx - 4, cy - r * 85 / 100, 8, 8, accent, true);
                let h_deg = (hh as i32 % 12) * 30 + mm as i32 / 2 - 90;
                let m_deg = mm as i32 * 6 - 90;
                canvas.draw_line(cx, cy, cx + r * 45 / 100 * cos1024(h_deg) / 1024, cy + r * 45 / 100 * sin1024(h_deg) / 1024, fg);
                canvas.draw_line(cx, cy, cx + r * 70 / 100 * cos1024(m_deg) / 1024, cy + r * 70 / 100 * sin1024(m_deg) / 1024, muted);
            }
        }
        // battery arc stand-in: a small row under the centre
        let (p, c, _) = crate::handheld::battery();
        if p >= 0 {
            super::shells::draw_battery(canvas, cx - 10, cy + r * 55 / 100, p, c, muted, gfx::rgb(0xE0, 0x6B, 0x5C));
        }
        let u = crate::notify::unread();
        if u > 0 {
            canvas.ellipse(cx - 4, cy - r * 62 / 100, 8, 8, accent, true);
        }
    }

    // ---------------------------------------------------------------- dispatch

    /// The home screen of a TV / watch shell.
    pub(super) fn draw_big_home(&self, canvas: &mut Canvas, th: &theme::Theme) -> bool {
        match self.shell.layout {
            Layout::Tv => self.draw_tv_home(canvas, th),
            Layout::Watch => self.draw_watch(canvas, th),
            _ => return false,
        }
        true
    }

    /// TV and watch have no bars (true = handled).
    pub(super) fn draw_big_bars(&self, _canvas: &mut Canvas, _th: &theme::Theme) -> bool {
        matches!(self.shell.layout, Layout::Tv | Layout::Watch)
    }

    /// A press in a TV / watch shell (None = not one of them).
    pub(super) fn big_click(&mut self, cx: i32, cy: i32) -> Option<bool> {
        if !matches!(self.shell.layout, Layout::Tv | Layout::Watch) {
            return None;
        }
        if self.center_open {
            return None; // the shared shade
        }
        if !self.home_showing() {
            return Some(false); // the app's own
        }
        Some(match self.shell.layout {
            Layout::Tv => self.tv_click(cx, cy),
            _ => self.watch_click(cx, cy),
        })
    }

    /// The wheel: the watch's crown; on a TV it moves along the row.
    pub(super) fn big_wheel(&mut self, notches: i64) -> Option<bool> {
        if !self.home_showing() {
            return None;
        }
        match self.shell.layout {
            Layout::Watch => self.crown(if notches > 0 { -1 } else { 1 }),
            Layout::Tv => self.tv_move(if notches > 0 { 2 } else { 3 }),
            _ => return None,
        }
        Some(true)
    }

    /// What the TV / watch drawing depends on.
    pub(super) fn big_key(&self) -> u64 {
        match self.shell.layout {
            Layout::Tv => (self.mob.tv.0 as u64) << 32 | self.mob.tv.1 as u64 | (self.recent_windows().len() as u64) << 48,
            Layout::Watch => {
                // the analog second hand moves every second
                let s = if self.mob.ring { 0 } else { crate::clock::now().5 as u64 };
                (self.mob.ring as u64) << 40 | (self.mob.ring_sel as u64) << 32 | s << 8 | crate::handheld::watch_face() as u64
            }
            _ => 0,
        }
    }

    /// A key on a TV / watch home (and Kotak Masuk's type-to-search).
    /// Some(changed search) = used.
    pub(super) fn home_key(&mut self, c: char) -> Option<bool> {
        let nav = |n: u32| char::from_u32(crate::keyboard::NAV_FIRST as u32 + n).unwrap_or('\0');
        let (up, down, left, right) = (nav(0), nav(1), nav(2), nav(3));
        if self.start_open || self.center_open || !self.home_showing() {
            return None;
        }
        match self.shell.layout {
            Layout::Tv => {
                match c {
                    c if c == up => self.tv_move(0),
                    c if c == down => self.tv_move(1),
                    c if c == left => self.tv_move(2),
                    c if c == right => self.tv_move(3),
                    '\n' | '\r' | ' ' => self.tv_activate(),
                    _ => {}
                }
                Some(false)
            }
            Layout::Watch => {
                match c {
                    c if c == up || c == left => self.crown(-1),
                    c if c == down || c == right => self.crown(1),
                    '\n' | '\r' | ' ' => {
                        if self.mob.ring {
                            self.launch(WATCH_APPS[self.mob.ring_sel]);
                        } else {
                            self.mob.ring = true;
                        }
                    }
                    '\u{1b}' | '\u{8}' => self.mob.ring = false,
                    _ => {}
                }
                Some(false)
            }
            Layout::Hub if !c.is_control() && (c as u32) < crate::keyboard::NAV_FIRST as u32 => {
                // type on the hub's home: search
                self.open_drawer();
                self.search.push(c);
                Some(true)
            }
            _ => None,
        }
    }

    /// Does the shell take the keyboard on its home screen?
    pub(super) fn home_takes_keys(&self) -> bool {
        matches!(self.shell.layout, Layout::Tv | Layout::Watch | Layout::Hub) && self.home_showing() && !self.start_open && !self.center_open
    }

    /// A pad button on a TV / watch home (16..19 = d-pad up/down/left/right,
    /// 0 = A, 1 = B, 7 = Start). Some(changed) = used.
    pub(super) fn big_pad(&mut self, b: u8) -> Option<bool> {
        match self.shell.layout {
            Layout::Tv | Layout::Watch => {}
            _ => return None,
        }
        if !self.home_showing() {
            // Start goes home from an app; the rest is the app's
            return if b == 7 { self.go_home(); Some(true) } else { None };
        }
        if self.shell.layout == Layout::Tv {
            match b {
                16..=19 => self.tv_move(b - 16),
                0 => self.tv_activate(),
                _ => return Some(false),
            }
        } else {
            match b {
                16 | 18 => self.crown(-1),
                17 | 19 => self.crown(1),
                0 => {
                    let _ = self.home_key('\n');
                }
                1 => self.mob.ring = false,
                _ => return Some(false),
            }
        }
        Some(true)
    }

    /// Watch gestures: up = the ring, down = the face (or the shade from it).
    pub(super) fn big_gesture(&mut self, kind: u64, dir: u64) -> Option<bool> {
        use bz_abi::gesture::{self as g, direction as d};
        if self.shell.layout != Layout::Watch || !self.home_showing() || self.center_open {
            return None;
        }
        match (kind, dir) {
            (g::SWIPE, d::UP) | (g::EDGE_SWIPE, d::UP) => self.mob.ring = true,
            (g::SWIPE, d::DOWN) if self.mob.ring => self.mob.ring = false,
            (g::SWIPE, d::LEFT) if self.mob.ring => self.crown(1),
            (g::SWIPE, d::RIGHT) if self.mob.ring => self.crown(-1),
            _ => return None,
        }
        Some(true)
    }
}

/// A watch face is on screen (its second hand moves every second).
pub fn ticks_every_second() -> bool {
    WM.lock().as_ref().is_some_and(|w| w.shell.layout == Layout::Watch && w.home_showing() && !w.mob.ring && !crate::handheld::screen_off())
}

/// Layar Lebar and Bezel on the live window manager (part of `SHELL LAYOUTS OK`).
pub(super) fn big_self_test(wm: &mut Wm, id: u32, get: &dyn Fn(&str) -> Result<crate::shellpack::Pack, &'static str>) -> Result<usize, &'static str> {
    let nav = |n: u32| char::from_u32(crate::keyboard::NAV_FIRST as u32 + n).unwrap_or('\0');
    let mut checks = 0;
    // TV: the remote moves the focus over the rows and OK launches the card
    wm.focus(id);
    wm.apply_shell(get("layar-lebar")?);
    if wm.on_chrome(wm.width / 2, wm.height / 2) {
        return Err("Layar Lebar: an app on screen is not the app's");
    }
    wm.go_home();
    wm.mob.tv = (0, 0);
    let rows = wm.tv_rows();
    if rows.first().map(|r| r.0) != Some("Sedang berjalan") || !wm.home_takes_keys() {
        return Err("Layar Lebar: no running row / keys");
    }
    let _ = wm.home_key(nav(1)); // down: Aplikasi
    let _ = wm.home_key(nav(3)); // right
    let _ = wm.home_key(nav(3));
    let want = rows[1].1.get(2).map(|x| x.0.clone()).ok_or("TV row")?;
    let _ = wm.home_key('\n');
    if wm.mob.tv != (1, 2) || wm.pending.take() != Some(want) {
        return Err("Layar Lebar: d-pad focus / OK");
    }
    // the running row brings the window back
    wm.mob.tv = (0, 0);
    let _ = wm.big_pad(0);
    if wm.home_showing() {
        return Err("Layar Lebar: a running card did not bring the app back");
    }
    // the pad's Start goes home from the app
    let _ = wm.big_pad(7);
    if !wm.home_showing() {
        return Err("Layar Lebar: Start from an app");
    }
    checks += 1;
    // watch: the face, the ring by tap, the crown turns, Enter launches
    wm.apply_shell(get("bezel")?);
    wm.go_home();
    wm.mob.ring = false;
    let (cx, cy, _) = wm.watch_circle();
    wm.shell_click(cx, cy);
    let ring = wm.mob.ring;
    let _ = wm.big_wheel(-1); // the crown: one step
    let sel = wm.mob.ring_sel;
    let _ = wm.home_key('\n');
    if !ring || sel != 1 || wm.pending.take().as_deref() != Some(WATCH_APPS[1]) {
        return Err("Bezel: ring / crown / launch");
    }
    let s = wm.ring_slot(3);
    wm.shell_click(s.0 + s.2 / 2, s.1 + s.3 / 2);
    if wm.mob.ring_sel != 3 {
        return Err("Bezel: tapping an app on the ring");
    }
    wm.mobile_gesture(bz_abi::gesture::SWIPE, bz_abi::gesture::direction::DOWN as i32);
    if wm.mob.ring {
        return Err("Bezel: swipe down back to the face");
    }
    if sin1024(90) != 1024 || cos1024(180) != -1024 || sin1024(0) != 0 || (sin1024(30) - 512).abs() > 4 {
        return Err("Bezel: integer trigonometry");
    }
    checks += 1;
    Ok(checks)
}
