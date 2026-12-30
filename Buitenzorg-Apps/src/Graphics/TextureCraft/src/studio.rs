//! The project: upstream's session, its commands, and the picture of the model.

use std::time::Instant;

use serde_json::{Value, json};
use texturecraft_core::bake::{BakeResolution, CurvatureMethod};
use texturecraft_core::LayerId;
use texturecraft_engine::{Session, ViewMode, execute};
use texturecraft_geom::glam::Vec2;
use texturecraft_geom::{Mesh, primitives};

use crate::models;
use crate::view::{Light, Look, Relief, Scene, Skin, View, settle};

const BALL: &[u8] = include_bytes!("../assets/material-ball.tcraft");

/// The models a project can start with; the first one has materials already.
pub const MODELS: [(&str, &str, &str); 8] = [
    ("sample", "Bola material", "Material ball"),
    ("kendi", "Kendi", "Kendi"),
    ("crate", "Peti", "Crate"),
    ("rounded_cube", "Kubus", "Cube"),
    ("sphere", "Bola", "Sphere"),
    ("cylinder", "Tabung", "Cylinder"),
    ("torus", "Torus", "Torus"),
    ("plane", "Bidang", "Plane"),
];

pub struct Studio {
    pub s: Session,
    pub view: View,
    pub skins: Vec<Skin>,
    sets: Vec<Option<usize>>,
    clock: Instant,
    /// What the picture was drawn from last.
    seen: Option<(texturecraft_geom::OrbitCamera, usize, usize, Light, Look, bool)>,
    shown: Option<(u64, ViewMode, u64)>,
    mask: Option<Vec<u8>>,
    pub shaded: usize,
}

/// A new project on a model, with the mesh maps that smart materials and generators read.
pub fn start(id: &str, side: u32) -> Result<Session, String> {
    let e = |e: texturecraft_engine::EngineError| e.to_string();
    if id == "sample" {
        let mut s = Session::from_project_bytes(BALL).map_err(e)?;
        for i in 0..s.set_count() {
            execute(&mut s, "textureSet.resolution", &json!({"ts": i, "resolution": side})).map_err(e)?;
        }
        return settled(s);
    }
    let own = id == "kendi";
    let mesh: Mesh = if own { models::kendi() } else { primitives::builtin(id) }.ok_or_else(|| format!("no model {id}"))?;
    let name = MODELS.iter().find(|m| m.0 == id).map_or(id, |m| m.2);
    let mut s = if own {
        // a model of our own travels inside the project
        let obj = Session::new_project(name, mesh, "kendi.obj", None, 128).map_err(e)?.mesh_obj_bytes().map_err(e)?;
        Session::from_mesh_bytes("kendi.obj", &obj, side, name).map_err(e)?
    } else {
        Session::new_project(name, mesh, &format!("builtin:{id}"), None, side).map_err(e)?
    };
    bake(&mut s)?;
    settled(s)
}

/// Fired clay with a painted motif, on the kendi.
pub fn decorate(s: &mut Session) -> Result<(), String> {
    let e = |e: texturecraft_engine::EngineError| e.to_string();
    for ts in [1, 0] {
        execute(s, "textureSet.select", &json!({ "ts": ts })).map_err(e)?;
        execute(s, "material.apply", &json!({"material": "clay"})).map_err(e)?;
        let id = s.selected_layer().map_or(0, |i| i.0);
        execute(s, "layer.rename", &json!({"layer": id, "name": "Tanah liat"})).map_err(e)?;
        execute(s, "layer.add.paint", &json!({"name": "Motif"})).map_err(e)?;
    }
    execute(s, "tool.select", &json!({"tool": "paint"})).map_err(e)?;
    let mut line = |color: &str, size: f64, points: Vec<Vec2>| -> Result<(), String> {
        execute(s, "tool.brush", &json!({"size": size, "hardness": 85, "spacing": 12})).map_err(e)?;
        execute(s, "tool.material", &json!({"channel": "baseColor", "color": color})).map_err(e)?;
        execute(s, "tool.material", &json!({"channel": "roughness", "value": 0.35})).map_err(e)?;
        s.stroke_uv_points(&points).map(|_| ()).map_err(e)
    };
    let around = |v: f32, wave: f32, turns: f32| -> Vec<Vec2> {
        (0..=160).map(|i| i as f32 / 160.0).map(|t| Vec2::new(0.012 + t * 0.976, v + wave * (t * turns * std::f32::consts::TAU).sin())).collect()
    };
    for (v, size) in [(0.485, 2.6), (0.505, 1.0), (0.695, 1.0), (0.715, 2.6)] {
        line("#f4e6c8", size, around(v, 0.0, 0.0))?;
    }
    line("#1f4e79", 5.0, around(0.6, 0.052, 9.0))?;
    line("#f4e6c8", 1.2, around(0.6, 0.052, 9.0))?;
    line("#f4e6c8", 1.2, around(0.6, -0.052, 9.0))?;
    for i in 0..18 {
        let at = Vec2::new(0.012 + (i as f32 + 0.5) / 18.0 * 0.976, 0.6);
        line("#d9a441", 5.2, vec![at, at + Vec2::new(0.0008, 0.0)])?;
        line("#8c2f1b", 2.2, vec![at, at + Vec2::new(0.0008, 0.0)])?;
    }
    for (v, color) in [(0.2, "#1f4e79"), (0.235, "#d9a441"), (0.4, "#1f4e79")] {
        line(color, 2.0, around(v, 0.0, 0.0))?;
    }
    Ok(())
}

/// Forget the steps that made a sample: a project from its file has none.
pub fn settled(s: Session) -> Result<Session, String> {
    let mut s = s.to_project_bytes().and_then(|b| Session::from_project_bytes(&b)).map_err(|e| e.to_string())?;
    s.modified = false;
    Ok(s)
}

/// Measure edges, hollows, thickness and directions of the model for every texture set.
pub fn bake(s: &mut Session) -> Result<(), String> {
    for i in 0..s.set_count() {
        let set = s.doc.project.texture_set_mut(i).map_err(|e| e.to_string())?;
        set.bake.common.resolution = BakeResolution::from_pixels(256).ok_or("bake size")?;
        set.bake.high_poly.use_low_as_high = true;
        set.bake.maps.curvature.parameters.method = CurvatureMethod::Mesh;
        for rays in [&mut set.bake.maps.ao.parameters.rays, &mut set.bake.maps.thickness.parameters.rays, &mut set.bake.maps.bent_normal.parameters.rays] {
            rays.rays = 16;
        }
        s.bake_now(i, true).map_err(|e| e.to_string())?;
    }
    Ok(())
}

impl Studio {
    pub fn new(s: Session) -> Self {
        let env = s.doc.project.display.environment.clone();
        let mut me =
            Self { s, view: View::new(&env), skins: Vec::new(), sets: Vec::new(), clock: Instant::now(), seen: None, shown: None, mask: None, shaded: 0 };
        me.adopt();
        me
    }

    /// Everything after the session was replaced.
    fn adopt(&mut self) {
        self.sets = (0..self.s.mesh.materials.len().max(1)).map(|m| self.s.texture_set_of_material(m)).collect();
        self.skins.clear();
        self.seen = None;
        self.shown = None;
    }

    pub fn replace(&mut self, s: Session) {
        self.s.switch_to(s);
        self.adopt();
        self.s.camera.set_angles(0.6, 0.35);
        let _ = self.run("viewport.frame", json!({}));
    }

    pub fn run(&mut self, id: &str, params: Value) -> Result<Value, String> {
        execute(&mut self.s, id, &params).map_err(|e| e.to_string())
    }

    fn look(&self) -> Look {
        match &self.s.view {
            ViewMode::Channel(c) => Look::Channel(*c),
            ViewMode::MeshMap(m) => Look::Map(*m),
            ViewMode::Mask(_) => Look::Mask,
            ViewMode::UvChecker => Look::Checker,
            ViewMode::NormalHeightMesh => Look::Normals,
            _ => Look::Lit,
        }
    }

    fn light(&self) -> Light {
        let d = &self.s.doc.project.display;
        Light { turn: d.env_rotation.to_radians(), exposure: d.env_exposure.exp2(), tone: d.tone_mapping, ao: d.ao_intensity }
    }

    /// Finish texture tiles for about `budget` milliseconds and bring them into the picture. True when something changed.
    pub fn work(&mut self, budget: f64) -> bool {
        let clock = self.clock;
        self.s.update_for(budget, || clock.elapsed().as_secs_f64() * 1000.0);
        let look = self.look();
        let state = (self.s.project_id, self.s.view.clone(), 0);
        if self.shown.as_ref() != Some(&state) || self.skins.len() != self.s.caches.len() || self.skins.iter().zip(&self.s.caches).any(|(k, c)| k.full != c.size) {
            self.skins = self.s.caches.iter().map(|c| Skin::new(c.size)).collect();
            for c in &mut self.s.caches {
                c.upload.extend(texturecraft_compose::all_tiles(c.size.0, c.size.1));
            }
            self.shown = Some(state);
            self.seen = None;
            self.mask = None;
        }
        let mut new = false;
        for ts in 0..self.skins.len() {
            let tiles = self.s.take_uploads(ts);
            if tiles.is_empty() {
                continue;
            }
            new = true;
            let mask = match &self.s.view {
                ViewMode::Mask(id) if ts == self.s.ts() => self.s.mask_view_rgba(*id, self.s.caches[ts].size),
                _ => None,
            };
            let (Some(cache), Some(set)) = (self.s.caches.get(ts), self.s.doc.project.texture_sets.get(ts)) else { continue };
            let none = texturecraft_compose::BakedMaps::default();
            let baked = self.s.baked(ts).unwrap_or(&none);
            let relief = Relief { strength: if set.height_in_normal() { set.height_strength } else { 0.0 }, method: set.height_to_normal };
            for t in tiles {
                self.skins[ts].put(&cache.composite, baked, set.ao_mixing, &relief, look, mask.as_deref(), t);
            }
        }
        new
    }

    /// Draw the model for an area of `w` by `h` pixels. True when it changed.
    pub fn draw(&mut self, w: usize, h: usize, dark: bool) -> bool {
        self.s.viewport = Vec2::new(w as f32, h as f32);
        if self.skins.len() != self.s.caches.len() {
            self.work(0.0);
        }
        let (light, look) = (self.light(), self.look());
        let env = &self.s.doc.project.display.environment;
        if self.view.env.name != *env {
            self.view.env = crate::view::Env::new(env);
            self.seen = None;
        }
        (self.view.light, self.view.look, self.view.dark) = (light, look, dark);
        let scene = Scene { mesh: &self.s.mesh, camera: &self.s.camera, skins: &self.skins, sets: &self.sets };
        let now = (self.s.camera, w, h, light, look, dark);
        let changed = if self.seen.as_ref() == Some(&now) {
            self.shaded = self.view.repaint(&scene);
            self.shaded > 0
        } else {
            self.view.redraw(&scene, w, h);
            self.shaded = w * h;
            self.seen = Some(now);
            true
        };
        settle(&mut self.skins);
        changed
    }

    /// One more step to a smooth picture; true when it is finished now.
    pub fn refine(&mut self) -> bool {
        if self.seen.is_none() {
            return false;
        }
        let scene = Scene { mesh: &self.s.mesh, camera: &self.s.camera, skins: &self.skins, sets: &self.sets };
        self.view.refine(&scene)
    }

    pub fn selected(&self) -> Option<LayerId> {
        self.s.selected_layer()
    }

    pub fn finish(&mut self) {
        while self.s.pending_tiles() > 0 {
            self.work(f64::INFINITY);
        }
        self.work(f64::INFINITY);
    }

    /// Whether the textures on the model are older than the layers.
    pub fn stale(&self) -> bool {
        self.shown.is_none() || self.s.caches.iter().any(|c| !c.upload.is_empty()) || self.shown.as_ref().is_some_and(|x| x.1 != self.s.view || x.0 != self.s.project_id)
    }

    /// A project, or a model that starts one.
    pub fn load_bytes(&mut self, name: &str, bytes: &[u8]) -> Result<(), String> {
        let e = |e: texturecraft_engine::EngineError| e.to_string();
        if name.to_ascii_lowercase().ends_with(".tcraft") {
            let s = Session::from_project_bytes(bytes).map_err(e)?;
            self.replace(s);
            return Ok(());
        }
        let stem = name.rsplit_once('.').map_or(name, |n| n.0);
        let mut s = Session::from_mesh_bytes(name, bytes, 512, stem).map_err(e)?;
        bake(&mut s)?;
        self.replace(s);
        Ok(())
    }

    /// The finished maps of every texture set as PNG files: name without extension, bytes.
    pub fn maps(&mut self) -> Result<Vec<(String, Vec<u8>)>, String> {
        let e = |e: texturecraft_engine::EngineError| e.to_string();
        let options = texturecraft_engine::file_cmds::export_options(&self.s, &json!({"format": "png", "bitDepth": 8}), "file.exportTextures").map_err(e)?;
        let sets: Vec<usize> = (0..self.s.set_count()).collect();
        let files = self.s.export_files(&sets, &options).map_err(e)?;
        Ok(files.into_iter().map(|f| (f.name.rsplit_once('.').map_or(f.name.clone(), |n| n.0.to_string()), f.bytes)).collect())
    }

    /// The model as it shows, smooth, as a PNG file.
    pub fn picture(&mut self, w: usize, h: usize) -> Result<Vec<u8>, String> {
        let dark = self.view.dark;
        self.draw(w, h, dark);
        while self.view.passes < crate::view::PASSES {
            self.refine();
        }
        self.seen = None;
        craft_bz_app::tools::png(w, h, &self.view.rgb)
    }
}
