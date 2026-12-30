use anicraft_doc::{LayerKind, TweenKind};
use craft_bz_app::test::size;
use craft_bz_app::tools::{apart, decode_image};
use craft_bz_app::{Checks, Craft, Frame, Lang, bz_win};
use serde_json::json;

use crate::movie::{Movie, RATE};
use crate::ui::{Act, AniCraft, Section, Tool};

type Win = Frame<AniCraft>;

fn at(f: &Win, x: f64, y: f64) -> (i32, i32) {
    let p = f.app.view.to_screen(x, y);
    (p.0.round() as i32, p.1.round() as i32)
}

/// Press at `a`, move over the points in between and let go at `b`, in stage units.
fn pull(f: &mut Win, a: (f64, f64), b: (f64, f64)) {
    let p = at(f, a.0, a.1);
    f.click(p.0, p.1, 0);
    for k in 1..=4 {
        let t = f64::from(k) / 4.0;
        let q = at(f, a.0 + (b.0 - a.0) * t, a.1 + (b.1 - a.1) * t);
        f.dragged(q.0, q.1, 0);
    }
    f.released();
    f.render();
}

fn count(f: &Win) -> usize {
    f.app.movie.s.visible_elements().len()
}

/// The frame as a small picture.
fn frame(m: &mut Movie, n: u32) -> Vec<u8> {
    m.s.set_frame(n);
    let doc = &m.s.doc;
    anicraft_render::render_frame(doc, doc.scene_start(m.s.scene) + n, 0.2).map(|p| p.to_rgba8()).unwrap_or_default()
}

pub fn run() -> i32 {
    let mut t = Checks::new::<AniCraft>(18);
    let t0 = bz_win::now_ms();
    let mut f = Win::new(1080, 640, Lang::Id, true);
    f.render();

    let s = &f.app.movie.s;
    let names: Vec<_> = s.doc.timeline(0).layers.iter().map(|l| l.name.clone()).collect();
    let keys: usize = s.doc.timeline(0).layers.iter().map(|l| l.keyframes.len()).sum();
    t.check("Example: the kite", names.len() == 6 && keys >= 15 && s.frame_count() == 72, &format!("{} layers, {keys} keyframes, {} frames, {} symbols", names.len(), s.frame_count(), s.doc.library.len()));

    let m = &mut f.app.movie;
    let (a, b, again) = (frame(m, 0), frame(m, 30), frame(m, 0));
    t.check("Frames differ, the same frame does not", apart(&a, &b) > 1.0 && a == again, &format!("frame 1 and 31 are {:.1} apart", apart(&a, &b)));
    m.s.set_frame(0);

    // playback follows the clock and starts over at the end
    m.s.set_frame(60);
    m.play();
    let start = bz_win::now_ms();
    let mut seen = Vec::new();
    while bz_win::now_ms() < start + 900 {
        if m.follow() {
            seen.push(m.s.frame);
        }
        bz_win::sleep_ms(4);
    }
    m.stop();
    let around = seen.first().is_some_and(|x| *x > 60) && seen.last().is_some_and(|x| *x < 24);
    t.check("Playback in time, with loop", around && (17..=24).contains(&seen.len()), &format!("{} frames in 0.9 s, {:?} to {:?}", seen.len(), seen.first(), seen.last()));

    let pcm = m.mixed(RATE as usize * 2);
    let peak = pcm.iter().fold(0f32, |m, v| m.max(v.abs()));
    let part = |a: f64, b: f64| pcm[(a * f64::from(RATE)) as usize * 2..(b * f64::from(RATE)) as usize * 2].iter().map(|v| f64::from(v * v)).sum::<f64>();
    t.check("Sound on the timeline", m.has_sound() && peak > 0.1 && part(0.0, 0.1) > part(0.15, 0.25) * 1.2, &format!("peak {peak:.2}, a note starts every quarter second"));

    // an empty film: draw with the mouse
    f.app.act(Act::Start(0), Lang::Id);
    f.app.act(Act::Tool(Tool::Rect), Lang::Id);
    f.app.fill = Some(0xef4444);
    f.render();
    pull(&mut f, (200.0, 200.0), (500.0, 400.0));
    let one = count(&f);
    let px = anicraft_render::render_frame(&f.app.movie.s.doc, 0, 1.0).ok().and_then(|p| p.pixel(350, 300)).map(|p| (p[0], p[1], p[2]));
    t.check("Draw a rectangle with the mouse", one == 1 && px.is_some_and(|p| f64::from(p.0) > 0.9 && f64::from(p.1) < 0.35), &format!("{one} object, its middle is {px:?}"));

    f.app.act(Act::Tool(Tool::Oval), Lang::Id);
    pull(&mut f, (700.0, 200.0), (900.0, 400.0));
    f.app.act(Act::Tool(Tool::Star), Lang::Id);
    pull(&mut f, (1050.0, 300.0), (1130.0, 300.0));
    f.app.act(Act::Tool(Tool::Line), Lang::Id);
    pull(&mut f, (100.0, 600.0), (600.0, 640.0));
    f.app.act(Act::Tool(Tool::Pencil), Lang::Id);
    pull(&mut f, (700.0, 560.0), (1100.0, 640.0));
    f.app.act(Act::Tool(Tool::Brush), Lang::Id);
    pull(&mut f, (700.0, 640.0), (1100.0, 680.0));
    let six = count(&f);
    f.key(b'z' as u32);
    let five = count(&f);
    f.key(b'y' as u32);
    t.check("Oval, star, line, pencil, brush; undo", six == 6 && five == 5 && count(&f) == 6, &format!("{six} objects, undo {five}, redo {}", count(&f)));

    // select and move
    f.app.act(Act::Tool(Tool::Select), Lang::Id);
    f.render();
    pull(&mut f, (350.0, 300.0), (450.0, 340.0));
    let b1 = f.app.bounds().unwrap_or_default();
    f.key(b'z' as u32);
    f.render();
    let p = at(&f, 350.0, 300.0);
    f.click(p.0, p.1, 0);
    f.released();
    let b0 = f.app.bounds().unwrap_or_default();
    let ok = (b1[0] - b0[0] - 100.0).abs() < 4.0 && (b1[1] - b0[1] - 40.0).abs() < 4.0;
    t.check("Move with the mouse, one undo step", ok && f.app.section == Section::Object, &format!("moved by {:.0}, {:.0}", b1[0] - b0[0], b1[1] - b0[1]));

    // the corner handle, then the round one above the box
    pull(&mut f, (b0[2], b0[3]), (b0[2] + 75.0, b0[3] + 50.0));
    let big = f.app.bounds().unwrap_or_default();
    let grown = (big[2] - big[0]) / (b0[2] - b0[0]);
    let top = f.app.view.to_screen((big[0] + big[2]) / 2.0, big[1]);
    f.click(top.0 as i32, top.1 as i32 - 20, 0);
    let c = at(&f, (big[0] + big[2]) / 2.0, (big[1] + big[3]) / 2.0);
    let r = c.1 - (top.1 as i32 - 20);
    f.dragged(c.0 + r * 7 / 10, c.1 - r * 7 / 10, 0);
    f.dragged(c.0 + r, c.1, 0);
    f.released();
    let turned = f.app.bounds().unwrap_or_default();
    let ok = (grown - 1.5).abs() < 0.06 && ((turned[2] - turned[0]) / (big[3] - big[1]) - 1.0).abs() < 0.05;
    t.check("Scale and rotate with the handles", ok, &format!("x{grown:.2}, a quarter turn makes it {:.0} wide and {:.0} high", turned[2] - turned[0], turned[3] - turned[1]));

    // a film with one symbol: keyframe, tween, easing
    f.app.act(Act::Start(0), Lang::Id);
    f.app.act(Act::Tool(Tool::Oval), Lang::Id);
    f.render();
    pull(&mut f, (100.0, 300.0), (220.0, 420.0));
    f.app.act(Act::Tool(Tool::Select), Lang::Id);
    let p = at(&f, 160.0, 360.0);
    f.click(p.0, p.1, 0);
    f.released();
    let made = f.app.act(Act::Symbol, Lang::Id);
    f.app.movie.s.set_frame(24);
    let _ = f.app.act(Act::Key(false), Lang::Id);
    f.app.movie.s.set_frame(24);
    let layer = f.app.movie.s.layer.0;
    let _ = f.app.movie.run("edit.select_all", json!({ "layers": [layer] }));
    let _ = f.app.movie.run("element.translate", json!({"dx": 800, "dy": 0}));
    f.app.movie.s.set_frame(0);
    let said = f.app.act(Act::Tween("timeline.create_tween"), Lang::Id);
    f.app.act(Act::Ease(0), Lang::Id);
    let x = |f: &mut Win, n: u32| {
        f.app.movie.s.set_frame(n);
        let _ = f.app.movie.run("edit.select_all", json!({ "layers": [layer] }));
        f.app.bounds().unwrap_or_default()[0]
    };
    let (p0, p12, p24) = (x(&mut f, 0), x(&mut f, 12), x(&mut f, 24));
    let half = (p12 - p0) / (p24 - p0);
    t.check("Symbol, keyframe and classic tween", (p24 - p0 - 800.0).abs() < 1.0 && (half - 0.5).abs() < 0.02, &format!("{p0:.0} -> {p12:.0} -> {p24:.0} ({made}, {said})"));

    f.app.movie.s.set_frame(0);
    f.app.act(Act::Ease(2), Lang::Id);
    f.app.act(Act::Way(0), Lang::Id);
    let slow = (x(&mut f, 12) - p0) / (p24 - p0);
    f.app.movie.s.set_frame(0);
    f.app.act(Act::Ease(7), Lang::Id);
    f.app.act(Act::Way(1), Lang::Id);
    let over = (x(&mut f, 16) - p0) / (p24 - p0);
    t.check("Easing", (slow - 0.25).abs() < 0.02 && over > 1.02, &format!("Quad in is at {slow:.2} halfway, Back out overshoots to {over:.2}"));

    // drag the second keyframe on the timeline
    f.app.movie.s.selection.clear();
    f.app.movie.s.set_frame(0);
    f.render();
    let cell = |f: &Win, n: u32| (f.app.cells.x + ((f64::from(n) + 0.5) * f.app.cell) as i32, f.app.cells.y + 6);
    let (from, to) = (cell(&f, 24), cell(&f, 30));
    f.click(from.0, from.1, 0);
    f.dragged(to.0, to.1, 0);
    f.released();
    let starts: Vec<u32> = f.app.movie.s.active_layer().map(|l| l.keyframes.iter().map(|k| k.start).collect()).unwrap_or_default();
    t.check("Drag a keyframe on the timeline", starts.contains(&30) && !starts.contains(&24), &format!("keyframes at {starts:?}"));

    // shape tween: a square becomes a circle
    f.app.act(Act::Start(0), Lang::Id);
    let _ = f.app.movie.run("draw.rect", json!({"x": 100, "y": 100, "w": 200, "h": 200, "fill": "#ff0000"}));
    f.app.movie.s.set_frame(20);
    let _ = f.app.act(Act::Key(true), Lang::Id);
    let _ = f.app.movie.run("draw.ellipse", json!({"x": 700, "y": 300, "w": 200, "h": 200, "fill": "#0000ff"}));
    let there = f.app.movie.s.frame;
    f.app.movie.s.set_frame(0);
    f.app.act(Act::Ease(0), Lang::Id);
    let said = f.app.act(Act::Tween("timeline.create_shape_tween"), Lang::Id);
    let kind = f.app.movie.s.active_layer().and_then(|l| l.keyframe_at(0)).and_then(|k| k.tween.as_ref()).map(|t| t.kind);
    let mid = anicraft_render::render_frame(&f.app.movie.s.doc, there / 2, 1.0).ok().and_then(|p| p.pixel(500, 300)).map(|p| (f64::from(p[0]), f64::from(p[2])));
    let ok = kind == Some(TweenKind::Shape) && mid.is_some_and(|m| (0.2..0.8).contains(&m.0) && (0.2..0.8).contains(&m.1));
    t.check("Shape tween mixes form and color", ok, &format!("halfway the middle is {mid:?} ({said})"));

    // layers
    f.app.act(Act::Start(1), Lang::Id);
    let n0 = f.app.movie.s.doc.timeline(0).layers.len();
    f.app.act(Act::NewLayer, Lang::Id);
    let _ = f.app.movie.run("draw.ellipse", json!({"x": 440, "y": 160, "w": 400, "h": 400, "fill": "#000000"}));
    let id = f.app.movie.s.layer;
    let open = frame(&mut f.app.movie, 0);
    f.app.act(Act::Eye(id), Lang::Id);
    let hidden = frame(&mut f.app.movie, 0);
    f.app.act(Act::Eye(id), Lang::Id);
    f.app.act(Act::Mask, Lang::Id);
    let mask = f.app.movie.s.active_layer().is_some_and(|l| l.kind == LayerKind::Mask);
    let n1 = f.app.movie.s.doc.timeline(0).layers.len();
    f.app.act(Act::DropLayer, Lang::Id);
    let n2 = f.app.movie.s.doc.timeline(0).layers.len();
    t.check("Layers: new, hide, mask, delete", n1 == n0 + 1 && n2 == n0 && mask && apart(&open, &hidden) > 5.0, &format!("{n0} -> {n1} -> {n2}, hiding changes {:.1}", apart(&open, &hidden)));

    // onion skin and text
    f.app.movie.s.set_frame(20);
    f.render();
    let plain = f.framebuffer.clone();
    f.app.act(Act::Onion, Lang::Id);
    f.render();
    let ghosts = apart(&plain, &f.framebuffer);
    f.app.act(Act::Onion, Lang::Id);
    f.app.act(Act::Start(0), Lang::Id);
    f.app.act(Act::Tool(Tool::Text), Lang::Id);
    f.render();
    let p = at(&f, 200.0, 200.0);
    f.click(p.0, p.1, 0);
    f.released();
    for c in "Quiz zoo".bytes() {
        f.key(u32::from(c));
    }
    let text = f.app.picked().first().and_then(|e| if let anicraft_doc::ElementKind::Text(t) = &e.kind { Some(t.text.clone()) } else { None }).unwrap_or_default();
    t.check("Onion skin, typing text", ghosts > 0.1 && text == "Quiz zoo", &format!("ghosts change {ghosts:.2}, text \"{text}\""));

    f.app.act(Act::Start(2), Lang::Id);
    let _ = f.app.act(Act::Camera, Lang::Id);
    f.app.movie.s.set_frame(0);
    let wide = frame(&mut f.app.movie, 0);
    let said = f.app.movie.run("camera.set", json!({"zoom": 200, "x": 1040, "y": 150}));
    let near = frame(&mut f.app.movie, 0);
    let arm = f.app.movie.start("arm").is_ok() && f.app.movie.start("lip-sync").is_ok() && f.app.movie.start("storyboard").is_ok();
    t.check("Camera, templates", said.is_ok() && apart(&wide, &near) > 5.0 && arm, &format!("zooming in changes {:.1}", apart(&wide, &near)));

    f.app.act(Act::Start(1), Lang::Id);
    let files = ["anicraft", "json", "svg", "png", "html"].map(|e| (e, f.app.movie.export(e, 0.5)));
    let small = f.app.movie.export("sheet", 0.05);
    let _ = f.app.movie.run("timeline.goto", json!({"frame": 0}));
    let ok = files.iter().all(|x| x.1.as_ref().is_ok_and(|b| b.len() > 500)) && small.as_ref().is_ok_and(|b| decode_image(b).is_ok());
    t.check("Export project, Lottie, SVG, PNG, HTML, sprites", ok, &format!("{}, sprites {}", files.iter().map(|x| format!("{} {}", x.0, size(&x.1))).collect::<Vec<_>>().join(", "), size(&small)));

    let moving = ["gif", "webp"].map(|e| f.app.movie.export(e, 0.1));
    let again = files[0].1.clone().and_then(|b| f.app.movie.open("again.anicraft", b)).is_ok();
    let (n, frames) = (f.app.movie.s.doc.timeline(0).layers.len(), f.app.movie.s.frame_count());
    let lottie = files[1].1.clone().and_then(|b| f.app.movie.open("again.json", b));
    // the Lottie reader holds animated groups at their first frame, so the length is read from the file
    let long = files[1].1.as_ref().ok().and_then(|b| serde_json::from_slice::<serde_json::Value>(b).ok()).map(|j| (j["op"].as_f64(), j["layers"].as_array().map_or(0, Vec::len))).unwrap_or_default();
    let ok = moving.iter().all(Result::is_ok) && again && (n, frames) == (6, 72) && lottie.is_ok() && long.0 == Some(72.0) && f.app.movie.s.doc.timeline(0).layers.len() >= long.1;
    t.check("GIF and WebP; open project and Lottie again", ok, &format!("{}; project {n} layers, {frames} frames; Lottie {} layers, {:?} frames", moving.iter().map(size).collect::<Vec<_>>().join(", "), long.1, long.0.unwrap_or(0.0)));

    t.screens::<AniCraft>();
    println!("  (all in {} ms)", bz_win::now_ms() - t0);
    t.finish()
}
