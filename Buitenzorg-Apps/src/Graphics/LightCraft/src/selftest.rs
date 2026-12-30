use craft_bz_app::test::size;
use craft_bz_app::tools::{apart, decode_image, tone};
use craft_bz_app::{Checks, Craft, Frame, Lang, bz_win};
use lightcraft_develop::{Spot, WbMode, controls};
use lightcraft_geom::Point;
use lightcraft_pipeline::{OutputDepth, SourceInfo};
use lightcraft_raster::resample::{Filter, resize};

use crate::photo::{Photo, as_dng, pixels};
use crate::ui::{Act, LightCraft, Section, Tool};

/// The photo, small enough for a slow machine.
fn small(p: &Photo) -> Photo {
    Photo::from_linear(&p.name, resize(&p.src, 360, 240, Filter::Mitchell), SourceInfo::default())
}

fn look(p: &Photo) -> Vec<u8> {
    pixels(&p.full(OutputDepth::U8))
}

/// Mean of a channel over the rows from `a` to `b` (0 to 1).
fn rows(px: &[u8], w: usize, a: f64, b: f64, ch: usize) -> f64 {
    let h = px.len() / 4 / w;
    let part = &px[(h as f64 * a) as usize * w * 4..(h as f64 * b) as usize * w * 4];
    part.chunks_exact(4).map(|p| p[ch] as f64).sum::<f64>() / (part.len() / 4).max(1) as f64
}

pub fn run() -> i32 {
    let mut t = Checks::new::<LightCraft>(17);
    let mut f = Frame::<LightCraft>::new(1080, 640, Lang::Id, true);

    let sizes: Vec<_> = f.app.photos.iter().map(Photo::size).collect();
    t.check("Library: three JPEG photos", sizes == [(1440, 960), (1200, 800), (800, 1200)], &format!("{sizes:?}"));

    let photo = small(&f.app.photos[0]);
    let plain = look(&photo);
    let source: Vec<u8> = photo.src.to_srgb8().data.as_flattened().to_vec();
    let direct = apart(&plain, &source);
    // the working space is Rec.2020, so its raw numbers are not the picture; the JPEG is
    let (jw, jh, jpeg) = decode_image(include_bytes!("../assets/sawah.jpg")).unwrap_or_default();
    let near: f64 = (0..240 * 360).map(|i| (i % 360, i / 360)).map(|(x, y)| {
        let j = ((y * jh / 240 + 1) * jw + x * jw / 360 + 1) * 4;
        plain[(y * 360 + x) * 4 + 1].abs_diff(jpeg[j + 1]) as f64
    }).sum::<f64>() / (240.0 * 360.0);
    t.check("Neutral settings keep the photo", near < 6.0, &format!("mean difference {near:.2} of 255 (raw working space {direct:.2})"));

    let with = |f: &dyn Fn(&mut Photo)| {
        let mut p = small(&photo);
        f(&mut p);
        look(&p)
    };
    let set = |p: &mut Photo, id: &str, v: f64| controls::set(&mut p.s, id, v);
    let (base, chroma) = tone(&plain);
    let bright = tone(&with(&|p| assert!(set(p, "light.exposure", 1.0)))).0;
    let dark = tone(&with(&|p| assert!(set(p, "light.exposure", -1.0)))).0;
    t.check("Exposure in stops", dark < base * 0.75 && bright > base * 1.25, &format!("mean {dark:.1} / {base:.1} / {bright:.1} at -1 / 0 / +1 EV"));

    let warm = with(&|p| {
        p.s.wb.mode = WbMode::Custom;
        set(p, "wb.temp", 8500.0);
    });
    let red_blue = |px: &[u8]| rows(px, 360, 0.0, 1.0, 0) / rows(px, 360, 0.0, 1.0, 2).max(1.0);
    t.check("White balance", red_blue(&warm) > red_blue(&plain) * 1.08, &format!("red / blue {:.3} -> {:.3}", red_blue(&plain), red_blue(&warm)));

    // a photo that was taken two stops too dark
    let mut dim = photo.src.as_ref().clone();
    dim.map_in_place(|p| p.map(|v| v * 0.25));
    let mut auto = Photo::from_linear("dim", dim, SourceInfo::default());
    let was = tone(&look(&auto)).0;
    auto.auto();
    let now = tone(&look(&auto)).0;
    let ok = auto.s.light.exposure > 0.8 && now > was * 1.15;
    t.check("Automatic settings rescue a dark photo", ok, &format!("{:+.2} EV, shadows {:+.0}, mean {was:.1} -> {now:.1} (photo {base:.1})", auto.s.light.exposure, auto.s.light.shadows));

    let green = with(&|p| {
        for b in ["yellow", "green"] {
            set(p, &format!("mixer.{b}.sat"), -100.0);
        }
    });
    let (sky, field) = (|px: &[u8]| rows(px, 360, 0.02, 0.2, 2) - rows(px, 360, 0.02, 0.2, 0), |px: &[u8]| rows(px, 360, 0.7, 1.0, 1) - rows(px, 360, 0.7, 1.0, 2));
    let ok = field(&green) < field(&plain) * 0.55 && (sky(&green) - sky(&plain)).abs() < 4.0;
    t.check("HSL mixer: only the greens", ok, &format!("field {:.1} -> {:.1}, sky {:.1} -> {:.1}", field(&plain), field(&green), sky(&plain), sky(&green)));

    let mut gray = small(&photo);
    gray.auto_gray();
    let g = tone(&look(&gray));
    t.check("Black and white", g.1 < 0.5 && g.0 > 5.0, &format!("color {chroma:.1} -> {:.2}, mean {:.1}", g.1, g.0));

    // the rest goes through the window
    f.app.photos[0] = small(&photo);
    f.app.act(Act::Photo(0), Lang::Id);
    f.app.section = Section::Curve;
    f.render();
    let before = f.framebuffer.clone();
    let done = f.pad_area("curve").is_some_and(|r| {
        f.click(r.x + r.w / 2, r.y + r.h / 2, 0);
        f.dragged(r.x + r.w / 2, r.y + r.h / 4, 0);
        f.released();
        f.render();
        true
    });
    let pts = f.app.photo().s.curve.master.len();
    let moved = apart(&before, &f.framebuffer);
    t.check("Tone curve with the mouse", done && pts == 3 && moved > 3.0, &format!("{pts} points, picture changed by {moved:.1}"));
    f.app.act(Act::Reset, Lang::Id);

    f.app.section = Section::Light;
    f.render();
    if let Some(r) = f.slider("light.exposure") {
        f.click(r.x + r.w * 3 / 4, r.y + 2, 0);
        f.released();
    }
    let e = f.app.photo().s.light.exposure;
    f.key(b'z' as u32);
    let u = f.app.photo().s.light.exposure;
    f.key(b'y' as u32);
    t.check("Slider with the mouse, undo & redo", (e - 2.5).abs() < 0.2 && u == 0.0 && f.app.photo().s.light.exposure == e, &format!("{e:+.2} EV, undo {u:+.2}, redo {:+.2}", f.app.photo().s.light.exposure));
    f.app.act(Act::Reset, Lang::Id);

    f.app.act(Act::Preset(2), Lang::Id);
    let full = look(f.app.photo());
    f.app.slide("preset.amount", 0.0, true);
    f.app.settled();
    let none = look(f.app.photo()) == plain;
    t.check("41 presets with a strength", crate::presets::ALL.len() == 41 && apart(&full, &plain) > 2.0 && none, &format!("Teal & Orange changes {:.1}; at 0 %: {}", apart(&full, &plain), if none { "as before" } else { "not as before" }));
    f.app.act(Act::Reset, Lang::Id);

    // a gradient from the top to the middle of the photo
    f.app.act(Act::Tool(Tool::Linear), Lang::Id);
    f.render();
    let page = f.app.view.page_rect();
    let x = page.x + page.w / 2;
    f.click(x, page.y + 4, 0);
    f.dragged(x, page.y + page.h / 2, 0);
    f.released();
    if let Some(m) = f.app.mask.and_then(|id| f.app.photo_mut().mask(id)) {
        m.adjust.exposure = -2.0;
    }
    let m = look(f.app.photo());
    let (top, low) = (rows(&m, 360, 0.0, 0.1, 1) / rows(&plain, 360, 0.0, 0.1, 1), rows(&m, 360, 0.7, 1.0, 1) / rows(&plain, 360, 0.7, 1.0, 1));
    t.check("Gradient mask with the mouse", top < 0.65 && (low - 1.0).abs() < 0.02, &format!("sky x{top:.2}, field x{low:.2}"));

    f.app.act(Act::Tool(Tool::Brush), Lang::Id);
    f.render();
    let y = page.y + page.h * 3 / 4;
    f.click(page.x + page.w / 4, y, 0);
    f.dragged(page.x + page.w / 2, y, 0);
    f.dragged(page.x + page.w * 3 / 4, y, 0);
    f.released();
    let b = look(f.app.photo());
    let (inside, below) = (rows(&b, 360, 0.72, 0.78, 1) - rows(&m, 360, 0.72, 0.78, 1), rows(&b, 360, 0.95, 1.0, 1) - rows(&m, 360, 0.95, 1.0, 1));
    t.check("Brush mask with the mouse", inside > 5.0 && below.abs() < 1.0, &format!("under the stroke {inside:+.1}, below it {below:+.1}"));
    f.app.act(Act::Reset, Lang::Id);

    f.app.act(Act::Aspect(Some((1, 1))), Lang::Id);
    let square = f.app.photo().full(OutputDepth::U8).image;
    f.app.act(Act::Aspect(None), Lang::Id);
    f.app.act(Act::Turn(true), Lang::Id);
    f.app.slide("crop.angle", 5.0, true);
    f.app.settled();
    let turned = f.app.photo().full(OutputDepth::U8).image;
    let ok = square.width == square.height && turned.height > turned.width && turned.height < 360;
    t.check("Crop, rotate, straighten", ok, &format!("1:1 {}x{}, turned and straightened {}x{}", square.width, square.height, turned.width, turned.height));
    f.app.act(Act::Reset, Lang::Id);

    f.app.photo_mut().edit(|s| s.spots.push(Spot { points: vec![Point::new(0.86, 0.56)], size: 0.05, ..Default::default() }));
    let healed = look(f.app.photo());
    let (mut near, mut far) = (0usize, 0usize);
    for (i, (a, b)) in healed.chunks_exact(4).zip(plain.chunks_exact(4)).enumerate() {
        if a[1].abs_diff(b[1]) > 6 {
            let (dx, dy) = ((i % 360) as f64 - 0.86 * 360.0, (i / 360) as f64 - 0.56 * 240.0);
            if (dx * dx + dy * dy).sqrt() < 26.0 { near += 1 } else { far += 1 }
        }
    }
    t.check("Remove a spot", near > 100 && far == 0, &format!("{near} pixels repaired around it, {far} elsewhere"));
    f.app.act(Act::Reset, Lang::Id);

    let raw = as_dng(&photo).and_then(|b| Photo::open("raw", &b).map(|p| (b.len(), p)));
    let (ok, detail) = match &raw {
        Ok((n, p)) => {
            let r = tone(&look(p));
            (p.info.raw && p.size() == (360, 240) && r.0 > 20.0 && r.1 > 3.0, format!("DNG of {n} bytes, {}x{}, {:.0} K, mean {:.1}, color {:.1}", p.size().0, p.size().1, p.info.as_shot_temp, r.0, r.1))
        }
        Err(e) => (false, e.clone()),
    };
    t.check("Camera raw: write & develop a DNG", ok, &detail);

    f.app.act(Act::Auto, Lang::Id);
    let files = ["jpg", "png", "tif", "json"].map(|e| f.app.photo().export(e));
    let again = files[1].as_ref().ok().and_then(|b| Photo::open("x", b).ok()).is_some_and(|p| p.size() == (360, 240));
    let deep = files[2].as_ref().is_ok_and(|b| Photo::open("x", b).is_ok_and(|p| p.size() == (360, 240)) && b.len() > 200_000);
    let ok = files.iter().all(Result::is_ok) && again && deep;
    t.check("Export JPEG, PNG, TIFF 16 bit, settings", ok, &files.iter().map(size).collect::<Vec<_>>().join(", "));

    let t0 = bz_win::now_ms();
    t.screens::<LightCraft>();
    println!("  (screens in {} ms)", bz_win::now_ms() - t0);
    t.finish()
}
