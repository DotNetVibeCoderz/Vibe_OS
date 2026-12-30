# FilmCraft Architecture (Buitenzorg OS)

## Overview

`storytold/filmcraft` keeps its project model, edit operations, renderer, scopes and exporters in crates that do not depend on its desktop program. On Buitenzorg OS we link those crates directly into one static native ELF (`FILMCRAFT.ELF`) on top of the POSIX/musl runtime (`libbz.a`) and the window and audio ABI (`craft-bz-ui::win`). The upstream desktop shell and its GPU path are not ported: the user interface here is written for Buitenzorg OS and every picture is rendered on the CPU.

## Component Map

| Layer | Crate / Module | Role |
|---|---|---|
| **Project** | `filmcraft-project`, `filmcraft-time` | Items, sequences, tracks, clips, effects with keyframes, transitions, captions, JSON files |
| **Editing** | `filmcraft-edit` | Overwrite, razor, move, trim, ripple delete, speed, transitions |
| **Media** | `filmcraft-media` | The built-in scene generators, with picture and sound |
| **Rendering** | `filmcraft-render`, `filmcraft-color`, `filmcraft-frame` | Any frame of the sequence at any scale; the sound mix |
| **Scopes** | `filmcraft-scopes` | Waveform, vectorscope, histogram |
| **Export** | `filmcraft-export` | Motion-JPEG MOV, GIF, PNG, WAV |
| **Shared chrome** | `src/Common/craft-bz-ui`, `src/Common/craft-bz-fonts` | 5-tab Ribbon, Phone / Tablet / Desktop / TV layout, OS window, mouse and audio stream (`win`), saving to `/disk/DOCS` (`files`), interface fonts |
| **Buitenzorg host** | `src/main.rs`, `src/ui.rs`, `src/pace.rs`, `src/project.rs`, `src/i18n.rs` | Event loop, playback and its pace, monitor, timeline, color room, undo, demo film, ID/EN strings |

## Playback

1. The main loop calls `FilmCraftApp::tick` between window events. It asks the OS how much sound is still queued (`AUDIO_WRITE` with length 0) and mixes more until enough is queued to last through the next picture. Sound that is ready goes to the OS before more is mixed, so the queue does not run out meanwhile.
2. The playhead is what is heard: the mixed position minus what is still queued. The picture follows the sound, and frames are skipped when rendering is slower than 24 frames a second.
3. When a picture takes longer than 70 ms, playback halves the width and height of the preview, up to three times, and scales it up. It returns to more detail when there is time for it. Stopping shows the full picture again.
4. When mixing takes more than a quarter of the time that the sound lasts, playback mixes up to a minute ahead. It starts only when the mixing will stay in front of the playhead with half of the time left for pictures; until then the status bar shows the progress.
5. Without a sound card, the playhead follows the clock, silently.

## Data Flow

- `project::Film::new` builds the demo film in the interface language: four scenes, transitions, a title, a lower third, a grade and subtitles.
- An edit works on a copy of the sequence, which replaces the old one only when the edit succeeds. Undo keeps up to 40 snapshots of the project; the media sources are shared between them.
- A drag always starts again from the film before the drag, so that one drag is one edit and one undo step.
- The monitor renders only as many pixels as it shows and keeps the picture until the playhead or the film changes. The scopes read that same picture.

## Differences from Upstream

- Media are the six built-in scenes. This version does not import camera files.
- Export offers the formats that upstream encodes without outside programs: Motion-JPEG MOV, GIF, PNG and WAV.

## Build & Linking

`scripts/build-buitenzorg.py` builds for `x86_64-unknown-linux-musl` and links with `zig cc` against `Buitenzorg/kernel/target/posix/x86_64/libbz.a`. The result is a static, non-PIE `ET_EXEC`. Release settings: `opt-level = "z"`, fat LTO, one codegen unit, `panic = "abort"`, stripped.
