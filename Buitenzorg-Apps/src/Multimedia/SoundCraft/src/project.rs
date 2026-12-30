//! The SoundCraft session: the demo song, edits on it, and what it exports, all on the upstream
//! `soundcraft-model`, `soundcraft-mix`, `soundcraft-dsp` and `soundcraft-midi` crates.

use std::sync::Arc;

use craft_audio::AudioBuffer;
use soundcraft_dsp::meter::LoudnessMeter;
use soundcraft_midi::{Note, Sequence, Smf, SmfTrack, ops};
use soundcraft_model::{
    AutoParam, AutomationLane, AutomationPoint, ChannelFormat, Clip, ClipContent, DEFAULT_BUNDLE_LIMITS, FileFormat, Insert, MarkerKind, Route,
    SendSlot, Session, Source, SourceAudio, SourceId, TrackId, TrackKind,
};
use soundcraft_time::{Range, SampleRate, TempoMap};

/// The rate of the session and of the OS's sound mixer.
pub const RATE: u32 = 48_000;
pub const BPM: f64 = 84.0;
pub const BARS: i64 = 16;
/// Ticks in a quarter note, as the signed number that positions are.
pub const PPQ: i64 = soundcraft_midi::PPQ as i64;
const BAR: i64 = PPQ * 4;

/// The tracks of the demo song.
#[derive(Clone, Debug)]
pub struct SongIds {
    pub drums: TrackId,
    pub bass: TrackId,
    pub pad: TrackId,
    pub pluck: TrackId,
    pub lead: TrackId,
    pub rain: TrackId,
    pub reverb: TrackId,
    pub master: TrackId,
}

fn insert(plugin: &str, params: &[(&str, f32)]) -> Insert {
    let mut i = Insert::new(plugin);
    i.params = params.iter().map(|&(k, v)| (k.to_string(), v)).collect();
    i
}

pub fn note(start: i64, length: i64, pitch: u8, velocity: u8) -> Note {
    Note { pitch, velocity, release_velocity: 64, channel: 0, start, length }
}

/// The start of `bar` (0 = the first) in samples.
pub fn bar_at(s: &Session, bar: i64) -> i64 {
    s.tempo.tick_to_samples(bar * BAR, s.sample_rate)
}

pub fn song_end(s: &Session) -> i64 {
    s.tracks.iter().filter_map(|t| t.playlist()).map(|p| p.end()).max().unwrap_or(0)
}

/// Put a MIDI clip of `bars` bars at `bar` on a track. Note times count from the clip's start.
fn midi_clip(s: &mut Session, track: TrackId, name: &str, bar: i64, bars: i64, notes: Vec<Note>) {
    let (start, end) = (bar_at(s, bar), bar_at(s, bar + bars));
    let mut seq = Sequence { notes, ..Sequence::default() };
    seq.sort();
    let id = s.new_clip_id();
    let clip = Clip::midi(id, name, start, end - start, seq);
    if let Some(p) = s.track_mut(track).and_then(|t| t.playlist_mut()) {
        p.clips.push(clip);
    }
}

/// Chords of one four-bar round: root (bass octave) and the voicing above it.
const CHORDS: [(u8, [u8; 4]); 4] = [(36, [52, 55, 59, 62]), (33, [52, 55, 57, 60]), (29, [53, 57, 60, 64]), (31, [50, 55, 59, 64])];

fn chord(bar: i64) -> (u8, [u8; 4]) {
    CHORDS[(bar % 4) as usize]
}

fn drums(bar: i64, full: bool) -> Vec<Note> {
    let s = PPQ / 4;
    let at = bar * BAR;
    let mut v = vec![note(at, s, 36, 112), note(at + 10 * s, s, 36, 96)];
    if full {
        v.push(note(at + 7 * s, s, 36, 70));
        v.push(note(at + 4 * s, s, 38, 104));
        v.push(note(at + 12 * s, s, 38, 108));
    } else {
        v.push(note(at + 12 * s, s, 37, 70));
    }
    for k in 0..8 {
        let open = full && k == 7;
        v.push(note(at + k * 2 * s, s, if open { 46 } else { 42 }, if k % 2 == 0 { 82 } else { 58 }));
    }
    v
}

/// Rain on leaves: filtered noise with single drops, made here so that the song needs no sample files.
fn rain(frames: usize) -> AudioBuffer {
    let mut seed = 0x2F6E_2B1Du32;
    let mut rnd = move || {
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        seed as f32 / u32::MAX as f32 * 2.0 - 1.0
    };
    let mut channels = vec![vec![0f32; frames], vec![0f32; frames]];
    for ch in &mut channels {
        let (mut low, mut slow, mut drop, mut phase, mut step) = (0f32, 0f32, 0f32, 0f32, 0f32);
        for x in ch.iter_mut() {
            let n = rnd();
            low += (n - low) * 0.35;
            slow += (n - slow) * 0.02;
            if rnd() > 0.9997 {
                drop = 0.18 + 0.16 * rnd().abs();
                step = (1400.0 + 1600.0 * rnd().abs()) * std::f32::consts::TAU / RATE as f32;
                phase = 0.0;
            }
            phase += step;
            drop *= 0.9975;
            *x = (low - slow) * 0.12 + phase.sin() * drop * 0.5;
        }
    }
    AudioBuffer { sample_rate: RATE, channels }
}

/// "Hujan Sore di Kebun Raya": 16 bars at 84 BPM on five built-in instruments, a rain recording and a reverb bus.
pub fn build_song(id_lang: bool) -> (Session, SongIds) {
    let t = |id: &'static str, en: &'static str| if id_lang { id } else { en };
    let mut s = Session::new(t("Hujan Sore di Kebun Raya", "Afternoon Rain in the Botanic Garden"), SampleRate::HZ_48000);
    s.tempo = TempoMap::new(BPM, 4, 4).unwrap_or_default();
    s.edit.loop_playback = true;
    let bus = s.add_bus("Reverb", ChannelFormat::Stereo);

    let instrument = |s: &mut Session, name: &str, color: [u8; 3], plugin: Insert, volume: f32, pan: f32, send: f32| {
        let id = s.add_track(TrackKind::Instrument, ChannelFormat::Stereo, Some(name));
        if let Some(t) = s.track_mut(id) {
            t.color = color;
            t.instrument = Some(plugin);
            t.mixer.volume_db = volume;
            // a stereo strip pans its two sides
            t.mixer.pan = soundcraft_mix::mono_instrument_pan(pan).to_vec();
            t.mixer.output = Route::Main;
            if send > -100.0 {
                let mut slot = SendSlot::new(Route::Bus(bus));
                slot.level_db = send;
                if let Some(first) = t.mixer.sends.first_mut() { *first = Some(slot) } else { t.mixer.sends.push(Some(slot)) }
            }
        }
        id
    };
    let drums_id = instrument(&mut s, t("Drum", "Drums"), [244, 114, 82], insert("drum_synth", &[("level", -4.0), ("snare_snappy", 48.0), ("hat_decay", 55.0)]), -5.0, 0.0, -20.0);
    let bass = instrument(
        &mut s,
        "Bass",
        [250, 178, 60],
        insert("subtractive_synth", &[("osc1_wave", 1.0), ("osc2_wave", 2.0), ("osc2_semitones", -12.0), ("cutoff", 520.0), ("filter_env_amount", 18.0), ("amp_release", 90.0), ("amp_sustain", 80.0)]),
        -9.0,
        0.0,
        -144.0,
    );
    let pad = instrument(
        &mut s,
        "Pad",
        [94, 160, 250],
        insert("subtractive_synth", &[("osc2_detune", 11.0), ("cutoff", 1500.0), ("resonance", 8.0), ("amp_attack", 420.0), ("amp_release", 900.0), ("amp_sustain", 85.0), ("filter_env_amount", 8.0)]),
        -17.0,
        0.0,
        -9.0,
    );
    let pluck = instrument(
        &mut s,
        t("Kecapi", "Zither"),
        [70, 200, 140],
        insert("subtractive_synth", &[("osc1_wave", 3.0), ("osc2_wave", 0.0), ("osc_mix", 28.0), ("osc2_semitones", 12.0), ("cutoff", 3400.0), ("filter_env_amount", 45.0), ("filter_decay", 160.0), ("amp_attack", 0.8), ("amp_decay", 420.0), ("amp_sustain", 0.0), ("amp_release", 260.0), ("body", 45.0)]),
        -9.0,
        -0.3,
        -10.0,
    );
    let lead = instrument(
        &mut s,
        t("Suling", "Flute"),
        [214, 120, 240],
        insert("subtractive_synth", &[("osc1_wave", 2.0), ("osc2_wave", 3.0), ("osc2_detune", 4.0), ("osc_mix", 35.0), ("cutoff", 4200.0), ("filter_env_amount", 0.0), ("amp_attack", 45.0), ("amp_sustain", 88.0), ("amp_release", 220.0), ("glide", 35.0)]),
        -10.0,
        0.25,
        -6.0,
    );

    // the parts, in four-bar clips
    for part in 0..4 {
        let first = part * 4;
        let name = |n: &str| format!("{n} {}", ["A", "B", "C", "D"][part as usize]);
        let bars = 0..4;
        if part > 0 {
            midi_clip(&mut s, drums_id, &name(t("Drum", "Drums")), first, 4, bars.clone().flat_map(|b| drums(b, part > 1)).collect());
            let line = bars.clone().flat_map(|b| {
                let (root, _) = chord(b);
                let at = b * BAR;
                let e = PPQ / 2;
                [note(at, e * 3 - 40, root, 104), note(at + 3 * e, e - 30, root + 12, 78), note(at + 5 * e, e - 30, root + 7, 88), note(at + 6 * e, e * 2 - 60, root, 96)]
            });
            midi_clip(&mut s, bass, &name("Bass"), first, 4, line.collect());
        }
        midi_clip(&mut s, pad, &name("Pad"), first, 4, bars.clone().flat_map(|b| chord(b).1.map(|p| note(b * BAR, BAR - 60, p, 74))).collect());
        let arp = bars.clone().flat_map(|b| {
            let c = chord(b).1;
            (0..8i64).map(move |k| note(b * BAR + k * PPQ / 2, PPQ / 2 - 30, c[[0, 2, 1, 3, 2, 1, 3, 2][k as usize]] + 12, if k % 4 == 0 { 100 } else { 76 }))
        });
        midi_clip(&mut s, pluck, &name(t("Kecapi", "Zither")), first, 4, arp.collect());
        if part >= 2 {
            // a pentatonic melody: (sixteenth from the start, sixteenths long, pitch)
            const TUNE: [(i64, i64, u8); 14] = [(0, 6, 76), (6, 2, 79), (8, 8, 81), (16, 4, 79), (20, 4, 76), (24, 7, 74), (32, 6, 72), (38, 2, 74), (40, 8, 76), (48, 3, 79), (51, 3, 81), (54, 2, 84), (56, 5, 81), (61, 3, 79)];
            let shift = if part == 3 { 0 } else { -12i16 };
            let q = PPQ / 4;
            midi_clip(&mut s, lead, &name(t("Suling", "Flute")), first, 4, TUNE.iter().map(|&(a, l, p)| note(a * q, l * q - 25, (p as i16 + shift) as u8, 92)).collect());
        }
    }

    // the rain: a stereo recording under the whole song, fading in and out
    let rain_id = s.add_track(TrackKind::Audio, ChannelFormat::Stereo, Some(t("Hujan", "Rain")));
    let loop_len = RATE as usize * 8;
    let audio = rain(loop_len);
    let src = SourceId(s.alloc());
    s.sources.push(Source {
        id: src,
        name: "RAIN.WAV".into(),
        path: "Audio Files/RAIN.WAV".into(),
        channels: 2,
        frames: loop_len as u64,
        sample_rate: RATE,
        format: FileFormat::Wav,
        media_identity: None,
        reference: Default::default(),
        original_media_identity: None,
        time_reference: 0,
        unsaved: true,
    });
    s.pool.insert(src, Arc::new(SourceAudio::new(audio)));
    let end = bar_at(&s, BARS);
    let mut at = 0;
    while at < end {
        let id = s.new_clip_id();
        let mut c = Clip::audio(id, t("Hujan", "Rain"), src, 0, at, (loop_len as i64).min(end - at));
        c.fade_in.len = if at == 0 { RATE as i64 * 2 } else { 2_400 };
        c.fade_out.len = 2_400;
        if let Some(p) = s.track_mut(rain_id).and_then(|t| t.playlist_mut()) {
            p.clips.push(c);
        }
        at += loop_len as i64;
    }
    if let Some(tr) = s.track_mut(rain_id) {
        tr.color = [120, 190, 215];
        tr.mixer.volume_db = -13.0;
        tr.mixer.output = Route::Main;
        // the rain steps back when the melody comes in
        let mut lane = AutomationLane::new(AutoParam::Volume);
        let point = |bar: i64, value: f32| AutomationPoint { at: bar * end / BARS, value };
        lane.points = vec![point(0, -9.0), point(4, -13.0), point(8, -19.0), point(15, -16.0), point(16, -10.0)];
        tr.automation = vec![lane];
    }

    let reverb = s.add_track(TrackKind::Aux, ChannelFormat::Stereo, Some("Reverb"));
    if let Some(tr) = s.track_mut(reverb) {
        tr.color = [160, 170, 190];
        tr.mixer.input = Route::Bus(bus);
        tr.mixer.output = Route::Main;
        tr.mixer.volume_db = -4.0;
        set_insert(&mut tr.mixer.inserts, 0, Some(insert("plate_reverb", &[("mix", 100.0), ("decay", 2.4), ("low_cut", 180.0)])));
    }
    let master = s.add_track(TrackKind::Master, ChannelFormat::Stereo, Some("Master"));
    if let Some(tr) = s.track_mut(master) {
        set_insert(&mut tr.mixer.inserts, 0, Some(insert("eq_7band", &[("low_shelf_gain", 1.0), ("high_shelf_gain", 1.5)])));
        set_insert(&mut tr.mixer.inserts, 1, Some(insert("compressor", &[("threshold", -16.0), ("ratio", 2.0), ("attack", 20.0), ("release", 160.0), ("makeup", 2.0)])));
        set_insert(&mut tr.mixer.inserts, 2, Some(insert("maximizer", &[("threshold", -2.0), ("ceiling", -1.0), ("true_peak", 1.0)])));
    }
    for (bar, name) in [(0, "Intro"), (4, "Verse"), (8, t("Reff", "Chorus")), (12, "Outro")] {
        let at = bar_at(&s, bar);
        s.add_marker(name, MarkerKind::Marker, at, at);
    }
    s.edit.selected_tracks = vec![lead];
    (s, SongIds { drums: drums_id, bass, pad, pluck, lead, rain: rain_id, reverb, master })
}

pub fn set_insert(slots: &mut Vec<Option<Insert>>, i: usize, plugin: Option<Insert>) {
    if slots.len() <= i {
        slots.resize_with(i + 1, || None);
    }
    slots[i] = plugin;
}

/// The effects the Ribbon offers, with settings that are heard.
pub const EFFECTS: &[(&str, &str, &[(&str, f32)])] = &[
    ("eq_7band", "EQ", &[("hpf_freq", 90.0), ("high_mid_gain", 4.0), ("high_shelf_gain", 3.0)]),
    ("compressor", "Comp", &[("threshold", -26.0), ("ratio", 4.0), ("makeup", 5.0)]),
    ("mod_delay", "Delay", &[("time", 357.0), ("feedback", 38.0), ("mix", 26.0)]),
    ("chorus", "Chorus", &[("mix", 45.0)]),
    ("room_reverb", "Room", &[("mix", 28.0)]),
    ("saturator", "Drive", &[]),
];

/// Put effect `i` of [`EFFECTS`] on a track, or take it off again. Returns whether it is on now.
pub fn toggle_effect(s: &mut Session, track: TrackId, i: usize) -> Option<bool> {
    let (id, _, params) = EFFECTS.get(i)?;
    let slots = &mut s.track_mut(track)?.mixer.inserts;
    if let Some(slot) = slots.iter_mut().find(|x| x.as_ref().is_some_and(|x| x.plugin == *id)) {
        *slot = None;
        return Some(false);
    }
    let free = slots.iter().position(Option::is_none).unwrap_or(slots.len());
    set_insert(slots, free, Some(insert(id, params)));
    Some(true)
}

pub fn has_effect(s: &Session, track: TrackId, i: usize) -> bool {
    let Some((id, ..)) = EFFECTS.get(i) else { return false };
    s.track(track).is_some_and(|t| t.mixer.inserts.iter().flatten().any(|x| x.plugin == *id))
}

/// Add an instrument track with an empty four-bar clip at the start.
pub fn add_instrument(s: &mut Session, plugin: &str, name: &str) -> TrackId {
    let id = s.add_track(TrackKind::Instrument, ChannelFormat::Stereo, Some(name));
    if let Some(t) = s.track_mut(id) {
        t.instrument = Some(Insert::new(plugin));
        t.mixer.volume_db = -10.0;
        t.mixer.output = Route::Main;
    }
    midi_clip(s, id, name, 0, 4, Vec::new());
    id
}

/// Edit the notes of every MIDI clip on a track. Returns how many notes there are.
pub fn edit_notes(s: &mut Session, track: TrackId, mut f: impl FnMut(&mut Vec<Note>)) -> usize {
    let mut n = 0;
    for c in s.track_mut(track).and_then(|t| t.playlist_mut()).into_iter().flat_map(|p| p.clips.iter_mut()) {
        if let ClipContent::Midi { sequence } = &mut c.content {
            f(&mut sequence.notes);
            sequence.sort();
            n += sequence.notes.len();
        }
    }
    n
}

pub fn quantize(s: &mut Session, track: TrackId, grid: i64) -> usize {
    edit_notes(s, track, |notes| ops::quantize(notes, &ops::QuantizeOptions { grid_ticks: grid, ..Default::default() }))
}

pub fn transpose(s: &mut Session, track: TrackId, semitones: i32) -> usize {
    edit_notes(s, track, |notes| ops::transpose(notes, semitones))
}

pub fn note_count(s: &Session) -> usize {
    s.tracks.iter().filter_map(|t| t.playlist()).flat_map(|p| &p.clips).map(|c| if let ClipContent::Midi { sequence } = &c.content { sequence.notes.len() } else { 0 }).sum()
}

/// The mix of a stretch of the song, left and right.
pub fn bounce(s: &Session, from: i64, to: i64) -> [Vec<f32>; 2] {
    let mut out = soundcraft_mix::render_range(s, Range::new(from, to), 1024).into_iter();
    let left = out.next().unwrap_or_default();
    let right = out.next().unwrap_or_else(|| left.clone());
    [left, right]
}

pub fn peak(audio: &[Vec<f32>]) -> f32 {
    audio.iter().flatten().fold(0.0, |m, v| m.max(v.abs()))
}

/// Integrated loudness (LUFS) and true peak (dBTP) of a stereo recording.
pub fn loudness(audio: &[Vec<f32>; 2]) -> (f32, f32) {
    let mut m = LoudnessMeter::new(RATE as f32, 2);
    let n = audio[0].len().min(audio[1].len());
    for at in (0..n).step_by(1024) {
        let end = (at + 1024).min(n);
        m.process(&[audio[0][at..end].to_vec(), audio[1][at..end].to_vec()], end - at);
    }
    m.flush_true_peak();
    (m.integrated_lufs(), m.true_peak_db())
}

pub fn interleave(audio: &[Vec<f32>; 2]) -> Vec<f32> {
    audio[0].iter().zip(&audio[1]).flat_map(|(l, r)| [*l, *r]).collect()
}

/// The whole song as a 16-bit stereo WAV file.
pub fn export_wav(s: &Session) -> Result<Vec<u8>, String> {
    let audio = bounce(s, 0, song_end(s));
    craft_audio::pcm_export::write_wav(&interleave(&audio), 2, RATE, craft_audio::pcm_export::SampleFormat::Int16)
}

/// The notes of every instrument track as a Standard MIDI File, one track each.
pub fn export_midi(s: &Session) -> Result<Vec<u8>, String> {
    let tracks = s.tracks.iter().filter(|t| t.kind == TrackKind::Instrument).map(|t| {
        let mut sequence = Sequence::default();
        for c in t.playlist().into_iter().flat_map(|p| &p.clips) {
            if let ClipContent::Midi { sequence: part } = &c.content {
                let offset = s.tempo.samples_to_ticks(c.start, s.sample_rate);
                sequence.notes.extend(part.notes.iter().map(|n| Note { start: n.start + offset, ..n.clone() }));
            }
        }
        sequence.sort();
        SmfTrack { name: t.name.clone(), sequence }
    });
    let smf = Smf {
        format: 1,
        tracks: tracks.collect(),
        tempos: s.tempo.tempos().iter().map(|t| (t.tick, t.bpm)).collect(),
        meters: vec![(0, 4, 4)],
        markers: s.markers.iter().map(|m| (s.tempo.samples_to_ticks(m.start, s.sample_rate), m.name.clone())).collect(),
        key_sigs: Vec::new(),
    };
    soundcraft_midi::write_smf(&smf).map_err(|e| e.to_string())
}

/// The session with its audio in one `.scraftz` file, which SoundCraft opens on every system.
pub fn export_bundle(s: &Session) -> Result<Vec<u8>, String> {
    soundcraft_model::write_bundle(s, DEFAULT_BUNDLE_LIMITS).map(|(bytes, _)| bytes).map_err(|e| e.to_string())
}

/// Change the tempo. Clips, markers and automation keep their bars and beats.
pub fn set_tempo(s: &mut Session, bpm: f64) {
    let Ok(new) = TempoMap::new(bpm.clamp(40.0, 220.0), 4, 4) else { return };
    let (old, sr) = (s.tempo.clone(), s.sample_rate);
    let mv = |at: i64| new.tick_to_samples(old.samples_to_ticks(at, sr), sr);
    for t in &mut s.tracks {
        for c in t.playlists.iter_mut().flat_map(|p| p.clips.iter_mut()) {
            let end = mv(c.end());
            c.start = mv(c.start);
            // a recording keeps its length: only its place moves
            if matches!(c.content, ClipContent::Midi { .. }) {
                c.length = end - c.start;
            }
        }
        for p in t.automation.iter_mut().flat_map(|l| l.points.iter_mut()) {
            p.at = mv(p.at);
        }
    }
    for m in &mut s.markers {
        m.start = mv(m.start);
        m.end = mv(m.end);
    }
    s.tempo = new;
}

/// Open a `.scraftz` / `.scz` bundle with its recordings, or a Standard MIDI File as one synth track per part.
pub fn open_bytes(name: &str, bytes: &[u8]) -> Result<Session, String> {
    if bytes.starts_with(b"MThd") {
        return open_midi(name, bytes);
    }
    let (text, files) = soundcraft_model::read_bundle(bytes, DEFAULT_BUNDLE_LIMITS).map_err(|e| e.to_string())?;
    let mut s = Session::from_json(&text).map_err(|e| e.to_string())?;
    for src in s.sources.clone() {
        // a missing recording leaves its clips silent, as in the original
        if let Some(wav) = files.get(&src.path) {
            let (_, audio) = craft_audio::decode(wav, Some("wav")).map_err(|e| format!("{}: {e}", src.path))?;
            s.pool.insert(src.id, Arc::new(SourceAudio::new(audio)));
        }
    }
    Ok(s)
}

fn open_midi(name: &str, bytes: &[u8]) -> Result<Session, String> {
    let smf = soundcraft_midi::read_smf(bytes).map_err(|e| e.to_string())?;
    let mut s = Session::new(name, SampleRate::HZ_48000);
    let bpm = smf.tempos.first().map_or(120.0, |t| t.1);
    s.tempo = TempoMap::new(bpm, 4, 4).unwrap_or_default();
    for (i, part) in smf.tracks.into_iter().filter(|t| !t.sequence.notes.is_empty()).enumerate() {
        let drums = part.sequence.notes.iter().all(|n| n.channel == 9);
        let label = if part.name.is_empty() { format!("MIDI {}", i + 1) } else { part.name };
        let id = s.add_track(TrackKind::Instrument, ChannelFormat::Stereo, Some(&label));
        let last = part.sequence.notes.iter().map(|n| n.start + n.length).max().unwrap_or(0);
        if let Some(t) = s.track_mut(id) {
            t.instrument = Some(Insert::new(if drums { "drum_synth" } else { "subtractive_synth" }));
            t.mixer.volume_db = -12.0;
            t.mixer.output = Route::Main;
        }
        midi_clip(&mut s, id, &label, 0, last.div_euclid(BAR) + 1, part.sequence.notes);
    }
    if s.tracks.is_empty() {
        return Err("no notes in this file".into());
    }
    let master = s.add_track(TrackKind::Master, ChannelFormat::Stereo, Some("Master"));
    if let Some(t) = s.track_mut(master) {
        set_insert(&mut t.mixer.inserts, 0, Some(insert("maximizer", &[("threshold", -2.0), ("ceiling", -1.0)])));
    }
    Ok(s)
}
