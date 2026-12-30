use craft_bz_app::test::size;
use craft_bz_app::tools::apart;
use craft_bz_app::{Checks, Craft, Frame, Lang, bz_win};
use effectcraft_project::{Layer, LayerId, LayerSource};
use effectcraft_time::Tick;
use serde_json::json;

use crate::studio::{STARTS, scratch};
use crate::ui::{Act, EffectCraft, Section, Tool};
use crate::words::{BACKS, BLENDS, CATEGORIES, CUTS, MOVES, POPULAR, TEXTS};

type Win = Frame<EffectCraft>;

fn at(f: &Win, x: f64, y: f64) -> (i32, i32) {
    let p = f.app.view.to_screen(x, y);
    (p.0.round() as i32, p.1.round() as i32)
}

/// Press at `a`, move over the points in between and let go at `b`, in points of the window.
fn haul(f: &mut Win, a: (i32, i32), b: (i32, i32)) {
    f.click(a.0, a.1, 0);
    for k in 1..=4 {
        f.dragged(a.0 + (b.0 - a.0) * k / 4, a.1 + (b.1 - a.1) * k / 4, 0);
    }
    f.released();
    f.render();
}

/// The same in points of the composition.
fn pull(f: &mut Win, a: (f64, f64), b: (f64, f64)) {
    let (p, q) = (at(f, a.0, a.1), at(f, b.0, b.1));
    haul(f, p, q);
}

/// The frame of this moment as a small picture.
fn small(f: &mut Win) -> Vec<u8> {
    f.app.st.now(0.15).2
}

fn seek(f: &mut Win, seconds: f64) {
    let t = f.app.st.rate().snap(Tick::from_seconds_f64(seconds));
    f.app.st.s.set_time(t);
}

fn count(f: &Win) -> usize {
    f.app.st.comp().map_or(0, |c| c.layers.len())
}

/// Numbers of a setting of the selected layer at this moment.
fn number(f: &Win, id: &str) -> Vec<f64> {
    let t = f.app.st.s.time();
    f.app.st.current().and_then(|l| Some(l.transform()?.get(id)?.value_at(l.layer_time(t)).components())).unwrap_or_default()
}

fn uid(f: &Win, id: &str) -> u64 {
    f.app.st.current().and_then(|l| l.transform()?.get(id)).map_or(0, |p| p.uid)
}

fn current<T>(f: &Win, get: impl Fn(&Layer) -> T) -> Option<T> {
    f.app.st.current().map(get)
}

/// An empty composition with one rectangle that was drawn with the mouse.
fn one(f: &mut Win) {
    f.app.act(Act::Start(STARTS.len() - 1), Lang::Id);
    f.app.act(Act::Go(0), Lang::Id);
    f.app.act(Act::Tool(Tool::Rect), Lang::Id);
    f.render();
    pull(f, (200.0, 200.0), (500.0, 400.0));
}

pub fn run() -> i32 {
    let mut t = Checks::new::<EffectCraft>(23);
    let t0 = bz_win::now_ms();
    let l = Lang::Id;
    let mut f = Win::new(1180, 700, l, true);
    f.render();

    let c = f.app.st.comp().map(|c| (c.layers.len(), c.layers.iter().map(|l| l.effects().map_or(0, |e| e.groups().count())).sum::<usize>(), c.duration.seconds()));
    t.check("Example: Rain City", c.is_some_and(|c| c.0 == 9 && c.1 >= 4 && c.2 == 8.0), &format!("layers, effects, seconds: {c:?}"));

    seek(&mut f, 0.0);
    let a = small(&mut f);
    seek(&mut f, 4.0);
    let b = small(&mut f);
    seek(&mut f, 0.0);
    f.app.st.s.layer_cache.set_budget(0);
    f.app.st.s.layer_cache.set_budget(160 << 20);
    let again = small(&mut f);
    t.check("Frames differ, the same frame does not", apart(&a, &b) > 1.0 && a == again, &format!("0 s and 4 s are {:.1} apart", apart(&a, &b)));

    // frames come from the other thread while the window stays free
    f.app.act(Act::Go(30), l);
    let start = bz_win::now_ms();
    f.render();
    let gave_back = bz_win::now_ms() - start;
    let was_waiting = f.app.busy();
    while f.app.busy() && bz_win::now_ms() < start + 60_000 {
        f.app.tick();
        bz_win::sleep_ms(5);
    }
    f.render();
    t.check("A thread draws, the window goes on", was_waiting && f.app.st.ready().any(|n| n == 30), &format!("window painted in {gave_back} ms, the frame took {} ms", f.app.st.ms));

    // playback follows the clock and starts over at the end of the work area
    let _ = f.app.st.run("comp.workArea", json!({"start": 1.0, "end": 2.0}));
    seek(&mut f, 1.75);
    f.app.act(Act::Play, l);
    let start = bz_win::now_ms();
    let mut seen = Vec::new();
    while bz_win::now_ms() < start + 700 {
        f.app.tick();
        seen.push(f.app.st.frame());
        f.render();
        bz_win::sleep_ms(4);
    }
    f.app.act(Act::Play, l);
    let ok = seen.iter().any(|x| *x > 42) && seen.last().is_some_and(|x| (30..=42).contains(x)) && seen.iter().all(|x| (24..48).contains(x));
    t.check("Playback in time, over and over", ok && !f.app.st.playing(), &format!("frame {:?} to {:?} in 0.7 s, {} frames ready", seen.first(), seen.last(), f.app.st.ready().count()));

    // draw with the mouse
    one(&mut f);
    f.app.act(Act::Tool(Tool::Oval), l);
    pull(&mut f, (700.0, 200.0), (900.0, 400.0));
    f.app.act(Act::Tool(Tool::Star), l);
    pull(&mut f, (1000.0, 200.0), (1200.0, 400.0));
    f.app.act(Act::Tool(Tool::Pen), l);
    for p in [(300.0, 500.0), (600.0, 640.0), (200.0, 660.0), (300.0, 500.0)] {
        let q = at(&f, p.0, p.1);
        f.click(q.0, q.1, 0);
        f.released();
    }
    let (w, h, px) = f.app.st.now(0.25);
    let dot = |x: usize, y: usize| px.get((y / 4 * w + x / 4) * 4..).map_or([0; 3], |p| [p[0], p[1], p[2]]);
    let (r, o, s, p, none) = (dot(350, 300), dot(800, 300), dot(1100, 300), dot(360, 620), dot(620, 300));
    let ok = count(&f) == 4 && r == [40, 160, 220] && o == [250, 196, 34] && s == [240, 128, 48] && p == [40, 160, 220] && none == [16, 19, 28];
    t.check("Rectangle, ellipse, star and pen", ok, &format!("{} layers in {w}x{h}: {r:?} {o:?} {s:?} {p:?} {none:?}", count(&f)));

    // move, one step to undo
    one(&mut f);
    let p0 = number(&f, "position");
    pull(&mut f, (350.0, 300.0), (450.0, 340.0));
    let p1 = number(&f, "position");
    f.key(b'z' as u32);
    let p2 = number(&f, "position");
    let ok = p0.len() > 1 && (p1[0] - p0[0] - 100.0).abs() < 4.0 && (p1[1] - p0[1] - 40.0).abs() < 4.0 && p2 == p0;
    t.check("Move with the mouse, one undo step", ok, &format!("{p0:?} -> {p1:?}, undo {p2:?}"));

    // the handles of the frame
    f.render();
    let q = f.app.st.current().and_then(|l| f.app.st.corners(l)).unwrap_or_default();
    let mid = f.app.st.current().and_then(|l| f.app.st.anchor(l)).unwrap_or_default();
    pull(&mut f, q[2], (mid.0 + (q[2].0 - mid.0) * 1.5, mid.1 + (q[2].1 - mid.1) * 1.5));
    let grown = number(&f, "scale");
    let q = f.app.st.current().and_then(|l| f.app.st.corners(l)).unwrap_or_default();
    let top = at(&f, (q[0].0 + q[1].0) / 2.0, q[0].1);
    let c = at(&f, mid.0, mid.1);
    let from = (top.0, top.1 - 20);
    let r = c.1 - from.1;
    haul(&mut f, from, (c.0 + r, c.1));
    let turned = number(&f, "rotation");
    let ok = grown.first().is_some_and(|g| (g - 150.0).abs() < 4.0) && turned.first().is_some_and(|a| (a - 90.0).abs() < 4.0);
    t.check("Scale and rotate with the handles", ok, &format!("scale {grown:?}, rotation {turned:?}"));

    // keyframes: the stopwatch, a second value, easing
    one(&mut f);
    let id = uid(&f, "position");
    let x0 = number(&f, "position")[0];
    f.app.act(Act::Key(id), l);
    seek(&mut f, 2.0);
    f.app.slide(&format!("p.{id}.0"), x0 + 600.0, true);
    let x = |f: &mut Win, s: f64| {
        seek(f, s);
        number(f, "position")[0] - x0
    };
    let (half, end, quarter) = (x(&mut f, 1.0), x(&mut f, 2.0), x(&mut f, 0.5));
    f.app.act(Act::Ease, l);
    let slow = x(&mut f, 0.5);
    let ok = (half - 300.0).abs() < 1.0 && (end - 600.0).abs() < 1.0 && (quarter - 150.0).abs() < 1.0 && slow < 130.0;
    t.check("Keyframes and easing", ok, &format!("at 0.5, 1 and 2 s: {quarter:.0}, {half:.0}, {end:.0}; eased 0.5 s: {slow:.0}"));

    // the timeline: a keyframe, the bar and its end, the playhead
    let _ = f.app.st.run("keys.deselectAll", json!({}));
    f.render();
    let bars = f.app.bars;
    let line = |f: &Win, n: i32, s: f64| (bars.x + (s / f.app.st.comp().map_or(1.0, |c| c.duration.seconds()) * f64::from(bars.w)) as i32, bars.y + 18 * n + 8);
    let (from, to) = (line(&f, 1, 2.0), line(&f, 1, 3.0));
    haul(&mut f, from, to);
    let keys: Vec<f64> = current(&f, |l| l.transform().and_then(|t| t.get("position")).map(|p| p.keys.iter().map(|k| k.time.seconds()).collect())).flatten().unwrap_or_default();
    let (from, to) = (line(&f, 0, 6.0), line(&f, 0, 4.0));
    haul(&mut f, (from.0 - 1, from.1), to);
    let trimmed = current(&f, |l| (l.in_point.seconds(), l.out_point.seconds())).unwrap_or_default();
    let (from, to) = (line(&f, 0, 1.5), line(&f, 0, 2.5));
    haul(&mut f, from, to);
    let moved = current(&f, |l| (l.in_point.seconds(), l.out_point.seconds())).unwrap_or_default();
    let ruler = (line(&f, 0, 3.0).0, bars.y - 12);
    let there = (line(&f, 0, 4.5).0, bars.y - 12);
    haul(&mut f, ruler, there);
    let now = f.app.st.s.time().seconds();
    let near = |a: f64, b: f64| (a - b).abs() < 0.09;
    let ok = keys.len() == 2 && near(keys[1], 3.0) && near(trimmed.1, 4.0) && near(moved.0, 1.0) && near(moved.1, 5.0) && near(now, 4.5);
    t.check("Timeline: keyframe, trim, move, playhead", ok, &format!("keys {keys:.2?}, trimmed {trimmed:.2?}, moved {moved:.2?}, playhead {now:.2} s"));

    // text
    f.app.act(Act::Start(STARTS.len() - 1), l);
    f.app.act(Act::Tool(Tool::Text), l);
    f.render();
    let p = at(&f, 640.0, 360.0);
    f.click(p.0, p.1, 0);
    f.released();
    for c in "Quiz zoo".bytes() {
        f.key(u32::from(c));
    }
    let text = |f: &Win| current(f, |l| l.props.prop("text/sourceText").and_then(|p| p.value.as_text().map(|d| (d.text.clone(), d.size)))).flatten().unwrap_or_default();
    f.app.slide("text.size", 150.0, true);
    let typed = text(&f);
    f.key(27);
    seek(&mut f, 0.3);
    let plain = small(&mut f);
    let mut done = 0;
    for p in TEXTS {
        f.app.act(Act::TextPreset(p.0), l);
        done += usize::from(apart(&plain, &small(&mut f)) > 0.05);
        f.key(b'z' as u32);
    }
    let same = small(&mut f) == plain;
    t.check("Typing, size and text animations", typed == ("Quiz zoo".into(), 150.0) && done == TEXTS.len() && same, &format!("{typed:?}, {done} of {} animations change the picture", TEXTS.len()));

    // every effect of the short list changes a picture
    let _ = f.app.st.start("rain");
    let ids = f.app.st.comp().map(|c| c.layers.iter().map(|l| (l.name.clone(), l.id)).collect::<Vec<_>>()).unwrap_or_default();
    let by = |n: &str| ids.iter().find(|x| x.0 == n).map_or(LayerId(0), |x| x.1);
    seek(&mut f, 3.0);
    let plain = small(&mut f);
    let (mut fine, mut dull) = (0, Vec::new());
    for e in POPULAR {
        f.app.st.pick(&[by("Payung")]);
        let said = f.app.act(Act::Fx(e.0), l);
        let d = apart(&plain, &small(&mut f));
        if said == e.1 && d > 0.0 {
            fine += 1;
        } else {
            dull.push(e.0);
        }
        f.key(b'z' as u32);
    }
    t.check("Effects on a layer", fine >= POPULAR.len() - 6, &format!("{fine} of {} change it at once; {dull:?} need other settings", POPULAR.len()));

    // settings of an effect, its order and its switch
    f.app.st.pick(&[by("Bukit")]);
    f.app.act(Act::Fx("ec.blur.gaussian"), l);
    f.app.act(Act::Fx("ec.generate.fill"), l);
    f.app.section = Section::Effects;
    f.render();
    let blur = current(&f, |l| l.effects().and_then(|e| e.groups().next()).map(|g| (g.uid, g.prop("blurriness").map_or(0, |p| p.uid)))).flatten().unwrap_or_default();
    let sharp = small(&mut f);
    f.app.slide(&format!("p.{}.0", blur.1), 60.0, true);
    let soft = small(&mut f);
    f.app.act(Act::FxEye(blur.0), l);
    let off = small(&mut f);
    f.app.act(Act::FxEye(blur.0), l);
    let second = current(&f, |l| l.effects().and_then(|e| e.groups().nth(1)).map(|g| g.uid)).flatten().unwrap_or_default();
    f.app.act(Act::FxUp(second), l);
    let first = current(&f, |l| l.effects().and_then(|e| e.groups().next()).map(|g| g.uid)).flatten().unwrap_or_default();
    f.app.act(Act::FxDelete(first), l);
    let left = current(&f, |l| l.effects().map_or(0, |e| e.groups().count())).unwrap_or(0);
    let ok = apart(&sharp, &soft) > 0.2 && off == sharp && second == first && left == 1;
    t.check("Effect settings, switch, order, remove", ok, &format!("blur changes {:.2}, {left} effect left", apart(&sharp, &soft)));

    // ready animations
    let mut bad = Vec::new();
    for (p, back) in MOVES.iter().chain(&CUTS).map(|p| (p, false)).chain(BACKS.iter().map(|p| (p, true))) {
        f.app.st.pick(&[by("Payung")]);
        let said = f.app.act(if back { Act::Back(p.0) } else { Act::Preset(p.0) }, l);
        if !said.is_empty() {
            bad.push(format!("{}: {said}", p.0));
        } else if back && apart(&small(&mut f), &plain) == 0.0 && p.0.is_empty() {
            bad.push(p.0.into());
        }
        while f.app.st.s.history.undo.len() > 4 {
            f.key(b'z' as u32);
        }
    }
    t.check("Motion, transitions, backgrounds", bad.is_empty(), &format!("{} presets, not working: {bad:?}", MOVES.len() + CUTS.len() + BACKS.len()));

    // blending, 3D, parent, matte, mask
    one(&mut f);
    let below = f.app.st.picked()[0];
    f.app.act(Act::Tool(Tool::Oval), l);
    pull(&mut f, (300.0, 250.0), (700.0, 550.0));
    let above = f.app.st.picked()[0];
    let plain = small(&mut f);
    let mut modes = 0;
    for b in BLENDS.iter().skip(1) {
        let said = f.app.act(Act::Blend(b.0), l);
        modes += usize::from(said.is_empty() && f.app.st.layer(above).is_some_and(|x| x.blend_mode.label() == b.0));
    }
    let blended = apart(&plain, &small(&mut f));
    f.app.act(Act::Blend("Normal"), l);
    f.app.act(Act::Switch("threeD"), l);
    let deep = current(&f, Layer::is_3d) == Some(true);
    f.app.act(Act::Switch("threeD"), l);
    f.app.st.pick(&[below]);
    f.app.act(Act::Parent, l);
    let child = f.app.st.layer(below).and_then(|x| x.parent) == Some(above);
    f.app.act(Act::Parent, l);
    f.app.act(Act::Matte("alpha"), l);
    let matte = apart(&plain, &small(&mut f));
    f.app.act(Act::Matte("none"), l);
    f.app.act(Act::Tool(Tool::Mask), l);
    f.render();
    pull(&mut f, (220.0, 220.0), (320.0, 380.0));
    let mask = apart(&plain, &small(&mut f));
    let ok = modes == BLENDS.len() - 1 && blended > 0.1 && deep && child && matte > 0.5 && mask > 0.5;
    t.check("Blending, 3D, parent, matte, mask", ok, &format!("{modes} modes ({blended:.1}), 3D {deep}, parent {child}, matte {matte:.1}, mask {mask:.1}"));

    // layers of every kind and what is done with them
    f.app.act(Act::Start(STARTS.len() - 1), l);
    for k in ["text", "solid", "null", "adjust", "camera", "light"] {
        f.app.act(Act::New(k), l);
    }
    let kinds = f.app.st.comp().is_some_and(|c| {
        let has = |t: fn(&LayerSource) -> bool| c.layers.iter().any(|x| t(&x.source));
        has(|s| matches!(s, LayerSource::Text)) && has(|s| matches!(s, LayerSource::Null)) && has(|s| matches!(s, LayerSource::Camera)) && has(|s| matches!(s, LayerSource::Light { .. })) && c.layers.iter().any(|x| x.switches.adjustment)
    });
    let six = count(&f);
    one(&mut f);
    seek(&mut f, 2.0);
    f.app.act(Act::Split, l);
    let two = count(&f);
    let parts = f.app.st.comp().map(|c| c.layers.iter().map(|x| (x.in_point.seconds(), x.out_point.seconds())).collect::<Vec<_>>()).unwrap_or_default();
    f.app.act(Act::Duplicate, l);
    let three = count(&f);
    f.app.act(Act::Precompose, l);
    let nested = f.app.st.comp().is_some_and(|c| c.layers.iter().any(|x| matches!(x.source, LayerSource::Comp { .. })));
    f.app.act(Act::Delete, l);
    let ok = kinds && six == 6 && two == 2 && three == 3 && nested && count(&f) == 2;
    t.check("New layers, split, duplicate, precompose", ok, &format!("{six} kinds, split into {parts:.1?}, {three} after duplicating, precomposed {nested}, {} left", count(&f)));

    // every start
    let mut flat = Vec::new();
    for s in STARTS.iter().take(STARTS.len() - 1) {
        let r = f.app.st.start(s.0);
        let px = small(&mut f);
        let mixed = px.chunks_exact(4).any(|p| p[..3] != px[..3]);
        if r.is_err() || !mixed {
            flat.push(format!("{} {r:?}", s.0));
        }
    }
    t.check("Templates", flat.is_empty(), &format!("{} projects, not working: {flat:?}", STARTS.len() - 1));

    let all = effectcraft_engine::effects::all();
    let lost: Vec<_> = all.iter().map(|e| e.category).filter(|c| !CATEGORIES.iter().any(|k| k.0 == *c)).collect();
    t.check("Library of effects", all.len() > 250 && lost.is_empty(), &format!("{} effects in {} groups, without a place: {lost:?}", all.len(), CATEGORIES.len()));

    // files: the project comes back as it was
    let _ = f.app.st.start("rain");
    seek(&mut f, 3.0);
    let before = small(&mut f);
    let saved = f.app.st.export("ecproj");
    let png = f.app.st.export("png");
    let path = scratch("ECTEST.ECPROJ");
    let opened = saved.clone().and_then(|b| std::fs::write(&path, b).map_err(|e| e.to_string())).and_then(|_| {
        f.app.st.start("empty")?;
        f.app.st.open(&path)
    });
    seek(&mut f, 3.0);
    let after = small(&mut f);
    let _ = std::fs::remove_file(&path);
    t.check("Save and open a project, PNG", opened.is_ok() && before == after && png.is_ok(), &format!("project {}, PNG {}, opening {opened:?}", size(&saved), size(&png)));

    one(&mut f);
    let lottie = f.app.st.export("json");
    let path = scratch("ECTEST.JSON");
    let back = lottie.clone().and_then(|b| std::fs::write(&path, b).map_err(|e| e.to_string())).and_then(|_| f.app.st.open(&path));
    f.app.act(Act::Go(0), l);
    let px = small(&mut f);
    let _ = std::fs::remove_file(&path);
    let blue = px.chunks_exact(4).filter(|p| p[2] > 180 && p[0] < 90).count();
    t.check("Lottie there and back", back.is_ok() && blue > 100, &format!("{}, {} layers, {blue} blue points", size(&lottie), count(&f)));

    // a film in the background, while the window goes on
    let _ = f.app.st.start("title-card");
    let _ = f.app.st.run("comp.workArea", json!({"start": 1.0, "end": 1.5}));
    let film = f.app.st.film("mp4", 0.25, None);
    let (mut painted, start) = (0, bz_win::now_ms());
    let mut made = Err("not started".to_string());
    if let Ok(film) = film {
        loop {
            if let Some(r) = film.finished() {
                made = r;
                break;
            }
            f.render();
            painted += 1;
            bz_win::sleep_ms(10);
        }
    }
    let took = bz_win::now_ms() - start;
    let path = scratch("ECTEST.MP4");
    let seen = made.clone().and_then(|b| std::fs::write(&path, b).map_err(|e| e.to_string())).and_then(|_| {
        f.app.st.start("empty")?;
        f.app.st.open(&path)
    });
    f.app.act(Act::Go(4), l);
    let px = small(&mut f);
    let mixed = px.chunks_exact(4).any(|p| p[..3] != px[..3]);
    let long = current(&f, |l| l.out_point.seconds() - l.in_point.seconds()).unwrap_or(0.0);
    let _ = std::fs::remove_file(&path);
    t.check("MP4 in the background, and as a layer", seen.is_ok() && mixed && painted > 1 && (long - 0.5).abs() < 0.1, &format!("{} in {took} ms, window painted {painted} times; back as a layer of {long:.2} s {seen:?}", size(&made)));

    let _ = f.app.st.start("title-card");
    let _ = f.app.st.run("comp.workArea", json!({"start": 1.0, "end": 1.3}));
    let gif = f.app.st.film("gif", 0.12, Some(12.0)).and_then(crate::studio::Film::wait);
    let webm = f.app.st.film("webm", 0.12, None).and_then(crate::studio::Film::wait);
    let _ = f.app.st.run("comp.workArea", json!({"start": 0.0, "end": 5.0}));
    let stopped = f.app.st.film("mp4", 1.0, None).and_then(|f| {
        f.cancel();
        f.wait()
    });
    let ok = gif.as_ref().is_ok_and(|b| b.starts_with(b"GIF89a")) && webm.as_ref().is_ok_and(|b| b.starts_with(&[0x1a, 0x45, 0xdf, 0xa3])) && stopped.is_err();
    t.check("GIF, WebM, and stopping an export", ok, &format!("GIF {}, WebM {}, stopped: {}", size(&gif), size(&webm), stopped.is_err()));

    // sound: a tone as a layer, mixed and exported
    let mut wav = Vec::new();
    let n = 48_000u32;
    for part in [&b"RIFF"[..], &(36 + n * 2).to_le_bytes(), b"WAVEfmt ", &16u32.to_le_bytes(), &1u16.to_le_bytes(), &1u16.to_le_bytes(), &n.to_le_bytes(), &(n * 2).to_le_bytes(), &2u16.to_le_bytes(), &16u16.to_le_bytes(), b"data", &(n * 2).to_le_bytes()] {
        wav.extend_from_slice(part);
    }
    for i in 0..n {
        wav.extend_from_slice(&(((f64::from(i) * 440.0 * std::f64::consts::TAU / f64::from(n)).sin() * 12_000.0) as i16).to_le_bytes());
    }
    let path = scratch("ECTONE.WAV");
    let _ = f.app.st.start("empty");
    let put = std::fs::write(&path, &wav).map_err(|e| e.to_string()).and_then(|_| f.app.st.open(&path));
    let out = f.app.st.film("wav", 0.1, None).and_then(crate::studio::Film::wait);
    let _ = std::fs::remove_file(&path);
    let loud = out.as_ref().map_or(0, |b| b[44.min(b.len())..].chunks_exact(2).take(40_000).map(|s| i16::from_le_bytes([s[0], s[1]]).unsigned_abs()).max().unwrap_or(0));
    t.check("Sound as a layer, WAV", put.is_ok() && loud > 6000, &format!("{}, loudest {loud}, {put:?}", size(&out)));

    t.screens::<EffectCraft>();
    println!("  (all in {} ms)", bz_win::now_ms() - t0);
    t.finish()
}
