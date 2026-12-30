//! Draws the pictures of the material library (`assets/thumbs.png`): `cargo run --release --example thumbs`.

#![allow(dead_code)]

#[path = "../src/view.rs"]
mod view;

use texturecraft_engine::{materials::MATERIALS, orb_preview::OrbPreview};
use texturecraft_geom::glam::{Mat3, Vec3};
use view::{Env, Light, Matter, lit, tone};

const SIDE: usize = 56;
const ROW: usize = 12;

fn main() {
    let env = Env::new("Studio Soft");
    let light = Light { turn: 0.0, exposure: 1.0, tone: texturecraft_core::ToneMapping::AcesFilmic, ao: 0.0 };
    let mut orb = OrbPreview::new().expect("the preview model");
    let rows = MATERIALS.len().div_ceil(ROW);
    let (w, h) = (SIDE * ROW, SIDE * rows);
    let mut out = vec![0u8; w * h * 4];
    // the studio's main lamp is at the upper right of the picture
    let turn = Mat3::from_rotation_y(0.9) * Mat3::from_rotation_x(-0.25);
    for (i, m) in MATERIALS.iter().enumerate() {
        let px = orb.material(m.id, SIDE).expect("a picture").expect("a material");
        for (k, p) in px.iter().enumerate() {
            let Some(p) = p else { continue };
            let n = p.normal.normalize_or(Vec3::Z);
            let matter = Matter { base: p.sample.base.into(), rough: p.sample.roughness.max(0.05), metal: p.sample.metallic, spec: 0.5, ao: 1.0 };
            let c = tone(&light, lit(&env, &light, &matter, turn * n, turn * Vec3::Z));
            let to = ((i / ROW * SIDE + k / SIDE) * w + i % ROW * SIDE + k % SIDE) * 4;
            out[to..to + 3].copy_from_slice(&c);
            out[to + 3] = (p.coverage * 255.0) as u8;
        }
        println!("{} {}", i, m.id);
    }
    std::fs::write("assets/thumbs.png", craft_bz_app::tools::png(w, h, &out).expect("a PNG file")).expect("saved");
}
