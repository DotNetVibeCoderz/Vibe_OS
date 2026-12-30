# SoundCraft for Buitenzorg OS (`v0.21.0`)

**Studio musik multitrack dengan mixer dan piano roll, native di Buitenzorg OS.**
Port dari **[storytold/soundcraft](https://github.com/storytold/soundcraft)** (`v0.21.0`, `MIT OR Apache-2.0`). Model sesi, mesin mix, plugin suara, dan mesin MIDI-nya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![SoundCraft](docs/screenshot/01-arrange-dark-id.png)

## Fitur Utama
- **Pemutaran langsung** lewat mixer audio OS (48 kHz stereo), dengan loop dan geser playhead.
- **Lagu contoh 16 birama**, "Hujan Sore di Kebun Raya": drum, bass, pad, kecapi, suling, rekaman hujan, bus reverb, dan master.
- **Aransemen**: seret klip di garis waktu, bentuk gelombang, dan otomasi volume.
- **Mixer**: fader, pan, mute, solo, daftar plugin, dan meter tiap trek.
- **Piano roll**: klik untuk menulis not, seret untuk memindahkan, klik not untuk menghapus; Quantize 1/16 dan transpos.
- **Instrumen dan efek bawaan**: synth, drum, EQ, kompresor, delay, chorus, reverb, dan drive.
- **Pengukur** LUFS, true peak, dan spektrum.
- **Buka** bundel sesi `.scraftz` dan `.mid`; **ekspor** `.WAV`, `.MID`, dan bundel sesi.
- **Undo/Redo** 40 langkah, **Ribbon 5 tab** `Berkas | Beranda | Trek & MIDI | Efek | Tampilan` (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install soundcraft
run soundcraft
run soundcraft --selftest
```
Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Multimedia/SoundCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Multimedia/SoundCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/soundcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`).
- Lagu contoh dan suara hujannya dibuat oleh kode aplikasi ini; tidak ada berkas sampel dari pihak lain.
- Suara dibaca oleh crate `symphonia` 0.6.1 (MPL-2.0), tanpa perubahan. Kode sumbernya: https://crates.io/crates/symphonia dan https://github.com/pdeljanov/Symphonia.
- Font: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
