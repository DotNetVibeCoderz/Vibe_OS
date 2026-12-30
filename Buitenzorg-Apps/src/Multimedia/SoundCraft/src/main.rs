//! SoundCraft for Buitenzorg OS — Multitrack Audio Workstation, Mixer & MIDI Studio.
//! Powered by `storytold/soundcraft` v0.21.0 (`soundcraft-model`, `soundcraft-mix`, `soundcraft-dsp`,
//! `soundcraft-midi`), `craft-audio` and `craft-bz-ui` 5-Tab Office Ribbon + Multi-Screen Responsive Chrome
//! (Phone / Tablet / Desktop / TV). Sound goes to the OS mixer as a 48 kHz stereo stream.

use craft_bz_ui::win as bz_win;
mod i18n;
mod project;
mod tape;
mod ui;

use bz_win::{NativeWindow, WinEvent};
use craft_bz_ui::{DeviceClass, DeviceOverride};
use i18n::Lang;
use project::{PPQ, RATE};
use soundcraft_model::{ClipContent, TrackId, TrackKind};
use ui::{Action, SoundCraftApp, View};

fn main() {
    let args: Vec<String> = std::env::args().collect();
    let mut lang = if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id };
    let mut dark = true;
    let mut selftest = false;
    let mut drawer = false;
    let mut play = false;
    let mut view: Option<View> = None;
    let mut select: Option<String> = None;
    let mut at_bar: Option<i64> = None;
    let mut ribbon_tab: Option<usize> = None;
    let mut zoom: Option<i32> = None;
    let mut open: Option<String> = None;
    let mut export: Option<String> = None;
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
            ("--bar", Some(v)) => at_bar = v.parse().ok(),
            ("--view", Some(v)) => {
                view = Some(match v.to_ascii_lowercase().as_str() {
                    "mixer" => View::Mixer,
                    "roll" | "piano-roll" => View::Roll,
                    _ => View::Arrange,
                });
            }
            ("--select", Some(v)) => select = Some(v.to_ascii_lowercase()),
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

    let mut app = SoundCraftApp::new(width, height, lang, dark);
    if let Some(p) = open {
        match app.open_file(&p) {
            Ok(n) => println!("SOUNDCRAFT: OPENED {p} ({n} tracks)"),
            Err(e) => {
                eprintln!("SOUNDCRAFT: OPEN ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if let Some(p) = export {
        let ext = p.rsplit('.').next().unwrap_or("").to_ascii_lowercase();
        match app.export_bytes(&ext).and_then(|b| std::fs::write(&p, &b).map(|_| b.len()).map_err(|e| e.to_string())) {
            Ok(n) => {
                println!("SOUNDCRAFT: EXPORTED {p} ({n} bytes)");
                return;
            }
            Err(e) => {
                eprintln!("SOUNDCRAFT: EXPORT ERROR: {e}");
                std::process::exit(1);
            }
        }
    }
    if let Some(s) = select {
        let id = match s.as_str() {
            "drums" => app.ids.drums,
            "bass" => app.ids.bass,
            "pad" => app.ids.pad,
            "pluck" => app.ids.pluck,
            "rain" => app.ids.rain,
            "reverb" => app.ids.reverb,
            "master" => app.ids.master,
            _ => app.ids.lead,
        };
        app.apply_action(Action::Select(id));
    }
    if let Some(v) = view {
        app.apply_action(Action::SetView(v));
    }
    if let Some(z) = zoom {
        app.zoom_pct = z.clamp(100, 800);
    }
    if let Some(b) = at_bar {
        app.preroll(b, 3.0);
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
    if play {
        app.apply_action(Action::Play);
    }
    app.render_frame();

    let Some(mut win) = NativeWindow::open("SoundCraft — Buitenzorg OS", width, height) else {
        println!("SOUNDCRAFT: HEADLESS FRAME READY ({width}x{height})");
        #[cfg(not(all(target_os = "linux", target_env = "musl")))]
        if let Ok(p) = std::env::var("SOUNDCRAFT_FRAME_DUMP") {
            let _ = std::fs::write(p, &app.framebuffer);
        }
        return;
    };

    win.track_drag(true);
    win.present_rgba(&app.framebuffer);
    println!("SOUNDCRAFT: FRAME READY");

    let mut said = false;
    let mut shown = 0u64;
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
        app.tick();
        if app.sounding() && !said {
            said = true;
            println!("SOUNDCRAFT: AUDIO STREAMING (dsp load {:.0}%{})", app.load * 100.0, if app.slow { ", mixed ahead" } else { "" });
        }
        // while playing, the playhead and meters move about 15 times a second, less when mixing needs the time
        let now = bz_win::now_ms();
        if got || (app.playing && now.saturating_sub(shown) >= if app.mixing_ahead() { 250 } else { 66 }) {
            app.render_frame();
            win.present_rgba(&app.framebuffer);
            shown = now;
        } else if !(app.playing && app.mixing_ahead()) {
            bz_win::sleep_ms(if app.playing { 5 } else { 16 });
        }
    }
}

/// How often a signal crosses zero upwards, in Hz.
fn pitch_hz(v: &[f32]) -> f32 {
    let crossings: Vec<usize> = v.windows(2).enumerate().filter(|(_, w)| w[0] <= 0.0 && w[1] > 0.0).map(|(i, _)| i).collect();
    match (crossings.first(), crossings.last()) {
        (Some(a), Some(b)) if b > a => (crossings.len() - 1) as f32 * RATE as f32 / (b - a) as f32,
        _ => 0.0,
    }
}

fn run_selftest() -> i32 {
    println!("=== SoundCraft v0.21.0 Self-Test (storytold/soundcraft + craft-bz-ui) ===");
    let (mut passed, mut total) = (0usize, 0usize);

    let mut check = |name: &str, ok: bool, detail: &str| {
        total += 1;
        if ok {
            passed += 1;
            println!("  [PASS] {name}: {detail}");
        } else {
            println!("  [FAIL] {name}: {detail}");
        }
        let _ = std::io::Write::flush(&mut std::io::stdout());
    };

    // 1. The session: tracks, clips, notes, and a length of 16 bars at 84 BPM
    let mut app = SoundCraftApp::new(1080, 640, Lang::Id, true);
    let kinds = |k: TrackKind| app.session.tracks.iter().filter(|t| t.kind == k).count();
    let notes = project::note_count(&app.session);
    let secs = app.end() as f64 / RATE as f64;
    let shape = (kinds(TrackKind::Instrument), kinds(TrackKind::Audio), kinds(TrackKind::Aux), kinds(TrackKind::Master));
    check("01. soundcraft-model session", shape == (5, 1, 1, 1) && notes > 300 && (secs - 64.0 * 60.0 / 84.0).abs() < 0.01, &format!("instrument/audio/aux/master = {shape:?}, {notes} notes, {secs:.2} s"));

    // 2. An instrument plays the pitch that is written: A4 = 440 Hz on a sine
    let mut s = soundcraft_model::Session::new("tone", soundcraft_time::SampleRate::HZ_48000);
    let t = project::add_instrument(&mut s, "subtractive_synth", "Tone");
    if let Some(i) = s.track_mut(t).and_then(|t| t.instrument.as_mut()) {
        for (k, v) in [("osc1_wave", 2.0), ("osc2_wave", 2.0), ("cutoff", 18_000.0), ("filter_env_amount", 0.0), ("osc_mix", 0.0)] {
            i.params.insert(k.into(), v);
        }
    }
    project::edit_notes(&mut s, t, |n| n.push(project::note(0, PPQ * 4, 69, 100)));
    let tone = project::bounce(&s, 0, RATE as i64);
    let hz = pitch_hz(&tone[0][RATE as usize / 4..RATE as usize * 3 / 4]);
    check("02. soundcraft-dsp synth pitch", (hz - 440.0).abs() < 2.0 && project::peak(&tone) > 0.02, &format!("A4 = {hz:.1} Hz, peak {:.2}", project::peak(&tone)));

    // 3. The mix: a few bars of the chorus have sound at a sane level and stay under the ceiling
    let (a, b) = (project::bar_at(&app.session, 8), project::bar_at(&app.session, 10));
    let mix = project::bounce(&app.session, a, b);
    let (lufs, tp) = project::loudness(&mix);
    check("03. soundcraft-mix engine & loudness", mix[0].len() as i64 == b - a && (-30.0..-8.0).contains(&lufs) && tp <= -0.5 && tp > -20.0, &format!("{lufs:.1} LUFS, true peak {tp:.1} dBTP"));

    // 4. Mute, solo and the fader do what they say
    let level = |app: &SoundCraftApp| {
        let out = project::bounce(&app.session, a, a + RATE as i64);
        (out[0].iter().map(|v| v * v).sum::<f32>() / out[0].len().max(1) as f32).sqrt()
    };
    for t in app.session.tracks.clone().iter().filter(|t| t.kind == TrackKind::Instrument || t.kind == TrackKind::Audio) {
        app.apply_action(Action::Mute(t.id));
    }
    let silent = level(&app);
    app.apply_action(Action::Reset);
    // without the master chain a fader is linear
    if let Some(m) = app.session.track_mut(app.ids.master) {
        m.mixer.inserts.iter_mut().for_each(|i| *i = None);
    }
    app.apply_action(Action::Solo(app.ids.bass));
    let solo = level(&app);
    app.apply_action(Action::Select(app.ids.bass));
    app.apply_action(Action::Volume(-6));
    let lower = level(&app);
    let db = 20.0 * (lower / solo.max(1e-9)).log10();
    check("04. Mute, solo & fader", silent < 1e-4 && solo > 1e-3 && (db + 6.0).abs() < 0.2, &format!("all muted {silent:.5}, bass solo {solo:.4}, fader -6 dB = {db:.2} dB"));

    // 5. Pan moves the sound to one side, and an effect changes it
    app.apply_action(Action::Pan(-100));
    let out = project::bounce(&app.session, a, a + RATE as i64 / 2);
    let rms = |v: &[f32]| (v.iter().map(|x| x * x).sum::<f32>() / v.len().max(1) as f32).sqrt();
    let (left, right) = (rms(&out[0]), rms(&out[1]));
    app.apply_action(Action::Pan(100));
    app.apply_action(Action::Select(app.ids.pluck));
    app.apply_action(Action::Solo(app.ids.bass));
    app.apply_action(Action::Solo(app.ids.pluck));
    let dry = project::bounce(&app.session, a, a + RATE as i64 / 2);
    app.apply_action(Action::Effect(2));
    let wet = project::bounce(&app.session, a, a + RATE as i64 / 2);
    let on = project::has_effect(&app.session, app.ids.pluck, 2);
    let differ = dry[0].iter().zip(&wet[0]).map(|(x, y)| (x - y).abs()).fold(0f32, f32::max);
    check("05. Pan & insert effects", left > 8.0 * right.max(1e-6) && on && differ > 0.005, &format!("L {left:.4} R {right:.4}, delay changes up to {differ:.3}"));

    // 6. Quantize and transpose on real notes
    app.apply_action(Action::Reset);
    let bass = app.ids.bass;
    app.apply_action(Action::Select(bass));
    let read = |app: &SoundCraftApp, id: TrackId| -> Vec<(i64, u8)> {
        let clips = app.session.track(id).and_then(|t| t.playlist()).map(|p| p.clips.clone()).unwrap_or_default();
        clips.iter().flat_map(|c| if let ClipContent::Midi { sequence } = &c.content { sequence.notes.iter().map(|n| (n.start, n.pitch)).collect() } else { Vec::new() }).collect()
    };
    let before = read(&app, bass);
    project::edit_notes(&mut app.session, bass, |n| n.iter_mut().enumerate().for_each(|(i, n)| n.start += [37, 0, 55, 21][i % 4]));
    let loose = read(&app, bass);
    app.apply_action(Action::Quantize);
    let tight = read(&app, bass);
    app.apply_action(Action::Transpose(12));
    let up = read(&app, bass);
    let octave = up.iter().zip(&tight).all(|(a, b)| a.1 == b.1 + 12 && a.0 == b.0);
    check("06. soundcraft-midi quantize & transpose", loose != before && tight == before && octave, &format!("{} notes back on the 1/16 grid, +12 semitones", tight.len()));

    // 7. Undo and redo
    app.apply_action(Action::Undo);
    let undone = read(&app, bass) == tight;
    app.apply_action(Action::Redo);
    let redone = read(&app, bass) == up;
    app.apply_action(Action::Reset);
    app.apply_action(Action::AddInstrument(0));
    let more = app.session.tracks.len();
    app.apply_action(Action::DeleteTrack);
    let fewer = app.session.tracks.len();
    check("07. Undo/redo, add & delete track", undone && redone && more == 9 && fewer == 8, &format!("undo {undone}, redo {redone}, tracks 8 -> {more} -> {fewer}"));

    // 8. Tempo: bars keep their place, the song gets shorter
    app.apply_action(Action::Reset);
    let long = app.end();
    app.apply_action(Action::Tempo(42));
    let ratio = long as f64 / app.end() as f64;
    let marker = app.session.markers.get(2).map_or(0, |m| m.start) - project::bar_at(&app.session, 8);
    check("08. Tempo map", (app.bpm() - 126.0).abs() < 0.01 && (ratio - 1.5).abs() < 0.12 && marker.abs() <= 2, &format!("84 -> {:.0} BPM, song {ratio:.2}x shorter, marker off by {marker} samples", app.bpm()));
    app.apply_action(Action::Reset);

    // 9. MIDI file export, read back note for note
    let midi = app.export_bytes("mid").unwrap_or_default();
    let back = soundcraft_midi::read_smf(&midi).map(|s| (s.tracks.iter().map(|t| t.sequence.notes.len()).sum::<usize>(), s.tempos.first().map_or(0.0, |t| t.1)));
    let ok = back.as_ref().is_ok_and(|(n, bpm)| *n == notes && (bpm - 84.0).abs() < 0.01);
    check("09. Standard MIDI File round trip", midi.starts_with(b"MThd") && ok, &format!("{} bytes, (notes, bpm) = {:?}", midi.len(), back.ok()));

    // 10. The session bundle, opened again
    let bundle = app.export_bytes("scraftz");
    let size = bundle.as_ref().map_or(0, Vec::len);
    let again = bundle.and_then(|b| project::open_bytes("song", &b));
    let whole = again.as_ref().is_ok_and(|s| s.tracks.len() == app.session.tracks.len() && project::note_count(s) == notes);
    // the opened song must sound like the one that was saved
    let far = again.as_ref().map_or(1.0, |s| {
        let (x, y) = (project::bounce(&app.session, a, a + RATE as i64), project::bounce(s, a, a + RATE as i64));
        x[0].iter().zip(&y[0]).map(|(p, q)| (p - q).abs()).fold(0f32, f32::max)
    });
    let same = whole && far < 1e-3;
    check("10. .scraftz session bundle", same, &format!("{} KB, largest difference in sound {far:.5} {}", size / 1024, again.err().unwrap_or_default()));

    // 11. WAV of two bars, header and level
    let wav = craft_audio::pcm_export::write_wav(&project::interleave(&mix), 2, RATE, craft_audio::pcm_export::SampleFormat::Int16).unwrap_or_default();
    let head = wav.starts_with(b"RIFF") && wav.get(8..12) == Some(b"WAVE") && wav.get(22..24) == Some(&[2, 0]) && wav.get(24..28) == Some(&RATE.to_le_bytes());
    let loud = wav.get(44..).map_or(0, |b| b.chunks_exact(2).map(|c| i16::from_le_bytes([c[0], c[1]]).unsigned_abs()).max().unwrap_or(0));
    check("11. WAV export", head && wav.len() >= mix[0].len() * 4 + 44 && loud > 3_000, &format!("{} KB, 48 kHz stereo 16-bit, peak {loud}", wav.len() / 1024));

    // 12. Every view on phone, desktop and TV, in both themes and languages
    app.apply_action(Action::ToggleTheme);
    app.apply_action(Action::ToggleLang);
    let mut painted = 1f64;
    let mut classes = Vec::new();
    for (w, h) in [(430, 660), (1080, 640), (1440, 820)] {
        app.resize(w, h);
        classes.push(app.device_class());
        for v in [View::Arrange, View::Mixer, View::Roll] {
            app.apply_action(Action::SetView(v));
            app.render_frame();
            painted = painted.min(app.share_painted());
        }
    }
    let ok = classes == [DeviceClass::Phone, DeviceClass::Desktop, DeviceClass::Tv] && !app.dark && app.lang == Lang::En && painted > 0.3;
    check("12. Phone/Desktop/TV views, Light EN", ok, &format!("{classes:?}, least painted {:.0}%", painted * 100.0));

    // 13. The mouse: drag a clip to the next bar, move a fader, write and remove a note
    app = SoundCraftApp::new(1080, 640, Lang::Id, true);
    app.render_frame();
    let lead = app.ids.lead;
    let start = |app: &SoundCraftApp| app.session.track(lead).and_then(|t| t.playlist()).map_or(0, |p| p.clips[1].start);
    let from = start(&app);
    let (x, y) = app.clip_center(lead, 1).unwrap_or((0, 0));
    let bar = project::bar_at(&app.session, 1);
    let px = (app.clip_center(lead, 1).unwrap_or((0, 0)).0 - app.clip_center(lead, 0).unwrap_or((0, 0)).0) / 4;
    app.handle_click(x, y);
    app.handle_drag(x - px, y);
    app.end_drag();
    let moved = (start(&app) - (from - bar)).abs() < bar / 8;
    app.apply_action(Action::Undo);
    let undone = start(&app) == from;
    app.apply_action(Action::SetView(View::Mixer));
    app.render_frame();
    let f = app.fader_area(lead).unwrap_or(craft_bz_ui::Rect::new(0, 0, 1, 1));
    app.handle_click(f.x + f.w / 2, f.y + f.h / 2);
    app.end_drag();
    let db = app.session.track(lead).map_or(0.0, |t| t.mixer.volume_db);
    app.apply_action(Action::SetView(View::Roll));
    app.render_frame();
    let count = |app: &SoundCraftApp| read(app, lead).len();
    let n = count(&app);
    let (x, y) = app.roll_point(8 * 4 * PPQ + PPQ / 8, 74);
    app.handle_click(x, y);
    let wrote = count(&app) == n + 1;
    app.render_frame();
    let (x, y) = app.roll_point(8 * 4 * PPQ + PPQ / 8, 74);
    app.handle_click(x, y);
    app.end_drag();
    let erased = count(&app) == n;
    check("13. Mouse: clip, fader, notes", moved && undone && (db + 24.0).abs() <= 1.0 && wrote && erased, &format!("clip moved={moved} undone={undone}, fader {db:.1} dB, note written={wrote} removed={erased}"));

    // 14. On a slow computer: the sound mixed ahead is the same, and playing it does not catch up with the mixing
    const BLOCK: usize = 1024;
    let app = SoundCraftApp::new(1080, 640, Lang::En, true);
    let (from, to) = (project::bar_at(&app.session, 8), project::bar_at(&app.session, 10));
    let whole = project::bounce(&app.session, from, to);
    let mut engine = soundcraft_mix::MixEngine::new(RATE as f32, BLOCK);
    let mut out = vec![vec![0.0; BLOCK]; 2];
    // a clock on which mixing takes three times as long as the sound lasts
    let ms = BLOCK as f64 * 1000.0 / RATE as f64;
    let (mut now, mut pos, mut started, mut late) = (0.0f64, from, None, 0);
    let mut tape = tape::Tape::new(from, to, 0, BLOCK, 0);
    while !tape.complete() {
        tape.mix(&mut engine, &app.session, &mut out);
        now += 3.0 * ms;
        tape.count(now as u64);
        if started.is_some() {
            pos += 3 * BLOCK as i64;
            late += (pos > tape.filled()) as u32;
        } else if tape.ready(from) >= 1.0 {
            started = Some(tape.filled() - from);
        }
    }
    // the export cuts off the time the effects look ahead; what is played live comes that much later
    let late_by = engine.latency;
    let differ = tape.pcm.chunks(2).skip(late_by).zip(whole[0].iter().zip(&whole[1]));
    let differ = differ.map(|(p, (l, r))| (p[0] as i32 - tape::pcm(*l) as i32).abs().max((p[1] as i32 - tape::pcm(*r) as i32).abs())).max().unwrap_or(i32::MAX);
    let part = started.unwrap_or(0) as f32 / (to - from) as f32;
    check(
        "14. Mixing ahead on a slow computer",
        differ <= 1 && tape.pcm.len() == 2 * whole[0].len() && late == 0 && (0.5..0.95).contains(&part) && tape.levels_at(from + RATE as i64).is_some_and(|l| l.main[0] > 0.0),
        &format!("differs by {differ} of 32767 from the export ({late_by} samples later), at a third of the speed it starts after {:.0}%, late {late} times", part * 100.0),
    );

    println!("=== Result: {passed}/{total} passed ===");
    if passed == total && total == 14 {
        println!("MILESTONE: SOUNDCRAFT OK");
        0
    } else {
        1
    }
}
