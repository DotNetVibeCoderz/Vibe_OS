//! SoundCraft UI on `craft-bz-ui` (5-Tab Office Ribbon + Phone/Tablet/Desktop/TV chrome): the arrangement,
//! the mixer and the piano roll over one `soundcraft-model` session, played by the `soundcraft-mix` engine.

use std::collections::HashMap;

use craft_bz_fonts::FontPair;
use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn, RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec,
    RibbonState, RibbonTab, TextPainter, render_ribbon_chrome, save_document,
};
use soundcraft_midi::note_name;
use soundcraft_mix::MixEngine;
use soundcraft_model::{AutoParam, ClipContent, ClipId, Session, SourceId, TrackId, TrackKind};

use crate::bz_win::{self, KEY_DOWN, KEY_END, KEY_HOME, KEY_LEFT, KEY_RIGHT, KEY_UP};
use crate::i18n::Lang;
use crate::project::{self, EFFECTS, PPQ, RATE, SongIds};
use crate::tape::{Levels, Tape, pcm};

const UNDO_LIMIT: usize = 40;
/// Frames mixed at a time, and how much sound to keep queued in the OS.
const BLOCK: usize = 1024;
const AHEAD_MS: u64 = 260;
/// Blocks mixed before the first sound, to see whether this computer is fast enough.
const PROBE: u32 = 6;
const SPECTRUM: usize = 28;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum View {
    Arrange,
    Mixer,
    Roll,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ExportKind {
    Wav,
    Midi,
    Bundle,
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
    ToggleLoop,
    Tempo(i32),
    Undo,
    Redo,
    Select(TrackId),
    SelectStep(i32),
    Mute(TrackId),
    Solo(TrackId),
    MuteSelected,
    SoloSelected,
    Volume(i32),
    Pan(i32),
    AddInstrument(usize),
    DeleteTrack,
    Effect(usize),
    Quantize,
    Transpose(i32),
    SetView(View),
    ZoomIn,
    ZoomOut,
    ZoomReset,
}

/// What a drag with the left button is doing.
#[derive(Clone, Copy)]
enum Drag {
    /// Moving a clip along its track. `grab`: samples between the clip's start and the pointer.
    Clip { track: TrackId, clip: ClipId, grab: i64, saved: bool },
    Fader { track: TrackId, area: Rect, saved: bool },
    /// Moving a note: clip and note index, ticks between its start and the pointer.
    Note { clip: usize, index: usize, grab: i64, saved: bool },
    Playhead,
}

struct Snapshot {
    session: Session,
    sel: TrackId,
}

pub struct SoundCraftApp {
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub session: Session,
    pub ids: SongIds,
    pub sel: TrackId,
    pub view: View,
    pub zoom_pct: i32,
    pub playing: bool,
    /// The next sample to mix.
    pub pos: i64,
    pub ribbon: RibbonState,
    pub status_msg: String,
    pub engine: MixEngine,
    /// Mixing time as a share of the time the sound lasts.
    pub load: f32,
    /// There is a sound card that takes a stream.
    pub audible: bool,
    edited: bool,
    /// First sample shown when zoomed in.
    scroll: i64,
    block: Vec<Vec<f32>>,
    pending: Vec<i16>,
    /// This computer mixes slower than the song plays, and the sound mixed ahead for it.
    pub slow: bool,
    pub tape: Option<Tape>,
    /// Goes up with every change of the song.
    rev: u64,
    /// Blocks and milliseconds of the probe since playback started.
    probe: (u32, u64),
    /// What the meters show while the tape plays.
    shown: Option<Levels>,
    /// Where and when silent playback (no sound card) started.
    clock: Option<(u64, i64)>,
    spectrum: [f32; SPECTRUM],
    waves: HashMap<SourceId, Vec<f32>>,
    undo: Vec<Snapshot>,
    redo: Vec<Snapshot>,
    drag: Option<Drag>,
    lane: Rect,
    rows: Vec<(TrackId, Rect)>,
    faders: Vec<(TrackId, Rect)>,
    roll: Roll,
    fonts: FontPair,
    ribbon_hits: Vec<(Rect, RibbonHit<Action>)>,
    hits: Vec<(Rect, Action)>,
}

/// The piano roll's grid on the screen.
#[derive(Clone, Copy)]
struct Roll {
    area: Rect,
    top: i32,
    row_h: i32,
}

fn db_text(db: f32) -> String {
    if db <= -100.0 { "-inf".into() } else { format!("{db:+.1}") }
}

/// A fader's travel: 0 at the bottom (-60 dB) to 1 at the top (+12 dB).
fn fader_pos(db: f32) -> f32 {
    ((db + 60.0) / 72.0).clamp(0.0, 1.0)
}

fn meter_pos(peak: f32) -> f32 {
    ((20.0 * peak.max(1e-6).log10() + 60.0) / 60.0).clamp(0.0, 1.0)
}

fn mix(a: [u8; 3], b: [u8; 3], t: f32) -> [u8; 3] {
    std::array::from_fn(|i| (a[i] as f32 + (b[i] as f32 - a[i] as f32) * t) as u8)
}

impl SoundCraftApp {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        let (session, ids) = project::build_song(!lang.is_en());
        let sel = ids.lead;
        let mut app = Self {
            width,
            height,
            framebuffer: vec![0u8; (width as usize) * (height as usize) * 4],
            lang,
            dark,
            session,
            ids,
            sel,
            view: View::Arrange,
            zoom_pct: 100,
            playing: false,
            pos: 0,
            ribbon: RibbonState::default(),
            status_msg: lang.t("Siap — tekan Spasi untuk memutar", "Ready — press Space to play").into(),
            engine: MixEngine::new(RATE as f32, BLOCK),
            load: 0.0,
            audible: false,
            edited: false,
            scroll: 0,
            block: vec![vec![0.0; BLOCK]; 2],
            pending: Vec::new(),
            slow: false,
            tape: None,
            rev: 0,
            probe: (0, 0),
            shown: None,
            clock: None,
            spectrum: [0.0; SPECTRUM],
            waves: HashMap::new(),
            undo: Vec::new(),
            redo: Vec::new(),
            drag: None,
            lane: Rect::new(0, 0, 1, 1),
            rows: Vec::new(),
            faders: Vec::new(),
            roll: Roll { area: Rect::new(0, 0, 1, 1), top: 84, row_h: 10 },
            fonts: FontPair::new(),
            ribbon_hits: Vec::with_capacity(64),
            hits: Vec::with_capacity(96),
        };
        app.engine.measure_loudness(true);
        app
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

    fn snapshot(&mut self) {
        if self.undo.len() >= UNDO_LIMIT {
            self.undo.remove(0);
        }
        self.undo.push(Snapshot { session: self.session.clone(), sel: self.sel });
        self.redo.clear();
        self.edited = true;
        self.rev += 1;
    }

    fn step(&mut self, back: bool) {
        let from = if back { &mut self.undo } else { &mut self.redo };
        let Some(s) = from.pop() else {
            self.status_msg = self.lang.t("Tidak ada langkah lagi", "Nothing more to step through").into();
            return;
        };
        let now = Snapshot { session: std::mem::replace(&mut self.session, s.session), sel: std::mem::replace(&mut self.sel, s.sel) };
        if back { self.redo.push(now) } else { self.undo.push(now) }
        self.rev += 1;
        self.status_msg = format!("{} ({} / {})", if back { "Undo" } else { "Redo" }, self.undo.len(), self.redo.len());
    }

    fn load_song(&mut self) {
        let (session, ids) = project::build_song(!self.lang.is_en());
        self.session = session;
        self.sel = ids.lead;
        self.ids = ids;
        self.edited = false;
        self.undo.clear();
        self.redo.clear();
        self.waves.clear();
        self.rev += 1;
        self.seek(0);
    }

    /// Open a session bundle or a MIDI file. Returns the number of tracks.
    pub fn open_file(&mut self, path: &str) -> Result<usize, String> {
        let bytes = std::fs::read(path).map_err(|e| format!("{path}: {e}"))?;
        let name = path.rsplit(['/', '\\']).next().unwrap_or(path);
        let s = project::open_bytes(name.rsplit_once('.').map_or(name, |n| n.0), &bytes)?;
        self.sel = s.tracks.first().map(|t| t.id).ok_or("no tracks")?;
        self.session = s;
        self.edited = true;
        self.undo.clear();
        self.redo.clear();
        self.waves.clear();
        self.rev += 1;
        self.seek(0);
        self.status_msg = format!("{}: {name}", self.lang.t("Dibuka", "Opened"));
        Ok(self.session.tracks.len())
    }

    fn track_name(&self, id: TrackId) -> String {
        self.session.track(id).map(|t| t.name.clone()).unwrap_or_default()
    }

    fn is_instrument(&self) -> bool {
        self.session.track(self.sel).is_some_and(|t| t.kind == TrackKind::Instrument)
    }

    pub fn end(&self) -> i64 {
        project::song_end(&self.session).max(project::bar_at(&self.session, 4))
    }

    fn seek(&mut self, pos: i64) {
        self.pos = pos.clamp(0, self.end());
        self.pending.clear();
        self.clock = None;
        // the tape goes on being mixed when the new place is on it
        if !self.tape.as_ref().is_some_and(|t| t.fits(self.pos, self.end(), self.rev)) {
            self.tape = None;
            self.probe = (0, 0);
            self.engine.reset();
            self.engine.reset_loudness();
        }
    }

    /// The sample heard now: what is queued in the OS has been mixed but not played.
    pub fn heard(&self) -> i64 {
        let queued = if self.playing && self.audible { bz_win::audio_queued_ms().unwrap_or(0) as i64 * RATE as i64 / 1000 } else { 0 };
        let p = self.pos - queued - self.pending.len() as i64 / 2;
        if p < 0 && self.session.edit.loop_playback && self.playing { p + self.end() } else { p.max(0) }
    }

    /// Mix one block at the playhead into `self.block` and move on. Returns the frames mixed.
    pub fn mix_block(&mut self) -> usize {
        let left = self.end() - self.pos;
        if left <= 0 {
            if !self.session.edit.loop_playback {
                self.playing = false;
                return 0;
            }
            // the engine sees the jump and starts the notes of the first bar again
            self.pos = 0;
        }
        let n = BLOCK.min((self.end() - self.pos).max(1) as usize);
        self.block.iter_mut().for_each(|c| c.resize(BLOCK, 0.0));
        self.engine.render(&self.session, self.pos, n, &mut self.block);
        self.pos += n as i64;
        n
    }

    fn block_mono(&self, n: usize) -> Vec<f32> {
        self.block[0][..n].iter().zip(&self.block[1][..n]).map(|(l, r)| (l + r) * 0.5).collect()
    }

    fn measure_spectrum(&mut self, mono: &[f32]) {
        if mono.len() < 512 {
            return;
        }
        let bins = soundcraft_dsp::spectrum::magnitude_db(mono, 1024);
        for (i, v) in self.spectrum.iter_mut().enumerate() {
            // from 40 Hz to 18 kHz in equal steps of pitch
            let edge = |k: usize| 40.0 * 450f32.powf(k as f32 / SPECTRUM as f32) * 1024.0 / RATE as f32;
            let (a, b) = (edge(i) as usize, (edge(i + 1) as usize).max(edge(i) as usize + 1));
            let top = bins.get(a..b.min(bins.len())).unwrap_or(&[]).iter().fold(-120f32, |m, x| m.max(*x));
            let now = ((top + 78.0) / 70.0).clamp(0.0, 1.0);
            *v = if now > *v { now } else { *v * 0.8 + now * 0.2 };
        }
    }

    /// Keep the sound going. Call it often; returns true when the picture has something new.
    pub fn tick(&mut self) -> bool {
        if !self.playing {
            return false;
        }
        let queued = bz_win::audio_queued_ms();
        self.audible = queued.is_some();
        let Some(mut queued) = queued else {
            // no sound card: the playhead and the meters follow the clock
            let now = bz_win::now_ms();
            let (t0, p0) = *self.clock.get_or_insert((now, self.pos));
            let target = p0 + (now - t0) as i64 * RATE as i64 / 1000;
            if self.pos >= target {
                return false;
            }
            let before = self.pos;
            let n = self.mix_block();
            if self.pos < before || target - self.pos > RATE as i64 / 4 {
                self.clock = None;
            }
            let mono = self.block_mono(n);
            self.measure_spectrum(&mono);
            return true;
        };
        if self.slow {
            return self.roll_tape(queued);
        }
        let mut moved = false;
        while queued < AHEAD_MS && self.playing {
            if self.pending.is_empty() || self.probe.0 < PROBE {
                let t0 = bz_win::now_ms();
                let n = self.mix_block();
                let took = bz_win::now_ms().saturating_sub(t0);
                self.load = self.load * 0.95 + 0.05 * took as f32 / (n.max(1) as f32 * 1000.0 / RATE as f32);
                self.pending.extend(self.block[0][..n].iter().zip(&self.block[1][..n]).flat_map(|(l, r)| [pcm(*l), pcm(*r)]));
                let mono = self.block_mono(n);
                self.measure_spectrum(&mono);
                moved = true;
                if self.probe.0 < PROBE {
                    // nothing is heard until it is known how fast this computer is
                    self.probe = (self.probe.0 + 1, self.probe.1 + took);
                    if self.probe.0 < PROBE {
                        continue;
                    }
                    self.load = self.probe.1 as f32 / (PROBE as f32 * BLOCK as f32 * 1000.0 / RATE as f32);
                }
                if self.load > 0.9 {
                    // from here on, the sound is mixed first and then played
                    self.pos = self.heard();
                    self.pending.clear();
                    self.slow = true;
                    return true;
                }
            }
            match bz_win::audio_write(&self.pending) {
                Some(0) | None => break,
                Some(took) => {
                    self.pending.drain(..took.min(self.pending.len()));
                    queued += took as u64 / 2 * 1000 / RATE as u64;
                }
            }
        }
        moved
    }

    /// Playback on a slow computer: play what is on the tape, and mix on whenever there is time.
    fn roll_tape(&mut self, mut queued: u64) -> bool {
        let end = self.end();
        if self.pos >= end {
            if !self.session.edit.loop_playback {
                self.playing = false;
                return true;
            }
            self.pos = 0;
        }
        if !self.tape.as_ref().is_some_and(|t| t.fits(self.pos, end, self.rev)) {
            self.engine.reset();
            self.engine.reset_loudness();
            self.tape = Some(Tape::new(self.pos, end, self.rev, BLOCK, bz_win::now_ms()));
        }
        let Some(mut tape) = self.tape.take() else { return false };
        tape.count(bz_win::now_ms());
        if !tape.rolling {
            let ready = tape.ready(self.pos);
            tape.rolling = ready >= 1.0;
            self.status_msg = if tape.rolling {
                self.lang.t("Memutar", "Playing").into()
            } else {
                format!("{} {:.0}%", self.lang.t("Komputer ini lebih lambat dari lagunya; menyiapkan suara", "This computer is slower than the song; preparing the sound"), ready * 100.0)
            };
        }
        while tape.rolling && queued < 2 * AHEAD_MS && self.pos < end {
            let at = (self.pos - tape.from) as usize * 2;
            let some = &tape.pcm[at..(at + BLOCK * 2).min(tape.pcm.len())];
            if some.is_empty() {
                // the mixing fell behind after all: wait for more
                tape.rolling = false;
                break;
            }
            match bz_win::audio_write(some) {
                Some(0) | None => break,
                Some(took) => {
                    self.pos += took as i64 / 2;
                    queued += took as u64 / 2 * 1000 / RATE as u64;
                }
            }
        }
        if !tape.complete() {
            let t0 = bz_win::now_ms();
            tape.mix(&mut self.engine, &self.session, &mut self.block);
            let took = bz_win::now_ms().saturating_sub(t0) as f32;
            self.load = self.load * 0.95 + 0.05 * took / (BLOCK as f32 * 1000.0 / RATE as f32);
        } else {
            self.load *= 0.95;
        }
        // the meters show what is heard
        self.shown = tape.rolling.then(|| tape.levels_at(self.pos - queued as i64 * RATE as i64 / 1000).cloned()).flatten();
        self.tape = Some(tape);
        true
    }

    /// The song is heard: it plays, and it is not being measured or mixed ahead first.
    pub fn sounding(&self) -> bool {
        self.playing && self.audible && self.probe.0 >= PROBE && (!self.slow || self.tape.as_ref().is_some_and(|t| t.rolling))
    }

    /// The tape needs more sound: every moment goes to the mixing.
    pub fn mixing_ahead(&self) -> bool {
        self.slow && self.audible && self.tape.as_ref().is_none_or(|t| !t.complete())
    }

    /// The meters of a track, of the main output, and its loudness.
    fn track_peak(&self, id: TrackId) -> [f32; 2] {
        match (&self.shown, self.playing, self.slow) {
            (_, false, _) | (None, _, true) => [0.0; 2],
            (Some(s), ..) => s.track(id),
            _ => self.engine.meters.get(&id).map_or([0.0; 2], |m| m.peak),
        }
    }

    fn main_levels(&self) -> ([f32; 2], soundcraft_mix::Loudness) {
        match (&self.shown, self.slow) {
            (Some(s), _) => (if self.playing { s.main } else { [0.0; 2] }, s.loudness),
            (None, true) => ([0.0; 2], self.engine.main_loudness),
            _ => (if self.playing { self.engine.main_meter.peak } else { [0.0; 2] }, self.engine.main_loudness),
        }
    }

    /// The spectrum of what is heard from the tape. Once for each picture.
    fn tape_spectrum(&mut self) {
        let at = self.heard();
        let Some(t) = self.tape.as_ref().filter(|t| self.slow && self.playing && t.rolling) else { return };
        let i = (at - t.from).max(0) as usize * 2;
        let mono: Vec<f32> = t.pcm.get(i..i + 2048).unwrap_or(&[]).chunks(2).map(|f| (f[0] as f32 + f[1] as f32) / 65536.0).collect();
        self.measure_spectrum(&mono);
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
                    let (pos, sel) = (self.pos, self.session.tracks.iter().position(|t| t.id == self.sel));
                    self.load_song();
                    self.pos = pos;
                    if let Some(t) = sel.and_then(|i| self.session.tracks.get(i)) {
                        self.sel = t.id;
                    }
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
                self.load_song();
                self.status_msg = l.t("Lagu direset", "Song reset").into();
            }
            Action::Export(kind) => self.export(kind),
            Action::Play => {
                self.playing = !self.playing;
                self.clock = None;
                self.probe = (0, 0);
                if self.playing {
                    if self.pos >= self.end() {
                        self.seek(0);
                    }
                    self.audible = bz_win::audio_queued_ms().is_some();
                    self.status_msg = if self.audible { l.t("Memutar", "Playing") } else { l.t("Memutar tanpa suara (tidak ada kartu suara)", "Playing silently (no sound card)") }.into();
                } else {
                    self.pos = self.heard();
                    self.pending.clear();
                    self.status_msg = l.t("Berhenti", "Stopped").into();
                }
            }
            Action::Rewind => {
                self.seek(0);
                self.status_msg = l.t("Kembali ke awal", "Back to the start").into();
            }
            Action::ToggleLoop => {
                let on = !self.session.edit.loop_playback;
                self.session.edit.loop_playback = on;
                self.status_msg = format!("Loop: {}", if on { "ON" } else { "OFF" });
            }
            Action::Tempo(d) => {
                self.snapshot();
                let bar = self.pos as f64 / self.end().max(1) as f64;
                let bpm = self.bpm() + d as f64;
                project::set_tempo(&mut self.session, bpm);
                self.pos = (bar * self.end() as f64) as i64;
                self.status_msg = format!("Tempo: {:.0} BPM", self.bpm());
            }
            Action::Undo => self.step(true),
            Action::Redo => self.step(false),
            Action::Select(id) => {
                self.sel = id;
                self.status_msg = format!("{}: {}", l.t("Trek", "Track"), self.track_name(id));
            }
            Action::SelectStep(d) => {
                let n = self.session.tracks.len() as i32;
                let i = self.session.tracks.iter().position(|t| t.id == self.sel).unwrap_or(0) as i32;
                if let Some(t) = self.session.tracks.get((i + d).rem_euclid(n.max(1)) as usize) {
                    self.apply_action(Action::Select(t.id));
                }
            }
            Action::MuteSelected => self.apply_action(Action::Mute(self.sel)),
            Action::SoloSelected => self.apply_action(Action::Solo(self.sel)),
            Action::Mute(id) => {
                self.snapshot();
                if let Some(t) = self.session.track_mut(id) {
                    t.mixer.mute = !t.mixer.mute;
                    self.status_msg = format!("{}: Mute {}", t.name, if t.mixer.mute { "ON" } else { "OFF" });
                }
            }
            Action::Solo(id) => {
                self.snapshot();
                if let Some(t) = self.session.track_mut(id) {
                    t.mixer.solo = !t.mixer.solo;
                    self.status_msg = format!("{}: Solo {}", t.name, if t.mixer.solo { "ON" } else { "OFF" });
                }
            }
            Action::Volume(d) => {
                self.snapshot();
                let db = self.session.track(self.sel).map_or(0.0, |t| t.mixer.volume_db) + d as f32;
                self.set_volume(self.sel, db);
            }
            Action::Pan(d) => {
                self.snapshot();
                if let Some(t) = self.session.track_mut(self.sel) {
                    let c = (pan_of(&t.mixer.pan) + d as f32 / 100.0).clamp(-1.0, 1.0);
                    t.mixer.pan = if t.channels() < 2 { vec![c] } else { soundcraft_mix::mono_instrument_pan(c).to_vec() };
                    self.status_msg = format!("{}: Pan {}", t.name, pan_text(c));
                }
            }
            Action::AddInstrument(i) => {
                self.snapshot();
                let (plugin, name) = if i == 0 { ("subtractive_synth", "Synth") } else { ("drum_synth", "Drum") };
                self.sel = project::add_instrument(&mut self.session, plugin, name);
                self.view = View::Roll;
                self.status_msg = format!("+ {} — {}", self.track_name(self.sel), l.t("klik di piano roll untuk menulis not", "click in the piano roll to write notes"));
            }
            Action::DeleteTrack => {
                if self.session.track(self.sel).is_some_and(|t| t.kind == TrackKind::Master) {
                    self.status_msg = l.t("Trek Master tidak bisa dihapus", "The Master track stays").into();
                    return;
                }
                self.snapshot();
                let name = self.track_name(self.sel);
                let i = self.session.tracks.iter().position(|t| t.id == self.sel).unwrap_or(0);
                self.session.tracks.retain(|t| t.id != self.sel);
                if let Some(t) = self.session.tracks.get(i.min(self.session.tracks.len().saturating_sub(1))) {
                    self.sel = t.id;
                }
                self.status_msg = format!("{}: {name}", l.t("Dihapus", "Deleted"));
            }
            Action::Effect(i) => {
                self.snapshot();
                if let Some(on) = project::toggle_effect(&mut self.session, self.sel, i) {
                    self.status_msg = format!("{}: {} {}", self.track_name(self.sel), EFFECTS[i].1, if on { "ON" } else { "OFF" });
                }
            }
            Action::Quantize | Action::Transpose(_) if !self.is_instrument() => {
                self.status_msg = l.t("Pilih trek instrumen dulu", "Select an instrument track first").into();
            }
            Action::Quantize => {
                self.snapshot();
                let n = project::quantize(&mut self.session, self.sel, PPQ / 4);
                self.status_msg = format!("Quantize 1/16: {n} {}", l.t("not", "notes"));
            }
            Action::Transpose(d) => {
                self.snapshot();
                let n = project::transpose(&mut self.session, self.sel, d);
                self.status_msg = format!("{} {d:+}: {n} {}", l.t("Transpos", "Transpose"), l.t("not", "notes"));
            }
            Action::SetView(v) => self.view = v,
            Action::ZoomIn => self.zoom_pct = (self.zoom_pct + 50).min(800),
            Action::ZoomOut => self.zoom_pct = (self.zoom_pct - 50).max(100),
            Action::ZoomReset => self.zoom_pct = 100,
        }
    }

    pub fn bpm(&self) -> f64 {
        self.session.tempo.tempo_at_tick(0)
    }

    fn set_volume(&mut self, id: TrackId, db: f32) {
        if let Some(t) = self.session.track_mut(id) {
            let db = db.clamp(-60.0, 12.0);
            let by = db - t.mixer.volume_db;
            t.mixer.volume_db = db;
            // volume automation moves along, or the fader would do nothing
            for lane in t.automation.iter_mut().filter(|a| a.param == AutoParam::Volume) {
                lane.points.iter_mut().for_each(|p| p.value = (p.value + by).clamp(-144.0, 12.0));
            }
            self.status_msg = format!("{}: {} dB", t.name, db_text(db));
        }
    }

    pub fn export_bytes(&self, ext: &str) -> Result<Vec<u8>, String> {
        match ext {
            "wav" => project::export_wav(&self.session),
            "mid" => project::export_midi(&self.session),
            "scraftz" | "scz" => project::export_bundle(&self.session),
            other => Err(format!("unknown export type '.{other}' (use .wav, .mid or .scraftz)")),
        }
    }

    fn export(&mut self, kind: ExportKind) {
        let ext = match kind {
            ExportKind::Wav => "wav",
            ExportKind::Midi => "mid",
            ExportKind::Bundle => "scz",
        };
        let done = self.export_bytes(ext).and_then(|b| Ok((b.len(), save_document("SOUND", ext, &b)?)));
        self.status_msg = match done {
            Ok((n, path)) => format!("{}: {path} ({} KB)", self.lang.t("Tersimpan", "Saved"), n / 1024),
            Err(e) => format!("{}: {e}", self.lang.t("Gagal menyimpan", "Could not save")),
        };
    }

    // ---- positions -------------------------------------------------------------------------------

    /// Samples shown across the lanes.
    fn span(&self) -> i64 {
        (self.end() * 100 / self.zoom_pct.max(1) as i64).max(1)
    }

    fn x_of(&self, sample: i64) -> i32 {
        self.lane.x + ((sample - self.scroll) as f64 * self.lane.w as f64 / self.span() as f64).round() as i32
    }

    fn sample_at(&self, x: i32) -> i64 {
        self.scroll + ((x - self.lane.x) as f64 * self.span() as f64 / self.lane.w.max(1) as f64) as i64
    }

    /// The nearest sixteenth.
    fn snap(&self, sample: i64) -> i64 {
        let (t, sr) = (&self.session.tempo, self.session.sample_rate);
        let grid = PPQ / 4;
        t.tick_to_samples((t.samples_to_ticks(sample.max(0), sr) + grid / 2).div_euclid(grid) * grid, sr)
    }

    pub fn clip_center(&self, track: TrackId, i: usize) -> Option<(i32, i32)> {
        let row = self.rows.iter().find(|(t, _)| *t == track)?.1;
        let c = self.session.track(track)?.playlist()?.clips.get(i)?;
        Some(((self.x_of(c.start) + self.x_of(c.end())) / 2, row.y + row.h / 2))
    }

    pub fn fader_area(&self, track: TrackId) -> Option<Rect> {
        self.faders.iter().find(|(t, _)| *t == track).map(|f| f.1)
    }

    /// The screen point of a tick and pitch in the piano roll.
    pub fn roll_point(&self, tick: i64, pitch: u8) -> (i32, i32) {
        let x = self.x_of(self.session.tempo.tick_to_samples(tick, self.session.sample_rate));
        (x, self.roll.area.y + (self.roll.top - pitch as i32) * self.roll.row_h + self.roll.row_h / 2)
    }

    /// The note of the selected track at a tick and pitch: clip index and note index.
    fn note_at(&self, tick: i64, pitch: u8) -> Option<(usize, usize)> {
        let (t, sr) = (&self.session.tempo, self.session.sample_rate);
        self.session.track(self.sel)?.playlist()?.clips.iter().enumerate().find_map(|(ci, c)| {
            let ClipContent::Midi { sequence } = &c.content else { return None };
            let at = tick - t.samples_to_ticks(c.start, sr);
            sequence.notes.iter().position(|n| n.pitch == pitch && at >= n.start && at < n.start + n.length).map(|ni| (ci, ni))
        })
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
        match self.view {
            View::Mixer => {
                if let Some(&(track, area)) = self.faders.iter().find(|f| f.1.contains(x, y)) {
                    self.sel = track;
                    self.drag = Some(Drag::Fader { track, area, saved: false });
                    self.handle_drag(x, y);
                }
            }
            View::Arrange if self.lane.contains(x, y) => {
                let at = self.sample_at(x);
                match self.rows.iter().find(|r| r.1.contains(x, y)).map(|r| r.0) {
                    Some(track) => {
                        self.apply_action(Action::Select(track));
                        let clip = self.session.track(track).and_then(|t| t.playlist()).and_then(|p| p.clips.iter().find(|c| at >= c.start && at < c.end()));
                        if let Some(c) = clip {
                            self.drag = Some(Drag::Clip { track, clip: c.id, grab: at - c.start, saved: false });
                        }
                    }
                    // the ruler
                    None => {
                        self.drag = Some(Drag::Playhead);
                        self.handle_drag(x, y);
                    }
                }
            }
            View::Roll if self.roll.area.contains(x, y) => self.roll_click(x, y),
            _ => {}
        }
    }

    /// Take hold of a note, or write a new one.
    fn roll_click(&mut self, x: i32, y: i32) {
        if !self.is_instrument() {
            self.status_msg = self.lang.t("Pilih trek instrumen dulu", "Select an instrument track first").into();
            return;
        }
        let sr = self.session.sample_rate;
        let tick = self.session.tempo.samples_to_ticks(self.sample_at(x).max(0), sr);
        let pitch = (self.roll.top - (y - self.roll.area.y) / self.roll.row_h.max(1)).clamp(0, 127) as u8;
        if let Some((clip, index)) = self.note_at(tick, pitch) {
            let start = self.clip_notes(clip).and_then(|(at, n)| n.get(index).map(|n| n.start + at)).unwrap_or(tick);
            self.drag = Some(Drag::Note { clip, index, grab: tick - start, saved: false });
            return;
        }
        let grid = PPQ / 4;
        let at = tick.div_euclid(grid) * grid;
        let sample = self.session.tempo.tick_to_samples(at, sr);
        let clips = self.session.track(self.sel).and_then(|t| t.playlist()).map(|p| &p.clips);
        let Some(clip) = clips.and_then(|c| c.iter().position(|c| sample >= c.start - 1 && sample < c.end())) else {
            self.status_msg = self.lang.t("Tidak ada klip di sini", "There is no clip here").into();
            return;
        };
        self.snapshot();
        let base = self.clip_notes(clip).map_or(0, |c| c.0);
        if let Some(notes) = self.notes_mut(clip) {
            notes.push(project::note(at - base, PPQ / 2 - 20, pitch, 96));
        }
        self.status_msg = format!("+ {} ", note_name(pitch));
    }

    /// Start tick and notes of a MIDI clip of the selected track.
    fn clip_notes(&self, clip: usize) -> Option<(i64, &Vec<soundcraft_midi::Note>)> {
        let c = self.session.track(self.sel)?.playlist()?.clips.get(clip)?;
        let ClipContent::Midi { sequence } = &c.content else { return None };
        Some((self.session.tempo.samples_to_ticks(c.start, self.session.sample_rate), &sequence.notes))
    }

    fn notes_mut(&mut self, clip: usize) -> Option<&mut Vec<soundcraft_midi::Note>> {
        match &mut self.session.track_mut(self.sel)?.playlist_mut()?.clips.get_mut(clip)?.content {
            ClipContent::Midi { sequence } => Some(&mut sequence.notes),
            _ => None,
        }
    }

    /// The pointer moved with the left button held. Returns true when there is something new to show.
    pub fn handle_drag(&mut self, x: i32, y: i32) -> bool {
        if !matches!(self.drag, None | Some(Drag::Playhead)) {
            self.rev += 1;
        }
        match self.drag {
            Some(Drag::Playhead) => {
                let to = self.sample_at(x).clamp(0, self.end());
                self.seek(to);
                let b = self.session.tempo.bar_beat_at(self.pos, self.session.sample_rate);
                self.status_msg = format!("{} {}.{}", self.lang.t("Birama", "Bar"), b.bar, b.beat);
                true
            }
            Some(Drag::Fader { track, area, saved }) => {
                let t = 1.0 - (y - area.y) as f32 / area.h.max(1) as f32;
                let db = ((t.clamp(0.0, 1.0) * 72.0 - 60.0) * 2.0).round() / 2.0;
                if self.session.track(track).is_some_and(|t| t.mixer.volume_db == db) {
                    return false;
                }
                if !saved {
                    self.snapshot();
                    self.drag = Some(Drag::Fader { track, area, saved: true });
                }
                self.set_volume(track, db);
                true
            }
            Some(Drag::Clip { track, clip, grab, saved }) => {
                let to = self.snap(self.sample_at(x) - grab);
                let clips = self.session.track(track).and_then(|t| t.playlist()).map(|p| &p.clips);
                let Some(from) = clips.and_then(|c| c.iter().find(|c| c.id == clip)).map(|c| c.start) else { return false };
                // clips start at rounded samples: less than a millisecond is the same place
                if (to - from).abs() < 48 {
                    return false;
                }
                if !saved {
                    self.snapshot();
                    self.drag = Some(Drag::Clip { track, clip, grab, saved: true });
                }
                if let Some(c) = self.session.track_mut(track).and_then(|t| t.playlist_mut()).and_then(|p| p.clips.iter_mut().find(|c| c.id == clip)) {
                    c.start = to;
                    let name = c.name.clone();
                    let b = self.session.tempo.bar_beat_at(to, self.session.sample_rate);
                    self.status_msg = format!("{name}: {} {}.{}", self.lang.t("birama", "bar"), b.bar, b.beat);
                }
                true
            }
            Some(Drag::Note { clip, index, grab, saved }) => {
                let grid = PPQ / 4;
                let tick = self.session.tempo.samples_to_ticks(self.sample_at(x).max(0), self.session.sample_rate);
                let pitch = (self.roll.top - (y - self.roll.area.y).div_euclid(self.roll.row_h.max(1))).clamp(0, 127) as u8;
                let Some((base, notes)) = self.clip_notes(clip) else { return false };
                let Some(n) = notes.get(index) else { return false };
                let start = (((tick - grab - base) + grid / 2).div_euclid(grid) * grid).max(0);
                if (n.start - start).abs() < grid / 2 && n.pitch == pitch {
                    return false;
                }
                if !saved {
                    self.snapshot();
                    self.drag = Some(Drag::Note { clip, index, grab, saved: true });
                }
                if let Some(n) = self.notes_mut(clip).and_then(|n| n.get_mut(index)) {
                    n.start = start;
                    n.pitch = pitch;
                }
                self.status_msg = note_name(pitch);
                true
            }
            None => false,
        }
    }

    pub fn end_drag(&mut self) {
        if let Some(Drag::Note { clip, index, saved, .. }) = self.drag.take() {
            if saved {
                // the engine wants the notes in order
                if let Some(ClipContent::Midi { sequence }) = self.session.track_mut(self.sel).and_then(|t| t.playlist_mut()).and_then(|p| p.clips.get_mut(clip)).map(|c| &mut c.content) {
                    sequence.sort();
                }
            } else {
                self.snapshot();
                if let Some(n) = self.notes_mut(clip) {
                    let gone = n.remove(index);
                    self.status_msg = format!("- {}", note_name(gone.pitch));
                }
            }
        }
    }

    pub fn handle_wheel(&mut self, dy: i32) {
        if self.zoom_pct > 100 {
            self.scroll = (self.scroll - dy as i64 * self.span() / 8).clamp(0, (self.end() - self.span()).max(0));
        } else {
            self.apply_action(Action::SelectStep(-dy.signum()));
        }
    }

    /// Handle a key press. Returns true when the app should close.
    pub fn handle_key(&mut self, key: u32) -> bool {
        match key {
            27 | 113 => return true,
            32 => self.apply_action(Action::Play),
            KEY_HOME => self.apply_action(Action::Rewind),
            KEY_END => self.seek(self.end()),
            KEY_UP => self.apply_action(Action::SelectStep(-1)),
            KEY_DOWN | 9 => self.apply_action(Action::SelectStep(1)),
            KEY_LEFT | KEY_RIGHT => {
                let bar = project::bar_at(&self.session, 1);
                let to = if key == KEY_LEFT { (self.pos - 1).max(0) / bar * bar } else { (self.pos / bar + 1) * bar };
                self.seek(to);
            }
            43 | 61 => self.apply_action(Action::Volume(1)),
            45 => self.apply_action(Action::Volume(-1)),
            49 => self.view = View::Arrange,
            50 => self.view = View::Mixer,
            51 => self.view = View::Roll,
            109 => self.apply_action(Action::MuteSelected),
            115 => self.apply_action(Action::SoloSelected),
            108 => self.apply_action(Action::ToggleLoop),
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
        let t = self.session.track(self.sel);
        let play = big(if self.playing { "Stop" } else { l.t("Putar", "Play") }, if self.playing { Icon::PageBreak } else { Icon::TrendingUp }, 60, Action::Play);
        let transport = || {
            group(
                l.t("Transportasi", "Transport"),
                vec![
                    RibbonColumn::Large(play.clone().accent(true)),
                    RibbonColumn::Stack2(big(l.t("Awal", "Start"), Icon::Reset, 64, Action::Rewind), Some(big("Loop", Icon::Redo, 64, Action::ToggleLoop).active(self.session.edit.loop_playback))),
                ],
            )
        };
        let tab_file = RibbonTab {
            title: l.t("Berkas", "File").into(),
            is_file: true,
            groups: vec![
                group(l.t("Lagu", "Song"), vec![RibbonColumn::Large(big("Reset", Icon::Reset, 60, Action::Reset))]),
                group(
                    l.t("Ekspor", "Export"),
                    vec![
                        RibbonColumn::Large(big("WAV", Icon::Export, 56, Action::Export(ExportKind::Wav)).accent(true)),
                        RibbonColumn::Large(big("MIDI", Icon::Table, 56, Action::Export(ExportKind::Midi))),
                        RibbonColumn::Large(big(l.t("Sesi", "Session"), Icon::Save, 60, Action::Export(ExportKind::Bundle))),
                    ],
                ),
            ],
        };
        let tab_home = RibbonTab {
            title: l.t("Beranda", "Home").into(),
            is_file: false,
            groups: vec![
                transport(),
                group("Tempo", vec![RibbonColumn::Stack2(big("+ 4", Icon::ZoomIn, 56, Action::Tempo(4)), Some(big("- 4", Icon::ZoomOut, 56, Action::Tempo(-4))))]),
                group(l.t("Riwayat", "History"), vec![RibbonColumn::Stack2(big("Undo", Icon::Undo, 60, Action::Undo), Some(big("Redo", Icon::Redo, 60, Action::Redo)))]),
                group(
                    l.t("Trek", "Track"),
                    vec![
                        RibbonColumn::Stack2(
                            big("Mute", Icon::None, 52, Action::MuteSelected).active(t.is_some_and(|t| t.mixer.mute)),
                            Some(big("Solo", Icon::None, 52, Action::SoloSelected).active(t.is_some_and(|t| t.mixer.solo))),
                        ),
                        RibbonColumn::Stack2(big("Vol +", Icon::None, 52, Action::Volume(1)), Some(big("Vol -", Icon::None, 52, Action::Volume(-1)))),
                        RibbonColumn::Stack2(big("Pan <", Icon::None, 52, Action::Pan(-10)), Some(big("Pan >", Icon::None, 52, Action::Pan(10)))),
                    ],
                ),
            ],
        };
        let tab_track = RibbonTab {
            title: l.t("Trek & MIDI", "Track & MIDI").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Tambah Instrumen", "Add Instrument"),
                    vec![RibbonColumn::Large(big("+ Synth", Icon::Spark, 66, Action::AddInstrument(0)).accent(true)), RibbonColumn::Large(big("+ Drum", Icon::Bullets, 62, Action::AddInstrument(1)))],
                ),
                group(l.t("Hapus", "Delete"), vec![RibbonColumn::Large(big(l.t("Trek", "Track"), Icon::PageBreak, 54, Action::DeleteTrack))]),
                group(
                    l.t("Ubah Not", "Edit Notes"),
                    vec![
                        RibbonColumn::Large(big("1/16", Icon::Table, 56, Action::Quantize)),
                        RibbonColumn::Stack2(big(l.t("+1 Nada", "+1 Semi"), Icon::None, 66, Action::Transpose(1)), Some(big(l.t("-1 Nada", "-1 Semi"), Icon::None, 66, Action::Transpose(-1)))),
                        RibbonColumn::Stack2(big(l.t("+ Oktaf", "+ Octave"), Icon::None, 68, Action::Transpose(12)), Some(big(l.t("- Oktaf", "- Octave"), Icon::None, 68, Action::Transpose(-12)))),
                    ],
                ),
            ],
        };
        let fx = |i: usize| big(EFFECTS[i].1, Icon::None, 62, Action::Effect(i)).active(project::has_effect(&self.session, self.sel, i));
        let tab_fx = RibbonTab {
            title: l.t("Efek", "Effects").into(),
            is_file: false,
            groups: vec![
                group(l.t("Warna & Dinamika", "Tone & Dynamics"), vec![RibbonColumn::Stack2(fx(0), Some(fx(1))), RibbonColumn::Stack2(fx(5), Some(fx(3)))]),
                group(l.t("Ruang", "Space"), vec![RibbonColumn::Stack2(fx(2), Some(fx(4)))]),
                transport(),
            ],
        };
        let view = |v: View, label: &str, icon: Icon| RibbonColumn::Large(big(label, icon, 74, Action::SetView(v)).active(self.view == v));
        let dev = |lbl: &str, w: i32, ov: DeviceOverride| RibbonBtn::new(lbl, Icon::None, w, Action::SetDevice(ov)).active(dev_ov == ov);
        let tab_view = RibbonTab {
            title: l.t("Tampilan", "View").into(),
            is_file: false,
            groups: vec![
                group(
                    l.t("Layar", "Screen"),
                    vec![view(View::Arrange, l.t("Aransemen", "Arrange"), Icon::Numbers), view(View::Mixer, "Mixer", Icon::Chart), view(View::Roll, "Piano Roll", Icon::Table)],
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
        RibbonSpec {
            badge: "SC",
            app_title: "SoundCraft",
            subtitle: format!("{} {} · {:.0} BPM", self.session.tracks.len(), l.t("Trek", "Tracks"), self.bpm()),
            tabs: vec![tab_file, tab_home, tab_track, tab_fx, tab_view],
            qat: vec![play.accent(true).tap(|b| b.label = String::new()), RibbonBtn::new("U", Icon::Undo, 24, Action::Undo)],
            right_actions,
        }
    }

    pub fn render_frame(&mut self) {
        self.tape_spectrum();
        let (w, h) = (self.width as i32, self.height as i32);
        let device = self.device_class();
        let metrics = device.metrics();
        let pal = CraftPalette::sound(self.dark);
        let scale = device.font_scale();
        self.hits.clear();
        self.rows.clear();
        self.faders.clear();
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
        } else if self.playing {
            let at = self.heard();
            if at < self.scroll || at > self.scroll + self.span() * 9 / 10 {
                self.scroll = (at - self.span() / 10).max(0);
            }
        }
        self.scroll = self.scroll.clamp(0, (self.end() - self.span()).max(0));
        match self.view {
            View::Arrange => self.draw_arrange(&mut fb, vp, &pal, scale),
            View::Mixer => self.draw_mixer(&mut fb, vp, &pal, scale),
            View::Roll => self.draw_roll(&mut fb, vp, &pal, scale),
        }
        if metrics.sidebar_docked {
            self.draw_sidebar(&mut fb, Rect::new(w - side_w, body_y, side_w, body_h), &pal, scale);
        } else if self.ribbon.drawer_open {
            fb.fill_rect_alpha(0, body_y, w, body_h, [4, 7, 14], 150);
            let dw = (metrics.sidebar_w + 24).min(w - 32);
            self.hits.push((Rect::new(0, body_y, (w - dw).max(1), body_h), Action::CloseDrawer));
            self.draw_sidebar(&mut fb, Rect::new(w - dw, body_y, dw, body_h), &pal, scale);
        }

        let sy = h - metrics.status_h;
        fb.fill_rect(0, sy, w, metrics.status_h, pal.bar);
        fb.fill_rect(0, sy, w, 1, pal.border);
        let at = self.heard();
        let b = self.session.tempo.bar_beat_at(at, self.session.sample_rate);
        let secs = at as f64 / RATE as f64;
        let right = format!("{:>2}.{} | {}:{:04.1} | 48 kHz | DSP {:.0}%", b.bar, b.beat, secs as i64 / 60, secs % 60.0, self.load * 100.0);
        let rw = self.fonts.measure_width(2, &right, 10.0 * scale);
        let left_w = if w > 480 { w - rw - 26 } else { w - 20 };
        self.fonts.draw_text(&mut fb, 0, &self.status_msg, 10.5 * scale, 10, sy + 6, left_w.max(60), 16, pal.muted);
        if w > 480 {
            self.fonts.draw_text(&mut fb, 2, &right, 10.0 * scale, w - rw - 10, sy + 6, rw + 6, 16, pal.accent);
        }
        self.framebuffer = raw;
    }

    /// Bars, beats, markers and the playhead over the lanes.
    fn draw_ruler(&mut self, fb: &mut FrameBuf<'_>, y: i32, h: i32, pal: &CraftPalette, scale: f32) {
        let lane = self.lane;
        fb.fill_rect(lane.x, y, lane.w, h, pal.bar);
        fb.fill_rect(lane.x, y + h - 1, lane.w, 1, pal.border);
        let px_bar = self.x_of(project::bar_at(&self.session, 1)) - self.x_of(0);
        let every = if px_bar < 14 { 8 } else if px_bar < 30 { 4 } else if px_bar < 44 { 2 } else { 1 };
        for bar in 0..=(self.end() / project::bar_at(&self.session, 1).max(1)) {
            let x = self.x_of(project::bar_at(&self.session, bar));
            if x < lane.x || x >= lane.x + lane.w {
                continue;
            }
            fb.fill_rect(x, y + h - 6, 1, 6, pal.muted);
            if bar % every == 0 {
                self.fonts.draw_text(fb, 2, &format!("{}", bar + 1), 9.0 * scale, x + 3, y + h - (13.0 * scale) as i32, 30, 12, pal.muted);
            }
        }
        for m in &self.session.markers {
            let x = self.x_of(m.start);
            if x >= lane.x && x < lane.x + lane.w {
                fb.fill_rect(x, y, 2, h, pal.accent2);
                self.fonts.draw_text(fb, 1, &m.name, 9.5 * scale, x + 5, y + 2, (lane.x + lane.w - x - 6).min(80), 12, pal.accent2);
            }
        }
    }

    fn draw_playhead(&mut self, fb: &mut FrameBuf<'_>, y: i32, h: i32) {
        let x = self.x_of(self.heard());
        if x >= self.lane.x && x < self.lane.x + self.lane.w {
            fb.fill_rect(x, y, 2, h, [255, 92, 92]);
            fb.fill_rect(x - 4, y, 10, 5, [255, 92, 92]);
        }
    }

    /// Loudest sample in each of 1024 stretches of a source.
    fn wave(&mut self, id: SourceId) -> &[f32] {
        let pool = &self.session.pool;
        self.waves.entry(id).or_insert_with(|| {
            let Some(ch) = pool.get(id).and_then(|a| a.channel(0)) else { return Vec::new() };
            ch.chunks(ch.len().div_ceil(1024).max(1)).map(|c| c.iter().fold(0f32, |m, v| m.max(v.abs()))).collect()
        })
    }

    fn draw_arrange(&mut self, fb: &mut FrameBuf<'_>, vp: Rect, pal: &CraftPalette, scale: f32) {
        let phone = vp.w < 520;
        let head_w = if phone { 104 } else { (150.0 * scale) as i32 };
        let ruler_h = (30.0 * scale) as i32;
        self.lane = Rect::new(vp.x + head_w, vp.y, vp.w - head_w, vp.h);
        let n = self.session.tracks.len().max(1) as i32;
        let row_h = ((vp.h - ruler_h) / n).clamp(30, (64.0 * scale) as i32);
        fb.fill_rect(vp.x, vp.y, head_w, vp.h, pal.sidebar);
        self.fonts.draw_text(fb, 1, self.lang.t("ARANSEMEN", "ARRANGEMENT"), 9.5 * scale, vp.x + 10, vp.y + 9, head_w - 14, 14, pal.accent);

        let tracks: Vec<(TrackId, String, [u8; 3], TrackKind, bool, bool, f32)> =
            self.session.tracks.iter().map(|t| (t.id, t.name.clone(), t.color, t.kind, t.mixer.mute, t.mixer.solo, t.mixer.volume_db)).collect();
        for (i, (id, name, color, kind, mute, solo, db)) in tracks.into_iter().enumerate() {
            let y = vp.y + ruler_h + i as i32 * row_h;
            if y + row_h > vp.y + vp.h {
                break;
            }
            let on = id == self.sel;
            let head = Rect::new(vp.x, y, head_w, row_h);
            fb.fill_rect(head.x, head.y, head.w, row_h - 1, if on { pal.card } else { pal.sidebar });
            fb.fill_rect(head.x, head.y, 4, row_h - 1, color);
            self.hits.push((head, Action::Select(id)));
            self.fonts.draw_text(fb, 1, &name, 11.0 * scale, head.x + 11, y + 5, head_w - 62, 14, if on { pal.ink } else { pal.muted });
            if row_h >= 38 && !phone {
                self.fonts.draw_text(fb, 2, &format!("{} dB", db_text(db)), 9.0 * scale, head.x + 11, y + row_h - (16.0 * scale) as i32, 60, 12, pal.muted);
            }
            for (k, (label, lit, col, act)) in [("M", mute, [240, 160, 40], Action::Mute(id)), ("S", solo, [80, 190, 120], Action::Solo(id))].into_iter().enumerate() {
                if kind == TrackKind::Master && k == 1 {
                    continue;
                }
                let r = Rect::new(head.x + head_w - 46 + k as i32 * 21, y + 5, 19, 17);
                fb.fill_round_rect(r.x, r.y, r.w, r.h, 4, if lit { col } else { pal.btn }, None);
                self.fonts.draw_text(fb, 1, label, 9.5, r.x + 6, r.y + 3, 12, 12, if lit { [16, 20, 28] } else { pal.muted });
                self.hits.push((r, act));
            }
            // the strip's level
            let peak = self.track_peak(id);
            let level = meter_pos(peak[0].max(peak[1]));
            let (mx, mw) = (head.x + head_w - 46, 40);
            fb.fill_rect(mx, y + row_h - 10, mw, 4, pal.btn);
            fb.fill_rect(mx, y + row_h - 10, (mw as f32 * level) as i32, 4, if level > 0.97 { [255, 92, 92] } else { pal.accent2 });

            let row = Rect::new(self.lane.x, y, self.lane.w, row_h - 1);
            self.rows.push((id, row));
            fb.fill_rect(row.x, row.y, row.w, row.h, if on { mix(pal.desk, pal.card, 0.8) } else { pal.desk });
            self.draw_clips(fb, id, row, color, mute, pal, scale);
        }
        // bar lines over the empty lanes, then the ruler and the playhead
        self.draw_ruler(fb, vp.y, ruler_h, pal, scale);
        self.draw_playhead(fb, vp.y, ruler_h + row_h * n.min((vp.h - ruler_h) / row_h.max(1)));
        fb.fill_rect(vp.x + head_w - 1, vp.y, 1, vp.h, pal.border);
    }

    fn draw_clips(&mut self, fb: &mut FrameBuf<'_>, id: TrackId, row: Rect, color: [u8; 3], mute: bool, pal: &CraftPalette, scale: f32) {
        let Some(track) = self.session.track(id) else { return };
        let auto: Vec<(i64, f32)> = track.automation.iter().filter(|a| a.param == AutoParam::Volume).flat_map(|a| a.points.iter().map(|p| (p.at, p.value))).collect();
        let clips = track.playlist().map(|p| p.clips.clone()).unwrap_or_default();
        let color = if mute { mix(color, pal.desk, 0.6) } else { color };
        for c in &clips {
            let (x0, x1) = (self.x_of(c.start).max(row.x), (self.x_of(c.end()) - 1).min(row.x + row.w));
            if x1 - x0 < 2 {
                continue;
            }
            fb.fill_round_rect(x0, row.y + 2, x1 - x0, row.h - 4, 4, mix(color, pal.desk, 0.72), Some(mix(color, pal.desk, 0.25)));
            let bar = if row.h >= 38 { (13.0 * scale) as i32 } else { 0 };
            if bar > 0 {
                fb.fill_rect(x0 + 1, row.y + 3, x1 - x0 - 2, bar, mix(color, pal.desk, 0.3));
                self.fonts.draw_text(fb, 1, &c.name, 9.0 * scale, x0 + 5, row.y + 4, x1 - x0 - 8, 12, if self.dark { [255, 255, 255] } else { [12, 18, 30] });
            }
            let (top, bottom) = (row.y + 4 + bar, row.y + row.h - 4);
            match &c.content {
                ClipContent::Midi { sequence } => {
                    let (lo, hi) = sequence.notes.iter().fold((127, 0), |(a, b), n| (a.min(n.pitch), b.max(n.pitch)));
                    let range = (hi.max(lo) - lo.min(hi)).max(7) as i32 + 1;
                    let base = self.session.tempo.samples_to_ticks(c.start, self.session.sample_rate);
                    for n in &sequence.notes {
                        let at = |t: i64| self.x_of(self.session.tempo.tick_to_samples(base + t, self.session.sample_rate));
                        let (a, b) = (at(n.start).max(x0 + 1), at(n.start + n.length).min(x1 - 1));
                        let y = bottom - 2 - (n.pitch.saturating_sub(lo) as i32) * (bottom - top - 2) / range;
                        fb.fill_rect(a, y, (b - a).max(1), 2, if self.dark { mix(color, [255, 255, 255], 0.35) } else { mix(color, [0, 0, 0], 0.35) });
                    }
                }
                ClipContent::Audio { source, offset } => {
                    let frames = self.session.pool.get(*source).map_or(1, |a| a.frames()).max(1) as i64;
                    let (source, offset, start, len) = (*source, *offset, c.start, c.length);
                    let (fade_in, fade_out) = (c.fade_in.len, c.fade_out.len);
                    let mid = (top + bottom) / 2;
                    for x in x0 + 1..x1 - 1 {
                        let at = self.sample_at(x) - start;
                        let wave = self.wave(source);
                        let v = wave.get(((offset + at).max(0) * wave.len() as i64 / frames) as usize).copied().unwrap_or(0.0);
                        let fade = (at as f32 / fade_in.max(1) as f32).min((len - at) as f32 / fade_out.max(1) as f32).clamp(0.0, 1.0);
                        let half = ((v * 2.6).min(1.0) * fade * (bottom - top) as f32 / 2.0) as i32;
                        fb.fill_rect(x, mid - half, 1, half * 2 + 1, mix(color, if self.dark { [255, 255, 255] } else { [0, 0, 0] }, 0.2));
                    }
                }
                ClipContent::Video { .. } => {}
            }
        }
        // volume automation
        let at = |s: &Self, p: &(i64, f32)| (s.x_of(p.0), row.y + row.h - 4 - (fader_pos(p.1) * (row.h - 8) as f32) as i32);
        for pair in auto.windows(2) {
            let ((ax, ay), (bx, by)) = (at(self, &pair[0]), at(self, &pair[1]));
            for x in ax.max(row.x)..bx.min(row.x + row.w) {
                let y = ay + (by - ay) * (x - ax) / (bx - ax).max(1);
                fb.fill_rect(x, y, 1, 2, [255, 214, 102]);
            }
        }
    }

    fn draw_mixer(&mut self, fb: &mut FrameBuf<'_>, vp: Rect, pal: &CraftPalette, scale: f32) {
        self.lane = Rect::new(0, 0, 1, 1);
        let fit = (vp.w - 8) / self.session.tracks.len().max(1) as i32;
        let sw = fit.clamp((72.0 * scale) as i32, (118.0 * scale) as i32);
        let shown = ((vp.w - 8) / sw).max(1) as usize;
        // the selected strip stays in the picture
        let at = self.session.tracks.iter().position(|t| t.id == self.sel).unwrap_or(0);
        let from = if self.session.tracks.len() <= shown { 0 } else { at.saturating_sub(shown / 2).min(self.session.tracks.len() - shown) };
        for (i, t) in self.session.tracks.clone().iter().skip(from).take(shown).enumerate() {
            let r = Rect::new(vp.x + 6 + i as i32 * sw, vp.y + 6, sw - 6, vp.h - 12);
            let on = t.id == self.sel;
            fb.fill_round_rect(r.x, r.y, r.w, r.h, 8, if on { pal.card } else { pal.sidebar }, Some(if on { pal.accent } else { pal.border }));
            fb.fill_round_rect(r.x + 6, r.y + 6, r.w - 12, 4, 2, t.color, None);
            self.hits.push((Rect::new(r.x, r.y, r.w, 34), Action::Select(t.id)));
            self.fonts.draw_text(fb, 1, &t.name, 11.0 * scale, r.x + 8, r.y + 15, r.w - 12, 14, pal.ink);
            // inserts
            let slot_h = (16.0 * scale) as i32;
            let mut y = r.y + (34.0 * scale) as i32;
            let mut names: Vec<String> = t.instrument.iter().chain(t.mixer.inserts.iter().flatten()).map(|x| soundcraft_dsp::plugin_info(&x.plugin).map_or(x.plugin.clone(), |p| p.short_name.into())).collect();
            names.extend(t.mixer.sends.iter().flatten().map(|s| format!("> Rev {:.0}", s.level_db)));
            let room = if vp.h < 380 { 3 } else { 5 };
            for k in 0..room {
                fb.fill_round_rect(r.x + 7, y, r.w - 14, slot_h - 2, 3, pal.btn, None);
                if let Some(n) = names.get(k) {
                    self.fonts.draw_text(fb, 0, n, 9.0 * scale, r.x + 11, y + 2, r.w - 20, 12, pal.ink);
                }
                y += slot_h;
            }
            // pan
            y += 6;
            let pan = pan_of(&t.mixer.pan);
            fb.fill_rect(r.x + 10, y + 5, r.w - 20, 2, pal.divider);
            fb.fill_round_rect(r.x + 10 + ((pan + 1.0) / 2.0 * (r.w - 28) as f32) as i32, y + 1, 8, 10, 3, pal.accent2, None);
            y += 16;
            self.fonts.draw_text(fb, 2, &format!("Pan {}", pan_text(pan)), 9.0 * scale, r.x + 10, y, r.w - 14, 12, pal.muted);
            y += (16.0 * scale) as i32;
            // mute and solo
            for (k, (label, lit, col, act)) in [("M", t.mixer.mute, [240, 160, 40], Action::Mute(t.id)), ("S", t.mixer.solo, [80, 190, 120], Action::Solo(t.id))].into_iter().enumerate() {
                let bw = (r.w - 20) / 2;
                let b = Rect::new(r.x + 8 + k as i32 * (bw + 4), y, bw, (19.0 * scale) as i32);
                fb.fill_round_rect(b.x, b.y, b.w, b.h, 4, if lit { col } else { pal.btn }, None);
                self.fonts.draw_text(fb, 1, label, 10.0 * scale, b.x + b.w / 2 - 4, b.y + 4, 14, 12, if lit { [16, 20, 28] } else { pal.muted });
                self.hits.push((b, act));
            }
            y += (28.0 * scale) as i32;
            // fader and meter
            let bottom = r.y + r.h - (24.0 * scale) as i32;
            let area = Rect::new(r.x + 8, y, r.w / 2, (bottom - y).max(40));
            self.faders.push((t.id, area));
            let fx = area.x + area.w / 2;
            fb.fill_round_rect(fx - 2, area.y, 4, area.h, 2, pal.btn, None);
            for db in [12, 0, -12, -24, -36, -48, -60] {
                let ty = area.y + ((1.0 - fader_pos(db as f32)) * area.h as f32) as i32;
                fb.fill_rect(fx - 9, ty, 5, 1, if db == 0 { pal.accent2 } else { pal.divider });
            }
            let ky = area.y + ((1.0 - fader_pos(t.mixer.volume_db)) * area.h as f32) as i32;
            fb.fill_round_rect(fx - 12, ky - 7, 24, 14, 4, if on { pal.accent } else { pal.muted }, Some(pal.border));
            fb.fill_rect(fx - 9, ky, 18, 1, pal.accent_ink);
            let peaks = self.track_peak(t.id);
            for (k, p) in peaks.into_iter().enumerate() {
                let mr = Rect::new(r.x + r.w - 26 + k as i32 * 10, area.y, 7, area.h);
                draw_meter(fb, mr, meter_pos(p), pal);
            }
            self.fonts.draw_text(fb, 2, &format!("{} dB", db_text(t.mixer.volume_db)), 9.5 * scale, r.x + 9, bottom + 6, r.w - 12, 12, pal.ink);
        }
    }

    fn draw_roll(&mut self, fb: &mut FrameBuf<'_>, vp: Rect, pal: &CraftPalette, scale: f32) {
        let key_w = (46.0 * scale) as i32;
        let ruler_h = (30.0 * scale) as i32;
        self.lane = Rect::new(vp.x + key_w, vp.y, vp.w - key_w, vp.h);
        let area = Rect::new(vp.x + key_w, vp.y + ruler_h, vp.w - key_w, vp.h - ruler_h);
        let track = self.session.track(self.sel).cloned();
        let clips = track.as_ref().and_then(|t| t.playlist()).map(|p| p.clips.clone()).unwrap_or_default();
        let pitches = clips.iter().filter_map(|c| if let ClipContent::Midi { sequence } = &c.content { Some(sequence.notes.iter().map(|n| n.pitch as i32)) } else { None }).flatten();
        let (lo, hi) = pitches.fold((i32::MAX, i32::MIN), |(a, b), p| (a.min(p), b.max(p)));
        let (lo, hi) = if lo > hi { (55, 79) } else { (lo, hi) };
        // not while a note is held: the rows would move under the pointer
        if !matches!(self.drag, Some(Drag::Note { .. })) {
            let rows = (hi - lo + 7).max(20);
            let row_h = (area.h / rows).clamp((8.0 * scale) as i32, (20.0 * scale) as i32);
            let fit = area.h / row_h.max(1);
            self.roll = Roll { area, top: ((hi + lo + fit) / 2).clamp(fit - 1, 127), row_h };
        }
        self.roll.area = area;
        let Roll { top, row_h, .. } = self.roll;
        let color = track.as_ref().map_or(pal.accent, |t| t.color);
        for k in 0..=area.h / row_h.max(1) {
            let p = top - k;
            if p < 0 {
                break;
            }
            let y = area.y + k * row_h;
            let rh = row_h.min(area.y + area.h - y);
            let black = matches!(p % 12, 1 | 3 | 6 | 8 | 10);
            fb.fill_rect(area.x, y, area.w, rh, if black { mix(pal.desk, pal.card, 0.35) } else { mix(pal.desk, pal.card, 0.75) });
            if p % 12 == 0 {
                fb.fill_rect(area.x, y + rh - 1, area.w, 1, pal.divider);
            }
            fb.fill_rect(vp.x, y, key_w - 1, rh - 1, if black { [34, 40, 54] } else { [236, 240, 247] });
            if p % 12 == 0 && rh >= 8 {
                self.fonts.draw_text(fb, 1, &note_name(p as u8), 9.0, vp.x + key_w - 24, y + (rh - 11) / 2, 24, 12, [40, 50, 70]);
            }
        }
        // beats and bars
        let beats = self.session.tempo.samples_to_ticks(self.end(), self.session.sample_rate) / PPQ;
        let beat_px = self.x_of(self.session.tempo.tick_to_samples(PPQ, self.session.sample_rate)) - self.x_of(0);
        for b in 0..=beats {
            let x = self.x_of(self.session.tempo.tick_to_samples(b * PPQ, self.session.sample_rate));
            if x >= area.x && x < area.x + area.w && (b % 4 == 0 || beat_px >= 9) {
                fb.fill_rect(x, area.y, 1, area.h, if b % 4 == 0 { pal.border } else { mix(pal.border, pal.desk, 0.55) });
            }
        }
        let mut n_notes = 0;
        for c in &clips {
            let ClipContent::Midi { sequence } = &c.content else { continue };
            let base = self.session.tempo.samples_to_ticks(c.start, self.session.sample_rate);
            n_notes += sequence.notes.len();
            for n in &sequence.notes {
                let (x0, y) = self.roll_point(base + n.start, n.pitch);
                let x1 = self.roll_point(base + n.start + n.length, n.pitch).0;
                let y = y - row_h / 2;
                if y < area.y || y + row_h > area.y + area.h || x1 <= area.x || x0 >= area.x + area.w {
                    continue;
                }
                let x0 = x0.max(area.x);
                let v = n.velocity as f32 / 127.0;
                fb.fill_round_rect(x0, y + 1, (x1.min(area.x + area.w) - x0).max(3), row_h - 2, 2, mix(mix(color, pal.desk, 0.45), color, v), Some(mix(color, [255, 255, 255], if self.dark { 0.35 } else { 0.0 })));
            }
        }
        self.draw_ruler(fb, vp.y, ruler_h, pal, scale);
        fb.fill_rect(vp.x, vp.y, key_w, ruler_h, pal.sidebar);
        self.fonts.draw_text(fb, 1, &format!("{n_notes}"), 10.0 * scale, vp.x + 8, vp.y + 9, key_w - 8, 14, pal.accent);
        self.draw_playhead(fb, vp.y, vp.h);
        if n_notes == 0 {
            let msg = if self.is_instrument() { self.lang.t("Klik di grid untuk menulis not", "Click in the grid to write notes") } else { self.lang.t("Pilih trek instrumen", "Select an instrument track") };
            let w = self.fonts.measure_width(1, msg, 13.0 * scale);
            self.fonts.draw_text(fb, 1, msg, 13.0 * scale, area.x + (area.w - w) / 2, area.y + area.h / 2 - 8, w + 8, 20, pal.muted);
        }
    }

    fn draw_sidebar(&mut self, fb: &mut FrameBuf<'_>, r: Rect, pal: &CraftPalette, scale: f32) {
        let l = self.lang;
        fb.fill_rect(r.x, r.y, r.w, r.h, pal.sidebar);
        fb.fill_rect(r.x, r.y, 1, r.h, pal.border);
        let (x, cw) = (r.x + 10, r.w - 20);
        let mut y = r.y + 10;
        let line = (16.0 * scale) as i32;

        self.fonts.draw_text(fb, 1, "MASTER", 10.0 * scale, x, y, cw, 16, pal.accent);
        y += line;
        let (peaks, m) = self.main_levels();
        let shown = |v: f32| if v.is_finite() && v > -70.0 { format!("{v:.1}") } else { "--".into() };
        let card_h = line * 3 + 12;
        fb.fill_round_rect(x, y, cw, card_h, 6, pal.card, Some(pal.border));
        self.fonts.draw_text(fb, 1, &shown(m.integrated_lufs), 21.0 * scale, x + 10, y + 8, cw / 2, 26, pal.ink);
        self.fonts.draw_text(fb, 0, "LUFS-I", 9.5 * scale, x + 10, y + 8 + (24.0 * scale) as i32, cw / 2, 14, pal.muted);
        for (i, (k, v)) in [("M", m.momentary_lufs), ("S", m.short_term_lufs), ("TP", m.true_peak_db)].into_iter().enumerate() {
            let yy = y + 7 + i as i32 * line;
            self.fonts.draw_text(fb, 2, k, 10.0 * scale, x + cw / 2 + 4, yy, 22, 14, pal.muted);
            self.fonts.draw_text(fb, 2, &shown(v), 10.0 * scale, x + cw / 2 + 32, yy, 60, 14, if i == 2 && v > -1.0 { [255, 92, 92] } else { pal.accent2 });
        }
        y += card_h + 8;
        for p in peaks {
            let level = meter_pos(p);
            fb.fill_round_rect(x, y, cw, 7, 2, pal.btn, None);
            fb.fill_round_rect(x, y, (cw as f32 * level) as i32, 7, 2, if level > 0.985 { [255, 92, 92] } else { pal.accent }, None);
            y += 10;
        }

        // spectrum
        y += 4;
        let sh = (58.0 * scale) as i32;
        fb.fill_round_rect(x, y, cw, sh, 6, pal.card, Some(pal.border));
        let bw = (cw - 12) / SPECTRUM as i32;
        for (i, v) in self.spectrum.iter().enumerate() {
            let bh = (v * (sh - 12) as f32) as i32;
            fb.fill_rect(x + 7 + i as i32 * bw, y + sh - 6 - bh, (bw - 2).max(1), bh.max(1), mix(pal.accent, pal.accent2, i as f32 / SPECTRUM as f32));
        }
        self.fonts.draw_text(fb, 0, "40 Hz - 18 kHz", 8.5 * scale, x + 8, y + 4, cw - 14, 12, pal.muted);
        y += sh + 10;

        // the selected track
        let Some(t) = self.session.track(self.sel).cloned() else { return };
        self.fonts.draw_text(fb, 1, l.t("TREK TERPILIH", "SELECTED TRACK"), 10.0 * scale, x, y, cw, 16, pal.accent);
        y += line;
        let kind = match t.kind {
            TrackKind::Instrument => l.t("Instrumen", "Instrument"),
            TrackKind::Audio => "Audio",
            TrackKind::Aux => "Aux",
            TrackKind::Master => "Master",
            _ => l.t("Trek", "Track"),
        };
        let notes: usize = t.playlist().map_or(0, |p| p.clips.iter().map(|c| if let ClipContent::Midi { sequence } = &c.content { sequence.notes.len() } else { 0 }).sum());
        let clips = t.playlist().map_or(0, |p| p.clips.len());
        let card_h = line * 4 + 14;
        fb.fill_round_rect(x, y, cw, card_h, 6, pal.card, Some(pal.border));
        fb.fill_round_rect(x + 7, y + 9, 4, line - 4, 2, t.color, None);
        let rows = [
            (1, t.name.clone(), pal.ink),
            (0, format!("{kind} · {clips} {} · {notes} {}", l.t("klip", "clips"), l.t("not", "notes")), pal.muted),
            (2, format!("Vol {} dB  Pan {}", db_text(t.mixer.volume_db), pan_text(pan_of(&t.mixer.pan))), pal.muted),
            (2, format!("Mute {}  Solo {}", if t.mixer.mute { "ON" } else { "-" }, if t.mixer.solo { "ON" } else { "-" }), pal.accent2),
        ];
        for (i, (face, s, col)) in rows.into_iter().enumerate() {
            self.fonts.draw_text(fb, face, &s, (if i == 0 { 11.0 } else { 10.0 }) * scale, x + if i == 0 { 17 } else { 8 }, y + 7 + i as i32 * line, cw - 14, 16, col);
        }
        y += card_h + 10;

        // its plugins, with their first settings
        self.fonts.draw_text(fb, 1, l.t("RANTAI PLUGIN", "PLUGIN CHAIN"), 10.0 * scale, x, y, cw, 16, pal.accent);
        y += line;
        let ph = (34.0 * scale) as i32;
        for ins in t.instrument.iter().chain(t.mixer.inserts.iter().flatten()) {
            if y + ph > r.y + r.h - 6 {
                break;
            }
            let info = soundcraft_dsp::plugin_info(&ins.plugin);
            fb.fill_round_rect(x, y, cw, ph - 4, 5, pal.btn, None);
            self.fonts.draw_text(fb, 1, info.map_or(ins.plugin.as_str(), |p| p.name), 10.0 * scale, x + 8, y + 3, cw - 14, 14, pal.ink);
            let set: Vec<String> = ins.params.iter().take(3).filter_map(|(k, v)| info?.param(k).map(|p| format!("{} {}", p.name, p.format(*v)))).collect();
            let set = if set.is_empty() { l.t("setelan bawaan", "default settings").to_string() } else { set.join(" · ") };
            self.fonts.draw_text(fb, 0, &set, 8.8 * scale, x + 8, y + 3 + (13.0 * scale) as i32, cw - 14, 12, pal.muted);
            y += ph;
        }
        if t.instrument.is_none() && t.mixer.inserts.iter().all(Option::is_none) {
            self.fonts.draw_text(fb, 0, l.t("Kosong — tambah dari tab Efek", "Empty — add from the Effects tab"), 10.0 * scale, x, y + 2, cw, 14, pal.muted);
        }
    }

    /// Mix `secs` seconds from `bar` without playing them, so that meters and spectrum show the music (screenshots).
    pub fn preroll(&mut self, bar: i64, secs: f32) {
        let at = project::bar_at(&self.session, bar);
        self.seek((at - (secs * RATE as f32) as i64).max(0));
        while self.pos < at {
            let n = self.mix_block();
            let mono = self.block_mono(n);
            self.measure_spectrum(&mono);
        }
    }

    pub fn share_painted(&self) -> f64 {
        let bg = [self.framebuffer[0], self.framebuffer[1], self.framebuffer[2]];
        let n = self.framebuffer.len() / 4;
        self.framebuffer.chunks_exact(4).filter(|p| p[..3] != bg).count() as f64 / n.max(1) as f64
    }
}

/// A strip's place between left (-1) and right (1): the middle of its two sides.
pub fn pan_of(pan: &[f32]) -> f32 {
    match pan {
        [] => 0.0,
        [one] => *one,
        [l, r, ..] => ((l + r) / 2.0).clamp(-1.0, 1.0),
    }
}

fn pan_text(p: f32) -> String {
    let v = (p * 100.0).round() as i32;
    match v {
        0 => "C".into(),
        v if v < 0 => format!("L{}", -v),
        v => format!("R{v}"),
    }
}

fn draw_meter(fb: &mut FrameBuf<'_>, r: Rect, level: f32, pal: &CraftPalette) {
    fb.fill_rect(r.x, r.y, r.w, r.h, pal.btn);
    let lit = (r.h as f32 * level) as i32;
    for y in 0..lit {
        let t = y as f32 / r.h.max(1) as f32;
        let col = if t > 0.95 { [255, 92, 92] } else if t > 0.8 { [250, 200, 70] } else { pal.accent2 };
        if y % 4 != 3 {
            fb.fill_rect(r.x, r.y + r.h - 1 - y, r.w, 1, col);
        }
    }
}

trait Tap: Sized {
    fn tap(mut self, f: impl FnOnce(&mut Self)) -> Self {
        f(&mut self);
        self
    }
}

impl<A> Tap for RibbonBtn<A> {}
