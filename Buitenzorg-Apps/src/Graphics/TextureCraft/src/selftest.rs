//! Checks of the engine, the files and the interface: `--selftest`.

use craft_bz_app::test::{Checks, size};
use craft_bz_app::tools::{apart, decode_image, tone};
use craft_bz_app::{Craft, Frame, Lang, Rect};
use serde_json::json;
use texturecraft_core::Channel;
use texturecraft_geom::glam::Vec2;

use crate::studio::{self, Studio};
use crate::ui::{Act, Show, TextureCraft};
use crate::view;

const SIDE: u32 = 256;
const VIEW: Vec2 = Vec2::new(400.0, 300.0);

fn picture(st: &mut Studio) -> Vec<u8> {
    st.finish();
    st.draw(400, 300, true);
    st.view.rgb.clone()
}

fn fresh(id: &str) -> Studio {
    let mut st = Studio::new(studio::start(id, SIDE).expect("a project"));
    st.s.viewport = VIEW;
    st.s.camera.set_angles(0.6, 0.35);
    let _ = st.run("viewport.frame", json!({}));
    st
}

/// Colors in the middle of the picture.
fn middle(px: &[u8]) -> [u8; 3] {
    let i = (150 * 400 + 200) * 4;
    [px[i], px[i + 1], px[i + 2]]
}

fn stroke(st: &mut Studio) -> usize {
    let points: Vec<Vec2> = (0..30).map(|i| Vec2::new(150.0 + i as f32 * 3.4, 150.0)).collect();
    st.s.stroke_points(&points, VIEW).unwrap_or(0)
}

pub fn run() -> i32 {
    let mut c = Checks::new::<TextureCraft>(21);
    let e = |r: Result<serde_json::Value, String>| r.err().unwrap_or_default();

    // 1-3: models
    let mut st = fresh("sample");
    let first = picture(&mut st);
    let t = tone(&first);
    c.check("The sample project on the model", st.s.set_count() == 2 && t.1 > 20.0, &format!("{} triangles, 2 texture sets, contrast {:.0}", st.s.mesh.triangle_count(), t.1));
    let mut k = fresh("kendi");
    let maps = k.s.baked(0).map_or(0, |b| b.maps.len());
    let clay = picture(&mut k);
    c.check("A model of this port: the kendi, measured", maps >= 6 && k.s.set_count() == 2 && tone(&clay).1 > 5.0, &format!("{} triangles, {maps} mesh maps", k.s.mesh.triangle_count()));
    let from = (first.len(), k.view.passes);
    while !k.refine() {}
    c.check("The smooth picture", apart(&clay, &k.view.rgb) > 0.05 && apart(&clay, &k.view.rgb) < 8.0, &format!("{} passes, {:.2} apart, {} bytes", view::PASSES - from.1, apart(&clay, &k.view.rgb), from.0));

    // 4-6: materials and layers
    let r = k.run("material.apply", json!({"material": "copper_patina"}));
    let copper = picture(&mut k);
    let layers = k.s.doc.project.layers.len();
    c.check("A smart material", r.is_ok() && apart(&clay, &copper) > 3.0 && layers >= 4, &format!("{layers} layers, {:.1} apart {}", apart(&clay, &copper), e(r)));
    let r = k.run("layer.add.fill", json!({"color": "#2040c0", "roughness": 0.5}));
    let blue = picture(&mut k);
    let m = middle(&blue);
    c.check("A fill layer above it", r.is_ok() && m[2] > m[0] + 30, &format!("the middle is {m:?}"));
    let _ = k.run("layer.blend", json!({"channel": "all", "mode": "Multiply", "opacity": 0.6}));
    let half = picture(&mut k);
    let _ = k.run("layer.visible", json!({}));
    let hidden = picture(&mut k);
    c.check("Blending, opacity, visibility", apart(&half, &blue) > 1.0 && apart(&hidden, &copper) < 0.01, &format!("{:.1} from normal, hidden {:.2} from before", apart(&half, &blue), apart(&hidden, &copper)));

    // 7-9: masks
    let _ = k.run("layer.visible", json!({}));
    let _ = k.run("layer.blend", json!({"channel": "all", "mode": "Normal", "opacity": 1.0}));
    let r = k.run("mask.smart.apply", json!({"name": "dust_top"}));
    let worn = picture(&mut k);
    c.check("A smart mask finds the top", r.is_ok() && apart(&worn, &blue) > 1.0 && apart(&worn, &copper) > 0.1, &format!("{:.1} from the fill, {:.1} from the copper {}", apart(&worn, &blue), apart(&worn, &copper), e(r)));
    let _ = k.run("mask.remove", json!({}));
    let _ = k.run("mask.add.black", json!({}));
    let r = k.run("effect.add.generator", json!({"generator": "position"}));
    let high = picture(&mut k);
    c.check("A generator by height", r.is_ok() && apart(&high, &blue) > 1.0 && apart(&high, &copper) > 1.0, &format!("{:.1} / {:.1} {}", apart(&high, &blue), apart(&high, &copper), e(r)));
    let r = k.run("mask.invert", json!({}));
    let inv = picture(&mut k);
    c.check("The mask turned around", r.is_ok() && apart(&inv, &high) > 1.0, &format!("{:.1} apart", apart(&inv, &high)));

    // 10-14: painting
    let mut b = fresh("sphere");
    let _ = b.run("layer.add.paint", json!({}));
    let bare = picture(&mut b);
    let _ = b.run("tool.brush", json!({"size": 20, "hardness": 80}));
    let _ = b.run("tool.material", json!({"channel": "baseColor", "color": "#e02010"}));
    let n = stroke(&mut b);
    let red = picture(&mut b);
    let (m, some) = (middle(&red), b.shaded);
    c.check("A brush stroke on the model", n > 0 && m[0] > m[2].saturating_add(60), &format!("the middle is {m:?}, {some} pixels drawn again of 120000"));
    let back = b.s.undo().is_ok();
    let undone = picture(&mut b);
    let again = b.s.redo().is_ok();
    let redone = picture(&mut b);
    c.check("Undo and redo of the stroke", back && again && apart(&undone, &bare) < 0.01 && apart(&redone, &red) < 0.01, &format!("{:.3} and {:.3} apart", apart(&undone, &bare), apart(&redone, &red)));
    let _ = b.run("tool.select", json!({"tool": "eraser"}));
    stroke(&mut b);
    let gone = picture(&mut b);
    c.check("The eraser", apart(&gone, &red) > 0.5 && apart(&gone, &bare) < apart(&red, &bare) * 0.4, &format!("{:.2} left of {:.2}", apart(&gone, &bare), apart(&red, &bare)));
    let _ = b.run("tool.select", json!({"tool": "paint"}));
    let _ = b.run("tool.brush", json!({"symmetryOn": true, "symmetryX": true}));
    let r = b.s.begin_stroke_uv(Vec2::new(0.2, 0.5), 1.0);
    b.s.continue_stroke_uv(Vec2::new(0.3, 0.5), 1.0);
    let done = b.s.end_stroke().is_ok();
    b.finish();
    let texels = b.skins[0].texels().iter().filter(|t| t[0] > 150 && t[2] < 60).count();
    c.check("Painting on the flat texture", r.is_ok() && done && texels > 200, &format!("{texels} red texels"));
    let _ = b.run("tool.select", json!({"tool": "polygonFill"}));
    let _ = b.run("tool.fillMode", json!({"mode": "mesh"}));
    let _ = b.run("tool.material", json!({"channel": "baseColor", "color": "#10c040"}));
    let r = b.s.begin_stroke(Vec2::new(200.0, 150.0), VIEW, 1.0);
    let green = middle(&picture(&mut b));
    c.check("Filling the whole model", r.is_ok() && green[1] > green[0].saturating_add(40), &format!("the middle is {green:?}"));

    // 15: text on the model
    let r = b.run("resource.text", json!({"text": "BOGOR", "size": 96, "color": [1.0, 1.0, 1.0]}));
    let name = r.as_ref().ok().and_then(|v| v.get("resource").or_else(|| v.get("name")).or_else(|| v.get("image"))).cloned().unwrap_or_default();
    let before = picture(&mut b);
    let r = b.run("layer.add.decal", json!({"image": name, "x": 200, "y": 150, "viewport": [400, 300]}));
    let text = picture(&mut b);
    c.check("A text sticker", r.is_ok() && apart(&text, &before) > 0.2, &format!("{:.2} apart {}", apart(&text, &before), e(r)));

    // 16: light and views
    let _ = b.run("display.set", json!({"environment": "Night"}));
    let night = picture(&mut b);
    let _ = b.run("viewport.view", json!({"mode": "roughness"}));
    let gray = middle(&picture(&mut b));
    let _ = b.run("viewport.view", json!({"mode": "material"}));
    c.check("Another light; one channel alone", tone(&night).0 < tone(&text).0 && gray[0] == gray[2], &format!("brightness {:.0} to {:.0}, roughness {gray:?}", tone(&text).0, tone(&night).0));

    // 17-19: files
    let bytes = k.s.to_project_bytes();
    let same = bytes.as_ref().ok().and_then(|b| texturecraft_engine::Session::from_project_bytes(b).ok()).is_some_and(|s| s.doc.project.layers.len() == k.s.doc.project.layers.len());
    c.check("A project saved and opened", same, &size(&bytes.map_err(|e| e.to_string())));
    let maps = b.maps();
    let good = maps.as_ref().is_ok_and(|m| m.len() >= 5 && m.iter().all(|(_, b)| decode_image(b).is_ok_and(|i| i.0 == SIDE as usize)));
    let names = maps.as_ref().map(|m| m.iter().map(|x| x.0.rsplit('_').next().unwrap_or("")).collect::<Vec<_>>().join(", ")).unwrap_or_default();
    c.check("Maps for games as PNG", good, &names);
    let glb = k.s.mesh_glb_bytes().map_err(|e| e.to_string());
    let obj = k.s.mesh_obj_bytes().map_err(|e| e.to_string());
    let loaded = obj.as_ref().is_ok_and(|o| b.load_bytes("kendi.obj", o).is_ok());
    c.check("GLB out, OBJ out and in", glb.as_ref().is_ok_and(|g| g.starts_with(b"glTF")) && loaded && b.s.mesh.triangle_count() == k.s.mesh.triangle_count(), &format!("GLB {}, OBJ {}", size(&glb), size(&obj)));

    // 20-21: the interface: paint with the pointer, then every layout
    let mut f = Frame::<TextureCraft>::new(1080, 640, Lang::Id, true);
    f.render();
    f.app.act(Act::Color(8), Lang::Id);
    f.app.act(Act::Show(Show::Model), Lang::Id);
    let r: Rect = f.app.model;
    let (x, y) = (r.x + r.w / 2, r.y + r.h / 2 - 20);
    f.app.down(x - 40, y, 0, Lang::Id);
    f.app.drag(x, y, 0);
    f.app.drag(x + 40, y, 0);
    f.app.up();
    let painted = f.app.st.s.doc.pixels.layers.keys().any(|(_, ch)| *ch == Channel::BaseColor);
    let step = f.app.st.s.undo_label().unwrap_or_default().to_string();
    c.check("The pointer paints on the model", painted && !step.is_empty(), &format!("last step: {step}"));
    drop(f);
    c.screens::<TextureCraft>();
    c.finish()
}
