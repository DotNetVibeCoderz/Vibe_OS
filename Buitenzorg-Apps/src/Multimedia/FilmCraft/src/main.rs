//! FilmCraft for Buitenzorg OS — Non-Linear Video Editor, Color Grading & Scopes Studio.
//! Powered by `storytold/filmcraft` v0.21.1 (`filmcraft-project`, `filmcraft-edit`, `filmcraft-render`,
//! `filmcraft-scopes`, `filmcraft-export`) and `craft-bz-ui` 5-Tab Office Ribbon + Multi-Screen Responsive Chrome
//! (Phone / Tablet / Desktop / TV). Sound goes to the OS mixer as a 48 kHz stereo stream.

use craft_bz_ui::win as bz_win;
mod i18n;
mod pace;
mod project;
mod ui;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use filmcraft_edit::Edge;
use filmcraft_scopes::{Params, Signal, WaveformType, histogram, vectorscope_yuv, waveform};
use filmcraft_time::{Tick, TimeRange};
use i18n::Lang;
use project::{Film, RATE, SAMPLE_RATE, secs};
use ui::{Action, FilmCraftApp, View};

fn main() {
    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let (mut selftest, mut drawer, mut play) = (false, false, false);
    let mut view: Option<View> = None;
    let mut select: Option<String> = None;
    let mut look: Option<u32> = None;
    let mut at: Option<f64> = None;
    let mut ribbon_tab: Option<usize> = None;
    let mut zoom: Option<i32> = None;
    let mut open: Option<String> = None;
    let mut export: Option<String> = None;
    let mut length: Option<f64> = None;
    let mut device_override = DeviceOverride::Auto;
    let mut width: u32 = 1080;
    let mut height: u32 = 640;

    let mut i = 1;
    while i < args.len() {
        let next = args.get(i + 1).cloned();
        let mut used = true;
        match (args[i].as_str(), next) {
            ("--lang", Some(v)) => lang = Lang::from_arg(&v),
            ("--theme", Some(v)) => dark = !v.eq_ignore_ascii_case("light"),
            ("--ribbon-tab", Some(v)) => ribbon_tab = v.parse().ok(),
            ("--zoom", Some(v)) => zoom = v.parse().ok(),
            ("--at", Some(v)) => at = v.parse().ok(),
            ("--seconds", Some(v)) => length = v.parse().ok(),
            ("--view", Some(v)) => view = Some(if v.eq_ignore_ascii_case("color") { View::Color } else { View::Edit }),
            ("--select", Some(v)) => select = Some(v.to_ascii_lowercase()),
            ("--look", Some(v)) => look = v.parse().ok(),
            ("--open", Some(v)) => open = Some(v),
            ("--export", Some(v)) => export = Some(v),
            ("--device", Some(v)) => device_override = DeviceOverride::from_arg(&v),
            ("--size", Some(v)) => {
                if let (Ok(w), Some(Ok(h))) = (v.parse::<u32>(), args.get(i + 2).map(|s| s.parse::<u32>())) {
                    width = w.clamp(380, 1260);
                    height = h.clamp(420, 700);
                    i += 1;
                }
            }
            (flag, _) => {
                used = false;
                match flag {
                    "--selftest" => selftest = true,
                    "--drawer" => drawer = true,
                    "--play" => play = true,
                    _ => {}
                }
            }
        }
        i += if used { 2 } else { 1 };
    }

    if selftest {
        std::process::exit(run_selftest());
    }

    let mut app = FilmCraftApp::new(width, height, lang, dark);
    if let Some(p) = open {
        match app.open_file(&p) {
            Ok(n) => println!("FILMCRAFT: OPENED {p} ({n} clips)"),
            Err(e) => {
                eprintln!("FILMCRAFT: OPEN ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if let Some(t) = at {
        app.seek(secs(t));
        app.sel = app.film.picture_at(app.pos).or(app.sel);
    }
    if let Some(p) = export {
        let ext = p.rsplit('.').next().unwrap_or("").to_ascii_lowercase();
        let range = length.map(|l| TimeRange::new(app.pos, secs(l).min(app.end() - app.pos)));
        let scale = match ext.as_str() {
            "mov" => 0.5,
            "gif" => 0.25,
            _ => 1.0,
        };
        match app.export_bytes(&ext, range, scale).and_then(|b| std::fs::write(&p, &b).map(|_| b.len()).map_err(|e| e.to_string())) {
            Ok(n) => {
                println!("FILMCRAFT: EXPORTED {p} ({n} bytes)");
                return;
            }
            Err(e) => {
                eprintln!("FILMCRAFT: EXPORT ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if let Some(s) = select {
        // "title", or the number of a scene from 1
        let seq = app.film.sequence();
        let clip = if s == "title" { seq.video_tracks[1].items.first() } else { s.parse::<usize>().ok().and_then(|n| seq.video_tracks[0].items.get(n.max(1) - 1)) }.map(|c| c.id);
        if let Some(id) = clip {
            app.apply_action(Action::Select(id));
        }
    }
    if let Some(l) = look {
        app.apply_action(Action::Look(l));
    }
    if let Some(v) = view {
        app.apply_action(Action::SetView(v));
    }
    if let Some(z) = zoom {
        app.zoom_pct = z.clamp(100, 800);
    }
    if device_override != DeviceOverride::Auto {
        app.set_device_override(device_override);
    }
    if let Some(rt) = ribbon_tab {
        app.set_ribbon_tab(rt);
    }
    if drawer {
        app.apply_action(Action::ToggleDrawer);
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("FilmCraft — Buitenzorg OS", width, height) else {
        println!("FILMCRAFT: HEADLESS FRAME READY ({width}x{height})");
        #[cfg(not(all(target_os = "linux", target_env = "musl")))]
        if let Ok(p) = std::env::var("FILMCRAFT_FRAME_DUMP") {
            let _ = std::fs::write(p, &app.framebuffer);
        }
        return;
    };

    win.track_drag(true);
    win.present_rgba(&app.framebuffer);
    println!("FILMCRAFT: FRAME READY");
    if play {
        app.apply_action(Action::Play);
    }

    let mut said = false;
    loop {
        let mut got = false;
        while let Some(ev) = win.poll_event() {
            // a drag says itself whether it changed anything
            got |= !matches!(ev, WinEvent::Drag { .. } | WinEvent::Up { .. });
            match ev {
                WinEvent::Close => return,
                WinEvent::Resize { w, h } => {
                    if w > 0 && h > 0 {
                        win.resize(w as u32, h as u32);
                        app.resize(w as u32, h as u32);
                    }
                }
                WinEvent::Down { x, y, button: bz_win::BUTTON_LEFT, .. } => app.handle_click(x, y),
                WinEvent::Drag { x, y, .. } => got |= app.handle_drag(x, y),
                WinEvent::Up { .. } => {
                    app.end_drag();
                    got = true;
                }
                WinEvent::Wheel { dy } => app.handle_wheel(dy),
                WinEvent::Key(k) => {
                    if app.handle_key(k) {
                        return;
                    }
                }
                _ => {}
            }
        }
        // sound first: a late picture is not heard, a late block is
        got |= app.tick();
        if got {
            let t0 = bz_win::now_ms();
            app.render_frame();
            win.present_rgba(&app.framebuffer);
            app.picture_shown(bz_win::now_ms() - t0);
        } else {
            bz_win::sleep_ms(if app.playing { 4 } else { 16 });
        }
        if app.playing && !said && app.shown.0 >= 12 {
            said = true;
            let ms = (bz_win::now_ms() - app.shown.1).max(1);
            println!("FILMCRAFT: PLAYING ({} frames in {ms} ms, audio {})", app.shown.0, if app.audible { "streaming" } else { "off" });
        }
        if said && !app.playing {
            said = false;
            println!("FILMCRAFT: STOPPED ({} frames, sound ran dry {} times)", app.shown.0, app.dry);
        }
    }
}

/// Mean brightness (0 to 255) and mean distance between the channels of a picture.
fn tone(px: &[u8]) -> (f64, f64) {
    let n = (px.len() / 4).max(1) as f64;
    let (mut luma, mut chroma) = (0.0, 0.0);
    for p in px.chunks_exact(4) {
        luma += 0.2126 * p[0] as f64 + 0.7152 * p[1] as f64 + 0.0722 * p[2] as f64;
        chroma += (*p[..3].iter().max().unwrap_or(&0) - *p[..3].iter().min().unwrap_or(&0)) as f64;
    }
    (luma / n, chroma / n)
}

/// Mean difference between two pictures of the same size.
fn apart(a: &[u8], b: &[u8]) -> f64 {
    if a.len() != b.len() {
        return f64::MAX;
    }
    a.iter().zip(b).map(|(x, y)| x.abs_diff(*y) as f64).sum::<f64>() / a.len().max(1) as f64
}

fn rms(ch: &[Vec<f32>; 2]) -> f32 {
    let n = (ch[0].len() + ch[1].len()).max(1) as f32;
    (ch.iter().flatten().map(|v| v * v).sum::<f32>() / n).sqrt()
}

fn run_selftest() -> i32 {
    println!("=== FilmCraft v0.21.1 Self-Test (storytold/filmcraft + craft-bz-ui) ===");
    let mut passed = 0usize;
    let total = 15usize;

    let mut check = |name: &str, ok: bool, detail: &str| {
        if ok {
            passed += 1;
            println!("  [PASS] {name}: {detail}");
        } else {
            println!("  [FAIL] {name}: {detail}");
        }
        let _ = std::io::Write::flush(&mut std::io::stdout());
    };

    // 1. The film: four scenes with sound, two titles, subtitles, three transitions, 24 seconds
    let mut app = FilmCraftApp::new(1080, 640, Lang::Id, true);
    let seq = app.film.sequence();
    let shape = (seq.video_tracks[0].items.len(), seq.video_tracks[1].items.len(), seq.audio_tracks[0].items.len(), seq.caption_tracks.iter().map(|t| t.captions.len()).sum::<usize>());
    let joins = seq.video_tracks[0].transitions.len();
    let len = app.end().seconds();
    check("01. filmcraft-project sequence", shape == (4, 2, 4, 4) && joins == 3 && (len - 24.0).abs() < 0.05, &format!("{shape:?} clips, {joins} transitions, {len:.2} s"));

    // 2. The picture with title and subtitle
    const K: f32 = 0.2;
    let t = secs(3.0);
    let (w, h, full) = app.film.frame(t, K, true, true);
    let bare = app.film.frame(t, K, true, false).2;
    let no_title = app.film.frame(secs(5.2), K, true, false).2;
    check("02. filmcraft-render frame, title, subtitle", (w, h) == (256, 144) && apart(&full, &bare) > 0.3 && apart(&bare, &no_title) > 1.0, &format!("{w}x{h}, subtitle adds {:.2}, title {:.2}", apart(&full, &bare), apart(&bare, &no_title)));

    // 3. Transitions: a dissolve is between its two pictures, a dip to black is dark in the middle
    let at = |s: f64| app.film.frame(secs(s), K, true, false).2;
    let (before, middle, after) = (at(5.4), at(6.0), at(6.6));
    let (m1, m2) = (apart(&middle, &before), apart(&middle, &after));
    let whole = apart(&before, &after);
    let dip = tone(&at(17.0)).0;
    check("03. Cross dissolve & dip to black", m1 > whole * 0.2 && m2 > whole * 0.2 && m1 < whole && m2 < whole && dip < 6.0, &format!("{m1:.1} + {m2:.1} of {whole:.1}, dip luma {dip:.1}"));

    // 4. Grading: exposure makes brighter, the monochrome look takes the color away
    let clip = app.film.picture_at(secs(3.0)).unwrap_or(filmcraft_project::ClipId(0));
    let mut film = app.film.clone();
    let plain = tone(&bare);
    film.grade(clip, &[("exposure", 1.0)], None);
    let bright = tone(&film.frame(t, K, true, false).2);
    film.grade(clip, &[("exposure", 0.0)], Some(6));
    let mono = tone(&film.frame(t, K, true, false).2);
    check("04. Lumetri exposure & monochrome look", bright.0 > plain.0 + 10.0 && mono.1 < plain.1 * 0.25, &format!("luma {:.0} -> {:.0}, chroma {:.0} -> {:.0}", plain.0, bright.0, plain.1, mono.1));

    // 5. Razor, undo, redo
    let n0 = app.film.clip_count();
    app.seek(secs(3.0));
    app.apply_action(Action::Razor);
    let cut = app.film.clip_count();
    app.apply_action(Action::Undo);
    let undone = app.film.clip_count();
    app.apply_action(Action::Redo);
    let redone = app.film.clip_count();
    app.apply_action(Action::Undo);
    check("05. Razor + undo/redo", cut == n0 + 3 && undone == n0 && redone == cut, &format!("{n0} -> {cut} -> undo {undone} -> redo {redone}"));

    // 6. Delete leaves a gap, ripple delete closes it
    let second = app.film.sequence().video_tracks[0].items[1].id;
    let mut film = app.film.clone();
    let lift = film.delete(second, false).is_ok() && film.duration() == app.end() && film.picture_at(secs(8.5)).is_none();
    let mut film = app.film.clone();
    // a title is over the second scene, so this stretch goes from every track
    let length = film.find(second).map_or(0.0, |c| c.1.duration.seconds());
    let titles = film.sequence().video_tracks[1].items.len();
    let ripple = film.delete(second, true);
    let shorter = (app.end() - film.duration()).seconds();
    let closed = film.sequence().video_tracks[0].items.windows(2).all(|p| p[0].end() == p[1].start);
    let left = film.sequence().video_tracks[1].items.len();
    check("06. Delete & ripple delete", lift && ripple.is_ok() && (shorter - length).abs() < 0.05 && closed && left == titles - 1, &format!("gap={lift}, {ripple:?}, film {shorter:.2} s shorter, titles {titles} -> {left}"));

    // 7. Trim and speed, with the sound along
    let last = app.film.sequence().video_tracks[0].items[3].id;
    let mut film = app.film.clone();
    let went = film.trim(last, Edge::Out, secs(-2.0)).unwrap_or(Tick::ZERO);
    let trimmed = film.duration().seconds();
    let fast = film.set_speed(last, 2.0);
    let both: Vec<f64> = film.linked(last).iter().filter_map(|&c| film.find(c)).map(|c| c.1.duration.seconds()).collect();
    check("07. Trim & 200% speed", (went.seconds() + 2.0).abs() < 0.05 && (trimmed - 22.0).abs() < 0.05 && fast.is_ok() && both.len() == 2 && both.iter().all(|d| (d - 2.5).abs() < 0.05), &format!("trim {:.2} s, film {trimmed:.2} s, picture and sound {both:?} s", went.seconds()));

    // 8. Sound: there is some, and none on a muted track
    let loud = rms(&app.film.sound(2 * SAMPLE_RATE as i64, 12_000));
    let audio = app.film.sequence().audio_tracks[0].id;
    app.apply_action(Action::ToggleTrack(audio));
    let quiet = rms(&app.film.sound(2 * SAMPLE_RATE as i64, 12_000));
    app.apply_action(Action::Undo);
    check("08. 48 kHz mix & mute", loud > 0.0005 && quiet == 0.0, &format!("rms {loud:.4}, muted {quiet:.4}"));

    // 9. Scopes of the frame
    let signal = Signal::from_rgba8(w, h, &full);
    let p = Params::default();
    let (wave, vect, hist) = (waveform(&signal, WaveformType::Rgb, &p), vectorscope_yuv(&signal, &p), histogram(&signal, &p));
    let n = (w * h) as u64;
    let counted: u64 = hist.y.iter().map(|&v| v as u64).sum();
    check("09. filmcraft-scopes", wave.traces.len() == 3 && wave.traces.iter().all(|t| t.total() == n) && vect.samples as u64 == n && counted == n, &format!("{} traces, {} vector points, {counted} histogram samples", wave.traces.len(), vect.samples));

    // 10. Pictures: a still and a short animation
    app.seek(secs(3.0));
    let png = app.export_bytes("png", None, 0.25);
    let gif = app.export_bytes("gif", Some(TimeRange::new(secs(2.0), secs(0.25))), 0.1);
    let ok = matches!((&png, &gif), (Ok(p), Ok(g)) if p.starts_with(b"\x89PNG") && g.starts_with(b"GIF89a") && g.len() > 2000);
    check("10. PNG & animated GIF export", ok, &format!("{} / {}", size(&png), size(&gif)));

    // 11. Video with sound, and the sound alone
    let part = Some(TimeRange::new(secs(5.5), secs(0.5)));
    let mov = app.export_bytes("mov", part, 0.25);
    let wav = app.export_bytes("wav", part, 1.0);
    let has = |b: &[u8], tag: &[u8]| b.windows(tag.len()).any(|w| w == tag);
    let ok = matches!((&mov, &wav), (Ok(m), Ok(w)) if has(m, b"moov") && has(m, b"vide") && has(m, b"soun") && w.starts_with(b"RIFF") && w.len() > 48_000);
    check("11. Motion-JPEG MOV with sound & WAV export", ok, &format!("{} / {}", size(&mov), size(&wav)));

    // 12. The project as JSON gives the same picture back
    let json = app.film.project.to_json();
    let mut copy = Film::new(false);
    let opened = copy.open(&json);
    let same = apart(&copy.frame(t, K, true, true).2, &full);
    check("12. Project save & open", opened.is_ok() && copy.clip_count() == n0 && same == 0.0, &format!("{} KB, {opened:?}, picture differs by {same:.3}", json.len() / 1024));

    // 13. The mouse: move a clip, trim its edge, a grading slider, the playhead, and undo of all that
    let title = app.film.sequence().video_tracks[1].items[0].id;
    app.render_frame();
    let start = |app: &FilmCraftApp| app.film.find(title).map(|c| (c.1.start, c.1.duration)).unwrap_or_default();
    let was = start(&app);
    let r = app.clip_rect(title).unwrap_or(craft_bz_ui::Rect::new(0, 0, 1, 1));
    let (cx, cy) = (r.x + r.w / 2, r.y + r.h / 2);
    app.handle_click(cx, cy);
    let still = !app.handle_drag(cx + 1, cy);
    app.handle_drag(cx + 30, cy);
    app.handle_drag(cx + 60, cy);
    app.end_drag();
    let moved = start(&app);
    app.render_frame();
    let r = app.clip_rect(title).unwrap_or(r);
    app.handle_click(r.x + r.w - 2, cy);
    app.handle_drag(r.x + r.w - 32, cy);
    app.end_drag();
    let cut = start(&app);
    app.sel = Some(clip);
    app.render_frame();
    let s = app.slider_rect("exposure").unwrap_or(r);
    app.handle_click(s.x + s.w * 3 / 4, s.y + s.h / 2);
    app.end_drag();
    let ev = app.film.grade_value(clip, "exposure");
    let tail = app.end();
    app.handle_click(app.x_of(secs(12.0)), app.clip_rect(clip).map_or(0, |c| c.y) - r.h - 60);
    let ruler = app.x_of(secs(12.0));
    app.end_drag();
    for _ in 0..3 {
        app.apply_action(Action::Undo);
    }
    let ok = still && moved.0 > was.0 && moved.1 == was.1 && cut.0 == moved.0 && cut.1 < was.1 && (ev - 1.5).abs() < 0.1 && start(&app) == was && app.end() == tail && ruler > 0;
    check("13. Mouse: move, trim, slider, undo", ok, &format!("start {:.2} -> {:.2} s, length {:.2} -> {:.2} s, exposure {ev:.2}", was.0.seconds(), moved.0.seconds(), was.1.seconds(), cut.1.seconds()));

    // 14. The interface on a phone in English and light, and on a TV
    let mut phone = FilmCraftApp::new(430, 660, Lang::En, false);
    phone.apply_action(Action::SetView(View::Color));
    phone.apply_action(Action::ToggleDrawer);
    phone.render_frame();
    let mut tv = FilmCraftApp::new(1440, 820, Lang::En, true);
    tv.set_device_override(DeviceOverride::Tv);
    tv.render_frame();
    let ok = phone.device_class() == DeviceClass::Phone && tv.device_class() == DeviceClass::Tv && phone.share_painted() > 0.3 && tv.share_painted() > 0.3;
    check("14. Phone 430x660 & TV 1440x820", ok, &format!("{:.0}% / {:.0}% painted, 1 frame = {} ms", phone.share_painted() * 100.0, tv.share_painted() * 100.0, 1000 / RATE.frame_at(secs(1.0)).max(1)));

    // 15. On a slow computer the preview gets coarser and the sound is mixed ahead; on a fast one neither happens
    let settle = |film: f64, window: f64| {
        let mut p = pace::Preview::default();
        let mut most = 0;
        for _ in 0..100 {
            let f = film / 4f64.powi(p.level as i32);
            p.shown((f + window) as u64, f as u64);
            most = most.max(p.level);
        }
        (p.level, most)
    };
    let (fast, slow) = (settle(12.0, 6.0), settle(1200.0, 100.0));
    // play 24 s of film while mixing gets half of the time; returns how long it waited, and how often sound was missing
    let play = |load: f64| {
        let mut speed = pace::SoundSpeed::default();
        let (mut mixed, mut heard, mut waited, mut late) = (0.0f64, 0.0f64, 0.0, 0);
        while heard < 24_000.0 {
            let more = (20.0 / load).min(24_000.0 - mixed);
            speed.add(more * load, more);
            mixed += more;
            if heard > 0.0 || speed.ready(mixed, 24_000.0 - mixed) >= 1.0 {
                heard = (heard + 40.0).min(24_000.0);
                late += (heard > mixed) as u32;
            } else {
                waited += 40.0;
            }
        }
        (waited / 1000.0, late)
    };
    let (quick, weak) = (play(0.05), play(0.9));
    check(
        "15. Playing on fast and slow computers",
        fast == (0, 0) && slow.0 >= 2 && quick.0 < 0.1 && quick.1 == 0 && weak.0 > 5.0 && weak.1 == 0,
        &format!("preview detail 1/{} and 1/{}, sound waits {:.1} s and {:.1} s, missing {} and {} times", 1 << fast.0, 1 << slow.0, quick.0, weak.0, quick.1, weak.1),
    );

    println!("=== Result: {passed}/{total} passed ===");
    if passed == total {
        println!("MILESTONE: FILMCRAFT OK");
        0
    } else {
        1
    }
}

fn size(r: &Result<Vec<u8>, String>) -> String {
    match r {
        Ok(b) => format!("{} bytes", b.len()),
        Err(e) => format!("error: {e}"),
    }
}
