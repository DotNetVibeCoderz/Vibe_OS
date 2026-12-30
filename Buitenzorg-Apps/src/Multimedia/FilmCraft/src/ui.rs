//! FilmCraft UI on `craft-bz-ui` (5-Tab Office Ribbon + Phone/Tablet/Desktop/TV chrome): the program monitor,
//! the timeline and the color room over one `filmcraft-project` sequence, drawn by the `filmcraft-render` engine.

use std::collections::HashMap;

use craft_bz_fonts::FontPair;
use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn, RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec,
    RibbonState, RibbonTab, TextPainter, render_ribbon_chrome, save_document,
};
use filmcraft_edit::Edge;
use filmcraft_export::Format;
use filmcraft_media::FrameRequest;
use filmcraft_project::{ClipId, ItemId, TrackKind};
use filmcraft_scopes::{Params, Signal, Vectorscope, WaveformType, Waveform, histogram, targets, vectorscope_yuv, waveform};
use filmcraft_time::{Tick, TimeRange};

use crate::bz_win::{self, KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_RIGHT, KEY_UP};
use crate::i18n::{Lang, edit_error};
use crate::pace::{Preview, SoundSpeed};
use crate::project::{Film, HEIGHT, LOOKS, PEAKS_PER_SEC, RATE, SAMPLE_RATE, SCENES, TRANSITIONS, WIDTH, secs};

const UNDO_LIMIT: usize = 40;
/// Stereo samples mixed at a time.
const BLOCK: usize = 4096;
/// The most sound kept queued in the OS, which holds two seconds for each program, and mixed ahead of that.
const AHEAD_MS: u64 = 1800;
const KEEP_MS: u64 = 60_000;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum View {
    Edit,
    Color,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ExportKind {
    Mov,
    Gif,
    Png,
    Wav,
    Project,
}

#[derive(Clone, Copy, Debug)]
pub enum Action {
    ToggleDrawer,
    CloseDrawer,
    ToggleTheme,
    ToggleLang,
    CycleDevice,
    SetDevice(DeviceOverride),
    Reset,
    Export(ExportKind),
    Play,
    Rewind,
    Frame(i64),
    Cut(i32),
    Undo,
    Redo,
    Select(ClipId),
    SelectStep(i32),
    Razor,
    Delete(bool),
    Trim(i64),
    Speed(u32),
    Transition(usize),
    AddScene(usize),
    AddTitle,
    ToggleTrack(filmcraft_project::TrackId),
    Look(u32),
    Grade(&'static str, i32),
    ClearGrade,
    SetView(View),
    ToggleCaptions,
    ToggleEffects,
    ZoomIn,
    ZoomOut,
    ZoomReset,
}

/// What a drag with the left button is doing.
#[derive(Clone, Copy)]
enum Drag {
    /// Moving a clip. `grab`: time between the clip's start and the pointer.
    Move { clip: ClipId, grab: Tick, saved: bool },
    /// Moving an edge of a clip.
    Trim { clip: ClipId, edge: Edge, saved: bool },
    /// Moving a grading slider.
    Slider { param: &'static str, area: Rect, saved: bool },
    Playhead,
}

struct Snapshot {
    film: Film,
    sel: Option<ClipId>,
}

/// The picture on the monitor, kept until something in it changes.
struct Picture {
    w: usize,
    h: usize,
    rgba: Vec<u8>,
    key: (Tick, u32, bool, bool, u64),
}

/// The grading sliders: parameter, range either side of the middle, names.
const SLIDERS: [(&str, f64, &str, &str); 5] = [
    ("exposure", 3.0, "Eksposur", "Exposure"),
    ("contrast", 100.0, "Kontras", "Contrast"),
    ("temperature", 100.0, "Suhu", "Temperature"),
    ("saturation", 100.0, "Saturasi", "Saturation"),
    ("vignette_amount", 5.0, "Vinyet", "Vignette"),
];

pub struct FilmCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub film: Film,
    pub sel: Option<ClipId>,
    pub view: View,
    pub zoom_pct: i32,
    pub playing: bool,
    /// Where the playhead is.
    pub pos: Tick,
    pub captions: bool,
    pub effects: bool,
    pub ribbon: RibbonState,
    pub status_msg: String,
    /// Milliseconds the last picture took.
    pub render_ms: u64,
    /// Pictures shown and the time they took since playback started.
    pub shown: (u32, u64),
    /// There is a sound card that takes a stream.
    pub audible: bool,
    edited: bool,
    /// Counts changes of the film, so that the picture knows when it is old.
    version: u64,
    /// The next sample to mix, and what is mixed but not taken by the OS.
    sample: i64,
    pending: Vec<i16>,
    /// How much of `pending` the OS has, and the version of the film that is in it.
    sent: usize,
    mixed: u64,
    /// There is enough sound to play without a break.
    rolling: bool,
    /// How often the OS ran out of sound while the film played.
    pub dry: u32,
    speed: SoundSpeed,
    pub preview: Preview,
    /// How long the last picture took, with the whole window.
    picture_ms: u64,
    /// Wall clock and playhead when playback started.
    clock: (u64, Tick),
    /// First tick shown when zoomed in, and the playhead it was last moved for.
    scroll: i64,
    followed: Tick,
    picture: Option<Picture>,
    thumbs: HashMap<(ItemId, i64), (usize, usize, Vec<u8>)>,
    /// Loudness along each source, and its peak.
    waves: HashMap<ItemId, (Vec<f32>, f32)>,
    undo: Vec<Snapshot>,
    redo: Vec<Snapshot>,
    drag: Option<Drag>,
    lane: Rect,
    clips: Vec<(ClipId, Rect)>,
    sliders: Vec<(&'static str, Rect)>,
    fonts: FontPair,
    ribbon_hits: Vec<(Rect, RibbonHit<Action>)>,
    hits: Vec<(Rect, Action)>,
}

fn mix(a: [u8; 3], b: [u8; 3], t: f32) -> [u8; 3] {
    std::array::from_fn(|i| (a[i] as f32 + (b[i] as f32 - a[i] as f32) * t) as u8)
}

/// `HH:MM:SS:FF`
pub fn timecode(t: Tick) -> String {
    let f = RATE.frame_at(t.max(Tick::ZERO));
    format!("{:02}:{:02}:{:02}:{:02}", f / 86_400, f / 1440 % 60, f / 24 % 60, f % 24)
}

impl FilmCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        let film = Film::new(!lang.is_en());
        let sel = film.picture_at(Tick::ZERO);
        Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark,
            film,
            sel,
            view: View::Edit,
            zoom_pct: 100,
            playing: false,
            pos: secs(2.5),
            captions: true,
            effects: true,
            ribbon: RibbonState::default(),
            status_msg: lang.t("Siap — tekan Spasi untuk memutar", "Ready — press Space to play").into(),
            render_ms: 0,
            shown: (0, 0),
            audible: false,
            edited: false,
            version: 0,
            sample: 0,
            pending: Vec::new(),
            sent: 0,
            mixed: 0,
            rolling: false,
            dry: 0,
            speed: SoundSpeed::default(),
            preview: Preview::default(),
            picture_ms: 0,
            clock: (0, Tick::ZERO),
            scroll: 0,
            followed: Tick(-1),
            picture: None,
            thumbs: HashMap::new(),
            waves: HashMap::new(),
            undo: Vec::new(),
            redo: Vec::new(),
            drag: None,
            lane: Rect::new(0, 0, 1, 1),
            clips: Vec::new(),
            sliders: Vec::new(),
            fonts: FontPair::new(),
            ribbon_hits: Vec::with_capacity(64),
            hits: Vec::with_capacity(96),
        }
    }

    pub fn device_class(&self) -> DeviceClass {
        self.ribbon.device_override.resolve(self.width, self.height)
    }

    pub fn set_device_override(&mut self, ov: DeviceOverride) {
        self.ribbon.device_override = ov;
        self.ribbon.drawer_open = false;
    }

    pub fn set_ribbon_tab(&mut self, tab: usize) {
        self.ribbon.active_tab = tab.min(4);
        self.ribbon.phone_page = 0;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        if w > 0 && h > 0 {
            self.width = w;
            self.height = h;
            self.framebuffer.resize((w as usize) * (h as usize) * 4, 0);
        }
    }

    // ---- history ---------------------------------------------------------------------------------

    fn snapshot(&mut self) {
        if self.undo.len() >= UNDO_LIMIT {
            self.undo.remove(0);
        }
        self.undo.push(Snapshot { film: self.film.clone(), sel: self.sel });
        self.redo.clear();
        self.edited = true;
        self.version += 1;
    }

    /// An edit changed nothing: take its undo step back.
    fn forget(&mut self) {
        self.undo.pop();
    }

    fn step(&mut self, back: bool) {
        let from = if back { &mut self.undo } else { &mut self.redo };
        let Some(s) = from.pop() else {
            self.status_msg = self.lang.t("Tidak ada langkah lagi", "Nothing more to step through").into();
            return;
        };
        let now = Snapshot { film: std::mem::replace(&mut self.film, s.film), sel: std::mem::replace(&mut self.sel, s.sel) };
        if back { self.redo.push(now) } else { self.undo.push(now) }
        self.version += 1;
        self.status_msg = format!("{} ({} / {})", if back { "Undo" } else { "Redo" }, self.undo.len(), self.redo.len());
    }

    fn load_film(&mut self) {
        self.film = Film::new(!self.lang.is_en());
        self.sel = self.film.picture_at(self.pos).or_else(|| self.film.picture_at(Tick::ZERO));
        self.edited = false;
        self.version += 1;
        self.undo.clear();
        self.redo.clear();
        self.thumbs.clear();
        self.waves.clear();
    }

    /// Run an edit with an undo step; `Err` puts everything back and shows why.
    fn edit(&mut self, f: impl FnOnce(&mut Film) -> Result<String, String>) {
        self.snapshot();
        match f(&mut self.film) {
            Ok(m) => self.status_msg = m,
            Err(e) => {
                self.forget();
                self.status_msg = format!("{}: {}", self.lang.t("Tidak bisa", "Not possible"), edit_error(self.lang, &e));
            }
        }
    }

    // ---- playback --------------------------------------------------------------------------------

    pub fn end(&self) -> Tick {
        self.film.duration()
    }

    fn sample_of(t: Tick) -> i64 {
        (t.seconds() * SAMPLE_RATE as f64) as i64
    }

    pub fn seek(&mut self, t: Tick) {
        self.pos = RATE.snap_nearest(t.clamp(Tick::ZERO, self.end()));
        self.restart_clock();
    }

    fn restart_clock(&mut self) {
        self.clock = (bz_win::now_ms(), self.pos);
        self.sample = Self::sample_of(self.pos);
        self.pending.clear();
        self.sent = 0;
        self.rolling = false;
    }

    /// Mix the next stretch of sound.
    fn mix_ahead(&mut self, end: i64) {
        let n = BLOCK.min((end - self.sample).max(0) as usize);
        let t0 = bz_win::now_ms();
        let more = self.pcm(self.sample, n);
        self.speed.add((bz_win::now_ms() - t0) as f64, n as f64 * 1000.0 / SAMPLE_RATE as f64);
        self.pending.extend(more);
        self.sample += n as i64;
    }

    /// Milliseconds of sound that are mixed and not handed to the OS yet.
    fn pending_ms(&self) -> u64 {
        (self.pending.len() - self.sent) as u64 / 2 * 1000 / SAMPLE_RATE as u64
    }

    /// Whether mixing takes a good part of this computer's time (or is not measured yet).
    fn slow(&self) -> bool {
        self.speed.load().is_none_or(|l| l > 0.25)
    }

    /// Give the OS mixed sound to last through the next picture and the mixing; returns how much it holds then.
    fn hand_over(&mut self, mut queued: u64) -> u64 {
        // no picture was measured yet: a slow computer needs long for it
        let ahead = if self.picture_ms == 0 && self.slow() { AHEAD_MS } else { (self.picture_ms * 3 + 250).clamp(300, AHEAD_MS) };
        while queued < ahead && self.sent < self.pending.len() {
            let upto = (self.sent + 2 * BLOCK).min(self.pending.len());
            match bz_win::audio_write(&self.pending[self.sent..upto]) {
                Some(0) | None => break,
                Some(took) => {
                    self.sent += took;
                    queued += took as u64 / 2 * 1000 / SAMPLE_RATE as u64;
                }
            }
        }
        queued
    }

    /// Keep the sound going and move the playhead. Call it often; returns true when there is a new frame to show.
    pub fn tick(&mut self) -> bool {
        if !self.playing {
            return false;
        }
        let end = Self::sample_of(self.end());
        let queued = bz_win::audio_queued_ms();
        self.audible = queued.is_some();
        let now = if let Some(mut queued) = queued {
            if queued == 0 {
                // the start, or the mixing fell behind
                self.dry += self.rolling as u32;
                self.rolling = false;
            }
            if self.mixed != self.version {
                // the film changed: mix again what the OS does not have yet
                self.sample -= (self.pending.len() - self.sent) as i64 / 2;
                self.pending.clear();
                self.sent = 0;
                self.mixed = self.version;
            }
            if self.rolling {
                // first what is ready: the queue must not run out while more is mixed
                queued = self.hand_over(queued);
            }
            // a slow computer mixes ahead as much as it can, in as much time as the last picture took
            let keep = if self.slow() { KEEP_MS } else { 2 * AHEAD_MS };
            let (t0, share) = (bz_win::now_ms(), if self.rolling { self.picture_ms.clamp(10, 250) } else { 250 });
            while self.sample < end && self.pending_ms() < keep && (self.pending_ms() + queued < 300 || bz_win::now_ms() - t0 < share) {
                self.mix_ahead(end);
            }
            if !self.rolling {
                let left = (end - self.sample) as f64 * 1000.0 / SAMPLE_RATE as f64;
                let ready = if self.pending_ms() >= KEEP_MS { 1.0 } else { self.speed.ready(self.pending_ms() as f64, left) };
                self.rolling = ready >= 1.0;
                let l = self.lang;
                self.status_msg = if self.rolling { l.t("Memutar", "Playing").into() } else { format!("{} {:.0}%", l.t("Menyiapkan suara", "Preparing the sound"), ready * 100.0) };
                if !self.rolling {
                    return true;
                }
            }
            queued = self.hand_over(queued);
            // what is mixed or queued has not been heard yet
            let heard = self.sample - (self.pending.len() - self.sent) as i64 / 2 - queued as i64 * SAMPLE_RATE as i64 / 1000;
            if self.sent > 1 << 20 || self.sent == self.pending.len() {
                self.pending.drain(..self.sent);
                self.sent = 0;
            }
            secs(heard.max(0) as f64 / SAMPLE_RATE as f64)
        } else {
            self.clock.1 + secs((bz_win::now_ms() - self.clock.0) as f64 / 1000.0)
        };
        let at = now.clamp(self.pos, self.end());
        if at >= self.end() {
            self.playing = false;
            self.status_msg = self.lang.t("Selesai", "The end").into();
        }
        let moved = RATE.frame_at(at) != RATE.frame_at(self.pos) || !self.playing;
        if moved {
            self.pos = RATE.snap_nearest(at);
        }
        moved
    }

    /// The window was drawn and shown in `ms` milliseconds.
    pub fn picture_shown(&mut self, ms: u64) {
        if self.playing && (self.rolling || !self.audible) {
            self.picture_ms = ms;
            self.preview.shown(ms, self.render_ms);
        }
    }

    fn pcm(&self, start: i64, n: usize) -> Vec<i16> {
        let [l, r] = self.film.sound(start, n);
        let to = |v: &f32| (v.clamp(-1.0, 1.0) * 32767.0) as i16;
        l.iter().zip(&r).flat_map(|(l, r)| [to(l), to(r)]).collect()
    }

    // ---- actions ---------------------------------------------------------------------------------

    fn clip_name(&self, id: ClipId) -> String {
        self.film.find(id).map(|c| c.1.name.clone()).unwrap_or_default()
    }

    /// The selected clip if it still exists.
    fn selected(&mut self) -> Option<ClipId> {
        let sel = self.sel.filter(|&s| self.film.find(s).is_some());
        if sel.is_none() {
            self.status_msg = self.lang.t("Pilih klip dulu", "Select a clip first").into();
        }
        sel
    }

    /// The starts and ends of the picture clips.
    pub fn cuts(&self) -> Vec<Tick> {
        let mut out: Vec<Tick> = self.film.sequence().video_tracks[0].items.iter().flat_map(|i| [i.start, i.end()]).collect();
        out.push(Tick::ZERO);
        out.sort();
        out.dedup();
        out
    }

    pub fn apply_action(&mut self, action: Action) {
        let l = self.lang;
        match action {
            Action::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
            Action::CloseDrawer => self.ribbon.drawer_open = false,
            Action::ToggleTheme => self.dark = !self.dark,
            Action::ToggleLang => {
                self.lang = l.toggle();
                if !self.edited {
                    self.load_film();
                }
                self.status_msg = self.lang.t("Bahasa: Indonesia", "Language: English").into();
            }
            Action::CycleDevice => {
                self.ribbon.device_override = self.ribbon.device_override.cycle();
                self.ribbon.drawer_open = false;
            }
            Action::SetDevice(ov) => self.set_device_override(ov),
            Action::Reset => {
                self.playing = false;
                self.load_film();
                self.status_msg = l.t("Film direset", "Film reset").into();
            }
            Action::Export(kind) => self.export(kind),
            Action::Play => {
                self.playing = !self.playing;
                if self.playing {
                    if self.pos >= self.end() {
                        self.pos = Tick::ZERO;
                    }
                    self.restart_clock();
                    self.shown = (0, bz_win::now_ms());
                    self.dry = 0;
                    self.audible = bz_win::audio_queued_ms().is_some();
                    self.status_msg = if self.audible { l.t("Memutar", "Playing") } else { l.t("Memutar tanpa suara (tidak ada kartu suara)", "Playing silently (no sound card)") }.into();
                } else {
                    self.restart_clock();
                    self.status_msg = l.t("Berhenti", "Stopped").into();
                }
            }
            Action::Rewind => {
                self.seek(Tick::ZERO);
                self.status_msg = l.t("Kembali ke awal", "Back to the start").into();
            }
            Action::Frame(d) => {
                self.seek(self.pos + Tick(RATE.frame_duration().0 * d));
                self.status_msg = format!("{} {}", l.t("Bingkai", "Frame"), RATE.frame_at(self.pos));
            }
            Action::Cut(d) => {
                let cuts = self.cuts();
                let to = if d < 0 { cuts.iter().rev().find(|&&c| c < self.pos) } else { cuts.iter().find(|&&c| c > self.pos) };
                if let Some(&t) = to {
                    self.seek(t);
                    self.sel = self.film.picture_at(t).or(self.sel);
                    self.status_msg = format!("{} {}", l.t("Potongan", "Cut"), timecode(t));
                }
            }
            Action::Undo => self.step(true),
            Action::Redo => self.step(false),
            Action::Select(id) => {
                self.sel = Some(id);
                self.status_msg = format!("{}: {}", l.t("Klip", "Clip"), self.clip_name(id));
            }
            Action::SelectStep(d) => {
                let mut all: Vec<(Tick, ClipId)> = self.film.sequence().video_tracks.iter().flat_map(|t| t.items.iter().map(|i| (i.start, i.id))).collect();
                all.sort_by_key(|c| c.0);
                let i = all.iter().position(|c| Some(c.1) == self.sel).unwrap_or(0) as i32;
                if let Some(&(start, id)) = all.get((i + d).rem_euclid(all.len().max(1) as i32) as usize) {
                    self.apply_action(Action::Select(id));
                    if !self.playing {
                        self.seek(start + secs(1.0));
                    }
                }
            }
            Action::Razor => {
                let at = self.pos;
                self.edit(|f| match f.razor(at) {
                    0 => Err(l.t("tidak ada klip di playhead", "no clip under the playhead").into()),
                    n => Ok(format!("{} {} ({n} {})", l.t("Dipotong di", "Cut at"), timecode(at), l.t("klip", "clips"))),
                });
                self.sel = self.film.picture_at(at).or(self.sel);
            }
            Action::Delete(ripple) => {
                let Some(id) = self.selected() else { return };
                let name = self.clip_name(id);
                self.edit(|f| f.delete(id, ripple).map(|()| format!("{}: {name}", if ripple { l.t("Dihapus, celah ditutup", "Deleted, gap closed") } else { l.t("Dihapus", "Deleted") })));
                if self.film.find(id).is_none() {
                    self.sel = self.film.picture_at(self.pos);
                }
                self.pos = self.pos.min(self.end());
            }
            Action::Trim(frames) => {
                let Some(id) = self.selected() else { return };
                let by = Tick(RATE.frame_duration().0 * frames);
                self.edit(|f| match f.trim(id, Edge::Out, by)? {
                    Tick::ZERO => Err(l.t("tidak ada ruang", "there is no room").into()),
                    went => Ok(format!("Trim: {:+} {}", went.0 / RATE.frame_duration().0, l.t("bingkai", "frames"))),
                });
            }
            Action::Speed(pct) => {
                let Some(id) = self.selected() else { return };
                self.edit(|f| f.set_speed(id, pct as f64 / 100.0).map(|()| format!("{}: {pct}%", l.t("Kecepatan", "Speed"))));
            }
            Action::Transition(i) => {
                let Some(id) = self.selected() else { return };
                let (effect, id_name, en) = TRANSITIONS[i.min(TRANSITIONS.len() - 1)];
                self.edit(|f| {
                    if f.add_transition(id, effect, secs(1.0)) { Ok(format!("{}: {}", l.t("Transisi", "Transition"), l.t(id_name, en))) } else { Err(l.t("tidak ada ruang untuk transisi", "no room for a transition").into()) }
                });
            }
            Action::AddScene(i) => {
                let at = self.end();
                let (_, id_name, en) = SCENES[i.min(SCENES.len() - 1)];
                let mut new = None;
                self.edit(|f| {
                    new = Some(f.place_scene(i, at, secs(2.0), secs(5.0)));
                    Ok(format!("+ {}", l.t(id_name, en)))
                });
                self.sel = new.or(self.sel);
                self.seek(at + secs(1.0));
            }
            Action::AddTitle => {
                let at = self.pos;
                let mut new = None;
                self.edit(|f| {
                    let id = f.place_title(l.t("JUDUL BARU", "NEW TITLE"), l.t("Teks pendukung", "Supporting text"), at, secs(3.0));
                    new = Some(id);
                    Ok(format!("+ {}", l.t("Judul", "Title")))
                });
                self.sel = new.or(self.sel);
            }
            Action::ToggleTrack(id) => {
                self.snapshot();
                let seq = self.film.seq;
                if let Some(t) = self.film.project.sequence_mut(seq).and_then(|s| s.track_mut(id)) {
                    let on = if t.kind == TrackKind::Audio {
                        t.muted = !t.muted;
                        !t.muted
                    } else {
                        t.enabled = !t.enabled;
                        t.enabled
                    };
                    self.status_msg = format!("{}: {}", t.name, if on { "ON" } else { "OFF" });
                }
            }
            Action::Look(i) => {
                let Some(id) = self.selected() else { return };
                let name = LOOKS.iter().find(|k| k.0 == i).map_or("", |k| l.t(k.1, k.2));
                self.edit(|f| if f.grade(id, &[], Some(i)) { Ok(format!("Look: {name}")) } else { Err(l.t("klip ini tidak bisa diwarnai", "this clip takes no color").into()) });
            }
            Action::Grade(param, d) => {
                let Some(id) = self.selected() else { return };
                self.snapshot();
                self.set_grade(id, param, self.film.grade_value(id, param) + d as f64 * range_of(param) / 20.0);
            }
            Action::ClearGrade => {
                let Some(id) = self.selected() else { return };
                self.edit(|f| {
                    f.clear_grade(id);
                    Ok(l.t("Koreksi warna dihapus", "Color correction removed").into())
                });
            }
            Action::SetView(v) => self.view = v,
            Action::ToggleCaptions => {
                self.captions = !self.captions;
                self.status_msg = format!("{}: {}", l.t("Subtitel", "Subtitles"), if self.captions { "ON" } else { "OFF" });
            }
            Action::ToggleEffects => {
                self.effects = !self.effects;
                self.status_msg = if self.effects { l.t("Dengan efek", "With effects") } else { l.t("Tanpa efek (asli)", "Without effects (original)") }.into();
            }
            Action::ZoomIn => self.zoom_pct = (self.zoom_pct + 50).min(800),
            Action::ZoomOut => self.zoom_pct = (self.zoom_pct - 50).max(100),
            Action::ZoomReset => self.zoom_pct = 100,
        }
    }

    fn set_grade(&mut self, id: ClipId, param: &'static str, v: f64) {
        let mid = middle_of(param);
        let v = v.clamp(mid - range_of(param), mid + range_of(param));
        if self.film.grade(id, &[(param, v)], None) {
            self.version += 1;
            let name = SLIDERS.iter().find(|s| s.0 == param).map_or(param, |s| self.lang.t(s.2, s.3));
            self.status_msg = format!("{name}: {v:.1}");
        }
    }

    /// The film, or a part of it, as a file of type `ext`.
    pub fn export_bytes(&self, ext: &str, range: Option<TimeRange>, scale: f32) -> Result<Vec<u8>, String> {
        let all = range.unwrap_or(TimeRange::new(Tick::ZERO, self.end()));
        let format = match ext {
            "mov" => Format::Mjpeg,
            "gif" => Format::Gif,
            "wav" => Format::Wav,
            "json" | "fcp" => return Ok(self.film.project.to_json().into_bytes()),
            "png" => {
                let (w, h, px) = self.film.frame(range.map_or(self.pos, |r| r.start), scale, true, true);
                return filmcraft_export::encode_png(px, w as u32, h as u32).map_err(|e| e.to_string());
            }
            other => return Err(format!("unknown export type '.{other}' (use .mov, .gif, .png, .wav or .json)")),
        };
        // the exporter writes files; /tmp is in memory in Buitenzorg OS
        let tmp = std::env::temp_dir().join(format!("filmcraft-{}.{ext}", std::process::id()));
        let path = tmp.to_string_lossy().into_owned();
        let done = self.film.export(format, &path, all, scale).and_then(|_| std::fs::read(&tmp).map_err(|e| e.to_string()));
        let _ = std::fs::remove_file(&tmp);
        done
    }

    fn export(&mut self, kind: ExportKind) {
        // video is made of the selected clip: a whole film takes minutes on a small computer
        let clip = self.sel.and_then(|s| self.film.find(s)).map(|c| TimeRange::new(c.1.start, c.1.duration));
        let short = clip.map(|r| TimeRange::new(r.start, r.duration.min(secs(3.0))));
        let (ext, range, scale) = match kind {
            ExportKind::Mov => ("mov", clip, 0.5),
            ExportKind::Gif => ("gif", short, 0.25),
            ExportKind::Png => ("png", None, 1.0),
            ExportKind::Wav => ("wav", None, 1.0),
            ExportKind::Project => ("json", None, 1.0),
        };
        let done = self.export_bytes(ext, range, scale).and_then(|b| Ok((b.len(), save_document("FILM", ext, &b)?)));
        self.status_msg = match done {
            Ok((n, path)) => format!("{}: {path} ({} KB)", self.lang.t("Tersimpan", "Saved"), n / 1024),
            Err(e) => format!("{}: {e}", self.lang.t("Gagal menyimpan", "Could not save")),
        };
        if self.playing {
            self.restart_clock();
        }
    }

    /// Open a project saved by this app. Its pictures are generated, so the file has everything.
    pub fn open_file(&mut self, path: &str) -> Result<usize, String> {
        let text = std::fs::read_to_string(path).map_err(|e| format!("{path}: {e}"))?;
        self.film.open(&text)?;
        self.edited = true;
        self.version += 1;
        self.undo.clear();
        self.redo.clear();
        self.thumbs.clear();
        self.waves.clear();
        self.sel = self.film.picture_at(Tick::ZERO);
        self.seek(Tick::ZERO);
        self.status_msg = format!("{}: {}", self.lang.t("Dibuka", "Opened"), path.rsplit(['/', '\\']).next().unwrap_or(path));
        Ok(self.film.clip_count())
    }

    // ---- positions -------------------------------------------------------------------------------

    /// Ticks shown across the lanes: the film and a little room after it.
    fn span(&self) -> i64 {
        ((self.end().0 + secs(1.0).0) / self.zoom_pct.max(1) as i64 * 100).max(1)
    }

    pub fn x_of(&self, t: Tick) -> i32 {
        self.lane.x + ((t.0 - self.scroll) as f64 * self.lane.w as f64 / self.span() as f64).round() as i32
    }

    fn time_at(&self, x: i32) -> Tick {
        Tick(self.scroll + ((x - self.lane.x) as f64 * self.span() as f64 / self.lane.w.max(1) as f64) as i64)
    }

    /// The nearest frame, or a cut, the playhead or the start when they are within a few pixels.
    fn snap(&self, t: Tick, except: ClipId) -> Tick {
        let near = Tick(self.span() * 7 / self.lane.w.max(1) as i64);
        let own = self.film.find(except).map(|c| (c.1.start, c.1.end()));
        let marks = self.cuts().into_iter().filter(|&c| own.is_none_or(|(a, b)| c != a && c != b)).chain([self.pos]);
        marks.filter(|m| (m.0 - t.0).abs() < near.0).min_by_key(|m| (m.0 - t.0).abs()).unwrap_or(RATE.snap_nearest(t.max(Tick::ZERO)))
    }

    /// Where a clip is on the timeline.
    pub fn clip_rect(&self, id: ClipId) -> Option<Rect> {
        self.clips.iter().find(|c| c.0 == id).map(|c| c.1)
    }

    pub fn slider_rect(&self, param: &str) -> Option<Rect> {
        self.sliders.iter().find(|s| s.0 == param).map(|s| s.1)
    }

    // ---- the pointer -----------------------------------------------------------------------------

    pub fn handle_click(&mut self, x: i32, y: i32) {
        self.drag = None;
        for (rect, hit) in self.ribbon_hits.clone().into_iter().rev() {
            if rect.contains(x, y) {
                match hit {
                    RibbonHit::SelectTab(t) => {
                        self.ribbon.active_tab = t;
                        self.ribbon.phone_page = 0;
                    }
                    RibbonHit::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
                    RibbonHit::CyclePhonePage => self.ribbon.phone_page = self.ribbon.phone_page.wrapping_add(1),
                    RibbonHit::AppAction(a) => self.apply_action(a),
                }
                return;
            }
        }
        if let Some(&(param, area)) = self.sliders.iter().find(|s| s.1.contains(x, y)) {
            if self.selected().is_some() {
                self.drag = Some(Drag::Slider { param, area, saved: false });
                self.handle_drag(x, y);
            }
            return;
        }
        for (rect, act) in self.hits.clone().into_iter().rev() {
            if rect.contains(x, y) {
                self.apply_action(act);
                return;
            }
        }
        if self.ribbon.drawer_open {
            self.ribbon.drawer_open = false;
            return;
        }
        if !self.lane.contains(x, y) {
            return;
        }
        let Some(&(clip, r)) = self.clips.iter().rev().find(|c| c.1.contains(x, y)) else {
            // the ruler and the empty lanes
            self.drag = Some(Drag::Playhead);
            self.handle_drag(x, y);
            return;
        };
        self.apply_action(Action::Select(clip));
        let start = self.film.find(clip).map_or(Tick::ZERO, |c| c.1.start);
        self.drag = Some(if r.w > 24 && x < r.x + 6 {
            Drag::Trim { clip, edge: Edge::In, saved: false }
        } else if r.w > 24 && x >= r.x + r.w - 6 {
            Drag::Trim { clip, edge: Edge::Out, saved: false }
        } else {
            Drag::Move { clip, grab: self.time_at(x) - start, saved: false }
        });
    }

    /// The pointer moved with the left button held. Returns true when there is something new to show.
    pub fn handle_drag(&mut self, x: i32, _y: i32) -> bool {
        match self.drag {
            Some(Drag::Playhead) => {
                let before = self.pos;
                self.seek(self.time_at(x));
                self.status_msg = timecode(self.pos);
                self.pos != before
            }
            Some(Drag::Slider { param, area, saved }) => {
                let Some(id) = self.sel else { return false };
                let t = ((x - area.x) as f64 / area.w.max(1) as f64).clamp(0.0, 1.0) * 2.0 - 1.0;
                // the middle is easy to hit
                let v = middle_of(param) + if t.abs() < 0.03 { 0.0 } else { t * range_of(param) };
                if (self.film.grade_value(id, param) - v).abs() < 1e-6 {
                    return false;
                }
                if !saved {
                    self.snapshot();
                    self.drag = Some(Drag::Slider { param, area, saved: true });
                }
                self.set_grade(id, param, v);
                true
            }
            Some(Drag::Move { clip, grab, saved }) => {
                let Some((from, len)) = self.film.find(clip).map(|c| (c.1.start, c.1.duration)) else { return false };
                let to = self.snap(self.time_at(x) - grab, clip);
                // the end can catch a cut, too
                let by_end = self.snap(to + len, clip) - len;
                let to = if to == RATE.snap_nearest(to) && self.cuts().contains(&(by_end + len)) && by_end >= Tick::ZERO { by_end } else { to };
                // a click with an unsteady hand moves nothing
                if to == from || (!saved && (self.x_of(to) - self.x_of(from)).abs() < 4) {
                    return false;
                }
                // one drag is one edit: always from the film before it
                self.redo_from_start(saved);
                self.drag = Some(Drag::Move { clip, grab, saved: true });
                match self.film.move_to(clip, to) {
                    Ok(()) => self.status_msg = format!("{}: {}", self.clip_name(clip), timecode(to)),
                    Err(e) => self.status_msg = e,
                }
                true
            }
            Some(Drag::Trim { clip, edge, saved }) => {
                let at = self.snap(self.time_at(x), clip);
                let now = self.film.find(clip).map(|c| if edge == Edge::In { c.1.start } else { c.1.end() });
                if now == Some(at) || (!saved && now.is_some_and(|n| (self.x_of(at) - self.x_of(n)).abs() < 3)) {
                    return false;
                }
                self.redo_from_start(saved);
                self.drag = Some(Drag::Trim { clip, edge, saved: true });
                let Some(from) = self.film.find(clip).map(|c| if edge == Edge::In { c.1.start } else { c.1.end() }) else { return false };
                match self.film.trim(clip, edge, at - from) {
                    Ok(_) => {
                        let len = self.film.find(clip).map_or(Tick::ZERO, |c| c.1.duration);
                        self.status_msg = format!("Trim: {} ({:.2} {})", self.clip_name(clip), len.seconds(), self.lang.t("dtk", "s"));
                    }
                    Err(e) => self.status_msg = e,
                }
                true
            }
            None => false,
        }
    }

    /// The first move of a drag makes the undo step; the next ones start again from it.
    fn redo_from_start(&mut self, saved: bool) {
        if !saved {
            self.snapshot();
        } else if let Some(s) = self.undo.last() {
            self.film = s.film.clone();
        }
        self.version += 1;
    }

    pub fn end_drag(&mut self) {
        self.drag = None;
    }

    pub fn handle_wheel(&mut self, dy: i32) {
        if self.zoom_pct > 100 {
            self.scroll = (self.scroll - dy as i64 * self.span() / 8).clamp(0, (self.end().0 + secs(1.0).0 - self.span()).max(0));
        } else {
            self.apply_action(Action::Frame(-dy.signum() as i64 * 12));
        }
    }

    /// Handle a key press. Returns true when the app should close.
    pub fn handle_key(&mut self, key: u32) -> bool {
        match key {
            27 | 113 => return true,
            32 => self.apply_action(Action::Play),
            KEY_HOME => self.apply_action(Action::Rewind),
            KEY_END => self.seek(self.end() - RATE.frame_duration()),
            KEY_LEFT => self.apply_action(Action::Frame(-1)),
            KEY_RIGHT => self.apply_action(Action::Frame(1)),
            KEY_UP => self.apply_action(Action::Cut(-1)),
            KEY_DOWN => self.apply_action(Action::Cut(1)),
            9 => self.apply_action(Action::SelectStep(1)),
            99 => self.apply_action(Action::Razor),
            100 => self.apply_action(Action::Transition(0)),
            8 | 127 => self.apply_action(Action::Delete(false)),
            120 => self.apply_action(Action::Delete(true)),
            101 => self.apply_action(Action::ToggleEffects),
            43 | 61 => self.apply_action(Action::ZoomIn),
            45 => self.apply_action(Action::ZoomOut),
            49 => self.view = View::Edit,
            50 => self.view = View::Color,
            122 => self.apply_action(Action::Undo),
            121 => self.apply_action(Action::Redo),
            _ => {}
        }
        false
    }

    // ---- the picture -----------------------------------------------------------------------------

    fn build_ribbon_spec(&self, device: DeviceClass) -> RibbonSpec<Action> {
        let l = self.lang;
        let dev_ov = self.ribbon.device_override;
        let group = |title: &str, columns: Vec<RibbonColumn<Action>>| RibbonGroup { title: title.into(), columns };
        let big = |label: &str, icon: Icon, w: i32, a: Action| RibbonBtn::new(label, icon, w, a);
        let play = big(if self.playing { "Stop" } else { l.t("Putar", "Play") }, if self.playing { Icon::PageBreak } else { Icon::TrendingUp }, 60, Action::Play);
        let history = || group(l.t("Riwayat", "History"), vec![RibbonColumn::Stack2(big("Undo", Icon::Undo, 62, Action::Undo), Some(big("Redo", Icon::Redo, 62, Action::Redo)))]);
        let tab_file = RibbonTab {
            title: l.t("Berkas", "File").into(),
            is_file: true,
            groups: vec![
                group("Film", vec![RibbonColumn::Large(big("Reset", Icon::Reset, 60, Action::Reset))]),
                group(
                    l.t("Ekspor klip", "Export clip"),
                    vec![
                        RibbonColumn::Large(big("MOV", Icon::Export, 56, Action::Export(ExportKind::Mov)).accent(true)),
                        RibbonColumn::Large(big("GIF", Icon::Spark, 56, Action::Export(ExportKind::Gif))),
                        RibbonColumn::Large(big("PNG", Icon::PageLandscape, 56, Action::Export(ExportKind::Png))),
                    ],
                ),
                group(
                    l.t("Ekspor film", "Export film"),
                    vec![RibbonColumn::Large(big("WAV", Icon::Chart, 56, Action::Export(ExportKind::Wav))), RibbonColumn::Large(big(l.t("Proyek", "Project"), Icon::Save, 64, Action::Export(ExportKind::Project)))],
                ),
            ],
        };
        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Transportasi", "Transport"),
                    vec![
                        RibbonColumn::Large(play.clone().accent(true)),
                        RibbonColumn::Stack2(big(l.t("Awal", "Start"), Icon::Reset, 64, Action::Rewind), Some(big(l.t("+1 dtk", "+1 s"), Icon::Redo, 64, Action::Frame(24)))),
                        RibbonColumn::Stack2(big(l.t("Cut -", "Cut -"), Icon::AlignLeft, 62, Action::Cut(-1)), Some(big(l.t("Cut +", "Cut +"), Icon::AlignRight, 62, Action::Cut(1)))),
                    ],
                ),
                history(),
                group(
                    l.t("Potong", "Cut"),
                    vec![
                        RibbonColumn::Large(big(l.t("Belah", "Razor"), Icon::PageBreak, 58, Action::Razor)),
                        RibbonColumn::Stack2(big(l.t("Hapus", "Delete"), Icon::Line, 74, Action::Delete(false)), Some(big(l.t("Rapatkan", "Ripple"), Icon::AlignJustify, 74, Action::Delete(true)))),
                    ],
                ),
                group(
                    l.t("Panjang", "Length"),
                    vec![RibbonColumn::Stack2(big("Trim -", Icon::ZoomOut, 62, Action::Trim(-12)), Some(big("Trim +", Icon::ZoomIn, 62, Action::Trim(12))))],
                ),
            ],
        };
        let trans = |i: usize, w: i32, icon: Icon| big(l.t(TRANSITIONS[i].1, TRANSITIONS[i].2), icon, w, Action::Transition(i));
        let scene = |i: usize, w: i32| big(l.t(SCENES[i].1, SCENES[i].2), Icon::None, w, Action::AddScene(i));
        let tab_insert = RibbonTab {
            title: l.t("Sisipkan", "Insert").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Adegan", "Scenes"),
                    vec![RibbonColumn::Cluster2 { top: vec![scene(0, 92), scene(1, 92), scene(2, 84)], bottom: vec![scene(3, 92), scene(4, 92), scene(5, 84)] }],
                ),
                group(l.t("Judul", "Title"), vec![RibbonColumn::Large(big(l.t("Judul", "Title"), Icon::Doc, 56, Action::AddTitle).accent(true))]),
                group(
                    l.t("Transisi", "Transition"),
                    vec![RibbonColumn::Stack2(trans(0, 92, Icon::Table), Some(trans(1, 92, Icon::Moon))), RibbonColumn::Stack2(trans(2, 96, Icon::Reset), Some(trans(3, 96, Icon::ZoomIn)))],
                ),
                group(
                    l.t("Kecepatan", "Speed"),
                    vec![RibbonColumn::Stack2(big("50%", Icon::None, 48, Action::Speed(50)), Some(big("100%", Icon::None, 48, Action::Speed(100)))), RibbonColumn::Large(big("200%", Icon::TrendingUp, 52, Action::Speed(200)))],
                ),
            ],
        };
        let now = self.sel.map_or(0, |s| self.film.look(s));
        let look = |i: usize, w: i32| big(l.t(LOOKS[i].1, LOOKS[i].2), Icon::None, w, Action::Look(LOOKS[i].0)).active(now == LOOKS[i].0);
        let pair = |name: &str, p: &'static str| RibbonColumn::Stack2(big(&format!("{name} +"), Icon::ZoomIn, 82, Action::Grade(p, 1)), Some(big(&format!("{name} -"), Icon::ZoomOut, 82, Action::Grade(p, -1))));
        let tab_color = RibbonTab {
            title: l.t("Warna", "Color").into(),
            is_file: false,
            groups: vec![
                group("Look", vec![RibbonColumn::Cluster2 { top: vec![look(0, 58), look(1, 96), look(2, 84)], bottom: vec![look(3, 76), look(4, 86), look(5, 76)] }]),
                group(
                    l.t("Koreksi", "Correction"),
                    vec![pair(l.t("Ekspos", "Expos"), "exposure"), pair(l.t("Kontras", "Contr"), "contrast"), pair(l.t("Suhu", "Temp"), "temperature"), pair(l.t("Satur", "Satur"), "saturation")],
                ),
                group(
                    l.t("Banding", "Compare"),
                    vec![RibbonColumn::Stack2(big(l.t("Efek", "Effects"), Icon::Spark, 70, Action::ToggleEffects).active(self.effects), Some(big(l.t("Bersih", "Clear"), Icon::Reset, 70, Action::ClearGrade)))],
                ),
            ],
        };
        let dev = |label: &str, w: i32, ov: DeviceOverride| RibbonBtn::new(label, Icon::None, w, Action::SetDevice(ov)).active(dev_ov == ov);
        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Ruang kerja", "Workspace"),
                    vec![
                        RibbonColumn::Large(big(l.t("Sunting", "Edit"), Icon::Table, 62, Action::SetView(View::Edit)).active(self.view == View::Edit)),
                        RibbonColumn::Large(big(l.t("Warna", "Color"), Icon::Sun, 58, Action::SetView(View::Color)).active(self.view == View::Color)),
                    ],
                ),
                group(
                    "Monitor",
                    vec![RibbonColumn::Stack2(
                        big(l.t("Subtitel", "Subtitles"), Icon::AlignCenter, 80, Action::ToggleCaptions).active(self.captions),
                        Some(big(l.t("Efek", "Effects"), Icon::Spark, 80, Action::ToggleEffects).active(self.effects)),
                    )],
                ),
                group("Zoom", vec![RibbonColumn::Stack2(big("+", Icon::ZoomIn, 46, Action::ZoomIn), Some(big("-", Icon::ZoomOut, 46, Action::ZoomOut))), RibbonColumn::Large(big("100%", Icon::Paper, 52, Action::ZoomReset))]),
                group(
                    l.t("Perangkat", "Device"),
                    vec![RibbonColumn::Cluster2 {
                        top: vec![dev("Auto", 46, DeviceOverride::Auto), dev("HP", 38, DeviceOverride::Phone), dev("TAB", 42, DeviceOverride::Tablet)],
                        bottom: vec![dev("PC", 46, DeviceOverride::Desktop), dev("TV", 38, DeviceOverride::Tv)],
                    }],
                ),
            ],
        };
        let mut right_actions = vec![
            HeaderAction { label: dev_ov.pill_label(device).into(), icon: Icon::Device, width: 78, accent: false, action: Action::CycleDevice },
            HeaderAction { label: if l.is_en() { "EN" } else { "ID" }.into(), icon: Icon::None, width: 38, accent: false, action: Action::ToggleLang },
            HeaderAction {
                label: if self.dark { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") }.into(),
                icon: if self.dark { Icon::Sun } else { Icon::Moon },
                width: 72,
                accent: false,
                action: Action::ToggleTheme,
            },
        ];
        if !device.metrics().sidebar_docked {
            right_actions.insert(0, HeaderAction { label: "Panel".into(), icon: Icon::Sidebar, width: 66, accent: self.ribbon.drawer_open, action: Action::ToggleDrawer });
        }
        let mut quick = play.accent(true);
        quick.label = String::new();
        RibbonSpec {
            badge: "FC",
            app_title: "FilmCraft",
            subtitle: format!("{} {} · {}p", self.film.clip_count(), l.t("Klip", "Clips"), HEIGHT),
            tabs: vec![tab_file, tab_home, tab_insert, tab_color, tab_view],
            qat: vec![quick, RibbonBtn::new("U", Icon::Undo, 24, Action::Undo)],
            right_actions,
        }
    }

    pub fn render_frame(&mut self) {
        let (w, h) = (self.width as i32, self.height as i32);
        let device = self.device_class();
        let metrics = device.metrics();
        let pal = CraftPalette::film(self.dark);
        let scale = device.font_scale();
        self.hits.clear();
        self.clips.clear();
        self.sliders.clear();
        let spec = self.build_ribbon_spec(device);
        let mut raw = std::mem::take(&mut self.framebuffer);
        let mut fb = FrameBuf::new(&mut raw, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);
        let layout = render_ribbon_chrome(&mut fb, &mut self.fonts, pal, &self.ribbon, &spec);
        self.ribbon_hits = layout.hits;

        let body_y = metrics.chrome_h();
        let body_h = (h - body_y - metrics.status_h).max(60);
        let side_w = if metrics.sidebar_docked { metrics.sidebar_w } else { 0 };
        let vp = Rect::new(0, body_y, (w - side_w).max(60), body_h);
        // the playhead stays in the picture when zoomed in
        if self.zoom_pct <= 100 {
            self.scroll = 0;
        } else if self.pos != self.followed && (self.pos.0 < self.scroll || self.pos.0 > self.scroll + self.span() * if self.playing { 9 } else { 10 } / 10) {
            self.scroll = self.pos.0 - self.span() / if self.playing { 10 } else { 2 };
        }
        self.followed = self.pos;
        self.scroll = self.scroll.clamp(0, (self.end().0 + secs(1.0).0 - self.span()).max(0));

        let phone = vp.w < 520;
        let line_h = if self.view == View::Color {
            (if phone { 74.0 } else { 78.0 } * scale) as i32
        } else {
            (vp.h * 45 / 100).clamp(150, (240.0 * scale) as i32)
        };
        let line = Rect::new(vp.x, vp.y + vp.h - line_h, vp.w, line_h);
        let top = Rect::new(vp.x, vp.y, vp.w, vp.h - line_h);
        if self.view == View::Color {
            let scopes_h = (top.h * if phone { 38 } else { 36 } / 100).max(90);
            self.draw_monitor(&mut fb, Rect::new(top.x, top.y, top.w, top.h - scopes_h), &pal, scale);
            self.draw_scopes(&mut fb, Rect::new(top.x, top.y + top.h - scopes_h, top.w, scopes_h), &pal, scale);
        } else {
            self.draw_monitor(&mut fb, top, &pal, scale);
        }
        self.draw_timeline(&mut fb, line, &pal, scale);

        if metrics.sidebar_docked {
            self.draw_sidebar(&mut fb, Rect::new(w - side_w, body_y, side_w, body_h), &pal, scale);
        } else if self.ribbon.drawer_open {
            fb.fill_rect_alpha(0, body_y, w, body_h, [4, 7, 14], 150);
            let dw = (metrics.sidebar_w + 24).min(w - 32);
            self.hits.clear();
            self.clips.clear();
            self.hits.push((Rect::new(0, body_y, (w - dw).max(1), body_h), Action::CloseDrawer));
            self.draw_sidebar(&mut fb, Rect::new(w - dw, body_y, dw, body_h), &pal, scale);
        }

        let sy = h - metrics.status_h;
        fb.fill_rect(0, sy, w, metrics.status_h, pal.bar);
        fb.fill_rect(0, sy, w, 1, pal.border);
        let speed = if self.playing && self.shown.0 > 1 { format!("{:.0} fps", self.shown.0 as f64 * 1000.0 / (bz_win::now_ms() - self.shown.1).max(1) as f64) } else { format!("{} ms", self.render_ms) };
        let right = format!("{} | {WIDTH}x{HEIGHT} | {speed}", timecode(self.pos));
        let rw = self.fonts.measure_width(2, &right, 10.0 * scale);
        let left_w = if w > 480 { w - rw - 26 } else { w - 20 };
        self.fonts.draw_text(&mut fb, 0, &self.status_msg, 10.5 * scale, 10, sy + 6, left_w.max(60), 16, pal.muted);
        if w > 480 {
            self.fonts.draw_text(&mut fb, 2, &right, 10.0 * scale, w - rw - 10, sy + 6, rw + 6, 16, pal.accent);
        }
        self.framebuffer = raw;
        if self.playing {
            self.shown.0 += 1;
        }
    }

    /// Render the film at the playhead, `w` pixels wide, unless the picture at hand is it.
    fn refresh_picture(&mut self, w: i32) {
        // while playing, moving matters more than detail
        let want = (if self.playing { w >> self.preview.level } else { w }).clamp(64, WIDTH as i32) as u32;
        let key = (self.pos, want, self.effects, self.captions, self.version);
        if self.picture.as_ref().is_some_and(|p| p.key == key) {
            return;
        }
        let t0 = bz_win::now_ms();
        // at the very end there is no frame: show the last one
        let at = self.pos.min(self.end() - RATE.frame_duration()).max(Tick::ZERO);
        let (pw, ph, rgba) = self.film.frame(at, want as f32 / WIDTH as f32, self.effects, self.captions);
        self.render_ms = bz_win::now_ms().saturating_sub(t0);
        self.picture = Some(Picture { w: pw, h: ph, rgba, key });
    }

    fn draw_monitor(&mut self, fb: &mut FrameBuf<'_>, r: Rect, pal: &CraftPalette, scale: f32) {
        let bar = (24.0 * scale) as i32;
        let (mw, mh) = fit(r.w - 16, r.h - bar - 12);
        let m = Rect::new(r.x + (r.w - mw) / 2, r.y + 6 + (r.h - bar - 12 - mh) / 2, mw, mh);
        self.refresh_picture(mw);
        fb.fill_rect(m.x - 2, m.y - 2, m.w + 4, m.h + 4, if self.dark { [2, 3, 6] } else { [30, 36, 48] });
        if let Some(p) = &self.picture {
            stretch(fb, m, p.w, p.h, &p.rgba);
        }
        self.hits.push((m, Action::Play));
        // under the picture: time, transport, length
        let y = m.y + m.h + 6;
        self.fonts.draw_text(fb, 2, &timecode(self.pos), 12.0 * scale, m.x, y + 3, 110, 16, pal.accent);
        let end = timecode(self.end());
        let ew = self.fonts.measure_width(2, &end, 12.0 * scale);
        self.fonts.draw_text(fb, 2, &end, 12.0 * scale, m.x + m.w - ew, y + 3, ew + 6, 16, pal.muted);
        let bw = (26.0 * scale) as i32;
        let x0 = m.x + m.w / 2 - bw * 5 / 2;
        for (i, act) in [Action::Cut(-1), Action::Frame(-1), Action::Play, Action::Frame(1), Action::Cut(1)].into_iter().enumerate() {
            let b = Rect::new(x0 + i as i32 * bw, y, bw - 3, bar - 5);
            let main = i == 2;
            fb.fill_round_rect(b.x, b.y, b.w, b.h, 4, if main { pal.accent } else { pal.btn }, None);
            let (cx, cy, s) = (b.x + b.w / 2, b.y + b.h / 2, b.h / 4 + 1);
            let col = if main { pal.accent_ink } else { pal.ink };
            match i {
                0 | 1 => {
                    triangle(fb, cx, cy, s, false, col);
                    if i == 0 {
                        fb.fill_rect(cx - s - 1, cy - s, 2, s * 2 + 1, col);
                    }
                }
                2 if self.playing => fb.fill_rect(cx - s, cy - s, s * 2, s * 2, col),
                2 => triangle(fb, cx, cy, s, true, col),
                _ => {
                    triangle(fb, cx, cy, s, true, col);
                    if i == 4 {
                        fb.fill_rect(cx + s, cy - s, 2, s * 2 + 1, col);
                    }
                }
            }
            self.hits.push((b, act));
        }
    }

    /// Waveform, vectorscope and histogram of the picture on the monitor.
    fn draw_scopes(&mut self, fb: &mut FrameBuf<'_>, r: Rect, pal: &CraftPalette, scale: f32) {
        let Some(p) = &self.picture else { return };
        let signal = Signal::from_rgba8_max(p.w, p.h, &p.rgba, 220, 124);
        let params = Params { rows: 96, vector_size: 121, ..Default::default() };
        let gap = 8;
        let vec_w = (r.h - 8).min(r.w / 3);
        let side = (r.w - 16 - gap * 2 - vec_w) / 2;
        let wave = Rect::new(r.x + 8, r.y + 2, side, r.h - 8);
        let vect = Rect::new(wave.x + side + gap, wave.y, vec_w, wave.h);
        let hist = Rect::new(vect.x + vec_w + gap, wave.y, side, wave.h);
        for (area, name) in [(wave, "RGB Waveform"), (vect, "Vector"), (hist, "Histogram")] {
            fb.fill_round_rect(area.x, area.y, area.w, area.h, 6, [8, 11, 18], Some(pal.border));
            self.fonts.draw_text(fb, 0, name, 9.0 * scale, area.x + 7, area.y + 4, area.w - 10, 12, [130, 142, 165]);
        }
        let inner = |a: Rect| Rect::new(a.x + 6, a.y + (17.0 * scale) as i32, a.w - 12, a.h - (17.0 * scale) as i32 - 6);
        draw_wave(fb, inner(wave), &waveform(&signal, WaveformType::Rgb, &params));
        draw_vector(fb, inner(vect), &vectorscope_yuv(&signal, &params), params.matrix);
        let h = histogram(&signal, &params);
        let a = inner(hist);
        // the end bins hold everything clipped: they would flatten the rest
        let top = [&h.r, &h.g, &h.b].iter().flat_map(|c| c[2..254].iter()).copied().max().unwrap_or(1).max(1) as f32;
        for x in 0..a.w {
            let bin = (x * 255 / (a.w - 1).max(1)) as usize;
            for (c, bins) in [&h.r, &h.g, &h.b].into_iter().enumerate() {
                let bh = ((bins[bin] as f32 / top).min(1.0).sqrt() * a.h as f32) as i32;
                for y in a.y + a.h - bh..a.y + a.h {
                    add_px(fb, a.x + x, y, c, 150);
                }
            }
        }
    }

    fn draw_timeline(&mut self, fb: &mut FrameBuf<'_>, r: Rect, pal: &CraftPalette, scale: f32) {
        let full = self.view == View::Edit;
        let phone = r.w < 520;
        let head_w = if phone { (30.0 + 34.0 * scale) as i32 } else { (84.0 * scale) as i32 };
        let ruler_h = (20.0 * scale) as i32;
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x, r.y, r.w, 1, pal.border);
        self.lane = Rect::new(r.x + head_w, r.y + 1, r.w - head_w, r.h - 1);
        // ruler: a label at least every 56 pixels
        let lane = self.lane;
        fb.fill_rect(lane.x, lane.y, lane.w, ruler_h, pal.bar);
        let px_s = lane.w as f64 * secs(1.0).0 as f64 / self.span() as f64;
        let every = [1, 2, 5, 10, 15, 30, 60].into_iter().find(|&s| s as f64 * px_s >= 56.0).unwrap_or(120);
        for s in 0..=(self.end().seconds() as i64 + 1) {
            let x = self.x_of(secs(s as f64));
            if x < lane.x || x >= lane.x + lane.w {
                continue;
            }
            let long = s % every == 0;
            fb.fill_rect(x, lane.y + ruler_h - if long { 8 } else { 4 }, 1, if long { 8 } else { 4 }, pal.muted);
            if long {
                self.fonts.draw_text(fb, 2, &format!("{}:{:02}", s / 60, s % 60), 9.0 * scale, x + 3, lane.y + 3, 40, 12, pal.muted);
            }
        }
        let seq = self.film.sequence().clone();
        // rows from top to bottom: subtitles, V2, V1, A1
        let mut rows: Vec<(String, Option<&filmcraft_project::Track>, i32)> = Vec::new();
        let room = r.h - ruler_h - 4;
        if full {
            rows.push(("CC".into(), None, 1));
            rows.extend(seq.video_tracks.iter().enumerate().rev().map(|(i, t)| (format!("V{}", i + 1), Some(t), if i == 0 { 3 } else { 2 })));
            rows.extend(seq.audio_tracks.iter().enumerate().map(|(i, t)| (format!("A{}", i + 1), Some(t), 2)));
        } else {
            rows.push(("V1".into(), seq.video_tracks.first(), 1));
        }
        let parts: i32 = rows.iter().map(|x| x.2).sum::<i32>().max(1);
        let mut y = r.y + ruler_h + 2;
        for (name, track, part) in rows {
            let rh = room * part / parts;
            let lit = track.is_none_or(|t| if t.kind == TrackKind::Audio { !t.muted } else { t.enabled }) && (track.is_some() || self.captions);
            fb.fill_rect(r.x, y, head_w - 1, rh - 2, pal.card);
            self.fonts.draw_text(fb, 1, &name, 11.0 * scale, r.x + 8, y + (rh - 2) / 2 - (7.0 * scale) as i32, 30, 14, if lit { pal.ink } else { pal.muted });
            let b = Rect::new(r.x + head_w - (30.0 * scale) as i32, y + (rh - 2) / 2 - 7, (24.0 * scale) as i32, 14);
            fb.fill_round_rect(b.x, b.y, b.w, b.h, 7, if lit { pal.accent2 } else { pal.btn }, None);
            fb.fill_round_rect(if lit { b.x + b.w - 12 } else { b.x + 2 }, b.y + 2, 10, 10, 5, [255, 255, 255], None);
            self.hits.push((b, track.map_or(Action::ToggleCaptions, |t| Action::ToggleTrack(t.id))));
            let row = Rect::new(lane.x, y, lane.w, rh - 2);
            fb.fill_rect(row.x, row.y, row.w, row.h, mix(pal.desk, pal.sidebar, 0.4));
            match track {
                None => {
                    for c in seq.caption_tracks.iter().flat_map(|t| &t.captions) {
                        let (x0, x1) = (self.x_of(c.start).max(row.x), (self.x_of(c.end()) - 1).min(row.x + row.w));
                        if x1 > x0 + 1 {
                            fb.fill_round_rect(x0, row.y + 1, x1 - x0, row.h - 2, 3, mix([250, 204, 21], pal.desk, if lit { 0.55 } else { 0.8 }), None);
                            self.fonts.draw_text(fb, 0, &c.text, 9.0 * scale, x0 + 4, row.y + row.h / 2 - 6, x1 - x0 - 6, 12, pal.ink);
                        }
                    }
                }
                Some(t) => self.draw_track(fb, t, row, lit, pal, scale),
            }
            y += rh;
        }
        // the playhead
        let x = self.x_of(self.pos);
        if x >= lane.x && x < lane.x + lane.w {
            fb.fill_rect(x, lane.y, 2, r.h - 2, [255, 92, 92]);
            fb.fill_rect(x - 5, lane.y, 12, 6, [255, 92, 92]);
        }
        fb.fill_rect(r.x + head_w - 1, r.y, 1, r.h, pal.border);
    }

    fn draw_track(&mut self, fb: &mut FrameBuf<'_>, t: &filmcraft_project::Track, row: Rect, lit: bool, pal: &CraftPalette, scale: f32) {
        let audio = t.kind == TrackKind::Audio;
        let linked = self.sel.map(|s| self.film.linked(s)).unwrap_or_default();
        for c in &t.items {
            let title = c.effects.iter().any(|e| e.effect.starts_with("graphic") || e.effect.contains("text") || e.effect.contains("shape"));
            let base = if audio { [52, 168, 110] } else if title { [168, 85, 247] } else { [59, 110, 220] };
            let color = mix(base, pal.desk, if lit { 0.2 } else { 0.7 });
            let (a, b) = (self.x_of(c.start), self.x_of(c.end()) - 1);
            let (x0, x1) = (a.max(row.x), b.min(row.x + row.w));
            if x1 - x0 < 2 {
                continue;
            }
            let r = Rect::new(x0, row.y + 1, x1 - x0, row.h - 2);
            self.clips.push((c.id, r));
            fb.fill_round_rect(r.x, r.y, r.w, r.h, 4, color, None);
            let label = if r.h >= 30 { (13.0 * scale) as i32 } else { 0 };
            let body = Rect::new(r.x + 1, r.y + label + 1, r.w - 2, r.h - label - 3);
            if audio {
                // loudness of the source under each pixel
                for x in 0..body.w {
                    let at = c.source_in.seconds() + (self.time_at(body.x + x) - c.start).seconds() * c.speed;
                    let film = &self.film;
                    let (peaks, top) = self.waves.entry(c.item).or_insert_with(|| {
                        let p = film.source_peaks(c.item);
                        let top = p.iter().fold(0.01f32, |m, v| m.max(*v));
                        (p, top)
                    });
                    let v = peaks.get((at.max(0.0) * PEAKS_PER_SEC as f64) as usize).copied().unwrap_or(0.0) / *top;
                    let hh = ((v * 0.92 * body.h as f32) as i32 / 2).clamp(0, body.h / 2);
                    fb.fill_rect(body.x + x, body.y + body.h / 2 - hh, 1, hh * 2 + 1, mix(color, [255, 255, 255], 0.45));
                }
            } else if !title {
                // pictures of the clip, one after the other
                let tw = (body.h * 16 / 9).max(12);
                let mut x = a;
                while x < b {
                    let clip = Rect::new(body.x, body.y, body.w, body.h);
                    if x + tw > clip.x && x < clip.x + clip.w {
                        let at = c.source_in + Tick((self.time_at(x + tw / 2) - c.start).0.max(0));
                        self.draw_thumb(fb, c.item, at, Rect::new(x, body.y, tw - 1, body.h), clip);
                    }
                    x += tw;
                }
            }
            if label > 0 {
                let mut name = c.name.clone();
                if (c.speed - 1.0).abs() > 1e-6 {
                    name += &format!(" {:.0}%", c.speed * 100.0);
                }
                if c.effect("lumetri").is_some() {
                    name += " fx";
                }
                self.fonts.draw_text(fb, 1, &name, 9.0 * scale, r.x + 6, r.y + 2, r.w - 9, 12, [255, 255, 255]);
            } else if title || audio {
                self.fonts.draw_text(fb, 1, &c.name, 9.0 * scale, r.x + 6, r.y + r.h / 2 - 6, r.w - 9, 12, [255, 255, 255]);
            }
            let on = Some(c.id) == self.sel;
            if on || linked.contains(&c.id) {
                fb.stroke_rect_thick(r.x, r.y, r.w, r.h, if on { 2 } else { 1 }, pal.accent);
                if on && r.w > 24 {
                    fb.fill_rect(r.x, r.y + r.h / 4, 4, r.h / 2, pal.accent);
                    fb.fill_rect(r.x + r.w - 4, r.y + r.h / 4, 4, r.h / 2, pal.accent);
                }
            }
        }
        for tr in &t.transitions {
            let (x0, x1) = (self.x_of(tr.start).max(row.x), self.x_of(tr.start + tr.duration).min(row.x + row.w));
            if x1 - x0 < 3 {
                continue;
            }
            let hh = (row.h / 3).clamp(8, 18);
            let y = row.y + row.h - hh - 2;
            fb.fill_round_rect(x0, y, x1 - x0, hh, 3, [245, 158, 11], None);
            for i in 0..x1 - x0 {
                let up = hh * i / (x1 - x0).max(1);
                fb.put_px(x0 + i, y + hh - 1 - up.min(hh - 1), [60, 36, 4]);
            }
        }
    }

    /// A small picture of a source at `at`, kept for the next time.
    fn draw_thumb(&mut self, fb: &mut FrameBuf<'_>, item: ItemId, at: Tick, r: Rect, clip: Rect) {
        // one picture for every two seconds of source is enough to know it by
        let step = secs(2.0).0;
        let at = Tick(at.0 / step * step);
        if self.thumbs.len() > 64 {
            self.thumbs.clear();
        }
        let sources = &self.film.sources;
        let (w, h, px) = self.thumbs.entry((item, at.0)).or_insert_with(|| {
            let frame = sources.0.get(&item).and_then(|s| s.video_frame(FrameRequest { time: at, scale: 0.08 }).ok());
            frame.map_or((0, 0, Vec::new()), |f| (f.width as usize, f.height as usize, f.to_rgba8()))
        });
        if *w == 0 || *h == 0 {
            return;
        }
        for y in 0..r.h {
            let sy = (y as usize * *h) / r.h.max(1) as usize;
            for x in 0..r.w {
                let (dx, dy) = (r.x + x, r.y + y);
                if clip.contains(dx, dy) {
                    let i = (sy * *w + (x as usize * *w) / r.w.max(1) as usize) * 4;
                    fb.put_px(dx, dy, [px[i], px[i + 1], px[i + 2]]);
                }
            }
        }
    }

    fn draw_sidebar(&mut self, fb: &mut FrameBuf<'_>, r: Rect, pal: &CraftPalette, scale: f32) {
        let l = self.lang;
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x, r.y, 1, r.h, pal.border);
        let (x, cw) = (r.x + 10, r.w - 20);
        let mut y = r.y + 10;
        let line = (16.0 * scale) as i32;

        self.fonts.draw_text(fb, 1, l.t("KLIP TERPILIH", "SELECTED CLIP"), 10.0 * scale, x, y, cw, 16, pal.accent);
        y += line;
        let card_h = line * 4 + 14;
        fb.fill_round_rect(x, y, cw, card_h, 6, pal.card, Some(pal.border));
        let clip = self.sel.and_then(|s| self.film.find(s)).map(|(_, c)| c.clone());
        let Some(c) = clip else {
            self.fonts.draw_text(fb, 0, l.t("Klik klip di linimasa", "Click a clip on the timeline"), 10.5 * scale, x + 8, y + 8, cw - 14, 16, pal.muted);
            return;
        };
        let rows = [
            (1, c.name.clone(), pal.ink),
            (2, format!("{} {}", l.t("Masuk ", "Start "), timecode(c.start)), pal.muted),
            (2, format!("{} {}", l.t("Durasi", "Length"), timecode(c.duration)), pal.muted),
            (2, format!("{} {:.0}%", l.t("Laju  ", "Speed "), c.speed * 100.0), pal.accent2),
        ];
        for (i, (face, s, col)) in rows.into_iter().enumerate() {
            self.fonts.draw_text(fb, face, &s, (if i == 0 { 11.5 } else { 10.0 }) * scale, x + 8, y + 7 + i as i32 * line, cw - 14, 16, col);
        }
        y += card_h + 10;

        self.fonts.draw_text(fb, 1, l.t("KOREKSI WARNA", "COLOR CORRECTION"), 10.0 * scale, x, y, cw, 16, pal.accent);
        y += line;
        let step = (27.0 * scale) as i32;
        for (param, range, id_name, en) in SLIDERS {
            let v = self.film.grade_value(c.id, param);
            let mid = middle_of(param);
            self.fonts.draw_text(fb, 0, l.t(id_name, en), 10.0 * scale, x, y, cw / 2, 14, pal.ink);
            let s = if range > 10.0 { format!("{:+.0}", v - mid) } else { format!("{v:+.2}") };
            let sw = self.fonts.measure_width(2, &s, 10.0 * scale);
            self.fonts.draw_text(fb, 2, &s, 10.0 * scale, x + cw - sw, y, sw + 6, 14, if (v - mid).abs() > 1e-6 { pal.accent } else { pal.muted });
            let bar = Rect::new(x, y + (15.0 * scale) as i32, cw, 5);
            fb.fill_round_rect(bar.x, bar.y, bar.w, bar.h, 2, pal.btn, None);
            let at = bar.x + (((v - mid) / range + 1.0) / 2.0 * bar.w as f64).clamp(0.0, bar.w as f64) as i32;
            let zero = bar.x + bar.w / 2;
            fb.fill_rect(zero.min(at), bar.y, (zero - at).abs(), bar.h, pal.accent);
            fb.fill_round_rect(at - 5, bar.y - 3, 10, 11, 5, pal.accent, Some(pal.card));
            self.sliders.push((param, Rect::new(bar.x, bar.y - 7, bar.w, 19)));
            y += step;
        }
        y += 4;

        self.fonts.draw_text(fb, 1, l.t("EFEK", "EFFECTS"), 10.0 * scale, x, y, cw, 16, pal.accent);
        y += line;
        let ph = (20.0 * scale) as i32;
        for e in &c.effects {
            if y + ph > r.y + r.h - 6 {
                break;
            }
            fb.fill_round_rect(x, y, cw, ph - 3, 4, pal.btn, None);
            fb.fill_round_rect(x + 7, y + ph / 2 - 5, 6, 6, 3, if e.enabled { pal.accent2 } else { pal.muted }, None);
            let name = filmcraft_project::find_effect(&e.effect).map_or(e.effect.clone(), |d| d.name.to_string());
            let extra = match (&*e.effect, self.film.look(c.id)) {
                ("lumetri", i) if i > 0 => LOOKS.iter().find(|k| k.0 == i).map(|k| format!(" · {}", l.t(k.1, k.2))).unwrap_or_default(),
                _ => String::new(),
            };
            self.fonts.draw_text(fb, 0, &(name + &extra), 10.0 * scale, x + 19, y + 2, cw - 24, 14, pal.ink);
            y += ph;
        }
    }

    pub fn share_painted(&self) -> f64 {
        let bg = [self.framebuffer[0], self.framebuffer[1], self.framebuffer[2]];
        let n = self.framebuffer.len() / 4;
        self.framebuffer.chunks_exact(4).filter(|p| p[..3] != bg).count() as f64 / n.max(1) as f64
    }
}

/// How far a grading slider goes either side of its middle.
fn range_of(param: &str) -> f64 {
    SLIDERS.iter().find(|s| s.0 == param).map_or(100.0, |s| s.1)
}

fn middle_of(param: &str) -> f64 {
    if param == "saturation" { 100.0 } else { 0.0 }
}

/// The largest 16:9 picture in a space.
fn fit(w: i32, h: i32) -> (i32, i32) {
    let (w, h) = (w.max(64), h.max(36));
    if w * 9 > h * 16 { (h * 16 / 9, h) } else { (w, w * 9 / 16) }
}

/// Draw a picture into `r`, blending neighbouring pixels.
fn stretch(fb: &mut FrameBuf<'_>, r: Rect, w: usize, h: usize, px: &[u8]) {
    if w == 0 || h == 0 || px.len() < w * h * 4 {
        return;
    }
    if (w as i32, h as i32) == (r.w, r.h) {
        fb.blit_clipped(r.x, r.y, r.w, r.h, px, r);
        return;
    }
    let map = |i: i32, n: i32, m: usize| {
        let p = ((i as f32 + 0.5) * m as f32 / n as f32 - 0.5).clamp(0.0, (m - 1) as f32);
        (p as usize, (p as usize + 1).min(m - 1), (p.fract() * 256.0) as u32)
    };
    let xs: Vec<(usize, usize, u32)> = (0..r.w).map(|x| map(x, r.w, w)).collect();
    for y in 0..r.h {
        let (y0, y1, fy) = map(y, r.h, h);
        for (x, &(x0, x1, fx)) in xs.iter().enumerate() {
            let at = |x: usize, y: usize, c: usize| px[(y * w + x) * 4 + c] as u32;
            let col = std::array::from_fn(|c| {
                let a = at(x0, y0, c) * (256 - fx) + at(x1, y0, c) * fx;
                let b = at(x0, y1, c) * (256 - fx) + at(x1, y1, c) * fx;
                ((a * (256 - fy) + b * fy) >> 16) as u8
            });
            fb.put_px(r.x + x as i32, r.y + y, col);
        }
    }
}

fn triangle(fb: &mut FrameBuf<'_>, cx: i32, cy: i32, s: i32, right: bool, col: [u8; 3]) {
    for i in 0..=s * 2 {
        let half = if right { s - i / 2 } else { i / 2 };
        fb.fill_rect(cx - s + i, cy - half, 1, half * 2 + 1, col);
    }
}

/// Add light to one channel of a pixel.
fn add_px(fb: &mut FrameBuf<'_>, x: i32, y: i32, c: usize, v: u32) {
    if x >= 0 && y >= 0 && x < fb.width && y < fb.height {
        let i = (y as usize * fb.width as usize + x as usize) * 4 + c;
        fb.pixels[i] = (fb.pixels[i] as u32 + v).min(255) as u8;
    }
}

fn draw_wave(fb: &mut FrameBuf<'_>, a: Rect, w: &Waveform) {
    for part in 0..=4 {
        let y = a.y + (a.h - 1) * part / 4;
        fb.fill_rect(a.x, y, a.w, 1, [30, 38, 54]);
    }
    for (c, g) in w.traces.iter().take(3).enumerate() {
        for x in 0..a.w {
            let col = (x as usize * g.cols) / a.w.max(1) as usize;
            for y in 0..a.h {
                let row = ((a.h - 1 - y) as usize * (g.rows - 1)) / (a.h - 1).max(1) as usize;
                let n = g.at(col, row);
                if n > 0 {
                    add_px(fb, a.x + x, a.y + y, c, (60 + n * 45).min(230));
                }
            }
        }
    }
}

fn draw_vector(fb: &mut FrameBuf<'_>, a: Rect, v: &Vectorscope, matrix: filmcraft_scopes::Matrix) {
    let size = a.w.min(a.h);
    let (x0, y0) = (a.x + (a.w - size) / 2, a.y + (a.h - size) / 2);
    fb.fill_rect(x0, y0 + size / 2, size, 1, [30, 38, 54]);
    fb.fill_rect(x0 + size / 2, y0, 1, size, [30, 38, 54]);
    for k in 0..180 {
        let (s, c) = (k as f32 * 2.0).to_radians().sin_cos();
        fb.put_px(x0 + size / 2 + (c * size as f32 * 0.48) as i32, y0 + size / 2 + (s * size as f32 * 0.48) as i32, [44, 54, 76]);
    }
    let n = v.size - 1;
    let place = |cell: (usize, usize)| (x0 + (cell.0 * (size - 1) as usize / n) as i32, y0 + (cell.1 * (size - 1) as usize / n) as i32);
    for y in 0..v.size {
        for x in 0..v.size {
            let hits = v.at(x, y);
            if hits > 0 {
                let [cb, cr] = v.point(x, y);
                let (px, py) = place((x, y));
                // the color this place stands for, brighter where more pixels are
                let lum = 0.45 + (hits as f32).ln() * 0.09;
                let rgb = [lum + 1.575 * cr, lum - 0.187 * cb - 0.468 * cr, lum + 1.856 * cb].map(|v| (v.clamp(0.08, 1.0) * 255.0) as u8);
                fb.put_px(px, py, rgb);
            }
        }
    }
    for t in targets(matrix, 0.75) {
        if let Some(cell) = v.cell(t.cb, t.cr) {
            let (px, py) = place(cell);
            fb.stroke_rect(px - 3, py - 3, 7, 7, t.rgb.map(|v| (80.0 + v * 220.0) as u8));
        }
    }
}
