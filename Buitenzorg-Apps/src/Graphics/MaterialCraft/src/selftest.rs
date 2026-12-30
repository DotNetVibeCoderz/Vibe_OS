use craft_bz_app::test::size;
use craft_bz_app::tools::{apart, decode_image, tone};
use craft_bz_app::{Checks, Craft, Frame, Lang, bz_win};
use materialcraft_core::NodeId;
use serde_json::json;

use crate::studio::{Studio, materials};
use crate::ui::{Act, MaterialCraft, Section, Show};

type Win = Frame<MaterialCraft>;

/// An empty graph with one color and one output that are not wired.
fn pair(f: &mut Win, color: [f32; 4]) -> (NodeId, NodeId) {
    f.app.act(Act::Starter(0), Lang::Id);
    let ids: Vec<u64> = f.app.studio.s.graph().map(|g| g.nodes.iter().map(|n| n.id.0).collect()).unwrap_or_default();
    if !ids.is_empty() {
        let _ = f.app.studio.run("edit.delete", json!({ "ids": ids }));
    }
    for (def, at) in [("uniform", [0.0, 0.0]), ("output", [240.0, 0.0])] {
        if let Err(e) = f.app.studio.run("graph.node.add", json!({"def": def, "at": at})) {
            println!("    {def}: {e}");
        }
    }
    let id = |f: &Win, d: &str| f.app.studio.s.graph().ok().and_then(|g| g.nodes.iter().find(|n| n.def == d).map(|n| n.id)).unwrap_or(NodeId(0));
    let (a, b) = (id(f, "uniform"), id(f, "output"));
    let param = f.app.studio.node(a).map(|n| f.app.studio.controls(n)).and_then(|c| c.into_iter().find(|c| matches!(c.value, materialcraft_core::Value::Color(_)))).map(|c| c.id).unwrap_or_default();
    if let Err(e) = f.app.studio.set(a, &param, json!(color), true) {
        println!("    {param}: {e}");
    }
    f.app.studio.s.finish_edit();
    (a, b)
}

fn wires(f: &Win) -> usize {
    f.app.studio.s.graph().map_or(0, |g| g.connections.len())
}

fn nodes(f: &Win) -> usize {
    f.app.studio.s.graph().map_or(0, |g| g.nodes.len())
}

/// The middle of the picture of a node.
fn center(s: &Studio, id: NodeId) -> [u8; 4] {
    s.node_image(id, 9, 9).and_then(|p| p.get(160..164).and_then(|p| p.try_into().ok())).unwrap_or_default()
}

pub fn run() -> i32 {
    let mut t = Checks::new::<MaterialCraft>(17);
    let t0 = bz_win::now_ms();
    let mut s = Studio::new();
    let quick = ["uniform", "blend", "levels", "gradient_map", "normal", "output"].iter().filter(|q| s.library().iter().any(|e| e.id == format!("node:{q}"))).count();
    let (all, fine) = (materials().len(), s.library().len());
    t.check("Library: ready materials and nodes", all == 30 && fine > 500 && quick == 6, &format!("{all} materials, {fine} nodes ({quick} of 6 on the Ribbon), {} ms", bz_win::now_ms() - t0));

    let mut done = Vec::new();
    for name in ["classic_brown_concrete", "concrete_070"] {
        let path = materials().into_iter().find(|p| p.contains(name)).unwrap_or_default();
        let r = s.load(path, name, 64);
        s.cook();
        let kinds = ["baseColor", "normal", "roughness", "height"].iter().filter(|c| s.map(c).is_some()).count();
        done.push((r.is_ok() && kinds == 4 && s.failures().is_empty(), format!("{} nodes in {} ms", s.s.cooked.nodes.len(), s.cook_ms)));
    }
    t.check("Two materials cook without errors", done.iter().all(|d| d.0), &done.iter().map(|d| d.1.as_str()).collect::<Vec<_>>().join(", "));

    // stop a cook that has just begun, then let one finish
    let path = materials()[4];
    let _ = s.load(path, "stop", 64);
    s.follow();
    let began = s.progress().is_some();
    let _ = s.load("noise", "noise", 64);
    s.follow();
    let start = bz_win::now_ms();
    while !s.follow() && bz_win::now_ms() < start + 60_000 {
        bz_win::sleep_ms(5);
    }
    t.check("Cooking in the background, with stop", began && s.progress().is_none() && !s.s.cooked.nodes.is_empty() && s.failures().is_empty(), &format!("the next graph was ready after {} ms", bz_win::now_ms() - start));

    let mut f = Win::new(1080, 640, Lang::Id, true);
    f.app.show = Show::Graph;
    let (a, b) = pair(&mut f, [1.0, 0.5, 0.0, 1.0]);
    f.app.studio.cook();
    let c = center(&f.app.studio, a);
    t.check("Uniform color", c[0] > 250 && c[1].abs_diff(128) < 3 && c[2] < 3, &format!("{c:?}"));

    // a wire from the output of the color to the input of the output node
    f.app.act(Act::Fit, Lang::Id);
    f.render();
    let ends = |f: &Win| {
        let cards = f.app.cards();
        let port = |id: NodeId, out: bool| cards.iter().find(|c| c.0 == id).and_then(|c| if out { c.3.first() } else { c.2.first() }.map(|p| (p.1, p.2)));
        (port(a, true).unwrap_or_default(), port(b, false).unwrap_or_default())
    };
    let (from, to) = ends(&f);
    f.click(from.0, from.1, 0);
    f.dragged((from.0 + to.0) / 2, from.1 + 20, 0);
    f.dragged(to.0, to.1, 0);
    f.released();
    f.app.studio.cook();
    let c = center(&f.app.studio, b);
    t.check("Wire two nodes with the mouse", wires(&f) == 1 && c[0] > 250 && c[2] < 3, &format!("{} wire, the output shows {c:?}", wires(&f)));

    f.click(to.0, to.1, 0);
    f.dragged(to.0 - 60, to.1 + 120, 0);
    f.released();
    let off = wires(&f);
    f.key(b'z' as u32);
    t.check("Take a wire off, undo", off == 0 && wires(&f) == 1, &format!("{off} wires, after undo {}", wires(&f)));

    let place = |f: &Win| f.app.studio.node(a).map(|n| n.pos).unwrap_or_default();
    let p0 = place(&f);
    f.render();
    let card = f.app.cards().into_iter().find(|c| c.0 == a).map(|c| c.1).unwrap_or(f.app.graph);
    f.click(card.x + card.w / 2, card.y + card.h / 2, 0);
    for k in 1..5 {
        f.dragged(card.x + card.w / 2, card.y + card.h / 2 + k * 15, 0);
    }
    f.released();
    let p1 = place(&f);
    f.key(b'z' as u32);
    let ok = p1[1] - p0[1] > 20.0 && (p1[0] - p0[0]).abs() < 1.0 && place(&f) == p0 && f.app.section == Section::Node;
    t.check("Move a node, one undo step", ok, &format!("{p0:?} -> {p1:?} -> {:?}", place(&f)));

    let n0 = nodes(&f);
    f.app.act(Act::Add("node:blend".into()), Lang::Id);
    let n1 = (nodes(&f), f.app.studio.selected().and_then(|i| f.app.studio.node(i)).map(|n| n.def.clone()).unwrap_or_default());
    f.app.act(Act::Duplicate, Lang::Id);
    let n2 = nodes(&f);
    f.app.act(Act::Delete, Lang::Id);
    f.key(b'z' as u32);
    let n3 = nodes(&f);
    t.check("Add, duplicate, delete nodes", n1 == (n0 + 1, "blend".into()) && n2 == n0 + 2 && n3 == n2, &format!("{n0} -> {} -> {n2} -> undo {n3}", n1.0));

    // the panel's slider of the selected color
    f.app.studio.s.selection = vec![a];
    f.app.section = Section::Node;
    f.render();
    let ids: Vec<String> = f.app.studio.node(a).map(|n| f.app.studio.controls(n)).unwrap_or_default().into_iter().map(|c| c.id).collect();
    let bar = ids.iter().find_map(|i| f.slider(&format!("node:{i}:2")));
    if let Some(r) = bar {
        f.click(r.x + r.w - 6, r.y + 2, 0);
        f.released();
    }
    f.app.studio.cook();
    let blue = center(&f.app.studio, b);
    t.check("Slider of a node reaches the output", bar.is_some() && blue[2] > 220 && blue[0] > 250, &format!("{blue:?}"));

    // patterns: the seed decides
    let noise = |seed: u32| {
        let mut s = Studio::new();
        let _ = s.load("noise", "noise", 64);
        let _ = s.run("graph.seed", json!({"seed": seed, "inheritance": "absolute"}));
        s.cook();
        let id = s.s.graph().ok().and_then(|g| g.nodes.iter().find(|n| n.def != "output" && s.node_image(n.id, 64, 64).is_some()).map(|n| n.id));
        id.and_then(|i| s.node_image(i, 64, 64)).unwrap_or_default()
    };
    let (n1, n2, n3) = (noise(7), noise(7), noise(8));
    let (same, other) = (apart(&n1, &n2), apart(&n1, &n3));
    t.check("Random seed", !n1.is_empty() && same == 0.0 && other > 1.0, &format!("same seed {same:.2}, next seed {other:.2} apart"));

    // the 3D model
    f.app.act(Act::Starter(1), Lang::Id);
    f.app.studio.cook();
    f.app.act(Act::Shape("sphere"), Lang::Id);
    let ball = f.app.studio.picture(96, 96, false, 1);
    f.app.act(Act::Light("night"), Lang::Id);
    let night = f.app.studio.picture(96, 96, false, 1);
    f.app.act(Act::Light("studio"), Lang::Id);
    let part = |px: &[u8], x: usize, y: usize| px[(y * 96 + x) * 4..][..3].iter().map(|v| *v as i32).sum::<i32>();
    let (mid, corner) = (part(&ball, 48, 40), part(&ball, 2, 2));
    t.check("3D render of a sphere", mid > corner + 60 && tone(&night).0 < tone(&ball).0 * 0.9, &format!("middle {mid}, corner {corner}, studio {:.0}, night {:.0}", tone(&ball).0, tone(&night).0));

    let mut seen: Vec<Vec<u8>> = Vec::new();
    for shape in ["rounded_cube", "sphere", "material_ball", "cylinder", "torus", "plane", "cloth", "crate"] {
        f.app.act(Act::Shape(shape), Lang::Id);
        let px = f.app.studio.picture(64, 64, true, 1);
        if tone(&px).0 > 5.0 && seen.iter().all(|o| apart(o, &px) > 0.5) {
            seen.push(px);
        }
    }
    t.check("Eight shapes", seen.len() == 8, &format!("{} different pictures", seen.len()));

    f.app.act(Act::Shape("rounded_cube"), Lang::Id);
    f.app.show = Show::Model;
    f.render();
    let (m, yaw, before) = (f.app.model, f.app.studio.s.view3d.yaw, f.framebuffer.clone());
    f.click(m.x + m.w / 2, m.y + m.h / 2, 0);
    f.dragged(m.x + m.w / 2 + 90, m.y + m.h / 2 + 30, 0);
    f.released();
    f.app.wheel(3);
    f.render();
    let turned = (f.app.studio.s.view3d.yaw - yaw + 540.0).rem_euclid(360.0) - 180.0;
    t.check("Orbit with the mouse", turned.abs() > 40.0 && apart(&before, &f.framebuffer) > 2.0, &format!("{turned:+.0} degrees, picture changed by {:.1}", apart(&before, &f.framebuffer)));

    // relief: a height map moves the surface
    let path = materials().into_iter().find(|p| p.contains("concrete_070")).unwrap_or_default();
    let _ = f.app.studio.load(path, "relief", 64);
    f.app.studio.cook();
    let shot = |f: &mut Win, h: f32| {
        f.app.studio.view().height_scale = h;
        f.app.studio.picture(96, 96, false, 1)
    };
    let (flat, deep) = (shot(&mut f, 0.0), shot(&mut f, 0.25));
    t.check("Relief from the height map", apart(&flat, &deep) > 0.8, &format!("{:.2} apart", apart(&flat, &deep)));

    let maps = f.app.studio.export_maps(64);
    let (n, ok) = maps.as_ref().map_or((0, false), |m| (m.len(), m.iter().all(|e| decode_image(&e.bytes).is_ok_and(|(w, h, _)| (w, h) == (64, 64)))));
    t.check("Export all maps as PNG", ok && n >= 5, &maps.map_or_else(|e| e, |m| m.iter().map(|e| e.file.clone()).collect::<Vec<_>>().join(", ")));

    let (count, was) = (nodes(&f), f.app.studio.map("baseColor").and_then(|m| materialcraft_engine::nodes::thumbnail::rgba8(m, [32, 32], &|| false)).unwrap_or_default());
    let file = f.app.export("mcraft");
    let again = file.as_ref().is_ok_and(|b| f.app.studio.load_bytes(b, "again.mcraft", 64).is_ok());
    f.app.studio.cook();
    let now = f.app.studio.map("baseColor").and_then(|m| materialcraft_engine::nodes::thumbnail::rgba8(m, [32, 32], &|| false)).unwrap_or_default();
    let picture = f.app.export("png");
    let ok = again && nodes(&f) == count && !was.is_empty() && apart(&was, &now) == 0.0 && picture.is_ok();
    t.check("Save .mcraft and open it again", ok, &format!("{count} nodes, maps {:.2} apart, project {}, picture {}", if was.len() == now.len() { apart(&was, &now) } else { -1.0 }, size(&file), size(&picture)));

    t.screens::<MaterialCraft>();
    println!("  (all in {} ms)", bz_win::now_ms() - t0);
    t.finish()
}
