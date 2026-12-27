//! The Kebun desktop chrome (Sulur S3: split out of `wm.rs`): taskbar,
//! Start menu with search results, the right-click menu and the desktop
//! icons. `wm.rs` is the shared engine (windows, composition, notifications,
//! the on-screen keyboard); `wm_mobile.rs` draws the other layouts. Which one
//! runs is `shellpack.rs`'s decision.

use super::*;

impl Wm {
    /// Where window `id`'s taskbar button is (mirrors `draw_taskbar`).
    pub(super) fn task_button_rect(&self, id: u32) -> (i32, i32, i32, i32) {
        let y = self.height - TASKBAR_H + 5;
        let mut bx = 6 + START_W + 8;
        for w in self.windows.iter().filter(|w| w.workspace == self.workspace) {
            if bx + 116 > self.width - 160 {
                break;
            }
            if w.id == id {
                return (bx, y, 110, TASKBAR_H - 10);
            }
            bx += 116;
        }
        (self.width / 2 - 55, y, 110, TASKBAR_H - 10)
    }

    /// Handle a click on the taskbar: desktop buttons 1-4, the clock (opens
    /// "Tanggal & Waktu"), or a window button (restore/focus).
    pub(super) fn taskbar_click(&mut self, x: i32) {
        let y = self.height - TASKBAR_H + TASKBAR_H / 2;
        for ws in 0..WORKSPACES {
            if hit(x, y, ws_button_rect(self.width, self.height, ws)) {
                self.set_workspace(ws);
                return;
            }
        }
        let (cx0, cw) = clock_area(self.width);
        if x >= cx0 && x < cx0 + cw {
            self.pending = Some(String::from("mwaktu"));
            return;
        }
        // Mirror the running-window button strip in draw_taskbar (after the
        // Start button). Restores/focuses the clicked window.
        let mut bx = 6 + START_W + 8;
        let ids: Vec<u32> = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace)
            .map(|w| w.id)
            .collect();
        for id in ids {
            if x >= bx && x < bx + 110 {
                // the window in front goes down here, any other one comes to the front
                let front = self.windows.iter().rev().find(|w| w.workspace == self.workspace && w.state != WinState::Minimized).map(|w| w.id);
                if front == Some(id) {
                    self.press_button(id, TitleButton::Minimize);
                } else {
                    self.focus(id);
                }
                return;
            }
            bx += 116;
        }
    }

    /// Everything `draw_taskbar` reads besides the pixels under the bar (the
    /// layer cache hashes those itself). Keep in sync with `draw_taskbar`.
    pub(super) fn taskbar_key(&self, th: &theme::Theme) -> u64 {
        let mut k = gfx::mix(theme_key(th), self.start_open as u64);
        k = gfx::mix(k, self.workspace as u64);
        k = gfx::mix(gfx::mix(k, crate::notify::unread() as u64), self.center_open as u64);
        k = gfx::mix(k, hit(self.cursor.0, self.cursor.1, bell_rect(self.width, self.height)) as u64);
        k = gfx::mix(gfx::mix(k, crate::net::link_kind() as u64), hit(self.cursor.0, self.cursor.1, net_rect(self.width, self.height)) as u64);
        let (cx, cy) = self.cursor;
        let ws_hover = (0..WORKSPACES).position(|ws| hit(cx, cy, ws_button_rect(self.width, self.height, ws)));
        k = gfx::mix(k, ws_hover.map_or(u64::MAX, |i| i as u64));
        let (cx0, cw) = clock_area(self.width);
        k = gfx::mix(k, hit(cx, cy, (cx0, self.height - TASKBAR_H + 5, cw, TASKBAR_H - 10)) as u64);
        let (t, tn) = tray_time();
        k = gfx::mix_bytes(k, &t[..tn]);
        let (day, d, mon) = today();
        k = gfx::mix_bytes(gfx::mix_bytes(gfx::mix(k, d as u64), day.as_bytes()), mon.as_bytes());
        let top_id = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized)
            .next_back()
            .map(|w| w.id);
        k = gfx::mix(k, top_id.map_or(u64::MAX, |i| i as u64));
        let playing = playing_pids();
        for w in self.windows.iter().filter(|w| w.workspace == self.workspace) {
            k = gfx::mix(k, playing.contains(&w.owner) as u64);
            let st = match w.state {
                WinState::Normal => 0,
                WinState::Minimized => 1,
                WinState::Maximized => 2,
            };
            k = gfx::mix_bytes(gfx::mix(gfx::mix(k, w.id as u64), st), w.title.as_bytes());
        }
        k
    }

    pub(super) fn draw_taskbar(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let y = self.height - TASKBAR_H;
        let glass = th.glass > 0;
        // The bar: canopy glass over the wallpaper with a moss hairline on top
        // (classic themes keep their solid gradient + accent rule).
        if glass {
            blend_rounded(canvas, 0, y, self.width, TASKBAR_H, 0, th.taskbar_bg, th.glass);
            canvas.fill_rect(0, y, self.width, 1, th.win_border);
        } else {
            gradient_v(canvas, 0, y, self.width, TASKBAR_H, shift(th.taskbar_bg, 14), th.taskbar_bg);
            canvas.fill_rect(0, y, self.width, 1, th.accent);
        }

        // --- Start button: a leaf mark + "Mulai" ---------------------------
        if glass {
            let bg = if self.start_open { shift(th.taskbar_bg, 34) } else { shift(th.taskbar_bg, 16) };
            fill_rounded(canvas, 6, y + 5, START_W, TASKBAR_H - 10, 7, bg);
            if self.start_open {
                canvas.fill_rect(14, y + TASKBAR_H - 7, START_W - 16, 2, th.accent);
            }
        } else {
            let base = if self.start_open { shift(th.win_title_active, 30) } else { th.win_title_active };
            fill_rounded_gradient(canvas, 6, y + 4, START_W, TASKBAR_H - 8, 8, shift(base, 40), base);
        }
        let leaf = if glass { th.accent } else { th.title_text };
        canvas.ellipse(14, y + 9, 9, 15, leaf, true); // the leaf
        canvas.draw_line(18, y + 11, 18, y + 23, if glass { th.taskbar_bg } else { th.win_title_active }); // midrib
        let label_c = if glass { th.text } else { th.title_text };
        canvas.draw_text_styled(28, y + 9, "Mulai", label_c, 6 + START_W - 2, gfx::TextStyle::Strong);

        // --- tray (right): date + time (opens Tanggal & Waktu), desktops 1-4 --
        for ws in 0..WORKSPACES {
            let (bx, by, bw, bh) = ws_button_rect(self.width, self.height, ws);
            let sel = ws == self.workspace;
            let hover = hit(self.cursor.0, self.cursor.1, (bx, by, bw, bh));
            let bg = if sel { th.accent } else if hover { shift(th.taskbar_bg, 40) } else { shift(th.taskbar_bg, 18) };
            fill_rounded(canvas, bx, by, bw, bh, 5, bg);
            let label = [b'1' + ws];
            let ls = core::str::from_utf8(&label).unwrap();
            let fg = if sel { th.taskbar_bg } else { th.text };
            let lx = bx + (bw - gfx::text_width(ls, gfx::TextStyle::Strong)) / 2;
            canvas.draw_text_styled(lx, by + (bh - 16) / 2, ls, fg, bx + bw, gfx::TextStyle::Strong);
        }
        let (cx0, cw) = clock_area(self.width);
        if hit(self.cursor.0, self.cursor.1, (cx0, y + 5, cw, TASKBAR_H - 10)) {
            fill_rounded(canvas, cx0, y + 5, cw, TASKBAR_H - 10, 6, shift(th.taskbar_bg, 18));
        }
        // notification bell, with the unread count on a badge
        let (bx, by, bw, bh) = bell_rect(self.width, self.height);
        if self.center_open || hit(self.cursor.0, self.cursor.1, (bx, by, bw, bh)) {
            fill_rounded(canvas, bx, by, bw, bh, 6, shift(th.taskbar_bg, if self.center_open { 34 } else { 18 }));
        }
        let bc = if glass { crate::theme::LICHEN } else { th.text };
        let (mx0, my0) = (bx + bw / 2, by + 5);
        canvas.ellipse(mx0 - 6, my0, 12, 12, bc, true);
        canvas.fill_rect(mx0 - 6, my0 + 6, 12, 6, bc);
        canvas.fill_rect(mx0 - 8, my0 + 12, 16, 2, bc);
        canvas.fill_rect(mx0 - 2, my0 + 15, 4, 3, bc);
        draw_net_icon(canvas, th, net_rect(self.width, self.height), hit(self.cursor.0, self.cursor.1, net_rect(self.width, self.height)), glass);
        let unread = crate::notify::unread();
        if unread > 0 {
            let label = if unread > 9 { String::from("9+") } else { alloc::format!("{}", unread) };
            let lw = grid_width(&label);
            let dw = (lw + 8).max(16);
            fill_rounded(canvas, bx + bw - dw + 4, by - 1, dw, 16, 8, gfx::rgb(0xE0, 0x48, 0x3B));
            canvas.draw_text(bx + bw - dw + 4 + (dw - lw) / 2, by - 1, &label, gfx::rgb(0xFF, 0xFF, 0xFF), bx + bw + 8);
        }
        let mut rx = cx0 + cw - 6;
        let (t, tn) = tray_time();
        let ts = core::str::from_utf8(&t[..tn]).unwrap();
        let tw = gfx::text_width(ts, gfx::TextStyle::Strong);
        rx -= tw;
        let time_c = if glass { crate::theme::POLLEN } else { th.accent };
        canvas.draw_text_styled(rx, y + 9, ts, time_c, rx + tw + 1, gfx::TextStyle::Strong);
        let (day, d, mon) = today();
        let mut dbuf = [b' '; 2];
        two_digits(&mut dbuf, d);
        let dd = if dbuf[0] == b'0' { core::str::from_utf8(&dbuf[1..]).unwrap() } else { core::str::from_utf8(&dbuf).unwrap() };
        let date_c = if glass { crate::theme::LICHEN } else { th.text };
        // "Sab 1 Nov" — the short day keeps the tray compact.
        let short = &day[..3];
        let date_w = gfx::text_width(short, gfx::TextStyle::Body)
            + gfx::text_width(dd, gfx::TextStyle::Body)
            + gfx::text_width(mon, gfx::TextStyle::Body)
            + 2 * gfx::glyph_width() as i32;
        rx -= date_w + 12;
        let mut dx = canvas.draw_text_styled(rx, y + 9, short, date_c, rx + date_w, gfx::TextStyle::Body);
        dx = canvas.draw_text_styled(dx + gfx::glyph_width() as i32, y + 9, dd, date_c, rx + date_w + 2, gfx::TextStyle::Body);
        canvas.draw_text_styled(dx + gfx::glyph_width() as i32, y + 9, mon, date_c, rx + date_w + 4, gfx::TextStyle::Body);

        // --- running windows: quiet labels, the focused one underlined -------
        let top_id = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized)
            .next_back()
            .map(|w| w.id);
        let start_x = 6 + START_W + 8; // keep in sync with taskbar_click
        let mut bx = start_x;
        let playing = playing_pids();
        let strip_end = rx.min(net_rect(self.width, self.height).0);
        for win in self.windows.iter().filter(|w| w.workspace == self.workspace) {
            if bx + 116 > strip_end - 4 {
                break; // no room before the tray
            }
            let active = Some(win.id) == top_id;
            // now playing: a note before the label (the window's sound is in the mixer)
            let sounding = win.owner != 0 && playing.contains(&win.owner);
            let pad = if sounding { 14 } else { 0 };

            if glass {
                if active {
                    fill_rounded(canvas, bx, y + 5, 110, TASKBAR_H - 10, 6, shift(th.taskbar_bg, 20));
                    canvas.fill_rect(bx + 10, y + TASKBAR_H - 7, 90, 2, th.accent);
                } else if win.state != WinState::Minimized {
                    // open behind the others: a short line; minimized: none
                    canvas.fill_rect(bx + 10, y + TASKBAR_H - 7, 18, 2, darken(crate::theme::LICHEN, 30));
                }
                let tc = if active {
                    th.text
                } else if win.state == WinState::Minimized {
                    darken(crate::theme::LICHEN, 50)
                } else {
                    crate::theme::LICHEN
                };
                canvas.draw_text(bx + 10 + pad, y + 9, &win.title, tc, bx + 104);
            } else {
                if active {
                    fill_rounded_gradient(canvas, bx, y + 5, 110, TASKBAR_H - 10, 5, shift(th.win_title_active, 26), th.win_title_active);
                } else if win.state == WinState::Minimized {
                    fill_rounded(canvas, bx, y + 5, 110, TASKBAR_H - 10, 5, shift(th.taskbar_bg, 22));
                } else {
                    fill_rounded(canvas, bx, y + 5, 110, TASKBAR_H - 10, 5, th.win_title_inactive);
                }
                let tc = if active { th.title_text } else { th.text };
                canvas.draw_text(bx + 8 + pad, y + 9, &win.title, tc, bx + 108);
            }
            if sounding {
                draw_note(canvas, bx + 7, y + 9, if glass { crate::theme::POLLEN } else { th.title_text });
            }
            bx += 116;
        }
    }

    /// The start menu — a herbarium drawer: header (name + today), category
    /// rail with each category's leaf color, the chosen category's apps as
    /// icon cards, and power actions in the footer.
    /// The desktop's right-click menu: a panel of rows, the one under the
    /// pointer highlighted.
    pub(super) fn draw_ctx_menu(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let Some((x, y)) = self.ctx_menu else { return };
        let items: &[(&str, &str)] = if self.ctx_app.is_some() { &APP_ITEMS } else { &CTX_ITEMS };
        let h = ctx_height(items.len());
        blend_rounded(canvas, x + 3, y + 4, CTX_W, h, 10, th.shadow, 100);
        panel(canvas, th, x, y, CTX_W, h, 10);
        if th.glass > 0 {
            blend_rounded(canvas, x, y, CTX_W, h, 10, th.taskbar_bg, 120);
        }
        outline_rounded(canvas, x, y, CTX_W, h, 10, 1, th.win_border);
        let (cx, cy) = self.cursor;
        for (i, (name, label)) in items.iter().enumerate() {
            let (rx, ry, rw, rh) = ctx_item_rect(x, y, i);
            if hit(cx, cy, (rx, ry, rw, rh)) {
                fill_rounded(canvas, rx, ry, rw, rh, 6, shift(th.taskbar_bg, 40));
            }
            if !name.starts_with('@') {
                draw_app_icon(canvas, name, label, rx + 6, ry + (rh - crate::icons::size(false)) / 2, false);
            }
            canvas.draw_text(rx + 34, ry + (rh - 16) / 2, label, th.text, rx + rw);
            if i == 0 || (i == 3 && self.ctx_app.is_none()) {
                canvas.fill_rect(rx + 4, ry + rh - 1, rw - 8, 1, th.win_border);
            }
        }
    }

    pub(super) fn draw_start_menu(&self, canvas: &mut Canvas, th: &theme::Theme) {
        if !self.start_open {
            return;
        }
        let (x, y) = menu_origin(self.height);
        let (mx, my) = self.cursor;
        let glass = th.glass > 0;
        let text = th.text;
        let muted = if glass { crate::theme::LICHEN } else { darken(th.text, 40) };
        let line = th.win_border;

        // Panel with a soft shadow, then hairline frame.
        blend_rounded(canvas, x + 4, y + 6, SM_W, SM_H, 12, th.shadow, 110);
        panel(canvas, th, x, y, SM_W, SM_H, 12);
        if glass {
            // A second pass makes the menu denser than the taskbar, so app
            // labels stay legible over any wallpaper.
            blend_rounded(canvas, x, y, SM_W, SM_H, 12, th.taskbar_bg, 120);
        }
        outline_rounded(canvas, x, y, SM_W, SM_H, 12, 1, line);

        // Header: OS name (strong), the search box, today's date (muted).
        canvas.draw_text_styled(x + 18, y + 15, "Buitenzorg OS", text, x + 146, gfx::TextStyle::Strong);
        {
            let (sx, sy, sw, sh) = search_box_rect(self.height);
            fill_rounded(canvas, sx, sy, sw, sh, 8, shift(th.taskbar_bg, 22));
            outline_rounded(canvas, sx, sy, sw, sh, 8, 1, if self.search.is_empty() { line } else { th.accent });
            // magnifier
            canvas.ellipse(sx + 9, sy + 7, 11, 11, muted, false);
            canvas.draw_line(sx + 18, sy + 17, sx + 22, sy + 21, muted);
            if self.search.is_empty() {
                canvas.draw_text(sx + 30, sy + 6, "Ketik untuk mencari...", muted, sx + sw - 6);
            } else {
                let end = canvas.draw_text_styled(sx + 30, sy + 6, &self.search, text, sx + sw - 8, gfx::TextStyle::Body);
                canvas.fill_rect(end.min(sx + sw - 8) + 1, sy + 6, 2, 16, th.accent);
            }
        }
        let (day, d, mon) = today();
        let mut db = [0u8; 2];
        two_digits(&mut db, d);
        let dd = if db[0] == b'0' { core::str::from_utf8(&db[1..]).unwrap() } else { core::str::from_utf8(&db).unwrap() };
        let date_w = gfx::text_width(day, gfx::TextStyle::Body) + gfx::text_width(dd, gfx::TextStyle::Body)
            + gfx::text_width(mon, gfx::TextStyle::Body) + 2 * gfx::glyph_width() as i32 + 8;
        let mut tx = x + SM_W - 18 - date_w;
        tx = canvas.draw_text_styled(tx, y + 15, day, muted, x + SM_W, gfx::TextStyle::Body);
        tx = canvas.draw_text_styled(tx, y + 15, ",", muted, x + SM_W, gfx::TextStyle::Body);
        tx = canvas.draw_text_styled(tx + 8, y + 15, dd, muted, x + SM_W, gfx::TextStyle::Body);
        canvas.draw_text_styled(tx + 8, y + 15, mon, muted, x + SM_W, gfx::TextStyle::Body);
        canvas.fill_rect(x + 1, y + SM_HDR, SM_W - 2, 1, line);

        // Category rail.
        for (i, cat) in CATEGORIES.iter().enumerate() {
            let (rx, ry, rw, rh) = rail_rect(self.height, i);
            let sel = i == self.start_cat;
            if sel {
                fill_rounded(canvas, rx, ry, rw, rh, 7, shift(th.taskbar_bg, 26));
                fill_rounded(canvas, rx, ry + 7, 4, rh - 14, 2, cat.leaf);
            } else {
                canvas.ellipse(rx + 2, ry + rh / 2 - 3, 6, 6, cat.leaf, true);
            }
            let style = if sel { gfx::TextStyle::Strong } else { gfx::TextStyle::Body };
            canvas.draw_text_styled(rx + 16, ry + (rh - 16) / 2, cat.name, if sel { text } else { muted }, rx + rw - 22, style);
            // How many apps the category holds.
            let n = alloc::format!("{}", cat_apps(i).len());
            let nw = gfx::text_width(&n, gfx::TextStyle::Body);
            canvas.draw_text_styled(rx + rw - 5 - nw, ry + (rh - 16) / 2, &n, muted, rx + rw, gfx::TextStyle::Body);
        }
        canvas.fill_rect(x + SM_RAIL_W, y + SM_HDR + 10, 1, SM_H - SM_HDR - SM_FTR - 20, line);

        if !self.search.is_empty() {
            self.draw_results(canvas, th, muted);
        } else {
        // Content pane: the category name as a heading, ruled in its leaf color.
        let cat = &CATEGORIES[self.start_cat];
        let px = x + SM_RAIL_W + 20;
        canvas.draw_text_styled(px, y + SM_HDR + 18, cat.name, text, x + SM_W - 16, gfx::TextStyle::Heading);
        canvas.fill_rect(px + 1, y + SM_HDR + 50, 36, 3, cat.leaf);

        let (cards, page, pages) = self.start_cards();
        if cards.is_empty() {
            for (i, (line, ink)) in [
                ("Belum ada aplikasi yang dipasang.", text),
                ("Buka Pasar untuk memilih aplikasi,", muted),
                ("atau buka berkas .bzpkg di Berkas.", muted),
            ].iter().enumerate() {
                canvas.draw_text_styled(px, y + SM_HDR + 74 + i as i32 * 22, line, *ink, x + SM_W - 16, gfx::TextStyle::Body);
            }
        }
        // Previous / next page, with where we are between the two buttons.
        if pages > 1 {
            for i in 0..2 {
                let (bx, by, bw, bh) = pager_rect(self.height, i);
                let can = if i == 0 { page > 0 } else { page + 1 < pages };
                if can && hit(mx, my, (bx, by, bw, bh)) {
                    fill_rounded(canvas, bx, by, bw, bh, 7, shift(th.taskbar_bg, 26));
                }
                outline_rounded(canvas, bx, by, bw, bh, 7, 1, line);
                let ink = if can { text } else { line };
                let (cx, cy, d) = (bx + bw / 2, by + bh / 2, if i == 0 { 1 } else { -1 });
                for t in 0..2 {
                    canvas.draw_line(cx + 2 * d + t, cy - 5, cx - 3 * d + t, cy, ink);
                    canvas.draw_line(cx - 3 * d + t, cy, cx + 2 * d + t, cy + 5, ink);
                }
            }
            let at = alloc::format!("{}/{}", page + 1, pages);
            let (l, r) = (pager_rect(self.height, 0), pager_rect(self.height, 1));
            let mid = (l.0 + l.2 + r.0) / 2;
            canvas.draw_text_styled(mid - gfx::text_width(&at, gfx::TextStyle::Body) / 2, l.1 + 5, &at, muted, r.0, gfx::TextStyle::Body);
        }
        for (j, (name, label)) in cards.iter().enumerate() {
            let (cx, cy, cw, ch) = card_rect(self.height, j);
            let pad = self.pad_card == Some(page * SM_PAGE + j);
            let hot = hit(mx, my, (cx, cy, cw, ch)) || pad;
            if hot {
                fill_rounded(canvas, cx, cy, cw, ch, 10, shift(th.taskbar_bg, 24));
            }
            if pad {
                outline_rounded(canvas, cx, cy, cw, ch, 10, 2, cat.leaf);
            } else if hot {
                outline_rounded(canvas, cx, cy, cw, ch, 10, 1, shift(line, 20));
            }
            let isz = crate::icons::size(true);
            draw_app_icon(canvas, name, label, cx + (cw - isz) / 2, cy + 10, true);
            // an installed app may have a long name: cut with dots, not in mid letter
            let cells = ((cw - 6) / grid_width("m").max(1)).max(3) as usize;
            let short: alloc::string::String;
            let label: &str = if label.chars().count() > cells {
                short = label.chars().take(cells - 2).chain("..".chars()).collect();
                &short
            } else {
                label
            };
            let lw = grid_width(label);
            canvas.draw_text(cx + (cw - lw) / 2, cy + 10 + isz + 10, label, if hot { text } else { muted }, cx + cw - 3);
        }
        }

        // Footer: credit on the left, power actions on the right.
        let fy = y + SM_H - SM_FTR;
        canvas.fill_rect(x + 1, fy, SM_W - 2, 1, line);
        canvas.draw_text_styled(x + 18, fy + 15, "Gravicode Studios", muted, x + SM_W / 2, gfx::TextStyle::Body);
        for (bx, bw, code, label) in power_buttons(self.height) {
            let by = fy + 10;
            let hot = hit(mx, my, (bx, by, bw, 26));
            if hot {
                let c = if code == 1 { gfx::rgb(0xC0, 0x39, 0x2B) } else { shift(th.taskbar_bg, 30) };
                fill_rounded(canvas, bx, by, bw, 26, 7, c);
            } else {
                outline_rounded(canvas, bx, by, bw, 26, 7, 1, line);
            }
            let c = if hot && code == 1 { gfx::rgb(0xFF, 0xFF, 0xFF) } else if hot { text } else { muted };
            canvas.draw_text(bx + 10, by + 5, label, c, bx + bw - 4);
        }
    }

    /// Search results in the Start menu's content pane.
    pub(super) fn draw_results(&self, canvas: &mut Canvas, th: &theme::Theme, muted: Color) {
        let (mx, my) = self.cursor;
        if self.results.is_empty() {
            let (x, y, w, _) = result_rect(self.height, 0);
            canvas.draw_text_styled(x + 8, y + 8, "Tidak ada hasil", th.text, x + w, gfx::TextStyle::Strong);
            let q = alloc::format!("untuk \"{}\"", self.search);
            canvas.draw_text_styled(x + 8, y + 30, &q, muted, x + w, gfx::TextStyle::Body);
            return;
        }
        for (i, h) in self.results.iter().take(MAX_RESULTS).enumerate() {
            let (x, y, w, rh) = result_rect(self.height, i);
            let hot = hit(mx, my, (x, y, w, rh)) || i == self.sel;
            if hot {
                fill_rounded(canvas, x, y, w, rh, 8, shift(th.taskbar_bg, if i == self.sel { 30 } else { 20 }));
            }
            if !h.icon.is_empty() {
                draw_app_icon(canvas, &h.icon, &h.label, x + 6, y + (rh - crate::icons::size(false)) / 2, false);
            } else {
                canvas.ellipse(x + 10, y + rh / 2 - 5, 10, 10, th.accent, true);
            }
            canvas.draw_text_styled(x + 34, y + 3, &h.label, th.text, x + w - 90, gfx::TextStyle::Strong);
            canvas.draw_text(x + 34, y + 21, &h.detail, muted, x + w - 90);
            let kw = grid_width(h.kind.label());
            canvas.draw_text(x + w - 8 - kw, y + 12, h.kind.label(), muted, x + w);
        }
    }

    /// Desktop launcher icons down the top-left, each label on a small glass
    /// pill so it reads over bright or busy wallpapers.
    pub(super) fn draw_desktop_icons(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let (mx, my) = self.cursor;
        for (i, (name, label)) in desktop_icons().iter().enumerate() {
            let (ix, iy) = icon_rect(i);
            let hot = mx >= ix && mx < ix + ICON_W && my >= iy && my < iy + ICON_H;
            if hot {
                blend_rounded(canvas, ix, iy, ICON_W, ICON_H, 8, th.taskbar_bg, 110);
            }
            let isz = crate::icons::size(true);
            let tx = ix + (ICON_W - isz) / 2;
            blend_rounded(canvas, tx + 1, iy + 6, isz, isz, 10, th.shadow, 120);
            draw_app_icon(canvas, name, label, tx, iy + 3, true);
            let lw = grid_width(label);
            let lx = ix + (ICON_W - lw) / 2;
            let ly = iy + 3 + isz + 4;
            blend_rounded(canvas, lx - 5, ly - 1, lw + 10, 18, 8, th.taskbar_bg, if th.glass > 0 { 150 } else { 0 });
            canvas.draw_text(lx, ly, label, if th.glass > 0 { th.text } else { th.title_text }, ix + ICON_W + 8);
        }
    }
}
