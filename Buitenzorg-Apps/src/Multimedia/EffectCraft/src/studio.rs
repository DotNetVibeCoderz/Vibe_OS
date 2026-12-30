//! The project on the desk: EffectCraft's own session, frames drawn beside the window's work,
//! playback, files and films.

use std::collections::BTreeMap;
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, Mutex, mpsc};

use craft_bz_app::{bz_win, tools};
use effectcraft_engine::render::{EvalCtx, ExprHost, FootageSource, LayerCache, RenderOpts, Renderer, audio, content_bounds};
use effectcraft_engine::{Importer, Session, templates};
use effectcraft_export::{Job, JobOptions, Progress, export};
use effectcraft_geom::Vec2;
use effectcraft_project::render_queue::{OutputFormat, OutputModule, RenderSettings, TimeSpan};
use effectcraft_project::{Comp, Footage, ItemId, Layer, LayerId, Project};
use effectcraft_time::{FrameRate, Tick};
use serde_json::{Value as Json, json};

/// Rate of the sound device.
pub const RATE: u32 = 48_000;
/// Sound that is kept waiting ahead of what is heard, in milliseconds.
const AHEAD: u64 = 260;
/// Bytes of finished frames that are kept.
const KEEP: usize = 96 << 20;

/// Projects to start from: id, Indonesian, English.
pub const STARTS: [(&str, &str, &str); 11] = [
    ("rain", "Kota Hujan", "Rain City"),
    ("demo", "Demo EffectCraft", "EffectCraft demo"),
    ("lower-third", "Nama di layar", "Lower third"),
    ("title-card", "Kartu judul", "Title card"),
    ("logo-reveal", "Logo muncul", "Logo reveal"),
    ("kinetic-type", "Huruf bergerak", "Kinetic type"),
    ("social-square", "Kiriman persegi", "Square post"),
    ("vertical-story", "Cerita 9:16", "9:16 story"),
    ("slideshow", "Tayangan foto", "Slideshow"),
    ("text-orbit-3d", "Teks 3D", "3D text orbit"),
    ("empty", "Kosong", "Empty"),
];

/// A place for a file that is gone in a moment: the OS's memory disk, or the PC's folder for such files.
pub fn scratch(name: &str) -> String {
    let ram = std::path::Path::new("/ram");
    let dir = if ram.is_dir() { ram.to_path_buf() } else { std::env::temp_dir() };
    dir.join(name).to_string_lossy().into_owned()
}

struct Files;

impl Importer for Files {
    fn probe(&self, path: &str) -> Result<Footage, String> {
        effectcraft_media::probe(path).map_err(|e| e.to_string())
    }
}

/// What a frame is drawn from; it owns everything, so another thread can do it.
struct Order {
    turn: u64,
    frame: i64,
    at: Tick,
    comp: ItemId,
    scale: f64,
    project: Arc<Project>,
    footage: Arc<dyn FootageSource>,
    expr: Option<Arc<dyn ExprHost>>,
    cache: Arc<LayerCache>,
}

pub struct Shot {
    turn: u64,
    pub frame: i64,
    pub w: usize,
    pub h: usize,
    pub px: Vec<u8>,
    pub ms: u64,
}

fn paint(o: &Order) -> Shot {
    let t = bz_win::now_ms();
    let mut r = Renderer::new(&o.project, o.footage.as_ref(), RenderOpts { scale: o.scale, ..Default::default() });
    r.expr = o.expr.as_deref();
    r.cache = Some(&o.cache);
    let img = r.comp_frame(o.comp, o.at);
    let back = o.project.comp(o.comp).map_or([0.0; 3], |c| c.background);
    let (w, h) = (img.width as usize, img.height as usize);
    Shot { turn: o.turn, frame: o.frame, w, h, px: img.to_rgba8_over(back), ms: bz_win::now_ms() - t }
}

/// The thread that draws frames. Without one (it could not start) frames are drawn at once.
struct Painter {
    orders: Option<mpsc::Sender<Order>>,
    shots: mpsc::Receiver<Shot>,
    /// The frame that is being drawn.
    busy: Option<(u64, i64)>,
}

impl Painter {
    fn new() -> Self {
        let (orders, todo) = mpsc::channel::<Order>();
        let (done, shots) = mpsc::channel();
        let started = std::thread::Builder::new().name("frames".into()).stack_size(8 << 20).spawn(move || {
            while let Ok(o) = todo.recv() {
                if done.send(paint(&o)).is_err() {
                    break;
                }
            }
        });
        Self { orders: started.is_ok().then_some(orders), shots, busy: None }
    }
}

struct Play {
    since: u64,
    from: Tick,
    /// Sound frames sent, counted from the first frame played.
    sent: u64,
    sound: bool,
}

/// A film that is being made in another thread.
pub struct Film {
    pub ext: &'static str,
    done: Arc<AtomicU64>,
    total: Arc<AtomicU64>,
    stop: Arc<AtomicBool>,
    out: mpsc::Receiver<Result<Vec<u8>, String>>,
}

impl Film {
    pub fn progress(&self) -> (u64, u64) {
        (self.done.load(Ordering::Relaxed), self.total.load(Ordering::Relaxed))
    }

    pub fn cancel(&self) {
        self.stop.store(true, Ordering::Relaxed);
    }

    /// The finished file, once.
    pub fn finished(&self) -> Option<Result<Vec<u8>, String>> {
        match self.out.try_recv() {
            Ok(r) => Some(r),
            Err(mpsc::TryRecvError::Empty) => None,
            Err(mpsc::TryRecvError::Disconnected) => Some(Err("the export stopped".into())),
        }
    }

    pub fn wait(self) -> Result<Vec<u8>, String> {
        self.out.recv().unwrap_or_else(|e| Err(e.to_string()))
    }
}

pub struct Studio {
    pub s: Session,
    painter: Painter,
    shots: BTreeMap<i64, Shot>,
    bytes: usize,
    /// What the frames were drawn from.
    of: Option<(Arc<Project>, ItemId, f64)>,
    turn: u64,
    last: Option<Shot>,
    play: Option<Play>,
    pub ms: u64,
}

impl Studio {
    pub fn new() -> Self {
        let mut s = Session {
            expr: Some(Arc::new(effectcraft_expr::Expressions)),
            footage: Arc::new(effectcraft_media::MediaPool::new()),
            importer: Some(Arc::new(Files)),
            ..Default::default()
        };
        s.apply_cache_budgets();
        s.layer_cache.set_budget(160 << 20);
        Self { s, painter: Painter::new(), shots: BTreeMap::new(), bytes: 0, of: None, turn: 0, last: None, play: None, ms: 0 }
    }

    /// Run a command of the engine.
    pub fn run(&mut self, id: &str, p: Json) -> Result<Json, String> {
        self.s.execute(id, p).map_err(|e| e.to_string())
    }

    pub fn comp(&self) -> Option<&Comp> {
        self.s.active_comp()
    }

    pub fn rate(&self) -> FrameRate {
        self.comp().map_or(FrameRate::from_f64(24.0), |c| c.frame_rate)
    }

    pub fn frame(&self) -> i64 {
        self.rate().frame_at(self.s.time())
    }

    pub fn frames(&self) -> i64 {
        self.comp().map_or(1, |c| c.frame_rate.frame_at(c.duration)).max(1)
    }

    pub fn go(&mut self, frame: i64) {
        let t = self.rate().tick_of(frame.clamp(0, self.frames() - 1));
        self.s.set_time(t);
    }

    pub fn picked(&self) -> Vec<LayerId> {
        self.s.state.selected_layers.clone()
    }

    pub fn layer(&self, id: LayerId) -> Option<&Layer> {
        self.comp()?.layers.iter().find(|l| l.id == id)
    }

    /// The first selected layer.
    pub fn current(&self) -> Option<&Layer> {
        self.layer(*self.picked().first()?)
    }

    pub fn pick(&mut self, ids: &[LayerId]) {
        let ids: Vec<u64> = ids.iter().map(|i| i.0).collect();
        let _ = self.run("layer.select", json!({ "layers": ids }));
    }

    fn ctx(&self) -> Option<EvalCtx<'_>> {
        let id = self.s.active_comp_id()?;
        let mut c = EvalCtx::new(&self.s.project, id, self.s.active_comp()?, self.s.time());
        c.expr = self.s.expr.as_deref();
        Some(c)
    }

    /// The corners of a layer's picture in the composition.
    pub fn corners(&self, l: &Layer) -> Option<[(f64, f64); 4]> {
        let ctx = self.ctx()?;
        let b = content_bounds(&ctx, l)?;
        let (m, _) = ctx.layer_to_comp(l);
        Some([(b[0], b[1]), (b[2], b[1]), (b[2], b[3]), (b[0], b[3])].map(|p| {
            let q = m.apply(Vec2 { x: p.0, y: p.1 });
            (q.x, q.y)
        }))
    }

    /// The frame of a layer's picture in its own space: left, top, right, bottom.
    pub fn source_box(&self, id: LayerId) -> Option<[f64; 4]> {
        content_bounds(&self.ctx()?, self.layer(id)?)
    }

    /// The point a layer turns around, in the composition.
    pub fn anchor(&self, l: &Layer) -> Option<(f64, f64)> {
        let ctx = self.ctx()?;
        let a = l.transform()?.get("anchor")?.value_at(l.layer_time(self.s.time())).as_vec2();
        let q = ctx.layer_to_comp(l).0.apply(Vec2 { x: a[0], y: a[1] });
        Some((q.x, q.y))
    }

    /// The topmost visible layer under a point; a layer that fills the picture comes last.
    pub fn at(&self, x: f64, y: f64) -> Option<LayerId> {
        let (c, t) = (self.comp()?, self.s.time());
        let whole = f64::from(c.width) * f64::from(c.height);
        let mut under = None;
        for l in c.layers.iter().filter(|l| l.switches.video && !l.switches.locked && l.is_active_at(t)) {
            let Some(q) = self.corners(l) else { continue };
            let side = |a: (f64, f64), b: (f64, f64)| (b.0 - a.0) * (y - a.1) - (b.1 - a.1) * (x - a.0);
            let s = [side(q[0], q[1]), side(q[1], q[2]), side(q[2], q[3]), side(q[3], q[0])];
            if s.iter().all(|v| *v >= 0.0) || s.iter().all(|v| *v <= 0.0) {
                let area = ((q[1].0 - q[0].0) * (q[3].1 - q[0].1) - (q[1].1 - q[0].1) * (q[3].0 - q[0].0)).abs();
                if area < whole * 0.9 {
                    return Some(l.id);
                }
                under = under.or(Some(l.id));
            }
        }
        under
    }

    // ---- frames ----

    /// Forget the frames when the project, the composition or the size changed.
    fn check(&mut self, scale: f64) {
        let Some(comp) = self.s.active_comp_id() else { return };
        if self.of.as_ref().is_none_or(|o| !Arc::ptr_eq(&o.0, &self.s.project) || o.1 != comp || o.2 != scale) {
            self.of = Some((self.s.project.clone(), comp, scale));
            self.turn += 1;
            // the picture before the change stays until the new one is there
            let near = self.shots.remove(&self.shown_frame()).or_else(|| self.shots.pop_last().map(|s| s.1));
            self.last = near.or(self.last.take());
            self.shots.clear();
            self.bytes = 0;
        }
    }

    fn take(&mut self, s: Shot) {
        if self.painter.busy == Some((s.turn, s.frame)) {
            self.painter.busy = None;
        }
        self.ms = s.ms;
        if s.turn != self.turn {
            // drawn from something older, still better than nothing
            self.last = Some(s);
            return;
        }
        self.bytes += s.px.len();
        while self.bytes > KEEP && !self.shots.is_empty() {
            // the frame that is farthest from this one goes
            let (a, b) = (*self.shots.keys().next().unwrap_or(&0), *self.shots.keys().next_back().unwrap_or(&0));
            let far = if s.frame - a > b - s.frame { a } else { b };
            self.bytes -= self.shots.remove(&far).map_or(0, |s| s.px.len());
        }
        self.shots.insert(s.frame, s);
    }

    fn order(&mut self, frame: i64) {
        if self.painter.busy.is_some() {
            return;
        }
        let Some((project, comp, scale)) = self.of.clone() else { return };
        let o = Order {
            turn: self.turn,
            frame,
            at: self.rate().tick_of(frame),
            comp,
            scale,
            project,
            footage: self.s.footage.clone(),
            expr: self.s.expr.clone(),
            cache: self.s.layer_cache.clone(),
        };
        self.painter.busy = Some((o.turn, frame));
        if let Some(tx) = &self.painter.orders {
            if tx.send(o).is_err() {
                self.painter.busy = None;
            }
        } else {
            let s = paint(&o);
            self.take(s);
        }
    }

    /// Frames that came from the other thread; true when there were some.
    fn collect(&mut self) -> bool {
        let mut got = false;
        while let Ok(s) = self.painter.shots.try_recv() {
            self.take(s);
            got = true;
        }
        got
    }

    /// The frame of this moment at `scale`; an older one while it is being drawn.
    pub fn picture(&mut self, scale: f64) -> Option<&Shot> {
        self.check(scale);
        self.collect();
        let f = self.shown_frame();
        if !self.shots.contains_key(&f) {
            self.order(f);
            // with nothing to show yet, a moment of patience beats an empty window
            if self.last.is_none()
                && self.shots.is_empty()
                && let Ok(s) = self.painter.shots.recv_timeout(std::time::Duration::from_millis(2500))
            {
                self.take(s);
            }
            self.collect();
        }
        if self.shots.contains_key(&f) {
            return self.shots.get(&f);
        }
        // the nearest one before it, so that playing goes on
        let near = self.shots.range(..=f).next_back().map(|s| *s.0).filter(|_| self.play.is_some());
        match near {
            Some(n) => self.shots.get(&n),
            None => self.last.as_ref().or_else(|| self.shots.values().next()),
        }
    }

    /// While playing only every n-th frame is drawn: about twelve in a second.
    pub fn stride(&self) -> i64 {
        if self.play.is_some() { ((self.rate().as_f64() / 12.0).round() as i64).max(1) } else { 1 }
    }

    fn shown_frame(&self) -> i64 {
        self.frame() / self.stride() * self.stride()
    }

    /// Wait for the frame of this moment (pictures for files and tests).
    pub fn now(&mut self, scale: f64) -> (usize, usize, Vec<u8>) {
        self.check(scale);
        loop {
            let f = self.frame();
            if let Some(s) = self.shots.get(&f) {
                return (s.w, s.h, s.px.clone());
            }
            self.order(f);
            if !self.collect()
                && let Ok(s) = self.painter.shots.recv_timeout(std::time::Duration::from_millis(200))
            {
                self.take(s);
            }
        }
    }

    /// Frames that are ready, for the bar over the timeline.
    pub fn ready(&self) -> impl Iterator<Item = i64> + '_ {
        self.shots.keys().copied()
    }

    /// Whether a frame is still on its way.
    pub fn waiting(&self) -> bool {
        self.painter.busy.is_some()
    }

    // ---- playback ----

    pub fn playing(&self) -> bool {
        self.play.is_some()
    }

    fn span(&self) -> (Tick, Tick) {
        self.comp().map_or((Tick(0), Tick(1)), |c| {
            let (a, b) = c.work_area;
            if b > a { (a, b) } else { (Tick(0), c.duration) }
        })
    }

    pub fn play(&mut self) {
        if self.play.take().is_some() {
            return;
        }
        let (a, b) = self.span();
        let last = Tick(b.0 - self.rate().frame_duration().0);
        if self.s.time() >= last || self.s.time() < a {
            self.s.set_time(a);
        }
        let sound = self.s.active_comp_id().is_some_and(|c| audio::comp_has_audio(&self.s.project, c)) && bz_win::audio_queued_ms().is_some();
        self.play = Some(Play { since: bz_win::now_ms(), from: self.s.time(), sent: 0, sound });
        self.feed();
    }

    pub fn stop(&mut self) {
        self.play = None;
    }

    /// Move the playhead with the clock and draw ahead; true when the window should be painted.
    pub fn follow(&mut self) -> bool {
        let got = self.collect();
        let Some(p) = &self.play else { return got };
        let (a, b) = self.span();
        let gone = Tick::from_seconds_f64((bz_win::now_ms() - p.since) as f64 / 1000.0);
        let len = (b.0 - a.0).max(1);
        let t = Tick(a.0 + (p.from.0 - a.0 + gone.0) % len);
        self.feed();
        let before = self.shown_frame();
        self.s.set_time(self.rate().snap(t));
        self.ahead(a, b);
        got || before != self.shown_frame()
    }

    /// The next frame that is missing, from this moment on and around the end.
    fn ahead(&mut self, a: Tick, b: Tick) {
        if self.painter.busy.is_some() || self.bytes > KEEP * 9 / 10 {
            return;
        }
        let (r, n) = (self.rate(), self.stride());
        let (first, last) = (r.frame_at(a) / n * n, r.frame_at(b) - 1);
        // a frame takes time: start with the one that will be needed then
        let skip = (self.ms as f64 / 1000.0 * r.as_f64()) as i64 / n * n;
        let f = self.shown_frame() + skip.min(last - first);
        let missing = (0..=(last - first) / n).map(|i| f + i * n).map(|f| if f > last { first + (f - last - 1) / n * n } else { f }).find(|f| !self.shots.contains_key(f));
        if let Some(f) = missing {
            self.order(f);
        }
    }

    fn feed(&mut self) {
        let (a, b) = self.span();
        let (project, footage, expr, comp) = (self.s.project.clone(), self.s.footage.clone(), self.s.expr.clone(), self.s.active_comp_id());
        let (Some(p), Some(comp)) = (&mut self.play, comp) else { return };
        if !p.sound {
            return;
        }
        let whole = (b.0 - a.0).max(1);
        while bz_win::audio_queued_ms().is_some_and(|ms| ms < AHEAD) {
            let at = (p.from.0 - a.0 + Tick::from_units(p.sent as i64, i64::from(RATE)).0) % whole;
            let left = Tick(whole - at).to_units_floor(i64::from(RATE)).max(1);
            let block = audio::mix_comp(&project, footage.as_ref(), expr.as_deref(), comp, Tick(a.0 + at), left.min(4800) as usize, RATE);
            let pcm: Vec<i16> = block.iter().map(|v| (v.clamp(-1.0, 1.0) * 32_767.0) as i16).collect();
            match bz_win::audio_write(&pcm) {
                Some(took) if took > 0 => p.sent += (took / 2) as u64,
                _ => break,
            }
        }
    }

    // ---- files ----

    pub fn open(&mut self, path: &str) -> Result<(), String> {
        let ext = path.rsplit('.').next().unwrap_or("").to_ascii_lowercase();
        self.stop();
        match ext.as_str() {
            "ecproj" | "ecprojx" => self.run("file.open", json!({ "path": path })).map(drop),
            "json" | "lottie" => {
                self.run("file.importLottie", json!({ "path": path }))?;
                self.open_newest()
            }
            "aep" | "aepx" => {
                self.run("file.importAep", json!({"path": path, "allowLosses": true}))?;
                self.open_newest()
            }
            "svg" => {
                let svg = std::fs::read_to_string(path).map_err(|e| e.to_string())?;
                self.run("edit.pasteSvg", json!({ "svg": svg })).map(drop)
            }
            _ => {
                let before: Vec<ItemId> = self.s.project.items.values().map(|i| i.id).collect();
                self.run("file.import", json!({ "paths": [path] }))?;
                let new = self.s.project.items.values().map(|i| i.id).find(|i| !before.contains(i)).ok_or("nothing was imported")?;
                if self.comp().is_none() {
                    return self.run("file.newCompFromSelection", json!({})).map(drop);
                }
                self.run("layer.addItem", json!({ "item": new.0 })).map(drop)
            }
        }
    }

    /// Show the largest composition of what was imported last.
    fn open_newest(&mut self) -> Result<(), String> {
        let c = self.s.project.items.values().filter_map(|i| i.as_comp().map(|c| (c.layers.len(), i.id))).max_by_key(|c| (c.0, c.1.0)).ok_or("no composition")?;
        self.s.open_comp(c.1);
        Ok(())
    }

    /// Start a film of the work area in another thread. `scale` 1 is the size of the composition.
    pub fn film(&self, ext: &'static str, scale: f64, fps: Option<f64>) -> Result<Film, String> {
        let format = match ext {
            "mp4" => OutputFormat::H264,
            "webm" => OutputFormat::WebM,
            "mov" => OutputFormat::ProRes,
            "gif" => OutputFormat::Gif,
            "wav" => OutputFormat::Wav,
            _ => return Err(format!(".{ext}?")),
        };
        let comp = self.s.active_comp_id().ok_or("no composition")?;
        let (project, footage, expr) = (self.s.project.clone(), self.s.footage.clone(), self.s.expr.clone());
        let (done, total, stop) = (Arc::new(AtomicU64::new(0)), Arc::new(AtomicU64::new(0)), Arc::new(AtomicBool::new(false)));
        let (tx, out) = mpsc::channel();
        let film = Film { ext, done: done.clone(), total: total.clone(), stop: stop.clone(), out };
        let (a, b) = self.span();
        let work = move || {
            let settings = RenderSettings { resolution: scale, time_span: TimeSpan::Custom { start: a, end: b }, frame_rate: fps.map(FrameRate::from_f64), ..Default::default() };
            let output = OutputModule { format, ..Default::default() };
            let files: Arc<Mutex<Vec<Vec<u8>>>> = Arc::default();
            let kept = files.clone();
            let sink = move |_: &str, bytes: Vec<u8>| {
                if let Ok(mut f) = kept.lock() {
                    f.push(bytes);
                }
            };
            let job = Job {
                project: &project,
                footage: footage.as_ref(),
                expr: expr.as_deref(),
                accel: None,
                comp,
                settings: &settings,
                output: &output,
                path: &format!("film.{ext}"),
                sink: Some(&sink),
                nested_switches: true,
                options: JobOptions { stop: Some(&stop), ..Default::default() },
            };
            let r = export(&job, &mut |p: &Progress| {
                done.store(p.done, Ordering::Relaxed);
                total.store(p.total, Ordering::Relaxed);
                !stop.load(Ordering::Relaxed)
            });
            let file = files.lock().ok().and_then(|mut f| (!f.is_empty()).then(|| f.remove(0)));
            let _ = tx.send(r.map_err(|e| e.to_string()).and_then(|_| file.ok_or_else(|| "no file was made".into())));
        };
        std::thread::Builder::new().name("film".into()).stack_size(8 << 20).spawn(work).map_err(|e| e.to_string())?;
        Ok(film)
    }

    /// The project, or the picture of this moment, as a file.
    pub fn export(&mut self, ext: &str) -> Result<Vec<u8>, String> {
        match ext {
            "ecproj" => Ok(self.s.project.to_json().into_bytes()),
            "png" => {
                let (w, h, px) = self.now(1.0);
                tools::png(w, h, &px)
            }
            "json" => {
                let path = scratch("ECLOTTIE.JSON");
                self.run("file.exportLottie", json!({ "path": path }))?;
                let bytes = std::fs::read(&path).map_err(|e| e.to_string());
                let _ = std::fs::remove_file(&path);
                bytes
            }
            "mp4" => self.film("mp4", 0.5, None)?.wait(),
            "webm" => self.film("webm", 0.5, None)?.wait(),
            "mov" => self.film("mov", 0.5, None)?.wait(),
            "gif" => self.film("gif", 0.25, Some(12.0))?.wait(),
            "wav" => self.film("wav", 0.25, None)?.wait(),
            _ => Err(format!(".{ext}?")),
        }
    }

    // ---- building ----

    /// An effect on a layer, with some of its values.
    pub fn fx(&mut self, layer: LayerId, effect: &str, values: &[(&str, Json)]) -> Result<u64, String> {
        self.run("effect.apply", json!({"effect": effect, "layers": [layer.0]}))?;
        let uid = self.layer(layer).and_then(|l| l.effects()).and_then(|e| e.groups().last()).map(|g| g.uid).ok_or("no effect")?;
        for (id, v) in values {
            self.set(layer, &format!("effects/@{uid}/{id}"), v.clone())?;
        }
        Ok(uid)
    }

    pub fn set(&mut self, layer: LayerId, path: &str, v: Json) -> Result<(), String> {
        self.run("prop.set", json!({"layer": layer.0, "path": path, "value": v})).map(drop)
    }

    /// Keyframes: seconds in the composition and values, eased.
    pub fn keys(&mut self, layer: LayerId, path: &str, keys: &[(f64, Json)]) -> Result<(), String> {
        for (t, v) in keys {
            self.run("prop.addKey", json!({"layer": layer.0, "path": path, "time": t, "timeBase": "comp", "value": v}))?;
        }
        let list: Vec<Json> = keys.iter().map(|k| json!({"layer": layer.0, "path": path, "time": k.0})).collect();
        self.run("keys.select", json!({"keys": list, "timeBase": "comp"}))?;
        self.run("keys.easyEase", json!({}))?;
        self.run("keys.deselectAll", json!({})).map(drop)
    }

    /// A new layer and its id.
    pub fn add(&mut self, id: &str, p: Json) -> Result<LayerId, String> {
        self.run(id, p)?;
        self.picked().first().copied().ok_or_else(|| "no new layer".into())
    }

    pub fn start(&mut self, id: &str) -> Result<(), String> {
        self.stop();
        match id {
            "rain" => self.rain()?,
            "demo" => {
                self.s.replace_project(effectcraft_engine::demo::demo_project(), None);
                self.open_newest()?;
            }
            "empty" => {
                self.s.replace_project(Project::default(), None);
                self.run("comp.new", json!({"name": "Comp 1", "width": 1280, "height": 720, "frameRate": 24, "duration": 6, "background": "#10131c"}))?;
            }
            t => {
                let p = templates::build_builtin(t).map_err(|e| e.to_string())?;
                self.s.replace_project(p, None);
            }
        }
        if id != "empty" {
            // a fresh document has no steps to undo
            let (p, comp) = (Project::clone(&self.s.project), self.s.active_comp_id());
            self.s.replace_project(p, None);
            if let Some(c) = comp {
                self.s.activate_comp(c);
            }
        }
        if self.comp().is_none() {
            self.open_newest()?;
        }
        // pictures of the project before are of no use here
        self.shots.clear();
        (self.bytes, self.last, self.of) = (0, None, None);
        // a moment in which there is something to see
        let t = self.comp().map_or(Tick(0), |c| Tick(c.duration.0 * 2 / 5));
        self.s.set_time(self.rate().snap(t));
        Ok(())
    }

    /// Bogor in the rain, built with the same commands that the interface uses.
    fn rain(&mut self) -> Result<(), String> {
        self.s.replace_project(Project::default(), None);
        self.run("comp.new", json!({"name": "Kota Hujan", "width": 1280, "height": 720, "frameRate": 24, "duration": 8, "background": "#0b1230"}))?;
        let sky = self.add("layer.newSolid", json!({"name": "Langit", "color": "#101a3a"}))?;
        self.fx(sky, "ec.generate.gradientramp", &[("startColor", json!([0.05, 0.08, 0.22, 1.0])), ("endColor", json!([0.46, 0.36, 0.52, 1.0]))])?;
        let ridge = |pts: &[(f64, f64)]| {
            let mut v: Vec<[f64; 2]> = pts.iter().map(|p| [p.0, p.1]).collect();
            v.extend([[1300.0, 740.0], [-20.0, 740.0]]);
            v
        };
        let shape = |name: &str, v: Vec<[f64; 2]>, fill: &str| json!({"name": name, "space": "comp", "closed": true, "vertices": v, "fill": fill, "strokeType": "none"});
        self.run("edit.deselectAll", json!({}))?;
        let far = ridge(&[(-20.0, 420.0), (120.0, 372.0), (240.0, 300.0), (310.0, 236.0), (352.0, 214.0), (398.0, 232.0), (452.0, 268.0), (520.0, 330.0), (640.0, 392.0), (760.0, 378.0), (860.0, 318.0), (930.0, 288.0), (985.0, 300.0), (1080.0, 356.0), (1300.0, 420.0)]);
        self.add("shape.newPath", shape("Gunung Salak", far, "#232c55"))?;
        self.run("edit.deselectAll", json!({}))?;
        let near = ridge(&[(-20.0, 520.0), (160.0, 478.0), (330.0, 508.0), (520.0, 470.0), (700.0, 512.0), (900.0, 462.0), (1100.0, 500.0), (1300.0, 468.0)]);
        self.add("shape.newPath", shape("Bukit", near, "#161d3c"))?;
        self.run("edit.deselectAll", json!({}))?;
        // roofs of the town
        let mut town = Vec::new();
        let mut x = -20.0;
        for (w, h, roof) in [(90.0, 96.0, 1), (70.0, 140.0, 0), (110.0, 84.0, 1), (60.0, 176.0, 0), (120.0, 104.0, 1), (80.0, 150.0, 0), (130.0, 90.0, 1), (70.0, 196.0, 0), (110.0, 110.0, 1), (90.0, 156.0, 0), (120.0, 92.0, 1), (80.0, 170.0, 0), (110.0, 100.0, 1), (100.0, 132.0, 0)] {
            let y = 720.0 - h;
            if roof == 1 {
                town.extend([[x - 8.0, y + 22.0], [x + w / 2.0, y - 26.0], [x + w + 8.0, y + 22.0]]);
            } else {
                town.extend([[x, y], [x + w, y]]);
            }
            x += w + 4.0;
        }
        let town = [vec![[-20.0, 740.0]], town, vec![[1300.0, 740.0]]].concat();
        self.add("shape.newPath", shape("Kota", town, "#090d1f"))?;
        self.run("edit.deselectAll", json!({}))?;
        // lit windows, one layer
        let mut first = true;
        for (i, (x, y)) in [(92.0, 616.0), (112.0, 616.0), (92.0, 640.0), (298.0, 580.0), (318.0, 580.0), (298.0, 604.0), (318.0, 628.0), (490.0, 606.0), (512.0, 630.0), (700.0, 560.0), (720.0, 584.0), (700.0, 608.0), (720.0, 632.0), (894.0, 600.0), (916.0, 600.0), (894.0, 624.0), (1106.0, 590.0), (1126.0, 614.0), (1106.0, 638.0)].into_iter().enumerate() {
            let mut p = json!({"kind": "rect", "size": [9, 12], "position": [x, y], "space": "comp", "fill": if i % 3 == 0 { "#ffd98a" } else { "#f2b45c" }, "strokeType": "none"});
            if first {
                p["name"] = json!("Jendela");
            }
            self.run("shape.newShape", p)?;
            first = false;
        }
        if let Some(w) = self.picked().first().copied() {
            self.fx(w, "ec.stylize.glow", &[("intensity", json!(0.4)), ("radius", json!(12))])?;
        }
        self.run("edit.deselectAll", json!({}))?;
        // an umbrella that sways
        let cup = json!({"name": "Payung", "space": "comp", "closed": true, "fill": "#e2483d", "strokeType": "none",
            "vertices": [[860, 560], [990, 440], [1120, 560], [1076.7, 548], [1033.3, 560], [990, 548], [946.7, 560], [903.3, 548]],
            "inTangents": [[0, 0], [-72, 0], [0, -66], [14, 0], [0, -6], [14, 0], [0, -6], [14, 0]],
            "outTangents": [[0, -66], [72, 0], [0, -6], [-14, 0], [0, -6], [-14, 0], [0, -6], [-14, 0]]});
        let payung = self.add("shape.newPath", cup)?;
        self.run("shape.newPath", json!({"layer": payung.0, "space": "comp", "closed": false, "fill": false, "stroke": "#f7f3e8", "strokeWidth": 7,
            "vertices": [[990, 552], [990, 672], [962, 672]], "inTangents": [[0, 0], [0, 0], [0, 20]], "outTangents": [[0, 0], [0, 22], [0, 0]]}))?;
        self.run("layer.centerAnchor", json!({ "layers": [payung.0] }))?;
        self.run("anim.applyBuiltinPreset", json!({"preset": "sway", "layers": [payung.0]}))?;
        self.run("edit.deselectAll", json!({}))?;
        let rain = self.add("layer.newSolid", json!({"name": "Hujan", "color": "#000000"}))?;
        self.fx(rain, "ec.sim.ccrainfall", &[("drops", json!(2600)), ("size", json!(3.2)), ("speed", json!(3200)), ("wind", json!(420)), ("opacity", json!(62)), ("color", json!([0.75, 0.84, 1.0, 1.0]))])?;
        self.run("layer.setBlendMode", json!({"layers": [rain.0], "mode": "Screen"}))?;
        self.run("edit.deselectAll", json!({}))?;
        let title = self.add("layer.newText", json!({"text": "KOTA HUJAN", "font": "Inter", "style": "Bold", "size": 112, "fill": "#ffffff", "tracking": 30, "position": [430, 200], "justify": "center"}))?;
        self.s.set_time(Tick(0));
        self.run("layer.applyTextPreset", json!({"layer": title.0, "preset": "fadeUpCharacters"}))?;
        self.fx(title, "ec.perspective.dropshadow", &[("distance", json!(8)), ("softness", json!(18)), ("opacity", json!(60))])?;
        let sub = self.add("layer.newText", json!({"text": "Bogor, Jawa Barat", "font": "Inter", "style": "Regular", "size": 44, "fill": "#ffd98a", "tracking": 60, "position": [430, 262], "justify": "center"}))?;
        self.keys(sub, "transform/opacity", &[(1.6, json!(0)), (2.6, json!(100))])?;
        self.run("edit.deselectAll", json!({})).map(drop)
    }
}
