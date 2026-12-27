//! The interactive desktop session (shared by every architecture): route the
//! pointer to the window manager and keys to the terminal or the focused app,
//! launch Start-menu / icon requests as processes, drive animations, and blank
//! to the screensaver after an idle timeout. Input comes from PS/2 on PCs and
//! from virtio input (polled here) everywhere; frames go out through
//! `framebuffer::present` (which also feeds a virtio GPU).

#[allow(unused_imports)]
use crate::{
    app, framebuffer, gfx, interactive, interrupts, keyboard, mouse, power, println, process, screensaver, task,
    terminal, theme, virtio, wallpaper, wm,
};

/// Make sure the session's standing windows exist: the terminal (wired to the
/// shell), the welcome card and the notes that become "Tips". The PC boot
/// demos create them; a kernel without those demos (the ARM64 port) gets
/// them here. Windows that already exist are left alone.
pub fn ensure_session_windows() {
    if framebuffer::dimensions().is_none() {
        return;
    }
    terminal::open_window();
    if wm::window_id("Welcome").is_none() {
        wm::create_window(
            "Welcome",
            100,
            100,
            360,
            220,
            &["Selamat datang di", "Buitenzorg OS", "", "Dibuat oleh Gravicode Studios", "Dipimpin oleh Kang Fadhil"],
        );
    }
    if wm::window_id("Notes").is_none() && wm::window_id("Tips").is_none() {
        wm::create_window("Notes", 560, 180, 340, 240, &[]);
    }
}

/// `bz.test=csc` (QEMU fw_cfg `opt/buitenzorg/test`): a test too long for
/// the self-test boot, started once the desktop is up on a *normal* boot --
/// the C# compiler compiling and running programs (`csc --selftest`, ~200 s
/// under x86 TCG; it prints `MILESTONE: CSC OK`). Smoke step `[csc]`.
/// `bz.test=s3`: 1 = armed, 2 = done.
static TERMINAL_TEST: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
static S3_TEST: core::sync::atomic::AtomicU8 = core::sync::atomic::AtomicU8::new(0);

/// Run the S3 test once the desktop has run for ~4 s: suspend, then check
/// the machine works after the wake-up (the timer ticks on, /disk reads,
/// every CPU is back) -> `MILESTONE: ACPI S3 OK`.
fn s3_test_tick() {
    use core::sync::atomic::Ordering;
    if S3_TEST.load(Ordering::Relaxed) != 1 || crate::arch::cpu::nanos() / 1_000_000 < 4000 + FIRST_FRAME_MS.load(Ordering::Relaxed) {
        return;
    }
    S3_TEST.store(2, Ordering::Relaxed);
    let probe = || crate::vfs::read("/disk/BATANG.TXT").ok();
    let before = probe();
    match crate::power::suspend() {
        Ok(report) => {
            let t0 = crate::interrupts::ticks();
            let n0 = crate::arch::cpu::nanos();
            while crate::interrupts::ticks() < t0 + 4 && crate::arch::cpu::nanos() - n0 < 2_000_000_000 {
                crate::arch::cpu::enable_and_halt();
            }
            let ticking = crate::interrupts::ticks() >= t0 + 4;
            let disk = probe();
            if ticking && disk.is_some() && disk == before {
                crate::println!("MILESTONE: ACPI S3 OK ({}; timer ticks, /disk reads the same bytes)", report);
            } else {
                crate::println!("[test] S3 FAILED after wake-up: ticking={} disk={:?} before={:?}", ticking, disk.as_ref().map(|d| d.len()), before.as_ref().map(|d| d.len()));
            }
        }
        Err(e) => crate::println!("[test] S3 FAILED: {}", e),
    }
}

/// When the first desktop frame was shown (ms since kernel start).
static FIRST_FRAME_MS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(u64::MAX / 2);

fn long_test() {
    match crate::bootmode::arg("test").as_deref() {
        Some("csc") => match crate::app::spawn_with_args("mcsc", "--selftest") {
            Ok(pid) => crate::println!("[test] csc --selftest running (pid {})", pid),
            Err(e) => crate::println!("[test] csc --selftest could not start: {}", e),
        },
        // the browser against its own little web server
        Some("peramban") => match crate::app::spawn_with_args("/disk/PERAMBAN.ELF", "--selftest") {
            Ok(pid) => crate::println!("[test] peramban --selftest running (pid {})", pid),
            Err(e) => crate::println!("[test] peramban --selftest could not start: {}", e),
        },
        // ACPI S3 from the desktop loop a few seconds after the first frame
        // (`s3_test_tick`); the smoke test wakes the machine with QEMU's
        // `system_wakeup`
        // the Terminal's part of the self-test boot, a few seconds in
        Some("terminal") => TERMINAL_TEST.store(true, core::sync::atomic::Ordering::Relaxed),
        Some("s3") => S3_TEST.store(1, core::sync::atomic::Ordering::Relaxed),
        Some(other) => crate::println!("[test] unknown bz.test={}", other),
        None => {}
    }
}

/// Interactive desktop: route the real PS/2 mouse to the window manager and
/// keyboard input to the terminal, drive animations, and blank to the
/// screensaver after an idle timeout (v0.11).
pub fn run() -> ! {
    // The boot is over: fill the splash's bar and hand the screen over.
    crate::splash::finish();
    crate::iface::load();
    crate::ssh::autostart();
    crate::deploy::autostart();
    crate::vault::import_fw_cfg();
    long_test();
    crate::boot::phase("ssh");
    ensure_session_windows();
    crate::boot::phase("windows");
    // From here on a real user can type: shell-launched apps may block on input.
    interactive::set_active();
    // Start the session on a tidy desktop: drop the frozen windows the boot
    // demos left behind (their programs have exited).
    let tidied = wm::close_orphan_windows();
    crate::boot::phase("tidy");
    println!("[desktop] tidied {} window(s) left by boot demos", tidied);
    crate::display::init_from_boot();
    let orient = crate::device::orientation_setting();
    if orient != 0 {
        crate::display::request_rotation(crate::display::rotation_for_setting(orient));
    }
    crate::display::poll();
    let (mut w, mut h) = framebuffer::dimensions().unwrap_or((0, 0));
    // headless (an HMI box with no screen, or `bz.headless`): no compositor,
    // a shell on the serial console, the Kios program kept running
    if w == 0 || headless_requested() {
        run_headless(w == 0);
    }
    // Lay the session out: the terminal on the left, the welcome card and the
    // notes stacked on the right, nothing overlapping; the terminal has focus.
    if w != 0 {
        let (wi, he) = (w as i32, h as i32);
        let right = wi - 24 - 380;
        wm::switch_workspace(0);
        let term_h = he - 34 - 80;
        wm::place_window("Terminal", 112, 40, (right - 136).min(900), term_h);
        terminal::start_session();
        wm::place_window("Welcome", right, 40, 380, 190);
        // The demo "Notes" window becomes a short how-to for the session.
        if let Some(id) = wm::window_id("Notes") {
            wm::set_title(id, "Tips");
            let tips = [
                "Mulai: semua app, per kategori",
                "",
                "help          daftar perintah",
                "run <app>     buka app",
                "bg list       pilih wallpaper",
                "theme cycle   ganti tema",
                "ps, kill <id> kelola proses",
                "ws 1..4       pindah desktop",
            ];
            wm::set_window_lines(id, tips.iter().map(|s| alloc::string::String::from(*s)).collect());
        }
        wm::place_window("Tips", right, 250, 380, 214);
        wm::focus_title("Terminal");
    }
    mouse::set_bounds(w, h);
    crate::touch::set_screen(w, h);
    // displays beyond the main one (virtio-gpu scanouts), each with its shell
    crate::displays::init();
    crate::displays::reapply();
    // a phone / watch / TV shell starts on its home screen, not on the
    // session's terminal (which stays one tap away in recent apps)
    if !matches!(crate::shellpack::active().layout, crate::shellpack::Layout::Desktop | crate::shellpack::Layout::Tablet | crate::shellpack::Layout::Kiosk) {
        wm::shell_poll();
        wm::go_home_now();
    }
    crate::boot::phase("layout");
    let mut back: alloc::vec::Vec<u32> = alloc::vec![0u32; w * h];
    let mut last_packets = u64::MAX;
    let mut last_left = false;
    let mut last_right = mouse::right_presses();
    let mut last_others = 0u64;
    let mut last_presses = mouse::presses();
    let mut wheel_logs = 0u32;
    let mut last_input = interrupts::ticks();
    let mut last_keys = keyboard::pushed();
    let mut saver_active = false;
    let mut preview_until = 0u64;
    let mut last_notes = crate::notify::generation();
    let mut last_link = crate::net::link_kind();
    let (mut last_kiosk, mut kiosk_pid) = (0u64, 0u64);
    let (mut last_clock, mut shown_minute, mut clock_changed) = (0u64, crate::clock::now().4, false);
    let mut settings_restored = false;
    let started = crate::interrupts::ticks();
    let mut last_save = started;

    if w != 0 {
        wm::render_frame(&mut back, w, h);
    }
    crate::boot::phase("first frame");
    crate::boot::set_first_frame();
    FIRST_FRAME_MS.store(crate::arch::cpu::nanos() / 1_000_000, core::sync::atomic::Ordering::Relaxed);
    let (since_kernel, since_power_on) = crate::boot::elapsed_ms();
    println!("[boot] phases (ms): {}", crate::boot::phase_report());
    println!(
        "[boot] first desktop frame on screen {} ms after kernel start ({} ms after power-on, CPU counter: firmware + loader included)",
        since_kernel, since_power_on
    );
    if crate::installer::auto_install() {
        match app::spawn_named("mtanam") {
            Ok(pid) => println!("[installer] live mode (bz.live=pasang): Pasang Buitenzorg started (pid {})", pid),
            Err(e) => println!("[installer] live mode (bz.live=pasang): could not start mtanam: {}", e),
        }
    }

    loop {
        // With user processes ready to run, give them the CPU (they are
        // preempted back to us on the next timer tick); otherwise sleep until
        // the next interrupt.
        if task::user_work_pending() {
            task::yield_now();
        } else {
            task::idle_halt(); // drops the Big Kernel Lock while asleep
        }
        if w == 0 {
            continue;
        }
        // virtio keyboards / mice / tablets (multi-arch M2) are polled here.
        virtio::input::poll();
        // USB HID keyboards / mice (roadmap R4).
        crate::usb::poll();
        // the Pi's official touch display (polled; nothing when absent)
        #[cfg(target_arch = "aarch64")]
        crate::platform::virt::ft5406::poll();
        // a trial boot of a new Pi kernel stays alive while this loop runs
        #[cfg(target_arch = "aarch64")]
        crate::platform::virt::tryboot::feed();
        #[cfg(target_arch = "x86_64")]
        crate::audio::poll();
        #[cfg(not(target_arch = "x86_64"))]
        crate::audio::stream_pump();
        crate::deploy::poll();
        crate::crash::flush();
        crate::ssh::poll();
        crate::startup::tick();
        crate::container::tick();
        let now = interrupts::ticks();
        let mut input = false;
        // Input other than pointer movement: anything that may change the
        // scene, so the next frame cannot be a cursor-only one.
        let mut other = false;
        // touch screens (Sulur S1): contacts to windows, gestures, the mouse
        if crate::touch::pump() {
            input = true;
            other = true;
        }
        // the on-screen keyboard (Sulur S2): follows the focused window, takes remote keys
        if wm::osk_poll(crate::interrupts::ticks()) {
            other = true;
        }
        // the shell (Sulur S3): a device change re-decides it (after it held
        // for a while), the window manager follows; a Kios keeps its program up
        // a rotation (ORIENTATION setting, `display rotate`): new logical size
        if crate::display::poll() {
            (w, h) = framebuffer::dimensions().unwrap_or((w, h));
            back = alloc::vec![0u32; w * h];
            crate::displays::reapply();
            input = true;
            other = true;
        }
        crate::shellpack::tick(crate::arch::cpu::nanos() / 1_000_000);
        s3_test_tick();
        if TERMINAL_TEST.load(core::sync::atomic::Ordering::Relaxed) && crate::arch::cpu::nanos() / 1_000_000 > 4000 + FIRST_FRAME_MS.load(core::sync::atomic::Ordering::Relaxed) {
            TERMINAL_TEST.store(false, core::sync::atomic::Ordering::Relaxed);
            crate::terminal::self_test("helloclr", "Hello from managed C#");
        }
        if wm::shell_poll() {
            input = true;
            other = true;
        }
        wm::focus_tick();
        if wm::tiling_tick() {
            input = true;
            other = true;
        }
        if now.saturating_sub(last_kiosk) >= 55 {
            last_kiosk = now;
            kiosk_keepalive(&mut kiosk_pid);
        }
        // the clocks on screen (tray, phone status bar) change once a minute
        if now.saturating_sub(last_clock) >= 18 {
            last_clock = now;
            let minute = crate::clock::now().4;
            if minute != shown_minute {
                shown_minute = minute;
                other = true;
                clock_changed = true;
            }
            // a watch face with a second hand: once a second
            if wm::ticks_every_second() {
                other = true;
                clock_changed = true;
            }
        }

        // Typing is activity even when the keys are not ours: they stay
        // queued for the focused program's KEY_READ, and used to leave the
        // idle timer running (the screensaver came on while someone typed into
        // an app). A key that wakes the screensaver is swallowed, not passed on.
        // Keys typed on the serial console (a board with no keyboard driver yet).
        for _ in 0..if crate::iface::enabled(crate::iface::SERIAL) { 64 } else { 0 } {
            let Some(b) = crate::serial::read_byte() else { break };
            keyboard::feed_serial(b);
        }
        let keys = keyboard::pushed();
        if keys != last_keys {
            last_keys = keys;
            input = true;
            other = true;
            if saver_active {
                while keyboard::pop().is_some() {}
            }
        }

        // media keys and Print Screen, whoever has the focus
        while let Some(h) = keyboard::take_hotkey() {
            if h == keyboard::Hotkey::Power && !crate::handheld::screen_off() {
                hotkey(h);
                continue; // turns the screen off below: not input
            }
            if !saver_active {
                hotkey(h);
            }
            input = true;
            other = true;
        }
        if wm::osd_tick(now) {
            other = true;
            input = true;
        }

        // jobs of terminal tabs: their output and their end
        // A program's output or end: a redraw, but not activity (it must
        // neither dismiss nor postpone the screensaver).
        let term_changed = terminal::poll();
        other |= term_changed;

        // desktop settings kept on /disk: applied once the wallpapers can be
        // loaded (a normal start), then saved whenever they change
        if !settings_restored && !crate::bootmode::selftest() && (crate::wallpaper::label() != "theme" || now.saturating_sub(started) > 146) {
            settings_restored = true;
            crate::settings::restore();
        }
        if now.saturating_sub(last_save) >= 55 {
            last_save = now;
            crate::settings::autosave();
            // theme packages edited on /disk/THEMES show without `theme reload`
            if crate::theme::hot_reload() {
                crate::wm::screen_overwritten();
                other = true;
            }
        }

        // notifications: a new one (toast), one that expired, one removed;
        // toasts wait while a full-screen program has the screen
        crate::notify::set_fullscreen(crate::wm::fullscreen_active());
        let notes = crate::notify::generation();
        if notes != last_notes || crate::notify::toast_expired(now) {
            last_notes = crate::notify::generation();
            input = true;
            other = true;
        }
        // the tray's network icon: a cable or Wi-Fi came up (DHCP in the background)
        let link = crate::net::link_kind();
        if link != last_link {
            last_link = link;
            input = true;
            other = true;
        }

        // The Start menu's search box and the power confirmation take the
        // keyboard while they are up, whoever has the focus.
        if wm::takes_keys() {
            while let Some(c) = keyboard::pop() {
                input = true;
                other = true;
                if !saver_active && wm::shell_key(c) {
                    let q = wm::search_text();
                    wm::set_results(crate::search::query(&q, 9));
                }
                if !wm::takes_keys() {
                    break;
                }
            }
        }

        // Keys go to the terminal unless the focused window belongs to a
        // running program — then they stay queued for its KEY_READ.
        if !process::is_alive(wm::focus_owner()) {
            while let Some(c) = keyboard::pop() {
                input = true;
                other = true;
                if !saver_active {
                    terminal::key(c, keyboard::mods());
                }
            }
        }

        let (mx, my, buttons, packets) = mouse::state();
        let (raw_dx, raw_dy) = mouse::take_raw();
        // a window in pointer-lock mode takes motion + buttons as events
        if !saver_active {
            if let Some((hx, hy)) = wm::pointer_lock_feed(raw_dx, raw_dy, buttons) {
                mouse::warp(hx as i64, hy as i64);
                if packets != last_packets {
                    last_input = now; // keeps the screensaver away, no desktop redraw
                }
                last_packets = packets;
                last_left = buttons & 1 != 0;
                last_presses = mouse::presses();
                last_right = mouse::right_presses();
                last_others = buttons as u64 & 6;
            }
        }
        let left = buttons & 0x01 != 0;
        let notches = mouse::take_wheel();
        if notches != 0 && !saver_active {
            let taken = wm::wheel(notches);
            if wheel_logs < 5 {
                wheel_logs += 1;
                println!("[desktop] wheel {:+} at ({}, {}): {}", notches, mx, my, if taken { "scrolled the window under the pointer" } else { "nothing to scroll" });
            }
            input = true;
            other = true;
        }
        // The right and the middle button: a window that asked for them, else
        // the desktop's menu. Right presses are counted, so a click that went
        // down and up between two samples still arrives.
        let rp = mouse::right_presses();
        let others = buttons as u64 & 6;
        if !saver_active && (rp != last_right || others != last_others) {
            use bz_abi::pointer_event::{BUTTON_MIDDLE, BUTTON_RIGHT};
            let (x, y) = (mx as i32, my as i32);
            for b in [BUTTON_RIGHT, BUTTON_MIDDLE] {
                let (was, is) = (last_others & b != 0, others & b != 0);
                let missed = b == BUTTON_RIGHT && rp != last_right && was == is;
                if was && (!is || missed) {
                    wm::other_button(x, y, b, false);
                }
                if is && !was || missed {
                    wm::other_button(x, y, b, true);
                }
                if missed && !is {
                    wm::other_button(x, y, b, false);
                }
            }
            input = true;
            other = true;
        }
        last_right = rp;
        last_others = others;
        let presses = mouse::presses();
        if presses != last_presses && !left && !last_left && !saver_active {
            // a whole click happened between two samples: replay it
            wm::handle_mouse(mx as i32, my as i32, true);
            wm::handle_mouse(mx as i32, my as i32, false);
            input = true;
            other = true;
        }
        last_presses = presses;
        if packets != last_packets || left != last_left {
            if left != last_left {
                other = true;
            }
            last_packets = packets;
            last_left = left;
            input = true;
            if !saver_active {
                wm::handle_mouse(mx as i32, my as i32, left);
            }
        }

        // Launch / power actions requested from the desktop shell (Start menu or
        // a desktop icon). The WM queues them; only the desktop loop can run an
        // app or trigger a power action.
        if !saver_active {
            if let Some(app_name) = wm::take_pending_launch() {
                if let Some(action) = app_name.strip_prefix('@') {
                    // Start-menu settings entries are system actions.
                    match action {
                        "wallpaper" => {
                            let names: alloc::vec::Vec<&str> = wallpaper::OFFICIAL.iter().map(|(n, _, _)| *n).collect();
                            let cur = wallpaper::label();
                            let next = names.iter().position(|n| *n == cur).map(|i| (i + 1) % names.len()).unwrap_or(0);
                            let _ = wallpaper::set_official(names[next]);
                        }
                        "theme" => {
                            theme::cycle();
                        }
                        "tile" => {
                            wm::tile();
                        }
                        "tiling" => {
                            let on = wm::set_tiling(None);
                            wm::show_osd(if on { "Mode ubin: aktif" } else { "Mode ubin: mati" }, -1);
                        }
                        "notifications" => wm::toggle_center(),
                        _ => {}
                    }
                    input = true;
                    other = true;
                } else if let Some(path) = app_name.strip_prefix("open:") {
                    // a search hit: Berkas opens at the file, Pemasang a package
                    let package = crate::search::is_package(path);
                    let path_word = crate::clr::quote(path);
                    let args = if package { path_word } else { alloc::format!("--open {}", path_word) };
                    match app::spawn_with_args(if package { "mpasang" } else { "mfiles" }, &args) {
                        Ok(pid) => println!("[desktop] opened '{}' (pid {})", path, pid),
                        Err(e) => println!("[desktop] open '{}' failed: {}", path, e),
                    }
                    input = true;
                    other = true;
                } else if let Some((what, name)) = app_name.split_once(':').filter(|(w, _)| matches!(*w, "hapus" | "kelola")) {
                    // the Start menu's app menu: a package goes through the
                    // installer (it asks first), a built-in app has its page
                    // in Settings
                    let package = crate::bzpkg::find(name).is_some();
                    let args = match (package, what) {
                        (true, "hapus") => alloc::format!("--hapus {}", name),
                        (true, _) => alloc::format!("--app {}", name),
                        (false, _) => alloc::format!("--page 8 --app {}", name),
                    };
                    if let Err(e) = app::spawn_with_args(if package { "mpasang" } else { "msetting" }, &args) {
                        crate::notify::post("Desktop", &alloc::format!("{} tidak bisa dikelola", name), e);
                    }
                    input = true;
                    other = true;
                } else {
                // Start it as its own process; the desktop keeps running. A
                // program that talks to a terminal gets one.
                let started = if crate::bzpkg::is_console(&app_name) {
                    app::spawn_with_args("mkonsol", &alloc::format!("--jalankan {}", app_name))
                } else {
                    app::spawn_named(&app_name)
                };
                match started {
                    Ok(pid) => println!("[desktop] launched '{}' as pid {}", app_name, pid),
                    Err(e) => {
                        println!("[desktop] launch '{}' failed: {}", app_name, e);
                        crate::notify::post("Desktop", &alloc::format!("{} tidak bisa dibuka", app_name), e);
                    }
                }
                input = true;
                other = true;
                }
            }
            app::reap_closed_windows();
            // An app that exited leaves no frozen window behind.
            if wm::close_orphan_windows() > 0 {
                input = true;
                other = true;
            }
            match wm::take_pending_power() {
                1 => {
                    before_power_off();
                    power::shutdown()
                }
                2 => {
                    before_power_off();
                    power::restart()
                }
                3 => power::sleep(),
                _ => {}
            }
        }

        if input {
            last_input = now;
            // a preview ignores input for a second: the click that asked for it
            if saver_active && now >= preview_until {
                saver_active = false; // dismiss screensaver on any input
                screensaver::set_showing(false);
                if crate::handheld::screen_off() {
                    crate::handheld::wake();
                    wm::screen_overwritten();
                    wm::render_frame(&mut back, w, h);
                }
            }
        }
        let idle_ms = now.saturating_sub(last_input) * 1000 / 18;

        if crate::handheld::screen_off() {
            // nothing composed until input wakes the screen; after a while
            // (no wake lock) user programs are frozen too: suspend to idle
            crate::handheld::suspend_check(crate::arch::cpu::nanos() / 1_000_000);
        } else if !saver_active && crate::handheld::should_turn_off(idle_ms) {
            saver_active = true;
            preview_until = 0;
            screensaver::set_showing(true);
            crate::handheld::turn_off();
            back.iter_mut().for_each(|p| *p = 0);
            framebuffer::present(&back);
        } else if saver_active {
            // Animate the screensaver every tick.
            let mut canvas = gfx::Canvas::new(&mut back, w, h);
            screensaver::render(&mut canvas, now);
            framebuffer::present(&back);
        } else if screensaver::take_preview() {
            saver_active = true;
            preview_until = now + 18;
            screensaver::set_showing(true);
        } else if screensaver::enabled() && now.saturating_sub(last_input) > screensaver::timeout() && !process::idle_inhibited() && !terminal::is_watched() {
            saver_active = true;
            screensaver::set_showing(true);
        } else {
            // Redraw on input or while a micro-interaction (ripple) animates.
            let animating = wm::tick_animation(now);
            // a program gave the pointer another shape
            let look = wm::pointer_changed();
            if input || animating || term_changed || look || core::mem::take(&mut clock_changed) {
                wm::render_frame_hint(&mut back, w, h, (input || look) && !other && !animating);
            }
            crate::displays::tick(&back, w, h, crate::arch::cpu::nanos() / 1_000_000);
        }
    }
}

/// `bz.headless=1` (boot argument / fw_cfg `opt/buitenzorg/headless`): run without the desktop even when
/// a display exists (a box whose screen is someone else's, a server).
pub fn headless_requested() -> bool {
    crate::bootmode::arg("headless").is_some_and(|v| v != "0" && v != "off")
}

/// The headless loop: the services the desktop loop keeps alive (USB, audio,
/// bz-link, SSH, crash reports, the Kios program and its watchdog) plus a
/// line shell on the serial console. Nothing is composed.
fn run_headless(no_display: bool) -> ! {
    println!(
        "[desktop] headless mode ({}): shell on the serial console, Kios program kept running",
        if no_display { "no display" } else { "bz.headless" }
    );
    println!("[kernel] MILESTONE: HEADLESS OK");
    let mut line = alloc::string::String::new();
    let mut kiosk_pid = 0u64;
    let mut last_kiosk = 0u64;
    serial_out("bz> ");
    loop {
        if task::user_work_pending() {
            task::yield_now();
        } else {
            task::idle_halt();
        }
        crate::usb::poll();
        #[cfg(target_arch = "x86_64")]
        crate::audio::poll();
        #[cfg(not(target_arch = "x86_64"))]
        crate::audio::stream_pump();
        crate::deploy::poll();
        crate::crash::flush();
        crate::ssh::poll();
        let now = interrupts::ticks();
        if now.saturating_sub(last_kiosk) >= 55 {
            last_kiosk = now;
            kiosk_keepalive(&mut kiosk_pid);
        }
        for _ in 0..if crate::iface::enabled(crate::iface::SERIAL) { 64 } else { 0 } {
            let Some(b) = crate::serial::read_byte() else { break };
            match b {
                b'\r' | b'\n' => {
                    serial_out("\r\n");
                    let cmd = core::mem::take(&mut line);
                    if !cmd.trim().is_empty() {
                        for l in crate::shell::run(cmd.trim()).0 {
                            serial_out(&l);
                            serial_out("\r\n");
                        }
                    }
                    serial_out("bz> ");
                }
                0x08 | 0x7F => {
                    if line.pop().is_some() {
                        serial_out("\x08 \x08");
                    }
                }
                0x20..=0x7E if line.len() < 512 => {
                    line.push(b as char);
                    let buf = [b];
                    serial_out(core::str::from_utf8(&buf).unwrap_or(""));
                }
                _ => {}
            }
        }
    }
}

fn serial_out(t: &str) {
    crate::serial::_print(format_args!("{}", t));
}

/// The volume before Mute silenced it (0 = not muted).
static MUTED_FROM: spin::Mutex<u32> = spin::Mutex::new(0);

/// Act on a hotkey: change the volume (and show it) or save a screenshot.
/// A Kios shell keeps its program running: start it when it is not (again
/// after it ended or crashed), at most every ~3 s.
fn kiosk_keepalive(pid: &mut u64) {
    let Some(app) = crate::shellpack::kiosk_app() else {
        *pid = 0;
        return;
    };
    if *pid != 0 && *pid != u64::MAX && process::is_alive(*pid) {
        // the watchdog: a program that left its window's input unread this
        // long hangs -- end it; the next round starts it again
        let limit = crate::shellpack::kiosk_watchdog_ms();
        let waited = wm::unanswered_ms(*pid);
        if limit != 0 && waited >= limit {
            println!("[shell] kios: {} not responding for {} s: restarted (watchdog)", app, waited / 1000);
            crate::app::kill(*pid);
            crate::notify::post("kios", "Kios", "Program tidak merespons dan dimulai ulang");
        }
        return;
    }
    match crate::app::spawn_named(&app) {
        Ok(p) => {
            println!("[shell] kios: {} started (pid {})", app, p);
            *pid = p;
        }
        Err(e) => {
            if *pid != u64::MAX {
                println!("[shell] kios: {} not started: {} (retrying quietly)", app, e);
            }
            *pid = u64::MAX;
        }
    }
}

pub fn hotkey(h: keyboard::Hotkey) {
    use keyboard::Hotkey;
    match h {
        Hotkey::Pad(b) => {
            let app = process::is_alive(wm::focus_owner());
            let select = keyboard::is_down(keyboard::PAD_A + 6);
            wm::pad_button(b, app, select);
        }
        Hotkey::Start => {
            wm::toggle_start();
        }
        Hotkey::Tile(t) => tile_key(t),
        Hotkey::Power => crate::handheld::power_key(),
        Hotkey::ShellRecovery => {
            // Kebun for this session; a locked Kios with a PIN asks for it
            if !crate::shellpack::recovery_key() {
                wm::open_pin();
            }
        }
        Hotkey::Screenshot => match crate::screenshot::save_screen() {
            Ok(path) => {
                println!("[desktop] screenshot saved: {}", path);
                wm::show_osd(&alloc::format!("Layar disimpan: {}", path), -1);
                crate::notify::post("Tangkapan layar", "Layar disimpan", &path);
            }
            Err(e) => {
                println!("[desktop] screenshot failed: {}", e);
                wm::show_osd(&alloc::format!("Tangkapan layar gagal: {}", e), -1);
            }
        },
        Hotkey::VolumeUp | Hotkey::VolumeDown | Hotkey::Mute => {
            let mut muted = MUTED_FROM.lock();
            let cur = crate::audio::volume();
            let v = match h {
                Hotkey::Mute if *muted > 0 => core::mem::replace(&mut *muted, 0),
                Hotkey::Mute => {
                    *muted = cur.max(1);
                    0
                }
                Hotkey::VolumeUp => {
                    *muted = 0;
                    (cur + 10).min(100)
                }
                _ => {
                    *muted = 0;
                    cur.saturating_sub(10)
                }
            };
            let ok = crate::audio::set_volume(v);
            let text = if !ok {
                alloc::string::String::from("Tidak ada kartu suara")
            } else if v == 0 {
                alloc::string::String::from("Volume: senyap")
            } else {
                alloc::format!("Volume: {}%", v)
            };
            wm::show_osd(&text, if ok { v as i32 } else { -1 });
        }
    }
}

/// Super + a key: the tiling shortcuts, each confirmed on the display.
fn tile_key(t: keyboard::TileKey) {
    use keyboard::TileKey as T;
    let (on, ratio) = wm::tiling();
    let off = || wm::show_osd("Tiling mati -- Super+T menyalakannya", -1);
    match t {
        T::Toggle => {
            let now = wm::set_tiling(None);
            wm::show_osd(if now { "Tiling: hidup" } else { "Tiling: mati" }, -1);
        }
        _ if !on => off(),
        T::Master => match wm::tile_master() {
            Some(title) => wm::show_osd(&alloc::format!("Jendela utama: {}", title), -1),
            None => off(),
        },
        T::Narrower | T::Wider => {
            let r = wm::set_tile_ratio(ratio + if t == T::Wider { 5 } else { -5 });
            wm::show_osd(&alloc::format!("Lebar jendela utama: {}%", r), r);
        }
        T::FocusNext | T::FocusPrev => {
            let _ = wm::tile_focus(if t == T::FocusNext { 1 } else { -1 });
        }
        T::MoveNext | T::MovePrev => {
            let _ = wm::tile_move(if t == T::MoveNext { 1 } else { -1 });
        }
        T::NextLayout => {
            let l = wm::set_tile_layout(None);
            wm::show_osd(&alloc::format!("Tata letak: {}", l.label()), -1);
        }
    }
}

/// Self-test boot: the hotkey path end to end -- volume up/down through the
/// mixer with the display showing it, mute and back, and a screenshot written,
/// read back and removed (`MEDIA KEYS OK`). The user's volume is restored.
pub fn hotkey_self_test() -> bool {
    use keyboard::Hotkey;
    let before = crate::audio::volume();
    let has_card = crate::audio::set_volume(50);
    let mut ok = true;
    if has_card {
        hotkey(Hotkey::VolumeUp);
        let up = crate::audio::volume() == 60 && wm::osd_text().as_deref() == Some("Volume: 60%");
        hotkey(Hotkey::VolumeDown);
        hotkey(Hotkey::VolumeDown);
        let down = crate::audio::volume() == 40;
        hotkey(Hotkey::Mute);
        let muted = crate::audio::volume() == 0 && wm::osd_text().as_deref() == Some("Volume: senyap");
        hotkey(Hotkey::Mute);
        let back = crate::audio::volume() == 40;
        if !(up && down && muted && back) {
            println!("[desktop] hotkey volume: up {} down {} mute {} unmute {}", up, down, muted, back);
            ok = false;
        }
        crate::audio::set_volume(before);
    } else {
        hotkey(Hotkey::VolumeUp);
        ok &= wm::osd_text().as_deref() == Some("Tidak ada kartu suara");
    }
    let shot = crate::screenshot::self_test();
    if let Err(e) = &shot {
        println!("[desktop] screenshot self-test: {}", e);
    }
    ok &= shot.is_ok();
    let shot_text = shot.unwrap_or_default();
    wm::osd_tick(u64::MAX);
    if ok {
        println!(
            "[kernel] MILESTONE: MEDIA KEYS OK (volume +/-/mute with the on-screen display{}, {})",
            if has_card { "" } else { " -- no sound card" },
            shot_text
        );
    }
    ok
}

/// Shutdown / restart: programs whose windows asked for close events get a
/// CLOSE and up to `PROGRAM_SAVE_MS` to save and exit; then the kernel's own
/// state goes to disk (desktop settings, crash reports, the deploy audit and
/// the log). Returns (asked, exited in time).
pub fn before_power_off() -> (usize, usize) {
    const PROGRAM_SAVE_MS: u64 = 4000;
    let asked = crate::wm::request_close_all();
    let start = crate::arch::cpu::nanos();
    if !asked.is_empty() {
        crate::println!("[power] asking {} program(s) to save and close", asked.len());
        crate::wm::present_now();
        while asked.iter().any(|&p| crate::process::is_alive(p))
            && crate::arch::cpu::nanos().saturating_sub(start) < PROGRAM_SAVE_MS * 1_000_000
        {
            crate::task::yield_now();
            crate::task::idle_halt();
        }
    }
    let done = asked.iter().filter(|&&p| !crate::process::is_alive(p)).count();
    if !asked.is_empty() {
        crate::println!(
            "[power] {} of {} program(s) closed in {} ms",
            done,
            asked.len(),
            crate::arch::cpu::nanos().saturating_sub(start) / 1_000_000
        );
    }
    flush_kernel_state();
    (asked.len(), done)
}

/// Everything the kernel keeps in memory that belongs on disk.
pub fn flush_kernel_state() {
    crate::settings::autosave();
    crate::crash::flush();
    crate::deploy::flush_now();
    if crate::vfs::mounts().iter().any(|m| m == "/disk") {
        let mut log = alloc::vec![0u8; 16 * 1024];
        let (n, _) = crate::logring::read(0, &mut log);
        let _ = crate::vfs::write("/disk/BOOTLOG.TXT", &log[..n]);
    }
}
