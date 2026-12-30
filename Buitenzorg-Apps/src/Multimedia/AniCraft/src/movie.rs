//! The animation being edited: AniCraft's own session, its pictures, playback and files.

use std::path::Path;
use std::sync::Arc;

use anicraft_audio::mix::{MixOptions, Voice, mix};
use anicraft_doc::{DisplayList, Document, Layer, LayerKind, Rgba, player, sample, sound};
use anicraft_engine::{Session, format, vfs};
use anicraft_geom::Affine;
use anicraft_render::{View, render};
use craft_bz_app::bz_win;
use serde_json::{Value as Json, json};

/// Rate of the sound device.
pub const RATE: u32 = 48_000;
/// Sound that is kept waiting ahead of what is heard, in milliseconds.
const AHEAD: u64 = 260;

struct Play {
    since: u64,
    from: u32,
    /// Sound frames sent, counted from the first frame played.
    sent: u64,
    voices: Vec<Voice>,
}

pub struct Movie {
    pub s: Session,
    play: Option<Play>,
    pub looped: bool,
    /// The last picture and what it shows.
    shot: Option<(String, Vec<u8>)>,
    pub draw_ms: u64,
}

/// A short melody for the kite: struck bars on a pentatonic scale, as a WAV file.
fn melody() -> Vec<u8> {
    let rate = 22_050u32;
    let notes: [(f32, f32); 12] =
        [(0.0, 523.25), (0.25, 587.33), (0.5, 659.25), (0.75, 783.99), (1.0, 880.0), (1.25, 783.99), (1.5, 659.25), (1.75, 587.33), (2.0, 659.25), (2.25, 783.99), (2.5, 1046.5), (2.5, 523.25)];
    let mut out = vec![0f32; rate as usize * 3];
    for (at, hz) in notes {
        for (i, v) in out.iter_mut().skip((at * rate as f32) as usize).enumerate() {
            let t = i as f32 / rate as f32;
            let w = std::f32::consts::TAU * hz * t;
            *v += 0.22 * (w.sin() * (-5.0 * t).exp() + 0.35 * (w * 3.93).sin() * (-14.0 * t).exp());
        }
    }
    let n = out.len() as u32 * 2;
    let mut wav = Vec::with_capacity(44 + n as usize);
    wav.extend_from_slice(b"RIFF");
    wav.extend_from_slice(&(36 + n).to_le_bytes());
    wav.extend_from_slice(b"WAVEfmt ");
    wav.extend_from_slice(&16u32.to_le_bytes());
    wav.extend_from_slice(&1u16.to_le_bytes());
    wav.extend_from_slice(&1u16.to_le_bytes());
    wav.extend_from_slice(&rate.to_le_bytes());
    wav.extend_from_slice(&(rate * 2).to_le_bytes());
    wav.extend_from_slice(&2u16.to_le_bytes());
    wav.extend_from_slice(&16u16.to_le_bytes());
    wav.extend_from_slice(b"data");
    wav.extend_from_slice(&n.to_le_bytes());
    for v in out {
        wav.extend_from_slice(&((v.clamp(-1.0, 1.0) * 32_000.0) as i16).to_le_bytes());
    }
    wav
}

impl Movie {
    pub fn new() -> Self {
        // files stay in memory: the engine writes there, and the app hands the bytes on
        vfs::use_memory();
        anicraft_text::Fonts::register(craft_bz_fonts::faces().into_iter().map(Arc::from).collect());
        let mut m = Self { s: Session::new(Document::default()), play: None, looped: true, shot: None, draw_ms: 0 };
        let _ = m.start("kite");
        m
    }

    /// Run a command of the engine.
    pub fn run(&mut self, id: &str, p: Json) -> Result<Json, String> {
        self.s.execute(id, &p).map_err(|e| e.to_string())
    }

    /// Open one of the examples or a template.
    pub fn start(&mut self, what: &str) -> Result<(), String> {
        self.stop();
        match what {
            "kite" => self.kite(),
            "demo" => {
                self.s.replace_document(sample::demo(), None);
                Ok(())
            }
            "arm" => {
                self.s.replace_document(sample::arm(), None);
                Ok(())
            }
            "empty" => {
                self.s.replace_document(Document::default(), None);
                self.run("timeline.resize_span", json!({"frames": 48})).map(drop)
            }
            t => self.run("file.new_from_template", json!({"template": t})).map(drop),
        }
    }

    /// A kite in the wind with a title and a melody, built with the same commands that the interface uses.
    fn kite(&mut self) -> Result<(), String> {
        const LEN: u32 = 72;
        self.s.replace_document(Document::default(), None);
        self.run("doc.set_stage", json!({"width": 1280, "height": 720, "fps": 24, "background": "#7cc4e8"}))?;
        let shape = |id: &str, p: Json| (id.to_string(), p);
        let layers: Vec<(&str, Vec<(String, Json)>)> = vec![
            ("Bukit", vec![
                shape("draw.ellipse", json!({"x": -220, "y": 470, "w": 980, "h": 560, "fill": "#5fa86b", "stroke": null, "object": true})),
                shape("draw.ellipse", json!({"x": 520, "y": 520, "w": 1100, "h": 520, "fill": "#3f8a57", "stroke": null, "object": true})),
                shape("draw.rect", json!({"x": 0, "y": 650, "w": 1280, "h": 70, "fill": "#2f6d45", "stroke": null, "object": true})),
            ]),
            ("Matahari", vec![shape("draw.ellipse", json!({"x": 940, "y": 70, "w": 170, "h": 170, "fill": "#ffd76a", "stroke": "#ffeeb5", "stroke_width": 14, "object": true}))]),
            ("Awan", vec![
                shape("draw.ellipse", json!({"x": 90, "y": 190, "w": 190, "h": 76, "fill": "#ffffff", "stroke": null, "object": true})),
                shape("draw.ellipse", json!({"x": 150, "y": 140, "w": 130, "h": 110, "fill": "#ffffff", "stroke": null, "object": true})),
                shape("draw.ellipse", json!({"x": 220, "y": 178, "w": 170, "h": 84, "fill": "#ffffff", "stroke": null, "object": true})),
            ]),
            ("Layangan", vec![
                shape("draw.path", json!({"d": "M0 90 C-40 170 44 214 4 290 C-30 350 26 386 0 440", "stroke": "#f7f3e8", "stroke_width": 5, "object": true})),
                shape("draw.path", json!({"d": "M0 -110 L82 0 L0 90 Z", "fill": "#f2555a", "stroke": null, "object": true})),
                shape("draw.path", json!({"d": "M0 -110 L-82 0 L0 90 Z", "fill": "#ffb03b", "stroke": null, "object": true})),
                shape("draw.path", json!({"d": "M-82 0 L82 0 M0 -110 L0 90", "stroke": "#6b2430", "stroke_width": 4, "object": true})),
            ]),
            ("Judul", vec![shape("text.create", json!({"text": "Layang-layang", "font": "Inter", "size": 92, "bold": true, "color": "#17324d", "x": 330, "y": 560}))]),
        ];
        for (i, (name, art)) in layers.iter().enumerate() {
            if i > 0 {
                self.run("layer.new", json!({ "name": name }))?;
            } else {
                self.run("layer.rename", json!({ "name": name }))?;
            }
            for (id, p) in art {
                self.run(id, p.clone())?;
            }
            if i > 0 {
                self.run("edit.select_all", json!({ "layers": [self.s.layer.0] }))?;
                self.run("modify.convert_to_symbol", json!({ "name": name, "kind": "graphic" }))?;
            }
            self.run("timeline.resize_span", json!({ "frames": LEN }))?;
        }
        let poses: [(&str, &[(u32, f32, f32, f32, f32)], &str); 4] = [
            ("Matahari", &[(0, 1025.0, 155.0, 1.0, 0.0), (36, 1025.0, 155.0, 1.12, 0.0), (71, 1025.0, 155.0, 1.0, 0.0)], "SineInOut"),
            ("Awan", &[(0, 200.0, 200.0, 1.0, 0.0), (71, 620.0, 170.0, 1.0, 0.0)], "Linear"),
            ("Layangan", &[(0, 360.0, 330.0, 0.9, -14.0), (18, 470.0, 230.0, 1.0, 10.0), (36, 620.0, 270.0, 1.0, -8.0), (54, 740.0, 190.0, 1.05, 14.0), (71, 820.0, 240.0, 1.0, -4.0)], "SineInOut"),
            ("Judul", &[(0, 640.0, -90.0, 1.0, 0.0), (26, 640.0, 610.0, 1.0, 0.0), (71, 640.0, 610.0, 1.0, 0.0)], "BounceOut"),
        ];
        for (name, keys, ease) in poses {
            let layer = self.s.doc.timeline(0).layers.iter().find(|l| l.name == name).map(|l| l.id).ok_or("layer")?;
            self.run("layer.select", json!({ "layer": layer.0 }))?;
            for (frame, ..) in keys.iter().skip(1) {
                self.run("timeline.insert_keyframe", json!({ "frame": frame }))?;
            }
            for (frame, x, y, scale, turn) in keys {
                self.s.set_frame(*frame);
                self.run("edit.select_all", json!({ "layers": [layer.0] }))?;
                self.run("element.set_transform", json!({"x": x, "y": y, "sx": scale, "sy": scale, "rotation": turn}))?;
            }
            for pair in keys.windows(2) {
                self.run("timeline.create_tween", json!({"frame": pair[0].0, "easing": ease}))?;
            }
        }
        self.s.set_frame(0);
        self.run("edit.deselect", json!({}))?;
        vfs::put(Path::new("Melodi.wav"), melody()).map_err(|e| e.to_string())?;
        self.run("file.import", json!({"path": "Melodi.wav"}))?;
        let doc = self.s.doc.clone();
        self.s.replace_document(doc, None);
        if let Some(l) = self.s.doc.timeline(0).layers.iter().find(|l| l.name == "Layangan").map(|l| l.id) {
            self.s.layer = l;
        }
        Ok(())
    }

    /// The stage as `w` x `h` RGBA; `at` maps the stage to the picture. `onion`: neighbours on each side.
    pub fn picture(&mut self, w: u32, h: u32, at: Affine, onion: u32) -> &[u8] {
        let key = format!("{} {} {} {:?} {w} {h} {onion} {}", self.s.revision, self.s.scene, self.s.frame, at.m, self.s.editing.len());
        if !self.shot.as_ref().is_some_and(|s| s.0 == key) {
            let t = bz_win::now_ms();
            let mut dl = DisplayList::default();
            let (now, last) = (self.s.frame, self.s.frame_count().saturating_sub(1));
            let layers = &self.s.doc.timeline(self.s.scene).layers;
            // what lies below the lowest moving layer stands still and is drawn before the ghosts
            let cut = layers.iter().rposition(|l| l.keyframes.len() > 1).map_or(layers.len(), |i| i + 1);
            let plain = onion == 0 || self.play.is_some() || !self.s.editing.is_empty() || layers.iter().any(|l| l.kind == LayerKind::Camera);
            if plain {
                dl.append(self.s.display_list().as_ref().clone());
            } else {
                dl.append(self.part(now, |i, _| i >= cut));
                for d in (1..=onion).rev() {
                    let alpha = 0.42 / d as f32;
                    for (f, tint) in [(now.checked_sub(d * 2), 0x4f8dff), (Some(now + d * 2).filter(|f| *f <= last), 0x4cd07d)] {
                        if let Some(f) = f {
                            dl.append(player::tinted(self.part(f, |_, l| l.keyframes.len() > 1), Rgba::hex(tint), alpha));
                        }
                    }
                }
                dl.append(self.part(now, |i, _| i < cut));
            }
            let px = render(&dl, &View { transform: at, width: w, height: h, background: None }).map(|(p, _)| p.to_rgba8()).unwrap_or_default();
            self.draw_ms = bz_win::now_ms() - t;
            self.shot = Some((key, px));
        }
        self.shot.as_ref().map_or(&[], |s| &s.1)
    }

    /// Frame `f` with only some of the layers.
    fn part(&self, f: u32, keep: impl Fn(usize, &Layer) -> bool) -> DisplayList {
        let mut doc = self.s.doc.clone();
        let scene = self.s.scene;
        let mut i = 0;
        doc.timeline_mut(scene).layers.retain(|l| {
            i += 1;
            keep(i - 1, l)
        });
        anicraft_doc::evaluate_scene(&doc, scene, f)
    }

    pub fn playing(&self) -> bool {
        self.play.is_some()
    }

    pub fn play(&mut self) {
        if self.play.is_some() {
            return self.stop();
        }
        if self.s.frame + 1 >= self.s.frame_count() {
            self.s.set_frame(0);
        }
        self.play = Some(Play { since: bz_win::now_ms(), from: self.s.frame, sent: 0, voices: sound::scene_voices(&self.s.doc, RATE, self.s.scene) });
        self.feed();
    }

    pub fn stop(&mut self) {
        self.play = None;
    }

    fn fps(&self) -> f64 {
        self.s.doc.stage.fps.max(0.1) as f64
    }

    /// Move the playhead with the clock and keep sound waiting; true when the picture changed.
    pub fn follow(&mut self) -> bool {
        let Some(p) = &self.play else { return false };
        let n = self.s.frame_count().max(1);
        let gone = ((bz_win::now_ms() - p.since) as f64 / 1000.0 * self.fps()) as u32;
        let at = p.from + gone;
        if at >= n && !self.looped {
            self.stop();
            self.s.set_frame(n - 1);
            return true;
        }
        self.feed();
        let f = at % n;
        if f == self.s.frame {
            return false;
        }
        self.s.set_frame(f);
        true
    }

    fn feed(&mut self) {
        let (n, fps, scene) = (self.s.frame_count().max(1), self.s.doc.stage.fps, self.s.scene);
        let start = sound::frame_start(u64::from(self.s.doc.scene_start(scene)), fps, RATE);
        let Some(p) = &mut self.play else { return };
        if p.voices.is_empty() {
            return;
        }
        let whole = sound::frame_start(u64::from(n), fps, RATE).max(1);
        let from = sound::frame_start(u64::from(p.from), fps, RATE);
        while bz_win::audio_queued_ms().is_some_and(|ms| ms < AHEAD) {
            // one block never runs over the end of the loop
            let at = (from + p.sent) % whole;
            let len = (whole - at).min(4800) as usize;
            let mut block = vec![0f32; len * 2];
            mix(&p.voices, RATE, MixOptions::default(), start + at, &mut block);
            let pcm: Vec<i16> = block.iter().map(|v| (v.clamp(-1.0, 1.0) * 32_767.0) as i16).collect();
            match bz_win::audio_write(&pcm) {
                Some(took) if took > 0 => p.sent += (took / 2) as u64,
                _ => break,
            }
        }
    }

    pub fn has_sound(&self) -> bool {
        sound::has_sounds(&self.s.doc)
    }

    /// The mixed sound of the whole scene, for tests.
    pub fn mixed(&self, frames: usize) -> Vec<f32> {
        let mut out = vec![0f32; frames * 2];
        mix(&sound::scene_voices(&self.s.doc, RATE, self.s.scene), RATE, MixOptions::default(), 0, &mut out);
        out
    }

    /// Open a file: a document replaces this one, artwork and sound are added to it.
    pub fn open(&mut self, name: &str, bytes: Vec<u8>) -> Result<Json, String> {
        let ext = name.rsplit('.').next().unwrap_or("").to_ascii_lowercase();
        let path = format!("in.{ext}");
        let _ = vfs::remove_file(Path::new(&path));
        vfs::put(Path::new(&path), bytes).map_err(|e| e.to_string())?;
        if matches!(ext.as_str(), "anicraft" | "json" | "lottie" | "fla") {
            self.stop();
            return self.run("file.open", json!({"path": path, "confirm": true}));
        }
        self.run("file.import", json!({ "path": path }))
    }

    /// The document in one of the export formats.
    pub fn export(&mut self, ext: &str, scale: f64) -> Result<Vec<u8>, String> {
        if ext == "anicraft" {
            return format::to_json(&self.s.doc).map(String::into_bytes).map_err(|e| e.to_string());
        }
        let (id, file) = match ext {
            "png" => ("file.export_png", "out.png"),
            "svg" => ("file.export_svg", "out.svg"),
            "gif" => ("file.export_gif", "out.gif"),
            "webp" => ("file.export_webp", "out.webp"),
            "apng" => ("file.export_apng", "out.apng"),
            "json" => ("file.export_lottie", "out.json"),
            "html" => ("file.export_html", "out.html"),
            "sheet" => ("file.export_sprite_sheet", "out.png"),
            _ => return Err(format!(".{ext}?")),
        };
        let _ = vfs::take_written();
        let mut p = json!({"path": file, "confirm": true});
        if matches!(ext, "png" | "gif" | "webp" | "apng" | "sheet") {
            p["scale"] = json!(scale);
        }
        if ext == "json" {
            p["background"] = json!(true);
        }
        self.run(id, p)?;
        vfs::take_written().into_iter().find(|(p, _)| p.to_string_lossy().ends_with(file)).map(|f| f.1).ok_or_else(|| "no file was written".into())
    }
}
