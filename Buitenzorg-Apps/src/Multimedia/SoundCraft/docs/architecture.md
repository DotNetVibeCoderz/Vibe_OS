# SoundCraft Architecture (Buitenzorg OS)

## Overview

`storytold/soundcraft` keeps its session model, mixing engine, plugins and MIDI code in crates that do not depend on its desktop host. On Buitenzorg OS we link those crates directly into one static native ELF (`SOUNDCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and audio ABI (`craft-bz-ui::win`). The upstream desktop shell is not ported: the user interface here is written for Buitenzorg OS.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Session** | `soundcraft-model`, `soundcraft-time` | Tracks, clips, inserts, sends, automation, markers, tempo map, `.scraftz` bundles |
| **Mixing** | `soundcraft-mix` | Renders any stretch of the session in blocks, with meters and loudness; also used for WAV export |
| **Sound** | `soundcraft-dsp` | Built-in synths, drums, effects, loudness meter and spectrum |
| **MIDI** | `soundcraft-midi` | Notes, quantize, transpose, Standard MIDI Files |
| **Files** | `craft-audio` | WAV reading and writing |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, OS window, mouse and audio stream (`win`), saving to `/disk/DOCS` (`files`), interface fonts |
| **Buitenzorg host** | `src/main.rs`, `src/ui.rs`, `src/tape.rs`, `src/project.rs`, `src/i18n.rs` | Event loop, playback, mixing ahead, arrangement, mixer, piano roll, inspector, undo, demo song, ID/EN strings |

## Playback

1. The main loop calls `SoundCraftApp::tick` between window events. It asks the OS how much sound is still queued (`AUDIO_WRITE` with length 0).
2. While less than 260 ms is queued, it mixes the next 1,024 frames and writes them to the OS as 16-bit stereo at 48 kHz.
3. The playhead shows what is heard: the mixed position minus what is still queued.
4. The picture is redrawn about 15 times a second during playback. Sound has priority over the picture.
5. The first six blocks are timed before anything is heard. When mixing takes more than 90% of the time that the sound lasts, playback changes to mixing ahead (`src/tape.rs`): the song from the playhead to its end goes on a tape in memory, and the tape starts to roll as soon as the rest will be mixed in time. The status bar shows the progress. The tape is used again when the song loops or the playhead moves back onto it. Every edit starts a new one.
6. Without a sound card, `AUDIO_WRITE` reports that there is no device. The playhead and meters then follow the clock, silently.

## Data Flow

- `project::build_song` writes the demo song in the interface language. The rain is filtered noise made at start-up, so the package has no sample files.
- An edit takes a snapshot of the session for Undo first. Recordings are reference-counted and shared between snapshots. Up to 40 steps are kept.
- Tempo changes move clips, markers and automation so that they keep their bar and beat.

## Differences from Upstream

- Third-party plugin hosting (VST3, CLAP, Audio Units) does not exist on Buitenzorg OS. Small stand-ins in `patches/` replace the three host crates and report that no such plugins are installed.
- There is no recording: this port plays, edits and exports.

## Build & Linking

`scripts/build-buitenzorg.py` builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
