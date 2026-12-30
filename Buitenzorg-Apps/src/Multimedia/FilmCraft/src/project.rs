//! The FilmCraft project: the demo film, edits on it, its sound and picture, and what it exports, all on the
//! upstream `filmcraft-project`, `filmcraft-edit`, `filmcraft-render` and `filmcraft-export` crates.

use std::sync::Arc;

use filmcraft_edit::{Edge, EditCtx, EditError, TrimMode};
use filmcraft_export::{ExportSettings, Format, Progress};
use filmcraft_geom::Vec2;
use filmcraft_media::MediaSource;
use filmcraft_media::generators::{DemoScene, Generator, GeneratorSource};
use filmcraft_project::graphic::{new_shape_layer, new_text_layer};
use filmcraft_project::{
    Caption, CaptionFormat, CaptionTrack, ClipId, EffectInstance, Interpretation, ItemId, ItemKind, Label, MediaClip, MediaRef, Param, ParamValue,
    Project, Sequence, SequenceSettings, TrackId, TrackItem, TrackKind, Transition, TransitionAlign, TransitionId, find_effect,
};
use filmcraft_render::{RenderOptions, SourceMap, render_sequence_rgba8};
use filmcraft_time::{FrameRate, TICKS_PER_SECOND, Tick, TimeRange};

pub const WIDTH: u32 = 1280;
pub const HEIGHT: u32 = 720;
pub const SAMPLE_RATE: u32 = 48_000;
pub const PEAKS_PER_SEC: i64 = 10;
pub const RATE: FrameRate = FrameRate::FPS_24;

pub fn secs(s: f64) -> Tick {
    RATE.snap_nearest(Tick((s * TICKS_PER_SECOND as f64) as i64))
}

/// The scenes the app can place, with the names shown in each language.
pub const SCENES: [(DemoScene, &str, &str); 6] = [
    (DemoScene::OceanSunset, "Laut Senja", "Ocean Sunset"),
    (DemoScene::Forest, "Hutan Kabut", "Misty Forest"),
    (DemoScene::CityNight, "Kota Malam", "City Night"),
    (DemoScene::Aurora, "Aurora", "Aurora"),
    (DemoScene::Dunes, "Gurun", "Dunes"),
    (DemoScene::Plasma, "Neon", "Neon Loop"),
];

/// Transitions the Ribbon offers.
pub const TRANSITIONS: [(&str, &str, &str); 4] =
    [("cross_dissolve", "Larut", "Dissolve"), ("dip_to_black", "Ke Hitam", "To Black"), ("radial_wipe", "Sapu Radial", "Radial Wipe"), ("cross_zoom", "Zoom", "Cross Zoom")];

/// Looks of the color grading effect, by its own index.
pub const LOOKS: [(u32, &str, &str); 6] = [(0, "Asli", "None"), (1, "Teal & Orange", "Teal & Orange"), (2, "Film Hangat", "Warm Film"), (6, "Monokrom", "Mono"), (7, "Jam Emas", "Golden Hour"), (8, "Malam", "Night")];

/// The film with its media: one generated source for each scene.
#[derive(Clone)]
pub struct Film {
    pub project: Project,
    pub seq: ItemId,
    pub sources: SourceMap,
    pub media: [ItemId; 6],
    /// The transparent canvas that titles are drawn on.
    graphic: ItemId,
}

impl Film {
    pub fn sequence(&self) -> &Sequence {
        // made in `new` and never removed
        self.project.sequence(self.seq).unwrap_or_else(|| unreachable!("the film has its sequence"))
    }

    /// To the end of the last picture or sound: subtitles running past it do not make the film longer.
    pub fn duration(&self) -> Tick {
        self.sequence().export_end(Tick::ZERO)
    }

    pub fn find(&self, clip: ClipId) -> Option<(TrackId, &TrackItem)> {
        self.sequence().find_item(clip)
    }

    /// The clip with the picture shown at `t` on the lowest video track.
    pub fn picture_at(&self, t: Tick) -> Option<ClipId> {
        self.sequence().video_tracks.first()?.item_at(t).map(|i| i.id)
    }

    pub fn clip_count(&self) -> usize {
        self.sequence().all_tracks().map(|t| t.items.len()).sum()
    }

    /// "Senja di Kota Hujan": four scenes with dissolves, a title, a lower third, a grade, subtitles and sound.
    pub fn new(id_lang: bool) -> Self {
        let t = |id: &'static str, en: &'static str| if id_lang { id } else { en };
        let name = t("Senja di Kota Hujan", "Dusk in the Rain City");
        let mut project = Project::new(name);
        let mut sources = SourceMap::default();
        let media = SCENES.map(|(scene, id, en)| {
            let src = GeneratorSource::new(Generator::Demo(scene), WIDTH, HEIGHT, RATE, secs(30.0)).with_name(t(id, en));
            let clip = MediaClip {
                media: MediaRef::Generator(Generator::Demo(scene)),
                info: src.info().clone(),
                interpret: Interpretation::default(),
                mark_in: None,
                mark_out: None,
                markers: Vec::new(),
                offline: false,
                proxy: None,
                proxy_made_from: None,
                identity: None,
                last_read: None,
            };
            let item = project.add_item(t(id, en), Label::Iris, ItemKind::Media(Box::new(clip)), None);
            sources.0.insert(item, Arc::new(src));
            item
        });
        let graphic = project.add_item(t("Judul", "Title"), Label::Rose, ItemKind::Graphic { width: WIDTH, height: HEIGHT, rate: RATE }, None);
        let settings = SequenceSettings { width: WIDTH, height: HEIGHT, frame_rate: RATE, sample_rate: SAMPLE_RATE, preset: "HD 720p 24".into(), ..Default::default() };
        let seq = project.new_sequence(name, settings, 2, 1, None);
        let mut film = Self { project, seq, sources, media, graphic };

        let mut cuts = Vec::new();
        for (i, len) in [(0, 6.0), (1, 5.0), (2, 6.0), (3, 7.0)] {
            // the source starts two seconds in, so that transitions have material on both sides
            let at = film.duration();
            cuts.push(film.place_scene(i, at, secs(2.0), secs(len)));
        }
        for (a, b) in [(0, "cross_dissolve"), (1, "cross_dissolve"), (2, "dip_to_black")] {
            film.add_transition(cuts[a], b, secs(1.0));
        }
        film.grade(cuts[1], &[("contrast", 14.0), ("saturation", 116.0), ("temperature", -8.0)], Some(1));
        film.grade(cuts[2], &[("exposure", 0.3), ("vignette_amount", -1.6)], None);

        let title = film.place_title(t("SENJA DI KOTA HUJAN", "DUSK IN THE RAIN CITY"), t("Sebuah film pendek", "A short film"), secs(0.75), secs(4.0));
        film.fade(title, secs(0.6));
        let lower = film.place_lower_third(t("Kebun Raya", "Botanic Garden"), t("Pagi berkabut", "Misty morning"), secs(6.8), secs(3.4));
        film.fade(lower, secs(0.4));

        let lines = [
            (1.0, 3.6, t("Sore itu, matahari turun pelan-pelan.", "That afternoon, the sun went down slowly.")),
            (6.6, 3.8, t("Kabut masuk dari sela pepohonan.", "Mist came in between the trees.")),
            (11.8, 4.4, t("Lalu kota menyala, satu lampu demi satu.", "Then the city lit up, one lamp at a time.")),
            (18.6, 4.6, t("Malamnya, langit ikut menari.", "That night, the sky danced along.")),
        ];
        let mut track = CaptionTrack::new(TrackId(film.project.alloc_id()), t("Subtitel", "Subtitles").into(), CaptionFormat::Subtitle);
        track.language = t("id", "en").into();
        track.style.size = 46.0;
        for (at, len, text) in lines {
            let id = ClipId(film.project.alloc_id());
            track.captions.push(Caption { id, start: secs(at), duration: secs(len), text: text.into(), speaker: None, cue_id: None, settings: String::new() });
        }
        film.edit_seq(|s| {
            s.caption_tracks.push(track);
            // the generated sound is a steady tone bed: keep it in the background
            s.audio_tracks[0].volume_db = -8.0;
        });
        film
    }

    fn edit_seq<R>(&mut self, f: impl FnOnce(&mut Sequence) -> R) -> Option<R> {
        self.project.sequence_mut(self.seq).map(f)
    }

    /// Run an edit of `filmcraft-edit` with fresh ids and the lengths of the media.
    fn edit<R>(&mut self, f: impl FnOnce(&mut Sequence, &mut EditCtx) -> filmcraft_edit::Result<R>) -> Result<R, String> {
        let lengths: Vec<(ItemId, Tick)> = self.media.iter().filter_map(|&id| self.project.item(id).map(|i| (id, i.duration()))).collect();
        let duration = move |id: ItemId| lengths.iter().find(|l| l.0 == id).map(|l| l.1);
        let start = |_: ItemId| Tick::ZERO;
        let mut next = self.project.alloc_id();
        let mut seq = self.sequence().clone();
        let mut ctx = EditCtx { next_id: &mut next, media_duration: &duration, media_start: &start, min_duration: RATE.frame_duration() };
        let out = f(&mut seq, &mut ctx).map_err(|e| e.to_string())?;
        while self.project.alloc_id() < next {}
        self.edit_seq(|s| *s = seq);
        Ok(out)
    }

    /// Put a scene with its sound on the first tracks. Returns the picture clip.
    pub fn place_scene(&mut self, scene: usize, at: Tick, from: Tick, len: Tick) -> ClipId {
        let item = self.media[scene.min(5)];
        let range = TimeRange::new(from, len);
        let (v, a) = (self.sequence().video_tracks[0].id, self.sequence().audio_tracks[0].id);
        let link = self.project.alloc_id();
        let mut placed = Vec::new();
        for (track, kind) in [(v, TrackKind::Video), (a, TrackKind::Audio)] {
            if let Some(mut clip) = self.project.make_track_item(item, kind, at, range, RATE) {
                clip.link = Some(link);
                placed.push((track, clip));
            }
        }
        self.edit(|s, ctx| filmcraft_edit::overwrite(s, placed, ctx)).ok().and_then(|ids| ids.first().copied()).unwrap_or(ClipId(0))
    }

    fn place_layers(&mut self, layers: Vec<EffectInstance>, at: Tick, len: Tick) -> ClipId {
        let track = self.sequence().video_tracks[1].id;
        let Some(mut clip) = self.project.make_track_item(self.graphic, TrackKind::Video, at, TimeRange::new(Tick::ZERO, len), RATE) else { return ClipId(0) };
        clip.effects.extend(layers);
        filmcraft_project::graphic::ensure_layer_uids(&mut clip.effects);
        self.edit(|s, ctx| filmcraft_edit::overwrite(s, vec![(track, clip)], ctx)).ok().and_then(|ids| ids.first().copied()).unwrap_or(ClipId(0))
    }

    pub fn place_title(&mut self, title: &str, sub: &str, at: Tick, len: Tick) -> ClipId {
        // in the upper third, clear of the middle of the picture and of the subtitles
        let (cx, y) = (WIDTH as f64 / 2.0, HEIGHT as f64 * 0.27);
        let mut line = new_shape_layer(0, Vec2::new(cx, y + 30.0), Vec2::new(150.0, 5.0), Vec::new());
        set(&mut line, "fill_color", ParamValue::Color([1.0, 0.72, 0.28, 1.0]));
        let text = |s: &str, y: f64, size: f64, style: &str| {
            let mut e = new_text_layer(s, Vec2::new(cx, y), size);
            set(&mut e, "align", ParamValue::Choice(1));
            set(&mut e, "font", ParamValue::Text("Inter".into()));
            set(&mut e, "font_style", ParamValue::Text(style.into()));
            e
        };
        self.place_layers(vec![line, text(title, y, 76.0, "Bold"), text(sub, y + 78.0, 34.0, "Medium")], at, len)
    }

    pub fn place_lower_third(&mut self, title: &str, sub: &str, at: Tick, len: Tick) -> ClipId {
        let y = HEIGHT as f64 - 214.0;
        let mut back = new_shape_layer(0, Vec2::new(262.0, y), Vec2::new(384.0, 104.0), Vec::new());
        set(&mut back, "fill_color", ParamValue::Color([0.04, 0.05, 0.08, 0.72]));
        let mut mark = new_shape_layer(0, Vec2::new(74.0, y), Vec2::new(8.0, 104.0), Vec::new());
        set(&mut mark, "fill_color", ParamValue::Color([0.94, 0.27, 0.27, 1.0]));
        let text = |s: &str, dy: f64, size: f64, style: &str| {
            let mut e = new_text_layer(s, Vec2::new(98.0, y + dy), size);
            set(&mut e, "font", ParamValue::Text("Inter".into()));
            set(&mut e, "font_style", ParamValue::Text(style.into()));
            e
        };
        self.place_layers(vec![back, mark, text(title, -4.0, 38.0, "Bold"), text(sub, 34.0, 24.0, "Regular")], at, len)
    }

    /// Fade a clip in and out with keyframes on its opacity.
    pub fn fade(&mut self, clip: ClipId, len: Tick) {
        self.edit_seq(|s| {
            let Some((_, it)) = s.find_item_mut(clip) else { return };
            let (from, to) = (it.source_in, it.source_in + it.duration);
            if let Some(p) = it.effect_mut("opacity").and_then(|e| e.param_mut("opacity")) {
                for (t, v) in [(from, 0.0), (from + len, 100.0), (to - len, 100.0), (to, 0.0)] {
                    p.put_keyframe(t, ParamValue::Float(v));
                }
            }
        });
    }

    /// A transition over the cut at the end of `clip`; with no neighbour there, a fade out of the clip.
    pub fn add_transition(&mut self, clip: ClipId, effect: &str, len: Tick) -> bool {
        let Some(def) = find_effect(effect) else { return false };
        let Some((track, it)) = self.find(clip) else { return false };
        let (from, cut) = (it.id, it.end());
        let to = self.sequence().track(track).and_then(|t| t.items.iter().find(|i| i.start == cut)).map(|i| i.id);
        let start = if to.is_some() { cut - Tick(len.0 / 2) } else { cut - len };
        let align = if to.is_some() { TransitionAlign::CenterAtCut } else { TransitionAlign::EndAtCut };
        let tr = Transition { id: TransitionId(0), effect: def.instance(), start: RATE.snap_nearest(start), duration: len, from: Some(from), to, align, reverse: false };
        self.edit(|s, ctx| filmcraft_edit::add_transition(s, track, tr, ctx)).is_ok()
    }

    /// The color grading effect of a clip.
    pub fn grading(&self, clip: ClipId) -> Option<&EffectInstance> {
        self.find(clip)?.1.effect("lumetri")
    }

    pub fn grade_value(&self, clip: ClipId, param: &str) -> f64 {
        let default = if param == "saturation" { 100.0 } else { 0.0 };
        self.grading(clip).and_then(|e| e.param(param)).and_then(|p| p.value.as_f64()).unwrap_or(default)
    }

    pub fn look(&self, clip: ClipId) -> u32 {
        match self.grading(clip).and_then(|e| e.param("look")).map(|p| &p.value) {
            Some(ParamValue::Choice(i)) => *i,
            _ => 0,
        }
    }

    /// Set grading values, adding the effect when the clip has none.
    pub fn grade(&mut self, clip: ClipId, values: &[(&str, f64)], look: Option<u32>) -> bool {
        self.edit_seq(|s| {
            let Some((_, it)) = s.find_item_mut(clip) else { return false };
            if it.effect("lumetri").is_none() {
                let Some(def) = find_effect("lumetri") else { return false };
                it.effects.push(def.instance());
            }
            let Some(e) = it.effect_mut("lumetri") else { return false };
            for (k, v) in values {
                set(e, k, ParamValue::Float(*v));
            }
            if let Some(l) = look {
                set(e, "look", ParamValue::Choice(l));
            }
            true
        })
        .unwrap_or(false)
    }

    pub fn clear_grade(&mut self, clip: ClipId) {
        self.edit_seq(|s| {
            if let Some((_, it)) = s.find_item_mut(clip) {
                it.effects.retain(|e| e.effect != "lumetri");
            }
        });
    }

    /// Cut every track at `t`.
    pub fn razor(&mut self, t: Tick) -> usize {
        let tracks: Vec<TrackId> = self.sequence().all_tracks().map(|t| t.id).collect();
        self.edit(|s, ctx| Ok(filmcraft_edit::razor(s, &tracks, t, ctx))).map_or(0, |v| v.len())
    }

    /// A clip and the clips linked to it.
    pub fn linked(&self, clip: ClipId) -> Vec<ClipId> {
        let link = self.find(clip).and_then(|c| c.1.link);
        let mut out = vec![clip];
        if link.is_some() {
            out.extend(self.sequence().all_tracks().flat_map(|t| &t.items).filter(|i| i.link == link && i.id != clip).map(|i| i.id));
        }
        out
    }

    /// Remove a clip with its sound; `ripple` closes the gap.
    pub fn delete(&mut self, clip: ClipId, ripple: bool) -> Result<(), String> {
        let items = self.linked(clip);
        let range = self.find(clip).map(|c| TimeRange::new(c.1.start, c.1.duration)).ok_or("no clip")?;
        self.edit(|s, ctx| {
            if ripple {
                let mut closed = s.clone();
                match filmcraft_edit::ripple_delete_items(&mut closed, &items) {
                    Ok(_) => *s = closed,
                    // a title or another clip is in the way: this stretch of time goes from every track
                    Err(EditError::SyncLockConflict(_)) => {
                        let tracks: Vec<TrackId> = s.all_tracks().map(|t| t.id).collect();
                        filmcraft_edit::extract(s, &tracks, range, ctx);
                    }
                    Err(e) => return Err(e),
                }
                Ok(())
            } else {
                filmcraft_edit::delete_items(s, &items);
                Ok(())
            }
        })
    }

    /// Move a clip, with its sound, to start at `to`.
    pub fn move_to(&mut self, clip: ClipId, to: Tick) -> Result<(), String> {
        let from = self.find(clip).ok_or("no clip")?.1.start;
        let delta = to.max(Tick::ZERO) - from;
        let moves: Vec<_> = self.linked(clip).iter().filter_map(|&id| self.find(id).map(|(t, i)| (id, t, i.start + delta))).collect();
        self.edit(|s, ctx| filmcraft_edit::move_items(s, &moves, false, ctx))
    }

    /// Move an edge of a clip and of its sound by `delta`. Returns how far it went.
    pub fn trim(&mut self, clip: ClipId, edge: Edge, delta: Tick) -> Result<Tick, String> {
        let items = self.linked(clip);
        self.edit(|s, ctx| {
            let mut went = Tick::ZERO;
            for id in items {
                went = filmcraft_edit::trim(s, id, edge, TrimMode::Regular, delta, ctx)?;
            }
            Ok(went)
        })
    }

    pub fn set_speed(&mut self, clip: ClipId, speed: f64) -> Result<(), String> {
        let items = self.linked(clip);
        self.edit(|s, ctx| filmcraft_edit::set_speed_group(s, &items, speed, false, true, ctx))
    }

    // ---- picture and sound -----------------------------------------------------------------------

    /// The picture at `t`, `scale` times the size of the film.
    pub fn frame(&self, t: Tick, scale: f32, effects: bool, captions: bool) -> (usize, usize, Vec<u8>) {
        let opts = RenderOptions { scale, effects, captions, ..Default::default() };
        render_sequence_rgba8(&self.project, self.seq, t, opts, &self.sources)
    }

    /// `frames` stereo samples from sample `start`.
    pub fn sound(&self, start: i64, frames: usize) -> [Vec<f32>; 2] {
        let b = filmcraft_render::audio::mix_sequence(&self.project, self.sequence(), start, frames, &self.sources);
        let mut ch = b.channels.into_iter();
        let left = ch.next().unwrap_or_default();
        let right = ch.next().unwrap_or_else(|| left.clone());
        [left, right]
    }

    /// Loudness of a source: the peak of a short stretch, [`PEAKS_PER_SEC`] times a second.
    pub fn source_peaks(&self, item: ItemId) -> Vec<f32> {
        let Some(src) = self.sources.0.get(&item) else { return Vec::new() };
        let n = (src.info().duration.seconds() * PEAKS_PER_SEC as f64) as i64;
        let step = SAMPLE_RATE as i64 / PEAKS_PER_SEC;
        (0..n).map(|i| src.audio(i * step, 320, SAMPLE_RATE).map_or(0.0, |b| b.channels.iter().flatten().fold(0f32, |m, v| m.max(v.abs())))).collect()
    }

    /// Take a project saved by [`Project::to_json`]. Its media are generators, so nothing else is needed.
    pub fn open(&mut self, json: &str) -> Result<(), String> {
        let project = Project::from_json(json)?;
        let seq = project.items.iter().find(|(_, i)| matches!(i.kind, ItemKind::Sequence(_))).map(|(id, _)| *id).ok_or("the project has no sequence")?;
        let graphic = project.items.iter().find(|(_, i)| matches!(i.kind, ItemKind::Graphic { .. })).map(|(id, _)| *id).ok_or("the project has no title item")?;
        let mut sources = SourceMap::default();
        let mut media = [ItemId(0); 6];
        for (id, item) in &project.items {
            let ItemKind::Media(m) = &item.kind else { continue };
            let MediaRef::Generator(g @ Generator::Demo(scene)) = &m.media else { return Err(format!("'{}' is not one of the built-in scenes", item.name)) };
            let Some(slot) = SCENES.iter().position(|s| s.0 == *scene) else { continue };
            media[slot] = *id;
            sources.0.insert(*id, Arc::new(GeneratorSource::new(g.clone(), WIDTH, HEIGHT, RATE, secs(30.0)).with_name(&item.name)));
        }
        if media.contains(&ItemId(0)) || project.sequence(seq).is_none_or(|s| s.video_tracks.len() < 2 || s.audio_tracks.is_empty()) {
            return Err("this is not a FilmCraft for Buitenzorg OS project".into());
        }
        *self = Self { project, seq, sources, media, graphic };
        Ok(())
    }

    /// Render a stretch of the film to a file. `scale` 1.0 is 1280 x 720.
    pub fn export(&self, format: Format, path: &str, range: TimeRange, scale: f32) -> Result<u64, String> {
        let audio = matches!(format, Format::Mjpeg | Format::Wav);
        let settings = ExportSettings { format, path: path.into(), range: Some(range), scale, include_audio: audio, quality: 80, burn_captions: true, max_threads: 1, ..Default::default() };
        let progress = Progress::default();
        filmcraft_export::export(&Arc::new(self.project.clone()), self.seq, &settings, &self.sources, &progress).map_err(|e| e.to_string())?;
        std::fs::metadata(path).map(|m| m.len()).map_err(|e| e.to_string())
    }
}

pub fn set(e: &mut EffectInstance, id: &str, v: ParamValue) {
    e.params.insert(id.into(), Param::new(v));
}
