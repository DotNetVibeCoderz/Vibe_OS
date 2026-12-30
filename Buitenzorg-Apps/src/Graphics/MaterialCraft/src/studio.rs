//! The material being edited: MaterialCraft's own session, its cooked maps and the CPU renders of them.

use std::collections::BTreeMap;
use std::sync::atomic::{AtomicBool, AtomicUsize, Ordering};
use std::sync::mpsc::{Receiver, channel};
use std::sync::{Arc, Mutex};
use std::time::Instant;

use craft_texture::Image;
use materialcraft_core::{Node, NodeId, Value};
use materialcraft_engine::file_cmds::{export_outputs, open_bytes, save_bytes};
use materialcraft_engine::{ExportRequest, Exported, PreviewCook, PreviewTargets, Session, View3d, eval, execute, formats::sbs::library, new_session, nodes};
use materialcraft_render::{Lighting, Maps, Scene, Settings, raised, render};
use serde_json::{Value as Json, json};

/// Triangles of a mesh that the height map moves, while the pointer moves and at rest.
const RELIEF: (usize, usize) = (24_000, 90_000);

/// A node that can be added.
#[derive(Clone, Debug)]
pub struct Entry {
    pub id: String,
    pub label: String,
    pub category: String,
}

/// One control of a node: a number, a switch or a choice.
#[derive(Clone, Debug)]
pub struct Control {
    pub id: String,
    pub label: String,
    pub value: Value,
    pub default: Value,
    pub min: f32,
    pub max: f32,
    pub options: Vec<String>,
    /// The stored values of the options when they are not 0, 1, 2, …
    pub stored: Vec<i32>,
    pub angle: bool,
}

/// The components of a value as numbers.
pub fn parts(v: &Value) -> Vec<f32> {
    match v {
        Value::Float(x) => vec![*x],
        Value::Float2(x) => x.to_vec(),
        Value::Float3(x) => x.to_vec(),
        Value::Float4(x) | Value::Color(x) => x.to_vec(),
        Value::Int(x) => vec![*x as f32],
        Value::Int2(x) => x.iter().map(|v| *v as f32).collect(),
        Value::Int3(x) => x.iter().map(|v| *v as f32).collect(),
        Value::Int4(x) => x.iter().map(|v| *v as f32).collect(),
        _ => Vec::new(),
    }
}

pub fn whole(v: &Value) -> bool {
    matches!(v, Value::Int(_) | Value::Int2(_) | Value::Int3(_) | Value::Int4(_))
}

/// A cook on another thread, so that the window stays alive: some generators of the library take seconds.
struct Job {
    done: Receiver<PreviewCook>,
    stop: Arc<AtomicBool>,
    /// Nodes finished so far.
    count: Arc<AtomicUsize>,
    /// Small pictures of the nodes that finished since they were last fetched, with the keys of their results.
    fresh: Arc<Mutex<Vec<(NodeId, u64, Vec<u8>)>>>,
    since: Instant,
}

pub struct Studio {
    pub s: Session,
    job: Option<Job>,
    pub name: String,
    light: (String, Lighting),
    base: (String, Scene),
    relief: Option<(u64, usize, Option<Scene>)>,
    maps: Maps,
    /// Counts the cooks, so that pictures of an older one are known to be old.
    pub epoch: u64,
    shot: Option<(u64, String, (u32, u32), Vec<u8>)>,
    thumbs: BTreeMap<NodeId, (u64, Vec<u8>)>,
    entries: Vec<Entry>,
    pub cook_ms: u64,
    pub render_ms: u64,
}

/// Side of the small picture of a node.
pub const THUMB: u32 = 64;

/// The ready materials of the library, as `sbs://` paths.
pub fn materials() -> Vec<&'static str> {
    library::BUNDLED.iter().copied().filter(|p| p.contains("/pbr/")).collect()
}

/// The first image among the outputs of a node, as `w` x `h` RGBA.
fn picture_of(r: &eval::NodeResult, w: u32, h: u32) -> Option<Vec<u8>> {
    nodes::thumbnail::rgba8(r.outputs.iter().find_map(|o| o.as_image())?, [w, h], &|| false)
}

impl Studio {
    pub fn new() -> Self {
        let s = new_session();
        let view = s.view3d.clone();
        Self {
            s,
            job: None,
            name: String::new(),
            light: (view.environment.clone(), Lighting::new(&view.environment)),
            base: (view.scene.clone(), Scene::builtin(&view.scene)),
            relief: None,
            maps: Maps::default(),
            epoch: 0,
            shot: None,
            thumbs: BTreeMap::new(),
            entries: Vec::new(),
            cook_ms: 0,
            render_ms: 0,
        }
    }

    /// Run a command of the engine.
    pub fn run(&mut self, id: &str, p: Json) -> Result<Json, String> {
        execute(&mut self.s, id, &p).map_err(|e| e.to_string())
    }

    /// Start over with a package of the library, a starter (`template`) or a file.
    pub fn load(&mut self, what: &str, name: &str, side: u32) -> Result<(), String> {
        self.halt();
        let (view, prefs) = (self.s.view3d.clone(), self.s.camera);
        let library = self.s.library.clone();
        self.s = Session::with_library(new_session().pkg, library);
        self.s.view3d = view;
        self.s.set_camera_prefs(prefs);
        if what.contains('/') || what.contains('.') {
            self.run("file.open", json!({ "path": what }))?;
        } else {
            self.run("file.new", json!({"template": what, "name": "Material", "size": side, "newPackage": true}))?;
        }
        self.name = name.into();
        self.fresh(side);
        Ok(())
    }

    /// Stop the running cook and wait until it has.
    fn halt(&mut self) {
        if let Some(j) = self.job.take() {
            j.stop.store(true, Ordering::Relaxed);
            let _ = j.done.recv();
            self.s.dirty = true;
        }
        self.thumbs.clear();
    }

    fn fresh(&mut self, side: u32) {
        let _ = self.resize(side);
        let _ = self.run("view.3d.outputs", json!({"reset": true}));
        self.s.selection.clear();
        self.s.reset_history();
        self.thumbs.clear();
        self.s.dirty = true;
    }

    pub fn load_bytes(&mut self, bytes: &[u8], name: &str, side: u32) -> Result<(), String> {
        self.halt();
        open_bytes(&mut self.s, bytes, None).map_err(|e| e.to_string())?;
        self.name = name.into();
        self.fresh(side);
        Ok(())
    }

    /// Side of the maps, keeping the proportions of the graph.
    pub fn resize(&mut self, side: u32) -> Result<(), String> {
        let [w, h] = self.s.graph().map(|g| g.size).unwrap_or([8, 8]);
        let (log, most) = (side.max(16).ilog2(), w.max(h));
        let fit = |x: u32| (log + x).saturating_sub(most).max(4);
        self.run("graph.size", json!({"log2": [fit(w), fit(h)]})).map(|_| ())
    }

    pub fn side(&self) -> u32 {
        self.s.graph().map(|g| 1 << g.size[0].max(g.size[1])).unwrap_or(256)
    }

    /// Cook the graph when something changed, and wait for it; true when it did.
    pub fn cook(&mut self) -> bool {
        if !self.s.dirty && self.job.is_none() {
            return false;
        }
        while self.s.dirty || self.job.is_some() {
            if self.job.is_none() {
                self.start();
            }
            let done = self.job.take().and_then(|j| j.done.recv().ok().map(|r| (r, j.since)));
            match done {
                Some((r, since)) => self.accept(r, since),
                None => break,
            }
        }
        true
    }

    fn start(&mut self) {
        let (send, done) = channel();
        let (stop, count, fresh) = (Arc::new(AtomicBool::new(false)), Arc::new(AtomicUsize::new(0)), Arc::new(Mutex::new(Vec::new())));
        self.job = Some(Job { done, stop: stop.clone(), count: count.clone(), fresh: fresh.clone(), since: Instant::now() });
        self.s.dirty = false;
        let (pkg, graph, cache, environment) = (self.s.pkg.clone(), self.s.graph, self.s.cache.clone(), self.s.environment);
        let (decoder, preview, previous) = (self.s.resource_decoder(), self.s.material_preview.clone(), self.s.preview_sampling());
        std::thread::spawn(move || {
            let mut options = eval::Options::new(&decoder);
            let finished = |id, r: &eval::NodeResult| {
                count.fetch_add(1, Ordering::Relaxed);
                if let (Some(px), Ok(mut list)) = (picture_of(r, THUMB, THUMB), fresh.lock()) {
                    list.push((id, r.key, px));
                }
            };
            let observer = eval::CookObserver { focus: None, previous_ms: BTreeMap::new(), finished: &finished };
            (options.environment, options.cancel, options.observer) = (environment, Some(stop.as_ref()), Some(&observer));
            let materials = preview.graphs();
            let r = PreviewTargets { graph, materials: &materials, previews: std::slice::from_ref(&preview), image: None }.cook(&pkg, &options, &cache, &previous);
            let _ = send.send(r);
        });
    }

    fn accept(&mut self, r: PreviewCook, since: Instant) {
        // a cook that was stopped has nothing to show; the graph is dirty again then
        if r.cancelled() {
            return;
        }
        self.s.accept_preview(r);
        self.maps = Maps::from_usages(self.s.material_maps());
        self.epoch += 1;
        self.relief = None;
        self.cook_ms = since.elapsed().as_millis() as u64;
    }

    /// Start, follow or restart the cook on the other thread; true when there is a new result.
    pub fn follow(&mut self) -> bool {
        let mut new = false;
        if let Some(mut list) = self.job.as_ref().and_then(|j| j.fresh.lock().ok()) {
            self.thumbs.extend(list.drain(..).map(|(id, key, px)| (id, (key, px))));
        }
        if let Some(j) = &self.job {
            match j.done.try_recv() {
                Ok(r) => {
                    let since = j.since;
                    self.job = None;
                    new = !r.cancelled();
                    self.accept(r, since);
                }
                Err(std::sync::mpsc::TryRecvError::Disconnected) => self.job = None,
                // short cooks are let finish, so that a slider keeps showing results
                Err(_) if self.s.dirty && j.since.elapsed().as_millis() > 400 => j.stop.store(true, Ordering::Relaxed),
                Err(_) => {}
            }
        }
        if self.s.dirty && self.job.is_none() {
            self.start();
        }
        new
    }

    /// Nodes finished by the running cook, and how long it runs in milliseconds.
    pub fn progress(&self) -> Option<(usize, u64)> {
        self.job.as_ref().map(|j| (j.count.load(Ordering::Relaxed), j.since.elapsed().as_millis() as u64))
    }

    pub fn channels(&self) -> Vec<&'static str> {
        self.s.material_maps().iter().map(|m| m.0).collect()
    }

    /// The errors of the last cook, with the nodes they belong to.
    pub fn failures(&self) -> Vec<(NodeId, String)> {
        self.s.cook_failures().0.into_iter().map(|(id, e)| (id, e.to_string())).collect()
    }

    /// The material on its shape, `w` x `h` pixels of RGBA. A `draft` has a coarser mesh.
    pub fn picture(&mut self, w: u32, h: u32, draft: bool, smooth: u32) -> Vec<u8> {
        let mut view = self.s.rendered_view3d();
        // the angle of view is that of the height, so a narrow picture needs more distance
        view.distance *= (h as f32 / w.max(1) as f32).max(1.0);
        if self.light.0 != view.environment {
            self.light = (view.environment.clone(), Lighting::new(&view.environment));
        }
        if self.base.0 != view.scene {
            self.base = (view.scene.clone(), Scene::builtin(&view.scene));
            self.relief = None;
        }
        let depth = view.height_scale.to_bits() as u64 ^ (view.tiling.to_bits() as u64) << 32 ^ (view.displacement as u64);
        let triangles = if draft { RELIEF.0 } else { RELIEF.1 };
        // a finer mesh serves a draft too
        if !self.relief.as_ref().is_some_and(|r| r.0 == depth && r.1 >= triangles) {
            self.relief = Some((depth, triangles, raised(&self.base.1, &self.maps, &view, triangles)));
        }
        let scene = self.relief.as_ref().and_then(|r| r.2.as_ref()).unwrap_or(&self.base.1);
        let mut settings = Settings::for_view(&view);
        settings.supersample = smooth;
        render(scene, &self.maps, &self.light.1, &settings, w, h)
    }

    /// [`Studio::picture`], kept until the material, the view or the size changes.
    pub fn shot(&mut self, w: u32, h: u32, draft: bool) -> (&[u8], (u32, u32)) {
        let v = &self.s.view3d;
        let k = format!(
            "{} {} {:?} {:?} {draft}",
            v.scene,
            v.environment,
            [v.yaw, v.pitch, v.distance, v.tiling, v.height_scale, v.exposure, v.env_rotation],
            (v.displacement, v.ground_plane, v.wireframe, v.background)
        );
        if !self.shot.as_ref().is_some_and(|s| s.0 == self.epoch && s.1 == k && s.2 == (w, h)) {
            let t = Instant::now();
            let px = self.picture(w, h, draft, 1);
            self.render_ms = t.elapsed().as_millis() as u64;
            self.shot = Some((self.epoch, k, (w, h), px));
        }
        match &self.shot {
            Some(s) => (&s.3, s.2),
            None => (&[], (0, 0)),
        }
    }

    pub fn view(&mut self) -> &mut View3d {
        &mut self.s.view3d
    }

    /// The image a node makes, as `w` x `h` RGBA.
    pub fn node_image(&self, id: NodeId, w: u32, h: u32) -> Option<Vec<u8>> {
        picture_of(self.s.cooked.nodes.get(&id)?, w, h)
    }

    pub fn thumb(&mut self, id: NodeId) -> Option<&[u8]> {
        // pictures of the running cook are newer than the last complete result
        if self.job.is_none() || !self.thumbs.contains_key(&id) {
            let key = self.s.cooked.nodes.get(&id)?.key;
            if !self.thumbs.get(&id).is_some_and(|t| t.0 == key) {
                let px = self.node_image(id, THUMB, THUMB).unwrap_or_default();
                self.thumbs.insert(id, (key, px));
            }
        }
        self.thumbs.get(&id).map(|t| t.1.as_slice()).filter(|t| !t.is_empty())
    }

    /// A map of the material by its channel, such as `baseColor`.
    pub fn map(&self, channel: &str) -> Option<&Image> {
        self.s.material_maps().into_iter().find(|m| m.0 == channel).map(|m| m.1)
    }

    pub fn node(&self, id: NodeId) -> Option<&Node> {
        self.s.graph().ok()?.nodes.iter().find(|n| n.id == id)
    }

    pub fn selected(&self) -> Option<NodeId> {
        self.s.selection.first().copied().filter(|id| self.node(*id).is_some())
    }

    /// What a node is called.
    pub fn title(&self, n: &Node) -> String {
        if !n.label.is_empty() {
            return n.label.clone();
        }
        if let Some((_, g)) = eval::instance_graph(&self.s.pkg, n) {
            return if g.attributes.label.is_empty() { g.name.replace('_', " ") } else { g.attributes.label.clone() };
        }
        nodes::find(&n.def).map_or_else(|| n.def.clone(), |d| d.label.to_string())
    }

    pub fn ports(&self, n: &Node) -> (Vec<eval::Port>, Vec<eval::Port>) {
        self.s.graph().map(|g| eval::ports(&self.s.pkg, g, n)).unwrap_or_default()
    }

    /// The controls of a node, in the order of its definition.
    pub fn controls(&self, n: &Node) -> Vec<Control> {
        let shown = |v: &Value| !parts(v).is_empty() || matches!(v, Value::Bool(_) | Value::Enum(_));
        if let Some((_, g)) = eval::instance_graph(&self.s.pkg, n) {
            return g
                .exposed
                .iter()
                .filter(|e| shown(&e.default))
                .map(|e| Control {
                    id: e.id.clone(),
                    label: if e.label.is_empty() { e.id.replace('_', " ") } else { e.label.clone() },
                    value: n.params.get(&e.id).cloned().unwrap_or_else(|| e.default.clone()),
                    default: e.default.clone(),
                    min: e.min,
                    max: if e.max > e.min { e.max } else { e.min + 1.0 },
                    options: e.options.clone(),
                    stored: e.option_values.clone(),
                    angle: false,
                })
                .collect();
        }
        let Some(d) = nodes::find(&n.def) else { return Vec::new() };
        let now = nodes::resolve_params(d, &n.params);
        d.params
            .iter()
            .filter(|p| shown(&p.default) && !n.functions.contains_key(p.id))
            .map(|p| Control {
                id: p.id.into(),
                label: p.label.into(),
                value: now.get(p.id).cloned().unwrap_or_else(|| p.default.clone()),
                default: p.default.clone(),
                min: p.min,
                max: if p.max > p.min { p.max } else { p.min + 1.0 },
                options: p.options.iter().map(|o| o.to_string()).collect(),
                stored: Vec::new(),
                angle: p.angle,
            })
            .collect()
    }

    /// Change a parameter of a node; the changes of one drag are one step to undo.
    pub fn set(&mut self, id: NodeId, param: &str, value: Json, first: bool) -> Result<(), String> {
        if first {
            self.s.finish_edit();
        }
        self.run("graph.node.param", json!({"id": id.0, "param": param, "value": value})).map(|_| ())
    }

    /// What the library offers for a material graph. The list is made on the first use.
    pub fn library(&mut self) -> &[Entry] {
        if self.entries.is_empty()
            && let Ok(tree) = self.run("library.tree", json!({"canvas": "material"}))
        {
            let text = |e: &Json, k: &str| e[k].as_str().unwrap_or_default().to_string();
            self.entries = tree["entries"]
                .as_array()
                .into_iter()
                .flatten()
                .filter(|e| e["missing"].is_null() && e["canvas"] == "material")
                .map(|e| Entry { id: text(e, "id"), label: text(e, "label"), category: text(e, "category") })
                .collect();
        }
        &self.entries
    }

    pub fn save(&self) -> Result<Vec<u8>, String> {
        save_bytes(&self.s).map_err(|e| e.to_string())
    }

    /// Every connected output as a PNG file of `side` pixels.
    pub fn export_maps(&self, side: u32) -> Result<Vec<Exported>, String> {
        let request = ExportRequest::from_params(&self.s, &json!({"dir": ".", "format": "png", "size": side, "pattern": "$(identifier)"})).map_err(|e| e.to_string())?;
        export_outputs(&self.s, &request).map_err(|e| e.to_string())
    }
}
