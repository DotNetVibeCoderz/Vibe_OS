# Laporan Pengujian — SoundCraft v0.21.0 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-30
- **Upstream**: `storytold/soundcraft` v0.21.0 (`rev 13f5ba8c`, `Apache-2.0 OR MIT`)
- **Binary ELF**: `SOUNDCRAFT.ELF` (`5,441,952` bytes · `5.19 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Multimedia/SoundCraft/soundcraft.bzpkg` (`5,519,981` bytes · `5.26 MiB`)
- **SHA-256**: `a98e0013baae58390a30d74eddc7e88739380e5e135f5ebbf319faf980b4a70c`

## 1. Host PC Self-Test (`14/14 PASSED`)
```text
$ cargo run --release --manifest-path src/Multimedia/SoundCraft/Cargo.toml -- --selftest
=== SoundCraft v0.21.0 Self-Test (storytold/soundcraft + craft-bz-ui) ===
  [PASS] 01. soundcraft-model session: instrument/audio/aux/master = (5, 1, 1, 1), 416 notes, 45.71 s
  [PASS] 02. soundcraft-dsp synth pitch: A4 = 440.0 Hz, peak 0.04
  [PASS] 03. soundcraft-mix engine & loudness: -23.6 LUFS, true peak -6.5 dBTP
  [PASS] 04. Mute, solo & fader: all muted 0.00000, bass solo 0.0226, fader -6 dB = -6.00 dB
  [PASS] 05. Pan & insert effects: L 0.0227 R 0.0000, delay changes up to 0.028
  [PASS] 06. soundcraft-midi quantize & transpose: 48 notes back on the 1/16 grid, +12 semitones
  [PASS] 07. Undo/redo, add & delete track: undo true, redo true, tracks 8 -> 9 -> 8
  [PASS] 08. Tempo map: 84 -> 126 BPM, song 1.41x shorter, marker off by 0 samples
  [PASS] 09. Standard MIDI File round trip: 3755 bytes, (notes, bpm) = Some((416, 83.99996640001343))
  [PASS] 10. .scraftz session bundle: 3158 KB, largest difference in sound 0.00000
  [PASS] 11. WAV export: 1071 KB, 48 kHz stereo 16-bit, peak 15292
  [PASS] 12. Phone/Desktop/TV views, Light EN: [Phone, Desktop, Tv], least painted 86%
  [PASS] 13. Mouse: clip, fader, notes: clip moved=true undone=true, fader -24.0 dB, note written=true removed=true
  [PASS] 14. Mixing ahead on a slow computer: differs by 1 of 32767 from the export (71 samples later), at a third of the speed it starts after 78%, late 0 times
=== Result: 14/14 passed ===
MILESTONE: SOUNDCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`14/14 PASSED`)
- `bz install soundcraft` -> `RC=0` (`terpasang: soundcraft v0.21.0`)
- `run soundcraft --selftest` -> `14/14`, `MILESTONE: SOUNDCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-arrange-dark-id.png` — aransemen lagu contoh dengan trek suling terpilih (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-mixer-light-id.png` — mixer dengan fader dan meter (Light ID, Tab Efek)
  3. `docs/screenshot/03-piano-roll-dark-en.png` — piano roll trek kecapi (Dark EN, Tab Track & MIDI)
  4. `docs/screenshot/04-arrange-light-en.png` — aransemen dengan rekaman hujan terpilih (Light EN, Tab View)
  5. `docs/screenshot/05-mobile-responsive-id.png` — mixer pada tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 1.54% isi jendela berubah |
| Klik tombol tema | lulus: 96.0% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Dibangun ulang 2026-12-31
Paket v0.21.0 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 14/14 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
